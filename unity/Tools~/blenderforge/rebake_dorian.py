"""Re-bake Dorian's remeshed body albedo from the cleaned TRELLIS-2 mesh with a Cycles selected-to-active bake
(regen-a, 2026-12-18). p0_part's nearest-point texel bake took some texels from the wrong layer of his double-breasted
coat front showed dark triangles scattered over the chest and a ghost second row of buttons: 369 of its triangles
share texels with triangles inside the armpits (charts folded onto themselves; packing alone left 367). Here the mesh
is unwrapped again (Blender smart_project, 66 deg, then pack_islands with rotation and a 6 px margin) and the albedo re-baked from the source with a Cycles
selected-to-active bake (cast from just outside the low surface inward, so it meets the outer layer first).
    blender -b --python rebake_dorian.py -- LOW.glb HI.glb OUT.glb [EXTRUDE_M=0.012] [RAY_M=0.03]"""
import bpy, sys, os, tempfile
a = sys.argv[sys.argv.index('--') + 1:]
low_p, hi_p, out_p = a[:3]; ext = float(a[3]) if len(a) > 3 else 0.012; ray = float(a[4]) if len(a) > 4 else 0.03
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=low_p); low = [o for o in bpy.context.selected_objects if o.type == 'MESH'][0]; low.name = 'LOW'
bpy.ops.import_scene.gltf(filepath=hi_p); hi = [o for o in bpy.context.selected_objects if o.type == 'MESH'][0]; hi.name = 'HI'
for o in bpy.data.objects: o.select_set(o == low)
bpy.context.view_layer.objects.active = low
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.002, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
bpy.ops.uv.pack_islands(rotate=True, margin=6 / 2048)
for it in range(3):   # charts smart_project still folds (13 triangles at the armpits): unwrap the overlapping faces on their own
    bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.uv.select_all(action='DESELECT'); bpy.ops.uv.select_overlap()
    bpy.ops.object.mode_set(mode='OBJECT'); nsel = sum(p.select for p in low.data.polygons); bpy.ops.object.mode_set(mode='EDIT')
    print('[rebake] overlapping faces', nsel)
    if not nsel: break
    bpy.ops.uv.smart_project(angle_limit=0.5, island_margin=0.002, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin=6 / 2048)
bpy.ops.object.mode_set(mode='OBJECT')
mat = low.active_material; nt = mat.node_tree
src_img = [n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.outputs[0].links and any(l.to_socket.name == 'Base Color' for l in n.outputs[0].links)][0].image
W, H = src_img.size
img = bpy.data.images.new('baked', W, H, alpha=False)
tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = img; nt.nodes.active = tn
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 1; sc.cycles.device = 'CPU'
bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = ext; bk.max_ray_distance = ray; bk.margin = 8
for m in hi.data.materials:   # bake the source's own texture as emission (the importer's PBR wiring baked black)
    hn = m.node_tree; ti = [n for n in hn.nodes if n.type == 'TEX_IMAGE'][0]; mo = [n for n in hn.nodes if n.type == 'OUTPUT_MATERIAL'][0]
    e = hn.nodes.new('ShaderNodeEmission'); hn.links.new(ti.outputs[0], e.inputs[0]); hn.links.new(e.outputs[0], mo.inputs[0])
for o in bpy.data.objects: o.select_set(False)
hi.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.object.bake(type='EMIT')
print('[rebake] baked', W, H, 'extrusion', ext, 'ray', ray)
# swap the base colour to the baked image and export
for n in [n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image == src_img]:
    n.image = img
nt.nodes.remove(tn)
tmp = os.path.join(tempfile.gettempdir(), 'rebake_dorian.png'); img.filepath_raw = tmp; img.file_format = 'PNG'; img.save()
bpy.data.objects.remove(hi, do_unlink=True)
for o in bpy.data.objects: o.select_set(o == low)
bpy.ops.export_scene.gltf(filepath=out_p, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=95)
print('[rebake] wrote', out_p)
