"""Move a hero's face pieces, whole, into free atlas space, and cut the chin-and-neck piece at the neck, so one UV rect holds the face and
nothing else (HeroModels.SoftShadeOf needs such a rect). For a face whose chin shares a piece with the chest (Morwenna); uv_gather.py moves whole pieces only.

    py uv_face_cut.py HERO.glb OUT.glb --piece X,Y@DX,DY[@MINY] [--piece ...] --map IN OUT [--map ...]

The first map is the albedo; X,Y is any vertex-holding point inside the piece's box (albedo pixels), DX,DY where its top left corner goes, MINY
(metres) keeps only the triangles whose centre lies above it. Shifts are whole texels in every map and
whole 4 px blocks of the albedo, so nothing is resampled and the phone's texture compression cuts the paint in the same places. Vertices on a cut
are doubled (same place, normal, weights and face shapes); triangles, their order and the shape stay as they are."""
import sys, os, argparse, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--piece", action="append"); ap.add_argument("--map", nargs=2, action="append"); a = ap.parse_args()
h = G.Hero(a.src); F, V, U = h.F, h.V, h.UV.astype(float); nv = len(V); size = [Image.open(m[0]).size for m in a.map]; W, H = size[0]; P = U * [W, H]
step = [math.lcm(4, *(size[0][k] // math.gcd(size[0][k], s[k]) for s in size)) for k in (0, 1)]; print("whole-texel step", step)
_, cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[F[:, 0], F[:, 1]], np.r_[F[:, 1], F[:, 2]])), (nv, nv)), False); fc = cc[F[:, 0]]
box = {i: (P[cc == i].min(0), P[cc == i].max(0)) for i in np.unique(fc)}; shift = np.zeros((len(F), 2)); moved = np.zeros(len(F), bool); jobs = []
for s in a.piece:
    q = [[float(x) for x in t.split(",")] for t in s.split("@")]; f = min((i for i in box if (box[i][0] <= q[0]).all() and (box[i][1] >= q[0]).all()), key=lambda i: np.abs(P[cc == i] - q[0]).sum(1).min()); t = fc == f
    if len(q) > 2: t &= V[F][:, :, 1].mean(1) > q[2][0]
    lo, hi = P[F[t]].reshape(-1, 2).min(0), P[F[t]].reshape(-1, 2).max(0); d = np.array([int(np.round((q[1][k] - lo[k]) / step[k])) * step[k] for k in (0, 1)]); shift[t] = d; moved |= t; jobs.append((t, d)); print("piece", f, t.sum(), "triangles", lo.round(), hi.round(), "->", (lo + d).round(), (hi + d).round())
occ = Image.new("L", (W, H)); dr = ImageDraw.Draw(occ)
for t in F[~moved]: dr.polygon([tuple(x) for x in P[t]], fill=255, outline=255)
occ = np.asarray(occ) > 0; own = np.zeros((H, W), int)
for n, (t, d) in enumerate(jobs):
    m = Image.new("L", (W, H)); dr = ImageDraw.Draw(m)
    for x in F[t]: dr.polygon([tuple(v) for v in P[x] + d], fill=255, outline=255)
    m = ndimage.binary_dilation(np.asarray(m) > 0, iterations=3); assert not (m & occ).any() and not (own[m] > 0).any(), f"piece {n} lands on something"; own[m] = n + 1
for (src, dst), (w_, h_) in zip(a.map, size):
    I = Image.open(src); im = np.asarray(I.convert("RGB")).copy(); s0 = im.copy(); sc = np.array([w_ / W, h_ / H]); r = max(1, round(8 * sc[0])); far = np.full((h_, w_), 1e9)
    for t, d in jobs:
        m = Image.new("L", (w_, h_)); dr = ImageDraw.Draw(m)
        for x in F[t]: dr.polygon([tuple(v) for v in U[x] * [w_, h_]], fill=255, outline=255)
        m = np.asarray(m) > 0; e = (d * sc).round().astype(int); assert np.allclose(d * sc, e); dist = ndimage.distance_transform_edt(~m); ys, xs = np.where(dist <= r); k = (ys + e[1] >= 0) & (ys + e[1] < h_) & (xs + e[0] >= 0) & (xs + e[0] < w_); ys, xs = ys[k], xs[k]
        k = dist[ys, xs] < far[ys + e[1], xs + e[0]]; ys, xs = ys[k], xs[k]; far[ys + e[1], xs + e[0]] = dist[ys, xs]; im[ys + e[1], xs + e[0]] = s0[ys, xs]   # its gutter is what lay around it before
    O = Image.fromarray(im)
    if dst.endswith(".png"): O.save(dst, optimize=True)
    else: O.save(dst, "JPEG", quality=95, subsampling=0, optimize=True, progressive="progressive" in I.info, comment=I.info.get("comment", b""))   # saved twice at a low quality, a 5 px iris lost its highlight
