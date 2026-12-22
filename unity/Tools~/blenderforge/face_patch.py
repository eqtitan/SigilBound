"""Move the front of a face into a free square of the atlas, so it has enough texels to paint on (Ansel, round 3: his mouth was
20 texels wide, 2.4 mm each, with a chip seam through it).

    py face_patch.py HERO.glb OUT.glb X0 Y0 SIZE --box x0,y0,z0,x1,y1,z1 --map IN OUT ALB|AO|NRM|GLOW [--map ...] [--nz 0.30]

Faces in the box that look forward get new UVs by front projection into the atlas square (pixels of the albedo). Vertices on the
rim are doubled (appended, so old indices still fit). Every map is copied across from the old place, the normal map flat."""
import sys, os, json, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
def bary(w): w = np.clip(w, 0, 1); return w / w.sum(1, keepdims=True)        # clipped weights must sum to 1 again, or edge texels sample far away
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("x0", type=int); ap.add_argument("y0", type=int); ap.add_argument("size", type=int)
ap.add_argument("--box", required=True); ap.add_argument("--map", nargs=3, action="append"); ap.add_argument("--under", default="", help="y,z: below this y only faces in front of this z (the neck lies behind the chin)")
ap.add_argument("--nz", type=float, default=0.30); a = ap.parse_args()
j, b = G.load(a.src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
data = {k: G.acc(j, b, i) for k, i in A.items()}; F = G.acc(j, b, p["indices"]).reshape(-1, 3).astype(np.int64); V = data["POSITION"].astype(float); U = data["TEXCOORD_0"].astype(float)
bx = np.array([float(v) for v in a.box.split(",")]); c = V[F].mean(1); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
sel = (c > bx[:3]).all(1) & (c < bx[3:]).all(1) & (n[:, 2] > a.nz)
if a.under: uy, uz = map(float, a.under.split(',')); sel &= (c[:, 1] > uy) | (c[:, 2] > uz)
AW, AH = Image.open(next(m[0] for m in a.map if m[2] == "ALB")).size
vs = np.unique(F[sel]); rest = np.zeros(len(V), bool); rest[F[~sel].ravel()] = True; nv = len(V); new = np.arange(nv)
dup = vs[rest[vs]]; new[dup] = nv + np.arange(len(dup)); oldU = np.r_[U, U[dup]]
for k in data: data[k] = np.concatenate([data[k], data[k][dup]])
F2 = F.copy(); F2[sel] = new[F[sel]]; Q = data["POSITION"].astype(float); vn = np.unique(F2[sel]); lo = Q[vn, :2].min(0); sp = (Q[vn, :2].max(0) - lo).max(); pad = 8
sc = (a.size - 2 * pad) / sp; px = np.c_[a.x0 + pad + (Q[vn, 0] - lo[0]) * sc, a.y0 + a.size - pad - (Q[vn, 1] - lo[1]) * sc]
data["TEXCOORD_0"][vn] = (px / [AW, AH]).astype(np.float32); newU = data["TEXCOORD_0"].astype(float)
print(f"{sel.sum()} faces, {len(dup)} vertices doubled, {1000 / sc:.2f} mm per texel")
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
def add_view(raw, **kw):
    global b
    while len(b) % 4: b += b"\0"
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(raw), **kw}); b += raw; return len(j["bufferViews"]) - 1
for k, i in A.items():                                                       # raw rows, so quantised data and its padding stay as they are
    ac = j["accessors"][i]; bvw = j["bufferViews"][ac["bufferView"]]; es = CT[ac["componentType"]]().nbytes * NC[ac["type"]]; st = bvw.get("byteStride", es); o = bvw.get("byteOffset", 0) + ac.get("byteOffset", 0)
    rows = np.stack([np.frombuffer(bytes(b[o + r * st:o + r * st + es]), np.uint8) for r in range(nv)]); rows = np.concatenate([rows, rows[dup]]); out_st = (es + 3) // 4 * 4
    rows = np.pad(rows, ((0, 0), (0, out_st - es))); ac["bufferView"] = add_view(rows.tobytes(), byteStride=out_st, target=34962); ac["byteOffset"] = 0; ac["count"] = nv + len(dup)
