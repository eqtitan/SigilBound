"""ysolde_bob.py IN.glb ALBEDO_IN OUT.glb ALBEDO_OUT [--maps NORMAL_IN AO_IN NORMAL_OUT AO_OUT] [--debug DBG.png]  - Ysolde's chin-length bob from her card (2026-12-20).

Her portrait card has a chin-length bob; the v2 model (TRELLIS, one closed shell) has wavy hair to the shoulders, welded into
the neck, collar and shoulders all round (no open edge, ~1,000 hair/body edges below the chin), so the long part cannot be
cut off without opening holes. Instead, every hair vertex below the bob line is pulled onto the body shape under it:
  - hair = vertices of faces whose albedo is hair-brown (r > 1.45 g, g >= 0.95 b, lum 25-130) above y 1.30, |x| < 0.25;
  - the body under the hair at each height y and azimuth (round the neck axis) is the radius of the NON-hair vertices
    there (neck skin, collar, vest, shoulders), in 15-degree bins, missing bins filled round the circle; behind the neck,
    where hair covers every bin, the bins are filled from the sides;
  - below BOB(az) - RAMP a hair vertex moves to that radius (+ GAP); over RAMP it moves part-way and up a little, which
    makes the tucked-under bottom of the bob; it never moves outward;
  - each moved vertex blends from its own skin weights to those of the body under it by how far it moved; the bob keeps its
    own weights (binding it to the head alone tore the seam to the body-weighted neck in every clip);
  - texels of faces now lying on the body take the colour of the nearest non-hair texel in 3D (skin on the neck, the vest
    on the collar), and their gutter follows.
The morph targets (face rig) do not touch the hair. Positions, weights and albedo change; UVs and topology do not.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree
import glb_io as G

BOB = [(0, 1.650), (60, 1.652), (110, 1.658), (180, 1.664)]   # bob line height by azimuth from the front (degrees)
RAMP, LIFT, GAP = 0.018, 0.006, 0.0025
AXIS_Y = (1.40, 1.70)
NB = 24

args = sys.argv[1:]; dbg = None; maps = None
if "--maps" in args: i = args.index("--maps"); maps = args[i + 1:i + 5]; del args[i:i + 5]
if "--debug" in args: i = args.index("--debug"); dbg = args[i + 1]; del args[i:i + 2]
src, asrc, dst, adst = args
j, b = G.load(src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
F = G.acc(j, b, p["indices"]).reshape(-1, 3).astype(np.int64); P = G.acc(j, b, A["POSITION"]).astype(float)
U = G.acc(j, b, A["TEXCOORD_0"]).astype(float)
JN = G.acc(j, b, A["JOINTS_0"]).astype(np.int64); WT = G.acc(j, b, A["WEIGHTS_0"]).astype(float)
names = [j["nodes"][k].get("name") for k in j["skins"][0]["joints"]]
HEAD, NECK = names.index("Head"), names.index("neck_01")
alb = np.asarray(Image.open(asrc).convert("RGB")).astype(np.float32); H, W = alb.shape[:2]
c = P[F].mean(1); uvc = U[F].mean(1) * [W, H]
col = alb[np.clip(uvc[:, 1].astype(int), 0, H - 1), np.clip(uvc[:, 0].astype(int), 0, W - 1)]
r_, g_, b_ = col.T; lum = col @ [0.2126, 0.7152, 0.0722]
hairF = (r_ > 1.45 * g_) & (g_ > b_ * 0.95) & (lum < 130) & (lum > 25) & (c[:, 1] > 1.30) & (np.abs(c[:, 0]) < 0.25)
nv = len(P)
isH = np.zeros(nv, bool); isH[F[hairF].ravel()] = True
isB = np.zeros(nv, bool); isB[F[~hairF].ravel()] = True
pure = isH & ~isB

# neck axis: centre of the non-hair ring at each height (x, z), smoothed
ys = np.arange(AXIS_Y[0], AXIS_Y[1] + 1e-9, 0.01)
ax = []
for y in ys:
    m = isB & (np.abs(P[:, 1] - y) < 0.006) & (np.abs(P[:, 0]) < 0.09) & (P[:, 2] > -0.12) & (P[:, 2] < 0.13)
    ax.append([np.median(P[m, 0]) if m.sum() > 5 else 0.0, np.median(P[m, 2]) if m.sum() > 5 else 0.0])
ax = ndimage.uniform_filter1d(np.array(ax), 5, axis=0, mode="nearest")
axis_at = lambda y: np.c_[np.interp(y, ys, ax[:, 0]), np.interp(y, ys, ax[:, 1])]

def polar(q):
    a = axis_at(q[:, 1]); dx, dz = q[:, 0] - a[:, 0], q[:, 2] - a[:, 1]
    return np.hypot(dx, dz), np.degrees(np.arctan2(dx, dz)), a

# body radius per (height, azimuth bin) from non-hair vertices
bins = np.linspace(-180, 180, NB + 1); ylev = np.arange(1.36, 1.70, 0.005)
rad = np.full((len(ylev), NB), np.nan)
rB, azB, _ = polar(P)
for i, y in enumerate(ylev):
    m = isB & ~isH & (np.abs(P[:, 1] - y) < 0.004) & (rB < 0.30)
    for k in range(NB):
        mm = m & (azB >= bins[k]) & (azB < bins[k + 1])
        if mm.sum() >= 2: rad[i, k] = np.percentile(rB[mm], 70)
    row = rad[i]; ok = ~np.isnan(row)
    if ok.sum() >= 3:
        xs_ = np.arange(NB); rad[i] = np.interp(xs_, np.r_[xs_[ok] - NB, xs_[ok], xs_[ok] + NB], np.r_[row[ok], row[ok], row[ok]])
for k in range(NB):                                    # fill heights with no data from the levels around them
    col_ = rad[:, k]; ok = ~np.isnan(col_)
    if ok.sum(): rad[:, k] = np.interp(ylev, ylev[ok], col_[ok])
rad = ndimage.uniform_filter(rad, (3, 3), mode=("nearest", "wrap"))
def body_r(y, az):
    i = np.clip((y - ylev[0]) / (ylev[1] - ylev[0]), 0, len(ylev) - 1); k = (az + 180) / (360 / NB) - 0.5
    i0 = np.floor(i).astype(int); i1 = np.minimum(i0 + 1, len(ylev) - 1); fi = i - i0
    k0 = np.floor(k).astype(int) % NB; k1 = (k0 + 1) % NB; fk = k - np.floor(k)
    v = lambda ii, kk: rad[ii, kk]
    return (v(i0, k0) * (1 - fk) + v(i0, k1) * fk) * (1 - fi) + (v(i1, k0) * (1 - fk) + v(i1, k1) * fk) * fi

hv = np.where(isH)[0]
rH, azH, aH = polar(P[hv])
yb = np.interp(np.abs(azH), [a for a, _ in BOB], [h for _, h in BOB])
w = np.clip((yb - P[hv, 1]) / RAMP, 0, 1); w = w * w * (3 - 2 * w)      # 0 at the bob line .. 1 one RAMP below
tr = body_r(P[hv, 1], azH) + GAP
newr = np.where(rH > tr, rH * (1 - w) + tr * w, rH)
lift = LIFT * np.sin(np.pi * np.clip(w, 0, 1)) * (rH > tr)                # the tucked-under bob bottom
dirx, dirz = (P[hv, 0] - aH[:, 0]) / np.maximum(rH, 1e-6), (P[hv, 2] - aH[:, 1]) / np.maximum(rH, 1e-6)
Q = P.copy()
Q[hv, 0] = aH[:, 0] + dirx * newr; Q[hv, 2] = aH[:, 1] + dirz * newr; Q[hv, 1] = P[hv, 1] + lift
moved = np.zeros(nv); moved[hv] = w * (rH > tr)
# smooth the move over the welded mesh (a few vertices left behind made thin sheets at the bob's edge): the displacement
# of every vertex in or next to the moved region relaxes toward its neighbours' mean; the hair above the ramp and the body
# stay fixed
wid = np.unique(np.round(P / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); nw = wid.max() + 1
E = np.r_[np.c_[wid[F[:, 0]], wid[F[:, 1]]], np.c_[wid[F[:, 1]], wid[F[:, 2]]], np.c_[wid[F[:, 2]], wid[F[:, 0]]]]
from scipy.sparse import coo_matrix
Adj = coo_matrix((np.ones(len(E) * 2), (np.r_[E[:, 0], E[:, 1]], np.r_[E[:, 1], E[:, 0]])), shape=(nw, nw)).tocsr(); Adj.data[:] = 1
deg = np.asarray(Adj.sum(1)).ravel()
Dw = np.zeros((nw, 3)); cnt = np.bincount(wid, minlength=nw)
for k in range(3): Dw[:, k] = np.bincount(wid, (Q - P)[:, k], minlength=nw) / np.maximum(cnt, 1)
mw = np.zeros(nw); np.maximum.at(mw, wid, moved)
free = mw > 0
for _ in range(2): free = free | (Adj @ free.astype(float) > 0)
hwid = np.zeros(nw, bool); hwid[wid[isH]] = True
free &= hwid                                                  # only hair moves; body vertices are never pushed
for _ in range(25):
    nb = (Adj @ Dw) / np.maximum(deg, 1)[:, None]
    Dw[free] = 0.5 * Dw[free] + 0.5 * nb[free]
Q = P + Dw[wid]
moved = np.maximum(moved, np.clip(np.linalg.norm(Q - P, axis=1) / 0.02, 0, 1) * isH)
print(f"hair vertices {len(hv)} ({pure.sum()} pure); moved {int((moved > 0).sum())}, fully {int((moved > 0.99).sum())}; "
      f"max move {np.linalg.norm(Q - P, axis=1).max() * 100:.1f} cm")

# weights: each vertex blends from its own weights to the body's under it by how far it moved (rebinding the bob to the
# head alone tore the seam to the body-weighted neck in every clip: tear area 54 -> 4,585 cm2)
nj = len(names)
def dense(J, Wt):
    D = np.zeros((len(J), nj)); np.add.at(D, (np.repeat(np.arange(len(J)), 4), J.ravel()), Wt.ravel()); return D
bodyv = np.where(isB & ~isH)[0]; kd = cKDTree(P[bodyv])
mvv = np.where(moved > 0)[0]
_, k = kd.query(Q[mvv], k=4)
Db = dense(JN[bodyv[k].ravel()], WT[bodyv[k].ravel()]).reshape(len(mvv), 4, nj).mean(1)
Do = dense(JN[mvv], WT[mvv]); m_ = moved[mvv][:, None]
Dm = Do * (1 - m_) + Db * m_
top = np.argsort(-Dm, 1)[:, :4]; tw = np.take_along_axis(Dm, top, 1)
J2, W2 = JN.copy(), WT.copy(); J2[mvv] = top; W2[mvv] = tw / np.maximum(tw.sum(1, keepdims=True), 1e-9)
print(f"weights: {len(mvv)} moved vertices blended toward the body's weights; the bob keeps its own")

# albedo: faces now on the body take the nearest non-hair texel's colour (3D), gutter follows
ybF = np.interp(np.abs(polar(Q[F].mean(1))[1]), [a for a, _ in BOB], [h for _, h in BOB])
Qc_ = Q[F].mean(1)
locks = hairF & (Q[F][:, :, 1].max(1) < ybF - RAMP * 0.5) & (Q[F][:, :, 1].min(1) > 1.52)   # not lower: the brown lacing and vest shadows pass the hair-colour test
fm = (moved[F].min(1) > 0.6) | locks          # also hair left wholly below the bob line (front locks inside the collar, tips on the shoulders)
bodyF = np.where(~hairF & (c[:, 1] > 1.30) & (np.abs(c[:, 0]) < 0.3))[0]
rng = np.random.default_rng(3); bl = rng.dirichlet([1, 1, 1], (len(bodyF), 8))          # 8 points a face, colour of their texel
bp = np.einsum("fsk,fkd->fsd", bl, P[F[bodyF]]).reshape(-1, 3)
buv = np.einsum("fsk,fkd->fsd", bl, U[F[bodyF]]).reshape(-1, 2) * [W, H]
bcol = alb[np.clip(buv[:, 1].astype(int), 0, H - 1), np.clip(buv[:, 0].astype(int), 0, W - 1)]
kdF = cKDTree(bp)
bl_ = bcol @ [0.2126, 0.7152, 0.0722]
bskin = (bl_ > 110) & (bcol[:, 0] > bcol[:, 1]) & (bcol[:, 1] > bcol[:, 2]) & (bcol[:, 1] > 0.62 * bcol[:, 0])
kdV = cKDTree(bp[~bskin]); vcol = bcol[~bskin]          # on the back, off the neck, only the vest / collar may lend colour (not arm skin)
out = alb.copy(); cov = np.zeros((H, W), bool); painted = np.zeros((H, W), bool)
Qc = Q[F].mean(1)
for t in np.where(fm)[0]:
    uv = U[F[t]] * [W, H] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xx, yy = np.meshgrid(np.arange(max(x0, 0), min(x1, W - 1) + 1), np.arange(max(y0, 0), min(y1, H - 1) + 1)); xx = xx.ravel(); yy = yy.ravel()
    a, bq, cc = uv; den = (bq[1] - cc[1]) * (a[0] - cc[0]) + (cc[0] - bq[0]) * (a[1] - cc[1])
    if abs(den) < 1e-12: continue
    l1 = ((bq[1] - cc[1]) * (xx - cc[0]) + (cc[0] - bq[0]) * (yy - cc[1])) / den
    l2 = ((cc[1] - a[1]) * (xx - cc[0]) + (a[0] - cc[0]) * (yy - cc[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.05) & (l2 >= -0.05) & (l3 >= -0.05)
    if not m.any(): continue
    pts = np.c_[l1[m], l2[m], l3[m]] @ Q[F[t]]
    _, k = kdF.query(pts, k=12)                  # skin or cloth by majority of 12 neighbours, colour = mean of that class
    sk_ = bskin[k]; maj = sk_.mean(1) >= 0.5
    wsel = (sk_ == maj[:, None]).astype(np.float32)
    cols = (bcol[k] * wsel[..., None]).sum(1) / np.maximum(wsel.sum(1, keepdims=True), 1)
    a_ = axis_at(pts[:, 1]); offn = ((np.hypot(pts[:, 0] - a_[:, 0], pts[:, 2] - a_[:, 1]) > 0.065) | (pts[:, 1] < 1.47)) & (pts[:, 2] - a_[:, 1] < -0.02)   # back only: the vest back reaches the arm-holes; the shoulder tops are bare skin
    if offn.any(): _, k2 = kdV.query(pts[offn], k=3); cols[offn] = vcol[k2].mean(1)
    out[yy[m], xx[m]] = cols; painted[yy[m], xx[m]] = True
print(f"albedo: {int(fm.sum())} faces now on the body repainted ({int(painted.sum())} texels; {int(locks.sum())} below-the-line faces)")

# hairline: skin-coloured texels above it (the parting wedge, the temples) take the colour of the hair beside them in 3D
HAIRLINE = [(0.0, 1.798), (0.03, 1.795), (0.05, 1.782), (0.065, 1.766), (0.08, 1.748), (0.10, 1.732)]   # (|x|, y) on the front
hairFi = np.where(hairF & (c[:, 1] > 1.70))[0]; kdH = cKDTree(c[hairFi])
nh = 0
for t in np.where(~hairF & (c[:, 1] > 1.72) & (c[:, 2] > -0.02) & (np.abs(c[:, 0]) < 0.11))[0]:
    uv = U[F[t]] * [W, H] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xx, yy = np.meshgrid(np.arange(max(x0, 0), min(x1, W - 1) + 1), np.arange(max(y0, 0), min(y1, H - 1) + 1)); xx = xx.ravel(); yy = yy.ravel()
    a, bq, cc = uv; den = (bq[1] - cc[1]) * (a[0] - cc[0]) + (cc[0] - bq[0]) * (a[1] - cc[1])
    if abs(den) < 1e-12: continue
    l1 = ((bq[1] - cc[1]) * (xx - cc[0]) + (cc[0] - bq[0]) * (yy - cc[1])) / den
    l2 = ((cc[1] - a[1]) * (xx - cc[0]) + (a[0] - cc[0]) * (yy - cc[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.05) & (l2 >= -0.05) & (l3 >= -0.05)
    if not m.any(): continue
    pts = np.c_[l1[m], l2[m], l3[m]] @ P[F[t]]
    hl = np.interp(np.abs(pts[:, 0]), [a_ for a_, _ in HAIRLINE], [h_ for _, h_ in HAIRLINE])
    jit = (np.sin(pts[:, 0] * 260 + 0.7) * 0.6 + np.sin(pts[:, 0] * 610 + pts[:, 2] * 300) * 0.4) * 0.0025   # a broken, not ruled, hairline
    wgt = np.clip((pts[:, 1] - hl + jit) / 0.010 + 0.5, 0, 1)
    if not (wgt > 0).any(): continue
    tc = alb[yy[m], xx[m]]; sk = (tc @ [0.2126, 0.7152, 0.0722] > 110) & (tc[:, 0] > tc[:, 1])
    wgt = wgt * sk
    _, k = kdH.query(pts, k=6); hc = col[hairFi[k]].mean(1)
    out[yy[m], xx[m]] = out[yy[m], xx[m]] * (1 - wgt[:, None]) + hc * wgt[:, None]; nh += int((wgt > 0.5).sum())
print(f"hairline: {nh} skin texels above it painted hair")

# normals: moved vertices (and one ring round them) get area-weighted face normals of the new shape, welded across UV seams
Nn = G.acc(j, b, A["NORMAL"]).astype(float)
fn = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])
acc_ = np.zeros((nw, 3))
for k in range(3): np.add.at(acc_, wid[F[:, k]], fn)
acc_ /= np.maximum(np.linalg.norm(acc_, axis=1, keepdims=True), 1e-12)
mvw = np.zeros(nw, bool); mvw[wid[np.linalg.norm(Q - P, axis=1) > 1e-5]] = True
mvw = mvw | (Adj @ mvw.astype(float) > 0)
sel = mvw[wid]; Nn[sel] = acc_[wid[sel]]
G.write_acc(b, j, A["NORMAL"], Nn.astype(np.float32))
if "TANGENT" in A: print("note: TANGENT present, not recomputed")
print(f"normals recomputed on {int(sel.sum())} vertices")
G.write_acc(b, j, A["POSITION"], Q.astype(np.float32))
G.write_acc(b, j, A["JOINTS_0"], J2)
G.write_acc(b, j, A["WEIGHTS_0"], (W2 / W2.sum(1, keepdims=True)).astype(np.float32))
G.save(dst, j, b)
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(adst, quality=95)
if maps:                                   # the repainted faces lie on the neck/collar now: flat normal, AO of the body round them
    nin, ain, nout, aout = maps
    pm = Image.fromarray((painted * 255).astype(np.uint8))
    nm = np.asarray(Image.open(nin).convert("RGB")).astype(np.float32); hN, wN = nm.shape[:2]
    mN = np.asarray(pm.resize((wN, hN), Image.BILINEAR)).astype(np.float32)[..., None] / 255
    nm = nm * (1 - mN) + np.array([128, 128, 255], np.float32) * mN
    Image.fromarray(nm.round().astype(np.uint8)).save(nout, quality=88, optimize=True, progressive=True, comment=b"sb-tex-v1")
    ao = np.asarray(Image.open(ain).convert("L")).astype(np.float32); hA, wA = ao.shape
    mA = np.asarray(pm.resize((wA, hA), Image.BILINEAR)).astype(np.float32) / 255
    ref = np.median(ao[(mA < 0.01)]) if (mA < 0.01).any() else 230.0
    body = np.zeros_like(ao, bool)
    for t in bodyF:                                   # AO texels of the body faces round the neck
        uv = (U[F[t]].mean(0) * [wA, hA]).astype(int); body[min(uv[1], hA - 1), min(uv[0], wA - 1)] = True
    ref = np.median(ao[body]) if body.any() else ref
    ao = ao * (1 - mA) + ref * mA
    Image.fromarray(ao.round().astype(np.uint8)).save(aout, quality=88, optimize=True, comment=b"sb-tex-v1")
    print(f"maps: normal flattened and AO set to {ref:.0f} under {int((mA > 0.5).sum())} AO texels")
if dbg:
    d = out.copy(); d[painted] = [0, 255, 0]; Image.fromarray(d.astype(np.uint8)).save(dbg)
print("wrote", dst, adst)
