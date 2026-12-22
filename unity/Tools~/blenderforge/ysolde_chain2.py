"""ysolde_chain2.py - Ysolde's second whip chain, from the LEFT handle's ring (her portrait has a chain on both handles).

    python ysolde_chain2.py SRC.glb DST.glb [--bones 7] [--length 0.7] [--dir X,Y,Z] [--albedo A.jpg]

Gear physics, 2026-12-21. SRC is the shipped hero (sb_64 on the right handle, face shapes). Adds sb_65_0..N-1 and the tip sb_65_N
under hand_l, a straight chain of the same links as ysolde_chain.py. A straight rest works in every clip without keying the
left hand: --dir (hand_l's own frame) is the direction that keeps "straight down" inside the spring's 75-degree limit in every
frame of every standing clip (measured over all 16 clips; the default). Shorter than the right chain, so it stays off the floor
when she stands. Two chains must fit a Rare hero's 15,000 triangles, so the right chain's links are drawn again too: the same
bones and path, with bigger, simpler links (36 triangles each instead of 48, 6 cm instead of 4.8), closer to the portrait's
chunky chain. The old links' vertices go, so the face shapes' sparse indices are mapped to the new order.
Run `node repack-glb.mjs` after it."""
import sys, os, json, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402
import ysolde_chain as YC  # noqa: E402

YC.A_HALF, YC.B_HALF, YC.WIRE, YC.SEG, YC.SID = 0.030, 0.0175, 0.0065, 6, 3
A_HALF, PITCH = YC.A_HALF, 2 * (YC.A_HALF - YC.WIRE)


def smooth(P, n=40):
    """Catmull-Rom through the bones' bind positions: the path the first chain was laid along."""
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); t = np.linspace(0, 1, n, endpoint=False)[:, None]; out = []
    for a, b, c, d in zip(Q, Q[1:], Q[2:], Q[3:]): out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return np.vstack(out + [P[-1:]])


