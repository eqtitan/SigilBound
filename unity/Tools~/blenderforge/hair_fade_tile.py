"""The shared hair-fade tile (owner 2026-12-05: "finer, own texture" - approved): 256x256 RGBA, tileable, 8 cm of scalp
(models/hair_fade_uv.mjs TILE_M). R = coverage (0 gap, 1 hair), G = the hair's fade threshold (constant along and across
one hair: a hair shows where the local fade COLOR_0.r > G, so the hairs thin out toward the hairline), B = position along
the hair (0 root, 1 tip: the shader draws roots darker), A = 0.

v2 (2026-12-05, real build 47512841748 + the hero-shading session's reading of the channels): the first tile had strands
about 1 texel wide that crossed each other and covered 98% of the tile, so the threshold changed texel by texel like noise;
bilinear filtering averaged neighbouring strands' thresholds into a blur and the cut followed its contours - soft blobs up
close, no strands. Now:
  - strands 3-4 texels wide (about 1 mm), pointing down the head (+y) with a little jitter, never crossing or touching;
  - real gaps: coverage near 60% of texels, R = 1 inside a strand with a 1-texel soft edge down to 0;
  - G and B constant across a strand's width and dilated 2 texels into the gap round it, so filtering at a strand's edge
    never mixes in a neighbour's threshold.

    bpyenv/Scripts/python hair_fade_tile.py OUT.png   (write unity/Assets/Resources/HairFadeTile.bytes: a PNG by content)
"""
import sys, numpy as np
from PIL import Image

N = 256; rng = np.random.default_rng(11)
cov = np.zeros((N, N)); thr = np.zeros((N, N)); pos = np.zeros((N, N)); owner = np.full((N, N), -1)
yy, xx = np.mgrid[0:N, 0:N].astype(float)
# Packed, not scattered (random placement that keeps strands apart stops at about 40% coverage): COLS lanes down the tile
# that all share one gentle sideways wave, so strands run side by side and can never cross; in each lane strands follow one
# another root to tip with a short gap. The lane pitch (N / COLS = 6.4 texels) against a 3-4 texel strand gives ~60% coverage.
COLS = 40; pitch = N / COLS
wave = 1.6 * np.sin(2 * np.pi * yy / N) + 0.8 * np.sin(2 * np.pi * 3 * yy / N + 1.3)   # tileable in y
lane = np.floor(((xx - wave) % N) / pitch).astype(int) % COLS
lx = ((xx - wave) % N) - (lane + 0.5) * pitch                                           # signed distance to the lane centre
placed = 0
for c in range(COLS):
    y = rng.uniform(0, 40); segs = []
    while y < N - 30:
        L = rng.uniform(36, 84); L = min(L, N - y - rng.uniform(3, 6)) if y + L > N - 34 else L
        segs.append((y, L)); y += L + rng.uniform(3, 6)
    off = rng.uniform(0, N)                                                              # lanes start at different heights
    for (y0, L) in segs:
        half = rng.uniform(1.5, 2.0); g = rng.random(); jit = rng.uniform(-0.5, 0.5)
        ry = (yy - y0 - off) % N
        m = (lane == c) & (ry < L)
        d = np.abs(lx - jit)
        end = np.minimum(ry, L - ry)                                                     # rounded ends
        a = np.clip(np.minimum(half + 1.0 - d, end + 0.5), 0, 1)
        sel = m & (a > 0)
        cov[sel] = a[sel]; thr[sel] = g; pos[sel] = (ry / L)[sel]; owner[sel] = placed; placed += 1

# dilate G and B two texels into the gaps (nearest strand's values), never across into another strand
have = owner >= 0
for _ in range(2):
    acc_g = np.zeros((N, N)); acc_b = np.zeros((N, N)); cnt = np.zeros((N, N))
    for sy, sx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
        h = np.roll(np.roll(have, sy, 0), sx, 1)
        acc_g += np.roll(np.roll(thr, sy, 0), sx, 1) * h; acc_b += np.roll(np.roll(pos, sy, 0), sx, 1) * h; cnt += h
    new = ~have & (cnt > 0)
    thr[new] = acc_g[new] / cnt[new]; pos[new] = acc_b[new] / cnt[new]; have = have | new
thr[~have] = 1.0   # deep gaps: never a hair (coverage is 0 there anyway)

img = np.stack([cov, thr, pos, np.zeros_like(cov)], -1)
Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(sys.argv[1], format="PNG", optimize=True)
print(sys.argv[1], f"strands {placed}, coverage (R > 0.25) {(cov > 0.25).mean():.2f}, solid (R = 1) {(cov >= 0.999).mean():.2f}")
