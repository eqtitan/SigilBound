# The ground each place of the home town stands on (docs/sigilbound/art/TOWN.md): a raised terrace with a pale kerb, a step
# down to the dark street, and paving of its own, so that every place reads as an area at a glance.
import math, random
import numpy as np
from town_pieces import *

# id: centre x, z, half width, half depth, corner radius, turn, height, paving, colour of the paving, colour of the inlaid line
AREAS = {
    "battle": (0.5, 9.8, 5.6, 3.3, 0.7, 0, 0.50, "flags", (0.30, 0.13, 0.095), "gold"),
    "summon": (-11.1, 7.5, 4.75, 4.75, 4.75, 10, 0.50, "rings", (0.17, 0.12, 0.33), "violet"),
    "heroes": (12.3, 9.0, 4.0, 3.8, 0.9, -8, 0.50, "flags", (0.36, 0.25, 0.14), "gold"),
    "trials": (18.5, 2.4, 3.45, 3.45, 3.45, -14, 0.50, "rings", (0.10, 0.20, 0.33), "blue"),
    "news": (-18.8, 2.2, 3.1, 3.2, 0.8, 20, 0.45, "bricks", (0.27, 0.13, 0.08), "gold"),
    "market": (-12.15, -3.5, 3.6, 3.1, 0.6, 8, 0.45, "planks", (0.34, 0.18, 0.08), "gold"),
    "achievements": (0.4, 4.1, 2.2, 2.2, 2.2, 0, 0.22, "rings", (0.36, 0.28, 0.17), ""),
    "calendar": (6.0, 3.6, 2.2, 2.2, 2.2, -12, 0.22, "rings", (0.36, 0.28, 0.17), ""),
    "titan": (10.5, -3.0, 3.95, 3.75, 3.75, -8, 0.0, "basalt", (0.035, 0.028, 0.030), "lava"),
    "quests": (-5.75, -6.2, 1.95, 1.65, 0.5, 10, 0.32, "flags", (0.30, 0.20, 0.11), "gold"),
    "help": (-17.2, -5.9, 1.65, 1.5, 1.4, 8, 0.32, "flags", (0.20, 0.22, 0.17), ""),
}
KERB = 0.36  # how wide the kerb stones are


def local(a, x, z):
    """Metres from the area's centre, along its own width and depth."""
    c, s = math.cos(math.radians(a[5])), math.sin(math.radians(a[5]))
    dx, dz = x - a[0], z - a[1]
    return dx * c - dz * s, dx * s + dz * c


def inside(a, x, z):
    """How far a point lies inside the area's edge; negative outside (vectorised)."""
    u, v = local(a, x, z)
    qx, qz = np.abs(u) - a[2] + a[4], np.abs(v) - a[3] + a[4]
    return a[4] - np.hypot(np.maximum(qx, 0), np.maximum(qz, 0)) - np.minimum(np.maximum(qx, qz), 0)


def height(x, z):
    """How high the ground stands at one point."""
    return max([a[6] for a in AREAS.values() if inside(a, x, z) > 0] or [0.0])


def outline(a, out, step):
    """Points and headings every `step` metres round the edge, `out` metres outside it."""
    w, d, r = a[2] + out, a[3] + out, max(0.05, a[4] + out)
    pts = [(sx * (w - r) + r * math.cos(t), sz * (d - r) + r * math.sin(t))
           for sx, sz, t0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)) for t in [math.radians(t0 + k * 5) for k in range(19)]]
    pts.append(pts[0])
    run = [0.0]
    for p, q in zip(pts, pts[1:]): run.append(run[-1] + math.dist(p, q))
    n = max(6, round(run[-1] / step)); c, s = math.cos(math.radians(a[5])), math.sin(math.radians(a[5])); res = []
    for k in range(n):
        t = (k + 0.5) / n * run[-1]; i = next(i for i in range(1, len(run)) if run[i] >= t); f = (t - run[i - 1]) / max(1e-6, run[i] - run[i - 1])
        u, v = (pts[i - 1][j] + (pts[i][j] - pts[i - 1][j]) * f for j in (0, 1)); du, dv = pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]
        res.append((a[0] + u * c + v * s, a[1] - u * s + v * c, -math.degrees(math.atan2(-du * s + dv * c, du * c + dv * s))))
    return res, run[-1] / n


def kerbs():
    """One piece of stonework per area: kerb stones round the edge and, below the high ones, a step to the street."""
    res = []
    for k, (id_, a) in enumerate(AREAS.items()):
        p = Piece(); r = random.Random(60 + k); top = (a[6] or 0.42) + 0.09; row = DARKSTONE if id_ == "titan" else PALESTONE
        others = [b for n, b in AREAS.items() if n != id_]; clear = lambda x, z: not any(inside(b, x, z) > -0.05 for b in others)
        pts, L = outline(a, -KERB / 2, 0.82)
        for (x, z, yaw) in pts: p.box(L - 0.045, top + 0.2 + r.uniform(-0.015, 0.015), KERB, row, T(x, -0.2, z) @ Ry(yaw + r.uniform(-1, 1)), bevel=0.035)
        if a[6] > 0.4:
            pts, L = outline(a, 0.22, 1.15)
            for (x, z, yaw) in pts:
                if clear(x, z): p.box(L - 0.04, 0.2 + a[6] * 0.45, 0.46, STONE, T(x, -0.2, z) @ Ry(yaw), bevel=0.03)
        res.append(p)
    return res
