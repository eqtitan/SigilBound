# talvo_colour.py - Talvo's colours brought to his card (lead review of build 49169900581: head deep crimson, coat
# navy-purple, trim thin and dim). His albedo has the card's hues but too dark: the scales average (100,47,19) against
# the card's (155,82,38), and the battle light (warm key, cool fill) turns dark orange into crimson and a neutral near-black
# coat into navy. So the scales (hue under 35 deg, saturation over 0.35) are lifted toward the card's orange-gold with
# their hue nudged 6 deg toward yellow; the coat's near-black cloth (saturation under 0.3, value under 0.45) is warmed
# a little so the cool fill reads as black, not blue; the gold trim is pulled further with gold_trim.py afterwards.
#   python talvo_colour.py ALB_IN ALB_OUT [LIFT=1.45]
import sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1:3]; LIFT = float(sys.argv[3]) if len(sys.argv) > 3 else 1.45
A = np.asarray(Image.open(src).convert("RGB")).astype(float) / 255
mx = A.max(2); mn = A.min(2); d = mx - mn + 1e-6; sat = d / (mx + 1e-6); r, g, b = A[..., 0], A[..., 1], A[..., 2]
hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
scale = (hue < 35) & (sat > 0.35) & (mx > 0.12)
coat = (sat < 0.3) & (mx < 0.45)
# scales: hue +6 deg, value x LIFT (soft cap), saturation kept
h2 = np.where(scale, np.minimum(hue + 6, 40), hue) / 60; v2 = np.where(scale, 1 - (1 - mx) ** LIFT if False else np.minimum(mx * LIFT, 0.92), mx)
s2 = sat; c = v2 * s2; x = c * (1 - np.abs(h2 % 2 - 1)); m = v2 - c
k = np.floor(h2).astype(int) % 6
rgb = np.zeros_like(A)
for i, (p, q, t) in enumerate([(c, x, 0), (x, c, 0), (0, c, x), (0, x, c), (x, 0, c), (c, 0, x)]):
    sel = k == i
    for ch, val in enumerate((p, q, t)): rgb[..., ch] = np.where(sel, (val if np.ndim(val) else np.full_like(mx, val)) + m, rgb[..., ch])
out = np.where(scale[..., None], rgb, A)
# coat: warm the near-black cloth slightly (red +8%, blue -12%)
out = np.where(coat[..., None], out * np.array([1.08, 1.0, 0.88]), out)
Image.fromarray((out.clip(0, 1) * 255).astype(np.uint8)).save(dst, quality=95)
print(f"[talvo_colour] scales {scale.mean() * 100:.0f}% of texels lifted x{LIFT}, coat {coat.mean() * 100:.0f}% warmed")
