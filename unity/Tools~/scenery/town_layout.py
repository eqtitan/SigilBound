# Where everything in the home town stands, and its colours (docs/sigilbound/art/TOWN.md). Places come from Core/Town.cs,
# buildings from town_pieces.py; houses, walls, streets and clutter are laid out here. town_render.py makes the picture.
import sys, os, re, math, random
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import town_pieces as tp
from town_pieces import *
from mathutils import Vector, Matrix
import town_areas
import town_krampus

SQUARE = (0.8, -3.0)

# material: linear-ish sRGB colour, surface class (0 paint, 1 rock, 2 stone, 3 bark, 4 wood)
PALETTE = {BARK: ("#5a4638", 3), LEAF_A: ("#4b5c3c", 0), LEAF_B: ("#5a6a40", 0), EVERGREEN: ("#35594a", 0), ROCK: ("#7d7a80", 1), MOSS: ("#5b6a45", 1),
           WOOD: ("#4c382c", 4), STONE: ("#8d8a92", 2), CRIMSON: ("#b3262c", 0), IRON: ("#45464e", 0), SLATE: ("#4f5a70", 2), PLUM: ("#5f4a66", 2),
           RUST: ("#8c4a36", 2), EARTH: ("#5d4b3d", 1), GOLD: ("#e0a83e", 0), COAL: ("#1b1a20", 1), PLASTER: ("#c2ae92", 0), DARKSTONE: ("#625f6b", 2),
           PALESTONE: ("#b9b2ac", 2), PLANK: ("#86603f", 4), VIOLET: ("#6b3fa0", 0), BLUE: ("#2f5fb0", 0), OBSIDIAN: ("#3a3350", 1), PARCHMENT: ("#ead9ae", 0),
           WATER: ("#234a66", 0), SNOW: ("#a3b0ca", 0), FUR: ("#54403a", 3), HORN: ("#c9b48c", 1), SACK: ("#8a6b45", 0), ICE: ("#9cc6e6", 0), FLESH: ("#8c4a3c", 0), TEAL: ("#2f7a70", 0)}
GLOWS = {G_WINDOW: ("#b84a10", "#ffa63c"), G_LAMP: ("#ff7a18", "#ffb347"), G_PORTAL: ("#4a1fc0", "#b06cff"), G_CORE: ("#b48cff", "#f2e6ff"), G_BLUE: ("#2f7fe0", "#9bd4ff"),   # dim end, bright end
         G_EMBER: ("#a81a04", "#ff6a14"), G_FLAME: ("#ff4a08", "#ffa030"), G_HEART: ("#d62f4a", "#ff8a92"), G_POOL: ("#1c2f86", "#5f8cf0"), G_LAVA: ("#8a0f02", "#ff7a14")}
KRAMPUS_GLOWS = {G_WINDOW: ("#a8380f", "#ff9a3c"), G_LAMP: ("#e0300f", "#ff8a3a"), G_HEART: ("#b3101c", "#ff4a3a"), G_FLAME: ("#e8330c", "#ffa040"), G_EMBER: ("#b01005", "#ff5a1e")}   # lamps turn to coals
SEASON = ""   # "" or "krampus" (Core/Town.Season)


def places():
    src = open(os.path.join(HERE, "../../Assets/Sigilbound/Core/Town.cs"), encoding="utf-8").read(); num = r"(-?[\d.]+)f"
    return [(m[0], *map(float, m[1:])) for m in re.findall(r'P\("(\w+)", ' + ", ".join([num] * 7) + r"\)", src)]


TOWN = {k: float(v) for k, v in re.findall(r"(Pitch|Eye[XYZ]|TanWide) = (-?[\d.]+)f", open(os.path.join(HERE, "../../Assets/Sigilbound/Core/Town.cs"), encoding="utf-8").read())}   # the camera


# the high road from the gate to the bottom of the picture, and the lanes to the places: (points, width)
def road_x(z): return 0.6 + 1.0 * math.sin((13 - z) * 0.17) + max(0, -4 - z) * 0.28
ROADS = [([(road_x(z), z) for z in np.arange(13, -18, -0.75)], 1.9), ([(0, 1), (-4, 2.0), (-8, 1.6), (-10.6, 2.4)], 1.1), ([(-7, 1.6), (-13, 0.6), (-18, -1.8), (-24, -2.8)], 1.05),
         ([(2, 4.4), (6, 5.2), (10.6, 5.2), (15, 4.4)], 1.1), ([(3, -1), (6, 1.0), (12, 2.6), (16, -0.4), (24, -2)], 1.1), ([(0, -4), (-5, -7.6), (-13, -8.4), (-20, -8)], 1.05), ([(3, -6), (8, -7.4), (15, -7.6), (22, -7)], 1.05)]


