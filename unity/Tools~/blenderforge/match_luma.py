"""Matches the brightness of a hero atlas's body region to its concept cut-out (regen-b, Maelis 2026-12-05).
TRELLIS bakes a dark outfit darker than the image it was made from (Maelis: 22% of the body texels under luma 0.08 where
his concept has dark gunmetal scales with readable mid-tones), so the model reads as a black shape in battle. This maps
the luma histogram of the atlas's used body texels onto the luma histogram of the cut-out's opaque pixels and scales each
texel's RGB by new/old luma, so hues stay; `--amount` blends toward the match (1 = full).
    python match_luma.py ALBEDO.jpg CUTOUT.png [--region 0.667] [--amount 0.8] [--out OUT.jpg]
Only the left REGION share of the atlas (the body; accessory slots sit in the right third) is touched, and only texels
that are not the atlas's empty fill (pure black / pure white)."""
import argparse
import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("albedo"); ap.add_argument("cutout")
ap.add_argument("--region", type=float, default=2 / 3); ap.add_argument("--amount", type=float, default=0.8)
ap.add_argument("--out", default="")
a = ap.parse_args()
LW = np.array([0.2126, 0.7152, 0.0722])

im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32) / 255
W = int(im.shape[1] * a.region); body = im[:, :W]
lum = body @ LW
used = (lum > 0.004) & (lum < 0.996)
ref = np.asarray(Image.open(a.cutout).convert("RGBA")).astype(np.float32) / 255
rl = ref[..., :3] @ LW; rl = rl[ref[..., 3] > 0.9]
src = lum[used]
# quantile mapping: each used texel's rank in the atlas -> the cut-out's luma at that rank
q = np.linspace(0, 1, 1025)
sq, rq = np.quantile(src, q), np.quantile(rl, q)
new = np.interp(src, sq, rq)
new = src + (new - src) * a.amount
k = np.where(src > 1e-4, new / np.maximum(src, 1e-4), 1.0)
out = body.copy(); px = out[used] * k[:, None]
# keep hue when a channel would clip: scale the whole texel down to fit
m = px.max(axis=1, keepdims=True); px = np.where(m > 1, px / m, px)
out[used] = px; im[:, :W] = out
before, after = (src < 0.08).mean() * 100, (new < 0.08).mean() * 100
Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8)).save(a.out or a.albedo, quality=95)
print(f"[luma] {a.albedo}: body mean luma {src.mean():.3f} -> {new.mean():.3f} (cut-out {rl.mean():.3f}), under 0.08 {before:.1f}% -> {after:.1f}%")
