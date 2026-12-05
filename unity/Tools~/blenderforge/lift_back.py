"""Lifts the back of an image-to-3D body to the brightness of its front (regen-b, Pike 2026-12-05).
TRELLIS sees only the front of the concept and paints the side it invents darker: Pike's jacket is teal-grey (56, 65, 67)
from the front and near-black (39, 41, 42) from behind, so in the back battle view jacket, strap and hat merged into
one shape (review: "back view near-black"). Each body texel is scaled by 1 + (gain - 1) x how far its face looks backward
(the hero faces +Z in its GLB), so the front is untouched and the sides blend. `--gain 0` measures the gain from the
texels themselves: median luma of front-facing over back-facing faces, capped at --max.
    python lift_back.py MODEL.glb ALBEDO.jpg [--gain 0] [--max 1.6] [--region 0.667] [--out OUT.jpg]
Only the left REGION share of the atlas (the body; accessory slots sit in the right third) is touched."""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo")
ap.add_argument("--gain", type=float, default=0.0); ap.add_argument("--max", type=float, default=1.6)
ap.add_argument("--region", type=float, default=2 / 3); ap.add_argument("--out", default="")
a = ap.parse_args()
h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
im = Image.open(a.albedo).convert("RGB"); alb = np.asarray(im).astype(np.float32); H, W = alb.shape[:2]; WB = int(W * a.region)
LW = np.array([0.2126, 0.7152, 0.0722])
body = (UV[F][:, :, 0] < a.region).all(1); Fb = F[body]
n = np.cross(V[Fb[:, 1]] - V[Fb[:, 0]], V[Fb[:, 2]] - V[Fb[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
back = np.clip(-n[:, 2], 0, 1)                      # 1 = looks straight back
uc = UV[Fb].mean(1); fl = (alb[np.clip((uc[:, 1] * H).astype(int), 0, H - 1), np.clip((uc[:, 0] * W).astype(int), 0, W - 1)] @ LW)
gain = a.gain
if gain <= 0:
    fr, bk = fl[n[:, 2] > 0.5], fl[n[:, 2] < -0.5]
    gain = float(np.clip(np.median(fr) / max(np.median(bk), 1.0), 1.0, a.max)) if len(fr) and len(bk) else 1.0
# per-texel weight: each face painted with its backwardness (8-bit), softened across face borders
wimg = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(wimg)
order = np.argsort(back)                              # strongest last, so a shared border takes the larger lift
for f, b in zip(Fb[order], back[order]):
    if b <= 0.02: continue
    pts = [(UV[v, 0] * W, UV[v, 1] * H) for v in f]
    dr.polygon(pts, fill=int(b * 255), outline=int(b * 255))
w = np.asarray(wimg.filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
w[:, WB:] = 0
out = alb * (1 + (gain - 1) * w)[..., None]
m = out.max(axis=2, keepdims=True); out = np.where(m > 255, out * 255 / np.maximum(m, 1), out)   # keep hue where a channel would clip
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(a.out or a.albedo, quality=95)
print(f"[back] {a.albedo}: gain {gain:.2f} on back-facing body texels ({(w > 0.5).mean() * 100:.0f}% of the atlas mostly back-facing)")
