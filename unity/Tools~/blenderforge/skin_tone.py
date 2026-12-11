"""skin_tone.py IN.glb OUT.glb --beyond X [--gain R,G,B] [--wrap] [--even] : recolours lilac skin past |x| > X (metres at 1.85 m) to a weathered tan.
TRELLIS painted Kettle's fists pale lilac beside a tan face. Only texels whose blue is over their green are touched, so the
olive wrist bandage keeps its own colour; light and dark of the paint stay."""
import sys, bpy, numpy as np
a = sys.argv[1:]; X = float(a[a.index("--beyond") + 1]); G = np.array([float(v) for v in (a[a.index("--gain") + 1] if "--gain" in a else "1.12,0.86,0.66").split(",")])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0]); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = o.data; me.calc_loop_triangles()
P = np.array([list(o.matrix_world @ v.co) for v in me.vertices]); k = 1.85 / np.ptp(P[:, 2]); P *= k; uv = np.array([l.uv[:] for l in me.uv_layers.active.data])
im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); m = np.zeros((H, W), bool)
for t in me.loop_triangles:
    if np.abs(P[list(t.vertices)][:, 0]).min() < X: continue
    u = uv[list(t.loops)] * [W, H]; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
    if abs(d) < 1e-9: continue
    x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - 2, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 3, [W, H]); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
    b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = 2 / np.sqrt(abs(d)); m[y0:y1, x0:x1] |= (b > -e) & (c > -e) & (b + c < 1 + e)
w = m * np.clip((px[..., 2] - px[..., 1] + .01) / .03, 0, 1); L = (px[..., :3] @ np.array([.3, .59, .11]))[..., None]
px[..., :3] = px[..., :3] * (1 - w[..., None]) + np.clip(L * G, 0, 1) * w[..., None]
if "--wrap" in a:   # the mustard bandage to the card's dirty grey-brown
    y = m * np.clip((px[..., 1] - px[..., 2] - .07) / .05, 0, 1) * np.clip((.10 - (px[..., 0] - px[..., 1])) / .04, 0, 1); L = (px[..., :3] @ np.array([.3, .59, .11]))[..., None]
    px[..., :3] = px[..., :3] * (1 - y[..., None]) + np.clip(L * np.array([.80, .72, .62]), 0, 1) * y[..., None]; print("[skin] wrap", int((y > .5).sum()))
if "--even" in a:   # one weathered skin over the whole part: yellow wrist, red-brown back and near-white finger tips read as three materials
    L = (px[..., :3] @ np.array([.3, .59, .11])); f = L - np.median(L[m]); px[..., :3] = np.where(m[..., None], np.clip((.34 + np.where(f > 0, .45, .75) * f)[..., None] * np.array([1.22, .97, .78]), .03, 1), px[..., :3])
im.pixels[:] = px.ravel(); im.update(); im.pack(); bpy.ops.export_scene.gltf(filepath=a[1], export_format="GLB"); print(f"[skin] {int((w > .5).sum())} of {int(m.sum())} texels past {X} m")
