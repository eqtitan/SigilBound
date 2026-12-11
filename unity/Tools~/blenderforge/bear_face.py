"""Holt's head, hands and fur after face_project (review 2026-12-11: "a man in a bear mask": a pale tube of a muzzle, a nose no darker
than it, little cheek fur; pale human hands). Free: a smooth reshape and a repaint of the clean blend, before the rig.
    run bear_face.py -- IN.blend OUT.blend
The numbers are his (clean blend metres: +x his left, -y front, z up)."""
import bpy, sys, numpy as np
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.open_mainfile(filepath=src); ob = next(o for o in bpy.data.objects if o.type == "MESH"); me = ob.data; mw = np.array(ob.matrix_world); iw = np.linalg.inv(mw)
n = len(me.vertices); co = np.empty(n * 3); me.vertices.foreach_get("co", co); P0 = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]; P = P0.copy()
ss = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1)); band = lambda v, a, b, f: ss((v - a) / f) * ss((b - v) / f)
tex = next(q.image for m in me.materials for q in m.node_tree.nodes if q.type == "TEX_IMAGE"); W, H = tex.size; T = np.array(tex.pixels[:], dtype=np.float32).reshape(H, W, -1)
me.calc_loop_triangles(); uv = me.uv_layers.active.data
# texel -> rest position (the shape before the reshape)
pos = np.full((H, W, 3), np.nan, np.float32)
for t in me.loop_triangles:
    q = P0[list(t.vertices)]; u = np.array([uv[l].uv[:] for l in t.loops]) * [W, H]; lo = np.floor(u.min(0)).astype(int) - 1; hi = np.ceil(u.max(0)).astype(int) + 2
    d = (u[1][1] - u[2][1]) * (u[0][0] - u[2][0]) + (u[2][0] - u[1][0]) * (u[0][1] - u[2][1])
    if abs(d) < 1e-9: continue
    gx, gy = np.meshgrid(np.arange(max(lo[0], 0), min(hi[0], W)), np.arange(max(lo[1], 0), min(hi[1], H)))
    b0 = ((u[1][1] - u[2][1]) * (gx + .5 - u[2][0]) + (u[2][0] - u[1][0]) * (gy + .5 - u[2][1])) / d; b1 = ((u[2][1] - u[0][1]) * (gx + .5 - u[2][0]) + (u[0][0] - u[2][0]) * (gy + .5 - u[2][1])) / d; b2 = 1 - b0 - b1
    pad = 1.2 / max(np.sqrt(abs(d)), 1); inn = (b0 >= 0) & (b1 >= 0) & (b2 >= 0); ok = (b0 > -pad) & (b1 > -pad) & (b2 > -pad) & (inn | np.isnan(pos[gy, gx, 0]))
    pos[gy[ok], gx[ok]] = b0[ok][:, None] * q[0] + b1[ok][:, None] * q[1] + b2[ok][:, None] * q[2]
X, Y, Z = pos[..., 0], pos[..., 1], pos[..., 2]; has = ~np.isnan(X); X, Y, Z = (np.where(has, v, 9.0) for v in (X, Y, Z)); C = T[..., :3].copy()
lum = lambda c: c @ np.array([.3, .59, .11], np.float32)
mix = lambda m, new: np.where(has[..., None], C * (1 - m[..., None]) + new * m[..., None], C)
# 1. fur: more depth between the tufts (a local contrast within 14 texels)
def blur(a, r):
    for ax in (0, 1):
        c = np.cumsum(np.concatenate([np.repeat(np.take(a, [0], ax), r + 1, ax), a, np.repeat(np.take(a, [-1], ax), r, ax)], ax), ax); k = np.take(c, np.arange(2 * r + 1, c.shape[ax]), ax) - np.take(c, np.arange(0, c.shape[ax] - 2 * r - 1), ax); a = k / (2 * r + 1)
    return a
