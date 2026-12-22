"""Ysolde v2.4 (regen-a chain heroes, 2026-12-18): give her face its own clean UV island and re-bake it from the high-detail
texture, instead of more repaints on the p0 atlas (the v2.1-v2.3 face texels came from overlapping p0 charts and three
repaints, and read as hair-coloured blotches on the forehead, cheeks and eyes).

    py face_uv_ysolde.py HERO.glb ALBEDO.jpg BAKE_IN.glb BAKE_SRC_TPOSE.glb HI.glb OUT.glb OUT_ALBEDO.jpg [--lift 0.05]

1. The face patch: the front of the head (shipped bind frame, after ysolde_lift's +5 cm): every triangle with all corners in
   the face box and its normal facing forward, the connected piece round the nose. Its vertices are welded and copied (the
   neighbours keep the old vertices and UVs, so the patch border is a UV seam with identical positions, normals and weights:
   no crack). The face morphs are dropped; run face-rig.mjs again afterwards.
2. Blender unwraps the welded patch (conformal, one island), turned upright, and it is placed in a new 512 x 1024 strip on the
   right of the atlas (1024 -> 1536 wide; the old UVs are scaled by 2/3 in u, their texels are copied unchanged).
3. Every texel of the island is baked from the high-detail mesh: the texel's point on the bind mesh is carried to the bake
   source's T-pose (minus the lift), mapped through the same source triangle into the prep frame (BAKE_IN, the unrigged bake
   source), and a ray from OFF outside along the normal finds the first high-detail face that faces the same way (nearest
   point if none). Its UV samples the TRELLIS-2 base colour. The island is dilated 6 px.
Writes OUT.glb (same geometry and skin) and the 1536 x 1024 albedo. ysolde_eyes.py then paints the eyes (--eyes ...,1.758)."""
import sys, os, json, subprocess, argparse, io, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from PIL import Image
from scipy.ndimage import distance_transform_edt

BL = os.environ.get("SB_BLENDER_PY", r"C:/Users/bstur/Documents/SigilBound/.claude/worktrees/recursing-hugle-2bfa83/unity/Tools~/blenderforge/bpyenv/Scripts/python.exe")
HERE = os.path.dirname(os.path.abspath(__file__))

ap = argparse.ArgumentParser()
for k in ("glb", "alb", "bake_in", "bake_t", "hi", "out", "out_alb"): ap.add_argument(k)
ap.add_argument("--lift", type=float, default=0.05); ap.add_argument("--off", type=float, default=0.02)
ap.add_argument("--box", default="-0.105,0.105,1.64,1.875,0.0")   # x0,x1,y0,y1,zmin (shipped frame)
ap.add_argument("--tmp", default=None); ap.add_argument("--nz", type=float, default=0.25); ap.add_argument("--unwrap", default="planar"); ap.add_argument("--neck", type=int, default=1); ap.add_argument("--headw", type=float, default=0.6)
a = ap.parse_args()
tmp = a.tmp or os.path.splitext(a.out)[0] + "_fuv"; os.makedirs(tmp, exist_ok=True)

j, binb = g.load(a.glb); binb = bytearray(binb)
prim = j["meshes"][0]["primitives"][0]; A = prim["attributes"]
P = g.acc(j, binb, A["POSITION"]).astype(np.float64); N = g.acc(j, binb, A["NORMAL"]).astype(np.float64)
UV = g.acc(j, binb, A["TEXCOORD_0"]).astype(np.float64)
JN = g.acc(j, binb, A["JOINTS_0"]).astype(np.int64); WT = g.acc(j, binb, A["WEIGHTS_0"]).astype(np.float64)
F = g.acc(j, binb, prim["indices"]).reshape(-1, 3).astype(np.int64)
print("[face-uv] in", len(P), "verts", len(F), "tris")

# 1. patch
x0, x1, y0, y1, zmin = (float(v) for v in a.box.split(","))
inb = (P[:, 0] > x0) & (P[:, 0] < x1) & (P[:, 1] > y0) & (P[:, 1] < y1) & (P[:, 2] > zmin)
fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); fa = np.linalg.norm(fn, axis=1); fnu = fn / (fa[:, None] + 1e-15)
names = [j["nodes"][k].get("name") for k in j["skins"][0]["joints"]]; hj_ = names.index("Head")
headw = (WT * (JN == hj_)).sum(1) + (WT * np.isin(JN, [names.index(n_) for n_ in names if n_ and n_.startswith("neck")])).sum(1) * (a.neck > 0)          # the patch is the head's own skin (not the collar, neck cloth or hanging locks)
cand = inb[F].all(1) & (fnu[:, 2] > a.nz) & (headw[F].min(1) > a.headw)
wid = g.weld(P)
# connected piece (welded edges) round the nose tip
seed_v = np.argmax(np.where(inb, P[:, 2], -9)); par = {}
def find(x):
    while par.get(x, x) != x:
        par[x] = par.get(par[x], par[x]); x = par[x]
    return x
