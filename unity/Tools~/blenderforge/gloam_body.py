"""Gloam Barrowgate, second sculpt: one continuous body as a distance field (numpy only), sculpted in his prowl.

An original design built from numbers: a barrow-watchman gone to beast. One sweep runs from his hips over a huge back into a low, forward
head: narrow burning eyes under an iron lintel, a jaw that juts past the brow, and a grin of two rows of headstone teeth. A dark
stitched second skin over real muscle; grave linen wound to frayed cuffs on forearms and boots; one great obsidian claw on each fist;
his own tunic, unchanged in design, drawn tight over the bigger back.
Half of him (x > 0, his left) is sculpted; the other half is its mirror. x = his left, y = back, z = up, metres.
field(P) -> (distance, material id).
"""
import os, numpy as np
from gloam_shapes import A, ss, bump, smin, smax, noise, fbm, ell, seg, box, path, curve, Mix, stitches
SKIN, LINEN, HIDE, CLAW, VEIN, TOOTH, GUM, EYE, IRON, STEEL, STRAP, SOLE, TUNIC, TRIM, UNDER, BELT, HOLE = range(17)
FINE = [1.]          # 1: every wrap, fold and tooth (what is painted); 0: the smooth shape the game's faces follow
N_ = lambda v: np.asarray(v, float) / np.linalg.norm(v)
# ---------------------------------------------------------------- joints of the stance (gloam_rig.py)
_z = np.load(os.environ.get("GLOAM_STANCE", os.path.join(os.path.dirname(os.path.abspath(__file__)), "gloam_stance.npz"))); JP = dict(zip(_z["names"].tolist(), _z["pos"])); JR = dict(zip(_z["names"].tolist(), _z["turn"]))
S, E, W, H, KN, AN, HD = (JP[n] for n in ("upperarm_l", "lowerarm_l", "hand_l", "thigh_l", "calf_l", "foot_l", "Head"))
# the hand's own frame: k to the knuckles, b the back of the hand, t to the thumb side
Rh = JR["hand_l"]; HK, HB, HT = Rh @ A(1, 0, 0), Rh @ A(0, 0, 1), Rh @ A(0, -1, 0)
def lerp(a, b, t): return np.asarray(a) + (np.asarray(b) - np.asarray(a)) * t


def tube(P, pts, n=8):
    """a muscle: a curve with a radius at every point; returns distance and place along it"""
    C = path([tuple(p) for p in pts], n); lo, hi = (C[:, :3] - C[:, 3:]).min(0), (C[:, :3] + C[:, 3:]).max(0); d = np.linalg.norm(np.maximum(np.maximum(lo - P, P - hi), 0), axis=1); t = np.zeros(len(P)); m = d < .12
    if m.any(): e, t[m], R, Q = curve(P[m], C); d[m] = e - R
    return d + ~m * .0, t


def near(f, lo, hi, pad=.10):
    """parts that sit in one place are only worked out near it"""
    lo, hi = A(*lo), A(*hi)
    def g(P, M):
        d = np.linalg.norm(np.maximum(np.maximum(lo - P, P - hi), 0), axis=1); m = d < pad; M.d = np.where(m, M.d, np.minimum(M.d, d))
        if m.any(): Q = Mix(int(m.sum())); Q.d, Q.m = M.d[m], M.m[m]; f(P[m], Q); M.d[m], M.m[m] = Q.d, Q.m
    return g
def pt(v, r): return (*np.asarray(v, float), r)


# ---------------------------------------------------------------- the trunk: one sweep from hips to skull. y, z, half width, half depth
SWEEP = np.array([(.105, .58, .165, .135), (.120, .68, .205, .165), (.118, .82, .205, .170), (.110, .97, .315, .265), (.055, 1.135, .425, .370), (-.090, 1.245, .455, .405), (-.270, 1.305, .385, .330), (-.430, 1.345, .270, .215), (-.580, 1.358, .168, .142), (-.700, 1.335, .105, .105)])
def _sweep():
    p = np.vstack([2 * SWEEP[0] - SWEEP[1], SWEEP, 2 * SWEEP[-1] - SWEEP[-2]]); o = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, 14, endpoint=False):
            a, b, c, d = p[i - 1:i + 3]; o.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o + [p[-2]])
