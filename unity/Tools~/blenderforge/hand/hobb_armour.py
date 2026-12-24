"""Hobb Lanternjaw by hand (free; our own shapes on the CC0 base body, 2026-12-23).

    python hobb_armour.py OUT_DIR

Writes OUT_DIR/scene.npz for render_blockout.py and one sheet for all of him but skin and eyes: armour_albedo, _normal, _mat, _glow.png.
Everything is a formula plate (armour_kit.py): x his left, y up, z front, metres, T-pose. Of the base body only the face and the
fists show, so only they are kept, with fewer triangles (thin()). A Common hero: 8,000 to 12,000 triangles in all.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import body_template as bt, armour_kit as k; from armour_kit import *; from clemence_blockout import rays, spin, aim, twist; from PIL import Image; g = bt.g
BODY = dict(height=.93, head=1.20, shoulders=1.34, chest_w=1.36, chest_d=1.40, waist_w=1.40, waist_d=1.55, hips_w=1.25, hips_d=1.3, arm=.98, arm_w=1.42, hand=1.32, leg=.78, thigh_w=1.28, calf_w=1.3, foot=1.25, neck=.55, neck_w=1.35, jaw=4, cheeks=5, nose=13, nose_w=13, brow=-4)
MATERIAL.clear(); MATERIAL.update(steel=((124, 117, 108), .85, .46), edge=((168, 156, 138), .88, .52), dark=((62, 55, 50), .75, .48), tunic=((112, 82, 54), 0, .24), tunic_d=((66, 46, 30), 0, .18), leather=((92, 54, 30), 0, .36), leather_d=((54, 32, 20), 0, .30),
    trouser=((50, 40, 32), 0, .16), wood=((104, 70, 40), 0, .30), wood_d=((58, 36, 21), 0, .24), wood_l=((150, 112, 72), 0, .30), gold=((206, 148, 58), .9, .62), hair=((184, 116, 50), 0, .28), hair_d=((112, 62, 26), 0, .22), hair_l=((232, 172, 92), 0, .32), glow=((255, 158, 50), 0, .5), glow_c=((255, 200, 104), 0, .5), cloth=((40, 31, 25), 0, .16))
SHEET = (1650, 1650); GLOW = .42;  DARK = ("beard", "lock", "moustache", "brow_l", "brow_r", "nape", "belt", "pouch", "strap", "trousers", "boot", "apron", "club", "shield_back", "arm_loop"); CALM = ("beard", "lock", "moustache", "nape")
k.ORDER[:] = list(MATERIAL); ORDER = k.ORDER; MAT_ID = 13
rng = np.random.default_rng(3); _n = {}
def fbm(x, y, seed=0):
    """smooth noise by position, about -1..1; x, y in cells"""
    if seed not in _n: _n[seed] = np.random.default_rng(seed).standard_normal((64, 64))
    from scipy.ndimage import map_coordinates; return map_coordinates(_n[seed], [np.asarray(y, float) % 64, np.asarray(x, float) % 64], order=3, mode="grid-wrap") * .6

class Model:
    def __init__(s, body=None):
        s.b = b = bt.Body("Male"); s.V0 = b.parts[2]["V"].copy(); b.shape(body or BODY); s.P = []; s.jn = b.jn; s.X = {n: b.B[i, :3, 3].copy() for i, n in enumerate(b.jn)}; p = b.parts[2]; s.V, s.F = p["V"], p["F"]; s.dom = np.array(b.jn)[p["J"][np.arange(len(s.V)), p["W"].argmax(1)]]
    def region(s, *pre): return s.F[np.array([d.startswith(pre) for d in s.dom])[s.F].all(1)]
    def add(s, name, V, F, wt, mirror, N, uv, m):
        for side in ((0, 1) if mirror else (0,)):
            sg = np.array([-1, 1, 1]) if side else 1; v = V * sg; f = F[:, ::-1] if side else F; J = np.zeros((len(v), 4), int); W = np.zeros((len(v), 4)); w = {wt: 1.} if isinstance(wt, str) else wt; other = lambda n: n[:-2] + {"_l": "_r", "_r": "_l"}.get(n[-2:], n[-2:]) if side else n
            if isinstance(w, tuple): J, W = np.vectorize(lambda q: s.jn.index(other(s.jn[q])))(w[0]), w[1]; w = {}      # bones and weights as the skin beside it has them
            assert len(w) <= 4
            for q, (n, a) in enumerate(w.items()): J[:, q] = s.jn.index(other(n)); W[:, q] = a
            s.P.append(dict(name=name + ("_r" if side else "_l" if mirror else ""), V=v, F=f, J=J, W=W / W.sum(1, keepdims=True), N=N * sg, uv=uv, tex="armour", m=np.full(len(f), m)))

def ease(a, b, wa, wb, axis=1, sign=1):
    """weights that run from bone wa to bone wb while the coordinate goes a -> b"""
    return lambda P: (lambda q: {wa: 1 - q, wb: q})(sm(a, b, P[:, axis] * sign))

def plates(s):
    X = s.X; L = []; F, Up = np.array([0, 0, 1.]), np.array([0, 1., 0]); hp, w1, w2, ch, nk = [X[n][1] for n in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01")]
    def add(name, S, us, vs, w, paint, inside=None, **q):
        """inside: a point, or f(P) -> points, the outside looks away from"""
        p = Plate(name, S, us, vs, w, paint, away=(0, 0, 0), **q); ref = inside(p.P) if callable(inside) else np.asarray(inside, float)
        if ((p.P - ref) * p.n).sum() < 0:                        # Plate judged from the origin: judge again from the real inside
            p.flip = not p.flip; p.n = -p.n; p.sn = [RectBivariateSpline(p.k, p.k, p.n[..., c], kx=1, ky=1) for c in range(3)]
        L.append(p); return p
    yax = lambda P: P * [0, 1, 0]; th = lambda u, a=0., b=180.: a + (b - a) * u
    # ================= torso: a thick shirt over a barrel chest and a belly
    tors = Field(rays, s.V, s.region("spine", "pelvis", "clavicle", "neck", "thigh"), (0, 0, -.005), Up, F, (1, 0, 0), hp - .12, nk + .02, nt=36, na=72, far=.40, sym=True, st=2.2, sa=2.4); s.tors = tors; belt_y = hp + .055
    def body(T, y):
        T = np.abs(T); t = (y - belt_y) / (nk - belt_y); belly = .030 * bump(T, 0, 62) * bump(t, .28, .30); pec = .034 * bump(T, 27, 23) * bump(t, .70, .15) - .014 * bump(T, 0, 7) * bump(t, .70, .20); return tors.R(T, y) + .016 + belly + pec + .006 * bump(T, 90, 40) * bump(t, .2, .3)
    s.body = body; ty0 = nk + .012; ty1 = belt_y - .035
    def S(u, v): T = th(u); q = np.clip((v - .14) / .86, 0, 1); c = sm(0, .14, v); y = ty0 - .030 * bump(T, 0, 40) + (ty1 - ty0 + .030 * bump(T, 0, 40)) * q + .062 * (1 - c); return tors.at(T, y, .072 + (body(T, y) - .072) * np.clip(v / .14, 0, 1) ** .8)
    def cloth(P, a=1.):                                          # weave, soft folds and wear, by position
        x, y, z = np.moveaxis(P, -1, 0); return a * .0011 * fbm(x * 40 + z * 26, y * 13, 1) + a * .0006 * fbm(x * 90, y * 70 + z * 60, 2), np.clip(.30 + .30 * fbm(x * 14 + z * 9, y * 12, 3) + .25 * fbm(x * 45, y * 38 + z * 30, 4), 0, 1)
    def paint(t):
        T = th(t["u"]); P = t["P"]; q = (P[..., 1] - belt_y) / (nk - belt_y); H, d = cloth(P); fold = sum(.0030 * np.exp(-((q - c - .0011 * (T - 60) * sl) / .020) ** 2) * bump(T, m, 26) for c, sl, m in ((.16, .5, 60), (.27, .9, 95), (.40, 1.1, 70), (.09, .2, 30), (.50, 1.3, 110)))
        under = .85 * bump(T, 27, 26) * bump(q, .55 - .0008 * np.abs(T - 30), .040) + .8 * bump(T, 0, 3.) * sm(.45, .62, q) + .35 * bump(T, 0, 4) * bump(q, .3, .16); return H + fold - .002 * under, dict(tunic=1, tunic_d=np.clip(d * .7 + under + .5 * sm(.10, .0, q), 0, .95))
    spine = lambda P: (lambda y: {"spine_03": sm(w2 + .01, ch + .02, y), "spine_02": sm(w1 + .01, w2 + .01, y) * (1 - sm(w2 + .01, ch + .02, y)), "spine_01": sm(belt_y + .015, belt_y + .09, y) * (1 - sm(w1 + .01, w2 + .01, y)), "pelvis": 1 - sm(belt_y + .015, belt_y + .09, y) + 1e-6})(P[:, 1])
    add("shirt", S, np.array([0, 5, 11, 20, 30, 41, 54, 70, 88, 108, 128, 146, 164, 180]) / 180, [0, .05, .10, .16, .24, .32, .40, .48, .57, .68, .82, 1], spine, paint, inside=yax, mid=True)
    # ================= belt, buckle, pouch and the strap across his chest
    G = np.linspace(0, 180, 73); hip = gaussian_filter(np.stack([body(G, y) for y in np.linspace(belt_y - .03, belt_y + .03, 5)]).max(0), 3, mode="reflect"); hipR = lambda T: np.interp(np.abs(T), G, hip); leath = lambda P: .0004 * fbm(P[..., 0] * 160, P[..., 1] * 160 + P[..., 2] * 130, 5)
    def S(u, v): T = th(u); return tors.at(T, belt_y - .012 * bump(T, 0, 50) + .062 * (.5 - v), hipR(T) + .012 + .003 * np.sin(np.pi * v))
    def paint(t): d = np.minimum(t["t"], t["b"]); return leath(t["P"]) + groove(d - .007, .0016, .0014) - .0010 * (1 - sm(0, .003, d)), dict(leather=1, leather_d=np.maximum(.8 * trim(d, .004), np.clip(.3 + .4 * fbm(t["l"] * 40, t["t"] * 40, 6), 0, .6)))
    add("belt", S, np.array([0, 12, 28, 46, 66, 90, 114, 138, 160, 180]) / 180, 2, "pelvis", paint, inside=yax, lips="tb", th=.010, lip="leather_d", mid=True)
    c = np.array([0, belt_y - .012, float(hipR(0.)) + .019])
    def S(u, v): a, b = u * 2 - 1, 1 - 2 * v; return c + np.stack([a * .046, b * .043, .006 - .010 * np.abs(a) ** 2.5 - .003 * b * b], -1)
    def paint(t):
        d = np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["t"], t["b"])); w = .0145; x, y = (t["u"] - .5) * .092, (t["v"] - .5) * .086; ton = np.abs(y) < .0052; ton = ton * (x > -.034) * (x < .042); return band(d, w, .004, .003) + .003 * ton + .0004 * fbm(x * 900, y * 900, 7), dict(leather=1, leather_d=.7, edge=np.maximum(trim(d, w), ton))
    add("buckle", S, 5, 3, "pelvis", paint, inside=c - F * .1, lips="tblr", th=.010, lip="steel", dens=1.8)
    T0 = 47.; c2 = tors.at(np.array(T0), np.array(belt_y - .052), np.array(float(hipR(T0)) + .012)); d2 = tors.dir(np.array(T0)); e2 = np.array([d2[2], 0, -d2[0]])
    def S(u, v):                                                 # a soft box: closed all round, seen from the front, sides and below
        a, b = u * 2 - 1, 1 - 2 * v; q = np.maximum(np.abs(a), np.abs(b)); r = np.clip((1 - q) / .30, 0, 1) ** .55; return c2 + (a * (.043 + .004 * (1 - b)))[..., None] * e2 + (b * .056)[..., None] * Up + (.040 * r + .004)[..., None] * d2
    def paint(t):
        a, b = t["u"] * 2 - 1, 1 - 2 * t["v"]; fl = -.18 - .30 * np.sqrt(np.clip(1 - a * a, 0, 1)); d = (b - fl) * .056; st = np.hypot(a * .043, (b + .30) * .056); return leath(t["P"]) + .0024 * sm(0, .0014, d) + groove(d - .006, .0012, .0010) + .003 * np.sqrt(np.clip(1 - (st / .008) ** 2, 0, 1)), dict(leather=1, leather_d=np.clip(.35 + .5 * bump(d, -.002, .003) + .3 * (d < 0), 0, 1), edge=trim(st, .0075))
    add("pouch", S, [0, .10, .5, .90, 1], [0, .12, .5, .88, 1], "pelvis", paint, inside=c2 - d2 * .1)
    def strap(ya, Ta, yb, Tb, w=.052, lift=.007):
        def S(u, v):
            T = Ta + (Tb - Ta) * u; y = ya + (yb - ya) * u; o = (.5 - v) * w; sl = math.atan2(yb - ya, math.radians(Tb - Ta) * .2); T = T - np.degrees(o * math.sin(sl) / .2); y = y + o * math.cos(sl); return tors.at(T, y, body(T, y) + lift + .002 * np.sin(np.pi * v))
        return S
    def paint(t): d = np.minimum(t["t"], t["b"]); st = np.abs((t["l"] / .009) % 1 - .5) < .28; return leath(t["P"]) + groove(d - .0065, .0012, .0009) + .0008 * st * bump(d, .0065, .0012), dict(leather=1, leather_d=np.maximum(.75 * trim(d, .003), np.clip(.25 + .4 * fbm(t["l"] * 40, t["t"] * 50, 8), 0, .6)))
    add("strap", strap(nk - .012, -42, belt_y + .02, 58), 11, 2, spine, paint, inside=yax, lips="tb", th=.007, lip="leather_d"); add("strap_back", strap(nk - .012, -132, belt_y + .02, -270 + 28), 11, 2, spine, paint, inside=yax, lips="tb", th=.007, lip="leather_d"); st = L[-2]
    bc, bn = st.pts(np.array([.40]), np.array([.5]))[0], st.nrm(np.array([.40]), np.array([.5]))[0]; b1 = st.pts(np.array([.44]), np.array([.5]))[0] - bc; b1 -= bn * (b1 @ bn); b1 /= np.linalg.norm(b1); b2 = np.cross(bn, b1)
    def S(u, v): a, b = u * 2 - 1, 1 - 2 * v; return bc + bn * .005 + (a * .032)[..., None] * b1 + (b * .038)[..., None] * b2 - ((.007 * b * b + .004 * a * a))[..., None] * bn
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["t"], t["b"])); x, y = (t["u"] - .5) * .064, (t["v"] - .5) * .076; ton = (np.abs(y) < .0045) * (x > -.022); return band(d, .0095, .0034, .002) + .0026 * ton, dict(leather=1, leather_d=.6, edge=np.maximum(trim(d, .0095), ton))
    add("strap_buckle", S, 3, 3, spine, paint, inside=bc - bn * .1, lips="tblr", th=.007, lip="steel", dens=1.8)
    # ================= the coat under the belt: two flaps in front, a skirt round the back, dark cloth between
    def drape(P): y = np.clip((belt_y - .02 - P[:, 1]) / .20, 0, 1); l = sm(-.13, .13, P[:, 0]); q = .97 * y ** .55 * (1 - .30 * (1 - sm(.0, .13, np.abs(P[:, 0])))); return {"pelvis": 1 - q + 1e-6, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    hem = X["calf_l"][1] + .045
    def S(u, v): T = th(u, 11, 180) - 3 * v * (1 - u); y = belt_y + .006 + (hem + .015 * np.cos(np.radians(T * 4)) - belt_y - .006) * v; return tors.at(T, y, hipR(T) + .003 + .003 * sm(0, .15, v) + (.060 + .022 * bump(T, 45, 45)) * v ** .9 + .007 * np.sin(np.radians(T * 8)) * v ** 1.5)
    def paint(t): H, d = cloth(t["P"]); e = np.minimum(t["b"], t["l"]); w = .016; T = th(t["u"], 11, 180); return H + band(e, w, .0024) + groove(e - w - .001, .0014, .0012) + .0014 * np.sin(np.radians(T * 8)) * sm(.1, .6, t["v"]), dict(tunic=1, tunic_d=np.clip(d * .8 + .35 + .35 * sm(.5, 0, t["v"]) - .3 * trim(e, w), 0, .95))
    add("skirt", S, [0, .06, .16, .27, .39, .52, .65, .77, .89, 1], [0, .28, .55, .8, 1], drape, paint, inside=yax, lips="bl", th=.008, lip="tunic_d", lining="cloth", mid=True)
    def S(u, v): T = th(u, 0, 26); y = belt_y - .02 + (hem + .03 - belt_y) * v; return tors.at(T, y, hipR(T) - .014 + .050 * v ** 1.1)
    def paint(t): H, d = cloth(t["P"]); return H + .002 * np.sin(t["u"] * 9), dict(trouser=1, cloth=d * .7)
    add("apron", S, 3, 4, drape, paint, inside=yax, lining="cloth", mid=True)
    # ================= arms: a full sleeve gathered into a laced steel bracer
    j, e, h = X["upperarm_l"], X["lowerarm_l"], X["hand_l"]; D = h[0] - j[0]; E = e[0] - j[0]; La = h[0] - e[0]; mz = lambda P, q=j: np.stack([P[..., 0], np.full(P.shape[:-1], q[1]), np.full(P.shape[:-1], q[2])], -1)
    af = Field(rays, s.V, s.region("upperarm", "lowerarm", "hand"), j, (1, 0, 0), (0, 1, 0), (0, 0, 1), .02, D * .97, nt=30, na=40, far=.16, st=1.8, sa=2.4)
    x0, x1 = -.005, E + La * .36
    def S(u, v): T = -180 + 360 * u; x = x0 + (x1 - x0) * v; r = np.maximum(af.R(T, np.clip(x, .05, 9)), .060) + .014 + .016 * np.sin(np.pi * np.clip(v, 0, 1)) + .010 * bump(v, .90, .07) - .012 * sm(.95, 1, v) + .003 * np.sin(np.radians(T * 3) + 9 * v) * sm(.3, .6, v); return af.at(T, x, r)
    def paint(t): H, d = cloth(t["P"]); T = -180 + 360 * t["u"]; f = sum(.0036 * np.exp(-((t["v"] - c - .05 * np.sin(np.radians(T + p))) / .022) ** 2) for c, p in ((.52, 30), (.61, 160), (.70, 80), (.79, 220), (.87, 10))); return H + f, dict(tunic=1, tunic_d=np.clip(.75 * d + .35 * (f < .0010) * sm(.4, .6, t["v"]), 0, .9))
    add("sleeve", S, 13, [0, .22, .42, .55, .66, .77, .87, .94, 1], ease(e[0] - .045, e[0] + .045, "upperarm_l", "lowerarm_l", 0), paint, inside=mz, mirror=True)
    def S(u, v): T = -180 + 360 * u; x = E + La * (.28 + .66 * v); return af.at(T, x, np.maximum(af.R(T, x), .046) + .010 + .012 * (1 - v) ** 1.5 + .004 * sm(.9, 1, v))
    def paint(t):                                                # his palm side is laced leather, the rest one steel tube
        T = np.abs(((-180 + 360 * t["u"]) - 90 + 180) % 360 - 180); a = (T - 24) * .00105; d = np.minimum(t["t"], t["b"]); lace = (np.abs((t["v"] * 6) % 1 - .5) < .22) * (T < 34); st_ = 1 - sm(0, .0008, a); return band(d, .010, .0026) * (a > 0) + .0022 * sm(0, .002, a) + groove(d - .0115, .0014, .0012) + .0024 * lace + .0005 * fbm(t["l"] * 60, t["t"] * 60, 9), dict(steel=1, dark=np.clip(.35 + .5 * fbm(t["l"] * 22, t["t"] * 22, 10), 0, .6), edge=np.maximum(trim(d, .010), bump(a, .002, .002)), leather_d=st_, leather=lace)
    add("bracer", S, 15, [0, .2, .6, 1], "lowerarm_l", paint, inside=mz, lips="tb", th=.007, lip="steel", mirror=True)
    # ================= shoulders: a tall plate with a raised neck edge, two lames under it
    ax = np.array([.66, .75, 0]); ax /= np.linalg.norm(ax); sd = np.array([ax[1], -ax[0], 0]); c0 = j + [-.036, -.040, .004]
    def shoulder(R, a0, a1, half, flare, neck):                  # a0..a1: degrees from the neck side over to the arm; half: how far round front and back
        def S(u, v): la = np.radians(-half + 2 * half * u) * (1 - .10 * v); lo = np.radians(a0 + (a1 - a0) * v + 9 * (np.abs(2 * u - 1) ** 2) * (1 - v) * (1 if neck else 0)); r = R + flare * v ** 2 + neck * (1 - sm(0, .22, v)) * (1 - .55 * np.abs(2 * u - 1) ** 2); return c0 + r[..., None] * (np.cos(la)[..., None] * (np.cos(lo)[..., None] * ax + np.sin(lo)[..., None] * sd) + np.sin(la)[..., None] * F * 1.02)
        return S
    def paint(t): d = np.minimum(np.minimum(t["b"], t["t"]), np.minimum(t["l"], t["r"])); w = .013; m = np.clip(.30 + .6 * fbm(t["l"] * 16, t["t"] * 16, 11) + .3 * fbm(t["l"] * 60, t["t"] * 8, 12), 0, .7); return band(d, w, .0034, .0024) + groove(d - w - .0016, .002, .0018) + .0002 * fbm(t["l"] * 40, t["t"] * 40, 13), dict(steel=1, dark=m * sm(w, w + .004, d), edge=trim(d, w))
    add("pauldron", shoulder(.192, -66, 27, 68, .012, .030), [0, .06, .15, .26, .38, .5, .62, .74, .85, .94, 1], [0, .08, .18, .34, .52, .70, .86, 1], {"clavicle_l": .75, "upperarm_l": .25}, paint, inside=c0, lips="tblr", th=.010, lip="edge", lining="cloth", mirror=True)
    add("lame1", shoulder(.184, 16, 60, 63, .014, 0), [0, .08, .22, .36, .5, .64, .78, .92, 1], [0, .35, .7, 1], {"clavicle_l": .35, "upperarm_l": .65}, paint, inside=c0, lips="blr", th=.009, lip="edge", lining="cloth", mirror=True)
    # ================= legs: wide trousers into boots
    t0, kn, an = X["thigh_l"], X["calf_l"], X["foot_l"]; Lt = t0[1] - kn[1]; Lc = kn[1] - an[1]; fl = s.V[:, 1].min(); lx = lambda P: np.stack([np.full(P.shape[:-1], kn[0]), P[..., 1], np.full(P.shape[:-1], kn[2])], -1)
    lf = Field(rays, s.V, s.region("thigh", "calf", "foot"), t0, (0, -1, 0), F, (1, 0, 0), .05, t0[1] - an[1], nt=34, na=40, far=.16, st=2.2, sa=2.6)
    def S(u, v): T = -180 + 360 * u; y = Lt * .42 + (Lt + Lc * .42 - Lt * .42) * v; return lf.at(T, y, lf.R(T, np.maximum(y, Lt * .30)) + .005 + .019 * v * np.sin(np.pi * v) + .006 * bump(v, .86, .08))
    def paint(t): H, d = cloth(t["P"]); T = -180 + 360 * t["u"]; return H + sum(.003 * np.exp(-((t["v"] - c - .04 * np.sin(np.radians(T + p))) / .025) ** 2) for c, p in ((.38, 0), (.56, 120), (.73, 240))), dict(trouser=1, cloth=d)
    add("trousers", S, 11, [0, .17, .34, .50, .67, .84, 1], ease(-kn[1] - .05, -kn[1] + .05, "thigh_l", "calf_l", 1, -1), paint, inside=lx, mirror=True)
    def S(u, v): T = -180 + 360 * u; y = Lt + Lc * (.30 + .72 * v); return lf.at(T, y, lf.R(T, np.minimum(y, Lt + Lc * .97)) + .013 + .013 * (1 - sm(.10, .20, v)) + .004 * bump(v, .8, .1))
    def paint(t): d = t["t"]; cuff = 1 - sm(.150, .158, t["v"]); return leath(t["P"]) * 1.5 + .003 * cuff + groove(d - .006, .0014, .001) + .003 * bump(t["v"], .62, .03) - .002 * bump(t["v"], .70, .02) + .003 * bump(t["v"], .82, .035), dict(leather_d=1, leather=np.clip(.45 * cuff + .3 * fbm(t["l"] * 30, t["t"] * 30, 14) + .25, 0, .9))
    add("boot_shaft", S, 11, [0, .14, .19, .5, .78, 1], "calf_l", paint, inside=lx, lips="t", th=.010, lip="leather", mirror=True)
    toe = X["ball_leaf_l"][2]; z0, z1 = an[2] - .085, toe + .020
    def S(u, v):                                                 # rings from the heel to the toe; u = 0 under the sole
        a = np.radians(360 * u); z = z0 + (z1 - z0) * v; e_ = np.clip(1 - np.clip((v - .74) / .26, 0, 1) ** 2.4, 0, 1) ** .5 * np.clip(v / .07, 0, 1) ** .45; w = np.interp(v, [0, .2, .45, .72, 1], [.052, .056, .062, .072, .070]) * e_; h_ = np.interp(v, [0, .12, .36, .50, .70, 1], [.120, .135, .135, .105, .082, .070]) * (.25 + .75 * e_)
        x = -np.sin(a); y = (1 - np.cos(a)) / 2; sq = np.sign(x) * np.abs(x) ** .72; return np.stack([kn[0] + .008 + w * sq * (1 - .25 * sm(.5, 1, y)), fl + h_ * y ** .9, z], -1)
    def paint(t): y = t["P"][..., 1] - fl; sole = 1 - sm(.018, .020, y); z = t["v"]; return leath(t["P"]) * 1.5 + .003 * sole + groove(np.abs(z - .70) * .28 * (y > .02) + (y <= .02), .0016, .0014) + .002 * bump(z, .50, .02) * (y > .04), dict(leather_d=1, leather=np.clip(.25 + .4 * fbm(t["P"][..., 0] * 40, t["P"][..., 2] * 40, 15) + .2 * sm(.7, .72, z), 0, .8) * (1 - sole), cloth=sole)
    add("boot", S, 11, [0, .06, .22, .42, .58, .72, .86, .95, 1], lambda P: (lambda q: {"foot_l": 1 - q, "ball_l": q})(sm(X["ball_l"][2] - .03, X["ball_l"][2] + .03, P[:, 2])), paint, inside=lambda P: np.stack([np.full(P.shape[:-1], kn[0]), np.full(P.shape[:-1], fl + .05), P[..., 2]], -1), mirror=True)
    head(s, add); hands(s, add); return L

def head(s, add):
    """helm, beard and lantern; all on the head but the beard's end"""
    X = s.X; F = np.array([0, 0, 1.]); hv = s.V[s.dom == "Head"]; top = hv[:, 1].max(); eye = s.b.parts[1]["V"]; ey = eye[:, 1].mean(); ez = eye[:, 2].max(); hw = np.abs(hv[(hv[:, 1] > ey + .02)][:, 0]).max(); zf, zb = hv[hv[:, 1] > ey + .05][:, 2].max(), hv[:, 2].min(); cz = (zf + zb) / 2; ry0 = hw + .020; rz = (zf - zb) / 2 + .020; by = ey + .048; H = top + .022 - by; s.face = dict(ey=ey, ez=ez, by=by, cz=cz)
    def ring(T, y, o=0.):                                       # the helm's outline at height y; T degrees from the front
        T = np.radians(T); q = np.clip((y - by) / H, 0, 1); f = np.sqrt(np.clip(1 - q ** 2.3, 0, 1)); return np.stack([np.sin(T) * (ry0 * f + o), y, cz + np.cos(T) * (rz * f + o)], -1)
    mid = lambda P: np.array([0, ey, cz]) + 0 * P; wear = lambda t, a, b: np.clip(.35 + .5 * fbm(t["l"] * 18, t["t"] * 18, a) + .3 * fbm(t["l"] * 70, t["t"] * 9, b), 0, .75)
    def S(u, v): T = 180 * u; q = np.sin(np.pi / 2 * (1 - v)); p = ring(T, by + H * q); return p
    def paint(t): return .0005 * fbm(t["P"][..., 0] * 70, t["P"][..., 1] * 70, 21) + .0004 * fbm(t["l"] * 30, t["t"] * 30, 22), dict(steel=1, dark=np.clip(wear(t, 23, 24) + .15, 0, .85))
    add("helm", S, 13, [0, .15, .30, .45, .60, .74, .87, 1], "Head", paint, inside=mid, mid=True)
    def rivets(l, y, step, r, h=.003): return studs(l, y, step, r, h)
    def S(u, v): T = 180 * u; return ring(T, by + 0 * T, .010 + .003 * np.sin(np.pi * v)) + np.stack([0 * T, .024 - .046 * v - .004 * bump(T, 0, 30) * v, 0 * T], -1)
    def paint(t): d = np.minimum(t["t"], t["b"]); r = rivets(t["l"], t["t"] - .025, .058, .0062); return band(d, .007, .002) + r, dict(steel=1, dark=wear(t, 25, 26) * (1 - trim(d, .006)) * .8, edge=np.maximum(trim(d, .0065), r > .0004))
    add("brow_band", S, 13, 2, "Head", paint, inside=mid, lips="tb", th=.010, lip="edge", mid=True)
    nose = s.nose                                                # the bar over the crown, down to the nose
    A = np.radians(np.linspace(-6, 172, 40)); arc = np.stack([0 * A, by + H * np.clip(np.sin(A), -1, 1) ** 1. , cz + rz * np.cos(A)], -1); arc[:, 1] = by + (H + .001) * np.sin(np.clip(A, 0, np.pi)); q = np.clip((arc[:, 1] - by) / H, 0, 1); arc[:, 2] = cz + np.sign(np.cos(A)) * rz * np.sqrt(np.clip(1 - q ** 2.3, 0, 1)); fr = np.array([[0, ey - .010, cz + rz + .008], [0, ey + .008, cz + rz + .007], [0, by - .010, cz + rz + .006]]); arc = np.concatenate([fr, arc[2:]]); c_ = np.array([0, by, cz]); o = arc - c_; o[:, 0] = 0; o /= np.linalg.norm(o, axis=1, keepdims=True); o[:3] = F; arc = arc + o * .015; Ls = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(arc, axis=0), axis=1))]); Ls /= Ls[-1]; arc = gaussian_filter(np.stack([np.interp(np.linspace(0, 1, 120), Ls, arc[:, i]) for i in range(3)], 1), (1.5, 0), mode="nearest"); oi = gaussian_filter(np.stack([np.interp(np.linspace(0, 1, 120), Ls, o[:, i]) for i in range(3)], 1), (2, 0), mode="nearest"); kk = np.linspace(0, 1, 120)
    def S(u, v): p = np.stack([np.interp(v, kk, arc[:, i]) for i in range(3)], -1); n = np.stack([np.interp(v, kk, oi[:, i]) for i in range(3)], -1); w = np.interp(v, [0, .05, .16, 1], [.0145, .0165, .0215, .0215]); a = u * 2 - 1; p[..., 0] += a * w; return p - n * (.005 * a * a)[..., None]
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), t["t"]); r = rivets(t["t"] - .012, (t["u"] - .5) * .043, .052, .0062); return band(d, .006, .0018) + r, dict(steel=1, dark=wear(t, 27, 28) * .8 * (1 - trim(d, .005)), edge=np.maximum(trim(d, .0055), r > .0004))
    add("helm_bar", S, 3, [0, .06, .13, .20, .30, .42, .54, .66, .78, .9, 1], "Head", paint, inside=mid, lips="tlr", th=.012, lip="edge")
    # cheek guards: from the band down beside the beard, the front edge stepped back for the eye
    fe = lambda v: np.interp(v, [0, .30, .42, .75, 1], [58, 56, 42, 40, 46]); be = lambda v: np.interp(v, [0, .5, 1], [132, 124, 96]); cl = by - .165
    def S(u, v): T = fe(v) + (be(v) - fe(v)) * u; y = by - .012 + (cl - by + .012) * v; return ring(T, by + 0 * T, .008 + .026 * v ** 1.2) + np.stack([0 * T, y - by, .012 * v], -1)
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); return band(d, .0085, .0028) + groove(d - .010, .0014, .0012) + .00015 * fbm(t["l"] * 70, t["t"] * 70, 29), dict(steel=1, dark=wear(t, 30, 31) * (1 - trim(d, .008)), edge=trim(d, .008))
    add("cheek_guard", S, [0, .15, .4, .7, 1], [0, .15, .30, .42, .58, .75, 1], "Head", paint, inside=mid, lips="lrb", th=.008, lip="edge", lining="cloth", mirror=True)
    def S(u, v): T = 108 + 72 * u; y = by - .012 - .105 * v; return ring(T, by + 0 * T, .006 + .034 * v ** 1.4) + np.stack([0 * T, y - by, 0 * T], -1)
    def paint(t): d = t["b"]; return band(d, .0085, .0028) + groove(np.abs(t["t"] - .052), .002, .0018), dict(steel=1, dark=wear(t, 32, 33) * (1 - trim(d, .008)), edge=trim(d, .008))
    add("neck_guard", S, 6, [0, .5, 1], "Head", paint, inside=mid, lips="b", th=.008, lip="edge", lining="cloth", mid=True)
    # ================= beard: one full body, long locks on it, a moustache over the lantern's roof
    ny = nose[1]; bt_ = ny - .020; end = X["neck_01"][1] - .185; s.beard = (bt_, end); strand = lambda t, sd, n=26: .0017 * np.sin((t["u"] * n * .8 + .6 * fbm(t["u"] * 5, t["v"] * 2.5, sd)) * 2 * np.pi) + .0011 * np.sin((t["u"] * n * 2.3 + .8 * fbm(t["u"] * 8, t["v"] * 3, sd + 1)) * 2 * np.pi) + .0008 * fbm(t["u"] * n * 3, t["v"] * 4, sd + 2)
    def hairp(sd, n): 
        def paint(t): h = strand(t, sd, n); q = np.clip(h / .0030, -1, 1); lit = np.exp(-(np.linalg.norm(t["P"] - s.lantern[0] * [1, 0, 1] - [0, s.lantern[1] - .085, 0], axis=-1) / .115) ** 2); return h, dict(hair=1, hair_d=np.clip(.22 - .34 * q + .40 * sm(.60, 1, t["v"]) - .3 * lit, 0, .8), hair_l=np.clip(.34 * q + .04 + .55 * lit, 0, .8) * (1 - .6 * sm(.6, 1, t["v"])))
        return paint
    hold = lambda P: (lambda q: {"Head": 1 - .55 * q, "spine_03": .55 * q})(sm(ny - .10, end, P[:, 1])); fz = cz + rz
    def S(u, v): a = -1 + 2 * u; T = np.radians(a * 88); w = np.interp(v, [0, .2, .45, .7, .9, 1], [.100, .128, .146, .132, .086, .030]); dp = np.interp(v, [0, .2, .45, .7, .9, 1], [.085, .110, .124, .122, .108, .086]); y = bt_ + .022 * np.abs(a) ** 2 + (end - bt_ - .022 * np.abs(a) ** 2 + .045 * np.abs(a) ** 1.6) * v; P = np.stack([np.sin(T) * w, y, cz + .010 + np.cos(T) * dp + .012 * v], -1); q = np.hypot(P[..., 0], P[..., 2] + .005); lie = s.body(np.degrees(np.arctan2(P[..., 0], P[..., 2] + .005)), np.minimum(y, X["neck_01"][1] - .02)) + .022; f = np.maximum(1, lie / np.maximum(q, 1e-6)) ** sm(X["neck_01"][1] + .03, X["neck_01"][1] - .03, y); P[..., 0] *= 1 + (f - 1) * .35; P[..., 2] = (P[..., 2] + .005) * f - .005; return P          # it lies on his chest, not in it
    add("beard", S, 17, [0, .12, .28, .45, .62, .78, .91, 1], hold, hairp(40, 44), inside=lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1)); core = S
    r2 = np.random.default_rng(8)
    for i, (a0, v0, v1, w) in enumerate(((-.92, .02, .80, .036), (-.72, .06, .92, .040), (-.50, .12, 1.0, .040), (-.27, .30, 1.08, .040), (-.03, .45, 1.16, .038), (.22, .34, 1.09, .040), (.46, .14, 1.02, .040), (.70, .05, .90, .040), (.91, .02, .82, .036))):
        def S(u, v, a0=a0, v0=v0, v1=v1, w=w, ph=r2.uniform(0, 6)):
            q = v0 + (v1 - v0) * v; aa = a0 * (1 - .10 * v) + .05 * np.sin(4.5 * v + ph) * v; c = core((aa + 1) / 2, np.minimum(q, 1)); c = c + np.stack([0 * q, -np.maximum(q - 1, 0) * .24, 0 * q], -1); T = np.radians(aa * 88); n = np.stack([np.sin(T), 0 * T, np.cos(T)], -1); sx = np.stack([np.cos(T), 0 * T, -np.sin(T)], -1); b = u * 2 - 1; ww = w * np.interp(v, [0, .2, .6, .9, 1], [.35, .9, 1, .5, .05]); return c + n * (.004 + .015 * np.sin(np.pi * np.clip(v * .95 + .05, 0, 1)) * (1 - b * b) - .008 * b * b)[..., None] + sx * (b * ww)[..., None]
        add(f"lock{i}", S, [0, .3, .7, 1], [0, .25, .5, .75, .92, 1], hold, hairp(42 + 2 * i, 10), inside=lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1))
    def S(u, v): x = .004 + .088 * v; y0 = ny - .021 + .008 * np.sin(np.pi * np.clip(v * 1.4, 0, 1)) - .050 * v ** 1.8; w = np.interp(v, [0, .25, .6, .9, 1], [.012, .019, .017, .008, .002]); b = 1 - 2 * u; return np.stack([x, y0 + b * w, fz + .024 - .050 * v ** 1.7 + .012 * (1 - b * b) * np.interp(v, [0, .3, 1], [.8, 1, .3])], -1)
    add("moustache", S, [0, .33, .67, 1], [0, .2, .45, .7, .9, 1], "Head", hairp(60, 7), inside=lambda P: P * [1, 1, 0] + [0, 0, cz], mirror=True)
    def S(u, v): x = .010 + .048 * u; b = 1 - 2 * v; w = .0100 * np.interp(u, [0, .3, 1], [.9, 1, .35]); return np.stack([x, ey + .0125 + .021 * u - .013 * u * u + b * w, ez + .010 - .020 * u ** 2 + .006 * (1 - b * b)], -1)
    add("brow", S, 4, 3, "Head", lambda t: (lambda h: (h, dict(hair=1, hair_d=np.clip(.4 - h * 200, 0, .8))))(.0012 * np.sin((t["v"] * 4 + t["u"] * 9) * 6.28)), inside=lambda P: P - F, mirror=True)
    # his hair and a leather collar close the gap between helm and shirt
    def S(u, v): T = 58 + 122 * u; r = .094 + .030 * v; y = by - .050 + (X["neck_01"][1] + .010 - by + .050) * v; return np.stack([np.sin(np.radians(T)) * r * 1.08, y + 0 * T, cz - .012 + np.cos(np.radians(T)) * r * 1.05 - .018 * v], -1)
    add("nape", S, 9, [0, .35, .7, 1], ease(X["neck_01"][1] - .01, X["Head"][1] + .03, "spine_03", "Head"), hairp(64, 22), inside=lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1), mid=True)
    # ================= the lantern on his jaw: roof, six panes, foot
    Z = 1.34; y0 = ny - .058; lc = np.array([0, 0, float(max(core(np.array(.5), np.array(q))[2] for q in np.linspace(.1, .75, 8))) + .046]); s.lantern = (lc, y0); R = .047; hexr = lambda T: np.cos(np.pi / 6) / np.cos(((np.radians(T) + np.pi / 6) % (np.pi / 3)) - np.pi / 6)
    axl = lambda P: P * [0, 1, 0] + lc
    def turned(name, prof, paint, nu=np.r_[0, np.arange(6) / 6 + 1 / 12, 1], nv=None, hexa=True):
        vs, rr, yy = [np.array(q, float) for q in zip(*prof)]; S = lambda u, v: (lambda T, r: np.stack([lc[0] + r * Z * np.sin(np.radians(T)), y0 + np.interp(v, vs, yy) * Z, lc[2] + r * Z * np.cos(np.radians(T))], -1))(360 * u, np.interp(v, vs, rr) * (hexr(360 * u) if hexa else 1)); add(name, S, nu, vs, "Head", paint, inside=axl, dens=1.6)
    met = lambda a, b: (lambda t: (.0005 * fbm(t["l"] * 90, t["t"] * 90, a) + groove(np.minimum(t["b"], t["t"]) - .004, .0012, .001), dict(dark=1, steel=np.clip(.25 + .5 * fbm(t["l"] * 30, t["t"] * 30, b), 0, .7), edge=trim(t["b"], .003))))
    turned("lamp_roof", [(0, .002, .030), (.12, .013, .029), (.22, .015, .018), (.32, .024, .014), (.85, .060, -.014), (1, .058, -.022)], met(70, 71))
    def paint(t): x = (t["u"] * 6 + .5) % 1; e = np.minimum(np.minimum(x, 1 - x) * R, np.minimum(t["t"], t["b"])); w = .0052; fr_ = trim(e, w); q = np.exp(-(((x - .5) / .42) ** 2 + ((t["v"] - .55) / .42) ** 2)); return .0035 * fr_, dict(glow=1, glow_c=np.clip(q * 1.1, 0, 1), dark=fr_, steel=.4 * fr_)
    turned("lamp_glass", [(0, R, -.020), (1, R * .93, -.108)], paint)
    ht = np.array([[0, y0 + .036, lc[2] + .001], [0, y0 + .052, lc[2] - .004], [0, y0 + .058, lc[2] - .020], [0, y0 + .050, lc[2] - .046], [0, y0 + .034, lc[2] - .070]])   # the hook he bites on: from the roof up and back under the moustache
    def S(u, v): c_ = np.stack([np.interp(v, np.linspace(0, 1, 5), ht[:, i]) for i in range(3)], -1); return c_ + np.stack([(u * 2 - 1) * .011, 0 * u, 0 * u], -1)
    add("lamp_hook", S, 2, 5, "Head", met(74, 75), inside=lambda P: np.array([0, y0 + .030, lc[2] - .030]) + 0 * P, lips="lr", th=.008, lip="dark")
    turned("lamp_foot", [(0, .050, -.106), (.45, .053, -.112), (.8, .049, -.122), (1, .002, -.126)], met(72, 73))

