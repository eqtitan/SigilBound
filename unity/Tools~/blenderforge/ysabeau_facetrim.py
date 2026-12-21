"""Ysabeau, follow-up to ysabeau_bodyfit.py (L367, body pass 6): patches the GLB and its maps IN PLACE, once.
  python ysabeau_facetrim.py HERO.glb HERO_albedo.jpg HERO_ao.jpg [HERO_normal.jpg]

Wing vertices and wing texels are never touched (asserted). What it does, and why:
  - Face: every triangle of her face owned ONE texel of the atlas (0.6-1.6 px2 each), so the bilinear filter and the
    4x2 ETC blocks mixed in whatever chart lay next to it: the orange and ochre triangles at her mouth's corners, under
    her nose and by her eyes. The front of her head gets one real chart (10 texels per cm, front projection) in a free
    block of the atlas: skin from her own tones (a smooth fit to the old per-face colours, stray ones left out) and lips
    drawn to the mesh's lip line.
  - Crown: the root of one side lock came up THROUGH the hair cap as a small dark rectangle. Lock roots that lie within
    1.2 cm of the cap on her crown and break its surface by under 5 mm sit 4 mm under it now (locks that lie on the cap
    stay).
  - Gold: the trim's paint is antique gold (120, 98, 60). In the hero shader's gold rule (hue 39-63 deg, saturation and
    value over 0.5-0.65 of sqrt(linear albedo)) its value is 0.43, so the rule gives 0 and it shades as matte paint; the
    old (150, 122, 62) sat on the rule's edge and read bright yellow in the key light. Hem, bracer bands, buckles and cap
    rims. The sword's guard keeps its own texels."""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from scipy.ndimage import binary_dilation, distance_transform_edt, gaussian_filter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like

GOLD_NEW = np.array([120.0, 98.0, 60.0]); GOLD_LO = np.array([84.0, 68.0, 40.0])
LIP_UP = np.array([150.0, 84.0, 76.0]); LIP_LOW = np.array([168.0, 102.0, 92.0])
SC = 1000.0                                  # face chart: texels per metre
FX, FY0, FY1 = 0.097, 1.528, 1.767           # face chart: |x| and y range (rest pose)
RECT_LIT = (464, 552, 64, 72); RECT_DARK = (408, 720, 48, 88)   # the hair's two texel rects (ysabeau_bodyfit.py)


