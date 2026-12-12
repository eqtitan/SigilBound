# arm_plates.py - arm stones repainted as plates (Obrecht, L329): Voronoi cells over the arm surface in rest-pose 3D, one torso-stone
# tone per cell with light shading noise, dark cracks where two cells meet; baked into the arm faces' texels.
# arm_plates.py ALB_IN ALB_OUT [cell_m crack_m seed ALB_ORIG] [--regions a,b] [--match] [--feather M] [--crack-rgb r,g,b] [--crack-max X]
#   (Obrecht: band-filled albedo in, ALB_ORIG = the albedo before the band fill, for its lava lines)
# Pass 2 (real build 48929082354, L329): the plates on the shoulder cap (clavicle) ended in a straight pale edge against the back.
#   --regions   which regions get plates (default "upper arm,forearm,shoulder"; pass 2: "upper arm,forearm")
#   --match     scale the plate tones to the untouched stone next to the painted area, then the whole painted area (rims and
#               cracks included) to the median tone of his shoulder and torso stone (border within ~5%)
#   --feather   blend the plates into the untouched paint over this many metres from the nearest unpainted face
#   --crack-rgb / --crack-max  crack colour and strongest crack cover (pass 1: 38,36,36 and 1.0)
#   --tone local (with --match): each plate takes the tone of the nearest untouched torso/shoulder stone (pale back, dark chest)
#   --gain lo,hi / --target-mix X / --grad X   per-plate correction limits, share of the common tone, slope inside a plate
#   --tone-from  regions the local tone is read from (default torso)
#   --feather-to  regions the feather blends toward (default shoulder,hand)
#   --rim-w / --rim-d / --crack-soft / --lava R-B,R   rim width and depth, crack edge ramp, which texels count as lava
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'models'))
import black_fill as bf
from normal_fix import region
flags = {}
argv = []
it = iter(sys.argv[1:])
for x in it:
    if x == '--match': flags['match'] = True
    elif x.startswith('--'): flags[x[2:]] = next(it)
    else: argv.append(x)
