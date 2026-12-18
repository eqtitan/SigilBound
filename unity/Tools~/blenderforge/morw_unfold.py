"""Morwenna's right-shoulder oval (L371): un-fold the flap folded under her shoulder skin, keeping the surface closed.

    python morw_unfold.py SRC_HD.glb DST_HD.glb [--bones upperarm_r,clavicle_r] [--rings 1] [--step 0.25]

The image-to-3D surface folds over itself at the front of her right shoulder (a Z-fold): a connected flap of ~12 faces
lies 0.1-4 mm under the skin, wound against its own vertex normals, joined on every edge to skin faces pointing the
opposite way. Deleting the flap opens holes (it is part of the closed skin). This relaxes the flap's vertices and one
ring around them (Laplacian steps, everything else fixed) until every face touching them is wound with the outward
normals, then re-derives those vertices' normals. Faces, vertex count, UVs and weights are unchanged (her face-shape
morphs index the vertex list); welded seam copies move together."""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--bones", default="upperarm_r,clavicle_r"); ap.add_argument("--rings", type=int, default=1)
    ap.add_argument("--step", type=float, default=0.25); a = ap.parse_args()
    h = G.Hero(a.src); j, b = G.load(a.src); V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F
    dom = np.array([h.jnames[J[i][np.argmax(W[i])]] for i in range(len(V))])
    region = np.isin(dom[F], a.bones.split(",")).sum(1) >= 2
    wid = G.weld(V); nw = wid.max() + 1; Fw = wid[F]
    P0 = np.zeros((nw, 3)); np.add.at(P0, wid, V); P0 /= np.bincount(wid)[:, None]
    Nw = np.zeros((nw, 3)); np.add.at(Nw, wid, N); Nw /= np.maximum(np.linalg.norm(Nw, axis=1), 1e-12)[:, None]

    def dots(P):
        fn = np.cross(P[Fw[:, 1]] - P[Fw[:, 0]], P[Fw[:, 2]] - P[Fw[:, 0]])
        fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
        return np.einsum("fkc,fc->fk", Nw[Fw], fn).mean(1)

    d0 = dots(P0); flap = np.where(region & (d0 < -0.3))[0]
    nb = [set() for _ in range(nw)]
    for f in Fw:
        for x in range(3): nb[f[x]].add(f[(x + 1) % 3]); nb[f[x]].add(f[(x + 2) % 3])
    mv = set(Fw[flap].ravel())
    for _ in range(a.rings): mv |= set().union(*[nb[v] for v in mv])
    mv = sorted(mv); near = np.isin(Fw, mv).any(1); P = P0.copy()
    for it in range(400):
        if (dots(P)[near] > 0).all(): break
        P2 = P.copy()
        for v in mv: P2[v] = P[v] + a.step * (P[list(nb[v])].mean(0) - P[v])
        P = P2
    d = dots(P); mvd = np.linalg.norm(P - P0, axis=1)
    print(f"[unfold] flap {len(flap)} faces; {len(mv)} welded vertices relaxed in {it} steps; faces touching them still "
          f"flipped: {(d[near] <= 0).sum()}; region flipped {(region & (d0 < 0)).sum()} -> {(region & (d < 0)).sum()}; "
          f"moved max {mvd.max() * 1000:.1f} mm, mean {mvd[mv].mean() * 1000:.1f} mm")
    if (d[near] <= 0).any(): sys.exit("[unfold] not clean, nothing written")
    V2 = P[wid]
    fn = np.cross(P[Fw[:, 1]] - P[Fw[:, 0]], P[Fw[:, 2]] - P[Fw[:, 0]]); acc = np.zeros((nw, 3))
    for k in range(3): np.add.at(acc, Fw[:, k], fn)
    ids = np.isin(wid, mv); N2 = N.copy(); n2 = acc[wid[ids]]; N2[ids] = n2 / np.maximum(np.linalg.norm(n2, axis=1), 1e-12)[:, None]
    G.save(a.dst, j, G.set_geometry(j, b, V2, N2, UV, J, W, F))
    print(f"[unfold] {a.dst}: {len(V2)} vertices, {len(F)} faces (unchanged)")


if __name__ == "__main__":
    main()
