# Renders the home town's picture: python town_render.py OUT.exr WIDTH HEIGHT SAMPLES [krampus]   (pip: bpy numpy scipy)
# Then: python town_grade.py OUT.exr town.jpg. See docs/sigilbound/art/TOWN.md for the whole recipe.
# Writes OUT.exr, OUT_pos.exr (where every pixel stands, for the mist) and OUT_fx.txt (the fires, lamps, portal and lava the
# camera sees, which the game draws live). The camera is the one in Core/Town.cs. Blender Cycles on the processor, no cost.
import sys, math, random, time, os

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
OUTP, W, H, SPP = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4])
SEA = sys.argv[5] if len(sys.argv) > 5 else ""
sys.argv = [sys.argv[0]]
import numpy as np, bpy, bmesh
from mathutils import Vector, Matrix, noise
import town_pieces as tp, town_layout as mt, town_dress as dress, town_areas as areas
from town_layout import *

t0 = time.time()


def log(*a):
    print(f"{time.time()-t0:.1f}s", *a, flush=True)


def paved(x, z):  # streets, and most yards between them: worn paving that breaks up toward the houses
    r = road_mask(x, z)
    n = 0.5 * np.sin(x * 0.62 + 1.3 * np.sin(z * 0.41)) * np.cos(z * 0.55 + 0.8 * np.sin(x * 0.37)) + 0.28 * np.sin(x * 1.7 + z * 1.1) * np.sin(z * 1.9 - x * 0.6)
    e = np.maximum(abs(x) / 21, np.where(z > 0, z / 12.5, -z / 12))
    return np.maximum(r, np.clip((0.62 - e * 0.75 + n) * 4, 0, 1) * 0.97)


mt.SEASON = SEA
tp.WINTER = SEA == "krampus"
PIT = [q for q in places() if q[0] == "titan"][0]
FL = []
items = mt.layout()
log("pieces", len(items))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def lin(h):
    return tuple(((int(h[i : i + 2], 16) / 255) ** 2.2) for i in (1, 3, 5))


