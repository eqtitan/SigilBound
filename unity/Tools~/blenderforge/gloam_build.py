"""Builds Gloam's second sculpt from gloam_body.py: mesh, sheet layout, painted maps, weights, and the turn from his prowl back to rest.
    python gloam_build.py grid  WORK [cell]          the half body on a grid (numpy)
    blender -b -P gloam_build.py -- mesh WORK        surface, fewer faces, UVs
    python gloam_build.py bake  WORK [scale]         colour, normal, metal, smoothness, glow from the field itself
    python gloam_build.py glue  WORK OLD_WELD.glb OLD_TEXTURES_DIR OUT_DIR
First: python gloam_rig.py OLD_WELD.glb WORK (his skeleton with the new proportions). Then the four steps, then gloam_moves.py (his clips).
OLD_WELD.glb and OLD_TEXTURES_DIR are his 2026-11-29 model, unpacked, and its maps; Wisp, the key ring, the tabard embroidery and the R.I.P.
heel come from them. They are in git: git show 5c8f35988:unity/Tools~/models/heroes_hd/SB_Hero_gloam_HD.glb (and _albedo.jpg, _glow.png).
The copied maps go through compress-textures.py, then bake-maps.mjs gloam --force --normal keep.
Half of him is sculpted and painted and the other half mirrors it, on the sheet too; the tunic's hanging panels, his strap, keys and Wisp are whole. The headdress is gloam_crown.py."""
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
SHEET = 2048; BODY = (0, 0, 2048, 1472)            # px from the top left; below it the panels (gloam_cloth.py) and Wisp
TRIS, FACE = 8250, 1700


def ev(P): import gloam_body as B; B.FINE[0] = 0.; return B.body(P)[0].astype(np.float32)
def grid(work, h=.006):
    from multiprocessing import Pool; from scipy.ndimage import zoom, maximum_filter
    lo, hi, m = np.array((-.03, -1.30, -.045)), np.array((1.20, .55, 1.76)), 4; n = np.ceil((hi - lo) / (h * m)).astype(int) + 1; ax = [lo[i] + h * m * np.arange(n[i]) for i in range(3)]; X = np.stack(np.meshgrid(*ax, indexing="ij"), -1).reshape(-1, 3)
    with Pool(12) as p:
        c = np.concatenate(p.map(ev, np.array_split(X, 48))).reshape(n); N = (n - 1) * m + 1; nb = maximum_filter(np.abs(c) < h * m * 2.0, 2)
        for a in range(3): nb = np.repeat(nb, m, a)
        nb = nb[:N[0], :N[1], :N[2]]; d = zoom(c, N / n, order=1); ix = np.argwhere(nb); d[nb] = np.concatenate(p.map(ev, np.array_split(lo + ix * h, 96)))
    np.savez(f"{work}/grid.npz", lo=lo, h=h, d=d.astype(np.float32)); print("grid", d.shape, len(ix))


