"""Clemence's sword and lens shield, modelled from her card (free, no generator). 2026-12-22, hero-solids lane.

    blender -b --python clemence_parts.py -- OUT_DIR [--render CARD.jpg]

Writes OUT_DIR/clemence_sword.glb (point up +Z, flat of the blade to the front, origin in the middle of the grip) and
OUT_DIR/clemence_shield.glb (front to -Y, origin at the disc's centre), in metres.
The shield holds TWO meshes: `shield_solid` (rim, boss, hand grip; material `clemence_metal`) and `shield_lens` (a single
sheet, material `SB_Glass`), so the glass shader can be given to the lens alone. Both solids share clemence_metal.png.
"""
import bpy, sys, os, math
import numpy as np
A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]; os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

# ---------- one small painted texture: a strip per surface, u along the length or round, v across the profile ----------
T = 1024; rng = np.random.default_rng(5)
RECT = dict(blade=(0, .0, .5, .25), gold=(0, .25, 1, .5), grip=(.5, 0, .75, .25), bronze=(.75, 0, 1, .25), rim=(0, .5, 1, .75), dark=(0, .75, .25, 1))
def noise(h, w, s):
    n = rng.standard_normal((h, w)); f = np.fft.rfft2(n); y = np.fft.fftfreq(h)[:, None]; x = np.fft.rfftfreq(w)[None]
    n = np.fft.irfft2(f * np.exp(-2 * (np.pi * s) ** 2 * (x * x + y * y)), (h, w)); return n / n.std()
img = np.zeros((T, T, 3)); lerp = lambda a, b, t: np.array(a)[None, None] * (1 - t[..., None]) + np.array(b)[None, None] * t[..., None]
def strip(name, fn):
    x0, y0, x1, y1 = [int(round(q * T)) for q in RECT[name]]; h, w = y1 - y0, x1 - x0
    v, u = np.mgrid[0:h, 0:w]; img[y0:y1, x0:x1] = fn(u / (w - 1), v / (h - 1), h, w)
def blade(u, v, h, w):     # v: once round the section (edge, ridge, edge, ridge); u: guard to tip
    k = np.abs(((v * 2) % 1) - .5) * 2                      # 1 at the edges, 0 on the ridge
    c = lerp((172, 160, 136), (232, 224, 204), np.clip(k * .75 + .05 * noise(h, w, 14), 0, 1))
    c = c * (1 - .50 * np.exp(-((k - .20) / .05) ** 2))[..., None]                     # the dark line beside the raised spine
    return c + (np.clip((k - .86) / .14, 0, 1) * 38)[..., None] + 1.5 * noise(h, w, 1.2)[..., None]
def gold(u, v, h, w):
    c = lerp((134, 88, 30), (222, 170, 78), np.clip(.55 + .16 * noise(h, w, 9) + .10 * noise(h, w, 2.5), 0, 1))
    return c * (.80 + .35 * np.sin(np.pi * np.clip(v, 0, 1)) ** .7)[..., None]
def rim(u, v, h, w):       # v runs across the rim's face from the outside in; two worn edges and the groove between them
    c = lerp((126, 82, 28), (216, 164, 74), np.clip(.55 + .15 * noise(h, w, 10) + .08 * noise(h, w, 2), 0, 1))
    for p, s, g in ((.22, .03, 60), (.52, .03, 44), (.74, .025, 40)): c = c + (g * np.exp(-((v - p) / s) ** 2))[..., None]
    return c * (1 - .55 * np.exp(-((v - .62) / .035) ** 2))[..., None]
def grip(u, v, h, w):
    k = np.abs(((u * 9 + v) % 1) - .5) * 2
    return lerp((46, 27, 18), (104, 64, 40), np.clip(k * .8 + .15 * noise(h, w, 3), 0, 1))
def bronze(u, v, h, w):
    return lerp((98, 48, 20), (176, 102, 48), np.clip(.35 + .45 * (1 - v) + .16 * noise(h, w, 12) + .06 * noise(h, w, 2), 0, 1))
for n, f in (("blade", blade), ("gold", gold), ("rim", rim), ("grip", grip), ("bronze", bronze), ("dark", lambda u, v, h, w: lerp((52, 36, 24), (74, 52, 34), np.clip(.5 + .2 * noise(h, w, 5), 0, 1)))): strip(n, f)
im = bpy.data.images.new("clemence_metal", T, T); px = np.ones((T, T, 4), np.float32); px[..., :3] = np.clip(img, 0, 255) / 255; im.pixels.foreach_set(px.ravel())
im.filepath_raw = os.path.join(OUT, "clemence_metal.png"); im.file_format = "PNG"; im.save()

