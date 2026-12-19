# gold_trim.py - Talvo's coat trim made a stronger gold, as on his card (L334): the coat's gold texels (faces led by the
# spine, clavicle, arm or pelvis bones; hue 33-58 deg, saturation > 0.22, value > 0.22, which leaves his orange scales out)
# are pulled toward a bright card gold, keeping their own light and dark (the piping's relief).
#   python gold_trim.py HERO.glb ALB_IN ALB_OUT [STRENGTH]
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
GOLD = np.array([200.0, 158.0, 72.0])
src, ai, ao = sys.argv[1:4]; K = float(sys.argv[4]) if len(sys.argv) > 4 else 0.65
h = G.Hero(src); A = np.asarray(Image.open(ai).convert("RGB")).astype(float); S = A.shape[0]
dom = np.array(h.jnames)[h.J[np.arange(len(h.V)), h.W.argmax(1)]][h.F[:, 0]]
coat = np.array([d.startswith(("spine", "clavicle", "upperarm", "lowerarm", "pelvis")) for d in dom])
im = Image.new("L", (S, S), 0); d = ImageDraw.Draw(im)
for f in np.where(coat)[0]: d.polygon([(h.UV[k, 0] * S, h.UV[k, 1] * S) for k in h.F[f]], fill=255)
x = A / 255; mx = x.max(2); mn = x.min(2); dd = mx - mn + 1e-6; sat = dd / (mx + 1e-6); r, g, b = x[..., 0], x[..., 1], x[..., 2]
hue = np.where(mx == r, ((g - b) / dd) % 6, np.where(mx == g, (b - r) / dd + 2, (r - g) / dd + 4)) * 60
m = (np.asarray(im) > 0) & (hue > 33) & (hue < 58) & (sat > 0.22) & (mx > 0.22)
w = np.clip(ndimage.gaussian_filter(m.astype(float), 0.7) * 1.6, 0, 1)[..., None] * K
lum = A.mean(2, keepdims=True); med = np.median(lum[m]) if m.any() else 1.0
tgt = GOLD * np.clip((lum / med) ** 0.6, 0.55, 1.35)
out = A * (1 - w) + tgt * w
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(ao, quality=95)
print(f"[gold_trim] {int(m.sum())} gold texels on the coat pulled {K:.2f} toward the card gold")