def mesh(work):
    import bpy, bmesh, math, pyopenvdb as vdb
    z = np.load(f"{work}/grid.npz"); lo, h, d = z["lo"], float(z["h"]), z["d"]; g = vdb.FloatGrid(1.0); g.copyFromArray(d); V, T, Q = g.convertToPolygons(0.0, 0.0); V = lo + V * h
    bpy.ops.wm.read_factory_settings(use_empty=True); me = bpy.data.meshes.new("b"); me.from_pydata(V.tolist(), [], [list(q)[::-1] for q in Q] + [list(t)[::-1] for t in T]); o = bpy.data.objects.new("b", me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    bm = bmesh.new(); bm.from_mesh(me); seen = set(); comps = []; bm.verts.ensure_lookup_table()
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; c = []; seen.add(v.index)
        while st:
            q = st.pop(); c.append(q)
            for e in q.link_edges:
                w = e.other_vert(q)
                if w.index not in seen: seen.add(w.index); st.append(w)
        comps.append(c)
    big = max(map(len, comps)); print("pieces", sorted(map(len, comps))[-6:])
    for c in comps:
        if len(c) < big * .01 or min(v.co.x for v in c) > 5: bmesh.ops.delete(bm, geom=c, context="VERTS")
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    # two goes: everything but the face, then the face, which keeps more of the faces
    for part, n in (("rest", TRIS - FACE), ("face", FACE)):
        co = np.array([v.co for v in me.vertices]); w = (np.linalg.norm(co - [0, -.86, 1.27], axis=1) < .31) & (co[:, 1] < -.58); w = w if part == "face" else ~w; vg = o.vertex_groups.new(name=part); vg.add(np.where(w)[0].tolist(), 1.0, "REPLACE")
        F = np.array([p.vertices for p in me.polygons]); mine = w[F].any(1).sum(); m = o.modifiers.new("d", "DECIMATE"); m.ratio = (len(F) - mine + n) / len(F); m.vertex_group = part; bpy.ops.object.modifier_apply(modifier="d"); print("low", part, mine, "->", len(me.polygons))
    for v in me.vertices:
        if abs(v.co.x) < 2e-3: v.co.x = 0
    for p in me.polygons: p.use_smooth = True
    import gloam_body as B; B.FINE[0] = 0.; C = np.array([p.center for p in me.polygons]); N = np.array([p.normal for p in me.polygons]); lab = B.chart(C, N)
    ek = {}; nb = [[] for _ in C]
    for p in me.polygons:
        for e in p.edge_keys: ek.setdefault(e, []).append(p.index)
    for f in ek.values():
        if len(f) == 2: nb[f[0]].append(f[1]); nb[f[1]].append(f[0])
    for _ in range(4): lab = np.array([max(set(q := [lab[i], lab[i]] [:1] + [lab[j] for j in nb[i]]), key=lambda c: (q.count(c), c == lab[i])) for i in range(len(lab))])
    ar = np.array([p.area for p in me.polygons])
    for _ in range(12):                                    # crumbs go to the patch beside them
        seen = np.full(len(lab), -1); ch = False; k = 0
        for i in range(len(lab)):
            if seen[i] >= 0: continue
            st = [i]; c = []; seen[i] = k
            while st:
                q = st.pop(); c.append(q)
                for j in nb[q]:
                    if seen[j] < 0 and lab[j] == lab[i]: seen[j] = k; st.append(j)
            k += 1; o_ = [lab[j] for q in c for j in nb[q] if lab[j] != lab[i]]
            if ar[c].sum() < .012 and o_: lab[c] = max(set(o_), key=o_.count); ch = True
        if not ch: break
    print("islands", k, sorted(set(lab.tolist()))); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    for e in bm.edges: e.seam = len(e.link_faces) == 2 and lab[e.link_faces[0].index] != lab[e.link_faces[1].index]
    bm.to_mesh(me); bm.free(); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.unwrap(method="ANGLE_BASED", fill_holes=True, margin=.003); bpy.ops.uv.average_islands_scale()
    b = bmesh.from_edit_mesh(me); L = b.loops.layers.uv.active; b.faces.ensure_lookup_table(); SC = {1: 1.75, 2: .95, 4: .8, 5: .7, 3: .8, 12: .45, 13: 1.05, 14: .8, 17: .95, 18: .8, 15: .9, 16: .9, 11: .85}
    for q in b.faces:
        for l in q.loops: l[L].uv *= SC.get(int(lab[q.index]), 1.); l[L].uv.y *= BODY[2] / BODY[3]
    bmesh.update_edit_mesh(me); bpy.ops.uv.pack_islands(margin=.004, rotate=False, shape_method="CONCAVE", scale=True); bpy.ops.object.mode_set(mode="OBJECT")
    F = np.array([p.vertices for p in me.polygons]); uv = np.zeros(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); print("folded over on the sheet (must be empty)", folded(uv.reshape(-1, 3, 2), lab)); np.savez(f"{work}/low.npz", V=np.array([v.co for v in me.vertices]), F=F, uv=uv.reshape(-1, 3, 2), lab=lab)


def raster(uv, W, H):
    """texel -> triangle and its place in it"""
    tri = np.full((H, W), -1); bc = np.zeros((H, W, 3), np.float32); q = uv * [W, H]; q[..., 1] = H - q[..., 1]
    for i, t in enumerate(q):
        x0, y0 = np.maximum(np.floor(t.min(0) - 1).astype(int), 0); x1, y1 = np.minimum(np.ceil(t.max(0) + 1).astype(int), [W, H]); a, b, c = t; D = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if x1 <= x0 or y1 <= y0 or abs(D) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); u = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / D; v = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / D; w = 1 - u - v; m = (u >= -.001) & (v >= -.001) & (w >= -.001)
        tri[y0:y1, x0:x1][m] = i; bc[y0:y1, x0:x1][m] = np.stack([u, v, w], -1)[m]
    return tri, bc
