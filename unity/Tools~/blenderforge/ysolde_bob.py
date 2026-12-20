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
  - texels of faces now lying on the body are repainted as the skin or the vest under them (a smooth skin/vest value
    spread from the body round the region, colour = mean of the nearest body samples of that class);
  - skin above the hairline (forehead parting, temples) and small skin islands inside the hair take the hair colour.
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
# round 2 (real build: dark crumpled hair at the nape): the curls pressed flat kept their sideways folds, which shade as dark
# stubs. Hair well under the bob line (more than RAMP below it, above the lacing) is relaxed along the body: each welded
# vertex moves to its neighbours' mean, then back onto the body radius + GAP; 40 rounds, at most 2 cm, behind the neck only.
QW_ = np.zeros((nw, 3)); np.add.at(QW_, wid, Q); QW_ /= np.maximum(cnt, 1)[:, None]
rW, azW, aW = polar(QW_)
ybW = np.interp(np.abs(azW), [a for a, _ in BOB], [h for _, h in BOB])
flat = hwid & (QW_[:, 1] < ybW - RAMP) & (QW_[:, 1] > 1.50)
flat &= ~np.isin(np.arange(nw), np.unique(wid[isB]))          # never a vertex shared with the body
flat &= (np.abs(azW) > 120) & (rW < 0.09)                     # the nape only (on the shoulders it pulled the vest into flaps)
QW0 = QW_.copy()
for _ in range(40):
    nb = (Adj @ QW_) / np.maximum(deg, 1)[:, None]
    QW_[flat] = nb[flat]
    r_f, az_f, a_f = polar(QW_[flat])
    tgt = body_r(QW_[flat, 1], az_f) + GAP
    QW_[flat, 0] = a_f[:, 0] + (QW_[flat, 0] - a_f[:, 0]) / np.maximum(r_f, 1e-6) * tgt
    QW_[flat, 2] = a_f[:, 1] + (QW_[flat, 2] - a_f[:, 1]) / np.maximum(r_f, 1e-6) * tgt
dd = QW_ - QW0; ln = np.linalg.norm(dd, axis=1, keepdims=True); QW_ = QW0 + dd * np.minimum(1, 0.02 / np.maximum(ln, 1e-9))   # at most 2 cm
fv = flat[wid]; Q[fv] = QW_[wid[fv]]
print(f"flattened {int(flat.sum())} pressed hair vertices onto the body")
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

# albedo: faces now on the body are repainted as the skin or the vest under them.
# Round 2 (real build 50677808921: ragged skin patches on the vest at the collar and shoulders, a dark-red smear on one
# shoulder, dark crumpled hair left at the nape): the old per-texel vote of the 12 nearest body samples flipped between
# skin and cloth texel by texel, and only fully moved faces were repainted. Now
#   - every hair face lying on the body (within 8 mm of the body radius, below the bob line) or more than 1 cm under the
#     bob line (the crumpled nape) is repainted too, above the lacing (y 1.52);
#   - skin-or-vest is one value per welded vertex: the share of skin among the 40 nearest body samples, then smoothed over
#     the region (40 relaxation rounds, the body vertices on its border fixed), so the vest/skin edge is a smooth line;
#   - the colour is the mean of the 40 nearest body samples of that class (very dark collar-shadow samples left out), and
#     the two blend over the 0.47-0.53 band (a wider blend gave pink mixed texels) of the value.
ybF = np.interp(np.abs(polar(Q[F].mean(1))[1]), [a for a, _ in BOB], [h for _, h in BOB])
Qc_ = Q[F].mean(1)
locks = hairF & (Q[F][:, :, 1].max(1) < ybF - RAMP * 0.5) & (Q[F][:, :, 1].min(1) > 1.52)   # not lower: the brown lacing and vest shadows pass the hair-colour test
rQ, azQ, _ = polar(Qc_)
onbody = hairF & (Qc_[:, 1] > 1.52) & (((rQ - body_r(Qc_[:, 1], azQ) < 0.008) & (Qc_[:, 1] < ybF - 0.004)) | (Qc_[:, 1] < ybF - 0.010))   # not lower: the lacing
fm = (moved[F].min(1) > 0.6) | locks | onbody  # also hair left wholly below the bob line (front locks inside the collar, tips on the shoulders, the nape)
bodyF = np.where(~hairF & (c[:, 1] > 1.30) & (np.abs(c[:, 0]) < 0.3))[0]
rng = np.random.default_rng(3); bl = rng.dirichlet([1, 1, 1], (len(bodyF), 8))          # 8 points a face, colour of their texel
bp = np.einsum("fsk,fkd->fsd", bl, P[F[bodyF]]).reshape(-1, 3)
buv = np.einsum("fsk,fkd->fsd", bl, U[F[bodyF]]).reshape(-1, 2) * [W, H]
bcol = alb[np.clip(buv[:, 1].astype(int), 0, H - 1), np.clip(buv[:, 0].astype(int), 0, W - 1)]
bl_ = bcol @ [0.2126, 0.7152, 0.0722]
bskin = (bl_ > 110) & (bcol[:, 0] > bcol[:, 1]) & (bcol[:, 1] > bcol[:, 2]) & (bcol[:, 1] > 0.62 * bcol[:, 0])
pale_ = bskin.copy(); bskin &= (bcol[:, 0] - bcol[:, 2]) > 0.2 * bcol[:, 0]          # saturated like skin: pale pink specks on the vest edge are not skin
vok = ~pale_ & (bl_ > 45)                                     # neither class takes the pale specks
kdS = cKDTree(bp[bskin]); scol = bcol[bskin]
kdV = cKDTree(bp[vok]); vcol = bcol[vok]
# skin value per welded vertex: region = welded vertices of the repainted faces; its border with the body is fixed
regw = np.zeros(nw, bool); regw[wid[F[fm].ravel()]] = True
bodyw = np.zeros(nw, bool); bodyw[wid[F[~hairF].ravel()]] = True
border = bodyw & ~np.isin(np.arange(nw), np.unique(wid[F[hairF].ravel()]))     # pure body vertices
QW = np.zeros((nw, 3)); np.add.at(QW, wid, Q); QW /= np.maximum(cnt, 1)[:, None]
kdAll = cKDTree(bp)
_, kb = kdAll.query(QW, k=40)
sval0 = bskin[kb].mean(1).astype(float)                       # body class near each vertex (start value everywhere)
fixed = border & ((Adj @ regw.astype(float)) > 0)             # body vertices touching the region
sv = sval0.copy()
for _ in range(40):                                           # smoothed, so the edge is a line, not a texel-by-texel vote
    nb = (Adj @ sv) / np.maximum(deg, 1)
    sv = np.where(regw & ~fixed, nb, sv)
