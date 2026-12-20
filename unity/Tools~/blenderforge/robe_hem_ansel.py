"""Ansel v2.1 robe hem and crown tuft repaint (regen-a, 2026-12-19). Albedo only; geometry, UVs, weights untouched.

Real build run 50564851276: (1) under his robe's side slits the bake left a sawtooth of red robe paint and dark trouser paint
on the fused skirt/leg surface (it reads as torn cloth), and red robe paint on the thighs that the robe covers in the bind
pose shows as red drips once the legs step out; (2) the crown tonsure tuft (his card has one) was a hard-edged near-black
oval (49,28,20), which reads as a hole in the scalp.

  hem:  texels of the hip band (y 0.4-0.85, |x| > 0.06) are mapped to bind 3D points. In 1.5-2 cm x/z columns that hold
        both robe red and trouser dark, the hem height is the split that best puts red above and dark below; heights are
        smoothed over x/z (gaussian) and texels on the wrong side within BAND are repainted from the 8 nearest texels of the
        right class (local shading kept). Three passes (cell, sigma, band): (0.015, 0.04, 0.10), (0.015, 0.04, 0.12),
        (0.02, 0.05, 0.25).
  legs: faces facing out from their thigh axis (dot > 0.3) whose normal ray meets other mesh 1.2-12 cm out (covered by the
        robe in the bind pose) have their red texels repainted trouser dark.
  tuft: crown texels (y > 1.79) inside an ellipse fitted to the old dark oval (x 0.85 radius scale) are repainted as brown
        hair (80,53,36) with front-to-back strands, a soft sheen and a ragged 0.35-wide feather into the surrounding skin.

    py robe_hem_ansel.py HERO.glb ALBEDO_IN ALBEDO_OUT [--tuft-scale 0.95] [--debug DBG.jpg]
Run on the GLB after robe_curls_ansel.py ... robe_spikes_tris.txt (the hem is found on the flattened bind positions)."""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from PIL import Image
from scipy.spatial import cKDTree

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("alb"); ap.add_argument("out")
ap.add_argument("--tuft-scale", type=float, default=0.95); ap.add_argument("--debug")
a = ap.parse_args()
j, b = g.load(a.glb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
F = g.acc(j, b, p["indices"]).reshape(-1, 3).astype(np.int64); P = g.acc(j, b, A["POSITION"]).astype(float)
UV = g.acc(j, b, A["TEXCOORD_0"]).astype(float)
im = np.asarray(Image.open(a.alb).convert("RGB")).astype(float); H, W = im.shape[:2]
cen = P[F].mean(1)

def texels(sel):
    """bind 3D point of every texel covered by the faces in sel (first face wins at seams)"""
    IX, IY, POS, FI = [], [], [], []
    for t in sel:
        uv = UV[F[t]] * [W, H] - 0.5
        x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); xs = xs.ravel(); ys = ys.ravel()
        q0, q1, q2 = uv; den = (q1[1] - q2[1]) * (q0[0] - q2[0]) + (q2[0] - q1[0]) * (q0[1] - q2[1])
        if abs(den) < 1e-9: continue
        l1 = ((q1[1] - q2[1]) * (xs - q2[0]) + (q2[0] - q1[0]) * (ys - q2[1])) / den
        l2 = ((q2[1] - q0[1]) * (xs - q2[0]) + (q0[0] - q2[0]) * (ys - q2[1])) / den; l3 = 1 - l1 - l2
        m = (l1 >= -0.02) & (l2 >= -0.02) & (l3 >= -0.02) & (xs >= 0) & (ys >= 0) & (xs < W) & (ys < H)
        if not m.any(): continue
        IX.append(xs[m]); IY.append(ys[m]); FI.append(np.full(m.sum(), t))
        POS.append(l1[m, None] * P[F[t, 0]] + l2[m, None] * P[F[t, 1]] + l3[m, None] * P[F[t, 2]])
    ix, iy, pos, fi = np.concatenate(IX), np.concatenate(IY), np.concatenate(POS), np.concatenate(FI)
    _, first = np.unique(iy * 100000 + ix, return_index=True)
    return ix[first], iy[first], pos[first], fi[first]