sys.argv = [sys.argv[0]] + argv
REGIONS = flags.get('regions', 'upper arm,forearm,shoulder').split(',')
FEATHER = float(flags.get('feather', 0)); CRACK_RGB = np.array([float(v) for v in flags.get('crack-rgb', '38,36,36').split(',')])
CRACK_MAX = float(flags.get('crack-max', 1.0))
GAIN_LO, GAIN_HI = (float(v) for v in flags.get('gain', '0.6,1.6').split(','))   # per-plate colour correction limits
TARGET_MIX = float(flags.get('target-mix', 0))   # share of the plates' common median in each plate's target
GRAD = float(flags.get('grad', 1.6))   # light-to-dark slope across a plate (pass 1: 1.6)
RIM_W = float(flags.get('rim-w', 0.018)); RIM_D = float(flags.get('rim-d', 0.38))      # dark rim width (m) and depth (pass 1: 0.018, 0.38)
CRACK_SOFT = float(flags.get('crack-soft', 0))    # >0: crack edge ramp as a share of its width (crisper); 0 = pass 1 ramp
LAVA_RB, LAVA_R = (float(v) for v in flags.get('lava', '22,85').split(','))   # kept lava: red-blue and red above (pass 1: 22,85)
src, out = sys.argv[1], sys.argv[2]
CELL = float(sys.argv[3]) if len(sys.argv) > 3 else 0.075; CRACK = float(sys.argv[4]) if len(sys.argv) > 4 else 0.005
rng = np.random.default_rng(int(sys.argv[5]) if len(sys.argv) > 5 else 3)
a = np.asarray(Image.open(src).convert('RGB')).astype(float); H, W = a.shape[:2]
orig = np.asarray(Image.open(sys.argv[6]).convert('RGB')).astype(float) if len(sys.argv) > 6 else a   # lava read from the unfilled map
P, UV, F, J, Wt, names = bf.load('obrecht')
reg = np.array([region(names[int(J[v, Wt[v].argmax()])]) for v in F[:, 0]])
mean = np.array([bf.sample(a.astype(int), p).max(1) for p in bf.samples(UV[F])]).mean(0)
arm = np.isin(reg, REGIONS)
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
# faces next to the painted area that stay as they are: centre within 4 cm of a painted vertex (the stones are separate
# pieces, so they share no vertices)
arm_kd = cKDTree(P[np.unique(F[arm].ravel())])
border = (~arm) & (arm_kd.query(P[F].mean(1))[0] < 0.04)
# feather only where the paint meets the same visible surface (shoulder cap, hand); the torso is a separate stone, and
# feathering toward it brought the old paint back on the inner arm as white chips and pink blotches (review 3)
FEATHER_TO = flags.get('feather-to', 'shoulder,hand').split(',')
keep_pts = P[np.unique(F[np.isin(reg, FEATHER_TO) & ~arm].ravel())]; keep_kd = cKDTree(keep_pts) if FEATHER > 0 else None
if flags.get('match'):
    lum = lambda c: c @ np.array([0.2126, 0.7152, 0.0722])
    nb = np.array([bf.sample(a.astype(int), p) for p in bf.samples(UV[F[border]])]).reshape(-1, 3)
    nb = nb[(lum(nb) > 45) & ((nb[:, 0] - nb[:, 2]) < 22)]          # stone, not crack or lava
    k = np.median(lum(nb)) / np.median(lum(tone)); tone = tone * k
    print('tone match: neighbour stone luma', round(float(np.median(lum(nb))), 1), 'scale', round(float(k), 3), 'border faces', int(border.sum()))
    # pass 2c: one tone cannot match both his pale back and his dark chest (review 2), so each plate takes the median tone of
    # the untouched torso stone nearest to it in 3D, with the per-plate variation of the torso tones kept (review 4: the
    # restored shoulder stone is darker on his back, median 66 against the back's 87, and pulled the back of the arms down)
    ref = np.isin(reg, flags.get('tone-from', 'torso').split(','))
    rc = np.array([bf.sample(a.astype(int), p) for p in bf.samples(UV[F[ref]])]).mean(0)   # per face, over its 7 samples
    rp = P[F[ref]].mean(1); keep = (lum(rc) > 40) & ((rc[:, 0] - rc[:, 2]) < 22); rc, rp = rc[keep], rp[keep]
    # review 3: the nearest stone in 3D mixed his pale back and dark chest; take the stone facing the same way as the plate
    def fnorm(ff):
        n = np.cross(P[ff[:, 1]] - P[ff[:, 0]], P[ff[:, 2]] - P[ff[:, 0]]); return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)
    rn = fnorm(F[ref])[keep]
    an = fnorm(F[arm]); ac = P[F[arm]].mean(1); _, near = cKDTree(ac).query(seeds, k=30)
    sn = an[near].mean(1); sn /= np.linalg.norm(sn, axis=1, keepdims=True) + 1e-12
    _, nn = cKDTree(rp).query(seeds, k=400)
    local = np.zeros((len(seeds), 3))
    for si in range(len(seeds)):
        cand = nn[si]; w = rn[cand] @ sn[si]; pick = cand[w > 0.5]
        if len(pick) < 20: pick = cand[np.argsort(-w)[:40]]
        local[si] = np.median(rc[pick], axis=0)
    TARGET = local.copy()
    TARGET = TARGET * (1 - TARGET_MIX) + np.median(TARGET, axis=0) * TARGET_MIX   # neighbouring plates stay close (review 5: mosaic)
    LOCAL = local * (tone / np.median(tone, axis=0))
