"""mirror_glb.py SRC.glb DST.glb : a left-hand copy of a generated part, mirrored across X (normals kept outward).
Kettle's fists (2026-12-05): one generated right fist, its mirror on the left hand (a turned copy would show the palm up)."""
import sys, bpy
from mathutils import Matrix
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
for o in [o for o in bpy.data.objects if o.type == "MESH"]:
    o.data.transform(o.matrix_world); o.matrix_world = Matrix()
    o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0))); o.data.flip_normals()
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", export_image_format="JPEG")
print(f"[mirror] {dst}")
