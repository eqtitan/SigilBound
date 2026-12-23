"""Ysolde's face paint: one clean hairline at her left temple instead of ragged scraps (the reviewer's "orange patch"), the
stray lash block at that eye's outer corner, and two dark flecks beside her right eye. Paint only; run once, in place.

    py ysolde_temple.py SB_Hero_ysolde_HD_albedo.jpg
"""
import sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as gf
p = sys.argv[1]; A = np.asarray(Image.open(p).convert("RGB")).astype(float); H, W = A.shape[:2]; y, x = np.mgrid[0:H, 0:W].astype(float)
R, G, B = A[..., 0], A[..., 1], A[..., 2]; ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))


def near(good, s):
    w = gf(good.astype(float), s); return np.stack([gf(A[..., k] * good, s) for k in range(3)], -1) / np.maximum(w, 1e-6)[..., None]


face = (x > 1100) & (x < 1450) & (y > 340) & (y < 520)
skin = face & (R > 172) & (G > 105) & (G < 150) & (B > 80) & (B < 125); hair = face & (R < 78) & (B < 45) & ((x > 1428) | (y < 366) | (x < 1125))
cs, ch = near(skin, 9), near(hair, 9); keep = A.copy()
# her left temple: the hairline as one curve, x at each height
line = np.interp(y[:, 0], [352, 356, 362, 370, 380, 392, 405, 420, 440, 455, 468, 482, 497], [1378, 1388, 1398, 1408, 1415, 1420, 1423, 1425, 1424, 1424, 1426, 1430, 1431])[:, None]
t = ss(-2.5, 2.5, x - line)[..., None]; new = cs * (1 - t) + ch * t
w = ss(1384, 1402, x) * (1 - ss(1434, 1440, x)) * ss(354, 360, y) * (1 - ss(484, 496, y)) * ss(-26, -14, x - line)
top = (x > 1384) & (x < 1412) & (y > 386.5) & (y < 397) & (R < 178); w = np.maximum(w, gf(top.astype(float), .8) * 1.2).clip(0, 1)                 # tail scraps under the brow
lash = (x > 1394.5) & (x < 1403) & (y > 419) & (y < 429) & (R < 120); w = np.maximum(w, (gf(lash.astype(float), .7) > .15) * 1.0)
A += (new - A) * w[..., None]
fl = (x > 1139) & (x < 1157) & (y > 447) & (y < 465); m = gf((fl & (R < 172)).astype(float), 1.2); m = (m * 3).clip(0, 1) * fl
A += (cs - A) * m[..., None]
chip = (x > 933) & (x < 942.5) & (y > 170) & (y < 181.5); A[chip] = [62, 34, 25]     # three faces of the hair over that temple wore skin paint
print("texels changed", int((abs(A - keep).max(-1) > 6).sum()))
Image.fromarray(A.clip(0, 255).round().astype(np.uint8)).save(p, quality=82, comment=b"sb-tex-v1")
