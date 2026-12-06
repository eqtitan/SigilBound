# P0 Solidify (docs/sigilbound/art/HERO_PIPELINE.md), the Blender half. Driver: unity/Tools~/models/solidify.mjs.
# Turns an image-to-3D shell (open backs, single-layer capes, holes already patched by solid_fill.mjs) into ONE
# watertight skin with a clean UV layout and a re-baked texture, so the model has no see-through and no seams:
#   1. weld, give every sheet a thin thickness (solidify, centred), voxel-remesh to a closed surface, pull the surface
#      back in by the half thickness, drop inner cavities (islands of negative volume) and chips under 40 vertices;
#   2. decimate to the hero's rarity band (triangle target from the driver);
#   3. new UVs (smart project, padded islands);
#   4. re-bake every map texel by texel from the nearest point of the source surface. A texel is RELIABLE when the
#      source face there looks the same way as the new surface, is within 3 voxels and is not a hole patch; the others
#      (the inside of a cape, closed holes, what the generator never painted) take a colour inpainted over the dense
#      remesh from the reliable surface round them. Islands are dilated 12 px so no seam shows at their edges;
#   5. skin weights: barycentric blend of the nearest source triangle's corners, top four joints.
# No glTF import/export here: the driver passes raw arrays in mesh space and writes the GLB itself, so the skeleton,
# inverse bind matrices and clips stay byte-identical.
#   blender -b --python i3d_solidify.py -- WORKDIR
import bpy, bmesh, sys, json, os, math, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

D = sys.argv[sys.argv.index("--") + 1]
meta = json.load(open(os.path.join(D, "in.json")))
rd = lambda n, t, w: np.fromfile(os.path.join(D, n), t).reshape(-1, w)
pos, idx, uv = rd("pos.f32", np.float32, 3), rd("idx.u32", np.uint32, 3), rd("uv.f32", np.float32, 2)
SJ, SW = rd("j.u16", np.uint16, 4), rd("w.f32", np.float32, 4)
VOX, TARGET, TEX, ORIG = meta["voxel"], meta["targetTris"], meta["tex"], meta["origTris"]
T0 = time.time()
log = lambda *a: print("[solidify %5.1fs]" % (time.time() - T0), *a, flush=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
def mk(name, v, f):
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], f.tolist()); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob
def act(ob):
    for o in bpy.context.scene.objects: o.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob

