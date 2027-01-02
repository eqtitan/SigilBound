"""Gloam's headdress: a barrow crown. Bone antlers shod in iron, grave candles burning cyan on their tines, a lock plate over the brow and a
ragged mane of crow feathers swept back between them. Every piece is a closed shape, laid out in the head's own axes and rigid on the head.
parts() -> list of (V, F, uv in sheet pixels, {bone: weight}); pictures() -> {(x, y, w, h): image}; GLOW: the rectangle that burns"""
import numpy as np, gloam_body as B
from gloam_shapes import A, ss, fbm
BONE = (1032, 1904, 400, 140); IRON = (1436, 1500, 102, 200); WAX = (1436, 1704, 102, 100); FLAME = (1436, 1808, 102, 92); FEATHERS = [(1542, 1808 + 53 * i, 500, 50) for i in range(3)]; GLOW = FLAME
CROW, RUST, ASH = range(3)
_c, _s = np.cos(B.HT_), np.sin(B.HT_)
LEAN = np.radians(28)
def world(P):
    """the crown's own axes: laid back from his brow along the line of his neck"""
    P = np.atleast_2d(np.asarray(P, float)); x, y, z = P.T; y, z = y - .07, z - .13; y, z = .07 + y * np.cos(LEAN) + z * np.sin(LEAN), .085 + z * np.cos(LEAN) - y * np.sin(LEAN); return np.stack([x, y * _c + z * _s, z * _c - y * _s], 1) + B.HC
def close(V, F):
    """faces outwards"""
    F = np.asarray(F); c = V.mean(0); return F if np.einsum("ij,ij->i", V[F[:, 0]] - c, np.cross(V[F[:, 1]] - c, V[F[:, 2]] - c)).sum() > 0 else F[:, ::-1]
def smooth(pts, n):
    p = np.asarray(pts, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); o = []
    for q in np.linspace(0, len(pts) - 1, n):
        i = min(int(q), len(pts) - 2); t = q - i; a, b, c, d = p[i:i + 4]; o.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o)


def horn(pts, sides, n, rect, tip=True, v0=0., v1=1., fat=1.):
    """a tube with a radius at every point; closed at the root, a point (or a flat end) at the tip. The seam has two columns of points"""
    C = smooth(pts, n); C[:, 3] *= fat; X, R = C[:, :3], np.maximum(C[:, 3], .002); T = np.gradient(X, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); k = sides + 1; V, U = [], []; ref = A(0, 1, .2)
    for i in range(n):
        a = np.cross(T[i], ref); a /= np.linalg.norm(a); b = np.cross(T[i], a); th = np.linspace(0, 2 * np.pi, k); V.append(X[i] + R[i] * (np.cos(th)[:, None] * a + np.sin(th)[:, None] * b)); v = v0 + (v1 - v0) * i / (n - 1); U.append(np.stack([rect[0] + 4 + v * (rect[2] - 8) + 0 * th, rect[1] + 4 + th / 2 / np.pi * (rect[3] - 8)], 1))
    V, U = np.concatenate(V), np.concatenate(U); F = [t for i in range(n - 1) for j in range(sides) for t in ((i * k + j, i * k + j + 1, (i + 1) * k + j + 1), (i * k + j, (i + 1) * k + j + 1, (i + 1) * k + j))]
    e = len(V); V = np.vstack([V, X[0], X[-1] + (T[-1] * R[-1] * 2.2 if tip else 0)]); U = np.vstack([U, U[0], U[(n - 1) * k]]); F += [(e, j + 1, j) for j in range(sides)] + [(e + 1, (n - 1) * k + j, (n - 1) * k + j + 1) for j in range(sides)]
    return V, close(V, F), U


