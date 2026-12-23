"""Clemence by hand, stage 2: her head (free; our shaping, paint and hair on the CC0 base head).

    python clemence_head.py OUT_DIR      writes OUT_DIR/head.npz + skin.png, eyes.png, hair.png for render_head.py

face_fit.py puts the marked points of the face where the card has them; TWEAK is what the eye still asked for, in mm; the skin and the
eyes are painted by position on the head, so they follow every change of shape; the hair is a cap and overlapping locks from a side part.
make_head(b) changes a body_template.Body in place and adds the hair to it, so clemence_blockout.py wears the same head.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import body_template as bt, face_fit as ff; from PIL import Image, ImageFilter; g = bt.g
# marked points on portrait_clemence.jpg (384 x 512), read off an 8x enlargement
CARD = dict(eye_out_r=(168.5, 132), eye_in_r=(191, 135), lid_up_r=(181, 130), lid_low_r=(182, 138), eye_in_l=(204, 134.5), eye_out_l=(219.5, 131.5), lid_up_l=(212, 130), lid_low_l=(212, 137.5), brow_out_r=(170, 126), brow_peak_r=(178, 123.5),
            brow_in_r=(195, 130), brow_in_l=(204, 130), brow_peak_l=(217, 123.5), nose=(200.5, 151), nose_base=(200, 157.5), ala_r=(192.5, 154), ala_l=(208, 154), mouth_r=(187.5, 169), mouth_l=(208.8, 169), cupid=(200.5, 165), lipline=(200, 168.5), lip_low=(199.5, 175.5), chin=(200.5, 189))
ROWS = [(140, 222, 1), (150, 221, 1), (160, 218.5, 1), (172, 214.5, 1), (181, 210, 1)]
# (point, reach mm, move mm (out, up, front)); both sides
TWEAK = [("lid_up", 9, (0, 2.5, .4)), ("lid_low", 8, (0, 0, 0)), ("eye_out", 6, (.3, .3, 0)), ("lip_low", 8, (0, .4, -.7)), ("ala", 6, (-1.2, 0, 0)), ("mouth", 7, (-.8, -.8, 0)), ("nose", 8, (0, .1, -.5)), ("hollow", 14, (-2.2, 0, -1.2)), ("cupid", 7, (0, -.2, -.8)), ("jaw", 17, (2.6, -2.6, 1.2)), ("chin", 15, (0, -5.0, 1.4)), ("chinside", 11, (3.6, -4.2, 1.0)), ("cheekbone", 13, (1.6, 0, 1.4)), ("brow_in", 8, (0, .3, .5))]
EXTRA = dict(hollow=(.047, 1.597, .052), chinside=(.019, 1.553, .080), jaw=(.054, 1.572, .015), cheekbone=(.054, 1.632, .045))
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)); bump = lambda x, c, w: np.exp(-((np.asarray(x, float) - c) / w) ** 2)

def uv_of(b, i): a = b.j["meshes"][i]["primitives"][0]["attributes"]; return np.asarray(g.acc(b.j, bytes(b.b), a["TEXCOORD_0"]), float)
def raster(UV, F, A, size):
    """per-texel A (vertex values) over the faces, and the mask of painted texels"""
    out = np.zeros((size, size, A.shape[1])); m = np.zeros((size, size), bool); U = UV * size - .5
    for t in F:
        p = U[t]; lo = np.maximum(np.floor(p.min(0)).astype(int) - 1, 0); hi = np.minimum(np.ceil(p.max(0)).astype(int) + 1, size - 1)
        if (hi < lo).any(): continue
        yy, xx = np.mgrid[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1]; d = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (p[1, 1] - p[0, 1])
        if abs(d) < 1e-9: continue
        b1 = ((xx - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (yy - p[0, 1])) / d; b2 = ((p[1, 0] - p[0, 0]) * (yy - p[0, 1]) - (xx - p[0, 0]) * (p[1, 1] - p[0, 1])) / d; e = 1.2 / max(math.sqrt(abs(d)), 1); ok = (b1 >= -e) & (b2 >= -e) & (b1 + b2 <= 1 + e)
        v = A[t[0]] + b1[..., None] * (A[t[1]] - A[t[0]]) + b2[..., None] * (A[t[2]] - A[t[0]]); out[yy[ok], xx[ok]] = v[ok]; m[yy[ok], xx[ok]] = True
    return out, m
def spread(img, m, n=6):
    img = img.copy(); m = m.copy()
    for _ in range(n):
        s = np.zeros_like(img); c = np.zeros(m.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)): q = np.roll(m, (dy, dx), (0, 1)); s += np.roll(img, (dy, dx), (0, 1)) * q[..., None]; c += q
        k = ~m & (c > 0); img[k] = s[k] / c[k][:, None]; m |= k
    return img
def normals(V, F):
    _, inv = np.unique(V.round(5), axis=0, return_inverse=True); inv = inv.ravel(); n = np.zeros((inv.max() + 1, 3)); c = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); [np.add.at(n, inv[F[:, k]], c) for k in range(3)]; n = n[inv]; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
def noise(h, w, sy, sx, seed):
    n = np.random.default_rng(seed).standard_normal((h, w)); f = np.fft.rfft2(n); y = np.fft.fftfreq(h)[:, None]; x = np.fft.rfftfreq(w)[None]; n = np.fft.irfft2(f * np.exp(-2 * np.pi ** 2 * ((sy * y) ** 2 + (sx * x) ** 2)), (h, w)); return n / n.std()

def shape_face(b, log=print):
    P = b.parts; dom = np.array(b.jn)[P[2]["J"][np.arange(len(P[2]["V"])), P[2]["W"].argmax(1)]]; b.dom = dom; cam, ids, _ = ff.fit(P, dom, CARD, ROWS, log=log); pt = {n: P[s]["V"][k].copy() for n, (s, k) in ids.items()}
    for n, q in EXTRA.items(): pt[n + "_l"] = np.array(q); pt[n + "_r"] = np.array(q) * [-1, 1, 1]
    q = pt["nose"]; V = P[2]["V"]; V[:, 0] *= 1 - .20 * np.exp(-((V[:, 1] - q[1] - .002) / .011) ** 2) * sm(q[2] - .034, q[2] - .012, V[:, 2]) * (np.abs(V[:, 0]) < .03)      # a slimmer tip
    round_nose(P[2], q)
    for i in (0, 2):
        V = P[i]["V"]; M = np.zeros_like(V)
        for n, r, mv in TWEAK:
            for sd, k in ((1, n + "_l"), (-1, n + "_r")) if n + "_l" in pt else ((0, n),): M += np.exp(-((V - pt[k]) ** 2).sum(1) / (2 * (r * .001 * .6) ** 2))[:, None] * np.array(mv) * [sd, 1, 1] * .001
        P[i]["V"] = V + M * ((V[:, 1] > 1.50) & (np.abs(V[:, 0]) < .12))[:, None]
    lash = drop_brows(P[0]); thin_brows(P[0]["V"], P[2]["V"][ids["eye_out_l"][1]]); V = P[0]["V"]; m = (V[:, 0] > 0) & (V[:, 1] > np.interp(V[:, 0], [.012, .063], [1.6655, 1.6690])); b.brow = np.polyfit(V[m, 0], V[m, 1], 3), V[m, 0].min(), V[m, 0].max(); P[0]["F"] = P[0]["F"][lash]; ff.lids(P, dom); b.pt = {n: (P[ids[n][0]]["V"][ids[n][1]].copy() if n in ids else pt[n]) for n in pt}; b.cam = cam; return cam

def round_nose(p, tip, steps=3):
    """the base's nose tip and wings are cut in flat planes: relax them (volume kept), so tip and nostrils are round"""
    V = p["V"]; u, inv = np.unique(V.round(5), axis=0, return_inverse=True); inv = inv.ravel(); F = inv[p["F"]]; E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); n = np.bincount(E.ravel(), minlength=len(u)).clip(1)[:, None]; w = (np.exp(-(((u - tip - [0, .001, -.008]) / [.017, .013, .018]) ** 2).sum(1) ** 2))[:, None]; X = u.copy()
    for k in range(steps): d = np.zeros_like(X); np.add.at(d, E[:, 0], X[E[:, 1]] - X[E[:, 0]]); np.add.at(d, E[:, 1], X[E[:, 0]] - X[E[:, 1]]); X += w * d / n * .55
    o = X - (tip - [0, 0, .022]); X += w * o / np.linalg.norm(o, axis=1, keepdims=True).clip(1e-6) * .0011      # give back what relaxing took
    V += (X - u)[inv]

