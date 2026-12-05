"""Seraphine's bell halo, modelled (regen worker A, 2026-12-05), for accessory_attach (head_top socket, then piece_tilt
behind the head).

Why: the halo is a thin gold wire ring with seven small bells on hooks (her portrait, artgen/sources/seraphine/
seraphine_halo_concept.png). Image-to-3D breaks thin rings into beads and gaps, and the bells come out fused to it. It is
simple geometry, so it is built here: a gold torus ring, a small spear-point finial at the top, and seven bells hanging
straight down from short hooks spaced round the upper two thirds of the ring, each a closed lathed solid that overlaps
its hook, the hook overlapping the ring.

    blender -b --python halo_seraphine.py -- OUT.glb
Blender space: the ring stands in the XZ plane (face-on to -Y), about 1 unit wide, centred at the origin.
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from PIL import Image
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
N = 128
x = np.linspace(0, 1, N)[None, :]; y = np.linspace(0, 1, N)[:, None]
gold = np.array([0.74, 0.54, 0.18]); gold_hi = np.array([1.0, 0.85, 0.45]); dark = np.array([0.42, 0.28, 0.08])
img = gold + (gold_hi - gold) * (np.clip(1 - np.abs(x - 0.5) * 2, 0, 1) ** 2)[..., None] + 0 * y[..., None]
img[:, :N // 8] = dark            # a darker strip for the bells' mouths and clappers
tex = os.path.join(tempfile.gettempdir(), "seraphine_halo_tex.png")
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")

def face(vs, uvs):
    f = bm.faces.new(vs)
    for l, uv in zip(f.loops, uvs): l[uvl].uv = uv

def lathe(prof, centre, seg=12, dark_bottom=False):
    """prof [(dz, r)] top to bottom about a vertical axis through centre; closed by fans."""
    cx, cy, cz = centre; rings = []
    for dz, r in prof:
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * k / seg), cy + r * math.sin(2 * math.pi * k / seg), cz + dz)) for k in range(seg)])
    n = len(prof)
    for i in range(n - 1):
        for k in range(seg):
            k2 = (k + 1) % seg; u0, u1 = 0.15 + 0.85 * k / seg, 0.15 + 0.85 * (k + 1) / seg
            face([rings[i][k], rings[i + 1][k], rings[i + 1][k2], rings[i][k2]], [(u0, 0.5), (u0, 0.5), (u1, 0.5), (u1, 0.5)])
    top = bm.verts.new((cx, cy, cz + prof[0][0])); bot = bm.verts.new((cx, cy, cz + prof[-1][0] + (0.004 if dark_bottom else 0)))
    for k in range(seg):
        k2 = (k + 1) % seg
        face([top, rings[0][k2], rings[0][k]], [(0.5, 0.5)] * 3)
        face([bot, rings[-1][k], rings[-1][k2]], [(0.06 if dark_bottom else 0.5, 0.5)] * 3)

R, r = 0.45, 0.016
# the ring: a torus in the XZ plane
segM, segm = 128, 12   # round tube and ring: at 64 x 8 the ring faceted in close-up, and the hero sat under the Legendary band
ring = [[bm.verts.new(((R + r * math.cos(b)) * math.cos(a), r * math.sin(b), (R + r * math.cos(b)) * math.sin(a)))
         for b in [2 * math.pi * j / segm for j in range(segm)]] for a in [2 * math.pi * i / segM for i in range(segM)]]
for i in range(segM):
    for j in range(segm):
        i2, j2 = (i + 1) % segM, (j + 1) % segm
        face([ring[i][j], ring[i2][j], ring[i2][j2], ring[i][j2]], [(0.3 + 0.4 * j / segm, 0.5)] * 4)
# the finial: a small spear point standing on top of the ring
lathe([(0.11, 0.001), (0.06, 0.022), (0.035, 0.03), (0.02, 0.012), (0.0, 0.012), (-0.012, 0.02)], (0, 0, R), seg=10)
# seven bells hanging from the upper two thirds of the ring (angle from the top, both sides), each on a short hook
for deg in (0, 40, -40, 85, -85, 130, -130):
    a = math.radians(90 - deg); px, pz = R * math.cos(a), R * math.sin(a)
    hook_top = pz + (0.0 if deg else -0.0)
    B = 1.7   # the portrait's bells are about a fifth of the ring's width
    lathe([(0.012, 0.007), (-0.04, 0.007)], (px, 0, hook_top), seg=6)                       # hook through the ring
    bz = hook_top - 0.032                                                                  # bell top
    lathe([(B * dz, B * rr) for dz, rr in ((0.0, 0.012), (-0.012, 0.028), (-0.035, 0.036), (-0.06, 0.042), (-0.075, 0.05), (-0.082, 0.05), (-0.084, 0.04))],
          (px, 0, bz), seg=20, dark_bottom=True)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("seraphine_halo"); bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = True
ob = bpy.data.objects.new("seraphine_halo", me); bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("seraphine_halo"); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[halo] %d tris -> %s" % (len(me.polygons), out))
