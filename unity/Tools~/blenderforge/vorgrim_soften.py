"""Vorgrim's back: make what is left of his old fused cape bend like skin instead of fanning out as plates.
(Lead review of build 49161958166, roll frames 1-2: dark spiky plates on his back, springs on or off.)

cape_swap.mjs folds the old cape away by moving each corner onto its nearest join point. Corners of one triangle land
on join points up to 70 cm apart on different bones, so flat triangles stay spread across his back; in the roll those
bones move apart and the triangles fan out as plates. Dropping them is no answer: that cloth is his only surface at
the collar, the shoulders and the hip, so every drop opens a see-through hole or slot (vorgrim_backfill.py, rejected
by two reviewers on 2026-12-13, L307).

So nothing is removed and nothing moves at rest: every old-cape triangle that stretches more than STRETCH in some frame
of some clip is split in place (a centre point, then longest-inner-edge bisection to MAXLEN). Its own corners keep
their positions, UVs and skin weights, so its seams with the body stay closed. The new inner points get skin weights
solved harmonically from those corners: a point inside a 70 cm plate follows the blend of the bones around it, like
skin, instead of riding a straight chord between two far-apart bones. UVs are interpolated, so the paint is unchanged.
Run after cape_swap.mjs (uses its mask).

usage: vorgrim_soften.py SRC DST MASK_JSON CLIPS_GLB [MAXLEN_M=0.05] [STRETCH_M=0.01]
"""
import heapq, json, sys
import numpy as np
import scipy.sparse as sp, scipy.sparse.linalg as spl
import glb_io as G