def drop_brows(p):
    """the raised brow pieces read as drawn-on bars: their faces go (call before they are moved), the brows are painted on the skin and only the lashes stay"""
    V, F = p["V"], p["F"]; c = g.components(F, g.weld(V)); up = (V[:, 1] > np.interp(np.abs(V[:, 0]), [.012, .063], [1.6655, 1.6690]))[F].mean(1); return np.bincount(c, up)[c] / np.bincount(c)[c] < .5

def thin_brows(V, eye, keep=.60):
    """the base's brow pieces are heavy bars: thinner, and tapering to a point at the outer end (the lashes share the mesh and stay)"""
    for sd in (1, -1):
        m = np.where((V[:, 0] * sd > 0) & (V[:, 1] > np.interp(V[:, 0] * sd, [.012, .063], [1.6655, 1.6690])))[0]; x = V[m, 0] * sd; k = np.polyfit(x, V[m], 3); mid = np.stack([np.polyval(k[:, c], x) for c in range(3)], 1); s = keep * np.interp(x, [x.min(), x.min() + .010, x.max() - .020, x.max()], [.50, 1.0, 1., .40]); V[m, 1] = mid[:, 1] + (V[m, 1] - mid[:, 1]) * s; V[m, 1] += np.interp((x - x.min()) / np.ptp(x), [0, .25, .62, 1], [.0010, .0006, .0002, -.0024]); V[m, 2] += .0004
        w = np.where((V[:, 0] * sd > .006) & (V[:, 1] > eye[1] + .001) & (V[:, 1] <= np.interp(V[:, 0] * sd, [.012, .063], [1.6655, 1.6690])))[0]; x = V[w, 0] * sd; lo = np.polyval(np.polyfit(x, V[w, 1], 4), x); V[w, 1] = lo - .0006 + (V[w, 1] - lo) * .55      # a finer upper lash line
        w = np.where((V[:, 0] * sd > eye[0] - .002) & (V[:, 1] <= np.interp(V[:, 0] * sd, [.012, .063], [1.6655, 1.6690])))[0]; q = V[w]; q[:, 0] = sd * (eye[0] - .002 + (q[:, 0] * sd - eye[0] + .002) * .12); q[:, 1] = eye[1] + (q[:, 1] - eye[1]) * .75; V[w] = q      # no winged liner: the lashes stop just past the eye