def lay(P, j0, base):
    """Links along the polyline P (bones at its nodes, equal spans): verts, normals, joints, triangles."""
    C = smooth(np.asarray(P)); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; L = s[-1]
    at = lambda x: np.array([np.interp(x, s, C[:, i]) for i in range(3)])
    knots = np.array([s[np.argmin(np.linalg.norm(C - p, axis=1))] for p in P]); V, N, J, F = [], [], [], []
    for i in range(int((L - 2 * A_HALF) // PITCH) + 1):
        c = A_HALF + i * PITCH; t = at(c + 0.01) - at(c - 0.01); t /= np.linalg.norm(t)
        e1 = np.cross(t, [0, 1.0, 0]); e1 = e1 if np.linalg.norm(e1) > 1e-3 else np.cross(t, [0, 0, 1.0]); e1 /= np.linalg.norm(e1)
        v, n, q = YC.link(at(c), t, e1 if i % 2 == 0 else np.cross(t, e1)); off = base + i * len(v)
        V.append(v); N.append(n); J.append(np.full(len(v), j0 + min(len(P) - 2, int(np.searchsorted(knots, c, "right")) - 1)))
        F += [(off + a, off + b, off + d) for a, b, d, _ in q] + [(off + a, off + d, off + e) for a, _, d, e in q]
    return np.vstack(V), np.vstack(N), np.concatenate(J), np.array(F), L


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--bones", type=int, default=7); ap.add_argument("--length", type=float, default=0.7)
    ap.add_argument("--dir", default="0.458,0.285,-0.842"); ap.add_argument("--albedo", default="")
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    if any(n.get("name", "").startswith("sb_65_") for n in j["nodes"]): sys.exit("already has sb_65")
    _, Gl = h.skin()
    _, ring, _, ringv = YC.handle(h, G.components(h.F, G.weld(h.V)), "hand_l")
    hand = h.names.index("hand_l"); Gh = Gl[hand]; sc = np.linalg.norm(Gh[:3, :3], axis=0); Rb = Gh[:3, :3] / sc
    d = np.array([float(x) for x in a.dir.split(",")]); d = Rb @ (d / np.linalg.norm(d))
    nb = a.bones; bl = a.length / nb; J = [ring + d * bl * k for k in range(nb + 1)]
    joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM); j0 = len(h.joints); idx = []
    q = G.mat_rot(np.r_[np.c_[Rb.T, np.zeros(3)], [[0, 0, 0, 1]]])
    for k in range(nb + 1):
        node = {"name": f"sb_65_{k}"}
        if k == 0: node["translation"] = [float(x) for x in (np.linalg.inv(Gh) @ np.r_[J[0], 1])[:3]]; node["rotation"] = [float(x) for x in q]
        else: node["translation"] = [float(x) for x in J[k] - J[k - 1]]
        j["nodes"].append(node); idx.append(len(j["nodes"]) - 1)
        (j["nodes"][hand] if k == 0 else j["nodes"][idx[k - 1]]).setdefault("children", []).append(idx[-1])
        if k < nb: joints.append(idx[-1]); M = np.eye(4); M[:3, 3] = J[k]; ibm.append(np.linalg.inv(M))
    c64 = [i for i, n in enumerate(h.jnames) if n.startswith("sb_64_")]
    P64 = [Gl[h.names.index(f"sb_64_{k}")][:3, 3] for k in range(len(c64) + 1)]
    old = np.isin(h.J[:, 0], c64) & (h.W[:, 0] > 0.99); keepF = ~old[h.F].any(1); pool = h.UV[old]     # the old links' own iron texels
    if (old[h.F].any(1) != old[h.F].all(1)).any(): sys.exit("a triangle joins a link to the body")
    remap = np.cumsum(~old) - 1; base = int((~old).sum())
    if c64 != list(range(c64[0], c64[0] + len(c64))): sys.exit("sb_64 joints are not in a row")
    A = lay(P64, c64[0], base); B = lay(J, j0, base + len(A[0]))
    V = np.vstack([h.V[~old], A[0], B[0]]); NN = np.vstack([h.N[~old], A[1], B[1]]); F = np.vstack([remap[h.F[keepF]], A[3], B[3]]); nadd = len(V) - base
    UV = np.vstack([h.UV[~old], pool[np.arange(nadd) % len(pool)]])
    Jn = np.vstack([h.J[~old], np.c_[np.r_[A[2], B[2]], np.zeros((nadd, 3), int)]]); W = np.vstack([h.W[~old], np.c_[np.ones(nadd), np.zeros((nadd, 3))]])
    if Jn.max() > 255 or len(V) > 65535: sys.exit("over the 8-bit joint or 16-bit vertex limit")
    prim = next(m for m in j["meshes"] if "JOINTS_0" in m["primitives"][0]["attributes"])["primitives"][0]
    done = set()
    for t in prim.get("targets", []):
        for ai in t.values():
            if "bufferView" in j["accessors"][ai]: sys.exit("a face shape is not sparse: it would need padding")
            ac = j["accessors"][ai]; ac["count"] = len(V); sp = ac["sparse"]["indices"]; bv = j["bufferViews"][sp["bufferView"]]
            o = bv.get("byteOffset", 0) + sp.get("byteOffset", 0); dt = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32}[sp["componentType"]]
            ix = np.frombuffer(bytes(binb[o:o + ac["sparse"]["count"] * dt().nbytes]), dt)
            if old[ix].any(): sys.exit("a face shape moves a chain link")
            if (sp["bufferView"], sp.get("byteOffset", 0)) not in done: binb[o:o + ix.nbytes] = remap[ix].astype(dt).tobytes(); done.add((sp["bufferView"], sp.get("byteOffset", 0)))

    def add(arr, ct, typ, target=None, norm=False, mm=False, stride=0):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        bv = {"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}
        if target: bv["target"] = target
        if stride: bv["byteStride"] = stride
        j["bufferViews"].append(bv); binb.extend(arr.tobytes())
        ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": int(arr.size if typ == "SCALAR" else len(arr)), "type": typ}
        if norm: ac["normalized"] = True
        if mm: ac["min"], ac["max"] = [float(x) for x in arr.min(0)], [float(x) for x in arr.max(0)]
        j["accessors"].append(ac); return len(j["accessors"]) - 1
    N16 = np.zeros((len(V), 4), np.int16); N16[:, :3] = np.round(NN / np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9) * 32767)
    at = prim["attributes"]
    at["POSITION"] = add(V.astype(np.float32), 5126, "VEC3", 34962, mm=True); at["JOINTS_0"] = add(Jn.astype(np.uint8), 5121, "VEC4", 34962)
    at["WEIGHTS_0"] = add(W.astype(np.float32), 5126, "VEC4", 34962); at["NORMAL"] = add(N16, 5122, "VEC3", 34962, norm=True, stride=8)
    at["TEXCOORD_0"] = add(np.round(np.clip(UV, 0, 1) * 65535).astype(np.uint16), 5123, "VEC2", 34962, norm=True)
    prim["indices"] = add(F.astype(np.uint16).ravel(), 5123, "SCALAR", 34963)
    j["skins"][0]["joints"] = joints
    j["skins"][0]["inverseBindMatrices"] = add(np.array(ibm).transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    j["buffers"][0]["byteLength"] = len(binb); G.save(a.dst, j, binb)
    print(f"right chain: {len(A[3])} tris, {A[4]:.2f} m; left chain sb_65_0..{nb} on hand_l: {len(B[3])} tris, {B[4]:.2f} m, ring {np.round(ring, 3)}; total {len(F)} tris (was {len(h.F)})")


if __name__ == "__main__":
    main()