l = lum(C); bl = blur(l, 14); warm = ss((C[..., 0] - C[..., 2] - .05) / .06); furm = warm * has * ss((1.02 - np.abs(X) / .62) / .05) * ss((Z - .55) / .05)
C = mix(furm, np.clip(C * np.clip(1 + 1.0 * (l - bl) / np.maximum(bl, .03), .45, 1.6)[..., None], 0, 1))
# 2. bracers dark worn metal, fists dark fur (the card), 3. the muzzle tan, its nose black and wrapping over the tip, mouth softer
l = lum(C)[..., None]; far = np.abs(X); br = ss((far - .56) / .03) * ss((.86 - far) / .03); fist = ss((far - .83) / .03)
grey = 1 - ss((C[..., 0] - C[..., 2] - .10) / .06)
C = mix(br * np.maximum(grey, .75), l * np.array([.40, .36, .34], np.float32)); C = mix(fist, l * np.array([.78, .52, .38], np.float32) * .85)
front = ss((-.16 - Y) / .05); muz = front * band(Z, 1.47, 1.69, .03) * ss((.10 - far) / .02); C = mix(muz * .8, C * np.array([.74, .64, .54], np.float32))
tip = P0[(np.abs(P0[:, 0]) < .04) & (P0[:, 2] > 1.55) & (P0[:, 2] < 1.64)][:, 1].min()
wide = .030 - .010 * ss((1.598 - Z) / .03); rn = np.sqrt((X / wide) ** 2 + ((Z - 1.600) / .025) ** 2); nose = ss((1.12 - rn) / .2) * ss((tip + .060 - Y) / .012)   # a bear's nose: wide above, narrow below
shine = np.exp(-((X / .013) ** 2 + ((Z - 1.614) / .006) ** 2)) * .12; C = mix(nose, np.array([.075, .062, .058], np.float32) + shine[..., None])
C = mix(front * ss((.0035 - far) / .002) * band(Z, 1.548, 1.580, .006) * .8, np.array([.07, .05, .045], np.float32))            # the split under the nose
# the mouth: the concept's pale lips made it a man's; fur over them, then a short dark line that turns down at the corners
C = mix(front * band(Z, 1.485, 1.552, .012) * ss((.085 - far) / .02) * .75, (.55 * l + .45 * np.median(l[has])) * np.array([1.05, .66, .40], np.float32))
C = mix(front * ss((.0045 - np.abs(Z - (1.546 - 5.0 * X ** 2))) / .003) * ss((.050 - far) / .008) * .85, np.array([.08, .05, .04], np.float32))
# the eyes: amber with a dark rim, big enough to read in battle
re = np.hypot(far - .058, (Z - 1.657) * 1.25); ey = ss((-.06 - Y) / .04); C = mix(ey * ss((.026 - re) / .010) * .85, np.array([.07, .04, .03], np.float32)); C = mix(ey * ss((.0135 - re) / .003), np.array([.80, .46, .12], np.float32)); C = mix(ey * ss((.006 - re) / .002), np.array([.03, .02, .02], np.float32))
# the beard: streaks of fur down the chin, throat and cheeks, warmer toward the tips (the card's red-brown ruff)
rng = np.random.default_rng(7); tab = blur(rng.random((64, 512)).astype(np.float32), 1); ang = np.arctan2(X, -(Y + .02)); u = ((ang / 6.2832 + .5) * 511).astype(int) % 512; v = ((Z - 1.2 + .03 * np.sin(X * 60)) / .055 * 2).astype(int) % 64
st = (tab[v, u] - .5) * 3.2; be = ss((-.02 - Y) / .05) * ss((Z - 1.30 - .03 * np.sin(X * 95) - .02 * np.sin(X * 41)) / .10) * ss((1.56 - Z) / .03) * ss((.19 - far) / .03) * (1 - front * ss((Z - 1.47) / .02)); C = mix(be * .85, np.clip(np.array([.31, .18, .11], np.float32) * (1 + .6 * np.clip(st, -1, 1))[..., None], 0, 1))
# 4. the strap: it began as a loose horn on his chest and ended mid-back in a torn flap. Fur over the old back strap (copied from 10 cm to the
#    right and 20 cm higher), then one band from the front strap over the right shoulder and down the back to the belt
def line(p, q): d = np.array(q) - p; t = np.clip(((X - p[0]) * d[0] + (Z - p[1]) * d[1]) / (d @ d), 0, 1); return np.hypot(X - p[0] - t * d[0], Z - p[1] - t * d[1])
bk = ss((Y - .02) / .05); key = {}
for a, b in zip(*np.nonzero(has & (Y > .02) & (Z > 1.1) & (Z < 1.6))): key.setdefault((int(round(X[a, b] / .005)), int(round(Z[a, b] / .005))), (a, b))
old = bk * has * np.maximum(ss((.075 - line((.20, 1.33), (-.04, 1.06))) / .02), ss((X + .185) / .02) * ss((.065 - X) / .02) * band(Z, .94, 1.16, .015)); fl = C.copy()
for a, b in zip(*np.nonzero(old > .02)):
    for k in range(9):
        q = key.get((int(round((X[a, b] - .10) / .005)) + k % 3 - 1, int(round((Z[a, b] + .20) / .005)) + k // 3 - 1))
        if q: fl[a, b] = C[q]; break
C = mix(old, fl)
dn = np.where(Y > .02, line((-.275, 1.60), (.25, .97)), np.where(Z > 1.43, line((-.215, 1.42), (-.275, 1.60)), 9.)); on = ss((.036 - dn) / .004) * has * np.where(Y > .02, 1., ss((far - .17) / .01))
C = mix(on, np.array([.21, .125, .08], np.float32) * (1 - .55 * ss((dn - .025) / .005))[..., None])
# 5. the pot helmet's two handles: a dark eye in each lug, so they read as loops
lug = ss((far - .150) / .008) * ss((1.15 - np.hypot((Y - .004) / .016, (Z - 1.762) / .018)) / .3); C = mix(lug * .9, np.array([.05, .05, .05], np.float32))
T[..., :3] = C; tex.pixels[:] = T.ravel().tolist(); tex.update(); tex.pack()
# the shape: a broad short muzzle, a ruff of fur at the cheeks and under the chin
x, y, z = P0.T; m = ss((-.15 - y) / .08) * band(z, 1.46, 1.70, .05) * ss((.12 - np.abs(x)) / .04)
P[:, 0] += x * .42 * m; P[:, 1] += -(y + .17) * .18 * m * (y < -.17); P[:, 2] += (z - 1.575) * .14 * m
rf = np.exp(-((np.abs(x) - .115) / .05) ** 2 - ((z - 1.475) / .07) ** 2) * ss((-.02 - y) / .06) + .8 * np.exp(-(x / .08) ** 2 - ((z - 1.43) / .05) ** 2) * ss((-.08 - y) / .05)
tuft = .75 + .25 * np.sin(x * 95 + z * 40); P[:, 0] += np.sign(x) * .030 * rf * tuft * ss(np.abs(x) / .05); P[:, 1] -= .028 * rf * tuft; P[:, 2] -= .016 * rf * tuft
me.vertices.foreach_set("co", ((P - mw[:3, 3]) @ np.linalg.inv(mw[:3, :3]).T).ravel()); me.update(); bpy.ops.wm.save_as_mainfile(filepath=dst)
print(f"[bear] {int((np.abs(P - P0).max(1) > 1e-4).sum())} vertices reshaped (most {np.abs(P - P0).max() * 100:.1f} cm), nose tip at y {tip:.3f}")