gdir = rng.normal(size=(len(seeds), 3)); gdir /= np.linalg.norm(gdir, axis=1, keepdims=True)
LOCAL_DONE = flags.get('match') and 'local' in flags.get('tone', 'local')
if LOCAL_DONE: tone = LOCAL / 0.9   # the rim, slope and cracks darken a plate about 10%
res = a.copy(); n = 0
PID = np.full((H, W), -1, np.int32); CRK = np.zeros((H, W), bool)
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
    grad = 1 + GRAD * np.einsum('ij,ij->i', Xj - seeds[i[:, 0]], gdir[i[:, 0]])   # a light-to-dark slope across each plate
    rim = np.clip(edge / RIM_W, 0, 1)                # soft dark rim toward the plate edge
    c = c * (shade * np.clip(grad, 0.8, 1.06))[:, None] * (1 - RIM_D + RIM_D * rim[:, None])
    cw = CRACK * (0.6 + 0.9 * (0.5 + 0.5 * np.sin(X @ np.array([29.0, -17.0, 47.0]))))   # crack width varies along the line
    crack = np.clip((cw - edge) / (CRACK_SOFT * cw) + 0.5, 0, 1)[:, None] if CRACK_SOFT > 0 else np.clip(2.5 - 2 * edge / cw, 0, 1)[:, None]
    crack = crack * CRACK_MAX
    c = c * (1 - crack) + CRACK_RGB * crack
    yy, xx = ys.ravel()[ok], xs.ravel()[ok]; o = orig[yy, xx]
    lava = (((o[:, 0] - o[:, 2]) > LAVA_RB) & (o[:, 0] > LAVA_R))[:, None]           # keep the orange lava lines
    if FEATHER > 0:   # blend toward the untouched paint near the border, so no straight edge is left
        w = np.clip(keep_kd.query(X)[0] / FEATHER, 0, 1)[:, None]; w = w * w * (3 - 2 * w)
        c = c * w + a[yy, xx] * (1 - w)
    res[yy, xx] = np.where(lava, o, c); n += ok.sum()
    PID[yy, xx] = np.where(lava[:, 0], -1, i[:, 0]); CRK[yy, xx] = crack[:, 0] > 0.3
print('texels painted', n)
if flags.get('match'):   # pass 2b: the whole painted area (rims and cracks included) to the tone of his shoulder cap and back
    lum = lambda c: c @ np.array([0.2126, 0.7152, 0.0722])
    pm = np.zeros((H, W), bool)
    for t in np.where(arm)[0]:
        uv = UV[F[t]] * [W, H]; x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
        pm[max(y0, 0):min(y1, H), max(x0, 0):min(x1, W)] |= np.abs(res[max(y0, 0):min(y1, H), max(x0, 0):min(x1, W)] - a[max(y0, 0):min(y1, H), max(x0, 0):min(x1, W)]).sum(-1) > 0
    lava_m = ((orig[..., 0] - orig[..., 2]) > LAVA_RB) & (orig[..., 0] > LAVA_R)
    ref = np.isin(reg, ['shoulder', 'torso'])
    rs = np.array([bf.sample(a.astype(int), p) for p in bf.samples(UV[F[ref]])]).reshape(-1, 3)
    rs = rs[(lum(rs) > 45) & ((rs[:, 0] - rs[:, 2]) < 22)]
    sel = pm & ~lava_m
    k = np.median(lum(rs)) / np.median(lum(res[sel]))
    if not LOCAL_DONE:
        res[sel] = res[sel] * k
        print('tone to cap and back: target luma', round(float(np.median(lum(rs))), 1), 'scale', round(float(k), 3))
if flags.get('match') and LOCAL_DONE:   # each plate's stone (cracks left out) to its target colour, channel by channel
    body = (PID >= 0) & ~CRK
    for si in range(len(seeds)):
        m = body & (PID == si)
        if m.sum() < 30: continue
        g = TARGET[si] / np.maximum(res[m].mean(0), 1)
        mm = PID == si; res[mm] = res[mm] * np.clip(g, GAIN_LO, GAIN_HI)
    print('per-plate colour to the stone facing the same way: plates', len(seeds))
Image.fromarray(np.clip(res, 0, 255).astype(np.uint8)).save(out, quality=95)
