"""Renders one distant range of a land's baked backdrop as a strip that repeats sideways (Blender 4.2, Cycles, fixed seeds).
Every land but the dusk forest (hills.py). Channels: R = light, G = the land's second material (trees, water), B = its accent (water,
stone, snow, glass, windows, fire), A = the silhouette. The game gives each its colour by the hour (Core/BackdropLook).
blender -b -P lands.py -- <land> <layer 0 far..2 near> <out>"""
import bpy, bmesh, sys, math, random, mathutils
import numpy as np
land, layer, out = sys.argv[sys.argv.index('--') + 1:][:3]; layer = int(layer)
SPAN = (110.0, 90.0, 70.0)[layer]; TALL = (15.0, 10.0, 7.0)[layer]; W, H = ((1024, 256), (2048, 512), (2048, 512))[layer]
seed = sum(map(ord, land)) * 7 + layer; rng = np.random.RandomState(seed); R = random.Random(seed)
NX, NY = 1100, 300; DEEP = SPAN * NY / NX
def periodic(n, nx, cells):
    g = rng.rand(cells, max(2, int(cells * nx / n) + 3)); y = np.arange(n) / n * cells; x = np.arange(nx) / n * cells
    yi, xi = y.astype(int), x.astype(int); fy, fx = y - yi, x - xi; fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a, b = g[yi % cells][:, xi], g[(yi + 1) % cells][:, xi]; c, d = g[yi % cells][:, xi + 1], g[(yi + 1) % cells][:, xi + 1]
    return (a * (1 - fy[:, None]) + b * fy[:, None]) * (1 - fx) + (c * (1 - fy[:, None]) + d * fy[:, None]) * fx
