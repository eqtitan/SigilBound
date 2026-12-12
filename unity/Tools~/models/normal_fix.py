# Flipped vertex normals (L311): a corner whose vertex normal points against its triangle's winding is lit from behind by
# the game's shader (it lights by vertex normals), so it draws near-black whatever the normal map, AO, shadows, mips or
# culling. The offline renders (solid_check, motion_strip) shade by the face cross product and never show it.
#
#   python normal_fix.py --check [hero ...]   table: hero, flipped corners, triangles, where on the body (dominant bone)
#   python normal_fix.py --fix hero [hero ...] in place: each vertex whose normal points against the area-weighted average
#                                              of its triangles' facing gets that average (int16 / float kept as stored)
#
# A corner counts as flipped when its normal is more than 100 degrees from the triangle's facing (dot < -0.17).
import json, struct, sys, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
DIR = os.path.join(HERE, "heroes_hd")
FLIP = -0.17
CT = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8, 5122: np.int16, 5120: np.int8}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
NORM = {np.int16: 32767, np.int8: 127, np.uint16: 65535, np.uint8: 255}


def read(path):
    b = bytearray(open(path, "rb").read())
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(bytes(b[20:20 + n]))
    off = 20 + n + 8  # BIN chunk data start
    return b, j, off


def view(b, j, off, i):
    """(array float64, write-back function) for accessor i, honouring byteStride and normalization."""
    a = j["accessors"][i]; bv = j["bufferViews"][a["bufferView"]]
    ct = CT[a["componentType"]]; nc = NC[a["type"]]; es = np.dtype(ct).itemsize
    st = bv.get("byteStride", es * nc); o = off + bv.get("byteOffset", 0) + a.get("byteOffset", 0); cnt = a["count"]
    raw = np.frombuffer(b, np.uint8, (cnt - 1) * st + es * nc, o)
    x = np.lib.stride_tricks.as_strided(raw, (cnt, es * nc), (st, 1)).copy().view(ct).reshape(cnt, nc).astype(np.float64)
    scale = NORM[ct] if a.get("normalized") else 1

    def write(vals):
        v = vals * scale
        v = np.round(v).astype(ct) if scale != 1 else v.astype(ct)
        bts = v.reshape(cnt, nc).view(np.uint8).reshape(cnt, es * nc)
        for r in range(cnt):
            b[o + r * st: o + r * st + es * nc] = bts[r].tobytes()
    return x / scale, write


def body(j):
    node = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    prims = j["meshes"][j["nodes"][node]["mesh"]]["primitives"]
    prim = max(prims, key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
    names = [j["nodes"][k].get("name", "?") for k in j["skins"][j["nodes"][node]["skin"]]["joints"]]
    return prim, names


def analyse(P, N, F):
    fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    area = np.linalg.norm(fn, axis=1)
    fu = fn / np.maximum(area, 1e-12)[:, None]
    nu = N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
    d = np.einsum("fk,fvk->fv", fu, nu[F])
    corners = (d < FLIP) & (area > 0)[:, None]
    return fn, area, corners


def region(name):
    n = name.lower()
    for key, lab in (("head", "head"), ("neck", "neck"), ("clavicle", "shoulder"), ("upperarm", "upper arm"), ("lowerarm", "forearm"),
                     ("hand", "hand"), ("spine", "torso"), ("pelvis", "hips"), ("thigh", "thigh"), ("calf", "calf"), ("foot", "foot"),
                     ("ball", "foot"), ("tail", "tail")):
        if key in n:
            return lab
    if any(k in n for k in ("index", "middle", "ring", "pinky", "thumb")):
        return "hand"
    return "gear" if n.startswith(("cloak", "cape", "skirt", "hair", "coat", "spring", "sb_")) else n


def check(heroes):
    rows = []
    for h in heroes:
        path = os.path.join(DIR, f"SB_Hero_{h}_HD.glb")
        b, j, off = read(path)
        prim, names = body(j)
        at = prim["attributes"]
        if "NORMAL" not in at:
            rows.append((h, -1, 0, "no normals")); continue
        P, _ = view(b, j, off, at["POSITION"]); N, _ = view(b, j, off, at["NORMAL"])
        F = view(b, j, off, prim["indices"])[0].astype(int).reshape(-1, 3)
        _, _, corners = analyse(P, N, F)
        where = ""
        if corners.any():
            J, _ = view(b, j, off, at["JOINTS_0"]); W, _ = view(b, j, off, at["WEIGHTS_0"])
            vids = F[corners]
            dom = J[vids, W[vids].argmax(1)].astype(int)
            cnt = {}
            for k in dom:
                r = region(names[k] if k < len(names) else "?"); cnt[r] = cnt.get(r, 0) + 1
            where = ", ".join(f"{k} {v}" for k, v in sorted(cnt.items(), key=lambda kv: -kv[1])[:4])
        rows.append((h, int(corners.sum()), int(corners.any(1).sum()), where))
    return rows


def fix(h):
    path = os.path.join(DIR, f"SB_Hero_{h}_HD.glb")
    b, j, off = read(path)
    prim, _ = body(j)
    at = prim["attributes"]
    P, _ = view(b, j, off, at["POSITION"]); N, write = view(b, j, off, at["NORMAL"])
    F = view(b, j, off, prim["indices"])[0].astype(int).reshape(-1, 3)
    fn, area, corners = analyse(P, N, F)
    before = int(corners.sum())
    acc = np.zeros_like(N)
    for c in range(3):
        np.add.at(acc, F[:, c], fn)  # area-weighted (fn's length is twice the area)
    al = np.linalg.norm(acc, axis=1)
    avg = acc / np.maximum(al, 1e-12)[:, None]
    nu = N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
    bad = ((nu * avg).sum(1) < FLIP) & (al > 1e-10)
    N2 = N.copy(); N2[bad] = avg[bad]
    write(N2)
    N3, _ = view(b, j, off, at["NORMAL"])
    after = int(analyse(P, N3, F)[2].sum())
    open(path, "wb").write(bytes(b))
    print(f"[normal_fix] {h}: {int(bad.sum())} vertex normals turned to their faces' facing; flipped corners {before} -> {after}")


if __name__ == "__main__":
    args = sys.argv[1:]
    if not args or args[0] not in ("--check", "--fix"):
        print(__doc__ or "usage: normal_fix.py --check [hero ...] | --fix hero ..."); sys.exit(2)
    heroes = args[1:] or sorted(f[8:-7] for f in os.listdir(DIR) if f.startswith("SB_Hero_") and f.endswith("_HD.glb"))
    if args[0] == "--fix":
        for h in heroes:
            fix(h)
    else:
        rows = check(heroes)
        rows.sort(key=lambda r: -r[1])
        for h, c, t, w in rows:
            print(f"{h:12s} {c:5d} corners {t:5d} tris  {w}")
        print(f"SUMMARY {sum(1 for r in rows if r[1] > 0)}/{len(rows)} heroes with flipped vertex normals")
