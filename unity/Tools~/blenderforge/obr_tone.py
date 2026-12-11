"""Obrecht's stone (free): the generator left his back and legs nearly black and his forehead nearly white. The stone's broad light level is
evened over the body's surface and brought to the card's warm grey; the dark seams and the glowing cracks stay. Also the glow map.
    python obr_tone.py HERO.glb ALBEDO.jpg stone | glow OUT.png"""
import os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw
f, alb, what = sys.argv[1:4]; a = np.asarray(Image.open(alb).convert("RGB")).astype(float); H, W = a.shape[:2]; mx, mn = a.max(2), a.min(2)
hot = np.clip((mx - 80) / 50, 0, 1) * np.clip(((mx - mn) / np.maximum(mx, 1) - 0.5) / 0.2, 0, 1) * np.clip((a[..., 0] - a[..., 2] - 45) / 40, 0, 1)
def box(v, r=9):
    for ax in (0, 1):
        c = np.cumsum(np.pad(v, [(r + 1, r) if i == ax else (0, 0) for i in (0, 1)], mode="edge"), ax); n_ = v.shape[ax]
        v = (np.take(c, np.arange(2 * r + 1, n_ + 2 * r + 1), ax) - np.take(c, np.arange(n_), ax)) / (2 * r + 1)
    return v
