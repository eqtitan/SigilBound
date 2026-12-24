"""Gorrum Slagheart by hand (free; our own shapes on the CC0 base body, 2026-12-24).

    python gorrum_armour.py OUT_DIR      then render_blockout.py; the plate kit, model class and sheet builder are hobb_armour's

A Rare hero, 12,000 to 15,000 triangles. His chest and upper arms are bare: the base body's own skin, with muscles as one height
function (muscle()) in the base body's coordinates. The mesh takes its broad shape, the normal map and the paint its lines.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import hobb_armour as hb, armour_kit as k; from hobb_armour import *; from scipy.spatial import cKDTree
BODY = dict(height=1.0, head=.93, shoulders=1.30, chest_w=1.28, chest_d=1.30, waist_w=1.22, waist_d=1.22, hips_w=1.14, hips_d=1.16, arm=1.0, arm_w=1.50, hand=1.22, leg=.97, thigh_w=1.25, calf_w=1.28, foot=1.15, neck_w=1.50, neck=.80, jaw=5, cheeks=3, brow=-5, chin=3, nose=3, nose_w=3)
MATERIAL.clear(); MATERIAL.update(iron=((104, 97, 93), .82, .40), iron_d=((56, 50, 48), .72, .36), edge=((158, 148, 138), .88, .52), leather=((84, 54, 36), 0, .34), leather_d=((44, 29, 21), 0, .28), leather_l=((128, 88, 58), 0, .34), cloth=((58, 38, 29), 0, .16), cloth_d=((32, 22, 19), 0, .14), fur=((112, 84, 62), 0, .14), fur_d=((46, 32, 25), 0, .10), fur_l=((150, 118, 88), 0, .18),
    horn=((120, 101, 80), 0, .34), horn_d=((60, 47, 38), 0, .26), horn_l=((156, 134, 106), 0, .40), hair=((76, 48, 34), 0, .24), hair_d=((38, 24, 18), 0, .20), hair_l=((114, 74, 50), 0, .28), lava=((214, 52, 8), 0, .2), lava_c=((240, 98, 20), 0, .2))
k.ORDER[:] = list(MATERIAL)
SHEET = (1560, 1560); GLOW = .36; DARK = ("beard", "braid", "moustache", "brow", "kilt", "strip", "trousers", "boot", "belt", "fur", "pouch", "strap", "wrap", "haft"); CALM = ("beard", "braid", "moustache", "fur"); GLOWS = ("pauldron", "lame", "gaunt0", "gaunt1", "gaunt2", "ox", "hammer")

def muscle(P, N):
    """height of his muscles over the base body, in metres: (broad shape for the mesh, all of it for the maps). P, N on the base body in its T-pose"""
    x, y, z = np.moveaxis(P, -1, 0); ax = np.abs(x); fr, bk = sm(-.15, .35, N[..., 2]), sm(-.15, .35, -N[..., 2]); tor = sm(.235, .200, ax); arm = sm(.185, .225, ax)
    dome = lambda cx, cy, rx, ry, p=2.: (lambda q: q * q * (3 - 2 * q))(np.clip(1.15 * (1 - np.abs((ax - cx) / rx) ** p - np.abs((y - cy) / ry) ** p), 0, 1)); soft = lambda cx, cy, rx, ry: np.exp(-((ax - cx) / rx) ** 2 - ((y - cy) / ry) ** 2)
    pec = fr * tor * soft(.082, 1.375, .078, .058); lat = tor * soft(.165, 1.30, .05, .09); trap = tor * soft(.085, 1.49, .06, .035); delt = np.exp(-((ax - .225) / .055) ** 2) * sm(-.6, .4, N[..., 1] + np.abs(N[..., 2]))
    up = np.clip(N[..., 2] * .8 + N[..., 1] * .5, 0, 1); dn = np.clip(-N[..., 2] * .8 - N[..., 1] * .3, 0, 1); bic = arm * up * np.exp(-((ax - .335) / .055) ** 2); tri = arm * dn * np.exp(-((ax - .315) / .060) ** 2)
    broad = .026 * pec + .012 * lat + .014 * trap + .014 * delt + .016 * bic + .012 * tri
    ab = sum(dome(.036, c, .034, r, 2.6) for c, r in ((1.262, .028), (1.200, .029), (1.137, .030), (1.070, .032))) * fr; pl = dome(.082, 1.368, .086, .066, 2.4) * fr * tor; ser = sum(dome(.150 - .010 * i, 1.272 - .034 * i, .030, .021) for i in range(3)) * sm(-.1, .3, N[..., 2] + .4) * tor
    obl = fr * tor * bump(ax, .078 + .25 * (1.20 - y) * (y > 1.02), .007) * sm(1.29, 1.24, y); mid = fr * tor * bump(x, 0, .006) * sm(1.03, 1.06, y) * sm(1.47, 1.43, y); col = fr * tor * bump(y, 1.476 - .10 * np.clip(ax - .03, 0, 1) + .15 * np.clip(ax - .10, 0, 1), .008) * sm(.015, .03, ax) * sm(.19, .16, ax)
    sp = bk * tor * bump(x, 0, .010); er = bk * tor * bump(ax, .034, .020) * sm(1.40, 1.30, y); sca = bk * tor * dome(.105, 1.385, .070, .070); lt = bk * tor * dome(.115, 1.235, .070, .100)
    dl = np.exp(-((ax - .268) / .008) ** 2) * sm(.0, .5, np.abs(N[..., 2])); bl = arm * bump(np.arctan2(N[..., 1], N[..., 2]) * np.sign(N[..., 2] + 9), -.75, .22) * sm(.27, .30, ax) * sm(.42, .39, ax)
    fine = .011 * pl + .0060 * ab + .0030 * ser - .0025 * obl - .004 * mid + .003 * col - .007 * sp + .004 * er + .006 * sca + .005 * lt - .003 * dl - .003 * bl
    return broad, broad * 0 + fine

class Gorrum(hb.Model):
    def __init__(s, body=None):
        super().__init__(body or BODY); import clemence_head as ch; p = s.b.parts[2]; s.N0 = ch.normals(s.V0, s.F); br, fi = muscle(s.V0, s.N0); n = ch.normals(p["V"], s.F); p["V"] = s.V = p["V"] + n * (br + .8 * fi)[:, None]; s.tree = cKDTree(s.V); s.pJ, s.pW = p["J"], p["W"]
    def skinw(s, P):
        """a strap moves as the skin under it: the blend of the four nearest skin points"""
        d, i = s.tree.query(P, k=4); a = 1 / (d + 1e-4); a /= a.sum(1, keepdims=True); full = np.zeros((len(P), len(s.jn))); r = np.arange(len(P))
        for q in range(4):
            for z in range(4): np.add.at(full, (r, s.pJ[i[:, q], z]), a[:, q] * s.pW[i[:, q], z])
        J = np.argsort(-full, 1)[:, :4]; W = np.take_along_axis(full, J, 1); return J, W / W.sum(1, keepdims=True)

def cracks(P, sd=0, sc=11., w=.055, cover=.10):
    """where the slag still burns: thin branching lines inside patches. 0..1"""
    x, y, z = np.moveaxis(P, -1, 0); a = fbm(x * sc + z * 5, y * sc - z * 7, 100 + sd) + .35 * fbm(x * sc * 2.7, y * sc * 2.7 + z * sc * 2, 101 + sd); m = fbm(x * sc * .45 + 3, y * sc * .45 + z * 5, 102 + sd); return np.clip(1 - np.abs(a) / w, 0, 1) * sm(cover, cover + .18, m)
def burnt(P, base, sd, rim, d=None, melt=0., **q):
    """iron with burning cracks: height, materials"""
    x, y, z = np.moveaxis(P, -1, 0); hole = sm(.30, .62, fbm(x * 17 + 2, y * 17 + z * 13, 113 + sd) + .55 * fbm(x * 55, y * 50 + z * 40, 114 + sd) + .42 * melt - .25) * (np.asarray(melt) > 0)      # melt: where the plate has burnt through in patches
    c = np.maximum(cracks(P, sd, **q), hole) * (1 if d is None else sm(rim, rim + .008, d)); dk = np.clip(.35 + .5 * fbm(x * 22, y * 22 + z * 18, 110 + sd) + .3 * fbm(x * 70, y * 60 + z * 40, 111 + sd), 0, .85); halo = sm(0, .4, c); M = dict(iron=1, iron_d=np.maximum(dk, halo)); M.update(base); M.update(lava=sm(.35, .6, c), lava_c=sm(.75, 1, c) * np.clip(.45 + .9 * fbm(x * 30, y * 30 + z * 24, 115 + sd), 0, 1)); return -.003 * halo + .0004 * fbm(x * 60, y * 60 + z * 50, 112 + sd), M

def plates(s):
    X = s.X; L = []; F, Up = np.array([0, 0, 1.]), np.array([0, 1., 0]); hp, w1, w2, ch, nk = [X[n][1] for n in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01")]
    def add(name, S, us, vs, w, paint, inside=None, **q):
        p = Plate(name, S, us, vs, w, paint, away=(0, 0, 0), **q); ref = inside(p.P) if callable(inside) else np.asarray(inside, float)
        if ((p.P - ref) * p.n).sum() < 0: p.flip = not p.flip; p.n = -p.n; p.sn = [RectBivariateSpline(p.k, p.k, p.n[..., c], kx=1, ky=1) for c in range(3)]
        L.append(p); return p
    yax = lambda P: P * [0, 1, 0]; th = lambda u, a=0., b=180.: a + (b - a) * u; leath = lambda P: .0004 * fbm(P[..., 0] * 160, P[..., 1] * 160 + P[..., 2] * 130, 5); box = lambda t: np.minimum(np.minimum(t["l"], t["r"]), np.minimum(t["t"], t["b"])); lw = lambda t, a: np.clip(.30 + .45 * fbm(t["l"] * 30, t["t"] * 40, a), 0, .75)
    tors = Field(rays, s.V, s.region("spine", "pelvis", "clavicle", "neck", "thigh"), (0, 0, -.005), Up, F, (1, 0, 0), hp - .16, nk + .02, nt=48, na=90, far=.40, sym=True, st=1.0, sa=1.2); s.tors = tors; belt_y = hp + .050; s.belt_y = belt_y
    # ================= the crossed straps, a buckled one over his left, riveted plates on it
    def strap(ya, Ta, yb, Tb, w=.058, lift=.008):
        def S(u, v): T = Ta + (Tb - Ta) * u; y = ya + (yb - ya) * u; o = (.5 - v) * w; sl = math.atan2(yb - ya, math.radians(Tb - Ta) * .2); T = T - np.degrees(o * math.sin(sl) / .2); y = y + o * math.cos(sl); return tors.at(T, y, tors.R(T, y) + lift + .003 * np.sin(np.pi * v))
        return S
    def paint(t): d = np.minimum(t["t"], t["b"]); st = np.abs((t["l"] / .010) % 1 - .5) < .28; rv = studs(t["l"], t["t"] - .029, .052, .0055, .003); return leath(t["P"]) + groove(d - .0075, .0014, .0012) + .0008 * st * bump(d, .0075, .0014) + rv, dict(leather=1, leather_d=np.maximum(.8 * trim(d, .004), lw(t, 8)), edge=rv > .0004)
    ends = (nk - .035, belt_y + .035); tb = dict(lips="tb", th=.009, lip="leather_d"); N_ = 13
    add("strap_a", strap(ends[0], -48, ends[1], 62), N_, [0, .5, 1], s.skinw, paint, inside=yax, **tb); add("strap_b", strap(ends[0], 48, ends[1], -62, lift=.013), N_, [0, .5, 1], s.skinw, paint, inside=yax, **tb); add("strap_c", strap(ends[0], -132, ends[1], -242), N_, [0, .5, 1], s.skinw, paint, inside=yax, **tb); add("strap_d", strap(ends[0], 132, ends[1], 242, lift=.013), N_, [0, .5, 1], s.skinw, paint, inside=yax, **tb)
    sb = L[1]
    def on_strap(p, u0, a, b, lift, dome=.006):                  # a small plate lying on a strap
        q, n = p.pts(np.array([u0]), np.array([.5]))[0], p.nrm(np.array([u0]), np.array([.5]))[0]; b1 = p.pts(np.array([u0 + .03]), np.array([.5]))[0] - q; b1 -= n * (b1 @ n); b1 /= np.linalg.norm(b1); b2 = np.cross(n, b1)
        return q - n * .05, lambda u, v: (lambda x, y: q + n * (lift + dome * (1 - x * x * .6 - y * y * .6))[..., None] + (x * a)[..., None] * b1 + (y * b)[..., None] * b2)(u * 2 - 1, 1 - 2 * v)
    def paint(t): d = box(t); r = np.hypot(t["u"] - .5, t["v"] - .5); return band(d, .006, .002) + .003 * np.sqrt(np.clip(1 - (r / .17) ** 2, 0, 1)), dict(iron=1, iron_d=.5 * lw(t, 9), edge=np.maximum(trim(d, .005), (r < .16) * .8))
    for i, (p, u0) in enumerate(((sb, .30), (sb, .43), (L[0], .20), (L[0], .74))): c, S = on_strap(p, u0, .024, .034, .006); add(f"clip{i}", S, 2, 2, s.skinw, paint, inside=c, lips="tblr", th=.007, lip="iron", dens=1.4)
    # ================= hips: fur roll, wide studded belt, the ox head that burns, and its ring
    G = np.linspace(0, 180, 73); hip = gaussian_filter(np.stack([tors.R(G, y) for y in np.linspace(belt_y - .05, belt_y + .04, 7)]).max(0), 3, mode="reflect"); hipR = lambda T: np.interp(np.abs((np.asarray(T) + 180) % 360 - 180), G, hip); strands = lambda t, sd, n: .0040 * np.sin((t["u"] * n + .55 * fbm(t["u"] * n * .35, t["v"] * 1.6, sd)) * 6.28) + .0016 * fbm(t["u"] * n * 1.7, t["v"] * 4, sd + 1)
    def furp(sd, n):
        def paint(t): h = strands(t, sd, n); q = np.clip(h / .0050, -1, 1) * .45 + .7 * fbm(t["u"] * n * .5, t["v"] * 3, sd + 7); return h, dict(fur=1, fur_d=np.clip(.42 - .5 * q + .35 * bump(t["v"], 0, .15), 0, .85), fur_l=np.clip(.35 * q + .35 * sm(.5, 1, t["v"]) - .08, 0, .6))
        return paint
    zig = lambda u, n, a: a * np.abs(((u * n) % 1) * 2 - 1); nf = 15; uf = np.linspace(0, 1, nf)
    def S(u, v): T = 180 * u; y = belt_y + .078 - .010 * bump(T, 0, 40) + (.020 - .062 * v) + zig(u, (nf - 1) / 2, .036) * v; return tors.at(T, y, np.maximum(tors.R(T, y), hipR(T) - .010) - .004 + .054 * np.sin(np.pi * np.clip(v * .8 + .08, 0, 1)) ** .8)
    add("fur_roll", S, uf, [0, .2, .5, .8, 1], "spine_01", furp(20, 60), inside=yax, mid=True, lining="fur_d", th=.004)
    def S(u, v): T = th(u); return tors.at(T, belt_y - .008 * bump(T, 0, 50) + .092 * (.5 - v), hipR(T) + .016 + .004 * np.sin(np.pi * v))
    def paint(t): d = np.minimum(t["t"], t["b"]); x = (t["l"] / .082 + .25) % 1; sq = np.minimum(np.minimum(x, 1 - x) * .082 - .013, d - .017); in_ = sm(0, .0014, sq); r = np.hypot((x - .5) * .082, t["t"] - t["b"][...] * 0 - .046); st = np.sqrt(np.clip(1 - (r / .010) ** 2, 0, 1)); return leath(t["P"]) + groove(d - .008, .0018, .0016) + .0045 * in_ - .002 * bump(sq, .006, .0018) + .004 * st, dict(leather_d=1, leather=lw(t, 6) * (1 - in_), iron_d=in_, iron=in_ * np.clip(.4 + .5 * fbm(t["l"] * 40, t["t"] * 40, 7), 0, .8), edge=np.maximum(in_ * trim(sq, .0035), st > .3))
    add("belt", S, np.array([0, 10, 24, 40, 58, 78, 98, 120, 140, 160, 180]) / 180, [0, .5, 1], "pelvis", paint, inside=yax, lips="tb", th=.012, lip="leather_d", mid=True)
    zb = float(hipR(0.)) + .020; c = np.array([0, belt_y - .012, zb]); ow, oh = .094, .100
    ob = lambda y: np.interp(y, [-1, -.75, -.2, .35, .75, 1], [.30, .52, .72, 1, .86, .34])
    def S(u, v): b = 1 - 2 * v; a = (u * 2 - 1) * ob(b); return c + np.stack([a * ow, b * oh, .034 - .030 * np.abs(u * 2 - 1) ** 2.2 - .012 * b * b + .010 * bump(b, -.55, .3) * (1 - (u * 2 - 1) ** 2)], -1)
    def paint(t):                                                # brow, eyes, muzzle and nostrils glow, as on the card
        b = 1 - 2 * t["v"]; a = np.abs(t["u"] * 2 - 1) * ob(b); d = np.minimum((1 - np.abs(t["u"] * 2 - 1)) * ob(b) * ow, (1 - np.abs(b)) * oh); seg = lambda x0, y0, x1, y1, w: (lambda q: np.clip(1 - np.hypot(a - x0 - (x1 - x0) * q, b - y0 - (y1 - y0) * q) / w, 0, 1))(np.clip(((a - x0) * (x1 - x0) + (b - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2), 0, 1))
        g_ = np.max([seg(.20, .22, .62, .52, .11), seg(.24, .10, .52, .22, .12), seg(.26, .05, .20, -.42, .07), seg(.20, -.42, .34, -.70, .09), seg(0, -.80, .34, -.70, .08)], 0); H, M = burnt(t["P"], dict(edge=np.maximum(trim(d, .007), .6 * bump(a, 0, .06) * sm(-.2, .2, b))), 1, .0, d, cover=9); on = sm(.15, .45, g_); return H + band(d, .010, .003) - .005 * on + .003 * np.clip(1 - g_ * 0 - np.hypot(a / .3, (b - .55) / .3), 0, 1), {**M, "iron_d": np.maximum(M["iron_d"], sm(0, .2, g_)), "lava": on, "lava_c": sm(.5, .9, g_)}
    add("ox", S, [0, .16, .34, .5, .66, .84, 1], [0, .12, .32, .55, .75, .9, 1], "pelvis", paint, inside=c - F * .1, lips="tblr", th=.016, lip="iron_d", dens=1.5)
    rc = c + [0, -oh * .92, .020]; R1, R2 = .050, .0085
    def S(u, v): a, b = 2 * np.pi * u, 2 * np.pi * v; r = R1 + R2 * np.cos(b); return rc + np.stack([r * np.sin(a) * 1.12, -r * np.cos(a) + .0 * a, R2 * np.sin(b)], -1)
    add("ox_ring", S, 13, 5, "pelvis", lambda t: (.0004 * fbm(t["l"] * 80, t["t"] * 80, 12), dict(iron=1, iron_d=lw(t, 13), edge=.5 * bump(t["v"], .25, .10))), inside=lambda P: (lambda q: rc + q / np.linalg.norm(q * [1 / 1.12, 1, 0] + 1e-9, axis=-1, keepdims=True) * R1)((P - rc) * [1, 1, 0]), dens=.9)
    # ================= the kilt, leather strips in front, two iron tassets, fur hanging from the ox
    def drape(P): y = np.clip((belt_y - .03 - P[:, 1]) / .22, 0, 1); l = sm(-.17, .17, P[:, 0]); q = .945 * y ** .55 * (1 - .20 * (1 - sm(.0, .15, np.abs(P[:, 0])))); return {"pelvis": 1 - q + 1e-6, "thigh_l": q * l, "thigh_r": q * (1 - l)}
    hem = X["calf_l"][1] + .040; kr = lambda T, v: hipR(T) + .002 + (.054 + .014 * bump(T, 60, 50) + .030 * bump(T, 180, 75)) * v ** .7
    def cloth(P): x, y, z = np.moveaxis(P, -1, 0); return .0011 * fbm(x * 40 + z * 26, y * 13, 1) + .0006 * fbm(x * 90, y * 70 + z * 60, 2), np.clip(.35 + .35 * fbm(x * 14 + z * 9, y * 12, 3) + .25 * fbm(x * 45, y * 38 + z * 30, 4), 0, 1)
    def S(u, v): T = th(u); y = belt_y - .025 + (hem - .010 * np.cos(np.radians(T * 8)) - belt_y + .025) * v; return tors.at(T, y, kr(T, v) + .009 * np.sin(np.radians(T * 9)) * v ** 1.4)
    def paint(t): H, d = cloth(t["P"]); T = th(t["u"]); e = t["b"]; w = .020; return H + band(e, w, .0022) + .003 * np.sin(np.radians(T * 9)) * sm(.1, .6, t["v"]) + .0012 * np.sin(np.radians(T * 40) + 3 * t["v"]) * sm(.05, .3, t["v"]), dict(cloth=1, cloth_d=np.clip(d * .8 + .5 * sm(.35, 0, t["v"]) - .35 * np.sin(np.radians(T * 9)) * t["v"], 0, .95), leather=.8 * trim(e, w))
    add("kilt", S, [0, .07, .15, .24, .34, .45, .56, .67, .78, .89, 1], [0, .25, .5, .75, 1], drape, paint, inside=yax, lips="b", th=.008, lip="cloth_d", lining="cloth_d", mid=True)
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); q = (t["t"] / .062) % 1; st = np.hypot(t["l"] - (t["l"] + t["r"]) / 2, (q - .5) * .062); s_ = np.sqrt(np.clip(1 - (st / .0085) ** 2, 0, 1)); return leath(t["P"]) + groove(d - .005, .0014, .0012) + .004 * s_, dict(leather=1, leather_d=np.maximum(.8 * trim(d, .003), lw(t, 14)), edge=s_ > .2)
    for i, (T0, ln) in enumerate(((0, .78), (13.5, .74), (-13.5, .74), (27, .68), (-27, .68))):
        def S(u, v, T0=T0, ln=ln): T = T0 + (u - .5) * 12.2; q = .06 + ln * v; y = belt_y - .025 + (hem - belt_y + .025) * q; return tors.at(T, y, kr(T, q) + .015 + (.004 if i % 2 else 0))
        add(f"strip{i}", S, 3, [0, .33, .67, 1], drape, paint, inside=yax, lips="blr", th=.007, lip="leather_d", dens=.9)
    for i, (T0, ln, wd) in enumerate(((47, .60, 21), (-47, .60, 21))):
        def S(u, v, T0=T0): T = T0 + (u - .5) * wd * (1 + .12 * v); q = .02 + ln * v - .10 * np.abs(u * 2 - 1) ** 2 * v; y = belt_y - .025 + (hem - belt_y + .025) * q; return tors.at(T, y, kr(T, q) + .024 + .012 * (1 - (u * 2 - 1) ** 2))
        def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); r = np.min([np.hypot(t["l"] - .018, t["b"] - .02 - q) for q in (0, .055)] + [np.hypot(t["r"] - .018, t["b"] - .02 - q) for q in (0, .055)], 0); s_ = np.sqrt(np.clip(1 - (r / .0055) ** 2, 0, 1)); return band(d, .010, .003) + .003 * s_ - .003 * bump(t["v"], .46, .012), dict(iron=1, iron_d=np.clip(lw(t, 15) + .2, 0, .8), edge=np.maximum(trim(d, .009), s_ > .3))
        add(f"tasset{i}", S, [0, .25, .5, .75, 1], [0, .4, .75, 1], drape, paint, inside=yax, lips="blr", th=.010, lip="edge", lining="leather_d")
    for i, T0 in enumerate((15, -15)):
        def S(u, v, T0=T0): T = T0 * (1 + .15 * v) + (u - .5) * 12 * (1 - .45 * v); q = .0 + .40 * v + zig(u, 2, .05) * v; y = belt_y - .025 + (hem - belt_y + .025) * q; return tors.at(T, y, kr(T, q) + .022 + .016 * np.sin(np.pi * (.15 + .8 * v)) * (1 - .5 * (u * 2 - 1) ** 2))
        add(f"fur_hang{i}", S, 5, [0, .35, .7, 1], drape, furp(22 + 2 * i, 9), inside=yax, lining="fur_d", th=.004)
    T0 = -80.; c2 = tors.at(np.array(T0), np.array(belt_y - .075), np.array(float(hipR(T0)) + .020)); d2 = tors.dir(np.array(T0)); e2 = np.array([d2[2], 0, -d2[0]])
    def S(u, v): a, b = u * 2 - 1, 1 - 2 * v; q = np.maximum(np.abs(a), np.abs(b)); r = np.clip((1 - q) / .30, 0, 1) ** .55; return c2 + (a * (.056 + .005 * (1 - b)))[..., None] * e2 + (b * .066)[..., None] * Up + (.050 * r + .004)[..., None] * d2
    def paint(t): a, b = t["u"] * 2 - 1, 1 - 2 * t["v"]; fl = -.10 - .30 * np.sqrt(np.clip(1 - a * a, 0, 1)); d = (b - fl) * .066; st = np.hypot(a * .056, (b + .24) * .066); return leath(t["P"]) + .0024 * sm(0, .0014, d) + groove(d - .006, .0012, .0010) + .003 * np.sqrt(np.clip(1 - (st / .009) ** 2, 0, 1)), dict(leather=1, leather_d=np.clip(.35 + .5 * bump(d, -.002, .003) + .3 * (d < 0), 0, 1), edge=trim(st, .008))
    add("pouch", S, [0, .10, .5, .90, 1], [0, .12, .5, .88, 1], "pelvis", paint, inside=c2 - d2 * .1)
    # ================= his left shoulder: one great plate still burning, a lame, the round boss on the strap
    j, e, h = X["upperarm_l"], X["lowerarm_l"], X["hand_l"]; D = h[0] - j[0]; E = e[0] - j[0]; La = h[0] - e[0]; mz = lambda q: (lambda P: np.stack([P[..., 0], np.full(P.shape[:-1], q[1]), np.full(P.shape[:-1], q[2])], -1))
    ax = np.array([.58, .81, 0]); ax /= np.linalg.norm(ax); sd = np.array([ax[1], -ax[0], 0]); c0 = j + [-.030, -.048, .012]
    def shoulder(R, a0, a1, half, flare, neck):
        def S(u, v): la = np.radians(-half + 2 * half * u) * (1 - .10 * v); lo = np.radians(a0 + (a1 - a0) * v + 9 * (np.abs(2 * u - 1) ** 2) * (1 - v) * (1 if neck else 0)); r = R + flare * v ** 2 + neck * (1 - sm(0, .22, v)) * (1 - .55 * np.abs(2 * u - 1) ** 2); return c0 + r[..., None] * (np.cos(la)[..., None] * (np.cos(lo)[..., None] * ax + np.sin(lo)[..., None] * sd) + np.sin(la)[..., None] * F * 1.02)
        return S
    def paint(t): d = box(t); w = .015; H, M = burnt(t["P"], dict(edge=trim(d, w)), 2, w, d, melt=.72 * sm(.35, .95, t["v"]) * sm(.95, .55, t["u"]), sc=12., cover=-.45, w=.06); rv = studs(t["l"], t["b"] - .0075, .050, .0045, .0025); return H + band(d, w, .004, .003) + groove(d - w - .002, .002, .0018) + rv, M
    add("pauldron", shoulder(.204, -66, 40, 74, .016, .036), [0, .05, .12, .21, .31, .41, .5, .59, .69, .79, .88, .95, 1], [0, .07, .16, .28, .42, .56, .70, .82, .92, 1], {"clavicle_l": .62, "upperarm_l": .38}, paint, inside=c0, lips="tblr", th=.012, lip="edge", lining="leather_d")
    add("lame", shoulder(.194, 18, 72, 66, .018, 0), [0, .08, .22, .36, .5, .64, .78, .92, 1], [0, .35, .7, 1], {"clavicle_l": .45, "upperarm_l": .55}, paint, inside=c0, lips="blr", th=.010, lip="edge", lining="leather_d")
    c, S0 = on_strap(sb, .17, .040, .040, .012)
    def S(u, v): r = np.interp(v, [0, .45, .62, .8, 1], [0, .55, .66, .92, 1.]); a = 2 * np.pi * u; q = S0((np.cos(a) * r + 1) / 2, (1 - np.sin(a) * r) / 2); n = S0(np.full_like(u, .5), np.full_like(u, .5)) - c; n /= np.linalg.norm(n, axis=-1, keepdims=True); return q + n * np.interp(v, [0, .3, .5, .66, .85, 1], [.020, .016, .007, .010, .008, -.004])[..., None]
    add("disc", S, 11, [0, .3, .5, .66, .85, 1], s.skinw, lambda t: (.0025 * np.maximum(0, np.cos(t["u"] * 2 * np.pi * 12)) * bump(t["v"], .72, .06), dict(iron=1, iron_d=np.clip(lw(t, 16) + .5 * bump(t["v"], .5, .05), 0, .9), edge=np.maximum(bump(t["v"], .92, .05), .7 * bump(t["v"], .1, .15)))), inside=c, dens=1.3)
    # ================= forearms: wrapped leather on both; on his left burnt iron plates over it
    def limb(sd_): jj = X["upperarm_" + sd_]; return Field(rays, s.V, s.region("upperarm_" + sd_, "lowerarm_" + sd_, "hand_" + sd_), jj, ((1 if sd_ == "l" else -1), 0, 0), (0, 1, 0), (0, 0, 1), .02, D * .97, nt=30, na=40, far=.18, st=1.2, sa=1.6)
    for sd_ in "lr":
        af = limb(sd_)
        def S(u, v, af=af): T = -180 + 360 * u; x = E + La * (.20 + .76 * v); return af.at(T, x, np.maximum(af.R(T, x), .040) + .009 + .003 * np.sin(np.pi * ((v * 4) % 1)))
        def paint(t): T = 360 * t["u"]; q = (t["v"] * 7 + t["u"] * .9) % 1; ov = np.minimum(q, 1 - q); d = np.minimum(t["t"], t["b"]); bn = bump(t["v"], .12, .045) + bump(t["v"], .88, .045); return leath(t["P"]) + .0035 * q - .0035 * sm(.94, 1, q) + .003 * bn, dict(leather=1, leather_d=np.clip(lw(t, 17) + .7 * sm(.10, 0, ov), 0, .95), leather_l=np.clip(.5 * bn + .25 * sm(.7, .95, q), 0, .6))
        add("wrap_" + sd_, S, 11, [0, .14, .4, .7, 1], "lowerarm_" + sd_, paint, inside=mz(X["upperarm_" + sd_]), lips="tb", th=.007, lip="leather_d", dens=1. if sd_ == "r" else .6)
    af = limb("l")
    for i, (a, b, o) in enumerate(((.10, .44, .034), (.38, .70, .026), (.65, .97, .019))):
        def S(u, v, a=a, b=b, o=o): T = 20 + (u - .5) * 190; x = E + La * (a + (b - a) * v); return af.at(T, x, np.maximum(af.R(T, x), .042) + o + .012 * (1 - v) + .010 * bump(T, 20, 16) + .012 * bump(v, 0, .25))
        def paint(t, i=i): d = box(t); H, M = burnt(t["P"], dict(edge=trim(d, .009)), 5 + i, .009, d, melt=.30, sc=16., cover=-.12, w=.085); return H + band(d, .009, .003) + studs(t["l"], t["t"] - .018, .045, .004, .002), M
        add(f"gaunt{i}", S, [0, .16, .35, .5, .65, .84, 1], [0, .5, 1], "lowerarm_l", paint, inside=mz(j), lips="tblr", th=.009, lip="edge", lining="leather_d")
    # ================= legs: dark trousers, boots with a fur cuff and an iron shin
    kn, an, t0 = X["calf_l"], X["foot_l"], X["thigh_l"]; Lt = t0[1] - kn[1]; Lc = kn[1] - an[1]; fl = s.V[:, 1].min(); lx = lambda P: np.stack([np.full(P.shape[:-1], kn[0]), P[..., 1], np.full(P.shape[:-1], kn[2])], -1)
    lf = Field(rays, s.V, s.region("thigh", "calf", "foot"), t0, (0, -1, 0), F, (1, 0, 0), .05, t0[1] - an[1], nt=34, na=40, far=.18, st=2., sa=2.2)
    def S(u, v): T = -180 + 360 * u; y = Lt * .62 + (Lt + Lc * .36 - Lt * .62) * v; return lf.at(T, y, lf.R(T, np.maximum(y, Lt * .30)) + .005 + .016 * v * np.sin(np.pi * v) - (.034 + .034 * sm(70, 130, np.abs(T))) * sm(.85, .10, v))
    def paint(t): H, d = cloth(t["P"]); T = -180 + 360 * t["u"]; return H + sum(.003 * np.exp(-((t["v"] - c - .04 * np.sin(np.radians(T + p))) / .025) ** 2) for c, p in ((.45, 0), (.62, 120), (.80, 240))), dict(cloth_d=1, cloth=d * .8)
    add("trousers", S, 11, [0, .2, .4, .6, .8, 1], ease(-kn[1] - .05, -kn[1] + .05, "thigh_l", "calf_l", 1, -1), paint, inside=lx, mirror=True)
    def S(u, v): T = -180 + 360 * u; y = Lt + Lc * (.24 + .78 * v); return lf.at(T, y, lf.R(T, np.minimum(y, Lt + Lc * .86)) + .014 + .004 * bump(v, .8, .1))
    def paint(t): q = (t["v"] * 6 + .06 * np.sin(6.28 * t["u"])) % 1; return leath(t["P"]) * 1.5 + .003 * bump(q, .5, .16), dict(leather_d=1, leather=np.clip(.35 + .3 * fbm(t["l"] * 30, t["t"] * 30, 18) + .3 * bump(q, .5, .2), 0, .9))
    add("boot_shaft", S, 11, [0, .3, .6, .85, 1], "calf_l", paint, inside=lx, mirror=True)
    def S(u, v): T = -180 + 360 * u; y = Lt + Lc * (.16 + .15 * v) + zig(u, 6, .022) * v; return lf.at(T, y, lf.R(T, y) + .008 + .034 * np.sin(np.pi * np.clip(.12 + .75 * v, 0, 1)) ** .8)
    add("fur_cuff", S, 13, [0, .3, .65, 1], "calf_l", furp(26, 30), inside=lx, mirror=True, lining="fur_d", th=.004)
    def S(u, v): T = (u - .5) * 150 * (1 - .25 * v); y = Lt + Lc * (.30 + .58 * v + .04 * (1 - np.abs(u * 2 - 1)) * v); return lf.at(T, y, lf.R(T, y) + .024 + .014 * bump(T, 0, 14) + .006 * (1 - v))
    def paint(t): d = box(t); return band(d, .009, .003) + studs(t["l"], t["t"] - .016, .036, .004, .002), dict(iron=1, iron_d=np.clip(lw(t, 19) + .15, 0, .8), edge=np.maximum(trim(d, .008), .5 * bump(t["u"], .5, .03)))
    add("shin", S, [0, .22, .5, .78, 1], [0, .5, 1], "calf_l", paint, inside=lx, lips="tblr", th=.009, lip="edge", mirror=True)
    toe = X["ball_leaf_l"][2]; z0, z1 = an[2] - .085, toe + .022
    def S(u, v):
        a = np.radians(360 * u); z = z0 + (z1 - z0) * v; e_ = np.clip(1 - np.clip((v - .74) / .26, 0, 1) ** 3.4, 0, 1) ** .5 * np.clip(v / .07, 0, 1) ** .45; w = np.interp(v, [0, .2, .45, .72, 1], [.056, .060, .066, .076, .074]) * e_; h_ = np.interp(v, [0, .12, .36, .50, .70, 1], [.124, .140, .140, .110, .086, .074]) * (.25 + .75 * e_)
        x = -np.sin(a); y = (1 - np.cos(a)) / 2; sq = np.sign(x) * np.abs(x) ** .72; return np.stack([kn[0] + .008 + w * sq * (1 - .25 * sm(.5, 1, y)), fl + h_ * y ** .9, z], -1)
    def paint(t): y = t["P"][..., 1] - fl; sole = 1 - sm(.018, .020, y); z = t["v"]; cap = sm(.74, .75, z) * (1 - sole); return leath(t["P"]) * 1.5 + .003 * sole + .003 * cap + .002 * bump(z, .50, .02) * (y > .04), dict(leather_d=1, leather=np.clip(.30 + .4 * fbm(t["P"][..., 0] * 40, t["P"][..., 2] * 40, 15), 0, .8) * (1 - sole), iron_d=cap, iron=cap * .5, edge=cap * bump(z, .755, .012))
    add("boot", S, 11, [0, .06, .22, .42, .58, .72, .86, .95, 1], lambda P: (lambda q: {"foot_l": 1 - q, "ball_l": q})(sm(X["ball_l"][2] - .03, X["ball_l"][2] + .03, P[:, 2])), paint, inside=lambda P: np.stack([np.full(P.shape[:-1], kn[0]), np.full(P.shape[:-1], fl + .05), P[..., 2]], -1), mirror=True)
    head(s, add, lw); hammer(s, add, lw); return L

def head(s, add, lw):
    X = s.X; F = np.array([0, 0, 1.]); hv = s.V[s.dom == "Head"]; top = hv[:, 1].max(); eye = s.b.parts[1]["V"]; ey = eye[:, 1].mean(); ez = eye[:, 2].max(); hw = np.abs(hv[(hv[:, 1] > ey + .02)][:, 0]).max(); zf, zb = hv[hv[:, 1] > ey + .05][:, 2].max(), hv[:, 2].min(); cz = (zf + zb) / 2; ry0 = hw + .014; rz = (zf - zb) / 2 + .016; by = ey + .034; H = top + .020 - by; s.face = dict(ey=ey, ez=ez, by=by, cz=cz); nose = s.nose; ny = nose[1]
    def ring(T, y, o=0.): T = np.radians(T); q = np.clip((y - by) / H, 0, 1); f = np.sqrt(np.clip(1 - q ** 2.3, 0, 1)); return np.stack([np.sin(T) * (ry0 * f + o), y, cz + np.cos(T) * (rz * f + o)], -1)
    mid = lambda P: np.array([0, ey, cz]) + 0 * P; wear = lambda t, a, b: np.clip(.45 + .5 * fbm(t["l"] * 18, t["t"] * 18, a) + .3 * fbm(t["l"] * 70, t["t"] * 9, b), 0, .85); axis_ = lambda P: np.stack([0 * P[..., 0], P[..., 1], np.full(P.shape[:-1], cz)], -1)
    def S(u, v): return ring(180 * u, by + H * np.sin(np.pi / 2 * (1 - v)))
    add("helm", S, 13, [0, .15, .30, .45, .60, .74, .87, 1], "Head", lambda t: (.0005 * fbm(t["P"][..., 0] * 70, t["P"][..., 1] * 70, 21) - .002 * bump(t["u"], .30, .012) * sm(.2, .4, t["v"]), dict(iron=1, iron_d=wear(t, 23, 24))), inside=mid, mid=True)
    # the brow: a thick band that dips to the nose and sweeps up over each eye, as an angry brow
    def S(u, v): T = 180 * u; dip = -.026 * bump(T, 0, 17) + .010 * bump(T, 42, 22); return ring(T, by + 0 * T, .009 + .010 * bump(T, 25, 28) * v + .003 * np.sin(np.pi * v)) + np.stack([0 * T, .022 + dip * .4 - (.042 - dip * -.6) * v, 0 * T], -1)
    def paint(t): d = np.minimum(t["t"], t["b"]); r = studs(t["l"] - .02, t["t"] - .020, .060, .0055, .003) * (t["u"] > .25); return band(d, .007, .0024) + r, dict(iron=1, iron_d=wear(t, 25, 26) * (1 - trim(d, .006)) * .8, edge=np.maximum(trim(d, .0065), r > .0004))
    add("brow_band", S, [0, .05, .11, .18, .26, .36, .48, .62, .76, .88, 1], [0, .5, 1], "Head", paint, inside=mid, lips="tb", th=.010, lip="edge", mid=True)
    A = np.radians(np.linspace(-6, 172, 40)); arc = np.stack([0 * A, by + (H + .001) * np.sin(np.clip(A, 0, np.pi)), 0 * A], -1); q = np.clip((arc[:, 1] - by) / H, 0, 1); arc[:, 2] = cz + np.sign(np.cos(A)) * rz * np.sqrt(np.clip(1 - q ** 2.3, 0, 1)); fr = np.array([[0, ny + .020, nose[2] + .010], [0, ey + .006, cz + rz + .008], [0, by - .012, cz + rz + .008]]); arc = np.concatenate([fr, arc[2:]]); c_ = np.array([0, by, cz]); o = arc - c_; o[:, 0] = 0; o /= np.linalg.norm(o, axis=1, keepdims=True); o[:3] = F; arc = arc + o * .017; Ls = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(arc, axis=0), axis=1))]); Ls /= Ls[-1]; kk = np.linspace(0, 1, 120); arc, oi = [gaussian_filter(np.stack([np.interp(kk, Ls, a[:, i]) for i in range(3)], 1), (w, 0), mode="nearest") for a, w in ((arc, 1.5), (o, 2))]
    def S(u, v): p, n = [np.stack([np.interp(v, kk, a[:, i]) for i in range(3)], -1) for a in (arc, oi)]; w = np.interp(v, [0, .04, .10, .18, .35, 1], [.004, .013, .011, .016, .021, .019]); a = u * 2 - 1; p[..., 0] += a * w; return p + n * (.010 * (1 - np.abs(a)) * np.interp(v, [0, .1, .3, 1], [.4, .6, 1.5, 1]))[..., None]
    add("helm_bar", S, 3, [0, .05, .11, .18, .27, .38, .50, .62, .75, .88, 1], "Head", lambda t: (band(np.minimum(t["l"], t["r"]), .006, .0018), dict(iron=1, iron_d=wear(t, 27, 28) * .8, edge=np.maximum(trim(np.minimum(t["l"], t["r"]), .005), bump(t["u"], .5, .10)))), inside=mid, lips="tlr", th=.012, lip="edge", ridge=True)
    fe = lambda v: np.interp(v, [0, .22, .40, .70, 1], [60, 58, 40, 33, 34]); be = lambda v: np.interp(v, [0, .5, 1], [128, 104, 58]); cl = ny - .085
    def S(u, v): T = fe(v) + (be(v) - fe(v)) * u; y = by - .010 + (cl - by + .010) * v; return ring(T, by + 0 * T, .006 + .006 * v) + np.stack([0 * T, y - by, .010 * v], -1)
    def paint(t): d = np.minimum(np.minimum(t["l"], t["r"]), t["b"]); return band(d, .0085, .0028) + groove(d - .010, .0014, .0012), dict(iron=1, iron_d=wear(t, 30, 31) * (1 - trim(d, .008)), edge=trim(d, .008))
    add("cheek_guard", S, [0, .15, .4, .7, 1], [0, .12, .24, .40, .58, .78, 1], "Head", paint, inside=mid, lips="lrb", th=.008, lip="edge", lining="leather_d", mirror=True)
    def S(u, v): T = 100 + 80 * u; return ring(T, by + 0 * T, .005 + .026 * v ** 1.4) + np.stack([0 * T, -.010 - .092 * v, 0 * T], -1)
    add("neck_guard", S, 7, [0, .5, 1], "Head", lambda t: (band(t["b"], .0085, .0028) + groove(np.abs(t["t"] - .046), .002, .0018), dict(iron=1, iron_d=wear(t, 32, 33) * (1 - trim(t["b"], .008)), edge=trim(t["b"], .008))), inside=mid, lips="b", th=.008, lip="edge", lining="leather_d", mid=True)
    # ================= ram's horns: a tapering tube on one and a half turns, ringed; the inner turn comes forward
    q = np.linspace(0, 1, 200); phi = np.radians(158 - 505 * q ** .92); rho = smooth_curve([0, .25, .5, .75, 1], [.104, .108, .088, .062, .072])(q); hc = np.array([ry0 + .080, by + .026, cz + .020]); hC = hc + np.stack([rho * np.cos(phi) * 1.0 + .040 * sm(.82, 1, q), rho * np.sin(phi) - .045 * q, -.030 + .110 * q], -1); hT = np.gradient(hC, axis=0); hT /= np.linalg.norm(hT, axis=1, keepdims=True); hN = F - hT * (hT @ F)[:, None]; hN /= np.linalg.norm(hN, axis=1, keepdims=True); hB = np.cross(hT, hN); hr = np.interp(q, [0, .10, .35, .60, .85, 1], [.058, .060, .050, .034, .016, .002]); at_ = lambda A, v: np.stack([np.interp(v, q, A[:, i]) for i in range(3)], -1); rgs = 34
    def S(u, v): a = 2 * np.pi * u; r = np.interp(v, q, hr); return at_(hC, v) + (np.cos(a) * r)[..., None] * at_(hN, v) + (np.sin(a) * r)[..., None] * at_(hB, v)
    s.horn = (hC, q)
    def paint(t): r = np.cos(2 * np.pi * (t["v"] ** .8 * rgs + .12 * fbm(t["u"] * 6, t["v"] * 20, 34))) * sm(.97, .75, t["v"]); st = fbm(t["u"] * 30, t["v"] * 60, 35); return .0018 * r + .0012 * st, dict(horn=1, horn_d=np.clip(.24 + .20 * np.clip(-r - .35, 0, 1) + .30 * st + .40 * fbm(t["u"] * 4, t["v"] * 9, 37) + .55 * sm(.16, 0, t["v"]) + .5 * sm(.78, 1, t["v"]), 0, .92), horn_l=np.clip(.18 * r + .2 * st + .12, 0, .5))
    add("horn", S, 10, np.linspace(0, 1, 31), "Head", paint, inside=lambda P: hC[cKDTree(hC).query(P.reshape(-1, 3))[1]].reshape(P.shape), mirror=True)
    # ================= beard: from the chin down, long, with beaded braids
    bt_ = ny - .066; end = X["neck_01"][1] - .118; strand = lambda t, sd, n: .0022 * np.sin((t["u"] * n * .8 + 1.1 * fbm(t["u"] * 5, t["v"] * 2.5, sd)) * 6.28) + .0011 * np.sin((t["u"] * n * 2.3 + .8 * fbm(t["u"] * 8, t["v"] * 3, sd + 1)) * 6.28) + .0008 * fbm(t["u"] * n * 3, t["v"] * 4, sd + 2)
    def hairp(sd, n):
        def paint(t): h = strand(t, sd, n); q_ = np.clip(h / .0030, -1, 1); return h, dict(hair=1, hair_d=np.clip(.28 - .28 * q_ + .30 * sm(.60, 1, t["v"]), 0, .85), hair_l=np.clip(.30 * q_ + .12, 0, .5))
        return paint
    hold = lambda P: (lambda q_: {"Head": 1 - .5 * q_, "spine_03": .5 * q_})(sm(ny - .10, end, P[:, 1])); tors = s.tors; cy = lambda y: np.minimum(y, X["neck_01"][1] - .02)
    def S(u, v):
        a = -1 + 2 * u; T = np.radians(a * 84); w = np.interp(v, [0, .15, .4, .7, .9, 1], [.056, .080, .090, .076, .046, .012]); dp = np.interp(v, [0, .15, .4, .7, 1], [nose[2] - cz - .006, nose[2] - cz + .012, .118, .112, .092]); y = bt_ + .034 * np.abs(a) ** 2.2 + (end - bt_ - .034 * np.abs(a) ** 2.2 + .030 * np.abs(a) ** 1.6) * v; P = np.stack([np.sin(T) * w, y, cz + np.cos(T) ** .7 * dp + .006 * v], -1)
        q_ = np.hypot(P[..., 0], P[..., 2] + .005); lie = tors.R(np.degrees(np.arctan2(P[..., 0], P[..., 2] + .005)), cy(y)) + .024; f = np.maximum(1, lie / np.maximum(q_, 1e-6)) ** sm(X["neck_01"][1] + .03, X["neck_01"][1] - .03, y); P[..., 2] = (P[..., 2] + .005) * f - .005; return P
    core = S; add("beard", S, 13, [0, .12, .28, .45, .62, .78, .91, 1], hold, hairp(40, 17), inside=axis_)
    for i, (a0, v0, ln, w) in enumerate(((-.62, .35, .150, .017), (.62, .35, .150, .017), (0., .55, .185, .020))):
        def S(u, v, a0=a0, v0=v0, ln=ln, w=w):
            p0 = core(np.full_like(v, (a0 + 1) / 2), np.full_like(v, v0)); y = p0[..., 1] - ln * v - .0 ; r = w * np.interp(v, [0, .1, .85, 1], [.7, 1, .7, .1]) * (1 + .16 * np.abs(np.sin(v * 5 * np.pi))); a = 2 * np.pi * u; T = np.degrees(np.arctan2(p0[..., 0], p0[..., 2])); lie = tors.R(T, cy(y)) * np.cos(np.radians(T)) - .005 + .020; z = np.maximum(p0[..., 2] + .004, np.where(y < X["neck_01"][1] + .02, lie, -9)); return np.stack([p0[..., 0] * (1 + .25 * v) + np.sin(a) * r, y, z + np.cos(a) * r], -1)
        c0 = lambda P, S=S: (lambda v_: (S(np.zeros_like(v_), v_) + S(np.full_like(v_, .5), v_)) / 2)(np.broadcast_to(np.linspace(0, 1, 97)[:, None], P.shape[:-1]))
        def paint(t): h = np.cos((t["v"] * 9 + .8 * np.abs(((t["u"] * 2) % 1) * 2 - 1)) * 6.28); bd = bump(t["v"], .80, .05); return .0026 * h * (1 - bd) + .003 * bd, dict(hair=1, hair_d=np.clip(.30 - .35 * h, 0, .8), hair_l=np.clip(.35 * h, 0, .5), iron_d=bd > .35, edge=(bd > .35) * .45)
        add(f"braid{i}", S, 7, [0, .18, .36, .54, .72, .78, .86, 1], hold, paint, inside=c0, dens=1.3)
    fz = nose[2] + .004
    def S(u, v): x = .002 + .052 * v; w = np.interp(v, [0, .25, .6, .9, 1], [.007, .011, .010, .006, .002]); b = 1 - 2 * u; return np.stack([x, ny - .024 + .004 * np.sin(np.pi * np.clip(v * 1.4, 0, 1)) - .046 * v ** 1.6 + b * w, fz - .004 - .034 * v ** 1.8 + .009 * (1 - b * b) * np.interp(v, [0, .3, 1], [.8, 1, .3])], -1)
    add("moustache", S, [0, .5, 1], [0, .25, .5, .75, 1], "Head", hairp(60, 6), inside=lambda P: P * [1, 1, 0] + [0, 0, cz], mirror=True)

def hammer(s, add, lw):
    """the great hammer: dark haft through his right fist, an iron block with flared faces, burning at its heart"""
    X = s.X; hr = X["hand_r"]; g0 = np.array([X["middle_01_r"][0], hr[1] - .040, X["middle_01_r"][2] + .012]); s.grip = g0; zz = [-.330, -.325, -.300, -.285, .0, .30, .56]; rr = [.003, .026, .026, .0185, .0195, .0190, .0200]; kq = np.linspace(0, 1, 7)
    def S(u, v): z = np.interp(v, kq, zz); r = np.interp(v, kq, rr); a = 2 * np.pi * u; return np.stack([g0[0] + np.cos(a) * r, g0[1] + np.sin(a) * r, g0[2] + z], -1)
    def paint(t): z = t["P"][..., 2] - g0[2]; wr = (np.abs(z) < .115) + (np.abs(z - .33) < .05); wr = np.clip(wr, 0, 1); q = np.abs((z / .019 + t["u"]) % 1 - .5) * 2; pm = z < -.283; return np.where(wr > 0, .0022 * np.sqrt(np.clip(1 - q ** 2, 0, 1)), .0009 * np.sin((t["u"] * 9 + fbm(t["u"] * 5, z * 7, 80)) * 6.28)), dict(leather_d=1, cloth=.5 * (1 - wr), leather=wr * .7 * (1 - q), iron=pm, edge=pm * .3)
    add("haft", S, 9, kq, "hand_r", paint, inside=lambda P: np.stack([np.full(P.shape[:-1], g0[0]), np.full(P.shape[:-1], g0[1]), P[..., 2]], -1), dens=.8)
    hc = g0 + [0, 0, .655]; prof = [(-.214, .088), (-.200, .104), (-.140, .106), (-.118, .082), (-.040, .074), (.040, .074), (.118, .082), (.140, .106), (.200, .104), (.214, .088)]; ys, rs = np.array(prof).T; vs = np.concatenate([[0], np.cumsum(np.hypot(np.diff(ys), np.diff(rs)))]); vs /= vs[-1]; sqr = lambda a: 1 / np.maximum(np.maximum(np.abs(np.cos(a)), np.abs(np.sin(a))), (np.abs(np.cos(a)) + np.abs(np.sin(a))) / 1.70); cu = np.arange(9) / 8 + 0.; off = np.pi / 8
    def S(u, v): a = 2 * np.pi * u + off * 0 + np.arctan2(.70, 1.); r = np.interp(v, vs, rs) * sqr(a); return hc + np.stack([np.cos(a) * r * .92, np.interp(v, vs, ys), np.sin(a) * r], -1)
    ca = np.arctan2(.70, 1.); cors = np.sort(np.array([(q - ca) % (2 * np.pi) for b in range(4) for q in (b * np.pi / 2 + ca, b * np.pi / 2 + np.pi / 2 - ca)]) / (2 * np.pi)); cors = np.r_[cors, 1.]
    def paint(t):
        P = t["P"] - hc; y = np.abs(P[..., 1]); H, M = burnt(t["P"], {}, 9, 0, None, sc=15., cover=-.35, w=.10); core_ = sm(.128, .110, y); lines = sum(bump(y, q, .0035) for q in (.142, .198)); fc = 0 * y; r = np.hypot(P[..., 0], P[..., 2]); M = {**M, "lava": M["lava"] * core_, "lava_c": M["lava_c"] * core_, "iron_d": np.clip(M["iron_d"] * .8 + .25 + .1 * core_, 0, .9)}; M_ = {q: M[q] for q in ("iron", "iron_d")}; M_["edge"] = np.clip(.9 * lines + .5 * fc * bump(r, .075, .008) + .30 * np.clip(fbm(P[..., 0] * 50, P[..., 2] * 50 + P[..., 1] * 30, 36), 0, 1), 0, 1); M_.update(lava=M["lava"], lava_c=M["lava_c"]); return H * core_ + .003 * lines - .002 * fc * bump(r, .066, .004), M_
    add("hammer", S, cors, vs, "hand_r", paint, inside=lambda P: P * [0, 1, 0] + [hc[0], 0, hc[2]], dens=.85)
    for i, sg in enumerate((-1, 1)):                              # the striking faces: flat, worn bright at the rim, a ring cut in
        def S(u, v, sg=sg): return hc + np.stack([(u * 2 - 1) * .088 * .92, np.full_like(u, sg * .2142), (v * 2 - 1) * .088], -1)
        def paint(t): a, b = t["u"] * 2 - 1, t["v"] * 2 - 1; q_ = np.maximum(np.abs(a), np.abs(b)); dn = np.clip(fbm(a * 5, b * 5, 38 + i) * 1.6 - .6, 0, 1); return -.003 * bump(q_, .72, .05) - .002 * dn, dict(iron=1, iron_d=np.clip(.70 + .4 * fbm(a * 3, b * 3, 39) + .5 * bump(q_, .72, .06), 0, .85), edge=np.clip(.6 * sm(.86, .95, q_) + .3 * dn, 0, .6))
        oc = np.array([[0, .15], [0, .85], [.15, 1], [.85, 1], [1, .85], [1, .15], [.85, 0], [.15, 0], [.5, .5]]); add(f"hface{i}", S, 3, 3, "hand_r", paint, inside=hc, dens=.7, mesh=(oc, np.array([[z, (z + 1) % 8, 8] for z in range(8)])))

def thin(s):
    """skin that shows: the front of the face, chest, back and arms down to the wraps, the fists"""
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; f = s.face; c = V[F].mean(1); d = s.dom[F]; hn = np.isin(d, [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb"))]).any(1); hd = (d == "Head").any(1); face = hd & (c[:, 2] > f["cz"] + .005) & (c[:, 1] < f["by"] + .02); low = hd & ~face & (c[:, 1] < s.nose[1] - .020)
    bod = ~hd & ~hn & (c[:, 1] > s.belt_y - .01) & (np.abs(c[:, 0]) < s.X["lowerarm_l"][0] + (s.X["hand_l"][0] - s.X["lowerarm_l"][0]) * .30) | low
    for name, part, keep, share, m, tex in (("face", p, face, .62, 0, "skin"), ("body", p, bod, 1., 0, "skin"), ("hands", p, hn, .40, 0, "skin"), ("eyes", b.parts[1], None, .30, 7, "eyes")):
        FF = part["F"] if keep is None else part["F"][keep]; uv = ch.uv_of(b, 2 if part is p else 1); V2, F2, J2, W2, U2 = decimate(part["V"], FF, part["J"], part["W"], uv, share, len(b.jn)); N = ch.normals(V2, F2)
        if name == "body": n_ = ch.normals(V, F); N = n_[cKDTree(V).query(V2)[1]]
        s.P.append(dict(name=name, V=V2, F=F2, J=J2, W=W2, uv=U2, N=N, tex=tex, m=np.full(len(F2), m)))
def build(parts, side, C, out): return hb.build(parts, side, C, out, "gorrum", Gorrum, plates, thin, GLOWS)

def paint_skin(s, size=2048):
    import clemence_head as ch
    b = s.b; p = b.parts[2]; V, F = p["V"], p["F"]; N = ch.normals(V, F); A, m = ch.raster(ch.uv_of(b, 2), F, np.c_[V, N, s.V0, s.N0], size); q = A[m]; x, y, z, nx, ny, nz = q[:, :6].T; P0, N0 = q[:, 6:9], q[:, 9:12]; N0 = N0 / np.maximum(np.linalg.norm(N0, axis=1, keepdims=True), 1e-9); ax = np.abs(x); C = np.tile(np.array([128., 78, 58]), (len(q), 1)); ey, nose, cz, by = s.face["ey"], s.nose, s.face["cz"], s.face["by"]; ex = np.abs(b.parts[1]["V"][:, 0]).mean(); hd = sm(nose[1] - .10, nose[1] - .08, y) * sm(.12, .09, ax)
    def mix(col, a): a = np.clip(a, 0, 1)[:, None]; C[:] = C * (1 - a) + np.array(col, float) * a
    _, fi = muscle(P0, N0); H = np.zeros((size, size)); H[m] = fi; H = ch.spread(H[..., None], m, 10)[..., 0]; s.skin_h = H; cav = (gaussian_filter(H, 9) - H)[m]; cav2 = (gaussian_filter(H, 26) - H)[m]
    mix((152, 98, 72), .45 * sm(.2, .9, ny)); mix((84, 48, 36), .40 * sm(-.2, -.9, ny)); mix((64, 33, 25), np.clip(cav / .0016, 0, .60)); mix((74, 40, 30), np.clip(cav2 / .0030, 0, .55)); mix((162, 106, 78), np.clip(-cav2 / .0050, 0, .45)); mix((142, 74, 54), .30 * np.clip(fbm(P0[:, 0] * 16, P0[:, 1] * 16 + P0[:, 2] * 12, 50) * 1.6, 0, 1)); mix((52, 35, 30), .45 * np.clip(fbm(P0[:, 0] * 22 + 7, P0[:, 1] * 18 + P0[:, 2] * 14, 52) * 2 - .5, 0, 1))
    nip = np.exp(-(((np.abs(P0[:, 0]) - .098) / .011) ** 2 + ((P0[:, 1] - 1.335) / .009) ** 2) ** 2) * (N0[:, 2] > .3); mix((84, 43, 34), .75 * nip)
    e = lambda cx, cy, rx, ry: hd * np.exp(-(((ax - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)) * (z > cz); mix((140, 66, 48), .6 * e(0, nose[1] + .004, .020, .016)); mix((64, 32, 25), .85 * e(ex, ey + .004, .027, .017)); mix((70, 34, 25), .6 * e(ex + .004, ey - .018, .020, .004)); mix((78, 38, 28), .7 * e(0, ey + .016, .005, .012)); mix((50, 24, 18), .8 * e(.012, nose[1] - .012, .006, .004)); mix((158, 102, 76), .5 * e(0, nose[1] + .024, .005, .014)); mix((112, 56, 44), .8 * e(0, nose[1] - .040, .024, .006)); mix((58, 26, 20), .8 * e(0, nose[1] - .040, .024, .0018)); mix((92, 50, 36), .5 * e(.030, nose[1] - .010, .006, .018)); mix((80, 46, 34), .5 * hd * sm(ey + .02, ey + .04, y)); mix((84, 50, 36), .55 * sm(.075, .05, ax) * (z > cz) * bump(y, nose[1] - .075, .025))
    C[:] = (C * .84 + C.mean(1, keepdims=True) * .16) * (.95 + .22 * sm(nose[1] - .10, nose[1] - .06, y) * sm(cz, cz + .03, z) - .10 * sm(0, -.5, nz) * sm(by, by - .1, y))[:, None]; C *= (1 + .05 * fbm(x * 220, y * 220 + z * 200, 51))[:, None]; img = np.zeros((size, size, 3)); img[m] = C; return ch.spread(img, m, 8)
def paint_eyes(s, size=256):
    img = hb.paint_eyes(s, size); q = img.sum(-1); w = np.clip((img[..., 0] - img[..., 2] * 1.6) / 40, 0, 1)[..., None]; img = img * np.array([.92, .80, .72]); return img * (1 - w) + np.array([255., 128, 30]) * w      # coal-orange eyes
def cardpose(s, C):
    """the card's stance: the hammer over his right shoulder, his left fist down"""
    b = s.b; L = b.locals_(C, "Sword_Idle", 0.); keep = [n for n in b.jn if n.startswith(("index", "middle", "ring", "pinky", "thumb"))]; G = b.globals_([b.rest[i] if n in b.jn and n not in keep else L[i] for i, n in enumerate(b.names)])
    aim(b, G, "upperarm_r", "lowerarm_r", (-.75, -.55, .30)); aim(b, G, "lowerarm_r", "hand_r", (-.10, .85, .50)); aim(b, G, "upperarm_l", "lowerarm_l", (.50, -1, -.05)); aim(b, G, "lowerarm_l", "hand_l", (.12, -1, .22)); aim(b, G, "thigh_l", "calf_l", (.20, -1, .03)); aim(b, G, "thigh_r", "calf_r", (-.20, -1, 0)); twist(b, G, "lowerarm_r", "hand_r", (0, 0, 1), (.9, .35, -.35)); return np.stack([G[q] @ b.IBM[i] for i, q in enumerate(b.joints)])
if __name__ == "__main__": preview(sys.argv[1], "gorrum", build, paint_skin, paint_eyes, cardpose, POSES)