def classes(c):
    r, gg, bb = c.T; lum = 0.3 * r + 0.59 * gg + 0.11 * bb
    red = (r > 1.7 * gg) & (r > 60); dark = (lum < 55) & ~red
    return np.where(red, 1, np.where(dark, -1, 0))

# ---- hem ----
hsel = np.where((cen[:, 1] > 0.3) & (cen[:, 1] < 0.95) & (np.abs(cen[:, 0]) > 0.04) & (np.abs(cen[:, 0]) < 0.5))[0]
ix, iy, pos, face = texels(hsel)
band = (pos[:, 1] > 0.4) & (pos[:, 1] < 0.85) & (np.abs(pos[:, 0]) > 0.06)
dbg = []
for CELL, SIG, BAND in ((0.015, 0.04, 0.10), (0.015, 0.04, 0.12), (0.02, 0.05, 0.25)):
    c = im[iy, ix]; cls = classes(c)
    cx = np.floor(pos[:, 0] / CELL).astype(int); cz = np.floor(pos[:, 2] / CELL).astype(int)
    cells = {}
    for i in np.where(band & (cls != 0))[0]: cells.setdefault((cx[i], cz[i]), []).append(i)
    Bk, Bv = [], []
    for k, idx in cells.items():
        idx = np.array(idx); y = pos[idx, 1]; cl = cls[idx]
        if (cl == 1).sum() < 6 or (cl == -1).sum() < 6: continue
        best = min((((cl == 1) & (y < t)).sum() + ((cl == -1) & (y >= t)).sum(), t) for t in np.linspace(y.min(), y.max(), 60))
        if best[0] > 0.45 * len(idx): continue
        Bk.append(k); Bv.append(best[1])
    ks = np.array(Bk, float) * CELL + CELL / 2; bv = np.array(Bv); tree = cKDTree(ks)
    sel = np.where(band & (cls != 0))[0]; q = np.stack([pos[sel, 0], pos[sel, 2]], 1)
    hb = np.full(len(sel), np.nan)
    for n, lst in enumerate(tree.query_ball_point(q, 2 * SIG)):
        if len(lst) < 3: continue
        dd = np.linalg.norm(ks[lst] - q[n], axis=1); w = np.exp(-0.5 * (dd / SIG) ** 2); hb[n] = (w * bv[lst]).sum() / w.sum()
    ok = ~np.isnan(hb); s = pos[sel, 1] - hb
    flip_r = ok & (cls[sel] == -1) & (s > 0) & (s < BAND); flip_d = ok & (cls[sel] == 1) & (s < 0) & (s > -BAND)
    res = im.copy()
    for flips, want in ((flip_r, 1), (flip_d, -1)):
        good = sel[ok & (cls[sel] == want) & (np.abs(s) > 0.01) & ((s > 0) if want == 1 else (s < 0))]
        _, nn = cKDTree(pos[good]).query(pos[sel[flips]], k=8)
        res[iy[sel[flips]], ix[sel[flips]]] = c[good][nn].mean(1)
    im = res; dbg += [sel[flip_r], sel[flip_d]]
    print("[hem] cell %.3f sigma %.2f band %.2f: %d hem columns, %d texels to robe red, %d to trouser dark" % (CELL, SIG, BAND, len(Bk), flip_r.sum(), flip_d.sum()))

# ---- legs under the robe ----
sk = j["skins"][0]; ibm = g.acc(j, b, sk["inverseBindMatrices"]).reshape(-1, 4, 4)
BN = {j["nodes"][ni]["name"]: np.linalg.inv(ibm[k].T)[:3, 3] for k, ni in enumerate(sk["joints"])}
fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); fu = fn / (np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15)
pool = np.nonzero((cen[:, 1] > 0.3) & (cen[:, 1] < 1.2))[0]; T = P[F[pool]]; e1 = T[:, 1] - T[:, 0]; e2 = T[:, 2] - T[:, 0]
def first_hit(o, d):
    h = np.cross(d, e2); aa = (e1 * h).sum(1); okk = np.abs(aa) > 1e-12; f = 1 / np.where(okk, aa, 1); s_ = o - T[:, 0]
    u = f * (s_ * h).sum(1); q_ = np.cross(s_, e1); v = f * (q_ @ d); t = f * (e2 * q_).sum(1)
    return np.where(okk & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-4), t, np.inf).min()
