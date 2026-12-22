"""Fill the gaps between a texture's UV pieces with each piece's own colour (Ambrose, round 3: his eye pieces lay on near-black
paint, so the blurred albedo the shader guesses "skin" from went dark in their thin corners).

    py uv_bleed.py HERO.glb ALBEDO_IN ALBEDO_OUT

Texels inside a piece, and the KEEP beside it, stay as they are; the outermost ring is not trusted as a source, because it is already mixed with the gap."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
KEEP = 1.5          # texels beside a piece that its own paint already covers: replacing them draws hairlines at the seams
hero, src, dst = sys.argv[1:4]; h = G.Hero(hero); A = np.asarray(Image.open(src).convert("RGB")); H, W = A.shape[:2]
m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
for t in h.F: d.polygon([tuple(v) for v in h.UV[t] * [W, H]], fill=255)
m = np.asarray(m) > 0; _, (iy, ix) = ndimage.distance_transform_edt(~ndimage.binary_erosion(m), return_indices=True)
g = ndimage.distance_transform_edt(~m) > KEEP; B = A.copy(); B[g] = A[iy[g], ix[g]]; print(f"{g.mean() * 100:.0f} % of the texture is gap, now filled")
Image.fromarray(B).save(dst, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
