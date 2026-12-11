"""uv_unshare.py IN.glb RAW.glb OUT.glb [--keep-above Z] [--box X0,X1,Y0,Y1,Z0,Z1] : gives every face its own place in the texture.
The P0 solidify step can lay two surfaces over the same texels (a pauldron's inside over its plate); whichever was baked last
shows on both, as a hard-edged patch no repaint can remove. Faces whose texels belong to a face more than 3 cm away move to
free texture space as flat patches and are baked again from the RAW generated mesh (nearest surface facing the same way).
--keep-above Z (metres at 1.85 m) leaves faces above Z in place, for areas repainted since the raw mesh (Brega's helm).
--box also moves every face inside it, and faces without a texture place always move (what unbridge.py cut and filled).
Exits 1 if any face still shares texels or a patch does not fit."""
import sys, bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[1:]; keep = float(a[a.index("--keep-above") + 1]) if "--keep-above" in a else 9.0
bx = [float(x) for x in a[a.index("--box") + 1].split(",")] if "--box" in a else None
def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=path); o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = o.data; me.calc_loop_triangles()
    P = np.array([list(o.matrix_world @ v.co) for v in me.vertices]); T = np.array([t.vertices[:] for t in me.loop_triangles]); L = np.array([t.loops[:] for t in me.loop_triangles]); uv = np.array([l.uv[:] for l in me.uv_layers.active.data])
    im = bpy.data.images[0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); N = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); A = np.linalg.norm(N, axis=1); return o, im, P, T, L, uv, px, N / np.maximum(A, 1e-12)[:, None], A / 2
_, _, RP, RT, RL, Ruv, Rpx, RN, _ = load(a[1]); rb = BVHTree.FromPolygons([Vector(p) for p in RP], [tuple(map(int, t)) for t in RT])
o, im, P, T, L, uv, px, N, A = load(a[0]); H, W = px.shape[:2]; k = 1.85 / (P[:, 2].max() - P[:, 2].min()); Z = (P[T].mean(1)[:, 2] - P[:, 2].min()) * k; C = P[T].mean(1) * k
print(f"[uv] boxes: body {P.min(0).round(3)} {P.max(0).round(3)}; raw {RP.min(0).round(3)} {RP.max(0).round(3)}")
def cover(u, pad=0.0):
    d = (u[1, 0] - u[0, 0]) * (u[2, 1] - u[0, 1]) - (u[2, 0] - u[0, 0]) * (u[1, 1] - u[0, 1])
    if abs(d) < 1e-9: return None
    q = int(np.ceil(pad)); x0, y0 = np.maximum(np.floor(u.min(0)).astype(int) - q, 0); x1, y1 = np.minimum(np.ceil(u.max(0)).astype(int) + 1 + q, [W, H]); X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
    b = ((X - u[0, 0]) * (u[2, 1] - u[0, 1]) - (Y - u[0, 1]) * (u[2, 0] - u[0, 0])) / d; c = ((Y - u[0, 1]) * (u[1, 0] - u[0, 0]) - (X - u[0, 0]) * (u[1, 1] - u[0, 1])) / d; e = pad / np.sqrt(abs(d)) - (0.02 if pad == 0 else 0)
    m = (b > -e) & (c > -e) & (b + c < 1 + e); yy, xx = np.where(m); return yy + y0, xx + x0, b[m], c[m]
def shared(uv):
    own = np.full((H, W), -1); bad = set()
    for f in range(len(T)):
        r = cover(uv[L[f]] * [W, H]);
        if r is None: continue
        prev = own[r[0], r[1]]
        for g in np.unique(prev[prev >= 0]):
            if (prev == g).sum() >= 3 and np.linalg.norm(C[f] - C[g]) > .03: bad |= {f, int(g)}
        own[r[0], r[1]] = f
    return bad, own
bad, own = shared(uv); c3 = np.stack([C[:, 0], C[:, 1], Z], 1); uA = np.array([abs(np.linalg.det(np.array([uv[L[f]][1] - uv[L[f]][0], uv[L[f]][2] - uv[L[f]][0]]))) for f in range(len(T))])
extra = {f for f in range(len(T)) if A[f] > 0 and (uA[f] * W * H < .02 and A[f] * k * k > 1e-7 or bx and all(bx[2 * i] < c3[f][i] < bx[2 * i + 1] for i in range(3)))}; mv = sorted({f for f in bad if Z[f] < keep} | extra); print(f"[uv] {len(bad)} faces share texels ({1e4 * k * k * A[sorted(bad)].sum():.0f} cm2), {len(mv)} move")
ms = set(mv); used = np.zeros((H, W), bool)
for f in range(len(T)):
    if f in ms: continue
    r = cover(uv[L[f]] * [W, H], 3)
    if r: used[r[0], r[1]] = True
key = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].ravel(); ed = {}
for f in mv:
    for i in range(3): ed.setdefault(tuple(sorted((key[T[f][i]], key[T[f][(i + 1) % 3]]))), []).append(f)
left, groups = set(mv), []
while left:
    s = max(left, key=lambda f: A[f]); g, st = [], [s]; left.discard(s)
    while st:
        f = st.pop(); g.append(f)
        for i in range(3):
            for q in ed[tuple(sorted((key[T[f][i]], key[T[f][(i + 1) % 3]])))]:
                if q in left and N[q] @ N[s] > 0.6: left.discard(q); st.append(q)
    groups.append((s, g))
uvA = np.array([abs(np.linalg.det(np.array([uv[L[f]][1] - uv[L[f]][0], uv[L[f]][2] - uv[L[f]][0]]))) / 2 * W * H for f in range(len(T))]); dens = np.sqrt(np.median(uvA[A > 0] / A[A > 0])); fail = 0
pl = []
for s, g in groups:
    n = N[s]; x = np.cross(n, [0, 0, 1] if abs(n[2]) < .9 else [1, 0, 0]); x /= np.linalg.norm(x); y = np.cross(n, x); Q = np.stack([P[T[g]] @ x, P[T[g]] @ y], -1) * dens; Q -= Q.reshape(-1, 2).min(0); pl.append((g, Q))
for g, Q in sorted(pl, key=lambda t: -np.prod(t[1].reshape(-1, 2).max(0))):
    ok = False
    for sc in (1, .75, .5, .35):
        w, h = np.ceil(Q.reshape(-1, 2).max(0) * sc).astype(int) + 8; I = np.pad(used.astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        if w >= W or h >= H: continue
        fr = np.argwhere(I[h:, w:] - I[:-h, w:] - I[h:, :-w] + I[:-h, :-w] == 0)
        if len(fr): y0, x0 = fr[0]; ok = True; break
    if not ok: fail += 1; continue
    used[y0:y0 + h, x0:x0 + w] = True
    for f, q in zip(g, Q): uv[L[f]] = (q * sc + [x0 + 4, y0 + 4]) / [W, H]
miss = n = 0; done = np.zeros((H, W), bool)
for pad in (3, 0):   # the padding first, the faces' own texels on top
    for f in mv:
        r = cover(uv[L[f]] * [W, H], pad)
        if r is None: continue
        A0, A1, A2 = P[T[f]]
        for yy, xx, b, c in zip(*r):
            q = A0 + np.clip(b, -.2, 1.2) * (A1 - A0) + np.clip(c, -.2, 1.2) * (A2 - A0); best = None
            for hp, _, gi, ds in rb.find_nearest_range(Vector(q), .03 / k):
                if RN[gi] @ N[f] > .2 and (best is None or ds < best[0]): best = (ds, gi, np.array(hp))
            if best is None:
                hp, _, gi, ds = rb.find_nearest(Vector(q)); best = (ds, gi, np.array(hp)); miss += pad == 0
            _, gi, hp = best; B0, B1, B2 = RP[RT[gi]]; v0, v1, v2 = B1 - B0, B2 - B0, hp - B0; d0, d1, d2, e0, e1 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; dd = d0 * d2 - d1 * d1
            if abs(dd) < 1e-18: continue
            u1, u2 = (d2 * e0 - d1 * e1) / dd, (d0 * e1 - d1 * e0) / dd; t = (1 - u1 - u2) * Ruv[RL[gi][0]] + u1 * Ruv[RL[gi][1]] + u2 * Ruv[RL[gi][2]]
            px[yy, xx, :3] = Rpx[int(np.clip(t[1] * Rpx.shape[0], 0, Rpx.shape[0] - 1)), int(np.clip(t[0] * Rpx.shape[1], 0, Rpx.shape[1] - 1)), :3]; n += pad == 0
for i, l in enumerate(o.data.uv_layers.active.data): l.uv = uv[i]
im.pixels[:] = px.ravel(); im.update(); im.pack(); after = len(shared(uv)[0]); bpy.ops.export_scene.gltf(filepath=a[2], export_format="GLB")
print(f"[uv] {len(groups)} patches, {n} texels baked, {miss} with no raw surface facing the same way within 3 cm, {fail} did not fit; still sharing: {after}"); sys.exit(1 if fail or after else 0)
