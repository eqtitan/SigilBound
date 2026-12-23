"""Clemence by hand, stage 1: the blockout (free; our own shapes on the CC0 base body, 2026-12-22).

    python clemence_blockout.py OUT_DIR        writes OUT_DIR/scene.npz for render_blockout.py, prints triangles and contacts

Every plate is a SHELL: rays go out from a bone's axis to the body, the plate stands OFF metres outside that, and one bone
carries it (a plate never bends). x is her left, y up, z front, metres, in the skeleton's own T-pose. The left side is
built, the right side mirrored. To block out another hero: change BODY, the tables in build() and the two hand props.
"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import body_template as bt; g = bt.g
BODY = dict(height=1.0, head=1.07, shoulders=1.06, chest_w=1.04, waist_w=1.12, waist_d=1.10, hips_w=.96, arm_w=1.08, neck_w=1.02, torso=.97, leg=1.03, jaw=2, chin=1, lips=-1, brow=-1.5)
MATS = ["skin", "suit", "steel", "gold", "leather", "hair", "lining", "eye", "brow", "glass", "blade", "bronze", "boot"]
D = math.radians; sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)); bump = lambda x, c, w: np.exp(-((np.asarray(x, float) - c) / w) ** 2)

def rays(O, R, V, F, far=.35):
    """distance along each ray to the LAST surface of V,F within far (nan: none)"""
    A, B, C = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]; e1, e2 = B - A, C - A; out = np.full(len(O), np.nan)
    for i in range(0, len(O), 200):
        o, r = O[i:i + 200, None], R[i:i + 200, None]; h = np.cross(r, e2[None]); a = (h * e1).sum(-1); a = np.where(np.abs(a) < 1e-12, np.nan, a); s = o - A[None]
        u = (s * h).sum(-1) / a; q = np.cross(s, e1[None]); v = (r * q).sum(-1) / a; t = (e2 * q).sum(-1) / a
        t = np.where((u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0) & (t < far), t, -1); m = np.nanmax(t, 1); out[i:i + 200] = np.where(m > 0, m, np.nan)
    return out

class Model:
    def __init__(s):
        s.b = b = bt.Body("Female"); b.shape(BODY); s.P = []; s.jn = b.jn; s.X = {n: b.B[i, :3, 3].copy() for i, n in enumerate(b.jn)}; p = b.parts[2]
        s.V, s.F = p["V"], p["F"]; s.dom = np.array(b.jn)[p["J"][np.arange(len(s.V)), p["W"].argmax(1)]]
        fd = s.dom[s.F]; hand = np.isin(fd, [n for n in b.jn if n.startswith(("hand", "index", "middle", "ring", "pinky", "thumb"))]).all(1); mat = np.where(np.isin(fd, ["Head"]).any(1) | (fd == "neck_01").all(1), 0, np.where(hand, 4, 1))
        keep = ~np.isin(fd, ["foot_l", "foot_r", "ball_l", "ball_r"]).all(1); s.P.append(dict(name="body", V=s.V, F=s.F[keep], J=p["J"], W=p["W"], m=mat[keep]))   # the feet are inside the boots
        for q, n, m in ((b.parts[0], "brows", 8), (b.parts[1], "eyes", 7)): s.P.append(dict(name=n, V=q["V"], F=q["F"], J=q["J"], W=q["W"], m=np.full(len(q["F"]), m)))
    def region(s, *pre): return s.F[np.array([d.startswith(pre) for d in s.dom])[s.F].all(1)]
    def add(s, name, V, F, mat, w, mirror=False, flat=False):
        """w: a bone name, or {bone: weight array or number}"""
        V = np.asarray(V, float); F = np.asarray(F, int); w = {w: 1.} if isinstance(w, str) else w
        for side in ((0, 1) if mirror else (0,)):
            v = V * [-1, 1, 1] if side else V; f = F[:, ::-1] if side else F; J = np.zeros((len(v), 4), int); W = np.zeros((len(v), 4))
            for k, (n, a) in enumerate(w.items()): n = n[:-2] + "_r" if side and n.endswith("_l") else n; J[:, k] = s.jn.index(n); W[:, k] = a
            W /= W.sum(1, keepdims=True); m = np.full(len(f), MATS.index(mat)); s.P.append(dict(name=name + ("_r" if side else "_l" if mirror else ""), V=v, F=f, J=J, W=W, m=m, flat=flat))
    def sheet(s, name, P, mat, w, inner=None, rim=None, closed=False, th=.004, r=.0045, mirror=False, edges="tb", away=None):
        """P[i][j] points: i along the axis, j round it; away: the point (or one per row) the sheet must face away from. A front sheet, an optional lining th inside it, and a gold tube on the edges"""
        P = np.asarray(P, float); n, m = P.shape[:2]; Q = np.concatenate([P, P[:, :1]], 1) if closed else P; dj = np.gradient(Q, axis=1)
        if closed: dj[:, 0] = dj[:, -1] = (Q[:, 1] - Q[:, -2]) / 2
        nr = np.cross(np.gradient(Q, axis=0), dj); nr /= np.maximum(np.linalg.norm(nr, axis=-1, keepdims=True), 1e-9); flip = away is not None and float(((P - np.asarray(away, float)) * nr[:, :m]).sum()) < 0; nr = -nr if flip else nr; M = m if closed else m - 1; f = []
        for i in range(n - 1):
            for j in range(M): a, b, c, d = i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j; f += [[a, c, b], [a, d, c]] if not flip else [[a, b, c], [a, c, d]]
        f = np.array(f); wt = (lambda pts: w(pts)) if callable(w) else (lambda pts: w); v = P.reshape(-1, 3); s.add(name, v, f, mat, wt(v), mirror)
        if inner: vi = (P - nr[:, :m] * th).reshape(-1, 3); s.add(name + "_in", vi, f[:, ::-1], inner, wt(vi), mirror)
        if rim:
            loops = []
            if "t" in edges: loops.append((Q[0], nr[0]))
            if "b" in edges: loops.append((Q[-1], nr[-1]))
            if "s" in edges and not closed: loops += [(P[:, 0], nr[:, 0]), (P[:, -1], nr[:, m - 1])]
            for c, nn in loops: s.tube(name + "_rim", c, nn, r, rim, wt, mirror, closed)
        return P
    def tube(s, name, c, nn, r, mat, wt, mirror=False, closed=False, k=4):
        t = np.gradient(c, axis=0); 
        if closed: t[0] = t[-1] = c[1] - c[-2]
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); bi = np.cross(t, nn); bi /= np.maximum(np.linalg.norm(bi, axis=1, keepdims=True), 1e-9); nn = np.cross(bi, t); v = []; f = []
        for a in range(k): h = 2 * math.pi * (a + .5) / k; v.append(c + r * (math.cos(h) * nn + math.sin(h) * bi))
        v = np.stack(v, 1); L = len(c); vv = v.reshape(-1, 3)
        for i in range(L - 1):
            for a in range(k): p, q, x, y = i * k + a, i * k + (a + 1) % k, (i + 1) * k + (a + 1) % k, (i + 1) * k + a; f += [[p, q, x], [p, x, y]]
        if not closed: f += [[0, 2, 1], [0, 3, 2]] + [[(L - 1) * k + z for z in q] for q in ([0, 1, 2], [0, 2, 3])]
        f = np.array(f); A = vv[f]; cn = np.cross(A[:, 1] - A[:, 0], A[:, 2] - A[:, 0]); cc = c[np.minimum(f[:, 0] // k, L - 1)]
        if ((A.mean(1) - cc) * cn).sum() < 0: f = f[:, ::-1]
        s.add(name, vv, f, mat, wt(vv) if callable(wt) else wt, mirror)
    def shell(s, name, a, b, e0, reg, lo, hi, th, off, w, n=6, mat="steel", smooth=0., closed=False, far=.35, profile=None, **k):
        """a, b: ends of the axis (t 0 and 1); e0: the direction of angle 0; th: the angles (deg) or their count when closed;
        lo, hi, off: numbers or functions of (angle deg) / (t, angle)"""
        a, b, e0 = [np.asarray(x, float) for x in (a, b, e0)]; ax = (b - a) / np.linalg.norm(b - a); e0 = e0 - ax * (e0 @ ax); e0 /= np.linalg.norm(e0); e1 = np.cross(e0, ax) if k.pop("left", False) else np.cross(ax, e0)
        T = np.arange(th) * 360 / th if closed else np.linspace(*th); T = np.where(T > 180, T - 360, T) if closed else T
        f = lambda q, *x: np.broadcast_to(np.asarray(q(*x) if callable(q) else q, float), np.broadcast(*x).shape if len(x) > 1 else x[0].shape); l, h = f(lo, T), f(hi, T); u = np.linspace(0, 1, n)[:, None]; t = l + (h - l) * u
        TT = np.broadcast_to(T, t.shape); O = a + t[..., None] * (b - a); R = np.cos(np.radians(TT))[..., None] * e0 + np.sin(np.radians(TT))[..., None] * e1
        d = rays(O.reshape(-1, 3), R.reshape(-1, 3), s.V, s.region(*reg), far).reshape(t.shape)
        for i in range(n):                                       # a ray that met nothing takes its neighbours' value
            bad = np.isnan(d[i]); 
            if bad.all(): d[i] = d[i - 1] if i else .08
            elif bad.any(): x = np.arange(len(T)); d[i] = np.interp(x, x[~bad], d[i][~bad], period=len(T) if closed else None)
        if smooth:
            z = np.arange(-6, 7); ker = np.exp(-(z / smooth) ** 2 / 2); ker /= ker.sum(); q = np.pad(d, ((0, 0), (6, 6)), "wrap" if closed else "edge"); q = np.stack([np.convolve(x, ker, "valid") for x in q]); d = np.maximum(q, d - .002)
        return s.sheet(name, O + R * (d + f(off, t, TT))[..., None], mat, w, closed=closed, away=O, **k)
    def dome(s, name, c, axis, front, rad, pol, az, w, n=5, cut=None, **k):
        """a piece of a ball round joint c: polar angles pol (from, to), azimuth az = (from, to, count); rad (along axis, front, side)"""
        c, ax, fr = [np.asarray(x, float) for x in (c, axis, front)]; ax /= np.linalg.norm(ax); fr = fr - ax * (fr @ ax); fr /= np.linalg.norm(fr); sd = np.cross(ax, fr); A = np.radians(np.linspace(*az)); P = []
        for i in range(n):
            q = np.radians(pol[0] + (pol[1] - pol[0]) * i / (n - 1) * (cut(np.degrees(A)) if cut else 1)); q = np.broadcast_to(q, A.shape); P.append(c + rad[0] * np.cos(q)[:, None] * ax + rad[1] * (np.sin(q) * np.cos(A))[:, None] * fr + rad[2] * (np.sin(q) * np.sin(A))[:, None] * sd)
        return s.sheet(name, np.stack(P), k.pop("mat", "steel"), w, away=c, **k)
    def disc(s, name, c, nrm, r, h, w, mat="gold", seg=14, **k):
        c, nrm = np.asarray(c, float), np.asarray(nrm, float); nrm /= np.linalg.norm(nrm); u = np.cross(nrm, [0, 1, 0]); u /= np.linalg.norm(u); v = np.cross(nrm, u); a = np.arange(seg) * 2 * np.pi / seg; P = []
        for rr, hh in ((r, -.006), (r, h), (r * .72, h * 1.3), (r * .60, h * .7), (r * .30, h * 1.5), (1e-4, h * 1.7)): P.append(c + nrm * hh + rr * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v))
        s.sheet(name, np.stack(P), mat, w, closed=True, away=c - nrm * .05, **k)
    def boot(s, name, a, b, floor, w, n=11, m=16):
        A = np.radians(np.arange(m) * 360 / m); P = []; reg = s.region("foot", "ball"); u = np.linspace(0, 1, n)
        for t in u:
            o = a + (b - a) * np.clip(t, .06, .84); R = np.c_[np.sin(A), np.cos(A), 0 * A]; d = rays(np.repeat(o[None], m, 0), R, s.V, reg, .13); d = np.interp(np.arange(m), np.arange(m)[~np.isnan(d)], d[~np.isnan(d)], period=m) + .012
            p = o + R * np.minimum(d, .085)[:, None]; k = 1 - .97 * max(0, (t - .72) / .28) ** 2.2; k *= .03 + .97 * min(1, t / .10) ** .4; p = o + (p - o) * [k, k if t > .5 else 1, 1]; p[:, 2] = a[2] + (b[2] - a[2]) * t; p[:, 1] = np.maximum(p[:, 1], floor - .004); P.append(p)
        P = np.stack(P); q = P.copy(); q[1:-1] = (P[:-2] + 2 * P[1:-1] + P[2:]) / 4; q[..., 1] = np.maximum(q[..., 1], floor - .004); s.sheet(name, q, "steel", w, closed=True, away=q.mean(1, keepdims=True), mirror=True)
    def glb(s, path, place, w, name, mats):
        assert np.linalg.det(place[:3, :3]) > .99, "a mirrored placement turns every face inside out"
        """a finished prop: place = 4x4 into the T-pose; mats: material name per mesh"""
        j, b = g.load(path) if hasattr(g, "load") else readglb(path)
        for nd in j["nodes"]:
            if "mesh" not in nd: continue
            me = j["meshes"][nd["mesh"]]
            for pr in me["primitives"]: V = np.asarray(g.acc(j, b, pr["attributes"]["POSITION"]), float); F = np.asarray(g.acc(j, b, pr["indices"])).reshape(-1, 3).astype(int); q = V[F].mean(1); mt = mats[me["name"]]; s.add(name + "_" + me["name"], V @ place[:3, :3].T + place[:3, 3], F, "steel" if callable(mt) else mt, w); s.P[-1]["m"] = np.array([MATS.index(x) for x in mt(q)]) if callable(mt) else s.P[-1]["m"]

def readglb(path):
    import json, struct; r = open(path, "rb").read(); n = struct.unpack("<I", r[12:16])[0]; return json.loads(r[20:20 + n]), r[28 + n:]

def build(parts):
    s = Model(); X = s.X; Y = lambda n: X[n][1]; tors = ("spine", "pelvis", "clavicle", "neck")
    a, b = np.array([0, 0, -.005]), np.array([0, 1, -.005]); F = (0, 0, 1); ch, wa, hp, nk = Y("spine_03"), Y("spine_02"), Y("pelvis"), Y("neck_01"); tz = dict(a=a, b=b, e0=F, closed=True)
    arm = lambda T: np.abs(T)
    # --- torso: breast and back plate on the chest, two waist plates under it, belt on the pelvis. t is the height itself.
    s.shell("breastplate", **tz, reg=tors, lo=lambda T: wa + .014 + .058 * bump(T, 0, 30) + .012 * bump(arm(T), 180, 60), hi=lambda T: nk - .062 - .062 * bump(arm(T), 92, 34) - .012 * bump(T, 0, 26), th=40, n=10, smooth=.5,
            off=lambda t, T: .015 + .013 * bump(arm(T), 34, 20) * bump(t, ch + .045, .05) - .003 * bump(T, 0, 9) * bump(t, ch + .04, .06), w="spine_03", rim="gold", edges="t", r=.0065)
    s.shell("chest_v", a, b, F, tors, lo=lambda T: wa + .068 + .0040 * np.abs(T) ** 1.05, hi=lambda T: wa + .108 + .0037 * np.abs(T) ** 1.05, th=(-50, 50, 21), n=4, smooth=2.5, off=lambda t, T: .025 + .010 * sm(nk - .12, nk - .06, t) + .010 * bump(arm(T), 34, 20) * bump(t, ch + .045, .05), w="spine_03", mat="gold")
    s.shell("waist_top", **tz, reg=tors, lo=lambda T: wa - .055 - .018 * bump(T, 0, 30), hi=lambda T: wa + .040 + .062 * bump(T, 0, 34), th=30, n=4, smooth=1.5, off=lambda t, T: .011 + .004 * bump(T, 0, 9), w="spine_02", rim="gold", edges="t", r=.004)
    s.shell("waist_low", **tz, reg=tors, lo=lambda T: hp + .080 - .070 * bump(T, 0, 28), hi=wa - .035, th=30, n=4, smooth=1.5, off=.007, w="spine_01")
    s.shell("belt", **tz, reg=tors, lo=lambda T: hp + .040 - .070 * bump(T, 0, 26), hi=lambda T: hp + .094 - .056 * bump(T, 0, 26), th=36, n=3, smooth=2, off=lambda t, T: .022 - .010 * sm(hp + .05, hp + .09, t) + .006 * bump(T, 0, 14), w="pelvis", mat="gold", rim="gold", r=.006)
    nz = X["neck_01"][2] + .012; ne = dict(a=(0, nk - .085, nz), b=(0, nk + .915, nz + .19), e0=F, closed=True)
    s.shell("yoke", **ne, reg=("neck", "clavicle", "spine_03"), far=.16, lo=0., hi=lambda T: .046 + .024 * sm(40, 130, arm(T)), th=28, n=4, smooth=2, off=lambda t, T: .020 - .006 * sm(.02, .06, t), w="spine_03")
    s.shell("collar", **ne, reg=("neck",), far=.12, lo=.035, hi=lambda T: .100 + .022 * bump(arm(T), 70, 45) + .020 * sm(100, 180, arm(T)) - .034 * bump(T, 0, 26), th=24, n=4, smooth=3, off=lambda t, T: .012 + .10 * np.clip(t, 0, .2) + .020 * (1 - sm(.03, .07, t)), w="spine_03", mat="lining", inner="lining", rim="gold", edges="b", r=.0045)
    s.disc("clasp", (0, nk - .083, X["spine_03"][2] + .150), (0, .30, 1), .026, .006, "spine_03", seg=4)
    # --- shoulders: a ball cap on the collarbone, two plates on the upper arm that slide out from under it when the arm drops
    j = X["upperarm_l"]; c = j + [.004, .002, .004]; out = (.72, .70, 0)
    s.dome("pauldron", c, out, F, (.102, .104, .104), (0, 92), (-180, 180, 25), "clavicle_l", n=6, cut=lambda A: 1 + .16 * bump(np.abs(A), 0, 60) + .10 * bump(np.abs(A), 180, 50), inner="lining", rim="gold", edges="b", r=.006, mirror=True)
    W = np.linspace(28, 132, 12); P = []                           # the wings that stand up from the shoulder caps on both sides of her neck
    for u in np.linspace(0, 1, 5): hgt = (.050 + .080 * bump(W, 62, 34) + .034 * bump(W, 112, 30)) * u; rr = .112 + .020 * u + .010 * u * u; P.append(np.c_[rr * np.sin(np.radians(W)) * .98, nk - .040 + hgt - .010 * bump(W, 28, 16), nz + .010 + rr * np.cos(np.radians(W))])
    s.sheet("wing", P, "steel", "clavicle_l", inner="lining", rim="gold", edges="tbs", r=.0045, mirror=True, away=(0, nk, nz))
    for q, (x0, x1, r0, r1) in enumerate(((.030, .112, .082, .083), (.092, .162, .074, .074))):
        T = np.radians(np.linspace(-128, 128, 17)); P = [j + [x0 + (x1 - x0) * u, 0, 0] + (r0 + (r1 - r0) * u + .010 * u * u)[None, None] * np.c_[0 * T, np.cos(T), np.sin(T)] if False else j + np.c_[0 * T + x0 + (x1 - x0) * u - .020 * (np.abs(T) / 2.23) ** 2 * u, (r0 + (r1 - r0) * u + .010 * u * u) * np.cos(T), (r0 + (r1 - r0) * u + .010 * u * u) * np.sin(T)] for u in np.linspace(0, 1, 4)]
        s.sheet(f"lame{q + 1}", P, "steel", "upperarm_l", inner="lining", rim="gold", edges="b", r=.005, mirror=True, away=np.stack([np.repeat((j * [0, 1, 1])[None], 17, 0) + np.c_[np.asarray(p)[:, 0], np.zeros((17, 2))] for p in P]))
    s.disc("roundel", (j[0] - .040, j[1] + .010, j[2] + .122), (.12, .25, 1), .027, .007, "clavicle_l", mirror=True)
    # --- forearm: fitted plate with a flared gold cuff that stands past the elbow on its outer side only, so the elbow can fold
    e, h = X["lowerarm_l"], X["hand_l"]; L = h[0] - e[0]
    s.shell("vambrace", a=e, b=h, e0=(0, 1, 0), reg=("lowerarm", "hand"), closed=True, th=20, n=5, far=.10, lo=.20, hi=.93, smooth=2, left=True, off=lambda t, T: .012 + .008 * sm(.80, .95, t), w="lowerarm_l", rim="gold", edges="b", r=.006, inner="lining", mirror=True)
    s.shell("elbow_cuff", a=e, b=h, e0=(0, 1, 0), reg=("lowerarm", "hand"), closed=True, th=20, n=5, far=.10, lo=lambda T: .16 - .24 * bump(T, -60, 60), hi=.36, smooth=2, left=True, off=lambda t, T: .017 + .034 * (1 - sm(-.03, .26, t)), w="lowerarm_l", mat="gold", rim="gold", edges="t", r=.006, inner="lining", mirror=True)
    s.shell("gauntlet", a=h, b=X["middle_01_l"], e0=(0, 1, 0), reg=("hand", "index_01", "middle_01", "ring_01", "pinky_01"), th=(-78, 78, 9), n=5, far=.05, lo=.12, hi=1.05, smooth=1.5, left=True, off=.009, w="hand_l", rim="gold", edges="b", r=.0035, mirror=True)
    # --- hips: plates on the thighs, a leather panel in front and a skirt behind (weights shared, springs come in stage 5)
    legs = ("pelvis", "thigh", "spine_01")
    def drape(P): y = np.clip((hp + .01 - P[:, 1]) / .30, 0, 1); l = np.clip(.5 + P[:, 0] / .16, 0, 1); k = .72 * y ** .7; return {"pelvis": 1 - k, "thigh_l": k * l, "thigh_r": k * (1 - l)}
    s.shell("panel", a, b, F, legs, lo=lambda T: hp + .035, hi=lambda T: hp - .300 + .0022 * np.abs(T) ** 1.2, th=(-34, 34, 9), n=8, smooth=2.5, off=lambda t, T: .016 + .050 * sm(hp - .02, hp - .30, t), w=drape, mat="leather", inner="lining", rim="gold", edges="bs", r=.0045)
    s.shell("skirt_back", a, b, (0, 0, -1), legs, lo=hp + .035, hi=lambda T: hp - .250 + .02 * np.cos(np.radians(T * 6)), th=(-84, 84, 17), n=7, smooth=2.5, off=lambda t, T: .014 + .050 * sm(hp - .02, hp - .28, t), w=drape, mat="leather", inner="lining", rim="gold", edges="b", r=.0045)
    for q, (y0, y1, o) in enumerate(((.050, -.105, .030), (-.080, -.215, .024))):
        s.shell(f"tasset{q + 1}", a, b, F, legs, lo=hp + y0, hi=lambda T: hp + y1 - .035 * bump(T, 68, 30), th=(28, 118, 10), n=5, smooth=2.5, off=lambda t, T: o + .030 * sm(hp + y0, hp + y1, t), w="thigh_l" if q else {"pelvis": .5, "thigh_l": .5}, inner="lining", rim="gold", edges="bs", r=.005, mirror=True)
    # --- legs: our own design, the card stops at the hips. Same language as the arms: fitted steel, gold edges, one roundel at the knee
    t0, kn, an = X["thigh_l"], X["calf_l"], X["foot_l"]
    s.shell("cuisse", a=t0, b=kn, e0=F, reg=("thigh", "calf"), th=(-140, 140, 17), n=6, far=.13, lo=.30, hi=lambda T: .86 - .05 * bump(np.abs(T), 140, 60), smooth=2, left=True, off=.011, w="thigh_l", inner="lining", rim="gold", edges="b", r=.0045, mirror=True)
    s.dome("poleyn", kn + [0, .004, -.012], (0, .06, 1), (0, 1, 0), (.092, .088, .078), (0, 86), (-180, 180, 19), {"thigh_l": .5, "calf_l": .5}, n=5, inner="lining", rim="gold", edges="b", r=.0045, mirror=True)
    s.disc("knee_roundel", kn + [0, .004, .078], (0, .05, 1), .021, .005, {"thigh_l": .5, "calf_l": .5}, mirror=True, seg=12)
    s.shell("greave", a=kn, b=an, e0=F, reg=("calf", "foot"), closed=True, th=20, n=8, far=.13, lo=lambda T: .115 - .03 * bump(T, 0, 50) + .06 * bump(arm(T), 180, 60), hi=lambda T: .90 + .04 * bump(arm(T), 180, 70), smooth=2, left=True, off=lambda t, T: .011 + .008 * (1 - sm(.10, .25, t)) + .006 * bump(T, 0, 16), w="calf_l", inner="lining", rim="gold", r=.0045, mirror=True)
    # --- boots: a fitted shell from heel to a pointed toe, flat on the floor; the toe end follows the toe joint
    fl = s.V[:, 1].min(); ha, to = np.array([an[0], fl + .034, -.135]), np.array([an[0], fl + .024, .122])
    def toes(P): k = sm(.035, .085, P[:, 2]); return {"foot_l": 1 - k, "ball_l": k}
    s.boot("sabaton", ha, to, fl, toes)
    # --- hair: a closed bob, parted on her left, clear of the face, ends at the jaw and turned in (locks come in stage 2)
    hv = s.V[s.dom == "Head"]; top = hv[:, 1].max(); H = top - hv[:, 1].min(); c = np.array([0, top - .40 * H, .52 * hv[:, 2].min() + .48 * hv[:, 2].max()]); hd = s.region("Head"); m = 44; A = np.arange(m) * 360 / m; A = np.where(A > 180, A - 360, A); n = 12; P = np.zeros((n, m, 3))
    side = sm(24, 60, np.abs(A + 5)); end = top - H * (.86 + .06 * sm(110, 175, np.abs(A)) + .018 * np.cos(np.radians(A * 7)))
    for i in range(n):
        u = i / (n - 1); ph = np.radians(4 + (46 + 46 * side - 4) * np.minimum(u / .55, 1)); ph = np.where(side > .02, np.radians(.3 + 91.7 * np.minimum(u / .55, 1)) * side + (1 - side) * np.radians(.3 + 47.7 * u), np.radians(.3 + 47.7 * u))
        R = np.c_[np.sin(ph) * np.sin(np.radians(A)), np.cos(ph), np.sin(ph) * np.cos(np.radians(A))]; d = rays(np.repeat(c[None], m, 0), R, s.V, hd, .2); d = np.where(np.isnan(d), .10, d)
        P[i] = c + R * (d + (.014 + .016 * np.sin(ph)) * (side + (1 - side) * (1 - .85 * u ** 2)))[:, None]
        if u > .55:                                              # below the temples the hair hangs: straight down, fuller at the cheek, turned in at the ends
            k = (u - .55) / .45; w0 = P0; q = w0.copy(); q[:, 1] = w0[:, 1] + (end - w0[:, 1]) * k; ra = q - [0, 0, c[2]]; ra[:, 1] = 0; ra /= np.linalg.norm(ra, axis=1, keepdims=True); q += ra * (.016 * math.sin(math.pi * min(k * 1.15, 1)) - .020 * k ** 3); P[i] = q * side[:, None] + P[i] * (1 - side[:, None])
        else: P0 = P[i].copy()
    s.sheet("hair", P, "hair", "Head", closed=True, inner="hair", th=.008, away=c)
    # --- sword in her right fist, shield strapped to her left forearm: fist beside the boss, not behind it, as on the card
    hr = X["hand_r"]; M = np.eye(4); M[:3, :3] = np.array([[1, 0, 0], [0, 0, 1], [0, 1, 0]], float).T @ np.eye(3); M[:3, 0] = (1, 0, 0); M[:3, 1] = (0, -1, 0); M[:3, 2] = (0, 0, 1); M[:3, 3] = (X["middle_01_r"][0] - .012, hr[1] - .030, X["middle_01_r"][2] + .010)
    M[:3, 0] = (0, 1, 0); M[:3, 1] = (-1, 0, 0); s.glb(os.path.join(parts, "clemence_sword.glb"), M @ yup(), "hand_r", "sword", {"clemence_sword": lambda q: np.where(q[:, 1] > .097, "blade", np.where(np.abs(q[:, 1] - .005) < .055, "leather", "gold"))})
    S = np.eye(4); S[:3, 0] = (1, 0, 0); S[:3, 1] = (0, -1, 0); S[:3, 2] = (0, 0, -1); S[:3, 3] = (X["middle_01_l"][0] - .012, h[1] + .064, h[2] + GRIP); s.glb(os.path.join(parts, "clemence_shield.glb"), S @ yup(), "lowerarm_l", "shield", {"shield_solid": lambda q: np.where(np.hypot(q[:, 0], q[:, 1]) < .146, "bronze", "gold"), "shield_lens": "glass"})
    return s
GRIP = .205                                                      # from the middle of the shield to the bar her fist holds (clemence_parts.py builds it there)
def yup():                                                        # the parts were written z up in Blender and exported y up: back to z up
    m = np.eye(4); m[:3, :3] = [[1, 0, 0], [0, 0, -1], [0, 1, 0]]; return m

def aim(b, G, bone, child, to):
    """turn a bone (and all below it) so that its child lies in direction `to`"""
    i, c = b.names.index(bone), b.names.index(child); v = G[c][:3, 3] - G[i][:3, 3]; v = v / np.linalg.norm(v); to = np.asarray(to, float); to = to / np.linalg.norm(to); spin(b, G, bone, np.cross(v, to), math.atan2(np.linalg.norm(np.cross(v, to)), v @ to))
def spin(b, G, bone, ax, ang):
    ax = np.asarray(ax, float); n = np.linalg.norm(ax); i = b.names.index(bone)
    if n < 1e-9: return
    x, y, z = ax / n; K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); R = np.eye(3) + math.sin(ang) * K + (1 - math.cos(ang)) * K @ K; o = G[i][:3, 3].copy(); T = np.eye(4); T[:3, :3] = R; T[:3, 3] = o - R @ o
    def down(k): G[k] = T @ G[k]; [down(c) for c in b.j["nodes"][k].get("children", [])]
    down(i)
def twist(b, G, bone, child, bind, to):
    """turn a bone about its own length so that a direction known in the T-pose (blade, shield face) points as near `to` as it can"""
    i, c = b.names.index(bone), b.names.index(child); ax = G[c][:3, 3] - G[i][:3, 3]; ax /= np.linalg.norm(ax); v = (G[i] @ b.IBM[b.joints.index(i)])[:3, :3] @ np.asarray(bind, float); p, q = [x - ax * (x @ ax) for x in (v, np.asarray(to, float))]; spin(b, G, bone, ax, math.atan2(np.cross(p, q) @ ax, p @ q))
def cardpose(b, C):
    """the card's own stance: sword across the hips, shield arm up in front, head a little to her left"""
    G = b.globals_(b.locals_(C, "Sword_Idle", 0.)); G0 = b.globals_(b.rest); keep = [n for n in b.jn if n.startswith(("index", "middle", "ring", "pinky", "thumb"))]
    L = b.locals_(C, "Sword_Idle", 0.); R = [b.rest[i] if n in b.jn and n not in keep else L[i] for i, n in enumerate(b.names)]; G = b.globals_(R)
    aim(b, G, "upperarm_r", "lowerarm_r", (-.42, -1, -.10)); aim(b, G, "lowerarm_r", "hand_r", (.05, -.80, .62)); aim(b, G, "upperarm_l", "lowerarm_l", (.34, -1, -.10)); aim(b, G, "lowerarm_l", "hand_l", (-.10, .72, .62)); aim(b, G, "thigh_l", "calf_l", (.14, -1, .03)); aim(b, G, "thigh_r", "calf_r", (-.14, -1, .0))
    twist(b, G, "lowerarm_r", "hand_r", (0, 0, 1), (.70, .80, .25)); twist(b, G, "lowerarm_l", "hand_l", (0, 1, 0), (.55, -.05, .80)); [spin(b, G, f"{q}_0{k}_l", (G[b.names.index("hand_l")] @ b.IBM[b.jn.index("hand_l")])[:3, :3] @ [0, 0, 1], -1.25) for q in ("index", "middle", "ring", "pinky") for k in (1, 2, 3)]; spin(b, G, "Head", (0, 1, 0), .10)
    return np.stack([G[k] @ b.IBM[i] for i, k in enumerate(b.joints)])
