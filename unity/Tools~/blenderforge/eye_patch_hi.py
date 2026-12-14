"""Replace sculpted closed eyelids on a raw image-to-3D head with a smooth patch, BEFORE p0 (regen worker A, Aveline v3,
2026-12-13). TRELLIS-2 sculpted her open painted eyes as closed lids: a slit under a brow ledge, which hides a painted eye
from the battle camera and would emboss a closed lid into a baked normal map. Faces whose centre lies in an ellipse round
each eye (front half only) are cut out, the hole is filled, subdivided and relaxed with its rim fixed; the texture keeps
its UVs elsewhere (p0_part --remesh lays fresh ones), and the face paint pass paints the open eye on the patch.

    blender -b --python eye_patch_hi.py -- IN.glb OUT.glb  x,z,rx,rz [x,z,rx,rz ...]   (Blender frame of the glb: z up, -y front)
"""
import bpy, bmesh, sys
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[0], a[1]; eyes = [tuple(float(t) for t in s.split(",")) for s in a[2:]]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.vertices))
for x in bpy.context.selected_objects: x.select_set(False)
o.select_set(True); bpy.context.view_layer.objects.active = o
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
yfront = min(v.co.y for v in bm.verts)
for (ex, ez, rx, rz) in eyes:
    cut = [f for f in bm.faces if (lambda c: ((c.x - ex) / rx) ** 2 + ((c.z - ez) / rz) ** 2 < 1 and c.y < yfront * 0.2)(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=cut, context="FACES")
    # the hole's rim: boundary edges near this eye
    rim = [e for e in bm.edges if e.is_boundary and all(((v.co.x - ex) / (rx * 1.6)) ** 2 + ((v.co.z - ez) / (rz * 1.6)) ** 2 < 1 for v in e.verts)]
    rimv = {v for e in rim for v in e.verts}
    new = bmesh.ops.holes_fill(bm, edges=rim, sides=0)["faces"]
    tri = bmesh.ops.triangulate(bm, faces=new)["faces"]
    sub = bmesh.ops.subdivide_edges(bm, edges=list({e for f in tri for e in f.edges if not e.is_boundary}), cuts=2, use_grid_fill=True)
    patch = {v for f in bm.faces for v in f.verts if ((v.co.x - ex) / rx) ** 2 + ((v.co.z - ez) / rz) ** 2 < 1.05} - rimv
    for _ in range(80):   # relax the inside with the rim held
        upd = {v: sum((e.other_vert(v).co for e in v.link_edges), Vector()) / max(1, len(v.link_edges)) for v in patch if v.link_edges}
        for v, c in upd.items(): v.co = v.co.lerp(c, 0.6)
    print(f"[eye-patch] eye at x {ex} z {ez}: cut {len(cut)} faces, rim {len(rim)} edges, patch {len(patch)} vertices")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(o.data); bm.free()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_image_format="JPEG", export_jpeg_quality=95)