SW = _sweep(); SL = np.r_[0, np.cumsum(np.linalg.norm(np.diff(SW[:, :2], axis=0), axis=1))]
def _trunk2(yz):
    best = np.full(len(yz), 1e9); O = np.zeros((5, len(yz)))
    for i in range(len(SW) - 1):
        a, d = SW[i, :2], SW[i + 1, :2] - SW[i, :2]; n2 = d @ d; t = np.clip((yz - a) @ d / n2, 0, 1); q = yz - a - t[:, None] * d; e = (q ** 2).sum(1); m = e < best; best[m] = e[m]
        nrm = A(d[1], -d[0]) / np.sqrt(n2); O[0, m] = SL[i] + t[m] * np.sqrt(n2); O[1, m] = q[m] @ nrm; O[2, m] = np.abs(q[m] @ (d / np.sqrt(n2))); O[3, m] = SW[i, 2] + t[m] * (SW[i + 1, 2] - SW[i, 2]); O[4, m] = SW[i, 3] + t[m] * (SW[i + 1, 3] - SW[i, 3])
    return O
_T0, _TH = A(-1.4, -.3), .005; _TN = (441, 461)
_TT = _trunk2(np.stack(np.meshgrid(_T0[0] + _TH * np.arange(_TN[0]), _T0[1] + _TH * np.arange(_TN[1]), indexing="ij"), -1).reshape(-1, 2)).reshape(5, *_TN)
def trunk(P):
    """distance, place along the sweep (metres from the seat), height off its middle line (+ the back, - the belly); the sweep is flat in x, so it is read from a table"""
    g = np.clip((P[:, 1:] - _T0) / _TH, 0, [_TN[0] - 1.001, _TN[1] - 1.001]); i = g.astype(int); f = g - i; w = ((1 - f[:, 0]) * (1 - f[:, 1]), f[:, 0] * (1 - f[:, 1]), (1 - f[:, 0]) * f[:, 1], f[:, 0] * f[:, 1]); I, J = i.T
    L, V, U, a_, b_ = _TT[:, I, J] * w[0] + _TT[:, I + 1, J] * w[1] + _TT[:, I, J + 1] * w[2] + _TT[:, I + 1, J + 1] * w[3]
    x = P[:, 0]; c = np.minimum(a_, b_); k0 = np.sqrt((x / a_) ** 2 + (V / b_) ** 2 + (U / c) ** 2); k1 = np.sqrt((x / a_ ** 2) ** 2 + (V / b_ ** 2) ** 2 + (U / c ** 2) ** 2)
    return k0 * (k0 - 1) / np.maximum(k1, 1e-6), L, V


def _off(a, b, t, u, v, side, up):   # a point beside a bone: t along it, u to `side`, v to `up`
    return lerp(a, b, t) + np.asarray(side) * u + np.asarray(up) * v
_arm = lambda a, b, t, u, v, side, up: _off(a, b, t, u * 1.18, v * 1.18, side, up)
ua = N_(E - S); fa = N_(W - E); hinge = N_(np.cross(ua, fa)); uf = N_(np.cross(hinge, ua)); ff_ = N_(np.cross(hinge, fa))    # uf, ff_: the side the elbow folds to
if uf @ (W - E) < 0: uf, ff_ = -uf, -ff_
out = hinge if hinge[0] > 0 else -hinge


