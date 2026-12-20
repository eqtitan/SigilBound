"""Morwenna's irises glow like her card's (polish pass, after the violet eyes were baked onto her albedo). In the real build
(run 50568930996) the painted irises read violet in the face close-up but stay dark under the brow at gallery and battle
size; on her card they glow. This adds the irises to her glow map (the game's glow mask comes from the _glow PNG's
brightness, HeroModels.MaskFromGlow), and leaves the orb's glow as it is.
Irises = texels where the new albedo is violet (blue well over green) and differs from the albedo before the eye bake.
    python morw_eyeglow.py BEFORE_ALBEDO.jpg AFTER_ALBEDO.jpg GLOW.png [GAIN]     (GLOW.png in place; half the albedo's size)"""
import sys, numpy as np
from PIL import Image
before, after, glow = sys.argv[1:4]; gain = float(sys.argv[4]) if len(sys.argv) > 4 else 1.0
a0 = np.asarray(Image.open(before).convert("RGB")).astype(float); a1 = np.asarray(Image.open(after).convert("RGB")).astype(float)
diff = np.abs(a1 - a0).max(2); violet = a1[..., 2] - a1[..., 1]
m = np.clip((diff - 10) / 15, 0, 1) * np.clip((violet - 20) / 25, 0, 1)   # the irises cover only ~400 texels and the bake softens them
# keep the two largest spots (the irises): the bake also nudged a few texels elsewhere on the head
from scipy import ndimage
lab, k = ndimage.label(ndimage.binary_dilation(m > 0.2, iterations=3))
sizes = ndimage.sum(m > 0.2, lab, range(1, k + 1)); keep = 1 + np.argsort(-sizes)[:2]
m = m * np.isin(lab, keep)
col = np.clip(np.array([158.0, 84.0, 224.0]) * gain, 0, 255) * m[..., None]   # her card's iris violet
g = np.asarray(Image.open(glow).convert("RGB")).astype(float); H, W = g.shape[:2]
small = np.asarray(Image.fromarray(col.astype("uint8")).resize((W, H), Image.LANCZOS)).astype(float)
out = np.maximum(g, small)
Image.fromarray(out.clip(0, 255).astype("uint8")).save(glow)
print(f"[morw_eyeglow] iris texels {int((m > 0.5).sum())} at albedo size; glow texels lit {int((small.max(2) > 20).sum())}")
