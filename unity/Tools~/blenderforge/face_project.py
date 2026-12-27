"""Puts the concept's own face back on an image-to-3D body (Holt, 2026-12-11: TRELLIS blurred his eyes away under the helmet rim).
Free: it samples the front-view concept image the body was made from. Runs on i3d_prep's clean blend, before the rig, while the body
still stands as it was drawn. Heights are matched by anchor pairs, because the concept is drawn in perspective and the model is not.
    run face_project.py -- IN.blend OUT.blend CONCEPT.png --cx 507 --scale 480 --half 0.10 --front -0.08 \\
        --anchors 1.70:166,1.655:181,1.605:201,1.57:229,1.527:242,1.44:272 [--eyes X,Z,R --lift 1.5]
--cx / --scale: the face's middle in the image and its pixels per metre; --half: half the painted width; --front: only skin with y below.
--eyes: brighten the concept's contrast within R metres of (+-X, Z), so the eyes still read from the battle camera."""
import bpy, sys, argparse, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("img"); ap.add_argument("--cx", type=float, required=True)
ap.add_argument("--scale", type=float, required=True); ap.add_argument("--half", type=float, default=0.1); ap.add_argument("--front", type=float, default=-0.08)
ap.add_argument("--anchors", required=True); ap.add_argument("--eyes"); ap.add_argument("--lift", type=float, default=1.5)
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.open_mainfile(filepath=a.src); ob = next(o for o in bpy.data.objects if o.type == "MESH"); me = ob.data; mw = ob.matrix_world
im = bpy.data.images.load(a.img); w, h = im.size; C = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, -1)[::-1, :, :3]
tex = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE"); W, H = tex.size; T = np.array(tex.pixels[:], dtype=np.float32).reshape(H, W, -1)
an = sorted(tuple(map(float, q.split(":"))) for q in a.anchors.split(",")); zs, ys = [q[0] for q in an], [q[1] for q in an]; z0, z1 = zs[0], zs[-1]
me.calc_loop_triangles(); uv = me.uv_layers.active.data; P = [mw @ v.co for v in me.vertices]; bvh = BVHTree.FromPolygons(P, [t.vertices[:] for t in me.loop_triangles])
ss = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1)); n = 0; done = np.zeros((H, W), bool)
if a.eyes: ex, ez, er = map(float, a.eyes.split(","))
for t in me.loop_triangles:
    q = np.array([P[i][:] for i in t.vertices]); c = q.mean(0)
    if c[1] > a.front or abs(c[0]) > a.half + 0.02 or not z0 - 0.02 < c[2] < z1 + 0.02: continue
    nm = np.cross(q[1] - q[0], q[2] - q[0]); ln = np.linalg.norm(nm)
    if ln < 1e-12: continue
    face = -nm[1] / ln
    if face < 0.01: continue
    hit = bvh.ray_cast(Vector((c[0], -5, c[2])), Vector((0, 1, 0)))
    if hit[0] is None or hit[0].y < c[1] - 0.015: continue                       # something stands in front of it (a cheek guard)
    u = np.array([uv[l].uv[:] for l in t.loops]) * [W, H]; lo = np.floor(u.min(0)).astype(int) - 1; hi = np.ceil(u.max(0)).astype(int) + 2
    gx, gy = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1])); d = (u[1][1] - u[2][1]) * (u[0][0] - u[2][0]) + (u[2][0] - u[1][0]) * (u[0][1] - u[2][1])
    if abs(d) < 1e-9: continue
    b0 = ((u[1][1] - u[2][1]) * (gx + .5 - u[2][0]) + (u[2][0] - u[1][0]) * (gy + .5 - u[2][1])) / d; b1 = ((u[2][1] - u[0][1]) * (gx + .5 - u[2][0]) + (u[0][0] - u[2][0]) * (gy + .5 - u[2][1])) / d; b2 = 1 - b0 - b1
    pad = 1.2 / max(np.sqrt(abs(d)), 1); ok = (b0 > -pad) & (b1 > -pad) & (b2 > -pad) & (gx >= 0) & (gx < W) & (gy >= 0) & (gy < H)
    if not ok.any(): continue
    p = b0[ok][:, None] * q[0] + b1[ok][:, None] * q[1] + b2[ok][:, None] * q[2]; gx, gy = gx[ok], gy[ok]
    px = np.clip(a.cx + p[:, 0] * a.scale, 0, w - 1.01); py = np.clip(np.interp(p[:, 2], zs, ys), 0, h - 1.01)
    i, j = px.astype(int), py.astype(int); fx, fy = (px - i)[:, None], (py - j)[:, None]
    s = (C[j, i] * (1 - fx) + C[j, i + 1] * fx) * (1 - fy) + (C[j + 1, i] * (1 - fx) + C[j + 1, i + 1] * fx) * fy
    if a.eyes:
        k = ss(1.6 - np.hypot(np.abs(p[:, 0]) - ex, (p[:, 2] - ez) * 1.4) / er)[:, None]; s = np.clip(s * (1 - k) + (s * 1.0 + (s - 0.22) * (a.lift - 1)) * k, 0, 1)
    m = ss((a.half - np.abs(p[:, 0])) / 0.02) * ss((p[:, 2] - z0) / 0.04) * ss((z1 + 0.004 - p[:, 2]) / 0.008) * ss((face - 0.01) / 0.12); m = m[:, None]
    new = ~done[gy, gx]; gx, gy, s, m = gx[new], gy[new], s[new], m[new]; T[gy, gx, :3] = T[gy, gx, :3] * (1 - m) + s * m; done[gy, gx] = True; n += len(gx)
tex.pixels[:] = T.ravel().tolist(); tex.update(); tex.pack(); bpy.ops.wm.save_as_mainfile(filepath=a.dst); print(f"[face] {n} texels from the concept")