def main(src, dst, mask_path, clips_path, maxlen=0.05, stretch=0.01):
    h = G.Hero(src); j, b = G.load(src)
    V, N, UV, F = h.V.astype(float), h.N.astype(float), h.UV.astype(float), h.F.copy()
    nv, nj = len(V), len(h.jnames)
    mask = np.array(json.load(open(mask_path))); inm = np.zeros(nv, bool); inm[mask[mask < nv]] = True
    # old-cape triangles and how far each stretches over every clip (9 frames a clip)
    cand = np.where(inm[F].all(1))[0]; Fc = F[cand]; C = G.Clips(clips_path)
    def el(X): return np.stack([np.linalg.norm(X[Fc[:, a]] - X[Fc[:, c]], axis=1) for a, c in ((0, 1), (1, 2), (2, 0))], 1)
    L0 = el(V); g = np.zeros(len(cand))
    for n in [c for c in C.clips if isinstance(c, str)]:
        for u in np.linspace(0, 1, 9):
            X, _ = h.skin(C.local_pose(h, n, u)); g = np.maximum(g, (el(X) - L0).max(1))
    soft = cand[g > stretch]
    # weld positions into nodes (the soup has a vertex per triangle corner)
    _, node = np.unique(np.round(V / 2e-4).astype(np.int64), axis=0, return_inverse=True); node = node.ravel()
    nn0 = int(node.max()) + 1
    Wd = np.zeros((nv, nj)); np.put_along_axis(Wd, h.J.astype(int), h.W, 1)
    P = [None] * nn0; NW = np.zeros((nn0, nj)); cnt = np.zeros(nn0)
    for t in soft:
        for v in F[t]: P[node[v]] = V[v]; NW[node[v]] += Wd[v]; cnt[node[v]] += 1
    NW[cnt > 0] /= cnt[cnt > 0, None]
    # pieces: [nodes(3), uvs(3), source vertex or -1 (3)]; start with a centre point in every soft triangle
    tris = []
    for t in soft:
        a, c, d = F[t]; m = len(P); P.append(V[[a, c, d]].mean(0))
        um = UV[[a, c, d]].mean(0); ns = [node[a], node[c], node[d]]; us = [UV[a], UV[c], UV[d]]; ss = [a, c, d]
        for k in range(3):
            k2 = (k + 1) % 3
            tris.append([[ns[k], ns[k2], m], [us[k], us[k2], um], [ss[k], ss[k2], -1]])
    users = {}
    def ek(p, q): return (min(p, q), max(p, q))
    def reg(t, add=True):
        f = tris[t][0]
        for k in range(3):
            e = ek(f[k], f[(k + 1) % 3]); s = users.setdefault(e, set())
            (s.add if add else s.discard)(t)
    for t in range(len(tris)): reg(t)
    def farea(t):
        f = tris[t][0]; return 0.5 * float(np.linalg.norm(np.cross(P[f[1]] - P[f[0]], P[f[2]] - P[f[0]])))
    def inner(e): u = users.get(e, ()); return len(u) == 2 and all(farea(t) > 2e-6 for t in u)
    heap = []
    def push(t):
        f = tris[t][0]
        for k in range(3):
            e = ek(f[k], f[(k + 1) % 3]); L = float(np.linalg.norm(P[e[0]] - P[e[1]]))
            if L > maxlen and inner(e): heapq.heappush(heap, (-L, e))
    for t in range(len(tris)): push(t)
    while heap:
        _, e = heapq.heappop(heap)
        if not inner(e): continue
        m = len(P); P.append(0.5 * (P[e[0]] + P[e[1]]))
        for t in list(users.pop(e)):
            ns, us, ss = tris[t]; k = next(k for k in range(3) if {ns[k], ns[(k + 1) % 3]} == set(e))
            k2, k3 = (k + 1) % 3, (k + 2) % 3; um = 0.5 * (us[k] + us[k2])
            reg(t, False)
            tris[t] = [[ns[k], m, ns[k3]], [us[k], um, us[k3]], [ss[k], -1, ss[k3]]]
            t2 = len(tris); tris.append([[m, ns[k2], ns[k3]], [um, us[k2], us[k3]], [-1, ss[k2], ss[k3]]])
            reg(t); reg(t2); push(t); push(t2)
    P = np.array([np.zeros(3) if x is None else x for x in P]); nn = len(P)
    # harmonic skin weights for the new points, the old corners fixed
    free = np.arange(nn0, nn); idx = -np.ones(nn, int); idx[free] = np.arange(len(free))
    E = {ek(f[0][k], f[0][(k + 1) % 3]) for f in tris for k in range(3)}
    rows, cols, vals = [], [], []; rhs = np.zeros((len(free), nj))
    for a, c in E:
        for p, q in ((a, c), (c, a)):
            if idx[p] < 0: continue
            rows.append(idx[p]); cols.append(idx[p]); vals.append(1.0)
            if idx[q] >= 0: rows.append(idx[p]); cols.append(idx[q]); vals.append(-1.0)
            else: rhs[idx[p]] += NW[q]
    FW = spl.splu(sp.csr_matrix((vals, (rows, cols)), shape=(len(free), len(free))).tocsc()).solve(rhs)
    # soup vertices: the old corners copy their own vertex (weights, so seams stay closed); new points get FW
    ns = np.array([f[0] for f in tris]); us = np.array([f[1] for f in tris]); ss = np.array([f[2] for f in tris])
    fn = np.cross(P[ns[:, 1]] - P[ns[:, 0]], P[ns[:, 2]] - P[ns[:, 0]])
    fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    nc = ns.size; Vn = P[ns.ravel()]; UVn = us.reshape(-1, 2); Nn = np.repeat(fn, 3, 0)   # flat, like his soup (L307)
    Jn = np.zeros((nc, 4), h.J.dtype); Wn = np.zeros((nc, 4))
    for i, (n_, s_) in enumerate(zip(ns.ravel(), ss.ravel())):
        if s_ >= 0: Jn[i] = h.J[s_]; Wn[i] = h.W[s_]; Vn[i] = V[s_]; continue
        w = np.clip(FW[idx[n_]], 0, None); top = np.argsort(-w)[:4]; Jn[i] = top; Wn[i] = w[top] / w[top].sum()
    keep = np.ones(len(F), bool); keep[soft] = False
    V2 = np.vstack([V, Vn]); N2 = np.vstack([N, Nn]); UV2 = np.vstack([UV, UVn]); J2 = np.vstack([h.J, Jn]); W2 = np.vstack([h.W, Wn])
    F2 = np.vstack([F[keep], nv + np.arange(nc).reshape(-1, 3)])
    G.save(dst, j, G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2))
    print(f"[soften] {len(soft)} of {len(cand)} old-cape triangles stretch over {stretch * 100:.0f} cm; split into "
          f"{len(tris)} pieces ({len(free)} new points); triangles {len(F)} -> {len(F2)}")


if __name__ == "__main__":
    a = sys.argv[1:]
    main(a[0], a[1], a[2], a[3], *(float(x) for x in a[4:6]))
