"""Smooth the shading normals of chosen pieces of a shipped HD hero GLB (positions, weights and UVs untouched).

Kit and image-to-3D armour often has lumpy, faceted normals: under a crisp metal highlight (the character shader's
painted metal lobe) they break into jagged "torn foil" shapes (L247, Aurelia's cuirass). For each selected piece
(a position-welded island: --piece BONE_REGEX:MINFACES:MAXFACES, any number) the normal of every vertex becomes the
area-weighted average of the face normals around its welded position, then ITER rounds of neighbour averaging over
the welded edges. Creases stay: only faces/neighbours within CREASE degrees of the vertex's own normal count.

usage: py smooth_normals.py SRC.glb DST.glb --piece "^spine_01$:1800:1900" [--iter 2] [--crease 50]
"""
import argparse, re, numpy as np
import glb_io as G


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--piece", action="append", default=[])
    ap.add_argument("--iter", type=int, default=2); ap.add_argument("--crease", type=float, default=50)
    a = ap.parse_args()
    specs = [(re.compile(p.split(":")[0]), int(p.split(":")[1]), int(p.split(":")[2])) for p in a.piece]
    h = G.Hero(a.src); V, F = h.V, h.F
    j, binb = G.load(a.src); binb = bytearray(binb)
    prim = max((p for m in j["meshes"] for p in m["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
    na = prim["attributes"]["NORMAL"]; N0 = G.acc(j, bytes(binb), na).astype(float)
    wid = G.weld(V); lab = G.components(F, wid); dom = h.J[np.arange(len(V)), h.W.argmax(1)]
    cosc = np.cos(np.radians(a.crease))
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])          # area-weighted face normals
    N = N0.copy(); touched = np.zeros(len(V), bool)
    for c in np.unique(lab):
        sel = np.nonzero(lab == c)[0]; vs = np.unique(F[sel]); jn = h.jnames[np.bincount(dom[vs]).argmax()]
        if not any(rx.search(jn) and lo <= len(sel) <= hi for rx, lo, hi in specs): continue
        # faces around each welded position
        around = {}
        for f in sel:
            for v in F[f]: around.setdefault(wid[v], []).append(f)
        n1 = {}
        for v in vs:
            own = N0[v] / max(np.linalg.norm(N0[v]), 1e-9); fs = np.array(around[wid[v]])
            u = fn[fs] / np.maximum(np.linalg.norm(fn[fs], axis=1, keepdims=True), 1e-12)
            keep = u @ own > cosc
            s = fn[fs][keep].sum(0) if keep.any() else own
            n1[v] = s / max(np.linalg.norm(s), 1e-12)
        # neighbours over welded edges (same piece), crease-guarded averaging
        nb = {v: set() for v in vs}; byw = {}
        for v in vs: byw.setdefault(wid[v], []).append(v)
        for f in sel:
            for x in range(3):
                p, q = F[f][x], F[f][(x + 1) % 3]
                for pp in byw[wid[p]]:
                    nb[pp].update(byw[wid[q]])
                for qq in byw[wid[q]]:
                    nb[qq].update(byw[wid[p]])
        for _ in range(a.iter):
            n2 = {}
            for v in vs:
                acc_ = n1[v].copy()
                for w in nb[v]:
                    if n1[w] @ n1[v] > cosc: acc_ += n1[w]
                n2[v] = acc_ / max(np.linalg.norm(acc_), 1e-12)
            n1 = n2
        for v in vs: N[v] = n1[v]
        touched[vs] = True
        print(f"{jn:12s} faces {len(sel):5d} vertices {len(vs):5d}: mean turn {np.degrees(np.arccos(np.clip((N[vs] * N0[vs]).sum(1) / np.linalg.norm(N0[vs], axis=1), -1, 1))).mean():.1f} deg")
    G.write_acc(binb, j, na, N)
    G.save(a.dst, j, binb)
    print(f"{touched.sum()} vertices smoothed -> {a.dst}")


if __name__ == "__main__":
    main()