if what == "glow":   # the finished atlas: body on the left two thirds, the chimney's picture top right, the poker's bottom right
    x0 = W * 2 // 3; c = W - x0; hot[:, x0:] = 0; hot[:H // 2, x0 + int(c * .62):] = np.clip((mx[:H // 2, x0 + int(c * .62):] - 90) / 60, 0, 1) * 0.8   # coals and flames, never the bricks
    m = np.zeros((512, 512, 3), "uint8"); m[..., 1] = 90; m[256:, 342:] = (170, 120, 0); Image.fromarray(m).save(sys.argv[4].replace("_glow", "_mat"))        # the iron poker is the only metal
    g = Image.fromarray((a * hot[..., None]).clip(0, 255).astype("uint8")); g.resize((W // 2, H // 2), Image.LANCZOS).save(sys.argv[4]); print(f"[obr] glow on {(hot > 0.3).mean():.2%} of the picture"); sys.exit()
h = G.Hero(f); V = h.V; _, wid = np.unique(np.round(V / 2e-4).astype(int), axis=0, return_inverse=True); wid = wid.ravel(); n = wid.max() + 1; F = h.F
# a face's light level: the mean of the stone inside it (cracks left out), then spread over about 12 cm of surface
uv = h.UV[F] * [W, H]; b = np.array([[.34, .33, .33], [.6, .2, .2], [.2, .6, .2], [.2, .2, .6], [.45, .45, .1], [.1, .45, .45], [.45, .1, .45]]); s = np.einsum("kj,fjc->fkc", b, uv).astype(int); x, y = s[..., 0].clip(0, W - 1), s[..., 1].clip(0, H - 1)
L = a.mean(2)[y, x]; k = 1 - hot[y, x]; P = V[F]; area = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / 2
num = np.bincount(wid[F].ravel(), ((L * k).sum(1) / 7 * area).repeat(3), n); den = np.bincount(wid[F].ravel(), (k.sum(1) / 7 * area).repeat(3), n) + 1e-12
E = np.unique(np.sort(np.r_[wid[F[:, [0, 1]]], wid[F[:, [1, 2]]], wid[F[:, [2, 0]]]], 1), axis=0); deg = np.bincount(E.ravel(), minlength=n) + 1
for _ in range(14):
    q = lambda v: (v + np.bincount(E[:, 0], v[E[:, 1]], n) + np.bincount(E[:, 1], v[E[:, 0]], n)) / deg
    num, den = q(num), q(den)
low = (num / den).clip(6); LV = 88.0
# every texel's place on the body, and its light level (then a few pixels past the edge of each island)
pos = np.zeros((H, W, 3), "float32"); lev = np.zeros((H, W), "float32"); got = np.zeros((H, W), bool); lv = low[wid]
for t in F:
    q = h.UV[t] * [W, H]; x0, y0 = np.maximum(np.floor(q.min(0)).astype(int), 0); x1, y1 = np.ceil(q.max(0)).astype(int); x1, y1 = min(x1, W - 1), min(y1, H - 1)
    e = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[1, 1] - q[0, 1]) * (q[2, 0] - q[0, 0])
    if abs(e) < 1e-9 or x1 < x0 or y1 < y0: continue
    X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    u = ((X - q[0, 0]) * (q[2, 1] - q[0, 1]) - (Y - q[0, 1]) * (q[2, 0] - q[0, 0])) / e; w = ((q[1, 0] - q[0, 0]) * (Y - q[0, 1]) - (q[1, 1] - q[0, 1]) * (X - q[0, 0])) / e
    m = (u > -.05) & (w > -.05) & (u + w < 1.05); yy, xx = np.nonzero(m); u, w = u[m][:, None], w[m][:, None]; yy += y0; xx += x0
    pos[yy, xx] = V[t[0]] * (1 - u - w) + V[t[1]] * u + V[t[2]] * w; lev[yy, xx] = (lv[t[0]] * (1 - u - w) + lv[t[1]] * u + lv[t[2]] * w)[:, 0]; got[yy, xx] = True
from scipy import ndimage as nd; from scipy.spatial import cKDTree
far, (iy, ix) = nd.distance_transform_edt(~got, return_indices=True); use = far < 8; pos, lev = pos[iy, ix], np.where(use, lev[iy, ix], 88)
throat = use & (np.abs(pos[..., 0]) < 0.2) & (pos[..., 1] > 1.44) & (pos[..., 1] < 1.62) & (pos[..., 2] > 0.02)   # the generator put a stray orange V under his jaw
throat &= np.hypot(pos[..., 0], (pos[..., 1] - 1.5) * 1.3) < 0.13; hot[throat] = 0; sat = a.max(2) - a.min(2); odd = nd.binary_dilation(throat & (sat > 26), iterations=2) & throat
rng = np.random.default_rng(3); p = pos[use]
def noise(cell):
    g = rng.random((64, 64, 64)); return nd.map_coordinates(g, (p / cell).T % 63, order=1, mode="wrap") - 0.5
grain = 1 + 0.26 * noise(0.07) + 0.22 * noise(0.022) + 0.16 * noise(0.008)
# cracked plates where the generator painted only a dark blur: cells of about 17 cm, their borders a little wavy
lo, hi = V.min(0), V.max(0); n_ = int(np.prod(hi - lo + .2) / .17 ** 3); tree = cKDTree(rng.random((n_, 3)) * (hi - lo + .2) + lo - .1)
d, _ = tree.query(p + np.stack([noise(0.05) for _ in range(3)], 1) * 0.035, k=2); gap = d[:, 1] - d[:, 0]
dark = np.clip((34 - lev[use]) / 12, 0, 1); line = np.clip(1 - gap / 0.011, 0, 1); rim = np.clip(1 - np.abs(gap - 0.019) / 0.009, 0, 1)
plate = (1 + 0.35 * dark) * (1 + dark * (0.22 * (rng.random(n_)[_[:, 0]] - 0.5) - 0.62 * line + 0.16 * rim))
lum = np.where(odd, np.minimum(a[..., 2] * 1.1 + 6, lev * 0.8), a.mean(2)); a[throat] = lum[throat][:, None]; r = (lum / lev).clip(0.25, 1.9); pw = np.ones((H, W)); pw[use] = 1 - 0.5 * dark; g = LV * r ** pw; g[use] *= grain * plate
g = np.where(g > 118, 118 + (g - 118) * 0.45, g)[..., None]; grey = (g * 0.8 + a * (LV / lev)[..., None].clip(0, 4) * 0.2) * np.array([1.04, 1.0, 0.96])
gain = LV / low
sw = os.path.join(os.path.dirname(os.path.abspath(alb)), "joint_paint.txt"); x, y, s = map(int, open(sw).read().split()); keep = a[y:y + s, x:x + s].copy()   # the joints' dark paint (stone_joints.paint)
out = grey * (1 - hot[..., None]) + np.stack([a[..., 0] * 1.35 + 30, a[..., 1] * 1.5 + 12, a[..., 2]], -1) * hot[..., None]; out[y:y + s, x:x + s] = keep; Image.fromarray(out.clip(0, 255).astype("uint8")).save(alb, quality=94); print(f"[obr] stone gain {gain.min():.2f} .. {gain.max():.2f}, light level was {np.percentile(low, 5):.0f} .. {np.percentile(low, 95):.0f}")
