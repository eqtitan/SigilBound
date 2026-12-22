"""Bastian's upper arms ended in an open sleeve-like rim above the elbow, with a slotted loose strip on the outside and the forearm's square
teeth standing in the gap (run 50811989857). No triangle is added: both pieces are laid on one smooth arm surface that runs from the
whole upper arm (x = A) to the whole forearm (x = B); the forearm's top is drawn up underneath as a backing, so no slot looks into
the arm; both take the same bone weights and the surface's own normals.

The band is then painted by position on the arm, so the two layers and every loose scrap carry the same colour where they meet: stone from
the clean stone below the elbow, skin as a soft run between the colours above and below.

    (then node ../models/zero-normals.mjs --fix HERO.glb: two flattened points had cancelling directions)
    py bastian_arms.py HERO.glb [ALBEDO.jpg AO.jpg [NORMAL.jpg]]      in place; run once
"""
import sys, numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import glb_io as G
A, B, T = .215, .405, 72; C = np.array([1.437, -.080]); glb = sys.argv[1]
h = G.Hero(glb); V, F, N = h.V.astype(float).copy(), h.F, h.N.astype(float).copy(); J, W = h.J.copy(), h.W.astype(float).copy(); n = h.jnames
key = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel(); K = key[F]
cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[K[:, 0], K[:, 1]], np.r_[K[:, 1], K[:, 2]])), (key.max() + 1,) * 2), False)[1][K[:, 0]]
ss = lambda q: (lambda t: t * t * (3 - 2 * t))(np.clip(q, 0, 1)); th = (np.arange(T) + .5) / T * 2 * np.pi - np.pi
body = cc == max((i for i in np.unique(cc) if V[F[cc == i]][..., 0].min() < -.3 and V[F[cc == i]][..., 0].max() > .3), key=lambda i: (cc == i).sum())
def ring(P, f, x):                                                                         # outermost radius at every angle in the slice x
    out = np.zeros(T); t = P[f]; t = t[(t[..., 0].min(1) < x) & (t[..., 0].max(1) > x)]
    for q in t:
        p = [q[i][1:] + (q[k][1:] - q[i][1:]) * (x - q[i][0]) / (q[k][0] - q[i][0]) for i, k in ((0, 1), (1, 2), (2, 0)) if (q[i][0] - x) * (q[k][0] - x) < 0]
        if len(p) < 2: continue
        s = np.linspace(0, 1, 40)[:, None]; e = p[0] * (1 - s) + p[1] * s - C; r = np.hypot(*e.T); a = ((np.arctan2(e[:, 0], e[:, 1]) + np.pi) / (2 * np.pi) * T).astype(int) % T; np.maximum.at(out, a, r)
    z = out == 0; i = np.arange(T); out[z] = np.interp(i[z], i[~z], out[~z], period=T); return gaussian_filter1d(out, 2.2, mode="wrap")
