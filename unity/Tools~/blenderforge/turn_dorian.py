"""Turn a GLB about the vertical axis like i3d_prep's I3D_TURN (Dorian, regen-a 2026-12-18): his TRELLIS-2 body stands
20 degrees turned (the concept's three-quarter stance), so the body is prepped with I3D_TURN=20 and the high-detail
bake source is turned the same way before hi_bake_source.py, so both share one frame.
    blender -b --python turn_dorian.py -- IN.glb OUT.glb DEGREES"""
import bpy, sys, math
from mathutils import Matrix
src, dst, deg = sys.argv[-3], sys.argv[-2], float(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
for o in [x for x in bpy.data.objects if x.type == 'MESH']:
    bpy.context.view_layer.objects.active = o; o.select_set(True); o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.data.transform(Matrix.Rotation(math.radians(deg), 4, 'Z')); o.data.update()
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
