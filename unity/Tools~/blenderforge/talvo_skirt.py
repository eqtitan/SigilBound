# talvo_skirt.py - Talvo's new coat skirt, its own layer over the rebuilt trousers (talvo_coat.py first; L334).
# Two panels from the waist to just above the knee: open at the front (the coat's front edges, as on his card) and split at
# the centre back for his tail. Each panel is a closed shell: outer cloth, a lining 7 mm inside it, and strips closing the
# hem, the front edge and the vent edge, so no edge-on view looks through it. The panels hang straight from the hips (every
# ring holds the body below it) with clearance growing toward the hem for the legs. Weights: pelvis and spine_01 at the waist,
# each panel's own thigh taking a share toward the hem, so the hem is ready for gear-physics' cloth chain.
# Texture: its own tiles in atlas space the old coat skirt freed (rects in 1024 px of the albedo, scaled for the other maps):
#   cloth (seamless, the coat's own dark tone), hem band and front edge (the cloth with strong gold piping), lining (the
#   coat's tone, darker, sampled from the outer face). The normal map is flat there, the AO light, the glow black.
#   python talvo_skirt.py IN.glb OUT.glb MAPDIR_IN MAPDIR_OUT     (maps SB_Hero_talvo_HD_{albedo,ao,normal,glow})
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from talvo_coat import PANTS

TOPS, HEM = 1.00, 0.60          # m: top ring (tucked inside the body) and hem at the sides and back
CZ = 0.10                       # m: hip centre z (pelvis 0.108)
GAP, VENT = 44.0, 34.0          # degrees: front opening, back vent
ROUND = 0.10                    # m: the hem rises this much at each front corner
DTH = 2.5                       # degrees per column
REP_TH, REP_Y = 20.0, 0.20      # cloth tile repeat
THICK = 0.007                   # m: lining inside the outer face
NR = 13                         # rings
RECT = {"cloth": (305, 247, 104, 104), "hem": (364, 713, 80, 48), "edge": (364, 765, 80, 48), "lining": (602, 445, 64, 64), "pants": PANTS}
COAT = np.array([32.0, 28.0, 27.0]); GOLD = np.array([196.0, 156.0, 74.0]); GOLD_DK = np.array([104.0, 78.0, 40.0])


def body_points(h):
    """The hips and thighs the skirt hangs over, as dense section points (every 1 cm, where the triangles cross each
    height; the soup's vertices alone are too sparse): faces led by the pelvis, spine or leg bones within 0.32 m of the hip
    axis (the tail, which curls beside him, and the hands are not body)."""
    from talvo_coat import contour, PANTS
    jn = np.array(h.jnames); dom = jn[h.J[np.arange(len(h.V)), h.W.argmax(1)]][h.F[:, 0]]
    ok = np.array([d.startswith(("pelvis", "spine", "thigh", "calf")) for d in dom])
    P = np.concatenate([contour(h.V, h.F[ok], y) for y in np.arange(HEM - 0.08, TOPS + 0.03, 0.01)])
    return P[np.hypot(P[:, 0], P[:, 2] - CZ) < 0.32]


def ang(P): return np.degrees(np.arctan2(P[:, 2] - CZ, P[:, 0]))


def radial_body(B, y0, y1, th):
    m = (B[:, 1] >= y0) & (B[:, 1] <= y1); P = B[m]; a = ang(P); r = np.hypot(P[:, 0], P[:, 2] - CZ); out = np.full(len(th), np.nan)
    for k, t in enumerate(th):
        d = np.abs((a - t + 180) % 360 - 180) < 6
        if d.any(): out[k] = r[d].max()
    ok = ~np.isnan(out)
    if not ok.all(): out = np.interp(th, th[ok], out[ok])
    return out


def smooth(r, k=3):
    for _ in range(k): r[1:-1] = 0.25 * r[:-2] + 0.5 * r[1:-1] + 0.25 * r[2:]
    return r


