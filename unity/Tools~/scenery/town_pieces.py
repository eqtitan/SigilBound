# The buildings of the home town (docs/sigilbound/art/TOWN.md), built from code with the prop kit's helpers. make_town.py
# places them (Core/Town.cs says where), bakes their light and writes Resources/Town. A piece stands on y = 0 at the
# origin with its front toward -Z (the camera). Its lights go into the bake; there are no real lights in the town.
import math, random
import make_props as mp  # imports bpy first (bmesh needs it)
import bmesh
from mathutils import Vector, Matrix
from make_props import T, S, Rx, Ry, Rz

# Material rows of the town's own palette (make_town.PALETTE paints them). Rows 0-7 and 13-15 keep the prop kit's numbers.
(BARK, LEAF_A, LEAF_B, EVERGREEN, ROCK, MOSS, WOOD, STONE, CRIMSON, IRON, SLATE, PLUM, RUST, EARTH, GOLD, COAL,
 PLASTER, DARKSTONE, PALESTONE, PLANK, VIOLET, BLUE, OBSIDIAN, PARCHMENT, WATER, SNOW, FUR, HORN, SACK, ICE, FLESH, TEAL) = range(32)
# Glowing rows: drawn by the unlit glow material, a pulse apart from the lit town.
(G_WINDOW, G_LAMP, G_PORTAL, G_CORE, G_BLUE, G_EMBER, G_FLAME, G_HEART, G_POOL, G_LAVA) = range(32, 42)


WINTER = False   # make_town sets it for Krampus month: icicles on the eaves


class Piece:
    """A bmesh with the lights that belong to it: (position, warm + or cold -, reach in metres)."""
    def __init__(self): self.bm = bmesh.new(); self.lights = []

    def add(self, bm, m=None, row=None):
        mp.add_bm(self.bm, bm, m, row); bm.free(); return self

    def box(self, sx, sy, sz, row, m=None, bevel=0.0):
        """A box standing on y = 0; long sides are cut so the baked light has corners to sit on."""
        b = mp.box(sx, sy, sz, row, bevel)
        if not bevel:
            for ax, size in enumerate((sx, sy, sz)):
                n = int(size / 1.25)
                if n and max(sx, sy, sz) > 1.6 and min(sx, sz) > 0.3:
                    es = [e for e in b.edges if abs((e.verts[0].co - e.verts[1].co)[ax]) > size * 0.6 and abs((e.verts[0].co - e.verts[1].co)[ax]) > 0.9]
                    if es: bmesh.ops.subdivide_edges(b, edges=es, cuts=min(n, 4), use_grid_fill=True)
        return self.add(b, m)

    def lathe(self, prof, sides, row, m=None, top=False, bottom=False):
        b = bmesh.new(); mp.lathe(b, prof, sides, row, cap_top=top, cap_bottom=bottom); return self.add(b, m)

    def beam(self, a, b, w, row, h=None):
        """A square bar from a to b."""
        a, b = Vector(a), Vector(b); d = b - a
        return self.add(mp.box(w, d.length, h or w, row), Matrix.Translation(a) @ d.to_track_quat('Y', 'Z').to_matrix().to_4x4())

    def disc(self, r, row, m=None, inner=0.0, depth=0.0, rings=4, sides=24):
        """A round face in the XY plane seen from -Z; depth sinks its middle toward +Z (the swirl in the portal)."""
        b = bmesh.new(); prev = None
        for k in range(rings + 1):
            t = k / rings; rr = max(0.01, r + (inner - r) * t); ring = [b.verts.new((math.cos(i / sides * math.tau) * rr, math.sin(i / sides * math.tau) * rr, depth * t * t)) for i in range(sides)]
            if prev:
                for i in range(sides): j = (i + 1) % sides; b.faces.new((prev[i], ring[i], ring[j], prev[j])).material_index = row if not isinstance(row, (list, tuple)) else row[k - 1]
            prev = ring
        return self.add(b, m)

    def quad(self, pts, row):
        self.bm.faces.new([self.bm.verts.new(p) for p in pts]).material_index = row; return self

    def light(self, x, y, z, power, reach): self.lights.append((Vector((x, y, z)), power, reach)); return self

    def put(self, other, m=None):
        m = m or Matrix.Identity(4)
        mp.add_bm(self.bm, other.bm, m); other.bm.free()
        k = m.to_scale().x
        self.lights += [(m @ p, w, r * k) for (p, w, r) in other.lights]
        return self


# ---------------------------------------------------------------- parts
def tiled_slope(p, width, run, rise, row, rng, tile=0.42, back=False):
    """One roof slope as overlapping courses: it starts at the eave (y 0, z 0) and climbs toward +Z. Tiles sit at slightly
    different heights and every course has a lip, so the roof reads as tiles from above."""
    length = math.hypot(run, rise); n = max(3, round(length / tile)); cols = max(2, round(width / 0.62))
    up = Vector((0, rise, run)) / length; out = Vector((0, run, -rise)) / length
    for k in range(n):
        shift = 0.5 if k % 2 else 0.0
        xs = [0.0] + [min(width, max(0.0, (i + shift) * width / cols)) for i in range(0 if shift else 1, cols)] + [width]
        for a, b in zip(xs, xs[1:]):
            if b - a < 0.05: continue
            lift = rng.uniform(0.045, 0.1); slip = rng.uniform(0, 0.05); x0, x1 = a - width / 2 + 0.012, b - width / 2 - 0.012
            lo, hi = up * (k * length / n - slip), up * ((k + 1) * length / n + 0.05)
            A, B = Vector((x0, 0, 0)) + lo + out * lift, Vector((x1, 0, 0)) + lo + out * (lift + rng.uniform(-0.02, 0.02))
            C, D = Vector((x1, 0, 0)) + hi + out * 0.02, Vector((x0, 0, 0)) + hi + out * 0.02
            E_, F_ = Vector((x0, 0, 0)) + lo - out * 0.03, Vector((x1, 0, 0)) + lo - out * 0.03
            vs = [p.bm.verts.new(v) for v in (A, B, C, D, E_, F_)]
            for f in ((vs[0], vs[3], vs[2], vs[1]), (vs[4], vs[0], vs[1], vs[5])): p.bm.faces.new(f).material_index = row


def gable_roof(w, d, rise, row, rng, over=0.28, wall=PLASTER, tile=0.42):
    """A tiled gable roof, ridge along X, eaves at y = 0, with bargeboards and a ridge cap."""
    p = Piece(); run = d / 2 + over; W = w + over * 2; drop = rise * over / (d / 2)
    for s in (0, 180):
        q = Piece(); tiled_slope(q, W, run, rise + drop, row, rng, tile); p.put(q, Ry(s) @ T(0, -drop, -run))
    p.box(W + 0.06, 0.13, 0.2, row, T(0, rise - 0.03, 0))
    for sx in (-1, 1):
        x = sx * w / 2
        a, b, c = (x, 0, -d / 2), (x, 0, d / 2), (x, rise, 0)
        p.quad((a, c, b) if sx > 0 else (a, b, c), wall); g = x + sx * 0.03
        if wall == PLASTER:
            p.beam((g, 0, 0), (g, rise * 0.92, 0), 0.12, WOOD, 0.07); p.beam((g, rise * 0.38, -d * 0.3), (g, rise * 0.38, d * 0.3), 0.12, WOOD, 0.07)
            for s in (-1, 1): p.beam((g, 0.02, s * d * 0.3), (g, rise * 0.38, s * d * 0.08), 0.1, WOOD, 0.07)
        for sz in (-1, 1):
            p.beam((sx * (W / 2 - 0.05), -drop - 0.04, sz * run), (sx * (W / 2 - 0.05), rise + 0.02, 0), 0.11, WOOD)
    return p