print(f"skin/vest fill over {int(regw.sum())} vertices, {int(fixed.sum())} fixed on the border")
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
    bc = np.c_[l1[m], l2[m], l3[m]]
    pts = bc @ Q[F[t]]
    s_ = bc @ sv[wid[F[t]]]
    a_ = axis_at(pts[:, 1]); offn = ((np.hypot(pts[:, 0] - a_[:, 0], pts[:, 2] - a_[:, 1]) > 0.065) | (pts[:, 1] < 1.47)) & (pts[:, 2] - a_[:, 1] < -0.02)   # back only: the vest back reaches the arm-holes; the shoulder tops are bare skin
    s_[offn] = 0.0
    s_[(pts[:, 2] - a_[:, 1] < -0.03) & (pts[:, 1] > 1.50)] = 0.0   # behind the neck: the vest's standing collar (round 2: a skin/vest blend there read as pinkish lumps)
    sw = np.clip((s_ - 0.47) / 0.06, 0, 1)[:, None]; sw = sw * sw * (3 - 2 * sw)
    _, ks = kdS.query(pts, k=40); _, kv = kdV.query(pts, k=40)
    cols = scol[ks].mean(1) * sw + vcol[kv].mean(1) * (1 - sw)
    out[yy[m], xx[m]] = cols; painted[yy[m], xx[m]] = True
# gutter: texels no face covers, within 4 of a repainted texel, take the nearest repainted colour (the old hair colour there
# bled into the repainted pieces' edges as zigzags through the bilinear filter and the mips)
from PIL import ImageDraw
covimg = Image.new("L", (W, H), 0); dr_ = ImageDraw.Draw(covimg)
for t in range(len(F)): dr_.polygon([(U[v, 0] * W, U[v, 1] * H) for v in F[t]], fill=255)
covered_ = np.asarray(covimg) > 0
dist_, (iy_, ix_) = ndimage.distance_transform_edt(~painted, return_indices=True)
gut_ = ~covered_ & ~painted & (dist_ <= 4)
out[gut_] = out[iy_[gut_], ix_[gut_]]
print(f"albedo: {int(gut_.sum())} gutter texels round the repainted pieces filled")
print(f"albedo: {int(fm.sum())} faces now on the body repainted ({int(painted.sum())} texels; {int(locks.sum())} below-the-line faces)")

# hairline: skin-coloured texels above it (the parting wedge, the temples) take the colour of the hair beside them in 3D
# Round 2 (real build: the jagged skin wedge at her left temple was still there): the line now runs on down the temples to
# brow height at the sides, and reaches round to the ears.
HAIRLINE = [(0.0, 1.798), (0.03, 1.795), (0.05, 1.782), (0.065, 1.766), (0.075, 1.752), (0.085, 1.744), (0.10, 1.738), (0.13, 1.735)]   # (|x|, y)
hairFi = np.where(hairF & (c[:, 1] > 1.70))[0]; kdH = cKDTree(c[hairFi])
nh = 0
for t in np.where(~hairF & (c[:, 1] > 1.72) & (c[:, 2] > -0.06) & (np.abs(c[:, 0]) < 0.13))[0]:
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

