"""Ysolde's whip handles for accessory_attach.py (regen-a chain heroes, 2026-12-18).

    blender -b --python parts_ysolde.py -- ysolde_handle.glb OUT_DIR

TRELLIS laid the handle upright with its iron ring at the BOTTOM. accessory_attach's hand socket points the item's top out
of the thumb side of the fist, and the chain hangs from the ring, so the handle is turned end over end (ring up). Two
copies: OUT_DIR/ysolde_handle_r.glb (right hand) and ysolde_handle_l.glb (left hand, mirrored left-right so the ring
faces the same way on both sides). The chain itself is built later on the shipped GLB (ysolde_chain.py)."""
import bpy, sys, os, math
from mathutils import Matrix
src, out = sys.argv[-2], sys.argv[-1]
os.makedirs(out, exist_ok=True)
for side, mirror in (("r", False), ("l", True)):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
    o = [x for x in bpy.data.objects if x.type == "MESH"][0]
    o.parent = None; bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    M = Matrix.Rotation(math.pi, 4, "X")
    if mirror: M = Matrix.Scale(-1, 4, (1, 0, 0)) @ M
    o.data.transform(M)
    if mirror: o.data.flip_normals()
    o.data.update()
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, f"ysolde_handle_{side}.glb"), export_format="GLB", use_selection=True, export_image_format="JPEG")
    print("[parts] handle", side, "ring up", "mirrored" if mirror else "")