def cone_tiles(r, h, sides, row, rng, flare=0.18, courses=None):
    """A round tower's roof in courses, each lipping over the one below, with a finial."""
    p = Piece(); n = courses or max(4, round(math.hypot(r, h) / 0.55))
    R = lambda t: r * ((1 - t) + flare * (1 - t) ** 4)
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        p.lathe([(R(t0) - 0.05, h * t0 - 0.03), (R(t0) + 0.05, h * t0), (max(0.02, R(t1) - 0.02), h * t1 + 0.02)], sides, row, Ry(180 / sides * (k % 2)))
    p.lathe([(0.05, h - 0.1), (0.1, h + 0.06), (0.03, h + 0.18), (0.001, h + 0.55)], 6, GOLD)
    return p


def window(w, h, lit=True, arch=False, row=G_WINDOW):
    """A leaded window in its frame, facing -Z, its sill at y = 0."""
    p = Piece(); z = -0.03
    if arch:
        pts = [(-w / 2, 0), (w / 2, 0), (w / 2, h * 0.62), (w * 0.3, h * 0.84), (0, h), (-w * 0.3, h * 0.84), (-w / 2, h * 0.62)]
        p.quad([(x, y, z) for x, y in reversed(pts)], row if lit else COAL)
        for (a, b) in zip(pts, pts[1:] + pts[:1]): p.beam((a[0], a[1], z - 0.03), (b[0], b[1], z - 0.03), 0.09, DARKSTONE)
        p.beam((0, 0, z - 0.02), (0, h, z - 0.02), 0.045, IRON)
    else:
        p.quad([(-w / 2, h, z), (w / 2, h, z), (w / 2, 0, z), (-w / 2, 0, z)], row if lit else COAL)
        for x in (-w / 2, w / 2): p.beam((x, -0.04, z - 0.03), (x, h + 0.04, z - 0.03), 0.08, WOOD)
        for y in (0, h): p.beam((-w / 2 - 0.06, y, z - 0.03), (w / 2 + 0.06, y, z - 0.03), 0.09, WOOD)
        p.beam((0, 0, z - 0.02), (0, h, z - 0.02), 0.04, WOOD); p.beam((-w / 2, h * 0.5, z - 0.02), (w / 2, h * 0.5, z - 0.02), 0.04, WOOD)
    return p


def door(w=0.8, h=1.5, row=PLANK):
    p = Piece(); p.box(w, h, 0.08, row, T(0, 0, -0.04))
    p.box(0.12, h + 0.1, 0.18, WOOD, T(-w / 2 - 0.05, 0, -0.04)); p.box(0.12, h + 0.1, 0.18, WOOD, T(w / 2 + 0.05, 0, -0.04))
    p.box(w + 0.35, 0.14, 0.22, WOOD, T(0, h + 0.02, -0.04)); p.box(w + 0.5, 0.12, 0.45, STONE, T(0, 0, -0.25))
    for y in (h * 0.25, h * 0.75): p.box(w * 0.8, 0.06, 0.1, IRON, T(0, y, -0.05))
    return p


def lantern(power=1.0, glow=G_LAMP):
    """A hanging lantern, big enough to read from the camera; the origin is its hook."""
    p = Piece(); p.box(0.04, 0.14, 0.04, IRON, T(0, -0.14, 0))
    p.lathe([(0.13, -0.27), (0.03, -0.12)], 6, IRON); p.lathe([(0.14, -0.72), (0.24, -0.5), (0.18, -0.3)], 6, glow)
    p.lathe([(0.02, -0.84), (0.2, -0.76), (0.2, -0.7)], 6, IRON)
    return p.light(0, -0.6, 0, power, 2.3)


def lamp_post(h=2.5, arms=1, power=1.0):
    p = Piece(); p.lathe([(0.2, 0), (0.2, 0.16), (0.09, 0.3), (0.06, h * 0.5), (0.05, h)], 7, IRON)
    p.lathe([(0.1, h), (0.02, h + 0.2)], 6, IRON)
    for k in range(arms):
        s = 1 if k == 0 else -1
        p.beam((0, h - 0.12, 0), (s * 0.5, h + 0.05, 0), 0.05, IRON); p.beam((0, h - 0.5, 0), (s * 0.38, h - 0.02, 0), 0.035, IRON)
        p.put(lantern(power * (1 if arms == 1 else 0.6)), T(s * 0.48, h + 0.02, 0))
    return p


def flames(r, h, seed, row=G_FLAME, n=5):
    rng = random.Random(seed); p = Piece()
    for k in range(n):
        a = rng.uniform(0, math.tau); d = rng.uniform(0, r * 0.7); hh = h * rng.uniform(0.55, 1.0) * (1 - 0.4 * d / max(r, 1e-3))
        p.lathe([(r * 0.3, 0), (r * 0.42, hh * 0.25), (r * 0.2, hh * 0.65), (0.001, hh)], 5, row, T(math.cos(a) * d, 0, math.sin(a) * d) @ Rz(rng.uniform(-10, 10)) @ Rx(rng.uniform(-10, 10)))
    return p


def brazier(h=1.0, r=0.42, power=1.3, seed=1, row=G_FLAME):
    p = Piece()
    for k in range(3):
        a = k / 3 * math.tau; p.beam((math.cos(a) * r * 0.95, 0, math.sin(a) * r * 0.95), (math.cos(a + 0.5) * r * 0.45, h, math.sin(a + 0.5) * r * 0.45), 0.07, IRON)
    p.lathe([(r * 0.35, h - 0.12), (r * 0.9, h + 0.06), (r, h + 0.24), (r * 0.86, h + 0.24), (r * 0.7, h + 0.12)], 9, IRON)
    p.lathe([(r * 0.8, h + 0.14), (0.001, h + 0.24)], 9, G_EMBER)
    p.put(flames(r * 0.8, r * 2.1, seed, row), T(0, h + 0.14, 0))
    return p.light(0, h + 0.75, 0, power, 2.6)


def banner(w, h, row, trim=GOLD):
    """A hanging banner with a swallowtail, facing -Z, its bar at y = 0."""
    p = Piece(); p.beam((-w / 2 - 0.1, 0, 0), (w / 2 + 0.1, 0, 0), 0.06, trim); n = 4
    rows = []
    for k in range(n + 1):
        y = -h * k / n; z = -0.05 - 0.05 * math.sin(k * 1.9); rows.append(((-w / 2, y, z), (0, y - (-0.0 if k < n else -w * 0.32), z - 0.02), (w / 2, y, z)))
    for r0, r1 in zip(rows, rows[1:]):
        for i in (0, 1): p.quad((r0[i], r0[i + 1], r1[i + 1], r1[i]), row)
    # the sigil: a gold lozenge
    y = -h * 0.42; s = w * 0.24; p.quad(((0, y + s * 1.4, -0.13), (s, y, -0.13), (0, y - s * 1.4, -0.13), (-s, y, -0.13)), trim)
    return p


