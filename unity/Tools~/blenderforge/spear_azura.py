"""Azura's star spear, modelled from her spear concept (artgen/sources/azura/azura_spear_concept.png), regen worker A,
2026-12-05.

Why procedural: TRELLIS turned the concept's slender crystal head into a flat axe blade as wide as 40% of the spear's
length (1,050 tris, 1 cm thick, grey with black blotches). Art review round 1 rated the head OBVIOUS on size, shape and
paint. A spear is simple lathe and loft geometry, so it is built here to the concept's proportions instead: dark steel
shaft with five gold bands, a gold collar, a butt spike, a pale silver-blue diamond-section crystal blade with two
swept side prongs, and a gold six-point star at the blade base on both faces. Every piece is a closed solid.

    blender -b --python spear_azura.py -- OUT.glb
Length 1 m along +Z (z -0.5 .. 0.5); accessory_attach scales it with --size and seats --grip.
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)

# --- texture: three regions, v rows (glTF v down): steel 0-.25, gold .25-.5, crystal .5-1 -----------------------------
N = 512
img = np.zeros((N, N, 3), np.float32)
y = np.linspace(0, 1, N)[:, None]; x = np.linspace(0, 1, N)[None, :]
steel = np.array([0.16, 0.17, 0.20]); steel_hi = np.array([0.36, 0.38, 0.44])
gold = np.array([0.80, 0.60, 0.22]); gold_hi = np.array([1.0, 0.86, 0.45])
cry_lo = np.array([0.55, 0.66, 0.80]); cry_hi = np.array([0.93, 0.97, 1.0])
band = lambda t: np.clip(1 - np.abs(t - 0.5) * 2, 0, 1)   # bright down the middle of a u-strip
img[:N // 4] = steel + (steel_hi - steel) * (band(x) ** 3)[..., None]
img[N // 4:N // 2] = gold + (gold_hi - gold) * (band(x) ** 2)[..., None]
cy = (y[N // 2:] - 0.5) * 2                                     # 0 at the blade base .. 1 at the tip
ridge = band(x) ** 4                                             # the centre ridge catches light
img[N // 2:] = (cry_lo + (cry_hi - cry_lo) * np.clip(0.35 + 0.45 * cy + 0.35 * ridge, 0, 1)[..., None])
tex = os.path.join(tempfile.gettempdir(), "azura_spear_tex.png")
from PIL import Image
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)

bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")
STEEL, GOLD, CRY = (0.0, 0.25), (0.25, 0.5), (0.5, 1.0)

def face(vs, uvs):
    f = bm.faces.new(vs)
    for l, uv in zip(f.loops, uvs):
        l[uvl].uv = uv
    return f

def gv(region, u, t):   # texture coordinate in a region: u across 0..1, t along 0..1 (Blender UV: v up = 1 - glTF v)
    v0, v1 = region
    return (0.02 + 0.96 * u, 1 - (v0 + (0.02 + 0.96 * t) * (v1 - v0)))

def lathe(prof, region, seg=14):
    """prof: [(z, r)] bottom to top; a closed solid of revolution (end caps fan to the axis)."""
    rings = []
    for z, r in prof:
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)])
    n = len(prof)
    for i in range(n - 1):
        for k in range(seg):
            k2 = (k + 1) % seg
            face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]],
                 [gv(region, k / seg, i / (n - 1)), gv(region, (k + 1) / seg, i / (n - 1)),
                  gv(region, (k + 1) / seg, (i + 1) / (n - 1)), gv(region, k / seg, (i + 1) / (n - 1))])
    for ring, z, flip in ((rings[0], prof[0][0], True), (rings[-1], prof[-1][0], False)):
        c = bm.verts.new((0, 0, z))
        for k in range(seg):
            a, b = ring[k], ring[(k + 1) % seg]
            vs = [c, b, a] if flip else [c, a, b]
            face(vs, [gv(region, 0.5, 0.5)] * 3)

def loft(sections, region):
    """sections: list of 4-point diamond rings [(x, y, z) * 4] (right, front, left, back); closed with end caps."""
    rings = [[bm.verts.new(p) for p in s] for s in sections]
    n = len(rings)
    for i in range(n - 1):
        for k in range(4):
            k2 = (k + 1) % 4
            face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]],
                 [gv(region, k / 4, i / (n - 1)), gv(region, (k + 1) / 4, i / (n - 1)),
                  gv(region, (k + 1) / 4, (i + 1) / (n - 1)), gv(region, k / 4, (i + 1) / (n - 1))])
    face(rings[0][::-1], [gv(region, 0.5, 0.0)] * 4)
    face(rings[-1], [gv(region, 0.5, 1.0)] * 4)

def diamond(cx, cz, w, th, cy=0.0):
    return [(cx + w, cy, cz), (cx, cy - th, cz), (cx - w, cy, cz), (cx, cy + th, cz)]

R = 0.0095
# shaft and butt
BANDS = (0.081, -0.050, -0.167, -0.270, -0.360)
# the shaft has a ring under each gold band: tear_check counts a piece as attached when its vertices touch the body's,
# and bands round a shaft with no vertices there measured as 232 floating vertices (SBTEAR float, run 47520711684 rule)
lathe([(-0.50, 0.0005), (-0.47, 0.011), (-0.462, 0.011), (-0.455, R)] + [(zc + d, R) for zc in sorted(BANDS) for d in (-0.006, 0.006)] + [(0.27, R)], STEEL)
# gold bands (concept rows 500, 645, 775, 890, 990 of 40..1150) and the collar under the blade
for zc in BANDS:
    lathe([(zc - 0.006, R + 0.0001), (zc - 0.005, R + 0.0028), (zc + 0.005, R + 0.0028), (zc + 0.006, R + 0.0001)], GOLD)
lathe([(-0.468, 0.0112), (-0.467, 0.0135), (-0.459, 0.0135), (-0.458, 0.0112)], GOLD)
lathe([(0.255, R), (0.257, 0.0135), (0.272, 0.0135), (0.275, 0.011)], GOLD)
# dark socket under the crystal: a short tapered diamond
loft([diamond(0, 0.272, 0.014, 0.011), diamond(0, 0.295, 0.024, 0.012), diamond(0, 0.312, 0.020, 0.010)], STEEL)
# the crystal blade: diamond section, widest low, tapering to the tip (concept width ~0.068 at the shoulders)
prof = [(0.300, 0.016), (0.318, 0.030), (0.335, 0.034), (0.37, 0.031), (0.41, 0.026), (0.45, 0.018), (0.48, 0.009), (0.499, 0.0008)]
loft([diamond(0, z, w, max(0.0015, w * 0.32)) for z, w in prof], CRY)
# two swept prongs, roots at the blade base, tips flaring out and down (concept span ~0.117)
for s in (1, -1):
    pts = [(0.016, 0.318, 0.011), (0.034, 0.322, 0.009), (0.048, 0.316, 0.007), (0.057, 0.302, 0.004), (0.060, 0.288, 0.0008)]
    loft([[(s * px + s * 0.0, -th * 0.9, pz + th), (s * px, -th * 0.9, pz - th) if False else (s * px, -th, pz),
           (s * px - s * 0.0, 0, pz - th), (s * px, th, pz)] for px, pz, th in pts], CRY)
# the gold six-point star on both faces of the blade base
def star(cy, sgn, cz=0.312, ro=0.016, ri=0.0065, depth=0.004):
    top = []; bot = []
    for k in range(12):
        r = ro if k % 2 == 0 else ri; a = math.pi / 2 + k * math.pi / 6
        x, z = r * math.cos(a), cz + r * math.sin(a)
        top.append(bm.verts.new((x, cy + sgn * depth, z))); bot.append(bm.verts.new((x, cy, z)))
    ct = bm.verts.new((0, cy + sgn * depth * 1.6, cz)); cb = bm.verts.new((0, cy - sgn * 0.001, cz))
    for k in range(12):
        k2 = (k + 1) % 12
        f1 = [ct, top[k], top[k2]] if sgn < 0 else [ct, top[k2], top[k]]
        f2 = [cb, bot[k2], bot[k]] if sgn < 0 else [cb, bot[k], bot[k2]]
        face(f1, [gv(GOLD, 0.5, 0.5), gv(GOLD, 0.1, 0.5), gv(GOLD, 0.1, 0.5)])
        face(f2, [gv(GOLD, 0.3, 0.5)] * 3)
        sq = [top[k], bot[k], bot[k2], top[k2]] if sgn < 0 else [top[k2], bot[k2], bot[k], top[k]]
        face(sq, [gv(GOLD, 0.2, 0.5)] * 4)
star(-0.0095, -1); star(0.0095, 1)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("azura_spear"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("azura_spear", me); bpy.context.scene.collection.objects.link(ob)
for p in me.polygons:
    p.use_smooth = False
mat = bpy.data.materials.new("azura_spear"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.45
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[spear] %d tris -> %s" % (len(me.polygons), out))
