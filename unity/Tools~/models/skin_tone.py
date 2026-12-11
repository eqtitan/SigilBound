"""Evens flushed skin to the cheek's tone, smoothly (regen-b, Aurex 2026-12-05/10: TRELLIS painted his neck, jaw sides and the
underside of his jaw red-orange; the face pass keeps the model's broad colour, so the flush stayed). The first version recoloured
texels past a hue/saturation threshold and left hard patch edges beside the ones it skipped (review round 2); this one is a
continuous curve: saturation over --sat is compressed toward it, hue under --hue is lifted toward it, brightness is kept.
  - only faces whose dominant bone is one of --bones, above --ymin (bind pose, glTF: x left, y up, z forward)
  - the padding texels round each patch are eased with it (else the old colour bleeds back in as a rim)
  - hair is spared by hue (fades out between hue 34 and 40), the mouth and eyes by position (--keep boxes, --fade)
    python skin_tone.py MODEL.glb ALBEDO.jpg [--bones neck_01,Head] [--ymin 1.5] [--hue 30] [--sat 0.4]
                        [--keep x0,x1,y0,y1]... [--out OUT.jpg]
Run from unity/Tools~/models."""
import argparse, os, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "blenderforge"))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo")
ap.add_argument("--bones", default="neck_01,Head"); ap.add_argument("--ymin", type=float, default=1.5)
ap.add_argument("--hue", type=float, default=30); ap.add_argument("--sat", type=float, default=0.4)
ap.add_argument("--keep", action="append", default=[], help="x0,x1,y0,y1 in metres, front of the head: left as painted (write --keep=-0.03,...)")
ap.add_argument("--fade", type=float, default=0.015, help="metres over which a --keep box fades out")
ap.add_argument("--out", default="")
a = ap.parse_args()
h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
dom = h.J[np.arange(len(V)), h.W.argmax(1)]
want = [h.jnames.index(b) for b in a.bones.split(",") if b in h.jnames]
isw = np.isin(dom, want)
sel = (isw[F].sum(1) >= 2) & (V[F].mean(1)[:, 1] > a.ymin)
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32) / 255.0; H, W = im.shape[:2]
pos = np.full((H, W, 3), np.nan, np.float32)   # every texel's bind-pose point
for f in F[sel]:
    p = UV[f] * [W, H] - 0.5
    x0, y0 = np.maximum(np.floor(p.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int) + 1, [W - 1, H - 1])
    if x1 < x0 or y1 < y0: continue
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
    (ax, ay), (bx, by), (cx, cy) = p
    d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
    if abs(d) < 1e-9: continue
    u = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / d; v = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / d; w = 1 - u - v
    ins = (u > -0.15) & (v > -0.15) & (w > -0.15)
    q = u[..., None] * V[f[0]] + v[..., None] * V[f[1]] + w[..., None] * V[f[2]]
    pos[gy[ins], gx[ins]] = q[ins]
# the padding round each patch follows it: left alone, its old colour bled back as an orange rim along every patch edge
from PIL import ImageDraw
from scipy import ndimage as nd
cov = Image.new("L", (W, H), 0); dc = ImageDraw.Draw(cov)
for f in F: dc.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in f], fill=255, outline=255)
dist_, near = nd.distance_transform_edt(~np.isfinite(pos[..., 0]), return_indices=True)
pad = (np.asarray(cov) == 0) & (dist_ > 0) & (dist_ < 10)
pos[pad] = pos[near[0][pad], near[1][pad]]
m = np.isfinite(pos[..., 0])
mx = im.max(2); mn = im.min(2); d = np.maximum(mx - mn, 1e-6); S = (mx - mn) / np.maximum(mx, 1e-6)
r, g, b = im[..., 0], im[..., 1], im[..., 2]
hue = np.where(mx == r, (g - b) / d, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60   # reds just under 360 come out negative
ease = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
wt = np.where(m, 1.0, 0.0) * ease((40 - hue) / 6) * ease((hue + 30) / 20)
front = V[F[sel]].reshape(-1, 3)[:, 2].max() - 0.09
for k in a.keep:
    x0, x1, y0, y1 = (float(t) for t in k.split(","))
    dist = np.hypot(np.maximum(np.maximum(x0 - pos[..., 0], pos[..., 0] - x1), 0), np.maximum(np.maximum(y0 - pos[..., 1], pos[..., 1] - y1), 0))
    wt = np.where(m & (pos[..., 2] > front), wt * ease(dist / a.fade), wt)
wt = np.nan_to_num(wt)
S2 = np.where(S > a.sat, a.sat + (S - a.sat) * 0.12, S); hue2 = np.where(hue < a.hue, a.hue - (a.hue - hue) * 0.2, hue)
S2 = S + (S2 - S) * wt; hue2 = hue + (hue2 - hue) * wt
hh = (hue2 % 360) / 60; c = mx * S2; x = c * (1 - np.abs(hh % 2 - 1)); z = np.zeros_like(c); i = np.floor(hh).astype(int) % 6
rgb = np.choose(i[..., None], [np.stack(t, 2) for t in ((c, x, z), (x, c, z), (z, c, x), (z, x, c), (x, z, c), (c, z, x))]) + (mx - c)[..., None]
out = np.where((wt > 0.003)[..., None], rgb, im)
Image.fromarray((np.clip(out, 0, 1) * 255).round().astype(np.uint8)).save(a.out or a.albedo, quality=95)
print(f"[tone] {os.path.basename(a.glb)}: {int(sel.sum())} faces, {int((np.abs(out - im).max(2) > 0.02).sum())} texels eased toward hue {a.hue:g} sat {a.sat:g}")
