#!/usr/bin/env python3
"""Batch wrapper for clean_mesh.py: every .glb .gltf .obj .fbx under an input folder -> cleaned .fbx (or .glb).

    python batch_clean.py [--input DIR] [--output DIR] [--blender PATH] [--jobs N] [--format fbx|glb] [--strict]
                          [--remesh] [--voxel-size 0.01] [--generate-lods] [--reproject-textures] [other clean_mesh flags]

Defaults: input  unity/Tools~/meshclean/raw_assets/   (Unity never imports a folder ending in ~)
          output unity/Assets/Models/Cleaned/         (CleanedMeshPostprocessor configures the import)
Blender:  --blender, else $BLENDER, else `blender` on PATH, else the usual install folders (Windows, macOS, Linux).
Prints one line per file and a summary of clean / flagged / failed meshes, and writes _batch_report.json in the
input folder (not in Assets/, where Unity would import it). Exit code: 0 when nothing failed (flagged files are exported and listed; --strict makes them fail too).
Plain Python 3.8+, no packages; Blender does the work in a separate process per file.
"""
import argparse
import concurrent.futures as cf
import glob
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.path.abspath(os.path.join(HERE, "..", ".."))
CLEAN = os.path.join(HERE, "clean_mesh.py")
DEFAULT_IN = os.path.join(HERE, "raw_assets")
DEFAULT_OUT = os.path.join(UNITY, "Assets", "Models", "Cleaned")
INPUT_EXT = (".glb", ".gltf", ".obj", ".fbx")
RESULT_TAG = "CLEAN_MESH_RESULT"
# clean_mesh flags passed through unchanged: name -> takes a value
FORWARD = {"--remesh": False, "--voxel-size": True, "--generate-lods": False, "--reproject-textures": False,
           "--merge-distance": True, "--smooth-angle": True, "--max-hole-sides": True, "--no-fill-holes": False,
           "--bake-size": True}


def find_blender(explicit):
    for cand in (explicit, os.environ.get("BLENDER")):
        if cand:
            return cand
    on_path = shutil.which("blender")
    if on_path:
        return on_path
    patterns = [
        r"C:\Program Files\Blender Foundation\Blender 4.2*\blender.exe",
        r"C:\Program Files\Blender Foundation\Blender*\blender.exe",
        os.path.expanduser(r"~\AppData\Local\Programs\Blender Foundation\Blender 4.2*\blender.exe"),
        "/Applications/Blender.app/Contents/MacOS/Blender",
        "/opt/blender*/blender",
        os.path.expanduser("~/blender*/blender"),
    ]
    for pat in patterns:
        hits = sorted(glob.glob(pat), reverse=True)   # newest 4.2.x first
        if hits:
            return hits[0]
    return None


def blender_version(blender):
    try:
        out = subprocess.run([blender, "--version"], capture_output=True, text=True, timeout=60).stdout
        return out.splitlines()[0].strip() if out else "?"
    except Exception as e:  # noqa: BLE001 - reported to the user below
        return "unreadable (%s)" % e


def collect(src):
    files = []
    for root, _dirs, names in os.walk(src):
        for n in sorted(names):
            if os.path.splitext(n)[1].lower() in INPUT_EXT:
                files.append(os.path.join(root, n))
    return sorted(files)


def out_path_for(path, src, dst, ext, taken):
    rel = os.path.relpath(path, src)
    stem, in_ext = os.path.splitext(rel)
    out = os.path.join(dst, stem + ext)
    if out.lower() in taken:                         # chair.obj and chair.glb both in raw_assets
        out = os.path.join(dst, "%s_%s%s" % (stem, in_ext.lstrip(".").lower(), ext))
    taken.add(out.lower())
    return out


