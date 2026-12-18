# morw_pocket.py - Morwenna's arm pockets (L371): the in-game debug view (run 50237595058, face ids + channels) showed the
# "dark oval" is a pocket in the image-to-3D arm surface, 1.5-3.5 cm deep, on the back of her right upper arm (faces 9521,
# 9526, 9537, ...), with a second one nearer the elbow on the same arm and a third on the back-top of the left shoulder
# (faces 801, 840, 887, ...). Albedo and normal map are clean there; the vertex normals and the baked AO make it dark.
# Per pocket, as a height field over the patch normal: a quadratic surface is fitted to the skin ring round it (refitted
# without points that sit under it, so the pocket does not drag the fit down); every vertex of the patch on this side of the
# arm is moved ALONG THAT NORMAL ONLY onto the surface (pits up and the crumple's spikes down), fully inside R_IN, eased out to
# R_OUT. Any face that would turn over or fold scales back its vertices' move until none does (the earlier hull-cap lift and
# biharmonic membrane moved vertices sideways and flipped 1-12 faces). Normals are re-derived where moved; the baked AO under
# moved faces is levelled to the ring's median.
#   python morw_pocket.py SRC.glb OUT.glb AO_IN.jpg AO_OUT.jpg [--dry]
# The shipped model is TWO passes (the second starts from the first's output): the back-off holds some vertices low in pass
# 1 and they rise in pass 2 (oval 0.50 -> 0.14 cm, left shoulder 1.74 -> 1.06 cm, folds 1 -> 0, none turned over). A third
# pass does not help: the fitted reference moves with the patch and the numbers wander. The ~1 cm crease along the top of
# each upper arm at x = +-0.29 is the arm's own shape, not a pocket; flattening it turned 4-7 faces over, so it stays.
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw
import scipy.sparse as sp, scipy.sparse.linalg as sl

POCKETS = [  # centre (glTF, m), bone
    ((-0.255, 1.440, -0.050), "upperarm_r"),    # the oval (back of the right upper arm)
    ((-0.312, 1.492, -0.040), "upperarm_r"),    # the second patch, nearer the elbow
    (( 0.202, 1.487, -0.040), "upperarm_l"),    # the left-shoulder rectangle
]
R_IN, R_OUT, D0, FACING = 0.030, 0.055, 0.002, 0.25
src, out, ai, ao_out = sys.argv[1:5]; dry = "--dry" in sys.argv
h = G.Hero(src); V, F, N, UV = h.V.astype(float), h.F, h.N.astype(float), h.UV
jn = list(h.jnames); dom = h.J[np.arange(len(V)), h.W.argmax(1)]
wid = G.weld(V); n = wid.max() + 1
Q = np.zeros((n, 3)); np.add.at(Q, wid, V); Q /= np.bincount(wid, minlength=n)[:, None]
qdom = np.full(n, -1); qdom[wid] = dom
Fw = wid[F]
fn = np.cross(Q[Fw[:, 1]] - Q[Fw[:, 0]], Q[Fw[:, 2]] - Q[Fw[:, 0]]); fa = np.linalg.norm(fn, axis=1); fnu = fn / (fa[:, None] + 1e-12)
C = Q[Fw].mean(1)
vf = [[] for _ in range(n)]
for f, tri in enumerate(Fw):
    for v in tri: vf[v].append(f)


nbr = [set() for _ in range(n)]
for tri in Fw:
    for a_ in range(3): nbr[tri[a_]].update(tri[[b_ for b_ in range(3) if b_ != a_]])


def quad_basis(x, y): return np.c_[np.ones_like(x), x, y, x * x, x * y, y * y]


