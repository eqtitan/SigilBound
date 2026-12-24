# Hand-built landmarks (docs/sigilbound/art/CAMPAIGN_SCENES_PLAN.md, M4): the five lairs whose landmark glows, modelled in
# code, no image-to-3D. Same output as i3d_landmark.py (Resources/Scenery/Landmarks/NAME.bytes, SBL1), so the game paints
# them from the chapter's ramp like the rest, and each replaces the procedural mesh of the same name.
#   python sculpt_landmarks.py [NAME ...]     (Blender's bpy 4.2; no name = all; then run mesh_bounds.py)
#   OUT=DIR python sculpt_landmarks.py NAME   (write somewhere else)
# How: the model is built from bevelled blocks, logs, crystals and voxel-merged rock in the game's axes (y up, the camera at
# -z), unwrapped with the side the cameras see given most of the texture, then two maps are baked with Cycles from one
# procedural material: a shade (occlusion, light from above, chisel marks, cracks, worn edges) and a material row.
# Rows 0-15 are make_props.py's. Two more are the game's (Client/SceneryPaint.LandmarkTexture):
#   17 FIRE  a graded glow: shade = heat (0 dull and deep, 1 the full glow colour)
#   18 GLASS a lit crystal body in the glow colour: shade = deep to pale, only its palest parts glow a little
import bpy, bmesh, math, os, random, struct, sys
import numpy as np
from mathutils import Vector, Matrix, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_props import (lathe, box, ico, canopy_clump, chiselled, T, S, Rx, Ry, Rz, BARK, LEAVES, ROCK, MOSS, WOOD, STONE,
                        CLOTH, METAL, EARTH, TRIM, COAL)
import make_props as mp
from story_pieces import put

FIRE, GLASS = 17, 18
HEAT = "ember"   # the per-vertex heat; not "heat", a name Cycles keeps for smoke and reads as 0
HERE = os.path.dirname(os.path.abspath(__file__))
SCENERY = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Resources", "Scenery"))
TEX = 512
MAX_TRIS = 4000


# ------------------------------------------------------------------ building blocks
def heat_layer(bm):
    l = bm.verts.layers.float.get(HEAT)
    return l if l is not None else bm.verts.layers.float.new(HEAT)   # `is not None`: a layer counts as false



def add(dst, src, m=None, heat=None):
    """put() that also carries the per-vertex heat (FIRE: how hot; GLASS: how far along the crystal)."""
    ls = src.verts.layers.float.get(HEAT); ld = heat_layer(dst)
    m = m or Matrix.Identity(4); vm = {}
    for v in src.verts:
        n = dst.verts.new(m @ v.co); n[ld] = heat if heat is not None else (v[ls] if ls is not None else 0.0); vm[v] = n
    flip = m.to_3x3().determinant() < 0
    for f in src.faces:
        vs = [vm[v] for v in f.verts]
        try: nf = dst.faces.new(vs[::-1] if flip else vs)
        except ValueError: continue          # the same three points twice (a voxel skin's pinch)
        nf.material_index = f.material_index
    src.free()
    return dst


