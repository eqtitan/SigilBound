"""lid_paint.py IN.glb OUT.glb : repaints the flat top of Brega's bucket helm on his source body (lead review 47982472676).
The battle camera looks down on that lid, and it was a blurry green/white/pale-blue texture, brighter than the rest of him; his card
shows dark weathered steel with moss creeping over one edge. Painted per texel from the texel's own place on the lid, so it has
no seams: steel in the helm side's colour with fine wear, a darker hammered rim, moss from his right front edge (the card's)."""
import sys, bpy, numpy as np
a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0])
o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); M = o.matrix_world
im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); uv = o.data.uv_layers.active.data
top = max((M @ v.co).z for v in o.data.vertices); R3 = M.to_3x3()
lid = [p for p in o.data.polygons if (M @ p.center).z > top - 0.03 and (R3 @ p.normal).normalized().z > 0.6]
V = np.array([list(M @ o.data.vertices[i].co) for p in lid for i in p.vertices]); c = (V.max(0) + V.min(0)) / 2; rad = (V.max(0) - V.min(0))[:2].max() / 2
rng = np.random.default_rng(7)
def noise(x, y, f):   # smooth value noise on the lid plane
    g = np.random.default_rng(int(f * 100)).random((64, 64)); u, v = x * f + 32, y * f + 32; i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = u - i, v - j; fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv); G = lambda p, q: g[p % 64, q % 64]
    return (G(i, j) * (1 - fu) + G(i + 1, j) * fu) * (1 - fv) + (G(i, j + 1) * (1 - fu) + G(i + 1, j + 1) * fu) * fv
done = np.zeros((H, W), bool)
for p in lid:
    li = list(p.loop_indices)
    for k in range(1, len(li) - 1):
        T = [li[0], li[k], li[k + 1]]; U = np.array([[uv[l].uv[0] * W, uv[l].uv[1] * H] for l in T]); Q = np.array([list(M @ o.data.vertices[o.data.loops[l].vertex_index].co) for l in T])
        x0, y0 = np.floor(U.min(0)).astype(int) - 3; x1, y1 = np.ceil(U.max(0)).astype(int) + 3
        X, Y = np.meshgrid(np.arange(max(0, x0), min(W, x1)), np.arange(max(0, y0), min(H, y1))); d = np.linalg.det(np.array([U[1] - U[0], U[2] - U[0]]))
        if abs(d) < 1e-6: continue
        w1 = ((X + .5 - U[0, 0]) * (U[2, 1] - U[0, 1]) - (Y + .5 - U[0, 1]) * (U[2, 0] - U[0, 0])) / d; w2 = ((Y + .5 - U[0, 1]) * (U[1, 0] - U[0, 0]) - (X + .5 - U[0, 0]) * (U[1, 1] - U[0, 1])) / d
        e = 3.0 / np.sqrt(abs(d)); m = (w1 > -e) & (w2 > -e) & (w1 + w2 < 1 + e) & ~done[Y, X]; inn = (w1 >= 0) & (w2 >= 0) & (w1 + w2 <= 1)
        q = Q[0] + w1[..., None] * (Q[1] - Q[0]) + w2[..., None] * (Q[2] - Q[0]); u, v = (q[..., 0] - c[0]) / rad, (q[..., 1] - c[1]) / rad; r = np.hypot(u, v)
        st = 0.80 + 0.30 * noise(u, v, 3.1) + 0.22 * noise(u, v, 11.3) + 0.10 * noise(u, v, 29.7); st = np.where(r > 0.86, st * 0.72, st)
        st = np.where(np.abs(r - 0.84) < 0.02, st * 1.25, st); rgb = np.stack([0.118 * st, 0.134 * st, 0.130 * st], -1)
        edge = (-0.78 * u - 0.62 * v); g = edge + 0.55 * (noise(u, v, 4.3) - 0.5) + 0.25 * (noise(u, v, 13.1) - 0.5); k_ = np.clip((g - 0.50) / 0.14, 0, 1)[..., None]
        t = (0.65 + 0.7 * noise(u, v, 17.9))[..., None]; rgb = rgb * (1 - k_) + np.array([0.150, 0.178, 0.050]) * t * k_
        px[Y[m], X[m], :3] = rgb[m]; done[Y[m & inn], X[m & inn]] = True
im.pixels[:] = px.ravel(); im.update(); im.pack(); bpy.ops.export_scene.gltf(filepath=a[1], export_format="GLB"); print(f"[lid] {len(lid)} faces, {int(done.sum())} texels, centre {c.round(3)}, radius {rad:.3f}")
