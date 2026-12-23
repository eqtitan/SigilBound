"""blender -b --python render_blockout.py -- DIR views|card|poses [only]     DIR holds scene.npz (clemence_blockout.py)"""
import bpy, sys, math, os, numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index("--") + 1:]; D, MODE = A[:2]; Z = np.load(os.path.join(D, "scene.npz")); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; NAMES = [str(x) for x in Z["names"]]
def mat(c, r=.6, me=0., a=1., img=None):
    m = bpy.data.materials.new("m"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = r; b.inputs["Metallic"].default_value = me; b.inputs["Alpha"].default_value = a; b.inputs["Specular IOR Level"].default_value = (.03 if img == "hair.png" else .15) if img else .5; t = m.node_tree.nodes.new("ShaderNodeTexImage") if img else None
    if img: t.image = bpy.data.images.load(os.path.join(D, img)); m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    nt = m.node_tree; mx = nt.nodes.new("ShaderNodeMixShader"); ge = nt.nodes.new("ShaderNodeNewGeometry"); tr = nt.nodes.new("ShaderNodeBsdfTransparent"); nt.links.new(ge.outputs["Backfacing"], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], nt.nodes["Material Output"].inputs[0]); return m   # back faces vanish, as in the game (L035)
MATS = [mat((.68, .42, .31), img="skin.png"), mat((.050, .036, .030), .8), mat((.56, .54, .52), .34, .75), mat((.72, .42, .12), .32, .8), mat((.11, .050, .028), .7), mat((.27, .085, .030), .7, img="hair.png"), mat((.028, .022, .022), .8), mat((.03, .02, .015), .25, img="eyes.png"), mat((.035, .013, .007), .8), mat((.75, .88, .92), .05, 0, .20), mat((.70, .66, .58), .25, .8), mat((.42, .16, .06), .35, .7), mat((.1, .08, .07))]
def armour():                                                    # stage 3's maps: colour, metal and smoothness, normals
    m = mat((.6, .6, .6), .4, .8, img="armour_albedo.png"); nt = m.node_tree; b = nt.nodes["Principled BSDF"]; b.inputs["Specular IOR Level"].default_value = .5; im = lambda f: (lambda t: (setattr(t, "image", bpy.data.images.load(os.path.join(D, f))), setattr(t.image.colorspace_settings, "name", "Non-Color"), t)[2])(nt.nodes.new("ShaderNodeTexImage"))
    a = im("armour_mat.png"); sp = nt.nodes.new("ShaderNodeSeparateColor"); iv = nt.nodes.new("ShaderNodeInvert"); nt.links.new(a.outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[0], b.inputs["Metallic"]); nt.links.new(sp.outputs[1], iv.inputs[1]); nt.links.new(iv.outputs[0], b.inputs["Roughness"])
    n = im("armour_normal.png"); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], b.inputs["Normal"]); return m
if os.path.exists(os.path.join(D, "armour_albedo.png")): MATS.append(armour())
def figure(key, at=(0, 0), yaw=0):
    a = math.radians(yaw); R = np.array([[math.cos(a), -math.sin(a)], [math.sin(a), math.cos(a)]]); obs = []
    for i, n in enumerate(NAMES):
        V = Z[f"{key}|{i}"].astype(float); F = Z[f"F{i}"]; P = np.c_[V[:, 0], -V[:, 2], V[:, 1]]; P[:, :2] = P[:, :2] @ R.T + np.array(at); q, inv = np.unique(np.round(Z[f"bind|{i}"], 5), axis=0, return_inverse=True); inv = inv.ravel(); W = np.zeros((len(q), 3)); W[inv] = P; F = inv[F]; ok = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2]); F = F[ok]
        me = bpy.data.meshes.new(n); me.from_pydata(W.tolist(), [], F.tolist()); G = Z[f"F{i}"][ok]; [me.materials.append(m) for m in MATS]; me.polygons.foreach_set("material_index", Z[f"m{i}"][ok].astype("i4")); uvl = me.uv_layers.new(name="u") if f"uv{i}" in Z.files else None
        if uvl: uu = Z[f"uv{i}"][G.ravel()].copy(); uu[:, 1] = 1 - uu[:, 1]; uvl.data.foreach_set("uv", uu.ravel())
        me.polygons.foreach_set("use_smooth", [True] * len(F))
        if f"N{i}" in Z.files and key == "bind": N = Z[f"N{i}"]; me.normals_split_custom_set((np.c_[N[:, 0], -N[:, 2], N[:, 1]] * 1.)[G.ravel()].tolist())
        if f"N{i}" in Z.files and key != "bind": N = Z[f"{key}_N{i}"]; N = np.c_[N[:, 0], -N[:, 2], N[:, 1]]; N[:, :2] = N[:, :2] @ R.T; me.normals_split_custom_set(N[G.ravel()].tolist())
        o = bpy.data.objects.new(n, me); sc.collection.objects.link(o); obs.append(o)
        if n.startswith(("sword", "shield")) or "disc" in n or "roundel" in n or n == "clasp": md = o.modifiers.new("e", "EDGE_SPLIT"); md.split_angle = math.radians(40)
    return obs
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]; tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); rp = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(tc.outputs["Generated"], sp.inputs[0]); nt.links.new(sp.outputs[2], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); rp.color_ramp.elements[0].color = (.20, .17, .15, 1); rp.color_ramp.elements[1].color = (.95, .92, .88, 1); bg.inputs[1].default_value = .8
for e, rot in ((3.0, (50, 0, -35)), (1.0, (62, 0, 140))): l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = .15; o = bpy.data.objects.new("s", l); o.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(o)
bpy.ops.mesh.primitive_plane_add(size=60); bpy.context.object.data.materials.append(mat((.30, .29, .28), .9))
cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; sc.view_settings.view_transform = "Standard"; sc.render.engine = "CYCLES"; sc.cycles.samples = 24 if "--fine" in A else 10; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 12
ZOFF = float(A[A.index("--at") + 1]) if "--at" in A else 0.   # a hero of another height: everything looks this much higher or lower
def shoot(f, cx, cz, wide, px, el=3): cz += ZOFF; t = Vector((cx, 0, cz)); e = math.radians(el); co.location = t + Vector((0, -12 * math.cos(e), 12 * math.sin(e))); co.rotation_euler = (t - co.location).to_track_quat("-Z", "Y").to_euler(); cam.ortho_scale = wide; sc.render.resolution_x, sc.render.resolution_y = px; sc.render.resolution_percentage = 100 if "--fine" in A else 72; sc.render.filepath = os.path.join(D, f); bpy.ops.render.render(write_still=True)
if MODE == "views":
    k = A[2] if len(A) > 2 else "card"
    for i, y in enumerate((0, 40, 90, 180)): figure(k, (i * 1.45, 0), y)
    shoot("views.png", 2.18, .92, 5.9, (1900, 660))
