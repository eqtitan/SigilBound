"""The shared hair-fade tile (owner 2026-12-05: "finer, own texture" - approved): 256x256 RGBA, tileable, 2 cm of scalp.
R = coverage (0 gap, 1 hair), G = the hair's fade threshold (constant along one hair: a hair shows where the local fade
COLOR_0.r > G, so the hairs thin out toward the hairline), B = position along the hair (0 root, 1 tip: the shader draws
roots darker), A = 0. Hairs 2.2-5 mm long, mostly pointing down the head (the image's +y), slightly jittered.
Data layout agreed with the hero-shading session (hero shader owner), 2026-12-05.

    bpyenv/Scripts/python hair_fade_tile.py OUT.png [hairs]
"""
import sys, numpy as np
from PIL import Image
N = 256; rng = np.random.default_rng(11)
cov = np.zeros((N, N)); thr_ = np.ones((N, N)); pos = np.zeros((N, N))
nh = int(sys.argv[2]) if len(sys.argv) > 2 else 2600
for _ in range(nh):
    x0, y0 = rng.random() * N, rng.random() * N
    L = rng.uniform(28, 64); ang = np.radians(90 + rng.normal(0, 14))
    dx, dy = np.cos(ang), np.sin(ang); thr = rng.random(); wid = rng.uniform(0.7, 1.3)
    for t in np.linspace(0, 1, int(L * 2)):
        xi, yi = int(x0 + dx * L * t) % N, int(y0 + dy * L * t) % N
        a = min(1.0, (1 - abs(t - 0.5) * 0.4) * wid)
        if a >= cov[yi, xi]: cov[yi, xi] = a; thr_[yi, xi] = thr; pos[yi, xi] = t
        xj = (xi + 1) % N
        if cov[yi, xj] < a * 0.5: cov[yi, xj] = a * 0.5; thr_[yi, xj] = thr; pos[yi, xj] = t
img = np.stack([cov, thr_, pos, np.zeros_like(cov)], -1)
Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(sys.argv[1], optimize=True)
print(sys.argv[1], "coverage %.2f" % (cov > 0.3).mean())
