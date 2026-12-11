"""card_finish_kettle.py body IN.glb OUT.glb | hook IN.glb OUT.glb : Kettle's last corrections to his card (metres at 1.85 m).
body: faces deep in the hair that face forward took the painted face's texture and showed as a skin-coloured lump behind the
      hat: they get a hair texel; the block hands shrink to a peg inside the fist parts, so nothing is cut open at the cuff; the stray cape tip that stood out of his
      back as a white knob is pushed flat; the waistcoat loses half its violet (the card's is brown-grey).
hook: rusty orange blades become the card's dark iron, the red-brown grip its purple wrap."""
import sys, bpy, numpy as np
mode, src, dst = sys.argv[1:4]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = o.data; me.calc_loop_triangles()
P = np.array([list(o.matrix_world @ v.co) for v in me.vertices]); k = 1.85 / np.ptp(P[:, 2]); z0 = P[:, 2].min(); Q = (P - [0, 0, z0]) * k
uv = np.array([l.uv[:] for l in me.uv_layers.active.data]); im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); pos = np.full((H, W, 3), np.nan, np.float32)
for pad in (3, 0):   # the padding first, each face's own texels on top
    for t in me.loop_triangles:
        u = uv[list(t.loops)] * [W, H]; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
        if abs(d) < 1e-9: continue
        x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + pad, [W, H]); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) + .01
        m = (b > -e) & (c > -e) & (b + c < 1 + e); A = Q[list(t.vertices)]; pos[y0:y1, x0:x1][m] = (A[0] + b[m][:, None] * (A[1] - A[0]) + c[m][:, None] * (A[2] - A[0]))