_big = lambda p: (lambda c, k: tuple(np.r_[c + (A(*p[:3]) - c) * k, np.asarray(p[3:]) * k]))(A(0, -.11, 1.14), 1 + .17 * float(ss(.84, 1.10, A(p[2]))[0]))   # the upper body grown out from its middle
def muscles(P):
    """the second skin over his muscle; the deep creases between the masses stay sharp"""
    x, y, z = P.T; d, L, V = trunk(P); back = ss(-.02, .10, V)
    # back: the column on each side of the spine, the shoulder blade, the great side muscle, the neck's cape of muscle
    er, _ = tube(P, [_big(p) for p in ((.055, .215, .72, .050), (.065, .225, .88, .062), (.085, .195, 1.10, .090), (.105, .060, 1.350, .110), (.095, -.11, 1.460, .110), (.055, -.30, 1.435, .075))]); d = smin(d, er + .012, .080)
    lat, _ = tube(P, [_big(p) for p in ((.365, -.12, 1.09, .085), (.345, .01, 1.05, .125), (.270, .11, .97, .105), (.185, .175, .85, .060), (.13, .20, .76, .030))]); d = smin(d, lat + .010, .050)
    bl = ell(P, _big((.265, .010, 1.295)), (.200, .178, .190)); d = smin(d, bl, .060)
    tr, _ = tube(P, [_big(p) for p in ((.045, -.56, 1.400, .050), (.090, -.40, 1.420, .085), (.185, -.26, 1.430, .125), (.275, -.13, 1.440, .125), (.36, -.09, 1.37, .085))]); d = smin(d, tr + .020, .110)
    d = d + .016 * bump(x, .020) * back * ss(.05, .2, L)                                                                     # the furrow of the spine
    # chest and belly
    pc = ell(P, _big((.175, -.315, 1.050)), (.240, .129, .140)); d = smin(d, pc, .022)
    for i, (yy, zz) in enumerate(((-.185, .935), (-.115, .850), (-.060, .770))): d = smin(d, ell(P, (.065, yy, zz), (.070, .060, .050)), .018)
    for i in range(4): t = i / 3; d = smin(d, seg(P, (.255 - .03 * t, -.17 + .12 * t, .99 - .10 * t), (.30 - .05 * t, -.02 + .10 * t, 1.02 - .12 * t), .042, .030), .016)     # ribs' teeth
    torso = d.copy()
    # shoulder: three heads that run into the arm
    d = smin(d, ell(P, S + A(.045, .060, .040), (.190, .190, .215)), .030); d = smin(d, ell(P, S + A(.005, -.135, .005), (.165, .165, .190)), .014)
    d = smin(d, ell(P, S + A(-.045, .185, -.010), (.150, .120, .160)), .020)
    # upper arm: two-headed in front, horseshoe behind
    q, _ = tube(P, [pt(_arm(S, E, .10, .00, .03, out, uf), 1.18 * .080), pt(_arm(S, E, .45, .010, .078, out, uf), 1.18 * .108), pt(_arm(S, E, .72, .005, .080, out, uf), 1.18 * .102), pt(_arm(S, E, 1.0, .0, .040, out, uf), 1.18 * .040), pt(_arm(E, W, .10, -.01, .03, out, ff_), 1.18 * .028)]); d = smin(d, q, .020)
    for u in (-.050, .050): q, _ = tube(P, [pt(_arm(S, E, .05, u, -.035, out, uf), 1.18 * .080), pt(_arm(S, E, .42, u * 1.25, -.080, out, uf), 1.18 * .100), pt(_arm(S, E, .72, u, -.055, out, uf), 1.18 * .066), pt(_arm(S, E, .98, u * .5, -.040, out, uf), 1.18 * .038)]); d = smin(d, q, .018)
    d = smin(d, seg(P, S, E, .100, .083), 1.18 * .03)
    # forearm: the long roll off the outside of the elbow, the mass over the back, the mass under
    for u, v, r0, r1, t0 in ((.060, .050, .092, .070, -.30), (.050, -.050, .092, .068, .02), (-.050, .01, .100, .072, .0)):
        q, _ = tube(P, [pt(_arm(E, W, t0, u * .8, v * .6, out, ff_), 1.18 * .036), pt(_arm(E, W, t0 + .26, u * 1.05, v, out, ff_), 1.18 * r0), pt(_arm(E, W, .55, u * .8, v * .8, out, ff_), 1.18 * r1 + .012), pt(_arm(E, W, 1.0, u * .3, v * .3, out, ff_), 1.18 * r1)]); d = smin(d, q, .018)
    d = smin(d, ell(P, E - uf * .030 + ua * .015, (.045, .045, .050)), 1.18 * .02)                                              # the point of the elbow
    # seat and legs
    d = smin(d, ell(P, (.135, .200, .640), (.135, .125, .140)), .025)
    th = N_(KN - H); fr = N_(np.cross(np.cross(th, A(0, -1, .1)), th)); ou = N_(np.cross(th, fr)); ou = ou if ou[0] > 0 else -ou
    for pts in ([(.0, .06, .05, .075), (.35, .085, .065, .100), (.70, .070, .055, .088), (.95, .045, .040, .045)], [(.0, .0, .075, .080), (.35, .010, .100, .096), (.70, .005, .085, .078), (.98, .0, .055, .040)],
                [(.15, -.05, .03, .070), (.50, -.055, .055, .082), (.78, -.060, .060, .082), (.98, -.040, .040, .042)], [(.0, .02, -.06, .090), (.40, .02, -.065, .100), (.80, .015, -.05, .072), (1.05, .01, -.04, .045)]):
        q, _ = tube(P, [pt(_off(H, KN, a, b * 1.15, c * 1.15, ou, fr), r * 1.15) for a, b, c, r in pts]); d = smin(d, q, .020)
    d = smin(d, ell(P, KN + fr * .045, (.062, .055, .066)), .018)
    d = smin(d, seg(P, KN, AN, .095, .085), .03)
    return d, L, V, torso


