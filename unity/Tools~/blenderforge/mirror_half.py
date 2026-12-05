"""Mirror the good half of a bilateral image-to-3D part onto its far side (hero pipeline P0, regen worker A, 2026-12-05).

TRELLIS paints and closes only the side it saw. Wynn's falcon (round-4 art review, OBVIOUS) was white on its left and a
charcoal, perforated lattice on its right. A bird is bilateral, so the clean half is kept and mirrored across the plane
x = 0 (the part faces -Y after import), welded on the seam; the mirrored half reuses the same texels.

    blender -b --python mirror_half.py -- IN.glb OUT.glb [+x|-x]     the half to keep (default +x)
"""
import bpy, bmesh, sys
argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]; keep = argv[2] if len(argv) > 2 else "+x"
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bm = bmesh.new(); bm.from_mesh(ob.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
r = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=(keep == "-x"), clear_inner=(keep == "+x"))
bm.to_mesh(ob.data); bm.free()
m = ob.modifiers.new("mir", "MIRROR"); m.use_axis = (True, False, False); m.use_clip = True; m.use_mirror_merge = True; m.merge_threshold = 0.002
bpy.ops.object.modifier_apply(modifier="mir")
bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="AUTO")
print("[mirror] kept %s, %d tris" % (keep, len(ob.data.polygons)))