def folded(uv, lab, n=512):
    """share of each patch that lies over another face on the sheet: those faces would wear the wrong paint"""
    k = np.zeros((n, n), int); hit = []
    for t in uv:
        q = (t.mean(0) + (t - t.mean(0)) * .9) * n; x0, y0 = np.floor(q.min(0)).astype(int); x1, y1 = np.ceil(q.max(0)).astype(int); X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); a, b, c = q; D = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]); D = D if abs(D) > 1e-9 else 1e9
        u = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / D; v = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / D; m = (u > 0) & (v > 0) & (u + v < 1); p = np.stack([Y[m], X[m]], 1).astype(int).clip(0, n - 1); np.add.at(k, (p[:, 0], p[:, 1]), 1); hit.append(p)
    r = {}
    for l in np.unique(lab): p = np.concatenate([h for h, j in zip(hit, lab) if j == l]); r[int(l)] = round(float((k[p[:, 0], p[:, 1]] > 1).mean()), 3) if len(p) else 0.
    return {l: x for l, x in r.items() if x > .005}
def vnormals(V, F):
    n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); N = np.zeros_like(V)
    for k in range(3): np.add.at(N, F[:, k], n)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
def half_normals(V, F):       # the two halves meet on x = 0, so the seam's normals lose their x; on a thin edge (the front of the teeth) nothing is left, and a zero normal is a NaN pixel the bloom blows up in the game: those keep their own
    N = vnormals(V, F); M = N.copy(); M[np.abs(V[:, 0]) < 1e-6, 0] = 0; L = np.linalg.norm(M, axis=1, keepdims=True); return np.where(L > .05, M / np.maximum(L, 1e-12), N)
def tangents(V, F, uv, t, n):
    T3 = V[F]; e1, e2 = T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0]; d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(abs(r) < 1e-12, 1e-12, r); T = ((e1 * d2[:, 1:] - e2 * d1[:, 1:]) / r[:, None])[t]; Bt = ((e2 * d1[:, :1] - e1 * d2[:, :1]) / r[:, None])[t]
    T = T - n * (T * n).sum(1, keepdims=True); T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9); Bs = np.cross(n, T); return T, Bs * np.sign((Bs * Bt).sum(1, keepdims=True) + 1e-9)