def paint_skin(b, size=2048):
    p = b.parts[2]; V, F = p["V"], p["F"]; k = (V[F][:, :, 1] > 1.40).all(1) & (np.abs(V[F][:, :, 0]) < .13).all(1); N = normals(V, F); A, m = raster(uv_of(b, 2), F[k], np.c_[V, N], size); q = A[m]; x, y, z, nx, ny, nz = q.T; ax = np.abs(x); L = {n[:-2] if n[-2:] == "_l" else n: v for n, v in b.pt.items() if n[-2:] != "_r"}
    front = sm(.0, .035, z) * sm(1.535, 1.55, y); C = np.tile(np.array([223., 168, 134]), (len(q), 1))
    def mix(col, a): C[:] = C * (1 - np.clip(a, 0, 1)[:, None]) + np.array(col, float) * np.clip(a, 0, 1)[:, None]
    e = lambda c, rx, ry, rz=.03: np.exp(-(((ax - abs(c[0])) / rx) ** 2 + ((y - c[1]) / ry) ** 2 + ((z - c[2]) / rz) ** 2))
    mix((240, 192, 158), .55 * e((0, 1.705, .08), .035, .022)); mix((241, 192, 158), .5 * e((.026, 1.632, .08), .012, .010)); mix((205, 122, 94), .55 * e((.046, 1.618, .06), .019, .017)); mix((212, 138, 110), .45 * e(L["nose"], .010, .010)); mix((214, 150, 120), .35 * e(L["chin"], .02, .012))
    mix((168, 104, 78), .55 * sm(.050, .074, ax) * sm(1.545, 1.60, y)); mix((160, 98, 74), np.maximum(.70 * sm(.10, -.55, ny) * sm(1.578, 1.560, y), .55 * sm(1.548, 1.525, y))); mix((176, 112, 86), .5 * e((.021, 1.612, .085), .0045, .010))
    mix((168, 108, 80), .60 * e((.049, 1.598, .05), .013, .015)); mix((244, 198, 162), .50 * e((.045, 1.633, .06), .013, .007)); mix((160, 100, 74), .45 * sm(.040, .056, ax) * bump(y, 1.572, .014) * sm(-.01, .03, z))
    mix((174, 114, 84), .60 * bump(ax, .0105, .0035) * sm(1.615, 1.625, y) * sm(1.668, 1.650, y) * sm(.075, .085, z)); mix((250, 208, 172), .60 * bump(ax, 0, .0035) * sm(1.612, 1.622, y) * sm(1.668, 1.655, y) * sm(.08, .09, z)); mix((160, 98, 72), .50 * bump(ax, L["ala"][0] + .0045, .0035) * bump(y, L["ala"][1] - .006, .009) * sm(.06, .075, z))
    # eyes: a warm dark socket, the crease above the lid, a thin line under the lower lashes
    ec = (L["eye_in"] + L["eye_out"]) / 2; rx = abs(L["eye_out"][0] - L["eye_in"][0]) / 2; up, lo = L["lid_up"][1], L["lid_low"][1]; u = (ax - ec[0]) / rx; tilt = (L["eye_out"][1] - L["eye_in"][1]) / (2 * rx) * (ax - ec[0]); arc = np.sqrt(np.clip(1 - np.clip(np.abs(u), 0, 1) ** 2, 0, 1)); yu = ec[1] + tilt + (up - ec[1]) * arc; yl = ec[1] + tilt + (lo - ec[1]) * arc; ez = sm(.03, .05, z)
    mix((116, 66, 47), .60 * ez * bump(u, .10, 1.05) * sm(yu + .0125, yu + .001, y) * sm(ec[1] - .004, ec[1] + .002, y)); mix((112, 62, 44), .55 * ez * bump(y, yu + .0062, .0016) * sm(1.05, .6, np.abs(u))); mix((66, 36, 25), .80 * ez * sm(yu + .0014, yu + .0008, y) * sm(ec[1] + tilt - .001, ec[1] + tilt + .001, y) * sm(1.10, .92, np.abs(u))); mix((150, 90, 68), .55 * ez * bump(y, yl + .0006, .0012) * bump(u, .2, .8)); mix((150, 92, 68), .5 * e((.0135, 1.662, .08), .006, .011))
    tz = z + .012; azp = np.degrees(np.arctan2(ax, tz)); mix((62, 30, 18), .6 * sm(56, 84, azp) * sm(100, 92, azp) * sm(1.618, 1.640, y) * (ax < .079)); mix((70, 34, 20), .6 * sm(1.705, 1.722, y))
    ea = (ax > .074) & (y > 1.60) & (y < 1.675) & (z < .004); mix((150, 84, 62), .75 * ea * bump(np.hypot((z + .020) / .012, (y - 1.643) / .018), .45, .45)); mix((226, 160, 128), .5 * ea * (nx * np.sign(x) > .75) * bump(y, 1.612, .008))
    # brows: painted hair by hair along the line the card gave (b.brow): soft at the inner end, fullest a third out, a fine tail
    bk, b0, b1 = b.brow; t = (ax - b0) / (b1 - b0); bx = b0 + .24 * (b1 - b0); by = np.where(ax < bx, np.polyval(bk, bx) + np.polyval(np.polyder(bk), bx) * .40 * (np.maximum(ax, b0) - bx), np.polyval(bk, np.clip(ax, b0, b1))) + np.interp(t, [0, .2, .65, 1], [0, 0, .0010, .0006]); hw = np.interp(t, [-.02, .06, .32, .70, 1.], [.0010, .0021, .0033, .0025, .0006]); st = np.random.default_rng(21).uniform(-1, 1, 400); c = (ax - .9 * (y - by) * np.sign(.8 - t)) / .00075; k0 = np.floor(c).astype(int); hs = st[k0 % 400] * (1 - (c - k0)) + st[(k0 + 1) % 400] * (c - k0)
    w = hw * (1 + .22 * hs); inside = sm(1.25, .55, np.abs(y - by) / np.maximum(w, 1e-5)) * sm(-.04, .10, t) * sm(1.03, .95, t); mix((112, 64, 42), .45 * ez * sm(2.2, .6, np.abs(y - by) / hw) * sm(-.06, .10, t) * sm(1.05, .9, t)); mix((60, 32, 21), ez * inside * (.80 + .12 * hs))
    # lips: dark upper, fuller lit lower, the line between them
    mc = L["mouth"]; w = np.clip(ax / mc[0], 0, 1); cy = L["cupid"][1]; ll = L["lipline"][1]; lw = L["lip_low"][1]; yt = np.interp(w, [0, .22, 1], [cy - .0006, cy + .0012, mc[1] + .0004]); yb = ll + (lw - ll) * np.sqrt(np.clip(1 - w ** 2.2, 0, 1)); lz = sm(.05, .07, z) * (ax < mc[0] + .001); lineY = ll + (mc[1] - ll) * w ** 2
    mix((138, 68, 54), .9 * lz * sm(yt + .0012, yt - .0008, y) * sm(lineY - .001, lineY, y)); mix((176, 100, 80), .85 * lz * sm(yb - .0010, yb + .0012, y) * sm(lineY + .0006, lineY - .0006, y)); mix((214, 132, 112), .5 * lz * bump(y, (ll + lw) / 2, .0025) * bump(w, 0, .5)); mix((74, 32, 26), .95 * lz * bump(y, lineY, .0010)); mix((160, 96, 72), .55 * sm(.05, .07, z) * bump(y, lw - .0045, .0035) * bump(ax, 0, .014)); mix((120, 64, 48), .6 * e(mc, .0035, .003))
    mix((96, 50, 38), .7 * sm(-.55, -.85, ny) * e((.0085, L["nose_base"][1] + .003, .098), .0055, .006)); mix((158, 92, 68), .5 * sm(-.2, -.7, ny) * e((0, L["nose_base"][1], .10), .016, .008))
    C *= [.955, .885, .815]      # tanned, as on the card
    C *= (1 + .008 * noise(size, size, 2.2, 2.2, 3)[m] + .012 * noise(size, size, 40, 40, 4)[m])[:, None]; img = np.zeros((size, size, 3)); img[m] = C; img = spread(img, m, 8); return img
