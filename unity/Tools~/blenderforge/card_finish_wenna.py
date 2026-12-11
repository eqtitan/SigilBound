"""card_finish_wenna.py IN.glb OUT.glb : Wenna's body paint to her card (metres at 1.85 m), from TRELLIS's own paint.
Her shell came out teal and everything the concept image did not show (backs of arms, legs, head) near-black blue. The shell
turns moss green with its plates and light kept; unpainted skin gets olive scales, laid as cells in 3D so no seam shows; the
loincloth turns dull maroon. What the image did paint (plastron, face, scaled arm tops) stays. Replaces the flat olive
repaint of 2026-12-05, which had covered the painted scales and the eyes."""
import sys, bpy, numpy as np
src, dst = sys.argv[1:3]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = o.data; me.calc_loop_triangles()
P = np.array([list(o.matrix_world @ v.co) for v in me.vertices]); k = 1.85 / np.ptp(P[:, 2]); Q = (P - [0, 0, P[:, 2].min()]) * k
uv = np.array([l.uv[:] for l in me.uv_layers.active.data]); im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); pos = np.full((H, W, 3), np.nan, np.float32)
for pad in (3, 0):
    for t in me.loop_triangles:
        u = uv[list(t.loops)] * [W, H]; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
        if abs(d) < 1e-9: continue
        x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + pad, [W, H]); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) + .01
        m = (b > -e) & (c > -e) & (b + c < 1 + e); T = Q[list(t.vertices)]; pos[y0:y1, x0:x1][m] = T[0] + b[m][:, None] * (T[1] - T[0]) + c[m][:, None] * (T[2] - T[0])
on = ~np.isnan(pos[..., 0]); X, Y, Z = np.nan_to_num(pos).transpose(2, 0, 1); C = px[..., :3]; L = C @ np.array([.3, .59, .11]); r, g, b = C.transpose(2, 0, 1); S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); n = {}
blue = S(.0, .05, b - r)                                        # teal or blue-black: shell, or what the image never showed
shell = on * (((np.abs(X) < .56) & (Z > .50) & (Y > .06 + .20 * S(.85, .55, Z)) & (np.abs(X) < .16 + .44 * S(.56, .82, Z))) | ((np.abs(X) < .56) & (Z > 1.48) & (Y > -.16)))   # back plates, rim, and the lip over the shoulders
shell *= ~((np.abs(X) > .41) & (Z > 1.18) & (Z < 1.54) & ((Y < .15) | ((np.hypot(Y - .04, Z - 1.375) < .20) & (L < .13))))     # the backs of the upper arms beside it are skin
shell = shell * np.where((Z > .74) & (Z < 1.48), S(-.05, -.02, Y - (.27 - .5 * np.maximum(0, np.abs(X) - .12))), 1)   # the flanks under the arms are skin, not shell
red = S(.015, .05, r - g) * (b < g * 1.15)
cloth = on * np.maximum(1 - shell, red * (Z < .72) * (blue < .3)) * np.maximum((Z > .16) * (Z < .82) * (np.abs(X) < np.where(Y > .1, .26, .175 + .12 * S(.64, .76, Z))) * red, (Z > .16) * (Z < .82) * (np.abs(X) < .155 + .10 * S(.62, .74, Z)) * (L < .22) * ((Y < -.10) | (Y > .10) | (Z < .42)))
belt = on * np.maximum(1 - shell, red * (Y < .28)) * (Z > .79) * S(.895, .875, Z) * np.maximum(red * (L < .30), S(.16, .08, L))
def put(name, w, col): w = (np.clip(w, 0, 1) * on)[..., None]; C[:] = C * (1 - w) + np.clip(col, 0, 1) * w; n[name] = int((w > .5).sum())
# the skin cells: points spread 4.5 cm apart over the surface, each texel takes its nearest, the line between two is the groove
rng = np.random.default_rng(4); cand = Q[rng.permutation(len(Q))]; seed = []
for p in cand:
    if not seed or (np.sum((np.array(seed) - p) ** 2, 1) > .045 ** 2).all(): seed.append(p)
seed = np.array(seed, np.float32); need = on & ~(shell > .5); I = np.argwhere(need); F1 = np.zeros((H, W), np.float32); F2 = F1.copy(); who = np.zeros((H, W), int)
for s in range(0, len(I), 20000):
    q = I[s:s + 20000]; D = np.sqrt(((pos[q[:, 0], q[:, 1]][:, None] - seed[None]) ** 2).sum(-1)); a = np.argpartition(D, 1, 1)[:, :2]; dd = np.take_along_axis(D, a, 1); j = dd.argmin(1); F1[q[:, 0], q[:, 1]] = dd.min(1); F2[q[:, 0], q[:, 1]] = dd.max(1); who[q[:, 0], q[:, 1]] = a[np.arange(len(a)), j]
