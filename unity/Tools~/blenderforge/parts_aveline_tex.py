"""Aveline v3 parts texture (regen worker A, 2026-12-13): her two generated wings (aveline_wings_1.png) with their outlines
traced, and her hoop's honey-wood with pale-green thread wraps painted in code, in one 1024 atlas for parts_aveline.py.
    py parts_aveline_tex.py WINGS.png OUT_DIR      writes OUT_DIR/parts.png and OUT_DIR/parts.json (outlines in atlas pixels)
"""
import sys, json, math, numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd
src, out = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); H, W, _ = im.shape
bg = np.median(im[:20, :20].reshape(-1, 3), 0)
fg = nd.binary_fill_holes(nd.binary_closing(np.abs(im - bg).sum(2) > 30, iterations=2))
lab, n = nd.label(fg); sz = nd.sum(fg, lab, range(1, n + 1)); keep = list(np.argsort(sz)[-2:] + 1)
keep.sort(key=lambda k: np.where(lab == k)[1].mean())           # left wing first (the upper one), then the right (lower)
# pad the membrane colour 12 px past each outline (no grey bleeding in at mip levels), grey elsewhere
mask = np.isin(lab, keep); idx = nd.distance_transform_edt(~mask, return_distances=False, return_indices=True)
pad = im[idx[0], idx[1]]; near = nd.distance_transform_edt(~mask) < 12
atlas = np.where(mask[..., None], im, np.where(near[..., None], pad, bg))
outlines = []
for k in keep:
    m = lab == k; ys, xs = np.where(m); cy, cx = ys.mean(), xs.mean(); pts = []
    for i in range(72):   # polar sampling from the centre: the wings are teardrops, every ray leaves the outline once
        a = 2 * math.pi * i / 72; dx, dy = math.cos(a), math.sin(a); r = 0
        while True:
            x, y = int(round(cx + dx * (r + 1))), int(round(cy + dy * (r + 1)))
            if not (0 <= x < W and 0 <= y < H) or not m[y, x]: break
            r += 1
        pts.append([cx + dx * (r - 1.5), cy + dy * (r - 1.5)])
    root = [float(xs[ys.argmax()]), float(ys.max())]; tip = [float(xs[ys.argmin()]), float(ys.min())]
    outlines.append({"poly": pts, "root": root, "tip": tip})
# the hoop's wood: a strip x 800..1010, its length along y (u round the ring), honey-brown grain + green thread wraps
rng = np.random.default_rng(7); X0, X1 = 800, 1010
yy, xx = np.mgrid[0:H, X0:X1].astype(np.float32)
grain = 0.5 + 0.5 * np.sin(yy * 0.9 + 6 * np.sin(xx * 0.05) + rng.normal(0, 0.3, yy.shape).cumsum(0) * 0.02)
wood = np.stack([128 + 30 * grain, 90 + 20 * grain, 58 + 12 * grain], -1)
# green thread wound round the wood as on her card: thin diagonal windings everywhere, denser wraps in 8 bands
wind = ((yy + (xx - X0) * 0.45) % 22) < 6
band = (np.floor(yy / 128) % 1 == 0) & ((yy % 128) < 40) & (((yy + (xx - X0) * 0.45) % 9) < 6)
thr = wind | band
shade = 0.82 + 0.18 * np.cos((xx - X0) / (X1 - X0) * 2 * np.pi)[..., None]          # rounder: darker on the ring's inner side
thread = np.stack([140 + 0 * yy, 222 + 0 * yy, 172 + 0 * yy], -1)
atlas[:, X0:X1] = np.where(thr[..., None], thread, wood) * shade
# the loose threads (hand to hoop, across the hoop): one flat bright-mint strip
S0, S1 = 770, 790; atlas[:, S0:S1] = (175, 245, 205)
Image.fromarray(atlas.clip(0, 255).astype(np.uint8)).save(f"{out}/parts.png")
# glow (the game's _glow map, same layout): the thread on the hoop shines, the loose threads shine fully
g = np.zeros_like(atlas); g[:, X0:X1] = np.where(thr[..., None], (60, 200, 120), 0); g[:, S0:S1] = (110, 255, 170)
Image.fromarray(g.astype(np.uint8)).save(f"{out}/parts_glow.png")
json.dump({"size": [W, H], "wings": outlines, "hoop_strip": [X0, X1], "thread_strip": [S0, S1]}, open(f"{out}/parts.json", "w"))
print("[parts-tex] wings", [len(o["poly"]) for o in outlines], "->", out)
