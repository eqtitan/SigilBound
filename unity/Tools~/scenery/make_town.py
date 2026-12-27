# Builds the home town: python make_town.py [out folder] [base | krampus]   (needs: pip install bpy numpy pillow; a minute)
# Places come from Core/Town.cs, buildings from town_pieces.py; houses, walls, streets and clutter are laid out here.
# Everything is one mesh whose light is baked: moonlight with real shadows, ambient occlusion, and the glow of every
# lantern, brazier, window and portal, traced per vertex. The game draws it with two materials and no real lights, so it
# looks the same on Low and costs a handful of draw calls (docs/sigilbound/art/TOWN.md).
#   town.bytes   "SBT1", int32 vertices, int32 parts, int32 indices per part (0 town, 1 clutter Low leaves out, 2 glow),
#                float3 min, float3 size, vertices x (int16 x3 position, int8 x3 normal, byte shade, byte row, int8 light),
#                int32 indices part by part. light: + warm fire, - cold portal light.
#   ramp.png     64 x 512: 32 material rows, each 16 steps of light from violet through moonlight to firelight
#   glow.png     16 rows of glow colours, dim to bright; ground.jpg the painted streets with their light
import sys, os, re, math, random, struct, time
from multiprocessing import Pool
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import town_pieces as tp
from town_pieces import *
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree
from PIL import Image
import town_krampus

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "../../Assets/Resources/Town")
MOON = Vector((-0.46, 0.8, -0.38)).normalized()   # toward the moon: over the camera's left shoulder (TownView uses the same)
X0, X1, Z0, Z1 = -27.0, 27.0, -17.0, 24.0         # the painted ground
SQUARE = (0.8, -3.0)

# material: linear-ish sRGB colour, surface class (0 paint, 1 rock, 2 stone, 3 bark, 4 wood)
PALETTE = {BARK: ("#5a4638", 3), LEAF_A: ("#4b5c3c", 0), LEAF_B: ("#5a6a40", 0), EVERGREEN: ("#35594a", 0), ROCK: ("#7d7a80", 1), MOSS: ("#5b6a45", 1),
           WOOD: ("#4c382c", 4), STONE: ("#8d8a92", 2), CRIMSON: ("#b3262c", 0), IRON: ("#45464e", 0), SLATE: ("#4f5a70", 2), PLUM: ("#5f4a66", 2),
           RUST: ("#8c4a36", 2), EARTH: ("#5d4b3d", 1), GOLD: ("#e0a83e", 0), COAL: ("#1b1a20", 1), PLASTER: ("#c2ae92", 0), DARKSTONE: ("#625f6b", 2),
           PALESTONE: ("#b9b2ac", 2), PLANK: ("#86603f", 4), VIOLET: ("#6b3fa0", 0), BLUE: ("#2f5fb0", 0), OBSIDIAN: ("#3a3350", 1), PARCHMENT: ("#ead9ae", 0),
           WATER: ("#234a66", 0), SNOW: ("#a3b0ca", 0), FUR: ("#54403a", 3), HORN: ("#c9b48c", 1), SACK: ("#8a6b45", 0), ICE: ("#9cc6e6", 0), FLESH: ("#8c4a3c", 0), TEAL: ("#2f7a70", 0)}
GLOWS = {G_WINDOW: ("#c8671c", "#ffc05a"), G_LAMP: ("#ffab3d", "#ffd98a"), G_PORTAL: ("#4a1fc0", "#b06cff"), G_CORE: ("#b48cff", "#f2e6ff"), G_BLUE: ("#2f7fe0", "#9bd4ff"),   # dim end, bright end
         G_EMBER: ("#c42a0c", "#ff8a2e"), G_FLAME: ("#ff7a1c", "#ffd05a"), G_HEART: ("#d62f4a", "#ff8a92"), G_POOL: ("#1c2f86", "#5f8cf0"), G_LAVA: ("#7a1206", "#ffa032")}