# ---------------------------------------------------------------- the head (its own place in front of the sweep)
HC, HT_, HS = A(0, -.800, 1.330), np.radians(12), 1.00      # its middle, its tilt, its size
def _hl(P):          # the head's own axes: nose a little down
    x, y, z = ((P - HC) / HS).T; c, s = np.cos(HT_), np.sin(HT_); return x, y * c - z * s, y * s + z * c
# the grin, as measured: no jaw under it, only teeth. From the side a three-cornered curtain, its top edge level, its front edge .6 as tall as
# the top is long, its lower edge running back up to the cheek; from the front it narrows to a point.
ROOF, BACK, FRONT, TALL, WIDE, TEETH = -.072, .190, .355, .215, .104, 7
def fang(x, y, z):
    """distance to the curtain of teeth, how far down it (0..1), how far round it (0 front, 1 cheek)"""
    ax = np.abs(x); t = np.clip((ROOF - z) / TALL, 0, 1); w = WIDE * (1 - .84 * t ** 1.25); l = FRONT + .020 * t; q = np.minimum(y - BACK, 0); e = np.sqrt((ax / w) ** 2 + (q / l) ** 2); wall = e * (e - 1) / np.maximum(np.sqrt((ax / w ** 2) ** 2 + (q / l ** 2) ** 2), 1e-6) * .85
    n = np.hypot(FRONT + .02, TALL); low = ((y - BACK) * TALL - (z - ROOF) * (FRONT + .02)) / n; return smax(np.maximum(wall, z - ROOF - .030), low, .010), t, np.arctan2(ax / w, np.maximum(-(y - BACK), 0) / l) / (np.pi / 2)
def face(x, y, z):
    """the drawing of the face at each point, 0..1"""
    ax = np.abs(x); g = {}; d, t, m = fang(x, y, z); f = ss(.10, .04, y)
    ez = -.018 + .58 * (y + .135); hw = .0165 * ss(-.150, -.095, y) ** .6 * ss(.005, -.045, y); side = ss(.012, .030, ax); g["eye"] = ss(hw + .002, hw - .002, np.abs(z - ez)) * side * (hw > .002)
    g["socket"] = bump(z - ez, .022) * ss(-.175, -.135, y) * ss(.045, -.02, y) * ss(.006, .025, ax); g["brow"] = bump(z - ez - .036, .020) * ss(-.185, -.13, y) * ss(.10, .0, y) * ss(.0, .03, ax)
    g["mouth"] = ss(.006, -.002, z - ROOF) * ss(.022, .012, d); a = m ** 1.2 * TEETH; gap = np.abs(a - np.round(a)) / TEETH; g["gap"] = bump(gap, .0135) * (np.round(a) < TEETH); g["tooth"] = g["mouth"] * (1 - .9 * g["gap"])
    g["round"] = 1 - .25 * (np.abs((a % 1) - .5) * 2) ** 3; g["lip"] = bump(z - ROOF - .012, .010) * ss(.20, .15, y) * (ax > -1); g["ez"], g["m"], g["t"], g["zz"], g["u"], g["h"], g["ax"] = ez, m, t, 2 * t - 1, a, z - ez, ax; return g
