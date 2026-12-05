"""Sharper hero art (unity/Tools~/models/hd2048-make.mjs): moves a freshly built kit hero's 2048 px albedo onto the
SHIPPED hero's UV layout. A kit hero rebuilt today packs its atlas differently from the GLB that ships (the kit and the
recipes moved on), so the new bake cannot be used as it is: this bakes it across, surface to surface (Cycles
selected-to-active, emission), onto the shipped mesh's own UVs. Texels the rays miss stay transparent; the caller keeps
the shipped pixels there.

    blender --background --python hd2048_transfer.py -- FRESH.glb FRESH_albedo.png SHIPPED.glb OUT.png [size]
"""
import bpy, sys, os
from mathutils import Vector

fresh_glb, fresh_png, shipped_glb, out_png = sys.argv[sys.argv.index("--") + 1:][:4]
rest = sys.argv[sys.argv.index("--") + 5:]
size = int(rest[0]) if rest else 2048

def load(path, tag):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before]
    # skinned meshes only: the importer also adds an "Icosphere" (its bone display shape), which must not be joined in
    meshes = [o for o in objs if o.type == "MESH" and o.parent is not None and o.parent.type == "ARMATURE"]
    for o in objs:   # rest pose: drop the armature's influence, keep the mesh as stored
        if o.type == "MESH":
            for m in list(o.modifiers): o.modifiers.remove(m)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active
    # a clean copy in the scene root: the imported object can sit in a hidden glTF collection or under a hidden parent
    o = bpy.data.objects.new(tag, j.data); o.matrix_world = j.matrix_world.copy()
    bpy.context.scene.collection.objects.link(o); o.hide_render = False
    for x in objs: bpy.data.objects.remove(x, do_unlink=True)
    return o

def bounds(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))), Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))

bpy.ops.wm.read_factory_settings(use_empty=True)
src = load(fresh_glb, "fresh"); dst = load(shipped_glb, "shipped")
(sl, sh), (dl, dh) = bounds(src), bounds(dst)
print(f"[transfer] fresh {tuple(round(v, 3) for v in sh - sl)} shipped {tuple(round(v, 3) for v in dh - dl)}")
height = (dh - dl).z

def emit_mat(name, image):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial"); em = nt.nodes.new("ShaderNodeEmission"); tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image; nt.links.new(tex.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0]); nt.nodes.active = tex
    return m

src.data.materials.clear(); src.data.materials.append(emit_mat("src", bpy.data.images.load(fresh_png)))
target = bpy.data.images.new("out", size, size, alpha=True); target.generated_color = (0, 0, 0, 0)
dst.data.materials.clear(); dst.data.materials.append(emit_mat("dst", target))

sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 1
sc.view_settings.view_transform = "Standard"
bk = sc.render.bake
bk.use_selected_to_active = True; bk.use_cage = False
bk.cage_extrusion = height * 0.012; bk.max_ray_distance = height * 0.03   # about 2 and 5 cm on a 1.8 m hero (thin trims and rims were missed at half that)
bk.margin = 0; bk.use_clear = True
bpy.ops.object.select_all(action="DESELECT")
src.select_set(True); dst.select_set(True); bpy.context.view_layer.objects.active = dst
bpy.ops.object.bake(type="EMIT")
target.filepath_raw = out_png; target.file_format = "PNG"; target.save()
print(f"[transfer] wrote {out_png} ({size} px)")
