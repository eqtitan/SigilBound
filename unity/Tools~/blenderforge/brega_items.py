"""brega_items.py hammer|wheel IN.glb OUT.glb : Brega's held items reshaped to his portrait card, from the meshes already made (no
generation). The first items had a tan wooden hammer head with two spikes and thin pegs on a metal-bound wheel; his card shows a
weathered steel head with a round boss on each face, and a brown wooden wheel with broad flat paddle handles."""
import sys, bpy, numpy as np
kind, src, out = sys.argv[1:4]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o = next(o for o in bpy.data.objects if o.type == "MESH"); me = o.data; M = o.matrix_world; Mi = M.inverted()
V = np.array([list(M @ v.co) for v in me.vertices]); uv = me.uv_layers.active.data; im = next(i for i in bpy.data.images if i.size[0] > 8); W, H = im.size
px = np.array(im.pixels[:], np.float32).reshape(H, W, 4)
def mask(sel, grow=2.0):   # texels of the polygons picked by sel(centre, normal)
    m = np.zeros((H, W), bool)
    for p in me.polygons:
        if not sel(M @ p.center, p): continue
        u = np.array([uv[l].uv[:] for l in p.loop_indices]) * [W, H]
        for i in range(1, len(u) - 1):
            t = u[[0, i, i + 1]]; d = np.linalg.det(np.array([t[1] - t[0], t[2] - t[0]]))
            if abs(d) < 1e-9: continue
            x0, y0 = np.maximum(np.floor(t.min(0)).astype(int) - 3, 0); x1, y1 = np.minimum(np.ceil(t.max(0)).astype(int) + 4, [W, H]); X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            b = ((X - t[0, 0]) * (t[2, 1] - t[0, 1]) - (Y - t[0, 1]) * (t[2, 0] - t[0, 0])) / d; c = ((Y - t[0, 1]) * (t[1, 0] - t[0, 0]) - (X - t[0, 0]) * (t[1, 1] - t[0, 1])) / d; e = grow / abs(d) ** .5
            m[y0:y1, x0:x1] |= (b > -e) & (c > -e) & (b + c < 1 + e)
    return m
rgb = px[..., :3]; lum = lambda a: a @ np.array([.3, .59, .11], np.float32)
if kind == "hammer":
    head = mask(lambda c, p: c.z > .235); L = lum(rgb); green = (rgb[..., 1] > rgb[..., 0] * 1.08) & (rgb[..., 1] > rgb[..., 2] * 1.5)
    steel = np.clip((L - .30) * 1.1 + .27, .04, .52)[..., None] * np.array([.86, 1.0, .94], np.float32)
    rgb[head & ~green] = steel[head & ~green]; rgb[head & green] *= .8
    wood = mask(lambda c, p: c.z <= .235, 0.5) & ~head; rgb[wood] *= np.array([.72, .66, .62], np.float32)
    top = V[V[:, 2] > .47, 1]; mid, face = (top.min() + top.max()) / 2, np.ptp(top) / 2 + .003   # the spikes start beyond the end plates: pressed to a low round boss
    for i, (x, y, z) in enumerate(V):
        h = abs(y - mid) - face; dx, dz = x, z - .385; rr = (dx * dx + dz * dz) ** .5
        if z < .28 or h <= 0 or rr > .09: continue
        if h < .035: k = .058 / max(rr, 1e-6); h2 = .022 if h > .008 else 0.0
        else: k = min(1.25, .050 / max(rr, 1e-6)); h2 = .022
        V[i] = (dx * k, mid + np.sign(y - mid) * (face + h2), .385 + dz * k)
else:
    rim = mask(lambda c, p: (c.y ** 2 + c.z ** 2) ** .5 > .27); L = lum(rgb); sat = rgb.max(-1) - rgb.min(-1)
    rgb[...] = np.where((rim & (sat < .16))[..., None], np.clip(L * .55 + .10, .05, .55)[..., None] * np.array([1.0, .78, .62], np.float32), rgb)
    rgb[rim] *= np.array([.80, .77, .74], np.float32); rest = ~rim; rgb[rest] *= .88
    r = np.hypot(V[:, 1], V[:, 2]); R0, n = .412, 0; peg = (r > R0) & (np.abs(V[:, 0]) < .030); a = np.arctan2(V[:, 2], V[:, 1])
    c = np.degrees(np.sort(a[r > .475])) % 360; c = np.sort(c); cut = np.where(np.diff(np.append(c, c[0] + 360)) > 8)[0]; ctr = []
    for s, e in zip(np.roll(cut, 1) + 1, cut): g = c[s:e + 1] if s <= e else np.append(c[s:] - 360, c[:e + 1]); ctr.append(np.radians(g.mean()))
    print("[items] handles at", [int(round(np.degrees(x))) for x in ctr]); ctr = np.array(ctr)
    for i in np.where(peg)[0]:
        d = (a[i] - ctr + np.pi) % (2 * np.pi) - np.pi; j = np.argmin(abs(d)); t = r[i] * np.sin(d[j]); q = r[i] * np.cos(d[j])
        if abs(t) > .040: continue
        w = min(1, max(0, (q - R0) / .012)); t = np.clip(t * (1 + 1.9 * w), -.040, .040) * (1 + .40 * min(1, max(0, (q - .45) / .05))); q = min(R0 + (q - R0) * 1.95, .560)
        V[i, 1] = q * np.cos(ctr[j]) - t * np.sin(ctr[j]); V[i, 2] = q * np.sin(ctr[j]) + t * np.cos(ctr[j]); n += 1
    print(f"[items] {n} handle corners widened")
