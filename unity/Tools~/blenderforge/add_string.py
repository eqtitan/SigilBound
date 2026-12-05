"""Add a bowstring to an image-to-3D bow (hero pipeline P2, regen worker A, 2026-12-05).

TRELLIS leaves the string out (a sub-centimetre line in the concept) or fuses it into a sheet. Wynn's round-4 reviews
both rated the missing string NOTICEABLE. This finds the two limb tips (the extremes along the bow's length axis, z)
and adds a thin closed 6-sided cord straight between them, textured from the palest texel of the bow's own texture
(waxed linen, not a new colour).

    blender -b --python add_string.py -- IN.glb OUT.glb [RADIUS]      RADIUS in the bow's own units (default 0.0035)
"""
import bpy, bmesh, sys, math, numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]; rad = float(argv[2]) if len(argv) > 2 else 0.0035
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = ob.data
V = np.array([v.co[:] for v in me.vertices]); z = V[:, 2]
top = V[z > z.max() - 0.02].mean(0); bot = V[z < z.min() + 0.02].mean(0)
# end the cord 1.5 cm inside each tip so it is anchored in the limb, not hanging off its point
a = Vector(bot) + Vector((0, 0, 0.015)); b = Vector(top) - Vector((0, 0, 0.015))
img = [n.image for n in me.materials[0].node_tree.nodes if n.type == "TEX_IMAGE"][0]
W, H = img.size; px = np.array(img.pixels[:]).reshape(H, W, 4)[..., :3]
lum = px.mean(-1); y0, x0 = np.unravel_index(np.argmax(lum), lum.shape)
uv0 = ((x0 + 0.5) / W, (y0 + 0.5) / H)   # Blender image rows run bottom-up, as Blender UVs do
bm = bmesh.new(); bm.from_mesh(me); uvl = bm.loops.layers.uv.active
d = (b - a).normalized(); s = d.orthogonal().normalized(); t = d.cross(s)
seg = 6
ra = [bm.verts.new(a + rad * (math.cos(2 * math.pi * k / seg) * s + math.sin(2 * math.pi * k / seg) * t)) for k in range(seg)]
rb = [bm.verts.new(b + rad * (math.cos(2 * math.pi * k / seg) * s + math.sin(2 * math.pi * k / seg) * t)) for k in range(seg)]
new = []
for k in range(seg):
    k2 = (k + 1) % seg
    new.append(bm.faces.new([ra[k], ra[k2], rb[k2], rb[k]]))
new.append(bm.faces.new(ra[::-1])); new.append(bm.faces.new(rb))
for f in new:
    f.material_index = 0
    for l in f.loops:
        l[uvl].uv = uv0
bmesh.ops.recalc_face_normals(bm, faces=new); bmesh.ops.triangulate(bm, faces=new)
bm.to_mesh(me); bm.free()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
print("[string] %.3f m cord, radius %.4f, %d tris total" % ((b - a).length, rad, len(me.polygons)))