def norm(a): return (a - a.min()) / (a.max() - a.min())
def fbm(cs): return norm(sum(periodic(NX, NY, c) * a for c, a in cs))
def ridged(cs): return norm(sum((1 - np.abs(periodic(NX, NY, c) * 2 - 1)) * a for c, a in cs))
def sm(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
d = np.linspace(0, 1, NY); climb = .35 + .65 * d ** .8; front = np.clip(d * 5, 0, 1)
SOFT = ((3, .5), (6, .27), (13, .13), (29, .05), (70, .018)); ROUGH = ((4, .5), (9, .28), (21, .13), (47, .06), (110, .03))
soft = fbm(SOFT); fine = fbm(((40, .5), (90, .3), (200, .2)))
tone = np.full((NX, NY), .62); g2 = np.zeros((NX, NY)); acc = np.zeros((NX, NY)); z = None
def rolling(k): return (.02 + soft * climb) * front * TALL * k
def sea(level, mask):                                                             # water wherever the land is low: flat, streaked with light
    global z, tone
    wet = mask; z = np.where(wet, level, z); streak = norm(periodic(NX, NY, 180) * .5 + np.repeat(rng.rand(NY)[None], NX, 0) * .5)
    tone = np.where(wet, .38 + .5 * streak ** 3, tone); return wet.astype(float)
def mesas(k, n):
    global tone
    m = fbm(((n, .6), (n * 2 + 1, .3), (n * 5, .1))); e = fine * .05
    t = (sm(.50, .53, m + e) * .55 + sm(.62, .645, m + e) * .30 + sm(.72, .74, m + e) * .15) * (.55 + .45 * d)
    zz = (.05 + .14 * soft * climb + t) * front * TALL * k
    band = np.sin(zz / TALL * 95 + fine * 2.5) * .5 + .5; tone = .46 + .3 * band * (.4 + .6 * (t > .05)); return zz
glow_tree = False
if land == 'shore':                                                               # islands and headlands over open water
    if layer < 2:
        z = (fbm(((5, .6), (11, .3), (27, .1))) - (.60, .56)[layer]) * TALL * (2.0, 1.7)[layer] * (.6 + .4 * d); acc = sea(.25, z < .25)
        z = np.where(z > .25, .25 + (z - .25) * (1 + .5 * fine), z)
    else: z = rolling(.34) * (.8 + .4 * ridged(ROUGH)); tone = .6 + .15 * fine
elif land == 'badlands': z = mesas((.66, .62, .5)[layer], (5, 7, 8)[layer])
elif land == 'marsh':
    z = rolling((.5, .34, .24)[layer]); acc = sea(TALL * .055, z < TALL * (.03, .09, .075)[layer])
elif land == 'ruins': z = rolling((.62, .5, .36)[layer])
elif land == 'glass':
    x = np.arange(NX)[:, None] / NX; w = periodic(NX, NY, 5) * .9 + d[None] * 1.5; p = (x * (5, 7, 6)[layer] + w) % 1
    z = (.06 + .2 * soft + .62 * np.where(p < .72, (p / .72) ** 1.4, (1 - p) / .28) * (.45 + .55 * soft)) * climb * front * TALL * (.6, .48, .36)[layer]
    tone = .56 + .1 * np.sin(z * 9 + fine * 6) + .16 * (p < .72) - .14 * (p >= .72)
elif land in ('crag', 'storm'):
    z = (.05 + .9 * ridged(ROUGH) ** (1.7, 1.9, 2.0)[layer] * (.35 + .8 * soft) * climb) * front * TALL * (1.0, .72, .5)[layer]; tone = .5 + .25 * fine
    if land == 'crag': acc = sm(.50, .60, z / TALL + fine * .1) if layer < 2 else acc
    else: g2 = sea(TALL * .1, z < TALL * (.10, .15, .17)[layer])
elif land == 'amethyst': z = mesas((.62, .56, .45)[layer], (6, 8, 9)[layer])
elif land == 'glowmarsh': z = rolling((.5, .32, .22)[layer]); g2 = sea(TALL * .05, z < TALL * (.02, .07, .065)[layer])
elif land == 'pyre':
    z = rolling((.5, .42, .3)[layer])
    if layer == 0:                                                                # a smoking mountain, its streams alight
        xx = np.arange(NX)[:, None] / NX; r = np.hypot((xx - .36) * 3.4, (d[None] - .8) * .9); cone = np.clip(1 - r, 0, 1) ** 1.25
        z = np.maximum(z, np.minimum(cone, .80) * TALL * .86 * (1 + .1 * fine) * front); ang = np.arctan2((xx - .36) * 3.4, .8 - d[None]) + (fine - .5) * .5 * (1 - cone)
        acc = sum(sm(wd, wd * .4, np.abs(ang - q)) * sm(lo, lo + .1, cone) for q, wd, lo in ((-1.25, .05, .30), (-.5, .07, .12), (.1, .05, .34), (.62, .06, .2), (1.3, .05, .42))) + sm(.76, .80, cone)
        acc = np.clip(acc, 0, 1)
    tone = .5 + .2 * fine
elif land == 'harbor':
    z = (fbm(((3, .6), (7, .3), (19, .1))) - (.52, .50, .46)[layer]) * TALL * (1.15, .95, .8)[layer]; g2 = sea(.2, z < .2); z = z + (z > .2) * ridged(ROUGH) * TALL * .05; tone = np.where(z > .25, .5 + .25 * fine, tone)
elif land == 'fens': z = rolling((.34, .22, .16)[layer]); acc = sea(TALL * .045, z < TALL * (.02, .07, .07)[layer])
elif land == 'barrows':
    z = rolling((.6, .42, .28)[layer])
    for _ in range((6, 7, 5)[layer]):                                             # the barrow mounds
        cx, cy, rr = rng.rand() * NX, rng.uniform(.3, .8) * NY, rng.uniform(.035, .06) * NX; X = np.abs(np.arange(NX)[:, None] - cx); X = np.minimum(X, NX - X)
        z = z + np.sqrt(np.clip(1 - (X ** 2 + ((np.arange(NY)[None] - cy) * 1.3) ** 2) / rr ** 2, 0, 1)) * TALL * .12
elif land == 'ember': z = rolling((.62, .5, .36)[layer]); acc = sm(.90, .96, ridged(((16, .6), (37, .4)))) * (layer > 0)
else: raise SystemExit('unknown land ' + land)
z = np.maximum(z, 0) if land not in ('shore', 'harbor') else z
xs = np.arange(NX) / NX * SPAN; ys = d * DEEP

bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def mat(name, c, ident):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (c, c, c, 1); b.inputs['Roughness'].default_value = 1; m['id'] = ident; return m
M = {'land': mat('land', .62, None), 'second': mat('second', .5, (0, 1, 0)), 'accent': mat('accent', .7, (0, 0, 1)), 'plain': mat('plain', .55, (0, 0, 0)), 'dark': mat('dark', .2, (0, 0, 0))}
n = NX + 121; idx = np.arange(-60, NX + 61)
co = np.stack([np.repeat(idx / NX * SPAN, NY), np.tile(ys, n), z[idx % NX].ravel()], 1)
a = (np.arange(n - 1)[:, None] * NY + np.arange(NY - 1)[None]).ravel(); fc = np.stack([a, a + NY, a + NY + 1, a + 1], 1)
me = bpy.data.meshes.new('land'); me.vertices.add(len(co)); me.vertices.foreach_set('co', co.ravel()); me.loops.add(fc.size); me.loops.foreach_set('vertex_index', fc.ravel())
me.polygons.add(len(fc)); me.polygons.foreach_set('loop_start', np.arange(len(fc)) * 4); me.polygons.foreach_set('loop_total', np.full(len(fc), 4)); me.update(); me.validate()
me.polygons.foreach_set('use_smooth', np.full(len(fc), land not in ('badlands', 'amethyst', 'crag', 'storm')))
def attr(name, arr): t = me.attributes.new(name, 'FLOAT_COLOR', 'POINT'); c = np.ones((len(co), 4)); c[:, :3] = arr; t.data.foreach_set('color', c.ravel())
attr('tone', np.repeat(tone[idx % NX].ravel()[:, None], 3, 1)); attr('ident', np.stack([0 * co[:, 0], g2[idx % NX].ravel(), acc[idx % NX].ravel()], 1))
me.materials.append(M['land']); sc.collection.objects.link(bpy.data.objects.new('land', me))
nt = M['land'].node_tree; an = nt.nodes.new('ShaderNodeAttribute'); an.attribute_name = 'tone'; nt.links.new(an.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])