from mathutils import Vector
for i, v in enumerate(me.vertices): v.co = Mi @ Vector(V[i])
if kind == "wheel":   # two leather straps round the forearm (it runs along Z behind the wheel), on texels of their own
    used = mask(lambda c, p: True, 6.0).astype(np.int32); I = np.pad(used.cumsum(0).cumsum(1), ((1, 0), (1, 0))); w, h = W // 5, H // 40
    free = (I[h:, w:] - I[:-h, w:] - I[h:, :-w] + I[:-h, :-w]) == 0
    while not free.any(): w = int(w * .85); h = int(h * .9); free = (I[h:, w:] - I[:-h, w:] - I[h:, :-w] + I[:-h, :-w]) == 0
    y0, x0 = np.argwhere(free)[0]; Y, X = np.mgrid[0:h, 0:w]; e = np.minimum(Y, h - 1 - Y) / h; rng = np.random.default_rng(1)
    v = .80 + .12 * rng.random((h, w)) + .22 * (np.abs(e - .16) < .05) * ((X // 6) % 2); v *= np.where(e < .07, .6, 1)
    px[y0:y0 + h, x0:x0 + w, :3] = v[..., None] * np.array([.36, .19, .10]); print(f"[items] straps painted on a free {w}x{h} patch at {x0},{y0}")
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); L = bm.loops.layers.uv.active; half, th, D = .033, .011, .24
    # his forearm's outline in the wheel's frame (x depth, y side), measured on the built hero at the two strap heights: each strap
    # is pulled taut round it from the hub's back plate
    ARM = {-.08: [(-.375, -.009), (-.372, -.048), (-.356, -.085), (-.305, -.141), (-.261, -.148), (-.184, -.135), (-.109, -.091), (-.088, .089), (-.129, .124), (-.197, .155), (-.295, .120), (-.352, .055)],
           .08: [(-.457, -.004), (-.444, -.078), (-.374, -.146), (-.303, -.184), (-.238, -.203), (-.183, -.150), (-.106, .093), (-.146, .127), (-.208, .167), (-.285, .180), (-.343, .170), (-.407, .122), (-.450, .046)]}
    def taut(pts):   # convex hull of the arm (grown by the clearance) and the two anchors, walked from anchor to anchor, evenly spaced
        c = np.mean(pts, 0); g = [tuple(np.array(q) + (np.array(q) - c) / np.linalg.norm(np.array(q) - c) * .007) for q in pts]; A, Z = (-.020, .105), (-.020, -.105); p = sorted(g + [A, Z]); h = []
        for seq in (p, p[::-1]):
            st = []
            for q in seq:
                while len(st) > 1 and (st[-1][0] - st[-2][0]) * (q[1] - st[-2][1]) - (st[-1][1] - st[-2][1]) * (q[0] - st[-2][0]) <= 0: st.pop()
                st.append(q)
            h += st[:-1]
        k = h.index(A); h = h[k:] + h[:k]; h = h[:h.index(Z) + 1]; h = np.array(h); d = np.append(0, np.hypot(*np.diff(h, axis=0).T).cumsum())
        return [tuple(np.interp(t, d, h[:, i]) for i in (0, 1)) for t in np.linspace(0, d[-1], 22)]
    for zc in ARM:
        path = taut(ARM[zc])
        ring = []
        for j, (x, y) in enumerate(path):
            x1, y1 = path[max(j - 1, 0)]; x2, y2 = path[min(j + 1, len(path) - 1)]; nx, ny = -(y2 - y1), x2 - x1; q = (nx * nx + ny * ny) ** .5; nx, ny = nx / q, ny / q
            if nx * (x + D) + ny * y < 0: nx, ny = -nx, -ny
            ring.append([bm.verts.new(Mi @ Vector((x + nx * s * th, y + ny * s * th, zc + z))) for s, z in ((1, -half), (1, half), (0, half), (0, -half))])
        for j in range(len(ring) - 1):
            for a, b, va, vb in ((0, 1, .02, .98), (1, 2, .98, .93), (2, 3, .98, .02), (3, 0, .07, .02)):
                f = bm.faces.new((ring[j][a], ring[j][b], ring[j + 1][b], ring[j + 1][a])); f.smooth = a in (0, 2); f.material_index = 0; u0, u1 = j / (len(ring) - 1), (j + 1) / (len(ring) - 1)
                for l, (u_, v_) in zip(f.loops, ((u0, va), (u0, vb), (u1, vb), (u1, va))): l[L].uv = ((x0 + 2 + u_ * (w - 4)) / W, (y0 + 1 + v_ * (h - 2)) / H)
                f.normal_update(); m = Mi @ Vector((sum((path[j][0], path[j + 1][0])) / 2, sum((path[j][1], path[j + 1][1])) / 2, zc)); mid = (ring[j][0].co + ring[j][2].co + ring[j + 1][0].co + ring[j + 1][2].co) / 4
                if f.normal.dot(f.calc_center_median() - mid) < 0: f.normal_flip()
        for j, k in ((0, 1), (-1, -2)):   # closed ends
            f = bm.faces.new(ring[j]); f.material_index = 0; f.normal_update()
            if f.normal.dot(ring[j][0].co - ring[k][0].co) < 0: f.normal_flip()
            for l, u_ in zip(f.loops, ((0, .02), (0, .98), (.02, .98), (.02, .02))): l[L].uv = ((x0 + 2 + u_[0] * (w - 4)) / W, (y0 + 1 + u_[1] * (h - 2)) / H)
    bm.to_mesh(me); bm.free()
me.update(); im.pixels[:] = px.ravel(); im.update(); im.pack(); bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="JPEG", export_jpeg_quality=92)
