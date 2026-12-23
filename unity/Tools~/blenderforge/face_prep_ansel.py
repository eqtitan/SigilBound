# Usage: py face_prep_ansel.py FACE.png OUT.png  (FACE = project_paint.mjs render ansel DIR face=0,0,0,1.72,0,0.14,1024)
# Ansel face pre-paint on the front close-up render (1024 px): soften the squint creases round the eyes, lift the grey
# beard to light stubble, relax the pursed mouth to a closed neutral line. Then paint_irises.py draws the open eyes.
import sys, numpy as np
from PIL import Image, ImageFilter
src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert("RGB"); a = np.asarray(im).astype(float)
H, W = a.shape[:2]; yy, xx = np.mgrid[0:H, 0:W].astype(float)
def ell(cx, cy, rx, ry, soft=0.35):
    d = np.hypot((xx - cx) / rx, (yy - cy) / ry); return np.clip((1 - d) / soft, 0, 1)
blur = np.asarray(im.filter(ImageFilter.GaussianBlur(14))).astype(float)
skin = a[520:560, 300:340].reshape(-1, 3).mean(0)
# eyes: creases out (blend toward blurred skin), keep brows (above y 400)
m = np.maximum(ell(372, 440, 105, 42), ell(652, 440, 105, 42)) * (yy > 405)
a = a * (1 - m[..., None]) + (blur * 0.5 + skin * 0.5) * m[..., None]
# beard: chin/jaw grey -> stubble (keep 35% of its darkening)
jaw = ell(512, 740, 250, 140, 0.5) * (yy > 600) * (np.abs(xx - 512) < 260)
lum = a.mean(-1, keepdims=True); grey = np.clip((skin.mean() - lum) / 90, 0, 1) * jaw[..., None]
target = skin * 0.92
a = a * (1 - 0.85 * grey) + target * 0.85 * grey
# mouth: smooth and draw a neutral closed line with a soft lower lip
mm = ell(512, 690, 120, 40)
a = a * (1 - mm[..., None]) + (skin * 0.95) * mm[..., None]
line = np.exp(-((yy - 688) / 4.0) ** 2) * np.clip(1 - np.abs(xx - 512) / 95, 0, 1) ** 0.6
a = a * (1 - 0.55 * line[..., None]) + np.array([110, 60, 50]) * 0.55 * line[..., None]
lip = ell(512, 706, 70, 12, 0.8) * 0.35
a = a * (1 - lip[..., None]) + np.array([190, 115, 95]) * lip[..., None]
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(out)