def ss(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def unit(a):
    a = np.asarray(a, float); return a / (np.linalg.norm(a, axis=-1, keepdims=True) + 1e-12)


def texels(V, UV, F, faces, w, h):
    yy, xx, pp, ff, _ = raster_pts(V, UV, F, faces, w, h, 0.0)
    _, first = np.unique(yy * w + xx, return_index=True)
    return yy[first], xx[first], pp[first], ff[first]


def hsv(a):
    a = np.asarray(a, float) / 255; mx = a.max(-1); mn = a.min(-1); d = mx - mn; r, g, b = a[..., 0], a[..., 1], a[..., 2]; dd = np.maximum(d, 1e-6)
    hh = np.where(mx == r, ((g - b) / dd) % 6, np.where(mx == g, (b - r) / dd + 2, (r - g) / dd + 4)) * 60
    return hh, d / np.maximum(mx, 1e-6), mx


def slit(x):     # the line her lips meet on (rest pose, from the mesh)
    return 1.5843 + 0.0027 * np.clip(np.abs(x) / 0.034, 0, 1.2) ** 2


def lips(x, y):
    """coverage of upper and lower lip at rest (x, y), drawn to the mesh's lip line"""
    ax = np.abs(x); e = 0.0012
    top = 1.5935 - 0.0065 * np.clip(ax / 0.034, 0, 1) ** 1.6 - 0.0014 * np.exp(-(x / 0.004) ** 2)
    bot = 1.5712 + 0.0130 * np.clip(ax / 0.027, 0, 1) ** 2.2
    s = slit(x)
    up = ss(-e, e, top - y) * ss(-e, e, y - (s - 0.0030)) * ss(0.0345, 0.0325, ax)
    low = ss(-e, e, y - bot) * ss(-e, e, (s - 0.0030) - y) * ss(0.0275, 0.0255, ax)
    return up, low


def main():
    glb, alb_p, ao_p = sys.argv[1:4]
    nm_p = sys.argv[4] if len(sys.argv) > 4 else alb_p.replace("_albedo", "_normal")
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_bodyfit"), "run ysabeau_bodyfit.py first"
    assert not ex.get("ysabeau_facetrim"), "this GLB already has this pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); nv0 = len(V)
    V0, UV0, F0 = V.copy(), UV.copy(), F.copy()
    lab = G.components(F, G.weld(V))
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    pick = lambda test: [c for c, (lo, hi, n) in comp.items() if test(lo, hi, n)]
    tor = pick(lambda lo, hi, n: n > 1000 and 1.50 < hi[1] < 1.53 and lo[1] < 1.0 and hi[0] < 0.3)
    head = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and lo[0] < -0.08 and 0.08 < hi[0] < 0.12)
    brc = pick(lambda lo, hi, n: min(abs(lo[0]), abs(hi[0])) > 0.40 and max(abs(lo[0]), abs(hi[0])) < 0.695 and lo[1] > 1.33 and hi[1] < 1.49 and lo[0] * hi[0] > 0)
    wings = pick(lambda lo, hi, n: hi[0] - lo[0] > 0.3 and hi[1] - lo[1] > 0.5 and hi[2] < 0)
    assert len(tor) == 1 and len(head) == 1 and len(brc) >= 4 and len(wings) >= 1, (tor, head, brc, wings)
    tor, head = tor[0], head[0]
    fnr = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn = unit(fnr); fc = V[F].mean(1)

    im = Image.open(alb_p); im.load(); AL = np.asarray(im.convert("RGB")).astype(float); H, W = AL.shape[:2]
    ia = Image.open(ao_p); ia.load(); AO = np.asarray(ia.convert("L")).astype(float); ah, aw = AO.shape; ka = W // aw
    A2 = AL.copy(); O2 = AO.copy(); ch = np.zeros((H, W), bool); cha = np.zeros((ah, aw), bool)
    uvp = UV[F] * [W, H]; e1 = uvp[:, 1] - uvp[:, 0]; e2 = uvp[:, 2] - uvp[:, 0]; uva = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) / 2

    # ---- every chart of the given GLB (and the 16 px swatch cells of the point-mapped parts): the atlas in use ----
    cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
    for t in uvp: dr.polygon([tuple(p) for p in t], fill=255, outline=255)
    used = np.asarray(cv) > 0
    # buckles and shoulder caps: one texel point per face, in the middle of a flat 16 px swatch cell, three cells in a row
    ptf = np.nonzero((np.abs(uvp[:, 1] - uvp[:, 0]).max(1) < 1e-6) & (np.abs(uvp[:, 2] - uvp[:, 0]).max(1) < 1e-6))[0]
    cand = {(int(round(uvp[f, 0, 0])) - 8, int(round(uvp[f, 0, 1])) - 8) for f in ptf}
    flat = lambda x0, y0: x0 >= 0 and y0 >= 0 and AL[y0 + 3:y0 + 13, x0 + 3:x0 + 13].reshape(-1, 3).std(0).max() < 6
    cells = sorted(c for c in cand if flat(*c) and ((c[0] + 16, c[1]) in cand or (c[0] - 16, c[1]) in cand))
    assert 2 <= len(cells) <= 3, cells
    for (x0, y0) in cells: used[y0:y0 + 16, x0:x0 + 16] = True
    wing_tex = np.zeros((H, W), bool)
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(np.isin(lab, wings))[0], W, H); wing_tex[wy, wx] = True

    # ================= gold: antique, under the shader's gold rule =================
    n_gold = 0
    for c in [tor] + list(brc):
        ty, tx, _, _ = texels(V, UV, F, np.nonzero(lab == c)[0], W, H); col = AL[ty, tx]; hh, sa, va = hsv(col)
        g = (hh > 35) & (hh < 54) & (sa > 0.38) & (va > 0.40) & (va < 0.78)
        if not g.any(): continue
        Y = col[g] @ [0.2126, 0.7152, 0.0722]; k = np.clip((Y / np.median(Y)) ** 0.5, 0.82, 1.12)
        A2[ty[g], tx[g]] = GOLD_NEW[None] * k[:, None]; ch[ty[g], tx[g]] = True; n_gold += int(g.sum())
    n_cell = 0
    for (x0, y0) in cells:
        hh, sa, va = hsv(np.median(AL[y0 + 4:y0 + 12, x0 + 4:x0 + 12].reshape(-1, 3), 0))
        if 33 < hh < 56 and sa > 0.35:
            A2[y0:y0 + 16, x0:x0 + 16] = GOLD_NEW if va > 0.5 else GOLD_LO; ch[y0:y0 + 16, x0:x0 + 16] = True; n_cell += 1
    assert n_gold > 200 and n_cell >= 1, (n_gold, n_cell)

    # ================= face: one real chart for the front of her head =================
    ff_ = np.nonzero((lab == head) & (fc[:, 2] > -0.012) & (fc[:, 1] > FY0 + 0.004) & (fc[:, 1] < FY1 - 0.004) & (np.abs(fc[:, 0]) < FX - 0.004) & (fn[:, 2] > -0.25))[0]
    assert len(ff_) > 150, len(ff_)
    bw, bh = int(2 * FX * SC) + 8, int((FY1 - FY0) * SC) + 8
    busy = binary_dilation(used, iterations=4); ii = np.pad(np.cumsum(np.cumsum(busy, 0), 1), ((1, 0), (1, 0)))
    free = np.argwhere(ii[bh:, bw:] - ii[:-bh, bw:] - ii[bh:, :-bw] + ii[:-bh, :-bw] == 0)
    free = free[(free[:, 0] % 8 == 0) & (free[:, 1] % 8 == 0)]
    assert len(free), "no free atlas block for the face chart"
    by, bx = map(int, free[0])
    assert not wing_tex[by:by + bh, bx:bx + bw].any()
    # old colour of every face of the head's front (bilinear at its chart's middle), the source of her skin tones
    def bil(T, px, py):
        x = px - 0.5; y = py - 0.5; x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); ax = (x - x0)[:, None]; ay = (y - y0)[:, None]
        g = lambda yy, xx: T[np.clip(yy, 0, H - 1), np.clip(xx, 0, W - 1)]
        return (g(y0, x0) * (1 - ax) + g(y0, x0 + 1) * ax) * (1 - ay) + (g(y0 + 1, x0) * (1 - ax) + g(y0 + 1, x0 + 1) * ax) * ay
    src = np.nonzero((lab == head) & (fc[:, 2] > -0.03) & (fc[:, 1] > FY0 - 0.02) & (fc[:, 1] < FY1 + 0.02))[0]
    sc_ = bil(AL, uvp[src].mean(1)[:, 0], uvp[src].mean(1)[:, 1]); sp = fc[src][:, :2]; sa_ = np.linalg.norm(fnr[src], axis=1) / 2
    up_, low_ = lips(sp[:, 0], sp[:, 1]); keep = (up_ + low_) < 0.2                    # the old lip paint is not skin
    hh, sat, val = hsv(sc_); keep &= (hh < 40) & (val > 0.55)
    tree = cKDTree(sp)
    def field(q, sig, keep):
        d, i = tree.query(q, k=min(40, len(sp))); w = np.exp(-0.5 * (d / sig) ** 2) * sa_[i] * keep[i]
        return (w[..., None] * sc_[i]).sum(1) / np.maximum(w.sum(1), 1e-12)[:, None]
    for _ in range(2):                                                                 # leave out the stray faces, twice
        r = np.abs(sc_ - field(sp, 0.02, keep)).max(1); keep &= r < max(14.0, 2.5 * float(np.median(r[keep])))
    gy, gx = np.mgrid[0:bh, 0:bw]; qx = (gx + 0.5 - 4) / SC - FX; qy = FY1 - (gy + 0.5 - 4) / SC
    skin = field(np.c_[qx.ravel(), qy.ravel()], 0.014, keep).reshape(bh, bw, 3)
    skin = np.stack([gaussian_filter(skin[..., k], 3.0) for k in range(3)], -1)
    up_, low_ = lips(qx, qy)
    tex = skin * (1 - 0.9 * up_[..., None]) + LIP_UP * 0.9 * up_[..., None]
    tex = tex * (1 - 0.8 * low_[..., None]) + LIP_LOW * 0.8 * low_[..., None]
    A2[by:by + bh, bx:bx + bw] = tex; ch[by:by + bh, bx:bx + bw] = True
    ao_face = float(np.median(AO[np.clip((uvp[ff_].mean(1)[:, 1] / ka).astype(int), 0, ah - 1), np.clip((uvp[ff_].mean(1)[:, 0] / ka).astype(int), 0, aw - 1)]))
    ay0, ay1, ax0, ax1 = by // ka, -(-(by + bh) // ka), bx // ka, -(-(bx + bw) // ka)
    O2[ay0:ay1, ax0:ax1] = ao_face; cha[ay0:ay1, ax0:ax1] = True
    if os.path.exists(nm_p):
        nm = Image.open(nm_p); nm.load(); kx = nm.size[0] / W
        nm.paste((128, 128, 255), (int(bx * kx), int(by * kx), int((bx + bw) * kx) + 1, int((by + bh) * kx) + 1))
        nm.save(nm_p, quality="keep", subsampling="keep", optimize=True)
    # the faces move to the chart: each vertex once (the projection is the same for every face that shares it)
    old = np.unique(F[ff_]); new = np.arange(len(V), len(V) + len(old)); mp = dict(zip(old, new))
    V = np.vstack([V, V[old]]); N = np.vstack([N, N[old]]); UV = np.vstack([UV, UV[old]]); J = np.vstack([J, J[old]]); Wt = np.vstack([Wt, Wt[old]])
    F[ff_] = np.vectorize(mp.get)(F[ff_])
    px = bx + 4 + np.clip((V[new, 0] + FX) * SC, 0.5, 2 * FX * SC - 0.5); py = by + 4 + np.clip((FY1 - V[new, 1]) * SC, 0.5, (FY1 - FY0) * SC - 0.5)
    UV[new] = np.c_[px / W, py / H]

    # ================= crown: lock roots that come up through the hair cap go under it =================
    uvc = uvp.mean(1); inr = lambda r: (uvc[:, 0] >= r[0]) & (uvc[:, 0] < r[0] + r[2]) & (uvc[:, 1] >= r[1]) & (uvc[:, 1] < r[1] + r[3])
    hairc = [c for c in np.unique(lab[inr(RECT_LIT) | inr(RECT_DARK)]) if c != head]
    cap = max(hairc, key=lambda c: (comp[c][1][0] - comp[c][0][0]) * (comp[c][1][1] > 1.78))
    cf = np.nonzero(lab == cap)[0]; bc = np.array([[a, b_, 4 - a - b_] for a in range(5) for b_ in range(5 - a)]) / 4.0
    cp = np.einsum("sk,fkd->fsd", bc, V[F[cf]]).reshape(-1, 3); cn = np.repeat(fn[cf], len(bc), axis=0); ct = cKDTree(cp)
    moved = []
    for c in hairc:
        if c == cap: continue
        vs = np.unique(F[lab == c]); vs = vs[V[vs, 1] > 1.69]
        if not len(vs): continue
        d, i = ct.query(V[vs]); s = ((V[vs] - cp[i]) * cn[i]).sum(1); near = d < 0.012
        if near.sum() < 3 or s[near].max() > 0.005: continue                           # a lock that lies ON the cap (5 mm proud or more) is a styled layer and stays
        w = ss(1.69, 1.71, V[vs, 1]) * near * (s > -0.004)
        V[vs] -= cn[i] * ((s + 0.004) * w)[:, None]; moved.append((int(c), int((w > 0).sum()), round(float(s[near].max()) * 1000, 1)))

    # ---- gutters, save the maps ----
    known = used.copy(); known[by + 2:by + bh - 2, bx + 2:bx + bw - 2] = True
    gi = distance_transform_edt(~known, return_distances=False, return_indices=True)
    gm = (~known) & binary_dilation(ch & known, iterations=6) & ~binary_dilation(wing_tex, iterations=2); A2[gm] = A2[gi[0][gm], gi[1][gm]]; ch_all = ch | gm
    assert not (ch_all & wing_tex).any(), "a wing texel would change"
    save_like(im, A2, ch_all, alb_p)
    ia.paste(Image.fromarray(np.clip(O2, 0, 255).astype(np.uint8)).convert(ia.mode), (0, 0), Image.fromarray((cha * 255).astype(np.uint8)))
    ia.save(ao_p, quality="keep", subsampling="keep", optimize=True)
    x1 = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1 - AL.astype(int)).max(-1)
    print(f"[facetrim] albedo: {int(ch_all.sum())} texels changed; largest change outside them and their JPEG blocks {int(df[~binary_dilation(ch_all, iterations=16)].max())}; largest change on a wing texel {int(df[wing_tex].max())}")

    # ---- the wings, and everything else this pass does not own, are as they were ----
    wv = np.unique(F0[np.isin(lab, wings)])
    assert np.array_equal(V[wv], V0[wv]) and np.array_equal(UV[wv], UV0[wv]) and np.array_equal(F[np.isin(lab, wings)], F0[np.isin(lab, wings)])
    oth = np.setdiff1d(np.arange(len(F)), ff_); assert np.array_equal(F[oth], F0[oth]) and np.array_equal(UV[:nv0], UV0)
    hv = np.unique(F0[np.isin(lab, hairc)]); rest = np.setdiff1d(np.arange(nv0), hv); assert np.array_equal(V[rest], V0[rest])
    print(f"[facetrim] face chart {bw}x{bh} at ({bx}, {by}): {len(ff_)} faces, {len(old)} vertices added, skin from {int(keep.sum())} of {len(src)} old face colours; "
          f"gold: {n_gold} painted texels and {n_cell} swatch cells; lock roots put under the cap (component, vertices, mm it stood out): {moved}; triangles {len(F)}")
    j.setdefault("asset", {}).setdefault("extras", {})["ysabeau_facetrim"] = 1
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