tone = rng.uniform(.88, 1.12, len(seed))[who]; groove = 1 - S(.002, .009, F2 - F1); dome = 1.10 - .28 * np.clip(F1 / .032, 0, 1)
scale = np.array([.205, .200, .125]) * (tone * dome * (1 - .30 * groove))[..., None]
dark = np.maximum(blue, S(.15, .07, L)) * (1 - shell) * (1 - np.clip(cloth * 2 + belt * 2, 0, 1)) * (1 - S(.03, .07, r - g) * (L > .03))   # brown straps, belt and cloth keep their paint
dark *= ~((np.abs(X) < .23) & (Y < 0) & (Z > 1.50) & (L < .14) & (blue < .4))     # pupils and the mouth line
ear = (np.abs(X) > .09) * S(-.30, -.27, Y) * S(-.17, -.21, Y) * S(1.63, 1.65, Z) * S(1.75, 1.72, Z)   # a stray V-shaped mark behind the jaw
put("ear", ear, np.array([.30, .275, .165]) * np.ones((H, W, 1)))
warm = (1 - shell) * (1 - np.clip(cloth * 2 + belt * 2, 0, 1)) * S(.0, .05, r - g) * (np.abs(X) > .17) * (Z < .80)
put("thighs", warm, L[..., None] * np.array([1.08, 1.02, .64])); put("gold", np.maximum(S(1.50, 1.38, Z), S(-.14, -.22, Y)) * np.maximum(1 - shell, S(1.6, 1.5, Z)) * (1 - cloth) * S(.10, .22, L) * np.maximum(S(.90, .95, Z), np.abs(X) > .45) * ~((np.hypot(X - .085, Z - 1.27) < .06) & (Y < 0)) * S(.0, .05, r - b), L[..., None] * np.array([1.00, .83, .46]))   # the plastron and the pale arm undersides: the card's dull ochre
put("scales", dark, scale)
put("shell", shell * blue, (L[..., None] * np.array([.98, 1.14, .74])) * (1 - .25 * S(.25, .55, L))[..., None] + np.array([.035, .040, .022]))
put("belt", belt, np.clip(L, .06, .3)[..., None] * np.array([1.30, .92, .68]) + np.array([.07, .045, .03]))
put("cloth", np.clip(cloth, 0, 1) * .85, np.clip(L, .05, .4)[..., None] * np.array([1.55, .86, .78]) + np.array([.055, .024, .02]))
flap = on * S(-.015, .015, np.abs(X) - .23 * np.clip((Z - .585) / .2, 0, 2) ** .8) * (Y > .10) * (np.abs(X) < .30) * S(.80, .77, Z) * (Z > .14) * np.maximum(S(.010, .018, C[..., 0] - C[..., 1]), shell > .5) * S(.02, -.02, np.abs(X) - np.interp(Z, [.3, .5, .72, .8], [.17, .20, .27, .30])); L2 = np.clip(C @ np.array([.3, .59, .11]), .05, .16)
put("back flap", flap, L2[..., None] * np.array([1.55, .78, .70]) + np.array([.075, .032, .027]))   # one cloth: its upper half had come out brown with a hard line across
# the second strap of the card's crossed pair: painted flat on the plastron, under the modelled one
d = np.array([.50, -.52]); d /= np.hypot(*d); along = (X + .27) * d[0] + (Z - 1.46) * d[1]; off = (X + .27) * -d[1] + (Z - 1.46) * d[0]
under = np.minimum.reduce([np.hypot(X - ax - t_ * (bx - ax), Z - az - t_ * (bz - az)) for (ax, az), (bx, bz) in zip([(.21, 1.52), (.19, 1.45), (.083, 1.26)], [(.19, 1.45), (.083, 1.26), (-.30, .96)]) for t_ in np.linspace(0, 1, 24)])   # the modelled strap runs over it
band = (Y < .10) * (along > -.20) * (along < 1.0) * S(.895, .905, Z) * S(.034, .030, np.abs(off)) * (under > .043)
put("strap", band, np.array([.185, .120, .080]) * (1 - .45 * S(.018, .030, np.abs(off)) + .03 * np.sin(along * 160) * (np.abs(off) < .02))[..., None])
leather = on * (under < .040) * (Y < .05) * (Z > .93) * (Z < 1.53) * S(.10, .16, np.hypot(X - .083, Z - 1.26) + .12)   # the modelled strap is leather to its end (its lower half had taken scales)
put("leather", leather, np.array([.185, .120, .080]) * (.80 + 1.1 * np.clip(L, .05, .30))[..., None] * (1 - .4 * S(.026, .040, under))[..., None])
wrap = on * (np.abs(X) > .27) * (X < 0) * (Y < .22) * S(.040, .034, np.abs(Z - .955 - .10 * np.clip(Y + .05, -.1, .3))) ; put("wrap", wrap * (1 - shell), np.array([.17, .110, .074]) * np.ones((H, W, 1)))   # and runs on round her side to the shell
sd = np.array([-.383, -.30]); sd /= np.hypot(*sd); bu = (X - .083) * sd[0] + (Z - 1.26) * sd[1]; bv = -(X - .083) * sd[1] + (Z - 1.26) * sd[0]   # the buckle: a square steel frame with a bar, on the strap
box = np.maximum(np.abs(bu), np.abs(bv) * .92); fb = on * (Y < 0) * (box < .050); metal = (box > .030) | ((np.abs(bv) < .007) & (bu < .02))
put("buckle bed", fb * 1., np.array([.075, .052, .038]) * np.ones((H, W, 1))); put("buckle frame", fb * metal, np.array([.36, .37, .36]) * (1.15 - 6 * np.abs(box - .040))[..., None])
pale = 0 * (np.abs(X) < .30) * (Y < 0) * (Z > .95) * (Z < 1.45) * S(.30, .42, L) * S(.09, .05, C.max(-1) - C.min(-1)); put("buckle", pale, np.minimum(L, .55)[..., None] * np.array([.62, .62, .60]))
for sx in (1, -1):   # amber eyes with a light in them
    e = (np.hypot(X - sx * .078, Z - 1.745) < .045) & (Y < -.25) & (L < .12) & on
    c = np.array([np.median(v[e]) for v in (X, Y, Z)]); q = np.sqrt((X - c[0]) ** 2 + (Y - c[1]) ** 2 + (Z - c[2]) ** 2); print("[card] eye", c.round(3), int(e.sum()))
    put("iris%d" % sx, (q < .026) * 1., np.where((q < .011)[..., None], np.array([.02, .02, .02]), np.array([.46, .36, .13]) * (1.15 - 14 * q)[..., None])); h = np.sqrt((X - c[0] + sx * .004) ** 2 + (Z - c[2] - .009) ** 2); put("glint%d" % sx, (q < .03) * (h < .0045), np.array([.85, .85, .78]) * np.ones((H, W, 1)))
