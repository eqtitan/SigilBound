"""blender -b --python render_blockout.py -- DIR views|card|poses [only]     DIR holds scene.npz (clemence_blockout.py)"""
import bpy, sys, math, os, numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index("--") + 1:]; D, MODE = A[:2]; Z = np.load(os.path.join(D, "scene.npz")); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; NAMES = [str(x) for x in Z["names"]]
def mat(c, r=.6, me=0., a=1.):
    m = bpy.data.materials.new("m"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = r; b.inputs["Metallic"].default_value = me; b.inputs["Alpha"].default_value = a; nt = m.node_tree; mx = nt.nodes.new("ShaderNodeMixShader"); ge = nt.nodes.new("ShaderNodeNewGeometry"); tr = nt.nodes.new("ShaderNodeBsdfTransparent"); nt.links.new(ge.outputs["Backfacing"], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], nt.nodes["Material Output"].inputs[0]); return m   # back faces vanish, as in the game (L035)
MATS = [mat((.68, .42, .31)), mat((.050, .036, .030), .8), mat((.56, .54, .52), .34, .75), mat((.72, .42, .12), .32, .8), mat((.11, .050, .028), .7), mat((.27, .085, .030), .45), mat((.028, .022, .022), .8), mat((.03, .02, .015), .2), mat((.12, .045, .02)), mat((.75, .88, .92), .05, 0, .20), mat((.70, .66, .58), .25, .8), mat((.42, .16, .06), .35, .7), mat((.1, .08, .07))]
def figure(key, at=(0, 0), yaw=0):
    a = math.radians(yaw); R = np.array([[math.cos(a), -math.sin(a)], [math.sin(a), math.cos(a)]]); obs = []
    for i, n in enumerate(NAMES):
        V = Z[f"{key}|{i}"].astype(float); F = Z[f"F{i}"]; P = np.c_[V[:, 0], -V[:, 2], V[:, 1]]; P[:, :2] = P[:, :2] @ R.T + np.array(at); q, inv = np.unique(np.round(Z[f"bind|{i}"], 5), axis=0, return_inverse=True); inv = inv.ravel(); W = np.zeros((len(q), 3)); W[inv] = P; F = inv[F]; ok = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2]); F = F[ok]
        me = bpy.data.meshes.new(n); me.from_pydata(W.tolist(), [], F.tolist()); [me.materials.append(m) for m in MATS]; me.polygons.foreach_set("material_index", Z[f"m{i}"][ok].astype("i4")); me.polygons.foreach_set("use_smooth", [True] * len(F)); o = bpy.data.objects.new(n, me); sc.collection.objects.link(o); obs.append(o)
        if n.startswith(("sword", "shield")) or "disc" in n or "roundel" in n or n == "clasp": md = o.modifiers.new("e", "EDGE_SPLIT"); md.split_angle = math.radians(40)
    return obs
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]; tc = nt.nodes.new("ShaderNodeTexCoord"); sp = nt.nodes.new("ShaderNodeSeparateXYZ"); rp = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(tc.outputs["Generated"], sp.inputs[0]); nt.links.new(sp.outputs[2], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); rp.color_ramp.elements[0].color = (.20, .17, .15, 1); rp.color_ramp.elements[1].color = (.95, .92, .88, 1); bg.inputs[1].default_value = .8
for e, rot in ((3.0, (50, 0, -35)), (1.0, (62, 0, 140))): l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = .15; o = bpy.data.objects.new("s", l); o.rotation_euler = [math.radians(x) for x in rot]; sc.collection.objects.link(o)
bpy.ops.mesh.primitive_plane_add(size=60); bpy.context.object.data.materials.append(mat((.30, .29, .28), .9))
cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; sc.view_settings.view_transform = "Standard"; sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 12
def shoot(f, cx, cz, wide, px, el=3): t = Vector((cx, 0, cz)); e = math.radians(el); co.location = t + Vector((0, -12 * math.cos(e), 12 * math.sin(e))); co.rotation_euler = (t - co.location).to_track_quat("-Z", "Y").to_euler(); cam.ortho_scale = wide; sc.render.resolution_x, sc.render.resolution_y = px; sc.render.filepath = os.path.join(D, f); bpy.ops.render.render(write_still=True)
if MODE == "views":
    k = A[2] if len(A) > 2 else "card"
    for i, y in enumerate((0, 40, 90, 180)): figure(k, (i * 1.45, 0), y)
    shoot("views.png", 2.18, .92, 5.9, (1900, 660))
elif MODE == "card": figure("card", (0, 0), 24); shoot("cardview.png", .055, 1.295, 1.14, (768, 1024), 2)
else:
    ks = [k[:-2] for k in Z.files if "@" in k and k.endswith("|0")]
    for i, k in enumerate(ks): figure(k, ((i % 3) * 2.0, 0), 35) if i < 3 else figure(k, ((i % 3) * 2.0 + 8, 0), 35)
    shoot("poses1.png", 2.0, .85, 6.2, (1500, 560)); shoot("poses2.png", 10.0, .85, 6.2, (1500, 560))
