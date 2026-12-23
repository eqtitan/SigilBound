"""Hand-made armour: smooth plates given as formulas, sampled twice - coarse for the game mesh, once per texel for the maps (free, 2026-12-22).

A Plate is S(u, v) -> points, u along it and v across it, both 0..1, plus paint(t) -> height in metres and material weights.
The detailed version (bevels, grooves, engraving, rivets) is never a mesh: its surface S + height * normal is worked out at every
texel and written straight into the game mesh's own tangent space. Same result as baking a sculpt down, without cage or ray errors.
"""
import numpy as np, math
from scipy.interpolate import RectBivariateSpline
from scipy.ndimage import gaussian_filter
#        name: sRGB colour, metal, smoothness
MATERIAL = dict(steel=((150, 143, 133), .85, .62), dark=((84, 74, 66), .75, .50), gold=((204, 144, 58), .9, .60), leather=((58, 39, 29), .0, .30), quilt=((112, 66, 40), .0, .34), cloth=((34, 27, 25), .0, .16), bronze=((150, 92, 44), .8, .5))
ORDER = list(MATERIAL)
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)); bump = lambda x, c, w: np.exp(-((np.asarray(x, float) - c) / w) ** 2)
curve = lambda xs, ys: (lambda x: np.interp(x, xs, ys))
def smooth_curve(xs, ys):
    from scipy.interpolate import PchipInterpolator; f = PchipInterpolator(xs, ys, extrapolate=True); return lambda x: f(np.clip(x, xs[0], xs[-1]))

class Field:
    """radius of the body round an axis, smoothed: R(angle in degrees, t in metres along the axis)"""
    def __init__(s, rays, V, F, a, ax, e0, e1, t0, t1, nt=36, na=60, far=.35, full=True, st=1.4, sa=1.6, fill=None, sym=False):
        s.a, s.ax, s.e0, s.e1 = [np.asarray(x, float) for x in (a, ax, e0, e1)]; s.T = np.linspace(-180, 180, na + 1); s.t = np.linspace(t0, t1, nt); TT, tt = np.meshgrid(s.T, s.t)
        O = s.a + tt[..., None] * s.ax; d = rays(O.reshape(-1, 3), s.dir(TT).reshape(-1, 3), V, F, far).reshape(tt.shape)
        for i in range(nt):
            b = np.isnan(d[i])
            if b.all(): d[i] = d[i - 1] if i else (fill or .08)
            elif b.any(): d[i] = np.interp(s.T, s.T[~b], d[i][~b], period=360)
        if sym: m = np.concatenate([d[:, ::-1][:, :-1]], 1); d[:, :-1] = np.maximum(d[:, :-1], m)                # both halves of her alike
        q = gaussian_filter(d[:, :-1], (st, sa), mode=("nearest", "wrap")); need = np.maximum(d[:, :-1] - q, 0); q += gaussian_filter(need, (1.5, 1.5), mode=("nearest", "wrap")) * 1.5
        q = np.c_[q[:, -6:], q, q[:, :7]]; st_ = 360 / na; s.f = RectBivariateSpline(s.t, -180 + st_ * np.arange(-6, na + 7), q, kx=3, ky=3)
    def dir(s, T): T = np.radians(np.asarray(T, float)); return np.cos(T)[..., None] * s.e0 + np.sin(T)[..., None] * s.e1
    def R(s, T, t): T, t = np.broadcast_arrays(np.asarray(T, float), np.asarray(t, float)); return s.f.ev(np.clip(t, s.t[0], s.t[-1]), (T + 180) % 360 - 180)
    def at(s, T, t, r): T, t, r = np.broadcast_arrays(*[np.asarray(x, float) for x in (T, t, r)]); return s.a + t[..., None] * s.ax + r[..., None] * s.dir(T)

