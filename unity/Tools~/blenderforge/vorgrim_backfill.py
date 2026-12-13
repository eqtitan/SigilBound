"""Vorgrim's back: replace what is left of his old fused cape with a closed patch that bends like skin.
(Lead review of build 49161958166, roll frames 1-2: dark spiky plates on his back, springs on or off.)

cape_swap.mjs folds the old cape away by moving each corner onto its nearest join point. Corners of one triangle land
on different join points (up to 70 cm apart, on spine, arm, pelvis and leg bones), so about 1850 flat triangles stay
spread across his back (2.5 m2, folded over each other). In the roll those bones move apart and the triangles fan out
as plates. No per-corner snap fixes it (gear-physics tried along-the-cloth snapping: worse), and dropping them opens
the holes where that cloth was his only back surface (the collar, 6.5 m of open edge).

So: drop the triangles that still have area, then close every hole that opens with a patch: a fan from the hole's
centre, split until no inner edge is over MAXLEN, with inner corners placed and weighted harmonically from the rim
(the rim keeps the body's own positions and weights, so nothing opens). A patch spans a hole like a membrane and
follows the body like skin. Painted with the darkest old-cloth texel of its rim (the cape's dark cloth).
Run after cape_swap.mjs (uses its mask).

usage: vorgrim_backfill.py SRC DST MASK_JSON ALBEDO CLIPS_GLB [MAXLEN_M=0.05] [STRETCH_M=0.03] [COLLAR_M=0.10]
"""
import os, collections, heapq, json, sys
import numpy as np
import scipy.sparse as sp, scipy.sparse.linalg as spl
from PIL import Image
import glb_io as G