# skin islands inside the hair (round 2: skin-coloured slivers on the lock beside her left temple, a pale spot on the back
# of the head): skin-coloured faces on the head connected (welded) to fewer than 150 other skin faces and touching hair
# take the hair colour beside them. The face, ears and neck are one large skin piece and stay.
hd = (c[:, 1] > 1.62) & (np.abs(c[:, 0]) < 0.16)
skinF = ~hairF & hd & (lum > 100) & (r_ > g_)
fw = wid[F]                                                        # welded corners per face
from scipy.sparse.csgraph import connected_components
si = np.where(skinF)[0]
if len(si):
    rows_ = np.repeat(np.arange(len(si)), 3); vcol_ = fw[si].ravel()
    FV = coo_matrix((np.ones(len(rows_)), (rows_, vcol_)), shape=(len(si), nw)).tocsr()
    FF = (FV @ FV.T).tocsr()
    ncomp, lab_ = connected_components(FF, directed=False)
    sz = np.bincount(lab_)
    hairw = np.zeros(nw, bool); hairw[fw[hairF].ravel()] = True
    isl = si[(sz[lab_] < 150) & hairw[fw[si]].any(1)]
    ni = 0
    for t in isl:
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
        _, k = kdH.query(pts, k=6); out[yy[m], xx[m]] = col[hairFi[k]].mean(1); ni += int(m.sum())
    print(f"skin islands in the hair: {len(isl)} faces in {len(np.unique(lab_[np.isin(si, isl)]))} pieces painted hair ({ni} texels)")

# shoulder specks (round 2: ragged maroon caps and pink checks at the arm-holes): the long hair hid the original paint
# there, which has small vest-coloured specks on the bare shoulder and skin specks on the vest edge. In the shoulder band
# (y 1.36-1.56, off the neck) faces are classed skin or not by their texel colour; pieces of one class (welded) under 40
# faces with more of the other class round them take the mean colour of the 40 nearest body samples of the other class.
band = (c[:, 1] > 1.36) & (c[:, 1] < 1.56) & (np.abs(c[:, 0]) > 0.07) & (np.abs(c[:, 0]) < 0.30) & ~hairF & ~fm
cl = (lum > 110) & (r_ > g_) & (g_ > b_) & (g_ > 0.62 * r_)
nfl = 0
for cls in (True, False):
    sel_ = np.where(band & (cl == cls))[0]
    if not len(sel_): continue
    rows_ = np.repeat(np.arange(len(sel_)), 3)
    FV = coo_matrix((np.ones(len(rows_)), (rows_, fw[sel_].ravel())), shape=(len(sel_), nw)).tocsr()
    ncomp, lab_ = connected_components((FV @ FV.T).tocsr(), directed=False); sz = np.bincount(lab_)
    small = sel_[sz[lab_] < 40]
    for t in small:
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
        _, kk = kdAll.query(pts, k=40)
        other = bskin[kk] != cls                                 # the other class round it
        if other.mean() < 0.5: continue                          # only where the other class dominates
        wsel = other.astype(np.float32)
        out[yy[m], xx[m]] = (bcol[kk] * wsel[..., None]).sum(1) / np.maximum(wsel.sum(1, keepdims=True), 1)
        nfl += 1
print(f"shoulder specks: {nfl} faces recoloured to the class round them")
# the same at texel scale: in the shoulder band the skin/vest edge is a checkerboard of single texels. Skin-or-not per texel
# is opened and closed (7 x 7, the band out to the upper arms, repainted faces included) and each texel that changes class takes the blurred colour of its new class's texels.
bandimg = Image.new("L", (W, H), 0); drb = ImageDraw.Draw(bandimg)
for t in np.where((c[:, 1] > 1.30) & (c[:, 1] < 1.60) & (np.abs(c[:, 0]) > 0.07) & (np.abs(c[:, 0]) < 0.40) & ~(hairF & ~fm))[0]: drb.polygon([(U[v, 0] * W, U[v, 1] * H) for v in F[t]], fill=255)
bpx = ndimage.binary_dilation(np.asarray(bandimg) > 0, iterations=1)
o32 = out.astype(np.float32); R_, G_, B_ = o32[..., 0], o32[..., 1], o32[..., 2]
skp = (0.3 * R_ + 0.59 * G_ + 0.11 * B_ > 110) & (R_ > G_) & (G_ > B_) & (G_ > 0.62 * R_)
st = np.ones((7, 7), bool)
sm_ = ndimage.binary_closing(ndimage.binary_opening(skp, st), st)
flip_ = bpx & (sm_ != skp)
fl = 0
for cls in (True, False):
    good = bpx & (skp == cls) & (sm_ == cls)
    wsum = ndimage.gaussian_filter(good.astype(np.float32), 3)
    tgt_ = flip_ & (sm_ == cls) & (wsum > 1e-3)
    for ch in range(3):
        cs = ndimage.gaussian_filter(np.where(good, o32[..., ch], 0), 3)
        o32[..., ch][tgt_] = cs[tgt_] / wsum[tgt_]
    fl += int(tgt_.sum())
out = np.clip(o32, 0, 255).astype(out.dtype)
print(f"shoulder checks: {fl} texels set to the smoothed skin/vest class")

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
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(adst, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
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