def poly(sc=1.): return np.array([[0, .400], [.225, .255], [.190, -.215], [0, -.375], [-.190, -.215], [-.225, .255]]) * sc
def hands(s, add):
    """the club in his right fist, the shield on his left forearm"""
    X = s.X; F = np.array([0, 0, 1.]); hr = X["hand_r"]; g0 = np.array([X["middle_01_r"][0] - .000, hr[1] - .040, X["middle_01_r"][2] + .012]); ax = lambda P: np.stack([np.full(P.shape[:-1], g0[0]), np.full(P.shape[:-1], g0[1]), P[..., 2]], -1); s.grip = g0
    zz = [-.150, -.140, -.05, .06, .20, .36, .47, .535, .562, .568]; rr = [.004, .022, .0205, .0225, .031, .043, .050, .047, .028, .003]
    def S(u, v): z = np.interp(v, np.linspace(0, 1, 10), zz); r = np.interp(v, np.linspace(0, 1, 10), rr); a = 2 * np.pi * u; r = r * (1 + .05 * np.sin(2 * a + z * 9) + .04 * np.sin(3 * a - z * 14)); return np.stack([g0[0] + np.cos(a) * r + .010 * np.sin(z * 7), g0[1] + np.sin(a) * r, g0[2] + z], -1)
    def paint(t):
        z = t["P"][..., 2] - g0[2]; a = t["u"]; gr = np.sin((a * 9 + 1.2 * fbm(a * 5, z * 7, 80)) * 6.28); kn = sum(np.exp(-((((a - ka + .5) % 1 - .5) * .28) ** 2 + (z - kz) ** 2) / kr ** 2) for ka, kz, kr in ((.2, .30, .016), (.7, .42, .018), (.45, .16, .012))); wr = (z < .075) * (z > -.135); lw = np.abs((z / .017 + a) % 1 - .5) * 2; worn = sm(.50, .545, z + .02 * fbm(a * 7, z * 30, 81)); chip = np.clip(fbm(a * 11, z * 26, 82) * 2 - 1.1, 0, 1)
        return np.where(wr, .002 * np.sqrt(np.clip(1 - lw ** 2, 0, 1)), .0012 * gr - .003 * kn - .002 * chip), dict(wood=1, wood_d=np.clip(.30 - .32 * gr + kn, 0, .9), wood_l=np.clip(worn * .8 + chip * .6, 0, .9), leather_d=wr, leather=wr * .5 * (1 - lw))
    add("club", S, 11, 10, "hand_r", paint, inside=ax)
    # the shield looks along +y in the T-pose; its long side along z
    e, h = X["lowerarm_l"], X["hand_l"]; c = np.array([e[0] + (h[0] - e[0]) * .62, h[1] + .098, h[2] + .010]); Q = poly(); W2, H0, H1 = .225, .400, -.375
    def dist(x, y):
        d = np.full(np.shape(x), 9.); n = len(Q)
        for i in range(n): a, b = Q[i], Q[(i + 1) % n]; t = b - a; t = t / np.linalg.norm(t); d = np.minimum(d, (x - a[0]) * t[1] - (y - a[1]) * t[0])
        return d
    xy = lambda u, v: ((u * 2 - 1) * W2, H0 + (H1 - H0) * v); bosc = np.array([0, .02]); D = np.array([[0, .125], [.098, 0], [0, -.125], [-.098, 0]])
    def rib(x, y):                                               # distance to the ribs, from the boss's corners to the rim's
        d = np.full(np.shape(x), 9.)
        for a, b in ((D[1], Q[1]), (D[3], Q[5]), (D[1], Q[2]), (D[3], Q[4]), (D[0], Q[0]), (D[2], Q[3])): a = a + bosc; t = b - a; q = np.clip(((x - a[0]) * t[0] + (y - a[1]) * t[1]) / (t @ t), 0, 1); d = np.minimum(d, np.hypot(x - a[0] - t[0] * q, y - a[1] - t[1] * q))
        return d
    hgt = lambda x, y: .030 * (1 - (x / W2) ** 2) + .010 * (1 - (y / .4) ** 2); pyr = lambda x, y: np.abs(x) / .098 + np.abs(y - bosc[1]) / .125
    def S(u, v): x, y = xy(u, v); return c + np.stack([x, hgt(x, y), y], -1)
    def paint(t):
        x, y = xy(t["u"], t["v"]); d = dist(x, y); r = rib(x, y); w = .027; q = pyr(x, y); ri = trim(r, .011) * (q > 1); fr = trim(np.abs(q - 1.10) * .075, .0085); s1 = np.concatenate([Q[i] * .935 + (Q[(i + 1) % 6] - Q[i]) * .935 * f for i in range(6) for f in (0., .5)]).reshape(-1, 2); st = np.min([np.hypot(x - a[0], y - a[1]) for a in s1], 0); rv = .0035 * np.sqrt(np.clip(1 - (st / .0085) ** 2, 0, 1)); pn = np.minimum(np.minimum(d - w, r - .011), (q - 1.2) * .075); sc_ = np.clip(fbm(x * 9 + y * 60, y * 9 - x * 60, 90) * 1.6 - 1., 0, 1)
        return band(d, w, .004, .008) + .0036 * np.maximum(ri, fr) - .0026 * bump(pn, .010, .003) * (pn > 0) + rv + .0003 * fbm(x * 45, y * 45, 91) - .0004 * sc_, dict(steel=1, dark=np.clip(.45 + .55 * fbm(x * 14, y * 14, 92), 0, .75) * (pn > 0), edge=np.clip(np.maximum(np.maximum(trim(d, w), ri), fr) * .75 + .3 * sc_, 0, .9))
    P = np.concatenate([Q * .9995, Q * .60, [[0, .02]]]); mid = [(Q[i] + Q[(i + 1) % 6]) / 2 * .9995 for i in (1, 4)]; uv = lambda P: np.c_[(P[:, 0] / W2 + 1) / 2, (P[:, 1] - H0) / (H1 - H0)]; fc = [z for i in range(6) for z in ([i, (i + 1) % 6, 6 + (i + 1) % 6], [i, 6 + (i + 1) % 6, 6 + i], [6 + i, 6 + (i + 1) % 6, 12])]
    add("shield", S, 3, 3, "lowerarm_l", paint, inside=c - [0, .3, 0], mesh=(np.clip(uv(P), 0, 1), np.array(fc)), dens=.9)
    def S(u, v): x, y = xy(u, v); return c + np.stack([x, hgt(x, y) - .022, y], -1)
    def paint(t): x, y = xy(t["u"], t["v"]); d = dist(x, y); pl = np.abs((x / .062) % 1 - .5) * .062; return .0012 * np.sin((x * 160 + fbm(x * 30, y * 6, 93)) * 6.28) * .5 - .003 * trim(.031 - pl, .0016) + band(d, .02, .003), dict(wood_d=1, wood=np.clip(.45 + .5 * fbm(x * 60, y * 7, 94), 0, .8) * (pl < .029), steel=trim(d, .02))
    add("shield_back", S, 3, 3, "lowerarm_l", paint, inside=c + [0, .3, 0], mesh=(np.clip(uv(P), 0, 1), np.array(fc)), dens=.5)
    ringp = np.concatenate([Q, Q[:1]]); ku = np.linspace(0, 1, 7)
    def S(u, v): x, y = [np.interp(u, ku, ringp[:, i]) for i in (0, 1)]; return c + np.stack([x, hgt(x, y) - .022 * v, y], -1)
    add("shield_edge", S, 7, 2, "lowerarm_l", lambda t: (.0006 * fbm(t["l"] * 60, t["t"] * 60, 95), dict(edge=1, dark=np.clip(.2 + .5 * fbm(t["l"] * 30, t["t"] * 30, 96), 0, .5))), inside=c, dens=.5)
    for i in range(4):                                           # the gold boss: four flat faces up to a point
        a, b = D[i] + bosc, D[(i + 1) % 4] + bosc; A3, B3, T3 = [c + np.array([q[0], hgt(q[0], q[1]) + z, q[1]]) for q, z in ((a, .002), (b, .002), (bosc, .046))]
        def S(u, v, A3=A3, B3=B3, T3=T3): return (A3 * (1 - u[..., None]) + B3 * u[..., None]) * (1 - v[..., None]) + T3 * v[..., None]
        add(f"boss{i}", S, 2, 2, "lowerarm_l", lambda t: (band(t["t"], .007, .002), dict(gold=1, edge=.35 * np.maximum(trim(t["l"], .0022), trim(t["r"], .0022)))), inside=c - [0, .3, 0])
    for i, x in enumerate((-.075, .045)):                        # two leather loops round his forearm
        def S(u, v, x=x): a = np.pi * u; return np.stack([c[0] + x + .040 * (v - .5), h[1] + .085 - .150 * np.sin(a), h[2] + .078 * np.cos(a)], -1)
        add(f"arm_loop{i}", S, 9, 2, "lowerarm_l", lambda t: (groove(np.minimum(t["t"], t["b"]) - .005, .0012, .001), dict(leather=1, leather_d=.4)), inside=lambda P: np.stack([P[..., 0], np.full(P.shape[:-1], h[1]), np.full(P.shape[:-1], h[2])], -1), lining="leather_d", th=.004)

