"""beard_seat.py - seat a strand beard on the jaw (Ulfgar: the beard hung like a bib off his jaw, owner 2026-12-22 "fix beard first").

Ulfgar's beard is a fan of thin strands (each its own piece, 100% Head) running from the side of the jaw down and in to the chin.
In the rest pose their upper ends stood 1-4 cm off the skin and past the cheeks, so the top read as a straight hard edge with
dark jaw above it. This tool:
  1. finds the strands (light pieces in the lower face, --y0..--y1, under 100 triangles) and the face skin (big Head pieces
     round the mouth),
  2. moves every strand vertex above the chin along the skin's normal onto the skin, --thick-top off it at the top edge growing to --thick-chin at the
     chin; below the chin the pull fades out over --fade so the part hanging over the chest keeps its shape,
  3. paints the skin under the beard and up the cheeks to the helm's cheek plates in the strands' own colour (soft top edge,
     lips kept), on texels no other piece uses.
Strand normals are recomputed. Run face-rig.mjs afterwards (the morphs are rebuilt for the new surface) and compress-textures for the albedo.
Usage: python beard_seat.py ../models/heroes_hd/SB_Hero_ulfgar_HD [--mouth 0,1.6165 --mouth-w 0.06 --chin 1.57]
"""
import argparse
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import glb_io as G