for t in np.nonzero(cand)[0]:
    r = [find(int(wid[v])) for v in F[t]]
    for q in r[1:]:
        if q != r[0]: par[q] = r[0]
root = find(int(wid[seed_v]))
patch = np.array([cand[t] and find(int(wid[F[t, 0]])) == root for t in range(len(F))])
# fill pinholes: an unselected triangle whose three edges all border the patch
for _ in range(2):
    ec = {}
    for t in np.nonzero(patch)[0]:
        for e in ((0, 1), (1, 2), (2, 0)):
            k = tuple(sorted((wid[F[t, e[0]]], wid[F[t, e[1]]]))); ec[k] = ec.get(k, 0) + 1
    add = []
    for t in np.nonzero(~patch & inb[F].all(1))[0]:
        ks = [tuple(sorted((wid[F[t, e[0]]], wid[F[t, e[1]]]))) for e in ((0, 1), (1, 2), (2, 0))]
        if sum(k in ec for k in ks) >= 2: add.append(t)
    patch[add] = True
pt = np.nonzero(patch)[0]
def fill_holes(patch, rounds=3):   # unselected triangles with two or more edges on the patch (pinholes, notches)
    for _ in range(rounds):
        ec = set()
        for t in np.nonzero(patch)[0]:
            for e in ((0, 1), (1, 2), (2, 0)): ec.add(tuple(sorted((wid[F[t, e[0]]], wid[F[t, e[1]]]))))
        add = [t for t in np.nonzero(~patch & inb[F].all(1) & (fnu[:, 2] > 0.0))[0]
               if sum(tuple(sorted((wid[F[t, e[0]]], wid[F[t, e[1]]]))) in ec for e in ((0, 1), (1, 2), (2, 0))) >= 2]
        if not add: break
        patch[add] = True
    return patch
if a.unwrap == "planar":   # front view projection: drop patch triangles hidden behind another patch triangle (1 mm z-buffer)
    res = 0.001; xy0 = P[:, :2].min(0)
    zb = {}
    def cells(t):
        tt = P[F[t]]; lo_ = np.floor((tt[:, :2].min(0) - xy0) / res).astype(int); hi_ = np.ceil((tt[:, :2].max(0) - xy0) / res).astype(int)
        gx, gy = np.meshgrid(np.arange(lo_[0], hi_[0] + 1), np.arange(lo_[1], hi_[1] + 1)); q = np.c_[gx.ravel(), gy.ravel()] * res + xy0
        Mx = np.array([tt[1, :2] - tt[0, :2], tt[2, :2] - tt[0, :2]]).T
        if abs(np.linalg.det(Mx)) < 1e-12: return np.zeros((0, 2), int), np.zeros(0)
        b = np.linalg.solve(Mx, (q - tt[0, :2]).T).T; b0 = 1 - b.sum(1); ok = (b >= 0).all(1) & (b0 >= 0)
        return np.c_[gx.ravel(), gy.ravel()][ok], (np.c_[b0, b][ok] @ tt[:, 2])
    cz = {}
    for t in pt:
        c_, z_ = cells(t); cz[t] = (c_, z_)
        for (cx_, cy_), zz in zip(map(tuple, c_), z_):
            if zz > zb.get((cx_, cy_), -9): zb[(cx_, cy_)] = zz
    hid = [t for t in pt if len(cz[t][1]) and np.mean([zb[tuple(c_)] - zz > 0.002 for c_, zz in zip(cz[t][0], cz[t][1])]) > 0.3]
    patch[hid] = False; patch = fill_holes(patch); pt = np.nonzero(patch)[0]
    print("[face-uv] planar: dropped", len(hid), "hidden triangles")
print("[face-uv] patch", len(pt), "tris, area %.1f cm2" % (fa[pt].sum() / 2 * 1e4))

# welded patch vertices -> new vertex copies
pw = np.unique(wid[F[pt]].ravel()); rep = {}
for v in F[pt].ravel(): rep.setdefault(int(wid[v]), int(v))
loc = {int(w): i for i, w in enumerate(pw)}
PV = np.array([P[rep[int(w)]] for w in pw]); PF = np.array([[loc[int(wid[v])] for v in F[t]] for t in pt])
np.savez(os.path.join(tmp, "patch.npz"), V=PV, F=PF)

# 2. unwrap in Blender
if a.unwrap == "planar": U = PV[:, :2].copy()
else:
    subprocess.run([BL, os.path.join(HERE, "face_uv_ysolde_bl.py"), "unwrap", os.path.join(tmp, "patch.npz"), os.path.join(tmp, "uv.npy")], check=True)
    U = np.load(os.path.join(tmp, "uv.npy"))   # per patch vertex