def crenels(w, d, row=DARKSTONE, step=0.62):
    p = Piece()
    for sz in (-1, 1):
        n = max(2, round(w / step))
        for i in range(n):
            if i % 2 == 0: p.box(w / n, 0.42, 0.26, row, T(-w / 2 + (i + 0.5) * w / n, 0, sz * (d / 2 - 0.13)))
    return p


def arch_gate(w, h, depth, row, voussoirs=9):
    """A pointed arch's ring of stones, standing on two piers; the opening is w wide and h high. Front at z = -depth/2."""
    p = Piece(); spring = h * 0.55; pts = []
    for i in range(voussoirs + 1):
        t = i / voussoirs * 2 - 1; x = t * w / 2; y = spring + (h - spring) * (1 - abs(t) ** 1.7) ** 0.75; pts.append((x, y))
    for (a, b) in zip(pts, pts[1:]): p.beam((a[0], a[1], 0), (b[0], b[1], 0), depth, row, 0.38)
    for sx in (-1, 1): p.box(0.4, spring + 0.1, depth, row, T(sx * (w / 2 + 0.08), 0, 0))
    return p


def crate(s, seed):
    rng = random.Random(seed); p = Piece(); p.box(s, s, s, PLANK)
    for sx in (-1, 1):
        for sz in (-1, 1): p.box(s * 0.13, s * 1.02, s * 0.13, WOOD, T(sx * s * 0.46, 0, sz * s * 0.46))
    for y in (0, s * 0.9): p.box(s * 1.05, s * 0.12, s * 1.05, WOOD, T(0, y, 0))
    return p


def barrel(r=0.3, h=0.8):
    p = Piece(); p.lathe([(r * 0.82, 0), (r, h * 0.3), (r, h * 0.7), (r * 0.82, h)], 9, PLANK)
    p.lathe([(r * 0.8, h - 0.04), (0.001, h - 0.04)], 9, WOOD)
    for y in (0.2, 0.75): p.lathe([(r * 0.98, h * y), (r * 1.05, h * y + 0.02), (r * 1.0, h * y + 0.08)], 9, IRON)
    return p


def fir(h, seed, row=EVERGREEN):
    """A dark evergreen in ragged tiers."""
    rng = random.Random(seed); p = Piece(); p.lathe([(0.16, 0), (0.1, h * 0.4)], 6, BARK); tiers = 6
    for t in range(tiers):
        k = 1 - t / tiers; y0 = h * (0.12 + 0.8 * t / tiers); r = h * 0.29 * (0.18 + 0.82 * k); sides = 10; b = p.bm
        top = b.verts.new((0, y0 + h * 0.26 * (0.55 + 0.45 * k), 0)); outer = []
        for i in range(sides):
            a = i / sides * math.tau + t * 0.41; rr = r * (1 if i % 2 == 0 else 0.7) * rng.uniform(0.88, 1.1)
            outer.append(b.verts.new((math.cos(a) * rr, y0 + rng.uniform(-0.07, 0.03) * h * 0.4, math.sin(a) * rr)))
        inn = b.verts.new((0, y0 + 0.12, 0))
        for i in range(sides):
            j = (i + 1) % sides
            b.faces.new((top, outer[j], outer[i])).material_index = row; b.faces.new((outer[i], outer[j], inn)).material_index = row
    return p


def bare_tree(h, seed):
    """A bare, clawing tree."""
    rng = random.Random(seed); p = Piece()
    def limb(a, d, length, r, depth):
        b = a + d * length; bar = Piece(); q = d.to_track_quat('Y', 'Z').to_matrix().to_4x4()
        bar.lathe([(r, -r * 0.3), (r * 0.66, length)], 6 if depth > 1 else 4, BARK); p.put(bar, Matrix.Translation(a) @ q)
        if depth == 0: return
        for k in range(3 if depth > 1 else 2):
            t = Vector((rng.uniform(-1, 1), rng.uniform(0.15, 0.9), rng.uniform(-1, 1))).normalized()
            limb(b, (d * 0.75 + t * 0.85).normalized(), length * rng.uniform(0.6, 0.78), r * 0.62, depth - 1)
    limb(Vector((0, 0, 0)), Vector((rng.uniform(-.15, .15), 1, rng.uniform(-.15, .15))).normalized(), h * 0.36, h * 0.055, 3)
    return p


# ---------------------------------------------------------------- houses
def timbers(p, w, h, d, y, rng, faces=("f", "b", "l", "r")):
    """Posts, rails and braces on the walls of a storey (w x h x d, floor at y)."""
    t = 0.14
    for sx in (-1, 1):
        for sz in (-1, 1): p.box(t * 1.3, h, t * 1.3, WOOD, T(sx * w / 2, y, sz * d / 2))
    for f in faces:
        L, D, m = (w, d, Ry(0)) if f == "f" else (w, d, Ry(180)) if f == "b" else (d, w, Ry(90)) if f == "l" else (d, w, Ry(-90))
        q = Piece(); z = -D / 2 - 0.02; n = max(1, round(L / 1.3))
        for yy in (0, h - t): q.box(L, t, 0.09, WOOD, T(0, yy, z))
        for i in range(1, n): q.box(t * 0.9, h, 0.08, WOOD, T(-L / 2 + i * L / n, 0, z))
        for i in range(n):
            x0 = -L / 2 + i * L / n + 0.06; x1 = x0 + L / n - 0.12
            if i in (0, n - 1) or rng.random() < 0.3:
                a, b = ((x0, 0.08), (x1, h - 0.1)) if (i == 0) else ((x1, 0.08), (x0, h - 0.1)); q.beam((a[0], a[1], z), (b[0], b[1], z), 0.1, WOOD, 0.07)
        p.put(q, T(0, y, 0) @ m)


def icicles(w, seed):
    """A row of icicles hanging from y = 0 along X."""
    rng = random.Random(seed); p = Piece()
    for i in range(int(w / 0.24)): p.lathe([(0.001, -rng.uniform(0.18, 0.55)), (0.055, 0)], 4, ICE, T(-w / 2 + 0.12 + i * 0.24 + rng.uniform(-.05, .05), 0, 0))
    return p