class Plate:
    N = 97
    def __init__(s, name, S, us, vs, w, paint, lips="", th=.005, lining=None, lip="gold", mirror=False, away=None, mid=False, dens=1., mesh=None, skip=None, deep=0, ridge=False):
        """us, vs: node positions (or counts); lips: edges with a turned-in rim, from t b l r; mid: half of a plate that crosses her middle (u = 0, or both ends, on x = 0); mesh: (uv, faces) instead of a grid"""
        s.name, s.S, s.w, s.paint, s.lips, s.th, s.lining, s.lip, s.mirror, s.mid, s.dens, s.mesh, s.skip, s.deep = name, S, w, paint, lips, th, lining, lip, mirror or mid, mid, dens, mesh, skip, deep; lin = lambda a: np.linspace(0, 1, a) if isinstance(a, int) else np.asarray(a, float); s.us, s.vs = lin(us), lin(vs)
        k = np.linspace(0, 1, s.N); U, V = np.meshgrid(k, k); s.P = np.asarray(S(U, V), float); s.k = k; e = 1e-3
        du = np.gradient(s.P, k, axis=1, edge_order=2); dv = np.gradient(s.P, k, axis=0, edge_order=2); n = np.cross(du, dv); n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12)
        s.flip = away is not None and float(((s.P - np.asarray(away, float)) * n).sum()) < 0; n = -n if s.flip else n
        if mid and not ridge: x = np.abs(s.P[..., 0]); n[..., 0] *= sm(-.004, .030, x)      # no crease where the halves meet
        if mid: n[:, 0, 0] = 0; n[:, -1, 0] = np.where(np.abs(s.P[:, -1, 0]) < 1e-4, 0, n[:, -1, 0]); n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12)
        s.n = n; s.sp = [RectBivariateSpline(k, k, s.P[..., c]) for c in range(3)]; s.sn = [RectBivariateSpline(k, k, n[..., c], kx=1, ky=1) for c in range(3)]
        ln = lambda a: np.linalg.norm(a, axis=-1); s.eu = np.concatenate([np.zeros((s.N, 1)), np.cumsum(ln(np.diff(s.P, axis=1)), 1)], 1); s.ev = np.concatenate([np.zeros((1, s.N)), np.cumsum(ln(np.diff(s.P, axis=0)), 0)], 0); s.W, s.Hh = float(np.percentile(s.eu[:, -1], 80)), float(np.percentile(s.ev[-1], 80))
        s.su, s.sv = RectBivariateSpline(k, k, s.eu, kx=1, ky=1), RectBivariateSpline(k, k, s.ev, kx=1, ky=1)
    def pts(s, U, V): return np.stack([f.ev(V, U) for f in s.sp], -1)
    def nrm(s, U, V): n = np.stack([f.ev(V, U) for f in s.sn], -1); return n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12)
    def grid(s): U, V = np.meshgrid(s.us, s.vs); return U, V
    def raster(s, w, h):
        """per texel: colour, metal, smoothness, tangent-space normal, height"""
        U, V = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h); one = np.ones_like(U); eu, ev = s.su.ev(V, U), s.sv.ev(V, U)
        t = dict(u=U, v=V, l=eu, r=s.su.ev(V, one) - eu, t=ev, b=s.sv.ev(one, U) - ev, P=s.pts(U, V)); H, M = s.paint(t); H = np.broadcast_to(H, U.shape).astype(float); tot = np.zeros_like(U); rgb = np.zeros(U.shape + (3,)); me = np.zeros_like(U); smo = np.zeros_like(U)
        left = np.ones_like(U)                                   # later materials lie over earlier ones
        for k, a in reversed(list(M.items())): a = np.clip(np.broadcast_to(np.asarray(a, float), U.shape), 0, 1) * left; left = left - a; c, m, g = MATERIAL[k]; rgb += a[..., None] * np.array(c); me += a * m; smo += a * g
        n = s.nrm(U, V); du, dv = np.gradient(t["P"], axis=1), np.gradient(t["P"], axis=0); a, b, c = [(p * q).sum(-1) for p, q in ((du, du), (du, dv), (dv, dv))]; k = np.maximum(a * c - b * b, 1e-20); hu, hv = np.gradient(H, axis=1), np.gradient(H, axis=0)
        hi = n - du * ((c * hu - b * hv) / k)[..., None] - dv * ((a * hv - b * hu) / k)[..., None]; hi /= np.maximum(np.linalg.norm(hi, axis=-1, keepdims=True), 1e-15)      # the smooth normal tilted by the slope of the detail
        lo = s.lown(U, V); Tn = np.gradient(t["P"], axis=1); Tn = Tn - lo * (Tn * lo).sum(-1, keepdims=True); Tn /= np.maximum(np.linalg.norm(Tn, axis=-1, keepdims=True), 1e-15); B = np.cross(lo, Tn); B = B * np.sign(-(B * np.gradient(t["P"], axis=0)).sum(-1, keepdims=True) + 1e-15)
        N = np.stack([(hi * Tn).sum(-1), (hi * B).sum(-1), np.maximum((hi * lo).sum(-1), .05)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True); return rgb, me, smo, N, H
    def lown(s, U, V):
        if s.mesh is not None: return s.nrm(U, V)
        g = s.nrm(*s.grid()); i = np.clip(np.searchsorted(s.vs, V, "right") - 1, 0, len(s.vs) - 2); j = np.clip(np.searchsorted(s.us, U, "right") - 1, 0, len(s.us) - 2); a = ((V - s.vs[i]) / (s.vs[i + 1] - s.vs[i]))[..., None]; b = ((U - s.us[j]) / (s.us[j + 1] - s.us[j]))[..., None]
        n = (g[i, j] * (1 - b) + g[i, j + 1] * b) * (1 - a) + (g[i + 1, j] * (1 - b) + g[i + 1, j + 1] * b) * a; return n / np.linalg.norm(n, axis=-1, keepdims=True)
    def build(s, rect, flats):
        """game mesh pieces: list of (V, F, N, uv). rect: x0, y0, x1, y1 of the patch in the atlas (0..1); flats: material -> small plain patch"""
        x0, y0, x1, y1 = rect; T = lambda U, V: np.stack([x0 + (x1 - x0) * U, y0 + (y1 - y0) * V], -1); out = []
        if s.mesh is not None: q, f = s.mesh; U, V = q[:, 0], q[:, 1]
        else:
            U, V = s.grid(); n, m = U.shape; U, V = U.ravel(), V.ravel(); f = []; p = s.pts(U, V)
            for i in range(n - 1):
                for j in range(m - 1):
                    a, b, c, d = i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j
                    if s.skip and s.skip((U[a] + U[c]) / 2, (V[a] + V[c]) / 2): continue
                    f += [[a, b, c], [a, c, d]] if np.linalg.norm(p[a] - p[c]) <= np.linalg.norm(p[b] - p[d]) else [[a, b, d], [b, c, d]]
            f = np.array(f)
        P, N = s.pts(U, V), s.nrm(U, V); f = f[:, ::-1] if s.flip and s.mesh is None else f; e = P[f]; f = f[:, ::-1] if s.mesh is not None and (np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]) * N[f[:, 0]]).sum() < 0 else f; e = P[f]; a = np.linalg.norm(np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]), axis=1); f = f[a > 1e-9]; out.append((P, f, N, T(U, V)))
        def plain(k, a, b): X0, Y0, X1, Y1 = flats[k]; return np.stack([X0 + (X1 - X0) * a, Y0 + (Y1 - Y0) * b], -1)
        for e in s.lips:
            k = s.us if e in "tb" else s.vs; c = np.full(len(k), dict(t=0., b=1., l=0., r=1.)[e]); u, v = (k, c) if e in "tb" else (c, k); p, n = s.pts(u, v), s.nrm(u, v); q = s.pts(*((u, np.clip(v + (.01 if e == "t" else -.01), 0, 1)) if e in "tb" else (np.clip(u + (.01 if e == "l" else -.01), 0, 1), v))); o = p - q; o -= n * (o * n).sum(-1, keepdims=True); o /= np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-9)
            L = len(k); VV = np.concatenate([p, p - n * s.th]); F = np.array([z for i in range(L - 1) for z in ([i, i + 1, L + i + 1], [i, L + i + 1, L + i])]); A = VV[F]; cn = np.cross(A[:, 1] - A[:, 0], A[:, 2] - A[:, 0]); F = F[:, ::-1] if (cn * o[F[:, 0] % L]).sum() < 0 else F; ok = np.linalg.norm(cn, axis=1) > 1e-10; out.append((VV, F[ok], np.concatenate([o, o]), plain(s.lip, np.concatenate([k, k]), np.repeat([.1, .9], L))))
        if s.lining:
            us, vs = s.us, (s.vs[::2] if len(s.vs) % 2 and len(s.vs) > 5 else s.vs)   # as fine as the edge, or daylight shows between lining and rim
            if s.deep: vs = s.vs[s.vs <= s.deep]
            U, V = [z.ravel() for z in np.meshgrid(us, vs)]; n, m = len(vs), len(us); F = np.array([z for i in range(n - 1) for j in range(m - 1) for z in ([i * m + j, i * m + j + 1, (i + 1) * m + j + 1], [i * m + j, (i + 1) * m + j + 1, (i + 1) * m + j])]); nn = s.nrm(U, V); out.append((s.pts(U, V) - nn * s.th, F if s.flip else F[:, ::-1], -nn, plain(s.lining, U, V)))
        return out

