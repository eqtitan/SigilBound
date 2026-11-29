"""Offline previews of the accessory GLB and its clip. -- GLB OUT_PREFIX "t1,t2,..." [size] [az] [el]
Emission = glow mask x ember red x the hp_glow bone's scale (what the game's emissive parameter will do);
a red point light in the core scaled by glow x how far the plates are open (light spilling from the gaps)."""
import bpy, sys, math, os
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; GLB, OUT, TS = a[:3]; SIZE = int(a[3]) if len(a) > 3 else 512
AZ = float(a[4]) if len(a) > 4 else -25; EL = float(a[5]) if len(a) > 5 else 22
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.fps = 60
bpy.ops.import_scene.gltf(filepath=GLB)
arm = next(o for o in sc.objects if o.type == "ARMATURE"); mesh = next(o for o in sc.objects if o.type == "MESH")
mat = mesh.data.materials[0]; nt = mat.node_tree; bs = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
em_link = bs.inputs["Emission Color"].links[0] if bs.inputs["Emission Color"].links else None
mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1.0
mul.inputs[7].default_value = (1.0, 0.11, 0.025, 1)
if em_link:
    src = em_link.from_socket; nt.links.remove(em_link); nt.links.new(src, mul.inputs[6]); nt.links.new(mul.outputs[2], bs.inputs["Emission Color"])
bs.inputs["Roughness"].default_value = 0.55
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.render.resolution_x = sc.render.resolution_y = SIZE
sc.render.film_transparent = False
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.36, 0.35, 0.37, 1); bg.inputs[1].default_value = 0.45
bpy.ops.object.light_add(type="AREA", location=(-0.4, -0.5, 0.5)); k = bpy.context.object; k.data.energy = 7; k.data.size = 0.4
k.rotation_euler = (Vector((0, 0, -0.1)) - k.location).to_track_quat("-Z", "Y").to_euler()
bpy.ops.object.light_add(type="AREA", location=(0.5, 0.3, 0.2)); f = bpy.context.object; f.data.energy = 2.5; f.data.size = 0.5
f.rotation_euler = (Vector((0, 0, -0.1)) - f.location).to_track_quat("-Z", "Y").to_euler()
bpy.ops.object.light_add(type="POINT"); core = bpy.context.object; core.data.color = (1, 0.18, 0.05); core.data.shadow_soft_size = 0.01
bpy.ops.object.camera_add(); cam = bpy.context.object; sc.camera = cam; cam.data.lens = 85
body = arm.pose.bones["hp_body"]
def frame(t):
    sc.frame_set(int(round(t * 60))); bpy.context.view_layer.update()
    g = arm.pose.bones["hp_glow"].scale[0]
    opn = max(arm.pose.bones[f"hp_plate_{i:02d}"].location.length for i in range(12)) / 0.0375
    bs.inputs["Emission Strength"].default_value = 3.2 * g
    core.location = (arm.matrix_world @ body.matrix).translation
    core.data.energy = 3.0 * g * (0.15 + opn)
    return g, opn
C = None
for i, t in enumerate(float(x) for x in TS.split(",")):
    frame(t)
    if C is None:
        C = (arm.matrix_world @ body.matrix).translation.copy()
    A, E = math.radians(AZ), math.radians(EL); d = float(os.environ.get("HP_DIST", "0.75"))
    cam.location = C + Vector((math.sin(A) * math.cos(E), -math.cos(A) * math.cos(E), math.sin(E))) * d
    cam.rotation_euler = (C - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = f"{OUT}_{i:03d}.png"; bpy.ops.render.render(write_still=True)
print("[render] ok")