D = np.zeros((n, 3)); report = []; NS = {}   # NS: welded vertex -> (fitted surface normal, blend weight)
pockets = []
for c, bone in POCKETS:
    c = np.array(c); bi = jn.index(bone)
    near = np.where((qdom == bi) & (np.linalg.norm(Q - c, axis=1) < R_OUT))[0]
    ringf = np.where((np.linalg.norm(C - c, axis=1) > R_IN) & (np.linalg.norm(C - c, axis=1) < R_OUT) & (qdom[Fw[:, 0]] == bi))[0]
    nrm = (fn[ringf]).sum(0); nrm /= np.linalg.norm(nrm)            # area-weighted outward normal of the ring
    u = np.cross(nrm, [0, 1, 0]); u = u if np.linalg.norm(u) > 0.1 else np.cross(nrm, [1, 0, 0]); u /= np.linalg.norm(u); w = np.cross(nrm, u)
    rel = Q[near] - c; x, y, z = rel @ u, rel @ w, rel @ nrm; r = np.hypot(x, y)
    ok = np.array([all(fnu[f] @ nrm > FACING for f in vf[v]) for v in near])
    fit = (r > R_IN) & ok
    for _ in range(6):   # refit without ring points well under the surface (pocket rims reaching into the ring)
        A = quad_basis(x[fit], y[fit]); co, *_ = np.linalg.lstsq(A, z[fit], rcond=None)
        res = z - quad_basis(x, y) @ co
        keep = fit & (res > -0.004)
        if keep.sum() == fit.sum() or keep.sum() < 12: break
        fit = keep
    zs = quad_basis(x, y) @ co
    ease = np.clip((R_OUT - r) / (R_OUT - R_IN), 0, 1); ease = ease * ease * (3 - 2 * ease)
    # this side of the arm only: not the far side seen through it (normal facing away, or deeper than a pocket can be)
    vn = np.zeros((len(near), 3))
    for k, v in enumerate(near): vn[k] = fnu[vf[v]].sum(0)
    side = ((vn @ nrm) > -0.3 * np.linalg.norm(vn, axis=1)) & ((zs - z) < 0.05)
    # target: a biharmonic patch over this pocket's vertices, held by the arm's own surface just outside R_OUT (so it meets
    # the arm without a crease; a quadratic target drifted off the arm's shape at the patch edge and left one)
    reg = near[side]
    shell = np.where((qdom == bi) & (np.linalg.norm(Q - c, axis=1) >= R_OUT) & (np.linalg.norm(Q - c, axis=1) < R_OUT + 0.025))[0]
    allv = np.r_[reg, shell]; idx = {v: k for k, v in enumerate(allv)}
    rows, cols = [], []
    for v in allv:
        for m in nbr[v]:
            if m in idx: rows.append(idx[v]); cols.append(idx[m])
    A_ = sp.coo_matrix((np.ones(len(rows)), (rows, cols)), shape=(len(allv), len(allv))).tocsr()
    L_ = sp.diags(np.asarray(A_.sum(1)).ravel()) - A_; L2_ = (L_ @ L_).tocsr()
    fr = np.arange(len(reg)); fx = np.arange(len(reg), len(allv))
    Tz = np.zeros(len(allv)); Tz[fx] = (Q[shell] - c) @ nrm
    Tz[fr] = sl.spsolve(L2_[fr][:, fr].tocsc(), -(L2_[fr][:, fx] @ Tz[fx]))
    zt = np.zeros(len(near)); zt[side] = Tz[fr]
    zs = np.where(side, zt, zs)
    want = np.where(side, (zs - z) * ease, 0)   # onto the patch: pits up AND crumple spikes down
    # the fitted surface's normal at each vertex: n - dz/dx u - dz/dy w
    dzx = co[1] + 2 * co[3] * x + co[4] * y; dzy = co[2] + co[4] * x + 2 * co[5] * y
    sn = nrm[None] - dzx[:, None] * u[None] - dzy[:, None] * w[None]; sn /= np.linalg.norm(sn, axis=1, keepdims=True)
    under = side
    for k, v in enumerate(near):
        if under[k] and ease[k] > 0: NS[v] = (sn[k], ease[k])
    pockets.append((bone, c, near, nrm, want, zs, z, r, side))
# raise along each pocket's normal; any face that would turn over or fold scales back its vertices' lift
scale = np.ones(n)
Wd = np.zeros((n, 3))
for bone, c, near, nrm, want, zs, z, r, side in pockets: Wd[near] += nrm * want[:, None]
cand = np.where(np.linalg.norm(Wd, axis=1) > 0)[0]
cf = np.unique(np.concatenate([vf[v] for v in cand]))
Ec = {}
for f in cf:
    for a, b in ((0, 1), (1, 2), (2, 0)): Ec.setdefault(tuple(sorted((Fw[f, a], Fw[f, b]))), []).append(f)
pairs = np.array([fs for fs in Ec.values() if len(fs) == 2])
u0 = fnu[pairs[:, 0]]; u1 = fnu[pairs[:, 1]]; was_fold = (u0 * u1).sum(1) < -0.5
for it in range(40):
    Q2 = Q + Wd * scale[:, None]
    f2 = np.cross(Q2[Fw[cf, 1]] - Q2[Fw[cf, 0]], Q2[Fw[cf, 2]] - Q2[Fw[cf, 0]]); f2u = np.zeros_like(fnu); f2u[cf] = f2 / (np.linalg.norm(f2, axis=1, keepdims=True) + 1e-12)
    bad = cf[(f2 * fn[cf]).sum(1) < 0]
    fold = pairs[((f2u[pairs[:, 0]] * f2u[pairs[:, 1]]).sum(1) < -0.5) & ~was_fold].ravel()
    badv = np.unique(Fw[np.r_[bad, fold]].ravel()); badv = badv[scale[badv] > 0]
    if not len(badv): break
    scale[badv] *= 0.75; scale[scale < 0.05] = 0
