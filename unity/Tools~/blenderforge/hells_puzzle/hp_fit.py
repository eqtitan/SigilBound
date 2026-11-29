"""Hip-fit previews of a hero with the Hell's Puzzle attached (accessory_attach.py ...:hip_r:hang).
-- HERO_FIT.glb ATLAS_STEM ACC.glb ANIMS.glb OUT_PREFIX SHOTS
SHOTS = "clip,u,puzzle_t,az,el,mode;..."  mode: close (hip close-up, 50 mm at 2.0 m), full (whole hero), battle (the
game's battle camera: FOV 42, 12.4 m away, rendered at the pixel size a 1920x1080 landscape screen gives it).
The chain is not simulated here (kinematic on the pelvis; the swing exists only in game, SpringBones). Emission:
the accessory's slot of the atlas (right third, top half) uses ember red x the clip's hp_glow; the hero's own glow
keeps strength 1 (in game it takes the hero's element colour)."""
import bpy, sys, math, os
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; FIT, STEM, ACC, ANIMS, OUT, SHOTS = a[:6]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.fps = 60
bpy.ops.import_scene.gltf(filepath=ANIMS); acts = {x.name.split("|")[-1]: x for x in bpy.data.actions}
for o in list(sc.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.import_scene.gltf(filepath=ACC)
aarm = next(o for o in sc.objects if o.type == "ARMATURE"); hp_act = next(x for x in bpy.data.actions if "HellsPuzzle_Unfold" in x.name)
for o in list(sc.objects):
    if o != aarm: bpy.data.objects.remove(o, do_unlink=True)
aarm.hide_render = True
before = set(sc.objects); bpy.ops.import_scene.gltf(filepath=FIT)
new = [o for o in sc.objects if o not in before]
arm = next(o for o in new if o.type == "ARMATURE")
mesh = next(o for o in new if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers))
for o in new:
    if o.type == "MESH" and o != mesh: o.hide_render = True
