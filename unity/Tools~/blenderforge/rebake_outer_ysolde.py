"""Ysolde v2 copy of rebake_outer_ansel.py (regen-a, 2026-12-18) with SB_FACE=K: before the overlap rounds, every UV island
that holds front-facing face triangles (height 84-98% of the body, |x| < 4.6% of it, front half) is scaled K times about
its centre, so the repack gives the face K*K the texels (Ysolde's face had about 60 x 60 texels and read blotchy in the
menu close-up). Everything else is Ansel's:

Ansel v2 (regen-a chain heroes, 2026-12-18): re-bake p0_part's albedo from the OUTERMOST source surface.

p0_part --remesh bakes every texel from the NEAREST point of the dense TRELLIS-2 mesh. Ansel's gold stola hangs a few cm in
front of the red robe as a thin plate; decimated to the Rare band, the low surface there lies nearer to the plate's back or
the robe behind than to its painted front, and the stola came out broken into red shards (and gold chips on the robe beside
it). Two causes: p0's packed UV islands overlap in places (one island's texels painted over another's: whole triangles of
the wrong colour: a thin plate's front and back unwrapped onto the same texels), and nearest-point texels on a thin plate.
Here p0's layout is kept, the hidden triangle of every overlapping pair (behind the other along its normal) is lifted
out of its island and the islands are packed again (SB_UV=smart: a fresh 40-degree smart projection instead, 17% of the atlas),
and every texel looks at the source along its own normal from just outside (OFF) inward: the first source face that faces
the same way and lies within MAXD of the texel gives the colour; texels with no such hit take the nearest source point.
Writes a new GLB (same geometry, repacked UVs, new albedo).

    blender -b --python rebake_outer_ysolde.py -- HI.glb P0.glb OUT.glb [OFF=0.012] [MAXD=0.02]
"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index("--") + 1:]
HI, P0, OUT = a[0], a[1], a[2]
OFF = float(a[3]) if len(a) > 3 else 0.012
MAXD = float(a[4]) if len(a) > 4 else 0.02


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    o = [x for x in bpy.data.objects if x not in before and x.type == "MESH"][0]
    img = None   # the image wired to Base Color (TRELLIS-2 also sends normal and metal/roughness maps)
    for m in o.data.materials:
        if m and m.use_nodes:
            for l in m.node_tree.links:
                if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE": img = l.from_node.image
            if img is None:
                img = next((n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image), None)
    return o, img


def pixels(img):
    w, h = img.size; px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px)
    return px.reshape(h, w, 4)   # row 0 = v 0 (bottom)


def tri_arrays(o):
    me = o.data; M = np.array(o.matrix_world)
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    nv = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("normal", nv); nv = nv.reshape(-1, 3) @ M[:3, :3].T
    tri = np.empty(len(me.polygons) * 3, np.int64); me.polygons.foreach_get("vertices", tri); tri = tri.reshape(-1, 3)
    uvl = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get("uv", uvl); uvl = uvl.reshape(-1, 3, 2)
    return co, nv, tri, uvl


bpy.ops.wm.read_factory_settings(use_empty=True)
hi, himg = load(HI); lo, loimg = load(P0)
hco, _, htri, huv = tri_arrays(hi); hpx = pixels(himg); HH, HW = hpx.shape[:2]
for x in bpy.context.selected_objects: x.select_set(False)
lo.select_set(True); bpy.context.view_layer.objects.active = lo
def overlaps(o, S=1024):
    """Pairs of triangles whose UV interiors share texels (rasterised at S), and each triangle's centre and normal."""
    co, nv, tri, uvl = tri_arrays(o); own = np.full((S, S), -1, np.int64); pairs = set()
    for t in range(len(tri)):
        U = uvl[t] * S; ua, ub, uc = U
        x0 = max(0, int(U[:, 0].min())); x1 = min(S - 1, int(U[:, 0].max()) + 1); y0 = max(0, int(U[:, 1].min())); y1 = min(S - 1, int(U[:, 1].max()) + 1)
        den = (ub[1] - uc[1]) * (ua[0] - uc[0]) + (uc[0] - ub[0]) * (ua[1] - uc[1])
        if abs(den) < 1e-12 or x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        l1 = ((ub[1] - uc[1]) * (xs - uc[0]) + (uc[0] - ub[0]) * (ys - uc[1])) / den
        l2 = ((uc[1] - ua[1]) * (xs - uc[0]) + (ua[0] - uc[0]) * (ys - uc[1])) / den
        m = (l1 > 0.05) & (l2 > 0.05) & (1 - l1 - l2 > 0.05); yy, xx = np.nonzero(m); Y, X = yy + y0, xx + x0
        prev = own[Y, X]; pairs |= {(int(q), t) for q in np.unique(prev[prev >= 0])}; own[Y, X] = t
    e1 = co[tri[:, 1]] - co[tri[:, 0]]; e2 = co[tri[:, 2]] - co[tri[:, 0]]; fn = np.cross(e1, e2); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    return pairs, co[tri].mean(1), fn


bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
if os.environ.get("SB_UV") == "smart":
    bpy.ops.uv.smart_project(angle_limit=math.radians(float(os.environ.get("SB_ANGLE", "40"))), island_margin=0.004, area_weight=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")
else:
    # keep p0's layout (about 60% of the atlas); the hidden one of every overlapping pair (the face behind the other, along
    # the other's normal) is lifted out of its island, then all islands are packed again
    bpy.ops.object.mode_set(mode="OBJECT")
    K = float(os.environ.get("SB_FACE", "1"))
    if K != 1:
        import bmesh
        co, nv, tri, uvl = tri_arrays(lo); lo_, hi_ = co.min(0), co.max(0); Hh = hi_[2] - lo_[2]; cy = (lo_[1] + hi_[1]) / 2
        cen = co[tri].mean(1); fr = (cen[:, 2] - lo_[2]) / Hh
        seed = np.where((fr > 0.84) & (fr < 0.98) & (np.abs(cen[:, 0] - (lo_[0] + hi_[0]) / 2) < 0.046 * Hh) & (cen[:, 1] < cy))[0]
        bm = bmesh.new(); bm.from_mesh(lo.data); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv.active
        def key(l): return (l.vert.index, round(l[ul].uv[0], 6), round(l[ul].uv[1], 6))
        seen = set(); isl = []
        for s0 in seed:
            if s0 in seen: continue
            st = [s0]; seen.add(s0); comp = []
            while st:
                f = st.pop(); comp.append(f); fa = bm.faces[f]
                ks = {key(l) for l in fa.loops}
                for e in fa.edges:
                    for g in e.link_faces:
                        if g.index in seen: continue
                        if len(ks & {key(l) for l in g.loops}) >= 2: seen.add(g.index); st.append(g.index)
            isl.append(comp)
        for comp in isl:
            ls = [l for f in comp for l in bm.faces[f].loops]; c = sum((l[ul].uv for l in ls), Vector((0, 0))) / len(ls)
            for l in ls: l[ul].uv = c + (l[ul].uv - c) * K
        bm.to_mesh(lo.data); bm.free()
        print(f"[outer] face: {len(seed)} seed triangles, {len(isl)} islands ({sum(len(c) for c in isl)} triangles) scaled x{K}")
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.pack_islands(rotate=True, margin_method="SCALED", margin=0.002, shape_method="CONCAVE")
        bpy.ops.object.mode_set(mode="OBJECT")
    for rnd in range(3):
        pairs, cen, fn = overlaps(lo)
        if not pairs: break
        hid = {a_ if (cen[a_] - cen[b_]).dot(fn[b_]) < 0 else b_ for a_, b_ in pairs}
        uvd = lo.data.uv_layers.active.data
        for f in hid:
            for li in lo.data.polygons[f].loop_indices: uvd[li].uv = (uvd[li].uv[0] + 3.0, uvd[li].uv[1])
        print(f"[outer] UV round {rnd}: {len(pairs)} overlapping pairs, {len(hid)} hidden triangles lifted out")
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.pack_islands(rotate=True, margin_method="SCALED", margin=0.002, shape_method="CONCAVE")
        bpy.ops.object.mode_set(mode="OBJECT")
bvh = BVHTree.FromPolygons([Vector(p) for p in hco.tolist()], htri.tolist())
lco, lnv, ltri, luv = tri_arrays(lo); lpx = pixels(loimg); TH, TW = lpx.shape[:2]
print("[outer] hi tris", len(htri), "tex", HW, "| low tris", len(ltri), "tex", TW, "bbox hi", hco.min(0).round(3), hco.max(0).round(3), "low", lco.min(0).round(3), lco.max(0).round(3))

# rasterise the low mesh's UV triangles: a 3D point and normal per covered texel
tpos = np.zeros((TH, TW, 3)); tnrm = np.zeros((TH, TW, 3)); cover = np.zeros((TH, TW), bool); hits = np.zeros((TH, TW), np.int16)
owner = np.full((TH, TW), -1, np.int64); olist = []
for t in range(len(ltri)):
    U = luv[t] * [TW, TH]; ia, ib, ic = ltri[t]
    ua, ub, uc = U
    x0 = max(0, int(math.floor(U[:, 0].min()))); x1 = min(TW - 1, int(math.ceil(U[:, 0].max())))
    y0 = max(0, int(math.floor(U[:, 1].min()))); y1 = min(TH - 1, int(math.ceil(U[:, 1].max())))
    if x1 < x0 or y1 < y0: continue
    den = (ub[1] - uc[1]) * (ua[0] - uc[0]) + (uc[0] - ub[0]) * (ua[1] - uc[1])
    if abs(den) < 1e-12: continue
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    l1 = ((ub[1] - uc[1]) * (xs - uc[0]) + (uc[0] - ub[0]) * (ys - uc[1])) / den
    l2 = ((uc[1] - ua[1]) * (xs - uc[0]) + (ua[0] - uc[0]) * (ys - uc[1])) / den
    l3 = 1 - l1 - l2; inside = (l1 >= -0.02) & (l2 >= -0.02) & (l3 >= -0.02)
    if not inside.any(): continue
    yy, xx = np.nonzero(inside); Y, X = yy + y0, xx + x0
    w1, w2, w3 = l1[yy, xx][:, None], l2[yy, xx][:, None], l3[yy, xx][:, None]
    tpos[Y, X] = lco[ia] * w1 + lco[ib] * w2 + lco[ic] * w3
    tnrm[Y, X] = lnv[ia] * w1 + lnv[ib] * w2 + lnv[ic] * w3; cover[Y, X] = True
    core = (l1[yy, xx] > 0.05) & (l2[yy, xx] > 0.05) & (l3[yy, xx] > 0.05); hits[Y[core], X[core]] += 1
    owner[Y[core], X[core]] = np.where(owner[Y[core], X[core]] >= 0, -2 - t, t) if False else owner[Y[core], X[core]]
    olist.append((t, Y[core], X[core]))
ys, xs = np.nonzero(cover); P = tpos[ys, xs]; N = tnrm[ys, xs]; N /= np.maximum(1e-9, np.linalg.norm(N, axis=1))[:, None]
print("[outer] texels", len(P), "overlapping texels (inside two triangles)", int((hits > 1).sum()))
if os.environ.get("SB_OVERLAP_DEBUG"):
    bad = [t for t, Yc, Xc in olist if len(Yc) and (hits[Yc, Xc] > 1).any()]
    c = lco[ltri[bad]].mean(1); near = np.linalg.norm(c - np.array([-0.07, -0.083, 0.125]), axis=1) < 0.04; print("[outer] overlapping triangles", len(bad), "near the stola debug point", int(near.sum()), np.round(c[near][:10], 3).tolist())

hitf = np.full(len(P), -1, np.int64); hitp = np.zeros((len(P), 3)); rel = np.zeros(len(P), bool)
rc = bvh.ray_cast
DBG = None; dbgn = [0]
if os.environ.get("SB_DEBUG_PT"):
    q = [float(t) for t in os.environ["SB_DEBUG_PT"].split(",")]; DBG = (Vector(q[:3]), q[3])
for i in range(len(P)):
    p = P[i]; n = N[i]
    o = Vector((p[0] + n[0] * OFF, p[1] + n[1] * OFF, p[2] + n[2] * OFF)); d = Vector((-n[0], -n[1], -n[2]))
    # walk along the ray: the first face turned toward it and within MAXD of the texel (faces turned away, the back of a
    # plate, and faces far in front of the texel, a hand or a sleeve beside the body, are passed), six faces at most
    pv = Vector(p.tolist()); o2 = o; good = False
    for _ in range(6):
        loc, nrm, fi, _d = rc(o2, d, OFF + MAXD - (o2 - o).length)
        if loc is None: break
        if nrm.dot(d) < 0 and (pv - loc).length <= MAXD: good = True; break
        o2 = loc + d * 1e-4
    if not good:
        loc, nrm, fi, dist = bvh.find_nearest(Vector(p.tolist()))
        if loc is None: continue
    hitf[i] = fi; hitp[i] = loc; rel[i] = good
    if DBG is not None and (pv - DBG[0]).length < DBG[1] and dbgn[0] < 25:
        dbgn[0] += 1; print("[dbg]", [round(c, 4) for c in pv], "n", [round(c, 2) for c in n], "good", good, "hit", [round(c, 4) for c in loc], "uv-face", fi)
ok = hitf >= 0
print("[outer] outer hits %.1f%%, reliable (a facing source face within MAXD) %.1f%%" % (100 * ok.mean(), 100 * rel.mean()))
f = hitf[ok]; A, B, C = hco[htri[f, 0]], hco[htri[f, 1]], hco[htri[f, 2]]; L = hitp[ok]
v0, v1, v2 = B - A, C - A, L - A
d00 = (v0 * v0).sum(1); d01 = (v0 * v1).sum(1); d11 = (v1 * v1).sum(1); d20 = (v2 * v0).sum(1); d21 = (v2 * v1).sum(1)
den = np.maximum(1e-20, d00 * d11 - d01 * d01)
bv = np.clip((d11 * d20 - d01 * d21) / den, 0, 1); bw = np.clip((d00 * d21 - d01 * d20) / den, 0, 1); bu = np.clip(1 - bv - bw, 0, 1)
s = bu + bv + bw; bu, bv, bw = bu / s, bv / s, bw / s
suv = huv[f, 0] * bu[:, None] + huv[f, 1] * bv[:, None] + huv[f, 2] * bw[:, None]
x = (suv[:, 0] % 1.0) * HW - 0.5; y = (suv[:, 1] % 1.0) * HH - 0.5
x0 = np.floor(x).astype(np.int64); y0 = np.floor(y).astype(np.int64); fx = (x - x0)[:, None]; fy = (y - y0)[:, None]
x0 %= HW; y0 %= HH; x1 = (x0 + 1) % HW; y1 = (y0 + 1) % HH
col = (hpx[y0, x0] * (1 - fx) + hpx[y0, x1] * fx) * (1 - fy) + (hpx[y1, x0] * (1 - fx) + hpx[y1, x1] * fx) * fy
out = np.zeros_like(lpx); out[..., 3] = 1
out[ys[ok], xs[ok], :3] = col[:, :3]
# texels with no facing source face within MAXD (the remesh bridged a gap there: the stola's edge to the sash and robe)
# take the colour of the reliable texels round them on the same island (diffused over the covered texels), not the
# nearest source point, which flickered between stola, sash and robe in shard-shaped patches
known = np.zeros((TH, TW), bool); known[ys[rel], xs[rel]] = True
todo = cover & ~known; print("[outer] unreliable texels to fill", int(todo.sum()))
c3 = out[..., :3].astype(np.float64)
for it in range(400):
    if not todo.any(): break
    acc = np.zeros_like(c3); cnt = np.zeros((TH, TW))
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        sk = np.roll(known, (dy, dx), (0, 1)); sc = np.roll(c3, (dy, dx), (0, 1))
        add = sk & todo; acc[add] += sc[add]; cnt[add] += 1
    m = cnt > 0; c3[m] = acc[m] / cnt[m][:, None]; known |= m; todo &= ~m
print("[outer] fill left", int(todo.sum()), "texels on the nearest colour")
out[..., :3] = c3

# p0 dilated its islands 12 px past the edges: re-dilate the new colours outward over the uncovered texels
from PIL import Image, ImageFilter
rgb = (np.clip(out[..., :3], 0, 1) * 255 + 0.5).astype(np.uint8)
cov = cover.copy(); img = rgb.copy()
for _ in range(12):
    grow = np.zeros_like(cov); acc = np.zeros(img.shape, np.float64); cnt = np.zeros(cov.shape)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        sc = np.roll(cov, (dy, dx), (0, 1)); si = np.roll(img, (dy, dx), (0, 1))
        add = sc & ~cov; acc[add] += si[add]; cnt[add] += 1
    m = cnt > 0; img[m] = (acc[m] / cnt[m][:, None]).astype(np.uint8); cov = cov | m
img[~cov] = rgb[~cov]
# the new albedo on the low mesh, exported as one GLB (JPEG)
im = bpy.data.images.new("ysolde_body_albedo", TW, TH)
im.pixels.foreach_set(np.concatenate([img.astype(np.float32) / 255.0, np.ones((TH, TW, 1), np.float32)], 2).ravel())
im.pack()
for m in lo.data.materials:
    for l in m.node_tree.links:
        if l.to_socket.name == "Base Color" and l.from_node.type == "TEX_IMAGE": l.from_node.image = im
for x in bpy.context.selected_objects: x.select_set(False)
lo.select_set(True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True, export_image_format="JPEG", export_jpeg_quality=95)
print("[outer] wrote", OUT)
