"""Obrecht's built parts (free, no generator; portrait_obrecht.jpg): the brick chimney with its coals and flames, and the long iron poker.
    python obr_parts.py -- OUT_DIR      -> obr_chimney.glb, obr_poker.glb
Upright, metres, z up in Blender; accessory_attach.py places them. What burns is found by colour afterwards (obr_tone.py glow)."""
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]); os.makedirs(OUT, exist_ok=True); random.seed(5); rng = np.random.default_rng(5)
bpy.ops.wm.read_factory_settings(use_empty=True)


def save(bm, name, img, smooth):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    f = os.path.join(OUT, name + "_tex.png"); img.save(f); m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f)
    nt.links.new(t.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"]); me.materials.append(m)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), use_selection=True, export_format="GLB"); os.remove(f)
    print(f"[obr] {name}: {sum(len(p.vertices) - 2 for p in me.polygons)} tris")


def quad(bm, uvl, vs, uv):
    f = bm.faces.new(vs)
    for l, q in zip(f.loops, uv): l[uvl].uv = q


# --- chimney: 11 brick courses, each a closed block a little off the one below, the top two wider; a hollow mouth with coals and flames
T = 1024; im = Image.new("RGB", (T, T), (34, 24, 20)); d = ImageDraw.Draw(im); W = int(T * 0.60); rows = 8; rh = T / rows
for r in range(rows):
    n = 3; bw = W / n
    for k in range(-1, n + 1):
        x0 = (k + (0.5 if r % 2 else 0)) * bw; s = random.uniform(0.78, 1.18); c = np.array([128, 78, 54]) * s + np.array([random.uniform(-8, 8), 0, 0])
        box = (max(0, x0 + 6), r * rh + 5, min(W - 1, x0 + bw - 6), (r + 1) * rh - 5)
        if box[2] > box[0] + 4: d.rounded_rectangle(box, 7, fill=tuple(int(v) for v in c)); d.line((box[0] + 6, box[1] + 3, box[2] - 6, box[1] + 3), fill=tuple(int(v) for v in np.clip(c * 1.3, 0, 255)), width=3)
a = np.asarray(im.filter(ImageFilter.GaussianBlur(1.2))).astype(float); a *= (0.86 + 0.28 * rng.random((T // 8, T // 8)).repeat(8, 0).repeat(8, 1))[..., None]
yy, xx = np.mgrid[0:T, 0:T] / T
hot = np.clip(1 - np.hypot((xx - 0.71) / 0.09, (yy - 0.5) / 0.5), 0, 1); spot = rng.random((32, 32)).repeat(32, 0).repeat(32, 1)          # coals, x 0.62 .. 0.80
coal = np.array([60, 16, 6]) + (spot * (0.4 + hot))[..., None] * np.array([215, 120, 30]); a = np.where((xx > 0.61)[..., None] & (xx < 0.81)[..., None], coal, a)
v = 1 - yy; stops = [(0, (255, 226, 120)), (0.35, (255, 176, 48)), (0.7, (250, 112, 20)), (1, (206, 52, 8))]                               # flames, x 0.82 .. 1
fl = np.stack([np.interp(v, [s[0] for s in stops], [s[1][i] for s in stops]) for i in range(3)], -1); a = np.where((xx >= 0.81)[..., None], fl, a)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); H, N = 0.62, 6; h = H / N
for i in range(N):
    w = 0.160 - 0.036 * i / N if i < N - 1 else 0.162; dx, dy = random.uniform(-0.006, 0.006), random.uniform(-0.006, 0.006); z0, z1 = i * h, (i + 1) * h - (0.004 if i < N - 1 else 0); b_ = 0.008
    ring = lambda w_, z: [bm.verts.new((dx + sx * w_, dy + sy * w_, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    rs = [ring(w - b_, z0), ring(w, z0 + b_), ring(w, z1 - b_), ring(w - b_, z1)]; v0, v1 = i / rows, (i + 1) / rows
    for (ra, va), (rb, vb) in zip(zip(rs, (v0, v0 + .01, v1 - .01, v1)), list(zip(rs, (v0, v0 + .01, v1 - .01, v1)))[1:]):
        for k in range(4): quad(bm, uvl, [ra[k], ra[(k + 1) % 4], rb[(k + 1) % 4], rb[k]], [(0.005 + 0.59 * ((k % 2) / 2), va), (0.005 + 0.59 * ((k % 2) + 1) / 2, va), (0.005 + 0.59 * ((k % 2) + 1) / 2, vb), (0.005 + 0.59 * (k % 2) / 2, vb)])
    quad(bm, uvl, rs[0][::-1], [(0.01, 0.0), (0.29, 0.0), (0.29, 0.25), (0.01, 0.25)])
    if i < N - 1: quad(bm, uvl, rs[3], [(0.1, 0.02), (0.2, 0.02), (0.2, 0.03), (0.1, 0.03)]); continue
    lip = ring(0.112, z1); pit = ring(0.104, z1 - 0.035)
    for k in range(4):
        quad(bm, uvl, [rs[3][k], rs[3][(k + 1) % 4], lip[(k + 1) % 4], lip[k]], [(0.02, 0.21), (0.28, 0.21), (0.26, 0.25), (0.04, 0.25)])
        quad(bm, uvl, [lip[k], lip[(k + 1) % 4], pit[(k + 1) % 4], pit[k]], [(0.02, 0.21), (0.28, 0.21), (0.26, 0.25), (0.04, 0.25)])
    quad(bm, uvl, pit, [(0.63, 0.1), (0.79, 0.1), (0.79, 0.9), (0.63, 0.9)])
for x, y, r, L, lean in ((0, 0, 0.062, 0.30, 0.05), (-0.055, 0.03, 0.044, 0.20, -0.03), (0.058, -0.02, 0.046, 0.22, 0.07), (0.01, -0.058, 0.040, 0.15, 0.02), (-0.03, -0.05, 0.034, 0.12, -0.05), (0.035, 0.055, 0.038, 0.17, 0.06)):
    S, K = 7, 6; prev = None   # a tongue: wide near the foot, drawn to a point, bending to one side
    for j in range(K):
        t = j / K; rr = r * (0.75 + 1.1 * t) * (1 - t) ** 0.8 + 0.001; c = Vector((x + lean * t * t * 1.4 + 0.012 * math.sin(6 * t + x * 40), y + 0.012 * math.cos(5 * t + y * 50), H - 0.034 + L * t))
        cur = [bm.verts.new(c + Vector((math.cos(2 * math.pi * k / S + t), math.sin(2 * math.pi * k / S + t), 0)) * rr) for k in range(S)]
        if prev:
            for k in range(S): quad(bm, uvl, [prev[k], prev[(k + 1) % S], cur[(k + 1) % S], cur[k]], [(0.84, pt), (0.98, pt), (0.98, t), (0.84, t)])
        else: quad(bm, uvl, cur[::-1], [(0.9, 0.02)] * S)
        prev, pt = cur, t
    tip = bm.verts.new(Vector((x + lean * 1.5, y, H - 0.034 + L)))
    for k in range(S): quad(bm, uvl, [prev[k], prev[(k + 1) % S], tip], [(0.84, pt), (0.98, pt), (0.91, 0.99)])
save(bm, "obr_chimney", Image.fromarray(a.clip(0, 255).astype("uint8")), False)

# --- poker: a long dark iron rod, a ring at the handle end, a point and a side hook at the other
def tube(pts, rad, sides=8):
    rings = []
    for i, p in enumerate(pts):
        q = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); u = q.cross(Vector((0, 1, 0)) if abs(q.y) < 0.9 else Vector((1, 0, 0))).normalized(); w = q.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)) * rad[i]) for k in range(sides)])
    for i in range(len(pts) - 1):
        for k in range(sides): quad(bm, uvl, [rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]], [(k / sides, pts[i].z % 1), ((k + 1) / sides, pts[i].z % 1), ((k + 1) / sides, pts[i + 1].z % 1), (k / sides, pts[i + 1].z % 1)])
    for r, rev in ((rings[0], True), (rings[-1], False)): quad(bm, uvl, r[::-1] if rev else r, [(0.5, 0.5)] * sides)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); V = Vector
tube([V((0, 0, z)) for z in np.linspace(0.07, 1.36, 14)] + [V((0, 0, 1.43)), V((0, 0, 1.50))], [0.027] * 14 + [0.023, 0.002])
tube([V((0.045 * math.sin(t), 0, 0.035 - 0.045 * math.cos(t))) for t in np.linspace(0.15, 2 * math.pi - 0.15, 14)], [0.015] * 14, 6)
tube([V((0, 0, 1.24)), V((0.035, 0, 1.275)), V((0.075, 0, 1.31)), V((0.10, 0, 1.355)), V((0.098, 0, 1.41)), V((0.075, 0, 1.45))], [0.022, 0.022, 0.021, 0.018, 0.013, 0.002], 7)
g = rng.random((64, 64)).repeat(4, 0).repeat(4, 1); x = np.linspace(0, 1, 256)[None].repeat(256, 0)
c = np.array([50, 44, 44]) * (0.75 + 0.5 * g[..., None]) + np.clip(np.cos((x - 0.3) * 2 * math.pi), 0, 1)[..., None] ** 3 * np.array([46, 42, 42])
save(bm, "obr_poker", Image.fromarray(c.clip(0, 255).astype("uint8")), True)
