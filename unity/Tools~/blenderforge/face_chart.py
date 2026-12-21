"""Gives a hero's face one texture piece of its own, seen from the front, in an empty part of the texture (Dorian: his face was 40
scraps with about 6,600 pixels, 2.7 mm each, so it drew as blocks, seams and shards). The old paint is resampled on the surface in 3D.

    py face_chart.py dorian|ambrose|ambrose_l|ambrose_r|bastian|bastian_l|bastian_r|ysolde|ysolde_neck|ysolde_neck2|ysolde_neckline SRC.glb DST.glb --alb IN OUT --ao IN OUT --nrm IN OUT"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree
# turn: how far a face may turn from the view; block: an area moved as it is (sharp eyes); after: leave what lies below this row
# rect: free texture space (x, y, w, h); view: middle x, y seen from az and metres a texel; calm: ellipses (x, y, rx, ry) whose features stay as painted, the rest loses half its blotches
WHO = {"dorian": dict(az=-30, rect=(1032, 520, 396, 496), view=(-.016, 1.692, .00043), calm=[(-.0465, 1.722, .024, .016), (.027, 1.722, .022, .016), (-.010, 1.695, .034, .040), (-.012, 1.640, .062, .024)]),
       # Ambrose: seams of six scraps crossed his forehead and nose; his paint stays as it is, features and all (atlas_grow.py made the room)
       "ambrose": dict(az=0, rect=(8, 1372, 376, 326), view=(0, 1.716, .00084), calm=[(0, 1.716, .5, .5)], turn=.35, block=((505, 0, 240, 118), (396, 1376))),
       "ambrose_l": dict(az=62, rect=(648, 1372, 376, 326), view=(0, 1.716, .00084), calm=[(0, 1.716, .5, .5)], turn=.12, after=1366),
       "ambrose_r": dict(az=-62, rect=(1032, 1372, 376, 326), view=(0, 1.716, .00084), calm=[(0, 1.716, .5, .5)], turn=.12, after=1366),
       # Bastian: front and both sides of his head, skin only (his brows, eyes and hair are parts of their own); bastian_paint.py paints it
       "bastian": dict(az=0, rect=(8, 1352, 400, 428), view=(0, 1.686, .00055), calm=[], turn=.40, skin_only=True),
       "bastian_l": dict(az=62, rect=(416, 1352, 296, 428), view=(0, 1.690, .00072), calm=[], turn=.10, after=1346, skin_only=True),
       "bastian_r": dict(az=-62, rect=(720, 1352, 296, 428), view=(0, 1.690, .00072), calm=[], turn=.10, after=1346, skin_only=True),
       # Ysolde's temple: hair and skin pieces lie folded over each other in the texture, so the few hair triangles there get a patch of plain hair
       "ysolde": dict(az=-50, rect=(1012, 6, 88, 52), view=(-.012, 1.763, .0009), calm=[], zone=(.0572, 1.7475, .045, .070, 1.778, .085), flat=(66, 39, 30)),
       # and seven triangles of her neck shared pixels with a brown lock: they get skin resampled from round them
       "ysolde_neck": dict(az=0, rect=(1108, 6, 88, 52), view=(.004, 1.628, .0013), calm=[], tris=[9368, 9367, 2973, 12642, 6298, 6304, 6307, 9618, 9371, 9372], skin=100),
       # the last three triangles of her neck that lay outside the piece her soft shadow covers (HeroModels.SoftShadeOf)
       "ysolde_neck2": dict(az=-50, rect=(1204, 6, 60, 48), view=(-.0197, 1.612, .0009), calm=[], tris=[6302, 6301, 12646], alone=True, skin=100),
       # and the bare skin of her neckline, with its own paint: a soft shadow that stops at the throat draws a hard line there
       "ysolde_neckline": dict(az=0, rect=(1272, 6, 160, 100), view=(-.010, 1.553, .0008), calm=[(-.010, 1.553, .5, .5)], alone=True, own_paint=True,
                               tris=[2944, 2960, 2961, 3301, 5878, 5879, 5880, 5885, 5886, 5887, 5888, 9314, 9321, 9324, 9332, 9334, 9614, 9617, 12213, 12214, 12221, 12222, 12409])}
ap = argparse.ArgumentParser(); ap.add_argument("who"); ap.add_argument("src"); ap.add_argument("dst")
for k in ("--alb", "--ao", "--nrm"): ap.add_argument(k, nargs=2, required=True)
a = ap.parse_args(); C = WHO[a.who]; h = G.Hero(a.src); F, V, U = h.F, h.V.astype(float), h.UV.astype(float); alb = np.asarray(Image.open(a.alb[0]).convert("RGB")).astype(float); H, W = alb.shape[:2]
ao = np.asarray(Image.open(a.ao[0]).convert("L")).astype(float); nrm = np.asarray(Image.open(a.nrm[0]).convert("RGB")).copy(); x0, y0, w, q = C["rect"]; cx, cy, s = C["view"]
t = np.radians(-C["az"]); fwd, right = np.array([np.sin(t), 0, np.cos(t)]), np.array([np.cos(t), 0, -np.sin(t)]); P = np.c_[V @ right, V[:, 1], V @ fwd]
T = np.c_[(P[:, 0] - cx) / s + w / 2, q / 2 - (P[:, 1] - cy) / s]                          # every vertex in the new piece's pixels
n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); kept = np.zeros(len(F), bool)
if "after" in C: kept = (U[F][..., 1] * H > C["after"]).all(1)
if "block" in C:
    (bx, by, bw, bh), (dx, dy) = C["block"]; q_ = U * [W, H]; mb = (q_ > [bx, by]).all(1) & (q_ < [bx + bw, by + bh]).all(1); kept = mb[F].all(1); assert (mb[F].any(1) == kept).all(); print(kept.sum(), "faces moved as they are")
part = np.ones(len(F), bool)
if C.get("skin_only"):                                                                # the biggest welded part of the head, nothing lying on it
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    k_ = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel()[F]; cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[k_[:, 0], k_[:, 1]], np.r_[k_[:, 1], k_[:, 2]])), (k_.max() + 1,) * 2), False)[1][k_[:, 0]]
    part = cc == np.bincount(cc[(((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5)[F].all(1)]).argmax()
hd = h.jnames.index("Head"); head = ((h.J == hd) * h.W).sum(1) > .5
cand = np.where(head[F].all(1) & (n @ fwd > C.get("turn", .12)) & ~kept & part & (T[F] > 3).all((1, 2)) & (T[F] < [w - 3, q - 3]).all((1, 2)))[0]; zb = np.full((q, w), -9.); tri = np.full((q, w), -1); pos = np.zeros((q, w, 3))
def raster(i, grow=1e-6):
    A, B, D = T[F[i]]; a_, b_ = np.floor(T[F[i]].min(0)).astype(int) - 2, np.ceil(T[F[i]].max(0)).astype(int) + 3; a_ = a_.clip(0); X, Y = np.meshgrid(np.arange(a_[0], min(b_[0], w)), np.arange(a_[1], min(b_[1], q))); x, y = X + .5, Y + .5
    den = (B[1] - D[1]) * (A[0] - D[0]) + (D[0] - B[0]) * (A[1] - D[1])
    if abs(den) < 1e-9: return None
    l1 = ((B[1] - D[1]) * (x - D[0]) + (D[0] - B[0]) * (y - D[1])) / den; l2 = ((D[1] - A[1]) * (x - D[0]) + (A[0] - D[0]) * (y - D[1])) / den; l = np.stack([l1, l2, 1 - l1 - l2], -1); m = l.min(-1) >= -grow; return Y[m], X[m], l[m]
for i in np.where((T[F] > -20).all((1, 2)) & (T[F] < [w + 20, q + 20]).all((1, 2)) & (np.isin(np.arange(len(F)), C["tris"]) if "alone" in C else part))[0]:                   # what is in front, whole body (alone: behind her collar)
    r = raster(i)
    if r is None or not len(r[0]): continue
    y, x, l = r; z = l @ P[F[i], 2]; m = z > zb[y, x]; zb[y[m], x[m]] = z[m]; tri[y[m], x[m]] = i; pos[y[m], x[m]] = l[m] @ V[F[i]]
total, seen = np.zeros(len(F)), np.bincount(tri[tri >= 0], minlength=len(F))
for i in cand: r = raster(i); total[i] = len(r[0]) if r else 0
sel = cand[seen[cand] >= .97 * np.maximum(total[cand], 1)]
if "tris" in C: sel = np.array(C["tris"])
if "zone" in C: z = V[F].mean(1); sel = np.where(head[F].all(1) & (z > C["zone"][:3]).all(1) & (z < C["zone"][3:]).all(1))[0]; print("in the piece's frame:", bool((T[F[sel]] > 1).all() and (T[F[sel]] < [w - 1, q - 1]).all()))
isel = np.zeros(len(F), bool); isel[sel] = True; print(len(cand), "front faces,", len(sel), "moved to the new piece")
S, Cc, Ao, Si = [], [], [], []                                                                     # the old paint as points on the surface
for i in np.where((head[F].any(1) | (np.isin(np.arange(len(F)), C["tris"]) if "own_paint" in C else False)) & part)[0]:
    k = max(2, int(np.ceil(np.linalg.norm(V[F[i]] - np.roll(V[F[i]], 1, 0), axis=1).max() / .0012))); g = np.array([(u, v, k - u - v) for u in range(k + 1) for v in range(k + 1 - u)]) / k; g = g * .94 + .02; uv = g @ U[F[i]]
    S.append(g @ V[F[i]]); Si.append(np.full(len(g), i)); Cc.append(np.stack([ndimage.map_coordinates(alb[..., c], [uv[:, 1] * H - .5, uv[:, 0] * W - .5], order=1, mode="nearest") for c in range(3)], 1)); Ao.append(ndimage.map_coordinates(ao, [uv[:, 1] * ao.shape[0] - .5, uv[:, 0] * ao.shape[1] - .5], order=1, mode="nearest"))
S, Cc, Ao, Si = map(np.concatenate, (S, Cc, Ao, Si)); own = (np.isin(Si, C["tris"]) if "own_paint" in C else ~np.isin(Si, C.get("tris", []))) & (Cc @ [.3, .59, .11] > C.get("skin", -1)); allS, allC = S, Cc; S, Cc, Ao = S[own], Cc[own], Ao[own]; tree = cKDTree(S)
if "block" in C: alb[dy:dy + bh, dx:dx + bw] = alb[by:by + bh, bx:bx + bw]; U[mb] += [(dx - bx) / W, (dy - by) / H]; ao[int(dy * ao.shape[0] / H):int((dy + bh) * ao.shape[0] / H) + 1, int(dx * ao.shape[1] / W):int((dx + bw) * ao.shape[1] / W) + 1] = 235; nrm[int(dy * nrm.shape[0] / H):int((dy + bh) * nrm.shape[0] / H) + 1, int(dx * nrm.shape[1] / W):int((dx + bw) * nrm.shape[1] / W) + 1] = (128, 128, 255)
use = np.isin(tri, sel); pt = pos[use]
def smooth(sig, k): d, ix = tree.query(pt, k=k); e = np.exp(-d ** 2 / (2 * sig ** 2)) + 1e-9; e /= e.sum(1, keepdims=True); return (Cc[ix] * e[..., None]).sum(1), (Ao[ix] * e).sum(1)
c, aoo = smooth(.0016, 48); wide = smooth(.006, 400)[0]; fx, fy = pt @ right, pt[:, 1]; cal = np.ones(len(pt))
for ex, ey, rx, ry in C["calm"]: cal *= ndimage.uniform_filter1d(np.clip((np.hypot((fx - ex) / rx, (fy - ey) / ry) - 1) / .35, 0, 1), 1)
L = wide @ [.3, .59, .11]; Lc = c @ [.3, .59, .11]; cal *= np.clip((L - 70) / 30, 0, 1) * (np.abs(L - Lc) < 40)                                               # hair keeps its strands
c = c + (wide - c) * (.65 * cal)[:, None] if "flat" not in C else np.repeat(np.array([C["flat"]], float), len(c), 0)
if "skin" in C: c = wide
if "own_paint" in C:                                                                          # calmer, and at the throat the tone of the neck above it
    neck, top = [np.median(allC[(np.abs(allS[:, 1] - y_) < .007) & (allS[:, 2] > z_) & (allC @ [.3, .59, .11] > 105)], 0) for y_, z_ in ((1.587, .055), (1.567, .060))]
    print("neck", neck.round(), "neckline", top.round()); c = c * .4 + wide * .6 + (neck - top) * np.clip((pt[:, 1:2] - 1.535) / .035, 0, 1)
rng = np.random.default_rng(4); grain = ndimage.gaussian_filter(rng.normal(size=(q, w)), .8); grain /= grain.std(); c *= 1 + (.008 if "own_paint" in C else .022) * grain[use][:, None]
new = np.zeros((q, w, 3)); new[use] = c; na = np.full((q, w), 220.); na[use] = aoo; ii = ndimage.distance_transform_edt(~use, return_distances=False, return_indices=True); new, na = new[ii[0], ii[1]], na[ii[0], ii[1]]; alb[y0:y0 + q, x0:x0 + w] = new
ah, aw = ao.shape; ys, xs = np.arange(int(np.ceil(y0 * ah / H)), int((y0 + q) * ah / H)), np.arange(int(np.ceil(x0 * aw / W)), int((x0 + w) * aw / W)); ao[np.ix_(ys, xs)] = ndimage.gaussian_filter(na, 1.5)[np.ix_(((ys + .5) * H / ah - y0).astype(int), ((xs + .5) * W / aw - x0).astype(int))]
nh, nw = nrm.shape[:2]; nrm[int(y0 * nh / H):int((y0 + q) * nh / H) + 1, int(x0 * nw / W):int((x0 + w) * nw / W) + 1] = (128, 128, 255)
nv = len(V); inn, out = np.unique(F[isel]), np.unique(F[~isel]); both = np.intersect1d(inn, out); mp = np.arange(nv); mp[both] = nv + np.arange(len(both)); F2 = F.copy(); F2[isel] = mp[F[isel]]; keep_uv = U.copy(); only = np.setdiff1d(inn, out); nu = np.c_[(x0 + T[:, 0]) / W, (y0 + T[:, 1]) / H]; keep_uv[only] = nu[only]; allU = np.concatenate([keep_uv, nu[both]])
j, b = G.load(a.src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]; CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
def view(raw, **kw):
    while len(b) % 4: b.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(raw), **kw}); b.extend(raw); return len(j["bufferViews"]) - 1
for k, i in A.items():
    ac = j["accessors"][i]; bv = j["bufferViews"][ac["bufferView"]]; es = CT[ac["componentType"]]().nbytes * NC[ac["type"]]; st = bv.get("byteStride", es); o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0)
    R = np.stack([np.frombuffer(bytes(b[o + r * st:o + r * st + es]), np.uint8) for r in range(nv)]); R = np.concatenate([R, R[both]]); w4 = (es + 3) // 4 * 4; ac["bufferView"] = view(np.pad(R, ((0, 0), (0, w4 - es))).tobytes(), byteStride=w4, target=34962); ac["byteOffset"] = 0; ac["count"] = nv + len(both)
G.write_acc(b, j, A["TEXCOORD_0"], allU); ic = j["accessors"][p["indices"]]; ic["bufferView"] = view(F2.ravel().astype(CT[ic["componentType"]]).tobytes(), target=34963); ic["byteOffset"] = 0; done = set()
for tg in p.get("targets", []):                                                            # the copies move with the face shapes too
    for ti in tg.values():
        if ti in done: continue
        done.add(ti); ac = j["accessors"][ti]; ac["count"] = nv + len(both); sp = ac["sparse"]; rd = lambda e, ty, m: np.frombuffer(bytes(b), ty, sp["count"] * m, j["bufferViews"][e["bufferView"]].get("byteOffset", 0) + e.get("byteOffset", 0)).reshape(-1, m)
        ix = rd(sp["indices"], CT[sp["indices"]["componentType"]], 1)[:, 0].astype(int); va = rd(sp["values"], CT[ac["componentType"]], 3); at = {v: r for r, v in enumerate(ix)}; ex = [(nv + r, at[v]) for r, v in enumerate(both) if v in at]
        if not ex: continue
        ix2 = np.r_[ix, [e[0] for e in ex]]; va2 = np.concatenate([va, va[[e[1] for e in ex]]]); sp["count"] = len(ix2); sp["indices"] = {"bufferView": view(ix2.astype(np.uint16).tobytes()), "byteOffset": 0, "componentType": 5123}; sp["values"] = {"bufferView": view(va2.tobytes()), "byteOffset": 0}
refs = [x for x in j["accessors"] if "bufferView" in x] + [e for x in j["accessors"] if "sparse" in x for e in (x["sparse"]["indices"], x["sparse"]["values"])] + [x for x in j.get("images", []) if "bufferView" in x]; nb, vs, m2 = bytearray(), [], {}
for k in sorted({r["bufferView"] for r in refs}): v = dict(j["bufferViews"][k]); o = v.get("byteOffset", 0); nb.extend(b"\0" * (-len(nb) % 4)); v["byteOffset"] = len(nb); nb += b[o:o + v["byteLength"]]; m2[k] = len(vs); vs.append(v)
for r in refs: r["bufferView"] = m2[r["bufferView"]]
j["bufferViews"] = vs; j["buffers"][0]["byteLength"] = len(nb); G.save(a.dst, j, nb); print("vertices", nv, "->", nv + len(both), " triangles", len(F2))
Image.fromarray(alb.clip(0, 255).round().astype(np.uint8)).save(a.alb[1], "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
Image.fromarray(ao.clip(0, 255).round().astype(np.uint8)).save(a.ao[1], "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1"); Image.fromarray(nrm).save(a.nrm[1], "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1")
