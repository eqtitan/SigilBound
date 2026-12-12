"""Morwenna's colours (free): one pale cool skin everywhere (the generator shaded her jaw, chest and arms orange, with grey-blue
smudges by the hair), cool black for the brown in her hair and cloth. Only the body's two thirds of the atlas.
    python morw_tone.py ALBEDO.jpg [dark|skin|glow OUT.png]   glow: the orb's violet only (nothing else on her card glows; L301)"""
import sys, numpy as np
from PIL import Image
f, what = sys.argv[1], sys.argv[2]; a = np.asarray(Image.open(f).convert("RGB")).astype(float); w = a.shape[1]; b = a[:, :w * 2 // 3]; L = b.mean(2, keepdims=True)
if what == "glow":
    c = a.copy(); c[:, :w * 2 // 3] = 0; hot = np.clip((c[..., 2] - c[..., 1] - 70) / 60, 0, 1)[..., None]; g = Image.fromarray((c * hot).astype("uint8"))
    g.resize((w // 2, a.shape[0] // 2), Image.LANCZOS).save(sys.argv[3]); sys.exit()
if what == "dark":
    k = np.clip((85 - L) / 30, 0, 1); b[:] = b * (1 - k) + L * np.array([0.97, 0.90, 1.16]) * k
else:
    T = np.array([1.075, 0.95, 0.975]); warm = b[..., :1] - b[..., 2:]            # orange: red well over blue
    k = np.clip((warm - 10) / 16, 0, 1) * np.clip((L - 55) / 30, 0, 1); lift = L + np.clip(172 - L, 0, 70) * 0.62 * k
    b[:] = b * (1 - k) + lift * T * k
Image.fromarray(a.clip(0, 255).astype("uint8")).save(f, quality=94)
