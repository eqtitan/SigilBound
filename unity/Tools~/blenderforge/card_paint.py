"""card_paint.py IN.glb OUT.glb : two things Brega's body lacked against his card, painted on the source body after lid_paint.py:
his moss and beard turned from mustard to the card's green, and the belt's steel buckle with its hanging strap (painted by each
texel's own place on the body, so no seams; metres at 1.85 m)."""
import sys, bpy, numpy as np
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=sys.argv[1])
o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); M = o.matrix_world; me = o.data
im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); uv = me.uv_layers.active.data; c = px[..., :3]
R, G, B = c[..., 0], c[..., 1], c[..., 2]; mx, mn = c.max(-1), c.min(-1); s = np.maximum(mx - mn, 1e-6)
hue = np.where(mx == R, ((G - B) / s) % 6, np.where(mx == G, (B - R) / s + 2, 9)) * 60
w = np.clip((hue - 36) / 8, 0, 1) * np.clip((96 - hue) / 8, 0, 1) * np.clip((s / np.maximum(mx, 1e-3) - .22) / .18, 0, 1)
L = c @ np.array([.3, .59, .11], np.float32); L2 = np.where(L > .36, .36 + (L - .36) * .50, L) * .84; t = L2[..., None] / .40 * np.array([.345, .455, .185], np.float32)
c[...] = c * (1 - w[..., None]) + t * w[..., None]; print(f"[card] {int((w > .5).sum())} moss texels")
V = np.array([list(M @ v.co) for v in me.vertices]); z0, k = V[:, 2].min(), 1.85 / np.ptp(V[:, 2]); V = (V - [0, 0, z0]) * k; n = 0; R3 = M.to_3x3()
done = np.zeros((H, W), bool)
def stroke(x, z):   # -> colour, alpha at front-view position (m)
    col = np.zeros(x.shape + (3,)); al = np.zeros(x.shape); rx, rz = x - .004, z - 1.015
    def put(m, v): col[m] = v[m] if getattr(v, "shape", ()) == col.shape else v; al[m] = 1
    g = 1 + .16 * np.sin(x * 900) * np.sin(z * 260)
    tip = .805; hw = np.where(z < tip + .022, .024 * np.sqrt(np.clip((z - tip) / .022, 0, 1)), .024); on = (z < 1.0) & (z > tip)
    sh = on & (np.abs(rx) < hw + .010); al[sh] = .55   # a soft dark edge where it lies on the mail
    st = on & (np.abs(rx) < hw); put(st, (np.array([.275, .145, .09]) * g[..., None])); put(st & (np.abs(rx) > hw - .004), np.array([.17, .09, .06]))
    put(st & (np.abs(np.abs(rx) - .0165) < .0012) & (np.sin(z * 700) > 0), np.array([.50, .34, .22]))
    for hz in (.93, .895, .86): put(st & (np.hypot(rx, z - hz) < .0042), np.array([.06, .04, .03]))
    q = np.maximum(np.abs(rx) / .040, np.abs(rz) / .036); out = q < 1.16; al[out & (al < 1)] = .6; col[out & (q > 1)] = .05; al[out & (q > 1)] = .8
    fr = (q <= 1) & (q > .66); lit = np.clip(.40 + rz * 4.5 - rx * 1.2, .20, .62); put(fr, lit[..., None] * np.array([.93, 1.0, .95])); put((q <= .66), np.array([.20, .105, .07]))
    put((q <= .80) & (np.abs(rz) < .0055) & (rx > -.032), np.array([.50, .54, .51]))
    return col, al
def elbow(x, y, z, c0):   # TRELLIS smeared the strap and a plate corner over the outside of the elbow: dark mail there instead
    ax = np.abs(x); f = lambda v, a, b: np.clip((v - a) / (b - a), 0, 1); reg = f(ax, .488, .505) * (1 - f(ax, .560, .568)) * f(y * .8 + (z - 1.37), .015, .045)
    g = .75 + .25 * np.sign(np.sin(ax * 820) * np.sin((y - z) * 820)); return np.array([.135, .14, .155]) * g[..., None], reg * .92
belt = lambda cen, n: abs(cen[0]) <= .12 and .74 < cen[2] < 1.10 and cen[1] <= -.02 and n.y <= -.45
arm = lambda cen, n: .47 < abs(cen[0]) < .59 and 1.2 < cen[2] < 1.55
for p in me.polygons:
    ids = list(p.vertices); cen = V[ids].mean(0); nr = (R3 @ p.normal).normalized(); on_arm = arm(cen, nr)
    if not (on_arm or belt(cen, nr)): continue
    li = list(p.loop_indices)
    for j in range(1, len(li) - 1):
        T = [0, j, j + 1]; U = np.array([[uv[li[i]].uv[0] * W, uv[li[i]].uv[1] * H] for i in T]); Q = V[[ids[i] for i in T]]
        d = np.linalg.det(np.array([U[1] - U[0], U[2] - U[0]]))
        if abs(d) < 1e-6: continue
        x0, y0 = np.maximum(np.floor(U.min(0)).astype(int) - 3, 0); x1, y1 = np.minimum(np.ceil(U.max(0)).astype(int) + 3, [W, H]); X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
        a = ((X + .5 - U[0, 0]) * (U[2, 1] - U[0, 1]) - (Y + .5 - U[0, 1]) * (U[2, 0] - U[0, 0])) / d; b = ((Y + .5 - U[0, 1]) * (U[1, 0] - U[0, 0]) - (X + .5 - U[0, 0]) * (U[1, 1] - U[0, 1])) / d
        e = 2.0 / abs(d) ** .5; m = (a > -e) & (b > -e) & (a + b < 1 + e) & ~done[Y, X]; inn = (a >= 0) & (b >= 0) & (a + b <= 1)
        pos = Q[0] + a[..., None] * (Q[1] - Q[0]) + b[..., None] * (Q[2] - Q[0]); col, al = elbow(pos[..., 0], pos[..., 1], pos[..., 2], None) if on_arm else stroke(pos[..., 0], pos[..., 2]); m &= al > 0
        px[Y[m], X[m], :3] = px[Y[m], X[m], :3] * (1 - al[m])[:, None] + col[m] * al[m][:, None]; done[Y[m & inn], X[m & inn]] = True; n += int((m & inn).sum())
im.pixels[:] = np.clip(px, 0, 1).ravel(); im.update(); im.pack(); bpy.ops.export_scene.gltf(filepath=sys.argv[2], export_format="GLB"); print(f"[card] buckle and strap: {n} texels")
