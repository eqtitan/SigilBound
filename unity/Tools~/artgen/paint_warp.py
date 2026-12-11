"""Line a painted close-up up with the render it was painted over (regen worker A, Ilsabet 2026-12-11). Image models return their own
frame and move the features a little; a second paid try moves them somewhere else. This bends the picture so named points land on the
render's points (thin-plate spline, exact at the points), for project_paint.mjs bake.

    py paint_warp.py PAINT.png POINTS.json OUT.png     POINTS.json: {"size": 1024, "points": {"eye_l": [[x, y in PAINT], [x, y in RENDER]], ...}}
"""
import sys, json, numpy as np
from PIL import Image
from scipy.interpolate import RBFInterpolator
from scipy.ndimage import map_coordinates
src, pts, out = sys.argv[1:4]; J = json.load(open(pts)); N = J["size"]; P = np.array(list(J["points"].values()), float)
a = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); f = RBFInterpolator(P[:, 1], P[:, 0], kernel="thin_plate_spline")
g = np.stack(np.meshgrid(np.arange(0, N, 8), np.arange(0, N, 8)), -1).reshape(-1, 2); m = f(g).reshape(N // 8, N // 8, 2)
big = np.stack([map_coordinates(m[..., k], np.mgrid[0:N, 0:N] / 8.0, order=1, mode="nearest") for k in (0, 1)], -1)
o = np.stack([map_coordinates(a[..., c], [big[..., 1], big[..., 0]], order=1, mode="nearest") for c in range(3)], -1)
gy, gx = np.mgrid[0:N, 0:N]
for cx, cy, rx, ry, g_ in J.get("lighten", []):   # optional ellipses in RENDER pixels: [x, y, rx, ry, gain]
    k = np.clip(1.6 - 1.6 * (((gx - cx) / rx) ** 2 + ((gy - cy) / ry) ** 2), 0, 1)[..., None]; o = o * (1 + (g_ - 1) * k)
Image.fromarray(o.clip(0, 255).astype(np.uint8)).save(out); print("[warp]", out)