def near(x, z=0):
    """Streets were laid out wider than the camera wants them: everything out to the sides stands closer in (vectorised)."""
    a = np.abs(x); return np.where((a < 6) | (np.asarray(z) > 11) | (np.asarray(z) < -11), x, np.sign(x) * (6 + (a - 6) * 0.93))


ROADS = [([(float(near(x)), z) for x, z in pts], w) for pts, w in ROADS]


def layout():
    """Everything in the town as (piece, matrix, clutter?)."""
    items = []; spot = lambda x, z, yaw=0, s=1.0, y=0: T(x, y, z) @ Ry(yaw) @ S(s, s, s); at = lambda x, z, yaw=0, s=1.0, y=0: spot(float(near(x, z)), z, yaw, s, y)
    for (id_, x, z, yaw, s, *_r) in places(): items.append((PLACES[id_](), spot(x, z, yaw, s), False))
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
    for (x, z, yaw, arms) in ((-3.0, 8.6, 0, 1), (4.4, 8.6, 180, 1), (-5.0, 1.4, 0, 1), (6.6, -0.4, 180, 1), (0.4, -10.2, 0, 1), (7.4, -8.4, 180, 1), (-14.4, 1.6, 0, 2), (15.8, 4.2, 0, 1), (17.0, -3.4, 0, 2), (-21.0, -5.0, 0, 1), (-8.8, -9.6, 0, 1), (21.6, -0.6, 180, 1)):
        items.append((lamp_post(2.6, arms, 1.25), at(x, z, yaw), False))
    for (x, z, s) in ((-15.8, 6.6, 3.2), (6.2, 10.4, 3.2), (-21.4, -3.0, 3.0), (18.4, -6.4, 3.4), (-13.6, 11.2, 3.2), (22.4, 4.4, 3.2)): items.append((fir(s, int(x * 7 + z)), at(x, z), False))
    for (x, z, h) in ((-20.4, 5.0, 3.2), (12.4, -9.6, 3.0), (-14.6, -10.4, 3.4)): items.append((bare_tree(h, int(x * 3 + z * 5)), at(x, z), False))
    # clutter Low can leave out
    c = lambda p, x, z, yaw=0, s=1.0, y=0: items.append((p, at(x, z, yaw, s, y), True))
    for (x, z, n) in ((-4.6, 10.0, 3), (15.2, 7.0, 2), (20.8, -2.8, 3), (-21.8, -1.4, 2)):
        r = random.Random(int(x * 13 + z)); c(crate(0.62, 1), x, z, r.uniform(0, 90)); c(barrel(), x + 0.75, z + 0.1)
        if n > 2: c(crate(0.42, 2), x + 0.05, z, r.uniform(0, 90), 1, 0.62)
    if SEASON == "krampus": items += town_krampus.layout(lambda x, z, room: road_mask(np.array([x]), np.array([z]))[0] < 0.02 and all(math.hypot(x - p[1], z - p[2]) > room for p in places()), near)
    # chains between posts along the high road
    for side in (-1, 1):
        prev = None
        for z in np.arange(10.2, -11, -1.5):
            x = road_x(z) + side * 2.15
            if math.hypot(x - 0.4, z - 3.9) < 3.0 or math.hypot(x - SQUARE[0], z - SQUARE[1]) < 5.2 or any(town_areas.inside(a, x, z) > -0.7 for a in town_areas.AREAS.values()): prev = None; continue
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
    items = [(p, T(0, town_areas.height(m.translation.x, m.translation.z) if m.translation.length else 0, 0) @ m, cl) for (p, m, cl) in items] + [(p, Matrix.Identity(4), False) for p in town_areas.kerbs()]
    # rows behind the wall: seen only on tablets, whose picture is taller
    r = random.Random(77)
    for z, n in ((27.5, 11), (32.5, 12), (38.5, 13), (45.5, 14)):
        for i in range(n): items.append((house(400 + int(z) * 20 + i, 3.9, 3.3, r.choice((2, 3, 3)), r.choice((SLATE, PLUM, RUST)), lit=0.55), at((i - (n - 1) / 2) * 5.6 + r.uniform(-1, 1), z + r.uniform(-1, 1), r.uniform(-16, 16)), False))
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
