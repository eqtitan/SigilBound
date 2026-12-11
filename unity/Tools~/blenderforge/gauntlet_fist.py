"""gauntlet_fist.py : a closed plate-gauntlet fist modelled in code (Aurelia, 2026-12-11), so a generated open hand needs no new image.
Laid out as strings of balls in the T-pose of the hero's LEFT hand (x out along the arm, -y the thumb side, palm down), fused by a
voxel remesh (closed by construction). build(origin, tris) -> (points, triangles, uv per corner 0..1, painter(H) -> (H, H, 3) picture)."""
import bpy, bmesh, numpy as np
from mathutils import Vector, Matrix
def _layout():
    B = []   # (centre, radius, part): 0 back of the hand, 1-4 fingers from the thumb side, 5 thumb, 6 wrist, 7 knuckle guard
    def line(a, b, r0, r1, part, n=7):
        for t in np.linspace(0, 1, n): B.append((np.array(a) * (1 - t) + np.array(b) * t, r0 + (r1 - r0) * t, part))
    for y in np.linspace(-.018, .018, 4): line((-.030, y, .002), (.012, y * 1.15, .002), .027, .029, 6, 5)          # stump inside the cuff
    for y in np.linspace(-.029, .029, 6): line((.030, y, .009), (.064, y * 1.10, .008), .0265, .0265, 0, 6)         # back of the hand
    for y in np.linspace(-.024, .024, 5): line((.028, y, -.016), (.058, y, -.020), .020, .020, 0, 5)                 # heel of the palm
    for y in np.linspace(-.041, .041, 12): line((.061, y, .027), (.072, y, .0225), .0085, .0085, 7, 3)               # raised edge of the hand plate
    for i, (y, l) in enumerate(((-.0375, .96), (-.0125, 1.04), (.0125, 1.0), (.0370, .88))):
        a = (.077, y, .009); b = (.077 + .024 * l, y, -.030 * l); c = (.077 - .006 * l, y * .97, -.060 * l); d = (.046, y * .95, -.047)
        line(a, b, .0158, .0148, i + 1, 8); line(b, c, .0146, .0136, i + 1, 7); line(c, d, .0134, .0120, i + 1, 6)
    line((.022, -.034, -.006), (.034, -.056, -.022), .0195, .0165, 5, 7); line((.034, -.056, -.022), (.066, -.050, -.052), .0162, .0145, 5, 7); line((.066, -.050, -.052), (.082, -.024, -.066), .0142, .0120, 5, 6)
    return B
def _charts(o):
    """Few large texture islands: each face takes the box side its smoothed normal looks at, joined patches of one side are one island."""
    me = o.data; n = len(me.polygons); N = np.array([p.normal[:] for p in me.polygons]); ar = np.array([p.area for p in me.polygons]); E = {}
    for p in me.polygons:
        for e in p.edge_keys: E.setdefault(e, []).append(p.index)
    nb = [[] for _ in range(n)]; [(nb[a].append(b), nb[b].append(a)) for v in E.values() if len(v) == 2 for a, b in [v]]
    for _ in range(4): N = np.array([N[i] * ar[i] + sum((N[j] * ar[j] for j in nb[i]), np.zeros(3)) for i in range(n)]); N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    side = np.argmax(np.concatenate([N, -N], 1), 1)
    for _ in range(6):   # a lone face joins the side of most of its neighbours
        side = np.array([max(set(q := [side[j] for j in nb[i]] + [side[i]]), key=lambda k: (q.count(k), k == side[i])) for i in range(n)])
    uvl = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers.active; off = {}; isl = -np.ones(n, int); c = 0
    for i in range(n):
        if isl[i] >= 0: continue
        st = [i]; isl[i] = c
        while st:
            for j in nb[st.pop()]:
                if isl[j] < 0 and side[j] == side[i]: isl[j] = c; st.append(j)
        c += 1
    for p in me.polygons:
        k = side[p.index]; a, b = [(1, 2), (0, 2), (0, 1)][k % 3]
        for l in p.loop_indices: v = me.vertices[me.loops[l].vertex_index].co; uvl.data[l].uv = (v[a] * (1 if k < 3 else -1) + isl[p.index] * .5, v[b])   # islands apart, so the packer sees them as separate
    print("[fist] texture islands", c); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.pack_islands(margin=.012); bpy.ops.object.mode_set(mode="OBJECT")
