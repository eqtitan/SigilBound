"""Clemence by hand, stage 3: her armour (free; our own shapes on the CC0 base body, 2026-12-22).

    python clemence_armour.py OUT_DIR PARTS_DIR [--side 2048]

Writes OUT_DIR/scene.npz for render_blockout.py and the armour's maps: armour_albedo.png, armour_normal.png, armour_mat.png
(red metal, green smoothness). Shapes are formulas (armour_kit.py): x her left, y up, z front, metres, T-pose. Torso plates are
her left half, mirrored; limbs are her left ones, mirrored. Every plate hangs on one bone, but the waist and the hanging cloth.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import clemence_blockout as bl, armour_kit as k; from armour_kit import *; g = bl.g; bt = bl.bt
def always(c):                                                              # the waist under the breastplate's lower edge: the plate lifts there when she leans
    return (np.abs(c[:, 0]) < .20) & (c[:, 1] > 1.09) & (c[:, 1] < 1.235)
TINT = dict(hair=(1.22, 1.24, 1.20))                                        # marked DARK below, so the paint itself has to carry the auburn of the card
DARK = ("hair", "skirt_l", "skirt_r", "panel_l", "panel_r", "bracer_l", "bracer_r")      # dark paint the battle light must not lift (HeroModels.ClothLiftOf)
CALM = ("hair",)                                                            # the edge lights drew the hair ends and the back of the bob cream (HeroModels.CalmMarkOf)
PLATES = ("breastplate_l", "breastplate_r", "yoke", "yoke_l", "yoke_r")      # rigid: armour_kit.under_plates drops the skin inside their edges
PROP_RECT = dict(blade=(0, .0, .5, .25), gold=(0, .25, 1, .5), grip=(.5, 0, .75, .25), bronze=(.75, 0, 1, .25), rim=(0, .5, 1, .75), dark=(0, .75, .25, 1))      # clemence_parts.py RECT
MAT_ID = 13                                                      # render_blockout.py's textured armour material

def plates(s):
    X = s.X; Y = lambda n: X[n][1]; hp, wa, ch, nk = Y("pelvis"), Y("spine_02"), Y("spine_03"), Y("neck_01"); nz = X["neck_01"][2] + .012; L = []; F, Up = (0, 0, 1), (0, 1, 0)
    add = lambda *a, **q: L.append(Plate(*a, **q))
    tors = Field(bl.rays, s.V, s.region("spine", "pelvis", "clavicle", "neck", "thigh"), (0, 0, -.005), Up, F, (1, 0, 0), .90, 1.49, nt=40, na=72, far=.24, sym=True, st=1.8, sa=2.0)
    th = lambda u, a=0., b=180.: a + (b - a) * u
    # ---------- the shape the breastplate is hammered to: a barrel under two domes
    apex = 39.
    def chest(T, y):
        b = tors.R(T, y) + .012; hull = (.136 - .012 * sm(1.30, 1.20, y) - .030 * sm(1.40, 1.47, y)) * (1 - .10 * sm(25, 80, T)) * bump(T, 0, 95)
        d = np.sqrt(((T - apex) / 31.) ** 2 + ((y - 1.338) / .083) ** 2); dome = .133 + .066 * np.clip(1 - np.clip(d, 0, 1) ** 2, 0, 1) ** .66 - .06 * np.clip(d - .9, 0, 9)
        q = 110.; return np.log(np.exp(q * b * 1.) + np.exp(q * hull) + np.exp(q * dome) - 1) / q - .0035
    lo_y = smooth_curve([0, 14, 30, 52, 80, 120, 180], [1.262, 1.240, 1.215, 1.200, 1.196, 1.200, 1.206]); hi_y = smooth_curve([0, 40, 62, 90, 115, 140, 180], [1.42, 1.42, 1.41, 1.372, 1.39, 1.43, 1.44])
    def S(u, v): T = th(u); y = hi_y(T) + (lo_y(T) - hi_y(T)) * v; return tors.at(T, y, chest(T, y) + .005 * sm(.80, 1, v))
    vline = smooth_curve([0, 6, 14, 24, 36, 50, 64], [1.268, 1.300, 1.340, 1.372, 1.394, 1.410, 1.420])                    # lower edge of the yoke: the big gold V
    def paint(t):
        T = th(t["u"]); y = t["P"][..., 1]; d = t["b"]; w = .017; back = sm(100, 116, T); arm = np.where(T > 45, t["t"], 1.)
        gl = [np.abs(y - (vline(T + o) - q)) for o, q in ((-9, .016), (-13, .027))]; front = 1 - sm(58, 66, T); inside = sm(8, 13, T) * sm(.018, .024, d)
        H = band(d, w) + groove(d - w - .0015) + front * inside * (groove(gl[0]) + .7 * groove(gl[1], .0012)) + .0012 * trim(arm, .011) + groove(arm - .012)
        sp = np.abs(t["P"][..., 0]); sc = np.abs(y - (1.36 - .0011 * (180 - T))); H = H + back * (groove(sp - .016, .002) + .0016 * (1 - sm(.012, .016, sp)) + sm(.02, .03, d) * groove(sc) + .0009 * sm(-.001, .002, y - (1.36 - .0011 * (180 - T))))
        return H, dict(steel=1, gold=np.maximum(trim(d, w), trim(arm, .011) * (T > 45)))
    add("breastplate", S, np.array([0, 5, 11, 18, 26, 34, 42, 50, 58, 67, 78, 92, 108, 126, 145, 163, 180]) / 180, [0, .12, .24, .36, .48, .60, .72, .84, .925, 1], "spine_03", paint, lips="b", th=.008, away=(0, 1.3, 0), mid=True)
    # ---------- yoke: lies on the breastplate, from the V up to the neck, rayed out from inside the chest
    C = np.array([0, 1.355, -.020]); G = np.linspace(0, 180, 60); gy = np.linspace(1.19, 1.43, 26); GG, gg = np.meshgrid(G, gy); cp = tors.at(GG, gg, chest(GG, gg) - .001 - .010 * bump(GG, apex, 17) * bump(gg, 1.335, .06)); i, j = np.meshgrid(range(25), range(59), indexing="ij"); a = (i * 60 + j).ravel(); f = np.concatenate([np.c_[a, a + 1, a + 61], np.c_[a, a + 61, a + 60]]); cv = np.concatenate([s.V, cp.reshape(-1, 3), cp.reshape(-1, 3) * [-1, 1, 1]]); n0 = len(s.V); cf = np.concatenate([s.region("spine", "clavicle", "neck", "upperarm"), f + n0, f + n0 + cp.size // 3])
    low = smooth_curve([0, 6, 14, 24, 36, 50, 64, 90, 120, 150, 180], [1.268, 1.300, 1.340, 1.372, 1.394, 1.410, 1.420, 1.432, 1.425, 1.395, 1.355])
    def yoke_dir(u, v):
        T = th(u ** 1.25); y = low(T); a = tors.at(T, y, chest(np.minimum(T, 180), np.minimum(y, 1.43)) - .0) - C; r = np.radians(T); b = np.stack([.079 * np.sin(r), nk - .030 + .014 * sm(20, 120, T) - .010 * bump(T, 0, 22), nz + .079 * np.cos(r)], -1) - C
        a, b = [q / np.linalg.norm(q, axis=-1, keepdims=True) for q in (a, b)]; q = a * v[..., None] + b * (1 - v[..., None]); return q / np.linalg.norm(q, axis=-1, keepdims=True)
    kk = np.linspace(0, 1, 41); U, V = np.meshgrid(kk, kk); R = yoke_dir(U, V); d = bl.rays(np.repeat(C[None], R.size // 3, 0), R.reshape(-1, 3), cv, cf, .30).reshape(U.shape); d = np.where(np.isnan(d), np.nanmedian(d), d); q = gaussian_filter(np.pad(d, 8, mode="reflect"), 4.2)[8:-8, 8:-8]; q += gaussian_filter(np.maximum(d - q, 0), 3.2) * 1.6; yr = RectBivariateSpline(kk, kk, q)
    def S(u, v): return C + yoke_dir(u, v) * (yr.ev(v, u) + .0095 + .0035 * bump(th(u ** 1.25), 40, 22) * sm(.35, .8, v))[..., None] * 1.
    def paint(t):
        T = th(t["u"] ** 1.25); d, w = t["b"], .025 + .118 * bump(T, 0, 24) ** 1.6; tp = t["t"]; H = band(d, w, .0026) + groove(d - w - .0015) + band(tp, .008, .0024) + groove(tp - .0095); H = H - .0011 * trim(np.abs(d - .019), .0010) * sm(0, .01, d)
        return H, dict(steel=1, gold=np.maximum(trim(d, w), trim(tp, .008)))
    add("yoke", S, np.linspace(0, 1, 15) ** .95, [0, .16, .36, .56, .76, .9, 1], "spine_03", paint, lips="tb", th=.006, away=C, mid=True); yoke = L[-1]
    c, n = yoke.pts(np.array([0.]), np.array([.47]))[0], yoke.nrm(np.array([0.]), np.array([.47]))[0]; e1 = np.array([1., 0, 0]); e2 = np.cross(n, e1)
    def S(u, v): a, b = (u * 2 - 1), (1 - v * 2); return c + n * (.0045 - .0035 * np.maximum(np.abs(a), np.abs(b)) ** 3)[..., None] + (a - b)[..., None] * .0150 * e1 + (a + b)[..., None] * .0205 * e2
    def paint(t):
        a, b = np.abs(t["u"] * 2 - 1), np.abs(t["v"] * 2 - 1); m = np.maximum(a, b); x, y = t["u"] * 2 - 1, t["v"] * 2 - 1; r = np.hypot(x, y); an = np.arctan2(y, x)
        return groove((m - .74) * .02, .0016, .0016) + .0016 * np.exp(-((r - .40 - .13 * np.cos(4 * an)) / .09) ** 2) + .0014 * np.exp(-(r / .16) ** 2), dict(gold=1)
    add("diamond", S, 3, 3, "spine_03", paint, lips="tblr", th=.006, away=C, dens=2.2)
    # ---------- standing collar, open at the throat
    def S(u, v): v1 = 1 - v; op = 7 + 27 * v1 ** 1.3; T = op + (180 - op) * u; r = .070 + .010 * v1 + .010 * v1 * bump(T, op, 22); h = (.074 + .012 * bump(T, 75, 40) + .010 * sm(110, 180, T) - .010 * bump(T, op, 14)) * v1; a = np.radians(T); return np.stack([r * np.sin(a) * 1.02, nk - .030 + .014 * sm(20, 120, T) - .012 * bump(T, 0, 24) + h, nz + r * np.cos(a) - .012 * v1 * sm(60, 180, T)], -1)
    def paint(t): d = np.minimum(t["t"], t["l"]); return band(d, .0055, .0018) + groove(d - .0068, .0014) + groove(np.abs(t["P"][..., 0]) * (t["u"] > .8) + (t["u"] <= .8) - .012, .0014), dict(dark=1, gold=trim(d, .0055))
    add("collar", S, [0, .07, .16, .28, .42, .58, .72, .86, 1], [0, .35, .7, 1], "spine_03", paint, lips="tl", th=.0045, lining="cloth", away=(0, nk, nz), mid=True)
    # ---------- midriff: long panels under the breastplate. The waist bends, so its weights run from one spine bone to the next
    top = lambda T: lo_y(T) + .020; bot = smooth_curve([0, 25, 60, 180], [.995, 1.012, 1.050, 1.055])
    def S(u, v): T = th(u); y = top(T) + (bot(T) - top(T)) * v; r = tors.R(T, y); w = .112 + .010 * sm(1.13, 1.22, y); r = np.maximum(r, w * bump(T, 0, 60)) + .0085 + .0045 * np.exp(-T / 7.) ; return tors.at(T, y, r)
    def paint(t):
        T = th(t["u"]); y = t["P"][..., 1]; f = (y - 1.03) / .2; H = 0; gm = 0
        for q, (a, b) in enumerate(((23, 30), (37, 45), (78, 78), (122, 122))): d = (T - (a + (b - a) * f)) * .0021; H = H + groove(d, .0020, .0018) + .0008 * sm(0, .004, d); gm = gm + (q == 1) * trim(np.abs(d - .004), .0022) + (q == 0) * trim(np.abs(d + .004), .0018)
        H = H + .0012 * np.clip(gm, 0, 1) + (T > 125) * groove(np.abs(y - 1.15) - 0, .0018)
        return H, dict(steel=1, dark=.55 * sm(24, 30, T - 7 * f), gold=np.clip(gm, 0, 1) * .9)
    waist = lambda P: (lambda q: {"spine_02": q, "spine_01": 1 - q})(sm(1.10, 1.20, P[:, 1]))
    add("midriff", S, np.array([0, 8, 18, 30, 44, 60, 78, 98, 120, 142, 162, 180]) / 180, [0, .3, .52, .74, 1], waist, paint, away=(0, 1.1, 0), mid=True, ridge=True)
    # ---------- belts: two, both dipping to a point in front
    G = np.linspace(0, 180, 73); hip = gaussian_filter(np.maximum(np.stack([tors.R(G, y) for y in np.arange(.985, 1.08, .012)]).max(0), .112 * bump(G, 0, 70)), 3.5, mode="reflect"); hipR = lambda T: np.interp(np.abs(T), G, hip)
    by = smooth_curve([0, 12, 30, 60, 90, 180], [1.000, 1.012, 1.034, 1.066, 1.078, 1.074])
    def belt(dy, w, o):                                          # follows the waist it lies on, never narrower going down
        def S(u, v): T = th(u); y = by(T) + dy + w * (.5 - v); r = np.maximum(np.maximum(tors.R(T, y), .112 * bump(T, 0, 60)), hipR(T) - .85 * np.clip(y - 1.045, 0, 1) - .004); return tors.at(T, y, r + o + .003 * np.sin(np.pi * v))
        return S
    def paint(t): y = (t["v"] - .5) * .046; d = np.minimum(t["t"], t["b"]); x = t["u"] * .50; H = band(d, .005, .0018) + groove(d - .0062, .0014); mid = sm(.007, .009, d); H = H + mid * (.0013 * scroll(x + .012, y, .031) * (x > .024) + 0); return H, dict(gold=1, bronze=mid * (1 - .75 * scroll(x + .012, y, .031) * (x > .024)) * .55)
    nb = np.array([0, 7, 16, 28, 42, 58, 76, 96, 118, 140, 160, 180]) / 180; add("belt_top", belt(.003, .046, .0175), nb, 3, "pelvis", paint, lips="tb", th=.007, away=(0, 1.0, 0), mid=True)
    def paint(t): d = np.minimum(t["t"], t["b"]); x = t["u"] * .50; return band(d, .0045, .0015) + groove(d - .0056, .0012) + studs(x + .013, (t["v"] - .5) * .036, .026, .0048, .0020), dict(gold=1, leather=sm(.0045, .006, d) * (1 - trim(np.abs((x + .013) / .026 % 1 - .5) * .026, .0045)))
    add("belt_low", belt(-.035, .036, .0135), nb, 2, "pelvis", paint, lips="b", th=.007, away=(0, 1.0, 0), mid=True)
    # buckle: a small shield-shaped plate where the belts meet
    c, n = L[-2].pts(np.array([0.]), np.array([.5]))[0], np.array([0, 0, 1.])
    def S(u, v): a, b = u * 2 - 1, 1 - v * 2; w = .017 * (1 - .75 * np.clip(-b, 0, 1) ** 2.2); return c + np.stack([a * w, b * .025 - .002, .0055 - .003 * a * a - .002 * b * b], -1)
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["t"], t["b"])); x, y = (t["u"] * 2 - 1), (t["v"] * 2 - 1); r = np.hypot(x, y + .15); return band(d, .0035, .0014) + groove(d - .0045, .0012) + .0022 * np.sqrt(np.clip(1 - (r / .42) ** 2, 0, 1)), dict(gold=1, bronze=.5 * sm(.0035, .0045, d) * (r > .42))
    add("buckle", S, 3, 4, "pelvis", paint, lips="tblr", th=.007, away=(0, 1.0, 0), dens=2.)
    # ---------- hanging cloth: quilted leather in front, a dark leather skirt round the rest
    def drape(P): y = np.clip((hp + .01 - P[:, 1]) / .30, 0, 1); l = np.clip(.5 + P[:, 0] / .16, 0, 1); q = .72 * y ** .7; return {"pelvis": 1 - q, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    z0 = float(hipR(0.)) - .005 + .004
    def S(u, v): x = u * (.058 + .026 * v); y = .992 + .10 * x * (1 - v) + (.640 - .992) * v + .42 * x * v ** 3; return np.stack([x, y, z0 + .030 * v - 1.6 * x * x + .004 * np.sin(np.pi * v)], -1)
    def paint(t):
        x, y = t["P"][..., 0], t["P"][..., 1]; e = np.minimum(t["r"], t["b"]); st = .0165; a, b = (x / st + y / (st * 1.45)), (x / st - y / (st * 1.45)); da, db = [np.abs(q - np.round(q)) for q in (a / 2, b / 2)]; m = np.minimum(da, db); puff = .0030 * np.sqrt(np.clip(m * 2, 0, 1)); pin = np.clip(1 - np.hypot(da, db) / .085, 0, 1) ** .5
        w = .013; q = sm(w, w + .002, e); return band(e, w, .0024) - .0010 * trim(np.abs(e - w / 2), .0008) + q * (puff - .0012) + q * .0015 * pin, dict(quilt=1, leather=(1 - sm(.02, .07, m)) * .9, gold=np.maximum(trim(e, w), pin * .8))
    add("panel", S, [0, .3, .62, .86, 1], [0, .15, .32, .5, .68, .85, 1], drape, paint, lips="rb", th=.006, lining="cloth", away=(0, .8, -.2), mid=True)
    def S(u, v): T = th(u, 24, 180); y = 1.050 + (.742 + .018 * np.cos(np.radians(T * 6)) - 1.050) * v; return tors.at(T, y, hipR(T) - .004 + .009 * sm(0, .12, v) + (.040 + .024 * sm(50, 90, T) * (1 - .6 * sm(120, 170, T))) * v ** 1.1 + .005 * np.sin(np.radians(T * 9)) * v)
    def paint(t): T = th(t["u"], 24, 180); d = t["b"]; w = .011; s_ = np.abs((T / 26.) % 1 - .5) * 26 * .0032; q = sm(w, w + .002, d); return band(d, w, .002) + q * (line(s_ - .008, .003, .0012) + groove(s_, .002, .0022)), dict(leather=1, bronze=q * .5 * trim(np.abs(s_ - .008), .0018), gold=trim(d, w))
    add("skirt", S, np.linspace(0, 1, 12), [0, .35, .7, 1], drape, paint, lips="b", th=.005, lining="cloth", away=(0, .9, 0), mid=True)
    # ---------- hip plates: long pointed shields hung from the belt
    inn = curve([0, .15, .22, .40, .46, 1], [47, 36, 34, 36, 40, 74]); out = curve([0, .3, .55, .62, 1], [108, 114, 112, 109, 82])
    def S(u, v): T = inn(v) + (out(v) - inn(v)) * u; y = 1.052 + (.690 - 1.052) * v; return tors.at(T, y, hipR(T) + .0065 + .018 * sm(0, .16, v) + .066 * v ** 1.15 + .0025 * np.sin(np.pi * u))
    def paint(t): e = np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["b"], t["t"] + .004)); w = .0195; r = np.abs(t["u"] - .5) * (t["l"] + t["r"]); q = sm(w + .012, w + .016, e); return band(e, w, .0028) + groove(e - w - .0016, .0018, .0016) + q * groove(e - w - .017, .0012, .0008) + .004 * np.exp(-(r / .010) ** 2) * sm(w, w + .03, e), dict(steel=1, gold=trim(e, w))
    add("tasset", S, [0, .12, .3, .5, .7, .88, 1], [0, .10, .22, .36, .5, .64, .78, .9, 1], {"thigh_l": .82, "pelvis": .18}, paint, lips="lrb", th=.007, lining="dark", mirror=True, away=(0, .9, 0))
    # ---------- shoulders
    J = X["upperarm_l"]; ax = np.array([.72, .70, 0]); ax /= np.linalg.norm(ax); sd = np.array([ax[1], -ax[0], 0]); fr = np.array([0, 0, 1.]); c0 = J + [.004, .004, .006]
    def S(u, v):
        la = np.radians((84 - 27 * v ** 1.2) * (1 - u) - (76 - 22 * v) * u); fu = 1 - np.abs(2 * u - 1); t0 = -62 + 10 * fu; t1 = 62 + 34 * bump(u, .36, .30) + 12 * sm(.5, 1, u); lo = np.radians(t0 + (t1 - t0) * v); r = .1065 - .006 * bump(lo, np.radians(12), .55) + .024 * sm(.42, 1, v)
        d = np.cos(la)[..., None] * (np.cos(lo)[..., None] * ax * 1.02 + np.sin(lo)[..., None] * sd) + np.sin(la)[..., None] * fr * 1.0; return c0 + r[..., None] * d
    def paint(t): d = np.minimum(t["b"], np.minimum(t["l"], t["r"]) + .001); w = .0135; tp = t["t"]; H = band(d, w, .0028) + groove(d - w - .0016, .0018, .0016) + sm(w + .01, w + .012, d) * groove(d - w - .013, .0012, .0009); r = np.abs(t["u"] - .42) * (t["l"] + t["r"]); return H + .0030 * np.exp(-(r / .012) ** 2) * sm(w, w + .03, d) * sm(.0, .05, tp), dict(steel=1, gold=trim(d, w))
    add("pauldron", S, [0, .07, .16, .26, .37, .48, .59, .70, .80, .90, 1], [0, .14, .28, .42, .56, .70, .84, .93, 1], "clavicle_l", paint, lips="blr", th=.007, lining="cloth", mirror=True, away=c0)
    # the raised guards between shoulder and neck: leaf shaped, gold edged, dark inside
    def S(u, v): W = 42 + 78 * u; v1 = 1 - v; h = (.008 + .112 * np.sin(np.pi * np.clip(u, 0, 1) ** .80) ** .9 * (1 - .28 * sm(.45, 1, u))) * v1; r = .121 + .016 * v1 + .012 * v1 ** 2; a = np.radians(W); return np.stack([r * np.sin(a), nk - .072 + .030 * sm(20, 60, W) + h, nz + .014 + r * np.cos(a)], -1)
    def paint(t): d = np.minimum(t["t"], np.minimum(t["l"], t["r"])); return band(d, .010, .0024) + groove(d - .0115, .0016, .0014), dict(steel=1, gold=trim(d, .010))
    add("wing", S, [0, .08, .18, .3, .43, .57, .72, .87, 1], [0, .3, .65, 1], "clavicle_l", paint, lips="t", th=.006, mirror=True, away=(0, nk, nz)); W_ = L[-1]
    def S(u, v): return W_.pts(u, v) - W_.nrm(u, v) * .006                                                             # its inner face, seen on her shield side
    def paint(t): d = np.minimum(t["t"], np.minimum(t["l"], t["r"])); return band(d, .010, .0020) + groove(d - .0115, .0016, .0014) + sm(.013, .016, d) * groove(d - .024, .0014, .0010), dict(dark=1, gold=trim(d, .010))
    add("wing_inner", S, W_.us, W_.vs, "clavicle_l", paint, mirror=True, away=(0, nk, nz)); q = L[-1]; q.__init__(q.name, S, q.us, q.vs, q.w, paint, mirror=True, away=c0 + [.3, 0, 0] if ((q.P - [0, nk, nz]) * q.n * [1, 0, 1]).sum() > 0 else (0, nk, nz))
    for q, (x0, x1, r0) in enumerate(((.066, .136, .0850), (.108, .186, .0790))):
        def S(u, v, x0=x0, x1=x1, r0=r0): T = -122 + 244 * u; k_ = 1 - (np.abs(T) / 122) ** 1.6; a = np.radians(T); r = r0 + .009 * v ** 1.6; x = J[0] + x0 + (x1 - x0) * v * (.40 + .60 * k_) - .012 * (1 - k_); return np.stack([x, J[1] + r * np.cos(a), J[2] + r * np.sin(a)], -1)
        def paint(t): d = t["b"]; e = np.minimum(d, np.minimum(t["l"], t["r"])); w = .0105; return band(e, w, .0024) + groove(e - w - .0014, .0016, .0014), dict(steel=1, gold=trim(e, w))
        add(f"lame{q + 1}", S, 11, [0, .5, 1], "upperarm_l", paint, lips="blr", th=.0055, lining="cloth", mirror=True, away=J + [.1, 0, 0] if False else None); P = L[-1]; ref = P.P * [1, 0, 0] + J * [0, 1, 1]
        if ((P.P - ref) * P.n).sum() < 0: L.pop(); s.want_flip = True; add(f"lame{q + 1}", lambda u, v, S=S: S(1 - u, v), 11, [0, .5, 1], "upperarm_l", paint, lips="blr", th=.0055, lining="cloth", mirror=True)
    # round clasp that pins shoulder, guard and yoke: a flat disc patch with a turned rim
    c, n = np.array([J[0] - .034, J[1] + .012, J[2] + .124]), np.array([.10, .22, 1.]); n /= np.linalg.norm(n); e1 = np.cross([0, 1, 0], n); e1 /= np.linalg.norm(e1); e2 = np.cross(n, e1); rad = .0285
    hgt = lambda r: .010 - .010 * sm(.86, 1.0, r) + .004 * bump(r, 0, .35)
    def S(u, v): a, b = u * 2 - 1, 1 - v * 2; return c + (a[..., None] * e1 + b[..., None] * e2) * rad + n * hgt(np.hypot(a, b))[..., None]
    A = np.arange(16) * 2 * np.pi / 16; ring = [np.c_[.5 + .5 * r * np.cos(A), .5 - .5 * r * np.sin(A)] for r in (.999, .87, .50)]; uv = np.concatenate(ring + [np.array([[.5, .5]])]); fc = [z for q in range(2) for i in range(16) for z in ([q * 16 + i, q * 16 + (i + 1) % 16, (q + 1) * 16 + (i + 1) % 16], [q * 16 + i, (q + 1) * 16 + (i + 1) % 16, (q + 1) * 16 + i])] + [[32 + i, 32 + (i + 1) % 16, 48] for i in range(16)]
    def paint(t): x, y = t["u"] * 2 - 1, t["v"] * 2 - 1; r = np.hypot(x, y); a = np.arctan2(y, x); pet = .52 + .10 * np.cos(8 * a); return .0016 * np.exp(-((r - .80) / .07) ** 2) - .0014 * np.exp(-((r - .69) / .03) ** 2) + .0016 * sm(.03, 0, np.abs(r - pet) - .02) + .0022 * np.sqrt(np.clip(1 - (r / .27) ** 2, 0, 1)) - .0012 * np.exp(-((r - .31) / .03) ** 2), dict(gold=1, bronze=.55 * (r < .69) * (r > .30))
    add("roundel", S, 3, 3, "clavicle_l", paint, mirror=True, away=c - n * .1, dens=2., mesh=(uv, np.array(fc)))
    # ---------- forearm: gold bracer flaring past the elbow on the outside, leather and straps underneath
    e, h = X["lowerarm_l"], X["hand_l"]; Lf = h[0] - e[0]; ff = Field(bl.rays, s.V, s.region("lowerarm", "hand"), e, (1, 0, 0), (0, 1, 0), (0, 0, -1), .02, Lf * .97, nt=26, na=40, far=.10); out0 = s.elbow_out; dT = lambda T: (T - out0 + 180) % 360 - 180
    def S(u, v): T = out0 - 180 + 360 * u; q = np.abs(T - out0); x0 = Lf * (.17 - .27 * np.exp(-(q / 62) ** 2.4)); x = x0 + (Lf * .90 - x0) * v; fl = (1 - sm(-.03, .11, x)) * np.exp(-(q / 88) ** 4); r = ff.R(T, np.clip(x, .045, 9)) + .0085 + .034 * fl + .0045 * np.exp(-(q / 78) ** 6) + .004 * sm(.90, 1, v); return ff.at(T, x, r)
    def paint(t):
        Tr = (360 * t["u"] + 38) % 360 - 180; T = np.abs(Tr); x = t["P"][..., 0] - e[0]; g_ = 1 - sm(88, 89.5, T); w = .0095; sde = np.abs(T - 88) * .00088; d = np.minimum(t["t"], t["b"]); ed = np.minimum(d, np.where(T < 89, sde, 9)); y = Tr * .00095; inn_ = g_ * sm(w + .003, w + .006, ed)
        eng = scroll(x, y * 1., .062) * inn_ * (np.abs(y) < .031); st = [np.abs(x - Lf * q) for q in (.40, .66)]; strap = (1 - g_) * np.clip(sum(trim(q, .0085) for q in st), 0, 1); ridge = .0022 * np.exp(-((np.abs(y) - .037) / .003) ** 2) * inn_
        return g_ * (band(ed, w, .0026) + groove(ed - w - .0014, .0016)) - .0011 * eng + ridge + .0022 * strap + (1 - g_) * band(d, .006, .002), dict(gold=g_, leather=(1 - g_), bronze=np.maximum(eng * .8, (1 - g_) * trim(d, .006)), quilt=strap)
    add("bracer", S, np.linspace(0, 1, 17), [0, .10, .24, .42, .62, .82, 1], "lowerarm_l", paint, lips="tb", th=.006, lining="cloth", deep=.45, mirror=True, away=None); P = L[-1]; ref = P.P * [1, 0, 0] + e * [0, 1, 1]
    if ((P.P - ref) * P.n).sum() < 0: P.__init__(P.name, S, P.us, P.vs, P.w, P.paint, P.lips, P.th, P.lining, P.lip, True, away=ref, deep=.45)
    # ---------- hand: a wrist ring and a rounded steel back plate over leather
    hf = Field(bl.rays, s.V, s.region("hand", "index_01", "middle_01", "ring_01", "pinky_01"), h, (1, 0, 0), (0, 1, 0), (0, 0, -1), -.01, .10, nt=16, na=40, far=.07); Lh = X["middle_01_l"][0] - h[0]
    def S(u, v): T = -74 + 148 * u; x = -.006 + (Lh * (1.10 - .34 * np.abs(2 * u - 1) ** 2.2) + .006) * v; return hf.at(T, x, hf.R(T, np.clip(x, .004, .09)) * (1 - .10 * np.abs(2 * u - 1)) + .0075 + .004 * np.sin(np.pi * np.clip(v, 0, 1)))
    def paint(t): d = np.minimum(np.minimum(t["b"], t["t"] * .7), np.minimum(t["l"], t["r"]) + .002); w = .0062; return band(d, w, .002) + groove(d - w - .001, .0014, .0012), dict(steel=1, gold=trim(d, w))
    add("handplate", S, 9, [0, .3, .6, .85, 1], "hand_l", paint, lips="tblr", th=.004, lining="cloth", mirror=True, away=h + [.04, -.03, 0], dens=1.2)
    # ---------- legs: our own design (the card ends at the hips), in the same language
    t0, kn, an = X["thigh_l"], X["calf_l"], X["foot_l"]; ot = np.array([1., 0, 0])
    tf = Field(bl.rays, s.V, s.region("thigh", "calf"), t0, (0, -1, 0), F, ot, .06, t0[1] - kn[1], nt=26, na=48, far=.13, st=2.2, sa=2.4); Lt = t0[1] - kn[1]
    def S(u, v): T = -128 + 268 * u; y = Lt * (.38 + (.835 - .03 * (np.abs(T - 6) / 134) ** 2 - .38) * v); return tf.at(T, y, tf.R(T, y) + .0085 + .001 * sm(.88, 1, v) + .003 * np.exp(-((T - 4) / 9.) ** 2))
    def paint(t): d = t["b"]; e_ = np.minimum(d, np.minimum(t["l"], t["r"])); w = .0105; T = -128 + 268 * t["u"]; q = sm(w + .004, w + .006, e_); return band(e_, w, .0024) + groove(e_ - w - .0014) + q * (groove((np.abs(T - 4) - 34 + 60 * (t["v"] - .5) ** 2) * .0014, .0016, .0012)), dict(steel=1, gold=trim(e_, w))
    add("cuisse", S, 13, [0, .35, .7, .9, 1], "thigh_l", paint, lips="blr", th=.006, mirror=True, away=np.array([kn[0], .75, t0[2]]))
    def S(u, v): la = np.radians(-88 + 176 * u); lo = (2 * v - 1); y = kn[1] + .006 + .070 * lo * -1 + .012 * lo * -1 * np.exp(-(la / .7) ** 2); r = .0735 + .013 * np.sqrt(np.clip(1 - lo * lo * .95, 0, 1)) + .011 * np.exp(-(la / .30) ** 2) * (1 - lo * lo); return np.stack([kn[0] + r * np.sin(la) * (.90 + .16 * np.exp(-((u - .85) / .2) ** 2) * (1 - lo * lo)), y, kn[2] - .012 + r * np.cos(la) * 1.02], -1)
    def paint(t): e_ = np.minimum(np.minimum(t["t"], t["b"]), np.minimum(t["l"], t["r"])); w = .0095; x = (t["u"] - .5) * .27; y = (t["v"] - .5) * .165; r = np.hypot(x, y) / .024; f_ = np.abs(x) - .030 - .25 * np.abs(y); return band(e_, w, .0024) + groove(e_ - w - .0014) + (r < 1) * (.004 * np.sqrt(np.clip(1 - (r / .62) ** 2, 0, 1)) + .002 * np.exp(-((r - .82) / .10) ** 2)) + (r >= 1) * sm(w, w + .004, e_) * groove(f_, .0016, .0014), dict(steel=1, gold=np.maximum(trim(e_, w), 1 - sm(.98, 1.03, r)))
    add("poleyn", S, 11, 7, {"thigh_l": .5, "calf_l": .5}, paint, lips="tblr", th=.006, lining="dark", mirror=True, away=kn - [0, 0, .02])
    cf_ = Field(bl.rays, s.V, s.region("calf", "foot"), kn, (0, -1, 0), F, ot, .05, kn[1] - an[1] + .0, nt=30, na=48, far=.13, st=2.6, sa=3.6); Lc = kn[1] - an[1]
    def S(u, v): T = -180 + 360 * u; bk = bump(np.abs(T), 180, 60); y0 = Lc * (.150 - .030 * bump(T, 0, 50) + .07 * bk); y1 = Lc * (.968 + .01 * bk); y = y0 + (y1 - y0) * v; return cf_.at(T, y, cf_.R(T, y) + .0075 + .004 * (1 - sm(0, .10, v)) + .007 * sm(.90, 1, v) + .007 * np.exp(-(T / 13.) ** 2))
    def paint(t): T = -180 + 360 * t["u"]; d = np.minimum(t["t"], t["b"]); w = .0105; q = sm(w + .004, w + .006, d); a = np.abs(T); seam = np.abs(a - 104) * .0010; yy = kn[1] - t["P"][..., 1]; ch_ = np.abs(yy - .098 - .052 * (1 - a / 70)); ch2 = np.abs(yy - .114 - .052 * (1 - a / 70)); fr_ = (a < 70) * q; return band(d, w, .0024) + groove(d - w - .0014) + q * groove(seam, .0018, .0016) + fr_ * (.0018 * trim(ch_, .0045) + groove(ch2, .0016, .0012)), dict(steel=1, dark=.6 * (a > 104) * q, gold=np.maximum(trim(d, w), fr_ * trim(ch_, .0045)))
    add("greave", S, 15, [0, .10, .26, .45, .66, .86, 1], "calf_l", paint, lips="tb", th=.006, mirror=True, away=np.array([kn[0], .3, kn[2] - .02]))
    fl = s.V[:, 1].min(); keep = {}
    s.sheet = lambda name, q, *a, **kw: keep.__setitem__("P", np.asarray(q)); ha, to = np.array([an[0], fl + .034, -.135]), np.array([an[0], fl + .024, .122]); s.boot("x", ha, to, fl, None, n=33, m=48); del s.sheet; B = keep["P"]; B = np.concatenate([B, B[:, :1]], 1); B = np.roll(B[:, :-1], 24, axis=1); B = np.concatenate([B, B[:, :1]], 1); B = gaussian_filter(np.concatenate([B[:, -9:-1], B, B[:, 1:9]], 1), (1.2, 1.2, 0), mode="nearest")[:, 8:-8]; B[..., 1] = np.maximum(B[..., 1], fl - .004); B[0, :, 0] = an[0]; sp = [RectBivariateSpline(np.linspace(0, 1, 33), np.linspace(0, 1, 49), B[..., q], kx=2, ky=2) for q in range(3)]
    def S(u, v): return np.stack([f.ev(v, u) for f in sp], -1)
    def toes(P): q = sm(.035, .085, P[:, 2]); return {"foot_l": 1 - q, "ball_l": q}
    def paint(t):
        z = t["P"][..., 2]; y = t["P"][..., 1] - fl; H = 0; up = sm(.004, .008, y)
        for q in (.020, .046, .072): d = z + .35 * np.abs(t["P"][..., 0] - an[0]) - q; H = H + groove(d, .0020, .0018) + .0012 * sm(-.012, 0, d) * (1 - sm(0, .001, d))
        return H * up, dict(steel=1, dark=1 - up, gold=trim(np.abs(z + .35 * np.abs(t["P"][..., 0] - an[0]) + .010), .0045) * up)
    add("sabaton", S, 13, [0, .04, .14, .28, .42, .56, .68, .79, .88, .95, 1], toes, paint, mirror=True, away=np.array([an[0], fl + .03, -.01]))
    return L

MOVES = ["Sword_Idle", "Walk_Loop", "Jog_Fwd_Loop", "Sword_Attack", "Punch_Cross", "Ult_DashStrike", "Spell_Simple_Shoot", "Hit_Chest", "Hit_Head", "Hit_Kneel", "Death01", "Defeat_Slump", "Dance_Loop"]
def elbow(s, C):
    """which way round the forearm (degrees, field angle) points outward when her elbow is bent"""
    b = s.b; a = []; i, u = b.jn.index("lowerarm_l"), b.jn.index("upperarm_l")
    for c, t in (("Sword_Idle", .3), ("Sword_Attack", .42), ("Hit_Kneel", .55), ("Jog_Fwd_Loop", .3)): M = b.mats(C, c, t); q = M[i][:3, :3].T @ (M[u][:3, :3] @ np.array([1., 0, 0])); a.append(math.degrees(math.atan2(-q[2], q[1])))
    print("[armour] outside of the bent elbow, degrees:", [round(x) for x in a]); r = np.radians(a); return math.degrees(math.atan2(np.sin(r).mean(), np.cos(r).mean()))

def neck(s):
    """bare skin only in the open throat; the rest of the neck and shoulders is her dark undersuit"""
    p = s.P[0]; c = p["V"][p["F"]].mean(1); nk = s.X["neck_01"][1]; m = p["m"]; front = (np.abs(c[:, 0]) < .052) & (c[:, 2] > -.02); m[(m == 0) & (c[:, 1] < nk + .055) & (c[:, 2] < -.02)] = 1; m[(m == 1) & front & (c[:, 1] > nk - .085)] = 0
def shoes(s): p = s.P[0]; ok = p["V"][p["F"]][:, :, 1].min(1) > s.V[:, 1].min() + .060; p["F"], p["m"] = p["F"][ok], p["m"][ok]      # her bare heels are inside the boots
def build(parts, side, C, out):
    s = bl.Model(); neck(s); shoes(s); s.elbow_out = elbow(s, C); L = plates(s); flats = {}; F0 = 24
    for dens in np.arange(3000, 500, -20.):                      # the finest texel size that still fits the sheet
        sz = {p.name: (max(8, int(p.W * dens * p.dens)) + 8, max(8, int(p.Hh * dens * p.dens)) + 8) for p in L}; sz.update({"flat_" + m: (F0, F0) for m in ORDER}); at = pack(sz, side)
        if at: break
    print(f"[armour] {len(L)} plates, {dens * 1.:.0f} texels a metre on a {side} sheet, {sum(a * b for a, b in sz.values()) / side ** 2:.0%} used")
    A = np.zeros((side, side, 3)); A[:] = MATERIAL["steel"][0]; N = np.zeros((side, side, 3)); N[..., 2] = 1; M = np.zeros((side, side, 2)); M[..., 0] = .8; M[..., 1] = .5; H = np.zeros((side, side)); n = {}
    for m in ORDER: x, y = at["flat_" + m]; A[y:y + F0, x:x + F0] = MATERIAL[m][0]; M[y:y + F0, x:x + F0] = MATERIAL[m][1:]; flats[m] = tuple((q + d) / side for q, d in zip((x, y, x + F0, y + F0), (6, 6, -6, -6)))
    for p in L:
        x, y = at[p.name]; w, h = sz[p.name]; r = p.raster(w - 8, h - 8); pad = lambda a: np.pad(a, ((4, 4), (4, 4)) + ((0, 0),) * (a.ndim - 2), mode="edge"); rgb, me, smo, nn, hh = map(pad, r); cav = np.clip((gaussian_filter(hh, 5) - hh) / .0012, -1, 1); rgb = rgb * (1 - .42 * np.clip(cav, 0, 1) + .10 * np.clip(-cav, 0, 1))[..., None]
        A[y:y + h, x:x + w] = rgb; M[y:y + h, x:x + w, 0] = me; M[y:y + h, x:x + w, 1] = smo; N[y:y + h, x:x + w] = nn; rect = ((x + 4) / side, (y + 4) / side, (x + w - 4) / side, (y + h - 4) / side); c = 0
        for q, (V, F, nv, uv) in enumerate(p.build(rect, flats)):
            c += len(F) * (2 if p.mirror else 1); wt = p.w(V) if callable(p.w) else p.w; k0 = len(s.P); s.add(p.name + ("" if q == 0 else "_in" if (p.lining and q == len(p.lips) + 1) else "_rim"), V, F, "steel", wt, p.mirror)
            for z, P in enumerate(s.P[k0:]): P.update(uv=uv, N=nv * ([-1, 1, 1] if z else [1, 1, 1]), tex="armour", m=np.full(len(F), MAT_ID))
        n[p.name] = c
    import clemence_head as ch; save = lambda a, f: ch.Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(out, f)); save(A, "armour_albedo.png"); save((N * .5 + .5) * 255, "armour_normal.png"); save(np.dstack([M * 255, np.zeros((side, side))]), "armour_mat.png")
    props(s, parts); return s, n
def props(s, parts):
    X = s.X; hr, h = X["hand_r"], X["hand_l"]; M = np.eye(4); M[:3, 0] = (0, 1, 0); M[:3, 1] = (-1, 0, 0); M[:3, 2] = (0, 0, 1); M[:3, 3] = (X["middle_01_r"][0] - .012, hr[1] - .030, X["middle_01_r"][2] + .010)
    s.glb(os.path.join(parts, "clemence_sword.glb"), M @ bl.yup(), "hand_r", "sword", {"clemence_sword": lambda q: np.where(q[:, 1] > .097, "blade", np.where(np.abs(q[:, 1] - .005) < .055, "leather", "gold"))})
    S = np.eye(4); S[:3, 0] = (1, 0, 0); S[:3, 1] = (0, -1, 0); S[:3, 2] = (0, 0, -1); S[:3, 3] = (X["middle_01_l"][0] - .012, h[1] + .064, h[2] + bl.GRIP); s.glb(os.path.join(parts, "clemence_shield.glb"), S @ bl.yup(), "lowerarm_l", "shield", {"shield_solid": lambda q: np.where(np.hypot(q[:, 0], q[:, 1]) < .146, "bronze", "gold"), "shield_lens": "glass"})

if __name__ == "__main__":
    OUT, parts = sys.argv[1:3]; side = int(sys.argv[sys.argv.index("--side") + 1]) if "--side" in sys.argv else 2048; os.makedirs(OUT, exist_ok=True); C = g.Clips(os.path.join(bt.BF, "../models/ubc_anims.glb")); s, n = build(parts, side, C, OUT)
    cut = os.path.join(OUT, "seen.npz")
    if os.path.exists(cut) and "--moves" not in sys.argv:        # cut_hidden.py's answer: which faces under the armour can ever be seen
        k.apply_cut(s.P, cut)
    if "--moves" in sys.argv:                                    # every move she makes, for cut_hidden.py
        mv = {"names": np.array([p["name"] for p in s.P])}; [mv.update({f"F{i}": p["F"]}) for i, p in enumerate(s.P)]
        for c, u in [(c, u) for c in MOVES for u in (.05, .18, .3, .42, .55, .68, .8, .9, .98)]: M = s.b.mats(C, c, u); mv.update({f"{c}@{u}|{i}": bt.skin(M, p["V"], p["J"], p["W"]).astype("f4") for i, p in enumerate(s.P)})
        M = bl.cardpose(s.b, C); mv.update({f"card|{i}": bt.skin(M, p["V"], p["J"], p["W"]).astype("f4") for i, p in enumerate(s.P)}); np.savez(os.path.join(OUT, "moves.npz"), **mv); sys.exit()
    sc = {"names": np.array([p["name"] for p in s.P])}; Ms = {f"{c}@{u}": s.b.mats(C, c, u) for c, u in bl.POSES}; Ms["card"] = bl.cardpose(s.b, C); Ms["bind"] = np.stack([np.eye(4)] * len(s.b.joints))
    for i, p in enumerate(s.P):
        sc.update({f"F{i}": p["F"], f"m{i}": p["m"], f"bind|{i}": p["V"]}); [sc.update({f"{q.lower() if q == 'UV' else q}{i}": p[q if q != "UV" else "uv"]}) for q in ("N", "UV") if (q if q != "UV" else "uv") in p]
        for q, M in Ms.items():
            if q != "bind": sc[f"{q}|{i}"] = bt.skin(M, p["V"], p["J"], p["W"]).astype("f4"); sc.update({f"{q}_N{i}": (bt.skin(M, p["V"] + p["N"] * .01, p["J"], p["W"]) - bt.skin(M, p["V"], p["J"], p["W"])) * 100} if "N" in p else {})
    import clemence_head as ch; save = lambda a, f: ch.Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, f)); bb = ch.make_head(bt.Body("Female"), log=lambda *a: None); save(ch.paint_skin(bb), "skin.png"); save(ch.paint_eyes(bb), "eyes.png"); save(ch.hair_map(), "hair.png")
    np.savez(os.path.join(OUT, "scene.npz"), **sc); rest = {p["name"]: len(p["F"]) for p in s.P if p.get("tex") != "armour"}; print("[armour] plates:", ", ".join(f"{a} {b}" for a, b in n.items()), "=", sum(n.values())); print("[armour] the rest:", rest, "=", sum(rest.values())); print("[armour] in all", sum(len(p["F"]) for p in s.P))