# ---- 1. closed surface
hi = mk("hi", pos, idx); act(hi)
bm = bmesh.new(); bm.from_mesh(hi.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bm.to_mesh(hi.data); bm.free()
grow = 1.5 * VOX   # the fill's edge can reach 1.5 voxels past the true surface (it includes the surface voxels): cover it
m = hi.modifiers.new("s", "SOLIDIFY"); m.thickness = 2 * grow; m.offset = 0.0; m.use_even_offset = False
bpy.ops.object.modifier_apply(modifier="s")
# interior fill from the driver (enclosed space as solid voxels, one voxel under the surface): joined in, so the remesh
# unions it with the shell and no inner wall or hollow is left behind a slit
fp = os.path.join(D, "fill_pos.f32")
if os.path.exists(fp) and os.path.getsize(fp) > 0:
    fill = mk("fill", np.fromfile(fp, np.float32).reshape(-1, 3), np.fromfile(os.path.join(D, "fill_idx.u32"), np.uint32).reshape(-1, 3))
    # weld the voxel faces into a closed surface first: as loose quads the remesh would treat them as open sheets
    fb = bmesh.new(); fb.from_mesh(fill.data); bmesh.ops.remove_doubles(fb, verts=fb.verts, dist=VOX * 0.05); fb.to_mesh(fill.data); fb.free()
    for o in bpy.context.scene.objects: o.select_set(False)
    fill.select_set(True); hi.select_set(True); bpy.context.view_layer.objects.active = hi
    bpy.ops.object.join(); act(hi)
hi.data.remesh_voxel_size = VOX; hi.data.remesh_voxel_adaptivity = 0.0
bpy.ops.object.voxel_remesh()
# pull the surface back in, but keep 0.75 voxel a side: a single-layer cape must keep a real thickness (about 11 mm),
# or its two sides pass through each other when decimated and show as see-through specks
m = hi.modifiers.new("d", "DISPLACE"); m.mid_level = 0.0; m.strength = -(grow - 0.75 * VOX)
bpy.ops.object.modifier_apply(modifier="d")
log("voxel remesh", len(hi.data.vertices), "verts")
# islands: drop inner cavities (negative volume) and chips
bm = bmesh.new(); bm.from_mesh(hi.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
seen = set(); kill = []
for f0 in bm.faces:
    if f0.index in seen: continue
    st = [f0]; seen.add(f0.index); isl = []
    while st:
        f = st.pop(); isl.append(f)
        for e in f.edges:
            for g in e.link_faces:
                if g.index not in seen: seen.add(g.index); st.append(g)
    vol = 0.0; vs = set()
    for f in isl:
        c = [l.vert.co for l in f.loops]; vs.update(l.vert.index for l in f.loops)
        for k in range(1, len(c) - 1): vol += c[0].dot(c[k].cross(c[k + 1])) / 6.0
    if vol <= 0 or len(vs) < 40: kill.extend(isl)
if kill: bmesh.ops.delete(bm, geom=kill, context="FACES")
loose = [v for v in bm.verts if not v.link_faces]
if loose: bmesh.ops.delete(bm, geom=loose, context="VERTS")
bmesh.ops.triangulate(bm, faces=bm.faces)
bm.to_mesh(hi.data); bm.free(); hi.data.update()
log("after cavity/chip removal", len(hi.data.vertices), "verts", len(hi.data.polygons), "tris")

# ---- 2. decimate to the band
lo = hi.copy(); lo.data = hi.data.copy(); lo.name = "lo"; bpy.context.scene.collection.objects.link(lo); act(lo)
m = lo.modifiers.new("dec", "DECIMATE"); m.ratio = min(1.0, TARGET / max(1, len(lo.data.polygons))); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="dec")
# a collapse can fold a triangle over; a folded face shows as a see-through speck under back-face culling
bm = bmesh.new(); bm.from_mesh(lo.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
# the whole skin must face outward: a negative total volume means it came out inside out (seen on Kharra)
vol = sum(f.verts[0].co.dot(f.verts[1].co.cross(f.verts[2].co)) for f in bm.faces if len(f.verts) == 3) / 6.0
if vol < 0:
    bmesh.ops.reverse_faces(bm, faces=bm.faces); log("skin was inside out (volume %.1f l): reversed" % (vol * 1000))
bm.to_mesh(lo.data); bm.free(); lo.data.update()
log("decimated to", len(lo.data.polygons), "tris")

# ---- 3. UVs: few large charts, even texel density (L182)
# Smart UV Project cuts this mesh into hundreds of tiny islands (noisy face normals), so most of the atlas goes to
# gutters and every island seam blocks the build-time LOD collapse (L116). ABF on large charts keeps angles, not areas,
# and squashed convoluted parts (Aveline's braid) to a blur. So: grow charts on a smoothed normal field, unwrap them,
# then cut out the faces left under 0.3x the median texel density and unwrap again until they are under 2% of the area.
UV_MARGIN = 0.0015
def chart_seams(mesh, angle_deg=66.0, min_faces=40):
    import heapq
    bm = bmesh.new(); bm.from_mesh(mesh); bm.faces.ensure_lookup_table(); bm.edges.ensure_lookup_table()
    F = len(bm.faces)
    nrm = np.array([f.normal[:] for f in bm.faces]); area = np.array([f.calc_area() for f in bm.faces])
    nb = [[h.index for e in f.edges for h in e.link_faces if h.index != f.index] for f in bm.faces]
    src = np.repeat(np.arange(F), [len(x) for x in nb]); dst = np.array([j for x in nb for j in x], np.int64)
    sm = nrm.copy()
    for _ in range(4):
        w = sm * area[:, None]; acc = w.copy()
        for c in range(3): acc[:, c] += np.bincount(src, weights=w[dst, c], minlength=F)
        sm = acc / np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-9)
    cosT = math.cos(math.radians(angle_deg))
    chart = np.full(F, -1); c = 0
    for s in np.argsort(-area):
        if chart[s] >= 0: continue
        cn = sm[s] * area[s]; chart[s] = c; heap = [(-float(sm[j] @ sm[s]), j) for j in nb[s]]; heapq.heapify(heap)
        while heap:
            _, j = heapq.heappop(heap)
            if chart[j] >= 0: continue
            mean = cn / max(np.linalg.norm(cn), 1e-9)
            if sm[j] @ mean < cosT or nrm[j] @ mean < cosT - 0.15: continue
            chart[j] = c; cn = cn + sm[j] * area[j]
            for k in nb[j]:
                if chart[k] < 0: heapq.heappush(heap, (-float(sm[k] @ mean), k))
        c += 1
    for _ in range(8):   # merge charts under min_faces into the neighbour with the longest shared border
        ids, counts = np.unique(chart, return_counts=True); small = set(ids[counts < min_faces].tolist())
        if not small: break
        border = {}
        for e in bm.edges:
            if len(e.link_faces) != 2: continue
            a, b = chart[e.link_faces[0].index], chart[e.link_faces[1].index]
            if a != b:
                for x, y in ((a, b), (b, a)):
                    if x in small: border.setdefault(x, {}); border[x][y] = border[x].get(y, 0) + e.calc_length()
        size = dict(zip(ids.tolist(), counts.tolist()))
        for x in sorted(small, key=lambda k: size[k]):
            if x in border and border[x]: chart[chart == x] = max(border[x], key=border[x].get)
    for e in bm.edges:
        lf = e.link_faces
        e.seam = bool(len(lf) != 2 or chart[lf[0].index] != chart[lf[1].index])
    bm.to_mesh(mesh); bm.free()
    return int(len(np.unique(chart)))
def thin_share_split(mesh, floor=0.3, goal=0.02):
    bm = bmesh.new(); bm.from_mesh(mesh); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv.active
    a3 = np.array([f.calc_area() for f in bm.faces]); au = np.zeros(len(bm.faces))
    for f in bm.faces:
        L = f.loops; n = len(L)
        au[f.index] = abs(sum(L[i][ul].uv.x * L[(i + 1) % n][ul].uv.y - L[(i + 1) % n][ul].uv.x * L[i][ul].uv.y for i in range(n))) / 2
    r = au / np.maximum(a3, 1e-12); thin = r < floor * np.median(r); share = float(a3[thin].sum() / a3.sum())
    if share >= goal:
        for e in bm.edges:
            lf = e.link_faces
            if len(lf) == 2 and thin[lf[0].index] != thin[lf[1].index]: e.seam = True
        bm.to_mesh(mesh)
    bm.free()
    return share
n_charts = chart_seams(lo.data)
thin = []
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
for _ in range(5):
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=UV_MARGIN)   # SLIM (MINIMUM_STRETCH) left whole charts empty
    bpy.ops.object.mode_set(mode="OBJECT")
    thin.append(round(thin_share_split(lo.data), 3))
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    if thin[-1] < 0.02: break
bpy.ops.uv.select_all(action="SELECT")
try:
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=UV_MARGIN, shape_method="CONCAVE")
except TypeError:
    bpy.ops.uv.pack_islands(margin=UV_MARGIN)