# ---------- landmarks: small meshes of (bmesh part, material)
def mesh(name, parts):
    bm = bmesh.new(); mats = []
    for fn, m in parts:
        if m not in mats: mats.append(m)
        t = bmesh.new(); fn(t); i = mats.index(m)
        for p in t.faces: p.material_index = i
        q = bpy.data.meshes.new('q'); t.to_mesh(q); t.free(); bm.from_mesh(q)
    r = bpy.data.meshes.new(name); bm.to_mesh(r); bm.free()
    for m in mats: r.materials.append(M[m])
    return r
def T(x, y, zz, sx=1, sy=1, sz=1, rx=0, ry=0, rz=0): return mathutils.Matrix.LocRotScale((x, y, zz), mathutils.Euler((rx, ry, rz)), (sx, sy, sz))
def box(*a, **k): return lambda t: bmesh.ops.create_cube(t, size=1, matrix=T(*a, **k))
def cone(x, y, zz, r1, r2, h, seg=8, **k): return lambda t: bmesh.ops.create_cone(t, cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=h, matrix=T(x, y, zz + h / 2, **k))
def ball(x, y, zz, r, sub=2, **k): return lambda t: bmesh.ops.create_icosphere(t, subdivisions=sub, radius=r, matrix=T(x, y, zz, **k))
U = R.uniform
def tree(m='second'): return mesh('oak', [(cone(0, 0, 0, .05, .03, .5, 6), 'dark')] + [(ball(U(-.26, .26), U(-.26, .26), U(.45, .78), U(.18, .3)), m) for _ in range(7)])
def pine(m='second'): return mesh('pine', [(cone(0, 0, .1 + t * .15, .32 * (1 - t / 6.5), .02, .3, 9, rz=t), m) for t in range(6)])
def willow(): return mesh('willow', [(cone(0, 0, 0, .06, .04, .5, 6), 'dark')] + [(ball(U(-.34, .34), U(-.3, .3), U(.42, .62), U(.14, .24), sz=1.35), 'second') for _ in range(9)])
def dead():
    p = [(cone(0, 0, 0, .05, .02, .62, 6, ry=U(-.1, .1)), 'dark')]
    for _ in range(7): s = R.choice((-1, 1)); h0 = U(.3, .6); p.append((cone(s * .1, 0, h0, .018, .004, U(.25, .45), 5, ry=s * U(.5, 1.1), rx=U(-.5, .5)), 'dark'))
    return mesh('dead', p)
