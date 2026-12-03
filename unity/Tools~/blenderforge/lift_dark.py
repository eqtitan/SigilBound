"""Lifts near-black albedo texels so a dark outfit keeps readable mid-tones at night and dusk (L104: light multiplies
albedo, so near-black cloth stays black under any light; MODEL_STANDARD readability at 70 px).

    python lift_dark.py ALBEDO.jpg [--knee 0.12] [--gain 0.45] [--region 0.667]

Texels darker than KNEE (Rec.709 luma) are brightened by up to GAIN (the darkest most), hue kept: the RGB is scaled, so
a violet-black stays violet. Only the left REGION share of the atlas (the body; accessory slots sit in the right third)
is touched. Run before compress-textures.py (it re-encodes and marks the JPEG). Prints the dark share before and after.
"""
import sys, argparse
import numpy as np
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("albedo")
ap.add_argument("--knee", type=float, default=0.12); ap.add_argument("--gain", type=float, default=0.45)
ap.add_argument("--region", type=float, default=2 / 3)
a = ap.parse_args()
im = Image.open(a.albedo).convert("RGB"); px = np.asarray(im).astype(np.float32) / 255.0
W = int(px.shape[1] * a.region); b = px[:, :W]
L = 0.2126 * b[..., 0] + 0.7152 * b[..., 1] + 0.0722 * b[..., 2]
used = b.sum(-1) > 0.03
before = float((L[used] < 0.08).mean())
f = 1.0 + a.gain * np.clip(1.0 - L / a.knee, 0.0, 1.0)
b2 = np.clip(b * f[..., None], 0.0, 1.0)
px[:, :W] = np.where(used[..., None], b2, b)
L2 = 0.2126 * px[:, :W, 0] + 0.7152 * px[:, :W, 1] + 0.0722 * px[:, :W, 2]
after = float((L2[used] < 0.08).mean())
Image.fromarray((px * 255 + 0.5).astype(np.uint8)).save(a.albedo, quality=95)
print(f"[lift] {a.albedo}: texels under luma 0.08 {before:.1%} -> {after:.1%} (knee {a.knee}, gain {a.gain})")
