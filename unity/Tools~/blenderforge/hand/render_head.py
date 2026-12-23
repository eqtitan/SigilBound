"""blender -b --python render_head.py -- DIR      card.png (the card's own camera and crop), front, threequarter, side, back .png"""
import bpy, sys, os, math, numpy as np
D = sys.argv[sys.argv.index("--") + 1]; Z = np.load(os.path.join(D, "head.npz")); cam = Z["cam"]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def rot(y, p, r): c, s = math.cos, math.sin; return np.array([[c(r), -s(r), 0], [s(r), c(r), 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, c(p), -s(p)], [0, s(p), c(p)]]) @ np.array([[c(y), 0, s(y)], [0, 1, 0], [-s(y), 0, c(y)]])
def mat(img=None, col=(0, 0, 0), rough=.6, spec=.3):
    m = bpy.data.materials.new("m"); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Specular IOR Level"].default_value = spec
    if img: t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(D, img)); nt.links.new(t.outputs[0], b.inputs["Base Color"])
    mx = nt.nodes.new("ShaderNodeMixShader"); ge = nt.nodes.new("ShaderNodeNewGeometry"); tr = nt.nodes.new("ShaderNodeBsdfTransparent"); nt.links.new(ge.outputs["Backfacing"], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(tr.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], nt.nodes["Material Output"].inputs[0]); return m
MT = [mat(col=(.060, .024, .013), rough=.8, spec=.1), mat("eyes.png", rough=.25), mat("skin.png", rough=.62, spec=.25), mat("hair.png", rough=.75, spec=.03)]; obs = []
def put(R):
    [bpy.data.objects.remove(o) for o in obs]; obs.clear()
    for i in range(4):
        V, F, U = Z[f"V{i}"], Z[f"F{i}"], Z[f"U{i}"]; P = V @ R.T; P = np.c_[P[:, 0], -P[:, 2], P[:, 1]]; q, inv = np.unique(V.round(5), axis=0, return_inverse=True); inv = inv.ravel(); W = np.zeros((len(q), 3)); W[inv] = P; G = inv[F]; ok = (G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 0] != G[:, 2]); G, F = G[ok], F[ok]; _, u1 = np.unique(np.sort(G, 1), axis=0, return_index=True); u1.sort(); G, F = G[u1], F[u1]
        me = bpy.data.meshes.new("m"); me.from_pydata(W.tolist(), [], G.tolist()); l = me.uv_layers.new(name="u"); uu = U[F.ravel()].copy(); uu[:, 1] = 1 - uu[:, 1]; l.data.foreach_set("uv", uu.ravel()); me.materials.append(MT[i]); me.polygons.foreach_set("use_smooth", [True] * len(G))
        if i == 3: N = Z["N3"] @ R.T; N = np.c_[N[:, 0], -N[:, 2], N[:, 1]]; me.normals_split_custom_set(N[F.ravel()].tolist())
        o = bpy.data.objects.new("m", me); sc.collection.objects.link(o); obs.append(o)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.62, .52, .44, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .75
for e, r, c in ((2.4, (.95, 0, .65), (1, .93, .82)), (1.0, (1.25, 0, -2.5), (1, .75, .45)), (.8, (1.25, 0, 2.5), (1, .75, .45))): l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = .3; l.color = c; o = bpy.data.objects.new("s", l); o.rotation_euler = r; sc.collection.objects.link(o)
c = bpy.data.cameras.new("c"); c.type = "ORTHO"; co = bpy.data.objects.new("c", c); sc.collection.objects.link(co); sc.camera = co; sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 24; sc.view_settings.view_transform = "Standard"; co.rotation_euler = (math.pi / 2, 0, 0); sc.render.resolution_x, sc.render.resolution_y = 750, 800
def shoot(n): sc.render.filepath = os.path.join(D, n); bpy.ops.render.render(write_still=True)
c.ortho_scale = 160 / cam[3]; co.location = ((183 - cam[4]) / cam[3], -3, (cam[5] - 142) / cam[3]); put(rot(*cam[:3])); shoot("card.png"); co.location = (0, -3, 1.645)
for n, y in (("front", 0), ("threequarter", -35), ("side", 90), ("back", 180)): put(rot(math.radians(y), 0, 0)); shoot(n + ".png")