def reeds(m='second'): return mesh('reeds', [(cone(U(-.3, .3), U(-.2, .2), 0, .012, .003, U(.2, .42), 4, ry=U(-.2, .2)), m) for _ in range(26)])
def mush(): h = U(.45, .8); return mesh('mush', [(cone(0, 0, 0, .07, .045, h, 8), 'plain'), (lambda t: bmesh.ops.create_cone(t, cap_ends=True, segments=16, radius1=.4, radius2=.08, depth=.26, matrix=T(0, 0, h + .1)), 'accent'), (cone(.3, 0, 0, .035, .02, h * .5, 6), 'plain'), (cone(.3, 0, h * .46, .18, .03, .13, 12), 'accent')])
def crystal(m='accent'): return mesh('crystal', [(lambda t, x=U(-.25, .25), y=U(-.2, .2), r=U(.05, .12), h=U(.35, 1.0), q=U(-.45, .45): bmesh.ops.create_cone(t, cap_ends=True, segments=6, radius1=r, radius2=r * .15, depth=h, matrix=T(x + q * .4, y, h * .42, ry=q)), m) for _ in range(6)])
def column(h, m): return [(cone(0, 0, 0, .075, .062, h, 10), m), (box(0, 0, .03, .2, .2, .06), m)]
def at(parts, x, y=0):
    def mv(fn):
        def g(t): fn(t); bmesh.ops.translate(t, verts=t.verts, vec=(x, y, 0))
        return g
    return [(mv(f), m) for f, m in parts]
def temple(m):                                                                    # a broken colonnade with part of its beam
    p = [(box(0, 0, .04, 2.0, .7, .08), m)]; k = 7
    for i in range(k): p += at(column(.95 if i < 4 else U(.25, .8), m), -0.85 + i * .283, -.25)
    for i in range(k): p += at(column(.95 if i < 3 else U(.2, .6), m), -0.85 + i * .283, .25)
    return mesh('temple', p + [(box(-.43, -.25, 1.0, 1.0, .18, .11), m), (box(-.43, -.25, 1.1, .85, .14, .09), m)])
def arches(m):                                                                    # an aqueduct losing its far end
    p = []
    for i in range(6):
        p.append((box(i * .55 - 1.4, 0, .5, .16, .2, 1.0), m))
        if i < 4:
            p.append((box(i * .55 - 1.125, 0, 1.08, .58, .2, .14), m))
            for s in (-1, 1): p.append((box(i * .55 - 1.125 + s * .14, 0, .94, .2, .18, .1, ry=s * .75), m))
    return mesh('arches', p)
def keep(m, fire):                                                                # a burnt tower and its wall
    p = [(box(0, 0, .55, .5, .5, 1.1), m), (box(.62, 0, .28, .8, .2, .56), m), (box(1.3, 0, .2, .55, .2, .4), m), (box(-.62, 0, .2, .75, .2, .4), m)]
    p += [(box(-.18 + i * .18, -.16, 1.16 + U(-.05, .05), .1, .14, U(.08, .2)), m) for i in range(3)] + [(box(.3 + i * .2, 0, .6, .1, .2, .09), m) for i in range(4)]
    return mesh('keep', p + [(box(x, -.255, y, .07, .02, .15), fire) for x, y in ((-.1, .8), (.12, .8), (0, .45))] + [(box(.75, -.105, .28, .1, .02, .18), fire)])
def house():
    h = U(.42, .75); w = U(.38, .55); p = [(box(0, 0, h / 2, w, .4, h), 'plain')]
    def roof(t):
        v = [t.verts.new(c) for c in ((-w * .58, -.25, h), (w * .58, -.25, h), (w * .58, .25, h), (-w * .58, .25, h), (-w * .58, 0, h + .3), (w * .58, 0, h + .3))]
        for f in ((0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5)): t.faces.new([v[i] for i in f])
    return mesh('house', p + [(roof, 'dark'), (box(w * .3, .05, h + .28, .07, .07, .3), 'dark')] + [(box(x * w, -.205, y * h, .07, .02, .1), 'accent') for x in (-.25, .25) for y in (.35, .75) if R.random() < .75])
def light(): return mesh('light', [(cone(0, 0, 0, .16, .09, 1.5, 12), 'plain'), (cone(0, 0, 1.5, .14, .14, .05, 12), 'dark'), (cone(0, 0, 1.55, .08, .08, .16, 10), 'accent'), (cone(0, 0, 1.71, .12, .01, .14, 10), 'dark')])
def ship(): return mesh('ship', [(box(0, 0, .09, .9, .2, .16), 'dark')] + [(cone(x, 0, .1, .018, .008, h, 5), 'dark') for x, h in ((-.28, .8), (.02, 1.05), (.3, .75))] + [(box(x, .01, y, w, .012, .2), 'plain') for x, y, w in ((-.28, .6, .24), (.02, .75, .3), (.02, .48, .34), (.3, .55, .22))])
def stone(m='accent'): return mesh('stone', [(lambda t, h=U(.5, .95), q=U(-.16, .16): bmesh.ops.create_cone(t, cap_ends=True, segments=5, radius1=U(.12, .17), radius2=U(.07, .12), depth=h, matrix=T(0, 0, h * .46, sy=.6, ry=q, rz=U(0, 3))), m)])
def henge(m='accent'):
    p = []
    for i in range(9):
        t = i / 9 * 6.283; h = U(.55, .75) if i % 4 else U(.25, .5); p.append((box(math.cos(t) * .8, math.sin(t) * .5, h / 2, .17, .13, h, rz=t), m))
    return mesh('henge', p + [(box(.0, -.5, .74, .62, .15, .1), m)])