def house(seed, w=3.4, d=3.0, floors=2, roof=SLATE, lit=0.6, front_glow=True, tile=0.46):
    """A half-timbered town house: a stone foot, jettied timbered storeys, a steep tiled roof, a dormer, a chimney."""
    rng = random.Random(seed); p = Piece(); h0 = 1.35; h1 = 1.3
    p.box(w, h0, d, STONE); p.box(w + 0.14, 0.24, d + 0.14, DARKSTONE)
    p.put(door(), T(rng.choice((-1, 1)) * w * 0.22, 0, -d / 2))
    p.put(window(0.6, 0.6, rng.random() < lit), T(-w * 0.28 if rng.random() < 0.5 else w * 0.3, 0.55, -d / 2))
    y = h0; ww, dd = w, d
    for f in range(floors - 1):
        ww, dd = ww + 0.34, dd + 0.34
        p.box(ww, h1, dd, PLASTER, T(0, y, 0)); timbers(p, ww, h1, dd, y, rng)
        n = max(2, round(ww / 1.4))
        for i in range(n):
            on = rng.random() < lit; x = -ww / 2 + (i + 0.5) * ww / n; p.put(window(0.52, 0.62, on), T(x, y + 0.4, -dd / 2 - 0.03))
            if on and front_glow: p.light(x, y + 0.7, -dd / 2 - 0.7, 0.42, 1.2)
        for s, a in ((1, 90), (-1, -90)):
            p.put(window(0.52, 0.62, rng.random() < lit), T(-s * (ww / 2 + 0.03), y + 0.4, rng.uniform(-.3, .3)) @ Ry(a))
        for i in range(max(2, round(ww / 0.8)) + 1): p.box(0.12, 0.13, 0.4, WOOD, T(-ww / 2 + i * ww / max(2, round(ww / 0.8)), y - 0.1, -dd / 2 + 0.1))
        y += h1
    rise = dd * 0.72; p.put(gable_roof(ww, dd, rise, roof, rng, tile=tile), T(0, y, 0))
    if WINTER: p.put(icicles(ww + 0.3, seed), T(0, y - 0.38, -dd / 2 - 0.27))
    if ww > 3.2:  # a dormer on the front slope
        x = rng.uniform(-0.25, 0.25) * ww; q = Piece(); q.box(0.9, 0.75, 1.0, PLASTER, T(0, 0, 0.45)); q.put(window(0.5, 0.5, rng.random() < lit + 0.2), T(0, 0.15, -0.05))
        q.put(gable_roof(1.1, 0.95, 0.6, roof, rng, over=0.14, tile=0.34), T(0, 0.75, 0.45) @ Ry(90)); p.put(q, T(x, y + rise * 0.22, -dd * 0.36))
    cx, cz = rng.choice((-1, 1)) * ww * 0.3, dd * 0.18
    p.box(0.5, rise * 0.75 + 0.6, 0.5, DARKSTONE, T(cx, y + rise * 0.35, cz)); p.box(0.64, 0.14, 0.64, STONE, T(cx, y + rise * 1.1 + 0.6, cz))
    return p


def wall_run(length, h=2.6, d=1.0):
    p = Piece(); p.box(length, h, d, DARKSTONE); p.box(length, 0.18, d + 0.24, STONE, T(0, h - 0.05, 0)); p.put(crenels(length, d + 0.2), T(0, h + 0.1, 0))
    for i in range(int(length / 2.4)): p.box(0.5, h * 0.8, 0.4, STONE, T(-length / 2 + 1.2 + i * 2.4, 0, -d / 2 - 0.1))
    return p


def round_tower(r, h, roof_h, row, rng, sides=12, lit=3, wall=DARKSTONE):
    p = Piece(); p.lathe([(r * 1.14, 0), (r * 1.1, 0.5), (r, 0.7), (r * 0.98, h * 0.4), (r * 0.96, h * 0.7), (r * 0.96, h - 0.5), (r * 1.16, h - 0.2), (r * 1.18, h + 0.15)], sides, wall)
    for y in (0.62, h * 0.55): p.lathe([(r * 1.0, y), (r * 1.06, y + 0.04), (r * 1.06, y + 0.14), (r * 0.98, y + 0.18)], sides, STONE)
    p.put(cone_tiles(r * 1.28, roof_h, sides, row, rng), T(0, h + 0.1, 0))
    for k in range(lit):
        a = (k - (lit - 1) / 2) * 50; p.put(window(0.36, 0.8, True, True), Ry(a) @ T(0, h * (0.62 if k % 2 == 0 else 0.3), -r * 0.98))
    return p


# ---------------------------------------------------------------- the places
def gate():
    """Battle: the fortress gate at the top of the road, two banner towers and a portcullis over red firelight."""
    rng = random.Random(3); p = Piece()
    for i in range(5): p.box(5.2 - i * 0.1, 0.18 * (i + 1), 0.5, PALESTONE, T(0, 0, -2.9 + i * 0.42))
    p.box(8.6, 0.9, 4.0, DARKSTONE, T(0, 0, 0.9))
    for sx in (-1, 1): p.box(0.55, 1.5, 2.6, STONE, T(sx * 2.85, 0, -2.0)); p.put(brazier(0.3, 0.45, 1.7, 5 + sx), T(sx * 2.85, 1.5, -3.0))
    q = Piece(); q.box(1.3, 4.6, 2.2, STONE, T(-2.0, 0, 0.3)); q.box(1.3, 4.6, 2.2, STONE, T(2.0, 0, 0.3)); q.box(5.4, 1.5, 2.2, STONE, T(0, 3.5, 0.3))
    q.put(arch_gate(2.7, 3.7, 0.6, PALESTONE), T(0, 0, -0.95)); q.quad(((-1.4, 3.7, 0.3), (1.4, 3.7, 0.3), (1.4, 0, 0.3), (-1.4, 0, 0.3)), G_EMBER)
    for i in range(6): q.box(0.09, 3.6, 0.09, IRON, T(-1.15 + i * 0.46, 0.7, -0.5))
    for y in (1.3, 2.0, 2.7): q.box(2.8, 0.09, 0.07, IRON, T(0, y, -0.5))
    q.box(5.6, 0.22, 2.6, PALESTONE, T(0, 5.0, 0.3)); q.put(crenels(5.4, 2.5, STONE), T(0, 5.2, 0.3))
    # crossed swords over the arch
    for s in (-1, 1):
        w = Piece(); w.box(0.17, 1.7, 0.07, PALESTONE, T(0, 0.35, 0)); w.box(0.62, 0.12, 0.14, GOLD, T(0, 0.3, 0)); w.box(0.12, 0.34, 0.12, GOLD); q.put(w, T(-s * 0.6, 3.75, -1.0 - 0.06 * s) @ Rz(-s * 42))
    q.lathe([(0.02, -0.08), (0.42, 0), (0.42, 0.1)], 10, CRIMSON, T(0, 4.35, -0.9) @ Rx(90))
    q.light(0, 1.6, -1.6, 1.5, 3.4)
    p.put(q, T(0, 0.9, 0))
    for sx in (-1, 1):
        t = round_tower(1.55, 6.4, 3.4, PLUM, rng, 12, 3); t.put(banner(1.0, 2.5, CRIMSON), T(0, 5.0, -1.62)); t.light(0, 4, -2.6, 0.5, 2.0); p.put(t, T(sx * 3.9, 0, 0.6) @ Ry(sx * 14))
    return p


