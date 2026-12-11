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
# the card's colours: sooty iron instead of bright steel, dark brown fur (the generated fur was pink and the upper arms bare as skin)
l = lum(C); sat = C[..., 0] - C[..., 2]; iron = has * ss((np.where((Z < 1.63) & (Y > -.06) & (Z > 1.1), .045, .085) - sat) / .04) * ss((l - .10) / .05) * ss((Z - .86) / .03) * ss((.50 - np.abs(X)) / .03)
iron = np.maximum(iron, has * (((X / .165) ** 2 + ((Z - .965) / .085) ** 2 < 1) & (Y < -.1)))                                                        # the belt's plate, its warm highlights too
iron = np.maximum(iron, has * ss((l - .42) / .08) * ((np.abs(X + .125) < .075) & (np.abs(Z - 1.235) < .075) & (Y < -.05)) * ss((.30 - sat) / .05)); l = np.minimum(l, .78)      # the buckle
rust = blur(np.random.default_rng(5).random((H, W)).astype(np.float32), 3); rust = np.clip((rust - .5) * 9, -1, 1)      # worn: dark mottling
C = mix(iron, np.clip((.03 + .40 * l) * (1 + .16 * rust), 0, 1)[..., None] * np.array([1.0, .95, .91], np.float32))
rf0 = np.random.default_rng(3); nz = blur(rf0.random((256, 1024)).astype(np.float32), 1); fur = has * (1 - iron) * ss((sat - .06) / .05) * ss((Z - .53) / .03)
along = np.abs(X) + (1.41 - Z) * .6; turn = np.arctan2(Y + .02, Z - 1.35 + .7 * (np.abs(X) - .33)); arm = ss((np.abs(X) - .30) / .06) * ss((.555 - np.abs(X)) / .01)
tuft = lambda a, b, k: nz[((a * k + 40 * nz[(b * 97 % 256).astype(int), 7])).astype(int) % 256, (b * 1024).astype(int) % 1024]      # short strands, each column starting elsewhere
strand = .6 * tuft(along, turn / 6.2832 + .5, 60.) + .4 * tuft(along, (turn / 6.2832 + .5) * .47, 35.)
C = mix(fur, l[..., None] * np.array([1.25, .84, .56], np.float32) * 1.04 * (1 - .36 * ss((np.abs(X) - .20) / .12) * ss((Z - 1.2) / .15))[..., None])   # brown, darkest at the shoulders
C = mix(fur * arm, np.clip(C * (1 + 1.5 * (strand - .5))[..., None], 0, 1))
boot = has * ss((.29 - Z) / .015) * (np.abs(X) < .55); trou = has * (1 - boot) * np.maximum(ss((.075 - sat) / .04), ss((.53 - Z) / .03)) * ss((.90 - Z) / .03) * (1 - iron) * (np.abs(X) < .5)
C = mix(boot, l[..., None] * np.array([1.12, .84, .62], np.float32) * .74); C = mix(trou, l[..., None] * np.array([1.04, .96, .86], np.float32) * .85)      # dark leather boots, sooty trousers
spk = has * ((np.abs(X + .125) < .10) & (np.abs(Z - 1.235) < .10) & (Y < -.02)) * (1 - iron) * ss((lum(C) - .30) / .06) * (sat < .30); C = mix(spk, np.array([.20, .13, .085], np.float32))      # pale specks round the buckle
# 2. bracers dark worn metal, fists dark fur (the card), 3. the muzzle tan, its nose black and wrapping over the tip, mouth softer
l = lum(C)[..., None]; far = np.abs(X); br = ss((far - .56) / .03) * ss((.86 - far) / .03); fist = ss((far - .83) / .03)
grey = 1 - ss((C[..., 0] - C[..., 2] - .10) / .06)
C = mix(br * np.maximum(grey, .75), l * np.array([.40, .36, .34], np.float32)); C = mix(fist, l * np.array([.78, .52, .38], np.float32) * .85)
for sg in (1, -1):
    h = P0[(P0[:, 0] * sg > .87)]; y0, y1 = np.percentile(h[:, 1], [4, 96]); print(f"[bear] fist {sg}: y {y0:.3f}..{y1:.3f} z {h[:, 2].min():.3f}..{h[:, 2].max():.3f} x to {np.abs(h[:, 0]).max():.3f}")
    g = np.min([np.abs(Y - (y0 + (y1 - y0) * k / 4)) for k in (1, 2, 3)], 0); C = mix(ss((X * sg - .875) / .015) * ss((.0065 - g) / .004) * .8, C * .22); C = mix(ss((X * sg - .875) / .015) * ss((g - (y1 - y0) / 16) / .006) * .5, np.clip(C * 1.35, 0, 1))
