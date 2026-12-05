# Arena life kit (owner, #118 floor sheet "Needs more": "more detail, more props, procedural plants and wildlife").
# New frame props, plants and small creatures for the floored biomes, built from code like make_props.py (same rows,
# same bake), so they share each theme's ramp material and batch with the rest of the scatter; no new textures.
#   PROPS: frame props per biome (placed round the lane, never on it)
#   PLANTS: low ground plants (scattered with a density falloff round the lane; wind sway in the game's shader)
#   CRITTERS: small ambient creatures (their own tiny flat-colour material; birds and insects animate in the game)
# Used by mockup.py now; merged into make_props.PROPS once the owner picks from the mockup sheet.
import bmesh, math, random
from mathutils import Vector
import make_props as mp
from make_props import (lathe, add_bm, ico, box, blade, two_sided, chiselled, canopy_clump, T, S, Rx, Ry, Rz,
                        BARK, LEAF_A, LEAF_B, LEAF_C, ROCK, MOSS, WOOD, STONE, CLOTH, METAL, CAP, STEM, REED, EARTH, TRIM, COAL, GLOW)


# ---------------------------------------------------------------- frame props
def barrel(seed):
    """A cooper's barrel: bulged staves (wood row, a tone step per stave), three iron hoops, a lid."""
    rng = random.Random(seed); bm = bmesh.new()
    prof = [(0.25, 0.0), (0.29, 0.2), (0.31, 0.42), (0.29, 0.64), (0.25, 0.84)]
    lathe(bm, prof, 14, WOOD, jitter=0.006, rng=rng, cap_top=True)
    for y in (0.08, 0.42, 0.76):
        r = 0.255 + 0.055 * math.sin(math.pi * y / 0.84)
        h = bmesh.new(); lathe(h, [(r + 0.012, y - 0.025), (r + 0.012, y + 0.025)], 14, METAL); add_bm(bm, h); h.free()
    return bm


def rope_coil(seed):
    """A coil of mooring rope lying flat: a stacked spiral tube."""
    bm = bmesh.new(); rng = random.Random(seed)
    turns, seg, rad = 3.2, 6, 0.03
    pts = []
    for i in range(int(turns * 14) + 1):
        a = i / 14 * math.tau; r = 0.12 + 0.07 * (i / (turns * 14))
        pts.append(Vector((math.cos(a) * r, rad + (i / (turns * 14)) * 0.05, math.sin(a) * r)))
    prev = None
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = d.cross(Vector((0, 1, 0))).normalized(); up = side.cross(d)
        ring = [bm.verts.new(p + (side * math.cos(k / seg * math.tau) + up * math.sin(k / seg * math.tau)) * rad) for k in range(seg)]
        if prev:
            for k in range(seg): bm.faces.new((prev[k], prev[(k + 1) % seg], ring[(k + 1) % seg], ring[k])).material_index = CLOTH
        prev = ring
    return bm


def bollard(seed):
    """A cast-iron mooring bollard on a stone footing."""
    bm = bmesh.new()
    lathe(bm, [(0.16, 0.0), (0.14, 0.42), (0.2, 0.5), (0.2, 0.56), (0.12, 0.62)], 12, METAL, cap_top=True)
    base = box(0.5, 0.08, 0.5, STONE, bevel=0.02); add_bm(bm, base, T(0, 0.0, 0)); base.free()
    return bm


def net_heap(seed):
    """A heaped fishing net with floats: a lumpy low mound (cloth row) with cork floats."""
    rng = random.Random(seed); bm = bmesh.new()
    m = ico(0.45, 1, CLOTH)
    for v in m.verts:
        v.co.y = max(0.0, v.co.y) * 0.35; v.co *= 1 + 0.18 * mp.noise.noise(v.co * 4 + Vector((seed, 0, 0)))
    add_bm(bm, m, T(0, 0.0, 0) @ S(1.3, 1, 0.9)); m.free()
    for k in range(6):
        a = rng.uniform(0, math.tau); f = ico(0.05, 0, TRIM); add_bm(bm, f, T(math.cos(a) * 0.45, 0.06, math.sin(a) * 0.32)); f.free()
    return bm