def pieces(V, F):
    q = np.round(V / 0.0005).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel()
    n = wid.max() + 1; Fw = wid[F]; e = np.concatenate([Fw[:, [0, 1]], Fw[:, [1, 2]], Fw[:, [2, 0]]])
    _, lab = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(n, n)), directed=False)
    return lab[Fw[:, 0]]


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def main():
    p = argparse.ArgumentParser(); p.add_argument("prefix")
    p.add_argument("--mouth", default="0,1.6165"); p.add_argument("--mouth-w", type=float, default=0.06); p.add_argument("--chin", type=float, default=1.57)
    p.add_argument("--y0", type=float, default=1.53); p.add_argument("--y1", type=float, default=1.66)
    p.add_argument("--thick-top", type=float, default=0.003); p.add_argument("--thick-chin", type=float, default=0.012); p.add_argument("--fade", type=float, default=0.03)
    p.add_argument("--cheek", type=float, default=1.672, help="height the painted beard reaches at the sides of the face")
    p.add_argument("--dry", action="store_true"); p.add_argument("--keep-brows", action="store_true", help="leave the brow colour alone")
    a = p.parse_args(); mx, my = map(float, a.mouth.split(","))
    glb = a.prefix + ".glb"; j, binb = G.load(glb); binb = bytearray(binb)
    H = G.Hero(glb); V = np.asarray(H.V, float); F = np.asarray(H.F); UV = np.asarray(H.UV, float)
    head = H.joints.index(H.names.index("Head")); dom = H.J[np.arange(len(V)), H.W.argmax(1)]
    alb = np.asarray(Image.open(a.prefix + "_albedo.jpg").convert("RGB"), float); th, tw = alb.shape[:2]
    fl = pieces(V, F); fuv = UV[F].mean(1); fc = V[F].mean(1)
    fcol = alb[np.clip((fuv[:, 1] % 1 * th).astype(int), 0, th - 1), np.clip((fuv[:, 0] % 1 * tw).astype(int), 0, tw - 1)].mean(1)
    beard, skin = [], []
    for c in np.unique(fl):
        m = fl == c; cen = fc[m].mean(0); vs = np.unique(F[m]); hd = (dom[vs] == head).mean()
        if m.sum() < 100 and fcol[m].mean() > 150 and a.y0 < cen[1] < a.y1 and abs(cen[0]) < 0.12 and cen[2] > 0.02 and hd > 0.9: beard.append(c)
        elif m.sum() > 200 and 1.55 < cen[1] < 1.75 and abs(cen[0]) < 0.05 and hd > 0.9: skin.append(c)
    bm, sm = np.isin(fl, beard), np.isin(fl, skin)
    print(f"strands {len(beard)} ({bm.sum()} triangles), skin pieces {len(skin)} ({sm.sum()} triangles)")
    # skin surface: dense samples with normals (outward: away from the head's centre line)
    St = F[sm]; A, B, C = V[St[:, 0]], V[St[:, 1]], V[St[:, 2]]; n = np.cross(B - A, C - A); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    r = np.random.default_rng(0); u = r.random((len(St), 24)); v = r.random((len(St), 24)); flip = u + v > 1; u[flip], v[flip] = 1 - u[flip], 1 - v[flip]
    pts = (A[:, None] + (B - A)[:, None] * u[..., None] + (C - A)[:, None] * v[..., None]).reshape(-1, 3); nrm = np.repeat(n, 24, 0)
    out = pts - np.array([mx, 0, -0.01]); out[:, 1] = 0   # from the head's vertical axis
    nrm[(nrm * out).sum(1) < 0] *= -1   # skin faces outward from the head axis
    tree = cKDTree(pts)
    bv = np.unique(F[bm]); P = V[bv]; _, k = tree.query(P); s, sn = pts[k], nrm[k]
    thick = a.thick_top + (a.thick_chin - a.thick_top) * (1 - smooth(a.chin, my, P[:, 1]))
    w = smooth(a.chin - a.fade, a.chin, P[:, 1])
    gap0 = np.linalg.norm(P - s, axis=1)
    # move along the skin's normal only (smoothed over 6 nearest samples), so the strands keep their spacing on the surface
    _, k6 = tree.query(P, 6); sn = nrm[k6].mean(1); sn /= np.linalg.norm(sn, axis=1, keepdims=True); s = pts[k6].mean(1)
    h0 = ((P - s) * sn).sum(1)
    Pn = P - sn * ((h0 - thick) * w)[:, None]
    _, k2 = tree.query(Pn); gap1 = np.linalg.norm(Pn - pts[k2], axis=1)
    top = P[:, 1] > my - 0.01
    print(f"strand verts {len(bv)}: gap to skin at the top edge {gap0[top].mean()*100:.1f} cm (max {gap0[top].max()*100:.1f}) -> {gap1[top].mean()*100:.1f} cm (max {gap1[top].max()*100:.1f});"
          f" widest |x| {np.abs(P[:,0]).max():.3f} -> {np.abs(Pn[:,0]).max():.3f}")
    # paint: skin texels below the beard line, lips kept, only texels no other piece covers
    beard_px = []
    for t in F[bm]:
        q = UV[t] % 1; c0 = (q.mean(0) * [tw, th]).astype(int); beard_px.append(alb[min(c0[1], th - 1), min(c0[0], tw - 1)])
    bcol = np.percentile(np.array(beard_px), 70, axis=0); print("beard colour", bcol.round(0))
    other = np.zeros((th, tw), bool); mask = np.zeros((th, tw)); pos = np.zeros((th, tw, 3))
    def raster(tris, fn):
        for t in tris:
            q = UV[t] % 1 * [tw, th]
            x0, y0 = np.floor(q.min(0)).astype(int); x1, y1 = np.ceil(q.max(0)).astype(int)
            xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, tw - 1) + 1) + .5, np.arange(max(y0, 0), min(y1, th - 1) + 1) + .5)
            den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
            if abs(den) < 1e-9 or xs.size == 0: continue
            l1 = ((q[1, 1] - q[2, 1]) * (xs - q[2, 0]) + (q[2, 0] - q[1, 0]) * (ys - q[2, 1])) / den
            l2 = ((q[2, 1] - q[0, 1]) * (xs - q[2, 0]) + (q[0, 0] - q[2, 0]) * (ys - q[2, 1])) / den; l3 = 1 - l1 - l2
            e = -0.6 / max(abs(den) ** 0.5, 1)   # half a texel of slack so edge texels are painted too
            ins = (l1 >= e) & (l2 >= e) & (l3 >= e)
            fn(xs[ins].astype(int), ys[ins].astype(int), np.stack([l1[ins], l2[ins], l3[ins]], 1), t)
    def mark_other(x, y, l, t): other[y, x] = True
    raster(F[~sm & ~bm], mark_other)
    hw = a.mouth_w / 2 + 0.006
    def beard_mask(pp):
        ax = np.abs(pp[:, 0] - mx)
        line = my + 0.004 + (a.cheek - my - 0.004) * smooth(0.028, 0.056, ax)     # beard line: just over the mouth corners, up the cheeks
        m = 1 - smooth(line - 0.005, line + 0.001, pp[:, 1])                     # soft top edge
        m[(ax < hw) & (np.abs(pp[:, 1] - my) < 0.007)] = 0                       # lips stay
        m[pp[:, 2] < -0.01] = 0                                                  # front of the head only
        return m
    # the face's texels are tiny islands (the whole face is ~1600 texels): paint whole triangles, by the mean of their corners and centre
    tm = np.stack([beard_mask(V[F[sm][:, i]]) for i in range(3)] + [beard_mask(V[F[sm]].mean(1))], 1).mean(1)
    # the upper lip under the nose was painted dark grey (old stubble): it reads as a dark patch above the moustache.
    # Grey (unsaturated, dark) skin triangles between the mouth and the nose take the moustache colour; pink skin stays.
    cen = V[F[sm]].mean(1); uvc = (UV[F[sm]] % 1).mean(1)
    tcol = alb[np.clip((uvc[:, 1] * th).astype(int), 0, th - 1), np.clip((uvc[:, 0] * tw).astype(int), 0, tw - 1)]
    grey = (tcol.max(1) - tcol.min(1) < 22) & (tcol.mean(1) < 150)
    lip = (np.abs(cen[:, 0] - mx) < 0.036) & (cen[:, 1] > my + 0.003) & (cen[:, 1] < my + 0.031) & (cen[:, 2] > 0.02) & ~((cen[:, 1] > my + 0.024) & (cen[:, 2] > 0.106))   # stop under the nose: its underside stays dark
    tm = np.maximum(tm, (grey & lip).astype(float)); print(f"upper-lip grey triangles painted {(grey & lip).sum()}")
    colimg = np.zeros((th, tw, 3)); rnd = np.random.default_rng(2).uniform(0.86, 1.06, len(tm))   # one shade per triangle: clumps of hair
    for t, m, f in zip(F[sm], tm, rnd):
        if m <= 0.02: continue
        def put(x, y, l, tt, m=m, f=f): mask[y, x] = np.maximum(mask[y, x], m); colimg[y, x] = bcol * f
        raster([t], put)
    print(f"mask texels {(mask>0.5).sum()}, of them shared with other pieces {((mask>0.5)&other).sum()}"); mask[other & (mask < 1)] = mask[other & (mask < 1)]
    shared = (mask > 0) & other; mask[shared] = 0
    # pad 2 texels into texels no triangle uses, so filtering does not pull skin back in
    used = other.copy()
    def mark_used(x, y, l, t): used[y, x] = True
    raster(F[sm | bm], mark_used)
    from scipy import ndimage
    for _ in range(2):
        grown = ndimage.grey_dilation(mask, size=3); pad = (~used) & (grown > mask); mask[pad] = grown[pad]
        cg = np.stack([ndimage.grey_dilation(colimg[..., c], size=3) for c in range(3)], -1); colimg[pad] = cg[pad]
    new = alb * (1 - mask[..., None]) + colimg * mask[..., None]
    # brows: a hard white strip in the game, harsher than the card. Pull their bright texels down toward light grey.
    if not a.keep_brows:
        brows = []   # the two brow pieces: small, Head-weighted, just over the eyes, left and right of the nose
        for c in np.unique(fl):
            m = fl == c; cen = fc[m].mean(0)
            if 20 < m.sum() < 100 and 1.70 < cen[1] < 1.73 and 0.02 < abs(cen[0] - mx) < 0.05 and cen[2] > 0.04 and c not in skin: brows.append(c)
        bm2 = np.isin(fl, brows); bw = np.zeros((th, tw), bool); print(f"brow pieces {len(brows)} ({bm2.sum()} triangles)")
        def mark_b(x, y, l, t): bw[y, x] = True
        raster(F[bm2], mark_b); lum = new[..., :3].mean(-1); hot = bw & (lum > 150)
        new[hot] = 150 + (new[hot] - 150) * 0.35; print(f"brow texels toned {hot.sum()}")
    print(f"painted texels {(mask > 0.5).sum()} (skin triangles painted {(tm > 0.5).sum()} of {len(tm)}, shared texels left alone {shared.sum()})")
    if a.dry: return
    V2 = V.copy(); V2[bv] = Pn
    # single points stick out along the cheek edge: pull a corner there that stands more than 5 mm off the mean of
    # its welded neighbours half way back, so that edge reads soft, not spiky
    q = np.round(V2 / 0.0005).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel()
    T = wid[F[bm]]; nb = {}
    for a_, b_ in np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]):
        nb.setdefault(a_, set()).add(b_); nb.setdefault(b_, set()).add(a_)
    ids = np.array(sorted(nb)); first = {}
    for vi in bv: first.setdefault(wid[vi], vi)
    moved = 0
    P0 = {w_: V2[first[w_]] for w_ in ids}
    for w_ in ids:   # outer cheek edge only: the rest of the beard's points are its strand tips, which are meant to be pointed
        p0 = P0[w_]
        if len(nb[w_]) < 2 or abs(p0[0] - mx) < 0.045 or p0[1] < a.chin: continue
        mean = np.mean([P0[o] for o in nb[w_]], 0); dev = p0 - mean
        if np.linalg.norm(dev) > 0.005: V2[bv[wid[bv] == w_]] = mean + dev * 0.5; moved += 1
    print(f"spiky strand corners at the cheek edge softened {moved}")
    Pn = V2[bv]
    at = j["meshes"][j["nodes"][next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["POSITION"], V2.astype(np.float32))
    if "NORMAL" in at:   # the strands lie on the jaw now: their normals follow (area-weighted, shared across welded corners)
        Nn = np.asarray(H.N, float).copy(); acc = np.zeros((len(V2), 3)); T = F[bm]
        fn = np.cross(V2[T[:, 1]] - V2[T[:, 0]], V2[T[:, 2]] - V2[T[:, 0]])
        for c in range(3): np.add.at(acc, T[:, c], fn)
        q = np.round(V2 / 0.0005).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel()
        tot = np.zeros((wid.max() + 1, 3)); np.add.at(tot, wid[bv], acc[bv]); nb = tot[wid[bv]]
        ok = np.linalg.norm(nb, axis=1) > 1e-12; nb[ok] /= np.linalg.norm(nb[ok], axis=1, keepdims=True)
        Nn[bv[ok]] = nb[ok]; G.write_acc(binb, j, at["NORMAL"], Nn)
    G.save(glb, j, binb)
    Image.fromarray(np.clip(new, 0, 255).astype(np.uint8)).save(a.prefix + "_albedo.jpg", quality=95)
    print("wrote", glb, "and the albedo")


if __name__ == "__main__":
    main()
