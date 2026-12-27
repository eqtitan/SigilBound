"""What hangs on Gloam: the tunic's front panel with its monogram and dedication, the back panel, the side skirts, the strap across his
chest, the key ring, Wisp and the R.I.P. heel. The panels are laid over the second sculpt in his prowl; the pictures come from his old sheet.
parts(old, tex) -> list of (V, F, uv in sheet pixels, weights {bone: array}); sheet(tex) -> pictures to paste, {(x, y): image}"""
import numpy as np, gloam_body as B
from gloam_shapes import A, ss, bump, noise, fbm, path
from PIL import Image
S = 2048; FRONT = (0, 1500, 1024, 522); WISP = (1032, 1500, 502, 502); BACK = (1542, 1500, 500, 240); SIDE = (1542, 1744, 500, 224); HEEL = (1542, 1972, 158, 72); SW = {"silver": (1704, 1972, 48, 48), "bronze": (1756, 1972, 48, 48), "iron": (1808, 1972, 48, 48), "lining": (1860, 1972, 90, 72), "strap": (1954, 1972, 88, 72)}
OLD_WISP = (1546, 0, 502, 502); OLD_SW = {"silver": (1840, 520), "bronze": (1910, 520), "iron": (1980, 520)}


def dist(P):
    B.FINE[0] = 0.; Q = P.copy(); Q[:, 0] = np.abs(Q[:, 0]); return B.body(Q)[0]
def outer(C, D, gap, far=.62, n=120):
    """from each point C along D: how far out his surface (plus gap) lies, looking in from outside"""
    C, D = np.atleast_2d(C), np.atleast_2d(D); R = np.linspace(.04, far, n); q = dist((C[:, None] + D[:, None] * R[None, :, None]).reshape(-1, 3)).reshape(len(C), n) < gap; return np.where(q.any(1), R[n - 1 - q[:, ::-1].argmax(1)], .04)
def push(P, d, gap):
    """move points along -d (outwards) until they clear the body by gap"""
    d = np.broadcast_to(np.asarray(d, float), P.shape); P = P.copy()
    t = np.arange(40) * .008; q = dist((P[:, None] - d[:, None] * t[None, :, None]).reshape(-1, 3)).reshape(len(P), 40) >= gap; return P - d * t[np.where(q.any(1), q.argmax(1), 39)][:, None]
def sheetmesh(X, uvf, flip=False, thick=.007):
    """a cloth from a grid of points (rows down, columns across): a face and a lining"""
    r, c = X.shape[:2]; a = np.arange(r * c).reshape(r, c); p, q, s, t = a[:-1, :-1].ravel(), a[:-1, 1:].ravel(), a[1:, 1:].ravel(), a[1:, :-1].ravel(); F = np.concatenate([np.stack([p, s, q], 1), np.stack([p, t, s], 1)]); F = F[:, ::-1] if flip else F; V = X.reshape(-1, 3)
    n = np.zeros_like(V); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    for k in range(3): np.add.at(n, F[:, k], fn)
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12; 
    rim = np.r_[a[0, :-1], a[:-1, -1], a[-1, :0:-1], a[:0:-1, 0]]; k = len(rim); i = np.arange(k); e = 2 * r * c + i; en = 2 * r * c + (i + 1) % k; E = np.concatenate([np.stack([e, en, en + k], 1), np.stack([e, en + k, e + k], 1)]); E = E[:, ::-1] if flip else E       # the hem, so the cloth is closed
    lin = np.full((r * c, 2), 0) + A(SW["lining"][0] + 45, SW["lining"][1] + 36) + (uvf - uvf.mean(0)) * .06; return np.concatenate([V, V - n * thick, V[rim], (V - n * thick)[rim]]), np.concatenate([F, F[:, ::-1] + r * c, E]), np.concatenate([uvf, lin, lin[rim], lin[rim]])


def spread(a, r, c):
    """a value per grid point -> per vertex of sheetmesh"""
    g = np.arange(r * c).reshape(r, c); rim = np.r_[g[0, :-1], g[:-1, -1], g[-1, :0:-1], g[:0:-1, 0]]; a = np.asarray(a) * np.ones(r * c); return np.concatenate([a, a, a[rim], a[rim]])


