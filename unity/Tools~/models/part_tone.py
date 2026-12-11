"""Recolours part of a hero's BODY paint, keeping its shading (regen-b, 2026-12-11: Silas's bare hands get his card's dark
gloves, his skin its cool light, Aurex's rust-coloured shoulder tops his plate). The faces are picked by bone and, if given, by a
box and a hue band; the texels under them move to the target at their own brightness.
    python part_tone.py MODEL.glb ALBEDO.jpg --bones "^(hand|index|thumb).*_[lr]$" --to 52,48,66 [--amount 1]
        [--box x0,x1,y0,y1,z0,z1] [--hue LO,HI] [--minsat 0.3] [--feather 2] [--min-weight 0.5]
Box in the model's own space (glTF, y up, z forward, metres). Accessory texels (the atlas's right third) are never touched.
Run from unity/Tools~/models."""
import argparse, os, re, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "blenderforge"))
import glb_io
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo"); ap.add_argument("--bones", required=True); ap.add_argument("--to", required=True)
ap.add_argument("--amount", type=float, default=1); ap.add_argument("--box"); ap.add_argument("--hue"); ap.add_argument("--minsat", type=float, default=0)
ap.add_argument("--feather", type=float, default=2); ap.add_argument("--min-weight", type=float, default=0.5)
a = ap.parse_args(); h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
rx = re.compile(a.bones); ok = np.array([bool(rx.search(n)) for n in h.jnames]); on = (h.W * ok[h.J]).sum(1) > a.min_weight
if a.box:
    b = [float(x) for x in a.box.split(",")]
    for k in range(3): on &= (V[:, k] > b[2 * k]) & (V[:, k] < b[2 * k + 1])
sel = on[F].all(1) & (UV[F][:, :, 0].max(1) < 0.667)
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32); H, W = im.shape[:2]
mk = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mk)
for f in F[sel]: d.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in f], fill=255)
m = np.asarray(mk.filter(ImageFilter.MaxFilter(5))) > 0   # with the padding round each island
mx, mn = im.max(2), im.min(2); sat = (mx - mn) / np.maximum(mx, 1)
if a.hue:
    lo, hi = [float(x) for x in a.hue.split(",")]; dl = np.maximum(mx - mn, 1e-3); r, g, bl = im[..., 0], im[..., 1], im[..., 2]
    hue = np.where(mx == r, ((g - bl) / dl) % 6, np.where(mx == g, (bl - r) / dl + 2, (r - g) / dl + 4)) * 60; m &= (hue >= lo) & (hue <= hi)
m &= sat >= a.minsat
if not m.any(): sys.exit("[tone] nothing matched")
lum = im @ np.array([0.2126, 0.7152, 0.0722], np.float32); med = float(np.median(lum[m])); to = np.array([float(x) for x in a.to.split(",")], np.float32)
w = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(a.feather))).astype(np.float32)[..., None] / 255 * a.amount
new = np.clip(lum / max(med, 1), 0.45, 1.7)[..., None] * to; im = im * (1 - w) + new * w
Image.fromarray(im.round().clip(0, 255).astype(np.uint8)).save(a.albedo, quality=95)
print(f"[tone] {int(sel.sum())} faces, {int(m.sum())} texels, median brightness {med:.0f} -> {a.to}")