for sx, sd in ((1, "l"), (-1, "r")):
    P = V * [sx, 1, 1]; ctr = P[F].mean(1); arm = cc == np.bincount(cc[ctr[:, 0] > .5]).argmax()
    ra = np.mean([ring(P, F[body], x) for x in (A - .006, A, A + .006)], 0); rb = np.mean([ring(P, F[arm], x) for x in (B - .004, B, B + .006)], 0)
    def R(x, a):                                                                           # the shared surface: a straight blend with a little muscle in the middle
        i = (a + np.pi) / (2 * np.pi) * T - .5; g = lambda r: np.interp(i, np.arange(-1, T + 1), np.r_[r[-1], r, r[0]]); q = ss((x - A) / (B - A)); return g(ra) * (1 - q) + g(rb) * q + .004 * np.sin(np.pi * np.clip((x - A) / (B - A), 0, 1))
    def nrm(x, a):
        e = 1e-3; d = lambda x, a: np.c_[x, C[0] + R(x, a) * np.sin(a), C[1] + R(x, a) * np.cos(a)]; m = np.cross(d(x, a + e) - d(x, a - e), d(x + e, a) - d(x - e, a)); m *= np.sign((m[:, 1:] * np.c_[np.sin(a), np.cos(a)]).sum(1))[:, None]; return m / np.linalg.norm(m, axis=1)[:, None]
    e = np.sort(np.concatenate([K[arm][:, [0, 1]], K[arm][:, [1, 2]], K[arm][:, [2, 0]]]), 1); ue, ce = np.unique(e, axis=0, return_counts=True); rim = np.zeros(key.max() + 1, bool); rim[ue[ce == 1].ravel()] = True    # the forearm's open edge, teeth and slots
    vb = np.unique(F[body & (ctr[:, 0] > A - .03)]); vb = vb[P[vb, 0] > A]; va = np.unique(F[arm]); va = va[P[va, 0] < B]
    pol = lambda v: (P[v, 0], np.arctan2(P[v, 1] - C[0], P[v, 2] - C[1]), np.hypot(P[v, 1] - C[0], P[v, 2] - C[1]))
    wf = lambda x: ss((x - .40) / .08)                                                    # filled in below from the forearm's own weights
    x, a, r = pol(vb); lim = R(x, a); inner = r < lim * .62; k = ss((x - A) / .035)
    new = np.where(inner, np.minimum(r, lim * .55), lim); r2 = r * (1 - k) + new * k; print(sd, "sleeve points", len(vb), "inner lining", inner.sum(), "moved up to %.0f mm" % (np.abs(r2 - r).max() * 1000))
    V[vb] = np.c_[x, C[0] + r2 * np.sin(a), C[1] + r2 * np.cos(a)] * [sx, 1, 1]; o = ~inner & (k > .2); N[vb[o]] = nrm(x[o], a[o]) * [sx, 1, 1]
    x, a, r = pol(va); lo = x.min(); q = (x - lo) / (B - lo); x2 = np.where(rim[key[va]], A + .055, B - (B - (A + .055)) * (1 - q)); inn = r < R(x, a) * .5; r2 = np.where(inn, r, R(x2, a) - .0035 * ss((B - x2) / .012)); print(sd, "forearm points", len(va), "drawn up to x = %.3f" % x2.min())
    x2 = np.where(inn, x, x2); V[va] = np.c_[x2, C[0] + r2 * np.sin(a), C[1] + r2 * np.cos(a)] * [sx, 1, 1]; N[va[~inn]] = nrm(x2[~inn], a[~inn]) * [sx, 1, 1]
    ua, la = n.index("upperarm_" + sd), n.index("lowerarm_" + sd); far = np.unique(F[arm]); far = far[(P[far, 0] > B) & (P[far, 0] < B + .08)]
    share = ((J[far] == la) * W[far]).sum(1); print(sd, "forearm bone share just past the joint:", np.percentile(share[P[far, 0] < B + .015], [0, 50, 100]).round(2)); s0 = np.median(share[P[far, 0] < B + .015])
    for vs in (vb, va):                                                                   # one share by distance along the arm, so the two layers bend together
        x = V[vs, 0] * sx; w = s0 * ss((x - .30) / (B - .30)); old = W[vs].copy(); oj = J[vs].copy()
        for i, v in enumerate(vs):
            t = ss((x[i] - A) / .05); rest = [(oj[i, k], old[i, k] * (1 - t)) for k in range(4) if old[i, k] > 0]; d = {}
            for b_, q_ in rest + [(ua, t * (1 - w[i])), (la, t * w[i])]: d[b_] = d.get(b_, 0) + q_
            d = sorted(d.items(), key=lambda e: -e[1])[:4]; s_ = sum(e[1] for e in d); J[v] = 0; W[v] = 0
            for k, (b_, q_) in enumerate(d): J[v, k] = b_; W[v, k] = q_ / s_
j, b = G.load(glb); b = bytearray(b); at = j["meshes"][0]["primitives"][0]["attributes"]
for k, X in (("POSITION", V), ("NORMAL", N), ("JOINTS_0", J), ("WEIGHTS_0", W)): G.write_acc(b, j, at[k], X)
G.save(glb, j, b)

