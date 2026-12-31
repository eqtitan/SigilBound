# The town's live effects atlas (1024 x 1024, colour with alpha): 16 flame frames, glow, spark, smoke, flake, ring, swirl,
# a beam that stands over a waiting reward and the arrow of the way to the next step. python town_fx.py out.png
import sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

A = np.zeros((1024, 1024, 4), np.float32)


def put(x, y, im):
    h, w = im.shape[:2]
    A[y : y + h, x : x + w] = im


def tile(seed, n=128, s=(2.0, 4.0, 8.0, 16.0)):  # noise that repeats
    r = np.random.default_rng(seed)
    o = np.zeros((n, n))
    for k, q in enumerate(s):
        m = r.uniform(size=(int(q), int(q)))
        y, x = np.mgrid[0:n, 0:n] / n * q
        o += map_coordinates(m, [y, x], order=1, mode="grid-wrap") * 0.6**k
    return (o - o.min()) / np.ptp(o)


n = 128
Y, X = np.mgrid[0:n, 0:n]
u = (X + 0.5) / n * 2 - 1
v = 1 - (Y + 0.5) / n  # v: 0 at the foot
N1, N2 = tile(1), tile(2)


def smp(N, x, y):
    return map_coordinates(N, [(y % 1) * n, (x % 1) * n], order=1, mode="grid-wrap")


for f in range(16):
    t = f / 16
    sx = (smp(N1, u * 0.35 + 0.5, -v * 0.5 + 1 * t + 0.0) - 0.5) * (0.25 + v) * 1.05
    w = 0.50 * np.clip(v * 7, 0, 1) ** 0.5 * (1 - v) ** 0.75 + 0.02
    d = 1 - np.abs(u + sx) / w
    er = smp(N2, u * 0.45 + sx * 0.3, -v * 0.7 + 2 * t)
    k = np.clip(d * 1.5 - (er - 0.25) * v * 1.9, 0, 1) * np.clip((1 - v) * 4, 0, 1) * np.clip(v * 12, 0, 1)
    k = gaussian_filter(k, 1.0)
    hot = np.clip(k * 1.5 - v * 0.7, 0, 1)[..., None]
    c = np.array([1.0, 0.30, 0.05]) * (1 - hot) + np.array([1.0, 0.78, 0.36]) * hot
    put((f % 8) * 128, (f // 8) * 128, np.dstack([c, np.clip(k * 1.25, 0, 1)]))
R = np.hypot(u, (Y + 0.5) / n * 2 - 1)
W = np.ones((n, n, 3))
put(0, 256, np.dstack([W, np.clip(np.exp(-(R**2) * 4.2) - 0.015, 0, 1) * np.clip((1 - R) * 3, 0, 1)]))
put(128, 256, np.dstack([W, np.clip(np.exp(-(R**2) * 22) + 0.35 * np.exp(-(R**2) * 5) - 0.004, 0, 1) * np.clip((1 - R) * 4, 0, 1)]))
for i in (0, 1):
    q = tile(5 + i, 128, (3.0, 6.0, 12.0))
    put(256 + 128 * i, 256, np.dstack([W, np.clip((1 - R**1.4) * (0.35 + q) - 0.25, 0, 1)]))
put(512, 256, np.dstack([W, np.clip((1 - R * 1.25) * 2.2, 0, 1)]))
put(640, 256, np.dstack([W, np.exp(-(((R - 0.82) / 0.045) ** 2))]))
put(768, 256, np.dstack([W, np.clip(np.exp(-(R**2) * 3.0) - 0.045, 0, 1)]))
put(0, 384, np.dstack([W, np.exp(-((u / (0.30 + 0.25 * v)) ** 2)) * np.clip(v * 9, 0, 1) * (1 - v) ** 1.3 * np.clip((1 - abs(u)) * 5, 0, 1)]))
arrow = np.maximum(abs(u) * 0.62 + abs(v * 2 - 1.22 + abs(u) * 0.95) * 1.55, abs(u) * 1.02)  # a chevron that points up, with soft edges
put(128, 384, np.dstack([W, np.clip((0.80 - arrow) * 3.6, 0, 1) * 0.86 + 0.14 * np.clip(1 - R, 0, 1)]))
m = 512
y, x = (np.mgrid[0:m, 0:m] + 0.5) / m * 2 - 1
r = np.hypot(x, y)
a = np.arctan2(y, x)
q = map_coordinates(tile(9, 256), [(np.sin(a) * r * 0.5 + 0.5) * 255, (np.cos(a) * r * 0.5 + 0.5) * 255], order=1, mode="grid-wrap")
s = np.sin(a * 3 + np.log(r + 0.06) * 5.5 + q * 4.0)
s = np.clip((s + 0.5) / 1.5, 0, 1) ** 2.2
e = (s * (0.3 + q) + np.clip(1 - r / 0.45, 0, 1) ** 2 * 1.5) * np.clip((1 - r) * 7, 0, 1)
k = np.clip(e * 0.7, 0, 1)[..., None]
put(0, 512, np.dstack([np.array([0.22, 0.07, 1.0]) * (1 - k) + np.array([0.86, 0.62, 1.0]) * k, np.clip(e, 0, 1)]))
q = tile(12, 512, (3.0, 6.0, 12.0, 24.0))
put(512, 512, np.dstack([np.ones((m, m, 3)), np.clip((1 - (x**2 + (y * 1.05) ** 2)) * 1.2, 0, 1) * gaussian_filter(np.clip(q * 1.7 - 0.45, 0, 1), 12)]))
Image.fromarray((np.clip(A, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(sys.argv[1])
