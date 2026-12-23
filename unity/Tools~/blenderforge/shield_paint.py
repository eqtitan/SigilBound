"""Repaint a kit hero's held shield by part, to match the hero's card. Paint only: no geometry changes.

  py shield_paint.py PREFIX SCHEME          (PREFIX = ../models/heroes_hd/SB_Hero_<id>_HD, SCHEME = hask | malachar)

A kit shield on the left forearm is several pieces: the board (flat, ~1 x 0.5 m, 4 cm thick), the frame round it
(same outline, 2 cm thick), planks across the board (~0.94 m long, 4 cm wide), end bars, rivets and on some heroes a
chain. Each part gets one colour (cross bars too where the card has steel ribs); the old texel's brightness against the part's median is kept as grain (clamped),
so wood still reads as wood. Rivets and chain are left as they are. The paint is grown 6 texels past the UV
edges into texels no triangle uses, so mip levels and filtering do not pull the old colour back in. Texels any other
piece uses are never touched: the script stops if a part shares one. Where the hero has a metal map (_mat.png),
steel parts are marked metal (hd_materials.py's steel value) and wood or panels matte.

  hask:      card: grey steel frame and ribs over dull green panels -> board dull grey-green (saturation about 0.15; 0.27 read twice as vivid as the card in the sun, build 51217234610), frame, planks and cross bars steel
  malachar:  card: dark, almost black-brown wood with a grey steel rim -> board and planks dark brown wood, frame grey
             steel with only a dim purple cast (it was a solid purple band)
"""
import os, sys, numpy as np, glb_io as G
from PIL import Image
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

# part: (colour, metal?)
SCHEMES = {
    "hask": {"board": ((52, 60, 51), False), "frame": ((120, 123, 126), True), "plank": ((104, 107, 110), True), "bar": ((112, 115, 118), True)},
    "malachar": {"board": ((31, 23, 18), False), "frame": ((92, 90, 101), False), "plank": ((39, 29, 22), False)},
}
GRAIN = {"hask": (0.9, 1.1), "malachar": (0.82, 1.18)}   # painted panels stay plain, wood keeps its grain
GROW = 6


def pieces(V, F):
    q = np.round(V / 0.0005).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel()
    n = wid.max() + 1; Fw = wid[F]; e = np.concatenate([Fw[:, [0, 1]], Fw[:, [1, 2]], Fw[:, [2, 0]]])
    _, lab = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(n, n)), directed=False)
    return lab[Fw[:, 0]]


def cover(UV, tris, tw, th):
    m = np.zeros((th, tw), bool)
    for t in tris:
        q = UV[t] % 1 * [tw, th]
        x0, y0 = np.floor(q.min(0)).astype(int); x1, y1 = np.ceil(q.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, tw - 1) + 1) + .5, np.arange(max(y0, 0), min(y1, th - 1) + 1) + .5)
        den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
        if abs(den) < 1e-9 or xs.size == 0:
            c = np.clip(q.mean(0).astype(int), 0, [tw - 1, th - 1]); m[c[1], c[0]] = True; continue
        l1 = ((q[1, 1] - q[2, 1]) * (xs - q[2, 0]) + (q[2, 0] - q[1, 0]) * (ys - q[2, 1])) / den
        l2 = ((q[2, 1] - q[0, 1]) * (xs - q[2, 0]) + (q[0, 0] - q[2, 0]) * (ys - q[2, 1])) / den; l3 = 1 - l1 - l2
        e = -0.6 / max(abs(den) ** 0.5, 1); ins = (l1 >= e) & (l2 >= e) & (l3 >= e)
        m[ys[ins].astype(int), xs[ins].astype(int)] = True
    return m