# ---------- detail, all in metres ----------
def band(d, w, h=.0022, e=.0016): return h * sm(0, e, d) * (1 - sm(w - e, w, d)) * (.72 + .28 * np.sin(np.pi * np.clip(d / w, 0, 1)))     # a raised rounded strip along an edge
def groove(d, w=.0016, h=.0014): return -h * np.exp(-(d / (w * .6)) ** 2)
def line(d, w=.003, h=.0014): return h * np.exp(-(np.abs(d) / (w * .55)) ** 4)
def trim(d, w, soft=.0006): return 1 - sm(w - soft, w + soft, d)
def studs(x, y, step, r, h=.0018): x = (x / step - np.floor(x / step) - .5) * step; q = 1 - (x * x + y * y) / (r * r); return h * np.sqrt(np.clip(q, 0, 1))
_tile = {}
def scroll(x, y, size):
    """engraved vine scroll, repeating every 2 sizes along x, |y| <= size / 2: 1 on the line, 0 beside it"""
    if not _tile:
        w, h = 512, 256; X, Y = np.meshgrid((np.arange(w) + .5) / w * 2, (np.arange(h) + .5) / h - .5); C = [np.c_[np.linspace(-.2, 2.2, 300), -.20 * np.cos(np.linspace(-.2, 2.2, 300) * np.pi)]]
        for c, sg in ((.5, 1), (1.5, -1)):
            for off in (-2, 0, 2): a = np.linspace(0, 3.6 * np.pi, 160); r = .30 * (1 - a / (4.1 * np.pi)); C.append(np.c_[c + off + r * np.cos(sg * a - sg * np.pi / 2), sg * .06 + r * np.sin(sg * a - sg * np.pi / 2)])
            for off in (-2, 0, 2): a = np.linspace(0, 1, 30); C.append(np.c_[c + off - .5 + .20 * a, sg * (-.24 + -.16 * np.sin(a * np.pi))])
        from scipy.spatial import cKDTree; d = cKDTree(np.concatenate(C)).query(np.c_[X.ravel(), Y.ravel()])[0].reshape(h, w); _tile["d"] = np.exp(-(d / .040) ** 2)
    from scipy.ndimage import map_coordinates; d = _tile["d"]; h, w = d.shape; return map_coordinates(d, [np.clip((y / size + .5) * h - .5, 0, h - 1), (x / size / 2 * w) % w], order=1, mode="grid-wrap") * (np.abs(y) < size / 2)