def rock(m='plain'): return mesh('rock', [(ball(0, 0, .1, .35, 1, sz=U(.5, .9), sx=U(.8, 1.3), rz=U(0, 3)), m)])
def stack(): return mesh('stack', [(cone(0, 0, -.1, U(.3, .4), U(.14, .22), U(.9, 1.5), 7), 'plain'), (cone(.35, 0, -.1, .2, .1, U(.3, .6), 6), 'plain')])
def fire(): return mesh('fire', [(cone(U(-.1, .1), 0, 0, U(.06, .1), .005, U(.25, .5), 6, ry=U(-.2, .2)), 'accent') for _ in range(4)])

links = 0; spot = periodic(NX, NY, 17); wetland = (g2 if land in ('storm', 'glowmarsh', 'harbor') else acc if land in ('shore', 'marsh', 'fens') else np.zeros_like(z)) > .5
def scatter(make, kinds, count, size, where=None, lo=.08, hi=.95, big=.35, spin=True, sink=.05):
    """count copies of a few variants, each of `size` metres (give or take `big`), where the mask allows"""
    global links
    ks = [make() for _ in range(kinds)]; made = tries = 0; ok = ~wetland if where is None else where
    while made < count and tries < count * 60:
        tries += 1; i, j = rng.randint(NX), rng.randint(int(NY * lo), int(NY * hi))
        if not ok[i, j]: continue
        s = size * rng.uniform(1 - big, 1 + big); k = ks[rng.randint(kinds)]; r = rng.uniform(0, 6.28) if spin else rng.uniform(-.25, .25); made += 1
        for dx in (-SPAN, 0, SPAN):
            if -4 < xs[i] + dx < SPAN + 4:
                o = bpy.data.objects.new('p', k); o.location = (xs[i] + dx, ys[j], z[i, j] - sink * s); o.scale = (s, s, s); o.rotation_euler = (0, 0, r); sc.collection.objects.link(o); links += 1
L = layer; grove = (spot > .5) & ~wetland; high = z > TALL * .16
K = lambda *v: v[L]
if land == 'shore': scatter(tree, 4, K(900, 420, 60), K(.55, .8, .9), (z > (.9 if L < 2 else .5)) & (spot > .45)); scatter(reeds, 4, K(0, 60, 700), 1.0); L == 1 and scatter(stack, 4, 9, 1.5, wetland, .3, .9)
if land == 'badlands': scatter(rock, 5, K(60, 160, 160), K(.8, .8, .7)); scatter(tree, 3, K(0, 90, 70), .4, z < TALL * .25); L and scatter(stack, 4, K(0, 7, 4), K(1, 2.3, 1.7), z < TALL * .3, .3, .8)
if land == 'marsh': scatter(willow, 5, K(2200, 620, 190), K(.75, 1.25, 1.5), (spot > .42) & ~wetland); scatter(reeds, 5, K(0, 700, 900), K(1, 1.0, 1.1), ~wetland & (z < TALL * .14))
if land == 'ruins':
    scatter(tree, 5, K(2600, 900, 260), K(.6, .95, 1.1), grove); scatter(lambda: temple('accent'), 2, K(3, 4, 3), K(2.1, 2.3, 2.0), ~wetland & (z > TALL * K(.25, .2, .12)), .35, .8, .15, False); scatter(lambda: arches('accent'), 1, K(2, 2, 1), K(2.8, 2.4, 2.0), high, .45, .8, .1, False)
    scatter(lambda: mesh('c', column(U(.4, 1), 'accent')), 5, K(0, 24, 22), K(1, 1.7, 1.5), None, .2, .8, .3)