def panel(B, a0, a1, front_at_end):
    """Ring grid P[k, c] for one panel from angle a0 to a1 (degrees); the front edge is at a1 if front_at_end else a0."""
    n = max(2, int(round((a1 - a0) / DTH))); th = np.linspace(a0, a1, n + 1)
    ys = np.linspace(TOPS, HEM, NR); R = np.zeros((NR, n + 1))
    for k, y in enumerate(ys):
        if k == 0: R[k] = radial_body(B, y - 0.02, y + 0.02, th) - 0.014; continue
        if k == 1: R[k] = radial_body(B, y - 0.015, y + 0.015, th) + 0.003; continue
        rb = radial_body(B, y - 0.10, y + 0.01, th)               # holds the body over the 10 cm below it (legs swing under)
        t = (TOPS - y) / (TOPS - HEM)
        side = np.abs(np.cos(np.radians(th)))                      # 1 at the hips' sides, where the hands hang
        R[k] = rb + 0.004 + 0.042 * t ** 1.5 * (1 - 0.85 * side ** 2)   # flare front and back, not into the hanging arms
    for k in range(NR): R[k] = smooth(R[k].copy(), 4)
    for k in range(2, NR): R[k] = np.maximum(R[k], R[k - 1])
    for c in range(R.shape[1]): R[2:, c] = smooth(R[1:, c].copy(), 2)[1:]
    P = np.zeros((NR, n + 1, 3)); rad = np.radians(th)
    e = (a1 - th) if front_at_end else (th - a0)                 # degrees from the front edge
    for k, y in enumerate(ys):
        yy = np.full(n + 1, y)
        if k == NR - 1: yy = yy + ROUND * np.clip(1 - e / 22.0, 0, 1) ** 2
        P[k, :, 0] = R[k] * np.cos(rad); P[k, :, 2] = CZ + R[k] * np.sin(rad); P[k, :, 1] = yy
    return P, th, ys, e


def tile_uv(name, u, v):
    x, y, w, h = RECT[name]; u = np.clip(u, 0.02, 0.98); v = np.clip(v, 0.02, 0.98)
    return np.c_[(x + u * w) / 1024.0, (y + v * h) / 1024.0]


def paint_tiles(md_in, md_out, pants_tone):
    rng = np.random.default_rng(7)
    def noise(n):
        k = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
        return np.real(np.fft.ifft2(np.fft.fft2(rng.normal(size=(n, n))) * (1 / (1 + (k * 900) ** 1.2))))   # periodic: tiles seamlessly
    n = 104
    cl = noise(n); cl = (cl - cl.mean()) / (cl.std() + 1e-9)
    folds = np.sin(np.linspace(0, 2 * np.pi * 3, n, endpoint=False))[None, :] * 0.6 + np.sin(np.linspace(0, 2 * np.pi * 5, n, endpoint=False) + 1)[None, :] * 0.3
    cloth = COAT[None, None, :] * (1 + 0.07 * cl[..., None] + 0.05 * folds[..., None])
    def band(w, h, vertical, flip=False):
        from PIL import Image as I_
        c = np.asarray(I_.fromarray(cloth.clip(0, 255).astype(np.uint8)).resize((w, h), I_.BILINEAR)).astype(float)
        ax = np.arange(w if vertical else h) / (w if vertical else h)   # 0 = the open edge after flip handling
        if vertical and flip: ax = ax[::-1]
        if not vertical: ax = ax[::-1]                                 # hem: v=1 is the hem edge
        def line(c0, wd): return np.exp(-((ax - c0) / wd) ** 2)
        g = np.maximum(line(0.12, 0.09), line(0.34, 0.05))            # edge piping and an inner line (wide enough to stay whole at battle size)
        dk = np.maximum(line(0.12, 0.14), line(0.34, 0.09)) * 0.5
        col = GOLD * (1 + 0.08 * rng.normal(size=ax.shape))[:, None]
        g3 = g[:, None]; d3 = dk[:, None]
        if vertical: g3, d3, col = g3[None, :, :], d3[None, :, :], col[None, :, :]
        else: g3, d3, col = g3[:, None, :], d3[:, None, :], col[:, None, :]
        c = c * (1 - d3) + GOLD_DK * d3
        return c * (1 - g3) + col * g3
    pn = noise(64); pn = (pn - pn.mean()) / (pn.std() + 1e-9)            # trousers: the old trousers' own tone, a soft weave, seamless
    pants = pants_tone[None, None, :] * (1 + 0.06 * pn[..., None] + 0.03 * np.sin(np.linspace(0, 2 * np.pi * 4, 64, endpoint=False))[None, :, None])
    tiles = {"cloth": cloth, "hem": band(80, 48, False), "edge": band(80, 48, True), "lining": np.ones((64, 64, 3)) * (COAT * 0.82), "pants": pants}
    for nm, ext, kind in (("albedo", "jpg", "alb"), ("ao", "jpg", "ao"), ("normal", "jpg", "nrm"), ("glow", "png", "glow")):
        p = f"{md_in}/SB_Hero_talvo_HD_{nm}.{ext}"; im = np.asarray(Image.open(p).convert("RGB")).copy(); S_ = im.shape[0] / 1024.0
        for t, (x, y, w, h) in RECT.items():
            X0, Y0, X1, Y1 = int(x * S_), int(y * S_), int(np.ceil((x + w) * S_)), int(np.ceil((y + h) * S_))
            if kind == "alb": src = np.asarray(Image.fromarray(tiles[t].clip(0, 255).astype(np.uint8)).resize((X1 - X0, Y1 - Y0), Image.BILINEAR))
            elif kind == "ao": src = np.full((Y1 - Y0, X1 - X0, 3), 205 if t != "lining" else 150, np.uint8)
            elif kind == "nrm": src = np.tile(np.array([128, 128, 255], np.uint8), (Y1 - Y0, X1 - X0, 1))
            else: src = np.zeros((Y1 - Y0, X1 - X0, 3), np.uint8)
            im[Y0:Y1, X0:X1] = src
        out = f"{md_out}/SB_Hero_talvo_HD_{nm}.{ext}"
        Image.fromarray(im).save(out, quality=95) if ext == "jpg" else Image.fromarray(im).save(out)