def parts(H, V, F):
    """board, frame and planks of the shield on the left forearm (piece ids)."""
    names = [H.names[j] for j in H.joints]; dom = H.J[np.arange(len(V)), H.W.argmax(1)]; fl = pieces(V, F)
    info = {}
    for c in np.unique(fl):
        m = fl == c; b = np.bincount(dom[np.unique(F[m])]).argmax()
        if names[b] not in ("lowerarm_l", "hand_l"): continue
        P = V[np.unique(F[m])]; info[c] = (np.sort(P.max(0) - P.min(0)), P.mean(0))
    flat = [c for c, (e, _) in info.items() if e[1] > 0.4 and e[2] > 0.8 and e[0] < 0.06]
    if len(flat) != 2: raise SystemExit(f"expected a board and a frame on the left forearm, found {len(flat)} flat pieces")
    board, frame = sorted(flat, key=lambda c: -info[c][0][0])   # the board is the thicker one
    bc = info[board][1]
    planks = [c for c, (e, p) in info.items() if e[2] > 0.8 and e[1] < 0.06 and np.linalg.norm(p - bc) < 0.35]
    bars = [c for c, (e, p) in info.items() if 0.4 < e[2] < 0.6 and e[1] < 0.06 and abs(p[1] - bc[1]) < 0.06]   # the cross bars over the board
    return fl, {"board": [board], "frame": [frame], "plank": planks, "bar": bars}


def main():
    prefix, scheme = sys.argv[1], sys.argv[2]; sc = SCHEMES[scheme]
    H = G.Hero(prefix + ".glb"); V = np.asarray(H.V, float); F = np.asarray(H.F); UV = np.asarray(H.UV, float)
    fl, ps = parts(H, V, F); ps = {k: v for k, v in ps.items() if k in sc}
    alb = np.asarray(Image.open(prefix + "_albedo.jpg").convert("RGB"), float); th, tw = alb.shape[:2]; lum = alb.mean(-1)
    mine = np.isin(fl, sum(ps.values(), [])); other = cover(UV, F[~mine], tw, th)
    paint = np.zeros((th, tw, 3)); kind = np.zeros((th, tw), np.int8); done = np.zeros((th, tw), bool)
    for k, (part, ids) in enumerate(ps.items(), 1):
        col, _ = sc[part]; cv = cover(UV, F[np.isin(fl, ids)], tw, th)
        if (cv & other).any(): raise SystemExit(f"the shield {part} shares {(cv & other).sum()} texels with other pieces: not forcing it")
        if (cv & done).any(): print(f"  note: {part} overlaps an earlier shield part on {(cv & done).sum()} texels (later part wins)")
        g = np.clip(lum[cv] / max(np.median(lum[cv]), 1), *GRAIN[scheme])[:, None]
        paint[cv] = np.array(col) * g; kind[cv] = k; done |= cv
        print(f"{part}: pieces {ids}, {cv.sum()} texels -> {col}")
    used = other | done; grown = done.copy()
    for _ in range(GROW):
        ring = ndimage.binary_dilation(grown) & ~used & ~grown
        if not ring.any(): break
        idx = ndimage.distance_transform_edt(~grown, return_distances=False, return_indices=True)
        paint[ring] = paint[idx[0][ring], idx[1][ring]]; kind[ring] = kind[idx[0][ring], idx[1][ring]]; grown |= ring
    out = alb.copy(); out[grown] = paint[grown]
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(prefix + "_albedo.jpg", quality=95)
    print(f"painted {done.sum()} texels + {(grown & ~done).sum()} padding, none shared with other pieces")
    if os.path.exists(prefix + "_mat.png"):
        mi = Image.open(prefix + "_mat.png").convert("RGB"); mw, mh = mi.size; mat = np.asarray(mi).copy()
        for k, part in enumerate(ps, 1):
            ys, xs = np.nonzero(grown & (kind == k)); mat[ys * mh // th, xs * mw // tw] = (200, 230, 0) if sc[part][1] else (0, 90, 0)
        Image.fromarray(mat).save(prefix + "_mat.png"); print("metal map: steel parts metal, the rest matte")


if __name__ == "__main__":
    main()