POSES = [("Sword_Idle", .3), ("Sword_Attack", .42), ("Jog_Fwd_Loop", .30), ("Hit_Kneel", .55), ("Ult_DashStrike", .5), ("Defeat_Slump", .9)]
if __name__ == "__main__":
    OUT = sys.argv[1]; parts = sys.argv[2]; os.makedirs(OUT, exist_ok=True); s = build(parts); C = g.Clips(os.path.join(bt.BF, "../models/ubc_anims.glb")); sc = {}
    sc["names"] = np.array([p["name"] for p in s.P]); n = {}
    for i, p in enumerate(s.P): sc[f"F{i}"] = p["F"]; sc[f"m{i}"] = p["m"]; sc[f"bind|{i}"] = p["V"]; k = p["name"].replace("_rim", "").replace("_in", "").rsplit("_l", 1)[0].rsplit("_r", 1)[0]; n[k] = n.get(k, 0) + len(p["F"])
    Ms = {f"{c}@{u}": s.b.mats(C, c, u) for c, u in POSES}; Ms["card"] = cardpose(s.b, C)
    for k, M in Ms.items():
        for i, p in enumerate(s.P): sc[f"{k}|{i}"] = bt.skin(M, p["V"], p["J"], p["W"]).astype("f4")
    np.savez(os.path.join(OUT, "scene.npz"), **sc); tot = sum(n.values()); print("[blockout] triangles:", ", ".join(f"{k} {v}" for k, v in n.items())); print(f"[blockout] {tot} in all; without the body {tot - n['body']}; top of her head {max(p['V'][:, 1].max() for p in s.P if p['name'] == 'hair'):.2f} m")