bpy.ops.object.mode_set(mode="OBJECT")
log("uv: %d charts, thin-texel share per round %s" % (n_charts, thin))

# ---- source lookups
src_bvh = BVHTree.FromPolygons([Vector(p) for p in pos.tolist()], idx.tolist())
e1 = pos[idx[:, 1]] - pos[idx[:, 0]]; e2 = pos[idx[:, 2]] - pos[idx[:, 0]]
sn = np.cross(e1, e2); sn /= np.maximum(1e-20, np.linalg.norm(sn, axis=1))[:, None]
def nearest(points):
    n = len(points); fi = np.zeros(n, np.int64); loc = np.zeros((n, 3)); dist = np.zeros(n)
    fn = src_bvh.find_nearest
    for i, p in enumerate(points.tolist()):
        l, _, k, d = fn(p)
        if k is None: k, d, l = 0, 1e9, p
        fi[i] = k; dist[i] = d; loc[i] = l
    return fi, loc, dist
def bary(fi, loc):
    a, b, c = pos[idx[fi, 0]].astype(np.float64), pos[idx[fi, 1]].astype(np.float64), pos[idx[fi, 2]].astype(np.float64)
    v0, v1, v2 = b - a, c - a, loc - a
    d00 = (v0 * v0).sum(1); d01 = (v0 * v1).sum(1); d11 = (v1 * v1).sum(1); d20 = (v2 * v0).sum(1); d21 = (v2 * v1).sum(1)
    den = np.maximum(1e-20, d00 * d11 - d01 * d01)
    v = np.clip((d11 * d20 - d01 * d21) / den, 0, 1); w = np.clip((d00 * d21 - d01 * d20) / den, 0, 1)
    u = np.clip(1 - v - w, 0, 1); s = np.maximum(1e-9, u + v + w)
    return np.stack([u / s, v / s, w / s], 1)