def main(src, dst, md_in, md_out):
    h = G.Hero(src); j, b = G.load(src); jl = {n: i for i, n in enumerate(h.jnames)}
    B = body_points(h)
    V, UVs, Js, Ws, Fs, Ns = [], [], [], [], [], []
    def weights(p, side):
        y = p[1]; t = np.clip((TOPS - 0.04 - y) / (TOPS - 0.04 - HEM), 0, 1); q = t * t * (3 - 2 * t)
        th_ = 0.38 * q; sp = 0.35 * (1 - q) ** 2; pe = 1 - th_ - sp
        return [jl["pelvis"], jl["spine_01"], jl["thigh_" + side], 0], [pe, sp, th_, 0]
    def add(p3, uv3, side, nrm_sign, ctr):
        n = np.cross(p3[1] - p3[0], p3[2] - p3[0]); ow = p3.mean(0) - ctr; ow[1] = 0
        if (n @ ow) * nrm_sign < 0: p3 = p3[[0, 2, 1]]; uv3 = uv3[[0, 2, 1]]
        for p, uv in zip(p3, uv3):
            V.append(p); UVs.append(uv); jj, ww = weights(p, side); Js.append(jj); Ws.append(ww)
        Fs.append([len(V) - 3, len(V) - 2, len(V) - 1])
    g, v_ = GAP / 2, VENT / 2
    panels = (("l", -90 + v_, 90 - g, True), ("r", 90 + g, 270 - v_, False))
    for side, a0, a1, fe in panels:
        P, th, ys, e = panel(B, a0, a1, fe); nc = P.shape[1] - 1
        dirn = np.stack([np.cos(np.radians(th)), np.zeros_like(th), np.sin(np.radians(th))], 1)
        Pi = P - dirn[None] * THICK                                      # the lining
        ctr = np.array([0, 0, CZ])
        # outer and lining quads
        for k in range(NR - 1):
            for c in range(nc):
                q = [(k, c), (k, c + 1), (k + 1, c + 1), (k + 1, c)]
                edge_col = (c == nc - 1) if fe else (c == 0)
                vent_col = (c == 0) if fe else (c == nc - 1)
                hem_row = k == NR - 2
                # tile coordinates per corner
                if edge_col:
                    uu = [((th[cc] - th[c]) / (th[c + 1] - th[c])) for _, cc in q]
                    if not fe: uu = [1 - x for x in uu]                  # piping on the open side for both panels
                    vv = [((TOPS - ys[kk]) % REP_Y) / REP_Y if not (kk == k + 1 and ((TOPS - ys[kk]) % REP_Y) < 1e-6) else 1.0 for kk, _ in q]
                    uv = tile_uv("edge", 1 - np.array(uu), np.array(vv))
                elif hem_row:
                    rep = int((th[c] - th[0]) // REP_TH); u0 = th[0] + rep * REP_TH
                    uu = [(th[cc] - u0) / REP_TH for _, cc in q]
                    vv = [0.0 if kk == k else 1.0 for kk, _ in q]
                    uv = tile_uv("hem", np.array(uu), np.array(vv))
                else:
                    rep = int((th[c] - th[0]) // REP_TH); u0 = th[0] + rep * REP_TH
                    uu = [(th[cc] - u0) / REP_TH for _, cc in q]
                    rv = int(((TOPS - ys[k]) + 1e-6) // REP_Y); v0 = rv * REP_Y
                    vv = [((TOPS - ys[kk]) - v0) / REP_Y for kk, _ in q]
                    uv = tile_uv("cloth", np.array(uu), np.array(vv))
                po = np.array([P[kk, cc] for kk, cc in q]); pi = np.array([Pi[kk, cc] for kk, cc in q])
                add(po[[0, 1, 2]], uv[[0, 1, 2]], side, 1, ctr); add(po[[0, 2, 3]], uv[[0, 2, 3]], side, 1, ctr)
                lu = tile_uv("lining", np.array([0.2, 0.8, 0.8, 0.2]), np.array([0.2, 0.2, 0.8, 0.8]))
                add(pi[[0, 1, 2]], lu[[0, 1, 2]], side, -1, ctr); add(pi[[0, 2, 3]], lu[[0, 2, 3]], side, -1, ctr)
        # closing strips: hem (outward = down), the two side edges (outward = along the ring), top (inside the body)
        lu = tile_uv("edge", np.array([0.05, 0.12, 0.12, 0.05]), np.array([0.2, 0.2, 0.8, 0.8]))
        def strip(a_, b_, c_, d_, out_dir):
            pts = np.array([a_, b_, c_, d_]); n = np.cross(pts[1] - pts[0], pts[2] - pts[0])
            if n @ out_dir < 0: pts = pts[[0, 3, 2, 1]]
            for tri in ([0, 1, 2], [0, 2, 3]):
                for p in pts[tri]: V.append(p); UVs.append(lu[0]); jj, ww = weights(p, side); Js.append(jj); Ws.append(ww)
                Fs.append([len(V) - 3, len(V) - 2, len(V) - 1])
        for c in range(nc):
            strip(P[-1, c], P[-1, c + 1], Pi[-1, c + 1], Pi[-1, c], np.array([0, -1, 0]))
            # the top: where the torso bends away from the tucked top (kneel, lean) the eye sees down between outer and lining
            strip(P[0, c], P[0, c + 1], Pi[0, c + 1], Pi[0, c], np.array([0, 1, 0]))
        for k in range(NR - 1):
            for c_, sgn in ((0, -1), (nc, 1)):
                tdir = np.array([-np.sin(np.radians(th[c_])), 0, np.cos(np.radians(th[c_]))]) * sgn
                strip(P[k, c_], P[k + 1, c_], Pi[k + 1, c_], Pi[k, c_], tdir)
    V = np.array(V); F = np.array(Fs)
    # smooth normals per position (outer and lining stay apart: they are 7 mm apart)
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    key = np.round(V / 1e-4).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    acc = np.zeros((inv.max() + 1, 3))
    for f in range(len(F)):
        for vi in F[f]: acc[inv[vi]] += fn[f]
    vn = acc[inv]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    # strips get flat normals (hard edge at the hem and front edge)
    V0, F0 = h.V, h.F
    V2 = np.r_[V0, V]; N2 = np.r_[h.N, vn]; UV2 = np.r_[h.UV, np.array(UVs)]; J2 = np.r_[h.J, np.array(Js)]; W2 = np.r_[h.W, np.array(Ws)]
    F2 = np.r_[F0, F + len(V0)]
    nb = G.set_geometry(j, b, V2, N2, np.clip(UV2, 0, 1), J2, W2, F2); G.save(dst, j, nb)
    np.save(dst + ".newfaces.npy", np.arange(len(F0), len(F2)))
    # the trousers' tone: the old trousers' texels just under the knee (the calf kept below the new trousers), gold left out
    A = np.asarray(Image.open(f"{md_in}/SB_Hero_talvo_HD_albedo.jpg").convert("RGB")).astype(float); jn_ = np.array(h.jnames)
    domv = jn_[h.J[np.arange(len(h.V)), h.W.argmax(1)]]; C_ = h.V[h.F].mean(1)
    cf = h.F[np.isin(domv[h.F], ["calf_l", "calf_r"]).all(1) & (C_[:, 1] > 0.45) & (C_[:, 1] < 0.53)]
    uv = h.UV[cf].reshape(-1, 2); px = A[np.clip((uv[:, 1] * A.shape[0]).astype(int), 0, A.shape[0] - 1), np.clip((uv[:, 0] * A.shape[1]).astype(int), 0, A.shape[1] - 1)]
    mx, mn = px.max(1), px.min(1); plain = (mx - mn) < 0.3 * np.maximum(mx, 1)
    pants_tone = np.median(px[plain], 0) if plain.sum() > 20 else COAT.astype(float)
    paint_tiles(md_in, md_out, pants_tone)
    print(f"[talvo_skirt] trousers tone {pants_tone.round(0)}; two panels, hem {HEM:.2f} m, front gap {GAP:.0f} deg, vent {VENT:.0f} deg: +{len(F)} faces, {len(V2)} vertices")


if __name__ == "__main__":
    main(*sys.argv[1:5])
