# Krampus month: what December hangs on the home town (make_town.py lays the same town out and calls layout()).
# Krampus by the gate in chains, horned masks on posts, birch switches, sacks and baskets of coal, bells and red lights on
# ropes, drifts and icicles. Spooky, never gory. Another season is another file like this one.
import math, random
import bmesh
from mathutils import Vector, Matrix
from town_pieces import *
import town_pieces as tp


def aim(d): return d.to_track_quat('Y', 'Z').to_matrix().to_4x4()


def boulder(p, m, seed, row, planes=9, subdiv=2, soften=0.5):
    b = tp.mp.chiselled(1.0, seed, planes=planes, subdiv=subdiv, soften=soften); return p.add(b, m, row)


def birch_bundle(h, seed):
    """A bundle of birch switches tied with red."""
    rng = random.Random(seed); p = Piece()
    for k in range(11):
        a = rng.uniform(0, math.tau); s = rng.uniform(0.1, 0.32)
        p.beam((math.cos(a) * 0.05, 0, math.sin(a) * 0.05), (math.cos(a) * s * h, h * rng.uniform(0.8, 1.05), math.sin(a) * s * h), 0.045, BARK)
    return p.lathe([(0.1 * h, h * 0.22), (0.13 * h, h * 0.27), (0.12 * h, h * 0.33)], 7, CRIMSON)


def horn(p, base, side, size, row=HORN):
    """A ridged goat horn that sweeps up, out and back."""
    pts = [Vector(base) + Vector((side * size * 0.55 * math.sin(t * 2.2), size * 1.15 * t, size * (0.75 * t * t - 0.15 * t))) for t in [k / 7 for k in range(8)]]
    for k, (a, b) in enumerate(zip(pts, pts[1:])):
        L = (b - a).length; r = size * 0.15 * (1 - k / 7.6)
        p.lathe([(r * 1.08, 0), (r, L * 0.6), (r * 0.88, L * 1.08)], 7, row, Matrix.Translation(a) @ aim(b - a), top=(k == 6))


def mask():
    """A carved horned mask: brow, fangs, a lolling tongue and coal eyes. Faces -Z."""
    p = Piece(); boulder(p, T(0, 0.5, 0) @ S(0.43, 0.58, 0.31), 61, FLESH)
    for sx in (-1, 1):
        p.beam((sx * 0.4, 0.74, -0.24), (0, 0.6, -0.36), 0.17, FUR); p.lathe([(0.02, -0.06), (0.09, 0), (0.09, 0.08)], 7, G_EMBER, T(sx * 0.19, 0.55, -0.32) @ Rx(90))
        horn(p, (sx * 0.24, 0.9, 0), sx, 0.95); p.lathe([(0.05, 0), (0.001, 0.2)], 5, HORN, T(sx * 0.16, 0.2, -0.32) @ Rx(-12))
    p.lathe([(0.1, 0.0), (0.06, 0.3)], 6, FLESH, T(0, 0.32, -0.28) @ Rx(-20)); p.box(0.36, 0.1, 0.12, COAL, T(0, 0.15, -0.28)); return p.beam((0, 0.18, -0.34), (0.05, -0.3, -0.42), 0.13, CRIMSON, 0.05)


def mask_post(seed):
    p = Piece(); p.beam((0, 0, 0.05), (0, 2.4, 0), 0.17, WOOD); p.put(mask(), T(0, 1.65, -0.12) @ Rx(26) @ S(1.25, 1.25, 1.25)); return p.put(birch_bundle(0.9, seed), T(0.28, 0.0, -0.1) @ Rz(-10))


def basket(r=0.5, h=0.85, seed=0):
    p = Piece(); rng = random.Random(seed); p.lathe([(r * 0.72, 0), (r * 0.95, h * 0.5), (r, h)], 10, SACK); p.lathe([(r, h), (r * 1.1, h + 0.05), (r * 0.98, h + 0.09), (r * 0.8, h - 0.08), (0.01, h - 0.06)], 10, PLANK)
    for y in (0.3, 0.62): p.lathe([(r * (0.72 + 0.4 * y), h * y - 0.03), (r * (0.8 + 0.4 * y), h * y), (r * (0.72 + 0.4 * y), h * y + 0.04)], 10, PLANK)
    for k in range(5): a = rng.uniform(0, 6); boulder(p, T(math.cos(a) * r * 0.45, h + 0.02, math.sin(a) * r * 0.45) @ S(r * .34, r * .34, r * .34), 80 + k, COAL, 8, 1)
    return p


def sack(s=0.55, seed=0):
    p = Piece(); boulder(p, T(0, s * 0.72, 0) @ S(s, s * 0.85, s), 90 + seed, SACK, 7); p.lathe([(s * 0.3, s * 1.35), (s * 0.14, s * 1.5), (s * 0.3, s * 1.78)], 8, SACK)
    return p.lathe([(s * 0.17, s * 1.44), (s * 0.21, s * 1.5), (s * 0.17, s * 1.56)], 8, CRIMSON)