front = ss((-.16 - Y) / .05); muz = front * band(Z, 1.47, 1.69, .03) * ss((.10 - far) / .02); C = mix(muz * .8, C * np.array([.74, .64, .54], np.float32))
tip = P0[(np.abs(P0[:, 0]) < .04) & (P0[:, 2] > 1.55) & (P0[:, 2] < 1.64)][:, 1].min()
wide = .030 - .010 * ss((1.598 - Z) / .03); rn = np.sqrt((X / wide) ** 2 + ((Z - 1.600) / .025) ** 2); nose = ss((1.12 - rn) / .2) * ss((tip + .060 - Y) / .012)   # a bear's nose: wide above, narrow below
shine = np.exp(-((X / .013) ** 2 + ((Z - 1.614) / .006) ** 2)) * .12; C = mix(nose, np.array([.075, .062, .058], np.float32) + shine[..., None])
C = mix(front * ss((.0035 - far) / .002) * band(Z, 1.548, 1.580, .006) * .8, np.array([.07, .05, .045], np.float32))            # the split under the nose
# the mouth: the concept's pale lips made it a man's; fur over them, then a short dark line that turns down at the corners
C = mix(front * band(Z, 1.485, 1.552, .012) * ss((.085 - far) / .02) * .75, (.55 * l + .45 * np.median(l[has])) * np.array([1.05, .66, .40], np.float32))
C = mix(front * ss((.0045 - np.abs(Z - (1.546 - 5.0 * X ** 2))) / .003) * ss((.050 - far) / .008) * .85, np.array([.08, .05, .04], np.float32))
# the eyes: amber with a dark rim, big enough to read in battle
ez = Z - 1.657 - .16 * (far - .058); re = np.hypot(far - .058, ez * 1.25); ey = ss((-.06 - Y) / .04); C = mix(ey * ss((.028 - re) / .010) * .9, np.array([.06, .035, .025], np.float32))
slit = np.hypot((far - .058) / .0175, ez / .0070); C = mix(ey * ss((1 - slit) / .25), np.array([.86, .46, .10], np.float32)); C = mix(ey * ss((.0048 - np.hypot(far - .058, ez)) / .0015), np.array([.03, .02, .02], np.float32))
# the beard: streaks of fur down the chin, throat and cheeks, warmer toward the tips (the card's red-brown ruff)
rng = np.random.default_rng(7); tab = blur(rng.random((64, 512)).astype(np.float32), 1); ang = np.arctan2(X, -(Y + .02)); u = ((ang / 6.2832 + .5) * 511).astype(int) % 512; v = ((Z - 1.2 + .03 * np.sin(X * 60)) / .055 * 2).astype(int) % 64
st = (tuft(1.6 - Z, ang / 6.2832 + .5, 45.) - .5) * 2.2; be = ss((-.02 - Y) / .05) * ss((Z - 1.30 - .03 * np.sin(X * 95) - .02 * np.sin(X * 41)) / .10) * ss((1.56 - Z) / .03) * ss((.19 - far) / .03) * (1 - front * ss((Z - 1.47) / .02)); C = mix(be * .85, np.clip(np.array([.30, .185, .115], np.float32) * (1 + .6 * np.clip(st, -1, 1))[..., None], 0, 1))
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
dn = np.where(Y > .02, line((-.275, 1.60), (.25, .97)), np.where(Z > 1.43, line((-.215, 1.42), (-.275, 1.60)), 9.)); on = ss((.038 - dn) / .008) * has * np.where(Y > .02, 1., ss((far - .17) / .01))
C = mix(on, np.array([.21, .125, .08], np.float32) * (1 - .55 * ss((dn - .025) / .005))[..., None])
# 6. the helmet's rivets: smeared and uneven; an even band, then a neat row (the card)
hb = has * ss((Z - 1.726) / .004) * ss((1.758 - Z) / .004) * ss((.150 - far) / .006); hl = lum(C); C = mix(hb * .9, np.clip(np.median(hl[hb > .5]) if (hb > .5).any() else .2, .05, .4) * np.array([1.0, .95, .91], np.float32))
th = np.arctan2(X, -(Y - .0)); cell = 2 * np.pi / 20; dt = (np.mod(th + cell / 2, cell) - cell / 2) * np.hypot(X, Y); rv = np.hypot(dt, Z - 1.742); C = mix(hb * ss((.0088 - rv) / .002), np.array([.07, .065, .06], np.float32)); C = mix(hb * ss((.0062 - np.hypot(dt, Z - 1.743)) / .002), np.array([.36, .34, .32], np.float32))
T[..., :3] = C; tex.pixels[:] = T.ravel().tolist(); tex.update(); tex.pack()
# the shape: a broad short muzzle, a ruff of fur at the cheeks and under the chin
x, y, z = P0.T; m = ss((-.15 - y) / .08) * band(z, 1.46, 1.70, .05) * ss((.12 - np.abs(x)) / .04)
P[:, 0] += x * .42 * m; P[:, 1] += -(y + .17) * .18 * m * (y < -.17); P[:, 2] += (z - 1.575) * .14 * m
rf = np.exp(-((np.abs(x) - .115) / .05) ** 2 - ((z - 1.475) / .07) ** 2) * ss((-.02 - y) / .06) + .8 * np.exp(-(x / .08) ** 2 - ((z - 1.43) / .05) ** 2) * ss((-.08 - y) / .05)
tuft = .75 + .25 * np.sin(x * 95 + z * 40); P[:, 0] += np.sign(x) * .030 * rf * tuft * ss(np.abs(x) / .05); P[:, 1] -= .028 * rf * tuft; P[:, 2] -= .016 * rf * tuft
# the helmet's lugs pressed to plates: real loops go on them after the rig (add_shape.mjs)
lg = (z > 1.725) & (z < 1.805) & (np.abs(x) > .148); P[lg, 0] = np.sign(x[lg]) * (.148 + (np.abs(x[lg]) - .148) * .2)
# the fists: boxes; their corners rounded off
for sg in (1, -1):
    f = (x * sg > .84) & (z < 1.25); e = np.array([.82, 0, -.57]) / np.hypot(.82, .57); q = np.stack([x * sg, y, z], 1); c = np.median(q[(x * sg > .88) & f], 0); g = np.cross(e, [0, 1, 0])
    L3 = np.stack([(q - c) @ e, (q - c)[:, 1], (q - c) @ g], 1); core = f & (x * sg > .88); lo, hi_ = np.percentile(L3[core], 3, 0), np.percentile(L3[core], 97, 0); m3, a3 = (lo + hi_) / 2, (hi_ - lo) / 2 * 1.04
    u3 = (L3 - m3) / a3; u3[:, 0] = np.maximum(u3[:, 0], 0); n3 = (np.abs(u3) ** 2.5).sum(1) ** .4; k3 = np.where(n3 > 1, 1 / np.maximum(n3, 1e-6), 1.) ** .85; k3 = 1 + (k3 - 1) * ss((x * sg - .85) / .04) * f
    M3 = m3 + (L3 - m3) * np.stack([np.where(L3[:, 0] > m3[0], k3, 1), k3, k3], 1); d3 = M3 - L3; P += np.stack([(d3[:, 0] * e[0] + d3[:, 2] * g[0]) * sg, d3[:, 1], d3[:, 0] * e[2] + d3[:, 2] * g[2]], 1); print(f"[bear] fist {sg} rounded: most {np.abs(d3).max() * 100:.1f} cm")
