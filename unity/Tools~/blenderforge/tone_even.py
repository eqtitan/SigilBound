# tone_even.py - even out the tone steps between texture chips in one area, keeping each chip's own detail (L333).
# Image-to-3D atlases cut a surface into many UV chips; where neighbouring chips carry different tones the seam reads as a
# straight-edged patch in game (Obrecht, Interact back 2-3, real build 49147488201: a flat slab on the raised upper arm by
# the shoulder cap). Each chip's mean colour is moved toward the 3D-smoothed colour of the surface around it; the gain is
# set per vertex and interpolated across each texel, so the cracks and grain inside a chip stay and only the steps go.
#   python tone_even.py HERO ALB_IN ALB_OUT --regions "upper arm,shoulder" [--near "shoulder:upper arm" --within 0.12]
#                       [--radius 0.05] [--gain 0.7,1.4]
#   --near A:B --within D  only faces of region A within D metres of region B (and of B within D of A) are evened
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'models'))
import black_fill as bf
from normal_fix import region

args = sys.argv[1:]
def opt(k, d):
    if k in args: i = args.index(k); v = args[i + 1]; del args[i:i + 2]; return v
    return d
REG = opt('--regions', 'upper arm,shoulder').split(','); NEAR = opt('--near', ''); WITHIN = float(opt('--within', '0.12'))
RADIUS = float(opt('--radius', '0.05')); GLO, GHI = (float(x) for x in opt('--gain', '0.7,1.4').split(','))
hero, a_in, a_out = args[:3]
P, UV, F, J, Wt, names = bf.load(hero)
reg = np.array([region(names[int(J[v, Wt[v].argmax()])]) for v in F[:, 0]])
alb = np.asarray(Image.open(a_in).convert('RGB')).astype(float); H, W = alb.shape[:2]
sel = np.isin(reg, REG)
if NEAR:
    ra, rb = NEAR.split(':'); C = P[F].mean(1)
    da = cKDTree(C[reg == rb]).query(C)[0]; db = cKDTree(C[reg == ra]).query(C)[0]
    sel &= ((reg == ra) & (da < WITHIN)) | ((reg == rb) & (db < WITHIN))
fi = np.where(sel)[0]
# face mean colours (texel samples) and UV chips (faces sharing a UV vertex index)
fc = np.array([bf.sample(alb.astype(int), p) for p in bf.samples(UV[F[fi]])]).mean(0).astype(float)
nv = len(P); rows = np.repeat(np.arange(len(fi)), 3); cols = F[fi].ravel()
A = coo_matrix((np.ones(len(rows)), (rows, cols + len(fi))), shape=(len(fi) + nv, len(fi) + nv))
_, lab = connected_components(A + A.T, directed=False); chip = lab[:len(fi)]
area = np.linalg.norm(np.cross(P[F[fi, 1]] - P[F[fi, 0]], P[F[fi, 2]] - P[F[fi, 0]]), axis=1) * 0.5 + 1e-9
cm = {}
for c in np.unique(chip):
    m = chip == c; cm[c] = (fc[m] * area[m, None]).sum(0) / area[m].sum()
# the smoothed surface colour around each vertex of these faces (area-weighted, Gaussian over RADIUS)
cen = P[F[fi]].mean(1); kd = cKDTree(cen)
vs = np.unique(F[fi].ravel()); gain = {}
for v in vs:
    idx = kd.query_ball_point(P[v], 2 * RADIUS)
    if not idx: continue
    idx = np.array(idx); w = area[idx] * np.exp(-0.5 * (np.linalg.norm(cen[idx] - P[v], axis=1) / RADIUS) ** 2)
    gain[v] = (fc[idx] * w[:, None]).sum(0) / w.sum()
res = alb.copy(); n = 0
for k, t in enumerate(fi):
    uv = UV[F[t]] * [W, H]; x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1 + 1, W)), np.arange(max(y0, 0), min(y1 + 1, H)))
    q = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], 1)
    T = np.array([[uv[0, 0] - uv[2, 0], uv[1, 0] - uv[2, 0]], [uv[0, 1] - uv[2, 1], uv[1, 1] - uv[2, 1]]])
    if abs(np.linalg.det(T)) < 1e-9: continue
    l = np.linalg.solve(T, (q - uv[2]).T).T; b = np.c_[l, 1 - l.sum(1)]; ok = (b > -0.02).all(1)
    g = np.stack([np.clip(gain.get(v, cm[chip[k]]) / np.maximum(cm[chip[k]], 1), GLO, GHI) for v in F[t]])   # 3 x rgb
    yy, xx = ys.ravel()[ok], xs.ravel()[ok]; res[yy, xx] = alb[yy, xx] * (b[ok] @ g); n += ok.sum()
print(f'[tone_even] {hero}: {len(fi)} faces in {len(cm)} chips evened, {n} texels')
Image.fromarray(res.clip(0, 255).astype(np.uint8)).save(a_out, quality=95)