def texels(a):
    import gloam_body as B, gloam_paint as C
    P0, k = a; B.FINE[0] = 1.; p = P0 + k * .012; mv = np.zeros(len(p)) + .012
    for _ in range(4): s = np.clip(B.body(p)[0] * 1.15, -.014, .014); s = np.clip(mv - s, -.045, .050) - mv; mv += s; p = p + k * s[:, None]
    _, m, L, V, torso = B.body(p, True); f = lambda q: B.body(q)[0]; e = .0016; g = np.stack([f(p + np.eye(3)[i] * e) - f(p - np.eye(3)[i] * e) for i in range(3)], 1); g[:, 0] = np.where(p[:, 0] < e, 0, g[:, 0]); g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9); bad = (g * k).sum(1) < .05; g[bad] = k[bad]
    def fm(q): q = q.copy(); q[:, 0] = np.abs(q[:, 0]); return f(q)
    occ = [np.clip(1 - fm(p + g * h) / (h * .80), 0, 1) for h in (.015, .04, .09, .20)]; occ.append(-np.clip((.62 - np.clip(-fm(p - g * .012) / .012, 0, 1)) * 2, 0, 1)); c, me, sm, gl = C.colour(p, g, m, L, V, torso, occ, P0); return c, me, sm, gl, g
def bake(work, scale=1.):
    from multiprocessing import Pool; from scipy.ndimage import distance_transform_edt as edt; from PIL import Image
    z = np.load(f"{work}/low.npz"); V, F, uv = z["V"], z["F"], z["uv"]; W, H = int(BODY[2] * scale), int(BODY[3] * scale); N = half_normals(V, F); tri, bc = raster(uv.copy(), W, H); m = tri >= 0; t = tri[m]; b = bc[m][..., None]; P = (V[F[t]] * b).sum(1); n = (N[F[t]] * b).sum(1); n /= np.linalg.norm(n, axis=1, keepdims=True)
    with Pool(12) as p: out = p.map(texels, [(P[i:i + 9000], n[i:i + 9000]) for i in range(0, len(P), 9000)], 1)
    c, me, sm, gl, g = [np.concatenate(x) for x in zip(*out)]; T, Bs = tangents(V, F, uv, t, n); nt = np.stack([(g * T).sum(1), (g * Bs).sum(1), np.maximum((g * n).sum(1), .15)], 1); nt /= np.linalg.norm(nt, axis=1, keepdims=True); ix = edt(~m, return_distances=False, return_indices=True)
    def img(v, k): a = np.zeros((H, W, k), np.float32); a[m] = v.reshape(-1, k); return (np.clip(a[ix[0], ix[1]], 0, 1) * 255 + .5).astype(np.uint8)
    r = dict(alb=img(c, 3), nrm=img(nt * .5 + .5, 3), mat=img(np.stack([me, sm, gl], 1), 3)); np.savez(f"{work}/bake.npz", **r); Image.fromarray(r["alb"]).save(f"{work}/alb.png"); Image.fromarray(r["nrm"]).save(f"{work}/nrm.png"); Image.fromarray(r["mat"][..., 2]).save(f"{work}/glow.png"); print("baked", len(P))


def hats(L, js):
    """weights that pass from bone to bone along the sweep; js: [(name, where it starts)]"""
    from gloam_shapes import ss
    w = {}; n = len(js)
    for i, (nm, a) in enumerate(js): lo = ss(a - .055, a + .055, L) if i else 1.; hi = ss(js[i + 1][1] - .055, js[i + 1][1] + .055, L) if i + 1 < n else 0.; w[nm] = lo * (1 - hi) if i + 1 < n else lo * np.ones(len(L))
    return w