def feather(root, way, bend, length, width, kind, twist=0., n=5):
    """a blade with a raised quill: narrow at the root, full in the middle, torn to a point"""
    way = B.N_(way); t = np.linspace(0, 1, n); X = np.asarray(root) + np.outer(t * length, way) + np.outer(t ** 2 * length, bend); T = np.gradient(X, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); V, U = [], []; x, y, w, h = FEATHERS[kind]
    for i in range(n):
        side = np.cross(T[i], A(0, -.6, .8)); side = B.N_(side + twist * np.cross(side, T[i])); up = np.cross(side, T[i]); r = width * (.42 + .58 * np.sin(np.pi * min(t[i] * 1.05 + .12, 1)) ** .8) * (1 - .55 * t[i] ** 3)
        V += [X[i] - side * r, X[i] + up * width * .20, X[i] + side * r, X[i] - up * width * .10]; q = x + 4 + t[i] * .88 * (w - 8); U += [(q, y + 3), (q, y + h / 2), (q, y + h - 3), (q, y + h / 2)]
    V.append(X[-1] + T[-1] * width * .9); U.append((x + w - 4, y + h / 2)); e = len(V) - 1; F = [t_ for i in range(n - 1) for j in range(4) for t_ in ((i * 4 + j, i * 4 + (j + 1) % 4, (i + 1) * 4 + (j + 1) % 4), (i * 4 + j, (i + 1) * 4 + (j + 1) % 4, (i + 1) * 4 + j))] + [((n - 1) * 4 + j, (n - 1) * 4 + (j + 1) % 4, e) for j in range(4)] + [(0, 2, 1), (0, 3, 2)]
    V = np.array(V); return V, close(V, F), np.array(U)


# the left antler in the head's axes: x out, y back, z up, radius
BEAM = [(.095, .075, .130, .046), (.150, .105, .240, .040), (.245, .165, .350, .035), (.335, .200, .490, .029), (.365, .165, .640, .021), (.335, .100, .760, .010)]
TINES = [[(.135, .095, .215, .030), (.170, .005, .285, .024), (.185, -.070, .390, .009)], [(.262, .175, .375, .027), (.375, .150, .420, .022), (.470, .110, .520, .010)], [(.345, .200, .520, .022), (.290, .100, .580, .017), (.270, .030, .670, .008)], [(.362, .170, .620, .018), (.440, .190, .690, .013), (.480, .175, .780, .006)]]
CANDLES = [(1, .038), (2, .033), (3, .029)]            # which tine, how thick


def top(x, y):
    """how high his skin stands over a place on his head"""
    from gloam_cloth import dist
    z = np.linspace(-.1, .5, 121); return z[np.nonzero(dist(world(np.stack([x + 0 * z, y + 0 * z, z], 1))) < 0)[0].max()]


def parts():
    out = []; W = {"Head": 1.}
    def put(m, mirror=False):
        V, F, U = m; out.append((world(V), F, U, W)); mirror and out.append((world(V * [-1, 1, 1]), F[:, ::-1], U, W))
    put(horn(BEAM, 7, 9, BONE, fat=1.28), True)
    for i, t in enumerate(TINES): put(horn(t, 5, 4, BONE, v0=.35, v1=1., fat=1.28), True)
    put(horn([(.088, .070, .110, .074), (.112, .085, .175, .072), (.130, .094, .212, .066)], 8, 3, IRON, tip=False, v0=.55, v1=1.), True)            # the iron shoes
    for i, r in CANDLES:
        x, y, z, _ = TINES[i][-1]; put(horn([(x, y, z - .030, r * 1.1), (x, y, z + .010, r), (x, y, z + .085, r * .92)], 6, 3, WAX, tip=False), True)
        put(horn([(x, y, z + .083, r * .30), (x, y, z + .115, r * .85), (x, y, z + .150, r * .55), (x, y, z + .195, r * .12)], 5, 4, FLAME), True)
    # the lock plate over the brow, between the antlers
    pl = A((-.085, .000), (.085, .000), (.105, .075), (.060, .150), (.0, .185), (-.060, .150), (-.105, .075)); f = lambda d: np.array([(x, -.006 + .20 * z + 2.2 * x * x + d, .128 + z * .8) for x, z in pl]); V = np.vstack([f(-.016), f(.05), f(-.016)]); k = len(pl)
    F = [(0, i, i + 1) for i in range(1, k - 1)] + [(k, k + i + 1, k + i) for i in range(1, k - 1)] + [t for i in range(k) for t in ((2 * k + i, k + (i + 1) % k, 2 * k + (i + 1) % k), (2 * k + i, k + i, k + (i + 1) % k))]; u = np.stack([IRON[0] + 51 + pl[:, 0] / .105 * 47, IRON[1] + 100 - pl[:, 1] / .185 * 96], 1); e = np.tile([IRON[0] + 51., IRON[1] + 160.], (2 * k, 1)); put((V, close(V, F), np.vstack([u, e])))
    # the mane: three rows, long and dark behind, rust between, pale and short in front
    rng = np.random.default_rng(7)
    for row, (n, y0, ln, wd, kind, lift, fan) in enumerate(((9, .200, .66, .062, CROW, 1.25, .62), (8, .140, .48, .052, RUST, 1.65, .62), (7, .085, .29, .042, ASH, 2.0, .60))):
        for i in range(n):
            u = (i / (n - 1)) * 2 - 1; j = rng.uniform(-1, 1, 3); L = ln * (1 - .30 * u * u) * (1 + .13 * j[0]); x, y = u * .125, y0 + .02 * u * u; put(feather((x, y, top(x, y) + .008), (u * fan + .08 * j[1], .50 + .12 * j[2], lift - .25 * u * u), A(.04 * u, .20, -.04), L, wd, kind, .25 * u + .2 * j[1]))
    return out


