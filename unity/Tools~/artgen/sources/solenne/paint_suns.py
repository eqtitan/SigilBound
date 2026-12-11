# Solenne's shoulder suns and throat, painted over renders of her own model (free, no image model):
#   python paint_suns.py RENDER_DIR      reads pl.png, pr.png, neck.png (project_paint render), writes *_paint.png
# The generated pauldron emblems were faint yellow smudges; the generated throat had an orange streak.
import sys, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter
D = sys.argv[1]
REAR = lambda X, y: (X > 570) & (X < 830) & (y > 130) & (y < 300 + (X - 600) * .95) & (y < 430)
def blur(a, r): return np.asarray(Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)
def fill(a, m, r=14, n=60):     # masked texels take the blurred good surroundings, repeatedly
    a = a.copy(); g = (~m).astype(np.float32); out = a * g[..., None]; have = g.copy()
    for _ in range(n):
        num = blur(out, r); den = np.asarray(Image.fromarray((have * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255
        new = (have == 0) & (den > 0.08); out[new] = (num / np.maximum(den, 1e-3)[..., None])[new]; have[new] = 1
        if have.all(): break
    soft = blur(np.where(m[..., None], out, a), 6); return np.where(m[..., None], soft, a)
def disc(shape, c, r): y, x = np.mgrid[:shape[0], :shape[1]]; return (x - c[0]) ** 2 + (y - c[1]) ** 2 < r * r
def sun(size, c, r, squash, tilt):     # 4x oversampled eight-pointed sun with a ring and a boss
    k = 4; im = Image.new("RGBA", (size * k, size * k), (0, 0, 0, 0)); d = ImageDraw.Draw(im); ct, st = math.cos(tilt), math.sin(tilt)
    def p(a, q): x, y = q * math.cos(a) * squash, q * math.sin(a); return ((c[0] + x * ct - y * st) * k, (c[1] + x * st + y * ct) * k)
    def star(R, i, col, n=8): d.polygon([p(math.pi * j / n, R * (1 if j % 4 == 0 else .78) if j % 2 == 0 else i) for j in range(2 * n)], fill=col)
    def ring(R, col): d.polygon([p(math.pi * j / 24, R) for j in range(48)], fill=col)
    star(r * 1.07, r * .50, (118, 84, 34, 255)); star(r, r * .44, (206, 164, 66, 255)); ring(r * .46, (118, 84, 34, 255)); ring(r * .40, (226, 190, 96, 255)); ring(r * .22, (176, 132, 48, 255))
    return im.resize((size, size), Image.LANCZOS)
import os
# front pair (pl, pr: az 60 / -60), then the rear pair (bl, br: az 120 / -120, rendered from the first pass's albedo)
for v, (c, r, sq, t) in {"pl": ((205, 315), 92, .86, .5), "pr": ((819, 315), 92, .86, -.5), "bl": ((700, 285), 88, .86, -.5), "br": ((324, 285), 88, .86, .5)}.items():
    if not os.path.exists(f"{D}/{v}.png"): continue
    a = np.asarray(Image.open(f"{D}/{v}.png").convert("RGB")).astype(np.float32)
    y, x = np.mgrid[:1024, :1024]; m = (a[..., 0] - a[..., 2] > 18) & (a.max(2) > 175) & disc((1024, 1024), c, r * 2.3)
    if v in ("pl", "pr"): X = x if v == "pl" else 1023 - x; m &= (X < 330 + (y - 60) * .40) & (y < 545 - X * .42)     # never the gold strap or rim
    else: X = x if v == "bl" else 1023 - x; m &= REAR(X, y)
    m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(17))) > 0
    o = Image.fromarray(fill(a, m).clip(0, 255).astype(np.uint8)).convert("RGBA"); o.alpha_composite(sun(1024, c, r, sq, t)); o.convert("RGB").save(f"{D}/{v}_paint.png")
if not os.path.exists(f"{D}/neck.png"): sys.exit(0)
a = np.asarray(Image.open(f"{D}/neck.png").convert("RGB")).astype(np.float32); h = np.zeros(a.shape[:2], bool)
h[300:630, 465:545] = True; h[620:860, 425:575] = True
skin = np.median(a[330:560, 380:640].reshape(-1, 3), 0)
w = np.asarray(Image.fromarray((h * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14))).astype(np.float32)[..., None] / 255
Image.fromarray((a * (1 - w) + skin * w).clip(0, 255).astype(np.uint8)).save(f"{D}/neck_paint.png")