def build(origin, tris):
    B = _layout(); me = bpy.data.meshes.new("fist"); bm = bmesh.new()
    for c, r, k in B: bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r, matrix=Matrix.Translation(Vector(c)))
    bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("fist", me); bpy.context.scene.collection.objects.link(o)
    bpy.ops.object.select_all(action="DESELECT"); bpy.context.view_layer.objects.active = o; o.select_set(True)
    for kind, kw in (("REMESH", dict(mode="VOXEL", voxel_size=.0022)), ("SMOOTH", dict(iterations=4, factor=.5))):
        m = o.modifiers.new("m", kind); [setattr(m, a, b) for a, b in kw.items()]; bpy.ops.object.modifier_apply(modifier="m")
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = tris / sum(len(p.vertices) - 2 for p in o.data.polygons); bpy.ops.object.modifier_apply(modifier="d")
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT"); _charts(o)
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = [tuple(p.vertices) for p in me.polygons]; uvl = me.uv_layers.active.data; UV = [[uvl[l].uv[:] for l in p.loop_indices] for p in me.polygons]
    n_ = {}; [n_.__setitem__(frozenset(f), n_.get(frozenset(f), 0) + 1) for f in F]; ok = [n_[frozenset(f)] == 1 for f in F]; F, UV = [f for f, t in zip(F, ok) if t], [u for u, t in zip(UV, ok) if t]   # two faces on the same corners: a flat sliver, dropped
    bpy.data.objects.remove(o); C = np.array([c for c, r, k in B]); R = np.array([r for c, r, k in B]); K = np.array([k for c, r, k in B])
    def painter(H, gold):
        out = np.ones((H, H, 3)) * gold * .40; pos = np.full((H, H, 3), np.nan)
        for pad in (3, 0):
            for f, u in zip(F, UV):
                u = np.array(u) * H; d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
                if abs(d) < 1e-9: continue
                x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + pad, H); x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
                b = ((x - u[0, 0]) * (u[2, 1] - u[0, 1]) - (y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (x - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) + .01
                m = (b > -e) & (c > -e) & (b + c < 1 + e); T = P[list(f)]; pos[y0:y1, x0:x1][m] = T[0] + b[m][:, None] * (T[1] - T[0]) + c[m][:, None] * (T[2] - T[0])
        I = np.argwhere(~np.isnan(pos[..., 0])); q = pos[I[:, 0], I[:, 1]]; D = np.full((len(q), 8), 9.)
        for k in range(8): D[:, k] = (np.sqrt(((q[:, None] - C[K == k][None]) ** 2).sum(-1)) - R[K == k]).min(1)
        S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); s = np.sort(D, 1); groove = 1 - S(.0005, .0050, s[:, 1] - s[:, 0])   # dark line where two parts meet
        near = np.argmin(D, 1); fin = (near >= 1) & (near <= 4); seam = fin * np.maximum(1 - S(.0008, .0022, np.abs(q[:, 2] + .0235)), (1 - S(.0008, .0022, np.abs(q[:, 0] - .060))) * (q[:, 2] < -.03))   # finger plates
        rng = np.random.default_rng(3); nz = sum(np.sin(q @ rng.normal(0, f, 3) + rng.uniform(0, 6)) for f in (60, 130, 240)) / 3
        light = (.445 + .04 * nz) * (1 + .22 * S(.006, .030, q[:, 2])) * (1 - .28 * S(-.035, -.062, q[:, 2])) + .10 * (near == 7)
        w = np.clip(np.maximum(groove * .85, seam * .75), 0, 1)[:, None]; col = gold * light[:, None] * (1 - w) + np.array([.17, .115, .05]) * w; out[I[:, 0], I[:, 1]] = np.clip(col, .02, 1); return out
    return P + np.array(origin), F, UV, painter