m = bpy.data.materials.new("T"); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.7
ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load(STEM + "_albedo.jpg"); nt.links.new(ta.outputs[0], b.inputs["Base Color"])
tg = nt.nodes.new("ShaderNodeTexImage"); tg.image = bpy.data.images.load(STEM + "_glow.png")
uv = nt.nodes.new("ShaderNodeUVMap"); sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(uv.outputs[0], sep.inputs[0])
cu = nt.nodes.new("ShaderNodeMath"); cu.operation = "GREATER_THAN"; cu.inputs[1].default_value = 2 / 3; nt.links.new(sep.outputs[0], cu.inputs[0])
cv = nt.nodes.new("ShaderNodeMath"); cv.operation = "GREATER_THAN"; cv.inputs[1].default_value = 0.5; nt.links.new(sep.outputs[1], cv.inputs[0])
inslot = nt.nodes.new("ShaderNodeMath"); inslot.operation = "MULTIPLY"; nt.links.new(cu.outputs[0], inslot.inputs[0]); nt.links.new(cv.outputs[0], inslot.inputs[1])
gval = nt.nodes.new("ShaderNodeValue"); gval.outputs[0].default_value = 0.1
# strength = 1 + inslot * (3.2 g - 1)
s1 = nt.nodes.new("ShaderNodeMath"); s1.operation = "MULTIPLY_ADD"; s1.inputs[1].default_value = 3.2; s1.inputs[2].default_value = -1.0; nt.links.new(gval.outputs[0], s1.inputs[0])
s2 = nt.nodes.new("ShaderNodeMath"); s2.operation = "MULTIPLY_ADD"; s2.inputs[2].default_value = 1.0; nt.links.new(inslot.outputs[0], s2.inputs[0]); nt.links.new(s1.outputs[0], s2.inputs[1])
tint = nt.nodes.new("ShaderNodeMix"); tint.data_type = "RGBA"; tint.blend_type = "MULTIPLY"; tint.inputs[7].default_value = (1.0, 0.11, 0.025, 1)
nt.links.new(inslot.outputs[0], tint.inputs[0]); nt.links.new(tg.outputs[0], tint.inputs[6])
nt.links.new(tint.outputs[2], b.inputs["Emission Color"]); nt.links.new(s2.outputs[0], b.inputs["Emission Strength"])
mesh.data.materials.clear(); mesh.data.materials.append(m)
sc.render.engine = "CYCLES"; sc.cycles.samples = 32
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.42, 0.45, 1)
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(48), 0, math.radians(-30))); bpy.context.object.data.energy = 3.0
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(70), 0, math.radians(160))); bpy.context.object.data.energy = 1.0
# the floor (L043: previews near the ground draw it)
bpy.ops.mesh.primitive_plane_add(size=8); fl = bpy.context.object; fm = bpy.data.materials.new("F"); fm.use_nodes = True
fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.23, 0.21, 1); fl.data.materials.append(fm)
bpy.ops.object.camera_add(); cam = bpy.context.object; sc.camera = cam
arm.animation_data_create(); aarm.animation_data_create(); aarm.animation_data.action = hp_act
if hasattr(aarm.animation_data, "action_slot") and hp_act.slots: aarm.animation_data.action_slot = hp_act.slots[0]
FC = {(c.data_path, c.array_index): c for c in (list(hp_act.fcurves) if hasattr(hp_act, "fcurves") else [c for l in hp_act.layers for st in l.strips for cb in st.channelbags for c in cb.fcurves])}
print("[fit] fcurves", len(FC))
HP = [pb.name for pb in arm.pose.bones if pb.name.startswith("hp_")]
for i, shot in enumerate(SHOTS.split(";")):
    clip, u, pt, az, el, mode = shot.split(","); u, pt, az, el = float(u), float(pt), float(az), float(el)
    if clip == "rest": arm.animation_data.action = None
    else:
        act = acts[clip]; arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and act.slots: arm.animation_data.action_slot = act.slots[0]
    fr = act.frame_range if clip != "rest" else (0, 0)
    f = int(fr[0] + (fr[1] - fr[0]) * u); sc.frame_set(f)
    # the puzzle clip at its own time (sampled from the accessory rig: pose values are rest-relative, same bone names)
    act_t = pt * 60
    # evaluate the accessory rig at act_t without moving the scene frame: use the action's fcurves directly
    def ev(pb_name, path, n):
        vals = []
        for k in range(n):
            fc = FC.get((f'pose.bones["{pb_name}"].{path}', k))
            vals.append(fc.evaluate(act_t) if fc else (1.0 if path != "location" and (path == "scale" or k == 0) else 0.0))
        return vals
    for nm in HP:
        pb = arm.pose.bones[nm]; pb.rotation_mode = "QUATERNION"
        pb.location = ev(nm, "location", 3); pb.rotation_quaternion = ev(nm, "rotation_quaternion", 4); pb.scale = ev(nm, "scale", 3)
    gval.outputs[0].default_value = arm.pose.bones["hp_glow"].scale[0]
    bpy.context.view_layer.update()
    A, E = math.radians(az), math.radians(el)
    dirv = Vector((math.sin(A) * math.cos(E), -math.cos(A) * math.cos(E), math.sin(E)))
    hip = arm.matrix_world @ arm.pose.bones["hp_body"].head
    if mode == "close":
        sc.render.resolution_x, sc.render.resolution_y = 480, 600; cam.data.sensor_fit = "AUTO"; cam.data.lens = 50; tgt = Vector((hip.x * 0.6, hip.y, hip.z + 0.12)); d = 1.25
    elif mode == "full":
        sc.render.resolution_x, sc.render.resolution_y = 400, 600; cam.data.sensor_fit = "AUTO"; cam.data.lens = 50; tgt = Vector((0, 0, 0.9)); d = 4.6
    else:   # battle: FOV 42 (vertical, landscape 1920x1080), 12.4 m; crop 360x480 around the hero at native pixel size
        cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(42); tgt = Vector((0, 0, 0.9)); d = 12.4
        sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    cam.location = tgt + dirv * d; cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
    if mode == "battle":
        sc.render.use_border = True; sc.render.use_crop_to_border = True
        sc.render.border_min_x, sc.render.border_max_x = 0.5 - 180 / 1920, 0.5 + 180 / 1920
        sc.render.border_min_y, sc.render.border_max_y = 0.5 - 240 / 1080 + 0.03, 0.5 + 240 / 1080 + 0.03
    else: sc.render.use_border = False
    sc.render.filepath = f"{OUT}_{i:02d}.png"; bpy.ops.render.render(write_still=True)
print("[fit] ok", HP[:3])
