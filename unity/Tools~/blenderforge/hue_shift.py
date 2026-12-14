"""Move one hue band of an albedo to another hue, keeping each texel's value and saturation (regen worker A, 2026-12-05).

Why: Kaelith's corset, sleeves and pendant came out navy-indigo and sapphire from TRELLIS, while her portrait (and her gown
swatch) is one dark violet; an art review read corset and gown as two garments at every size. Her skin, lips, hair and
the black staff sit outside the band (other hue, or too grey to have a hue), so a whole-atlas pass is safe for her.

    py hue_shift.py ALBEDO_IN ALBEDO_OUT --from 195,265 --to 275 [--minsat 0.15] [--sat 1.0]
      --from H0,H1  hue band in degrees moved;  --to H  target hue;  --minsat  texels greyer than this are left alone;
      --sat  multiply the moved texels' saturation
"""
import sys
import numpy as np
from PIL import Image

args = sys.argv[1:]; opt = lambda k, d: args[args.index(k) + 1] if k in args else d
src, dst = args[0], args[1]
h0, h1 = [float(x) for x in opt("--from", "195,265").split(",")]; to = float(opt("--to", "275"))
minsat = float(opt("--minsat", "0.15")); smul = float(opt("--sat", "1.0"))
im = Image.open(src).convert("RGB"); a = np.asarray(im).astype(np.float32) / 255
mx, mn = a.max(2), a.min(2); d = mx - mn
r, g, b = a[..., 0], a[..., 1], a[..., 2]
with np.errstate(invalid="ignore", divide="ignore"):
    h = np.where(mx == r, (g - b) / d % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    s = np.where(mx > 0, d / mx, 0)
sel = (d > 1e-4) & (s >= minsat) & (h >= h0) & (h <= h1)
# soft edges: texels near the band's ends move part way, so no hard hue seam
w = np.clip(np.minimum(h - h0, h1 - h) / 12.0, 0, 1) * sel
H = (h + (to - h) * w) % 360; S = np.clip(s * (1 + (smul - 1) * w), 0, 1); V = mx
H = np.nan_to_num(H); c = V * S; x = c * (1 - np.abs((H / 60) % 2 - 1)); m = V - c; k = (H // 60).astype(int) % 6
z = np.zeros_like(c)
rgb = np.select([k[..., None] == i for i in range(6)],
                [np.stack(t, -1) for t in ((c, x, z), (x, c, z), (z, c, x), (z, x, c), (x, z, c), (c, z, x))])
out = np.where(sel[..., None], rgb + m[..., None], a)
Image.fromarray((out.clip(0, 1) * 255 + 0.5).astype(np.uint8)).save(dst, quality=95)
print(f"[hue_shift] {int(sel.sum())} texels ({100 * sel.mean():.1f}%) hue {h0:.0f}-{h1:.0f} -> {to:.0f}")
