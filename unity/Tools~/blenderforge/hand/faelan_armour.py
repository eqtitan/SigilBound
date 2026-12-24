"""Faelan Galeheart by hand (free; our own shapes on the CC0 base body, 2026-12-24).

    python faelan_armour.py OUT_DIR      then render_blockout.py; the plate kit, model class and sheet builder are hobb_armour's

An Epic hero, 15,000 to 19,000 triangles: bare chest (gorrum_armour's muscle()), layered feathers over both shoulders and down
his back, crossed straps, the war horn on his back, a broad-bladed spear in his right fist. A feather is painted once and
placed many times (Flock): each one is stiff and moves with the skin at its root, so nothing tears between them.
x is his left, z his front, y up, in the T-pose.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import hobb_armour as hb, armour_kit as k, gorrum_armour as go, silas_armour as si; from hobb_armour import *; from scipy.spatial import cKDTree
BODY = dict(height=1.05, head=1.05, shoulders=1.24, chest_w=1.20, chest_d=1.20, waist_w=1.10, waist_d=1.12, hips_w=1.08, hips_d=1.08, arm=1.0, arm_w=1.36, hand=1.16, leg=1.0, thigh_w=1.16, calf_w=1.18, foot=1.10, neck_w=1.38, neck=.90, jaw=5, cheeks=2, brow=-11, chin=3, nose=2, nose_w=2)
MATERIAL.clear(); MATERIAL.update(bronze=((148, 104, 56), .82, .46), bronze_d=((72, 48, 28), .74, .36), bronze_l=((206, 166, 98), .88, .56), steel=((120, 124, 122), .82, .48), steel_d=((62, 68, 68), .74, .40), edge=((186, 192, 188), .88, .56), leather=((92, 58, 36), 0, .34), leather_d=((48, 30, 21), 0, .28), leather_l=((136, 94, 58), 0, .36),
    cloth=((36, 57, 45), 0, .16), cloth_d=((20, 35, 29), 0, .14), cloth_l=((56, 82, 64), 0, .18), trouser=((54, 40, 30), 0, .15), fur=((122, 106, 87), 0, .12), fur_d=((92, 77, 62), 0, .10), fur_l=((152, 136, 113), 0, .14), pelt=((62, 45, 33), 0, .12), pelt_d=((40, 29, 22), 0, .10), pelt_l=((86, 64, 45), 0, .16),
    tan=((146, 101, 54), 0, .26), brown=((92, 58, 33), 0, .24), brown_d=((50, 32, 22), 0, .20), blue=((44, 55, 66), 0, .30), blue_d=((24, 29, 37), 0, .28), quill=((204, 176, 128), 0, .34), white=((214, 206, 190), 0, .24), orange=((196, 98, 34), 0, .26), bone=((158, 130, 92), 0, .36), bone_d=((92, 66, 42), 0, .30), bone_l=((188, 162, 122), 0, .46), dark=((20, 15, 12), 0, .10), wood=((104, 72, 44), 0, .30), wood_d=((56, 37, 24), 0, .24), hair=((62, 45, 33), 0, .12), hair_d=((34, 25, 19), 0, .10), hair_l=((92, 68, 48), 0, .18))
k.ORDER[:] = list(MATERIAL)
SHEET = (1560, 1560); GLOW = 0.; DARK = ("hair", "comb", "tail", "lock", "beard", "moustache", "kilt", "trousers", "boot", "belt", "strap", "pelt"); CALM = ("hair", "comb", "tail", "lock", "beard", "moustache", "pelt"); GLOWS = ()

class Faelan(go.Gorrum):
    def __init__(s): super().__init__(BODY)

class Flock(Plate):
    """one small painted plate laid down many times. Each instance: (S(u, v) -> points, outward(P) -> rough outside, both, weights by point); both: it shows its back too"""
    def __init__(s, name, S0, us, vs, paint, inst, th=.0015, **q):
        super().__init__(name, S0, us, vs, None, paint, away=(0, 0, -9), **q); s.inst = inst; U, V = s.grid(); n, m = U.shape; u, v = U.ravel(), V.ravel(); f0 = np.array([z for i in range(n - 1) for j in range(m - 1) for z in ([i * m + j, i * m + j + 1, (i + 1) * m + j + 1], [i * m + j, (i + 1) * m + j + 1, (i + 1) * m + j])]); e = 1e-3; vs_, fs, ns, js, ws, uv = [], [], [], [], [], []; at = 0
        for S, out, both, w in inst:
            P = S(u, v); du = S(np.clip(u + e, 0, 1), v) - S(np.clip(u - e, 0, 1), v); dv = S(u, np.clip(v + e, 0, 1)) - S(u, np.clip(v - e, 0, 1)); N = np.cross(du, dv); l = np.linalg.norm(N, axis=1, keepdims=True); bad = l[:, 0] < 1e-12; N = N / np.maximum(l, 1e-15); N[bad] = N[~bad].mean(0); N /= np.linalg.norm(N, axis=1, keepdims=True); o = out(P); sg = 1 if (N * o).sum() > 0 else -1; N = N * sg; e_ = P[f0]; cn = np.cross(e_[:, 1] - e_[:, 0], e_[:, 2] - e_[:, 0]); ok = np.linalg.norm(cn, axis=1) > 1e-10; f = f0[ok]; f = f if (cn[ok] * N[f[:, 0]]).sum() > 0 else f[:, ::-1]; J, W = w(P)
            for sd in ((1, -1) if both else (1,)): vs_.append(P if sd > 0 else P - N * th); fs.append((f if sd > 0 else f[:, ::-1]) + at); ns.append(N * sd); js.append(J); ws.append(W); uv.append(np.stack([u, v], -1)); at += len(P)
        s.VV, s.FF, s.NN, s.JJ, s.WW, s.UV = [np.concatenate(a) for a in (vs_, fs, ns, js, ws, uv)]; s.w = lambda V: (s.JJ, s.WW)
    def build(s, rect, flats): x0, y0, x1, y1 = rect; return [(s.VV, s.FF, s.NN, np.stack([x0 + (x1 - x0) * s.UV[:, 0], y0 + (y1 - y0) * s.UV[:, 1]], -1))]

leath, box, wear, cloth = si.leath, si.box, si.wear, si.cloth; full = lambda u: -180 + 360 * u; zig = lambda u, n, a: a * np.abs(((u * n) % 1) * 2 - 1)
FEATHER = lambda v: np.interp(v, [0, .06, .25, .55, .80, .92, 1], [.30, .55, .90, 1, .82, .52, .06])      # half width along its length
FU, FV = [0, .5, 1], [0, .22, .5, .76, .92, 1]
def feather_paint(col, dark, tip, tip0=.55, light=None, sd=0, bars=0.):
    """shaft, slanting barbs with a few splits, a darker root and its own tip colour"""
    def paint(t):
        a = t["u"] * 2 - 1; aa = np.abs(a); q = t["v"] * 1. - .16 * aa; barb = np.sin(q * 230 + 3 * fbm(q * 9, a * 2, 200 + sd)); sp = np.clip(fbm(q * 13 + sd, np.sign(a) * 3 + aa * .6, 201 + sd) * 2.2 - 1.0, 0, 1) * sm(.25, .8, aa); sh = np.exp(-(a / (.085 - .05 * t["v"])) ** 2); tp = sm(tip0 - .14, tip0 + .16, t["v"] + .10 * fbm(a * 2, t["v"] * 5, 202 + sd) - .12 * aa); br = bars * sm(.2, .7, np.sin(q * 34)) * (1 - tp)
        M = {col: 1, dark: np.clip(.22 * sm(.30, .0, t["v"]) + .12 * (barb < -.5) + .35 * sp + br + .30 * sm(.72, 1, aa), 0, .92)}
        if light: M[light] = np.clip(.16 * (barb > .5) * (1 - tp) + .25 * sm(.6, .2, aa) * sm(.2, .5, t["v"]) * (1 - tp), 0, .6)
        M[tip] = tp * np.clip(.92 - .35 * (barb < -.6), 0, 1); M["quill"] = .50 * sh * (1 - .7 * tp); return .0016 * sh + .0005 * barb - .0010 * sp, M
    return paint

def plates(s):
    X = s.X; L = []; F, Up = np.array([0, 0, 1.]), np.array([0, 1., 0]); hp, w1, w2, ch, nk = [X[n][1] for n in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01")]
    def add(name, S, us, vs, w, paint, inside=None, **q):
        p = Plate(name, S, us, vs, w, paint, away=(0, 0, 0), **q); ref = inside(p.P) if callable(inside) else np.asarray(inside, float)
        if ((p.P - ref) * p.n).sum() < 0: p.flip = not p.flip; p.n = -p.n; p.sn = [RectBivariateSpline(p.k, p.k, p.n[..., c], kx=1, ky=1) for c in range(3)]
        L.append(p); return p
    def flock(name, wd, ln, paint, inst, us=FU, vs=FV, **q): p = Flock(name, lambda u, v: np.stack([(u * 2 - 1) * wd * np.maximum(FEATHER(v), .3), -v * ln, .006 * (1 - (u * 2 - 1) ** 2)], -1), us, vs, paint, inst, **q); L.append(p); return p
    yax = lambda P: P * [0, 1, 0]; th = lambda u, a=0., b=180.: a + (b - a) * u; lw = lambda t, a: np.clip(.30 + .45 * fbm(t["l"] * 30, t["t"] * 40, a), 0, .75); rng = np.random.default_rng(12)
    tors = Field(rays, s.V, s.region("spine", "pelvis", "clavicle", "neck", "thigh"), (0, 0, -.005), Up, F, (1, 0, 0), hp - .16, nk + .02, nt=48, na=90, far=.40, sym=True, st=1.0, sa=1.2); s.tors = tors; belt_y = hp + .052; s.belt_y = belt_y
    def rooted(P):                                               # a stiff piece: all of it moves as the skin under its root
        J, W = s.skinw(P[:len(FU)].mean(0, keepdims=True)); return np.repeat(J, len(P), 0), np.repeat(W, len(P), 0)
    # ================= the crossed straps: one long and broad from each brooch to the far hip, dark stitched edges
    def strap(ya, Ta, yb, Tb, w=.062, lift=.008):
        def S(u, v): T = Ta + (Tb - Ta) * u; y = ya + (yb - ya) * u; o = (.5 - v) * w; sl = math.atan2(yb - ya, math.radians(Tb - Ta) * .2); T = T - np.degrees(o * math.sin(sl) / .2); y = y + o * math.cos(sl); return tors.at(T, y, tors.R(T, y) + lift + .003 * np.sin(np.pi * v))
        return S
    def paint(t): d = np.minimum(t["t"], t["b"]); st = np.abs((t["l"] / .011) % 1 - .5) < .28; return leath(t["P"]) * 1.4 + band(d, .008, .0016) + groove(d - .011, .0014, .0012) + .0009 * st * bump(d, .015, .0014), dict(leather=1, leather_d=np.maximum(.75 * trim(d, .008), lw(t, 8)), leather_l=.35 * st * bump(d, .015, .002) + .25 * np.clip(fbm(t["l"] * 12, t["t"] * 30, 9), 0, 1))
    ends = (nk - .035, belt_y + .045); tb = dict(lips="tb", th=.009, lip="leather_d")
    for nm, S in (("strap_a", strap(ends[0], -46, ends[1], 64, lift=.013)), ("strap_b", strap(ends[0], 46, ends[1], -64)), ("strap_c", strap(ends[0], -134, ends[1], -244)), ("strap_d", strap(ends[0], 134, ends[1], 244, lift=.013))): add(nm, S, 13, [0, .5, 1], s.skinw, paint, inside=yax, **tb)
    # ================= hips: a fur roll, the broad belt with a gold rim, the great round buckle
    G = np.linspace(0, 180, 73); hip = gaussian_filter(np.stack([tors.R(G, y) for y in np.linspace(belt_y - .05, belt_y + .04, 7)]).max(0), 3, mode="reflect"); hipR = lambda T: np.interp(np.abs((np.asarray(T) + 180) % 360 - 180), G, hip); strands = lambda t, sd, n: .0034 * fbm(t["u"] * n * 1.3 + .5 * t["v"], t["v"] * 1.5, sd) + .0022 * fbm(t["u"] * n * 3.1, t["v"] * 2.2, sd + 1)
    def furp(sd, n, a="fur"):
        def paint(t): h = strands(t, sd, n) * (.55 if a == "pelt" else 1); q = np.clip(h / .0026, -1, 1) * .40 + .7 * fbm(t["u"] * n * .35, t["v"] * 2.4, sd + 7); return h, {a: 1, a + "_d": np.clip(.36 - .5 * q + .35 * bump(t["v"], 0, .15), 0, .85), a + "_l": np.clip(.35 * q + .40 * sm(.5, 1, t["v"]) - .05, 0, .65)}
        return paint
    for nm, y0, hgt, bul, z_ in (("fur_top", .068, .034, .020, .010), ("fur_low", -.040, .040, .024, .016)):
        uf = np.linspace(0, 1, 15)
        def S(u, v, y0=y0, hgt=hgt, bul=bul, z_=z_): T = 180 * u; y = belt_y + y0 - .010 * bump(T, 0, 45) + hgt * (.5 - v) - zig(u, 7, z_) * sm(.5, 1, v); return tors.at(T, y, np.maximum(tors.R(T, y), hipR(T) - .012) + .002 + bul * np.sin(np.pi * np.clip(v * .85 + .07, 0, 1)) ** .7)
        add(nm, S, uf, [0, .3, .7, 1], "spine_01" if y0 > 0 else "pelvis", furp(20, 60), inside=yax, mid=True)
    def S(u, v): T = th(u); return tors.at(T, belt_y - .010 * bump(T, 0, 45) + .094 * (.5 - v), hipR(T) + .016 + .004 * np.sin(np.pi * v))
    def paint(t): d = np.minimum(t["t"], t["b"]); x = (t["l"] / .105 + .12) % 1; pl = sm(.0, .0014, np.minimum(np.minimum(x, 1 - x) * .105 - .028, d - .018)); st = np.sqrt(np.clip(1 - (((x - .5) * .105 - .0) ** 2 + (t["t"] - .047) ** 2) / .010 ** 2, 0, 1)); return leath(t["P"]) * 1.4 + band(d, .012, .003) + groove(d - .0145, .0016, .0014) + .0035 * pl + .003 * st, dict(leather_d=1, leather=lw(t, 6) * (1 - pl), bronze=np.maximum(trim(d, .012) * .85, pl), bronze_d=np.maximum(trim(d, .012), pl) * np.clip(.35 + .5 * fbm(t["l"] * 40, t["t"] * 40, 7), 0, .8), bronze_l=.7 * (st > .3))
    add("belt", S, np.array([0, 10, 24, 40, 58, 78, 98, 120, 140, 160, 180]) / 180, [0, .5, 1], "pelvis", paint, inside=yax, lips="tb", th=.012, lip="leather_d", mid=True)
    def round_(c, n, r, prof, up=Up):                            # a turned disc on point c looking along n; prof: (v, share of r, height)
        n = n / np.linalg.norm(n); b1 = np.cross(up, n); b1 /= np.linalg.norm(b1); b2 = np.cross(n, b1); vv, rr, hh_ = np.array(prof).T; return lambda u, v: c + n * np.interp(v, vv, hh_)[..., None] + (b1 * np.sin(2 * np.pi * u)[..., None] + b2 * np.cos(2 * np.pi * u)[..., None]) * (np.interp(v, vv, rr) * r)[..., None]
    def knot(sd, arms=3):                                        # engraved: a rim of cords round a whirl, the wind's sign
        def paint(t): a = 2 * np.pi * t["u"]; r = t["v"]; w = np.cos(arms * a - 9 * r + .5) * sm(.10, .2, r) * sm(.66, .60, r); rim = sm(.70, .74, r); cord = np.cos(a * 22 + r * 14); return .0022 * sm(-.1, .6, w) + .0016 * rim * cord * bump(r, .85, .08) - .002 * bump(r, .70, .025), dict(bronze=1, bronze_d=np.clip(.55 * sm(.2, -.5, w) * (r < .68) + .7 * bump(r, .70, .035) + .3 * rim * (cord < -.2) + .25 * fbm(np.cos(a) * r * 6, np.sin(a) * r * 6, sd), 0, .9), bronze_l=np.clip(.6 * sm(.2, .8, w) + .5 * bump(r, .93, .04) + .4 * rim * (cord > .3), 0, .8))
        return paint
    DISC = [(0, .03, .016), (.35, .40, .015), (.62, .66, .010), (.72, .74, .013), (.90, .95, .010), (1, 1., -.006)]; vd = [q[0] for q in DISC]
    c = np.array([0, belt_y - .012, float(hipR(0.)) + .020]); add("buckle", round_(c, F, .066, DISC), 21, vd, "pelvis", knot(12), inside=c - F * .1, dens=1.6)
    # ================= below the belt: the green kilt, a tabard of green cloth, feathers over both hips
    def drape(P): y = np.clip((belt_y - .03 - P[:, 1]) / .22, 0, 1); l = sm(-.17, .17, P[:, 0]); q = .945 * y ** .55 * (1 - .06 * (1 - sm(.0, .15, np.abs(P[:, 0])))) * (1 - .42 * sm(.0, -.10, P[:, 2])); return {"pelvis": 1 - q + 1e-6, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    hem = X["calf_l"][1] + .050; kr = lambda T, v: hipR(T) + .002 + (.052 + .014 * bump(T, 60, 50) + .030 * bump(T, 180, 75)) * v ** .7
    def S(u, v): T = th(u); y = belt_y - .025 + (hem - .010 * np.cos(np.radians(T * 8)) - belt_y + .025) * v; return tors.at(T, y, kr(T, v) + .009 * np.sin(np.radians(T * 9)) * v ** 1.4)
    def paint(t): H, d = cloth(t["P"]); T = th(t["u"]); e = t["b"]; w = .018; pl = np.sin(np.radians(T * 9)); key = np.abs(((t["l"] / .030) % 1) - .5) * 2; bd = trim(np.abs(e - .036), .010); return H + band(e, w, .0022) + .003 * pl * sm(.1, .6, t["v"]) + .0010 * bd, dict(cloth=1, cloth_d=np.clip(d * .7 + .5 * sm(.35, 0, t["v"]) - .35 * pl * t["v"] + .1, 0, .95), cloth_l=np.clip(.35 * pl * t["v"], 0, .4), tan=.55 * trim(e, w) + .5 * bd * (np.abs(key - np.clip((e - .026) / .020, 0, 1)) < .30))
    add("kilt", S, [0, .07, .15, .24, .34, .45, .56, .67, .78, .89, 1], [0, .25, .5, .75, 1], drape, paint, inside=yax, lips="b", th=.008, lip="cloth_d", lining="dark", mid=True)
    def S(u, v): T = (u * 2 - 1) * (15 + 3 * v); q = .03 + .90 * v; y = belt_y - .025 + (hem - belt_y + .025) * q - .030 * (1 - np.abs(u * 2 - 1)) * sm(.8, 1, v); return tors.at(T, y, kr(T, q) + .014 + .004 * np.sin((u * 3 + .2) * np.pi * 2) * v)
    def paint(t): H, d = cloth(t["P"]); e = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); f = np.sin((t["u"] * 3 + .2) * np.pi * 2); x, y = (t["u"] - .5) * .13, t["b"] - .085; r = np.hypot(x, y); a = np.arctan2(y, x); wh = np.cos(3 * a - r * 190) * (r < .040); rg = bump(r, .043, .0024); return H + band(e, .011, .002) + .002 * f * t["v"], dict(cloth=1, cloth_l=np.clip(.45 + .3 * f * t["v"], 0, .7) * (1 - d * .4), cloth_d=np.clip(.6 * sm(.25, 0, t["v"]) + .3 * d - .15 * f, 0, .9), tan=np.clip(.75 * trim(e, .011) + .7 * sm(.1, .5, wh) * sm(.040, .034, r) + .7 * rg, 0, .8))
    add("tabard", S, 7, [0, .25, .5, .75, .9, 1], drape, paint, inside=yax, lips="blr", th=.006, lip="cloth_d", lining="dark")
    brown = feather_paint("brown", "brown_d", "brown_d", .72, "tan", 1); gold = feather_paint("tan", "brown", "brown_d", .78, "quill", 2); blue = feather_paint("brown", "brown_d", "blue", .42, "tan", 3); blue2 = feather_paint("blue", "blue_d", "blue_d", .86, "blue", 4)
    def hipf(T0, q0, ln, wd, o, tilt=0.):                        # one feather hanging on the kilt
        def S(u, v): a = (u * 2 - 1) * wd * FEATHER(v); q = q0 + ln * v; r = kr(T0, np.clip(q, .02, 1)) + o + .010 * np.sin(np.pi * np.clip(v, 0, 1) * .8) - .006 * (u * 2 - 1) ** 2; T = T0 + np.degrees(a / .20) + tilt * v; return tors.at(T, belt_y - .030 + (hem - belt_y + .03) * q, r)
        return S
    hipw = lambda P: (lambda d: (np.array([[s.jn.index(n) for n in ("pelvis", "thigh_l", "thigh_r", "spine_01")]] * len(P)), np.repeat([[*(float(np.asarray(d[n]).ravel()[0]) if np.ndim(d[n]) else d[n] for n in ("pelvis", "thigh_l", "thigh_r")), 0.]], len(P), 0)))(drape(P[len(P) // 2:len(P) // 2 + 1]))
    lo, hi = [], []
    for sg in (1, -1):
        for i, T0 in enumerate(np.linspace(26, 174, 11)): lo.append((hipf(sg * (T0 + rng.uniform(-3, 3)), .16, .50 + rng.uniform(-.05, .05) - .10 * (T0 < 40), .037, .010 + .003 * (i % 2)), lambda P: P * [1, 0, 1], True, hipw))
        for i, T0 in enumerate(np.linspace(28, 168, 11)): hi.append((hipf(sg * (T0 + rng.uniform(-3, 3)), .02, .34 + rng.uniform(-.04, .04), .034, .019 + .003 * (i % 2)), lambda P: P * [1, 0, 1], False, hipw))
    flock("hip_low", .036, .20, blue, lo); flock("hip_top", .032, .14, gold, hi)
    # ================= the feather mantle: rows down both arms (great on his right, short on his left), pelt collar, a feathered back
    j, e, h = X["upperarm_l"], X["lowerarm_l"], X["hand_l"]; D = h[0] - j[0]; E = e[0] - j[0]; La = h[0] - e[0]; mz = lambda q: (lambda P: np.stack([P[..., 0], np.full(P.shape[:-1], q[1]), np.full(P.shape[:-1], q[2])], -1)); arm = {}
    for sd_ in "lr":
        jj = X["upperarm_" + sd_]; sx = 1 if sd_ == "l" else -1; arm[sd_] = Field(rays, s.V, s.region("spine_03", "clavicle", "neck", "upperarm_" + sd_, "lowerarm_" + sd_), jj, (sx, 0, 0), (0, 1, 0), (0, 0, 1), -.10, .30, nt=30, na=48, far=.24, st=1.6, sa=2.0)
    def armf(sd_, phi, x0, ln, wd, o, rise, tilt=0.):            # phi: 0 on top of the arm, 90 in front; x0 along it from the shoulder joint
        fl = arm[sd_]; r0 = float(np.maximum(fl.R(phi, x0), .050))
        def S(u, v): a = (u * 2 - 1) * wd * FEATHER(v); x = x0 + ln * v; r = np.maximum(np.maximum(fl.R(phi, x), .052), r0 * (1 - .30 * v)) + o + rise * v - .10 * a * a / wd + .010 * np.sin(np.pi * v); P_ = phi + np.degrees(a / np.maximum(r0 + o + rise * .5, .07)) + tilt * v; return fl.at(P_, x, r)
        return S
    ax_out = lambda sd_: (lambda P: (P - X["upperarm_" + sd_]) * [0, 1, 1])
    def blend(sd_, x):                                           # by how far out the root sits: the collar bone, then the arm
        q = float(sm(-.05, .10, x)) * .80; J = [s.jn.index(n) for n in ("spine_03", "clavicle_" + sd_, "upperarm_" + sd_, "Head")]; c_ = float(sm(-.13, -.05, x)); W = np.array([(1 - c_), c_ * (1 - q), c_ * q, 0.]); return lambda P: (np.tile(J, (len(P), 1)), np.tile(W, (len(P), 1)))
    R1, R2, R3, L2, L3 = [], [], [], [], []
    for rows, sd_ in ((((.095, 11, 108, .225, .040, .016, .026, "3", True), (.052, 11, 106, .195, .040, .022, .024, "3", False), (.012, 10, 100, .165, .038, .029, .022, "2", False), (-.026, 9, 90, .140, .035, .036, .018, "1", False), (-.064, 8, 74, .115, .032, .042, .014, "1", False), (-.098, 6, 56, .095, .028, .047, .010, "1", False)), "r"), (((.070, 10, 104, .195, .038, .016, .024, "3", True), (.028, 9, 100, .165, .036, .022, .022, "3", False), (-.012, 8, 90, .135, .034, .029, .018, "2", False)), "l")):
        for x0, n, sp, ln, wd, o, rise, kind, both in rows:
            for i, phi in enumerate(np.linspace(-sp, sp, n)):
                q = np.abs(phi) / 100; phi = phi + (sp / n if both or x0 in (.012, -.064) else 0) * .5; S = armf(sd_, phi + rng.uniform(-3, 3), x0 - .020 * q, ln * (1 - .12 * q) * rng.uniform(.93, 1.07), wd, o + .004 * (i % 2), rise, rng.uniform(-4, 4)); it = (S, ax_out(sd_), both, blend(sd_, x0)); {("r", "1"): R1, ("r", "2"): R2, ("r", "3"): R3, ("l", "2"): L2, ("l", "3"): L3}[sd_, kind].append(it)
    for sd_, x1 in (("r", .110), ("l", .085)):                   # what shows between their roots: more of the same, painted
        def S(u, v, sd_=sd_, x1=x1): phi = (u * 2 - 1) * (74 + 24 * sm(.2, .8, v)); x = -.030 + (x1 + .030) * v; return arm[sd_].at(phi, x, np.maximum(arm[sd_].R(phi, x), .052) + .013 - .010 * sm(.85, 1, v))
        def paint(t): q = (t["u"] * 13 + .5 * (np.floor(t["v"] * 4) % 2)) % 1 - .5; f = (t["v"] * 4) % 1; return -.002 * bump(np.abs(q), .5, .05), dict(brown_d=1, brown=np.clip(.85 + .3 * fbm(t["l"] * 90, t["t"] * 40, 23) - .5 * sm(.38, .5, np.abs(q)) - .3 * f, 0, .8))
        add("under_" + sd_, S, 13, [0, .33, .67, 1], s.skinw, paint, inside=mz(X["upperarm_" + sd_]), dens=.7)
    back1, back2 = [], []
    def backf(T0, y0, ln, wd, o, tilt):
        def S(u, v): a = (u * 2 - 1) * wd * FEATHER(v); y = y0 - ln * v; r = tors.R(T0, np.clip(y, belt_y, nk - .03)) + o + .030 * v + .008 * np.sin(np.pi * v) - .10 * a * a / wd; return tors.at(T0 + tilt * v + np.degrees(a / .17), y, r)
        return S
    for y0, n, sp, ln, wd, o, dst, both in ((nk - .200, 9, 54, .250, .040, .014, back2, True), (nk - .135, 9, 60, .220, .040, .022, back2, False), (nk - .080, 9, 64, .180, .038, .031, back1, False), (nk - .030, 9, 66, .140, .034, .040, back1, False)):
        for i, a in enumerate(np.linspace(-sp, sp, n)): dst.append((backf(180 + a + rng.uniform(-2, 2), y0 + .020 * (a / sp) ** 2, ln * (1 - .16 * (a / sp) ** 2) * rng.uniform(.93, 1.07), wd, o + .004 * (i % 2), a * .10), lambda P: P * [1, 0, 1], both, rooted))
    flock("feather_gold", .034, .165, gold, R1 + back1, dens=1.25); flock("feather_brown", .036, .19, brown, R2 + L2, dens=1.25); flock("feather_blue", .036, .215, blue, R3 + L3 + back2, dens=1.25)
    zc = X["neck_01"][2]; tri = s.F[np.array([d.startswith(("spine", "clavicle", "neck", "upperarm")) for d in s.dom])[s.F].all(1)]; bl = si.Ball((0, nk - .085, -.005), s.V, tri, -40, 70, far=.40, sg=1.6); s.bl = bl
    # what the feathers are sewn on: a short dark pelt over both shoulders, open in front between the brooches
    e1 = lambda T: np.interp(np.abs(T), [28, 45, 60, 80, 105, 130, 155, 180], [18, 12, 10, 16, 16, 6, -8, -12])
    def S(u, v): T = 30 + 300 * u; T = np.where(T > 180, T - 360, T); top = 74 - 22 * bump(np.abs(T), 28, 16); return bl.at(T, top + (e1(T) - top) * v, .012 + .016 * np.sin(np.pi * np.clip(v, 0, 1)) + .010 * sm(.45, .0, v))
    add("pelt", S, np.linspace(0, 1, 27), [0, .25, .5, .75, 1], s.skinw, furp(30, 90, "pelt"), inside=bl.c, lining="pelt_d", th=.006)
    def S(u, v):                                                 # its thick rolled collar, tufted at the lower edge
        T = 34 + 292 * u; T = np.where(T > 180, T - 360, T); b = np.pi * (1.10 * v - .10); en = sm(0, .06, u) * sm(1, .94, u); r = .030 * (.45 + .55 * en); e0 = 46 - 16 * bump(np.abs(T), 34, 22) - 6 * bump(np.abs(T), 180, 60); m = bl.at(T, e0, .016); dn = bl.dir(T, e0); up = bl.dir(T, e0 + 90); return m + dn * (np.sin(b) * r)[..., None] + up * (np.cos(b) * r * 1.35 - zig(u, 13, .014) * sm(.7, 1, v))[..., None]
    add("pelt_roll", S, np.linspace(0, 1, 27), [0, .25, .5, .75, 1], s.skinw, furp(34, 80, "pelt"), inside=bl.c)
    def S(u, v): T = -40 - 112 * u; el = 34 + 12 * np.sin(np.pi * u); return bl.at(T, el + 11 * (.5 - v), .050 + .010 * np.sin(np.pi * v) + .010 * sm(.5, 0, v))
    def paint(t): d = np.minimum(t["t"], t["b"]); w = np.cos((t["l"] / .032 + .30 * np.sin(t["t"] * 160)) * 6.28); return band(d, .006, .002) + .0014 * w * sm(.006, .009, d), dict(bronze=1, bronze_d=np.clip(.40 - .4 * w * sm(.006, .009, d) + .3 * fbm(t["l"] * 30, t["t"] * 30, 21), 0, .85), bronze_l=np.maximum(.8 * trim(d, .006), .4 * (w > .4)))
    add("mantle_rim", S, 15, [0, .33, .67, 1], s.skinw, paint, inside=bl.c, lips="tblr", th=.012, lip="bronze_d")
    for i, sg in enumerate((-1, 1)):                             # the two bronze brooches on the collar bones
        q = bl.at(np.array(sg * 37.), np.array(22.), .030); n = bl.dir(np.array(sg * 26.), np.array(4.)); add(f"brooch{i}", round_(q, n, .043, DISC), 17, vd, s.skinw, knot(13 + i, 3 if i else 4), inside=q - n * .1, dens=1.5)
    # the pendant on its cord: a small dark spear-leaf
    pc = tors.at(np.array(0.), np.array(nk - .105), np.array(float(tors.R(0., nk - .105)) + .010))
    def S(u, v): a = 2 * np.pi * u; r = np.interp(v, [0, .6, 1], [.03, .8, 1]); return pc + np.stack([np.sin(a) * r * .011, np.cos(a) * r * (.026 + .008 * (np.cos(a) < 0)), np.interp(v, [0, .5, .75, 1], [.008, .007, .005, -.004])], -1)
    add("pendant", S, 9, [0, .6, 1], "spine_03", lambda t: (0 * t["u"], dict(bronze=1, bronze_d=np.clip(.7 * sm(.7, .4, t["v"]), 0, 1), bronze_l=.6 * bump(t["v"], .75, .12))), inside=pc - F * .1, dens=1.4)
    def S(u, v): a = v * 2 - 1; x = (u - .5) * .006 + np.sign(a) * .062 * np.abs(a) ** 1.1; y = nk - .015 - .070 * (1 - np.abs(a) ** 1.5); T = np.degrees(np.arctan2(x, .13)); return tors.at(T, y, tors.R(T, y) + .005)
    add("cord", S, 2, 9, "spine_03", lambda t: (.0008 * np.sin(t["t"] * 900), dict(leather_d=1)), inside=yax, dens=.8)
    # ================= forearms: bronze-bound leather bracers between fur cuffs
    for sd_ in "l":
        af = Field(rays, s.V, s.region("upperarm_l", "lowerarm_l", "hand_l"), j, (1, 0, 0), (0, 1, 0), (0, 0, 1), .02, D * .97, nt=30, na=40, far=.18, st=1.4, sa=1.8)
        def S(u, v): T = full(u); x = E + La * (.22 + .68 * v); return af.at(T, x, np.maximum(af.R(T, x), .040) + .010 + .010 * (1 - v) ** 1.4 + .004 * (bump(v, .10, .05) + bump(v, .5, .05) + bump(v, .90, .05)))
        def paint(t): d = np.minimum(t["t"], t["b"]); bn = np.clip(sum(sm(.062, .052, np.abs(t["v"] - q)) for q in (.09, .50, .91)), 0, 1); rv = studs(t["l"], (t["v"] - np.round((t["v"] - .09) / .41) * .41 - .09) * La * .68, .034, .0042, .0026) * bn; seam = np.abs((t["u"] * 6) % 1 - .5) * .06; return leath(t["P"]) * 1.3 + .0030 * bn + rv + groove(seam + bn, .0016, .0014), dict(leather=1, leather_d=np.clip(lw(t, 17) + .5 * trim(seam, .003), 0, .9) * (1 - bn), bronze=bn, bronze_d=bn * np.clip(.40 + .5 * fbm(t["l"] * 40, t["t"] * 40, 18), 0, .8), bronze_l=.7 * (rv > .0004) + .35 * bn * bump((t["v"] - .09) % .41, .04, .012))
        add("bracer", S, 13, [0, .09, .16, .42, .5, .58, .84, .91, 1], "lowerarm_l", paint, inside=mz(j), lips="tb", th=.007, lip="bronze_d", mirror=True)
        for nm, a, b_, bul in (("cuff_top", .10, .26, .022), ("cuff_low", .86, .99, .017)):
            def S(u, v, a=a, b_=b_, bul=bul): T = full(u); x = E + La * (a + (b_ - a) * v) + (zig(u, 6, .012) * (v - .5) * 1.4); return af.at(T, x, np.maximum(af.R(T, x), .038) + .006 + bul * np.sin(np.pi * np.clip(.08 + .84 * v, 0, 1)) ** .8)
            add(nm, S, 13, [0, .3, .7, 1], "lowerarm_l", furp(26, 26), inside=mz(j), mirror=True)
    # ================= legs: trousers, bronze-bound boots with a fur cuff
    kn, an, t0 = X["calf_l"], X["foot_l"], X["thigh_l"]; Lt = t0[1] - kn[1]; Lc = kn[1] - an[1]; fl = s.V[:, 1].min(); lx = lambda P: np.stack([np.full(P.shape[:-1], kn[0]), P[..., 1], np.full(P.shape[:-1], kn[2])], -1); legs = s.region("thigh", "calf", "foot")
    lf = Field(rays, s.V, legs[(s.V[legs][..., 0] > 0).all(1)], t0, (0, -1, 0), F, (1, 0, 0), .05, t0[1] - an[1], nt=34, na=40, far=.18, st=2., sa=2.2)
    def S(u, v): T = full(u); y = Lt * .60 + (Lt + Lc * .36 - Lt * .60) * v; return lf.at(T, y, lf.R(T, np.maximum(y, Lt * .30)) + .005 + .016 * v * np.sin(np.pi * v) - (.026 + .028 * sm(70, 130, np.abs(T))) * sm(.85, .10, v))
    add("trousers", S, 13, [0, .2, .4, .6, .8, 1], ease(-kn[1] - .05, -kn[1] + .05, "thigh_l", "calf_l", 1, -1), lambda t: (cloth(t["P"])[0] + sum(.003 * np.exp(-((t["v"] - c - .04 * np.sin(np.radians(360 * t["u"] + p))) / .025) ** 2) for c, p in ((.45, 0), (.62, 120), (.80, 240))), dict(trouser=1, pelt_d=cloth(t["P"])[1] * .7)), inside=lx, mirror=True)
    def S(u, v): T = full(u); y = Lt + Lc * (.22 + .80 * v); return lf.at(T, y, lf.R(T, np.minimum(y, Lt + Lc * .86)) + .012 + .004 * bump(v, .8, .1))
    def paint(t): T = np.abs(full(t["u"])); cr = np.minimum(np.abs(((t["v"] * 5 + T / 62) % 1) - .5), np.abs(((t["v"] * 5 - T / 62) % 1) - .5)); lc = sm(.13, .07, cr); return leath(t["P"]) * 1.5 + .0032 * lc, dict(leather_d=1, leather=np.clip(.35 + .3 * fbm(t["l"] * 30, t["t"] * 30, 18), 0, .9) * (1 - lc), leather_l=.65 * lc)
    add("boot_shaft", S, 13, [0, .3, .6, .85, 1], "calf_l", paint, inside=lx, mirror=True)
    def S(u, v): T = full(u); y = Lt + Lc * (.14 + .15 * v) + zig(u, 6, .022) * v; return lf.at(T, y, lf.R(T, y) + .008 + .032 * np.sin(np.pi * np.clip(.12 + .75 * v, 0, 1)) ** .8)
    add("fur_cuff", S, 13, [0, .3, .65, 1], "calf_l", furp(26, 30), inside=lx, mirror=True, lining="fur_d", th=.004)
    def S(u, v): T = (u - .5) * 140 * (1 - .25 * v); y = Lt + Lc * (.30 + .56 * v + .05 * (1 - np.abs(u * 2 - 1)) * v); return lf.at(T, y, lf.R(T, y) + .022 + .012 * bump(T, 0, 16) + .006 * (1 - v))
    def paint(t): d = box(t); x, y = (t["u"] - .5) * .15, t["t"] - .062; r = np.hypot(x, y); wh = np.cos(3 * np.arctan2(y, x) - r * 210) * (r < .034); return band(d, .010, .003) + studs(t["l"], t["t"] - .018, .036, .004, .002) + .0018 * sm(0, .6, wh), dict(bronze=1, bronze_d=np.clip(lw(t, 19) + .15 + .4 * sm(0, -.6, wh), 0, .85), bronze_l=np.maximum(trim(d, .009) * .8, .5 * sm(.2, .7, wh)))
    add("shin", S, [0, .22, .5, .78, 1], [0, .5, 1], "calf_l", paint, inside=lx, lips="tblr", th=.009, lip="bronze_d", mirror=True)
    toe = X["ball_leaf_l"][2]; z0, z1 = an[2] - .083, toe + .020
    def S(u, v):
        a = np.radians(360 * u); z = z0 + (z1 - z0) * v; e_ = np.clip(1 - np.clip((v - .74) / .26, 0, 1) ** 2.8, 0, 1) ** .5 * np.clip(v / .07, 0, 1) ** .45; w = np.interp(v, [0, .2, .45, .72, 1], [.054, .058, .062, .070, .064]) * e_; h_ = np.interp(v, [0, .12, .36, .50, .70, 1], [.130, .146, .146, .110, .082, .066]) * (.25 + .75 * e_)
        x = -np.sin(a); y = (1 - np.cos(a)) / 2; sq = np.sign(x) * np.abs(x) ** .72; return np.stack([kn[0] + .007 + w * sq * (1 - .25 * sm(.5, 1, y)), fl + h_ * y ** .9, z], -1)
    def paint(t): y = t["P"][..., 1] - fl; sole = 1 - sm(.018, .020, y); z = t["v"]; lc = sum(bump(z, q, .016) for q in (.46, .56)) * (y > .03); return leath(t["P"]) * 1.5 + .003 * sole + .003 * lc + groove(np.abs(z - .72) * .28 * (y > .02) + (y <= .02), .0016, .0014), dict(leather_d=1, leather=np.clip(.30 + .4 * fbm(t["P"][..., 0] * 40, t["P"][..., 2] * 40, 15), 0, .8) * (1 - sole), leather_l=.6 * np.clip(lc, 0, 1), pelt_d=sole)
    add("boot", S, 13, [0, .06, .22, .42, .58, .72, .86, .95, 1], lambda P: (lambda q: {"foot_l": 1 - q, "ball_l": q})(sm(X["ball_l"][2] - .03, X["ball_l"][2] + .03, P[:, 2])), paint, inside=lambda P: np.stack([np.full(P.shape[:-1], kn[0]), np.full(P.shape[:-1], fl + .05), P[..., 2]], -1), mirror=True)
    head(s, add); beard(s, add); horn(s, add); spear(s, add, flock); return L

def hairp(sd, n, tip=.3):
    def paint(t): h = .0018 * fbm(t["u"] * n * 1.7 + .5 * fbm(t["u"] * 4, t["v"] * 2, sd + 2), t["v"] * 1.3, sd) + .0013 * fbm(t["u"] * n * 4.1, t["v"] * 1.8, sd + 1); q = np.clip(h / .0016, -1, 1); return h, dict(hair=1, hair_d=np.clip(.26 - .24 * q + tip * sm(.65, 1, t["v"]), 0, .85), hair_l=np.clip(.26 * q + .12, 0, .5))
    return paint

def head(s, add):
    """long hair swept straight back from a high brow, falling behind the ears to the shoulders"""
    X = s.X; hv = s.V[s.dom == "Head"]; top = hv[:, 1].max(); eye = s.b.parts[1]["V"]; ey = eye[:, 1].mean(); ez = eye[:, 2].max(); up = hv[hv[:, 1] > ey + .04]; zf, zb = up[:, 2].max(), hv[:, 2].min(); cz = (zf + zb) / 2; c = np.array([0, ey + .030, cz]); s.face = dict(ey=ey, ez=ez, by=top, cz=cz); hd = s.F[(s.dom[s.F] == "Head").any(1)]; ball = si.Ball(c, s.V, hd, -60, 90, far=.25, sg=.8); s.skull = ball; nk = X["neck_01"][1]
    line = lambda T: np.interp(np.abs(T), [0, 14, 30, 46, 58, 70, 80, 92, 104, 118, 140, 180], [27, 30, 33, 28, 14, -4, -20, 4, -4, -30, -42, -46]); s.hairline = line
    def strands(P, sd): a = np.arctan2(P[..., 0], P[..., 1] - c[1] + .05); zz = P[..., 2] - cz; w = .5 * fbm(a * 4, zz * 7, sd + 2); return .0017 * fbm(a * 15 + w, zz * 5, sd) + .0012 * fbm(a * 38 + w * 2, zz * 7, sd + 1)
    def S(u, v): T = 180 * u; el = 90 + (line(T) - 90) * v; return ball.at(T, el, .0040 + .0170 * (1 - v ** 5) * (1 - .35 * bump(T, 80, 25) * sm(.6, 1, v)) + .008 * bump(T, 0, 45) * bump(v, .62, .22) + .0035 * np.sin(np.radians(T * 7) + 2 * v) * sm(.15, .5, v) * sm(1, .85, v))
    def paint(t): h = strands(t["P"], 40); return h, dict(hair=1, hair_d=np.clip(.28 - h * 190 + .25 * sm(.93, 1, t["v"]), 0, .9), hair_l=np.clip(h * 200 + .10, 0, .5))
    add("hair", S, [0, .08, .16, .24, .31, .38, .44, .50, .57, .65, .76, .88, 1], [0, .22, .42, .60, .75, .88, .96, 1], "Head", paint, inside=c, mid=True)
    # locks combed back over the cap, so it does not read as a helmet: each starts at the hairline and dives in behind the crown
    for i, (a0, a1, ph1, w, o) in enumerate(((-58, -40, 128, 9.5, .013), (-37, -30, 142, 9, .017), (-17, -22, 120, 8.5, .019), (2, 5, 146, 9.5, .018), (21, 15, 126, 8.5, .020), (40, 34, 140, 9, .016), (60, 43, 124, 9.5, .013))):
        def at(a, ph, off):
            a, ph = np.radians(a), np.radians(ph); d = np.stack([np.sin(ph) * np.sin(a), np.sin(ph) * np.cos(a), np.cos(ph)], -1); return np.degrees(np.arctan2(d[..., 0], d[..., 2])), np.degrees(np.arcsin(np.clip(d[..., 1], -1, 1))), off
        pp = np.linspace(8, 90, 165); T_, el_, _ = at(np.full_like(pp, a0), pp, 0); ph0 = pp[np.argmax(el_ > line(T_) + .5)]
        def S(u, v, a0=a0, a1=a1, ph0=ph0, ph1=ph1, w=w, o=o, i=i): b = u * 2 - 1; q = w * np.interp(v, [0, .12, .5, .85, 1], [.45, .85, 1, .7, .15]); a = a0 + (a1 - a0) * v + b * q + 2.5 * np.sin(5 * v + i); T, el, _ = at(a, ph0 + (ph1 - ph0) * v, 0); return ball.at(T, el, .004 + (o + .009 * np.sin(np.pi * np.clip(v * 1.1, 0, 1))) * np.interp(v, [0, .12, .8, 1], [.35, .9, .95, .5]) - .009 * b * b)
        add(f"comb{i}", S, [0, .25, .5, .75, 1], [0, .1, .28, .5, .72, .9, 1], "Head", hairp(110 + 3 * i, 7), inside=c, dens=1.1)
    bt = lambda P: (lambda q: {"Head": 1 - q, "spine_03": q})(.62 * sm(X["Head"][1] + .05, nk + .02, P[:, 1])); axis_ = lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1); bl = s.bl; out = lambda P, need: np.maximum(1, need / np.maximum(np.linalg.norm(P - bl.c, axis=-1), 1e-6))
    def over(P, off):                                            # keep hair outside the shoulders and the pelt collar
        d = P - bl.c; T = np.degrees(np.arctan2(d[..., 0], d[..., 2])); el = np.degrees(np.arctan2(d[..., 1], np.hypot(d[..., 0], d[..., 2]))); need = np.linalg.norm(bl.at(T, np.clip(el, -30, 66), off) - bl.c, axis=-1); return bl.c + d * out(P, need)[..., None]
    def S(u, v): a = u * 2 - 1; T = 180 - a * 66; p0 = ball.at(T, np.full_like(T, -8.), .016); ye = nk - .010 + .035 * a * a - .012 * np.cos(a * 9); y = p0[..., 1] + (ye - p0[..., 1]) * v; r = np.interp(v, [0, .3, .65, 1], [1., 1.02, .98, .92]); P = np.stack([p0[..., 0] * r, y, cz + (p0[..., 2] - cz) * r], -1); w = .006 * np.sin(a * 13 + 3 * v) * sm(.2, .7, v); return over(P, .034 + w + .006 * np.sin(np.pi * v)) + np.stack([0 * a, 0 * a, -w], -1) * (v < .5)[..., None]
    add("tail", S, 15, [0, .2, .4, .6, .8, 1], bt, hairp(44, 30), inside=axis_, lining="hair_d", th=.010, lips="b", lip="hair_d")
    for i, (T0, w, ln, dx, dz) in enumerate(((96, .018, .190, -.004, .070), (108, .022, .180, -.008, .034), (126, .025, .190, -.010, -.004))):      # round locks behind the ear, the front one over the collar
        def mid(v, T0=T0, ln=ln, dx=dx, dz=dz): p0 = ball.at(np.full_like(v, T0), np.full_like(v, 8.), .004); return over(p0 + np.stack([-.006 * np.sin(np.pi * np.clip(v * 1.4, 0, 1)) + dx * sm(.45, 1, v) + .007 * np.sin(v * 8), -ln * v, dz * sm(.3, 1, v)], -1), .040)
        def S(u, v, w=w, mid=mid): a = 2 * np.pi * u; q = w * np.interp(v, [0, .12, .5, .8, 1], [.35, .85, 1, .75, .06]); return mid(v) + np.stack([np.cos(a) * q * .62, 0 * q, np.sin(a) * q], -1)
        kk = np.linspace(0, 1, 97); add(f"lock{i}", S, 8, [0, .12, .3, .5, .7, .86, 1], bt, hairp(50 + 3 * i, 7), inside=lambda P, m=mid: np.broadcast_to(m(kk)[:, None], P.shape), mirror=True)

def beard(s, add):
    """a full short beard: one body round the jaw from ear to ear, tufts on it, a moustache that runs into it"""
    X = s.X; cz = s.face["cz"]; ey = s.face["ey"]; ny = s.nose[1]; hd = s.F[(s.dom[s.F] == "Head").any(1)]; lip = ny - .040; hf = Field(rays, s.V, hd, (0, 0, cz), (0, 1, 0), (0, 0, 1), (1, 0, 0), ny - .088, ey + .03, nt=36, na=72, far=.20, sym=True, st=.8, sa=1.0); jaw = ny - .070; ax_ = lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1)
    yt = lambda T: np.interp(np.abs(T), [0, 10, 18, 30, 48, 66, 84], [lip - .013, lip - .012, lip + .004, lip + .010, lip + .020, ey - .020, ey + .006]); yb = lambda T: np.interp(np.abs(T), [0, 20, 40, 60, 84], [ny - .134, ny - .130, ny - .112, ny - .082, ey - .035])
    def shell(T, v, o=0.): y = yt(T) + (yb(T) - yt(T)) * v; r = hf.R(T, np.maximum(y, jaw)); full_ = .0015 + .026 * np.sin(np.pi * np.clip(.05 + .62 * v, 0, 1)) ** .9 * (1 - .55 * sm(40, 80, np.abs(T))); dn = np.clip((jaw - y) / .09, 0, 1); r = (r + full_ + o) * (1 - .22 * dn ** 1.7); T_ = np.radians(T); return np.stack([np.sin(T_) * r, y, cz + np.cos(T_) * r], -1)
    def S(u, v): return shell((u * 2 - 1) * 84, v)
    add("beard", S, 19, [0, .12, .3, .5, .7, .87, 1], "Head", hairp(60, 34), inside=ax_, dens=1.35)
    for i, (T0, v0, v1, w) in enumerate(((-46, .18, 1.05, .017), (-29, .22, 1.10, .020), (-10, .30, 1.15, .021), (9, .28, 1.18, .021), (28, .22, 1.12, .020), (47, .18, 1.05, .017))):
        def S(u, v, T0=T0, v0=v0, v1=v1, w=w): q = v0 + (v1 - v0) * v; b = u * 2 - 1; ww = w * np.interp(v, [0, .2, .6, .9, 1], [.4, .95, 1, .5, .05]); return shell(T0 * (1 - .12 * v) + np.degrees(b * ww / .085), q, .002 + .010 * np.sin(np.pi * np.clip(v * .95 + .05, 0, 1)) * (1 - b * b) - .003 * b * b)
        add(f"beard_lock{i}", S, [0, .5, 1], [0, .25, .5, .75, .92, 1], "Head", hairp(64 + 2 * i, 6), inside=ax_, dens=1.2)
    def S(u, v): b = 1 - 2 * u; x = .002 + .040 * v; w = np.interp(v, [0, .25, .6, .9, 1], [.0055, .0090, .0095, .0070, .003]); y = lip + .0165 + .003 * np.sin(np.pi * np.clip(v * 1.4, 0, 1)) - .030 * v ** 1.8 + b * w; T = np.degrees(np.arctan2(x, .10)); r = hf.R(T, np.maximum(y, jaw)); p = np.stack([x, y, cz + r * np.cos(np.radians(T)) + .001 + .0085 * (1 - b * b)], -1); return p
    add("moustache", S, [0, .33, .67, 1], [0, .25, .5, .75, 1], "Head", hairp(80, 6), inside=lambda P: P * [1, 1, 0] + [0, 0, cz], mirror=True, dens=1.6)

def tube(C, r, q):
    """a round body along the points C with radius r, both by q in 0..1: S(u, v) and its centre line"""
    T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); N = np.zeros_like(C); n = np.cross(T[0], [0, 0, 1.]); n /= np.linalg.norm(n)
    for i, t in enumerate(T): n = n - t * (n @ t); n /= np.linalg.norm(n); N[i] = n
    B = np.cross(T, N); at = lambda A, v: np.stack([np.interp(v, q, A[:, i]) for i in range(3)], -1)
    def S(u, v): a = 2 * np.pi * u; R = np.interp(v, q, r); return at(C, v) + (np.cos(a) * R)[..., None] * at(N, v) + (np.sin(a) * R)[..., None] * at(B, v)
    return S, lambda v: at(C, v)

def horn(s, add):
    """the war horn across his back, its mouth above his right shoulder"""
    X = s.X; nk = X["neck_01"][1]; from scipy.interpolate import CubicSpline
    K = np.array([(-.300, .262, -.105), (-.225, .160, -.150), (-.150, .035, -.200), (-.060, -.085, -.232), (.050, -.150, -.236), (.140, -.120, -.216), (.170, -.035, -.190)]) + [0, nk, 0]; kq = np.r_[0, np.cumsum(np.linalg.norm(np.diff(K, axis=0), axis=1))]; kq /= kq[-1]; q = np.linspace(0, 1, 160); C = CubicSpline(kq, K)(q); r = np.interp(q, [0, .03, .10, .22, .40, .65, .88, 1], [.108, .099, .080, .064, .049, .034, .021, .016]); r = gaussian_filter(r, 3, mode="nearest"); S, mid = tube(C, r, q); s.horn = (C, q); bands = (.035, .20, .235, .52, .90)
    def rad(v): return .005 * sum(sm(.026, .018, np.abs(v - b)) for b in (.035, .215, .52, .92))
    def S1(u, v): c = mid(v); p = S(u, v); d = p - c; return p + d / np.linalg.norm(d, axis=-1, keepdims=True) * rad(v)[..., None]
    def paint(t): bn = np.clip(sum(sm(.026, .021, np.abs(t["v"] - b)) for b in (.035, .215, .52, .92)), 0, 1); a = t["u"]; w = np.cos((a * 11 + t["v"] * 60) * 2 * np.pi); gr = fbm(a * 9, t["v"] * 40, 90); rg = fbm(a * 3, t["v"] * 14, 91); cr = bump(np.min([np.abs(np.abs(t["v"] - b) - .020) for b in (.035, .215, .52, .92)], 0), 0, .003); return .0012 * gr * (1 - bn) + .0014 * bn * w + .001 * cr, dict(bone=1, bone_d=np.clip(.22 + .45 * gr + .45 * rg + .55 * sm(.45, 1, t["v"]) + .5 * bump(np.min([np.abs(np.abs(t["v"] - b) - .028) for b in (.035, .215, .52, .92)], 0), 0, .006), 0, .92) * (1 - bn), bone_l=np.clip(.30 * rg + .3 * sm(.4, .1, t["v"]), 0, .5) * (1 - bn), bronze=bn, bronze_d=bn * np.clip(.40 - .4 * w + .3 * gr, 0, .8), bronze_l=np.clip(.6 * cr * bn + .2 * (w > .5) * bn, 0, .7))
    kk = np.linspace(0, 1, 97); add("horn", S1, 15, [0, .012, .058, .064, .13, .185, .195, .235, .245, .31, .38, .44, .495, .50, .54, .545, .60, .66, .72, .78, .84, .895, .945, 1], "spine_03", paint, inside=lambda P: np.broadcast_to(mid(kk)[:, None], P.shape), dens=1.1)
    m0 = C[0]; dr = C[0] - C[8]; dr /= np.linalg.norm(dr); b1 = np.cross(dr, [0, 0, 1.]); b1 /= np.linalg.norm(b1); b2 = np.cross(dr, b1)
    def S(u, v): a = 2 * np.pi * u; rr, hh = np.interp(v, [0, .16, .30, .7, 1], [.113, .115, .098, .056, .004]), np.interp(v, [0, .16, .30, .7, 1], [-.004, .008, .004, -.070, -.120]); return m0 + dr * hh[..., None] + (b1 * np.cos(a)[..., None] + b2 * np.sin(a)[..., None]) * rr[..., None]
    add("horn_mouth", S, 15, [0, .16, .30, .7, 1], "spine_03", lambda t: (.0006 * fbm(t["u"] * 9, t["v"] * 5, 92), dict(bronze=1, bronze_l=.7 * bump(t["v"], .16, .08), bronze_d=.5 * bump(t["v"], .30, .05), bone_d=sm(.31, .34, t["v"]), dark=np.clip(sm(.32, .85, t["v"]) * 1.1, 0, 1))), inside=m0 - dr * .5, dens=.9)

def spear(s, add, flock):
    """the chieftain's spear: a wrapped haft through his right fist, a broad hooked blade, two feathers at its neck"""
    X = s.X; hr = X["hand_r"]; g0 = np.array([X["middle_01_r"][0], hr[1] - .039, X["middle_01_r"][2] + .012]); s.grip = g0; zz = [-.640, -.636, -.590, -.575, -.10, .30, .560, .572, .640, .652, .720]; rr = [.002, .010, .021, .0145, .0155, .0155, .0150, .0215, .0225, .0170, .0150]; kq = np.linspace(0, 1, 11)
    def S(u, v): z = np.interp(v, kq, zz); r = np.interp(v, kq, rr); a = 2 * np.pi * u; return np.stack([g0[0] + np.cos(a) * r, g0[1] + np.sin(a) * r, g0[2] + z], -1)
    def paint(t): z = t["P"][..., 2] - g0[2]; gp = np.clip(1. * (np.abs(z) < .10) + (np.abs(z - .33) < .05) + (np.abs(z + .36) < .045), 0, 1); q = np.abs((z / .017 + t["u"]) % 1 - .5) * 2; nk_ = (z > .566) * 1.; pm = (z < -.578) * 1.; cd = np.abs((z / .0095 + t["u"]) % 1 - .5) * 2; gr = np.sin((t["u"] * 7 + fbm(t["u"] * 5, z * 7, 80)) * 6.28); return np.where(gp > 0, .0020 * np.sqrt(np.clip(1 - q ** 2, 0, 1)), .0008 * gr) * (1 - nk_) + nk_ * .0020 * np.sqrt(np.clip(1 - cd ** 2, 0, 1)), dict(wood=1, wood_d=np.clip(.35 - .3 * gr, 0, .8) * (1 - gp), leather_d=gp, leather=gp * .75 * (1 - q), bronze=np.clip(pm + nk_, 0, 1), bronze_l=nk_ * .6 * (1 - cd), bronze_d=pm * .4 + nk_ * .6 * sm(.6, 1, cd))
    add("haft", S, 9, kq, "hand_r", paint, inside=lambda P: np.stack([np.full(P.shape[:-1], g0[0]), np.full(P.shape[:-1], g0[1]), P[..., 2]], -1), dens=.8)
    vb = [0, .10, .20, .30, .38, .50, .65, .80, .92, 1]; zb = np.interp(vb, [0, 1], [.690, 1.110]); up_ = [.016, .020, .040, .128, .082, .070, .064, .047, .022, .001]; dn = [.016, .020, .030, .050, .064, .070, .064, .046, .022, .001]; bow = [0, 0, 0, .002, .004, .004, .004, .008, .014, .020]      # the upper edge carries the hook
    for i, sg in enumerate((-1, 1)):                             # two faces, each with a ridge down the middle and ground edges
        def S(u, v, sg=sg): a = u * 2 - 1; y = np.where(a > 0, np.interp(v, vb, up_), np.interp(v, vb, dn)) * a + np.interp(v, vb, bow); z = np.interp(v, vb, zb) - .085 * bump(v, .30, .07) * np.clip(a, 0, 1) ** 1.8; t = .0115 * (1 - np.abs(a)) * np.interp(v, [0, .85, 1], [1.2, 1, .2]) + .0006; return g0 + np.stack([sg * t, y, z], -1)
        def paint(t): a = t["u"] * 2 - 1; aa = np.abs(a); gd = sm(.66, .70, aa); sw = np.cos(9 * t["v"] * 6.28 * .55 - 4.2 * aa * np.sign(a + 1e-9)) * sm(.62, .52, aa) * sm(.16, .24, t["v"]) * sm(.80, .70, t["v"]) * sm(.10, .16, aa); nick = np.clip(fbm(t["v"] * 34, a * 3, 95) * 1.6 - .8, 0, 1); return -.0012 * bump(aa, .68, .03) + .0014 * sm(.1, .7, sw) + .0010 * bump(aa, 0, .05) - .0008 * nick, dict(steel=1, steel_d=np.clip(.28 + .4 * fbm(t["v"] * 12, a * 5, 96) + .35 * sm(.3, -.5, sw) * (aa < .6), 0, .85) * (1 - gd), edge=np.clip(gd * (.85 - .5 * nick) + .5 * bump(aa, 0, .05), 0, 1), cloth_l=.15 * sm(.3, .8, sw))
        add(f"blade{i}", S, [0, .17, .5, .83, 1], vb, "hand_r", paint, inside=g0 + [-sg * .3, 0, .85], dens=1.0)
    hand = lambda P: (np.tile([s.jn.index("hand_r"), 0, 0, 0], (len(P), 1)), np.tile([1., 0, 0, 0], (len(P), 1))); fz = g0 + [0, -.018, .610]
    def hang(sx, tz, ln, wd, off):
        def S(u, v): a = (u * 2 - 1) * wd * FEATHER(v); d = np.array([sx * .20, -1, tz]); d /= np.linalg.norm(d); w = np.cross(d, [1., 0, 0]); w /= np.linalg.norm(w); return fz + np.array([sx * off, 0, 0]) + d * (ln * v)[..., None] + w * a[..., None] + np.stack([sx * .012 * np.sin(np.pi * v), 0 * v, 0 * v], -1)
        return S
    flock("spear_white", .021, .20, feather_paint("white", "fur", "brown_d", .84, None, 6), [(hang(-1, -.30, .205, .021, .014), lambda P: P * 0 + [-1., 0, 0], True, hand), (hang(1, .12, .170, .019, .014), lambda P: P * 0 + [1., 0, 0], True, hand)]); flock("spear_orange", .020, .19, feather_paint("orange", "brown", "brown_d", .82, "tan", 7), [(hang(-1, .10, .180, .020, .019), lambda P: P * 0 + [-1., 0, 0], True, hand), (hang(1, -.22, .195, .020, .019), lambda P: P * 0 + [1., 0, 0], True, hand)])

