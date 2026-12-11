"""Morwenna's built parts (free, no generator; portrait_morwenna.jpg): the floating crown of thorns, the dark star orb and the
black feather cloth of her skirt.
    python morw_parts.py -- OUT_DIR      -> morw_crown.glb, morw_orb.glb, morw_skirt_swatch.png
Models are upright in metres (glTF: y up); accessory_attach.py sizes and places them."""
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]); os.makedirs(OUT, exist_ok=True); random.seed(7); rng = np.random.default_rng(7)


def noise(n, cells):   # tileable value noise 0..1
    g = rng.random((cells, cells)); t = np.arange(n) * cells / n; i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f)
    a = lambda y, x: g[np.ix_(y % cells, x % cells)]
    fx = f[None]; fy = f[:, None]
    return (a(i, i) * (1 - fx) + a(i, i + 1) * fx) * (1 - fy) + (a(i + 1, i) * (1 - fx) + a(i + 1, i + 1) * fx) * fy


def save(bm, name, img):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    f = os.path.join(OUT, name + "_tex.png"); img.save(f); m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f)
    nt.links.new(t.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"]); me.materials.append(m)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), use_selection=True, export_format="GLB"); os.remove(f)
    print(f"[morw] {name}: {sum(len(p.vertices) - 2 for p in me.polygons)} tris")


def tube(bm, uvl, pts, rad, sides, closed):
    """A round tube through pts (closed ring or a spike running to a point)."""
    n = len(pts); rings = []
    for i, p in enumerate(pts):
        d = (pts[(i + 1) % n] - pts[i - 1]) if closed else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        d.normalize(); a = d.cross(Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))).normalized(); b = d.cross(a)
        rings.append([bm.verts.new(p + (a * math.cos(q) + b * math.sin(q)) * rad[i]) for q in [2 * math.pi * k / sides for k in range(sides)]])
    for i in range(n if closed else n - 1):
        r0, r1 = rings[i], rings[(i + 1) % n]
        for k in range(sides):
            f = bm.faces.new([r0[k], r0[(k + 1) % sides], r1[(k + 1) % sides], r1[k]])
            for l, (u, v) in zip(f.loops, ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1))): l[uvl].uv = (0.05 + 0.9 * u / sides, 0.02 + 0.96 * v / n)
    if not closed:
        for r, u in ((rings[0][::-1], 0.1), (rings[-1], 0.9)):
            f = bm.faces.new(r)
            for l in f.loops: l[uvl].uv = (u, 0.5)


bpy.ops.wm.read_factory_settings(use_empty=True)
# --- crown: three thorn stems wound round each other in a level ring, thorns out, up and down
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); R, N = 0.150, 54
def stem(s, t): q = 2 * math.pi * t * 5 + s * 2 * math.pi / 3; r = R + 0.017 * math.cos(q); return Vector((r * math.cos(2 * math.pi * t), r * math.sin(2 * math.pi * t), 0.017 * math.sin(q)))
for s in range(3): tube(bm, uvl, [stem(s, i / N) for i in range(N)], [0.0085 + 0.0022 * math.sin(i * 2.1 + s) for i in range(N)], 6, True)
for k in range(30):
    t = (k + random.uniform(-0.25, 0.25)) / 30; p = stem(k % 3, t); o = Vector((math.cos(2 * math.pi * t), math.sin(2 * math.pi * t), 0))
    big = k % 3 == 0; L = random.uniform(0.060, 0.080) if big else random.uniform(0.026, 0.042)
    d = (o * random.uniform(0.7, 1.0) + Vector((0, 0, random.uniform(0.5, 1.0) if k % 4 else -0.5)) + Vector((-o.y, o.x, 0)) * random.uniform(-0.5, 0.5)).normalized()
    b = d + Vector((0, 0, 0.25)); r = 0.0085 if big else 0.006
    tube(bm, uvl, [p - d * 0.004, p + d * L * 0.45, p + (d * 0.7 + b * 0.3).normalized() * L], [r, r * 0.55, 0.0006], 5, False)