def portal():
    """Summon: a ring of rune stone over a violet pool, on a round dais between shards of black glass."""
    p = Piece(); rng = random.Random(8)
    p.lathe([(4.1, 0), (4.1, 0.25), (3.75, 0.25), (3.75, 0.5), (3.4, 0.5), (3.4, 0.72), (3.0, 0.72), (3.0, 0.42)], 28, STONE)
    p.lathe([(3.0, 0.5), (2.7, 0.5), (2.4, 0.5), (2.1, 0.5), (1.7, 0.5)], 40, G_POOL)
    for k in range(14):  # the rim's rune posts
        a = k / 14 * math.tau
        if abs(math.sin(a) + 1) < 0.12: continue
        p.box(0.3, 0.45 + 0.12 * (k % 2), 0.3, PALESTONE, T(math.cos(a) * 3.22, 0.7, math.sin(a) * 3.22) @ Ry(-math.degrees(a)))
    p.box(1.9, 0.62, 2.6, PALESTONE, T(0, 0, -2.6)); p.box(1.6, 0.2, 0.5, PALESTONE, T(0, 0, -4.1)); p.box(1.7, 0.4, 0.5, PALESTONE, T(0, 0, -3.85))
    p.lathe([(1.75, 0.4), (1.75, 0.95), (1.55, 1.0), (0.01, 1.0)], 12, DARKSTONE, T(0, 0, 0.4))
    R = 1.95; n = 14; c = 2.95
    for k in range(n):  # the ring
        a = k / n * math.tau; s = Piece(); s.box(0.92, 0.66, 0.75, PALESTONE if k % 2 else STONE, T(0, -0.33, 0), bevel=0.06)
        if k % 2 == 0: s.box(0.2, 0.42, 0.05, G_PORTAL, T(0, -0.2, -0.4))
        p.put(s, T(math.cos(a) * R, c + math.sin(a) * R, 0.4) @ Rz(math.degrees(a) + 90))
    p.disc(1.72, (G_PORTAL, G_PORTAL, G_PORTAL, G_PORTAL, G_CORE, G_CORE), T(0, c, 0.35), depth=0.5, rings=6, sides=30)   # the swirl
    for (x, z, h, tilt, yaw) in ((-2.6, 1.5, 5.6, 12, 0), (-3.3, 0.5, 3.6, 24, 0), (2.7, 1.6, 4.8, -14, 30), (3.4, 0.6, 3.0, -26, 10), (-1.9, 2.6, 3.6, 5, 0), (1.7, 2.8, 4.2, -5, 0)):
        s = Piece(); s.lathe([(h * 0.13, 0), (h * 0.16, h * 0.35), (h * 0.1, h * 0.8), (0.001, h)], 5, OBSIDIAN, Ry(yaw)); s.lathe([(h * 0.03, h * 0.2), (h * 0.045, h * 0.55), (0.001, h * 0.9)], 4, G_PORTAL, T(0, 0, -h * 0.125) @ Ry(yaw)); p.put(s, T(x, 0.1, z) @ Rz(tilt))
    p.light(0, 2.9, -1.4, -2.2, 4.2); p.light(0, 1.0, -2.8, -0.9, 2.6); p.light(-2.4, 1.0, 0, -0.9, 2.4); p.light(2.4, 1.0, 0, -0.9, 2.4)
    return p


def hall():
    """Heroes: the great hall, a long timbered house with a round corner tower, blue banners and open, lit doors."""
    rng = random.Random(12); p = Piece(); w, d = 6.2, 4.0
    p.box(w + 0.15, 0.35, d + 0.15, DARKSTONE); p.box(w, 1.9, d, STONE, T(0, 0.3, 0)); y = 2.1
    p.box(w + 0.4, 1.6, d + 0.4, PLASTER, T(0, y, 0)); timbers(p, w + 0.4, 1.6, d + 0.4, y, rng)
    for i in range(5): p.put(window(0.6, 0.85, True), T(-2.5 + i * 1.15, y + 0.4, -d / 2 - 0.24)); 
    p.put(gable_roof(w + 0.4, d + 0.4, 3.0, SLATE, rng, over=0.35), T(0, y + 1.6, 0))
    for x in (-1.9, 0.6):  # dormers
        q = Piece(); q.box(1.0, 0.9, 1.2, PLASTER, T(0, 0, 0.5)); q.put(window(0.58, 0.62, True), T(0, 0.15, -0.1)); q.put(gable_roof(1.3, 1.05, 0.75, SLATE, rng, over=0.16, tile=0.34), T(0, 0.9, 0.5) @ Ry(90)); p.put(q, T(x, y + 2.25, -1.55))
    # the porch: a stone gable, open doors, a shield over them
    q = Piece(); q.box(0.5, 2.3, 1.3, STONE, T(-1.15, 0, 0)); q.box(0.5, 2.3, 1.3, STONE, T(1.15, 0, 0)); q.put(arch_gate(1.8, 2.3, 0.4, PALESTONE, 7), T(0, 0, -0.5))
    q.quad(((-0.95, 2.3, 0.1), (0.95, 2.3, 0.1), (0.95, 0, 0.1), (-0.95, 0, 0.1)), G_LAMP); q.put(gable_roof(1.7, 2.9, 1.5, SLATE, rng, over=0.2, wall=STONE, tile=0.38), T(0, 2.3, 0) @ Ry(90))
    q.lathe([(0.02, -0.12), (0.4, -0.05), (0.5, 0.05)], 8, BLUE, T(0, 2.95, -0.98) @ Rx(90)); q.lathe([(0.02, -0.16), (0.16, -0.1), (0.2, 0)], 8, GOLD, T(0, 2.95, -1.0) @ Rx(90))
    q.box(2.2, 0.2, 0.6, PALESTONE, T(0, 0, -1.0)); q.light(0, 1.2, -1.5, 1.5, 3.0); p.put(q, T(-0.6, 0.15, -d / 2 - 0.4))
    for x in (-2.55, 1.5): p.put(banner(0.8, 1.7, BLUE), T(x, 2.15, -d / 2 - 0.32))
    t = round_tower(1.25, 5.2, 3.2, SLATE, rng, 12, 3, STONE); t.light(0, 3.4, -2.2, 0.5, 1.8); p.put(t, T(w / 2 + 0.2, 0, -d / 2 + 0.7) @ Ry(12))
    p.box(0.6, 2.2, 0.6, DARKSTONE, T(-2.6, y + 3.0, 0.5)); p.box(0.76, 0.16, 0.76, STONE, T(-2.6, y + 5.2, 0.5))
    p.put(barrel(), T(1.9, 0, -d / 2 - 0.9)); p.put(barrel(), T(2.3, 0, -d / 2 - 0.5)); p.put(crate(0.6, 4), T(-2.6, 0, -d / 2 - 0.8) @ Ry(18))
    return p


def trials_tower():
    """Trials: a black spire that climbs in stages, a cold eye of light under its crown."""
    rng = random.Random(21); p = Piece(); y = 0
    p.lathe([(2.6, 0), (2.6, 0.3), (2.25, 0.3), (2.25, 0.6), (0.01, 0.6)], 8, DARKSTONE, Ry(22.5)); y = 0.55
    for (r, h) in ((1.75, 2.5), (1.42, 2.3), (1.12, 2.4)):
        p.lathe([(r * 1.08, y), (r, y + 0.25), (r * 0.94, y + h - 0.35), (r * 1.12, y + h - 0.12), (r * 1.12, y + h)], 8, DARKSTONE, Ry(22.5)); p.lathe([(r * 1.12, y + h), (r * 0.7, y + h)], 8, STONE, Ry(22.5))
        for k in range(8):  # buttress fins with pinnacles
            q = Piece(); q.box(0.26, h * 0.86, 0.5, STONE, T(0, 0, -r * 1.0)); q.lathe([(0.17, h * 0.86), (0.001, h * 0.86 + 0.75)], 4, OBSIDIAN, T(0, 0, -r * 1.05) @ Ry(45)); p.put(q, T(0, y, 0) @ Ry(22.5 + k * 45))
        for a in (0, 45, -45): p.put(window(0.42, h * 0.5, True, True, G_BLUE), T(0, y, 0) @ Ry(a) @ T(0, h * 0.28, -r * 0.93))
        y += h
    q = Piece(); R = 0.8
    for k in range(10): a = k / 10 * math.tau; q.box(0.5, 0.24, 0.4, GOLD, T(math.cos(a) * R, math.sin(a) * R, 0) @ Rz(math.degrees(a) + 90))
    q.disc(0.74, (G_BLUE, G_BLUE, G_CORE), rings=3, sides=16); p.put(q, T(0, y - 0.95, -1.36) @ Rx(12))
    p.put(cone_tiles(1.35, 3.6, 8, PLUM, rng, 0.25), T(0, y, 0) @ Ry(22.5))
    q = Piece(); q.put(door(0.9, 1.5, WOOD), T(0, 0, 0)); p.put(q, T(0, 0.55, -1.78)); p.box(1.6, 0.35, 0.8, STONE, T(0, 0, -2.6))
    p.light(0, y - 1.0, -2.6, -1.0, 2.8); p.light(0, 2.2, -2.9, -1.1, 2.6)
    for s in (-1, 1): p.put(brazier(0.8, 0.32, 1.0, 31 + s, G_BLUE), T(s * 1.5, 0.3, -2.5)); p.lights[-1] = (p.lights[-1][0], -1.0, 2.0)
    return p