class N:
    def __init__(s, mat):
        s.t = mat.node_tree
        s.n = s.t.nodes
        s.l = s.t.links

    def new(s, k, **kw):
        x = s.n.new(k)
        ins = kw.pop("i", {})
        for a, b in kw.items():
            setattr(x, a, b)
        for a, b in ins.items():
            s.set(x.inputs[a], b)
        return x

    def set(s, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            s.l.new(v, sock)
        else:
            sock.default_value = v

    def math(s, op, a, b=0.0, c=0.0, clamp=False):
        x = s.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        s.set(x.inputs[0], a)
        s.set(x.inputs[1], b)
        s.set(x.inputs[2], c)
        return x.outputs[0]

    def mix(s, f, a, b, mode="MIX"):
        x = s.new("ShaderNodeMix", data_type="RGBA", blend_type=mode)
        s.set(x.inputs[0], f)
        for k, v in ((6, a), (7, b)):
            s.set(x.inputs[k], (*v, 1) if isinstance(v, tuple) and len(v) == 3 else v)
        return x.outputs[2]

    def ramp(s, f, a, b):
        return s.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", i={0: f, 1: a, 2: b, 3: 0.0, 4: 1.0}).outputs[0]

    def noise(s, v, scale, detail=5, rough=0.6):
        return s.new("ShaderNodeTexNoise", i={"Vector": v, "Scale": scale, "Detail": detail, "Roughness": rough}).outputs[0]


WOODY = (BARK, WOOD, PLANK)
STONY = (STONE, DARKSTONE, PALESTONE)
ROOF = (SLATE, PLUM, RUST)
CLOTH = (CRIMSON, BLUE, VIOLET, TEAL, PARCHMENT, SACK)


def material(row, ground=False):
    m = bpy.data.materials.new(f"r{row}")
    m.use_nodes = True
    g = N(m)
    b = g.n["Principled BSDF"]
    geo = g.new("ShaderNodeNewGeometry")
    P = geo.outputs["Position"]
    isl = geo.outputs["Random Per Island"]
    if row in GLOWS:
        a, z = [lin(c) for c in (KRAMPUS_GLOWS if SEA and row in KRAMPUS_GLOWS else GLOWS)[row]]
        n = g.ramp(g.noise(P, 2.2 if row in (G_PORTAL, G_POOL, G_LAVA) else 0.7, 3), 0.3, 0.72)
        st = {G_WINDOW: 3.4, G_LAMP: 9, G_PORTAL: 3.2, G_CORE: 3, G_BLUE: 7, G_EMBER: 7, G_FLAME: 11, G_HEART: 9, G_POOL: 1.2, G_LAVA: 5.5}[row]
        g.set(b.inputs["Base Color"], (0.01, 0.01, 0.015, 1))
        g.set(b.inputs["Roughness"], 0.12)
        g.set(b.inputs["Emission Color"], g.mix(n, a, z))
        g.set(b.inputs["Emission Strength"], g.math("MULTIPLY", st, g.math("ADD", 0.35, n)))
        return m
    col = lin(PALETTE[row][0])
    uv = g.new("ShaderNodeUVMap").outputs[0]
    big = g.noise(P, 0.55, 4)
    mid = g.noise(P, 3.2, 6)
    fine = g.noise(P, 16, 5, 0.65)
    c = g.mix(g.ramp(big, 0.35, 0.65), tuple(x * 0.62 for x in col), tuple(min(1, x * 1.25) for x in col))
    h = g.math("ADD", g.math("MULTIPLY", mid, 0.5), g.math("MULTIPLY", fine, 0.5))
    rough = 0.75
    dist = 0.03
    hsv = lambda c, v, hue=0.5, sat=1.0: g.new("ShaderNodeHueSaturation", i={"Color": c, "Value": v, "Hue": hue, "Saturation": sat}).outputs[0]
    if row in ROOF:
        c = hsv(c, g.math("ADD", 0.5, g.math("MULTIPLY", isl, 0.9)), g.math("ADD", 0.48, g.math("MULTIPLY", g.math("FRACT", g.math("MULTIPLY", isl, 17.3)), 0.04)), 0.85)
        rough = g.math("ADD", 0.32, g.math("MULTIPLY", mid, 0.35))
        ms = g.math("MULTIPLY", g.ramp(g.noise(P, 1.1, 6), 0.52, 0.66), g.ramp(fine, 0.35, 0.6))
        c = g.mix(g.math("MULTIPLY", ms, 0.75), c, (0.035, 0.05, 0.018))
        dist = 0.02
    elif row in STONY:
        br = g.new(
            "ShaderNodeTexBrick",
            offset=0.5,
            squash=0.8,
            squash_frequency=3,
            i={
                "Vector": uv,
                "Color1": (0.45, 0.45, 0.45, 1),
                "Color2": (1.0, 1.0, 1.0, 1),
                "Mortar": (0.16, 0.15, 0.15, 1),
                "Scale": 1.0,
                "Mortar Size": 0.018,
                "Mortar Smooth": 0.45,
                "Brick Width": 0.62,
                "Row Height": 0.3,
            },
        )
        c = g.mix(0.85, c, br.outputs[0], "MULTIPLY")
        h = g.math("ADD", g.math("MULTIPLY", h, 0.55), g.math("MULTIPLY", g.math("SUBTRACT", 1.0, br.outputs[1]), 0.8))
        dist = 0.055
        rough = g.math("ADD", 0.45, g.math("MULTIPLY", mid, 0.4))
        up = g.new("ShaderNodeSeparateXYZ", i={0: geo.outputs["Normal"]}).outputs[2]
        ms = g.math("MULTIPLY", g.ramp(g.noise(P, 1.6, 6), 0.5, 0.62), g.math("ADD", 0.25, g.ramp(up, 0.2, 0.9)), clamp=True)
        c = g.mix(g.math("MULTIPLY", ms, 0.7), c, (0.03, 0.045, 0.016))
    elif row in WOODY:
        sx = g.new("ShaderNodeMapping", i={"Vector": uv, "Scale": (1.2, 18.0, 1.0)}).outputs[0]
        gr = g.noise(sx, 1.6, 7, 0.7)
        c = g.mix(g.ramp(gr, 0.3, 0.68), tuple(x * 0.35 for x in col), tuple(min(1, x * 1.5) for x in col))
        c = hsv(c, g.math("ADD", 0.7, g.math("MULTIPLY", isl, 0.6)))
        h = gr
        dist = 0.03
        rough = 0.62
    elif row == PLASTER:
        st = g.ramp(g.noise(P, 1.3, 7, 0.7), 0.42, 0.7)
        c = g.mix(g.math("MULTIPLY", st, 0.7), c, (0.16, 0.11, 0.07))
        cr = g.new("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", i={"Vector": P, "Scale": 2.1}).outputs[0]
        k = g.math("SUBTRACT", 1.0, g.ramp(cr, 0, 0.02))
        c = g.mix(g.math("MULTIPLY", k, 0.5), c, (0.05, 0.035, 0.025))
        dist = 0.025
    elif row == GOLD:
        g.set(b.inputs["Metallic"], 1.0)
        rough = g.math("ADD", 0.18, g.math("MULTIPLY", mid, 0.4))
        c = g.mix(g.ramp(mid, 0.45, 0.7), (0.95, 0.6, 0.2), (0.38, 0.2, 0.06))
        dist = 0.008
    elif row == IRON:
        g.set(b.inputs["Metallic"], 0.85)
        rough = g.math("ADD", 0.3, g.math("MULTIPLY", mid, 0.4))
        c = g.mix(g.ramp(mid, 0.5, 0.72), (0.09, 0.09, 0.105), (0.12, 0.05, 0.025))
        dist = 0.008
    elif row == OBSIDIAN:
        rough = 0.1
        dist = 0.04
        g.set(b.inputs["Coat Weight"], 1.0)
        c = g.mix(g.ramp(mid, 0.4, 0.7), (0.02, 0.014, 0.045), (0.09, 0.045, 0.2))
    elif row in CLOTH:
        dist = 0.03
        h = g.noise(P, 2.6, 3)
        g.set(b.inputs["Sheen Weight"], 0.4)
        rough = 0.85
        c = g.mix(g.math("MULTIPLY", g.ramp(mid, 0.5, 0.75), 0.35), c, (0.02, 0.012, 0.01))
    elif row in (EVERGREEN, LEAF_A, LEAF_B):
        c = hsv(c, g.math("ADD", 0.4, g.math("MULTIPLY", fine, 0.9)))
        dist = 0.12
        h = fine
    elif row in (SNOW, ICE):
        rough = 0.4 if row == SNOW else 0.08
        c = (0.62, 0.69, 0.84) if row == SNOW else (0.45, 0.65, 0.85)
        g.set(b.inputs["Subsurface Weight"], 0.3)
        dist = 0.05
    elif row == ROCK or row == MOSS:
        dist = 0.09
    if row not in ROOF and row not in (SNOW,):
        bev = g.new("ShaderNodeBevel", samples=4, i={"Radius": 0.035})
        d = g.new("ShaderNodeVectorMath", operation="DOT_PRODUCT", i={0: bev.outputs[0], 1: geo.outputs["Normal"]}).outputs[1]
        ed = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, g.ramp(d, 0.8, 0.985)), g.ramp(mid, 0.35, 0.6))
        c = g.mix(g.math("MULTIPLY", ed, 0.45), c, tuple(min(1, x * 1.9 + 0.05) for x in col))
        nrm = bev.outputs[0]
    else:
        nrm = None
    ao = g.new("ShaderNodeAmbientOcclusion", samples=4, i={"Distance": 0.5}).outputs[1]
    c = g.mix(g.math("MULTIPLY", g.math("SUBTRACT", 1.0, ao), 0.75), c, g.mix(1.0, c, (0.28, 0.24, 0.22), "MULTIPLY"))
    if SEA and row not in (SNOW, ICE, FUR, HORN, FLESH, COAL, OBSIDIAN, WATER, CRIMSON):  # settled snow: thick on roofs and ledges, thin where wind clears it
        nz = g.new("ShaderNodeSeparateXYZ", i={0: geo.outputs["Normal"]}).outputs[2]
        sn = g.math("ADD", g.math("MULTIPLY", nz, 1.0), g.math("ADD", g.math("MULTIPLY", g.math("SUBTRACT", g.noise(P, 0.42, 4), 0.5), 1.5), g.math("MULTIPLY", g.math("SUBTRACT", fine, 0.5), 0.55)))
        sk = g.math("MULTIPLY", g.ramp(sn, 0.60 if row in ROOF else 0.72, 0.80 if row in ROOF else 0.9), g.ramp(nz, 0.3, 0.5))
        c = g.mix(sk, c, (0.60, 0.68, 0.85))
        rough = g.new("ShaderNodeMix", i={0: sk, 2: rough, 3: 0.55}).outputs[0]
        h = g.math("ADD", h, g.math("MULTIPLY", sk, 1.4))
    bp = g.new("ShaderNodeBump", i={"Strength": 0.8, "Distance": dist, "Height": h})
    if nrm:
        g.set(bp.inputs["Normal"], nrm)
    g.set(b.inputs["Normal"], bp.outputs[0])
    g.set(b.inputs["Base Color"], c)
    g.set(b.inputs["Roughness"], rough)
    return m