# upright: fit U ~ R (x, y) (similarity); reflect if needed so image-right = her left (+x) like a front view
X = PV[:, :2] - PV[:, :2].mean(0); Uc = U - U.mean(0)
for flip in (False, True):
    Uf = Uc * [-1, 1] if flip else Uc
    Hm = Uf.T @ X; us, ss, vt = np.linalg.svd(Hm); R = us @ vt
    if np.linalg.det(R) > 0: break
Uu = (Uf @ R)        # now in the (x, y) frame, metres-ish scale
e1 = Uu[PF[:, 1]] - Uu[PF[:, 0]]; e2 = Uu[PF[:, 2]] - Uu[PF[:, 0]]; signed = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]
print("[face-uv] unwrap flipped triangles", int((signed <= 0).sum()), "of", len(PF))
# atlas: 1536 x 1024; strip x in [1024+8, 1536-8], y in [8, 1016]; v = 1 - y (image top = v 0 in glTF, so up = smaller v)
AW, AH, M = 1536, 1024, 10
lo, hi = Uu.min(0), Uu.max(0); sc = min((512 - 2 * M) / (hi[0] - lo[0]), (AH - 2 * M) / (hi[1] - lo[1]))
cx = 1024 + 256; cy = AH / 2; mid = (lo + hi) / 2
px = cx + (Uu[:, 0] - mid[0]) * sc; py = cy - (Uu[:, 1] - mid[1]) * sc
NUV = np.c_[px / AW, py / AH]
print("[face-uv] island %.0f x %.0f px (%.0f px per 10 cm)" % ((hi - lo)[0] * sc, (hi - lo)[1] * sc, 0.1 * sc / np.mean(np.linalg.norm(Uu[PF[:, 1]] - Uu[PF[:, 0]], axis=1) / np.linalg.norm(PV[PF[:, 1]] - PV[PF[:, 0]], axis=1))))

# new vertex arrays
nb = len(P)
P2 = np.vstack([P, PV]); N2 = np.vstack([N, [N[rep[int(w)]] for w in pw]])
UV2 = np.vstack([UV * [1024 / 1536, 1], NUV]); J2 = np.vstack([JN, [JN[rep[int(w)]] for w in pw]]); W2 = np.vstack([WT, [WT[rep[int(w)]] for w in pw]])
F2 = F.copy(); F2[pt] = PF + nb
used = np.zeros(len(P2), bool); used[F2.ravel()] = True   # the old patch-only vertices are no longer referenced: drop them
remap = np.cumsum(used) - 1; F2 = remap[F2]
P2, N2, UV2, J2, W2 = P2[used], N2[used], UV2[used], J2[used], W2[used]
print("[face-uv] dropped", int((~used).sum()), "unreferenced vertices")

# 3. texels of the island -> bind points
alb = Image.open(a.alb).convert("RGB"); assert alb.size == (1024, 1024), alb.size
atlas = np.zeros((AH, AW, 3), np.float32); atlas[:, :1024] = np.asarray(alb, np.float32)
T = np.c_[px, py]; pts, nrm, pix = [], [], []
VN = np.array([N[rep[int(w)]] for w in pw])
for f in PF:
    tt = T[f]; xa, ya = np.floor(tt.min(0)).astype(int); xb, yb = np.ceil(tt.max(0)).astype(int)
    gx, gy = np.meshgrid(np.arange(xa - 1, xb + 2), np.arange(ya - 1, yb + 2)); q = np.c_[gx.ravel() + 0.5, gy.ravel() + 0.5]
    Mx = np.array([tt[1] - tt[0], tt[2] - tt[0]]).T
    if abs(np.linalg.det(Mx)) < 1e-9: continue
    b = np.linalg.solve(Mx, (q - tt[0]).T).T; b0 = 1 - b.sum(1)
    ok = (b[:, 0] >= -0.03) & (b[:, 1] >= -0.03) & (b0 >= -0.03)
    if not ok.any(): continue
    bb_ = np.c_[b0, b][ok]; bb_ = np.clip(bb_, 0, None); bb_ /= bb_.sum(1, keepdims=True)
    pts.append(bb_ @ PV[f]); nn = bb_ @ VN[f]; nrm.append(nn / np.linalg.norm(nn, axis=1, keepdims=True)); pix.append(np.c_[gx.ravel(), gy.ravel()][ok])
