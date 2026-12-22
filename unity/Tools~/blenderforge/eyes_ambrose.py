"""eyes_ambrose.py HERO.glb ALBEDO_IN ALBEDO_OUT [--debug DBG.png]  - Ambrose's eyes read under his brow (2026-12-20).

Real-build head close-ups (runs 50595230408 / 50595134761) showed his eyes lost in shadow: TRELLIS painted each eye as a
black slit fused with the brow shadow into one slanted dark band, with no white or iris, and at ~14 px2/cm2 (about 40
texels an eye) there was nothing to repaint. His card has stern, narrowed eyes with visible whites and dark irises.

Run first (models/), each eye area its own place at ~135 px2/cm2:
  node uv_grow.mjs ambrose G1 --seed -0.035,1.723,0.10 --box -0.072,-0.008,1.700,1.745,0.04,0.2 --match -0.035,1.723,0.10 --gain 3
  node uv_grow.mjs ambrose G2 --in G1 --seed 0.035,1.723,0.10 --box 0.008,0.072,1.700,1.745,0.04,0.2 --match 0.035,1.723,0.10 --gain 3
Then this paints, per texel of the head-front faces, by its bind-pose (x, y) (both eyes the same, mirrored in x):
  - an almond from the inner corner CI to the outer corner CO (slanting down to the nose, the card's stern look), opening
    HM at the middle: off-white sclera (darker under the upper lid), a dark brown iris (radius RI) with a darker rim and a
    pupil, a small catch-light;
  - a dark upper lash line and a soft lower lid;
  - the brow-shadow band above and the slit's dark spill below are lifted toward skin (LIFT_UP / LIFT_DN x skin), so the
    brow still shades the eye but the eye itself reads.
Mesh and UVs are read only. The output is a PNG/JPEG at the input size (encode for shipping with the sb-tex-v1 mark).
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
import glb_io as G

CI, CO = np.array([0.019, 1.7188]), np.array([0.057, 1.7292])     # inner / outer corner, |x| and y (bind metres)
HM, ARCH = 0.0023, 0.0006          # half-opening at the middle; centre-line arch
RI, RP, TI = 0.0052, 0.0019, 0.52  # iris radius, pupil radius, iris position along the eye (0 inner .. 1 outer)
LASH, LOWER = 0.0011, 0.0007       # lash-line and lower-lid widths
UP_REACH, DN_REACH = 0.011, 0.006  # how far above / below the eye the shadow is lifted
LIFT_UP, LIFT_DN = 0.50, 0.70      # lifted darks reach this share of the skin brightness
BOX = (0.006, 0.08, 1.695, 1.75, 0.03, 0.25)

args = sys.argv[1:]; dbg = None
if "--debug" in args: i = args.index("--debug"); dbg = args[i + 1]; del args[i:i + 2]
glb, src, dst = args
j, b = G.load(glb); p = j["meshes"][0]["primitives"][0]
F = G.acc(j, b, p["indices"]).reshape(-1, 3).astype(int); P = G.acc(j, b, p["attributes"]["POSITION"]).astype(float)
U = G.acc(j, b, p["attributes"]["TEXCOORD_0"]).astype(float)
alb = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); H, W = alb.shape[:2]
cen = P[F].mean(1)
sel = np.where((np.abs(cen[:, 0]) > BOX[0]) & (np.abs(cen[:, 0]) < BOX[1]) & (cen[:, 1] > BOX[2]) & (cen[:, 1] < BOX[3]) & (cen[:, 2] > BOX[4]))[0]
YS, XS, POS = [], [], []
for t in sel:
    q = P[F[t]]
    if np.cross(q[1] - q[0], q[2] - q[0])[2] <= 0: continue         # front-facing only
    uv = U[F[t]] * [W, H] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W - 1) + 1), np.arange(max(y0, 0), min(y1, H - 1) + 1)); xs = xs.ravel(); ys = ys.ravel()
    a, bq, c = uv; den = (bq[1] - c[1]) * (a[0] - c[0]) + (c[0] - bq[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: continue
    l1 = ((bq[1] - c[1]) * (xs - c[0]) + (c[0] - bq[0]) * (ys - c[1])) / den
    l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.05) & (l2 >= -0.05) & (l3 >= -0.05)
    YS.append(ys[m]); XS.append(xs[m]); POS.append(np.c_[l1[m], l2[m], l3[m]] @ q)
ys, xs, pos = np.concatenate(YS), np.concatenate(XS), np.concatenate(POS)
key = ys * W + xs; _, first = np.unique(key, return_index=True); ys, xs, pos = ys[first], xs[first], pos[first]
col = alb[ys, xs]; lum = col @ np.array([0.2126, 0.7152, 0.0722], np.float32)
skin = np.median(col[lum > np.percentile(lum, 60)], 0); sl = float(skin @ [0.2126, 0.7152, 0.0722])
print(f"{len(ys)} texels on {len(sel)} faces; skin {skin.round(0)} (lum {sl:.0f})")

ax = CO - CI; L = np.linalg.norm(ax); ax /= L; nrm = np.array([-ax[1], ax[0]])
if nrm[1] < 0: nrm = -nrm
q2 = np.c_[np.abs(pos[:, 0]), pos[:, 1]] - CI
tt = q2 @ ax / L; dd = q2 @ nrm
arch = ARCH * np.sin(np.pi * np.clip(tt, 0, 1))
hh = HM * np.sin(np.pi * np.clip(tt, 0, 1)) ** 0.75
rel = dd - arch
inside = (tt > 0) & (tt < 1) & (np.abs(rel) < hh)
new = col.copy()
smooth = lambda e0, e1, v: np.clip((v - e0) / np.where(e1 - e0 == 0, 1e-9, e1 - e0), 0, 1)

# lift the brow-shadow band above and the dark spill below (outside the almond and its lines), feathered at every edge
hue = skin / max(sl, 1)
for lift, reach, base, sgn in ((LIFT_UP, UP_REACH, hh + LASH, 1), (LIFT_DN, DN_REACH, -(hh + LOWER), -1)):
    off = (rel - base) * sgn                                       # distance away from the eye, >0 on this side
    far = off / reach
    w = smooth(1.0, 0.6, far) * smooth(0, 0.08, far) * smooth(-0.3, -0.05, tt) * smooth(1.3, 1.05, tt)
    tgt_l = sl * lift
    k = (w > 0) & (lum < tgt_l)
    lifted = 0.5 * col[k] * (tgt_l / np.maximum(lum[k], 1))[:, None] + 0.5 * hue * tgt_l
    new[k] = col[k] + w[k][:, None] * (lifted - col[k])
up = dn = np.zeros(len(tt), bool)

# lash line and lower lid
lash = (tt > -0.04) & (tt < 1.04) & (rel >= hh - 0.0002) & (rel < hh + LASH)
new[lash] = np.array([46, 30, 28]) * (0.85 + 0.3 * smooth(hh[lash] + LASH, hh[lash], rel[lash]))[:, None] ** 0
lower = (tt > 0.02) & (tt < 0.98) & (rel <= -hh + 0.0002) & (rel > -hh - LOWER)
new[lower] = (0.5 * skin + 0.5 * skin.mean()) * 0.62

# the eye: sclera, iris, pupil, catch-light
sclera = np.array([200, 186, 178], np.float32)
shade = 0.62 + 0.38 * smooth(hh * 0.9, -hh * 0.2, rel)              # darker under the upper lid
ic = np.array([TI, 0.0]); di = np.hypot((tt - TI) * L, rel + 0.0003)
e = inside
new[e] = sclera * shade[e][:, None]
corner = e & ((tt < 0.12) | (tt > 0.9)); new[corner] = 0.55 * new[corner] + 0.45 * (0.4 * skin + 0.6 * skin.mean()) * 0.72      # soft corners
iris = e & (di < RI)
irc = np.array([74, 47, 33], np.float32) * (0.75 + 0.35 * smooth(RI, RI * 0.4, di[iris]))[:, None]
new[iris] = irc * (0.7 + 0.3 * shade[iris])[:, None]
new[e & (di < RP)] = np.array([16, 11, 9])
cl = e & (np.hypot((tt - TI) * L + 0.0016, rel + 0.0003 - 0.0012) < 0.0007)
new[cl] = np.array([228, 222, 214])

out = alb.copy(); out[ys, xs] = new
print(f"eye {e.sum()} texels (iris {iris.sum()}), lash {lash.sum()}, lower lid {lower.sum()}, lifted {int((up | dn).sum())}")
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(dst, quality=95)
if dbg:
    d = out.copy(); d[ys[e], xs[e]] = [0, 255, 0]; d[ys[lash], xs[lash]] = [255, 0, 255]
    Image.fromarray(d.clip(0, 255).astype(np.uint8)).save(dbg)