n = noise(256, 6) * 0.5 + noise(256, 24) * 0.5; c = np.array([20, 16, 26]) + n[..., None] * np.array([34, 28, 46]); save(bm, "morw_crown", Image.fromarray(c.clip(0, 255).astype("uint8")))
# --- orb: black glass, a violet nebula turning round it, small stars
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); U, V = 24, 14
P = lambda i, j: Vector((math.sin(math.pi * i / V) * math.cos(2 * math.pi * j / U), math.sin(math.pi * i / V) * math.sin(2 * math.pi * j / U), math.cos(math.pi * i / V))) * 0.5
top, bot = bm.verts.new(P(0, 0)), bm.verts.new(P(V, 0)); G = {(i, j): bm.verts.new(P(i, j)) for i in range(1, V) for j in range(U)}
g = lambda i, j: top if i == 0 else bot if i == V else G[(i, j % U)]
for i in range(V):
    for j in range(U):
        q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = [x for k, x in enumerate(q) if not (i == 0 and k == 3) and not (i == V - 1 and k == 2)]
        f = bm.faces.new([g(*x) for x in q])
        for l, (a_, b_) in zip(f.loops, q): l[uvl].uv = (0.01 + 0.98 * (b_ / U), 0.01 + 0.98 * (1 - a_ / V))
T = 512; y, x = np.mgrid[0:T, 0:T] / T; w = noise(T, 4) * 0.6 + noise(T, 8) * 0.3 + noise(T, 16) * 0.1
band = np.clip(np.sin((y * 1.5 + x) * 2 * math.pi * 2 + w * 9) * 0.5 + 0.5, 0, 1) ** 4 * np.clip(w * 1.7 - 0.25, 0, 1)
c = np.array([14, 9, 30]) + band[..., None] * np.array([150, 70, 235]) + (w[..., None] ** 3) * np.array([24, 14, 60]); im = Image.fromarray(c.clip(0, 255).astype("uint8")); d = ImageDraw.Draw(im)
for _ in range(70):
    a_, b_, r = random.random() * T, (0.12 + 0.76 * random.random()) * T, random.choice((1, 1, 2)); d.ellipse((a_ - r, b_ - r, a_ + r, b_ + r), fill=(226, 205, 255))
save(bm, "morw_orb", im)
# --- cloth: rows of long black leaf feathers hanging over each other, violet light on their edges
W, H = 682, 1024; im = Image.new("RGB", (W, H), (15, 11, 22))
for row in range(5, -2, -1):   # bottom row first: each feather lies over the ones below it
    for k in range(-1, 8):
        w_ = W / 6; x0 = (k + (0.5 if row % 2 else 0)) * w_; y0 = row * 190 - 150 + random.uniform(-25, 25); L = 400; s = random.uniform(0.9, 1.12); base = np.array([21, 18, 27]) * s
        for dx in (-W, 0, W):   # tiles left to right
            X = x0 + dx; shape = lambda g_: [(X + w_ / 2 + sg * (w_ * 0.60 - g_) * (1 - max(t - 0.45, 0) ** 2 / 0.3025), y0 + t * (L - g_)) for sg, ts in ((-1, np.linspace(0, 1, 14)), (1, np.linspace(1, 0, 14))) for t in ts]
            lay = Image.new("L", (W, H), 0); ImageDraw.Draw(lay).polygon(shape(0), fill=255); lay = lay.filter(ImageFilter.GaussianBlur(0.8)); im.paste(tuple(int(v) for v in base * 1.9 + np.array([2, 0, 9])), (0, 0), lay)
            lay = Image.new("L", (W, H), 0); ImageDraw.Draw(lay).polygon(shape(7), fill=255); lay = lay.filter(ImageFilter.GaussianBlur(4)); im.paste(tuple(int(v) for v in base), (0, 0), lay)
            ImageDraw.Draw(im).line([(X + w_ / 2, y0 + 60), (X + w_ / 2, y0 + L - 14)], fill=tuple(int(v) for v in base * 1.5), width=2)
n = noise(1024, 60)[:H, :W]; a = np.asarray(im).astype(float) * (0.88 + 0.24 * n[..., None]); Image.fromarray(a.clip(0, 255).astype("uint8")).save(os.path.join(OUT, "morw_skirt_swatch.png"))
