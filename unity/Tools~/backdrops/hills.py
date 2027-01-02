"""Renders one distant range of the painted backdrop as a strip that repeats sideways (Blender 4.2, Cycles on the CPU, fixed seed).
R = light on the land, G = how much of it is tree (the game gives trees and bare ground their own colour), A = the silhouette.
blender -b -P hills.py -- <style> <layer 0 far..2 near> <out.png>"""
import bpy, sys, math, random, mathutils
import numpy as np
style, layer, out = sys.argv[sys.argv.index('--') + 1:][:3]; layer = int(layer)
W, H = 2048, 512
SPAN = (110.0, 90.0, 70.0)[layer]; TALL = (15.0, 10.0, 7.0)[layer]                   # metres the strip covers, as Client/Scenery draws it
rng = np.random.RandomState(40 + layer); random.seed(7 + layer)
def periodic(n, nx, cells):                                                        # smooth noise, n across (wraps) by nx deep
    g = rng.rand(cells, max(2, int(cells * nx / n) + 3)); y = np.arange(n) / n * cells; x = np.arange(nx) / n * cells
    yi, xi = y.astype(int), x.astype(int); fy, fx = y - yi, x - xi; fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a, b = g[yi % cells][:, xi], g[(yi + 1) % cells][:, xi]; c, d = g[yi % cells][:, xi + 1], g[(yi + 1) % cells][:, xi + 1]
    return (a * (1 - fy[:, None]) + b * fy[:, None]) * (1 - fx) + (c * (1 - fy[:, None]) + d * fy[:, None]) * fx
NX, NY = 1100, 300; DEEP = SPAN * NY / NX
h = sum(periodic(NX, NY, c) * a for c, a in ((3, .5), (6, .27), (13, .13), (29, .05), (70, .018)))
if layer == 0:                                                                     # the far range: folded mountains
    rg = sum((1 - np.abs(periodic(NX, NY, c) * 2 - 1)) * a for c, a in ((4, .5), (9, .28), (21, .13), (47, .06), (110, .03)))
    h = h * .45 + rg ** 1.5 * .75
h = (h - h.min()) / (h.max() - h.min())
d = np.linspace(0, 1, NY)                                                          # 0 near the viewer: the land climbs away from us
z = (0.02 + h * (0.35 + 0.65 * d ** .8)) * np.clip(d * 5, 0, 1) * TALL * (0.86, 0.66, 0.56)[layer]
xs = np.arange(NX) / NX * SPAN; ys = d * DEEP
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def obj(name, v, f, mat):
    m = bpy.data.meshes.new(name); m.from_pydata(v, [], f); m.materials.append(mat); o = bpy.data.objects.new(name, m); sc.collection.objects.link(o); return o
def mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; return m
land, tree = mat('land'), mat('tree')
v = [(xs[i % NX] + SPAN * (i // NX), ys[j], z[i % NX, j]) for i in range(-60, NX + 61) for j in range(NY)]
n = NX + 121; f = [(i * NY + j, (i + 1) * NY + j, (i + 1) * NY + j + 1, i * NY + j + 1) for i in range(n - 1) for j in range(NY - 1)]
v = [(SPAN * (i / NX), ys[j], z[i % NX, j]) for i in range(-60, NX + 61) for j in range(NY)]
g = obj('land', v, f, land)
for p in g.data.polygons: p.use_smooth = layer > 0
def pine(k):
    vs, fs = [], []; R = random.Random(k); tiers = 6
    for t in range(tiers):
        r = (1 - t / tiers) * .34 + .03; z0 = .12 + t / tiers * .8; z1 = z0 + .3 * (1 - t / tiers * .4); b = len(vs); m = 9
        for i in range(m): a = i / m * 6.283 + t; q = r * R.uniform(.72, 1.12) * (1 if i % 2 else .78); vs.append((math.cos(a) * q, math.sin(a) * q, z0 - R.uniform(0, .06)))
        vs.append((0, 0, min(z1, 1.05))); fs += [(b + i, b + (i + 1) % m, b + m) for i in range(m)]
    return vs, fs
def oak(k):
    import bmesh
    R = random.Random(k); bm = bmesh.new()
    for c in range(6):
        t = bmesh.new(); bmesh.ops.create_icosphere(t, subdivisions=2, radius=R.uniform(.2, .32)); off = mathutils.Vector((R.uniform(-.26, .26), R.uniform(-.26, .26), R.uniform(.4, .72)))
        for w in t.verts: w.co = w.co * R.uniform(.86, 1.14) + off
        me = bpy.data.meshes.new('t'); t.to_mesh(me); bm.from_mesh(me); t.free()
    me = bpy.data.meshes.new('oak'); bm.to_mesh(me); r = [tuple(w.co) for w in me.vertices], [tuple(p.vertices) for p in me.polygons]; bm.free(); return r
kinds = []
for k in range(5):
    vs, fs = pine(k) if k < 3 else oak(k); m = bpy.data.meshes.new(f'tree{k}'); m.from_pydata(vs, [], fs); m.materials.append(tree); kinds.append(m)
size = (.62, 1.0, 1.25)[layer]; count = (7000, 5200, 2600)[layer] if style == 'forest' else (0, 500, 260)[layer]
grove = periodic(NX, NY, 17); steep = np.abs(np.gradient(z, axis=0)) + np.abs(np.gradient(z, axis=1)); made = 0; tries = 0
while made < count and tries < count * 30:
    tries += 1; i, j = rng.randint(NX), rng.randint(6, NY - 2)
    if grove[i, j] < (.42 if layer else .36) - .12 * (layer == 0): continue
    if layer == 0 and z[i, j] > TALL * .5 * rng.uniform(.8, 1.2): continue           # the tree line
    k = rng.randint(3) if layer == 0 or rng.rand() < .62 else 3 + rng.randint(2); s = size * rng.uniform(.65, 1.35) * (1.25 if k < 3 else 1.0); a = rng.uniform(0, 6.28); made += 1
    for dx in (-SPAN, 0, SPAN):
        x = xs[i] + dx
        if x < -3 or x > SPAN + 3: continue
        o = bpy.data.objects.new('t', kinds[k]); o.location = (x, ys[j], z[i, j] - .05 * s); o.scale = (s, s, s); o.rotation_euler = (0, 0, a); sc.collection.objects.link(o)
cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = SPAN; co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
tilt = math.radians(5); co.location = (SPAN / 2, -60, TALL / 2 + 60 * math.tan(tilt)); co.rotation_euler = (math.pi / 2 - tilt, 0, 0); cam.clip_end = 400
sc.render.resolution_x = W; sc.render.resolution_y = H; sc.render.pixel_aspect_x = (SPAN / W) / (TALL / H); sc.render.pixel_aspect_y = 1.0      # wide pixels (Blender clamps an aspect below 1)
sun = bpy.data.lights.new('s', 'SUN'); sun.energy = 3.0; sun.angle = .05; so = bpy.data.objects.new('s', sun); so.rotation_euler = (math.radians(50), 0, math.radians(-62)); sc.collection.objects.link(so)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .42
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 40; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.cycles.max_bounces = 2
for m, c in ((land, .62), (tree, .5)): m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (c, c, c, 1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 1
sc.render.filepath = out + '.lit.png'; bpy.ops.render.render(write_still=True)
for m, c in ((land, 0), (tree, 1)):
    nt = m.node_tree; e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (c, c, c, 1); nt.links.new(e.outputs[0], nt.nodes['Material Output'].inputs[0])
sc.cycles.samples = 12; sc.cycles.use_denoising = False; sc.render.filepath = out + '.id.png'; bpy.ops.render.render(write_still=True)