def src_uv(fi, bc):
    return (uv[idx[fi, 0]] * bc[:, 0:1] + uv[idx[fi, 1]] * bc[:, 1:2] + uv[idx[fi, 2]] * bc[:, 2:3])
def reliable(fi, dist, normals):
    return ((sn[fi] * normals).sum(1) > 0.2) & (dist < 3 * VOX) & (fi < ORIG)

maps = {}
for name, path in meta["maps"].items():
    im = bpy.data.images.load(path); w, h = im.size
    px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px)
    maps[name] = px.reshape(h, w, 4)[::-1]   # top row first, like glTF v
def sample(img, suv):   # bilinear: a nearest texel lands one texel off on either side of a new island border
    h, w = img.shape[:2]
    x = (suv[:, 0] % 1.0) * w - 0.5; y = (suv[:, 1] % 1.0) * h - 0.5
    x0 = np.floor(x).astype(np.int64); y0 = np.floor(y).astype(np.int64); fx = (x - x0)[:, None]; fy = (y - y0)[:, None]
    x0 %= w; y0 %= h; x1 = (x0 + 1) % w; y1 = (y0 + 1) % h
    return (img[y0, x0] * (1 - fx) + img[y0, x1] * fx) * (1 - fy) + (img[y1, x0] * (1 - fx) + img[y1, x1] * fx) * fy

# ---- 4a. colours on the dense remesh, inpainted where unreliable
hv = np.empty(len(hi.data.vertices) * 3, np.float32); hi.data.vertices.foreach_get("co", hv); hv = hv.reshape(-1, 3)
hn = np.empty(len(hi.data.vertices) * 3, np.float32); hi.data.vertices.foreach_get("normal", hn); hn = hn.reshape(-1, 3)
ht = np.empty(len(hi.data.polygons) * 3, np.int32); hi.data.polygons.foreach_get("vertices", ht); ht = ht.reshape(-1, 3)
fi, loc, dist = nearest(hv); bc = bary(fi, loc); ok = reliable(fi, dist, hn)
log("reliability tests on the dense mesh: normal agrees %.1f%%, within 3 voxels %.1f%%, source face is original %.1f%%" % (100 * ((sn[fi] * hn).sum(1) > 0.2).mean(), 100 * (dist < 3 * VOX).mean(), 100 * (fi < ORIG).mean()))
hcol = {k: sample(img, src_uv(fi, bc)).astype(np.float64) for k, img in maps.items()}
ed = np.concatenate([ht[:, [0, 1]], ht[:, [1, 2]], ht[:, [2, 0]]]); ed = np.concatenate([ed, ed[:, ::-1]])
NV = len(hv)
def nsum(c, e):   # per-vertex sum of neighbour colours and neighbour count over edge list e (bincount: fast)
    s = np.stack([np.bincount(e[:, 0], weights=c[e[:, 1], ch], minlength=NV) for ch in range(c.shape[1])], 1)
    return s, np.bincount(e[:, 0], minlength=NV).astype(np.float64)