leg = []
for t in np.nonzero((cen[:, 1] > 0.42) & (cen[:, 1] < 0.88) & (np.abs(cen[:, 0]) > 0.04) & (np.abs(cen[:, 0]) < 0.3))[0]:
    side = "l" if cen[t, 0] > 0 else "r"; a0, a1 = BN["thigh_" + side], BN["calf_" + side]; ab = a1 - a0
    foot = a0 + np.clip((cen[t] - a0) @ ab / (ab @ ab), 0, 1) * ab; rad = cen[t] - foot; rad[1] = 0; rad /= np.linalg.norm(rad) + 1e-9
    if fu[t] @ rad < 0.3: continue
    if 0.012 < first_hit(cen[t] + fu[t] * 1e-4, fu[t]) < 0.12: leg.append(t)
c = im[iy, ix]; r_, g_, _ = c.T; lum = c @ [0.3, 0.59, 0.11]
redl = (r_ > 1.6 * g_) & (r_ > 40); darkl = (lum < 55) & ~redl
inleg = np.isin(face, leg); flip = inleg & redl; good = darkl & ~inleg & (pos[:, 1] < 0.9)
_, nn = cKDTree(pos[good]).query(pos[flip], k=8); im[iy[flip], ix[flip]] = c[good][nn].mean(1); dbg.append(flip.nonzero()[0])
print("[hem] %d leg faces under the robe, %d red texels to trouser dark" % (len(leg), flip.sum()))

# ---- crown tuft ----
tsel = np.where((cen[:, 1] > 1.74) & (np.abs(cen[:, 0]) < 0.12) & (cen[:, 2] > -0.15) & (cen[:, 2] < 0.15))[0]
tx, ty, tp, _ = texels(tsel); c = im[ty, tx]; lum = c @ [0.3, 0.59, 0.11]; top = tp[:, 1] > 1.79; dk = top & (lum < 80)
ox, oz = np.median(tp[dk, 0]), (tp[dk, 2].min() + tp[dk, 2].max()) / 2
rx = (tp[dk, 0].max() - tp[dk, 0].min()) / 2 * a.tuft_scale; rz = (tp[dk, 2].max() - tp[dk, 2].min()) / 2 * a.tuft_scale
e = np.sqrt(((tp[:, 0] - ox) / rx) ** 2 + ((tp[:, 2] - oz) / rz) ** 2)
skin = top & (e > 1.7) & (lum > 95)
_, nn = cKDTree(tp[skin]).query(tp, k=10); skinc = c[skin][nn].mean(1)
rng = np.random.default_rng(7); ph = rng.uniform(0, 2 * np.pi, 6); fr = np.array([1400, 2300, 3700, 900, 5100, 2900.])
strands = sum(np.sin(tp[:, 0] * fr[k] + tp[:, 2] * fr[k] * 0.08 + ph[k]) for k in range(6)) / 6
sheen = np.exp(-(((tp[:, 0] - ox) / (rx * 0.5)) ** 2 + ((tp[:, 2] - (oz + rz * 0.15)) / (rz * 0.6)) ** 2))
hair = np.array([80., 53., 36.])[None] * (0.92 + 0.28 * strands[:, None] + 0.25 * sheen[:, None])
al = np.clip((1.0 + 0.12 * strands - e) / 0.35 + 0.5, 0, 1) ** 1.3
reg = top & (e < 1.8)
im[ty[reg], tx[reg]] = hair[reg] * al[reg, None] + skinc[reg] * (1 - al[reg, None])
print("[tuft] centre x %.3f z %.3f radii %.3f %.3f; %d texels, %d hair core" % (ox, oz, rx, rz, reg.sum(), (al[reg] > 0.9).sum()))

Image.fromarray(im.clip(0, 255).astype(np.uint8)).save(a.out, quality=88, comment=b"sb-tex-v1")
if a.debug:
    d_ = im.copy()
    for k, sel in enumerate(dbg): d_[iy[sel], ix[sel]] = [0, 255, 0] if k % 2 == 0 else [0, 80, 255]
    Image.fromarray(d_.clip(0, 255).astype(np.uint8)).save(a.debug, quality=95)