def awning(w, d, row, stripe, y=2.1, drop=0.55):
    p = Piece(); n = max(4, round(w / 0.45))
    for i in range(n):
        a, b = -w / 2 + i * w / n, -w / 2 + (i + 1) * w / n; r = row if i % 2 == 0 else stripe; m = 0.5 * (a + b)
        p.quad(((a, y, d / 2), (b, y, d / 2), (b, y - drop * 0.35, 0), (a, y - drop * 0.35, 0)), r); p.quad(((a, y - drop * 0.35, 0), (b, y - drop * 0.35, 0), (b, y - drop, -d / 2), (a, y - drop, -d / 2)), r)
        p.quad(((a, y - drop, -d / 2), (b, y - drop, -d / 2), (m, y - drop - 0.28, -d / 2 - 0.02)), r)
        p.quad(((b, y - 0.03, d / 2), (a, y - 0.03, d / 2), (a, y - drop - 0.03, -d / 2), (b, y - drop - 0.03, -d / 2)), WOOD)
    for sx in (-1, 1):
        p.box(0.1, y - drop, 0.1, WOOD, T(sx * (w / 2 - 0.08), 0, -d / 2 + 0.1)); p.box(0.1, y, 0.1, WOOD, T(sx * (w / 2 - 0.08), 0, d / 2 - 0.1))
    return p


def goods(w, d, seed):
    """A counter heaped with small bright wares."""
    rng = random.Random(seed); p = Piece(); p.box(w, 0.75, d, PLANK); p.box(w + 0.12, 0.08, d + 0.12, WOOD, T(0, 0.75, 0))
    for i in range(int(w / 0.3)):
        x = -w / 2 + 0.18 + i * 0.3; r = rng.uniform(0.09, 0.14); row = rng.choice((GOLD, CRIMSON, VIOLET, PARCHMENT, BLUE, RUST, TEAL))
        p.lathe([(r, 0), (r * 1.15, r), (r * 0.5, r * 2), (r * 0.6, r * 2.6)], 6, row, T(x, 0.83, rng.uniform(-.2, .2) * d))
    return p


def market():
    """Lantern Market: a covered wagon and striped stalls under strings of lanterns."""
    rng = random.Random(33); p = Piece()
    p.put(awning(3.0, 1.9, CRIMSON, PARCHMENT), T(-1.6, 0, 0.4) @ Ry(12)); p.put(goods(2.6, 0.6, 1), T(-1.65, 0, -0.35) @ Ry(12))
    p.put(awning(2.5, 1.8, VIOLET, GOLD, 2.0), T(1.9, 0, -0.5) @ Ry(-24)); p.put(goods(2.1, 0.6, 2), T(1.65, 0, -1.2) @ Ry(-24))
    # the wagon behind them, a tun roof of green boards
    q = Piece(); q.box(3.2, 1.1, 1.7, PLANK, T(0, 0.75, 0)); q.box(3.4, 0.14, 1.9, WOOD, T(0, 0.7, 0)); n = 9
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n; f = lambda a, x: (x, 1.85 + math.sin(a) * 1.15, -math.cos(a) * 1.05)
        q.quad((f(a0, -1.75), f(a1, -1.75), f(a1, 1.75), f(a0, 1.75)), TEAL if k % 3 else GOLD)
    for sx in (-1, 1): q.quad([(sx * 1.6, 1.85 + math.sin(math.pi * k / n) * 1.1, -math.cos(math.pi * k / n) * 1.0) for k in (range(n + 1) if sx < 0 else range(n, -1, -1))], PLANK)
    for x in (-1.0, 0.0, 1.0): q.put(window(0.5, 0.5, True), T(x, 1.05, -0.87))
    from story_pieces import wheel
    for x in (-1.1, 1.1):
        for z in (-0.95, 0.95): w = wheel(0.55, 0.12, 8, WOOD); q.add(w, T(x, 0.55, z))
    p.put(q, T(0.3, 0, 2.2) @ Ry(8))
    posts = ((-3.4, -1.4), (-3.2, 2.2), (0.1, -1.7), (3.4, -1.7), (3.2, 1.6)); H = 3.1
    for (x, z) in posts: p.box(0.12, H, 0.12, WOOD, T(x, 0, z)); p.lathe([(0.12, H), (0.001, H + 0.25)], 5, GOLD, T(x, 0, z))
    for (a, b) in ((0, 1), (0, 2), (2, 3), (3, 4), (1, 4), (2, 4)):
        A, B = Vector((posts[a][0], H, posts[a][1])), Vector((posts[b][0], H, posts[b][1])); m = 5; pr = A
        for i in range(1, m + 1):
            t = i / m; q_ = A.lerp(B, t); q_.y -= math.sin(math.pi * t) * 0.55; p.beam(pr, q_, 0.025, IRON); pr = q_
            if i < m:
                g = rng.choice((G_LAMP, G_LAMP, G_WINDOW, G_HEART)); p.lathe([(0.04, -0.46), (0.18, -0.36), (0.21, -0.2), (0.13, -0.05)], 6, g, T(*q_))
    p.light(-1.6, 1.6, -1.6, 1.5, 2.8); p.light(1.6, 1.6, -2.0, 1.4, 2.6); p.light(0.2, 2.6, 0.8, 1.2, 3.0); p.light(-3, 2.4, 1, 0.8, 2.2); p.light(3, 2.4, 0.4, 0.8, 2.2)
    p.put(crate(0.6, 1), T(-3.1, 0, -0.6) @ Ry(20)); p.put(crate(0.45, 2), T(-3.0, 0.6, -0.6) @ Ry(50)); p.put(barrel(), T(3.2, 0, -0.7)); p.put(barrel(0.26, 0.7), T(2.95, 0, -0.2)); p.put(crate(0.5, 3), T(0.3, 0, -1.9) @ Ry(-15))
    return p


