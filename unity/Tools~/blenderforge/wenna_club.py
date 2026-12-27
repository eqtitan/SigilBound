"""wenna_club.py OUT.glb [TRIS] : Wenna's coral club modelled to her card (2026-12-11), one closed piece, length 1 along Z, coral up.
Three generated clubs came back hollow: open coral, slits along the shaft, a torn butt. Here a twisted driftwood shaft and
branching coral are laid out as strings of balls, fused by a voxel remesh (so nothing is open), then painted by position."""
import sys, bpy, bmesh, numpy as np
from mathutils import Vector, Matrix
out = sys.argv[1]; TRIS = int(sys.argv[2]) if len(sys.argv) > 2 else 2800; rng = np.random.default_rng(11)
bpy.ops.wm.read_factory_settings(use_empty=True)
wood = [(-.50, .030), (-.485, .040), (-.46, .040), (-.43, .030), (-.38, .0255), (-.25, .026), (-.10, .029), (.05, .035), (.17, .045), (.25, .052), (.30, .046), (.33, .030)]
balls = []   # (centre, radius, coral 0/1)
for z in np.arange(-.50, .331, .008):
    r = np.interp(z, *zip(*wood)); c = np.array([.006 * np.sin(z * 9), .006 * np.cos(z * 7), z]); balls.append((c, r * .93, 0))
    for j in range(3):   # three twisted ridges
        a = j * 2.094 + z * 9; balls.append((c + r * .42 * np.array([np.cos(a), np.sin(a), 0]), r * .70, 0))
def branch(p, d, length, r0, depth):
    d = d / np.linalg.norm(d); n = max(4, int(length / .007)); bend = rng.normal(0, .35, 3); r0 = r0 * 1.22
    for i in range(n):
        t = i / (n - 1); balls.append((p.copy(), r0 * (1 - .38 * t), 1)); d = d + bend * .06 + np.array([0, 0, .035]); d /= np.linalg.norm(d); p = p + d * length / n
        if depth and i in (int(n * .42), int(n * .68)):
            s = np.cross(d, rng.normal(size=3)); s /= np.linalg.norm(s); branch(p.copy(), d * .75 + s * .85, length * .42, r0 * .62, depth - 1)
for i in range(7): a = i * 2 * np.pi / 7 + .2; branch(np.array([.030 * np.cos(a), .030 * np.sin(a), .25]), np.array([np.cos(a) * .62, np.sin(a) * .62, 1.]), .19 + .03 * (i % 2), .0175, 1)
for i in range(3): a = i * 2.094 + .6; branch(np.array([.012 * np.cos(a), .012 * np.sin(a), .29]), np.array([np.cos(a) * .22, np.sin(a) * .22, 1.]), .20, .0185, 1)
for z, a in ((.215, .3), (.19, 2.2), (.205, 4.1), (.14, 1.1), (.12, 3.3), (.10, 5.2), (.05, 2.6), (.03, .2)):   # coral buds on the shaft
    r = np.interp(z, *zip(*wood)); e = np.array([np.cos(a), np.sin(a), .35]); c = np.array([0, 0, z]) + e * r * .95
    for t in (0, .5, 1): balls.append((c + e * .016 * t, .012 - .003 * t, 1))
me = bpy.data.meshes.new("club"); bm = bmesh.new()
for c, r, k in balls: bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r, matrix=Matrix.Translation(Vector(c)))
bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("club", me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
for kind, kw in (("REMESH", dict(mode="VOXEL", voxel_size=.0045)), ("SMOOTH", dict(iterations=5, factor=.5))):
    m = o.modifiers.new("m", kind); [setattr(m, a, b) for a, b in kw.items()]; bpy.ops.object.modifier_apply(modifier="m")
m = o.modifiers.new("d", "DECIMATE"); m.ratio = TRIS / sum(len(p.vertices) - 2 for p in o.data.polygons); bpy.ops.object.modifier_apply(modifier="d")
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode="OBJECT"); bpy.ops.object.shade_smooth()
me = o.data; me.calc_loop_triangles(); P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers.active.data]); W = H = 1024; pos = np.full((H, W, 3), np.nan, np.float32)
for pad in (4, 0):
    for t in me.loop_triangles:
        u = uv[list(t.loops)] * [W, H]; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
        if abs(d) < 1e-9: continue
        x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + pad, [W, H]); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) + .01
        m = (b > -e) & (c > -e) & (b + c < 1 + e); A = P[list(t.vertices)]; pos[y0:y1, x0:x1][m] = A[0] + b[m][:, None] * (A[1] - A[0]) + c[m][:, None] * (A[2] - A[0])
I = np.argwhere(~np.isnan(pos[..., 0])); q = pos[I[:, 0], I[:, 1]]; B = np.array([c for c, r, k in balls]); R = np.array([r for c, r, k in balls]); K = np.array([k for c, r, k in balls]); dw = np.empty(len(q)); dc = dw.copy()
for s in range(0, len(q), 8000):
    D = np.sqrt(((q[s:s + 8000, None] - B[None]) ** 2).sum(-1)) - R; dw[s:s + 8000] = D[:, K == 0].min(1); dc[s:s + 8000] = D[:, K == 1].min(1)
S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); ang = np.arctan2(q[:, 1], q[:, 0]); z = q[:, 2]; noise = sum(np.sin(q @ rng.normal(0, f, 3) + rng.uniform(0, 6)) for f in (40, 70, 110, 160)) / 4
grain = .5 + .5 * np.sin(3 * (ang - z * 9) + 1.2 * noise); fine = .5 + .5 * np.sin(11 * (ang - z * 9) + 3 * noise)
woodc = np.array([.105, .175, .185]) * (.55 + .55 * grain + .22 * fine + .12 * noise)[:, None]
tip = S(.36, .48, z + .4 * (np.hypot(q[:, 0], q[:, 1]) - .05)); coralc = (np.array([.50, .105, .085]) * (1 - tip[:, None]) + np.array([.70, .25, .20]) * tip[:, None]) * (.95 + .16 * noise)[:, None]
w = S(-.0015, .0025, dw - dc); w = np.maximum(w, S(.55, .75, noise + .9 * S(.02, .24, z) - .25) * (z > 0) * .9); col = woodc * (1 - w[:, None]) + coralc * w[:, None]
px = np.ones((H, W, 4), np.float32); px[..., :3] = [.1, .16, .17]; px[I[:, 0], I[:, 1], :3] = np.clip(col, .02, 1); im = bpy.data.images.new("club_albedo", W, H); im.pixels[:] = px.ravel(); im.pack()
mat = bpy.data.materials.new("club"); mat.use_nodes = True; nt = mat.node_tree; tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = im; bs = nt.nodes["Principled BSDF"]; nt.links.new(tx.outputs["Color"], bs.inputs["Base Color"]); bs.inputs["Roughness"].default_value = .8; me.materials.clear(); me.materials.append(mat)
bm = bmesh.new(); bm.from_mesh(me); print("[club] tris", len(bm.faces), "open edges", sum(1 for e in bm.edges if len(e.link_faces) != 2), "size", np.ptp(P, 0).round(3)); bm.free()
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB")