# slivers: points pulled out of the groove behind the neck, the strap's torn end and the cloth's edges stood up as spikes
inv = o.matrix_world.inverted(); key = np.round(Q / 2e-4).astype(np.int64); _, wid = np.unique(key, axis=0, return_inverse=True); wid = wid.ravel(); nw = wid.max() + 1; R = np.zeros((nw, 3)); R[wid] = Q
ed = np.unique(np.sort(np.array([[wid[a], wid[b]] for e in me.edges for a, b in [e.vertices]]), 1), axis=0); ed = ed[ed[:, 0] != ed[:, 1]]; deg = np.bincount(ed.ravel(), minlength=nw)
zone = ((np.abs(R[:, 0]) < .36) & (R[:, 2] > 1.48) & (R[:, 1] > -.10) & (R[:, 1] < .07)) | ((R[:, 0] < -.18) & (R[:, 2] > .86) & (R[:, 2] < 1.12) & (R[:, 1] < .10)) | ((np.abs(R[:, 0]) < .25) & (R[:, 2] > .30) & (R[:, 2] < .76)); moved = 0
for it in range(12):
    A = np.zeros((nw, 3)); np.add.at(A, ed[:, 0], R[ed[:, 1]]); np.add.at(A, ed[:, 1], R[ed[:, 0]]); A /= np.maximum(deg, 1)[:, None]; el = np.zeros(nw); l = np.linalg.norm(R[ed[:, 0]] - R[ed[:, 1]], axis=1); np.add.at(el, ed[:, 0], l); np.add.at(el, ed[:, 1], l); el /= np.maximum(deg, 1)
    off_ = np.linalg.norm(R - A, axis=1); spike = zone & (off_ > .62 * el) & (off_ > .004); moved += int(spike.sum()); R[spike] = R[spike] * .3 + A[spike] * .7
knob = (np.hypot(R[:, 0] - .083, R[:, 2] - 1.26) < .060) & (R[:, 1] < 0); yf = np.median(R[knob, 1]) if knob.any() else 0; R[knob, 1] = np.maximum(R[knob, 1], yf - .004) ; print("[card] knob", int(knob.sum()), round(float(yf), 3), "spike moves", moved)
import mathutils
for i_, v in enumerate(me.vertices):
    d_ = R[wid[i_]] - Q[i_]
    if np.abs(d_).max() > 1e-4: v.co = inv @ mathutils.Vector(P[i_] + d_ / k)
me.update()
im.pixels[:] = px.ravel(); im.update(); im.pack(); bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB"); print("[card]", len(seed), "scales", n)
