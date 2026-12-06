"""Evens a flushed patch of skin to the face's tone (regen-b, Aurex 2026-12-05: TRELLIS painted his neck and the underside of
his jaw red-orange, hue ~14 and saturation ~0.63, against the face's hue ~20-27 and saturation ~0.3-0.45; the face pass keeps
the model's broad colour, so the flush stayed). On the faces whose dominant bone is one of --bones (and below --ymax, bind pose,
glTF y up), texels with hue under --hue-max and saturation over --sat-min take hue --hue and saturation --sat; their value
(brightness) is kept, so shading and detail stay.
    python skin_tone.py MODEL.glb ALBEDO.jpg [--bones neck_01,Head] [--ymax 1.64] [--hue-max 17] [--sat-min 0.5]
                        [--hue 22] [--sat 0.4] [--out OUT.jpg]
Run from unity/Tools~/models."""
import argparse, colorsys, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "blenderforge"))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo")
ap.add_argument("--bones", default="neck_01,Head"); ap.add_argument("--ymax", type=float, default=1.64)
ap.add_argument("--hue-max", type=float, default=17); ap.add_argument("--sat-min", type=float, default=0.5)
ap.add_argument("--hue", type=float, default=22); ap.add_argument("--sat", type=float, default=0.4); ap.add_argument("--out", default="")
a = ap.parse_args()
h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
want = [h.jnames.index(b) for b in a.bones.split(",") if b in h.jnames]
dom = h.J[np.arange(len(V)), h.W.argmax(1)]
fdom = np.array([np.bincount(dom[f], minlength=max(dom) + 1).argmax() for f in F])
sel = np.isin(fdom, want) & (V[F].mean(1)[:, 1] < a.ymax)
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32) / 255.0; H, W = im.shape[:2]
mask = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mask)
for f in F[sel]:
    dr.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in f], fill=255)
m = np.asarray(mask) > 0
mx = im.max(2); mn = im.min(2); sat = (mx - mn) / np.maximum(mx, 1e-6)
r, g, b = im[..., 0], im[..., 1], im[..., 2]
hue = np.zeros_like(mx); d = np.maximum(mx - mn, 1e-6)
hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
bad = m & (hue < a.hue_max) & (sat > a.sat_min)
ys, xs = np.where(bad)
for y, x in zip(ys, xs):
    im[y, x] = colorsys.hsv_to_rgb(a.hue / 360.0, a.sat, mx[y, x])
Image.fromarray(np.clip(im * 255, 0, 255).astype(np.uint8)).save(a.out or a.albedo, quality=95)
print(f"[tone] {os.path.basename(a.glb)}: {int(sel.sum())} faces, {int(bad.sum())} flushed texels to hue {a.hue:g} sat {a.sat:g}")