def chain(p, a, b, sag):
    a, b = Vector(a), Vector(b); n = int((b - a).length / 0.24)
    for k in range(n): t = k / n; c = a.lerp(b, t); c.y -= math.sin(math.pi * t) * sag; p.box(0.22, 0.1, 0.1, IRON, Matrix.Translation(c) @ Ry(90 * (k % 2)) @ Rz(40))


def krampus():
    """Krampus himself, two storeys tall: shaggy and goat-legged, in chains, birch in one fist, a basket on his back."""
    rng = random.Random(6); p = Piece()
    def shag(a, b, r0, r1, n=None):  # locks of fur, hanging outward and down
        d = b - a; side = d.cross(Vector((0.3, 0.2, 1))).normalized(); other = d.cross(side).normalized()
        for k in range(n or int(26 * d.length * (r0 + r1))):
            t = rng.random(); g = rng.uniform(0, math.tau); out = side * math.cos(g) + other * math.sin(g); o = a + d * t + out * (r0 + (r1 - r0) * t) * 0.86; L = rng.uniform(0.35, 0.62)
            p.lathe([(0.1, 0), (0.075, L * 0.5), (0.001, L)], 4, FUR, Matrix.Translation(o) @ aim((out * 0.5 + Vector((0, -0.9, 0))).normalized()))
    def limb(pts, radii):
        for (a, b, r0, r1) in zip(pts, pts[1:], radii, radii[1:]):
            a, b = Vector(a), Vector(b); L = (b - a).length; p.lathe([(r0 * 0.6, -r0 * 0.5), (r0, 0), (r1, L), (r1 * 0.6, L + r1 * 0.5)], 9, FUR, Matrix.Translation(a) @ aim(b - a), top=True, bottom=True); shag(a, b, r0, r1)
    for s in (-1, 1):
        limb([(s * 0.55, 3.0, 0.1), (s * 0.85, 1.95, -0.45), (s * 0.8, 0.95, 0.35), (s * 0.85, 0.3, -0.05)], [0.62, 0.5, 0.28, 0.2]); p.lathe([(0.3, 0), (0.3, 0.12), (0.2, 0.42)], 7, COAL, T(s * 0.85, 0, -0.12) @ S(1, 1, 1.3))
    boulder(p, T(0, 3.3, 0.05) @ S(0.95, 0.75, 0.75), 3, FUR); boulder(p, T(0, 4.5, -0.05) @ S(1.3, 1.15, 0.95), 4, FUR); shag(Vector((0, 3.2, 0)), Vector((0, 5.3, 0)), 1.0, 1.15, 90); boulder(p, T(0, 4.75, -0.75) @ S(0.78, 0.62, 0.32), 5, FLESH, 9, 1)
    limb([(-1.2, 5.1, -0.1), (-2.0, 4.1, -0.6), (-1.75, 3.3, -1.7)], [0.48, 0.36, 0.26]); limb([(1.2, 5.1, -0.1), (2.2, 5.5, -0.5), (2.35, 6.7, -0.9)], [0.48, 0.36, 0.26])
    for (h, up) in ((Vector((-1.72, 3.2, -1.85)), -1), (Vector((2.38, 6.9, -0.95)), 1)):
        boulder(p, Matrix.Translation(h) @ S(0.3, 0.3, 0.3), 7, FLESH, 9, 1)
        for k in range(4): a, b, c = h + Vector((-0.2 + k * 0.13, 0, -0.16)), h + Vector((-0.24 + k * 0.16, up * 0.18, -0.55)), h + Vector((-0.22 + k * 0.15, up * 0.02 - 0.1, -0.85)); p.beam(a, b, 0.1, FLESH); p.beam(b, c, 0.06, HORN)
    p.put(birch_bundle(2.5, 12), T(2.38, 6.2, -0.98) @ Rz(12) @ Rx(-20))
    # the head: long muzzle, brow, ears, beard, tongue, eyes like coals
    boulder(p, T(0, 5.95, -0.55) @ S(0.55, 0.62, 0.6), 9, FUR); boulder(p, T(0, 5.72, -1.15) @ S(0.33, 0.32, 0.55), 10, FLESH, 9, 1)
    for s in (-1, 1):
        p.beam((s * 0.42, 6.28, -0.95), (0, 6.05, -1.18), 0.17, FUR); p.lathe([(0.02, -0.12), (0.14, -0.03), (0.15, 0.08)], 8, G_EMBER, T(s * 0.25, 6.06, -1.1) @ Rx(55)); horn(p, (s * 0.32, 6.4, -0.35), s, 1.75)
        p.lathe([(0.14, 0), (0.1, 0.3), (0.001, 0.65)], 5, FUR, T(s * 0.5, 6.0, -0.4) @ Rz(-s * 78)); p.lathe([(0.06, 0), (0.001, 0.26)], 5, HORN, T(s * 0.18, 5.45, -1.45) @ Rx(-8)); p.beam((s * 0.75, 5.5, 0.5), (s * 0.55, 3.8, -0.85), 0.14, WOOD)
    p.beam((0, 5.5, -1.55), (0.04, 5.0, -1.85), 0.24, CRIMSON, 0.07); p.beam((0.04, 5.0, -1.85), (0.16, 4.35, -1.75), 0.18, CRIMSON, 0.06); shag(Vector((0, 5.5, -0.9)), Vector((0, 5.3, -1.2)), 0.25, 0.2, 12)
    p.put(basket(0.85, 1.6, 4), T(0.1, 3.3, 1.45) @ Rx(14))
    p.lathe([(0.32, -0.1), (0.36, 0), (0.32, 0.1)], 9, IRON, T(-1.76, 3.4, -1.6) @ Rx(-60)); chain(p, (-1.76, 3.3, -1.7), (-3.2, 0.1, -2.6), 0.5); chain(p, (-1.76, 3.3, -1.7), (0.6, 0.1, -3.0), 0.7)
    for k in range(9): a = math.pi + k / 8 * math.pi; p.lathe([(0.17, 0), (0.13, 0.12), (0.05, 0.24)], 7, GOLD, T(math.cos(a) * 1.02, 3.15, math.sin(a) * 0.86))
    return p.light(0, 2.0, -2.6, 1.9, 3.8).light(1.5, 4.2, -2.4, 1.0, 2.8).light(-1.6, 5.6, -3.0, 1.6, 3.2)


