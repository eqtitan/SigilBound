"""Azura's shoulder mantle with the star clasp (regen worker A, 2026-12-05), for accessory_attach's mantle socket.

Why: art review round 1 found the star cape only exists behind her. From the front she reads bare-shouldered (the v2
body is off-shoulder), with no gold border and no star clasp, which are the portrait's signature shapes (NOTICEABLE x2).
TRELLIS cannot make a mantle that fits her shoulders, so it is modelled: a midnight-blue capelet that wraps the shoulders
from the back-left round the front to the back-right (the back stays open for her hair and the cape's root), a short
stand-up collar, a gold border at the hem and both ends, and a gold six-point star clasp at the throat. Closed double
shell, 1.2 cm thick.

    blender -b --python mantle_azura.py -- OUT.glb
Blender space: z up, front -Y, the neck opening's top band at the origin (accessory_attach centres it on neck_01).
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from PIL import Image

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

# texture: v rows (glTF v down) cloth 0-.5, gold .5-.75, star gold .75-1
N = 512
img = np.zeros((N, N, 3), np.float32)
x = np.linspace(0, 1, N)[None, :]; y = np.linspace(0, 1, N)[:, None]
mid = np.array([0.075, 0.095, 0.20]); mid_hi = np.array([0.13, 0.16, 0.30])
img[:N // 2] = mid + (mid_hi - mid) * (0.5 + 0.5 * np.cos(x * 6 * math.pi))[..., None] * 0.35   # soft folds
# small embroidered six-point silver stars, the cape's style (round 2: 3 px crosses read as pixel damage)
from PIL import ImageDraw
sim = Image.new("L", (N, N // 2), 0); sd = ImageDraw.Draw(sim); rng = np.random.default_rng(7)
for gy in range(3):
    for gx in range(8):
        cx = (gx + 0.5 + 0.5 * (gy % 2)) * N / 8 + rng.uniform(-8, 8); cy = (gy + 0.5) * N / 6 + rng.uniform(-10, 10); r = rng.uniform(7, 10)
        sd.polygon([(cx + (r if k % 2 == 0 else r * 0.42) * math.cos(math.pi / 2 + k * math.pi / 6), cy + (r if k % 2 == 0 else r * 0.42) * math.sin(math.pi / 2 + k * math.pi / 6)) for k in range(12)], fill=255)
img[:N // 2][np.array(sim) > 0] = (0.80, 0.82, 0.88)
gold = np.array([0.78, 0.58, 0.20]); gold_hi = np.array([1.0, 0.84, 0.42])
img[N // 2:3 * N // 4] = gold + (gold_hi - gold) * (np.clip(1 - np.abs(x - 0.5) * 2, 0, 1) ** 2)[..., None]
img[3 * N // 4:] = gold_hi
tex = os.path.join(tempfile.gettempdir(), "azura_mantle_tex.png")
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)
CLOTH, GOLD, STAR = (0.0, 0.5), (0.5, 0.75), (0.75, 1.0)
def gv(region, u, t):
    v0, v1 = region; return (0.02 + 0.96 * u, 1 - (v0 + (0.04 + 0.92 * t) * (v1 - v0)))

bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")
def face(vs, uvs):
    f = bm.faces.new(vs)
    for l, uv in zip(f.loops, uvs):
        l[uvl].uv = uv
    return f

A0, A1, NA = math.radians(-150), math.radians(150), 40     # angle 0 = front (-Y), positive toward her left (+X)
NT = 9                                                      # rows: 0..1 collar top, 2..NT-1 down the shoulders
TH = 0.012
def surf(a, i):
    """outer surface point: rows 0-1 the stand-up collar, then the shoulder slope to the hem. In front the mantle lies
    over the chest (deeper than behind: her bust stands 20 cm ahead of the neck) and its hem comes down to a V at the
    sternum, where the two gold borders meet under the star clasp (the portrait's shape; round-2 art review)."""
    front = max(0.0, math.cos(a))
    if i <= 1:
        rx, ry, z = 0.072 + 0.004 * i, 0.064 + 0.004 * i, -0.035 * i
    else:
        t = (i - 1) / (NT - 2)
        s = math.sin(t * math.pi / 2) ** 0.8
        ryh = 0.200 + (0.240 - 0.200) * front ** 1.5           # hem depth: back 0.20 (its back edge lies on the cape root, one garment), front 0.24 (clear of the bust)
        rx, ry = 0.076 + (0.255 - 0.076) * s, 0.068 + (ryh - 0.068) * s
        z = -0.035 - 0.13 * t ** 1.5 - 0.07 * t * front ** 8   # the V: only the middle of the front dips
    return (rx * math.sin(a), -ry * math.cos(a), z)

def ring(off):
    rows = []
    for i in range(NT):
        row = []
        for k in range(NA + 1):
            a = A0 + (A1 - A0) * k / NA
            px, py, pz = surf(a, i)
            r = math.hypot(px, py)
            sc = (r + off) / r
            row.append(bm.verts.new((px * sc, py * sc, pz)))
        rows.append(row)
    return rows
O = ring(0.0); I = ring(-TH)
def region_for(i, k):
    return GOLD if i >= NT - 2 or k <= 1 or k >= NA - 1 else CLOTH
for i in range(NT - 1):
    for k in range(NA):
        r = region_for(i, k); u0, u1 = k / NA, (k + 1) / NA; t0, t1 = i / (NT - 1), (i + 1) / (NT - 1)
        face([O[i][k], O[i + 1][k], O[i + 1][k + 1], O[i][k + 1]], [gv(r, u0, t0), gv(r, u0, t1), gv(r, u1, t1), gv(r, u1, t0)])
        face([I[i][k], I[i][k + 1], I[i + 1][k + 1], I[i + 1][k]], [gv(CLOTH, u0, t0), gv(CLOTH, u1, t0), gv(CLOTH, u1, t1), gv(CLOTH, u0, t1)])
# close the rims: top (collar edge), hem, and the two back ends
for k in range(NA):
    face([O[0][k], O[0][k + 1], I[0][k + 1], I[0][k]], [gv(GOLD, 0.5, 0.5)] * 4)
    face([O[-1][k], I[-1][k], I[-1][k + 1], O[-1][k + 1]], [gv(GOLD, 0.5, 0.5)] * 4)
for i in range(NT - 1):
    face([O[i][0], I[i][0], I[i + 1][0], O[i + 1][0]], [gv(GOLD, 0.5, 0.5)] * 4)
    face([O[i][-1], O[i + 1][-1], I[i + 1][-1], I[i][-1]], [gv(GOLD, 0.5, 0.5)] * 4)

# the star clasp at the point of the V, proud of the hem border
px, py, pz = surf(0.0, NT - 1)
cy, cz = py - 0.008, pz + 0.03
def star(cy, cz, ro=0.042, ri=0.017, depth=0.01):
    top, bot = [], []
    for k in range(12):
        r = ro if k % 2 == 0 else ri; a = math.pi / 2 + k * math.pi / 6
        x, z = r * math.cos(a), cz + r * math.sin(a)
        top.append(bm.verts.new((x, cy - depth, z))); bot.append(bm.verts.new((x, cy + 0.002, z)))
    ct = bm.verts.new((0, cy - depth * 1.5, cz)); cb = bm.verts.new((0, cy + 0.002, cz))
    for k in range(12):
        k2 = (k + 1) % 12
        face([ct, top[k2], top[k]], [gv(STAR, 0.5, 0.5)] * 3)
        face([cb, bot[k], bot[k2]], [gv(STAR, 0.5, 0.5)] * 3)
        face([top[k], top[k2], bot[k2], bot[k]], [gv(GOLD, 0.3, 0.5)] * 4)
star(cy, cz)

bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("azura_mantle"); bm.to_mesh(me); bm.free()
for p in me.polygons:
    p.use_smooth = True
ob = bpy.data.objects.new("azura_mantle", me); bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("azura_mantle"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[mantle] %d tris -> %s" % (len(me.polygons), out))