pts = np.vstack(pts); nrm = np.vstack(nrm); pix = np.vstack(pix)
key = pix[:, 1] * AW + pix[:, 0]; _, first = np.unique(key, return_index=True); pts, nrm, pix = pts[first], nrm[first], pix[first]
pts_t = pts - [0, a.lift, 0]
np.savez(os.path.join(tmp, "samples.npz"), Q=pts_t, N=nrm)
print("[face-uv] texels", len(pts))
subprocess.run([BL, os.path.join(HERE, "face_uv_ysolde_bl.py"), "bake", os.path.join(tmp, "samples.npz"), a.bake_t, a.bake_in, a.hi, os.path.join(tmp, "hits.npz"), str(a.off)], check=True)
H = np.load(os.path.join(tmp, "hits.npz")); huv = H["uv"]; how = H["how"]
print("[face-uv] ray hits %.1f%%, nearest %.1f%%" % ((how == 1).mean() * 100, (how == 2).mean() * 100))
hj, hb = g.load(a.hi)
ti = hj["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"]["index"]; bv = hj["bufferViews"][hj["images"][hj["textures"][ti]["source"]]["bufferView"]]
src = np.asarray(Image.open(io.BytesIO(bytes(hb[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]))).convert("RGB"), np.float32)
sh, sw = src.shape[:2]
def bil(uv):
    x = (uv[:, 0] % 1) * sw - 0.5; y = (uv[:, 1] % 1) * sh - 0.5
    x0_ = np.floor(x).astype(int); y0_ = np.floor(y).astype(int); fx = (x - x0_)[:, None]; fy = (y - y0_)[:, None]
    c = lambda yy, xx: src[np.clip(yy, 0, sh - 1), np.clip(xx, 0, sw - 1)]
    return (c(y0_, x0_) * (1 - fx) + c(y0_, x0_ + 1) * fx) * (1 - fy) + (c(y0_ + 1, x0_) * (1 - fx) + c(y0_ + 1, x0_ + 1) * fx) * fy
col = bil(huv)
isl = np.zeros((AH, AW), bool); ins = (pix[:, 0] >= 1024) & (pix[:, 0] < AW) & (pix[:, 1] >= 0) & (pix[:, 1] < AH)
atlas[pix[ins, 1], pix[ins, 0]] = col[ins]; isl[pix[ins, 1], pix[ins, 0]] = True
np.save(os.path.join(tmp, "island_mask.npy"), isl)
# specks: small dark spots on the skin (eye-patch leftovers in the source paint) become the local median; ysolde_eyes.py
# paints the eyes, lashes and brows afterwards
from scipy.ndimage import median_filter, label
lum = atlas[..., :3].mean(2); med = median_filter(np.where(isl, lum, np.nan_to_num(lum)), size=17)
P3 = np.zeros((AH, AW, 3)); P3[pix[ins, 1], pix[ins, 0]] = pts[ins]
face = isl & (np.abs(P3[..., 0]) < 0.07) & (P3[..., 1] > 1.67) & (P3[..., 1] < 1.80)
dark = face & (lum < med * 0.8) & (med > 120)
lab, nl = label(dark); sz = np.bincount(lab.ravel()); small = (sz < 400); small[0] = False
sp = small[lab]
from scipy.ndimage import binary_dilation
sp = binary_dilation(sp, iterations=2) & isl
mc = np.stack([median_filter(atlas[..., c], size=17) for c in range(3)], -1)
atlas[sp] = mc[sp]
print("[face-uv] specks cleaned", int(sp.sum()), "texels in", int(small.sum()), "spots")
# dilate the island into the strip (nearest island texel), 6 px; the rest of the strip is the island's mean colour
d, (iy, ix) = distance_transform_edt(~isl, return_indices=True)
strip = np.zeros_like(isl); strip[:, 1024:] = True
fill = strip & ~isl
atlas[fill] = atlas[iy[fill], ix[fill]]
far = fill & (d > 6); atlas[far] = atlas[isl].mean(0)
Image.fromarray(np.clip(atlas, 0, 255).astype(np.uint8)).save(a.out_alb, quality=95)

# write the GLB (new accessors at the end of the buffer; morphs dropped for face-rig to rebuild)
def add(arr, ctype, typ, target=None, mm=False):
    global binb
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[ctype]
    data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    bv_ = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: bv_["target"] = target
    j["bufferViews"].append(bv_)
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
A["POSITION"] = add(P2, 5126, "VEC3", 34962, True); A["NORMAL"] = add(N2, 5126, "VEC3", 34962)
A["TEXCOORD_0"] = add(UV2, 5126, "VEC2", 34962); A["JOINTS_0"] = add(J2, 5123, "VEC4", 34962); A["WEIGHTS_0"] = add(W2, 5126, "VEC4", 34962)
prim["indices"] = add(F2.ravel(), 5125, "SCALAR", 34963)
prim.pop("targets", None); j["meshes"][0].pop("extras", None); j["meshes"][0].pop("weights", None)
j["buffers"][0]["byteLength"] = len(binb)
g.save(a.out, j, binb)
print("[face-uv] wrote", a.out, len(P2), "verts", len(F2), "tris;", a.out_alb)