def material(name, glass=False):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    if glass:
        b.inputs["Base Color"].default_value = (.80, .92, .95, 1); b.inputs["Roughness"].default_value = .05; b.inputs["Alpha"].default_value = .16; m.surface_render_method = "BLENDED"
    else:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"]); b.inputs["Metallic"].default_value = .55; b.inputs["Roughness"].default_value = .38
    return m
METAL, GLASS = material("clemence_metal"), material("SB_Glass", True)

class Part:
    def __init__(s): s.V, s.F, s.U, s.smooth = [], [], [], []
    def grid(s, P, rect, smooth=True, flip=False, swap=False):
        """P[i][j]: a sheet of points; i runs along the strip's v, j along its u (swap: the other way round)"""
        x0, y0, x1, y1 = rect; n, m = len(P), len(P[0]); b = len(s.V); e = 2 / T; s.V += [tuple(q) for r in P for q in r]
        uv = lambda i, j: (lambda a, c: (x0 + e + (x1 - x0 - 2 * e) * a, y0 + e + (y1 - y0 - 2 * e) * c))(*((i / (n - 1), j / (m - 1)) if swap else (j / (m - 1), i / (n - 1))))
        for i in range(n - 1):
            for j in range(m - 1):
                q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]; q = q[::-1] if flip else q
                f = []; [f.append(k) for k in q if s.V[b + k[0] * m + k[1]] not in [s.V[b + g[0] * m + g[1]] for g in f]]
                if len(f) > 2: s.F.append([b + k[0] * m + k[1] for k in f]); s.U.append([uv(*k) for k in f]); s.smooth.append(smooth)
    def lathe(s, prof, rect, seg, axis="z", at=(0, 0, 0), **k):
        """prof: (radius, height along the axis)"""
        P = []
        for r, h in prof:
            row = []
            for j in range(seg + 1):
                a = 2 * math.pi * (j % seg) / seg; x, y = r * math.cos(a), r * math.sin(a)
                p = (x, y, h) if axis == "z" else (x, h, -y); row.append(tuple(round(p[c] + at[c], 5) for c in range(3)))
            P.append(row)
        s.grid(P, rect, **k)
    def build(s, name, mat):
        me = bpy.data.meshes.new(name); me.from_pydata(s.V, [], s.F); l = me.uv_layers.new(name="UVMap")
        for p, u, sm in zip(me.polygons, s.U, s.smooth):
            p.use_smooth = sm
            for li, q in zip(p.loop_indices, u): l.data[li].uv = q
        me.materials.append(mat); me.validate(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
        import bmesh; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(38): e.smooth = False
        opened = sum(1 for e in bm.edges if len(e.link_faces) != 2); bm.to_mesh(me); bm.free(); me.calc_loop_triangles()
        d = [max(v.co[c] for v in me.vertices) - min(v.co[c] for v in me.vertices) for c in range(3)]
        print(f"[parts] {name}: {len(me.loop_triangles)} tris, {opened} open edges, size {d[0]:.3f} x {d[1]:.3f} x {d[2]:.3f} m"); return o

# ---------- sword: 0.73 m, a broad blade with a raised spine ----------
sw = Part(); z0 = .083
B = [(0, .0300, .0062), (.10, .0300, .0060), (.24, .0310, .0056), (.36, .0300, .0050), (.43, .0262, .0044), (.475, .0190, .0036), (.505, .0100, .0026), (.525, .0, .0)]
P = []
for z, w, t in B:
    w *= 1.22; r = w * .13; P.append([(-w, 0, z0 + z), (-r, -t, z0 + z), (r, -t, z0 + z), (w, 0, z0 + z), (r, t, z0 + z), (-r, t, z0 + z), (-w, 0, z0 + z)])
P.insert(0, [(0, 0, z0)] * 7); sw.grid(P, RECT["blade"], smooth=False, swap=True)
G = [(-.088, .0, .0), (-.088, .0165, .0075), (-.076, .0150, .0085), (-.055, .0095, .0085), (-.030, .0105, .0095), (-.012, .0190, .0130), (.012, .0190, .0130), (.030, .0105, .0095), (.055, .0095, .0085), (.076, .0150, .0085), (.088, .0165, .0075), (.088, 0, 0)]
P = []
for x, h, d in G:
    c = .35; zc = z0 - .004 + .10 * abs(x) * (abs(x) > .05)
    P.append([(x, y * d, zc + q * h) for y, q in ((-1, -1 + c), (-1, 1 - c), (-1 + c, 1), (1 - c, 1), (1, 1 - c), (1, -1 + c), (1 - c, -1), (-1 + c, -1), (-1, -1 + c))])
sw.grid(P, RECT["gold"], swap=True)
sw.lathe([(0, .068), (.0125, .068), (.0140, .02), (.0140, -.02), (.0120, -.058), (0, -.058)], RECT["grip"], 10)
for zc, r in ((.060, .0165), (-.034, .0162), (-.052, .0160)): sw.lathe([(.010, zc + .005), (r, zc + .003), (r, zc - .003), (.010, zc - .005), (.010, zc + .005)], RECT["gold"], 10)
sw.lathe([(0, -.054), (.0150, -.056), (.0215, -.066), (.0225, -.076), (.0175, -.088), (.0125, -.094), (.0135, -.099), (.0080, -.107), (0, -.109)], RECT["gold"], 12)
sword = sw.build("clemence_sword", METAL)

# ---------- shield: 0.80 m across, stepped gold rim, bronze dome boss in a gold ring; front is -Y ----------
sh = Part(); SEG = 40; RL, BR = .352, .158
sh.lathe([(RL - .004, .016), (.386, .018), (.400, .006), (.398, -.010), (.384, -.022), (.372, -.022), (.367, -.015), (.358, -.015), (RL - .004, -.006), (RL - .004, .016)], RECT["rim"], SEG, "y")
dome = lambda r, d: -.004 - d * (1 - (r / RL) ** 2)      # the glass bulges toward the enemy
yb = dome(BR, .070)
sh.lathe([(BR - .012, yb + .012), (BR + .010, yb + .010), (BR + .012, yb - .004), (BR + .002, yb - .013), (BR - .012, yb - .012), (BR - .012, yb + .012)], RECT["gold"], 28, "y")
sh.lathe([(0, yb - .070), (.036, yb - .068), (.076, yb - .057), (.112, yb - .039), (.136, yb - .020), (BR - .011, yb - .004), (BR - .011, yb + .010), (0, yb + .010)], RECT["bronze"], 28, "y")
# the bar her fist holds: off-centre, from the boss ring to the rim, so fist and forearm show beside the boss as on the card
P = [[(x + .008 * math.cos(a), y + .008 * math.sin(a) * cy, z + .008 * math.sin(a) * cz) for a in [2 * math.pi * (k % 6) / 6 for k in range(7)]] for x, y, z, cy, cz in ((0, yb + .006, .150, .3, -1), (0, .066, .158, .7, -.7), (0, .086, .172, 1, 0), (0, .086, .245, 1, 0), (0, .060, .315, .7, .7), (0, .010, .358, .3, 1))]
P = [[tuple(np.mean(P[0][:6], 0))] * 7] + P + [[tuple(np.mean(P[-1][:6], 0))] * 7]; sh.grid(P, RECT["dark"], swap=True)
solid = sh.build("shield_solid", METAL)
ln = Part(); RI, RO = BR + .010, RL - .003; rr = [RI, .200, .240, .280, .318, RO]   # tucks about 1 mm into the boss ring and the rim
ln.lathe([(r, dome(r, .070)) for r in rr], (0, 0, 1, 1), SEG, "y")
lens = ln.build("shield_lens", GLASS)
for l in lens.data.loops: q = lens.data.vertices[l.vertex_index].co; lens.data.uv_layers[0].data[l.index].uv = (.5 + q.x / (2 * RL), .5 + q.z / (2 * RL))   # the glass map is a plain front view of the disc

def export(objs, name):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in objs]
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name), export_format="GLB", use_selection=True, export_image_format="AUTO")
export([sword], "clemence_sword.glb"); export([solid, lens], "clemence_shield.glb")