def body_weights(V, F, lab, names):
    """his left half: every point follows the bone under it, blended across the joints and evened out over the surface"""
    import gloam_body as B; from gloam_shapes import ss; from scipy.sparse import coo_matrix, diags
    I = {n: i for i, n in enumerate(names)}; J = B.JP; W = np.zeros((len(V), len(names))); at = lambda n, d=0: float(B.trunk(np.asarray(J[n])[None])[1][0]) + d; _, L, _ = B.trunk(V)
    js = [("pelvis", -1), ("spine_01", at("spine_01")), ("spine_02", at("spine_02")), ("spine_03", at("spine_03")), ("neck_01", at("neck_01", .07)), ("Head", at("Head", .09))]
    for n, w in hats(L, js).items(): W[:, I[n]] = w
    vl = np.zeros((len(V), 19), bool)
    for k in range(3): vl[F[:, k], lab] = True
    arm = vl[:, [2, 3, 8, 9, 13, 14, 15, 16, 17, 18]].any(1); leg = vl[:, [4, 5, 10, 11, 12]].any(1)
    x = V[:, 0]; cl = .75 * ss(.12, .34, x) * ss(.36, .16, np.linalg.norm((V - B.S) * [.8, 1, 1], axis=1)) * ~leg; W *= (1 - cl)[:, None]; W[:, I["clavicle_l"]] += cl
    d = B.N_(B.ua * .6 + np.array([.6, 0, 0])); a = arm * ss(-.17, .10, (V - B.S) @ d); bis = B.N_(B.ua + B.fa); lo = ss(-.075, .075, (V - B.E) @ bis); W *= (1 - a)[:, None]; W[:, I["upperarm_l"]] += a * (1 - lo); W[:, I["lowerarm_l"]] += a * lo
    t = B.N_(B.KN - B.H); g = leg * ss(-.10, .13, (V - B.H) @ t); sh = B.N_(B.AN - B.KN); kn = ss(-.075, .075, (V - B.KN) @ B.N_(t + sh)); W *= (1 - g)[:, None]; W[:, I["thigh_l"]] += g * (1 - kn); W[:, I["calf_l"]] += g * kn
    n = len(V); e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); M = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); M.data[:] = 1; M = diags(1 / np.maximum(np.asarray(M.sum(1)).ravel(), 1)) @ M
    for _ in range(10): W = .5 * W + .5 * (M @ W)
    # what is rigid: the claw and fist on the hand, the cuff on the forearm, boot and foot
    def fix(m, nm): W[m] = 0; W[m, I[nm]] = 1
    only = lambda *k: vl[:, list(k)].any(1); h = only(8, 9, 13, 14, 15, 16, 17, 18); k = ss(-.27, .03, (V - B.W) @ B.N_(B.HK))[h]; W[h] = 0; W[h, I["hand_l"]] = k; W[h, I["lowerarm_l"]] = 1 - k   # glove and claw are one piece: the wrist bends over a hand's breadth
    q = (arm & ((V - B.W) @ B.N_(B.HK) < .02) & ((V - B.E) @ B.fa > -.12) & ~only(6, 7))[:, None]
    for _ in range(8): W = np.where(q, .5 * W + .5 * (M @ W), W)
    b = only(10, 11, 12); f = ss(.27, .13, V[:, 2]); W[b] = 0; W[b, I["calf_l"]] = (1 - f)[b]; W[b, I["foot_l"]] = f[b]
    hd = ss(at("Head", .02), at("Head", .10), L) * (V[:, 1] < -.40) * ~arm; W *= (1 - hd)[:, None]; W[:, I["Head"]] += hd; return W


def toq(M):
    from math import sqrt
    w = sqrt(max(0, 1 + M[0, 0] + M[1, 1] + M[2, 2])) / 2; assert w > .1; return [float(x) for x in ((M[2, 1] - M[1, 2]) / 4 / w, (M[0, 2] - M[2, 0]) / 4 / w, (M[1, 0] - M[0, 1]) / 4 / w, w)]
