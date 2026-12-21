"""Makes the painted face agree across its texture pieces, measured on the surface in 3D and not in the texture (round 4).
  edge: a skin/hair border that is ragged, or specks of one in the other, take the colour of what surrounds them (Ysolde's temple).
  even: tone steps between neighbouring pieces of skin are evened out, the paint's own detail stays.

    py face_edges.py ysolde HERO.glb ALBEDO_IN ALBEDO_OUT"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
# box: the face, metres; keep: ellipses (x, y, rx, ry) never touched (eyes, brows, mouth); cut: brightness between hair and skin; az: way the face looks
WHO = {"ysolde": dict(box=(-.085, 1.655, -.01, .085, 1.792, .14), edge=.007, even=0, cut=68, az=0, hair=(.0575, 1.750, 1.80), keep=[(-.034, 1.759, .0195, .0125), (.033, 1.759, .0195, .0125), (-.034, 1.774, .018, .005), (.031, 1.776, .0165, .005), (0, 1.692, .036, .015), (-.021, 1.720, .006, .007), (.008, 1.720, .006, .007)])}
who, glb, ain, aout = sys.argv[1:5]; C = WHO[who]; h = G.Hero(glb); V, F, U = h.V.astype(float), h.F, h.UV.astype(float); alb = np.asarray(Image.open(ain).convert("RGB")).astype(float); H, W = alb.shape[:2]; src = alb.copy()
E = np.r_[F[:, :2], F[:, 1:]]; chart = connected_components(coo_matrix((np.ones(len(E)), (E[:, 0], E[:, 1])), shape=(len(V), len(V))), directed=False)[1][F[:, 0]]
lo, hi = np.array(C["box"][:3]), np.array(C["box"][3:]); cen = V[F].mean(1); hd = h.jnames.index("Head"); head = (h.J[F[:, 0]] == hd) @ np.ones(h.J.shape[1]) > 0
P, X, Y, K, M = [], [], [], [], []
for i in np.where(((cen > lo - .01) & (cen < hi + .01)).all(1) & head)[0]:                     # every texel of the face, with its place on the body
    t = U[F[i]] * [W, H] - .5; a, b = np.floor(t.min(0)).astype(int), np.ceil(t.max(0)).astype(int) + 1; x, y = np.meshgrid(np.arange(a[0], b[0]), np.arange(a[1], b[1])); x, y = x.ravel(), y.ravel()
    den = (t[1, 1] - t[2, 1]) * (t[0, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (t[0, 1] - t[2, 1])
    if abs(den) < 1e-9: continue
    l1 = ((t[1, 1] - t[2, 1]) * (x - t[2, 0]) + (t[2, 0] - t[1, 0]) * (y - t[2, 1])) / den; l2 = ((t[2, 1] - t[0, 1]) * (x - t[2, 0]) + (t[0, 0] - t[2, 0]) * (y - t[2, 1])) / den; w = np.c_[l1, l2, 1 - l1 - l2]; m = (w.min(1) > -.15) & (x >= 0) & (x < W) & (y >= 0) & (y < H)
    P.append(w[m] @ V[F[i]]); X.append(x[m]); Y.append(y[m]); K.append(np.full(m.sum(), chart[i])); M.append(w[m].min(1))
P, X, Y, K, M = map(np.concatenate, (P, X, Y, K, M)); o = np.argsort(-M, kind="stable"); q = o[np.unique((Y * W + X)[o], return_index=True)[1]]     # a pixel belongs to the triangle it is really in, not to a neighbour's margin
P, X, Y, K, M = P[q], X[q], Y[q], K[q], M[q]
VX = .0015; g0 = P.min(0) - .02; vi = ((P - g0) / VX).astype(int); shp = vi.max(0) + 14
def blur(val, wt, s, idx):                                                                     # weighted mean over the surface round each texel
    o, e = vi[idx].min(0), vi[idx].max(0) + 1; pad = int(3 * s / VX) + 1; sh = e - o + 2 * pad; at = tuple((vi[idx] - o + pad).T); den = np.zeros(sh); np.add.at(den, at, wt[idx]); den = ndimage.gaussian_filter(den, s / VX, truncate=3); out = []
    for k in range(val.shape[1]): n = np.zeros(sh); np.add.at(n, at, (val[:, k] * wt)[idx]); out.append(ndimage.gaussian_filter(n, s / VX, truncate=3)[at] / np.maximum(den[at], 1e-9))
    return np.stack(out, 1), den[at]
ev = np.arange(len(P)); t = np.radians(-C["az"]); fx = P @ [np.cos(t), 0, -np.sin(t)]; inside = ((P > lo) & (P < hi)).all(1); keep = np.zeros(len(P), bool)
for x, y, rx, ry in C["keep"]: keep |= np.hypot((fx - x) / rx, (P[:, 1] - y) / ry) < 1
free = inside & ~keep; col = alb[Y, X]; L = lambda c: c @ [.3, .59, .11]; one = np.ones(len(P)); n = 0; pin = np.zeros(len(P), bool)
if "hair" in C:                                                                             # a spike of skin out in the hair
    z = free & (fx > C["hair"][0]) & (P[:, 1] > C["hair"][1]) & (P[:, 1] < C["hair"][2]) & (L(col) > C["cut"]); col[z] = np.median(col[free & (L(col) < 55)], 0); pin = free & (fx > C["hair"][0]) & (P[:, 1] > C["hair"][1]) & (P[:, 1] < C["hair"][2])
if C["edge"]:
    for _ in range(3):
        skin = (L(col) > C["cut"]).astype(float); share = blur(skin[:, None], (~keep).astype(float), C["edge"], ev)[0][:, 0]; S_, H_ = blur(col, skin * ~keep, C["edge"] * 1.3, ev)[0], blur(col, (1 - skin) * ~keep, C["edge"] * 1.3, ev)[0]
        f = np.clip((share - .5) / .16 + .5, 0, 1); odd = free & ~pin & ((f > .5) != (skin > .5)) | free & ~pin & (np.abs(share - .5) < .08); new = S_ * f[:, None] + H_ * (1 - f[:, None]); col[odd] = new[odd]; n += int(odd.sum())
if C["even"]:
    skin = ((L(col) > C["cut"]) & ~keep).astype(float)
    for s in (C["even"] * 1.6, C["even"] * .8):
        allm = blur(col, skin, s, ev)[0]; own = allm.copy(); d = np.zeros(len(P))
        for c in np.unique(K):
            idx = np.where(K == c)[0]; own[idx], d[idx] = blur(col, skin, s, idx)
        ok = free & (skin > 0) & (d > 1e-7); col[ok] += (allm - own)[ok].clip(-45, 45)
alb[Y, X] = np.where(free[:, None], col, alb[Y, X]); T = np.zeros((H, W), bool); T[Y[M >= 0], X[M >= 0]] = True
occ = Image.new("L", (W, H), 0); d = ImageDraw.Draw(occ)
for f in F: d.polygon([tuple(v) for v in U[f] * [W, H] - .5], fill=255)
dist, near = ndimage.distance_transform_edt(~T, return_indices=True); ch = np.abs(alb - src).max(2) > 1; yy, xx = near                 # the margin outside a piece takes the colour of the piece
ring = (dist > 0) & (dist <= 3.2) & ~(ndimage.binary_erosion(np.asarray(occ) > 0) & ~T) & ndimage.binary_dilation(ch, iterations=3); alb[ring] = alb[yy, xx][ring]
print(who, len(P), "texels,", n, "hair/skin changes,", int(ch.sum()), "texels changed")
Image.fromarray(alb.clip(0, 255).round().astype(np.uint8)).save(aout, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