def chain(v, names, joints):
    """weights down a hanging chain; v 0..1 down the cloth, joints: where each bone starts"""
    w = {}; j = list(joints) + [9]
    for i, n in enumerate(names): a = ss(j[i] - .08, j[i] + .08, v) if i else 1.; b = ss(j[i + 1] - .08, j[i + 1] + .08, v); w[n] = a * (1 - b) if i else (1 - b)
    return w
def across(u, v, cols, js):
    W = {}; x = u * (len(cols) - 1)
    for k, c in enumerate(cols):
        for n, a in chain(v, [f"sb_{c}_{i}" for i in range(3)], js).items(): W[n] = a * np.clip(1 - np.abs(x - k), 0, 1)
    return W
JS = (.0, .36, .68)
OFF = ((0, 0, 0, 0), (0, .035, .035, .10))         # how far behind the cloth each joint of the front and back chains sits, clear of the body's colliders when he stands straight
FP = path([(0, -.078, .848, 0), (0, -.098, .790, 0), (0, -.150, .715, 0), (0, -.215, .620, 0), (0, -.250, .500, 0), (0, -.255, .380, 0), (0, -.250, .270, 0), (0, -.245, .200, 0)], 10)[:, :3]
BP = path([(0, .290, .842, 0), (0, .305, .780, 0), (0, .345, .690, 0), (0, .360, .590, 0), (0, .345, .490, 0), (0, .325, .390, 0), (0, .315, .300, 0)], 10)[:, :3]
def along(C, t): s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; return np.stack([np.interp(t * s[-1], s, C[:, i]) for i in range(3)], -1)