def paint_eyes(b, size=512):
    p = b.parts[1]; V, F = p["V"], p["F"]; out = np.zeros((size, size, 3)); A, m = raster(uv_of(b, 1), F, V, size); q = A[m]; C = np.zeros((len(q), 3))
    for sd in (1, -1):
        e = V[V[:, 0] * sd > 0]; c = ff.least_squares(lambda t: np.linalg.norm(e - t[:3], axis=1) - t[3], [*e.mean(0), .016]).x; k = q[:, 0] * sd > 0; d = (q[k] - c[:3]) / c[3]; gz = np.array([GAZE[0], GAZE[1], 1.]); gz /= np.linalg.norm(gz); a = np.degrees(np.arccos(np.clip(d @ gz, -1, 1))); up = d[:, 1]
        col = np.tile(np.array([172., 150, 130]), (len(d), 1)); mx = lambda n, w: col * (1 - np.clip(w, 0, 1)[:, None]) + np.array(n, float) * np.clip(w, 0, 1)[:, None]
        col = mx((150, 118, 100), .75 * sm(.10, .38, up)); col = mx((176, 130, 112), .5 * sm(35, 60, a)); col = mx((30, 16, 10), sm(30.5, 28, a)); col = mx((74, 42, 24), sm(28, 25.5, a)); col = mx((116, 70, 38), .6 * sm(23.5, 13, a) * sm(.05, -.30, up)); col = mx((44, 24, 14), .55 * sm(23.5, 13, a) * sm(-.02, .22, up)); col = mx((10, 6, 5), sm(12, 10.5, a)); h = d - gz - np.array([.13 , .17, 0]); col = mx((255, 250, 240), sm(.075, .050, np.linalg.norm(h[:, :2], axis=1))); C[k] = col
    out[m] = C; return spread(out, m, 6)
