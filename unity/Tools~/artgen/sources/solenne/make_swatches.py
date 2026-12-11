"""Solenne's skirt and cape swatches, drawn in code from her card's colours (no paid call).
    python make_swatches.py      writes sol_skirt_swatch.png (one gore: a silver hip plate edged in gold over sky-blue cloth,
                                 gold hem and gold seams; accessory_attach tiles it three times per panel) and sol_cape_swatch.png"""
import numpy as np
from PIL import Image, ImageFilter
N = 768; y, x = np.mgrid[0:N, 0:N] / (N - 1); rng = np.random.default_rng(3)
ss = lambda t, a, b: np.clip((t - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((t - a) / (b - a), 0, 1))
def mix(img, col, m): return img * (1 - m[..., None]) + np.asarray(col, float) * m[..., None] if np.ndim(col) == 1 else img * (1 - m[..., None]) + col * m[..., None]
def folds(base, dark, light, n, amp):
    w = 0
    for k in range(1, n + 1): w = w + np.cos(2 * np.pi * k * x + rng.uniform(0, 6) + 0.5 * np.sin(2 * y + k)) / k
    w = (w - w.min()) / (w.max() - w.min()); w = 0.5 + (w - 0.5) * amp
    return np.asarray(dark, float) * (1 - w[..., None]) + np.asarray(light, float) * w[..., None]
def gold(shade): return np.stack([np.clip(150 + 85 * shade, 0, 255), np.clip(108 + 78 * shade, 0, 255), np.clip(42 + 60 * shade, 0, 255)], -1)
sk = folds(None, (78, 126, 170), (146, 192, 222), 4, 0.9) * (1 - 0.14 * ss(y, 0.5, 1.0))[..., None]
# soft shadow under the plate, then the plate: a rounded tasset, 0.08..0.92 wide, ending in a point at 0.60
edge = 0.40 * (1 - 0.35 * ss(y, 0.25, 0.60)); lower = 0.50 + 0.10 * (1 - np.abs(x - 0.5) / 0.42)
d = np.minimum(edge - np.abs(x - 0.5), lower - y)
sk = sk * (1 - 0.35 * ss(d, -0.05, 0.0))[..., None]
sil = np.stack([196 + 46 * (1 - np.abs(x - 0.44) / 0.4) - 40 * y, 200 + 44 * (1 - np.abs(x - 0.44) / 0.4) - 38 * y, 214 + 36 * (1 - np.abs(x - 0.44) / 0.4) - 30 * y], -1)
sk = mix(sk, sil, ss(d, 0.0, 0.006)); sk = mix(sk, gold(0.55 + 0.45 * np.cos(9 * d / 0.035)), ss(d, 0.0, 0.006) * (1 - ss(d, 0.034, 0.040)))
# gold hem and the gold seam on each gore's edges below the plates
hem = ss(y, 0.925, 0.932) * (1 - ss(y, 0.985, 0.992)); sk = mix(sk, gold(0.5 + 0.5 * np.sin((y - 0.925) * 50)), hem)
sd = np.minimum(x, 1 - x); sk = mix(sk, gold(0.45 + 0.4 * np.cos(40 * sd)), 1 - ss(sd, 0.020, 0.027))
Image.fromarray(np.clip(sk, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)).resize((512, 512), Image.LANCZOS).save("sol_skirt_swatch.png")
cp = folds(None, (34, 46, 84), (66, 88, 140), 5, 0.9) * (1 - 0.12 * ss(y, 0.5, 1.0))[..., None]
b = np.minimum(np.minimum(x, 1 - x), 1 - y); cp = mix(cp, gold(0.5 + 0.4 * np.sin(b * 160)), ss(b, 0.010, 0.014) * (1 - ss(b, 0.040, 0.045)))
Image.fromarray(np.clip(cp, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)).resize((512, 512), Image.LANCZOS).save("sol_cape_swatch.png")