def log(seed, charred=False, mossy=False):
    """A fallen log: a bent, tapered trunk with broken ends and a stub branch; moss on top (fens) or coal (ember)."""
    rng = random.Random(seed); bm = bmesh.new()
    row = COAL if charred else BARK
    c = bmesh.new(); lathe(c, [(0.2, -1.1), (0.22, -0.4), (0.19, 0.5), (0.15, 1.1)], 9, row, jitter=0.02, rng=rng, cap_top=True, cap_bottom=True)
    for v in c.verts: v.co.x += 0.08 * math.sin(v.co.y * 1.6)
    add_bm(bm, c, T(0, 0.17, 0) @ Rz(90)); c.free()
    st = bmesh.new(); lathe(st, [(0.06, 0), (0.035, 0.4)], 6, row, cap_top=True); add_bm(bm, st, T(0.3, 0.3, 0.1) @ Rx(-50)); st.free()
    if mossy: mp.moss_tops(bm, seed, cut=0.62)
    if charred:  # a few embers still glowing in the splits
        for k in range(4):
            e = ico(0.035, 1, GLOW); add_bm(bm, e, T(rng.uniform(-0.8, 0.8), 0.3, rng.uniform(-0.12, 0.12))); e.free()
    return bm


def stump(seed, charred=False):
    rng = random.Random(seed); bm = bmesh.new(); row = COAL if charred else BARK
    lathe(bm, [(0.42, 0.0), (0.3, 0.12), (0.27, 0.45), (0.25, 0.55)], 10, row, jitter=0.03, rng=rng)
    top = bmesh.new(); lathe(top, [(0.25, 0.55), (0.02, 0.6)], 10, GLOW if charred else WOOD); add_bm(bm, top); top.free()
    for k in range(4):  # root flares
        a = k / 4 * math.tau + rng.uniform(-0.3, 0.3)
        r = bmesh.new(); lathe(r, [(0.09, 0), (0.03, 0.55)], 5, row, cap_top=True); add_bm(bm, r, T(math.cos(a) * 0.3, 0.06, math.sin(a) * 0.3) @ Ry(-math.degrees(a)) @ Rz(-75)); r.free()
    return bm


def driftwood(seed):
    """Sea-bleached driftwood: a twisted pale branch with two forks (stem row: pale)."""
    rng = random.Random(seed); bm = bmesh.new()
    for k, (L, r, yaw, tilt) in enumerate(((1.6, 0.09, 0, 90), (0.7, 0.05, 35, 80), (0.5, 0.04, -40, 85))):
        c = bmesh.new(); lathe(c, [(r, 0), (r * 0.8, L * 0.5), (r * 0.35, L)], 6, STEM, jitter=0.01, rng=rng, cap_top=True, cap_bottom=True)
        for v in c.verts: v.co.x += 0.05 * math.sin(v.co.y * 3 + k)
        add_bm(bm, c, T(-0.6 + k * 0.5, 0.07, 0) @ Ry(yaw) @ Rz(-tilt)); c.free()
    return bm


def kelp_heap(seed):
    """A heap of wrack on the shingle: flattened ribbons (reed row) over a low dark mound."""
    rng = random.Random(seed); bm = bmesh.new()
    m = ico(0.3, 1, EARTH)
    for v in m.verts: v.co.y = max(0, v.co.y) * 0.25
    add_bm(bm, m); m.free()
    for k in range(10):
        b = Vector((rng.uniform(-.3, .3), 0.02, rng.uniform(-.3, .3)))
        blade(bm, b, rng.uniform(0.4, 0.8), 0.04, 0.3, rng.uniform(0, 360), REED, segs=3)
    for v in bm.verts:
        if v.co.y > 0.05: v.co.y = 0.05 + (v.co.y - 0.05) * 0.18   # lying down
    two_sided(bm)
    return bm


