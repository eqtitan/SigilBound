"""Action-set review frames (hero action sets by rarity, docs/sigilbound/standards/ACTION_SETS.md): a hero GLB posed with
clips from a ubc_anims-style clip file, rendered from four cameras per frame - hero page front and back, battle camera
front and back (azimuth 55, elevation 33, as the clip tour). The clips are retargeted in world space (each bone takes the
reference skeleton's world rotation change from its rest), so image-to-3D heroes with their own rest pose (rest_fit) are
posed close to the game's rest fix; kit heroes share the skeleton exactly. Spring bones (capes, hair) do not simulate here:
the real build is the proof (L004). Offline preview only.

    blender --background --python action_review.py -- HERO.glb ANIMS.glb OUT_DIR CLIP[,CLIP...] [step=2] [size=260]
Writes OUT_DIR/<clip>/<view>_<frame>.png and OUT_DIR/<clip>.json (frames, fps). action_gif.py builds the GIFs.
"""
import bpy, sys, os, re, json, math
from mathutils import Matrix, Vector, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
HERO, ANIMS, OUT, CLIPS = os.path.abspath(argv[0]), os.path.abspath(argv[1]), os.path.abspath(argv[2]), argv[3].split(",")
opts = dict(a.split("=") for a in argv[4:] if "=" in a)
STEP, SIZE = int(opts.get("step", 2)), int(opts.get("size", 260))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = 30

bpy.ops.import_scene.gltf(filepath=ANIMS)
ref = next(o for o in bpy.data.objects if o.type == "ARMATURE"); ref.name = "REF"
for o in [o for o in bpy.data.objects if o.type == "MESH"]: bpy.data.objects.remove(o, do_unlink=True)
acts = {}
for a in bpy.data.actions:
    acts[re.sub(r"_Armature$", "", re.sub(r"\.\d{3}$", "", a.name.split("|")[-1]))] = a
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=HERO)
new = [o for o in bpy.data.objects if o not in before]
hero = next(o for o in new if o.type == "ARMATURE")
if hero.animation_data: hero.animation_data.action = None
ref.hide_render = True

# albedo next to the GLB (the game applies it; the GLBs carry no images)
base = os.path.splitext(HERO)[0]
alb = next((base + s for s in ("_albedo.jpg", "_albedo.png") if os.path.exists(base + s)), None)
if alb:
    img = bpy.data.images.load(alb)
    for o in new:
        if o.type != "MESH": continue
        m = bpy.data.materials.new("alb"); m.use_nodes = True
        nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]; tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.6
        o.data.materials.clear(); o.data.materials.append(m)

upd = lambda: bpy.context.view_layer.update()
names = [b.name for b in hero.data.bones if b.name in ref.data.bones]
order = []  # parents first
def walk(b):
    if b.name in ref.data.bones: order.append(b.name)
    for c in b.children: walk(c)
for b in hero.data.bones:
    if b.parent is None: walk(b)
def wq(obj, m): return (obj.matrix_world @ m).to_quaternion()
ref_rest = {n: wq(ref, ref.data.bones[n].matrix_local) for n in order}
hero_rest = {n: wq(hero, hero.data.bones[n].matrix_local) for n in order}
pel = "pelvis"
ref_pel0 = (ref.matrix_world @ ref.data.bones[pel].matrix_local).translation.copy()
hero_pel0 = (hero.matrix_world @ hero.data.bones[pel].matrix_local).translation.copy()
scale = hero_pel0.z / max(0.01, ref_pel0.z)

def pose_frame():
    for pb in hero.pose.bones: pb.matrix_basis = Matrix()
    upd()
    for n in order:
        rp = ref.pose.bones[n]; d = wq(ref, rp.matrix) @ ref_rest[n].inverted()
        target = d @ hero_rest[n]
        pb = hero.pose.bones[n]
        w = hero.matrix_world @ pb.matrix
        if n == pel:
            t = (ref.matrix_world @ rp.matrix).translation - ref_pel0
            pos = hero_pel0 + t * scale
        else:
            pos = w.translation
        sx = w.to_scale()
        m = Matrix.Translation(pos) @ target.to_matrix().to_4x4() @ Matrix.Diagonal((*sx, 1))
        pb.matrix = hero.matrix_world.inverted() @ m
        upd()

# light, world, floor
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.34, 0.4, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
for rot, en in (((50, 0, 35), 3.2), ((60, 0, 215), 1.6)):
    L = bpy.data.lights.new("sun", "SUN"); L.energy = en; o = bpy.data.objects.new("sun", L); sc.collection.objects.link(o)
    o.rotation_euler = [math.radians(v) for v in rot]
bpy.ops.mesh.primitive_plane_add(size=12); fl = bpy.context.object
fm = bpy.data.materials.new("floor"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.2, 0.22, 0.2, 1); fl.data.materials.append(fm)
# Workbench (textured solid, studio light, shadows): fast enough for every frame of every clip; motion review only.
sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_shadows = True; sh.show_cavity = False
sh.cavity_type = "WORLD"; sh.background_type = "VIEWPORT"; sh.background_color = (0.3, 0.32, 0.38)
sc.display.shadow_focus = 0.4; sc.display.render_aa = "8"
sc.render.resolution_x, sc.render.resolution_y = SIZE, int(SIZE * 1.25)
sc.render.film_transparent = False

hgt = max(1.2, (hero.matrix_world @ hero.data.bones["Head"].matrix_local).translation.z + 0.25) if "Head" in hero.data.bones else 1.9
cams = {}
# front = -Y; azimuth measured from the front toward the hero's left (+X)
for view, (az, el, dist, look, lens) in {
    "page_front": (12, 8, 4.4, 0.6, 50), "page_back": (192, 8, 4.4, 0.6, 50),
    "battle_front": (55, 33, 5.4, 0.5, 50), "battle_back": (235, 33, 5.4, 0.5, 50),
}.items():
    c = bpy.data.cameras.new(view); c.lens = lens; o = bpy.data.objects.new(view, c); sc.collection.objects.link(o)
    a, e = math.radians(az), math.radians(el)
    tgt = Vector((0, -0.25, hgt * look))
    o.location = tgt + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist * hgt / 1.9
    o.rotation_euler = (tgt - o.location).to_track_quat("-Z", "Y").to_euler()
    cams[view] = o

for clip in CLIPS:
    act = acts.get(clip)
    if act is None: print("[review] missing clip", clip, flush=True); continue
    ad = ref.animation_data or ref.animation_data_create(); ad.action = act
    if hasattr(ad, "action_slot") and getattr(act, "slots", None): ad.action_slot = act.slots[0]
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    d = os.path.join(OUT, clip); os.makedirs(d, exist_ok=True)
    frames = list(range(f0, f1 + 1, STEP))
    if frames[-1] != f1: frames.append(f1)
    for f in frames:
        sc.frame_set(f); pose_frame()
        for view, cam in cams.items():
            sc.camera = cam; sc.render.filepath = os.path.join(d, f"{view}_{f:03d}.png")
            bpy.ops.render.render(write_still=True)
    json.dump({"clip": clip, "frames": frames, "fps": 30, "step": STEP}, open(os.path.join(OUT, clip + ".json"), "w"))
    print("[review]", clip, len(frames), "frames", flush=True)