def drift(r, seed): p = Piece(); return boulder(p, S(r, r * 0.34, r * 0.8), seed, SNOW, 6, 2, 0.7)


def red_fir(h, seed):
    q = fir(h, seed); r = random.Random(seed)
    for k in range(26):
        t = r.uniform(0.12, 0.85); a = r.uniform(0, math.tau); rr = h * 0.29 * (1.05 - t); q.lathe([(0.02, -0.1), (0.1, 0), (0.02, 0.1)], 5, r.choice((G_HEART, G_LAMP, GOLD)), T(math.cos(a) * rr, h * (0.1 + 0.82 * t), math.sin(a) * rr))
    return q.light(0, h * 0.35, -h * 0.4, 0.8, 2.2)


def bell_rope(A, B, sag, n=9):
    q = Piece(); A, B = Vector(A), Vector(B); pr = A
    for e in (A, B): q.box(0.14, e.y + 0.1, 0.14, WOOD, T(e.x, 0, e.z))
    for i in range(1, n + 1):
        t = i / n; c = A.lerp(B, t); c.y -= math.sin(math.pi * t) * sag; q.beam(pr, c, 0.05, IRON); pr = c
        if i == n: break
        if i % 2: q.lathe([(0.2, -0.36), (0.16, -0.2), (0.07, -0.02)], 7, GOLD, T(*c))
        else: q.lathe([(0.04, -0.4), (0.16, -0.28), (0.12, -0.06)], 6, G_HEART, T(*c))
    return q


def layout(free):
    """(piece, matrix, clutter?) for the month; free(x, z, room) says whether the ground there is off the roads and places."""
    items = []; at = lambda x, z, yaw=0, s=1.0: T(x, 0, z) @ Ry(yaw) @ S(s, s, s); add = lambda p, m, clutter=False: items.append((p, m, clutter))
    add(krampus(), at(-4.9, 6.9, -20, 1.04))
    for (x, z, yaw, s) in ((3.9, -6.6, -10, 1.0), (-7.6, -6.6, 14, 1.0), (14.6, 3.6, -20, 1.0), (-15.0, 3.0, 24, 1.0), (4.6, 6.2, -14, 0.95), (14.0, -5.6, -16, 1.0)): add(mask_post(int(x * 3)), at(x, z, yaw, s))
    for (x, z, s) in ((-2.9, 2.0, 1.0), (6.2, 0.4, 0.9), (-13.6, -5.2, 1.0), (16.0, -3.4, 1.0), (7.0, -5.6, 0.9)):
        add(basket(0.5, 0.85, int(x)), at(x, z, 0, s)); add(sack(0.55, int(z) + 9), at(x + 0.95, z + 0.25, 30)); add(birch_bundle(1.5, int(x * z)), at(x - 0.6, z + 0.2) @ Rz(16), True)
    for (x, z, s) in ((-7.9, 2.0, 3.2), (3.8, 9.0, 3.6), (13.6, -7.0, 3.6), (-21.6, -5.6, 3.8)): add(red_fir(s, int(x + z)), at(x, z))
    r = random.Random(12)
    for k in range(34):
        x, z = r.uniform(-22, 22), r.uniform(-9, 12)
        if free(x, z, 3.4): add(drift(r.uniform(0.5, 1.2), 900 + k), at(x, z, r.uniform(0, 180)), True)
    for (A, B, sag) in (((-2.7, 3.4, 9.7), (3.9, 3.4, 9.7), 0.7), ((-4.9, 3.3, -0.6), (-2.2, 3.3, -7.6), 0.6), ((5.9, 3.3, -5.4), (4.3, 3.3, 0.2), 0.6)): add(bell_rope(A, B, sag), Matrix.Identity(4))
    return items