def run_one(blender, path, out, forwarded, timeout):
    os.makedirs(os.path.dirname(out), exist_ok=True)
    cmd = [blender, "--background", "--factory-startup", "--python-exit-code", "1", "--python", CLEAN, "--",
           path, out] + forwarded
    t = time.time()
    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, encoding="utf-8", errors="replace")
        text = proc.stdout + proc.stderr
        code = proc.returncode
    except subprocess.TimeoutExpired:
        return {"input": path, "output": out, "status": "failed", "warnings": ["timed out after %ds" % timeout],
                "objects": [], "seconds": timeout}
    report = None
    for line in text.splitlines():
        if line.startswith(RESULT_TAG):
            report = json.loads(line[len(RESULT_TAG):].strip())
    if report is None:
        tail = [l for l in text.splitlines() if l.strip()][-6:]
        report = {"input": path, "output": out, "status": "failed", "objects": [],
                  "warnings": ["no result from Blender (exit %s): %s" % (code, " | ".join(tail))]}
    report["seconds"] = round(time.time() - t, 1)
    return report


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--input", default=DEFAULT_IN)
    p.add_argument("--output", default=DEFAULT_OUT)
    p.add_argument("--blender")
    p.add_argument("--jobs", type=int, default=max(1, min(4, (os.cpu_count() or 2) // 2)))
    p.add_argument("--format", choices=("fbx", "glb"), default="fbx",
                   help="fbx for Assets/ (default); glb for the runtime model pipeline / art intake")
    p.add_argument("--strict", action="store_true", help="flagged meshes make the run fail")
    p.add_argument("--timeout", type=int, default=1800, help="seconds per file")
    for flag, has_value in FORWARD.items():
        if has_value:
            p.add_argument(flag)
        else:
            p.add_argument(flag, action="store_true")
    a = p.parse_args(argv)

    forwarded = []
    for flag, has_value in FORWARD.items():
        val = getattr(a, flag.lstrip("-").replace("-", "_"))
        if has_value and val is not None:
            forwarded += [flag, str(val)]
        elif not has_value and val:
            forwarded.append(flag)
    if a.reproject_textures and not a.remesh:
        p.error("--reproject-textures needs --remesh")

    blender = find_blender(a.blender)
    if not blender:
        print("Blender 4.2 not found: pass --blender <path to blender(.exe)> or set BLENDER.", file=sys.stderr)
        return 2
    version = blender_version(blender)
    if "4.2" not in version:
        print("warning: this pipeline is written for Blender 4.2 LTS; found %s" % version, file=sys.stderr)

    src, dst = os.path.abspath(a.input), os.path.abspath(a.output)
    files = collect(src)
    print("Blender: %s (%s)" % (blender, version))
    print("Input:   %s (%d file%s)" % (src, len(files), "" if len(files) == 1 else "s"))
    print("Output:  %s  [%s%s]" % (dst, a.format, (" " + " ".join(forwarded)) if forwarded else ""))
    if not files:
        print("Nothing to do: put .glb .gltf .obj .fbx files in the input folder.")
        return 0

    taken = set()
    jobs = [(f, out_path_for(f, src, dst, "." + a.format, taken)) for f in files]
    results = []
    with cf.ThreadPoolExecutor(max_workers=max(1, a.jobs)) as pool:
        futs = {pool.submit(run_one, blender, f, o, forwarded, a.timeout): f for f, o in jobs}
        for fut in cf.as_completed(futs):
            r = fut.result()
            results.append(r)
            objs = r.get("objects", [])
            tris_in = sum(o.get("tris_in", 0) for o in objs)
            tris_out = sum((o.get("tris_out") or [0])[0] for o in objs)
            print("%-8s %-40s %6.1fs  %d mesh(es), tris %d -> %d" % (
                r["status"].upper(), os.path.relpath(r["input"], src), r.get("seconds", 0), len(objs), tris_in,
                tris_out))
            for w in r.get("warnings", []):
                print("         - " + w)

    results.sort(key=lambda r: r["input"])
    counts = {s: sum(1 for r in results if r["status"] == s) for s in ("clean", "flagged", "failed")}
    print()
    print("Summary: %d clean, %d flagged, %d failed (of %d)" % (counts["clean"], counts["flagged"], counts["failed"],
                                                              len(results)))
    for status in ("flagged", "failed"):
        for r in (r for r in results if r["status"] == status):
            print("  %-7s %s" % (status, os.path.relpath(r["input"], src)))
    with open(os.path.join(src, "_batch_report.json"), "w", encoding="utf-8") as f:
        json.dump({"blender": version, "flags": forwarded, "counts": counts, "files": results}, f, indent=2)
    if counts["failed"] or (a.strict and counts["flagged"]):
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