# generator grey: the image-to-3D texture paints what it never saw a pale neutral grey. A vertex that is pale and
# neutral while the painted surface round it (colours blurred over about 40 rings) is clearly coloured is treated as
# unpainted and inpainted like a hole (L228). Real pale parts (steel, white hair) sit among pale neighbours and stay.
if "albedo" in hcol:
    c0 = hcol["albedo"][:, :3]; blur = c0.copy()
    for _ in range(40):   # about 15-20 cm of context: a pale patch 10 cm wide must still see the colour round it
        s, n = nsum(blur, ed); blur = s / np.maximum(1, n)[:, None]
    sat = lambda c: (c.max(1) - c.min(1)) / np.maximum(1e-6, c.max(1))
    grey = (sat(c0) < 0.16) & (c0.mean(1) > 0.45) & (sat(blur) > 0.18)
    # second sign: pale and neutral where the surface is hidden from most directions (under a hood flap, inside a
    # fold). The generator's cameras never saw it, so its paint is a guess.
    cand = np.nonzero((sat(c0) < 0.2) & (c0.mean(1) > 0.4) & ~grey)[0]
    if len(cand):
        hb = BVHTree.FromPolygons([Vector(p) for p in hv.tolist()], ht.tolist())
        dirs = np.array([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1], [1, 1, 0], [-1, 1, 0], [1, -1, 0], [-1, -1, 0], [0, 1, 1], [0, 1, -1], [0, -1, 1], [0, -1, -1], [1, 0, 1], [-1, 0, 1], [1, 0, -1], [-1, 0, -1]], np.float64)
        dirs /= np.linalg.norm(dirs, axis=1)[:, None]; dl = [Vector(d) for d in dirs.tolist()]
        rc = hb.ray_cast; occ = np.zeros(len(cand))
        for i, v in enumerate(cand.tolist()):
            n = Vector(hn[v].tolist()); o = Vector(hv[v].tolist()) + n * (VOX * 0.6); hit = 0; tot = 0
            for d in dl:
                if d.dot(n) < 0.1: continue
                tot += 1
                if rc(o, d, 0.6)[0] is not None: hit += 1
            occ[i] = hit / max(1, tot)
        hid = cand[occ >= 0.6]; grey[hid] = True
        log("pale and hidden vertices: %d of %d pale candidates" % (len(hid), len(cand)))
    log("generator-grey vertices: %d (%.2f%%)" % (grey.sum(), 100 * grey.mean()))
    ok &= ~grey
log("dense colours: %d verts, %.1f%% reliable" % (len(hv), 100 * ok.mean()))
bad = ~ok
if bad.any() and ok.any():
    for k in hcol:
        c = hcol[k].copy(); known = ok.copy()
        # grow the known region ring by ring first (so far-away holes get a start), then relax
        for _ in range(400):
            if known.all(): break
            s, n = nsum(c, ed[known[ed[:, 1]] & ~known[ed[:, 0]]])
            new = (~known) & (n > 0); c[new] = s[new] / n[new][:, None]; known |= new
        eb = ed[bad[ed[:, 0]]]
        for _ in range(60):
            s, n = nsum(c, eb)
            c[bad] = (s[bad] / np.maximum(1, n[bad])[:, None])
        hcol[k] = c
log("inpaint done")
hok = ok.copy()
hi_bvh = BVHTree.FromPolygons([Vector(p) for p in hv.tolist()], ht.tolist())

# ---- lo arrays, split at UV seams
me = lo.data; me.calc_loop_triangles()
lv = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", lv); lv = lv.reshape(-1, 3)
ln = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("normal", ln); ln = ln.reshape(-1, 3)
luv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get("uv", luv); luv = luv.reshape(-1, 2)
lvi = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lvi)
tl = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("loops", tl)
key = {}; out_v = []; out_uv = []; out_idx = np.zeros(len(tl), np.uint32)
for i, l in enumerate(tl.tolist()):
    k = (int(lvi[l]), round(float(luv[l, 0]), 5), round(float(luv[l, 1]), 5))
    j = key.get(k)
    if j is None: j = len(out_v); key[k] = j; out_v.append(k[0]); out_uv.append((k[1], 1.0 - k[2]))
    out_idx[i] = j
out_v = np.array(out_v); out_uv = np.array(out_uv, np.float32)
P, N = lv[out_v], ln[out_v]; tri = out_idx.reshape(-1, 3)
log("low mesh: %d tris, %d vertices after UV split" % (len(tri), len(P)))