def panels():
    out = []
    # front: 9 across, 15 down
    u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(0, 1, 15)); u, v = u.ravel(), v.ravel(); X = along(FP, v); w = .150 + .015 * v; X[:, 0] = (u * 2 - 1) * w; X[:, 1] += .016 * np.cos(u * 2 * np.pi * 2.0 + .6) * ss(.12, .7, v) + .040 * (u * 2 - 1) ** 2 * ss(0, .12, v) * (1 - .6 * v); X[:, 2] += .010 * np.sin(u * 23) * ss(.9, 1, v)
    X = push(X, (0, .93, -.2), .020); uv = np.stack([FRONT[0] + 6 + v * (FRONT[2] - 12), FRONT[1] + FRONT[3] - 6 - u * (FRONT[3] - 12)], 1); V, F, UV = sheetmesh(X.reshape(15, 9, 3), uv, False); q = across(1 - u if False else u, v, (20, 21, 22, 23), JS); top = ss(.10, .03, v); W = {n: spread(a * (1 - top), len(v) // 9, 9) for n, a in q.items()}; W["pelvis"] = spread(top, len(v) // 9, 9) * .4; W["spine_01"] = spread(top, len(v) // 9, 9) * .6; out.append((V, F, UV, W))
    u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(0, 1, 13)); u, v = u.ravel(), v.ravel(); X = along(BP, v); w = .155 + .02 * v; X[:, 0] = (u * 2 - 1) * w; X[:, 1] += .014 * np.cos(u * 2 * np.pi * 2 + 2) * ss(.12, .7, v) - .045 * (u * 2 - 1) ** 2 * (1 - .5 * v)
    X = push(X, (0, -1, 0), .020); uv = np.stack([BACK[0] + 4 + v * (BACK[2] - 8), BACK[1] + 4 + u * (BACK[3] - 8)], 1); V, F, UV = sheetmesh(X.reshape(13, 9, 3), uv, True); q = across(u, v, (24, 25, 26, 27), JS); top = ss(.10, .03, v); W = {n: spread(a * (1 - top), len(v) // 9, 9) for n, a in q.items()}; W["pelvis"] = spread(top, len(v) // 9, 9) * .4; W["spine_01"] = spread(top, len(v) // 9, 9) * .6; out.append((V, F, UV, W))
    # the side skirts: hung from the belt over seat and thigh, wider as they fall
    u, v = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 9)); ph = np.radians(-52 + 112 * u); ln = .225 + .05 * u + .035 * np.sin(np.pi * u); i0 = int(np.argmin(np.abs(B.SL - B.LB - .012))); yc, zc = B.SW[i0, :2]; tl = -(B.SW[i0 + 3, 0] - B.SW[i0 - 3, 0]) / (B.SW[i0 + 3, 1] - B.SW[i0 - 3, 1]); cy = yc; zt = zc + tl * .20 * np.sin(ph); z = zt - v * ln; D = np.stack([np.cos(ph), np.sin(ph), 0 * ph], -1); r = np.zeros(u.shape)
    for i in range(9):
        r[i] = outer(np.stack([0 * z[i], cy + 0 * z[i], z[i]], -1), D[i], .012 if i == 0 else .034, .30 if i == 0 else .43)
    for i in range(1, 9): r[i] = np.maximum(np.minimum(r[i], r[i - 1] + .075), r[i - 1] + .004)
    r[1:, 1:-1] = np.maximum(r[1:, 1:-1], .5 * (r[1:, :-2] + r[1:, 2:])); r += .013 * v * np.sin(u * 26) + .010 * v
    X = np.stack([0 * z, cy + 0 * z, z], -1) + D * r[..., None]; X[..., 2] += .02 * np.sin(u * 19) * v ** 2; uv = np.stack([SIDE[0] + 4 + u * (SIDE[2] - 8), SIDE[1] + 4 + v * (SIDE[3] - 8)], -1).reshape(-1, 2); V, F, UV = sheetmesh(X, uv, False)
    vv = spread(v.ravel(), 9, 13); uu = spread(u.ravel(), 9, 13); th = .62 * ss(.1, .9, vv) * (1 - .35 * ss(.5, 1, uu))
    for sx, sd in ((1, "l"), (-1, "r")): out.append((V * [sx, 1, 1], F if sx > 0 else F[:, ::-1], UV, {"pelvis": .5 * (1 - th) + .5 * (1 - th) * ss(0, .3, vv), "spine_01": .5 * (1 - th) * (1 - ss(0, .3, vv)), "thigh_" + sd: th}))
    # the strap: from his left collar down to his right hip
    k = 15; s = np.linspace(0, 1, k); L = B.LC - .05 + (B.LB + .02 - B.LC + .05) * s; x = .075 - .275 * s; X = np.zeros((k, 2, 3))
    for j, o in enumerate((-.027, .027)):
        l, xx = L + o * .55, x + o * .83; c = np.stack([xx, np.interp(l, B.SL, B.SW[:, 0]), np.interp(l, B.SL, B.SW[:, 1])], 1); dy, dz = np.interp(l + .02, B.SL, B.SW[:, 0]) - np.interp(l - .02, B.SL, B.SW[:, 0]), np.interp(l + .02, B.SL, B.SW[:, 1]) - np.interp(l - .02, B.SL, B.SW[:, 1]); n = np.stack([0 * dy, -dz, dy], 1); n /= np.linalg.norm(n, axis=1, keepdims=True); X[:, j] = c + n * outer(c, n, .010)[:, None]
    r = np.linalg.norm(X, axis=-1); uv = np.stack([np.tile([SW["strap"][0] + 4, SW["strap"][0] + 84], k), np.repeat(SW["strap"][1] + 4 + (np.arange(k) % 2) * 64, 2)], 1); V, F, UV = sheetmesh(X, uv.astype(float), True, .012); out.append((V, F, UV, "trunk"))
    return out


def pictures(tex):
    """the sheet's lower part, from his old sheet: the panel and its gold thread are the same picture"""
    O = np.asarray(Image.open(f"{tex}/SB_Hero_gloam_HD_albedo.jpg").convert("RGB")).astype(float) / 255; P = O[0:1024, 1024:1546].copy(); H, Wd = P.shape[:2]; yy, xx = np.mgrid[0:H, 0:Wd].astype(float); q = np.stack([xx.ravel() / 60, yy.ravel() / 60, 0 * xx.ravel()], 1); n1 = fbm(q, 1, 91, 3).reshape(H, Wd); n2 = fbm(q, 9, 92, 2).reshape(H, Wd); out = {}
    ys = yy.copy(); ys[ys > 92] = 92 + (ys[ys > 92] - 92) * (858 - 92) / (H - 92); P = O[:, 1024:1546][np.clip(ys, 0, 1023).astype(int), xx.astype(int)]                          # the drop from belt to hem fills the picture
    def cloth(h, w, seed, light=1.):
        y, x = np.mgrid[0:h, 0:w].astype(float); r = np.stack([x.ravel() / 60, y.ravel() / 200, 0 * x.ravel()], 1); a = fbm(r, 1.4, seed, 3).reshape(h, w); b = fbm(np.stack([x.ravel() / 9, y.ravel() / 9, 0 * x.ravel()], 1), 1, seed + 1, 2).reshape(h, w); c = np.array([.262, .148, .335]) * (light * (.98 + .42 * a + .07 * b) * (1.12 - .45 * y / h))[..., None]; return c, a, b, x, y
    def trimmed(c, d, b, wd=17.):       # d: px in from the cloth's edge
        t = np.clip((wd - d) / 2, 0, 1)[..., None]; k = np.array([.490, .350, .235]) * (.82 + .16 * np.sin(d * 1.9) + .16 * b)[..., None]; c = c * (1 - t) + k * t; return c * (1 - .7 * np.exp(-((d - wd - 1) / 2.2) ** 2))[..., None] * (1 - .55 * np.exp(-(d / 3.) ** 2))[..., None]
    # front: the old picture inside, clean trims at the sides and the hem
    c, a, b, x, y = cloth(H, Wd, 101); m = ss(26, 62, x) * ss(Wd - 26, Wd - 62, x) * ss(H - 40, H - 90, y); lum = P.max(2, keepdims=True); P2 = np.clip(P * (1 + .10 * a[..., None]), 0, 1); c = c * (1 - m[..., None]) + P2 * m[..., None]; d = np.minimum(np.minimum(x, Wd - 1 - x), H - 1 - y); c = trimmed(c, np.where(y > 90, d, 99), b, 24.); belt = y < 90; c[belt] = O[:, 1024:1546][:90][:, :][belt[:90]]
    fr = (y > H - 60) * np.clip((y - (H - 60)) / 60, 0, 1) * .5; c *= (1 - fr)[..., None]; out[FRONT] = np.rot90(np.clip(c, 0, 1), 1)      # turned on its side: v runs along the sheet
    c, a, b, x, y = cloth(500, 240, 111); d = np.minimum(np.minimum(x, 239 - x), 499 - y); out[BACK] = np.transpose(trimmed(c, d, b, 14.), (1, 0, 2))
    c, a, b, x, y = cloth(SIDE[3], SIDE[2], 121, .92); d = np.minimum(np.minimum(x, SIDE[2] - 1 - x), SIDE[3] - 1 - y); out[SIDE] = trimmed(c, d, b, 13.)
    c, *_ = cloth(72, 90, 131, .42); out[SW["lining"]] = c; g = np.random.default_rng(4).normal(0, 1, (72, 88, 1)); s = np.ones((72, 88, 3)) * [.105, .082, .075] * (1 + .10 * g); e = np.minimum(np.arange(88), 87 - np.arange(88))[None, :, None]; s = s * (1 + .9 * np.exp(-((e - 5) / 2.) ** 2) - .5 * np.exp(-(e / 2.) ** 2)); out[SW["strap"]] = s
    ox, oy, w, h = OLD_WISP; out[WISP] = O[oy:oy + h, ox:ox + w]; out[HEEL] = O[684:756, 1568:1726]
    for k, (ox, oy) in OLD_SW.items(): out[SW[k]] = O[oy + 6:oy + 54, ox + 6:ox + 54]
    return {k: (np.clip(v, 0, 1) * 255 + .5).astype(np.uint8) for k, v in out.items()}
