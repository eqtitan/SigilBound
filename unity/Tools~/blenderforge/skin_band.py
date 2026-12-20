"""Bring a hero's face skin inside the game shader's skin band, so no part of the face drops out of the skin light.

SigilCharacterPainted (ShadeHero) decides per pixel whether paint is skin from the blurred albedo's hue, saturation and
value (gamma): red-orange hue (within 0.06 of red on a 0..0.5 wheel distance), saturation 0.18-0.62, value from 0.38 up
(full at 0.28 / 0.5). Skin gets the warm wrap light, broader highlights and a softer normal map. Grey or dim smears in a
kit face's paint fail that test, so on the phone they lose the warm light and read as dark streaks (Bastian, real build
50677713940: streaks under both eyes and down the cheeks, though the offline colour-path render was clean; L443).

For every albedo texel covered by a triangle whose centre is inside --box and whose colour is skin-like (red above
green, value >= --keep-dark, saturation >= 0.08): hue is pulled to within --hue-tol of the face's median hue, saturation
raised to at least --smin, value raised to at least --vmin. Darker texels (lash lines, nostrils, the mouth slit, brows)
are left as they are. Then the gutter within --gutter texels of a changed texel that no triangle covers takes the
nearest changed texel's colour, so the blur the shader reads its hue from holds skin at the chart edges.

usage: skin_band.py IN.glb ALBEDO_IN ALBEDO_OUT [--box xmin ymin zmin xmax ymax zmax] [--vmin 0.5] [--smin 0.29]
                    [--hue-tol 0.035] [--keep-dark 0.3] [--gutter 8] [--quality 82] [--map SKIN_BEFORE_AFTER.png]
Only the albedo changes. Saved as the shipped JPEG (comment sb-tex-v1).
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("glb"); ap.add_argument("alb_in"); ap.add_argument("alb_out")
ap.add_argument("--box", type=float, nargs=6, default=[-0.11, 1.56, -0.01, 0.11, 1.90, 0.20])
ap.add_argument("--vmin", type=float, default=0.5)
ap.add_argument("--smin", type=float, default=0.29)
ap.add_argument("--hue-tol", type=float, default=0.035)
ap.add_argument("--keep-dark", type=float, default=0.3)
ap.add_argument("--gutter", type=int, default=8)
ap.add_argument("--quality", type=int, default=82)
ap.add_argument("--map")
a = ap.parse_args()

j, b = g.load(a.glb)
pr = j["meshes"][0]["primitives"][0]
P = g.acc(j, b, pr["attributes"]["POSITION"]).astype(np.float64)
UV = g.acc(j, b, pr["attributes"]["TEXCOORD_0"]).astype(np.float64)
F = g.acc(j, b, pr["indices"]).reshape(-1, 3)
im = Image.open(a.alb_in).convert("RGB"); W, H = im.size
src = np.asarray(im, np.float32) / 255

def raster(tris):
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    for f in tris: d.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in F[f]], fill=255)
    return np.asarray(m) > 0

cen = P[F].mean(1)
lo, hi = np.array(a.box[:3]), np.array(a.box[3:])
inbox = np.where(np.all((cen >= lo) & (cen <= hi), axis=1))[0]
region = raster(inbox)
covered = raster(range(len(F)))

def hsv(c):
    mx = c.max(-1); mn = c.min(-1); d = mx - mn
    r, gg, bb = c[..., 0], c[..., 1], c[..., 2]
    h = np.where(mx == r, ((gg - bb) / (d + 1e-6)) % 6, np.where(mx == gg, (bb - r) / (d + 1e-6) + 2, (r - gg) / (d + 1e-6) + 4)) / 6
    return h, d / (mx + 1e-6), mx

def rgb(h, s, v):
    i = np.floor(h * 6) % 6; f = h * 6 - np.floor(h * 6)
    p = v * (1 - s); q = v * (1 - f * s); t = v * (1 - (1 - f) * s)
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (R, G, B) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k; out[m, 0] = R[m]; out[m, 1] = G[m]; out[m, 2] = B[m]
    return out

h, s, v = hsv(src)
skinlike = region & (src[..., 0] > src[..., 1]) & (v >= a.keep_dark) & (s >= 0.08)
hc = np.where(h > 0.5, h - 1, h)                       # hue around red as -0.5..0.5
h0 = float(np.median(hc[skinlike]))
hn = h0 + np.clip(hc[skinlike] - h0, -a.hue_tol, a.hue_tol)
sn = np.maximum(s[skinlike], a.smin)
vn = np.maximum(v[skinlike], a.vmin)
out = src.copy()
out[skinlike] = rgb(hn % 1.0, sn, vn)

# gutter: uncovered texels near changed texels take the nearest changed colour
dist, (iy, ix) = ndimage.distance_transform_edt(~skinlike, return_indices=True)
gut = (~covered) & (dist <= a.gutter) & (dist > 0)
out[gut] = out[iy[gut], ix[gut]]

res = Image.fromarray((out * 255).round().clip(0, 255).astype(np.uint8))
res.save(a.alb_out, "JPEG", quality=a.quality, optimize=True, progressive=True, comment=b"sb-tex-v1")
changed = int((np.abs(out - src).max(-1) > 1.5 / 255).sum())
print(f"median face hue {h0:.3f}; {int(skinlike.sum())} skin texels in the box, {changed} texels changed, {int(gut.sum())} gutter texels filled")