def head(P, d):
    """the neck narrows straight into a small wedge; its underside is cut level and the teeth hang from it"""
    d = d / HS; x, y, z = _hl(P); Q = np.stack([x, y, z], 1); near = (np.linalg.norm(Q, axis=1) < .46)
    d = smin(d, ell(Q, (0, .120, .012), (.112, .300, .112)), .050)                                              # the skull runs on from the neck
    d = smin(d, ell(Q, (0, -.045, -.030), (.090, .145, .105)), .050)                                             # the wedge of the brow and nose
    d = smax(d, ((y - .02) * -.16 + (z - .122) * .21) / .264, .050)                                              # the forehead falls straight to the nose
    d = smin(d, ell(Q, (.070, .100, -.045), (.050, .120, .050)), .030)                                           # cheek
    d = smax(d, np.minimum(ROOF - z, (BACK + .03 - y) * .8), .016)                                              # level underneath, open behind the teeth
    if near.any():
        q = tuple(Q[near].T); g = face(*q); k, _, _ = fang(*q); xn, yn, zn = q; cr = sum(bump(zn - g["ez"] + .030 + .014 * i, .0040) for i in range(3)) * ss(-.15, -.10, yn) * ss(.06, .0, yn) * ss(.03, .05, np.abs(xn))      # the sneer under the eye
        dn = d[near] - .016 * g["brow"] + .016 * g["socket"] - .010 * g["eye"] - .008 * g["lip"] + .005 * cr * FINE[0]; k = k - .006 * g["round"] * FINE[0] + .010 * g["gap"] * FINE[0]; d[near] = np.minimum(dn, k * .85)
    return d * HS


# ---------------------------------------------------------------- the boots: grave linen wound over old leather
BF = A(np.sin(np.radians(20)), -np.cos(np.radians(20)), 0); BO = A(-BF[1], BF[0], 0) if -BF[1] > 0 else A(BF[1], -BF[0], 0); BTOP = KN[2] - .035
BC = path([pt(KN + (AN - KN) * .20 + A(0, .02, 0), .158), pt(KN + (AN - KN) * .55 + A(0, .025, 0), .168), pt(AN + A(0, .01, .03), .188), pt(AN + A(0, .0, -.03), .200)])
def boot(P, M):
    x, y, z = P.T; e, t, R, Q = curve(P, BC); q = P - Q; th = np.arctan2(q @ BO, q @ BF); tp = AN + BF * .245
    foot = np.minimum(seg(P, (AN[0], AN[1] + .02, .075), (tp[0], tp[1], .070), .142, .158), ell(P, (tp[0] + BF[0] * .02, tp[1] + BF[1] * .02, .050), (.182, .180, .160))); body = smin(e - R, foot, .09)
    if not FINE[0]: M.add(np.maximum(smax(body, z - BTOP, .02) - .010, -.030 - z) * .75, LINEN); return
    jag = .020 * noise(np.stack([th * 2.2, th * 0, th * 0], 1), 2.2, 6) + .010 * noise(np.stack([th * 7, th * 0, th * 0], 1), 2, 7); body = smax(body, z - BTOP - jag, .012)
    fw = q @ BF; s_ = (z + .42 * np.clip(fw, 0, .5) + .022 * np.sin(th * 2 + 1) + .012 * np.sin(th * 3) + .016 * noise(P, 6, 41)) / .062; f = s_ % 1; k = np.floor(s_); band = (.016 * f ** .7 - .016 * ss(.88, 1, f)) * (.6 + .5 * np.sin(k * 2.4)) + .004 * np.sin(th * 34 + k * 2) * bump(f - .35, .3)
    M.add(np.maximum(body - band - .003 * fbm(P, 34, 42), -.002 - z) * .75, LINEN)
    for zc, tl in ((.335, .16), (.175, -.42)):                # two straps, buckles on the outside
        zz = z - zc + tl * fw * .6; M.add(np.maximum(np.abs(body - .020) - .009, np.abs(zz) - .024) * .75, STRAP)
        bx = np.maximum(np.abs(zz), np.abs(th - 1.15) * .15); on = np.abs(body - .032) - .007; M.add(np.maximum(np.maximum(on, bx - .036), .022 - bx) * .75, STEEL)
    sole = np.maximum(foot - .012, np.maximum(z - .016, -.030 - z)); M.add(sole * .85, SOLE)


LC = float(SL[np.argmin(np.abs(SW[:, 0] + .345))]); LB = float(SL[np.argmin(np.abs(SW[:, 1] - .815))])       # where the tunic's collar and the belt sit along the sweep
def tunic_lines(P, L, V):
    """across the tunic: how far to the armhole, the collar and the two long trims"""
    ax = P[:, 0]; q = P - S; rad = np.linalg.norm(q * A(1.15, 1, 1), axis=1); hole = .262 + .03 * ss(0, .2, q[:, 1]) - .060 * ss(-.02, -.2, V) - rad; f = ss(-.02, -.12, V); col = (L - LC) * (1 - f) + np.maximum(P[:, 2] - 1.165 - .10 * ax, -.60 - P[:, 1]) * f; w = .150 + .035 * ss(LB, LB + .35, L); return hole, col, ax - w