def crier():
    """News: the crier's house, a narrow gabled house with a bell in its turret and a great open book for a sign."""
    p = house(77, 3.0, 2.9, 2, RUST, 1.0); q = Piece(); rng = random.Random(5)
    for sx in (-1, 1):
        for sz in (-1, 1): q.box(0.12, 1.1, 0.12, WOOD, T(sx * 0.42, 0, sz * 0.42))
    q.box(1.1, 0.12, 1.1, WOOD); q.put(cone_tiles(0.85, 1.3, 6, RUST, rng), T(0, 1.05, 0)); q.lathe([(0.3, 0.3), (0.26, 0.42), (0.16, 0.7), (0.06, 0.82)], 9, GOLD); p.put(q, T(0.2, 4.7, 0))
    b = Piece()  # the book
    for s in (-1, 1): b.quad(((0, 0, 0), (s * 0.75, 0.12, -0.12), (s * 0.75, 1.02, -0.12), (0, 0.9, 0)) if s < 0 else ((0, 0.9, 0), (s * 0.75, 1.02, -0.12), (s * 0.75, 0.12, -0.12), (0, 0, 0)), PARCHMENT); b.beam((s * 0.8, 0.06, -0.1), (s * 0.8, 1.06, -0.1), 0.07, CRIMSON)
    for s in (-1, 1):
        for k in range(4): b.beam((s * 0.14, 0.72 - k * 0.15, -0.05), (s * 0.62, 0.8 - k * 0.15, -0.13), 0.035, IRON)
    b.beam((0, -0.05, 0), (0, 0.95, 0), 0.08, CRIMSON); p.put(b, T(0.1, 2.2, -1.95) @ Rx(-14) @ S(1.25, 1.25, 1.25)); p.put(lantern(1.2), T(1.3, 2.6, -2.1)); p.put(lantern(1.0), T(-1.3, 2.6, -2.1))
    return p


def notice_board():
    """Quests: a roofed board thick with parchments, a lantern on each side."""
    rng = random.Random(41); p = Piece()
    for sx in (-1, 1): p.box(0.22, 2.5, 0.22, WOOD, T(sx * 1.3, 0, 0)); p.box(0.5, 0.3, 0.5, STONE, T(sx * 1.3, 0, 0)); p.put(lantern(1.0), T(sx * 1.62, 2.3, -0.1)); p.beam((sx * 1.3, 2.3, -0.1), (sx * 1.66, 2.36, -0.1), 0.06, IRON)
    p.box(2.5, 1.55, 0.12, PLANK, T(0, 0.75, 0)); p.box(2.7, 0.12, 0.2, WOOD, T(0, 0.68, 0)); p.box(2.7, 0.12, 0.2, WOOD, T(0, 2.25, 0)); p.put(gable_roof(2.9, 0.9, 0.55, RUST, rng, over=0.16, tile=0.3, wall=WOOD), T(0, 2.45, 0))
    for (x, y, w, h, a) in ((-0.85, 0.95, 0.5, 0.66, 4), (-0.82, 1.68, 0.44, 0.45, -5), (-0.2, 1.2, 0.56, 0.82, -3), (0.42, 0.9, 0.42, 0.55, 6), (0.45, 1.58, 0.52, 0.5, 3), (0.95, 1.12, 0.4, 0.7, -5)):
        q = Piece(); q.quad(((-w / 2, h, 0), (w / 2, h, 0), (w / 2, 0, -0.02), (-w / 2, 0, -0.02)), PARCHMENT); q.box(0.09, 0.09, 0.04, CRIMSON, T(0, h - 0.13, -0.02))
        for k in range(2): q.beam((-w * 0.32, h * (0.55 - k * 0.22), -0.02), (w * 0.32, h * (0.55 - k * 0.22), -0.02), 0.03, IRON)
        p.put(q, T(x, y, -0.09 - rng.uniform(0, 0.03)) @ Rz(a))
    return p


def bell_frame():
    """Login Calendar: the day bell in a stone arch, a ring of day stones at its foot."""
    p = Piece(); p.lathe([(1.7, 0), (1.7, 0.22), (1.45, 0.22), (1.45, 0.42), (0.01, 0.42)], 12, STONE)
    for k in range(12):
        a = k / 12 * math.tau; p.lathe([(0.12, 0.22), (0.12, 0.3), (0.01, 0.34)], 6, GOLD if k < 8 else IRON, T(math.cos(a) * 1.57, 0, math.sin(a) * 1.57))
    for sx in (-1, 1): p.box(0.46, 2.5, 0.6, PALESTONE, T(sx * 1.0, 0.4, 0)); p.box(0.62, 0.2, 0.76, STONE, T(sx * 1.0, 0.4, 0)); p.box(0.6, 0.18, 0.74, STONE, T(sx * 1.0, 2.75, 0)); p.lathe([(0.2, 2.9), (0.001, 3.5)], 4, OBSIDIAN, T(sx * 1.0, 0, 0) @ Ry(45))
    a = arch_gate(1.6, 1.15, 0.5, PALESTONE, 7); a.bm.verts.ensure_lookup_table()
    bmesh.ops.delete(a.bm, geom=[v for v in a.bm.verts if v.co.y < 0.5], context='VERTS'); p.put(a, T(0, 2.55, 0))
    p.beam((-0.9, 2.95, 0), (0.9, 2.95, 0), 0.14, WOOD); p.lathe([(0.6, 1.35), (0.56, 1.5), (0.42, 1.75), (0.36, 2.2), (0.2, 2.5), (0.05, 2.58)], 14, GOLD); p.lathe([(0.52, 1.36), (0.1, 1.7)], 14, COAL, S(1, 1, 1)); p.lathe([(0.02, 1.2), (0.1, 1.28), (0.02, 1.5)], 6, IRON)
    p.lathe([(0.36, 3.55), (0.3, 3.75), (0.01, 3.8)], 10, GOLD, T(0, 0.15, 0)); return p.light(0, 1.4, -1.7, 0.9, 2.4)


def statue():
    """Achievements: a gilded champion with a raised sword on a stepped plinth in the middle of the road."""
    p = Piece(); p.lathe([(2.2, 0), (2.2, 0.2), (1.85, 0.2), (1.85, 0.42), (1.5, 0.42), (1.5, 0.62), (0.01, 0.62)], 8, STONE, Ry(22.5)); p.lathe([(1.0, 0.6), (1.0, 0.8), (0.82, 0.9), (0.78, 1.8), (0.95, 1.92), (0.95, 2.08), (0.01, 2.08)], 8, PALESTONE, Ry(22.5))
    for a in range(0, 360, 90): q = Piece(); q.lathe([(0.02, -0.07), (0.3, 0), (0.3, 0.08)], 8, GOLD, T(0, 1.35, -0.78) @ Rx(90)); p.put(q, Ry(a))
    f = Piece()  # the champion: greaves, a tabard, a breastplate, a cloak, a winged helm
    for s in (-1, 1): f.lathe([(0.13, 0), (0.12, 0.1), (0.1, 0.35), (0.13, 0.55), (0.15, 0.95)], 7, GOLD, T(s * 0.17, 0, -0.06 * s)); f.box(0.18, 0.1, 0.34, GOLD, T(s * 0.17, 0, -0.08 - 0.06 * s))
    f.lathe([(0.36, 0.62), (0.29, 0.95), (0.23, 1.12), (0.33, 1.45), (0.3, 1.62), (0.1, 1.72)], 9, GOLD, S(1, 1, 0.72)); f.lathe([(0.11, 1.68), (0.17, 1.8), (0.17, 1.95), (0.1, 2.08), (0.001, 2.14)], 8, GOLD)
    for s in (-1, 1): f.lathe([(0.01, 0.17), (0.17, 0.06), (0.18, -0.06)], 7, GOLD, T(s * 0.38, 1.52, 0)); f.quad(((s * 0.15, 1.92, 0), (s * 0.5, 2.3, 0.08), (s * 0.2, 2.08, 0.02)), GOLD); f.quad(((s * 0.2, 2.08, 0.02), (s * 0.5, 2.3, 0.08), (s * 0.15, 1.92, 0)), GOLD)
    f.beam((0.4, 1.5, 0), (0.62, 1.85, -0.1), 0.15, GOLD); f.beam((0.62, 1.85, -0.1), (0.5, 2.25, -0.14), 0.13, GOLD); f.beam((0.5, 2.3, -0.14), (0.38, 3.65, -0.1), 0.13, GOLD, 0.05); f.beam((0.24, 2.36, -0.14), (0.76, 2.4, -0.14), 0.09, GOLD); f.beam((-0.4, 1.5, 0), (-0.55, 1.1, -0.12), 0.15, GOLD)
    f.lathe([(0.02, -0.08), (0.36, -0.02), (0.42, 0.06)], 8, GOLD, T(-0.6, 0.95, -0.26) @ Rx(90) @ S(0.85, 1, 1.2))
    for k in range(5): x = -0.32 + k * 0.16; f.quad(((x, 1.55, 0.2), (x * 1.9, 0.12, 0.55 + 0.08 * (k % 2)), (x * 1.9 + 0.3, 0.12, 0.55 + 0.08 * ((k + 1) % 2)), (x + 0.16, 1.55, 0.2)), CRIMSON); f.quad(((x + 0.16, 1.55, 0.2), (x * 1.9 + 0.3, 0.12, 0.55 + 0.08 * ((k + 1) % 2)), (x * 1.9, 0.12, 0.55 + 0.08 * (k % 2)), (x, 1.55, 0.2)), CRIMSON)
    p.put(f, T(0, 2.06, 0) @ S(1.25, 1.25, 1.25))
    for a in (45, 135, 225, 315): q = Piece(); q.put(brazier(0.35, 0.26, 0.9, a), T(0, 0.42, -1.72)); p.put(q, Ry(a))
    return p