def pictures():
    out = {}; rng = np.random.default_rng(3)
    def cloud(h, w, sy, sx, s, o=3): y, x = np.mgrid[0:h, 0:w].astype(float); return fbm(np.stack([x.ravel() / sx, y.ravel() / sy, 0 * x.ravel()], 1), 1., s, o).reshape(h, w)
    h, w = BONE[3], BONE[2]; y, x = np.mgrid[0:h, 0:w].astype(float); a, b = cloud(h, w, 9, 90, 201), cloud(h, w, 30, 40, 202); v = x / w; k = .80 + .30 * b; ink = ss(.30, .46, a) * .55; c = A(.60, .54, .43) * k[..., None] * (1 - ink)[..., None]; c = c * (1 - .62 * ss(.30, .0, v))[..., None] + A(.80, .76, .62) * (.35 * ss(.55, 1, v))[..., None]; out[BONE] = c
    h, w = IRON[3], IRON[2]; y, x = np.mgrid[0:h, 0:w].astype(float); a = cloud(h, w, 14, 14, 211); c = A(.23, .25, .29) * (1 + .45 * a)[..., None]; hx, hy = np.abs(x - 51), y; hole = np.minimum(np.hypot(x - 51, y - 48) - 12, np.maximum(hx - 4 - (y - 48) * .14, np.maximum(48 - y, y - 84))); c = c * (1 - ss(1.5, -.5, hole) * .96)[..., None] + (np.exp(-((hole - 4) / 2.2) ** 2) * .28)[..., None] * A(.9, .75, .5)
    for px, py in ((12, 74), (90, 74), (51, 12)): r = np.hypot(x - px, y - py); c = c * (1 - .7 * np.exp(-((r - 6) / 1.6) ** 2))[..., None] + (.22 * np.exp(-(r / 3) ** 2))[..., None]
    c[108:] = c[108:] * (.7 + .4 * (np.sin(y[108:] * .55) > .2))[..., None]; out[IRON] = c
    h, w = WAX[3], WAX[2]; y, x = np.mgrid[0:h, 0:w].astype(float); a = cloud(h, w, 9, 60, 221); c = A(.78, .74, .62) * (.62 + .42 * x / w + .30 * a)[..., None]; out[WAX] = c
    h, w = FLAME[3], FLAME[2]; y, x = np.mgrid[0:h, 0:w].astype(float); t = (x / w)[..., None]; out[FLAME] = A(.70, 1., .95) * (1 - t) + A(.16, .86, .82) * t
    for kd, (r, base, tip, vein) in enumerate(zip(FEATHERS, (A(.085, .105, .165), A(.46, .215, .085), A(.60, .55, .44)), (A(.20, .27, .40), A(.68, .36, .13), A(.80, .75, .62)), (A(.32, .40, .55), A(.22, .10, .05), A(.36, .30, .22)))):
        h, w = r[3], r[2]; y, x = np.mgrid[0:h, 0:w].astype(float); d = np.abs(y - h / 2) / (h / 2); v = x / w; barb = np.sin((x - d * 34) * .52 + 2 * cloud(h, w, 20, 20, 230 + kd)); gap = ss(.965, .99, np.sin((x - d * 34) * .061 + kd)) * ss(.25, .6, d); c = base * (1 - v[..., None] ** 1.5) + tip * v[..., None] ** 1.5
        c = c * (1 + .24 * barb * ss(.05, .3, d) + .30 * cloud(h, w, 30, 70, 240 + kd))[..., None] * (1 - .8 * gap)[..., None] * (1 - .55 * ss(.80, 1, d))[..., None] * (.45 + .55 * ss(0, .22, v))[..., None]; q = ss(.13, .05, d)[..., None]; out[r] = c * (1 - q) + vein * q
    return {k: (np.clip(v, 0, 1) * 255 + .5).astype(np.uint8) for k, v in out.items()}