def pack(sizes, side):
    """shelf packing; sizes in pixels, returns top left corners or None"""
    x = y = row = 0; at = {}
    for k in sorted(sizes, key=lambda k: -sizes[k][1]):
        w, h = sizes[k]
        if x + w > side: x, y, row = 0, y + row, 0
        if y + h > side or w > side: return None
        at[k] = (x, y); x += w; row = max(row, h)
    return at
def apply_cut(P, path):
    """drop the faces cut_hidden.py never saw. Rims share a name: the second and later ones are kept there as name#index"""
    Z = np.load(path); seen = set()
    for i, p in enumerate(P):
        q = p["name"] if p["name"] not in seen else f"{p['name']}#{i}"; seen.add(p["name"])
        if q not in Z.files or len(Z[q]) != len(p["F"]): print(f"[cut] {q}: the kept list belongs to another shape, run cut_hidden.py again"); continue
        p["F"], p["m"] = p["F"][Z[q]], p["m"][Z[q]]
def close_small(P, full, share=.026, always=None):
    """put the smallest cut patches of the body back until its open edges are under share of all its edges (model_audit's rule 1 is 3%).
    full: the body's (faces, materials) before the cut. Run before under_plates, whose patches must stay out"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    b = next(p for p in P if p["name"] == "body"); F, m = full; q = np.unique(b["V"].round(5), axis=0, return_inverse=True)[1].ravel(); have = {tuple(f) for f in b["F"].tolist()}; keep = np.array([tuple(f) in have for f in F.tolist()])
    E = np.sort(q[F][:, [[0, 1], [1, 2], [2, 0]]], axis=2); eid = np.unique(E.reshape(-1, 2), axis=0, return_inverse=True)[1].reshape(-1, 3); ne = eid.max() + 1
    def opened(k): c = np.bincount(eid[k].ravel(), minlength=ne); return (c == 1).sum() / max(1, (c > 0).sum())
    d = np.flatnonzero(~keep); own = coo_matrix((np.ones(3 * len(d)), (np.repeat(np.arange(len(d)), 3), eid[d].ravel())), (len(d), ne)); n, lab = connected_components(own @ own.T); size = np.bincount(lab); start = opened(keep); back = 0
    if always is not None: a = ~keep & always(b["V"][F].mean(1)); keep |= a; back += int(a.sum()); share = max(share, 0)
    for c in np.argsort(size):
        if opened(keep) < share: break
        back += int((~keep[d[lab == c]]).sum()); keep[d[lab == c]] = True
    b["F"], b["m"] = F[keep], m[keep]; print(f"[close] body open edges {start:.1%} -> {opened(keep):.1%}, {back} hidden faces back")
def under_plates(P, rays, plates, margin=.045, far=.05, always=None):
    """drop the skin a rigid plate always covers. Skin bends and plates do not, so it comes through them when an arm reaches
    (Clemence's shoulder blade). Skin nearer than margin to anything uncovered stays: a plate can lift at its edge"""
    from scipy.spatial import cKDTree
    b = next(p for p in P if p["name"] == "body"); V, F = b["V"], b["F"]; T = V[F]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); c = T.mean(1); hit = np.zeros(len(F), bool)
    for q in P:
        if q["name"] in plates: hit |= rays(c - .006 * n, n, q["V"], q["F"], far + .006) < far
    drop = hit.copy(); drop[hit] = cKDTree(c[~hit]).query(c[hit])[0] > margin; drop &= ~always(c) if always is not None else True; b["F"], b["m"] = F[~drop], b["m"][~drop]; print(f"[plates] {int(drop.sum())} skin faces under {', '.join(plates)} dropped, {int(hit.sum())} covered")