mats = {r: material(r) for r in range(42)}
TOB = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # Unity metres to Blender (z up)
big = bmesh.new()
lights = []


def tomesh(bm, name):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    nl = len(me.loops)
    uv = np.zeros(nl * 2, np.float32)
    P = np.zeros(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    lv = np.zeros(nl, np.int32)
    me.loops.foreach_get("vertex_index", lv)
    nf = len(me.polygons)
    ls = np.zeros(nf, np.int32)
    lt = np.zeros(nf, np.int32)
    fn = np.zeros(nf * 3, np.float32)
    mi = np.zeros(nf, np.int32)
    me.polygons.foreach_get("loop_start", ls)
    me.polygons.foreach_get("loop_total", lt)
    me.polygons.foreach_get("normal", fn)
    fn = fn.reshape(-1, 3)
    me.polygons.foreach_get("material_index", mi)
    f = np.repeat(np.arange(nf), lt)
    n = fn[f]
    t = np.stack([-n[:, 1], n[:, 0], np.zeros(nl)], 1)
    L = np.linalg.norm(t, axis=1)
    flat = L < 0.3
    t[flat] = (1, 0, 0)
    t /= np.linalg.norm(t, axis=1)[:, None]
    bt = np.cross(n, t)
    w = np.isin(mi, WOODY)
    p0 = P[lv[ls]]
    p1 = P[lv[ls + 1]]
    p2 = P[lv[ls + 2]]
    e1, e2 = p1 - p0, p2 - p1
    e = np.where((np.linalg.norm(e1, axis=1) > np.linalg.norm(e2, axis=1))[:, None], e1, e2)
    e /= np.maximum(np.linalg.norm(e, axis=1), 1e-6)[:, None]
    wl = w[f]
    t[wl] = e[f][wl]
    bt[wl] = np.cross(n[wl], t[wl])
    q = P[lv]
    uv = np.stack([(q * t).sum(1), (q * bt).sum(1)], 1)
    uv[wl] += ((f[wl] * 7.13) % 31)[:, None]
    l = me.uv_layers.new(name="uv")
    l.data.foreach_set("uv", uv.astype(np.float32).ravel())
    for r in range(42):
        me.materials.append(mats[r])
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o


SMOOTH = set(CLOTH) | {GOLD, IRON, WATER, FUR}
for k, (piece, m, cl) in enumerate(items):
    bm = piece.bm
    bm.transform(m)
    kk = m.to_scale().x
    FL += [(m @ p, r * kk, h * kk, row) for (p, r, h, row) in piece.fires]
    lights += [(m @ p, w, r * kk) for (p, w, r) in piece.lights]
    bm.transform(TOB)
    bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    bm.normal_update()
    o = tomesh(bm, f"p{k}")
    bm.free()
log("meshes", sum(len(o.data.polygons) for o in sc.collection.objects))

# ---- the ground: real cobbles as a height field
from scipy.spatial import cKDTree

st = 0.036 if W > 1500 else 0.06
xs = np.arange(-36, 36, st)
zs = np.arange(-20, 30, st)
X, Z = np.meshgrid(xs, zs)
road = paved(X, Z)
rng = np.random.default_rng(3)


def cobble(size, jit, seed):
    r = np.random.default_rng(seed)
    gx, gz = np.meshgrid(np.arange(-37, 37, size), np.arange(-21, 31, size))
    gx = gx + (np.arange(gx.shape[0]) % 2)[:, None] * size / 2
    pts = np.stack([gx, gz], -1).reshape(-1, 2) + r.uniform(-jit, jit, (gx.size, 2)) * size
    d, i = cKDTree(pts).query(np.stack([X, Z], -1).reshape(-1, 2), k=2, workers=4)
    e = (d[:, 1] - d[:, 0]).reshape(X.shape) / size
    return e, (r.uniform(0, 1, len(pts))[i[:, 0]]).reshape(X.shape)


e1, i1 = cobble(0.46, 0.34, 1)
e2, i2 = cobble(1.15, 0.3, 2)
plaza = np.clip(1.5 - np.hypot(X - SQUARE[0], Z - SQUARE[1]) / 4.8 * 1.0, 0, 1) > 0.5


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def fbm(sc_, o=4, s=0):
    out = np.zeros(X.shape)
    a = 1
    from scipy.ndimage import zoom, gaussian_filter

    for k in range(o):
        n = max(4, int(X.shape[0] * st * sc_ * 2**k))
        m_ = max(4, int(X.shape[1] * st * sc_ * 2**k))
        q = np.random.default_rng(s + k).normal(size=(n, m_))
        z = zoom(q, (X.shape[0] / n, X.shape[1] / m_), order=3)[: X.shape[0], : X.shape[1]]
        out += a * z
        a *= 0.5
    return out


f1, f2 = fbm(0.25, 5, 1), fbm(1.6, 4, 9)
R = np.hypot(X - SQUARE[0], Z - SQUARE[1])
A = np.arctan2(Z - SQUARE[1], X - SQUARE[0])
stone = np.where(R < 4.75, 0, smooth(e1, 0.03, 0.3) * 0.075 + (i1 - 0.5) * 0.035)
# the sigil square: ringed slabs with a sunken gold star
ring = np.minimum.reduce([abs(R - r) for r in (1.35, 2.7, 3.6, 4.6)])
nseg = np.select([R < 1.35, R < 2.7, R < 3.6], [1, 8, 16], 24)
seg = abs(((A / math.tau * nseg) % 1) - 0.5)
rad = np.where(R < 1.35, 9, (0.5 - seg) / nseg * math.tau * R)
slab = smooth(np.minimum(ring, rad), 0.015, 0.07) * 0.06
star = np.abs(R - (1.25 + 1.35 * np.abs(((A / math.tau * 8) % 1) - 0.5) * 2))
inl = (star < 0.05) | (abs(R - 3.6) < 0.05) | (abs(R - 4.6) < 0.07) | (abs(R - 1.25) < 0.04)
stone = np.where(R < 4.75, np.where(inl, 0.012, slab), stone)
dirt = f1 * 0.05 + f2 * 0.018
hgt = np.where(R < 4.75, 1, road) * (stone + 0.02) + (1 - np.where(R < 4.75, 1, road)) * dirt
hgt += f1 * 0.012 - 0.05
# every place on paving of its own (town_areas.py), raised above darker streets
own = np.zeros(X.shape)
tint = np.zeros((*X.shape, 3))
gap = np.where(R < 4.75, smooth(np.minimum(ring, rad), 0.0, 0.05), smooth(e1, 0.02, 0.2))
ident = np.where(R < 4.75, 0.5 + 0.3 * np.sin(np.floor(A / math.tau * nseg) * 12.7 + nseg), i1)
gold = inl & (R < 4.75)
line = {k: np.zeros(X.shape) for k in ("violet", "blue", "lava")}
def laid(u, v, w, d, seed):  # rows of stones w long and d deep: distance to the joint, a number per stone
    row = np.floor(v / d)
    q = u / w + 0.5 * (row % 2) + 0.23 * np.sin(row * 7.3)
    j = np.minimum(np.minimum(q % 1, 1 - q % 1) * w, np.minimum(v / d % 1, 1 - v / d % 1) * d)
    return j, np.abs(np.sin(np.floor(q) * 12.99 + row * 78.23 + seed) * 43758.5) % 1
for k, ar in enumerate(areas.AREAS.values()):
    dep = areas.inside(ar, X, Z)
    on = dep > 0
    u, v = areas.local(ar, X, Z)
    kind = ar[7]
    if kind == "rings":
        q, t = np.hypot(u, v), np.arctan2(v, u) / math.tau
        band = np.floor(q / 0.72)
        ns = np.maximum(6, np.round(band * 3.4 + 3))
        sg = t * ns + 0.5 * (band % 2)
        j = np.minimum(np.minimum(q / 0.72 % 1, 1 - q / 0.72 % 1) * 0.72, np.minimum(sg % 1, 1 - sg % 1) / ns * math.tau * q)
        n_ = np.abs(np.sin(np.floor(sg) * 12.99 + band * 78.23) * 43758.5) % 1
    elif kind == "basalt":
        j, n_ = e2 * 0.5, i2
    else:
        j, n_ = laid(u, v, *{"flags": (1.25, 0.85), "bricks": (0.62, 0.34), "planks": (3.2, 0.36)}[kind], k)
    g_ = smooth(j, 0.012, 0.06)
    hgt = np.where(on, ar[6] + g_ * (0.05 if kind != "basalt" else 0.12) + (n_ - 0.5) * 0.02 - 0.05, hgt)
    gap, ident, own = np.where(on, g_, gap), np.where(on, n_, ident), np.where(on, 1, own)
    tint[on] = ar[8]
    if ar[9]:
        l_ = on & (abs(dep - 0.62) < 0.055)
        if ar[9] == "gold":
            gold = np.where(on, l_, gold)
        else:
            line[ar[9]] = np.maximum(line[ar[9]], l_)
        hgt = np.where(l_, ar[6] - 0.01, hgt)
    if kind == "basalt":
        line["lava"] = np.maximum(line["lava"], on * (1 - smooth(e2, 0.03, 0.09)) * smooth(dep, 0.1, 0.8) * (f2 > -0.2))
V = np.stack([X, Z, hgt], -1).reshape(-1, 3).astype(np.float32)
ny, nx = X.shape
idx = np.arange(ny * nx).reshape(ny, nx)
F = np.stack([idx[:-1, :-1], idx[:-1, 1:], idx[1:, 1:], idx[1:, :-1]], -1).reshape(-1, 4)
me = bpy.data.meshes.new("ground")
me.vertices.add(len(V))
me.vertices.foreach_set("co", V.ravel())
me.loops.add(F.size)
me.loops.foreach_set("vertex_index", F.ravel().astype(np.int32))
me.polygons.add(len(F))
me.polygons.foreach_set("loop_start", np.arange(0, F.size, 4, dtype=np.int32))
me.update()
me.shade_smooth()
snow = np.zeros(X.shape)
if SEA:
    snow = np.clip(smooth(f1 + f2 * 0.5, -0.7, 0.5) * (1 - 0.75 * road) - np.where(R < 4.75, 0.5, 0), 0, 1) * np.where(own > 0, 0.22, 0.2 + 0.8 * smooth(np.maximum(abs(X) / 19, abs(Z - 1) / 13), 0.6, 1.0))


def attr(n, a):
    x = me.attributes.new(n, "FLOAT", "POINT")
    x.data.foreach_set("value", a.astype(np.float32).ravel())


attr("road", np.where((R < 4.75) | (own > 0), 1, road))
attr("id", ident)
attr("gap", gap)
attr("gold", gold)
attr("own", own)
attr("street", (R > 4.75) & (own == 0))
for n_, l_ in line.items():
    attr(n_, l_)
for n_, c_ in zip("rgb", np.moveaxis(tint, -1, 0)):
    attr("tint_" + n_, c_)
attr("grass", np.clip(smooth(f2 + f1 * 0.6, -0.2, 0.8) * (1 - road) * (1 - own), 0, 1))
attr("snow", snow)
attr("wet", smooth(f1, -0.1, 0.9))
m = bpy.data.materials.new("ground")
m.use_nodes = True
g = N(m)
b = g.n["Principled BSDF"]
at = lambda n: g.new("ShaderNodeAttribute", attribute_name=n).outputs[2]
P = g.new("ShaderNodeNewGeometry").outputs["Position"]
mid = g.noise(P, 4, 6)
fine = g.noise(P, 22, 5)
sto = g.mix(at("id"), (0.05, 0.048, 0.055), (0.19, 0.17, 0.165))
sto = g.mix(g.ramp(mid, 0.4, 0.7), sto, (0.10, 0.085, 0.075))
mine = g.new("ShaderNodeCombineXYZ", i={0: at("tint_r"), 1: at("tint_g"), 2: at("tint_b")}).outputs[0]
mine = g.mix(1.0, mine, g.mix(at("id"), (0.62, 0.62, 0.62), (1.35, 1.35, 1.35)), "MULTIPLY")
mine = g.mix(g.math("MULTIPLY", g.ramp(mid, 0.45, 0.7), 0.35), mine, (0.05, 0.045, 0.045))
sto = g.mix(at("street"), sto, g.mix(1.0, sto, (0.42, 0.46, 0.56), "MULTIPLY"))  # the streets are the dark between the places
sto = g.mix(at("own"), sto, mine)
gap = at("gap")
sto = g.mix(gap, (0.018, 0.02, 0.012), sto)
di = g.mix(g.ramp(mid, 0.35, 0.65), (0.035, 0.024, 0.016), (0.085, 0.06, 0.04))
di = g.mix(g.math("MULTIPLY", at("grass"), g.ramp(fine, 0.3, 0.6)), di, (0.03, 0.048, 0.015))
c = g.mix(at("road"), di, sto)
c = g.mix(at("gold"), c, (0.8, 0.45, 0.13))
g.set(b.inputs["Metallic"], at("gold"))
glow = [((0.45, 0.16, 1.0), at("violet"), 2.2), ((0.14, 0.45, 1.0), at("blue"), 1.8), ((1.0, 0.16, 0.02), at("lava"), 5.0)]
em = (0.0, 0.0, 0.0)
for col, where, power in glow:
    em = g.mix(where, em, tuple(x * power for x in col))
g.set(b.inputs["Emission Color"], em)
g.set(b.inputs["Emission Strength"], 1.0)
c = g.mix(at("snow"), c, (0.62, 0.69, 0.84))
wet = g.math("MULTIPLY", at("wet"), g.math("SUBTRACT", 1.0, at("snow")))
r_ = g.math("SUBTRACT", g.math("ADD", 0.42, g.math("MULTIPLY", mid, 0.45)), g.math("MULTIPLY", wet, 0.42), clamp=True)
g.set(b.inputs["Base Color"], g.mix(g.math("MULTIPLY", wet, 0.35), c, (0.0, 0.0, 0.0)))
g.set(b.inputs["Roughness"], g.math("MAXIMUM", r_, 0.07))
g.set(b.inputs["Normal"], g.new("ShaderNodeBump", i={"Strength": 0.6, "Distance": 0.02, "Height": g.math("ADD", mid, fine)}).outputs[0])
me.materials.append(m)
sc.collection.objects.link(bpy.data.objects.new("ground", me))
log("ground", len(F))

free = (
    lambda x, z: np.clip((1 - paved(x, z)) * 1.1 - 0.1, 0, 1)
    * (np.hypot(x - SQUARE[0], z - SQUARE[1]) > 4.9)
    * np.prod([areas.inside(a, x, z) < -0.5 for a in areas.AREAS.values()], axis=0)
    * np.clip(0.35 + np.array([noise.noise(Vector((a * 0.4, b * 0.4, 1))) for a, b in zip(x, z)]) * 1.6, 0, 1)
)
pieces = [o for o in sc.collection.objects if o.name.startswith("p")]
dress.grass(N, free, SEA)
dress.leaves(N, SEA, areas.height)
log("ivy", dress.ivy(N, pieces, (PLASTER, STONE, DARKSTONE), SEA))
dress.titan(N, PIT[1], PIT[2] + 0.5, 1.36, -8)
pp = [q for q in places() if q[0] == "summon"][0]
yw = -math.radians(pp[3])
f = Vector((math.sin(yw), -math.cos(yw), 0))
UP = areas.height(pp[1], pp[2])
SW = (pp[1] + f.x * 0.25, UP + 2.95 * pp[4], pp[2] + f.y * 0.25, 1.74 * pp[4], math.degrees(yw))
dress.swirl(N, Vector((pp[1], pp[2], UP + 2.95 * pp[4])) + f * 0.12, 1.74 * pp[4], 0, yw)
# ---- light
FIREC = (1.0, 0.36, 0.10) if not SEA else (1.0, 0.30, 0.09)
for p, w, r in lights:
    l = bpy.data.lights.new("l", "POINT")
    l.energy = abs(w) * 120 * (r / 2.3) ** 1.3
    l.color = FIREC if w > 0 else (0.42, 0.22, 1.0)
    l.shadow_soft_size = 0.16
    o = bpy.data.objects.new("l", l)
    o.location = (p.x, p.z, p.y)
    sc.collection.objects.link(o)
l = bpy.data.lights.new("moon", "SUN")
l.energy = 3.5
l.color = (0.50, 0.64, 1.0)
l.angle = math.radians(2.2)
o = bpy.data.objects.new("moon", l)
d = Vector((-0.6, 0.35, 0.72))
o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
sc.collection.objects.link(o)  # from behind the left roofs: rim light and long shadows
w = bpy.data.worlds.new("w")
sc.world = w
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.15, 0.32, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.34
cam = bpy.data.cameras.new("c")
cam.sensor_fit = "VERTICAL"
PT = TOWN["Pitch"]
cam.angle = 2 * math.atan(TOWN["TanWide"] / (W / H))
co = bpy.data.objects.new("c", cam)
co.location = (TOWN["EyeX"], TOWN["EyeZ"], TOWN["EyeY"])
co.rotation_euler = (math.radians(90 - PT), 0, 0)
sc.collection.objects.link(co)
sc.camera = co
cam.clip_end = 200
sc.render.engine = "CYCLES"
cy = sc.cycles
cy.device = "CPU"
cy.samples = SPP
cy.use_adaptive_sampling = True
cy.adaptive_threshold = 0.03
cy.use_denoising = True
cy.denoiser = "OPENIMAGEDENOISE"
cy.max_bounces = 5
cy.diffuse_bounces = 3
cy.glossy_bounces = 3
cy.sample_clamp_indirect = 6
cy.caustics_reflective = False
cy.caustics_refractive = False
sc.render.resolution_x = W
sc.render.resolution_y = H
sc.render.resolution_percentage = 100
sc.view_layers[0].use_pass_z = True
sc.view_settings.view_transform = "Raw"
sc.render.image_settings.file_format = "OPEN_EXR"
sc.render.image_settings.color_depth = "16"
sc.render.filepath = OUTP
bpy.ops.render.render(write_still=True)
log("done")

# where every pixel stands, for mist, live effects and the game's own depth
m = bpy.data.materials.new("pos")
m.use_nodes = True
m.node_tree.nodes.clear()
e = m.node_tree.nodes.new("ShaderNodeEmission")
g = m.node_tree.nodes.new("ShaderNodeNewGeometry")
o = m.node_tree.nodes.new("ShaderNodeOutputMaterial")
a = m.node_tree.nodes.new("ShaderNodeVectorMath")
a.operation = "ADD"
a.inputs[1].default_value = (100, 100, 100)
m.node_tree.links.new(g.outputs["Position"], a.inputs[0])
m.node_tree.links.new(a.outputs[0], e.inputs[0])
m.node_tree.links.new(e.outputs[0], o.inputs[0])
sc.view_layers[0].material_override = m
cy.samples = 1
cy.use_adaptive_sampling = False
cy.use_denoising = False
cy.max_bounces = 0
cy.pixel_filter_type = "BOX"
cy.filter_width = 0.01
sc.world.node_tree.nodes["Background"].inputs[1].default_value = 0
sc.render.image_settings.color_depth = "32"
sc.render.filepath = OUTP.replace(".exr", "_pos.exr")
bpy.ops.render.render(write_still=True)
log("pos")

# what moves in the game, only where the camera sees it: id x y z size (Unity metres, y up)
i = bpy.data.images.load(OUTP.replace(".exr", "_pos.exr"))
a = np.zeros(W * H * 4, np.float32)
i.pixels.foreach_get(a)
a = a.reshape(H, W, 4)[::-1, :, :3] - 100
cp = np.array(co.location)
fw = np.array([0, math.cos(math.radians(PT)), -math.sin(math.radians(PT))])
uu = np.array([0, math.sin(math.radians(PT)), math.cos(math.radians(PT))])
fl = H / 2 / math.tan(cam.angle / 2)


def seen(p, slack):
    d = np.array([p.x, p.z, p.y]) - cp
    w = d @ fw
    x, y = W / 2 + d[0] * fl / w, H / 2 - (d @ uu) * fl / w
    if not (2 < x < W - 3 and 2 < y < H - 3):
        return False
    q = a[int(y) - 1 : int(y) + 2, int(x) - 1 : int(x) + 2].reshape(-1, 3) - cp
    return np.linalg.norm(q, axis=1).max() > np.linalg.norm(d) - slack


L = []
for p, r, h, row in FL:
    q = p + Vector((0, h * 0.45, 0))
    if seen(q, 0.6):
        L.append(f"{'coldflame' if row==G_BLUE else 'flame'} {p.x:.2f} {p.y:.2f} {p.z:.2f} {h:.2f}")
for p, w, r in lights:
    if w > 0 and r < 2.7 and not any((p - q).length < 1.3 for q, *_ in FL) and seen(p, 0.9):
        L.append(f"lamp {p.x:.2f} {p.y:.2f} {p.z:.2f} {w:.2f}")
L.append("swirl %.2f %.2f %.2f %.2f %.1f" % SW)
L.append(f"lava {PIT[1]:.2f} 0.20 {PIT[2]:.2f} 3.0")
open(OUTP.replace(".exr", "_fx.txt"), "w").write("\n".join(L) + "\n")
log("fx", len(L))