def block(sx, sy, sz, row, rng, bevel=0.05, jitter=0.03):
    """A dressed stone: a bevelled box whose corners are a little off, so no two are alike."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx + rng.uniform(-jitter, jitter), (v.co.y + 0.5) * sy + rng.uniform(-jitter, jitter), v.co.z * sz + rng.uniform(-jitter, jitter)))
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5)
    for f in bm.faces: f.material_index = row
    return bm


def log(length, r, row, rng, sides=8, bend=0.0, taper=0.85, segs=3):
    """A log lying along +y from the origin: knobbly rings, a slight bend, sawn ends in WOOD."""
    bm = bmesh.new(); rings = []
    ph = rng.uniform(0, 6.28)
    for k in range(segs + 1):
        t = k / segs; rr = r * (1 + (taper - 1) * t)
        ring = [bm.verts.new((math.cos(a) * rr * (1 + 0.1 * math.sin(3 * a + ph + t)) + bend * math.sin(math.pi * t),
                              t * length, math.sin(a) * rr * (1 + 0.1 * math.sin(2 * a + ph)))) for a in [i / sides * math.tau for i in range(sides)]]
        rings.append(ring)
    for k in range(segs):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j])).material_index = row
    bm.faces.new(rings[-1][::-1]).material_index = WOOD; bm.faces.new(rings[0]).material_index = WOOD
    return bm


def aim(a, b):
    """A matrix that puts +y from a to b."""
    d = Vector(b) - Vector(a)
    return Matrix.Translation(a) @ d.to_track_quat('Y', 'Z').to_matrix().to_4x4(), d.length


def crystal(h, r, rng, row=GLASS, sides=6, bevel=True):
    """A six-sided crystal: uneven sides, slightly swelling shaft, an off-centre chisel tip."""
    bm = bmesh.new(); hl = heat_layer(bm)
    ang = [(i + rng.uniform(-0.22, 0.22)) / sides * math.tau for i in range(sides)]
    rad = [r * rng.uniform(0.8, 1.15) for _ in range(sides)]
    prof = [(0.0, 0.72), (0.55, 1.0), (rng.uniform(0.74, 0.82), 0.86)]
    rings = []
    for k, (t, w) in enumerate(prof):
        ring = []
        for i, (a, q) in enumerate(zip(ang, rad)):
            y = t * h + (rng.uniform(-0.07, 0.07) * h if k == 2 else 0)
            v = bm.verts.new((math.cos(a) * q * w, y, math.sin(a) * q * w)); v[hl] = t; ring.append(v)
        rings.append(ring)
    tip = bm.verts.new((rng.uniform(-0.35, 0.35) * r, h, rng.uniform(-0.35, 0.35) * r)); tip[hl] = 1
    for k in range(2):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]))
    for i in range(sides): bm.faces.new((rings[2][i], tip, rings[2][(i + 1) % sides]))
    if bevel:
        es = [e for e in bm.edges if not e.is_boundary and e.calc_face_angle(0) > 0.45]
        bmesh.ops.bevel(bm, geom=es, offset=r * 0.09, segments=1, affect='EDGES', profile=0.5, clamp_overlap=True)
    for f in bm.faces: f.material_index = row
    return bm


def flame(h, r, rng, sides=6, segs=6, lean=0.0):
    """A tongue of fire: a twisting, swaying body that swells low and draws out to a hooked tip. Hot at the foot."""
    bm = bmesh.new(); hl = heat_layer(bm)
    ph = rng.uniform(0, 6.28); tw = rng.uniform(1.0, 2.2) * rng.choice((-1, 1)); rings = []
    for k in range(segs):
        t = k / segs
        w = r * (0.62 + 1.5 * t * (1 - t) ** 1.2) * (1 - t ** 2.2)
        cx = lean * h * t * t + 0.16 * h * t * math.sin(ph + t * 4.2); cz = 0.12 * h * t * math.cos(ph + t * 3.6)
        ring = []
        for i in range(sides):
            a = i / sides * math.tau + tw * t
            q = w * (1.0 if i % 2 else 0.62)
            v = bm.verts.new((cx + math.cos(a) * q, t * h, cz + math.sin(a) * q)); v[hl] = 1.0 - 0.42 * t - (0.0 if i % 2 == 0 else 0.12); ring.append(v)
        rings.append(ring)
    tip = bm.verts.new((lean * h + 0.16 * h * math.sin(ph + 4.2), h, 0.12 * h * math.cos(ph + 3.6))); tip[hl] = 0.42
    for k in range(segs - 1):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]))
    for i in range(sides): bm.faces.new((rings[-1][i], tip, rings[-1][(i + 1) % sides]))
    for f in bm.faces: f.material_index = FIRE
    return bm


def boulder(r, seed, row=ROCK, subdiv=1):
    bm = chiselled(r, seed, planes=9, soften=0.08, subdiv=subdiv)
    for f in bm.faces: f.material_index = row
    return bm


def crag(seed):
    """A split slab: a box with its corners knocked off and its faces tipped, flat where chiselled() is round."""
    rng = random.Random(seed); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.75)
    for _ in range(4):
        n = Vector((rng.uniform(-1, 1), rng.uniform(-0.7, 0.9), rng.uniform(-1, 1))).normalized()
        r = bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=n * rng.uniform(0.82, 1.0), plane_no=n, clear_outer=True)
        bmesh.ops.contextual_create(bm, geom=[e for e in r["geom_cut"] if isinstance(e, bmesh.types.BMEdge)])
    for v in bm.verts: v.co += Vector((rng.uniform(-.08, .08), rng.uniform(-.08, .08), rng.uniform(-.08, .08)))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.05, segments=1, affect='EDGES', profile=0.5, clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces: f.material_index = ROCK
    return bm


def to_object(bm, name="tmp"):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for _ in range(19): me.materials.append(None)
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob); return ob


def from_object(ob):
    dg = bpy.context.evaluated_depsgraph_get(); ev = ob.evaluated_get(dg)
    bm = bmesh.new(); bm.from_mesh(ev.to_mesh()); ev.to_mesh_clear()
    me = ob.data; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me); return bm


def merge_rock(bm, voxel, tris, row, sharpen=True, cut=None):
    """Melts overlapping lumps into one skin (voxel remesh), carves `cut` out of it, then thins it to `tris`."""
    ob = to_object(bm)
    m = ob.modifiers.new("v", 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel
    if cut is not None:
        co = to_object(cut, "cut"); c = ob.modifiers.new("c", 'BOOLEAN'); c.operation = 'DIFFERENCE'; c.solver = 'EXACT'; c.object = co
        m2 = ob.modifiers.new("v2", 'REMESH'); m2.mode = 'VOXEL'; m2.voxel_size = voxel
    out = from_object(ob)
    if cut is not None: bpy.data.objects.remove(co)
    bmesh.ops.triangulate(out, faces=list(out.faces)); n = len(out.faces)
    ob = to_object(out); d = ob.modifiers.new("d", 'DECIMATE'); d.ratio = min(1, tris / n)
    out = from_object(ob)
    for f in out.faces: f.material_index = row
    return out


def drop_crumbs(bm, least=40):
    """Removes loose bits of fewer than `least` triangles that the remesh leaves behind."""
    seen = set(); crumbs = []
    for f in bm.faces:
        if f in seen: continue
        seen.add(f); piece = [f]
        for g in piece:
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen: seen.add(h); piece.append(h)
        if len(piece) < least: crumbs += piece
    bmesh.ops.delete(bm, geom=crumbs, context='FACES')


# ------------------------------------------------------------------ the landmarks
def glass_wastes():
    """The singing spires: a crown of leaning glass spires burst out of the dunes, a fallen one, fused rock at the foot."""
    rng = random.Random(61); bm = bmesh.new()
    big = [  # x, z, height, radius, lean x, lean z
        (0.15, 0.5, 6.1, 0.62, 2, 4), (-1.05, 0.35, 5.0, 0.56, 11, 2), (1.3, 0.3, 4.6, 0.55, -12, 3), (-2.1, 0.6, 3.9, 0.5, 21, 4),
        (2.35, 0.55, 3.7, 0.5, -20, 2), (-0.45, -0.45, 3.5, 0.46, 7, -9), (0.85, -0.5, 3.0, 0.44, -10, -12), (-3.05, 0.2, 2.6, 0.42, 32, -3),
        (3.2, 0.15, 2.7, 0.4, -33, -4), (0.6, 1.4, 4.9, 0.5, -5, 13), (-1.6, 1.4, 4.2, 0.46, 14, 12), (2.0, 1.5, 3.9, 0.46, -16, 13)]
    for x, z, h, r, lx, lz in big:
        add(bm, crystal(h + 0.4, r, rng), T(x, -0.35, z) @ Rz(lx) @ Rx(lz) @ Ry(rng.uniform(0, 60)))
    for k in range(26):  # splinters round the feet
        a = rng.uniform(0, math.tau); d = rng.uniform(0.75, 1.0)
        x, z = math.cos(a) * 3.5 * d, math.sin(a) * 1.55 * d + 0.2
        h = rng.uniform(0.5, 1.5) * (1.25 if z < 0 else 0.9)
        add(bm, crystal(h, h * rng.uniform(0.13, 0.19), rng, bevel=False), T(x, -0.1, z) @ Rz(-math.cos(a) * rng.uniform(15, 45)) @ Rx(math.sin(a) * rng.uniform(10, 40)))
    add(bm, crystal(2.6, 0.36, rng), T(1.5, 0.22, -1.65) @ Ry(20) @ Rz(-86))      # a spire that fell and broke
    add(bm, crystal(0.9, 0.3, rng), T(-2.4, 0.15, -1.5) @ Ry(-35) @ Rz(-80))
    base = bmesh.new()  # the fused crust the spires broke through
    for k in range(15):
        a = k / 15 * math.tau; r = rng.uniform(0.6, 1.0)
        put(base, chiselled(r, 300 + k, planes=8, soften=0.1, subdiv=1), T(math.cos(a) * 2.75, -0.18, math.sin(a) * 1.2 + 0.4) @ Rz(-math.cos(a) * 20) @ S(1.2, 0.62, 0.95))
    add(bm, merge_rock(base, 0.13, 900, ROCK))
    return bm


def hollow_deep():
    """The cavern mouth: a cliff of heaped slabs split by a cave, its throat lit violet by the crystals inside, old mine timbers."""
    rng = random.Random(82); bm = bmesh.new()
    def slab(x, y, z, w, h, d, seed, rz=0, ry=0): add(bm, crag(seed), T(x, y, z) @ Rz(rz) @ Ry(ry) @ S(w, h, d), heat=0.0)
    for sx in (-1, 1):  # two broken piers beside the mouth, stepping down and back to the sides
        for c, (x, z, w, top) in enumerate(((2.35, 0.1, 1.0, 3.3), (3.55, 0.55, 1.05, 4.3), (4.75, 0.9, 0.95, 2.5))):
            y, n = -0.2, 0
            while y < top:
                h = rng.uniform(0.6, 0.95); k = 1 - 0.16 * y / top
                slab(sx * (x + rng.uniform(-.12, .12) + 0.05 * y), y + h * 0.62, z + rng.uniform(-.15, .15), w * k * rng.uniform(0.95, 1.15), h, 1.05 * k, 600 + c * 10 + n + (100 if sx > 0 else 0), rng.uniform(-6, 6), rng.uniform(-28, 28))
                y += h * 1.32; n += 1
    for x, y, z, w, h, d, rz in ((-1.25, 3.0, -0.05, 1.05, 0.62, 1.0, 24), (0.05, 3.42, -0.2, 1.35, 0.66, 1.1, -3), (1.35, 2.95, 0.0, 1.05, 0.6, 1.0, -26),   # the brow
                                 (-0.95, 4.2, 0.35, 1.25, 0.72, 1.0, 9), (0.95, 4.3, 0.3, 1.15, 0.8, 1.0, -8), (0.1, 5.0, 0.6, 1.0, 0.72, 0.9, 4)): slab(x, y, z, w, h, d, 640 + int(x * 10) + int(y * 7), rz, 20)
    # the throat: a ragged tunnel running back, its walls hotter the deeper they go
    pts = [(-1.75, -0.1), (-1.85, 0.8), (-1.6, 1.75), (-0.95, 2.6), (0.05, 2.95), (0.95, 2.55), (1.6, 1.7), (1.8, 0.75), (1.7, -0.1)]
    th = bmesh.new(); hl = heat_layer(th); loops = []
    for z, s, dx, ht in ((-0.35, 1.0, 0, 0.0), (0.35, 0.93, 0, 0.16), (1.1, 0.84, 0.05, 0.42), (1.9, 0.72, 0.1, 0.72), (2.5, 0.42, 0.1, 0.95)):
        lp = []
        for x, y in pts:
            q = rng.uniform(0.9, 1.08); v = th.verts.new((x * s * q + dx, max(-0.12, y * s * q), z + rng.uniform(-.12, .12))); v[hl] = ht; lp.append(v)
        loops.append(lp)
    for a, b in zip(loops, loops[1:]):
        for i in range(len(pts) - 1): th.faces.new((a[i], b[i], b[i + 1], a[i + 1]))
    th.faces.new(loops[-1]); 
    bmesh.ops.triangulate(th, faces=list(th.faces)); th.normal_update()
    for f in th.faces:
        c = f.calc_center_median()
        if f.normal.dot(Vector((0, 1.2, c.z - 0.6)) - c) < 0: f.normal_flip()   # its faces look inward
        f.material_index = ROCK
    add(bm, th)
    for x, z, h, r, lx in ((0.1, 1.5, 2.1, 0.34, 4), (-0.6, 1.35, 1.6, 0.28, 18), (0.8, 1.3, 1.45, 0.26, -20), (-0.25, 0.95, 0.95, 0.18, 10), (0.5, 0.9, 0.85, 0.17, -14)):
        c = crystal(h, r, rng, row=FIRE, bevel=False); l = heat_layer(c)
        for v in c.verts: v[l] = 0.62 + 0.38 * v[l]
        add(bm, c, T(x, 0.0, z) @ Rz(lx) @ Rx(-6))
    for x, z, h, r, lx, lz in ((-2.35, -1.0, 1.7, 0.24, 14, -8), (-2.8, -0.9, 1.15, 0.2, 30, -10), (-1.98, -1.15, 0.85, 0.16, -8, -18), (2.45, -0.95, 1.35, 0.22, -20, -10),
                               (2.05, -1.15, 0.75, 0.15, 6, -20), (3.0, -0.9, 0.8, 0.16, -34, -6), (-0.9, 3.2, 0.0, 0, 0, 0)):
        if h: add(bm, crystal(h, r, rng), T(x, -0.1, z) @ Rz(lx) @ Rx(lz))
    for k in range(6):  # stalactites hang from the lip
        x = -1.05 + k * 0.42; y = 2.72 - abs(x) * 0.62; l = rng.uniform(0.35, 0.8)
        c = bmesh.new(); lathe(c, [(0.13, 0.12), (0.1, -l * 0.35), (0.001, -l)][::-1], 5, ROCK); add(bm, c, T(x, y, -0.2 + rng.uniform(-.1, .15)))
    for sx in (-1, 1):  # the miners' frame, leaning
        a = (sx * 1.62, -0.1, -1.1); b = (sx * 1.38, 2.62, -0.95); m, L = aim(a, b); add(bm, log(L, 0.13, BARK, rng, 7), m)
    m, L = aim((-1.95, 2.52, -1.0), (1.9, 2.72, -1.05)); add(bm, log(L, 0.14, BARK, rng, 7, bend=0.05), m)
    m, L = aim((1.5, 1.75, -1.02), (0.85, 2.6, -1.02)); add(bm, log(L, 0.08, BARK, rng, 6, segs=1), m)
    for k in range(7):  # the old track, running out toward the fight
        add(bm, block(1.25, 0.07, 0.17, WOOD, rng, 0, 0.03), T(0.05 + rng.uniform(-.05, .05), 0.0, 0.6 - k * 0.48) @ Ry(rng.uniform(-7, 7)))
    for sx in (-0.38, 0.42): add(bm, block(0.06, 0.09, 3.4, METAL, rng, 0, 0.01), T(sx, 0.07, -0.85))
    for k in range(9):  # fallen rock
        a = rng.uniform(-1, 1); add(bm, boulder(rng.uniform(0.22, 0.5), 470 + k, subdiv=0), T(math.copysign(1.9 + abs(a) * 2.8, a), 0.08, rng.uniform(-1.9, -1.2)))
    return bm


def last_pyre():
    """The last pyre: a round dais of cut stone, a great stack of logs burning on it, iron fire baskets round the rim."""
    rng = random.Random(103); bm = bmesh.new()
    for k, (r0, r1, n) in enumerate(((3.62, 2.75, 22), (2.85, 2.0, 18), (2.1, 1.2, 14))):  # three rings of stones
        y = k * 0.36
        for i in range(n):
            a0 = (i + 0.03) / n * math.tau + k * 0.13; a1 = (i + 0.97) / n * math.tau + k * 0.13
            if math.sin((a0 + a1) / 2) > 0.8 and k < 2: continue                 # behind, never seen
            jo = rng.uniform(-0.05, 0.05); top = 0.36 + rng.uniform(-0.02, 0.025)
            st = bmesh.new(); vs = []
            for yy, ins in ((0, 0), (top - 0.05, 0), (top, 0.05)):
                vs.append([st.verts.new((math.cos(a) * r, yy, math.sin(a) * r)) for a, r in ((a0 + ins / r0, r0 + jo - ins), (a1 - ins / r0, r0 + jo - ins), (a1 - ins / r0, r1), (a0 + ins / r0, r1))])
            for lo, hi in zip(vs, vs[1:]):
                for e in (0, 1, 3): f = (e + 1) % 4; st.faces.new((lo[e], hi[e], hi[f], lo[f]))
            st.faces.new(vs[-1][::-1]); bmesh.ops.recalc_face_normals(st, faces=list(st.faces))
            for f in st.faces: f.material_index = STONE
            add(bm, st, T(0, y, 0))
    ash = bmesh.new(); lathe(ash, [(1.3, 1.02), (0.9, 1.16), (0.001, 1.22)], 12, COAL); add(bm, ash, heat=0.55)
    for lay in range(5):  # the crib, narrowing as it climbs
        w = 2.35 - lay * 0.2; y = 1.24 + lay * 0.35
        for j in range(3):
            off = (j - 1) * w * 0.36 + rng.uniform(-.06, .06); r = rng.uniform(0.15, 0.2)
            a, b = ((-w / 2 - rng.uniform(0, .25), y, off), (w / 2 + rng.uniform(0, .25), y + rng.uniform(-.05, .05), off)) if lay % 2 == 0 else ((off, y, -w / 2 - rng.uniform(0, .25)), (off, y, w / 2 + rng.uniform(0, .25)))
            m, L = aim(a, b); add(bm, log(L, r, BARK, rng, 7, bend=rng.uniform(-.04, .04), segs=2), m, heat=0.35 + 0.13 * lay)
    for k in range(7):  # long logs leaned against it
        a = k / 7 * math.tau + rng.uniform(-.12, .12); d = rng.uniform(1.25, 1.5)
        m, L = aim((math.cos(a) * d, 1.02, math.sin(a) * d), (math.cos(a) * 0.28 + rng.uniform(-.12, .12), rng.uniform(2.9, 3.4), math.sin(a) * 0.28))
        add(bm, log(L, rng.uniform(0.12, 0.16), BARK, rng, 7, segs=3), m, heat=0.7)
    for k in range(15):  # the fire: an inner ring that climbs through the logs, tall tongues over the top
        inner = k < 6; a = (k / 6 if inner else (k - 6) / 8 + 0.06) * math.tau; d = 0.3 if inner else 1.02
        if k == 14: a, d = 0, 0
        h = 3.5 if k == 14 else rng.uniform(2.5, 3.1) if inner else rng.uniform(1.5, 2.2)
        add(bm, flame(h, 0.72 if k == 14 else 0.5 if inner else 0.36, rng, lean=-0.12 * math.cos(a) if d else 0), T(math.cos(a) * d, 2.3 if k == 14 else 1.9 if inner else 1.35 + rng.uniform(0, .5), math.sin(a) * d * 0.9))
    for k in range(5):  # licks between the lower logs
        a = -math.pi * (0.12 + 0.19 * k); add(bm, flame(rng.uniform(0.6, 0.95), 0.17, rng, 5, 4), T(math.cos(a) * 1.0, 1.25, math.sin(a) * 1.0))
    for k in range(4):  # iron baskets on the rim
        a = -math.pi * (0.06 + 0.88 * k / 3); x, z = math.cos(a) * 3.95, math.sin(a) * 2.7 + 0.5
        p = bmesh.new(); lathe(p, [(0.2, 0), (0.09, 0.14), (0.055, 0.3), (0.05, 1.45), (0.12, 1.5)], 6, METAL); add(bm, p, T(x, 0, z))
        b = bmesh.new(); lathe(b, [(0.1, 1.5), (0.26, 1.62), (0.33, 1.9), (0.28, 1.9), (0.001, 1.78)], 7, METAL); add(bm, b, T(x, 0, z))
        for j in range(3): add(bm, flame(rng.uniform(0.45, 0.75), 0.13, rng, 5, 4), T(x + rng.uniform(-.1, .1), 1.74, z + rng.uniform(-.1, .1)))
    for k in range(7):  # spare wood and rubble at the foot
        a = -math.pi * rng.uniform(0.05, 0.95); add(bm, boulder(rng.uniform(0.14, 0.28), 520 + k, STONE, 0), T(math.cos(a) * 4.0, 0.05, math.sin(a) * 3.7))
    return bm


def drowned_shrine():
    """The drowned shrine: a small temple sunk to one side in the fen, a corner fallen, the Shadow shard burning over its altar."""
    rng = random.Random(125); bm = bmesh.new(); sh = bmesh.new()
    for k, (w, d) in enumerate(((4.5, 3.7), (4.0, 3.2))):  # the plinth, block by block along the front
        n = 6 - k
        for i in range(n): add(sh, block(w / n * 0.985, 0.3, d, STONE, rng, 0.04, 0.02), T((i + 0.5) / n * w - w / 2, k * 0.29 - 0.15, 0.2))
    def column(h, broken=False):
        c = bmesh.new()
        add(c, block(0.62, 0.14, 0.62, STONE, rng, 0.03, 0.01))
        s = bmesh.new(); lathe(s, [(0.27, 0.14), (0.29, 0.2), (0.225, 0.29), (0.23, h * 0.45), (0.195, h - 0.3), (0.24, h - 0.24), (0.3, h - 0.12)], 10, STONE, cap_top=True); add(c, s)
        if not broken: add(c, block(0.64, 0.13, 0.64, STONE, rng, 0.03, 0.01), T(0, h - 0.13, 0))
        return c
    for x, z, h, br in ((-1.6, -1.0, 2.3, 0), (1.6, -1.0, 0.95, 1), (-1.6, 1.3, 2.3, 0), (1.6, 1.3, 2.3, 0)): add(sh, column(h, br), T(x, 0.43, z))
    for i in range(3): add(sh, block(1.02, 1.95, 0.35, STONE, rng, 0.03, 0.02), T(-1.02 + i * 1.02, 0.43, 1.35))   # back wall
    # the niche: a pointed arch framing the dark, the altar and the shard
    arch = [(-0.72, 0), (-0.72, 0.95), (-0.5, 1.45), (0, 1.85), (0.5, 1.45), (0.72, 0.95), (0.72, 0)]
    n = bmesh.new(); n.faces.new([n.verts.new((x, y, 0)) for x, y in arch]).material_index = COAL; bmesh.ops.recalc_face_normals(n, faces=list(n.faces))
    if list(n.faces)[0].normal.z > 0: bmesh.ops.reverse_faces(n, faces=list(n.faces))
    add(sh, n, T(0, 0.43, 1.15), heat=0.9)
    for (x0, y0), (x1, y1) in zip(arch, arch[1:]):
        m, L = aim((x0, y0 + 0.43, 1.08), (x1, y1 + 0.43, 1.08)); add(sh, block(0.24, L, 0.26, STONE, rng, 0.03, 0.015), m)
    add(sh, block(1.0, 0.55, 0.6, STONE, rng, 0.05, 0.02), T(0, 0.43, 0.35)); add(sh, block(1.2, 0.12, 0.75, STONE, rng, 0.03, 0.02), T(0, 0.98, 0.35))
    c = crystal(1.05, 0.2, rng, row=FIRE); l = heat_layer(c)
    for v in c.verts: v[l] = 0.7 + 0.3 * v[l]
    add(sh, c, T(0, 1.18, 0.3) @ Rz(5))
    for x in (-0.42, 0.45): add(sh, crystal(0.34, 0.07, rng, row=GLASS, bevel=False), T(x, 1.08, 0.2) @ Rz(-x * 40))
    # the roof: slid toward the missing corner, its beams showing where the tiles went
    rf = bmesh.new()
    add(rf, block(3.75, 0.24, 0.34, STONE, rng, 0.03, 0.02), T(0, 0, -1.2)); add(rf, block(3.75, 0.24, 0.34, STONE, rng, 0.03, 0.02), T(0, 0, 1.3))
    for x in (-1.72, 1.72): add(rf, block(0.32, 0.22, 2.3, STONE, rng, 0.03, 0.02), T(x, 0.0, 0.05))
    slope = math.degrees(math.atan2(0.95, 1.85))
    for side in (-1, 1):  # gable ends turned to the camera: the ridge runs front to back, tiles in overlapping courses
        for row_ in range(4):
            for col in range(5):
                if side > 0 and (col, row_) in ((0, 0), (0, 1), (1, 0), (0, 2), (1, 1)): continue   # the hole over the broken column
                x = side * (1.95 - row_ * 0.47); y = 0.26 + row_ * 0.245
                t = block(0.6, 0.07, 0.62, EARTH, rng, 0.0, 0.025); add(rf, t, T(x, y, -1.35 + col * 0.63) @ Rz(-side * slope + rng.uniform(-3, 3)))
    for z in (-1.3, -0.45, 0.4, 1.25):
        for side in (-1, 1): m, L = aim((side * 1.95, 0.16, z), (0, 1.16, z)); add(rf, log(L, 0.065, BARK, rng, 5, segs=1), m)
    m, L = aim((0.02, 1.24, -1.7), (0, 1.24, 1.6)); add(rf, log(L, 0.1, BARK, rng, 6, segs=1), m)
    g = bmesh.new(); g.faces.new([g.verts.new(p) for p in ((-1.6, 0.22, -1.22), (0, 1.06, -1.22), (0.95, 0.56, -1.22), (0.55, 0.22, -1.22))]).material_index = STONE; add(rf, g)
    add(sh, rf, T(0.06, 2.63, 0.05) @ Rz(-3))   # resting on the capitals
    add(bm, sh, T(0, -0.3, 0) @ Rz(-4) @ Rx(-3))
    for (x, y, z, ry, rz, h) in ((2.75, 0.05, -1.75, 28, -84, 1.5), (3.5, 0.0, -0.7, 75, -88, 0.8)):  # the fallen column, in two
        s = bmesh.new(); lathe(s, [(0.2, 0), (0.23, h * 0.5), (0.24, h)], 10, STONE, cap_top=True, cap_bottom=True); add(bm, s, T(x, y, z) @ Ry(ry) @ Rz(rz))
    for k in range(6): add(bm, boulder(rng.uniform(0.18, 0.4), 540 + k, STONE, 0), T(rng.uniform(1.5, 3.4), -0.02, rng.uniform(-2.1, -1.4)))
    for k, (x, z, h) in enumerate(((-3.3, -1.5, 1.7), (-2.3, -2.2, 1.35), (2.2, -2.45, 1.5), (3.75, -1.6, 1.8), (-3.8, 0.2, 1.9))):  # spirit lanterns on crooked stakes
        lean = rng.uniform(-9, 9); m = T(x, -0.2, z) @ Rz(lean); add(bm, log(h, 0.05, BARK, rng, 5, bend=0.06, segs=2), m)
        m2, L = aim((0, h - 0.08, 0), (0.3, h + 0.06, 0)); add(bm, log(L, 0.03, BARK, rng, 4, segs=1), m @ m2)
        lm = m @ T(0.28, h - 0.42, 0); g = ico(0.095, 0, FIRE); add(bm, g, lm @ T(0, 0.13, 0), heat=0.85)
        add(bm, block(0.22, 0.05, 0.22, METAL, rng, 0, 0), lm); r = bmesh.new(); lathe(r, [(0.17, 0.25), (0.02, 0.42)], 5, METAL, cap_bottom=True); add(bm, r, lm)
        for a in range(4): add(bm, block(0.022, 0.22, 0.022, METAL, rng, 0, 0), lm @ T(0.09 * (1 if a & 1 else -1), 0.04, 0.09 * (1 if a & 2 else -1)))
    return bm


CROWN = [(-2.6, 7.2, 0.3, 1.45), (-1.3, 8.2, -0.5, 1.6), (0.2, 8.7, 0.2, 1.7), (1.6, 8.1, -0.4, 1.55), (2.8, 7.1, 0.2, 1.4), (-1.9, 7.3, 1.3, 1.4), (1.9, 7.4, 1.4, 1.4),
         (0.1, 7.5, -1.5, 1.35), (-3.3, 6.5, -0.4, 0.7), (3.45, 6.4, -0.3, 0.7), (-0.6, 9.3, 0.6, 1.1)]


def great_tree():
    """The burning great tree: a bole of twisted strands on spread roots, split open, fire in the heartwood and the shard inside."""
    rng = random.Random(146); bm = bmesh.new(); tr = bmesh.new()
    def tube(pts, radii):
        t = mp.skin_tree(([Vector(p) for p in pts], [(i, i + 1) for i in range(len(pts) - 1)]), radii, subsurf=2); put(tr, t)
    limbs = [(-3.0, 6.7, 0.3), (-1.5, 7.9, -0.5), (0.2, 8.4, 0.2), (1.8, 7.8, -0.4), (3.1, 6.6, 0.2), (-2.0, 7.0, 1.3), (2.1, 7.1, 1.4), (0.2, 7.2, -1.3), (-0.9, 8.2, 0.9)]
    for k, tip in enumerate(limbs):  # strands: a root, a twist up the bole, a limb
        a = -math.pi / 2 + 0.42 + k / (len(limbs) - 1) * (math.tau - 0.84); tw = 0.0 if k in (0, len(limbs) - 1) else 0.3
        P = []
        rr = rng.uniform(2.5, 3.3); P.append((math.cos(a) * rr, -0.35, math.sin(a) * rr * 0.85)); P.append((math.cos(a) * 1.75, 0.28, math.sin(a) * 1.55))
        for t, r in ((1.1, 1.0), (2.6, 0.74), (4.1, 0.62), (5.1, 0.62)):
            b = a + tw * t / 3; P.append((math.cos(b) * r, t, math.sin(b) * r * 0.9))
        mid = Vector(P[-1]).lerp(Vector(tip), 0.5) + Vector((0, -0.2, 0)); P += [tuple(mid), tip]
        tube(P, [0.13, 0.3, 0.42, 0.36, 0.32, 0.29, 0.2, 0.07])
        q = mid + Vector((rng.uniform(-.9, .9), rng.uniform(0.9, 1.3), rng.uniform(-.6, .6))); tube([tuple(mid), tuple(mid.lerp(q, .5) + Vector((.1, 0, 0))), tuple(q)], [0.14, 0.1, 0.05])
    core = bmesh.new(); lathe(core, [(1.0, -0.3), (0.72, 1.2), (0.55, 3.0), (0.5, 5.2)], 12, BARK, cap_top=True, cap_bottom=True); put(tr, core)
    cut = bmesh.new()  # the split, on the camera's side
    prof = [(0.0, 0.12), (0.5, 0.35), (0.66, 1.3), (0.5, 2.5), (0.24, 3.5), (0.0, 4.3)]
    loop = [(x, y) for x, y in prof] + [(-x * 0.85, y) for x, y in prof[-2:0:-1]]
    f0 = [cut.verts.new((x * 1.35, y, -2.4)) for x, y in loop]; f1 = [cut.verts.new((x * 0.95 + 0.03, y, 0.42)) for x, y in loop]
    for i in range(len(loop)): j = (i + 1) % len(loop); cut.faces.new((f0[i], f0[j], f1[j], f1[i]))
    cut.faces.new(f0[::-1]); cut.faces.new(f1); bmesh.ops.recalc_face_normals(cut, faces=list(cut.faces))
    t = merge_rock(tr, 0.085, 2950, BARK, cut=cut); drop_crumbs(t); hl = heat_layer(t)
    for v in t.verts:  # ember light: strongest round the split, dying up the bole and out along the roots
        d = math.hypot(v.co.x * 1.1, (v.co.y - 1.6) * 0.42); r = math.hypot(v.co.x, v.co.z)
        inside = abs(v.co.x) < 0.8 * (1 - max(0, v.co.y - 1.3) / 3.4) + 0.06 and 0.05 < v.co.y < 4.3 and -0.62 < v.co.z < 0.6
        v[hl] = 0.96 + max(0, 0.5 + v.co.z) * 0.1 if inside else max(0.0, 0.9 - d * 0.33) * (1.0 if v.co.z < 0.5 else 0.3)
    add(bm, t)
    c = crystal(1.7, 0.27, rng, row=FIRE); l = heat_layer(c)
    for v in c.verts: v[l] = 0.75 + 0.25 * v[l]
    add(bm, c, T(0.02, 1.0, -0.3) @ Rz(3))
    for x, z, h in ((-0.32, -0.42, 1.0), (0.3, -0.46, 1.2), (0.02, -0.62, 0.7)): add(bm, flame(h, 0.2, rng, 5, 4), T(x, 0.25, z))
    return bm


def great_tree_crown():
    """The great tree's leaves, a kit mesh (story_act2.bytes) so they become the surface shader's leaf cards and move in the wind."""
    bm = bmesh.new()
    for k, (x, y, z, r) in enumerate(CROWN): put(bm, canopy_clump(r, 1, 140 + k, LEAVES[k % 3]), T(x, y, z))
    return bm


BUILD = {"glass_wastes": glass_wastes, "hollow_deep": hollow_deep, "last_pyre": last_pyre, "drowned_shrine": drowned_shrine, "great_tree": great_tree}
CROWNS = {"great_tree_crown": great_tree_crown}


# ------------------------------------------------------------------ the bake
class Nodes:
    """Shader maths without the noise of wiring: every call returns an output socket."""
    def __init__(self, nt): self.nt = nt
    def n(self, kind, **kw):
        x = self.nt.nodes.new(kind)
        for k, v in kw.items(): setattr(x, k, v)
        return x
    def link(self, a, sock):
        if isinstance(a, (int, float)): sock.default_value = a
        else: self.nt.links.new(a, sock)
    def m(self, op, a, b=0.0, c=0.0, clamp=False):
        x = self.n("ShaderNodeMath", operation=op, use_clamp=clamp)
        self.link(a, x.inputs[0]); self.link(b, x.inputs[1]); self.link(c, x.inputs[2]); return x.outputs[0]
    def mul(self, *a):
        r = a[0]
        for b in a[1:]: r = self.m('MULTIPLY', r, b)
        return r
    def add(self, *a):
        r = a[0]
        for b in a[1:]: r = self.m('ADD', r, b)
        return r
    def ramp(self, x, a, b, lo=0.0, hi=1.0):
        r = self.n("ShaderNodeMapRange", interpolation_type='SMOOTHSTEP'); self.link(x, r.inputs[0])
        for i, v in enumerate((a, b, lo, hi)): self.link(v, r.inputs[i + 1])
        return r.outputs[0]
    def mix(self, t, a, b): return self.add(self.mul(a, self.m('SUBTRACT', 1.0, t)), self.mul(b, t))
    def noise(self, p, scale, detail=4.0, rough=0.55):
        x = self.n("ShaderNodeTexNoise"); self.nt.links.new(p, x.inputs["Vector"]); x.inputs["Scale"].default_value = scale
        x.inputs["Detail"].default_value = detail; x.inputs["Roughness"].default_value = rough; return x.outputs["Fac"]
    def cracks(self, p, scale):
        x = self.n("ShaderNodeTexVoronoi", feature='DISTANCE_TO_EDGE'); self.nt.links.new(p, x.inputs["Vector"]); x.inputs["Scale"].default_value = scale; return x.outputs[0]
    def y(self, v): s = self.n("ShaderNodeSeparateXYZ"); self.nt.links.new(v, s.inputs[0]); return s.outputs[1]
    def scaled(self, p, s): x = self.n("ShaderNodeVectorMath", operation='MULTIPLY'); self.nt.links.new(p, x.inputs[0]); x.inputs[1].default_value = s; return x.outputs[0]
    def dot(self, a, d): x = self.n("ShaderNodeVectorMath", operation='DOT_PRODUCT'); self.nt.links.new(a, x.inputs[0]); x.inputs[1].default_value = d; return x.outputs["Value"]
    def warp(self, p, scale, k):
        x = self.n("ShaderNodeTexNoise"); self.nt.links.new(p, x.inputs["Vector"]); x.inputs["Scale"].default_value = scale
        s = self.n("ShaderNodeVectorMath", operation='MULTIPLY_ADD'); self.nt.links.new(x.outputs["Color"], s.inputs[0]); s.inputs[1].default_value = (k, k, k); self.nt.links.new(p, s.inputs[2]); return s.outputs[0]


MOSSY = {"drowned_shrine": 0.62, "hollow_deep": 0.0, "last_pyre": 0.0, "glass_wastes": 0.0, "great_tree": 0.0}
EMBERS = {"last_pyre", "great_tree"}          # the wood burns from inside: glowing cracks where the heat attribute says so


def bake_material(name, row, want):
    """The material of one row; `want` = 'shade' or 'row' (row / 32) goes out as emission."""
    mt = bpy.data.materials.new(f"{name}_{row}_{want}"); mt.use_nodes = True; nt = mt.node_tree; nt.nodes.clear(); N = Nodes(nt)
    geo = N.n("ShaderNodeNewGeometry"); pos = N.n("ShaderNodeTexCoord").outputs["Object"]; at = N.n("ShaderNodeAttribute", attribute_name=HEAT); heat = at.outputs["Fac"]
    nrm = geo.outputs["Normal"]; up = N.y(nrm); py = N.y(pos)
    ao = N.n("ShaderNodeAmbientOcclusion", samples=16); ao.inputs["Distance"].default_value = 1.1; aof = ao.outputs["AO"]
    bev = N.n("ShaderNodeBevel", samples=8); bev.inputs["Radius"].default_value = 0.05
    d = N.n("ShaderNodeVectorMath", operation='DOT_PRODUCT'); nt.links.new(bev.outputs[0], d.inputs[0]); nt.links.new(nrm, d.inputs[1])
    edge = N.ramp(d.outputs["Value"], 0.995, 0.86)                                                   # 1 on an edge, worn or not
    wp = N.warp(pos, 2.0, 0.35)
    big = N.noise(pos, 0.9, 3); fine = N.noise(wp, 7.0, 5, 0.6)
    if row in (BARK, WOOD):
        grain = N.noise(N.scaled(wp, (7.0, 0.9, 7.0)), 1.6, 4); height = N.add(N.mul(grain, 0.8), N.mul(fine, 0.3)); ck = N.cracks(N.scaled(wp, (3.2, 0.8, 3.2)), 1.0)
    else:
        ck = N.cracks(wp, 1.25 if row == ROCK else 1.7); height = N.add(N.mul(fine, 0.7), N.mul(N.noise(pos, 2.4, 3), 0.5))
    crack = N.ramp(ck, 0.05, 0.0)                                                                    # 1 in a crack
    if row in (METAL, COAL, FIRE, GLASS): crack = N.mul(crack, 0.0)
    elif row in (STONE, EARTH): crack = N.mul(crack, N.ramp(big, 0.48, 0.6))                         # cut stone cracks here and there
    bump = N.n("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.75; bump.inputs["Distance"].default_value = 0.07
    nt.links.new(N.add(height, N.mul(crack, -0.8)), bump.inputs["Height"])
    L = Vector((-0.45, 0.72, -0.53)).normalized()                                                    # a soft light over the camera's left shoulder
    relief = N.m('SUBTRACT', N.dot(bump.outputs[0], L), N.dot(nrm, L))
    upf = N.add(N.mul(up, 0.5), 0.5)
    shade = N.mul(N.add(0.2, N.mul(N.m('POWER', aof, 1.15), 0.8)), N.add(0.56, N.mul(upf, 0.4)))
    shade = N.mul(shade, N.add(0.82, N.mul(big, 0.22), N.mul(fine, 0.16)))
    shade = N.add(shade, N.mul(relief, 0.42), N.mul(edge, aof, 0.2 if row not in (BARK,) else 0.1), N.mul(crack, -0.3))
    shade = N.mul(shade, N.ramp(py, -0.2, 0.9, 0.72, 1.0))                                           # damp and dust at the foot
    out_row = float(row)
    if row == FIRE:
        shade = N.add(heat, N.mul(N.add(fine, -0.5), 0.35), N.mul(edge, 0.08))
    elif row == GLASS:
        streak = N.noise(N.scaled(wp, (4.5, 0.5, 4.5)), 1.8, 3); face = N.dot(nrm, Vector((-0.62, 0.38, -0.68)).normalized())
        veil = N.ramp(N.noise(wp, 1.7, 4), 0.56, 0.68)
        shade = N.add(0.07, N.mul(heat, 0.27), N.mul(N.add(face, 0.45), 0.27), N.mul(N.add(streak, -0.5), 0.5), N.mul(veil, 0.12))
        shade = N.add(N.mul(shade, N.add(0.35, N.mul(aof, 0.65))), N.mul(edge, 0.5))
    if MOSSY[name] and row in (STONE, EARTH):
        ms = N.mul(N.ramp(up, 0.35, 0.75), N.ramp(N.noise(wp, 2.2, 5, 0.65), MOSSY[name] - 0.12, MOSSY[name] - 0.08))
        ms = N.m('MAXIMUM', ms, N.mul(N.ramp(py, 0.75, 0.25), N.ramp(N.noise(wp, 3.5, 5), 0.5, 0.54)))    # and a tide line of it
        ms = N.m('GREATER_THAN', ms, 0.5); out_row = N.mix(ms, row, MOSS); shade = N.add(shade, N.mul(ms, N.mul(N.add(fine, -0.45), 0.5)))
    if name in EMBERS and row in (BARK, WOOD, COAL):
        hot = N.add(heat, N.mul(N.add(big, -0.5), 0.9))
        em = N.mul(N.ramp(ck, 0.10, 0.02), N.ramp(hot, 0.28, 0.75)) if row != COAL else N.mul(N.ramp(N.cracks(wp, 5.0), 0.12, 0.03), 0.9)
        if name == "great_tree": em = N.m('MAXIMUM', em, N.mul(N.ramp(heat, 0.90, 0.95), N.add(0.34, N.mul(fine, 0.5), N.mul(grain, -0.25))))   # the hollow itself
        em = N.mul(em, N.ramp(N.add(aof, fine), 0.35, 0.5) if row != COAL else 1.0)
        lit = N.m('GREATER_THAN', em, 0.32); out_row = N.mix(lit, row, FIRE)
        shade = N.mix(lit, N.mul(shade, N.add(1.0, N.mul(N.ramp(hot, 0.4, 1.0), -0.35))), N.add(0.22, N.mul(em, 0.6)))   # charred round the cracks
    if name == "hollow_deep" and row == ROCK:                                                         # crystal light on the throat's walls
        lit = N.m('GREATER_THAN', N.add(heat, N.mul(N.add(fine, -0.5), 0.25)), 0.16); out_row = N.mix(lit, row, FIRE)
        shade = N.mix(lit, shade, N.mul(N.add(0.05, N.mul(heat, 0.55)), N.add(0.55, N.mul(relief, 1.2), N.mul(fine, 0.7))))
    if name == "drowned_shrine" and row == COAL:                                                      # the niche behind the shard glows faintly
        r = N.n("ShaderNodeVectorMath", operation='DISTANCE'); nt.links.new(pos, r.inputs[0]); r.inputs[1].default_value = (0.12, 1.35, 1.0)
        shade = N.mul(N.ramp(r.outputs["Value"], 1.15, 0.1, 0.05, 0.5), N.add(0.6, N.mul(fine, 0.7))); out_row = float(FIRE)
    em = N.n("ShaderNodeEmission"); o = N.n("ShaderNodeOutputMaterial")
    v = N.m('ADD', shade, 0.0, clamp=True) if want == "shade" else N.mul(out_row, 1 / 32)
    nt.links.new(v, em.inputs["Color"])
    nt.links.new(em.outputs[0], o.inputs[0]); return mt


def bake_one(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.use_denoising = False
    bm = BUILD[name](); bmesh.ops.triangulate(bm, faces=list(bm.faces)); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_area() < 1e-7], context='FACES')
    # smooth where a surface runs on, hard where it turns: split at angles over the row's limit
    bm.normal_update(); soft = {BARK: 60, ROCK: 32, FIRE: 70, GLASS: 12}
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(soft.get(e.link_faces[0].material_index, 34)) and e.link_faces[0].material_index == e.link_faces[1].material_index
    for f in bm.faces: f.smooth = True
    ob = to_object(bm, name); me = ob.data; rows = [p.material_index for p in me.polygons]   # before the slots are cleared: that zeroes them
    used = sorted(set(rows)); remap = {r: i for i, r in enumerate(used)}; me.materials.clear()
    for p, r in zip(me.polygons, rows): p.material_index = remap[r]
    tris = len(me.polygons); assert tris <= MAX_TRIS, f"{name}: {tris} triangles"
    # ---- unwrap: the camera's side large, what only the sky or the far side sees small
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=0.0)
    b = bmesh.from_edit_mesh(me); uv = b.loops.layers.uv.active; b.faces.ensure_lookup_table(); seen = set()
    for f in b.faces:
        if f.index in seen: continue
        isl, st = [], [f]; seen.add(f.index)
        while st:
            g = st.pop(); isl.append(g)
            for l in g.loops:
                for l2 in l.edge.link_loops:
                    h = l2.face
                    if h.index not in seen and {tuple(l[uv].uv), tuple(l.link_loop_next[uv].uv)} == {tuple(l2[uv].uv), tuple(l2.link_loop_next[uv].uv)}: seen.add(h.index); st.append(h)
        ar = sum(g.calc_area() for g in isl); front = sum(-g.normal.z * g.calc_area() for g in isl) / max(ar, 1e-9)
        k = 0.3 if front < -0.35 else 0.62 if front < 0.12 else 1.0
        c = sum((l[uv].uv for g in isl for l in g.loops), Vector((0, 0))) / sum(3 for _ in isl)
        for g in isl:
            for l in g.loops: l[uv].uv = c + (l[uv].uv - c) * k
    bmesh.update_edit_mesh(me); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='FRACTION', margin=0.0022, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    # ---- the ground, for occlusion only
    bpy.ops.mesh.primitive_plane_add(size=60, rotation=(math.radians(-90), 0, 0), location=(0, -0.02, 0)); bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    maps = {}
    for want, samples in (("shade", 24), ("row", 1)):
        img = bpy.data.images.new(want, TEX, TEX, float_buffer=True, is_data=True); me.materials.clear()
        for r in used:
            mt = bake_material(name, r, want); t = mt.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img; mt.node_tree.nodes.active = t; me.materials.append(mt)
        for p, r in zip(me.polygons, rows): p.material_index = remap[r]
        sc.cycles.samples = samples; bpy.ops.object.bake(type='EMIT', margin=6, margin_type='EXTEND')
        maps[want] = np.array(img.pixels[:], dtype=np.float32).reshape(TEX, TEX, 4)[..., 0]
    shade = np.clip(maps["shade"], 0.03, 1); row = np.clip(np.round(maps["row"] * 32), 0, 18).astype(np.uint8)
    ok = np.isin(row, used + ([MOSS] if MOSSY[name] else []) + ([FIRE] if name != "glass_wastes" else []))   # a texel on a border averages two rows: take a neighbour's
    for _ in range(12):
        if ok.all(): break
        for ax, d in ((0, 1), (0, -1), (1, 1), (1, -1)):
            src, sk = np.roll(row, d, ax), np.roll(ok, d, ax); take = ~ok & sk; row[take] = src[take]; ok |= take
    # ---- one vertex per (vertex, normal, uv)
    me.calc_loop_triangles(); uvl = me.uv_layers.active.data; cn = me.corner_normals; verts, index, idx = [], {}, []
    for lt in me.loop_triangles:
        for li in lt.loops:
            vi = me.loops[li].vertex_index; n = cn[li].vector; key = (vi, round(n.x, 2), round(n.y, 2), round(n.z, 2), round(uvl[li].uv.x, 5), round(uvl[li].uv.y, 5))
            if key not in index: index[key] = len(verts); verts.append((me.vertices[vi].co[:], tuple(n), tuple(uvl[li].uv)))
            idx.append(index[key])
    write_sbl(name, verts, idx, shade, row); print(f"{name}: {tris} tris, {len(verts)} verts, rows {dict(zip(*[x.tolist() for x in np.unique(row, return_counts=True)]))}")


def write_sbl(name, verts, idx, shade, row):
    pos = np.array([v[0] for v in verts]); nrm = np.array([v[1] for v in verts]); uvs = np.array([v[2] for v in verts])
    lo, sz = pos.min(0), np.maximum(pos.max(0) - pos.min(0), 1e-4); assert len(verts) < 65536
    rec = np.zeros(len(verts), dtype=[("p", "<i2", 3), ("n", "i1", 3), ("u", "<u2", 2)])
    rec["p"] = np.round((pos - lo) / sz * 65535 - 32768); rec["n"] = np.clip(np.round(nrm * 127), -127, 127); rec["u"] = np.clip(np.round(uvs * 65535), 0, 65535)
    out = os.environ.get("OUT") or os.path.join(SCENERY, "Landmarks"); os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, name + ".bytes"), "wb") as f:
        f.write(b"SBL1" + bytes([len(name)]) + name.encode() + struct.pack("<ii", len(verts), len(idx)) + struct.pack("<6f", *lo, *sz) + rec.tobytes())
        f.write(np.array(idx, dtype="<u2").tobytes() + struct.pack("<hh", TEX, TEX) + np.round(shade * 255).astype(np.uint8).tobytes() + row.tobytes())


def add_to_pack(pack, name, bm):
    """Adds or replaces one mesh in a story pack and leaves every other mesh's bytes as they are."""
    import make_landmarks as ml
    path = os.path.join(SCENERY, pack); b = open(path, "rb").read(); count, = struct.unpack_from("<i", b, 4); o = 8; keep = []
    for _ in range(count):
        s = o; ln = b[o]; nm = b[o + 1:o + 1 + ln].decode(); o += 1 + ln; vc, = struct.unpack_from("<i", b, o); o += 4; subs = b[o]; o += 1
        ic = struct.unpack_from("<%di" % subs, b, o); o += 4 * subs + 24 + vc * 11 + 2 * sum(ic)
        if nm != name: keep.append(b[s:o])
    verts, subs = mp.bake(bm, sum(map(ord, name)) % 997); tmp = path + ".one"; ml.write_pack(tmp, {name: (verts, [s for s in subs if s])}); one = open(tmp, "rb").read()[8:]; os.remove(tmp)
    dst = os.path.join(os.environ.get("OUT") or SCENERY, pack)
    open(dst, "wb").write(b"SBP1" + struct.pack("<i", len(keep) + 1) + b"".join(keep) + one); print(f"{pack}: {name} {sum(map(len, subs)) // 3} tris")


if __name__ == "__main__":
    names = sys.argv[1:] or list(BUILD) + list(CROWNS)
    for n in names:
        if n in CROWNS: bpy.ops.wm.read_factory_settings(use_empty=True); add_to_pack("story_act2.bytes", n, CROWNS[n]())
        else: bake_one(n)
