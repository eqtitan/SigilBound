# Finishes a render of the home town: python town_grade.py IN.exr OUT.jpg [gain]
# Mist from IN_pos.exr, glow round the lights, tone, colour and a vignette (docs/sigilbound/art/TOWN.md).
import sys, os, math

os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import bpy, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

i = bpy.data.images.load(sys.argv[1])
w, h = i.size
a = np.zeros(w * h * 4, np.float32)
i.pixels.foreach_get(a)
a = a.reshape(h, w, 4)[::-1, :, :3] * float(sys.argv[3] if len(sys.argv) > 3 else 1)
from scipy.ndimage import zoom

pp = sys.argv[1].replace(".exr", "_pos.exr")
P = None
if os.path.exists(pp):
    q = bpy.data.images.load(pp)
    P = np.zeros(w * h * 4, np.float32)
    q.pixels.foreach_get(P)
    P = P.reshape(h, w, 4)[::-1, :, :3] - 100
    sky = P[..., 2] < -50
    P[sky] = (0, 60, 0)

    def nz(x, y, sd, sc):
        t = np.random.default_rng(sd).uniform(0, 1, (64, 64))
        u, v = (x * sc) % 64, (y * sc) % 64
        i, j = u.astype(int) % 64, v.astype(int) % 64
        f, g_ = u - np.floor(u), v - np.floor(v)
        f = f * f * (3 - 2 * f)
        g_ = g_ * g_ * (3 - 2 * g_)
        I, J = (i + 1) % 64, (j + 1) % 64
        return (t[j, i] * (1 - f) + t[j, I] * f) * (1 - g_) + (t[J, i] * (1 - f) + t[J, I] * f) * g_

    x_, y_, z_ = P[..., 0], P[..., 1], P[..., 2]
    n = sum(nz(x_ + z_ * 0.6, y_ + z_ * 0.3, k, 0.12 * 2**k) * 0.55**k for k in range(5)) / 2.1
    edge = np.clip((np.maximum(abs(x_) / 16, np.where(y_ > 0, y_ / 10.0, -y_ / 11.0)) - 0.55) * 1.5, 0, 1)
    mist = np.clip(edge * np.exp(-np.maximum(z_, 0) / 2.2) * np.clip(n * 2.2 - 0.70, 0, 1.0), 0, 0.42) + np.clip((y_ - 11) / 40, 0, 0.30)
    mist = np.clip(mist, 0, 0.6)[..., None]
    near = np.stack([gaussian_filter(np.minimum(a[..., c], 5), 28 * w / 1170) for c in range(3)], -1)
    a = a * (1 - mist) + mist * (np.array([0.014, 0.024, 0.062]) + near * 0.30)
if P is not None:  # what stands in front of something darkens it: a soft dark line round every roof, wall and kerb
    pitch, eye = math.radians(41), np.array([-0.2, -35.060, 33.459])  # Core/Town.cs
    d = (P - eye) @ np.array([0, math.cos(pitch), -math.sin(pitch)])
    d = np.clip(d, 0, 90)
    for r, k, most in ((3, 0.55, 0.42), (14, 0.10, 0.34)):
        a = a * (1 - np.clip((d - gaussian_filter(d, r * w / 1170)) * k, 0, most))[..., None]
br = np.maximum(a - 1.2, 0)
br = np.minimum(br, 14)
s = w / 1170
bl = sum(k * np.stack([gaussian_filter(br[..., c], r * s) for c in range(3)], -1) for k, r in ((0.14, 2), (0.07, 7), (0.030, 22), (0.010, 60)))
a = a + bl
yy = np.linspace(0, 1, h)[:, None, None]
a = a + np.array([0.004, 0.007, 0.018]) * np.clip(1 - yy * 1.7, 0, 1) ** 1.6
a = a * 1.18
x = np.maximum(a, 0)
pk = x.max(-1, keepdims=True) + 1e-6
f = lambda v: (v * (2.51 * v + 0.03)) / (v * (2.43 * v + 0.59) + 0.14)
hue = x / pk
tp = f(pk)
de = np.clip((pk - 2.5) / 16, 0, 0.75)
keep = (hue * (1 - de) + de) * tp
x = 0.72 * keep + 0.28 * f(x)
l = x.mean(-1, keepdims=True)
x = l + (x - l) * 1.18
x = np.clip(x, 0, 1) ** (1 / 2.2)
# Night needs real black: a toe under the mid tones, light left alone (owner, 2026-12-27: "washed out").
l = x @ np.array([0.2126, 0.7152, 0.0722])
x *= (0.68 + 0.32 * np.clip(l / 0.42, 0, 1) ** 1.2)[..., None]
X, Y = np.meshgrid(np.linspace(-1, 1, w), np.linspace(-1, 1, h))
x *= (1 - 0.32 * np.clip((X**2 * 0.8 + Y**2 * 0.7) - 0.35, 0, 1))[..., None]
Image.fromarray((x * 255 + 0.5).astype(np.uint8)).save(sys.argv[2], quality=93)