KRAMPUS_GLOWS = {G_WINDOW: ("#a8380f", "#ff9a3c"), G_LAMP: ("#e0300f", "#ff8a3a"), G_HEART: ("#b3101c", "#ff4a3a"), G_FLAME: ("#e8330c", "#ffa040"), G_EMBER: ("#b01005", "#ff5a1e")}   # lamps turn to coals
SEASON = ""   # "" or "krampus" (Core/Town.Season)
KRAMPUS_FIRE = np.array([2.5, 0.82, 0.34])
MOONTINT, FIRE, VIOLETLIGHT = np.array([0.52, 0.57, 0.72]), np.array([2.3, 1.18, 0.5]), np.array([0.95, 0.62, 2.1])


def places():
    src = open(os.path.join(HERE, "../../Assets/Sigilbound/Core/Town.cs"), encoding="utf-8").read(); num = r"(-?[\d.]+)f"
    return [(m[0], *map(float, m[1:])) for m in re.findall(r'P\("(\w+)", ' + ", ".join([num] * 7) + r"\)", src)]


# the high road from the gate to the bottom of the picture, and the lanes to the places: (points, width)
def road_x(z): return 0.6 + 1.0 * math.sin((13 - z) * 0.17) + max(0, -4 - z) * 0.28
ROADS = [([(road_x(z), z) for z in np.arange(13, -18, -0.75)], 1.9), ([(0, 1), (-4, 2.0), (-8, 1.6), (-10.6, 2.4)], 1.1), ([(-7, 1.6), (-13, 0.6), (-18, -1.8), (-24, -2.8)], 1.05),
         ([(2, 4.4), (6, 5.2), (10.6, 5.2), (15, 4.4)], 1.1), ([(3, -1), (6, 1.0), (12, 2.6), (16, -0.4), (24, -2)], 1.1), ([(0, -4), (-5, -7.6), (-13, -8.4), (-20, -8)], 1.05), ([(3, -6), (8, -7.4), (15, -7.6), (22, -7)], 1.05)]