def signpost():
    """How to play: a crooked signpost with pointing boards and a lantern."""
    p = Piece(); p.lathe([(0.5, 0), (0.42, 0.25), (0.01, 0.3)], 7, ROCK); p.beam((0, 0, 0), (0.06, 2.9, 0), 0.17, WOOD)
    for (y, s, a) in ((2.3, 1, 8), (1.75, -1, -6), (1.25, 1, -14)):
        q = Piece(); q.quad(((0.0, 0.2, -0.12), (0.95, 0.2, -0.12), (1.2, 0, -0.12), (0.95, -0.2, -0.12), (0.0, -0.2, -0.12), (-0.15, 0, -0.12)), PLANK); q.beam((0.05, 0.21, -0.1), (0.98, 0.21, -0.1), 0.05, WOOD); q.beam((0.05, -0.21, -0.1), (0.98, -0.21, -0.1), 0.05, WOOD); q.beam((0.2, 0, -0.13), (0.8, 0, -0.13), 0.06, GOLD)
        p.put(q, T(0.04, y, 0) @ Ry(0 if s > 0 else 0) @ Rz(a + (0 if s > 0 else 180)))
    p.beam((0.05, 2.8, 0), (-0.55, 2.95, -0.05), 0.07, WOOD); p.put(lantern(1.1), T(-0.5, 2.92, -0.05)); return p


def titan_pit():
    """The Titan: a cracked crater with fire in it and a stone hand the size of a house reaching out."""
    rng = random.Random(55); p = Piece(); n = 18
    for k in range(n):
        a = k / n * math.tau; h = rng.uniform(0.35, 0.95) * (1.35 if math.sin(a) > 0 else 0.6); b = mp.chiselled(rng.uniform(0.5, 0.75), 300 + k, planes=9, subdiv=1)
        for f in b.faces: f.material_index = DARKSTONE if k % 3 else ROCK
        p.add(b, T(math.cos(a) * 2.6, h * 0.2, math.sin(a) * 2.35) @ S(1, h * 1.2 + 0.4, 1))
    p.lathe([(2.5, 0.12), (2.1, 0.1), (1.7, 0.1), (1.3, 0.1), (0.9, 0.1), (0.5, 0.1), (0.01, 0.1)], 30, G_LAVA)
    for k in range(9): a = rng.uniform(0, math.tau); r = rng.uniform(0.9, 2.0); b = mp.chiselled(rng.uniform(0.3, 0.55), 340 + k, planes=8, subdiv=1); p.add(b, T(math.cos(a) * r, 0.08, math.sin(a) * r) @ S(1, 0.35, 1), COAL)
    h = Piece()  # the hand: a wrist, a flat palm, spread fingers with hooked black tips, cut like boulders
    def bone(a, b, w, depth, seed, row=STONE):
        a, b = Vector(a), Vector(b); d = b - a; y = d.normalized(); x = y.cross(Vector((0, 0, -1))).normalized(); z = x.cross(y); f = Matrix(((x.x, y.x, z.x, 0), (x.y, y.y, z.y, 0), (x.z, y.z, z.z, 0), (0, 0, 0, 1)))
        h.add(mp.chiselled(1.0, seed, planes=12, subdiv=1, soften=0.05), Matrix.Translation((a + b) / 2) @ f @ S(w, d.length * 0.6, depth), row)
    bone((0, -0.5, 0), (0, 1.0, 0), 0.62, 0.5, 1); bone((0, 0.7, 0), (0, 2.1, 0), 1.0, 0.42, 2)
    for i, (x, L) in enumerate(((-0.8, 0.8), (-0.28, 1.0), (0.28, 0.95), (0.8, 0.7))):
        k = 1.0 + 0.55 * abs(x); bone((x, 1.85, 0), (x * k * 1.25, 1.95 + L, -0.12), 0.26, 0.28, 10 + i); bone((x * k * 1.25, 1.85 + L, -0.1), (x * k * 1.5, 1.95 + L * 1.8, -0.5), 0.21, 0.23, 20 + i)
        bone((x * k * 1.5, 1.88 + L * 1.8, -0.45), (x * k * 1.55, 2.0 + L * 2.0, -1.0), 0.14, 0.15, 30 + i, OBSIDIAN)
    bone((-0.75, 1.0, 0), (-1.55, 1.6, -0.2), 0.28, 0.28, 40); bone((-1.5, 1.5, -0.2), (-1.95, 2.25, -0.55), 0.2, 0.2, 41); bone((-1.9, 2.15, -0.5), (-1.95, 2.45, -0.95), 0.13, 0.13, 42, OBSIDIAN)
    for (x0, y0, x1, y1) in ((-0.1, 0.2, 0.12, 0.9), (0.12, 0.9, -0.15, 1.5), (-0.15, 1.5, -0.55, 1.9), (-0.15, 1.5, 0.3, 2.0), (0.12, 0.9, 0.55, 1.4)): h.beam((x0, y0, -0.46), (x1, y1, -0.46), 0.09, G_EMBER)
    p.put(h, T(0.1, 0.0, 0.3) @ Ry(-10) @ Rx(22) @ S(1.05, 1.05, 1.05)); p.light(0, 0.8, -0.8, 2.1, 3.6); p.light(-1.2, 0.6, 0.6, 1.2, 2.6); p.light(1.3, 0.6, 0.6, 1.2, 2.6)
    return p


PLACES = {"battle": gate, "summon": portal, "heroes": hall, "trials": trials_tower, "market": market, "news": crier, "quests": notice_board,
          "calendar": bell_frame, "achievements": statue, "help": signpost, "titan": titan_pit}