# ---- 4b. texel bake
tex_pos = np.zeros((TEX, TEX, 3)); tex_nrm = np.zeros((TEX, TEX, 3)); cover = np.zeros((TEX, TEX), bool)
U = out_uv * TEX
for a, b, c in tri.tolist():
    ua, ub, uc = U[a], U[b], U[c]
    x0 = max(0, int(math.floor(min(ua[0], ub[0], uc[0])))); x1 = min(TEX - 1, int(math.ceil(max(ua[0], ub[0], uc[0]))))
    y0 = max(0, int(math.floor(min(ua[1], ub[1], uc[1])))); y1 = min(TEX - 1, int(math.ceil(max(ua[1], ub[1], uc[1]))))
    if x1 < x0 or y1 < y0: continue
    den = (ub[1] - uc[1]) * (ua[0] - uc[0]) + (uc[0] - ub[0]) * (ua[1] - uc[1])
    if abs(den) < 1e-12: continue
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    l1 = ((ub[1] - uc[1]) * (xs - uc[0]) + (uc[0] - ub[0]) * (ys - uc[1])) / den
    l2 = ((uc[1] - ua[1]) * (xs - uc[0]) + (ua[0] - uc[0]) * (ys - uc[1])) / den
    l3 = 1 - l1 - l2; e = -0.02
    inside = (l1 >= e) & (l2 >= e) & (l3 >= e)
    if not inside.any(): continue
    yy, xx = np.nonzero(inside); Y, X = yy + y0, xx + x0
    w1, w2, w3 = l1[yy, xx][:, None], l2[yy, xx][:, None], l3[yy, xx][:, None]
    tex_pos[Y, X] = P[a] * w1 + P[b] * w2 + P[c] * w3; tex_nrm[Y, X] = N[a] * w1 + N[b] * w2 + N[c] * w3; cover[Y, X] = True
ys, xs = np.nonzero(cover); tp = tex_pos[ys, xs]; tn = tex_nrm[ys, xs]
tn /= np.maximum(1e-9, np.linalg.norm(tn, axis=1))[:, None]
fi, loc, dist = nearest(tp); bc = bary(fi, loc); ok = reliable(fi, dist, tn); suv = src_uv(fi, bc)
# a texel also counts as unpainted when the dense surface there does (generator grey, inpainted regions)
hall = np.zeros(len(tp), np.int64); fnh = hi_bvh.find_nearest
for i, p in enumerate(tp.tolist()):
    k = fnh(p)[2]; hall[i] = 0 if k is None else k
ok &= hok[ht[hall]].sum(1) >= 2
log("texels: %d covered (%.0f%% of the atlas), %.1f%% reliable" % (len(tp), 100 * cover.mean(), 100 * ok.mean()))
# ---- border match (L182): the two sides of a UV-island border are the same surface but separate texels, baked from
# different nearest points, reliable on one side and inpainted on the other: a colour step the seam check sees on every
# P0 hero. Texels within BAND px of an island edge take the mean of every covered texel (any island) within R of them
# in 3D, blended in by distance to the edge, so both sides meet on one colour.
from mathutils.kdtree import KDTree
BAND = 4
inside = cover.copy(); dist_px = np.full((TEX, TEX), 99, np.int32)
for d in range(BAND):
    er = inside.copy()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        er &= np.roll(np.roll(inside, dy, 0), dx, 1)
    dist_px[inside & ~er] = d; inside = er
band = dist_px < BAND
# texel size in metres: median 3D step between horizontally adjacent covered texels
hx = cover & np.roll(cover, -1, 1)
step = np.linalg.norm(tex_pos[hx] - np.roll(tex_pos, -1, 1)[hx], axis=1)
texel_m = float(np.median(step[step > 0])) if (step > 0).any() else VOX
R = 1.6 * texel_m
cov_id = -np.ones((TEX, TEX), np.int64); cov_id[ys, xs] = np.arange(len(ys))
by, bx = np.nonzero(band); band_i = cov_id[by, bx]
kd = KDTree(len(tp))
for i, p in enumerate(tp.tolist()): kd.insert(p, i)
kd.balance()
band_nb = []
for p in tp[band_i].tolist():
    band_nb.append([j for (_, j, _) in kd.find_range(p, R)])