def wreck_rib(seed):
    """A ship's rib timber sticking out of the shingle: a curved, weathered frame with an iron bolt."""
    bm = bmesh.new()
    prev = None
    for i in range(9):
        t = i / 8; a = t * 1.25
        cx, cy = -math.cos(a) * 1.0 + 1.0, math.sin(a) * 1.6
        q = [bm.verts.new((cx + dx, cy, dz)) for dx, dz in ((-0.07, -0.06), (0.07, -0.06), (0.07, 0.06), (-0.07, 0.06))]
        if prev:
            for k in range(4): bm.faces.new((prev[k], prev[(k + 1) % 4], q[(k + 1) % 4], q[k])).material_index = WOOD
        prev = q
    bm.faces.new(prev).material_index = WOOD
    return bm


def cairn(seed):
    """A waymark cairn: stacked flat stones, smaller to the top."""
    rng = random.Random(seed); bm = bmesh.new(); y = 0.0
    for k in range(6):
        r = 0.32 * (1 - k * 0.13); s = chiselled(r, seed + k, planes=8, subdiv=1)
        for v in s.verts: v.co.y *= 0.45
        add_bm(bm, s, T(rng.uniform(-0.03, 0.03), y + r * 0.4, rng.uniform(-0.03, 0.03)) @ Ry(rng.uniform(0, 360)), row=STONE); s.free()
        y += r * 0.75
    return bm


def snow_boulder(seed):
    """A crag boulder with a snow cap (the cap uses the stem row: near-white)."""
    bm = mp.rock(seed, 1.2, 0.8, 1.0)
    for f in bm.faces:
        if f.normal.y > 0.6 and f.calc_center_median().y > 0.35: f.material_index = STEM
    return bm


def rubble(seed):
    """A heap of fallen dressed stone: a few broken blocks and chips."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(7):
        sx, sy, sz = rng.uniform(0.25, 0.55), rng.uniform(0.15, 0.3), rng.uniform(0.2, 0.4)
        b = mp.block(sx, sy, sz, STONE, seed + k); add_bm(bm, b, T(rng.uniform(-0.5, 0.5), sy / 2 + (0.18 if k > 4 else 0), rng.uniform(-0.4, 0.4)) @ Ry(rng.uniform(0, 90)) @ Rz(rng.uniform(-12, 12))); b.free()
    return bm


def lily_pads(seed):
    """Lily pads with a notch, flat on a pool, one with a pale flower."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(5):
        r = rng.uniform(0.1, 0.18); cx, cz = rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5)
        c = bm.verts.new((cx, 0.01, cz)); ring = []
        for i in range(12):
            a = i / 12 * math.tau
            if i == 0: continue   # the notch
            ring.append(bm.verts.new((cx + math.cos(a) * r, 0.01, cz + math.sin(a) * r)))
        for i in range(len(ring) - 1): bm.faces.new((c, ring[i + 1], ring[i])).material_index = LEAF_A
        if k == 0:
            f = bmesh.new(); lathe(f, [(0.01, 0), (0.06, 0.03), (0.04, 0.06)], 6, STEM); add_bm(bm, f, T(cx, 0.01, cz)); f.free()
    return bm


def ember_rock(seed):
    """An ember-veined rock for the Ember Groves: a dark rock whose cracks glow."""
    bm = mp.rock(seed, 1.0, 0.7, 0.9)
    rng = random.Random(seed)
    for f in bm.faces:
        f.material_index = COAL
        if rng.random() < 0.12: f.material_index = GLOW
    return bm