D = Wd * scale[:, None]
for bone, c, near, nrm, want, zs, z, r, side in pockets:
    got = (D[near] @ nrm)
    inner = (r < R_IN) & side
    depth0 = (zs - z)[inner].max(); depth1 = (zs - z - got)[inner].max()
    print(f"[pocket]   spikes above the surface: {(z - zs)[inner].max() * 100:.2f} -> {(z + got - zs)[inner].max() * 100:.2f} cm; rms off the surface {np.sqrt(np.mean((zs - z)[inner] ** 2)) * 100:.2f} -> {np.sqrt(np.mean((zs - z - got)[inner] ** 2)) * 100:.2f} cm")
    report.append((bone, depth0, depth1))
    print(f"[pocket] {bone} at {c}: {len(near)} verts, {int((got > 1e-5).sum())} raised; deepest point under the fitted surface "
          f"{depth0 * 100:.2f} -> {depth1 * 100:.2f} cm (mean of sunk {np.mean((zs - z)[inner & (zs - z > 0.002)]) * 100:.2f} -> "
          f"{np.mean((zs - z - got)[inner & (zs - z > 0.002)]) * 100:.2f} cm)")
print(f"[pocket] back-off: {it} rounds, {int(((scale < 1) & (np.linalg.norm(Wd, axis=1) > 0)).sum())} of {len(cand)} vertices held lower")
mvq = np.linalg.norm(D, axis=1) > 1e-5
Q2 = Q + D
fn2 = np.cross(Q2[Fw[:, 1]] - Q2[Fw[:, 0]], Q2[Fw[:, 2]] - Q2[Fw[:, 0]])
mf = np.where(mvq[Fw].any(1))[0]
flipped = int(((fn2[mf] * fn[mf]).sum(1) < 0).sum())
# folds: neighbouring faces whose normals oppose (> 120 deg), before vs after, in the moved region
E = {}
for f in mf:
    for a, b in ((0, 1), (1, 2), (2, 0)): E.setdefault(tuple(sorted((Fw[f, a], Fw[f, b]))), []).append(f)
def folds(fnx):
    u_ = fnx / (np.linalg.norm(fnx, axis=1, keepdims=True) + 1e-12); k = 0
    for fs in E.values():
        if len(fs) == 2 and u_[fs[0]] @ u_[fs[1]] < -0.5: k += 1
    return k
print(f"[pocket] moved {int(mvq.sum())} welded verts (max {np.linalg.norm(D, axis=1).max() * 100:.2f} cm), {len(mf)} faces; "
      f"turned over {flipped}; sharp folds {folds(fn)} -> {folds(fn2)}")
if dry: sys.exit()
V2 = Q2[wid]
NN = np.zeros((n, 3))
for k_ in range(3): np.add.at(NN, Fw[:, k_], fn2)
NN /= np.linalg.norm(NN, axis=1, keepdims=True) + 1e-12
mv = mvq[wid]; N2 = N.copy(); N2[mv] = NN[wid[mv]]
# (an override of these normals with the fitted quadratic's normal put a shading band across the arm: the quadratic is a
# poor arm shape at the patch edge, so the normals are the moved geometry's own)
ao = np.array(Image.open(ai).convert("RGB")).astype(np.float32); H_, W_, _ = ao.shape
def texels(faces):
    m = Image.new("L", (W_, H_), 0); d_ = ImageDraw.Draw(m)
    for f in faces: d_.polygon([tuple(p) for p in UV[f] * [W_, H_]], fill=255)
    return np.array(m) > 0
movedF = np.zeros(len(F), bool); movedF[mf] = True
for c, bone in POCKETS:
    c = np.array(c); bi = jn.index(bone)
    mine = mf[np.linalg.norm(C[mf] - c, axis=1) < R_OUT]
    tm = texels(F[mine])
    for rr in (R_OUT + 0.01, 1.5 * R_OUT, 2 * R_OUT):   # the ring: unmoved skin of the same bone (wider when the UV island is small)
        ring = np.where((np.linalg.norm(C - c, axis=1) < rr) & (qdom[Fw[:, 0]] == bi) & ~movedF)[0]
        tr = texels(F[ring]) & ~tm
        if tr.sum() > 50: break
    med = np.median(ao[tr], axis=0)
    ao[tm] = np.maximum(ao[tm], med[None]); print(f"[pocket] AO {bone}: {tm.sum()} texels raised to >= {med.round()}")
Image.fromarray(ao.clip(0, 255).astype(np.uint8)).save(ao_out, quality=95)
j, b = G.load(src); b = G.set_geometry(j, b, V2.astype(np.float32), N2.astype(np.float32), UV, h.J, h.W, F); G.save(out, j, b)
print(f"[pocket] wrote {out}, {ao_out}")