band_w = (1.0 - dist_px[by, bx] / BAND)[:, None]
log("border match: %d texels in a %d px band, texel %.2f mm, radius %.2f mm" % (len(band_i), BAND, texel_m * 1000, R * 1000))
def border_match(out):
    flat = out[ys, xs].copy(); new = flat.copy()
    for k, nbl in enumerate(band_nb):
        if len(nbl) > 1:
            m = flat[nbl].mean(0); i = band_i[k]; new[i] = band_w[k] * m + (1 - band_w[k]) * flat[i]
    out = out.copy(); out[ys, xs] = new; return out
# inpainted colour for the unreliable texels: mean of the nearest dense face's corners
badi = np.nonzero(~ok)[0]; hface = hall[badi]
for name, img in maps.items():
    col = sample(img, suv).astype(np.float64)
    if len(badi): col[badi] = hcol[name][ht[hface]].mean(1)
    out = np.zeros((TEX, TEX, 4)); out[ys, xs] = col; out[..., 3] = np.where(cover, np.maximum(out[..., 3], 1.0 if img[..., 3].min() >= 0.999 else out[..., 3]), 0)
    if len(band_i): out = border_match(border_match(out))   # two passes: the second spreads the shared colour
    filled = cover.copy()
    for _ in range(12):   # dilate islands into the padding
        acc = np.zeros_like(out); cnt = np.zeros((TEX, TEX))
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if not dx and not dy: continue
                sh = np.roll(np.roll(filled, dy, 0), dx, 1); acc += np.roll(np.roll(out, dy, 0), dx, 1) * sh[..., None]; cnt += sh
        new = (~filled) & (cnt > 0); out[new] = acc[new] / cnt[new][:, None]; filled |= new
    out[~filled] = out[filled].mean(0) if filled.any() else 0
    if img[..., 3].min() >= 0.999: out[..., 3] = 1.0
    im = bpy.data.images.new("o_" + name, TEX, TEX, alpha=True); im.pixels.foreach_set(out[::-1].astype(np.float32).ravel())
    im.filepath_raw = os.path.join(D, "out_" + name + ".png"); im.file_format = "PNG"; im.save()

log("maps written")
# ---- 5. weights
# on the welded low mesh (before the UV split), then smoothed over its edges: a nearest-face transfer alone leaves
# hard steps between parts (new fill surface takes whichever bone is nearest), and those steps stretch in motion
fi, loc, dist = nearest(lv); bc = bary(fi, loc)
NJ = int(SJ.max()) + 1; WD = np.zeros((len(lv), NJ))
for c in range(3):
    v = idx[fi, c]
    for q in range(4): np.add.at(WD, (np.arange(len(lv)), SJ[v, q].astype(np.int64)), SW[v, q] * bc[:, c])
le = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", le); le = le.reshape(-1, 2); le = np.concatenate([le, le[:, ::-1]])
deg = np.bincount(le[:, 0], minlength=len(lv)).astype(np.float64)
for _ in range(meta.get("weightSmooth", 6)):
    acc = np.zeros_like(WD); np.add.at(acc, le[:, 0], WD[le[:, 1]])
    WD = 0.5 * WD + 0.5 * acc / np.maximum(1, deg)[:, None]
WD = WD[out_v]
OJ = np.zeros((len(P), 4), np.uint16); OW = np.zeros((len(P), 4), np.float32)
top = np.argsort(-WD, axis=1)[:, :4]; tw = np.take_along_axis(WD, top, 1); tw[tw < 1e-4] = 0
sw = tw.sum(1); none = sw <= 0; tw[none, 0] = 1.0; sw[none] = 1.0
OJ[:] = np.where(tw > 0, top, 0); OW[:] = tw / sw[:, None]

P.astype(np.float32).tofile(os.path.join(D, "o_pos.f32")); N.astype(np.float32).tofile(os.path.join(D, "o_nrm.f32"))
out_uv.tofile(os.path.join(D, "o_uv.f32")); tri.astype(np.uint32).tofile(os.path.join(D, "o_idx.u32"))
OJ.tofile(os.path.join(D, "o_j.u16")); OW.tofile(os.path.join(D, "o_w.f32"))
json.dump({"verts": int(len(P)), "tris": int(len(tri)), "denseVerts": int(len(hv)), "texelReliable": float(ok.mean()), "maps": list(maps.keys())}, open(os.path.join(D, "out.json"), "w"))
log("done")
