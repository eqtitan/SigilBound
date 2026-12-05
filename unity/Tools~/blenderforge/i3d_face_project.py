"""Repaint the front of a raw image-to-3D body's head from the image it was generated from (after P0, before i3d_prep).

    bpyenv/Scripts/python i3d_face_project.py BODY.glb CUT.png OUT.glb [--zmin 0.80] [--xmax 0.12] [--facing 0.3] [--feather 0.03]

Why (Brega, 2026-12-05): in a strict T-pose image the head is small (about 100 px wide), and TRELLIS paints it as a smear:
the helm's eye slots, nasal plate and mouth were gone, while the image itself shows them crisply. The image is the exact
front view the mesh was built from, so its opaque box registers to the mesh's box in x and z. Every texel of the head
region (above --zmin of the height, within --xmax of the height from the mid-line) whose surface faces the camera takes
the image's colour, blended by how squarely it faces (--facing = the cosine where the blend starts) and feathered at the
region's edge (--feather, fraction of the height). Geometry, UVs and every other texel are untouched, so a P0 PASS stays valid.
The body must face -Y (TRELLIS default); check the result from the front and the side before rigging.
"""
import bpy, sys, argparse, numpy as np
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("body"); ap.add_argument("cut"); ap.add_argument("out")
ap.add_argument("--zmin", type=float, default=0.80); ap.add_argument("--xmax", type=float, default=0.12)
ap.add_argument("--facing", type=float, default=0.3); ap.add_argument("--feather", type=float, default=0.03)
a = ap.parse_args(sys.argv[1:])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a.body)
o = next(x for x in bpy.context.scene.objects if x.type == "MESH"); me = o.data; mw = o.matrix_world
img = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
W, H = img.size; px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)
V = np.array([mw @ v.co for v in me.vertices]); lo, hi = V.min(0), V.max(0); HT = hi[2] - lo[2]
me.calc_loop_triangles()
cut = np.asarray(Image.open(a.cut).convert("RGBA")).astype(np.float32) / 255
al = cut[..., 3] > 0.5; rows = np.nonzero(al.any(1))[0]; cols = np.nonzero(al.any(0))[0]
r0, r1, c0, c1 = rows[0], rows[-1], cols[0], cols[-1]
def sample(x, z):   # mesh x (screen right = +x for a body facing -Y), z up -> image colour (bilinear), alpha
    u = c0 + (x - lo[0]) / (hi[0] - lo[0]) * (c1 - c0); v = r1 - (z - lo[2]) / HT * (r1 - r0)
    u = np.clip(u, 0, cut.shape[1] - 1.001); v = np.clip(v, 0, cut.shape[0] - 1.001)
    u0, v0 = np.floor(u).astype(int), np.floor(v).astype(int); fu, fv = (u - u0)[..., None], (v - v0)[..., None]
    c = cut[v0, u0] * (1 - fu) * (1 - fv) + cut[v0, u0 + 1] * fu * (1 - fv) + cut[v0 + 1, u0] * (1 - fu) * fv + cut[v0 + 1, u0 + 1] * fu * fv
    return c
srgb2lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
zmin = lo[2] + HT * a.zmin; xmax = HT * a.xmax; fe = HT * a.feather; cx = (lo[0] + hi[0]) / 2
uvl = me.uv_layers.active.data; nrm_m = mw.to_3x3()
painted = 0
for t in me.loop_triangles:
    P = np.array([V[i] for i in t.vertices])
    if P[:, 2].max() < zmin or np.abs(P[:, 0] - cx).min() > xmax: continue
    n = np.array(nrm_m @ t.normal); n /= np.linalg.norm(n) + 1e-12; face = -n[1]                 # facing the -Y camera
    if face <= a.facing: continue
    UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
    x0, x1 = int(np.floor(UV[:, 0].min())), int(np.ceil(UV[:, 0].max())); y0, y1 = int(np.floor(UV[:, 1].min())), int(np.ceil(UV[:, 1].max()))
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    d = (UV[1, 1] - UV[2, 1]) * (UV[0, 0] - UV[2, 0]) + (UV[2, 0] - UV[1, 0]) * (UV[0, 1] - UV[2, 1])
    if abs(d) < 1e-9: continue
    w0 = ((UV[1, 1] - UV[2, 1]) * (xs - UV[2, 0]) + (UV[2, 0] - UV[1, 0]) * (ys - UV[2, 1])) / d
    w1 = ((UV[2, 1] - UV[0, 1]) * (xs - UV[2, 0]) + (UV[0, 0] - UV[2, 0]) * (ys - UV[2, 1])) / d
    w2 = 1 - w0 - w1; inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
    if not inside.any(): continue
    X = w0 * P[0, 0] + w1 * P[1, 0] + w2 * P[2, 0]; Z = w0 * P[0, 2] + w1 * P[1, 2] + w2 * P[2, 2]
    c = sample(X, Z)
    k = np.clip((face - a.facing) / (0.75 - a.facing), 0, 1)                                      # squarely facing = full
    k = k * np.clip((Z - zmin) / fe, 0, 1) * np.clip((xmax - np.abs(X - cx)) / fe, 0, 1) * (c[..., 3] > 0.9)
    k = np.where(inside, k, 0)[..., None]
    yy = np.clip(ys.astype(int), 0, H - 1); xx = np.clip(xs.astype(int), 0, W - 1)
    px[yy, xx, :3] = px[yy, xx, :3] * (1 - k) + srgb2lin(c[..., :3]) * k if img.colorspace_settings.name != "sRGB" else px[yy, xx, :3] * (1 - k) + c[..., :3] * k
    painted += int((k[..., 0] > 0.5).sum())
img.pixels.foreach_set(px.ravel()); img.update(); img.pack()
for x in bpy.context.selected_objects: x.select_set(False)
o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB", use_selection=True, export_yup=True)
print(f"[face] painted about {painted} texels of {W}x{H} from {a.cut}; wrote {a.out}")