def body(P, mats=False):
    M = Mix(len(P)); d, L, V, torso = muscles(P); d = head(P, d); wr = .0022 * fbm(P, 30, 12) * ss(.5, .62, np.linalg.norm(P - HC, axis=1) * 1.9)
    M.add(d - wr * FINE[0], SKIN)
    # his tunic, drawn tight over the back
    if not FINE[0]:
        hole, col, tr = tunic_lines(P, L, V); M.add(smax(torso - .020 - .014 * bump(L - LB, .045), np.maximum(np.maximum(hole, col), LB - .09 - L) * .5, .025) * .8, TUNIC); BOOT(P, M); GAUNT(P, M); FIST(P, M); return (M.d, M.m, L, V, torso) if mats else (M.d, L, V)
    hole, col, tr = tunic_lines(P, L, V); fold = .010 * (1 - np.abs(np.sin(13 * (L + .35 * np.abs(P[:, 0])) + 3 * np.sin(4 * P[:, 0] + 1) + 2.6 * noise(P, 4, 8)))) ** 2 * (.45 + ss(LB + .30, LB, L)) + .0025 * fbm(P, 16, 9)
    gather = .008 * np.sin(np.arctan2(P[:, 0], V) * 26 + 2 * noise(P, 6, 14)) * bump(L - LB - .03, .06)
    edge = np.maximum(np.maximum(hole, col), LB - .16 - L); sh = torso - .016 - fold - gather; cl = smax(sh, edge * .9, .008); tb = np.maximum(bump(hole + .016, .012) , np.maximum(bump(col + .016, .012), bump(tr, .013) * ss(LB - .02, LB + .02, L)))
    M.add((cl - .005 * tb) * .8, TUNIC)
    # the belt
    b = np.maximum(np.abs(torso - .024) - .012, np.abs(L - LB) - .034 + .004 * bump(np.abs(L - LB) - .026, .006)); M.add(b * .8, BELT)
    BOOT(P, M); GAUNT(P, M); FIST(P, M)
    return (M.d, M.m, L, V, torso) if mats else (M.d, L, V)


FL = np.linalg.norm(W - E)
def gauntlet(P, M):
    """a great glove of worn hide and linen, one shape from the middle of the forearm into the fist; its upper edge torn to shreds"""
    q = P - E; t = q @ fa / FL; v = q - (q @ fa)[:, None] * fa; r = np.linalg.norm(v, axis=1); th = np.arctan2(v @ out, v @ ff_); R = .150 + .070 * ss(.25, .80, t) - .050 * ss(.85, 1.25, t)
    if not FINE[0]: M.add(smax(r - R - .006, np.maximum((.30 - t) * FL, (t - 1.20) * FL), .05) * .75, LINEN); return
    jag = .12 * noise(np.stack([th * 2.2, th * 0, th * 0], 1), 2.2, 26) + .09 * noise(np.stack([th * 7, th * 0, th * 0], 1), 2, 27)
    fold = .010 * (1 - np.abs(np.sin(t * 9 + 1.4 * np.sin(th + .6) + 2.2 * noise(P, 5, 3)))) ** 3 + .003 * fbm(P, 22, 5); M.add(smax(r - R + fold, np.maximum((.30 + jag - t) * FL, (t - 1.20) * FL), .012) * .75, LINEN)


