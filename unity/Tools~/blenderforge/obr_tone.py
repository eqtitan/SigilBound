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
for _ in range(40):
    q = lambda v: (v + np.bincount(E[:, 0], v[E[:, 1]], n) + np.bincount(E[:, 1], v[E[:, 0]], n)) / deg
    num, den = q(num), q(den)
low = (num / den).clip(6); gain = (86 / low).clip(0.5, 8.0)
im = Image.new("F", (W, H), 0); d = ImageDraw.Draw(im); gv = gain[wid]                                                  # each triangle's gain, then blurred: no facet edges
for t in F: d.polygon([(h.UV[i, 0] * W, h.UV[i, 1] * H) for i in t], fill=float(gv[t].mean()))
g = np.asarray(im).copy(); m = (g > 0).astype(float); bl = lambda v: box(box(v))
g = bl(g) / np.maximum(bl(m), 1e-3); g[bl(m) < 1e-3] = 1
lum = a.mean(2, keepdims=True); grey = (lum * 0.75 + a * 0.25) * g[..., None] * np.array([1.05, 1.0, 0.95]); grey = np.where(grey > 100, 100 + (grey - 100) * 0.4, grey)
sw = os.path.join(os.path.dirname(os.path.abspath(alb)), "joint_paint.txt"); x, y, s = map(int, open(sw).read().split()); keep = a[y:y + s, x:x + s].copy()   # the joints' dark paint (stone_joints.paint)
out = grey * (1 - hot[..., None]) + np.stack([a[..., 0] * 1.35 + 30, a[..., 1] * 1.5 + 12, a[..., 2]], -1) * hot[..., None]; out[y:y + s, x:x + s] = keep; Image.fromarray(out.clip(0, 255).astype("uint8")).save(alb, quality=94); print(f"[obr] stone gain {gain.min():.2f} .. {gain.max():.2f}, light level was {np.percentile(low, 5):.0f} .. {np.percentile(low, 95):.0f}")