inn, out = np.unique(F[moved]), np.unique(F[~moved]); both = np.intersect1d(inn, out); mp = np.arange(nv); mp[both] = nv + np.arange(len(both)); F2 = F.copy(); F2[moved] = mp[F[moved]]
vs = np.zeros((nv, 2)); vs[F[moved].ravel()] = np.repeat(shift[moved], 3, 0); src_ = np.r_[np.arange(nv), both]; U2 = U[src_].copy(); new = np.zeros(len(src_), bool); new[np.unique(F2[moved])] = True; U2[new] += vs[src_[new]] / [W, H]
j, b = G.load(a.src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]; CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}; n2 = len(src_)
def view(raw, **kw):
    b.extend(b"\0" * (-len(b) % 4)); j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(raw), **kw}); b.extend(raw); return len(j["bufferViews"]) - 1
for i in A.values():
    ac = j["accessors"][i]; bv = j["bufferViews"][ac["bufferView"]]; es = CT[ac["componentType"]]().nbytes * NC[ac["type"]]; st = bv.get("byteStride", es); o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0)
    R = np.stack([np.frombuffer(bytes(b[o + r * st:o + r * st + es]), np.uint8) for r in src_]); w4 = (es + 3) // 4 * 4; ac.update(bufferView=view(np.pad(R, ((0, 0), (0, w4 - es))).tobytes(), byteStride=w4, target=34962), byteOffset=0, count=n2)
G.write_acc(b, j, A["TEXCOORD_0"], U2.astype(np.float32)); ic = j["accessors"][p["indices"]]; ic.update(bufferView=view(F2.ravel().astype(CT[ic["componentType"]]).tobytes(), target=34963), byteOffset=0); done = set()
for ti in {t for tg in p.get("targets", []) for t in tg.values()}:                             # the doubled vertices move with the face shapes too
    ac = j["accessors"][ti]; ac["count"] = n2; sp = ac["sparse"]; rd = lambda e, ty, m: np.frombuffer(bytes(b), ty, sp["count"] * m, j["bufferViews"][e["bufferView"]].get("byteOffset", 0) + e.get("byteOffset", 0)).reshape(-1, m)
    ix = rd(sp["indices"], CT[sp["indices"]["componentType"]], 1)[:, 0].astype(int); va = rd(sp["values"], CT[ac["componentType"]], 3); at = {v: r for r, v in enumerate(ix)}; ex = [(nv + r, at[v]) for r, v in enumerate(both) if v in at]
    ix2 = np.r_[ix, np.array([e[0] for e in ex], int)]; va2 = np.concatenate([va, va[[e[1] for e in ex]]]) if ex else va; sp["count"] = len(ix2); sp["indices"] = {"bufferView": view(ix2.astype(np.uint16).tobytes()), "byteOffset": 0, "componentType": 5123}; sp["values"] = {"bufferView": view(va2.tobytes()), "byteOffset": 0}
refs = [x for x in j["accessors"] if "bufferView" in x] + [e for x in j["accessors"] if "sparse" in x for e in (x["sparse"]["indices"], x["sparse"]["values"])] + [x for x in j.get("images", []) if "bufferView" in x]; nb, vw, m2 = bytearray(), [], {}
for k in sorted({r["bufferView"] for r in refs}): v = dict(j["bufferViews"][k]); o = v.get("byteOffset", 0); nb.extend(b"\0" * (-len(nb) % 4)); v["byteOffset"] = len(nb); nb += b[o:o + v["byteLength"]]; m2[k] = len(vw); vw.append(v)
for r in refs: r["bufferView"] = m2[r["bufferView"]]
j["bufferViews"] = vw; j["buffers"][0]["byteLength"] = len(nb); G.save(a.dst, j, nb); print("vertices", nv, "->", n2, "triangles", len(F2), "| moved box", (U2[new] * [W, H]).min(0).round(1), (U2[new] * [W, H]).max(0).round(1))