# the claw: (towards the knuckles, share of MF, height of its back edge, radius). Its back edge carries on the line of the hand.
# The owner's pick of three (2027-01-01), measured on his pictures: about as long as the fist is deep, a bit under half as thick.
CLAW_ = [(.08, 1, .128, .060), (.20, 1, .132, .071), (.33, 1, .129, .071), (.46, 1, .106, .060), (.58, .95, .050, .038), (.685, .9, -.038, .003)]
FS = 1.46; MF = .032          # his fist's size; how far to the thumb side his middle finger sits
def fist(P, M):
    q = (P - W) / FS; k, b, t = q @ HK, q @ HB, q @ HT; Q = np.stack([k, t, b], 1); h = box(Q, (.125, .0, .0), (.115, .148, .098), .080)
    for yk, s in ((.126, 1.), (-.062, 1.), (-.134, .90)):        # pointing, ring and little finger curl into the palm
        L = [(.160, yk, .060), (.268, yk * 1.03, .030), (.283, yk * 1.03, -.066), (.180, yk, -.108)]
        f = np.minimum(np.minimum(seg(Q, L[0], L[1], .046 * s, .055 * s), seg(Q, L[1], L[2], .054 * s, .047 * s)), seg(Q, L[2], L[3], .048 * s, .042 * s)); h = smin(h, f, .010)
    h = smin(h, seg(Q, (-.10, .018, .060), (.170, MF, .060), .062, .068), .035)        # the middle finger's bone over the back of the hand, and its knuckle
    th = np.minimum(seg(Q, (.02, .115, -.045), (.135, .190, -.075), .064, .058), seg(Q, (.135, .190, -.075), (.245, .118, -.118), .056, .044)); h = smin(h, th, .014)
    fo = sum(bump(np.sin(38 * k + 6 * t + p) , .22) * bump(b - bb, .05) for p, bb in ((0, .08), (1.5, -.08))) * ss(.17, .10, k); h = h + FINE[0] * .006 * fo - FINE[0] * .003 * fbm(Q * A(1.6, 1, 1), 24, 11); M.add(h * FS * .85, HIDE, .050)
    # the claw IS his middle finger: it leaves the hand at the knuckle, between the curled fingers, and runs on straight to the point
    C = path([(k_, MF * f_, top - r_, r_) for k_, f_, top, r_ in CLAW_]); e, tt, R, c = curve(Q, C); v = Q - c; sq = np.sqrt((v[:, 1] / .84) ** 2 + v[:, 0] ** 2 + v[:, 2] ** 2); chip = .0022 * np.abs(noise(Q, 18, 21)); ridge = .006 * bump(v[:, 1], .012) * ss(.3, .5, tt)
    M.add((sq - R + FINE[0] * chip * ss(.98, .8, tt) - ridge) * .70 * FS, CLAW, .045)


def _bb(*ps, r=.2): q = np.array(ps); return q.min(0) - r, q.max(0) + r
BOOT = near(boot, (.02, -.52, -.05), (.64, .30, .47)); GAUNT = near(gauntlet, *_bb(lerp(E, W, .3), lerp(E, W, 1.03), r=.28)); FIST = near(fist, *_bb(W, W + HK * .80 + HB * .1, W + HK * .3 + HB * .25, W + HK * .3 - HB * .15, r=.32))


def chart(C, N):
    """which patch of the sheet a face belongs to, from its middle and its normal: every patch lies nearly flat once cut out"""
    P = C - N * .004; _, m, L, V, torso = body(P, True); q = P - W; hk, hb, ht = q @ HK, q @ HB, q @ HT; r = np.full(len(P), 0); e = P - E; fo = (e @ fa) / FL; u = (P - S) @ ua / np.linalg.norm(E - S)
    r[m == SKIN] = 1; arm = (m == SKIN) & (P[:, 0] > .30) & (P[:, 2] > .62) & (P[:, 1] > -.55); leg = (m == SKIN) & (P[:, 2] < .80) & (P[:, 1] > -.45)
    r[arm] = np.where(N[arm] @ N_(out + uf * .25) > 0, 2, 3); r[leg] = np.where(N[leg] @ A(.55, -.8, .1) > 0, 4, 5)
    r[m == TUNIC] = np.where(V[m == TUNIC] > -.02, 6, 7); g = m == LINEN; gl = g & (P[:, 2] < .50) & (P[:, 1] > -.50) & (P[:, 0] < .56); r[g] = np.where(N[g] @ N_(out + ff_ * .3) > 0, 8, 9); r[gl] = np.where(N[gl] @ BO > 0, 10, 11); r[gl & (N[:, 2] < -.6) & (P[:, 2] < .06)] = 12
    f = m == HIDE; r[f] = np.where(N[f] @ N_(HB * .9 + HK * .45) > .0, 13, 14); k_, t_ = (q @ HK) / FS, (q @ HT) / FS; i = f & (t_ > .092) & (k_ > .13); r[i] = np.where(N[i] @ N_(HB + HK) > 0, 17, 18)      # the pointing finger has patches of its own, or the sheet folds over itself
    c = (m == CLAW) | (m == VEIN); r[c] = np.where(N[c] @ HT > 0, 15, 16); return r
