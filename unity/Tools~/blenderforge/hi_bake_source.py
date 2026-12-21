"""The high-detail bake source (regen worker A, Aveline v3, 2026-12-13): the cleaned, eye-patched TRELLIS-2 mesh, welded (one
closed surface), decimated to N triangles, moved into the game mesh's frame (i3d_prep: feet on the floor, centred, 1.85 m;
BBOX.json is i3d_prep's box), geometry only. i3d_rig SB_BAKE_SRC="IN;OUT" then carries it into the T-pose with the body's weights.
    blender -b --python hi_bake_source.py -- IN.glb BBOX.json OUT.glb N"""
import bpy, bmesh, sys, json
src, bbox_json, dst, n = sys.argv[-4], sys.argv[-3], sys.argv[-2], int(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; bpy.context.view_layer.objects.active=o; o.select_set(True)
o.parent=None; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bm.to_mesh(o.data)
while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
o.data.materials.clear()
# same placement as i3d_prep: scale to 1.85 m, feet on z 0, centre x/y
import mathutils
vs=[v.co for v in o.data.vertices]; lo=mathutils.Vector([min(v[i] for v in vs) for i in range(3)]); hi=mathutils.Vector([max(v[i] for v in vs) for i in range(3)])
s=1.85/(hi.z-lo.z); c=(lo+hi)/2
o.data.transform(mathutils.Matrix.Translation((-c.x*s,-c.y*s,-lo.z*s))@mathutils.Matrix.Scale(s,4))
m=o.modifiers.new('d','DECIMATE'); m.ratio=n/len(o.data.polygons); bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.shade_smooth()
vs=[v.co for v in o.data.vertices]
print("[bake-src] tris",sum(len(p.vertices)-2 for p in o.data.polygons),"bbox",[round(min(v[i] for v in vs),3) for i in range(3)],[round(max(v[i] for v in vs),3) for i in range(3)],"prep",json.load(open(bbox_json)))
bpy.ops.export_scene.gltf(filepath=dst,export_format='GLB',use_selection=True,export_materials='NONE',export_texcoords=False)
