"""Pad a hero's albedo: every texel no triangle covers (the gutter between UV islands) takes the colour of the nearest
covered texel, so texture filtering and the phone's lower mip levels never pull the gutter's colour into the model.
Obrecht's gutter was near-black: it showed as black shards along the shoulder stones' island edges in the real build
(48842626843, Idle/Talking/Ult_Whirlwind frame 0) while a flat-grey texture showed none. Paint inside the islands is
not touched. Writes JPEG quality 92 (re-save smaller afterwards if the albedo had a lower quality).
    python uv_pad.py HERO.glb ALBEDO.jpg [OUT.jpg] [--grow 2]
--grow shrinks the kept area by N texels first, so the islands' own darkened rim texels are replaced too (default 2).
"""
import os, sys, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import glb_io as G
a = [x for x in sys.argv[1:]]
grow = int(a[a.index("--grow") + 1]) if "--grow" in a else 2
if "--grow" in a: i = a.index("--grow"); del a[i:i + 2]
glb, src = a[0], a[1]; out = a[2] if len(a) > 2 else src
h = G.Hero(glb); A = np.asarray(Image.open(src).convert("RGB")); H, W = A.shape[:2]
cov = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cov)
uv = h.UV.astype(float) * [W, H]
for f in h.F: dr.polygon([tuple(uv[k]) for k in f], fill=255, outline=255)
keep = np.asarray(cov) > 0
if grow: keep = nd.binary_erosion(keep, iterations=grow, border_value=1)
_, (iy, ix) = nd.distance_transform_edt(~keep, return_indices=True)
B = np.where(keep[..., None], A, A[iy, ix]).astype(np.uint8)
Image.fromarray(B).save(out, quality=92)
print(f"[uv_pad] {(~keep).mean() * 100:.1f}% of texels were gutter, filled from the nearest island ({os.path.basename(out)})")