if "--render" in A:
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 1500, 900; sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.22, .16, .11, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.1
    from mathutils import Euler, Vector
    def dup(o, loc, rot): c = o.copy(); bpy.context.collection.objects.link(c); c.location = loc; c.rotation_euler = Euler([math.radians(a) for a in rot]); return c
    dup(sword, (-.92, 0, -.20), (0, 0, 0)); dup(sword, (-.70, 0, -.20), (0, 0, 60))
    for o in (solid, lens): dup(o, (-.12, 0, 0), (0, 0, 0)); dup(o, (.55, 0, 0), (0, 0, -52)); dup(o, (1.05, 0, 0), (0, 0, 150))
    bpy.ops.mesh.primitive_cylinder_add(radius=.035, depth=.5, location=(-.25, .12, -.12), rotation=(0, math.radians(40), 0))   # a stand-in arm behind the glass
    for o in (sword, solid, lens): o.hide_render = True
    for e, loc, c in ((60, (-1.5, -2, 2), (1, .9, .75)), (30, (2, -1.5, 1), (.8, .9, 1))):
        l = bpy.data.lights.new("l", "AREA"); l.energy = e; l.color = c; l.size = 1.2; lo = bpy.data.objects.new("l", l); lo.location = loc; lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(lo)
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = 2.65; co = bpy.data.objects.new("c", cam); co.location = (.15, -4, .55); co.rotation_euler = (Vector((.15, 0, .02)) - co.location).to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(co); sc.camera = co
    sc.render.filepath = os.path.join(OUT, "render.png"); bpy.ops.render.render(write_still=True)
