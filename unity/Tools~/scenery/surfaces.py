# The battlefield surface textures and the leaf atlas, made in numpy (no photo sources, no AI images: project-original).
# Authored at 2048 x 2048, shipped at 1024 (Editor/Art/SurfaceImportRules.cs: ASTC 6x6, about 0.6 MB each).
# Read by Client/Shaders/SigilScenery.shader; chosen per biome by Core/Surfaces.cs. See docs/sigilbound/art/SCENERY.md section 9.
#
#   python surfaces.py [OUT_DIR] [name ...]     (numpy, scipy, Pillow; about a minute for all of them)
#
# A surface tiles in both directions and is neutral: the painted biome colour stays the hue, the surface only multiplies it.
#   R  value     0.5 = the painted colour unchanged (the mean is 0.5 by construction, so no floor gets darker or lighter)
#   G  normal y  (0.5 = flat)
#   B  height    0 = the bottom of a crack, 1 = the top of a stone (layer blending, cavity and gloss)
#   A  normal x  (0.5 = flat)
# The leaf atlas is 2 x 2 tiles: broadleaf twig, blossom twig / pine branch, grass tuft.
#   R  value, G  how much light shines through, B  unused, A  coverage
import os, sys, math
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Resources", "Surfaces"))
N, SHIP = 2048, 1024


# ---------------- periodic building blocks
def noise(rng, lo, hi, slope=1.0, stretch=(1.0, 1.0)):
    """Band-limited noise (lo..hi cycles per tile, amplitude ~ f^-slope), periodic because it is built in frequency space. 0..1."""
    fy = np.fft.fftfreq(N, 1 / N)[:, None] * stretch[1]; fx = np.fft.rfftfreq(N, 1 / N)[None, :] * stretch[0]
    f = np.sqrt(fx * fx + fy * fy)
    amp = np.where((f >= lo) & (f <= hi), np.maximum(f, 1e-6) ** -(slope + 0.5), 0.0)
    z = rng.normal(size=f.shape) + 1j * rng.normal(size=f.shape)
    a = np.fft.irfft2(z * amp, s=(N, N)).astype(np.float32)
    a = (a - a.mean()) / (a.std() + 1e-9)
    return np.clip(0.5 + a * 0.2, 0, 1)