GAZE = (.02, .035)
OVER = {-52: .0035, -57: .005, -62: .0045, -74: .004, -81: .005, -88: .002}      # the further forward a lock starts, the higher it lies where they gather
TUCK = {-52: -101, -62: -105, -74: -110, -88: -117, -57: -103, -81: -113}      # locks (by their azimuth on the skull) pushed back behind her right ear

def hair_map(w=1024, h=1024):
    """u across the strands, v from root (0) to tip (1); left half the locks, right half the darker cap"""
    v = np.linspace(0, 1, h)[:, None]; n = noise(h, w, 90, 1.3, 7) * .55 + noise(h, w, 160, 5, 8) * .6 + noise(h, w, 200, 18, 9) * .5; t = np.clip(.46 + .10 * n + .20 * bump(v, .30, .16) - .34 * sm(.42, .95, v) - .22 * sm(.10, 0, v), 0, 1)[..., None]; c = np.where(t < .5, np.array([24, 12, 8]) * (1 - 2 * t) + np.array([76, 35, 19]) * 2 * t, np.array([76, 35, 19]) * (2 - 2 * t) + np.array([146, 86, 46]) * (2 * t - 1)); g_ = (bump(v, .20, .13) * np.clip(.55 + .35 * n, 0, 1))[..., None] * .62; c = c * (1 - g_) + np.array([204, 122, 58]) * g_; c[:, w // 2:] *= .90; return c      # the golden-lit top of the card
class Hair:
    """scalp-following sheets. dir(az, pol): az 0 = front, + her left; pol 0 = straight up"""
    def __init__(s, b):
        import clemence_blockout as cb; s.b = b; V = b.parts[2]["V"]; hd = b.dom == "Head"; hv = V[hd]; s.top = hv[:, 1].max(); s.c = np.array([0, 1.672, -.012]); F = b.parts[2]["F"]; F = F[hd[F].all(1)]; skull = (np.abs(V[F][:, :, 0]).max(1) < .0785); s.V, s.F = V, F[skull]; s.rays = cb.rays; s.rng = np.random.default_rng(11); s.out = []
    def d(s, az, pol): az, pol = np.radians(az), np.radians(pol); return np.stack([np.sin(pol) * np.sin(az), np.cos(pol) * np.ones_like(az), np.sin(pol) * np.cos(az)], -1)
    def skull(s, D): t = s.rays(np.repeat(s.c[None], len(D), 0), D, s.V, s.F, .2); return np.where(np.isnan(t), .085, t)
    def side_pt(s, az, y, lift):
        """hanging hair: the bob's own outline round the head at height y (half widths from the card)"""
        w = np.interp(y, [1.525, 1.540, 1.560, 1.595, 1.65, 1.70], [.042, .064, .092, .109, .100, .088]) * (1 - .10 * bump(az, 54, 12)); f = np.interp(y, [1.52, 1.60, 1.70], [.060, .072, .080]); r = np.interp(y, [1.525, 1.56, 1.62, 1.70], [.066, .114, .130, .118]); a = np.radians(az); fl = bump(az, -112, 34) * np.interp(y, [1.525, 1.555, 1.60, 1.66], [0, .013, .020, 0]); w = w + fl; r = r + fl * .5; zz = np.cos(a); return np.stack([np.sin(a) * (w + lift), y * np.ones_like(a), s.c[2] + zz * np.where(zz > 0, f, r) + zz * lift], -1)
    def vol(s, pol, az=180.): return (.0135 + .0115 * np.sin(np.pi * np.clip(np.asarray(pol, float) / 100, 0, 1))) * (1 - .38 * bump(az, 0, 48) * sm(22, 55, pol))
    def path(s, p0, az, yend, lift, n, tuck=None, over=0., wave=1.):
        """from the part at (az0, pol0) over the skull to azimuth az, then hanging to height yend"""
        D0, D1 = s.d(np.array(p0[0]), np.array(p0[1])), s.d(np.array(az), np.array(76.)); w = math.acos(np.clip(D0 @ D1, -1, 1)); P = []; k = 10; near = .0055 * float(bump(az, -52, 14)) - .005 * float(bump(az, 60, 14))
        for i in range(k): t = i / (k - 1); D = (math.sin((1 - t) * w) * D0 + math.sin(t * w) * D1) / math.sin(w); P.append(s.c + D * (s.skull(D[None])[0] + float(s.vol(math.degrees(math.acos(np.clip(D[1], -1, 1))), math.degrees(math.atan2(D[0], D[2])))) + lift - .007 * max(0, 1 - t / .22) - near * float(sm(.45, .9, t))))
        y1 = P[-1][1]; Q = []
        for i in range(1, n - k + 1): t = i / (n - k); y = y1 + (yend - y1) * t; aa = az if tuck is None else az + (tuck - az) * float(sm(1.712, 1.668, y)); q = s.side_pt(np.array(float(aa)), np.array(y), lift + over * float(sm(1.688, 1.632, y)) * (1 - .75 * float(sm(1.600, 1.555, y)))); Q.append(P[-1] * (1 - sm(0, .45, t)) + q * sm(0, .45, t) if False else q + (P[k - 1] - s.side_pt(np.array(az), np.array(y1), lift)) * (1 - sm(0, .6, t)))
        P = np.array(P + Q); y = P[:, 1]; a = np.sin((y - 1.70) / .052 * np.pi + math.radians(az) * 2.2 + s.rng.uniform(-.08, .08)) * sm(1.700, 1.640, y) * wave; o = P - s.c; o[:, 1] = 0; o /= np.linalg.norm(o, axis=1, keepdims=True); sd = np.cross([0, 1, 0], o); P = P + o * (a * .0050 - .020 * sm(1.572, 1.535, y))[:, None] + sd * (np.roll(a, 1) * .0065)[:, None]      # loose waves, and the ends curve in under the jaw
        P[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4; return P
    def lock(s, p0, az, yend, width, lift=0., n=18, bulge=.0080, tuck=None, over=0., wave=1.):
        P = s.path(p0, az, yend, lift, n, tuck, over, wave); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); N = P - np.array([0, 1.63, -.012]); N[:, 1] *= .6; N -= T * (N * T).sum(1, keepdims=True); N /= np.linalg.norm(N, axis=1, keepdims=True); B = np.cross(T, N); t = np.linspace(0, 1, n); w = width * np.interp(t, [0, .25, .7, .9, 1], [.55, .98, 1.05, .90, .20]); G = np.stack([P + B * (w * a)[:, None] - N * (bulge * a * a * 1.6) for a in (-1, -.45, .45, 1)], 1); u0 = s.rng.uniform(.01, .40); U = np.stack([np.c_[np.full(n, u0 + .085 * (a + 1) / 2 * width / .02), t] for a in (0., .55, 1.45, 2.)], 1); s.sheet(G, U, N); s.sheet((G - N[:, None] * .0012)[8:, [0, 3]], (U * [1, 0] + [0, .55])[8:, [0, 3]], -N[8:])      # and its inside: a single sheet is invisible from behind (L035)
    def sheet(s, G, U, N):
        n, m = G.shape[:2]; f = [];
        for i in range(n - 1):
            for j in range(m - 1): a, b_, c, d = i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j; f += [[a, b_, c], [a, c, d]]
        f = np.array(f); V = G.reshape(-1, 3); nn = np.cross(V[f[:, 1]] - V[f[:, 0]], V[f[:, 2]] - V[f[:, 0]]); NN = np.repeat(N, m, 0)[f].mean(1) if N.ndim == 2 else N.reshape(-1, 3)[f].mean(1)
        if (nn * NN).sum() < 0: f = f[:, ::-1]
        s.out.append((V, U.reshape(-1, 2), f))
    def cap(s):
        """the closed under-layer; its front edge is the hairline read off the card"""
        az = np.linspace(-180, 180, 41); hl = np.interp(az, [-180, -99, -95, -70, -50, -28, 0, 14, 30, 45, 54, 70, 180], [1.555, 1.555, 1.655, 1.664, 1.682, 1.701, 1.7155, 1.7215, 1.712, 1.678, 1.565, 1.560, 1.555]); n = 11; hl = np.where(hl < 1.60, hl - .008 + .007 * np.sin(np.radians(az * 9)), hl); G = np.zeros((n, 41, 3)); pol = np.linspace(.5, 118, 60)
        for j, a in enumerate(az):
            D = s.d(np.full(60, a), pol); hang = hl[j] < 1.60; ye = 1.64 if hang else hl[j]; sk = s.skull(D); kk = np.argmax((s.c + D * sk[:, None])[:, 1] < ye) if not hang else 60; fr = np.arange(60) / max(kk, 1); K = s.c + D * (sk + s.vol(pol, a) * (1 if hang else 1 - .80 * sm(.55, 1, fr)) - .0045 * (1 if hang else 1 - sm(.55, 1, fr)))[:, None]; k = np.argmax(K[:, 1] < ye) if (K[:, 1] < ye).any() else 59; I = np.linspace(0, k, 7 if hang else n); Q = np.stack([np.interp(I, np.arange(60), K[:, c]) for c in range(3)], 1)
            if hang: y = np.linspace(ye, hl[j], 5)[1:]; lf = -.0015 if a > 0 else -.0065; H = s.side_pt(np.full(4, a), y, lf); H += (Q[-1] - s.side_pt(np.array([a]), np.array([ye]), lf)[0]) * (1 - sm(0, 1, np.linspace(0, 1, 5)[1:]))[:, None]; Q = np.r_[Q, H]
            G[:, j] = Q
        U = np.stack(np.broadcast_arrays((.52 + .46 * np.abs((np.arange(41) / 14) % 2 - 1))[None], np.linspace(.08, .95, n)[:, None]), -1); s.sheet(G, U, G - s.c); I = G[5:].copy(); I[..., 0] *= .955; I[..., 2] = s.c[2] + (I[..., 2] - s.c[2]) * .955; Ui = U[5:].copy(); Ui[..., 1] = .85; hg = hl < 1.60; L = np.where(hg & (az < 0))[0]; R = np.where(hg & (az > 0))[0]; [s.sheet(I[:, k], Ui[:, k], s.c - I[:, k]) for k in (L, R)]     # outside, and a dark inside for what shows past her jaw
def make_hair(b):
    h = Hair(b); h.cap(); r = h.rng; part = lambda k: (np.interp(k, [0, .3, 1], [31, 34, 70]), np.interp(k, [0, .3, 1], [60, 38, 8]))      # the part runs from the hairline above her left eye back to the crown
    # her right: long sweeps across the brow and temple, behind the ear, then round the back; her left: falls straight from the part
    for a, k, ye, w, lf in ((-52, .00, 1.556, .017, .006), (-62, .06, 1.550, .020, .004), (-74, .14, 1.552, .021, .007), (-88, .25, 1.545, .022, .003), (-103, .38, 1.538, .022, .007), (-118, .52, 1.535, .023, .003), (-134, .66, 1.528, .023, .006), (-150, .80, 1.530, .023, .002), (-167, .92, 1.522, .023, .006), (176, 1., 1.528, .023, .003), (160, .95, 1.522, .023, .006), (144, .82, 1.530, .023, .002), (128, .66, 1.528, .023, .006), (112, .48, 1.538, .022, .003), (97, .32, 1.540, .021, .006), (82, .18, 1.548, .020, .003), (68, .07, 1.556, .018, .006), (57, .00, 1.590, .014, .004)): h.lock(part(k), a, max(ye + .006, 1.536) + r.uniform(-.007, .007), w * r.uniform(.95, 1.25), .0015 + (.003 if a in TUCK else lf * .6), tuck=TUCK.get(a), over=OVER.get(a, 0))
    for a, k, ye, w, lf in ((-57, .02, 1.552, .009, .011), (-81, .20, 1.556, .010, .011), (-110, .45, 1.546, .010, .010), (-142, .74, 1.540, .011, .010), (168, .97, 1.538, .011, .010), (136, .75, 1.540, .010, .010), (90, .25, 1.556, .010, .010), (63, .04, 1.572, .008, .010)): h.lock(part(k), a, ye + .006 + r.uniform(-.008, .008), w, .0015 + lf * .55, bulge=.0055, tuck=TUCK.get(a), over=OVER.get(a, 0))
    for a, tk, w, lf in ((-60, -92, .040, -.0045), (-95, -112, .030, -.003), (61, 64, .030, -.004)): h.lock(part(.1), a, 1.546, w, lf, bulge=.002, tuck=tk, over=.008 if a == -60 else 0.)      # fillers under the tucked locks: no daylight behind her ear
    # what shows between the outer hair and her neck or cheek: a curtain of strands that faces forward, not a black hollow
    for sd, y0, y1, x0, z0, dz in ((-1, 1.672, 1.545, ([1.54, 1.585, 1.61, 1.68], [.036, .044, .066, .070]), -.030, .020), (1, 1.716, 1.548, ([1.54, 1.575, 1.60, 1.70, 1.716], [.040, .056, .069, .068, .056]), .012, .012)):
        y = np.linspace(y0, y1, 9)[:, None]; a = np.linspace(0, 1, 8)[None]; xa = np.interp(y, *x0); xb = np.interp(y, [1.54, 1.56, 1.60, 1.70], [.070, .098, .112, .092]) * (1.0 if sd < 0 else .84); wv = np.sin((y - 1.70) / .052 * np.pi) * sm(1.69, 1.64, y); x = xa + (xb - xa) * a + .005 * wv * np.sin(np.pi * a)
        G = np.stack([sd * x, np.broadcast_to(y, x.shape) - .006 * np.cos(a * 17), z0 + (dz * np.sin(np.pi * a) if sd > 0 else dz * np.sin(np.pi * a) * sm(1.625, 1.600, y) - .012 * sm(1.600, 1.625, y)) + .0035 * np.cos(a * 6 * np.pi) + .004 * wv - .012 * sm(1.575, 1.545, y)], -1); h.sheet(G, np.stack([np.broadcast_to(.05 + .30 * a, x.shape), np.broadcast_to(np.linspace(.24, .66, 9)[:, None], x.shape)], -1), np.tile([sd * .3, 0, 1.], (9, 1)))
    # a dark strip just behind the lips: no daylight between them from the side
    m = b.pt["mouth_l"]; ll = b.pt["lipline"]; a = np.linspace(-1, 1, 9); mid = np.stack([a * m[0] * .70, ll[1] + (m[1] - ll[1]) * a ** 2, ll[2] - .0045 + (m[2] - ll[2]) * np.abs(a) ** 1.7], -1); G = np.stack([mid + np.outer(1 - .8 * np.abs(a) ** 2, [0, .005, .001]), mid - np.outer(1 - .8 * np.abs(a) ** 2, [0, .005, -.001])], 0); h.sheet(G, np.full((2, 9, 2), (.60, .97)), G - np.array([0, ll[1], ll[2] - .08]))
    V = np.concatenate([o[0] for o in h.out]); U = np.concatenate([o[1] for o in h.out]); F = []; o0 = 0
    for v, u, f in h.out: F.append(f + o0); o0 += len(v)
    return V, U, np.concatenate(F)
def hair_normals(V, F):
    """hair is lit as one soft volume: mostly the direction out of the head, a little of each lock's own"""
    n = normals(V, F); r = (V - np.array([0, 1.63, -.012])) / np.array([.11, .16, .12]) ** 2; r /= np.linalg.norm(r, axis=1, keepdims=True); fw = (n[:, 2] > .75)[:, None] * (np.abs(r[:, [2]]) < .5); r = np.where(fw, [0, .25, 1.], r); r *= np.where((n * r).sum(1) < 0, -1, 1)[:, None]; n = .6 * r + .4 * n; return n / np.linalg.norm(n, axis=1, keepdims=True)
def make_head(b, log=print):
    shape_face(b, log); V, U, F = make_hair(b); J = np.zeros((len(V), 4), int); J[:, 0] = b.jn.index("Head"); W = np.zeros((len(V), 4)); W[:, 0] = 1; b.parts.append(dict(name="hair", V=V, F=F, J=J, W=W, uv=U, N=hair_normals(V, F))); return b
if __name__ == "__main__":
    OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); b = make_head(bt.Body("Female")); save = lambda a, n: Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, n)); save(paint_skin(b), "skin.png"); save(paint_eyes(b), "eyes.png"); save(hair_map(), "hair.png"); d = dict(cam=b.cam)
    for i, p in enumerate(b.parts):
        F = p["F"]; V = p["V"]
        if i == 2: F = F[(V[F][:, :, 1] > 1.44).all(1) & (np.abs(V[F][:, :, 0]) < .125).all(1)]
        d[f"V{i}"] = V; d[f"F{i}"] = F; d[f"U{i}"] = p.get("uv") if i == 3 else uv_of(b, i)
    d["N3"] = b.parts[3]["N"]; np.savez(os.path.join(OUT, "head.npz"), **d); print(f"[head] hair {len(b.parts[3]['F'])} triangles, face and neck {len(d['F2'])}, brows and lashes {len(d['F0'])}, eyes {len(d['F1'])}")