X, Y, Z = pos[..., 0], pos[..., 1], pos[..., 2]; C = px[..., :3]; L = (C @ np.array([.3, .59, .11]))[..., None]; on = ~np.isnan(X); n = {}
def put(name, w, col): w = np.clip(np.where(on, w, 0), 0, 1)[..., None]; C[:] = C * (1 - w) + np.clip(col, 0, 1) * w; n[name] = int((w > .5).sum())
if mode == "body":
    lay = me.uv_layers.active.data; col = lambda t: C[int(np.clip(uv[list(t.loops)][:, 1].mean(), 0, .9999) * H), int(np.clip(uv[list(t.loops)][:, 0].mean(), 0, .9999) * W)]
    tr = [(t, Q[list(t.vertices)].mean(0)) for t in me.loop_triangles]; back = [(t, c) for t, c in tr if c[1] > .02 and 1.40 < c[2] < 1.72 and abs(c[0]) < .25]
    dark = min((t for t, c in back if c[2] < 1.6), key=lambda t: abs(col(t).mean() - .075) + 5 * abs(col(t)[0] - col(t)[2])); m0 = uv[list(dark.loops)].mean(0); moved = 0
    for t, c in back:
        if col(t)[0] - col(t)[2] > .045:
            u = uv[list(t.loops)]; u = m0 + (u - u.mean(0)) * .02; moved += 1
            for l, w in zip(t.loops, u): lay[l].uv = w
    n["hair faces"] = moved
    brim = (Z > 1.56) * (np.hypot(X, Y) > .125) * ((np.abs(C[..., 0] - C[..., 2]) < .06) | (np.hypot(X, Y) > .18)) * (L[..., 0] > .12); put("brim", brim * .7, np.minimum(L, .13 + (L - .13) * .35) * np.array([.98, .97, 1.06]))
    put("crown top", (Z > 1.78) * (L[..., 0] > .10), np.array([.115, .120, .135]) + (L - .15) * .10)   # painted pale by the generator; the card's hat is black all over
    put("forehead band", (Y < 0) * (np.abs(X) < .085) * np.clip((Z - 1.606) / .008, 0, 1) * (Z < 1.67), np.array([.070, .064, .062]) + (L - .15) * .25)   # a pale grey strip under the brim read as a headband: hair in shadow
    put("cape middle", (Y > .10) * (np.abs(X - .02) < .10) * (Z > 1.14) * (Z < 1.27) * (L[..., 0] > .13), np.array([.130, .133, .138]) + (L - .13) * .15)
    vband = (C[..., 2] - C[..., 1] > .03) * (Z > 1.62) * (Z < 1.78) * (Y < 0); zb = float(np.median(Z[vband & (np.abs(X) < .03)])); hb = .019   # the band's buckle, the waistcoat's and the coat's buttons, as on his art
    fr = vband * (np.abs(X) < .027) * (np.abs(Z - zb) < hb + .004); hole = (np.abs(X) < .017) * (np.abs(Z - zb) < hb - .006)
    put("buckle", fr * ~hole.astype(bool), np.array([.34, .31, .33]) * np.ones((H, W, 1)))
    for bx, bz, rad in [(.0, z_, .0095) for z_ in (1.235, 1.185, 1.135, 1.085, 1.035)]:
        q_ = np.hypot(X - bx, Z - bz) / rad; put("button %.3f" % bz, (Y < 0) * (Y > -.22) * (q_ < 1.25), np.where((q_ > 1)[..., None], np.array([.045, .042, .045]), np.array([.24, .21, .20]) * (1.25 - .55 * np.clip(q_, 0, 1))[..., None]))
    put("cuff opening", (np.abs(X) > .592) * np.clip((C[..., 0] - C[..., 2] + .005) / .02, 0, 1) + (np.abs(X) > .612), np.array([.085, .083, .088]) + 0 * L)   # inside the cuff, behind the fist part: shadow
    vio = np.clip((C[..., 0] - C[..., 1]) / .03, 0, 1) * (Z > .92) * (Z < 1.36) * (np.abs(X) < .16) * (Y < 0)
    put("waistcoat", vio * .75, L * np.array([1.10, .97, .96]))
    q = np.array([list(v.co) for v in me.vertices]); knob = (np.abs(Q[:, 0] - .02) < .10) & (Q[:, 2] > 1.15) & (Q[:, 2] < 1.27) & (Q[:, 1] > .146); inv = o.matrix_world.inverted()
    for i in np.nonzero(knob)[0]: p = P[i].copy(); p[1] = .146 / k + (P[i, 1] - .146 / k) * .12; me.vertices[i].co = inv @ __import__("mathutils").Vector(p)
    for i in np.nonzero(np.abs(Q[:, 0]) > .600)[0]:
        x, y, z = Q[i]; u = min(1.0, (abs(x) - .600) / .02); r = 1 - .78 * u; w = np.array([np.sign(x) * (.600 + (abs(x) - .600) * .20), -.026 + (y + .026) * r, 1.318 + (z - 1.318) * r])
        me.vertices[i].co = inv @ __import__("mathutils").Vector(w / k + [0, 0, z0])
    n["knob vertices"] = int(knob.sum())
    # his trouser legs are half shells: the outer half is the coat. A bent thigh left the coat as a thin wedge, so each leg gets a
    # closed inner thigh (hip to knee), hidden inside the coat until the knee comes up; rigid on its thigh (BATCH["kettle"])
    import bmesh, mathutils; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; N = 12
    leg = [t for t, c in tr if c[1] < -.03 and .07 < abs(c[0]) < .16 and .52 < c[2] < .78]; med = np.median([col(t).mean() for t in leg]); t0 = min(leg, key=lambda t: abs(col(t).mean() - med)); u0 = uv[list(t0.loops)].mean(0); mi = me.polygons[0].material_index
    for sx in (1, -1):
        rings = []
        for z, x, y, rx, ry in ((.83, .108, .022, .030, .030), (.80, .110, .022, .062, .066), (.70, .124, .026, .068, .074), (.60, .138, .030, .066, .072), (.52, .149, .033, .060, .064), (.475, .155, .034, .052, .054), (.455, .155, .034, .026, .026)):
            rings.append([bm.verts.new(inv @ mathutils.Vector([sx * (x + .004 + (rx + .004) * np.cos(a_)) / k, (y + ry * np.sin(a_)) / k, z / k + z0])) for a_ in np.linspace(0, 2 * np.pi, N, endpoint=False)])
        fs = [bm.faces.new((r0[i], r0[(i + 1) % N], r1[(i + 1) % N], r1[i])) for r0, r1 in zip(rings, rings[1:]) for i in range(N)] + [bm.faces.new(rings[0]), bm.faces.new(rings[-1])]
        bmesh.ops.recalc_face_normals(bm, faces=fs)
        for f in fs:
            f.material_index = mi; f.smooth = True
            for j, l in enumerate(f.loops): l[ul].uv = u0 + np.array([(j & 1), (j >> 1) & 1]) * .0006
    bm.to_mesh(me); bm.free(); n["inner thighs"] = 2
else:
    h = Z / 1.85; grip = np.clip((.535 - h) / .015, 0, 1); knob = np.clip((.03 - h) / .01, 0, 1)
    put("iron", np.maximum(1 - grip, knob), L * np.array([.80, .80, .90])); put("grip", grip * (1 - knob), L * np.array([1.06, .92, 1.12]))
im.pixels[:] = px.ravel(); im.update(); im.pack(); me.update(); bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB"); print("[card]", mode, n)