def thin(s):
    """of the base body only the front of the face, the eyes and the fists show"""
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; f = s.face; c = V[F].mean(1); hd = (s.dom[F] == "Head").all(1) & (c[:, 2] > f["cz"] + .02) & (c[:, 1] > s.nose[1] - .050) & (c[:, 1] < f["by"] + .03); hn = np.isin(s.dom[F], [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb"))]).any(1); import clemence_head as ch
    for name, part, keep, share, m, tex in (("face", p, hd, .62, 0, "skin"), ("hands", p, hn, .34, 0, "skin"), ("eyes", b.parts[1], None, .30, 7, "eyes")):
        FF = part["F"] if keep is None else part["F"][keep]; uv = ch.uv_of(b, 2 if part is p else 1); V2, F2, J2, W2, U2 = decimate(part["V"], FF, part["J"], part["W"], uv, share, len(b.jn)); s.P.append(dict(name=name, V=V2, F=F2, J=J2, W=W2, uv=U2, N=ch.normals(V2, F2), tex=tex, m=np.full(len(F2), m)))
def decimate(V, F, J, W, uv, share, nj):
    import bpy
    if share >= 1: ids, inv = np.unique(F, return_inverse=True); return V[ids], inv.reshape(-1, 3), J[ids], W[ids], uv[ids]
    ids, inv = np.unique(F, return_inverse=True); F = inv.reshape(-1, 3); V, J, W, uv = V[ids], J[ids], W[ids], uv[ids]; q, back = np.unique(V.round(6), axis=0, return_inverse=True); back = back.ravel(); first = np.zeros(len(q), int); first[back] = np.arange(len(V)); G = back[F]; ok = (G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 0] != G[:, 2]); G, F = G[ok], F[ok]
    me = bpy.data.meshes.new("d"); me.from_pydata(q.tolist(), [], G.tolist()); l = me.uv_layers.new(name="u"); l.data.foreach_set("uv", uv[F.ravel()].ravel()); ob = bpy.data.objects.new("d", me); bpy.context.scene.collection.objects.link(ob); [ob.vertex_groups.new(name=str(i)) for i in range(nj)]
    for v, i in enumerate(first):
        for a, w in zip(J[i], W[i]):
            if w > 0: ob.vertex_groups[int(a)].add([v], float(w), "ADD")
    md = ob.modifiers.new("d", "DECIMATE"); md.ratio = share; md.use_collapse_triangulate = True; e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); X = np.array([v.co[:] for v in m.vertices]); JJ = np.zeros((len(X), 4), int); WW = np.zeros((len(X), 4))
    for i, v in enumerate(m.vertices):
        for z, (w, gr) in enumerate(sorted(((x.weight, x.group) for x in v.groups), reverse=True)[:4]): JJ[i, z], WW[i, z] = gr, w
    WW /= WW.sum(1, keepdims=True); T = np.array([p.vertices[:] for p in m.polygons]); UL = np.array([d.uv[:] for d in m.uv_layers[0].data])[np.array([p.loop_indices[:] for p in m.polygons])]; key = np.c_[T.ravel(), (UL.reshape(-1, 2) * 1e5).round()]; k_, at, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); vid = T.ravel()[at]; bpy.data.objects.remove(ob); return X[vid], inv.reshape(-1, 3), JJ[vid], WW[vid], UL.reshape(-1, 2)[at]

