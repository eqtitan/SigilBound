"""Kaelith's crescent staff and eclipse ring, modelled (regen worker A, 2026-12-05).

Why: TRELLIS filled the staff's open crescent into a flat grey plate (artgen/sources/kaelith/kaelith_staff_concept.png has
an open black-silver crescent round a violet orb), and the shipped model's eclipse behind her head was a flat purple disc
(a real-build fault). Both are simple shapes, built here as closed solids:
  staff  a black shaft with silver bands and a pointed silver foot, a silver collar, an open crescent (a swept torus arc
         tapering to points) and a violet orb held in it
  ring   the eclipse as a thin dark ring with a violet rim, open in the middle (her head shows through it, no disc)

    blender -b --python props_kaelith.py -- staff|ring OUT.glb
Blender space: the staff stands along +Z, 1 unit long; the ring stands in the XZ plane, 1 unit wide.
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from PIL import Image

kind, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
N = 128
img = np.zeros((N, N, 3), np.float32)
x = np.linspace(0, 1, N)[None, :]
band = np.clip(1 - np.abs(x - 0.5) * 2, 0, 1)
img[:N // 4] = np.array([0.07, 0.06, 0.09]) + 0.12 * band[..., None]                       # black metal
img[N // 4:N // 2] = np.array([0.24, 0.24, 0.29]) + 0.16 * (band ** 2)[..., None]           # dark gunmetal (r1: a lit silver read white, the brightest thing on her)
img[N // 2:3 * N // 4] = np.array([0.42, 0.12, 0.62]) + 0.4 * (band ** 2)[..., None]         # violet
img[3 * N // 4:] = np.array([0.14, 0.08, 0.20]) + 0.1 * band[..., None]                      # dark violet
tex = os.path.join(tempfile.gettempdir(), "kaelith_props_tex.png")
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)
REG = {"black": 0.12, "silver": 0.38, "violet": 0.62, "dark": 0.88}   # glTF v of each band
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")

def face(vs, reg, us=None):
    f = bm.faces.new(vs)
    for i, l in enumerate(f.loops): l[uvl].uv = ((us[i] if us else 0.5), 1 - REG[reg])

def lathe(prof, reg, seg=14, c=(0, 0, 0)):
    rings = [[bm.verts.new((c[0] + r * math.cos(2 * math.pi * k / seg), c[1] + r * math.sin(2 * math.pi * k / seg), c[2] + z)) for k in range(seg)] for z, r in prof]
    for i in range(len(prof) - 1):
        for k in range(seg):
            k2 = (k + 1) % seg; face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]], reg, [k / seg, (k + 1) / seg, (k + 1) / seg, k / seg])
    b = bm.verts.new((c[0], c[1], c[2] + prof[0][0])); t = bm.verts.new((c[0], c[1], c[2] + prof[-1][0]))
    for k in range(seg):
        k2 = (k + 1) % seg; face([b, rings[0][k2], rings[0][k]], reg); face([t, rings[-1][k], rings[-1][k2]], reg)

def tube_arc(R, r_of, a0, a1, reg, segA=48, segr=10, cz=0.0, plane="xz"):
    """a swept tube along a circle arc of radius R (angles a0..a1), tube radius r_of(t), capped."""
    rings = []
    for i in range(segA + 1):
        t = i / segA; a = a0 + (a1 - a0) * t; r = r_of(t)
        cx, cz_ = R * math.cos(a), cz + R * math.sin(a); nx, nz = math.cos(a), math.sin(a)
        ring = []
        for j in range(segr):
            b = 2 * math.pi * j / segr; d = r * math.cos(b); y = r * math.sin(b)
            ring.append(bm.verts.new((cx + d * nx, y, cz_ + d * nz)))
        rings.append(ring)
    for i in range(segA):
        for j in range(segr):
            j2 = (j + 1) % segr; face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]], reg)
    for ring, flip in ((rings[0], True), (rings[-1], False)):
        c = bm.verts.new(tuple(sum(v.co[k] for v in ring) / len(ring) for k in range(3)))
        for j in range(segr):
            j2 = (j + 1) % segr; face([c, ring[j2], ring[j]] if flip else [c, ring[j], ring[j2]], reg)

if kind == "staff":
    R = 0.011
    BANDS = (-0.40, -0.20, 0.0, 0.18)
    # shaft rings under each band, so the bands share vertices with the shaft (tear_check counts unattached pieces as float)
    lathe([(-0.5, 0.0005), (-0.47, 0.012), (-0.455, R)] + [(zc + d, R) for zc in BANDS for d in (-0.008, 0.008)] + [(0.28, R), (0.30, R)], "black")
    # every band starts and ends on one of the shaft's own rings (same z, radius and segments), so the two weld into one
    # piece; bands that only sat 0.2 mm proud of the shaft counted as floating pieces (tear_check float)
    for zc in BANDS:
        lathe([(zc - 0.008, R), (zc - 0.006, R + 0.003), (zc + 0.006, R + 0.003), (zc + 0.008, R)], "silver")
    lathe([(-0.47, 0.012), (-0.4625, 0.015), (-0.455, R)], "silver")
    lathe([(0.28, R), (0.30, 0.02), (0.33, 0.024), (0.35, 0.016), (0.37, 0.012)], "black")          # collar under the head
    # the crescent: an open arc round the orb, thick at the bottom, tapering to two points at the top
    Rc, cz = 0.095, 0.46   # r1: the portrait's crescent is large and open (at 0.075 it read as a small orb in a thin hook)
    tube_arc(Rc, lambda t: 0.004 + 0.014 * math.sin(math.pi * t) ** 0.7, math.radians(-90 + 150), math.radians(-90 - 150), "black", cz=cz)   # black crescent, as her portrait
    lathe([(cz - 0.045, 0.009), (cz - 0.03, 0.03), (cz, 0.042), (cz + 0.03, 0.03), (cz + 0.045, 0.002)], "violet", seg=18)   # the orb, its bottom ring shared with the stem (welded: one piece)
    lathe([(0.36, 0.012), (0.375, 0.014)], "black")
    # a short stem from the collar into the crescent's bottom
    lathe([(0.36, 0.009), (cz - 0.045, 0.009)], "black", seg=18)   # up to the orb, ending on the orb's own bottom ring (r3: the larger crescent left the orb floating free)
elif kind == "ring":
    tube_arc(0.45, lambda t: 0.028, 0.0, 2 * math.pi - 0.001, "dark", segA=96, segr=12)
    tube_arc(0.485, lambda t: 0.012, 0.0, 2 * math.pi - 0.001, "violet", segA=96, segr=10)   # the eclipse's violet rim, just outside the dark ring and overlapping it
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("kaelith_" + kind); bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = True
ob = bpy.data.objects.new("kaelith_" + kind, me); bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("kaelith_" + kind); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[props] %s %d tris -> %s" % (kind, len(me.polygons), out))