def warp(a, dx, dy):
    """a sampled at (x + dx, y + dy), wrapping; dx and dy in texels."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    return ndimage.map_coordinates(a, [(y + dy) % N, (x + dx) % N], order=1, mode="grid-wrap")


def cells(rng, n, sx=1.0, sy=1.0, wx=None, wy=None):
    """Periodic Voronoi of n points: distance to the nearest point, to the edge, and the cell id. sx/sy stretch the cells."""
    box = np.array([sx, sy]); pts = rng.random((n, 2)) * box
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
    if wx is not None: x, y = x + wx, y + wy
    q = np.stack([(x % 1.0) * sx, (y % 1.0) * sy], -1).reshape(-1, 2)
    d, i = cKDTree(pts, boxsize=box).query(np.minimum(q, box * (1 - 1e-7)), k=2, workers=1)
    return d[:, 0].reshape(N, N).astype(np.float32), (d[:, 1] - d[:, 0]).reshape(N, N).astype(np.float32), i[:, 0].reshape(N, N)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def blur(a, s): return ndimage.gaussian_filter(a, s, mode="wrap")


def pebbles(rng, n, size, keep, base):
    """Rounded stones laid over `base`: returns the new height, the stone mask and a value per stone."""
    d, e, i = cells(rng, n)
    r = 0.55 / math.sqrt(n) * size
    k = rng.random(n); on = (k < keep)[i]
    rad = r * (0.55 + 0.45 * rng.random(n))[i]
    dome = np.clip(1 - (d / rad) ** 2, 0, 1) * step(0, 0.0025, e)
    dome = np.where(on, np.sqrt(dome), 0)
    return dome.astype(np.float32), (dome > 0.05) & on, rng.random(n)[i].astype(np.float32)


def pack(h, value, bump, name, out):
    """Height (0..1) and value -> the packed texture. bump: how deep the relief is, in texels of height per texel."""
    h = (h - h.min()) / (h.max() - h.min() + 1e-9)
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * bump; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * bump
    inv = 1 / np.sqrt(1 + gx * gx + gy * gy)
    nx, ny = -gx * inv, gy * inv   # rows run down the picture, v runs up
    # light the value from its own relief: cavities darker, tops lighter (baked occlusion the phone never has to compute)
    cav = h - blur(h, 14)
    v = value * (1 + np.clip(cav * 1.6, -0.45, 0.3))
    for _ in range(4): v = np.clip(v * (0.5 / v.mean()), 0.04, 0.98)
    v = 0.5 + (v - 0.5) * CALM.get(name, 1)
    img = np.stack([v, ny * 0.5 + 0.5, h, nx * 0.5 + 0.5], -1)
    small = img.reshape(SHIP, N // SHIP, SHIP, N // SHIP, 4).mean((1, 3))   # a box filter keeps the tile's edges matching
    Image.fromarray((small * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(out, name + ".png"))


# How much of a busy surface's light and dark is kept: at full strength grass, soil and litter are noise behind the heroes
# (first real build, 2026-12-22). They end near the contrast of rock.
CALM = {"turf": 0.55, "soil": 0.65, "litter": 0.65, "sand": 0.6}


# ---------------- the surfaces
def rock(rng):
    wx, wy = (noise(rng, 2, 60, 1.3) - 0.5) * 0.045, (noise(rng, 2, 60, 1.3) - 0.5) * 0.045
    big_d, big_e, big_i = cells(rng, 26, 1.0, 1.7, wx, wy)
    med_d, med_e, med_i = cells(rng, 170, 1.0, 1.5, wx * 1.3, wy * 1.3)
    tilt = lambda i, n, s: (rng.random(n)[i] - 0.5) * s
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
    # every facet is a tilted plane: broken stone, not a lump
    f = tilt(big_i, 26, 0.5) + big_d * 0.9 + tilt(med_i, 170, 0.16) - med_d * 1.4
    f += 0.20 * noise(rng, 6, 300, 1.0) + 0.05 * noise(rng, 100, 900, 0.4)
    crack = np.minimum(step(0, 0.018, big_e), 0.45 + 0.55 * step(0, 0.007, med_e))
    h = f * 0.8 + 0.42 * crack
    v = (0.42 + 0.22 * noise(rng, 2, 40) + 0.16 * noise(rng, 40, 700, 0.4)) * (0.55 + 0.45 * crack) * (0.85 + 0.3 * rng.random(170)[med_i])
    return h, v, 110


def stone(rng):
    # dressed stone: shallow chisel strokes, pits, a few hairline cracks
    wx, wy = (noise(rng, 2, 16) - 0.5) * 0.08, (noise(rng, 2, 16) - 0.5) * 0.08
    _, e, _ = cells(rng, 9, 1, 1, wx * 2, wy * 2)
    crack = step(0, 0.0045, e) * 0.7 + 0.3
    chisel = noise(rng, 40, 420, 0.4, (0.35, 1.0))
    pits = noise(rng, 30, 220, 0.6); pit = 1 - step(0.70, 0.86, pits)
    h = 0.5 * noise(rng, 2, 60, 1.1) + 0.16 * chisel + 0.22 * pit + 0.2 * crack + 0.05 * noise(rng, 200, 1000, 0.3)
    v = (0.40 + 0.25 * noise(rng, 2, 30) + 0.12 * noise(rng, 60, 800, 0.3)) * (0.7 + 0.3 * pit) * (0.6 + 0.4 * crack)
    return h, v, 60


def bark(rng):
    # long plates split by deep furrows that run up the trunk (v)
    wx = (noise(rng, 3, 40, 1.2, (1.0, 1.0)) - 0.5) * 0.035
    d, e, i = cells(rng, 230, 3.4, 1.0, wx, np.zeros_like(wx))
    d2, e2, i2 = cells(rng, 900, 3.0, 1.0, wx * 1.2, np.zeros_like(wx))
    fur = step(0.0, 0.055, e); fine = step(0, 0.022, e2)
    fibre = noise(rng, 60, 900, 0.5, (1.0, 7.0))
    h = 0.55 * fur + 0.16 * fine * fur + 0.16 * fibre + 0.12 * rng.random(230)[i] + 0.08 * noise(rng, 4, 80)
    v = (0.34 + 0.2 * noise(rng, 2, 30) + 0.2 * fibre) * (0.38 + 0.62 * fur) * (0.8 + 0.4 * rng.random(230)[i])
    return h, v, 95


def wood(rng):
    # five weathered boards across the tile, grain along v, a nail or two
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
    b = 5; bx = x * b; bi = np.floor(bx).astype(int); fx = bx - bi
    gap = step(0, 0.035, np.minimum(fx, 1 - fx))
    shift = rng.random(b)[bi]
    grain = noise(rng, 30, 900, 0.5, (1.0, 14.0)); ring = noise(rng, 6, 80, 0.8, (1.0, 7.0))
    lines = 0.5 + 0.5 * np.sin((ring * 9 + fx * 2.2 + shift * 7) * 2 * math.pi)
    h = 0.5 * gap + 0.12 * grain + 0.13 * lines + 0.10 * shift + 0.05 * noise(rng, 3, 30)
    v = (0.32 + 0.14 * lines + 0.24 * grain + 0.1 * noise(rng, 2, 20)) * (0.35 + 0.65 * gap) * (0.78 + 0.44 * shift)
    for _ in range(9):
        k = rng.integers(b); cx, cy = (k + (0.18 if rng.random() < 0.5 else 0.82)) / b, rng.random()
        r = np.hypot(x - cx, np.abs(y - cy)) * N
        v = np.where(r < 13, v * 0.35, v); h = np.where(r < 13, h + 0.12 * np.clip(1 - r / 13, 0, 1), h)
    return h, v, 60


def soil(rng):
    base = 0.6 * noise(rng, 2, 120, 1.0) + 0.25 * noise(rng, 60, 900, 0.4)
    h, v = base * 0.55, 0.36 + 0.24 * noise(rng, 2, 40) + 0.16 * noise(rng, 100, 1000, 0.2)
    for n, size, keep, up in ((5200, 0.95, 0.5, 0.10), (900, 0.95, 0.34, 0.20), (150, 0.8, 0.22, 0.34)):
        dome, m, tone = pebbles(rng, n, size, keep, base)
        h = np.maximum(h, np.where(m, h * 0.4 + dome * up + 0.18, 0)); v = np.where(m, 0.40 + 0.36 * tone, v * (1 - 0.35 * step(0, 0.02, blur(m.astype(np.float32), 9)) ))
    return h, v, 75


def sand(rng):
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
    # wind ripples: a sine across the tile, bent by low noise (whole numbers of waves, so it tiles)
    # small and shallow: at 15 waves and full depth a teal shore read as water (third real build)
    ph = 26 * y + 5 * x + (noise(rng, 1, 6, 1.4) - 0.5) * 4.2
    r = 0.5 + 0.5 * np.sin(2 * math.pi * ph); r = r ** 0.75
    fade = step(0.35, 0.8, noise(rng, 1, 5, 1.0))
    h = 0.30 * r * (0.2 + 0.8 * fade) + 0.35 * noise(rng, 2, 60) + 0.09 * noise(rng, 200, 1000, 0.1)
    v = 0.42 + 0.10 * r * fade + 0.12 * noise(rng, 2, 40) + 0.14 * noise(rng, 250, 1024, 0.0)
    dome, m, tone = pebbles(rng, 1500, 0.55, 0.07, h)
    h = np.where(m, h + dome * 0.14, h); v = np.where(m, 0.35 + 0.45 * tone, v)
    return h, v, 34


def cracked(rng):
    # sun-baked earth: plates curling at the edge, dust and chips in the gaps
    wx, wy = (noise(rng, 3, 60) - 0.5) * 0.05, (noise(rng, 3, 60) - 0.5) * 0.05
    d, e, i = cells(rng, 70, 1, 1, wx, wy); d2, e2, _ = cells(rng, 420, 1, 1, wx * 1.4, wy * 1.4)
    plate = step(0.002, 0.016, e) * (0.72 + 0.28 * step(0, 0.006, e2))
    h = 0.62 * plate + 0.10 * np.clip(1 - e * 14, 0, 1) * plate + 0.12 * rng.random(70)[i] + 0.14 * noise(rng, 4, 200, 0.9) + 0.03 * noise(rng, 200, 1000, 0.2)
    v = (0.40 + 0.2 * noise(rng, 2, 40) + 0.12 * noise(rng, 80, 900, 0.3)) * (0.36 + 0.64 * plate) * (0.86 + 0.28 * rng.random(70)[i])
    dome, m, tone = pebbles(rng, 2600, 0.7, 0.16, h)
    h = np.where(m, np.maximum(h, 0.3) + dome * 0.12, h); v = np.where(m, 0.38 + 0.4 * tone, v)
    return h, v, 70


def stamp(H, V, x, y, hh, vv, a):
    """Lay a small sprite (height, value, coverage) with its centre at (x, y), wrapping, highest wins."""
    n, m = hh.shape; ys = (np.arange(n) + int(y) - n // 2) % N; xs = (np.arange(m) + int(x) - m // 2) % N
    ix = np.ix_(ys, xs); top = (hh >= H[ix]) & (a > 0.5)
    H[ix] = np.where(top, hh, H[ix]); V[ix] = np.where(top, vv, V[ix])


def turf(rng):
    # short grass seen from above: fifteen thousand blades laid in clumps over dark soil
    H = 0.12 * noise(rng, 2, 100); V = 0.16 + 0.12 * noise(rng, 10, 500, 0.5)
    lean = noise(rng, 1, 5); lush = noise(rng, 2, 14)
    ang = lean * 2 * math.pi * 1.5
    for k in range(15000):
        x, y = rng.random(2) * N; a = ang[int(y), int(x)] + rng.normal() * 0.75
        L = 40 + 46 * rng.random() * (0.5 + lush[int(y), int(x)]); w = 3.6 + 3.0 * rng.random(); bend = rng.normal() * 0.35
        R = int(L * 0.62) + 5; yy, xx = np.mgrid[-R:R + 1, -R:R + 1].astype(np.float32)
        u = (xx * math.cos(a) + yy * math.sin(a)) / L + 0.5; s = -xx * math.sin(a) + yy * math.cos(a) - bend * L * (u - 0.5) ** 2 * 2
        ww = w * np.sqrt(np.clip(1 - u, 0, 1)) + 0.4
        cov = (np.abs(s) < ww) & (u > 0) & (u < 1)
        z = 0.18 + 0.62 * k / 15000 * (0.6 + 0.6 * lush[int(y), int(x)])
        tone = 0.30 + 0.30 * rng.random() + 0.25 * lush[int(y), int(x)]
        stamp(H, V, x, y, z + 0.16 * u - 0.05 * np.abs(s) / ww, tone * (0.55 + 0.6 * u) * (1 - 0.25 * (s > 0)), cov)
    return H, V, 34


def leaf_shape(u, s):
    """A leaf in its own frame: u along the midrib 0..1, s across in leaf lengths. Inside where |s| < the outline."""
    return 0.30 * np.clip(np.sin(np.clip(u, 0, 1) ** 0.8 * math.pi), 0, 1) ** 0.9


def litter(rng):
    # forest floor: fallen leaves over soil, a few twigs
    H = 0.22 * noise(rng, 2, 120) + 0.06 * noise(rng, 100, 900, 0.3); V = 0.22 + 0.18 * noise(rng, 4, 300, 0.6)
    drift = noise(rng, 2, 9)
    for k in range(4200):
        x, y = rng.random(2) * N
        if rng.random() > 0.25 + 1.1 * step(0.35, 0.65, drift[int(y), int(x)]): continue
        a = rng.random() * 2 * math.pi; L = 58 + 62 * rng.random(); R = int(L * 0.62) + 3; curl = rng.normal() * 0.25
        yy, xx = np.mgrid[-R:R + 1, -R:R + 1].astype(np.float32)
        u = (xx * math.cos(a) + yy * math.sin(a)) / L + 0.5; s = (-xx * math.sin(a) + yy * math.cos(a)) / L - curl * (u - 0.5) ** 2
        w = leaf_shape(u, s) * (0.8 + 0.4 * rng.random()); cov = (np.abs(s) < w) & (u > 0) & (u < 1)
        rib = np.exp(-(s / 0.012) ** 2); vein = 0.5 + 0.5 * np.cos((u * 9 - np.abs(s) * 9) * 2 * math.pi)
        z = 0.25 + 0.6 * k / 4200
        hh = z + 0.10 * np.abs(s) / 0.3 + 0.03 * rib; vv = (0.30 + 0.5 * rng.random()) * (0.86 + 0.14 * vein) * (1 + 0.35 * rib)
        # a contact shadow first, so leaves lie on each other
        stamp(H, V, x + 5, y + 6, np.full_like(hh, z - 0.02), np.full_like(hh, 0.13), cov); stamp(H, V, x, y, hh, vv, cov)
    for k in range(70):
        x, y = rng.random(2) * N; a = rng.random() * 2 * math.pi; L = 110 + 170 * rng.random(); R = int(L * 0.55); w = 3 + 4 * rng.random(); bend = rng.normal() * 0.2
        yy, xx = np.mgrid[-R:R + 1, -R:R + 1].astype(np.float32)
        u = (xx * math.cos(a) + yy * math.sin(a)) / L + 0.5; s = -xx * math.sin(a) + yy * math.cos(a) - bend * L * (u - 0.5) ** 2
        cov = (np.abs(s) < w * (1.2 - 0.6 * u)) & (u > 0) & (u < 1)
        stamp(H, V, x, y, 0.9 - 0.12 * (s / w) ** 2, (0.24 + 0.2 * rng.random()) * (1.1 - 0.3 * (s > 0)), cov)
    return H, V, 34


def mud(rng):
    # wet ground: smooth lumps, footprints of water between them, blades and roots pressed in
    base = noise(rng, 2, 40, 1.2); wet = 1 - step(0.30, 0.42, base)
    h = np.where(wet > 0, np.maximum(base, 0.34), base) * 0.8 + (1 - wet) * (0.14 * noise(rng, 30, 500, 0.8) + 0.05 * noise(rng, 200, 1000, 0.2))
    v = (0.42 + 0.22 * noise(rng, 3, 60) + 0.12 * noise(rng, 80, 900, 0.3)) * (1 - 0.22 * wet)
    dome, m, tone = pebbles(rng, 1800, 0.8, 0.14, h)
    h = np.where(m, np.maximum(h, 0.36) + dome * 0.10, h); v = np.where(m, 0.3 + 0.4 * tone, v)
    return h, v, 60


SURF = dict(rock=rock, stone=stone, bark=bark, wood=wood, soil=soil, sand=sand, cracked=cracked, turf=turf, litter=litter, mud=mud)


# ---------------- the leaf atlas
def leaf(dr, x, y, a, L, w, tone, thru, ss):
    pts = []
    for side in (1, -1):
        us = np.linspace(0, 1, 9) if side == 1 else np.linspace(1, 0, 9)
        for u in us:
            s = side * w * math.sin(u ** 0.8 * math.pi) ** 0.9
            pts.append((x + (u * L * math.cos(a) - s * L * math.sin(a)), y + (u * L * math.sin(a) + s * L * math.cos(a))))
    q = lambda k: int(max(0, min(255, k)))
    half = pts[:9]; other = pts[9:]
    dr.polygon(pts, fill=(q(tone * 255), q(thru * 255), 0, 255))
    dr.polygon(half + [(x, y)], fill=(q(tone * 214), q(thru * 230), 0, 255))   # the half turned from the light
    dr.line([(x, y), (x + L * 0.92 * math.cos(a), y + L * 0.92 * math.sin(a))], fill=(q(tone * 300), q(thru * 160), 0, 255), width=max(1, int(L * 0.022)))


def tile_broad(rng, T):
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0)); dr = ImageDraw.Draw(im); c = T / 2
    n = 150
    for k in range(n):   # back to front: dark inner leaves first, bright outer ones last
        f = k / n; r = T * 0.36 * math.sqrt(rng.random()) * (1.0 - 0.15 * f); t = rng.random() * 2 * math.pi
        if k % 3 == 0: r *= 0.35
        x, y = c + r * math.cos(t), c + r * math.sin(t) * 0.92
        a = (t if k % 3 else rng.random() * 6.3) + rng.normal() * 0.7 + 0.25; L = T * (0.095 + 0.055 * rng.random())
        leaf(dr, x, y, a, L, 0.27 + 0.07 * rng.random(), (0.30 + 0.42 * f) * (0.8 + 0.4 * rng.random()) * (1.08 - 0.25 * y / T), 0.35 + 0.6 * f, 1)
    return im


def tile_blossom(rng, T):
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0)); dr = ImageDraw.Draw(im); c = T / 2; n = 120
    for k in range(26):
        t = rng.random() * 2 * math.pi; r = T * 0.12 * rng.random()
        dr.line([(c + r * math.cos(t), c + r * math.sin(t)), (c + T * 0.33 * math.cos(t), c + T * 0.33 * math.sin(t))], fill=(46, 20, 0, 255), width=int(T * 0.006))
    for k in range(n):
        f = k / n; r = T * 0.38 * math.sqrt(rng.random()); t = rng.random() * 2 * math.pi
        x, y = c + r * math.cos(t), c + r * math.sin(t); L = T * (0.030 + 0.018 * rng.random()); a0 = rng.random() * 6.3
        tone = (0.42 + 0.42 * f) * (0.86 + 0.28 * rng.random())
        for p in range(5):
            leaf(dr, x, y, a0 + p * 2 * math.pi / 5, L * 1.25, 0.42, tone * (1.0 if p % 2 else 0.92), 0.85, 1)
        dr.ellipse([x - L * 0.22, y - L * 0.22, x + L * 0.22, y + L * 0.22], fill=(int(tone * 150), 120, 0, 255))
    return im


def tile_pine(rng, T):
    # one drooping branch, base at the bottom centre: a stem with side twigs, needles both sides
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0)); dr = ImageDraw.Draw(im)
    def twig(x, y, a, L, tone):
        steps = max(6, int(L / (T * 0.0075)))
        for i in range(steps):
            f = i / steps; px, py = x + L * f * math.cos(a), y + L * f * math.sin(a)
            nl = T * 0.040 * (1.05 - 0.6 * f)
            for sd in (-1, 1):
                b = a + sd * (0.75 + 0.25 * rng.random()); k = tone * (0.65 + 0.7 * rng.random())
                dr.line([(px, py), (px + nl * math.cos(b), py + nl * math.sin(b))], fill=(int(255 * min(1, k)), int(90 + 110 * f), 0, 255), width=max(2, int(T * 0.0052)))
        dr.line([(x, y), (x + L * math.cos(a), y + L * math.sin(a))], fill=(int(70 * tone + 30), 20, 0, 255), width=max(2, int(T * 0.006)))
    base = (T * 0.5, T * 0.985); up = -math.pi / 2
    for lay, tone in ((0, 0.34), (1, 0.66)):
        for i in range(8):
            f = (i + 0.5 * lay) / 8.5; y = base[1] - T * 0.93 * f; L = T * 0.46 * (1 - f) ** 0.8 * (0.62 + 0.5 * rng.random()) + T * 0.05
            for sd in (-1, 1): twig(base[0] + rng.normal() * 3, y, up + sd * (0.92 - 0.35 * f + rng.normal() * 0.12), L, tone * (0.85 + 0.3 * rng.random()))
        twig(*base, up, T * 0.93, tone)
    return im


def tile_grass(rng, T):
    # a tuft: blades from the bottom edge, arching out, dark at the root
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0)); dr = ImageDraw.Draw(im); n = 40
    for k in range(n):
        f = k / n; x0 = T * (0.5 + 0.30 * (rng.random() - 0.5) * 1.6); lean = (x0 / T - 0.5) * 1.5 + rng.normal() * 0.22
        H = T * (0.45 + 0.5 * rng.random()) * (1 - 0.55 * abs(lean)); w = T * (0.016 + 0.012 * rng.random()); tone = (0.55 + 0.4 * f) * (0.7 + 0.6 * rng.random())
        prev = None
        for i in range(13):
            t = i / 12; x = x0 + lean * T * 0.62 * t ** 1.9; y = T - H * (t - 0.16 * abs(lean) * t * t); ww = w * (1 - t ** 1.7) + 0.6
            if prev: 
                c = (int(255 * min(1, tone * (0.22 + 0.95 * t))), int(255 * (0.25 + 0.7 * t)), 0, 255)
                dr.polygon([(prev[0] - prev[2], prev[1]), (prev[0] + prev[2], prev[1]), (x + ww, y), (x - ww, y)], fill=c)
                dr.line([(prev[0], prev[1]), (x, y)], fill=(min(255, int(c[0] * 1.25)), c[1], 0, 255), width=max(1, int(ww * 0.5)))
            prev = (x, y, ww)
    return im


def leaves(out):
    T = N // 2; atlas = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    # tile origins in the picture; v runs up, so the picture's bottom row is v 0..0.5 (Core/Foliage.Tile)
    for fn, seed, at in ((tile_broad, 1, (0, T)), (tile_blossom, 2, (T, T)), (tile_pine, 3, (0, 0)), (tile_grass, 4, (T, 0))):
        im = fn(np.random.default_rng(seed), T * 2).resize((T, T), Image.LANCZOS)
        a = np.asarray(im).astype(np.float32) / 255
        # spread the leaf colours into the empty texels, so no dark fringe shows at a leaf's edge or in the small mips
        rgb, al = a[..., :3] * a[..., 3:], a[..., 3]
        for s in (2, 6, 20, 60):
            w = ndimage.gaussian_filter(al, s); fill = np.stack([ndimage.gaussian_filter(rgb[..., k], s) for k in range(3)], -1) / np.maximum(w, 1e-4)[..., None]
            m = (al < 0.02) & (w > 1e-3); rgb[m] = fill[m]; al = np.where(m, 0.02, al)
        px = np.where(a[..., 3:] > 0.02, a[..., :3], rgb)
        edge = 6; keep = np.zeros((T, T), np.float32); keep[edge:-edge, edge:-edge] = 1
        if fn in (tile_pine, tile_grass): keep[-edge:, edge:-edge] = 1
        atlas.paste(Image.fromarray((np.clip(np.concatenate([px, (a[..., 3] * keep)[..., None]], -1), 0, 1) * 255).astype(np.uint8), "RGBA"), at)
    atlas.resize((SHIP, SHIP), Image.BOX).save(os.path.join(out, "leaves.png"))


def make(job):
    name, out = job
    if name == "leaves": leaves(out)
    else:
        h, v, bump = SURF[name](np.random.default_rng(sum(map(ord, name)) * 7919))
        pack(h.astype(np.float32), v.astype(np.float32), bump, name, out)
    return name


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    names = sys.argv[2:] or [*SURF, "leaves"]
    os.makedirs(out, exist_ok=True)
    with ProcessPoolExecutor(min(4, os.cpu_count() or 1)) as ex:
        for n in ex.map(make, [(n, out) for n in names]): print("wrote", n, flush=True)
