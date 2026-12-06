"""Raises a P0 body's triangle count into its rarity band (regen-b, Zephyrine 2026-12-05: TRELLIS keeps at most ~11k triangles
at its lowest mesh_simplify 0.9, under the Legendary band 19-24k, and p0_part only decimates). One level of SIMPLE subdivision
(shape and UVs unchanged: every triangle split into four) then a collapse decimate down to the target, UV seams kept.
    blender -b --python subdivide_to.py -- IN.glb OUT.glb --tris 19200"""
import bpy, sys, argparse
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser(); ap.add_argument("inp"); ap.add_argument("out"); ap.add_argument("--tris", type=int, required=True)
a = ap.parse_args(argv)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.inp)
obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
before = sum(tris(o) for o in obs)
for o in obs:
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode="OBJECT")
    # glTF import splits vertices at UV seams; welded first (UVs stay per corner) so the decimate cannot open the seams
    m = o.modifiers.new("sub", "SUBSURF"); m.subdivision_type = "SIMPLE"; m.levels = 1; m.render_levels = 1
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT")
mid = sum(tris(o) for o in obs)
for o in obs:
    bpy.context.view_layer.objects.active = o
    d = o.modifiers.new("dec", "DECIMATE"); d.decimate_type = "COLLAPSE"; d.ratio = min(1.0, a.tris * tris(o) / max(mid, 1) / max(tris(o), 1)); d.use_collapse_triangulate = True
    d.delimit = {"UV", "SEAM"}
    bpy.ops.object.modifier_apply(modifier=d.name)
after = sum(tris(o) for o in obs)
bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB")
print(f"[subdiv] {before} -> {mid} -> {after} triangles (target {a.tris})")