# the old buckle stood up on his back as a square tab: press it to the back around it (a quadratic through the fur beside it)
bz = (y > .02) & (np.abs(x) < .34) & (z > .90) & (z < 1.26); tab_ = bz & (x > -.22) & (x < .11) & (z > .955) & (z < 1.18)
Q = lambda x, z: np.stack([np.ones_like(x), x, z, x * x, x * z, z * z], 1); rg = bz & ~tab_; k = np.linalg.lstsq(Q(x[rg], z[rg] - 1.07), y[rg], rcond=None)[0]; lim = Q(x, z - 1.07) @ k + .004; hi = tab_ & (y > lim)
print(f"[bear] back tab: {int(hi.sum())} vertices pressed, highest {((y - lim)[hi].max() if hi.any() else 0) * 100:.1f} cm"); P[hi, 1] = lim[hi] + .15 * (y - lim)[hi]
me.vertices.foreach_set("co", ((P - mw[:3, 3]) @ np.linalg.inv(mw[:3, :3]).T).ravel()); me.update(); bpy.ops.wm.save_as_mainfile(filepath=dst)
print(f"[bear] {int((np.abs(P - P0).max(1) > 1e-4).sum())} vertices reshaped (most {np.abs(P - P0).max() * 100:.1f} cm), nose tip at y {tip:.3f}")
