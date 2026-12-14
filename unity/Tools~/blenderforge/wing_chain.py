"""wing_chain.py - give rigid wing sheets spring chains (soft wings, sb_35..39).

    python wing_chain.py SRC.glb DST.glb [--bone spine_03] [--bones 3] [--root 0.12] [--min-verts 60]

Aveline v3 (2026-12-13): her four wing sheets were bound 100% to spine_03 and moved as one plate with the back. Each sheet
(a connected piece, or its two-sided copy, whose vertices are all 100% on --bone and that reaches out of the body) gets a chain sb_<35+i>_0..N:
the root at the sheet's point nearest the bone, the tip at its farthest point, N equal bones along that line (globals
unrotated, as physics_rig). Vertices take spine_03 up to --root of the way out (the hinge stays put), then share
linearly between the two nearest bones, so the membrane bends smoothly. The node layout follows cape_sheet.py.
"""
import sys, os, argparse, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def quat_of(R):
    w = math.sqrt(max(0.0, 1 + R[0, 0] + R[1, 1] + R[2, 2])) / 2
    return [(R[2, 1] - R[1, 2]) / (4 * w), (R[0, 2] - R[2, 0]) / (4 * w), (R[1, 0] - R[0, 1]) / (4 * w), w]


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--bone", default="spine_03"); ap.add_argument("--bones", type=int, default=3)
    ap.add_argument("--root", type=float, default=0.12); ap.add_argument("--min-verts", type=int, default=60)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    bi = h.jnames.index(a.bone); bnode = h.joints[bi]
    full = ((h.J == bi) & (h.W > 0.99)).any(1)
    wid = G.weld(h.V); comp = G.components(h.F, wid)
    Gl = h.globals_(h.rest); bp = Gl[bnode][:3, 3]
    vcomp = np.full(len(h.V), -1); vcomp[h.F.ravel()] = np.repeat(comp, 3)
    sheets = []
    for c in np.unique(comp):
        vs = np.unique(h.F[comp == c].ravel())
        if len(vs) < a.min_verts or not full[vs].all(): continue
        d = np.linalg.norm(h.V[vs] - bp, axis=1)
        if d.max() < 0.25: continue
        sheets.append(vs)
    if not sheets: sys.exit("no rigid sheets on " + a.bone)
    # two-sided sheets are two pieces (front and back copy): pieces whose centres lie within 3 cm share one chain
    merged = []
    for vs in sheets:
        c = h.V[vs].mean(0)
        for m in merged:
            if np.linalg.norm(h.V[m[0]].mean(0) - c) < 0.03: m.append(vs); break
        else: merged.append([vs])
    sheets = [np.concatenate(m) for m in merged]
    used = {int(n.get("name", "")[3:].split("_")[0]) for n in j["nodes"] if n.get("name", "").startswith("sb_3") and n["name"][3:].split("_")[0].isdigit()}
    k0 = 35 + sum(1 for u in used if 35 <= u < 40)
    Rb = Gl[bnode][:3, :3] / np.linalg.norm(Gl[bnode][:3, :3], axis=0)
    joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM)
    NJ, NW = h.J.copy(), h.W.copy()
    for s, vs in enumerate(sheets):
        P = h.V[vs]; d = np.linalg.norm(P - bp, axis=1)
        root = P[d.argmin()]; tip = P[np.linalg.norm(P - root, axis=1).argmax()]
        L = np.linalg.norm(tip - root); ax = (tip - root) / L
        pts = [root + ax * L * q / a.bones for q in range(a.bones + 1)]
        jid, prev = [], None
        for q, p in enumerate(pts):
            node = {"name": f"sb_{k0 + s}_{q}"}
            if q == 0:
                node["translation"] = [float(x) for x in (np.linalg.inv(Gl[bnode]) @ np.r_[p, 1])[:3]]
                node["rotation"] = [float(x) for x in quat_of(Rb.T)]
            else: node["translation"] = [float(x) for x in p - pts[q - 1]]
            j["nodes"].append(node); ni = len(j["nodes"]) - 1
            (j["nodes"][bnode] if q == 0 else j["nodes"][prev]).setdefault("children", []).append(ni)
            if q < a.bones:
                joints.append(ni); M = np.eye(4); M[:3, 3] = p; ibm.append(np.linalg.inv(M)); jid.append(len(joints) - 1)
            prev = ni
        t = np.clip((P - root) @ ax / L, 0, 1)
        for v, tv in zip(vs, t):
            NJ[v] = 0; NW[v] = 0
            if tv < a.root: NJ[v, 0] = bi; NW[v, 0] = 1; continue
            c = tv * a.bones - 0.5; b0 = int(np.clip(np.floor(c), 0, a.bones - 1)); b1 = min(b0 + 1, a.bones - 1)
            f = float(np.clip(c - b0, 0, 1)) if c >= 0 else 0.0
            # the hinge row eases off the back bone over the next tenth, so the root doesn't crease
            e = float(np.clip((tv - a.root) / 0.1, 0, 1))
            ws = [(jid[b0], (1 - f) * e), (jid[b1], f * e), (bi, 1 - e)]
            acc = {}
            for k, w in ws: acc[k] = acc.get(k, 0) + w
            top = sorted(acc.items(), key=lambda x: -x[1])[:4]; tot = sum(w for _, w in top)
            for i, (k, w) in enumerate(top): NJ[v, i] = k; NW[v, i] = w / tot
        print(f"wing sheet {s}: {len(vs)} verts -> sb_{k0 + s}_0..{a.bones}, {L * 100:.0f} cm")
    j["skins"][0]["joints"] = joints
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    def add(arr, ctype, typ):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}); binb.extend(arr.tobytes())
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ})
        return len(j["accessors"]) - 1
    at["JOINTS_0"] = add(NJ.astype(np.uint8), 5121, "VEC4")
    at["WEIGHTS_0"] = add(NW.astype(np.float32), 5126, "VEC4")
    j["skins"][0]["inverseBindMatrices"] = add(np.array(ibm).transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    j["buffers"][0]["byteLength"] = len(binb)
    G.save(a.dst, j, binb)


if __name__ == "__main__":
    main()