if land == 'glass': scatter(crystal, 6, K(26, 26, 20), K(2.6, 2.2, 1.5)); scatter(rock, 4, K(0, 60, 60), .5)
if land == 'crag': scatter(pine, 4, K(2600, 1500, 620), K(.7, 1.1, 1.35), (z < TALL * K(.42, .36, .4)) & (spot > .38))
if land == 'storm': scatter(rock, 5, K(40, 120, 120), K(.9, .8, .7)); L and scatter(stack, 5, K(0, 14, 9), K(1, 2.0, 1.5), wetland, .15, .9)
if land == 'amethyst': scatter(crystal, 7, K(40, 46, 34), K(1.9, 1.6, 1.3)); scatter(rock, 4, K(40, 100, 90), .7)
if land == 'glowmarsh': scatter(mush, 7, K(60, 75, 44), K(2.0, 1.9, 1.6)); scatter(lambda: reeds('plain'), 4, K(0, 400, 600), 1.0); scatter(rock, 4, K(0, 50, 50), .6)
if land == 'pyre': scatter(lambda: keep('plain', 'accent'), 4, K(9, 8, 4), K(1.7, 2.0, 1.8), ~wetland & (acc < .1), .25, .8, .3, False); scatter(lambda: mesh('c', column(U(.3, 1), 'plain')), 5, K(30, 40, 26), K(1.1, 1.4, 1.4)); scatter(dead, 5, K(60, 90, 50), K(1, 1.3, 1.5)); scatter(fire, 4, K(26, 26, 12), K(.9, .9, .8))
if land == 'harbor':
    low = ~wetland & (z < TALL * .33); scatter(house, 8, K(150, 130, 46), K(1.0, 1.25, 1.35), low, .05, .9, .2, False, .12); scatter(rock, 4, K(50, 60, 30), .6, ~wetland); scatter(light, 1, K(2, 1, 1), K(2.2, 2.4, 2.2), low, .2, .7, .05, False); scatter(ship, 3, K(8, 8, 5), K(1.8, 1.9, 1.7), wetland, .15, .8, .2, False)
if land == 'fens': scatter(dead, 7, K(700, 330, 120), K(1.2, 1.9, 2.2), (spot > .36) & ~wetland); scatter(reeds, 6, K(300, 900, 1000), K(.8, 1.0, 1.2)); scatter(willow, 4, K(700, 130, 20), K(.7, 1.1, 1.3), grove)
if land == 'barrows': scatter(stone, 8, K(60, 70, 44), K(1.3, 1.4, 1.3)); scatter(henge, 2, K(3, 3, 1), K(2.0, 2.0, 1.6), high, .3, .8, .15); scatter(dead, 5, K(60, 50, 22), K(1.1, 1.5, 1.7))
if land == 'ember': scatter(tree, 6, K(3800, 1700, 520), K(.62, 1.05, 1.3), (spot > .36)); scatter(dead, 4, K(0, 90, 50), 1.4)

cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = SPAN; co_ = bpy.data.objects.new('c', cam); sc.collection.objects.link(co_); sc.camera = co_
tilt = math.radians(5); co_.location = (SPAN / 2, -60, TALL / 2 + 60 * math.tan(tilt)); co_.rotation_euler = (math.pi / 2 - tilt, 0, 0); cam.clip_end = 400
r = sc.render; r.resolution_x = W; r.resolution_y = H; r.pixel_aspect_x = (SPAN / W) / (TALL / H); r.pixel_aspect_y = 1.0
sun = bpy.data.lights.new('s', 'SUN'); sun.energy = 3.0; sun.angle = .05; so = bpy.data.objects.new('s', sun); so.rotation_euler = (math.radians(50), 0, math.radians(-62)); sc.collection.objects.link(so)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .42
r.engine = 'CYCLES'; sc.cycles.device = 'CPU'; r.threads_mode = 'FIXED'; r.threads = 8; sc.cycles.samples = 40; sc.cycles.use_denoising = True; r.film_transparent = True; sc.view_settings.view_transform = 'Standard'
r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; sc.cycles.max_bounces = 2
r.filepath = out + '.lit.png'; bpy.ops.render.render(write_still=True)
sc.view_settings.view_transform = 'Raw'
for k, m in M.items():
    nt = m.node_tree; e = nt.nodes.new('ShaderNodeEmission'); nt.links.new(e.outputs[0], nt.nodes['Material Output'].inputs[0])
    if k == 'land': an = nt.nodes.new('ShaderNodeAttribute'); an.attribute_name = 'ident'; nt.links.new(an.outputs['Color'], e.inputs[0])
    else: e.inputs[0].default_value = (*m['id'], 1)
sc.cycles.samples = 12; sc.cycles.use_denoising = False; r.filepath = out + '.id.png'; bpy.ops.render.render(write_still=True)
print('made', land, layer, links)