elif MODE == "card": figure("card", (0, 0), float(A[A.index("--yaw") + 1]) if "--yaw" in A else 24); shoot("cardview.png", .055, 1.295, 1.14, (768, 1024), 2)
elif MODE == "chest":                                            # the armour close up: front as on the card, side, back
    for i, y in enumerate((24, 75, 180)): figure("card", (i * 3, 0), y); shoot(f"chest{i}.png", i * 3 + (.04 if i < 1 else 0), 1.30, .78, (900, 1000), 4)
elif MODE == "legs":
    for i, y in enumerate((24, 90, 170)): figure("card", (i * 3, 0), y); shoot(f"legs{i}.png", i * 3, .50, 1.05, (640, 1000), 4)
elif MODE == "bent":                                             # hips and knees in the four hardest poses
    for i, (q, y) in enumerate((("Sword_Idle@0.3", 20), ("Sword_Attack@0.42", 35), ("Jog_Fwd_Loop@0.3", 40), ("Hit_Kneel@0.55", 20))): figure(q, (i * 1.6, 0), y)
    shoot("bent.png", 2.4, .62, 6.2, (2000, 480), 4)
elif MODE == "cardlight":                                        # the card's own light (gold behind, a warm key, a strong rim on her left): the fair way to compare with a painting
    for o in [o for o in sc.objects if o.type == "LIGHT"]: bpy.data.objects.remove(o)
    for e, rot, c in ((2.2, (58, 0, -30), (1, .80, .56)), (4.5, (75, 0, 128), (1, .74, .36)), (2.0, (70, 0, -140), (1, .70, .32))): l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = .2; l.color = c; o = bpy.data.objects.new("s", l); o.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(o)
    [nt.links.remove(x) for x in list(bg.inputs[0].links)]; bg.inputs[0].default_value = (.62, .36, .10, 1); bg.inputs[1].default_value = .62; body = "--body" in A; figure("card", (0, 0), 24 if body else 16); shoot("cardbody.png", .055, 1.295, 1.14, (768, 1024), 2) if body else shoot("cardlight.png", .0, 1.62, .42, (700, 760), 0)
elif MODE == "bust":                                             # head and collar at the card's own turn of the head
    for i, y in enumerate((22, 0, -35, 90)): figure("card", (i * 3, 0), y - 6 if i < 3 else y); shoot(f"bust{i}.png", i * 3 + (.0 if i < 3 else -.02), 1.62, .42, (700, 760), 0)
else:
    ks = [k[:-2] for k in Z.files if "@" in k and k.endswith("|0")]
    for i, k in enumerate(ks): figure(k, ((i % 3) * 2.0, 0), -35 if "--left" in A else 35) if i < 3 else figure(k, ((i % 3) * 2.0 + 8, 0), 35)
    shoot("poses1.png", 2.0, .85, 6.2, (1500, 560)); shoot("poses2.png", 10.0, .85, 6.2, (1500, 560))