def build(parts, side, C, out, hero="hobb", model=None, plates=plates, thin=thin, glow=("lamp_glass",)):
    s = (model or Model)(); b = s.b; hv = s.V[(s.dom == "Head") & (np.abs(s.V[:, 0]) < .01)]; ey = b.parts[1]["V"][:, 1].mean(); q = hv[(hv[:, 1] < ey - .01) & (hv[:, 1] > ey - .075)]; s.nose = q[q[:, 2].argmax()]; L = plates(s); flats = {}; F0 = 16
    import export_hero as xh
    for dens in np.arange(2600, 400, -20.):
        sz = {p.name: (max(8, int(p.W * dens * p.dens)) + 8, max(8, int(p.Hh * dens * p.dens)) + 8) for p in L}; sz.update({"flat_" + m: (F0, F0) for m in ORDER}); at = xh.maxrects(sz, side, side) if sum(a * b for a, b in sz.values()) < .97 * side ** 2 else None
        if at: break
    print(f"[{hero}] {len(L)} plates, {dens:.0f} texels a metre on a {side} sheet, {sum(a * b for a, b in sz.values()) / side ** 2:.0%} used")
    A = np.zeros((side, side, 3)); A[:] = (90, 74, 56); N = np.zeros((side, side, 3)); N[..., 2] = 1; M = np.zeros((side, side, 2)); M[..., 1] = .3; GL = np.zeros((side, side)); n = {}
    for m in ORDER: x, y = at["flat_" + m]; A[y:y + F0, x:x + F0] = MATERIAL[m][0]; M[y:y + F0, x:x + F0] = MATERIAL[m][1:]; flats[m] = tuple((q + d) / side for q, d in zip((x, y, x + F0, y + F0), (4, 4, -4, -4)))
    for p in L:
        x, y = at[p.name]; w, h = sz[p.name]; pad = lambda a: np.pad(a, ((4, 4), (4, 4)) + ((0, 0),) * (a.ndim - 2), mode="edge"); rgb, me, smo, nn, hh = map(pad, p.raster(w - 8, h - 8)); cav = np.clip((gaussian_filter(hh, 5) - hh) / .0012, -1, 1); rgb = rgb * (1 - .42 * np.clip(cav, 0, 1) + .12 * np.clip(-cav, 0, 1))[..., None]
        if p.name in glow: GL[y:y + h, x:x + w] = (rgb[..., 0] > 190) * 1.; rgb = np.where(rgb[..., :1] > 190, rgb / (1 + .12 * np.clip(-cav, 0, 1))[..., None], rgb)
        A[y:y + h, x:x + w] = rgb; M[y:y + h, x:x + w, 0] = me; M[y:y + h, x:x + w, 1] = smo; N[y:y + h, x:x + w] = nn; rect = ((x + 4) / side, (y + 4) / side, (x + w - 4) / side, (y + h - 4) / side); c = 0
        for q, (V, F, nv, uv) in enumerate(p.build(rect, flats)): c += len(F) * (2 if p.mirror else 1); s.add(p.name + ("" if q == 0 else "_in" if (p.lining and q == len(p.lips) + 1) else "_rim"), V, F, p.w(V) if callable(p.w) else p.w, p.mirror, nv, uv, MAT_ID)
        n[p.name] = c
    thin(s); s.face_dens = (s.nose[1] - .06, 2.2); n.update({q["name"]: len(q["F"]) for q in s.P if q["name"] in ("face", "hands", "eyes", "body")}); save = lambda a, f: Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(out, f)); save(A, "armour_albedo.png"); save((N * .5 + .5) * 255, "armour_normal.png"); save(np.dstack([M * 255, np.zeros((side, side))]), "armour_mat.png"); save(GL * 255, "armour_glow.png"); return s, n