def layout():
    """Everything in the town as (piece, matrix, clutter?)."""
    items = []; at = lambda x, z, yaw=0, s=1.0, y=0: T(x, y, z) @ Ry(yaw) @ S(s, s, s)
    for (id_, x, z, yaw, s, *_r) in places(): items.append((PLACES[id_](), at(x, z, yaw, s), False))
    # the town wall behind the gate, with corner towers
    rng = random.Random(9)
    for (x, z, yaw, L) in ((-8.2, 14.2, -7, 9.4), (-17.6, 14.0, 4, 9.6), (9.6, 14.4, 6, 9.4), (19.0, 13.8, -8, 9.6)): items.append((wall_run(L), at(x, z, yaw), False))
    for (x, z) in ((-12.8, 14.4), (14.3, 14.6)): items.append((round_tower(1.35, 4.6, 3.0, SLATE, rng, 10, 1), at(x, z), False))
    # houses: rows that close the town in on every side, their fronts toward the square or the lanes
    H = [  # x, z, yaw, w, d, floors, roof
        (-18.8, 8.6, 24, 3.6, 3.1, 3, PLUM), (-23.0, 5.4, 48, 3.4, 3.0, 2, SLATE), (-16.6, 11.6, -6, 3.2, 2.8, 2, RUST), (-22.6, 10.6, 20, 3.6, 3.0, 3, SLATE), (-26.4, 13.2, 24, 3.6, 3.2, 3, RUST),
        (-23.8, 1.0, 72, 3.5, 3.0, 2, RUST), (-24.2, -3.6, 84, 3.3, 3.0, 2, PLUM), (-22.6, -8.0, 66, 3.6, 3.0, 2, SLATE), (-6.4, 11.4, 12, 3.0, 2.7, 2, SLATE), (-27.0, 6.6, 60, 3.6, 3.2, 3, PLUM), (-27.6, -1.0, 80, 3.6, 3.2, 3, SLATE),
        (6.4, 12.0, -10, 2.9, 2.6, 2, RUST), (18.2, 8.0, -26, 3.4, 3.0, 2, PLUM), (17.4, 11.6, -6, 3.6, 3.0, 3, SLATE), (22.4, 10.0, -30, 3.4, 3.0, 3, RUST), (23.0, 4.8, -52, 3.4, 3.0, 2, SLATE), (26.4, 13.0, -26, 3.6, 3.2, 3, PLUM),
        (23.8, 0.0, -76, 3.5, 3.0, 2, RUST), (23.6, -4.8, -84, 3.4, 3.0, 2, PLUM), (21.8, -9.4, -64, 3.6, 3.0, 2, SLATE), (27.0, 7.4, -50, 3.6, 3.2, 3, SLATE), (27.6, 1.8, -76, 3.6, 3.2, 3, PLUM),
        (-17.2, -11.6, 14, 3.6, 3.0, 2, RUST), (-11.4, -13.0, -4, 3.4, 3.0, 2, SLATE), (-5.4, -13.8, 6, 3.2, 2.9, 2, PLUM), (11.0, -13.4, -4, 3.4, 3.0, 2, SLATE), (16.6, -12.8, -14, 3.5, 3.0, 2, PLUM),
        (-9.4, 18.2, 6, 3.6, 3.2, 3, PLUM), (-4.2, 18.4, -8, 3.4, 3.0, 3, RUST), (1.4, 19.4, 0, 3.8, 3.2, 3, SLATE), (6.8, 18.6, 8, 3.4, 3.0, 3, PLUM), (12.2, 18.8, -6, 3.6, 3.2, 3, RUST), (-15.2, 18.2, 10, 3.6, 3.2, 3, SLATE), (18.2, 18.2, -14, 3.6, 3.2, 3, SLATE), (-21.4, 17.0, 24, 3.6, 3.2, 3, RUST), (23.6, 16.4, -30, 3.6, 3.2, 3, PLUM),
        (-24.6, 22.0, 20, 3.8, 3.2, 3, SLATE), (-18.6, 22.6, -6, 3.8, 3.2, 3, PLUM), (-12.4, 22.8, 8, 3.8, 3.2, 3, RUST), (-6.6, 23.4, -4, 3.8, 3.2, 3, SLATE), (-1.2, 24.0, 6, 3.8, 3.2, 3, PLUM), (4.4, 23.8, -6, 3.8, 3.2, 3, RUST), (9.8, 23.2, 4, 3.8, 3.2, 3, SLATE), (15.4, 23.0, -8, 3.8, 3.2, 3, PLUM), (21.0, 22.4, 10, 3.8, 3.2, 3, RUST), (26.6, 21.6, -20, 3.8, 3.2, 3, SLATE)]
    for (x, z) in ((-4.2, -2.0), (5.4, -5.2), (-1.5, -7.4), (3.6, 1.0)): items.append((brazier(0.75, 0.42, 1.7, int(x * 9 + z)), at(x, z), False))
    for i, (x, z, yaw, w, d, fl, roof) in enumerate(H): items.append((house(100 + i, w, d, fl, roof, lit=0.62), at(x, z, yaw), False))
    # street furniture
    for (x, z, yaw, arms) in ((-3.0, 7.0, 0, 1), (4.4, 7.4, 180, 1), (-3.6, 1.0, 0, 1), (4.6, -0.2, 180, 1), (-1.6, -8.4, 0, 1), (6.6, -7.4, 180, 1), (-6.2, 2.4, 180, 1), (-15.4, 2.4, 0, 2), (-14.8, -3.0, 180, 1), (13.6, 3.4, 0, 1), (15.2, -1.6, 0, 2), (-20.2, -5.0, 0, 1), (18.6, -5.4, 180, 1), (-8.4, -7.4, 0, 1), (12.6, -7.6, 0, 1), (7.0, 6.0, 0, 1), (-6.0, 9.8, 0, 1), (21.6, -0.6, 180, 1), (-13.2, -8.2, 0, 1)):
        items.append((lamp_post(2.6, arms, 1.25), at(x, z, yaw), False))
    for (x, z, s) in ((-5.4, 8.0, 3.4), (-15.6, 4.8, 3.2), (6.0, 9.8, 3.2), (15.6, 4.4, 3.0), (-21.4, -3.4, 3.0), (15.6, -5.0, 3.4), (-12.6, 11.0, 3.2), (21.8, 3.6, 3.2)): items.append((fir(s, int(x * 7 + z)), at(x, z), False))
    for (x, z, h) in ((-5.8, -0.8, 3.2), (-20.0, 4.0, 3.2), (5.6, -9.0, 3.0), (-11.8, -10.0, 3.4), (18.8, -7.6, 3.2)): items.append((bare_tree(h, int(x * 3 + z * 5)), at(x, z), False))
    # clutter Low can leave out
    c = lambda p, x, z, yaw=0, s=1.0, y=0: items.append((p, at(x, z, yaw, s, y), True))
    for (x, z, n) in ((-15.6, -0.6, 3), (8.9, 5.6, 2), (-3.9, 9.4, 3), (5.0, 9.4, 2), (20.4, -2.6, 3), (-21.6, -0.8, 2), (14.6, -4.0, 2), (-6.2, -9.0, 2), (17.2, 5.6, 2)):
        r = random.Random(int(x * 13 + z)); c(crate(0.62, 1), x, z, r.uniform(0, 90)); c(barrel(), x + 0.75, z + 0.1)
        if n > 2: c(crate(0.42, 2), x + 0.05, z, r.uniform(0, 90), 1, 0.62)
    if SEASON == "krampus": items += town_krampus.layout(lambda x, z, room: road_mask(np.array([x]), np.array([z]))[0] < 0.02 and all(math.hypot(x - p[1], z - p[2]) > room for p in places()))
    # chains between posts along the high road
    for side in (-1, 1):
        prev = None
        for z in np.arange(10.2, -11, -1.5):
            x = road_x(z) + side * 2.15
            if math.hypot(x - 0.4, z - 3.9) < 3.0 or math.hypot(x - SQUARE[0], z - SQUARE[1]) < 5.2: prev = None; continue
            q = Piece(); q.lathe([(0.17, 0), (0.14, 0.5), (0.18, 0.55), (0.001, 0.72)], 6, DARKSTONE); c(q, x, z)
            if prev:
                q = Piece(); A, B = Vector((prev[0], 0.46, prev[1])), Vector((x, 0.46, z)); m = A.lerp(B, 0.5); m.y = 0.24; q.beam(A, m, 0.045, IRON); q.beam(m, B, 0.045, IRON); items.append((q, Matrix.Identity(4), True))
            prev = (x, z)
    # rubble, tufts and low walls round the edges of the square
    r = random.Random(4)
    for k in range(46):
        a = r.uniform(0, math.tau); x, z = r.uniform(-19, 19), r.uniform(-10, 13)
        if road_mask(np.array([x]), np.array([z]))[0] > 0.05 or any(math.hypot(x - p[1], z - p[2]) < 3.6 for p in places()) or math.hypot(x - SQUARE[0], z - SQUARE[1]) < 5: continue
        q = Piece(); b = tp.mp.chiselled(r.uniform(0.14, 0.3), 700 + k, planes=8, subdiv=1); q.add(b, T(0, 0.06, 0) @ S(1, 0.7, 1), r.choice((ROCK, DARKSTONE, MOSS))); c(q, x, z)
    return items


