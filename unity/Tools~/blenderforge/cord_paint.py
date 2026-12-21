"""cord_paint.py - paint a hero's cape cord the colour of his new cape; gold clasps and every other part keep theirs (L454).

    python cord_paint.py HERO.glb ALBEDO_IN.jpg ALBEDO_OUT.jpg --cord X,Y,Z --rgb R,G,B

--cord is any point near the cord, as in cape_yoke.py. Only blue texels of that piece change; its painted shading stays.
"""
import sys, os, argparse, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402
from albedo_recolor import raster_tris, dilate  # noqa: E402

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--cord", required=True); ap.add_argument("--rgb", required=True)
p = ap.parse_args(); h = G.Hero(p.glb); im = Image.open(p.src); a = np.array(im.convert("RGB")).astype(float); H, W = a.shape[:2]
comp = G.components(h.F, G.weld(h.V)); q = np.array([float(x) for x in p.cord.split(",")])
small = [c for c in np.unique(comp) if len(np.unique(h.F[comp == c])) < 3000]
sel = comp == min(small, key=lambda c: np.linalg.norm(h.V[np.unique(h.F[comp == c])] - q, axis=1).min())
m, others = raster_tris(h.UV, h.F, sel, W, H), raster_tris(h.UV, h.F, ~sel, W, H)
L = a @ [.299, .587, .114]; k = np.clip((L + 20) / (np.median(L[m]) + 20), .7, 1.35)[..., None]
paint = dilate(m, 2) & ~others & ((a[..., 2] > a[..., 0] + 15) | ~m)
out = np.where(paint[..., None], np.array([float(x) for x in p.rgb.split(",")]) * k, a)
Image.fromarray(np.clip(out + .5, 0, 255).astype(np.uint8)).save(p.dst, quality=95, optimize=True, progressive=True, comment=im.info.get("comment", b"sb-tex-v1"))
print(f"cord: {sel.sum()} triangles, {m.sum()} texels, {(m & others).sum()} shared with other parts; median {np.median(a[m], 0)} -> {np.median(out[m], 0).round()}")