def paint_skin(s, size=1024):
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; k_ = (s.dom[F] == "Head").all(1) | np.isin(s.dom[F], [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb", "lowerarm"))]).any(1); N = ch.normals(V, F); A, m = ch.raster(ch.uv_of(b, 2), F[k_], np.c_[V, N], size); q = A[m]; x, y, z, nx, ny, nz = q.T; ax = np.abs(x); C = np.tile(np.array([196., 136, 102]), (len(q), 1)); ey, ez, nose = s.face["ey"], s.face["ez"], s.nose; ex = np.abs(b.parts[1]["V"][:, 0]).mean(); hd = ax < .2
    def mix(col, a): a = np.clip(a, 0, 1)[:, None]; C[:] = C * (1 - a) + np.array(col, float) * a
    e = lambda cx, cy, rx, ry: hd * np.exp(-(((ax - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)) * (z > s.face["cz"])
    mix((196, 92, 70), .75 * e(0, nose[1] + .004, .022, .018)); mix((198, 104, 78), .6 * e(.050, ey - .035, .022, .016)); mix((96, 54, 40), .75 * e(ex, ey + .004, .026, .017)); mix((92, 50, 36), .55 * e(ex + .004, ey - .017, .020, .004)); mix((112, 62, 46), .6 * e(0, ey + .016, .005, .012)); mix((70, 36, 26), .8 * e(.012, nose[1] - .012, .006, .004)); mix((224, 158, 122), .5 * e(0, nose[1] + .024, .005, .014)); mix((120, 72, 50), .5 * hd * sm(ey + .02, ey + .04, y))
    mix((150, 88, 62), (~hd) * np.clip(.25 + .4 * fbm(x * 60, z * 60 + y * 60, 50), 0, .6)); mix((206, 142, 106), (~hd) * .4 * sm(.3, .8, ny)); C *= (1 + .05 * fbm(x * 220, y * 220 + z * 200, 51))[:, None]; img = np.zeros((size, size, 3)); img[m] = C; return ch.spread(img, m, 8)
def paint_eyes(s, size=256):
    import clemence_head as ch, face_fit as ff
    p = s.b.parts[1]; V, F = p["V"], p["F"]; out = np.zeros((size, size, 3)); A, m = ch.raster(ch.uv_of(s.b, 1), F, V, size); q = A[m]; C = np.zeros((len(q), 3))
    for sd in (1, -1):
        e = V[V[:, 0] * sd > 0]; c = ff.least_squares(lambda t: np.linalg.norm(e - t[:3], axis=1) - t[3], [*e.mean(0), .016]).x; k_ = q[:, 0] * sd > 0; d = (q[k_] - c[:3]) / c[3]; a = np.degrees(np.arccos(np.clip(d @ np.array([0, .02, 1.]), -1, 1))); col = np.tile(np.array([176., 156, 136]), (len(d), 1)); mx = lambda n, w: col * (1 - np.clip(w, 0, 1)[:, None]) + np.array(n, float) * np.clip(w, 0, 1)[:, None]
        col = mx((120, 92, 78), .7 * sm(.10, .4, d[:, 1])); col = mx((40, 24, 14), sm(31, 28, a)); col = mx((112, 72, 34), sm(26, 20, a)); col = mx((10, 7, 5), sm(13, 11, a)); h = d - [.13, .19, 1]; col = mx((255, 246, 230), sm(.09, .06, np.linalg.norm(h[:, :2], axis=1))); C[k_] = col
    out[m] = C; return ch.spread(out, m, 6)
def cardpose(s, C):
    """the card's stance: square to us, club held low across him, shield arm bent in front"""
    b = s.b; L = b.locals_(C, "Sword_Idle", 0.); keep = [n for n in b.jn if n.startswith(("index", "middle", "ring", "pinky", "thumb"))]; G = b.globals_([b.rest[i] if n in b.jn and n not in keep else L[i] for i, n in enumerate(b.names)])
    aim(b, G, "upperarm_r", "lowerarm_r", (-.52, -1, -.05)); aim(b, G, "lowerarm_r", "hand_r", (.06, -.72, .70)); aim(b, G, "upperarm_l", "lowerarm_l", (.55, -1, .15)); aim(b, G, "lowerarm_l", "hand_l", (-.62, .05, .78)); aim(b, G, "thigh_l", "calf_l", (.16, -1, .03)); aim(b, G, "thigh_r", "calf_r", (-.16, -1, 0)); twist(b, G, "lowerarm_r", "hand_r", (0, 0, 1), (.80, .62, .3)); twist(b, G, "lowerarm_l", "hand_l", (0, 1, 0), (.70, -.05, .72)); return np.stack([G[q] @ b.IBM[i] for i, q in enumerate(b.joints)])
POSES = [("Sword_Idle", .3), ("Sword_Attack", .42), ("Jog_Fwd_Loop", .30), ("Hit_Kneel", .55), ("Punch_Cross", .5), ("Defeat_Slump", .9)]
def preview(OUT, hero, build, paint_skin, paint_eyes, cardpose, POSES):
    """the textures and scene.npz for render_blockout.py"""
    os.makedirs(OUT, exist_ok=True); C = g.Clips(os.path.join(bt.BF, "../models/ubc_anims.glb")); s, n = build(None, 2048, C, OUT); save = lambda a, f: Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, f)); save(paint_skin(s), "skin.png"); save(paint_eyes(s), "eyes.png"); save(np.zeros((8, 8, 3)), "hair.png")
    sc = {"names": np.array([p["name"] for p in s.P])}; Ms = {f"{c}@{u}": s.b.mats(C, c, u) for c, u in POSES}; Ms["card"] = cardpose(s, C); Ms["bind"] = np.stack([np.eye(4)] * len(s.b.joints))
    for i, p in enumerate(s.P):
        sc.update({f"F{i}": p["F"], f"m{i}": p["m"], f"uv{i}": p["uv"], f"N{i}": p["N"]})
        for q, M in Ms.items(): v = bt.skin(M, p["V"], p["J"], p["W"]); sc[f"{q}|{i}"] = v.astype("f4"); sc[f"{q}_N{i}"] = (bt.skin(M, p["V"] + p["N"] * .01, p["J"], p["W"]) - v) * 100
    np.savez(os.path.join(OUT, "scene.npz"), **sc); print(f"[{hero}] triangles:", ", ".join(f"{a} {c}" for a, c in n.items())); print(f"[{hero}] {sum(n.values())} in all, {max(p['V'][:, 1].max() for p in s.P):.2f} m tall")
if __name__ == "__main__": preview(sys.argv[1], "hobb", build, paint_skin, paint_eyes, cardpose, POSES)