if len(sys.argv) > 3:
    from PIL import Image
    from scipy.ndimage import gaussian_filter
    U = h.UV; maps = [np.asarray(Image.open(p).convert("RGB")).astype(float).copy() for p in sys.argv[2:]]; alb = maps[0]; Hh, Ww = alb.shape[:2]
    def texels(f, pad=0.):                                                                 # texels of triangle f with their place on the arm
        q = U[F[f]] * [Ww, Hh] - .5; lo = np.floor(q.min(0) - pad).astype(int).clip(0); hi = np.ceil(q.max(0) + pad).astype(int) + 1; X, Y = np.meshgrid(np.arange(lo[0], min(hi[0], Ww)), np.arange(lo[1], min(hi[1], Hh)))
        M = np.c_[q[1] - q[0], q[2] - q[0]]; d = np.linalg.det(M)
        if abs(d) < 1e-6 or not X.size: return None
        w = np.linalg.solve(M, np.stack([X.ravel() - q[0, 0], Y.ravel() - q[0, 1]])); b = np.c_[1 - w.sum(0), w.T]; tol = pad * np.abs(np.linalg.norm(np.roll(q, -1, 0) - np.roll(q, -2, 0), axis=1) / d)
        ok = (b > -tol - 1e-6).all(1); return Y.ravel()[ok], X.ravel()[ok], b[ok] @ V[F[f]], b[ok]
    used = np.zeros((Hh, Ww), bool); NX, NA = 150, 360                                      # what other parts of him use stays as it is
    for sx, sd in ((1, "l"), (-1, "r")):
        P = V * [sx, 1, 1]; c = P[F].mean(1); arm = cc == np.bincount(cc[c[:, 0] > .5]).argmax(); band = (arm | body) & (P[F][..., 0].max(1) > A - .02) & (P[F][..., 0].min(1) < B + .03) & (np.hypot(c[:, 1] - C[0], c[:, 2] - C[1]) < .14)
        src = np.zeros((NX, NA, 3)); wt = np.zeros((NX, NA)); x0, x1 = .15, .60               # the arm rolled out: colour by distance and angle, outermost surface only
        for f in np.where((arm | body) & (P[F][..., 0].max(1) > x0) & (P[F][..., 0].min(1) < x1) & (np.hypot(c[:, 1] - C[0], c[:, 2] - C[1]) < .14))[0]:
            t = texels(f)
            if t is None: continue
            p = t[2] * [sx, 1, 1]; i = ((p[:, 0] - x0) / (x1 - x0) * NX).astype(int); a = ((np.arctan2(p[:, 1] - C[0], p[:, 2] - C[1]) + np.pi) / (2 * np.pi) * NA).astype(int) % NA; r = np.hypot(p[:, 1] - C[0], p[:, 2] - C[1]); ok = (i >= 0) & (i < NX) & (r > .03)
            np.add.at(src, (i[ok], a[ok]), alb[t[0][ok], t[1][ok]]); np.add.at(wt, (i[ok], a[ok]), 1)
        g = lambda z, s_: gaussian_filter(z, (s_, s_ * 1.3) + (0,) * (z.ndim - 2), mode=("nearest", "wrap") + ("nearest",) * (z.ndim - 2)); col = lambda x: int((x - x0) / (x1 - x0) * NX)
        full = g(src, .8) / np.maximum(g(wt, .8), 1e-6)[..., None]; low = g(src, 6) / np.maximum(g(wt, 6), 1e-6)[..., None]; full = np.where(g(wt, .8)[..., None] > .02, full, low)
        top, bot = low[col(A - .01)], low[col(B + .035)]; xs = x0 + (np.arange(NX) + .5) / NX * (x1 - x0); k = ss((xs - A) / (B + .035 - A))[:, None, None]; base = top[None] * (1 - k) + bot[None] * k; stone = sd == "r"
        pick_ = np.array([col(B + .035 + abs((x - (B + .035) + .11) % .22 - .11)) for x in xs]) if stone else np.array([col(A - .06 + abs((x - A + .05) % .1 - .05)) for x in xs])
        det = full[pick_.clip(0, NX - 1)] - low[pick_.clip(0, NX - 1)]; new = base + det * (1 if stone else .5); mix = lambda x: ss((x - (A - .01)) / .02) * (1 - ss((x - B - .005) / .025))
        for f in np.where(band)[0]:
            t = texels(f, 1.5)
            if t is None: continue
            p = t[2] * [sx, 1, 1]; i = ((p[:, 0] - x0) / (x1 - x0) * NX).astype(int).clip(0, NX - 1); a = ((np.arctan2(p[:, 1] - C[0], p[:, 2] - C[1]) + np.pi) / (2 * np.pi) * NA).astype(int) % NA; m = mix(p[:, 0])[:, None]; y, x = t[0], t[1]
            fresh = ~used[y, x]; y, x, i, a, m = y[fresh], x[fresh], i[fresh], a[fresh], m[fresh]; inside = (t[3][fresh] > -1e-6).all(1); used[y[inside], x[inside]] = True
            alb[y, x] = alb[y, x] * (1 - m) + new[i, a] * m
            for e, flat in zip(maps[1:], ([238, 238, 238], [128, 128, 255])):
                sy, sx_ = e.shape[0] / Hh, e.shape[1] / Ww; yy, xx = (y * sy).astype(int), (x * sx_).astype(int); e[yy, xx] = e[yy, xx] * (1 - m) + np.array(flat) * m
        print(sd, "band repainted:", band.sum(), "triangles; colour above", top.mean(0).round(), "below", bot.mean(0).round())
    for p, e, q in zip(sys.argv[2:], maps, (82, 85, 88)): Image.fromarray(e.round().clip(0, 255).astype(np.uint8)).save(p, quality=q, subsampling=0, comment=b"sb-tex-v1")