def main(src, dst, mask_path, albedo, clips_path, maxlen=0.05, stretch=0.03, collar=0.10):
    h = G.Hero(src); j, b = G.load(src)
    V, N, UV, F = h.V.astype(float), h.N.astype(float), h.UV.astype(float), h.F.copy()
    nv, nj = len(V), len(h.jnames)
    mask = np.array(json.load(open(mask_path))); inm = np.zeros(nv, bool); inm[mask[mask < nv]] = True
    area = 0.5 * np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1)
    # the old-cape triangles that stretch more than STRETCH in any frame of any clip (9 per clip): those are the plates.
    # The rest stay (the lace trim at the cape top, the cloth that ties his tail to his hip): dropping them all lost those
    # and left the tail looking cut off in the roll (reviewer, 2026-12-13)
    web = inm[F].all(1); C = G.Clips(clips_path); cand = np.where(web)[0]; Fc = F[cand]
    def el(X): return np.stack([np.linalg.norm(X[Fc[:, a]] - X[Fc[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1)
    L0 = el(V); g = np.zeros(len(cand))
    for n in [c for c in C.clips if isinstance(c, str)]:
        for u in np.linspace(0, 1, 9):
            X, _ = h.skin(C.local_pose(h, n, u)); g = np.maximum(g, (el(X) - L0).max(1))
    web[:] = False; web[cand[g > stretch]] = True
    # and the whole collar band (old cloth above the new cape's top less COLLAR): kept, its folded strips leave a
    # see-through slit under the cape top at rest; dropped and patched, the collar closes (2026-12-13)
    jn = np.array(h.jnames); dom = jn[h.J[np.arange(nv), h.W.argmax(1)]]
    top = V[np.char.startswith(dom.astype(str), "sb_2"), 1].max()
    web |= inm[F].all(1) & (V[F][:, :, 1].max(1) > top - collar)
    # plus the folded-flat old-cape triangles touching those (repeat until none): they show nothing, but their zero-length
    # edges would keep the collar 'closed' so no patch covers it, leaving a see-through slit under the cape top
    key0 = np.round(V / 2e-4).astype(np.int64); _, nd0 = np.unique(key0, axis=0, return_inverse=True); nd0 = nd0.ravel()
    flat = inm[F].all(1) & (area <= 1e-7) & ~web
    def edges(t): f = nd0[F[t]]; return {(min(f[k], f[(k + 1) % 3]), max(f[k], f[(k + 1) % 3])) for k in range(3)}
    while not os.environ.get('NOFLAT'):
        de = set().union(*(edges(t) for t in np.where(web)[0])); add = [t for t in np.where(flat)[0] if edges(t) & de]
        if not add: break
        web[add] = True; flat[add] = False
    keep = F[~web]
    key = np.round(V / 2e-4).astype(np.int64); _, node = np.unique(key, axis=0, return_inverse=True); node = node.ravel()
    nn0 = int(node.max()) + 1
    P = np.zeros((nn0, 3)); P[node] = V
    Wd = np.zeros((nv, nj)); np.put_along_axis(Wd, h.J.astype(int), h.W, 1)
    NW = np.zeros((nn0, nj)); body = np.zeros(nn0, bool)
    for i in np.unique(keep):   # a rim node takes the weights of the kept faces' corner there
        NW[node[i]] = Wd[i]; body[node[i]] = True
    img = np.asarray(Image.open(albedo).convert("L"), float); H_, W_ = img.shape
    def lum(uv): return img[int(np.clip(uv[1], 0, 1) * (H_ - 1)), int(np.clip(uv[0], 0, 1) * (W_ - 1))]

    def directed(faces):
        d = collections.Counter(); u = collections.Counter()
        for f in faces:
            for k in range(3):
                p, q = node[f[k]], node[f[(k + 1) % 3]]
                if p != q: d[(p, q)] += 1; u[(min(p, q), max(p, q))] += 1
        return d, u
    _, u0 = directed(F); dk, uk = directed(keep)
    opened = [(p, q) for (p, q), n in dk.items() if uk[(min(p, q), max(p, q))] == 1 and u0[(min(p, q), max(p, q))] > 1]
    # components of the opened rim
    adj = collections.defaultdict(set)
    for p, q in opened: adj[p].add(q); adj[q].add(p)
    comp = {}; ncomp = 0
    for s in adj:
        if s in comp: continue
        st = [s]
        while st:
            x = st.pop()
            if x in comp: continue
            comp[x] = ncomp; st += list(adj[x])
        ncomp += 1
    # paint: one texel, the darkest of the old cloth (the cape's black), so no patch shows a red or pale stripe
    oc = np.unique(F[web]); dark = UV[oc[np.argmin([lum(UV[v]) for v in oc])]]
    cuv = {c: dark for c in range(ncomp)}
    # fan from each hole's centre: the fill triangle uses the rim edge reversed (q, p) so the surface stays manifold
    Pl = list(P); centre = []
    for c in range(ncomp):
        ids = [x for x, cc in comp.items() if cc == c]; centre.append(len(Pl)); Pl.append(P[ids].mean(0))
    fill = [[q, p, centre[comp[p]]] for p, q in opened]
    fcomp = [comp[p] for p, q in opened]
    # split inner edges (both triangles in the fill) longer than maxlen, longest first
    users = collections.defaultdict(set)
    def ek(a, c): return (min(a, c), max(a, c))
    for t, f in enumerate(fill):
        for k in range(3): users[ek(f[k], f[(k + 1) % 3])].add(t)
    def farea(t): f = fill[t]; return 0.5 * float(np.linalg.norm(np.cross(Pl[f[1]] - Pl[f[0]], Pl[f[2]] - Pl[f[0]])))
    def inner(e):   # shared by two fill triangles, neither a sliver (splitting a flat one never shortens its spoke)
        u = users.get(e, ()); return len(u) == 2 and all(farea(t) > 2e-6 for t in u)
    heap = []
    def push(t):
        f = fill[t]
        for k in range(3):
            e = ek(f[k], f[(k + 1) % 3]); L = float(np.linalg.norm(Pl[e[0]] - Pl[e[1]]))
            if L > maxlen and inner(e): heapq.heappush(heap, (-L, e))
    for t in range(len(fill)): push(t)
    while heap:
        _, e = heapq.heappop(heap)
        if not inner(e): continue
        m = len(Pl); Pl.append(0.5 * (Pl[e[0]] + Pl[e[1]])); ts = list(users.pop(e))
        for t in ts:
            f = fill[t]; k = next(k for k in range(3) if {f[k], f[(k + 1) % 3]} == set(e))
            a, c, o = f[k], f[(k + 1) % 3], f[(k + 2) % 3]
            users[ek(c, o)].discard(t)
            fill[t] = [a, m, o]; t2 = len(fill); fill.append([m, c, o]); fcomp.append(fcomp[t])
            for tt in (t, t2):
                for kk in range(3): users[ek(fill[tt][kk], fill[tt][(kk + 1) % 3])].add(tt)
            push(t); push(t2)
    Pl = np.array(Pl); fill = np.array(fill); nn = len(Pl)
    # harmonic positions and weights for the inner nodes (rim fixed)
    free = np.unique(fill[fill >= nn0]); idx = -np.ones(nn, int); idx[free] = np.arange(len(free))
    E = {ek(f[k], f[(k + 1) % 3]) for f in fill for k in range(3)}
    rows, cols, vals = [], [], []
    rhsP = np.zeros((len(free), 3)); rhsW = np.zeros((len(free), nj))
    for a, c in E:
        for p, q in ((a, c), (c, a)):
            if idx[p] < 0: continue
            rows.append(idx[p]); cols.append(idx[p]); vals.append(1.0)
            if idx[q] >= 0: rows.append(idx[p]); cols.append(idx[q]); vals.append(-1.0)
            else: rhsP[idx[p]] += Pl[q]; rhsW[idx[p]] += NW[q]
    lu = spl.splu(sp.csr_matrix((vals, (rows, cols)), shape=(len(free), len(free))).tocsc())
    Pl[free] = lu.solve(rhsP); FW = lu.solve(rhsW)
    # PRESWAP (the model before cape_swap): lay each inner point on the old cloth's own rest surface where that is
    # within SNAP, and take its paint from there (the collar trim, the cloth between cape and torso), instead of a
    # flat membrane that leaves slots and a black collar (gear tour on 61055d32, 2026-12-13)
    nuv = {}
    if os.environ.get('PRESWAP'):
        from scipy.spatial import cKDTree
        pre = G.Hero(os.environ['PRESWAP']); pm = np.zeros(len(pre.V), bool); pm[mask[mask < len(pre.V)]] = True
        pf = pre.F[pm[pre.F].all(1)]; snap = float(os.environ.get('SNAP', '0.08'))
        bc = np.array([(a_ / 6, b_ / 6, 1 - a_ / 6 - b_ / 6) for a_ in range(7) for b_ in range(7 - a_)])
        sp_ = np.einsum('kc,tcd->tkd', bc, pre.V[pf]).reshape(-1, 3); su = np.einsum('kc,tcd->tkd', bc, pre.UV[pf]).reshape(-1, 2)
        d, ii = cKDTree(sp_).query(Pl[free]); ok = d < snap
        Pl[free[ok]] = sp_[ii[ok]]
        if os.environ.get("PRESWAP_UV"):
            for n_, u_ in zip(free[ok], su[ii[ok]]): nuv[n_] = u_
        print(f"[backfill] {int(ok.sum())} of {len(free)} inner points laid on the old cloth's rest surface")
    # soup vertices for the fill
    fn = np.cross(Pl[fill[:, 1]] - Pl[fill[:, 0]], Pl[fill[:, 2]] - Pl[fill[:, 0]])
    corners = fill.ravel(); k4 = np.zeros((len(corners), 4), int); w4 = np.zeros((len(corners), 4))
    for i, n_ in enumerate(corners):
        w = NW[n_] if n_ < nn0 else np.clip(FW[idx[n_]], 0, None)
        top = np.argsort(-w)[:4]; ww = w[top]; k4[i] = top; w4[i] = ww / ww.sum()
    uvf = np.array([nuv[n_] if n_ in nuv else cuv.get(c, UV[0]) for n_, c in zip(corners, np.repeat(fcomp, 3))])
    # two-sided: the rim of a hole can face either way (the fused cloth was folded), and his shader culls back faces,
    # so each patch triangle gets a reversed twin (its own corners, normals flipped) and never shows as a see-through gap
    nc = len(corners); tri = np.arange(nc).reshape(-1, 3)
    # flat normals, like the rest of his soup: prepare-models welds (and builds a LOD1 for) a hero only when 90% of its
    # corners carry their triangle's own normal (weld-hd.mjs SOUP_SHARE); smooth patch normals pushed him under it
    fnu = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12); flatN = np.repeat(fnu, 3, 0)
    V2 = np.vstack([V, Pl[corners], Pl[corners]]); N2 = np.vstack([N, flatN, -flatN])
    UV2 = np.vstack([UV, uvf, uvf]); J2 = np.vstack([h.J, k4, k4]); W2 = np.vstack([h.W, w4, w4])
    F2 = np.vstack([keep, nv + tri, nv + nc + tri[:, ::-1]])
    # unused vertices of the dropped triangles are left in place (unreferenced); compress-hd prunes nothing here
    nb = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2)
    G.save(dst, j, nb)
    print(f"[backfill] dropped {int(web.sum())} web triangles, {len(opened)} rim edges in {ncomp} holes, "
          f"filled with {len(fill)} triangles ({len(free)} inner corners); triangles {len(F)} -> {len(F2)}")


if __name__ == "__main__":
    a = sys.argv[1:]
    main(a[0], a[1], a[2], a[3], a[4], *(float(x) for x in a[5:8]))
