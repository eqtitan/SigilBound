"""P0 fast path for a raw image-to-3D part that is already solid (p0_part.mjs): weld the soup, decimate to a triangle
target keeping the generator's own UVs and texture (no remesh, no re-bake), export a GLB with the texture embedded.

Why: fresh TRELLIS bodies come out closed (Wynn, Fabian v3, Azura: 0% see-through, open edges under 1 cm). The voxel
remesh and nearest-point re-bake only served the triangle band, and on layered cloth it baked the trousers behind a
tunic flap onto the flap as dark shards (Wynn v1 and v2). Decimating the generator's mesh keeps 100% of its paint.

    blender -b --python p0_decimate.py -- IN.glb OUT.glb TARGET_TRIS [YAW_DEG]
YAW_DEG turns the part about the vertical first (TRELLIS sometimes faces a body sideways, L048; i3d_prep expects -Y).
"""
import bpy, bmesh, sys

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, target = argv[0], argv[1], int(argv[2]); yaw = float(argv[3]) if len(argv) > 3 else 0.0
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in bpy.context.scene.objects:
    o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if yaw:   # turn the mesh data itself (glTF imports use quaternion rotation, so an Euler change is ignored)
    import math
    from mathutils import Matrix
    ob.data.transform(Matrix.Rotation(math.radians(yaw), 4, "Z")); ob.data.update()
# weld by position so edges collapse across the soup; UV seams stay seams (the decimator keeps their corners apart)
bm = bmesh.new(); bm.from_mesh(ob.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(ob.data); bm.free()
n0 = len(ob.data.polygons)
if n0 < 0.75 * target:
    # under the rarity band (TRELLIS will not go below mesh_simplify 0.9; Azura's body came back at 9.4k for a 19-24k
    # Legendary): one smooth subdivision with the UVs kept, then the decimation below brings it to the target
    bpy.context.view_layer.objects.active = ob
    m = ob.modifiers.new("sub", "SUBSURF"); m.levels = 1; m.render_levels = 1; m.uv_smooth = "PRESERVE_BOUNDARIES"
    bpy.ops.object.modifier_apply(modifier="sub")
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
    print("[p0dec] under band: %d tris, subdivided once to %d" % (n0, len(ob.data.polygons)))
    n0 = len(ob.data.polygons)
if n0 > target:
    m = ob.modifiers.new("dec", "DECIMATE"); m.decimate_type = "COLLAPSE"; m.ratio = target / n0
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="dec")
# no folded faces: recalc normals outward
bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
for p in ob.data.polygons:
    p.use_smooth = True
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=False, export_image_format="AUTO")
print("[p0dec] %d -> %d tris" % (n0, len(ob.data.polygons)))