def glue(work, old, tex, out):
    import glb_io as g, gloam_body as B, gloam_cloth as C; from PIL import Image
    z = np.load(f"{work}/low.npz"); V, F, uv, lab = z["V"], z["F"], z["uv"], z["lab"]; N = half_normals(V, F); st = np.load(f"{work}/stance.npz"); names = st["names"].tolist(); I = {n: i for i, n in enumerate(names)}; W = body_weights(V, F, lab, names); px = np.array([SHEET, SHEET], float)
    key = np.concatenate([F.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 1e5)], 1); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); vi = F.reshape(-1)[first]; u = uv.reshape(-1, 2)[first]; f = inv.reshape(-1, 3); u = np.stack([BODY[0] + u[:, 0] * BODY[2], BODY[1] + (1 - u[:, 1]) * BODY[3]], 1) / px
    sw = [I[n[:-2] + "_r"] if n.endswith("_l") else I[n[:-2] + "_l"] if n.endswith("_r") else i for i, n in enumerate(names)]; A_ = [(V[vi], N[vi], u, W[vi], f), (V[vi] * [-1, 1, 1], N[vi] * [-1, 1, 1], u, W[vi][:, sw], f[:, ::-1])]
    def add(V, F, U, w, N=None): A_.append((V, vnormals(V, F) if N is None else N, U / px, w, F))
    for V, F, U, w in C.panels():
        if isinstance(w, str): Wt = np.zeros((len(V), len(names))); at = lambda n: float(B.trunk(np.asarray(B.JP[n])[None])[1][0]); [Wt.__setitem__((slice(None), I[n]), q) for n, q in hats(B.trunk(V)[1], [("pelvis", -1), ("spine_01", at("spine_01")), ("spine_02", at("spine_02")), ("spine_03", at("spine_03"))]).items()]
        else:
            Wt = np.zeros((len(V), len(names)))
            for n, q in w.items(): Wt[:, I[n]] += q
        add(V, F, U, Wt)
    import gloam_crown as K
    for V, F, U, w in K.parts(): Wt = np.zeros((len(V), len(names))); Wt[:, I["Head"]] = 1; add(V, F, U, Wt)
    # Wisp and the key ring, as they were
    h = g.Hero(old); b2 = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1); oV, oN, oU, oF = b2(h.V), b2(h.N), h.UV.copy(), h.F; dom = np.array(h.jnames)[h.J[np.arange(len(h.W)), h.W.argmax(1)]]; G0 = h.globals_(h.rest); o0 = {n: b2(G0[k][:3, 3][None])[0] for n, k in zip(h.jnames, h.joints)}
    pos, rest, turn = st["pos"].copy(), st["rest"].copy(), st["turn"].copy()
    kx, kl = .230, B.LB + .005; c = np.array([kx, np.interp(kl, B.SL, B.SW[:, 0]), np.interp(kl, B.SL, B.SW[:, 1])]); dy, dz = np.interp(kl + .02, B.SL, B.SW[:, 0]) - np.interp(kl - .02, B.SL, B.SW[:, 0]), np.interp(kl + .02, B.SL, B.SW[:, 1]) - np.interp(kl - .02, B.SL, B.SW[:, 1]); n = np.array([0, -dz, dy]) / np.hypot(dy, dz)
    hang = c + n * (C.outer(c, n, .022, .40)[0] + .10); print("keys at", hang.round(3))
    for grp, sh, rect in ((("wisp",), None, True), (("sb_64",), hang - o0["sb_64_0"], False)):
        vm = np.array([d.startswith(grp) for d in dom]); ff = oF[vm[oF].all(1)]; us = np.unique(ff); mp = np.full(len(oV), -1); mp[us] = np.arange(len(us)); U = oU[us] * [2048, 1024]; Wt = np.zeros((len(us), len(names)))
        for k in range(4): np.add.at(Wt, (np.arange(len(us)), [I[h.jnames[q]] for q in h.J[us, k]]), h.W[us, k])
        if grp[0] == "wisp": P = oV[us] + (rest[I["wisp"]] - o0["wisp"]); U = (U - C.OLD_WISP[:2]) * C.WISP[2] / C.OLD_WISP[2] + C.WISP[:2]
        else:
            P = oV[us] + sh; Q = U.copy()
            for k, (x, y) in C.OLD_SW.items(): m = np.abs(U[:, 0] - x - 30) < 35; Q[m] = (U[m] - [x + 30, y + 30]) * .7 + [C.SW[k][0] + 24, C.SW[k][1] + 24]
            U = Q
        add(P, mp[ff], U, Wt, oN[us])
    # R.I.P. on the left heel
    B.FINE[0] = 1.; hc = B.AN + B.BF * -.03; q = np.array([[-1, -.45], [1, -.45], [1, .45], [-1, .45]]) * .075; P = np.array([[*(hc[:2] + B.BO[:2] * a + B.BF[:2] * b), -.0325] for a, b in q]); hx, hy, hw, hh = C.HEEL; Wt = np.zeros((4, len(names))); Wt[:, I["foot_l"]] = 1; U = np.array([[hx + hw - 1, hy + 1], [hx + 1, hy + 1], [hx + 1, hy + hh - 1], [hx + hw - 1, hy + hh - 1]], float); f = np.array([[0, 2, 1], [0, 3, 2]]); fn = np.cross(P[f[0, 1]] - P[f[0, 0]], P[f[0, 2]] - P[f[0, 0]]); f = f if fn[2] < 0 else f[:, ::-1]; add(P, f, U, Wt)
    # the spring chains sit on the new cloth
    from gloam_shapes import ss
    pel = I["pelvis"]; ends = {}       # every joint of the chains, the last ones (no skin) too
    for cols, path_, w0 in (((20, 21, 22, 23), C.FP, .155), ((24, 25, 26, 27), C.BP, .16)):
        for a, k in enumerate(cols):
            for i, v in enumerate((.10, .38, .68, .98)): p = C.along(path_, np.array([v]))[0]; p[0] = (a / 3 * 2 - 1) * w0 * .85; at = rest[pel] + turn[pel].T @ (p - pos[pel]); at = at + [0, C.OFF[k // 24][i], 0]; p = pos[pel] + turn[pel] @ (at - rest[pel]); tip = f"sb_{k}_{i}"; q = I.get(tip); ends[tip] = at; q is not None and (pos.__setitem__(q, p), turn.__setitem__(q, turn[pel]), rest.__setitem__(q, at))
    s3 = I["spine_01"]                 # the keys hang from the belt
    o0["sb_64_2"] = b2(G0[[x.get("name") for x in h.j["nodes"]].index("sb_64_2")][:3, 3][None])[0]
    for n in ("sb_64_0", "sb_64_1", "sb_64_2"): p = hang + o0[n] - o0["sb_64_0"]; ends[n] = rest[s3] + turn[s3].T @ (p - pos[s3]); q = I.get(n); q is not None and (pos.__setitem__(q, p), turn.__setitem__(q, turn[s3]), rest.__setitem__(q, ends[n]))
    for n in ("wisp", "wisp_wing_l", "wisp_wing_r"): pos[I[n]] = rest[I[n]]; turn[I[n]] = np.eye(3)
    V, N, U, W = [np.concatenate([a[k] for a in A_]) for k in range(4)]; off = np.cumsum([0] + [len(a[0]) for a in A_]); F = np.concatenate([a[4] + o for a, o in zip(A_, off)]); o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); w[w < .01] = 0; w /= w.sum(1, keepdims=True)
    M = np.einsum("nk,nkij->nij", w, turn[o]); t = np.einsum("nk,nki->ni", w, pos[o] - np.einsum("nkij,nkj->nki", turn[o], rest[o])); print("least room to turn back", np.linalg.det(M).min().round(3)); R = np.linalg.solve(M, (V - t)[..., None])[..., 0]; Nr = np.einsum("nji,nj->ni", M, N); Nr /= np.linalg.norm(Nr, axis=1, keepdims=True)
    # the skeleton with the chains where they hang
    j, bn = g.load(f"{work}/rig.glb"); nn = [x.get("name") for x in j["nodes"]]; ky = nn.index("sb_64_0")
    for x in j["nodes"]:
        if ky in x.get("children", []): x["children"].remove(ky)
        if "children" in x and not x["children"]: del x["children"]
    j["nodes"][nn.index("spine_01")].setdefault("children", []).append(ky); g.save(f"{work}/rig2.glb", j, bn); H2 = g.Hero(f"{work}/rig2.glb"); W0 = g.Hero(f"{work}/rig.glb")
    G1 = W0.globals_(W0.rest); node = dict(zip(H2.jnames, H2.joints)); nm = {k: x.get("name", "") for k, x in enumerate(j["nodes"])}; b2g = lambda P: np.stack([P[:, 0], P[:, 2], -P[:, 1]], 1)
    for k in H2.order:
        if nm.get(k, "").startswith("sb_"): G1[k][:3, 3] = b2g(ends[nm[k]][None])[0]
    for k in H2.order:
        if nm.get(k, "").startswith("sb_"): p = H2.parent[k]; Lm = np.linalg.inv(G1[p]) @ G1[k]; j["nodes"][k]["translation"] = [float(x) for x in Lm[:3, 3]]; j["nodes"][k]["rotation"] = toq(Lm[:3, :3])
    jn = [H2.jnames.index(n) for n in names]; J = np.array(jn)[o]; bb = g.set_geometry(j, bytearray(bn), b2g(R), b2g(Nr), U, J, w, F); a = j["accessors"][j["skins"][0]["inverseBindMatrices"]]; q = j["bufferViews"][a["bufferView"]]["byteOffset"] + a.get("byteOffset", 0); ib = np.array([np.linalg.inv(G1[k]).T for k in H2.joints], np.float32).tobytes(); bb[q:q + len(ib)] = ib
    os.makedirs(out, exist_ok=True); g.save(f"{out}/SB_Hero_gloam_HD.glb", j, bb); print("tris", len(F), "verts", len(V), "parts", [len(a[4]) for a in A_], "box", R.min(0).round(2), R.max(0).round(2))
    b = np.load(f"{work}/bake.npz"); T = lambda a, w, h: Image.fromarray(a).resize((w, h), Image.LANCZOS)
    def sheet(kind, size, fill):
        im = Image.new("RGB", (size, size), fill); k = size / SHEET; im.paste(T(b[{"albedo": "alb", "normal": "nrm"}.get(kind, "mat")] if kind != "glow" else np.repeat(b["mat"][..., 2:], 3, 2), int(BODY[2] * k), int(BODY[3] * k)), (0, 0))
        if kind == "albedo":
            for (x, y, w, h), a in {**C.pictures(tex), **K.pictures()}.items(): im.paste(T(a, w, h) if a.shape[:2] != (h, w) else Image.fromarray(a), (x, y))
        if kind == "glow": gl = Image.open(f"{tex}/SB_Hero_gloam_HD_glow.png").convert("RGB"); q = gl.width / 2048; x, y, w, h = C.OLD_WISP; im.paste(gl.crop([int(v * q) for v in (x, y, x + w, y + h)]).resize((int(C.WISP[2] * k), int(C.WISP[3] * k))), (int(C.WISP[0] * k), int(C.WISP[1] * k))); x, y, w, h = K.GLOW; im.paste((230,) * 3, [int(v * k) for v in (x, y, x + w, y + h)])
        if kind == "mat": a = np.asarray(im).copy(); a[..., 2] = 0; a[int(BODY[3] * k):] = [0, 60, 0]; im = Image.fromarray(a)
        return im
    n = f"{out}/SB_Hero_gloam_HD_"; sheet("albedo", 2048, (90, 90, 95)).save(n + "albedo.jpg", quality=91, subsampling=0); sheet("normal", 1024, (128, 128, 255)).save(n + "normal.jpg", quality=92, subsampling=0); sheet("glow", 1024, (0, 0, 0)).convert("L").save(n + "glow.png"); sheet("mat", 512, (0, 60, 0)).save(n + "mat.png")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if a[0] == "grid": grid(a[1], *map(float, a[2:3]))
    if a[0] == "mesh": mesh(a[1])
    if a[0] == "bake": bake(a[1], *map(float, a[2:3]))
    if a[0] == "glue": glue(*a[1:5])
