"""Silas Penumbra by hand (free; our own shapes on the CC0 base body, 2026-12-24).

    python silas_armour.py OUT_DIR      then render_blockout.py; the plate kit, model class and sheet builder are hobb_armour's

A Rare hero, 12,000 to 15,000 triangles: bare head with swept-back hair, a rolled cowl over a short mantle, cloak, long tunic,
the great key in his right fist and the moon shield on his left arm. x is his left, z his front, y up, in the T-pose.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import hobb_armour as hb, armour_kit as k; from hobb_armour import *; from scipy.spatial import cKDTree
BODY = dict(height=1.03, head=1.0, shoulders=1.17, chest_w=1.12, chest_d=1.14, waist_w=1.0, waist_d=1.02, hips_w=1.04, hips_d=1.04, arm=1.0, arm_w=1.16, hand=1.10, leg=1.0, thigh_w=1.08, calf_w=1.10, foot=1.06, neck_w=1.18, neck=.95, jaw=4, cheeks=1, brow=-3, chin=2, nose=2, nose_w=2)
MATERIAL.clear(); MATERIAL.update(steel=((104, 102, 116), .78, .42), steel_d=((52, 50, 60), .72, .36), edge=((142, 139, 156), .82, .44), tunic=((40, 38, 43), 0, .22), tunic_d=((20, 19, 24), 0, .16), trim=((98, 92, 102), 0, .30), cloak=((27, 25, 33), 0, .16), cloak_d=((18, 17, 22), 0, .12), cowl=((68, 63, 72), 0, .20), cowl_d=((32, 29, 35), 0, .14),
    leather=((62, 51, 46), 0, .34), leather_d=((37, 30, 28), 0, .28), trouser=((28, 27, 33), 0, .15), hair=((17, 15, 18), 0, .30), hair_d=((13, 11, 14), 0, .28), goatee=((22, 19, 22), 0, .06), hair_l=((36, 32, 39), 0, .40), iron=((52, 50, 62), .80, .46), moon=((122, 119, 130), .22, .14), moon_d=((52, 50, 60), .22, .12), glow=((206, 186, 255), 0, .5))
k.ORDER[:] = list(MATERIAL)
SHEET = (1560, 1560); GLOW = .50; DARK = ("hair", "lock", "tail", "belt", "trousers", "boot", "cloak", "skirt", "apron", "shield_back", "arm_loop", "goatee"); CALM = ("hair", "lock", "tail", "goatee"); GLOWS = ("moon", "brooch")

class Silas(hb.Model):
    def __init__(s):
        super().__init__(BODY); s.tree = cKDTree(s.V); p = s.b.parts[2]; s.pJ, s.pW = p["J"], p["W"]
    def skinw(s, P):
        """cloth that lies on him moves as the skin under it: the blend of the twelve nearest skin points"""
        d, i = s.tree.query(P, k=12); a = 1 / (d + .02) ** 2; a /= a.sum(1, keepdims=True); full = np.zeros((len(P), len(s.jn))); r = np.arange(len(P)); bad = [s.jn.index(n) for n in ("Head", "neck_01")]; to = s.jn.index("spine_03")
        for q in range(12):
            for z in range(4): np.add.at(full, (r, s.pJ[i[:, q], z]), a[:, q] * s.pW[i[:, q], z])
        full[:, to] += full[:, bad].sum(1); full[:, bad] = 0; J = np.argsort(-full, 1)[:, :4]; W = np.take_along_axis(full, J, 1); return J, W / W.sum(1, keepdims=True)

class Ball:
    """the body seen from a point inside: radius by angle from the front (degrees, to his left) and elevation"""
    def __init__(s, c, V, F, e0, e1, far=.3, nT=72, ne=36, sg=1.2):
        s.c = np.asarray(c, float); s.T = np.linspace(-180, 180, nT + 1); s.e = np.linspace(e0, e1, ne); TT, ee = np.meshgrid(s.T, s.e); d = rays(np.tile(s.c, (TT.size, 1)), s.dir(TT, ee).reshape(-1, 3), V, F, far).reshape(TT.shape); d = np.fmax(d, d[:, ::-1])
        for q in d:
            b = np.isnan(q)
            if b.any() and not b.all(): q[b] = np.interp(s.T[b], s.T[~b], q[~b])
        for j in range(d.shape[1]):
            b = np.isnan(d[:, j]); d[b, j] = np.interp(s.e[b], s.e[~b], d[~b, j]) if (~b).any() else far
        q = gaussian_filter(d[:, :-1], sg, mode=("nearest", "wrap")); q = q + 1.4 * gaussian_filter(np.maximum(d[:, :-1] - q, 0), 1.2, mode=("nearest", "wrap")); q = np.c_[q, q[:, :1]]; s.f = RectBivariateSpline(s.e, s.T, q, kx=1, ky=1)
    def dir(s, T, e): T, e = np.broadcast_arrays(np.radians(np.asarray(T, float)), np.radians(np.asarray(e, float))); return np.stack([np.sin(T) * np.cos(e), np.sin(e), np.cos(T) * np.cos(e)], -1)
    def at(s, T, e, off=0.): T, e = np.broadcast_arrays(np.asarray(T, float), np.asarray(e, float)); return s.c + (s.f.ev(np.clip(e, s.e[0], s.e[-1]), (T + 180) % 360 - 180) + off)[..., None] * s.dir(T, e)

def cloth(P, a=1.):
    x, y, z = np.moveaxis(P, -1, 0); return a * .0010 * fbm(x * 40 + z * 26, y * 13, 1) + a * .0006 * fbm(x * 90, y * 70 + z * 60, 2), np.clip(.30 + .30 * fbm(x * 14 + z * 9, y * 12, 3) + .25 * fbm(x * 45, y * 38 + z * 30, 4), 0, 1)
leath = lambda P: .0004 * fbm(P[..., 0] * 160, P[..., 1] * 160 + P[..., 2] * 130, 5); box = lambda t: np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["t"], t["b"])); wear = lambda t, a, b=0: np.clip(.35 + .5 * fbm(t["l"] * 18, t["t"] * 18, a) + .3 * fbm(t["l"] * 70, t["t"] * 9, b or a + 1), 0, .8)

def plates(s):
    X = s.X; L = []; F, Up = np.array([0, 0, 1.]), np.array([0, 1., 0]); hp, w1, w2, ch, nk = [X[n][1] for n in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01")]
    def add(name, S, us, vs, w, paint, inside=None, **q):
        p = Plate(name, S, us, vs, w, paint, away=(0, 0, 0), **q); ref = inside(p.P) if callable(inside) else np.asarray(inside, float)
        if ((p.P - ref) * p.n).sum() < 0: p.flip = not p.flip; p.n = -p.n; p.sn = [RectBivariateSpline(p.k, p.k, p.n[..., c], kx=1, ky=1) for c in range(3)]
        L.append(p); return p
    yax = lambda P: P * [0, 1, 0]; th = lambda u, a=0., b=180.: a + (b - a) * u
    # ================= the tunic's upper half: close to a broad chest, a flat placket down the middle
    tors = Field(rays, s.V, s.region("spine", "pelvis", "clavicle", "neck", "thigh"), (0, 0, -.005), Up, F, (1, 0, 0), hp - .14, nk + .02, nt=40, na=72, far=.40, sym=True, st=2.0, sa=2.2); s.tors = tors; belt_y = hp + .060; s.belt_y = belt_y
    body = lambda T, y: tors.R(T, y) + .013 + .010 * bump(np.abs(T), 28, 24) * bump((y - belt_y) / (nk - belt_y), .68, .16); ty0, ty1 = nk + .004, belt_y - .030
    def S(u, v): T = th(u); y = ty0 - .025 * bump(T, 0, 40) + (ty1 - ty0 + .025 * bump(T, 0, 40)) * v; return tors.at(T, y, body(T, y))
    def paint(t):
        T = th(t["u"]); q = (t["P"][..., 1] - belt_y) / (nk - belt_y); H, d = cloth(t["P"]); x = np.abs(t["P"][..., 0]); fr = sm(60, 40, T); fold = sum(.0052 * np.exp(-((q - c - .0011 * (T - 60) * sl) / .020) ** 2) * bump(T, m, 26) for c, sl, m in ((.10, .4, 55), (.20, .8, 90), (.34, 1.1, 75), (.06, .2, 120), (.45, 1.2, 105)))
        pl = fr * sm(.026, .024, x); return H + fold + .0022 * pl + groove(np.abs(x - .0205) * fr + (1 - fr), .0014, .0010) + groove(x * fr + (1 - fr), .0016, .0014), dict(tunic=1, tunic_d=np.clip(d * .7 - 60 * fold + .6 * sm(.10, 0, q) + .5 * bump(x, .029, .004) * fr, 0, .95), trim=.55 * pl * (1 - bump(x, 0, .003)))
    spine = lambda P: (lambda y: {"spine_03": sm(w2 + .01, ch + .02, y), "spine_02": sm(w1 + .01, w2 + .01, y) * (1 - sm(w2 + .01, ch + .02, y)), "spine_01": sm(belt_y + .015, belt_y + .09, y) * (1 - sm(w1 + .01, w2 + .01, y)), "pelvis": 1 - sm(belt_y + .015, belt_y + .09, y) + 1e-6})(P[:, 1])
    add("shirt", S, np.array([0, 6, 14, 24, 36, 50, 66, 84, 104, 126, 150, 180]) / 180, [0, .10, .22, .34, .46, .58, .72, .86, 1], spine, paint, inside=yax, mid=True)
    # ================= belt with a round-cornered buckle, its hanging end, the dagger
    G = np.linspace(0, 180, 73); hip = gaussian_filter(np.stack([body(G, y) for y in np.linspace(belt_y - .03, belt_y + .03, 5)]).max(0), 3, mode="reflect"); hipR = lambda T: np.interp(np.abs((np.asarray(T) + 180) % 360 - 180), G, hip)
    def S(u, v): T = th(u); return tors.at(T, belt_y - .010 * bump(T, 0, 50) + .058 * (.5 - v), hipR(T) + .010 + .003 * np.sin(np.pi * v))
    def paint(t): d = np.minimum(t["t"], t["b"]); return leath(t["P"]) + groove(d - .007, .0016, .0014) + studs(t["l"], t["t"] - .029, .070, .0045, .0022), dict(leather=1, leather_d=np.maximum(.8 * trim(d, .004), np.clip(.3 + .4 * fbm(t["l"] * 40, t["t"] * 40, 6), 0, .6)))
    add("belt", S, np.array([0, 12, 28, 46, 66, 90, 114, 138, 160, 180]) / 180, 2, "pelvis", paint, inside=yax, lips="tb", th=.010, lip="leather_d", mid=True)
    c = np.array([0, belt_y - .010, float(hipR(0.)) + .017])
    def S(u, v): a, b = u * 2 - 1, 1 - 2 * v; return c + np.stack([a * .040, b * .039, .005 - .009 * np.abs(a) ** 2.5 - .003 * b * b], -1)
    def paint(t): d = box(t); w = .011; x, y = (t["u"] - .5) * .080, (t["v"] - .5) * .078; ton = (np.abs(y) < .0045) * (x > -.030); return band(d, w, .004, .003) + .003 * ton, dict(leather=1, leather_d=.6, steel=np.maximum(trim(d, w), ton), edge=.7 * np.maximum(trim(d, w), ton))
    add("buckle", S, 5, 3, "pelvis", paint, inside=c - F * .1, lips="tblr", th=.009, lip="steel", dens=1.7)
    Td = 40.; c2 = tors.at(np.array(Td), np.array(belt_y - .02), np.array(float(hipR(Td)) + .030)); d2 = tors.dir(np.array(Td)); e2 = np.array([d2[2], 0, -d2[0]]); hang = np.array([.12, -1, 0.]) @ np.stack([e2, Up, d2]); hang /= np.linalg.norm(hang); sd2 = np.cross(hang, d2)
    def blade(prof, z0):                                         # a flat body of rounded section along the hanging line: (length, half width, half depth)
        ls, wd, dp = np.array(prof).T; kk = np.linspace(0, 1, len(ls))
        def S(u, v): a = 2 * np.pi * u; l, w, h_ = [np.interp(v, kk, q) for q in (ls, wd, dp)]; return c2 + z0 * d2 + l[..., None] * hang + (np.cos(a) * w)[..., None] * sd2 + (np.sin(a) * h_)[..., None] * d2
        return S, kk
    ln = lambda P: c2 + ((P - c2) @ hang)[..., None] * hang
    S, kk = blade([(.010, .019, .009), (.030, .022, .010), (.150, .017, .009), (.205, .009, .006), (.212, .002, .002)], .004); add("sheath", S, 7, kk, "pelvis", lambda t: (leath(t["P"]) + .002 * trim(t["t"], .024) + .002 * trim(t["b"], .030), dict(leather=1, leather_d=wear(t, 7), steel=np.maximum(trim(t["t"], .024), trim(t["b"], .030)))), inside=ln)
    S, kk = blade([(.012, .030, .008), (.002, .030, .009), (-.002, .012, .009), (-.030, .013, .010), (-.062, .011, .009), (-.072, .015, .012), (-.084, .002, .002)], .006); add("dagger", S, 7, kk, "pelvis", lambda t: (.0014 * np.sin(t["t"] * 900) * bump(t["v"], .55, .16), dict(leather_d=1, steel=1 - bump(t["v"], .55, .20) > .5, edge=.4 * (np.abs(t["v"] - .08) < .06))), inside=ln)
    # ================= the tunic's skirt: open in front over a darker layer, to the knee
    def drape(P): y = np.clip((belt_y - .03 - P[:, 1]) / .22, 0, 1); l = sm(-.21, .21, P[:, 0]); q = .95 * y ** .55 * (1 - .42 * (1 - sm(.0, .17, np.abs(P[:, 0])))); return {"pelvis": 1 - q + 1e-6, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    hem = X["calf_l"][1] + .050
    def S(u, v): T = th(u, 9, 180) - 3 * v * (1 - u); y = belt_y - .020 + (hem + .010 * np.cos(np.radians(T * 6)) - belt_y + .020) * v; return tors.at(T, y, hipR(T) + .002 + (.046 + .016 * bump(T, 60, 50) + .022 * bump(T, 180, 75)) * v ** .8 + .008 * np.sin(np.radians(T * 9)) * v ** 1.4)
    def paint(t): H, d = cloth(t["P"]); e = np.minimum(t["b"], t["l"]); w = .017; T = th(t["u"], 9, 180); return H + band(e, w, .0022) + groove(e - w - .001, .0014, .0012) + .003 * np.sin(np.radians(T * 9)) * sm(.1, .6, t["v"]), dict(tunic=1, tunic_d=np.clip(d * .8 + .5 * sm(.35, 0, t["v"]) - .35 * np.sin(np.radians(T * 9)) * t["v"], 0, .95), trim=.75 * trim(e, w))
    add("skirt", S, [0, .05, .11, .17, .23, .30, .37, .44, .51, .58, .65, .72, .79, .86, .93, 1], [0, .15, .3, .48, .65, .82, .92, 1], drape, paint, inside=yax, lips="bl", th=.008, lip="tunic_d", lining="tunic_d", mid=True)
    def S(u, v): T = th(u, 0, 24); y = belt_y - .02 + (hem + .02 - belt_y) * v; return tors.at(T, y, hipR(T) - .010 + .044 * v ** .9)
    add("apron", S, 3, 4, drape, lambda t: (cloth(t["P"])[0] + band(t["b"], .015, .002), dict(trouser=1, tunic=np.clip(cloth(t["P"])[1] * .6, 0, 1), trim=.5 * trim(t["b"], .015))), inside=yax, lining="trouser", mid=True)
    # ================= arms: full sleeves, a banded cuff over the glove
    j, e, h = X["upperarm_l"], X["lowerarm_l"], X["hand_l"]; D = h[0] - j[0]; E = e[0] - j[0]; La = h[0] - e[0]; mz = lambda P, q=j: np.stack([P[..., 0], np.full(P.shape[:-1], q[1]), np.full(P.shape[:-1], q[2])], -1)
    af = Field(rays, s.V, s.region("upperarm", "lowerarm", "hand"), j, (1, 0, 0), (0, 1, 0), (0, 0, 1), .02, D * .97, nt=30, na=40, far=.16, st=1.8, sa=2.4)
    x0, x1 = -.035, E + La * .72
    def S(u, v): T = -180 + 360 * u; x = x0 + (x1 - x0) * v; r = np.maximum(af.R(T, np.clip(x, .05, 9)), .050) + .010 + .013 * np.sin(np.pi * np.clip(v, 0, 1)) + .010 * bump(v, .84, .08) - .012 * sm(.95, 1, v) - .036 * sm(.17, 0, v) + .006 * np.sin(np.radians(T * 3) + 9 * v) * sm(.3, .6, v); return af.at(T, x, r)
    def paint(t): H, d = cloth(t["P"]); T = -180 + 360 * t["u"]; f = sum(.0036 * np.exp(-((t["v"] - c - .05 * np.sin(np.radians(T + p))) / .020) ** 2) for c, p in ((.44, 30), (.53, 160), (.61, 80), (.72, 220), (.82, 10), (.90, 140))); return H + 1.5 * f, dict(tunic=1, tunic_d=np.clip(.75 * d - 70 * f + .25 + .35 * (f < .0010) * sm(.35, .6, t["v"]), 0, .9))
    add("sleeve", S, 15, [0, .07, .16, .28, .38, .46, .53, .60, .68, .76, .84, .92, 1], ease(e[0] - .045, e[0] + .045, "upperarm_l", "lowerarm_l", 0), paint, inside=mz, mirror=True)
    def S(u, v): T = -180 + 360 * u; x = E + La * (.62 + .34 * v); return af.at(T, x, np.maximum(af.R(T, x), .036) + .009 + .012 * (1 - v) ** 1.5)
    def paint(t): d = np.minimum(t["t"], t["b"]); q = np.abs((t["v"] * 4) % 1 - .5); return leath(t["P"]) + band(d, .009, .0024) + .0016 * (q < .30) - .001 * bump(q, .42, .05), dict(leather=1, leather_d=np.clip(wear(t, 9) * .7 + .5 * bump(q, .45, .08), 0, .9), trim=.35 * trim(d, .009))
    add("cuff", S, 15, [0, .25, .5, .75, 1], "lowerarm_l", paint, inside=mz, lips="t", th=.007, lip="leather_d", mirror=True)
    # ================= legs: trousers into high boots with a turned cuff
    t0, kn, an = X["thigh_l"], X["calf_l"], X["foot_l"]; Lt = t0[1] - kn[1]; Lc = kn[1] - an[1]; fl = s.V[:, 1].min(); lx = lambda P: np.stack([np.full(P.shape[:-1], kn[0]), P[..., 1], np.full(P.shape[:-1], kn[2])], -1)
    legs = s.region("thigh", "calf", "foot"); lf = Field(rays, s.V, legs[(s.V[legs][..., 0] > 0).all(1)], t0, (0, -1, 0), F, (1, 0, 0), .05, t0[1] - an[1], nt=34, na=40, far=.16, st=2.2, sa=2.6)
    def S(u, v): T = -180 + 360 * u; y = Lt * .60 + (Lt + Lc * .34 - Lt * .60) * v; return lf.at(T, y, lf.R(T, np.maximum(y, Lt * .30)) + .004 + .014 * v * np.sin(np.pi * v) - (.022 + .020 * sm(70, 130, np.abs(T))) * sm(.85, .10, v))
    add("trousers", S, 14, [0, .2, .4, .6, .8, 1], ease(-kn[1] - .05, -kn[1] + .05, "thigh_l", "calf_l", 1, -1), lambda t: (cloth(t["P"])[0] + sum(.003 * np.exp(-((t["v"] - c - .04 * np.sin(np.radians(360 * t["u"] + p))) / .025) ** 2) for c, p in ((.42, 0), (.62, 120), (.82, 240))), dict(trouser=1, tunic=cloth(t["P"])[1] * .5)), inside=lx, mirror=True)
    def S(u, v): T = -180 + 360 * u; y = Lt + Lc * (.16 + .86 * v); return lf.at(T, y, lf.R(T, np.minimum(y, Lt + Lc * .97)) + .009 + .013 * (1 - sm(.13, .20, v)) + .004 * bump(v, .82, .08) + .004 * bump(v, .7, .06))
    def paint(t): d = t["t"]; cuff = 1 - sm(.150, .158, t["v"]); st = sum(bump(t["v"], q, .018) for q in (.42, .66)); return leath(t["P"]) * 1.5 + .003 * cuff + groove(d - .006, .0014, .001) + .003 * st, dict(leather_d=1, leather=np.clip(.5 * cuff + .5 * st + .3 * fbm(t["l"] * 30, t["t"] * 30, 14) + .2, 0, .9))
    add("boot_shaft", S, 15, [0, .13, .19, .35, .5, .65, .8, 1], "calf_l", paint, inside=lx, lips="t", th=.009, lip="leather", mirror=True)
    toe = X["ball_leaf_l"][2]; z0, z1 = an[2] - .078, toe + .018
    def S(u, v):
        a = np.radians(360 * u); z = z0 + (z1 - z0) * v; e_ = np.clip(1 - np.clip((v - .74) / .26, 0, 1) ** 2.4, 0, 1) ** .5 * np.clip(v / .07, 0, 1) ** .45; w = np.interp(v, [0, .2, .45, .72, 1], [.052, .054, .054, .060, .054]) * e_; h_ = np.interp(v, [0, .12, .36, .50, .70, 1], [.135, .150, .150, .105, .074, .056]) * (.25 + .75 * e_)
        x = -np.sin(a); y = (1 - np.cos(a)) / 2; sq = np.sign(x) * np.abs(x) ** .72; return np.stack([kn[0] + .006 + w * sq * (1 - .25 * sm(.5, 1, y)), fl + h_ * y ** .9, z], -1)
    def paint(t): y = t["P"][..., 1] - fl; sole = 1 - sm(.016, .018, y); z = t["v"]; return leath(t["P"]) * 1.5 + .003 * sole + .002 * bump(z, .50, .02) * (y > .04) + groove(np.abs(z - .72) * .28 * (y > .02) + (y <= .02), .0016, .0014), dict(leather_d=1, leather=np.clip(.25 + .4 * fbm(t["P"][..., 0] * 40, t["P"][..., 2] * 40, 15), 0, .7) * (1 - sole), trouser=sole)
    add("boot", S, 15, [0, .06, .22, .42, .58, .72, .86, .95, 1], lambda P: (lambda q: {"foot_l": 1 - q, "ball_l": q})(sm(X["ball_l"][2] - .03, X["ball_l"][2] + .03, P[:, 2])), paint, inside=lambda P: np.stack([np.full(P.shape[:-1], kn[0]), np.full(P.shape[:-1], fl + .05), P[..., 2]], -1), mirror=True)
    mantle(s, add); head(s, add); beard(s, add); key(s, add); shield(s, add); return L

def mantle(s, add):
    """the rolled cowl, the short mantle over both shoulders, the brooch, the pendant and the cloak"""
    X = s.X; F = np.array([0, 0, 1.]); nk = X["neck_01"][1]; zc = X["neck_01"][2]; tors = s.tors; tri = s.F[np.array([d.startswith(("spine", "clavicle", "neck", "upperarm")) for d in s.dom])[s.F].all(1)]; bl = Ball((0, nk - .085, -.005), s.V, tri, -40, 70, far=.40, sg=1.6); s.bl = bl; full = lambda u: -180 + 360 * u
    e0 = lambda T: 62 + 0 * T; e1 = lambda T: (lambda a: np.interp(a, [0, 25, 55, 80, 105, 130, 155, 180], [-20, -13, 4, 15, 15, 4, -17, -24]))(np.abs(T))      # it ends on the arms' upper side, for the T-pose lifts them level
    fold = lambda T, v: .006 * np.sin(np.radians(T * 4) + 5 * v + 1.2 * np.sin(np.radians(T * 2))) * sm(.1, .6, v)
    def S(u, v): T = full(u); return bl.at(T, e0(T) + (e1(T) - e0(T)) * v, .026 + .010 * np.sin(np.pi * v) + .008 * bump(np.abs(T), 90, 45) * sm(.2, .6, v) + fold(T, v) + .004 * sm(.8, 1, v))
    def paint(t): H, d = cloth(t["P"]); T = full(t["u"]); dT = (T + 38 + 180) % 360 - 180; pull = np.sin(26 * (t["v"] - .35) / (1 + np.abs(dT) / 60) + 1.5 * np.sin(np.radians(T * 2))) * bump(dT, 0, 120); H = H + .0022 * pull; d = np.clip(d - .32 * pull, 0, 1); f = np.sin(np.radians(T * 4) + 5 * t["v"] + 1.2 * np.sin(np.radians(T * 2))) * sm(.1, .6, t["v"]); return H + .002 * f + band(t["b"], .014, .002), dict(cowl=1, cowl_d=np.clip(.55 * d - .30 * f + .5 * sm(.35, 0, t["v"]) + .15, 0, .9), trim=.4 * trim(t["b"], .014))
    add("mantle", S, 41, [0, .2, .36, .5, .62, .73, .83, .92, 1], s.skinw, paint, inside=bl.c, lips="b", th=.008, lip="cowl_d", lining="cowl_d")
    ys = [nk + .030, nk + .070, nk + .092, nk + .099, nk + .092, nk + .068, nk + .030, nk - .008]; rs = [.054, .058, .070, .088, .106, .124, .137, .130]; kv = [0, .10, .18, .26, .36, .56, .79, 1]
    def S(u, v):                                                 # one thick roll, lower in front, its folds running round and sinking to his right
        T = full(u); r = np.interp(v, kv, rs); y = np.interp(v, kv, ys) - .046 * bump(T, 0, 55) + .012 * bump(np.abs(T), 180, 50); w = .0065 * np.sin(6.28 * (2.6 * v + .10 * np.sin(np.radians(T - 30)) + .16 * np.sin(np.radians(2 * T)))) * sm(.12, .4, v); return np.stack([np.sin(np.radians(T)) * (r * 1.06 + w), y + w * .6, zc + .012 + np.cos(np.radians(T)) * (r * 1.06 + w) + .016 * bump(T, 0, 50) * v], -1)
    def paint(t): H, d = cloth(t["P"]); T = full(t["u"]); q = np.sin(6.28 * (2.6 * t["v"] + .10 * np.sin(np.radians(T - 30)) + .16 * np.sin(np.radians(2 * T)))); q2 = np.sin(6.28 * (6.1 * t["v"] + .35 * np.sin(np.radians(T + 50)))); return H + .0022 * q + .0010 * q2, dict(cowl=1, cowl_d=np.clip(.45 * d - .42 * q - .12 * q2 + 1.2 * sm(.24, .08, t["v"]), 0, .95))
    add("cowl", S, 29, [0, .10, .18, .26, .34, .43, .52, .61, .70, .80, .90, 1], ease(nk + .045, nk + .13, "spine_03", "neck_01"), paint, inside=lambda P: (lambda T: np.stack([np.sin(T) * .104, np.full(P.shape[:-1], nk + .035), zc + .012 + np.cos(T) * .104], -1))(np.arctan2(P[..., 0], P[..., 2] - zc - .012)))
    Tb = -38.; q = bl.at(np.array(Tb), np.array(16.), .040); n = bl.dir(np.array(Tb), np.array(6.)); b1 = np.cross([0, 1., 0], n); b1 /= np.linalg.norm(b1); b2 = np.cross(n, b1)      # the brooch that shuts the mantle on his right
    def S(u, v): r = np.interp(v, [0, .5, .66, .84, 1], [.03, .66, .76, .92, 1.]); a = 2 * np.pi * u; return q + n * np.interp(v, [0, .3, .5, .64, .82, 1], [.018, .015, .009, .011, .008, -.008])[..., None] + b1 * (np.cos(a) * r * .044)[..., None] + b2 * (np.sin(a) * r * .044)[..., None]
    def paint(t): st = sm(.60, .56, t["v"]); a = 2 * np.pi * t["u"]; r = t["v"]; sh = np.exp(-(((r * np.cos(a) + .22) / .15) ** 2 + ((r * np.sin(a) - .24) / .08) ** 2)); return .0008 * np.sin(a * 16) * (r > .66) + 0 * r, dict(steel=1, steel_d=wear(t, 20) * .7, edge=.8 * bump(r, .84, .07), cloak=st, trim=st * np.clip(.55 * sm(.1, .55, r) * (.5 - .5 * np.sin(a)) + .8 * sh, 0, 1))
    add("brooch", S, 19, [0, .5, .66, .84, 1], s.skinw, paint, inside=q - n * .1, dens=1.6)
    ch_ = lambda T, y: tors.R(T, y) + .024
    def S(u, v): x = (u * 2 - 1) * .060 * (1 - v) ** 1.15; y = nk - .020 - .150 * v; T = np.degrees(np.arctan2(x, .12)); p = tors.at(T, y, ch_(T, y)); return p
    def S1(u, v): a = (v * 2 - 1); x = (u - .5) * .007 + np.sign(a) * .054 * np.abs(a) ** 1.1; y = nk - .035 - .125 * (1 - np.abs(a) ** 1.4); T = np.degrees(np.arctan2(x, .13)); return tors.at(T, y, ch_(T, y) + .004)
    add("chain", S1, 2, 9, "spine_03", lambda t: (.0012 * np.sin(t["t"] * 900), dict(steel=1, steel_d=np.clip(.5 + .5 * np.sin(t["t"] * 900), 0, .8))), inside=lambda P: P * [0, 1, 0], lips="lr", th=.004, lip="steel_d", dens=1.3)
    pc = tors.at(np.array(0.), np.array(nk - .178), np.array(float(ch_(0., nk - .178)) + .006))
    def S(u, v): a = 2 * np.pi * u; r = np.interp(v, [0, .6, 1], [.03, .8, 1]); return pc + np.stack([np.sin(a) * r * .019, np.cos(a) * r * .024, np.interp(v, [0, .5, .75, 1], [.004, .006, .007, -.004])], -1)
    add("pendant", S, 9, [0, .55, .8, 1], "spine_03", lambda t: (.001 * bump(t["v"], .4, .1), dict(steel=1, steel_d=np.clip(.8 * sm(.6, .5, t["v"]), 0, 1), edge=.7 * bump(t["v"], .78, .12))), inside=pc - F * .1, dens=1.5)
    # the cloak: from under the mantle down his back to the calves, wider below, edges a little forward
    top, hem = nk - .030, X["calf_l"][1] - .16; by = s.belt_y
    def S(u, v):
        a = u * 2 - 1; aa = np.abs(a); y = top + (hem + .015 * np.cos(9 * a) - top) * v; w = np.interp(v, [0, .12, .35, 1], [.165, .185, .195, .270]); T = 180 - a * 62; bk = np.where(y > by - .10, tors.R(T, y), tors.R(T, np.full_like(y, by - .10))); back = tors.R(np.full_like(T, 180.), np.maximum(y, by - .05)); z = -(back * (1 - aa ** 2.6 * .62)) - .008 - .032 * sm(.12, .30, v) - .022 * bump(v, .34, .22) - .105 * v ** 1.1 * (1 - .40 * aa ** 2) - .015 * np.sin(a * 11 + .6) * sm(.05, .8, v); return np.stack([a * w, y, z - .005], -1)
    def cw(P):
        y = P[:, 1]; dn = np.clip((by - .02 - y) / .34, 0, 1); l = sm(-.20, .20, P[:, 0]); q = .62 * dn ** .8; hi = sm(by, X["spine_03"][1] + .02, y); return {"spine_03": hi * (1 - q), "pelvis": (1 - hi) * (1 - q) + 1e-6, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    def paint(t): H, d = cloth(t["P"]); a = t["u"] * 2 - 1; f = np.sin(a * 11 + .6) * sm(.05, .5, t["v"]); e_ = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); return H - .003 * f + band(e_, .018, .002), dict(cloak=1, cloak_d=np.clip(.7 * d + .35 * f, 0, .95), trim=.40 * trim(e_, .018))
    add("cloak", S, 25, [0, .08, .16, .24, .32, .40, .48, .56, .64, .76, .88, 1], cw, paint, inside=lambda P: P * [1, 1, 0], lips="blr", th=.007, lip="cloak", lining="tunic")

def head(s, add):
    """hair swept back from the brow, long behind; a short beard round the mouth"""
    X = s.X; hv = s.V[s.dom == "Head"]; top = hv[:, 1].max(); eye = s.b.parts[1]["V"]; ey = eye[:, 1].mean(); ez = eye[:, 2].max(); up = hv[hv[:, 1] > ey + .04]; zf, zb = up[:, 2].max(), hv[:, 2].min(); cz = (zf + zb) / 2; c = np.array([0, ey + .030, cz]); s.face = dict(ey=ey, ez=ez, by=top, cz=cz); nose = s.nose; hd = s.F[(s.dom[s.F] == "Head").any(1)]; ball = Ball(c, s.V, hd, -60, 90, far=.25, sg=.8); s.skull = ball
    line = lambda T: np.interp(np.abs(T), [0, 14, 30, 46, 58, 70, 80, 92, 104, 118, 140, 180], [25, 29, 34, 29, 14, -6, -22, 4, -4, -30, -42, -46]); s.hairline = line      # widow's peak, temples, sideburns, over the ear, nape
    flow = lambda P: np.arctan2(P[..., 0], P[..., 1] - c[1] + .05)
    def strands(P, sd): a = flow(P); zz = P[..., 2] - cz; return .0016 * np.sin(a * 34 + 2.2 * fbm(a * 5, zz * 9, sd)) + .0010 * np.sin(a * 83 + 2 * fbm(a * 9, zz * 14, sd + 1)) + .0005 * fbm(a * 60, zz * 20, sd + 2)
    hm = lambda h, extra=0.: dict(hair=1, hair_d=np.clip(.30 - h * 260 + extra, 0, .9), hair_l=np.clip(h * 230 - .08, 0, .55))
    def S(u, v): T = 180 * u; el = 90 + (line(T) - 90) * v; return ball.at(T, el, .0040 + .0145 * (1 - v ** 5) * (1 - .35 * bump(T, 80, 25) * sm(.6, 1, v)) + .006 * bump(T, 0, 45) * bump(v, .62, .22))
    def paint(t): h = strands(t["P"], 40); return h, hm(h, .25 * sm(.93, 1, t["v"]))
    add("hair", S, [0, .08, .16, .24, .31, .38, .44, .50, .57, .65, .76, .88, 1], [0, .22, .42, .60, .75, .88, .96, 1], "Head", paint, inside=c, mid=True)
    nk = X["neck_01"][1]; bt = lambda P: (lambda q: {"Head": 1 - q, "spine_03": q})(.62 * sm(X["Head"][1] + .05, nk + .03, P[:, 1]))
    def S(u, v):                                                 # one mass of hair down the nape onto the cowl
        a = u * 2 - 1; T = 180 - a * 74; p0 = ball.at(T, np.full_like(T, -8.), .014); ye = nk + .060 + .030 * a * a; y = p0[..., 1] + (ye - p0[..., 1]) * v; r = np.interp(v, [0, .3, .65, 1], [1., 1.0, .98, 1.10]); lie = .118 * sm(nk + .15, nk + .085, y); x = p0[..., 0] * r * (1 - .10 * v); z = cz + (p0[..., 2] - cz) * r; q = np.hypot(x, z - X["neck_01"][2]); f = np.maximum(1, lie / np.maximum(q, 1e-6)); return np.stack([x * f, y, X["neck_01"][2] + (z - X["neck_01"][2]) * f - .006 * np.sin(np.pi * v)], -1)
    def paint(t): x = (t["u"] - .5); h = .0020 * np.sin(x * 130 + 2.4 * fbm(x * 14, t["v"] * 2, 44)) + .0011 * np.sin(x * 330 + 2 * fbm(x * 30, t["v"] * 3, 45)); return h, hm(h, .35 * sm(.8, 1, t["v"]))
    add("tail", S, 13, [0, .2, .4, .6, .8, 1], bt, paint, inside=lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1), lining="hair_d", th=.012, lips="b", lip="hair_d")
    for i, (T0, w, ln) in enumerate(((106, .019, .160), (120, .024, .185))):      # two round locks behind the ear that come forward over the cowl
        def mid(v, T0=T0, ln=ln): p0 = ball.at(np.full_like(v, T0), np.full_like(v, 10.), .002); return p0 + np.stack([-.012 * np.sin(np.pi * np.clip(v * 1.3, 0, 1)) + .030 * sm(.60, 1, v), -ln * v, .016 * v], -1)
        def S(u, v, w=w, mid=mid): a = 2 * np.pi * u; q = w * np.interp(v, [0, .12, .5, .8, 1], [.35, .85, 1, .7, .06]); return mid(v) + np.stack([np.cos(a) * q * .55, 0 * q, np.sin(a) * q], -1)
        def paint(t, i=i): h = .0018 * np.sin(t["u"] * 44 + 1.5 * fbm(t["u"] * 3, t["v"] * 3, 50 + i)) + .0010 * np.sin(t["u"] * 100 + 3 * t["v"]); return h, hm(h, .3 * sm(.7, 1, t["v"]))
        add(f"lock{i}", S, 9, [0, .12, .3, .5, .7, .86, 1], bt, paint, inside=lambda P, mid=mid, ln=ln: mid(np.clip((ball.at(np.array(110.), np.array(10.))[1] - P[..., 1]) / ln, 0, 1)), mirror=True)

def beard(s, add):
    """moustache and goatee as thin hair on the skin, over the painted ones: they hold up in the close menu view"""
    c = s.skull.c; lip = s.nose[1] - .040; hd = s.F[(s.dom[s.F] == "Head").any(1)]; gx, gy = np.linspace(-.045, .045, 31), np.linspace(lip - .070, lip + .032, 35); X_, Y_ = np.meshgrid(gx, gy); O = np.stack([X_, Y_, np.full_like(X_, c[2])], -1).reshape(-1, 3)
    d = rays(O, np.tile([0, 0, 1.], (len(O), 1)), s.V, hd, .3).reshape(X_.shape); d = np.fmax(d, d[:, ::-1]); d = np.where(d > np.nanmax(d) - .040, d, np.nan)      # the front of the face, seen straight on
    for q in range(len(gy) - 1, -1, -1): d[q] = np.where(np.isnan(d[q]), (d[q + 1] if q + 1 < len(gy) else np.nanmin(d)) - .006, d[q])
    z_ = RectBivariateSpline(gy, gx, gaussian_filter(d, .6)); on = lambda x, y, off: np.stack([x * (1 + off / .05), y, c[2] + z_.ev(y, x) + off], -1)
    def paint(t): x = t["P"][..., 0]; h = .0010 * np.sin(x * 1500 + 3 * fbm(x * 90, t["P"][..., 1] * 70, 70)) + .0005 * np.sin(x * 3300); return h, dict(goatee=1, hair_d=np.clip(.25 - h * 300, 0, .8))
    def S(u, v): a = u * 2 - 1; w = .0058 * (1 - .40 * np.abs(a) ** 2); return on(a * .028, lip + .0140 - .033 * np.abs(a) ** 2.6 + w * (.5 - v) * 2, .0042 * np.sin(np.pi * v) * (1 - .5 * a * a) - .0008)
    add("goatee_top", S, 13, 4, "Head", paint, inside=c, dens=1.7)
    def S(u, v): a = u * 2 - 1; w = np.interp(v, [0, .25, .7, 1], [.005, .013, .019, .011]); return on(a * w, lip - .0130 - .036 * v, .0070 * np.sin(np.pi * np.clip(.12 + .75 * v, 0, 1)) * (1 - a ** 4) - .0010) - np.array([0, 0, 1.]) * (.010 * sm(.85, 1, v))[..., None]
    add("goatee", S, 9, 8, "Head", paint, inside=c, dens=1.7)

def key(s, add):
    """the great key: a long dark shaft through his right fist, the ring under it, a toothed bit at each end"""
    X = s.X; hr = X["hand_r"]; g0 = np.array([X["middle_01_r"][0], hr[1] - .038, X["middle_01_r"][2] + .012]); s.grip = g0
    prof = [(-.470, .003), (-.466, .017), (-.440, .019), (-.425, .0125), (-.17, .0125), (-.160, .020), (-.145, .020), (-.135, .0135), (.120, .0135), (.128, .021), (.146, .021), (.156, .0135), (.660, .0135), (.668, .021), (.690, .022), (.704, .014), (.716, .003)]; zz, rr = np.array(prof).T; kk = np.r_[0, np.cumsum(np.hypot(np.diff(zz), np.diff(rr)))]; kk /= kk[-1]
    def S(u, v): z, r = np.interp(v, kk, zz), np.interp(v, kk, rr); a = 2 * np.pi * u; return np.stack([g0[0] + np.cos(a) * r, g0[1] + np.sin(a) * r, g0[2] + z], -1)
    def paint(t): z = t["P"][..., 2] - g0[2]; wr = (np.abs(z) < .085); q = np.abs((z / .016 + t["u"]) % 1 - .5) * 2; col = sum(np.abs(z - q_) < .013 for q_ in (-.452, -.152, .137, .680)); return np.where(wr, .0016 * np.sqrt(np.clip(1 - q ** 2, 0, 1)), .0005 * fbm(t["u"] * 6, z * 40, 60)), dict(iron=1, steel=np.clip(.25 + .4 * fbm(t["u"] * 5, z * 22, 61), 0, .7), edge=.7 * np.clip(col, 0, 1), leather_d=wr, leather=wr * .5 * (1 - q))
    add("shaft", S, 8, kk, "hand_r", paint, inside=lambda P: np.stack([np.full(P.shape[:-1], g0[0]), np.full(P.shape[:-1], g0[1]), P[..., 2]], -1), dens=.9)
    rc = g0 + [0, 0, -.225]; R1, R2 = .060, .0125
    def S(u, v): a, b = 2 * np.pi * u, 2 * np.pi * v; r = R1 + R2 * np.cos(b); return rc + np.stack([R2 * 1.15 * np.sin(b), r * np.sin(a), r * np.cos(a)], -1)      # the ring stands in the plane of the teeth
    add("key_ring", S, 17, 7, "hand_r", lambda t: (.0004 * fbm(t["l"] * 60, t["t"] * 60, 62), dict(iron=1, steel=np.clip(.35 + .4 * fbm(t["l"] * 26, t["t"] * 26, 63), 0, .8), edge=.55 * bump(t["v"], .5, .5) * (np.abs(t["v"] - .5) > .40))), inside=lambda P: (lambda q: rc + q / np.linalg.norm(q + 1e-9, axis=-1, keepdims=True) * R1)((P - rc) * [0, 1, 1]), dens=.9)
    def bit(name, z0, z1, teeth, hgt, sg, th_=.012):
        """a plate beside the shaft: its outline cut into teeth. teeth: heights by share of the length"""
        n = len(teeth); us = np.array([0, .36, .42, .58, .64, 1.])
        for q, tt in enumerate(teeth):
            a, b = z0 + (z1 - z0) * q / n, z0 + (z1 - z0) * (q + 1) / n; H = tt * hgt; cc = g0 + [0, sg * .5 * H, (a + b) / 2]
            def S(u, v, a=a, b=b, H=H): o = np.interp(u, us, [0, H - .004, H, H, H - .004, 0]); x = np.interp(u, us, [1, 1, .65, -.65, -1, -1]) * th_; return np.stack([g0[0] + x, g0[1] + sg * (.004 + o), g0[2] + a + (b - a) * v], -1)
            def paint(t, H=H): o = np.interp(t["u"], us, [0, H - .004, H, H, H - .004, 0]); rim = trim(H - o, .007); return .0005 * fbm(t["P"][..., 1] * 60, t["P"][..., 2] * 60, 64), dict(iron=1, steel=np.clip(.3 + .5 * fbm(t["P"][..., 1] * 30, t["P"][..., 2] * 30, 65), 0, .7), edge=.8 * rim)
            add(f"{name}{q}", S, us, 2, "hand_r", paint, inside=cc, dens=.9)
            for e_, z in enumerate((a, b)):
                def S(u, v, z=z, H=H): return np.stack([g0[0] + (u * 2 - 1) * th_, g0[1] + sg * (.004 + v * H), np.full_like(u, g0[2] + z)], -1)
                add(f"{name}{q}e{e_}", S, 2, 2, "hand_r", lambda t: (0 * t["u"], dict(iron=1, edge=.4)), inside=cc, dens=.6)
    bit("bit_top", .520, .650, (1., .45, 1., .30, 1.), .115, -1); bit("bit_low", -.415, -.325, (.9, .45, 1.), .070, -1)

def shield(s, add0):
    """a round shield, bitten out on one side so that it reads as a waning moon, with a sleeping steel face whose eyes burn"""
    X = s.X; e, h = X["lowerarm_l"], X["hand_l"]; c = np.array([e[0] + (h[0] - e[0]) * .55, h[1] + .088, h[2] + .010]); R = .370; fc = np.array([-.035, .0]); Rf = .140; Rr = .176      # x towards his hand, y (world z) up when he holds it
    tw = np.radians(50.); ct, st = np.cos(tw), np.sin(tw); turn = lambda P: np.stack([c[0] + (P[..., 0] - c[0]) * ct - (P[..., 2] - c[2]) * st, P[..., 1], c[2] + (P[..., 0] - c[0]) * st + (P[..., 2] - c[2]) * ct], -1)
    def add(name, S, *a, **q):
        if name.startswith("arm_loop"): return add0(name, S, *a, **q)
        ins = q.pop("inside"); return add0(name, lambda u, v: turn(S(u, v)), *a, inside=turn(np.asarray(ins, float)), **q)
    bc, Rb = np.array([.420, .02]), .215                         # the bite
    def outline(a):
        d = np.stack([np.cos(a), np.sin(a)], -1); r = np.full(np.shape(a), R); b = d @ bc; q = b * b - (bc @ bc - Rb * Rb); hit = (q > 0) & (b > 0); near = b - np.sqrt(np.maximum(q, 0)); return np.where(hit, np.minimum(r, near), r)
    def dome(x, y): return .046 * (1 - (x * x + y * y) / (R * R * 1.15))
    dist = lambda x, y: np.minimum(R - np.hypot(x, y), np.hypot(x - bc[0], y - bc[1]) - Rb); xy = lambda u, v: ((u * 2 - 1) * R, (1 - 2 * v) * R)
    tip = np.arccos(np.clip((R * R + bc @ bc - Rb * Rb) / (2 * R * np.linalg.norm(bc)), -1, 1)); a0 = np.arctan2(bc[1], bc[0]); ang = np.r_[a0 + np.linspace(-tip, tip, 9), a0 + np.linspace(tip, 2 * np.pi - tip, 34)[1:-1]]; ra = outline(ang); ra[[0, 8]] = R; out = np.stack([np.cos(ang), np.sin(ang)], -1) * ra[:, None]
    bite = np.linspace(0, 1, 9); b_ = np.arctan2(*(out[0] - bc)[::-1]), np.arctan2(*(out[8] - bc)[::-1]); b1_ = b_[1] - 2 * np.pi * (b_[1] > b_[0]); out[:9] = bc + Rb * np.stack([np.cos(b_[0] + (b1_ - b_[0]) * bite), np.sin(b_[0] + (b1_ - b_[0]) * bite)], -1); n = len(out)
    inn = fc + (out - fc) / np.linalg.norm(out - fc, axis=1, keepdims=True) * Rr * .98; mid = (out + inn) / 2; uv = lambda P: np.c_[(P[:, 0] / R + 1) / 2, (1 - P[:, 1] / R) / 2].clip(0, 1); ring = lambda a, b: [z for i in range(n) for z in ([a + i, a + (i + 1) % n, b + (i + 1) % n], [a + i, b + (i + 1) % n, b + i])]
    def S(u, v): x, y = xy(u, v); return c + np.stack([x, dome(x, y), y], -1)
    def paint(t):
        x, y = xy(t["u"], t["v"]); d = dist(x, y); w = .024; pn = np.minimum(d - w, np.hypot(x - fc[0], y - fc[1]) - Rr); r_, a_ = np.hypot(x, y), np.arctan2(y, x); seam = np.min([np.abs((x - fc[0]) * np.sin(q) - (y - fc[1]) * np.cos(q)) + 9 * ((x - fc[0]) * np.cos(q) + (y - fc[1]) * np.sin(q) < 0) for q in np.radians([75, 135, 200, 262, 320])], 0); rv = np.min([np.hypot(x - q[0], y - q[1]) for q in out[::2] * .962 * 1.], 0); sc_ = np.clip(fbm(x * 9 + y * 60, y * 9 - x * 60, 90) * 1.6 - .95, 0, 1)
        return band(d, w, .0045, .005) - .0024 * trim(seam, .0022) * (pn > 0) + .0030 * np.sqrt(np.clip(1 - (rv / .0065) ** 2, 0, 1)) * (d < w) + .0003 * fbm(x * 45, y * 45, 91) - .0004 * sc_, dict(steel=1, steel_d=np.clip(.45 + .30 * np.sin(2.1 * np.searchsorted(np.radians([75, 135, 200, 262, 320]), (np.arctan2(y - fc[1], x - fc[0])) % (2 * np.pi))) + .55 * fbm(x * 14, y * 14, 92) + .4 * trim(seam, .006), 0, .92) * (pn > 0), edge=np.clip(trim(d, w) * .85 + .35 * sc_, 0, .9))
    add("shield", S, 3, 3, "lowerarm_l", paint, inside=c - [0, .4, 0], mesh=(uv(np.concatenate([out, mid, inn])), np.array(ring(0, n) + ring(n, 2 * n))), dens=.85)
    def S(u, v): x, y = xy(u, v); return c + np.stack([x, dome(x, y) - .016, y], -1)
    def paint(t): x, y = xy(t["u"], t["v"]); d = dist(x, y); pl = np.abs((x / .066) % 1 - .5) * .066; return -.002 * trim(.033 - pl, .0016) + band(d, .018, .003), dict(leather_d=1, leather=np.clip(.4 + .5 * fbm(x * 60, y * 7, 94), 0, .8) * (pl < .031), steel=trim(d, .018))
    add("shield_back", S, 3, 3, "lowerarm_l", paint, inside=c + [0, .4, 0], mesh=(uv(np.concatenate([out, [[fc[0], fc[1]]]])), np.array([[i, (i + 1) % n, n] for i in range(n)])), dens=.45)
    rp = np.concatenate([out, out[:1]]); ku = np.linspace(0, 1, n + 1)
    def S(u, v): x, y = [np.interp(u, ku, rp[:, i]) for i in (0, 1)]; return c + np.stack([x, dome(x, y) - .016 * v, y], -1)
    add("shield_edge", S, n + 1, 2, "lowerarm_l", lambda t: (0 * t["u"], dict(edge=1, steel=np.clip(.3 + .5 * fbm(t["l"] * 30, t["t"] * 30, 96), 0, .6))), inside=c, dens=.4)
    def S(u, v):                                                 # the moon ring round the face, thick on the far side
        a, b = 2 * np.pi * u, np.pi * v; r0 = (Rf + Rr) / 2; w = (Rr - Rf) / 2 * 1.15; r = r0 - w * np.cos(b); x, y = fc[0] + r * np.cos(a), fc[1] + r * np.sin(a); return c + np.stack([x, dome(x, y) - .003 + .022 * np.sin(b), y], -1)
    add("moon_ring", S, 37, 6, "lowerarm_l", lambda t: (.0005 * fbm(t["l"] * 40, t["t"] * 40, 97), dict(moon=1, moon_d=wear(t, 98) * .7, edge=.7 * bump(t["v"], .5, .22))), inside=c + [fc[0], -.2, fc[1]], dens=.8)
    sq = lambda u, v: (lambda a, b: (a * np.sqrt(1 - b * b / 2), b * np.sqrt(1 - a * a / 2)))(u * 2 - 1, 1 - 2 * v)
    def relief(x, y):
        """the face, in shares of its circle: x to his hand, y up; metres"""
        ax = np.abs(x); g = lambda cx, cy, rx, ry: np.exp(-((ax - cx) / rx) ** 2 - ((y - cy) / ry) ** 2); one = lambda cy, rx, ry: np.exp(-(x / rx) ** 2 - ((y - cy) / ry) ** 2)
        ov = np.clip(1 - np.abs(x / .74) ** 2.3 - np.abs((y + .02) / .96) ** 2.3, 0, 1) ** .55; nose_ = np.exp(-(x / np.interp(y, [-.22, -.1, .35], [.115, .10, .06])) ** 2) * np.interp(y, [-.24, -.17, .10, .36, .50], [0, 1, .66, .38, 0])
        return .050 * ov + .021 * nose_ + .007 * g(.24, .34, .20, .07) - .012 * g(.27, .16, .14, .075) + .007 * g(.27, .15, .10, .045) + .006 * g(.42, -.08, .16, .16) - .005 * g(.33, -.38, .12, .16) + .008 * one(-.385, .17, .035) + .008 * one(-.475, .13, .040) - .005 * one(-.43, .20, .012) - .004 * one(-.57, .16, .04) + .009 * one(-.72, .15, .09)
    def S(u, v): x, y = sq(u, v); X_, Y_ = fc[0] + x * Rf, fc[1] + y * Rf; return c + np.stack([X_, dome(X_, Y_) - .004 + relief(x, y), Y_], -1)
    def paint(t):
        x, y = sq(t["u"], t["v"]); ax = np.abs(x); eye = sm(1.05, .85, ((ax - .27) / .125) ** 2 + ((y - .15 - .10 * (ax - .27)) / .052) ** 2); lid = np.exp(-((((ax - .27) / .15) ** 2 + ((y - .155) / .075) ** 2 - 1) / .35) ** 2); br = np.exp(-((ax - .27) / .19) ** 2 - ((y - .33 - .06 * np.cos((ax - .25) * 7)) / .028) ** 2); lp = np.exp(-(x / .20) ** 2 - ((y + .43) / .010) ** 2); ov = np.abs(x / .74) ** 2.3 + np.abs((y + .02) / .96) ** 2.3
        return .0012 * lid - .0012 * lp + .0009 * br + .0003 * fbm(x * 9, y * 9, 99), dict(moon=1, moon_d=np.clip(.25 + .35 * fbm(x * 4, y * 4, 100) + .6 * lid + .5 * br + .9 * lp + .9 * sm(.92, 1.06, ov), 0, .95), glow=eye)
    add("moon", S, 19, 19, "lowerarm_l", paint, inside=c - [0, .3, 0], dens=1.3)
    for i, x in enumerate((-.085, .060)):
        def S(u, v, x=x): a = np.pi * u; return np.stack([c[0] + x + .038 * (v - .5), h[1] + .078 - .135 * np.sin(a), h[2] + .070 * np.cos(a)], -1)
        add(f"arm_loop{i}", S, 9, 2, "lowerarm_l", lambda t: (groove(np.minimum(t["t"], t["b"]) - .005, .0012, .001), dict(leather=1, leather_d=.4)), inside=lambda P: np.stack([P[..., 0], np.full(P.shape[:-1], h[1]), np.full(P.shape[:-1], h[2])], -1), lining="leather_d", th=.004)

def thin(s):
    """skin that shows: the face, ears and throat, and the fists (their paint is a glove)"""
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; f = s.face; c = V[F].mean(1); d = s.dom[F]; hn = np.isin(d, [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb"))]).any(1) | (np.isin(d, ["lowerarm_l", "lowerarm_r"]).all(1) & (np.abs(c[:, 0]) > s.X["lowerarm_l"][0] + .72 * (s.X["hand_l"][0] - s.X["lowerarm_l"][0]))); o = c - s.skull.c; T = np.degrees(np.arctan2(o[:, 0], o[:, 2])); el = np.degrees(np.arctan2(o[:, 1], np.hypot(o[:, 0], o[:, 2])))
    hd = np.isin(d, ["Head", "neck_01"]).all(1) & (c[:, 1] > s.X["neck_01"][1] + .025) & (el < s.hairline(T) + 17) & ~((np.abs(T) > 125) & (c[:, 1] < f["ey"])); top = hd & (c[:, 1] > s.nose[1] - .085)
    for name, part, keep, share, m, tex in (("face", p, top, .62, 0, "skin"), ("throat", p, hd & ~top, .40, 0, "skin"), ("hands", p, hn, .36, 0, "skin"), ("eyes", b.parts[1], None, .30, 7, "eyes")):
        FF = part["F"] if keep is None else part["F"][keep]
        if not len(FF): continue
        uv = ch.uv_of(b, 2 if part is p else 1); V2, F2, J2, W2, U2 = decimate(part["V"], FF, part["J"], part["W"], uv, share, len(b.jn)); s.P.append(dict(name=name, V=V2, F=F2, J=J2, W=W2, uv=U2, N=ch.normals(V2, F2), tex=tex, m=np.full(len(F2), m)))
def build(parts, side, C, out): return hb.build(parts, side, C, out, "silas", Silas, plates, thin, GLOWS)

def paint_skin(s, size=1024):
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; N = ch.normals(V, F); glove = np.isin(s.dom, [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb", "lowerarm"))]) * 1.; A, m = ch.raster(ch.uv_of(b, 2), F, np.c_[V, N, glove], size); q = A[m]; x, y, z, nx, ny, nz, gl = q.T; ax = np.abs(x); C = np.tile(np.array([99., 69, 57]), (len(q), 1)); ey, nose, cz = s.face["ey"], s.nose, s.face["cz"]; ex = np.abs(b.parts[1]["V"][:, 0]).mean(); hd = ax < .2
    def mix(col, a): a = np.clip(a, 0, 1)[:, None]; C[:] = C * (1 - a) + np.array(col, float) * a
    e = lambda cx, cy, rx, ry: hd * np.exp(-(((ax - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)) * (z > cz); ln = lambda x0, y0, x1, y1, w: (lambda t: hd * (z > cz) * np.exp(-(np.hypot(ax - x0 - (x1 - x0) * t, y - y0 - (y1 - y0) * t) / w) ** 2))(np.clip(((ax - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2), 0, 1)); hr = .5 + .5 * np.sin(x * 2600 + 6 * fbm(x * 90, y * 60, 53))
    mix((140, 101, 84), .45 * sm(.2, .9, nz)); mix((66, 42, 35), .45 * sm(-.1, -.8, ny)); mix((102, 64, 53), .35 * e(0, nose[1] + .004, .020, .016)); mix((58, 36, 31), .85 * e(ex, ey + .004, .025, .016)); mix((64, 40, 34), .6 * e(ex + .004, ey - .018, .020, .004)); mix((56, 35, 30), .8 * ln(.005, ey + .012, .006, ey + .030, .0022)); mix((60, 38, 33), .6 * ln(.030, nose[1] + .010, .046, nose[1] - .016, .006)); mix((46, 27, 24), .8 * e(.012, nose[1] - .012, .006, .004)); mix((146, 104, 84), .5 * e(0, nose[1] + .024, .005, .016)); mix((144, 102, 82), .35 * e(.044, nose[1] + .018, .016, .010)); mix((70, 45, 37), .5 * e(.046, nose[1] - .020, .012, .022)); mix((74, 47, 39), .45 * ln(.022, nose[1] - .006, .036, nose[1] - .034, .004))
    lip = nose[1] - .040; mix((104, 62, 54), .85 * e(0, lip, .024, .0075)); mix((44, 24, 22), .85 * e(0, lip + .0005, .024, .0016))
    hair = np.array([22, 18, 20]); mix(hair, .98 * ln(.012, ey + .0165, .034, ey + .0255, .0056) * (.65 + .35 * hr)); mix(hair, .9 * ln(.034, ey + .0265, .050, ey + .020, .0036))      # heavy brows drawn down to the nose
    beard = np.maximum.reduce([ln(.002, lip + .0135, .027, lip + .008, .0066), ln(.028, lip + .006, .029, lip - .022, .0070), ln(0, lip - .032, .022, lip - .028, .0145), ln(0, lip - .0135, .003, lip - .018, .0040)]); mix(hair, .92 * np.clip(beard * 1.7, 0, 1) * (.80 + .20 * hr)); mix(hair, .62 * hd * sm(lip + .012, lip - .012, y) * sm(.025, .055, ax) * (z > cz - .02))
    o = np.stack([x, y, z], 1) - s.skull.c; T = np.degrees(np.arctan2(o[:, 0], o[:, 2])); el = np.degrees(np.arctan2(o[:, 1], np.hypot(o[:, 0], o[:, 2]))); mix(hair, hd * (y > nose[1] - .05) * sm(-4.5, -.8, el - s.hairline(T)))      # the hair's root under its edge
    g_ = sm(.3, .6, gl); mix((52, 44, 48), g_); mix((34, 28, 32), g_ * np.clip(.3 + .5 * fbm(x * 40, z * 40 + y * 40, 54), 0, .8)); mix((82, 72, 78), g_ * .35 * sm(.3, .9, ny)); C *= (1 + .05 * fbm(x * 220, y * 220 + z * 200, 51))[:, None]; img = np.zeros((size, size, 3)); img[m] = C; return ch.spread(img, m, 8)
def paint_eyes(s, size=256):
    img = hb.paint_eyes(s, size); w = np.clip((img[..., 0] - img[..., 2] * 1.6) / 40, 0, 1)[..., None]; img = img * np.array([.98, 1.0, 1.10]); return img * (1 - w) + np.array([88., 82, 150]) * w      # violet eyes, his own colour in Looks
def cardpose(s, C):
    """the card's stance: the key upright in his right fist, the shield before his left side"""
    b = s.b; L = b.locals_(C, "Sword_Idle", 0.); keep = [n for n in b.jn if n.startswith(("index", "middle", "ring", "pinky", "thumb"))]; G = b.globals_([b.rest[i] if n in b.jn and n not in keep else L[i] for i, n in enumerate(b.names)])
    aim(b, G, "upperarm_r", "lowerarm_r", (-.45, -1, .02)); aim(b, G, "lowerarm_r", "hand_r", (-.42, .10, .90)); aim(b, G, "upperarm_l", "lowerarm_l", (.40, -1, .12)); aim(b, G, "lowerarm_l", "hand_l", (-.55, .02, .84)); aim(b, G, "thigh_l", "calf_l", (.12, -1, .03)); aim(b, G, "thigh_r", "calf_r", (-.12, -1, 0)); twist(b, G, "lowerarm_r", "hand_r", (0, 0, 1), (0, 1, 0)); twist(b, G, "lowerarm_l", "hand_l", (0, 1, 0), (.62, .05, .78)); return np.stack([G[q] @ b.IBM[i] for i, q in enumerate(b.joints)])
if __name__ == "__main__": preview(sys.argv[1], "silas", build, paint_skin, paint_eyes, cardpose, POSES)