def road_mask(x, z):
    """1 on a road, falling to 0 over its verge (vectorised)."""
    best = np.full(np.shape(x), 9.0)
    for pts, w in ROADS:
        for (a, b) in zip(pts, pts[1:]):
            dx, dz = b[0] - a[0], b[1] - a[1]; t = np.clip(((x - a[0]) * dx + (z - a[1]) * dz) / (dx * dx + dz * dz), 0, 1)
            best = np.minimum(best, np.hypot(x - a[0] - t * dx, z - a[1] - t * dz) - w)
    best = np.minimum(best, np.hypot(x - SQUARE[0], z - SQUARE[1]) - 4.6); best = np.minimum(best, np.hypot(x - 0.4, z - 3.9) - 3.2)
    return np.clip(0.5 - best / 0.5, 0, 1)


# ---------------------------------------------------------------- the light
TREE = None; LIGHTS = None; DIRS = None
def trace(args):
    """AO, moonlight and lamp light for points with normals: (n, 6) in, (n, 2) out: shade 0..1, signed light."""
    pts, ground = args; out = np.zeros((len(pts), 2), np.float32); ray = TREE.ray_cast; lp = LIGHTS[0]; pw = LIGHTS[1]; rc = LIGHTS[2]
    for i, p in enumerate(pts):
        n = Vector(p[3:6]); o = Vector(p[:3]) + n * 0.025; q = n.to_track_quat('Z', 'Y'); occ = 0.0
        for d in DIRS:
            w = q @ d
            if w.y < 0 and o.y > 0 and o.y / -w.y < 1.6: occ += 1; continue
            h = ray(o, w, 1.8)
            if h[0] is not None: occ += 1 - (h[3] / 1.8) ** 2
        ao = 1 - occ / len(DIRS); sun = 0.0
        if n.dot(MOON) > -0.05 or ground:
            for j in (Vector((0, 0, 0)), Vector((0.05, 0, 0.03)), Vector((-0.03, 0, 0.05))):
                if ray(o, (MOON + j).normalized(), 30)[0] is None: sun += 1 / 3
        warm = cold = 0.0; dv = lp - np.array(o); dist = np.sqrt((dv ** 2).sum(1)); near = np.nonzero(dist < rc * 2.6)[0]
        for k in near:
            d = dist[k]; v = Vector(dv[k] / max(d, 1e-3)); face = 0.25 + 0.75 * n.dot(v)
            if face <= 0.02: continue
            e = abs(pw[k]) * face * (1 - d / (rc[k] * 2.4)) ** 2 / (0.45 + (d / rc[k]) ** 2) * 0.62
            if e < 0.015: continue
            if d > 0.75 and ray(o, v, d - 0.7)[0] is not None: e *= 0.12
            if pw[k] > 0: warm += e
            else: cold += e
        out[i] = (ao ** 1.15 * (0.52 + 0.48 * sun), (warm - cold) * (0.45 + 0.55 * ao))
    return out


