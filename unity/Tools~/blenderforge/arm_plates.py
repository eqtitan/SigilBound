# arm_plates.py - arm stones repainted as plates (Obrecht, L271): Voronoi cells over the arm surface in rest-pose 3D, one torso-stone
# tone per cell with light shading noise, dark cracks where two cells meet; baked into the arm faces' texels.
# arm_plates.py ALB_IN ALB_OUT [cell_m crack_m seed ALB_ORIG]  (Obrecht: band-filled albedo in, 0.22 0.004 3, ALB_ORIG = the albedo before the band fill, for its lava lines)
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'models'))
import black_fill as bf
from normal_fix import region
src, out = sys.argv[1], sys.argv[2]
CELL = float(sys.argv[3]) if len(sys.argv) > 3 else 0.075; CRACK = float(sys.argv[4]) if len(sys.argv) > 4 else 0.005
rng = np.random.default_rng(int(sys.argv[5]) if len(sys.argv) > 5 else 3)
a = np.asarray(Image.open(src).convert('RGB')).astype(float); H, W = a.shape[:2]
orig = np.asarray(Image.open(sys.argv[6]).convert('RGB')).astype(float) if len(sys.argv) > 6 else a   # lava read from the unfilled map
P, UV, F, J, Wt, names = bf.load('obrecht')
reg = np.array([region(names[int(J[v, Wt[v].argmax()])]) for v in F[:, 0]])
mean = np.array([bf.sample(a.astype(int), p).max(1) for p in bf.samples(UV[F])]).mean(0)
arm = np.isin(reg, ['upper arm', 'forearm', 'shoulder'])
# torso stone tones: per-face mean colour of bright grey torso faces
tor = (reg == 'torso') & (mean > 80)
tf = np.array([bf.sample(a.astype(int), p) for p in bf.samples(UV[F[tor]])]).mean(0)
tf = tf[(tf.max(1) - tf.min(1)) < 25]
print('torso tones', tf.mean(0).round(), tf.std(0).round(), len(tf))
# seeds: greedy spacing over arm vertices
av = np.unique(F[arm].ravel()); pts = P[av][rng.permutation(len(av))]
seeds = []
tree = None
for p in pts:
    if not seeds or np.min(np.linalg.norm(np.array(seeds) - p, axis=1)) > CELL: seeds.append(p)
seeds = np.array(seeds); kd = cKDTree(seeds); print('plates', len(seeds))
tone = tf[rng.integers(len(tf), size=len(seeds))] * 0.93
gdir = rng.normal(size=(len(seeds), 3)); gdir /= np.linalg.norm(gdir, axis=1, keepdims=True)
res = a.copy(); n = 0
for t in np.where(arm)[0]:
    uv = UV[F[t]] * [W, H]; x0, y0 = np.floor(uv.min(0)).astype(int) - 1; x1, y1 = np.ceil(uv.max(0)).astype(int) + 1
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W)), np.arange(max(y0, 0), min(y1, H)))
    q = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], 1)
    T = np.array([[uv[0, 0] - uv[2, 0], uv[1, 0] - uv[2, 0]], [uv[0, 1] - uv[2, 1], uv[1, 1] - uv[2, 1]]])
    if abs(np.linalg.det(T)) < 1e-9: continue
    l = np.linalg.solve(T, (q - uv[2]).T).T; b = np.c_[l, 1 - l.sum(1)]
    ok = (b > -0.6 / max(1, np.abs(T).max())).all(1)   # a texel past the edge so filtering sees the same plate
    if not ok.any(): continue
    X = b[ok] @ P[F[t]]
    Xj = X + 0.012 * np.sin(X[:, [1, 2, 0]] * 61.0 + 1.3) + 0.006 * np.sin(X[:, [2, 0, 1]] * 143.0)   # wobbly crack lines
    d, i = kd.query(Xj, k=2)
    edge = (d[:, 1] - d[:, 0]) / 2
    c = tone[i[:, 0]].copy()
    shade = 1 + 0.035 * np.sin(X @ np.array([37.0, 23.0, 31.0]) + i[:, 0]) * np.cos(X @ np.array([-19.0, 41.0, 13.0]))
    grad = 1 + 1.6 * np.einsum('ij,ij->i', Xj - seeds[i[:, 0]], gdir[i[:, 0]])   # a light-to-dark slope across each plate
    rim = np.clip(edge / 0.018, 0, 1)                # soft dark rim toward the plate edge
    c = c * (shade * np.clip(grad, 0.8, 1.06))[:, None] * (0.62 + 0.38 * rim[:, None])
    cw = CRACK * (0.6 + 0.9 * (0.5 + 0.5 * np.sin(X @ np.array([29.0, -17.0, 47.0]))))   # crack width varies along the line
    crack = np.clip(2.5 - 2 * edge / cw, 0, 1)[:, None]
    c = c * (1 - crack) + np.array([38, 36, 36]) * crack
    yy, xx = ys.ravel()[ok], xs.ravel()[ok]; o = orig[yy, xx]
    lava = (((o[:, 0] - o[:, 2]) > 22) & (o[:, 0] > 85))[:, None]           # keep the orange lava lines
    res[yy, xx] = np.where(lava, o, c); n += ok.sum()
print('texels painted', n)
Image.fromarray(np.clip(res, 0, 255).astype(np.uint8)).save(out, quality=95)
