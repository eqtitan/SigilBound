# cap_restore.py - put a region's earlier paint back and fade the neighbouring region into it (Obrecht pass 2, L329).
# Real build 48929082354: arm_plates.py ran its plates onto the shoulder cap (clavicle faces), which read as a flat pale
# straight-edged slab in every back clip. Six offline rounds of repainting the arms (smaller cells, thin cracks, local tones)
# never passed review (6/10 each: the arms read as a different stone). The change that did is this minimal one: keep the
# pass-1 arm plates, put the cap's pre-plate paint back, and fade the cap from the upper-arm plates over its first few cm.
#   python cap_restore.py HERO ALB_NOW ALB_CAP OUT [--region shoulder] [--fade "upper arm"] [--feather 0.05]
#     ALB_NOW  the shipped albedo (pass 1, plates everywhere)
#     ALB_CAP  an albedo with the wanted cap paint (Obrecht: the band-filled albedo after black_fill --dark 55 --regions shoulder)
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'models'))
import black_fill as bf
from normal_fix import region

args = sys.argv[1:]
def opt(k, d):
    if k in args: i = args.index(k); v = args[i + 1]; del args[i:i + 2]; return v
    return d
REGION = opt('--region', 'shoulder'); FADE = opt('--fade', 'upper arm').split(','); FEATHER = float(opt('--feather', '0.05'))
hero, a_now, a_cap, out = args[:4]
P, UV, F, J, Wt, names = bf.load(hero)
reg = np.array([region(names[int(J[v, Wt[v].argmax()])]) for v in F[:, 0]])
now = np.asarray(Image.open(a_now).convert('RGB')).astype(float)
cap = np.asarray(Image.open(a_cap).convert('RGB').resize((now.shape[1], now.shape[0]))).astype(float)
H, W = now.shape[:2]; res = now.copy()
kd = cKDTree(P[np.unique(F[reg == REGION].ravel())])


def texels(t, margin=0.6):
    uv = UV[F[t]] * [W, H]; x0, y0 = np.floor(uv.min(0)).astype(int) - 1; x1, y1 = np.ceil(uv.max(0)).astype(int) + 1
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W)), np.arange(max(y0, 0), min(y1, H)))
    q = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], 1)
    T = np.array([[uv[0, 0] - uv[2, 0], uv[1, 0] - uv[2, 0]], [uv[0, 1] - uv[2, 1], uv[1, 1] - uv[2, 1]]])
    if abs(np.linalg.det(T)) < 1e-9: return None
    l = np.linalg.solve(T, (q - uv[2]).T).T; b = np.c_[l, 1 - l.sum(1)]
    ok = (b > -margin / max(1, np.abs(T).max())).all(1)   # a texel past the edge so filtering sees the same paint
    return ys.ravel()[ok], xs.ravel()[ok], b[ok]


# review 7: (a) fading the arm toward the CAP map blended in that map's old dark arm bands (a dark smudge), so the fade now runs
# on the cap side, from the arm plates into the restored cap; (b) the texel margin bled into neighbouring UV islands (forearm,
# thigh), so only texels whose own face is a cap face, or texels no face owns, are written
own = np.full((H, W), -1, np.int64)
for t in range(len(F)):
    r = texels(t, 0.0)
    if r is not None: own[r[0], r[1]] = t
arm_kd = cKDTree(P[np.unique(F[np.isin(reg, FADE)].ravel())])
n1 = n2 = 0
for t in np.where(reg == REGION)[0]:
    r = texels(t)
    if r is None: continue
    yy, xx, b = r; o = own[yy, xx]; ok = (o == t) | (o < 0) | (reg[np.maximum(o, 0)] == REGION)
    yy, xx, b = yy[ok], xx[ok], b[ok]
    w = np.clip(arm_kd.query(b @ P[F[t]])[0] / FEATHER, 0, 1); w = (w * w * (3 - 2 * w))[:, None]   # 0 at the arm, 1 inside the cap
    res[yy, xx] = now[yy, xx] * (1 - w) + cap[yy, xx] * w; n1 += len(yy); n2 += int((w[:, 0] < 1).sum())
print(f'[cap_restore] {hero}: {n1} {REGION} texels restored, {n2} of them faded from the {",".join(FADE)} plates over {FEATHER} m')
Image.fromarray(res.clip(0, 255).astype(np.uint8)).save(out, quality=95)