# ---------------------------------------------------------------- plants (low, grassy shading, sway in the game)
def fern(seed):
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(5):
        yaw = k / 5 * 360 + rng.uniform(-15, 15); L = rng.uniform(0.45, 0.7)
        prev = None
        for s in range(5):
            t = s / 4; w = 0.09 * math.sin(math.pi * min(1, t * 1.15)) + 0.005
            p = Vector((L * t, 0.42 * L * math.sin(t * 2.2) , 0))
            l = bm.verts.new(Ry(yaw) @ (p + Vector((0, 0, -w)))); r = bm.verts.new(Ry(yaw) @ (p + Vector((0, 0, w))))
            if prev: bm.faces.new((prev[0], prev[1], r, l)).material_index = LEAF_B
            prev = (l, r)
    return two_sided(bm)


def flowers(seed):
    """A clump of small flowers: grass blades and stems with five-petal heads (cap row: the theme's accent)."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(5):
        blade(bm, Vector((rng.uniform(-.1, .1), 0, rng.uniform(-.1, .1))), rng.uniform(0.2, 0.35), 0.03, 0.1, rng.uniform(0, 360), MOSS, segs=1)
    for k in range(3):
        x, z, h = rng.uniform(-.12, .12), rng.uniform(-.12, .12), rng.uniform(0.22, 0.38)
        st = bmesh.new(); lathe(st, [(0.006, 0), (0.006, h)], 3, MOSS); add_bm(bm, st, T(x, 0, z)); st.free()
        c = bm.verts.new((x, h, z)); ring = [bm.verts.new((x + math.cos(i / 8 * math.tau) * (0.05 if i % 2 == 0 else 0.022), h + 0.01, z + math.sin(i / 8 * math.tau) * (0.05 if i % 2 == 0 else 0.022))) for i in range(8)]
        for i in range(8): bm.faces.new((c, ring[i], ring[(i + 1) % 8])).material_index = CAP
    return two_sided(bm)


def sea_grass(seed):
    """Marram / sea grass: tall thin wiry blades leaning with the wind."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(9):
        blade(bm, Vector((rng.uniform(-.15, .15), 0, rng.uniform(-.15, .15))), rng.uniform(0.35, 0.75), 0.02, rng.uniform(0.15, 0.35), rng.uniform(-30, 30), REED, segs=2)
    return two_sided(bm)


def heather(seed):
    """Low heather cushion: a squashed clump with tiny flower tips (cap row)."""
    bm = bmesh.new()
    c = canopy_clump(0.22, 0, seed, LEAF_C)
    for v in c.verts: v.co.y = max(0, v.co.y) * 0.55
    add_bm(bm, c); c.free()
    rng = random.Random(seed)
    for k in range(5):
        t = ico(0.025, 0, CAP); add_bm(bm, t, T(rng.uniform(-.18, .18), rng.uniform(0.08, 0.13), rng.uniform(-.18, .18))); t.free()
    return bm


