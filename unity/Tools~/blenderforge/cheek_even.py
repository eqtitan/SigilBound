"""Ansel's cheeks carried a dark grey hollow with a hard front edge, painted into the skin, so no softening of the shadow could take it away
(run 50811990270). The slow part of the colour is brought most of the way to the skin beside the mouth at the same height; the fine
detail of the skin stays.

    py cheek_even.py HERO.glb ALBEDO.jpg [STRENGTH=0.75]      in place; run once
"""
import sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
import glb_io as G
glb, alb = sys.argv[1:3]; k = float(sys.argv[3]) if len(sys.argv) > 3 else .75
h = G.Hero(glb); V, F, U = h.V.astype(float), h.F, h.UV; im = np.asarray(Image.open(alb).convert("RGB")).astype(float); H, W = im.shape[:2]
hd = (((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5) | (((h.J == h.jnames.index("neck_01")) * h.W).sum(1) > .5) if "neck_01" in h.jnames else ((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5
pos = np.full((H, W, 3), np.nan)
for f in F[hd[F].all(1)]:
    q = U[f] * [W, H] - .5; lo = np.floor(q.min(0) - 1).astype(int).clip(0); hi = np.ceil(q.max(0) + 1).astype(int) + 1; X, Y = np.meshgrid(np.arange(lo[0], min(hi[0], W)), np.arange(lo[1], min(hi[1], H))); M = np.c_[q[1] - q[0], q[2] - q[0]]
    if abs(np.linalg.det(M)) < 1e-6 or not X.size: continue
    w = np.linalg.solve(M, np.stack([X.ravel() - q[0, 0], Y.ravel() - q[0, 1]])); b = np.c_[1 - w.sum(0), w.T]; ok = (b > -.05).all(1); pos[Y.ravel()[ok], X.ravel()[ok]] = b[ok] @ V[f]
x, y, z = np.abs(pos[..., 0]) * 1000, pos[..., 1] * 1000, pos[..., 2]; face = np.isfinite(x); x, y, z = (np.nan_to_num(q, nan=-1e6) for q in (x, y, z)); ss = lambda q: (lambda t: t * t * (3 - 2 * t))(np.clip(q, 0, 1))
skin = face & (im[..., 0] > im[..., 2] + 14) & (im[..., 0] > 70); zc = np.median(z[face & (y > 1680)]); ang = np.degrees(np.arctan2(np.nan_to_num(pos[..., 0]), z - zc)); ai = ((ang + 180) / 2).astype(int).clip(0, 179); yi = ((y - 1600) / 2).astype(int); on = face & (yi >= 0) & (yi < 90)
num, cnt = np.zeros((90, 180, 3)), np.zeros((90, 180)); np.add.at(num, (yi[on & skin], ai[on & skin]), im[on & skin]); np.add.at(cnt, (yi[on & skin], ai[on & skin]), 1); g = lambda q: gaussian_filter(q, (2.2, 2.2) + (0,) * (q.ndim - 2), mode="nearest")      # the slow colour by place on the head, so two texture pieces agree at their seam
roll = g(num) / np.maximum(g(cnt), 1e-6)[..., None]; low = np.full_like(im, 255.); low[on] = roll[yi[on], ai[on]]
hs = np.arange(1636, 1722, 4.); tone = np.array([np.median(im[skin & (np.abs(y - a) < 6) & (x > 23) & (x < 31) & (z > np.median(z[face & (x < 12) & (y > 1660) & (y < 1715)]) - .06)], 0) for a in hs]); tone = gaussian_filter(tone, (2, 0)); print("skin beside the mouth, chin to cheekbone:", tone[::7].round().tolist())
t = np.stack([np.interp(y, hs, tone[:, c]) for c in range(3)], -1); m = ss((x - 27) / 10) * ss((y - 1630) / 8) * (1 - ss((y - 1700) / 22)) * skin
out = im * np.clip(t / np.maximum(low, 1), 1, 2.2) ** (k * m[..., None]); print("changed texels", (np.abs(out - im).max(2) > 3).sum(), "brightest lift", (out - im).max().round())
Image.fromarray(out.round().clip(0, 255).astype(np.uint8)).save(alb, quality=82, subsampling=0, comment=b"sb-tex-v1")