G.write_acc(b, j, A["TEXCOORD_0"], data["TEXCOORD_0"].astype(np.float32))
ac = j["accessors"][p["indices"]]; ac["bufferView"] = add_view(F2.ravel().astype(CT[ac["componentType"]]).tobytes(), target=34963); ac["byteOffset"] = 0
where = {int(v): nv + q for q, v in enumerate(dup)}
for ti in sorted({i for t in p.get("targets", []) for i in t.values()}):     # the blink, jaw, smile and frown shapes move the doubled vertices too
    ac = j["accessors"][ti]; sp_ = ac["sparse"]; I_, X_ = sp_["indices"], sp_["values"]; n_ = sp_["count"]; assert "bufferView" not in ac
    rd = lambda q, ty, w: np.frombuffer(bytes(b), ty, n_ * w, j["bufferViews"][q["bufferView"]].get("byteOffset", 0) + q.get("byteOffset", 0)).reshape(n_, w)
    ix = rd(I_, CT[I_["componentType"]], 1)[:, 0].astype(int); vx = rd(X_, CT[ac["componentType"]], 3); ex = sorted((where[v], r) for r, v in enumerate(ix) if v in where)
    ix2 = np.r_[ix, [q for q, _ in ex]].astype(CT[I_["componentType"]]); vx2 = np.concatenate([vx, vx[[r for _, r in ex]]]) if ex else vx
    ac["count"] = nv + len(dup); sp_["count"] = len(ix2); I_["bufferView"] = add_view(ix2.tobytes()); I_["byteOffset"] = 0; X_["bufferView"] = add_view(vx2.tobytes()); X_["byteOffset"] = 0
    print("shape", ac.get("name"), n_, "->", len(ix2), "vertices")
refs = [ac for ac in j["accessors"] if "bufferView" in ac] + [q for ac in j["accessors"] if "sparse" in ac for q in (ac["sparse"]["indices"], ac["sparse"]["values"])] + [im for im in j.get("images", []) if "bufferView" in im]
nb, views, bv = bytearray(), [], {}                                          # drop the views nothing uses any more
for k in sorted({r["bufferView"] for r in refs}):
    v = dict(j["bufferViews"][k]); o = v.get("byteOffset", 0)
    while len(nb) % 4: nb += b"\0"
    v["byteOffset"] = len(nb); nb += b[o:o + v["byteLength"]]; bv[k] = len(views); views.append(v)
for r in refs: r["bufferView"] = bv[r["bufferView"]]
j["bufferViews"] = views; j["buffers"][0]["byteLength"] = len(nb); G.save(a.dst, j, nb)
for src, dst, kind in a.map:
    I = Image.open(src); im = np.asarray(I.convert("L" if kind == "AO" else "RGB")).astype(np.float32); H, W = im.shape[:2]; im = im.reshape(H, W, -1); s0 = im.copy(); done = np.zeros((H, W), bool)
    for t in np.where(sel)[0]:
        c3 = newU[F2[t]] * [W, H]; o3 = oldU[F2[t]] * [W, H]; l0 = np.maximum(np.floor(c3.min(0)).astype(int) - 1, 0); h0 = np.minimum(np.ceil(c3.max(0)).astype(int) + 2, [W, H]); T = np.c_[c3, np.ones(3)]
        if abs(np.linalg.det(T)) < 1e-9: continue
        m = Image.new("L", tuple(int(v) for v in h0 - l0), 0); ImageDraw.Draw(m).polygon([tuple(v) for v in c3 - l0], fill=255)
        y, x = np.where(np.asarray(m) > 0); y = y + l0[1]; x = x + l0[0]; q = bary(np.c_[x + .5, y + .5, np.ones(len(x))] @ np.linalg.inv(T)) @ o3 - 0.5
        im[y, x] = [128, 128, 255] if kind == "NRM" else np.stack([ndimage.map_coordinates(s0[..., k], [q[:, 1], q[:, 0]], order=1, mode="nearest") for k in range(im.shape[2])], 1); done[y, x] = True
    X = np.array([a.x0, a.y0, a.x0 + a.size, a.y0 + a.size]) * [W / AW, H / AH, W / AW, H / AH]; X = X.astype(int); inn = np.zeros((H, W), bool); inn[X[1]:X[3], X[0]:X[2]] = True
    d, (iy, ix) = ndimage.distance_transform_edt(~done, return_indices=True); g = inn & ~done; im[g] = im[iy[g], ix[g]]
    if kind == "ALB":                                                        # the old chips' edges come across as hairlines: texels off the local median take it
        w = im[X[1]:X[3], X[0]:X[2]]; md = np.stack([ndimage.median_filter(w[..., k], 9) for k in range(3)], 2)
        bad = ndimage.binary_dilation(np.abs(w - md).max(2) > 9); w[bad] = ndimage.gaussian_filter(md, (0.8, 0.8, 0))[bad]; print(f"{bad.mean() * 100:.0f} % of the patch's texels were chip edges")
    O = Image.fromarray(im.squeeze().round().clip(0, 255).astype(np.uint8))
    if kind == "GLOW": O.save(dst, optimize=True)
    else: O.save(dst, "JPEG", quality=95 if kind == "ALB" else 88, optimize=True, progressive=kind != "AO", comment=b"sb-tex-v1")