def ash_grass(seed):
    """Scorched grass for the Ember Groves: dark bent blades, a few with glowing tips."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(7):
        blade(bm, Vector((rng.uniform(-.12, .12), 0, rng.uniform(-.12, .12))), rng.uniform(0.2, 0.45), 0.03, rng.uniform(0.15, 0.3), rng.uniform(0, 360), EARTH, segs=2)
    two_sided(bm)
    for k in range(1):
        t = ico(0.014, 0, GLOW); add_bm(bm, t, T(rng.uniform(-.1, .1), rng.uniform(0.25, 0.4), rng.uniform(-.1, .1))); t.free()
    return bm


def fungi(seed):
    """A ring of small fungi (the Black Fens' glowing caps: the cap is the glow submesh, as mushrooms)."""
    rng = random.Random(seed); bm = bmesh.new()
    for k in range(4):
        a = k / 4 * math.tau + rng.uniform(-0.3, 0.3); s = rng.uniform(0.25, 0.45)
        m = bmesh.new()
        lathe(m, [(0.05 * s, 0), (0.04 * s, 0.4 * s)], 4, STEM)
        lathe(m, [(0.04 * s, 0.36 * s), (0.2 * s, 0.4 * s), (0.001, 0.55 * s)], 6, GLOW)
        add_bm(bm, m, T(math.cos(a) * 0.22, 0, math.sin(a) * 0.22)); m.free()
    return bm


# ---------------------------------------------------------------- critters (flat colour: (r, g, b), emit)
def gull(seed):
    """A gull gliding: body, head, wings in a shallow M (white with grey wingtips)."""
    bm = bmesh.new()
    b = ico(0.07, 1, 0); add_bm(bm, b, S(2.2, 0.8, 0.8)); b.free()
    for sx in (-1, 1):
        w = [bm.verts.new(p) for p in ((0, 0.02, 0.05 * 0), (sx * 0.22, 0.07, 0.02), (sx * 0.45, 0.0, -0.04), (sx * 0.2, 0.03, -0.08), (0, 0.0, -0.06))]
        bm.faces.new(w if sx > 0 else list(reversed(w)))
    return two_sided(bm)


def butterfly(seed):
    bm = bmesh.new()
    for sx in (-1, 1):
        w = [bm.verts.new(p) for p in ((0, 0, 0), (sx * 0.05, 0.03, 0.04), (sx * 0.06, 0.02, -0.02), (sx * 0.03, 0.0, -0.05))]
        bm.faces.new(w if sx > 0 else list(reversed(w)))
    return two_sided(bm)


def crab(seed):
    bm = bmesh.new()
    s = ico(0.06, 1, 0); add_bm(bm, s, S(1.4, 0.55, 1.0)); s.free()
    for sx in (-1, 1):
        cl = ico(0.025, 0, 0); add_bm(bm, cl, T(sx * 0.07, 0.01, 0.06)); cl.free()
        for k in range(3):
            l = box(0.08, 0.01, 0.012, 0); add_bm(bm, l, T(sx * 0.09, -0.01, -0.03 + k * 0.025) @ Rz(sx * -25)); l.free()
    return bm


def frog(seed):
    bm = bmesh.new()
    b = ico(0.05, 1, 0); add_bm(bm, b, T(0, 0.035, 0) @ S(1.0, 0.75, 1.3)); b.free()
    for sx in (-1, 1):
        e = ico(0.016, 0, 0); add_bm(bm, e, T(sx * 0.025, 0.07, 0.04)); e.free()
        l = ico(0.025, 0, 0); add_bm(bm, l, T(sx * 0.045, 0.015, -0.03) @ S(0.8, 0.5, 1.6)); l.free()
    return bm


def salamander(seed):
    """An ember salamander: a low segmented body with a tail, glowing (emission)."""
    bm = bmesh.new()
    for k in range(6):
        r = 0.035 * (1 - k * 0.13); s = ico(r, 1, 0); add_bm(bm, s, T(0, r * 0.8, -k * 0.045 + 0.05 * math.sin(k * 0.8) * 0) @ T(0.02 * math.sin(k), 0, 0)); s.free()
    for sx in (-1, 1):
        for z in (0.0, -0.1):
            l = box(0.05, 0.01, 0.012, 0); add_bm(bm, l, T(sx * 0.035, 0.01, z)); l.free()
    return bm


def mote_dot(seed):
    return ico(0.02, 1, 0)


PROPS = {
    "barrel": lambda: barrel(1), "rope_coil": lambda: rope_coil(1), "bollard": lambda: bollard(1), "net_heap": lambda: net_heap(3),
    "log_moss": lambda: log(2, mossy=True), "stump": lambda: stump(3), "lily_pads": lambda: lily_pads(4),
    "log_charred": lambda: log(5, charred=True), "stump_charred": lambda: stump(6, charred=True), "ember_rock": lambda: ember_rock(7),
    "driftwood": lambda: driftwood(8), "kelp_heap": lambda: kelp_heap(9), "wreck_rib": lambda: wreck_rib(10),
    "cairn": lambda: cairn(11), "snow_boulder": lambda: snow_boulder(12), "rubble": lambda: rubble(13),
}
PLANTS = {"fern": lambda: fern(1), "flowers": lambda: flowers(2), "sea_grass": lambda: sea_grass(3), "heather": lambda: heather(4),
          "ash_grass": lambda: ash_grass(5), "fungi": lambda: fungi(6)}
CRITTERS = {"gull": gull, "butterfly": butterfly, "crab": crab, "frog": frog, "salamander": salamander, "mote": mote_dot}

# What each floored biome gets. props: (name, how many); plants: (name, weight); critters: (name, count, colour, emit, where)
# where: "sky" (high, behind the battle), "air" (low over the edge plants), "edge" (on the ground past the lane), "pool".
LIFE = {
    "saltreach harbor": dict(props=[("barrel", 3), ("rope_coil", 2), ("bollard", 2), ("net_heap", 1), ("crate", 2), ("post0", 2), ("lantern", 1)],
                             plants=[("sea_grass", 3), ("flowers", 1), ("tuft0", 1)],
                             critters=[("gull", 4, (0.9, 0.9, 0.88), 0, "sky"), ("crab", 3, (0.7, 0.28, 0.16), 0, "edge")]),
    "black fens": dict(props=[("log_moss", 2), ("stump", 2), ("lily_pads", 3), ("dead0", 1), ("reeds0", 3)],
                       plants=[("fern", 4), ("fungi", 1), ("reeds1", 1), ("tuft1", 1)],
                       critters=[("frog", 3, (0.32, 0.45, 0.18), 0, "edge"), ("mote", 26, (0.7, 1.0, 0.35), 6, "air")]),
    "ember groves": dict(props=[("log_charred", 2), ("stump_charred", 2), ("ember_rock", 3), ("dead1", 1)],
                         plants=[("ash_grass", 3), ("tuft2", 2)],
                         critters=[("salamander", 3, (1.0, 0.45, 0.12), 3, "edge"), ("mote", 30, (1.0, 0.55, 0.15), 8, "air")]),
    "storm coast": dict(props=[("driftwood", 2), ("kelp_heap", 3), ("wreck_rib", 2), ("rock1", 2)],
                        plants=[("sea_grass", 4), ("tuft0", 1)],
                        critters=[("gull", 5, (0.88, 0.9, 0.92), 0, "sky"), ("crab", 2, (0.55, 0.3, 0.2), 0, "edge")]),
    "stormcrown crag": dict(props=[("cairn", 2), ("snow_boulder", 3), ("pine0", 2), ("log_moss", 1)],
                            plants=[("heather", 3), ("flowers", 2), ("tuft1", 1)],
                            critters=[("gull", 2, (0.25, 0.2, 0.16), 0, "sky"), ("butterfly", 4, (0.55, 0.7, 1.0), 0, "air")]),
    "burning ruins": dict(props=[("rubble", 3), ("column1", 1), ("ember_rock", 2), ("brazier", 0)],
                          plants=[("tuft2", 3), ("ash_grass", 1)],
                          critters=[("mote", 34, (1.0, 0.5, 0.15), 8, "air"), ("salamander", 2, (1.0, 0.45, 0.12), 3, "edge")]),
}


if __name__ == "__main__":
    # Only the arena life meshes, to append to props.bytes without re-exporting (and drifting) the rest of the kit (L166):
    #   python arena_life.py OUT.bytes   then   node append_sbp.mjs props.bytes OUT.bytes props.bytes
    import sys
    mp.PROPS[:] = list(PROPS.items()) + list(PLANTS.items()); mp.GRASSY.update(PLANTS)
    stats, _, n = mp.export(sys.argv[-1])
    for st in stats: print(f"{st[0]:14s} verts {st[1]:5d} tris {st[2]:5d}")
    print("wrote", n, "bytes")