def run(points, ground=False, pool=None):
    chunks = [(c, ground) for c in np.array_split(points, max(1, len(points) // 1500))]; return np.concatenate(pool.map(trace, chunks))


SNOWS = (SLATE, PLUM, RUST, STONE, DARKSTONE, PALESTONE, WOOD, PLANK, EVERGREEN, ROCK, MOSS, OBSIDIAN, SACK)
def snow_over(bm):
    """Snow lies on faces toward the sky, thick on roofs and thin where wind or feet clear it (whole tiles, before they are cut)."""
    for f in bm.faces:
        row = f.material_index
        if row not in SNOWS: continue
        c = f.calc_center_median(); roof = row in (SLATE, PLUM, RUST); n = noise.noise(c * 0.55) * 0.75 + noise.noise(c * 2.1) * 0.4
        if f.normal.y + (0.32 if roof else 0) > 0.72 and c.y > 0.12 and n > (-0.1 if roof else -0.22): f.material_index = SNOW


def build_mesh(items):
    """One list of triangles with smooth or hard corners, as arrays."""
    P, N, R, IDX = [], [], [], ([], [], []); lights = []
    for piece, m, clutter in items:
        bm = piece.bm; bm.transform(m); bm.normal_update()
        if SEASON == "krampus": snow_over(bm)
        bmesh.ops.triangulate(bm, faces=list(bm.faces)); bm.normal_update(); bm.verts.index_update()
        k = m.to_scale().x; lights += [(m @ p, w, r * k) for (p, w, r) in piece.lights]; seen = {}
        for f in bm.faces:
            row = f.material_index; part = 2 if row >= 32 else 1 if clutter else 0; cosine = 0.72 if row not in (SLATE, PLUM, RUST) else 0.95
            for v in f.verts:
                n = Vector()
                for g in v.link_faces:
                    if g.normal.dot(f.normal) >= cosine: n += g.normal * g.calc_area()
                n = n.normalized() if n.length > 1e-9 else f.normal.copy()
                key = (v.index, round(n.x, 2), round(n.y, 2), round(n.z, 2), row)
                if key not in seen: seen[key] = len(P); P.append(tuple(v.co)); N.append(tuple(n)); R.append(row)
                IDX[part].append(seen[key])
        bm.free()
    return np.array(P, np.float32), np.array(N, np.float32), np.array(R, np.int32), [np.array(i, np.int32) for i in IDX], lights


def eyes():
    """Where the fitted camera stands (Core/Town.MustSee): about 40 m up on wide phones, 52 m on a 4:3 tablet, and a little either
    side. The tours' SBTOWN line prints the real spot; keep these around it or walls the player can see go missing."""
    return [Vector((x, h, -31.0 - (h - 38) * 0.94)) for (x, h) in ((-0.2, 36.5), (-0.2, 40.2), (-0.2, 46), (-0.2, 54), (-2.5, 41), (2.1, 41))]


def _seen(tris):
    out = np.zeros(len(tris), bool); E = eyes()
    for i, t in enumerate(tris):
        a, b, c = (Vector(p) for p in t); n = (b - a).cross(c - a)
        if n.length < 1e-9: continue
        n.normalize(); mid = (a + b + c) / 3
        for e in E:
            if n.dot(e - mid) <= 0: continue
            for p in (mid, a.lerp(mid, 0.12), b.lerp(mid, 0.12), c.lerp(mid, 0.12)):
                o = p + n * 0.02; d = e - o
                if TREE.ray_cast(o, d.normalized(), d.length)[0] is None: out[i] = True; break
            if out[i]: break
    return out


def seen_from_camera(idx, P, pool_size):
    """The camera never turns, so faces it cannot see (back slopes, far walls, buried ends) are left out of the file."""
    tri = idx.reshape(-1, 3)
    with Pool(pool_size) as pool: return tri[np.concatenate(pool.map(_seen, np.array_split(P[tri], 64)))].reshape(-1)


def srgb(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
def lit(albedo, shade, light):
    """The town's light on a colour: moonlight by the shade, firelight or portal light on top. Arrays, sRGB in and out."""
    lin = albedo ** 2.2; s = shade[..., None]; w = np.maximum(light, 0)[..., None]; c = np.maximum(-light, 0)[..., None]
    out = lin * (MOONTINT * (0.05 + 0.95 * s ** 1.25) + (KRAMPUS_FIRE if SEASON else FIRE) * w * 1.25 + VIOLETLIGHT * c * 1.25)
    return np.clip(out / (1 + 0.25 * out), 0, 1) ** (1 / 2.2)


def tag(): return "_" + SEASON if SEASON else ""


def paint_ramp():
    u = np.linspace(0, 1, 64); l = (np.arange(16) - 5.5) / 9.5 * 1.6; l = np.where(l < 0, l * 1.7, l); img = np.zeros((512, 64, 4))
    for row, (hexa, cls) in PALETTE.items():
        img[row * 16:row * 16 + 16, :, :3] = lit(np.broadcast_to(srgb(hexa), (16, 64, 3)), np.broadcast_to(u, (16, 64)), np.broadcast_to(l[:, None], (16, 64))); img[row * 16:row * 16 + 16, :, 3] = cls / 4
    Image.fromarray((img[::-1] * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT + "/ramp%s.png" % tag())
    g = np.zeros((16, 16, 3))
    for row, (a, b) in {**GLOWS, **(KRAMPUS_GLOWS if SEASON else {})}.items(): g[row - 32] = srgb(a) + (srgb(b) - srgb(a)) * np.linspace(0, 1, 16)[:, None]
    Image.fromarray((g[::-1] * 255 + 0.5).astype(np.uint8)).save(OUT + "/glow%s.png" % tag())


def cells(x, z, size, seed, jitter=0.8):
    """Worley cells: distance to the border between stones, and each stone's random number."""
    gx, gz = np.floor(x / size), np.floor(z / size); d1 = np.full(x.shape, 9e9); d2 = d1.copy(); ident = np.zeros(x.shape)
    for ox in (-1, 0, 1):
        for oz in (-1, 0, 1):
            cx, cz = gx + ox, gz + oz; h = np.modf(np.abs(np.sin(cx * 127.1 + cz * 311.7 + seed) * 43758.5453))[0]; h2 = np.modf(np.abs(np.sin(cx * 269.5 + cz * 183.3 + seed) * 43758.5453))[0]
            d = np.hypot((cx + 0.5 + (h - 0.5) * jitter) * size - x, (cz + 0.5 + (h2 - 0.5) * jitter) * size - z)
            near = d < d1; d2 = np.where(near, d1, np.minimum(d2, d)); ident = np.where(near, h, ident); d1 = np.where(near, d, d1)
    return d2 - d1, ident


def fbm(x, z, f, seed):
    """Soft value noise for stains."""
    out = 0; amp = 0.5
    for k in range(4):
        X, Z = x * f + seed, z * f + seed * 1.7; i, j = np.floor(X), np.floor(Z); u, v = X - i, Z - j; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
        h = lambda a, b: np.modf(np.abs(np.sin(a * 127.1 + b * 311.7) * 43758.5453))[0]
        out = out + amp * ((h(i, j) * (1 - u) + h(i + 1, j) * u) * (1 - v) + (h(i, j + 1) * (1 - u) + h(i + 1, j + 1) * u) * v); amp /= 2; f *= 2.03
    return out


def paint_ground(pool):
    W, Hh = 2048, 1556; xs = X0 + (np.arange(W) + 0.5) / W * (X1 - X0); zs = Z1 - (np.arange(Hh) + 0.5) / Hh * (Z1 - Z0); x, z = np.meshgrid(xs, zs)
    x = x.astype(np.float32); z = z.astype(np.float32); wob = fbm(x, z, 0.5, 3) - 0.5
    road = road_mask(x + wob * 0.8, z + wob * 0.8); stain = fbm(x, z, 0.35, 11); fine = fbm(x, z, 2.2, 23)
    # small setts in the yards, big worn flags on the roads, earth and moss where nobody walks
    e, r = cells(x, z, 0.46, 1); yard = srgb("#5f5a60") * (0.72 + 0.5 * r[..., None]); yard *= (0.45 + 0.55 * np.clip(e / 0.07, 0, 1))[..., None]
    e2, r2 = cells(x * 0.85, z, 0.95, 7, 0.55); flag = srgb("#918a86") * (0.78 + 0.36 * r2[..., None]); flag *= (0.42 + 0.58 * np.clip(e2 / 0.08, 0, 1))[..., None]
    col = yard * (1 - road[..., None]) + flag * road[..., None]
    moss = np.clip((stain - 0.52) * 6, 0, 1) * (1 - road); col = col * (1 - 0.7 * moss[..., None]) + srgb("#48523c") * (0.6 + 0.7 * fine[..., None]) * 0.7 * moss[..., None]
    kerb = np.clip(1 - np.abs(road - 0.5) * 5, 0, 1); col = col * (1 - 0.45 * kerb[..., None])
    # the sigil in the square: rings and an eight-pointed star of brass and dark stone
    rx, rz = x - SQUARE[0], z - SQUARE[1]; rr = np.hypot(rx, rz); a = np.arctan2(rz, rx)
    ring = lambda r0, w: np.clip(1 - np.abs(rr - r0) / w * 1.0, 0, 1) > 0.25
    star = np.minimum(np.abs(((a / (math.pi / 4)) % 1) - 0.5) * 2, 1); edge = 3.4 - 1.9 * (1 - star) ** 0.8
    disc = rr < 4.35; col = np.where(disc[..., None], srgb("#4c4858") * (0.8 + 0.35 * r2[..., None]) * (0.5 + 0.5 * np.clip(e2 / 0.06, 0, 1))[..., None], col)
    inside = (rr < edge) & disc; col = np.where(inside[..., None], srgb("#6a6276") * (0.85 + 0.3 * fine[..., None]), col)
    brass = ((np.abs(rr - edge) < 0.07) & disc) | ring(4.3, 0.13) | ring(3.75, 0.07) | ring(1.25, 0.09); ticks = (rr > 3.8) & (rr < 4.2) & (np.abs(((a / math.tau * 24) % 1) - 0.5) < 0.1)
    col = np.where((brass | ticks)[..., None], srgb("#c08a3a") * (0.75 + 0.5 * fine[..., None]), col); col *= (0.82 + 0.36 * stain)[..., None]
    if SEASON == "krampus":  # snow in the yards, trodden thin on the roads, swept off the sigil
        lie = np.clip((1.15 - 0.95 * road) * 1.5 - 0.5 + (stain - 0.45) * 2.6 + (fine - 0.5) * 0.9, 0, 1); lie = np.where(disc, np.clip(lie * 0.55 + (rr - 3.6) * 0.5, 0, 1), lie); lie = np.clip(lie * 1.15, 0, 1)[..., None]
        col = col * (1 - lie) + srgb("#93a0bb") * (0.86 + 0.2 * fine[..., None]) * lie
    # its light, traced on a coarser grid
    w2, h2 = 432, 328; xx, zz = np.meshgrid(X0 + (np.arange(w2) + 0.5) / w2 * (X1 - X0), Z1 - (np.arange(h2) + 0.5) / h2 * (Z1 - Z0)); g = np.zeros((w2 * h2, 6), np.float32); g[:, 0] = xx.ravel(); g[:, 2] = zz.ravel(); g[:, 4] = 1
    L = run(g, True, pool).reshape(h2, w2, 2); up = lambda c: np.asarray(Image.fromarray(c.astype(np.float32)).resize((W, Hh), Image.BICUBIC))
    out = lit(np.clip(col, 0, 1), np.clip(up(L[..., 0]), 0, 1), up(L[..., 1]))
    far = np.clip((np.abs(x) - 22) / 5, 0, 1) + np.clip((z - 19) / 5, 0, 1) + np.clip((-13 - z) / 4, 0, 1); out = out * (1 - np.clip(far, 0, 1))[..., None] + srgb("#0b0a14") * np.clip(far, 0, 1)[..., None]
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT + "/ground%s.jpg" % tag(), quality=92)


def main():
    global TREE, LIGHTS, DIRS
    t = time.time(); tp.WINTER = SEASON == "krampus"; os.makedirs(OUT, exist_ok=True); items = layout(); P, N, R, IDX, lights = build_mesh(items)
    print("built %.1fs" % (time.time() - t), len(P), "verts, tris", [len(i) // 3 for i in IDX], len(lights), "lights")
    solid = np.concatenate(IDX[:2]).reshape(-1, 3); TREE = BVHTree.FromPolygons(P.tolist(), solid.tolist(), all_triangles=True)
    LIGHTS = (np.array([tuple(l[0]) for l in lights]), np.array([l[1] for l in lights]), np.array([l[2] for l in lights])); r = random.Random(2)
    DIRS = [Vector((math.sqrt((i + .5) / 14) * math.cos(a), math.sqrt((i + .5) / 14) * math.sin(a), math.sqrt(1 - (i + .5) / 14))) for i in range(14) for a in [r.random() * math.tau]]
    with Pool(4) as pool:
        L = run(np.concatenate([P, N], 1), False, pool); print("lit %.1fs" % (time.time() - t)); paint_ground(pool)
    print("ground %.1fs" % (time.time() - t))
    IDX = [seen_from_camera(i, P, pool_size=4) for i in IDX]; keep = np.unique(np.concatenate(IDX)); print("seen: tris", [len(i) // 3 for i in IDX])
    remap = np.zeros(len(P), np.int32); remap[keep] = np.arange(len(keep)); IDX = [remap[i] for i in IDX]; P, N, R, L = P[keep], N[keep], R[keep], L[keep]
    hashf = np.modf(np.abs(np.sin(np.floor(P[:, 0] * 2.1) * 12.9 + np.floor(P[:, 1] * 2.3) * 78.2 + np.floor(P[:, 2] * 1.9) * 37.7) * 43758.5))[0]
    shade = np.clip(L[:, 0] * (0.86 + 0.24 * hashf), 0, 1); light = np.clip(L[:, 1] / 1.6, -1, 1); glow = R >= 32; shade[glow] = np.where(R[glow] == G_WINDOW, 0.25 + 0.75 * hashf[glow], np.clip(fbm(P[glow, 0] + P[glow, 1], P[glow, 2] + P[glow, 1] * 0.5, 1.1, 5) * 2.2 - 0.55, 0, 1))
    lo, hi = P.min(0), P.max(0); q = np.round((P - lo) / (hi - lo) * 65535 - 32768).astype("<i2")
    rec = np.zeros(len(P), dtype=[("p", "<i2", 3), ("n", "i1", 3), ("s", "u1"), ("r", "u1"), ("l", "i1")]); rec["p"] = q; rec["n"] = np.round(N * 127); rec["s"] = np.round(shade * 255); rec["r"] = R; rec["l"] = np.round(light * 127)
    data = b"SBT1" + struct.pack("<ii", len(P), 3) + struct.pack("<3i", *[len(i) for i in IDX]) + struct.pack("<6f", *lo, *(hi - lo)) + rec.tobytes() + b"".join(i.astype("<i4").tobytes() for i in IDX)
    open(OUT + "/town%s.bytes" % tag(), "wb").write(data); paint_ramp(); print("done %.1fs" % (time.time() - t), len(data))


if __name__ == "__main__":
    for SEASON in [s for s in ("", "krampus") if len(sys.argv) < 3 or s == sys.argv[2].replace("base", "")]: main()