def thin(s):
    """skin that shows: face, ears and throat, chest, back and arms down to the bracers, the fists"""
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; f = s.face; c = V[F].mean(1); d = s.dom[F]; hn = np.isin(d, [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb"))]).any(1); o = c - s.skull.c; T = np.degrees(np.arctan2(o[:, 0], o[:, 2])); el = np.degrees(np.arctan2(o[:, 1], np.hypot(o[:, 0], o[:, 2]))); hd_ = (d == "Head").any(1)
    face = hd_ & (c[:, 1] > s.nose[1] - .085) & (el < s.hairline(T) + 17) & ~((np.abs(T) > 125) & (c[:, 1] < f["ey"])); bod = ~hd_ & ~hn & (c[:, 1] > s.belt_y - .01) & (np.abs(c[:, 0]) < s.X["lowerarm_l"][0] + (s.X["hand_l"][0] - s.X["lowerarm_l"][0]) * .30) | hd_ & ~face & (c[:, 1] < s.nose[1] - .080)
    for name, part, keep, share, m, tex in (("face", p, face, .70, 0, "skin"), ("body", p, bod, 1., 0, "skin"), ("hands", p, hn, .44, 0, "skin"), ("eyes", b.parts[1], None, .36, 7, "eyes")):
        FF = part["F"] if keep is None else part["F"][keep]; uv = ch.uv_of(b, 2 if part is p else 1); V2, F2, J2, W2, U2 = decimate(part["V"], FF, part["J"], part["W"], uv, share, len(b.jn)); N = ch.normals(V2, F2)
        if name == "body": n_ = ch.normals(V, F); N = n_[cKDTree(V).query(V2)[1]]
        s.P.append(dict(name=name, V=V2, F=F2, J=J2, W=W2, uv=U2, N=N, tex=tex, m=np.full(len(F2), m)))
def build(parts, side, C, out): return hb.build(parts, side, C, out, "faelan", Faelan, plates, thin, GLOWS)

def paint_skin(s, size=2048):
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; N = ch.normals(V, F); A, m = ch.raster(ch.uv_of(b, 2), F, np.c_[V, N, s.V0, s.N0], size); q = A[m]; x, y, z, nx, ny, nz = q[:, :6].T; P0, N0 = q[:, 6:9], q[:, 9:12]; N0 = N0 / np.maximum(np.linalg.norm(N0, axis=1, keepdims=True), 1e-9); ax = np.abs(x); C = np.tile(np.array([150., 100, 74]), (len(q), 1)); ey, nose, cz = s.face["ey"], s.nose, s.face["cz"]; ex = np.abs(b.parts[1]["V"][:, 0]).mean(); hd = sm(nose[1] - .10, nose[1] - .08, y) * sm(.12, .09, ax); lip = nose[1] - .040
    def mix(col, a): a = np.clip(a, 0, 1)[:, None]; C[:] = C * (1 - a) + np.array(col, float) * a
    _, fi = go.muscle(P0, N0); H = np.zeros((size, size)); H[m] = fi; H = ch.spread(H[..., None], m, 10)[..., 0]; s.skin_h = H; cav = (gaussian_filter(H, 9) - H)[m]; cav2 = (gaussian_filter(H, 26) - H)[m]
    mix((178, 124, 92), .45 * sm(.2, .9, ny)); mix((104, 63, 46), .40 * sm(-.2, -.9, ny)); mix((80, 45, 33), np.clip(cav / .0016, 0, .55)); mix((92, 54, 39), np.clip(cav2 / .0030, 0, .50)); mix((188, 134, 100), np.clip(-cav2 / .0050, 0, .45)); mix((166, 98, 72), .28 * np.clip(fbm(P0[:, 0] * 16, P0[:, 1] * 16 + P0[:, 2] * 12, 50) * 1.6, 0, 1))
    hairy = np.clip(.5 + fbm(P0[:, 0] * 90 + 20 * P0[:, 1], P0[:, 1] * 46, 57) * 1.2, 0, 1); mix((70, 44, 30), .30 * hairy * sm(.12, .02, np.abs(P0[:, 0])) * (N0[:, 2] > .2) * bump(P0[:, 1], 1.39, .055)); mix((70, 44, 30), .28 * hairy * sm(.030, .004, np.abs(P0[:, 0])) * (N0[:, 2] > .2) * sm(1.40, 1.30, P0[:, 1]))
    nip = np.exp(-(((np.abs(P0[:, 0]) - .098) / .011) ** 2 + ((P0[:, 1] - 1.335) / .009) ** 2) ** 2) * (N0[:, 2] > .3); mix((104, 58, 45), .7 * nip)
    e = lambda cx, cy, rx, ry: hd * np.exp(-(((ax - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)) * (z > cz); ln = lambda x0, y0, x1, y1, w, X_=None: (lambda t: hd * (z > cz) * np.exp(-(np.hypot((ax if X_ is None else X_) - x0 - (x1 - x0) * t, y - y0 - (y1 - y0) * t) / w) ** 2))(np.clip((((ax if X_ is None else X_) - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2), 0, 1)); hr = .5 + .5 * np.sin(x * 2600 + 6 * fbm(x * 90, y * 60, 53))
    mix((168, 92, 68), .5 * e(0, nose[1] + .004, .020, .016)); mix((160, 88, 66), .35 * e(.048, ey - .034, .020, .014)); mix((92, 55, 42), .70 * e(ex, ey + .004, .026, .016)); mix((86, 48, 36), .6 * e(ex + .004, ey - .018, .020, .004)); mix((82, 46, 34), .8 * ln(.005, ey + .012, .006, ey + .030, .0022)); mix((104, 64, 48), .30 * ln(.030, nose[1] + .010, .046, nose[1] - .016, .006)); mix((60, 32, 24), .8 * e(.012, nose[1] - .012, .006, .004)); mix((192, 138, 106), .5 * e(0, nose[1] + .024, .005, .016)); mix((186, 132, 100), .35 * e(.044, nose[1] + .018, .016, .010)); mix((104, 64, 47), .35 * sum(ln(0, ey + q, .030, ey + q + .003, .0016) for q in (.046, .057)))
    mix((142, 78, 62), .85 * e(0, lip, .024, .0075)); mix((60, 28, 22), .85 * e(0, lip + .0005, .024, .0016)); hair = np.array([62, 38, 25]); mix(hair * .8, .98 * ln(.009, ey + .0080, .034, ey + .0205, .0066) * (.65 + .35 * hr)); mix(hair * .8, .9 * ln(.034, ey + .0218, .053, ey + .0140, .0054))
    mix((168, 96, 78), .95 * ln(-.036, ey + .042, -.027, ey + .006, .0023, x)); mix((110, 56, 44), .55 * ln(-.0385, ey + .040, -.0295, ey + .008, .0012, x)); mix((190, 122, 100), .9 * ln(-.026, ey - .014, -.021, ey - .034, .0020, x))      # the scar through his right brow
    mix(hair, .80 * hd * sm(lip + .016, lip - .006, y) * sm(.020, .040, ax) * (z > cz - .04)); mix(hair, .8 * hd * sm(lip - .008, lip - .018, y) * (z > cz)); o = np.stack([x, y, z], 1) - s.skull.c; T = np.degrees(np.arctan2(o[:, 0], o[:, 2])); el = np.degrees(np.arctan2(o[:, 1], np.hypot(o[:, 0], o[:, 2]))); mix(hair, hd * (y > nose[1] - .05) * sm(-6.5, -.8, el - s.hairline(T) + 5 * fbm(T * .55, el * .10, 58)))
    C[:] = (C * .90 + C.mean(1, keepdims=True) * .10) * (1.0 + .16 * sm(nose[1] - .10, nose[1] - .06, y) * sm(cz, cz + .03, z))[:, None]; C *= (1 + .05 * fbm(x * 220, y * 220 + z * 200, 51))[:, None]; img = np.zeros((size, size, 3)); img[m] = C; return ch.spread(img, m, 8)
def paint_eyes(s, size=256):
    img = hb.paint_eyes(s, size); w = np.clip((img[..., 0] - img[..., 2] * 1.6) / 40, 0, 1)[..., None]; img = img * np.array([.98, 1.0, 1.04]); return img * (1 - w) + np.array([112., 128, 96]) * w      # grey-green eyes
def cardpose(s, C):
    """the card's stance: the spear slanting up across him from his right fist, his left fist low"""
    b = s.b; L = b.locals_(C, "Sword_Idle", 0.); keep = [n for n in b.jn if n.startswith(("index", "middle", "ring", "pinky", "thumb"))]; G = b.globals_([b.rest[i] if n in b.jn and n not in keep else L[i] for i, n in enumerate(b.names)])
    aim(b, G, "upperarm_r", "lowerarm_r", (-.55, -1, -.05)); aim(b, G, "lowerarm_r", "hand_r", (.42, -.45, .80)); aim(b, G, "upperarm_l", "lowerarm_l", (.55, -1, -.05)); aim(b, G, "lowerarm_l", "hand_l", (.22, -1, .34)); aim(b, G, "thigh_l", "calf_l", (.15, -1, .03)); aim(b, G, "thigh_r", "calf_r", (-.15, -1, 0)); twist(b, G, "lowerarm_r", "hand_r", (0, 0, 1), (.80, .68, .25)); return np.stack([G[q] @ b.IBM[i] for i, q in enumerate(b.joints)])
if __name__ == "__main__": preview(sys.argv[1], "faelan", build, paint_skin, paint_eyes, cardpose, POSES)
