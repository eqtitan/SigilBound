"""Ansel v2 (regen-a chain heroes, 2026-12-18): hi_clean.py's step for his TRELLIS-2 mesh. It comes back as two pieces only: the
body and his chest medallion (1,021 vertices, 1.3 cm in front of the mantle), which hi_clean's rule would drop. Nothing is
dropped; the texture is rewritten as JPEG (TRELLIS-2 sends WebP, which p0_part cannot read).
    blender -b --python hi_clean_ansel.py -- IN.glb OUT.glb"""
import bpy, sys
src, dst = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
print("[hi-clean-ansel] vertices", len(ob.data.vertices), "triangles", len(ob.data.polygons))
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
