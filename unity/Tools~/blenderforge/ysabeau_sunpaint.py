"""Ysabeau body pass 14 (after ysabeau_faceclear.py): paint that keeps its colour family in full sun.

Real build 50807400699: the sun (2.1, warm) multiplies sRGB paint by about (1.76, 1.50, 1.19) where a surface faces it. The
jerkin's mid orange-brown (94, 62, 41) came out flat orange (165, 93, 49), with lilac stitch scribbles down the spine and a
pale line at the waist; the hair came out sandy; the hands near-white. Lesson L459's rule (darker, less saturated than the
card, because game light adds both back) is applied to what changes family, and to nothing else:
  1. leather of the jerkin (front, sides, back, belt) and the bracers: saturation x SAT, value x VAL above a knee (dark creases
     keep their depth, so shade and the hero page do not go muddy), hue a little toward red;
  2. the jerkin's back and sides above the belt are repainted from that base: everything that is not teal becomes leather
     (scribbles and pale specks go), a fifth of the fine grain stays, and quiet depth is painted in: a spine seam, two side-back
     seams, soft shade toward the sides, under the hair and down to the belt; the pale line on the belt's back goes;
     the normal map and AO there are eased toward flat so the scribbles are not left in relief;
  3. hair: saturation x 0.90, value x 0.86;
  4. hands: the flat skin tone x HAND, so sunlit hands sit with the face.
Texels only: no vertex, UV or weight changes; wing texels are asserted untouched.

usage: python ysabeau_sunpaint.py HERO.glb albedo ao normal"""
import sys, os, colorsys, numpy as np
from PIL import Image
from scipy import ndimage
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import texels, hsv

SAT, VAL, HUE = 0.70, 0.76, -3.0
HAIR_SAT, HAIR_VAL = 0.90, 0.86
HAND = np.array([0.88, 0.82, 0.80])
LEDGE = 0.62
CAP = (56, 39, 23)                          # the shoulder caps' and strap's flat leather swatch
SUN = np.array([1.76, 1.50, 1.19])          # sunlit / painted, measured on the jerkin back in build 50807400699
BELT_LO, BELT_TOP, TOP = 1.115, 1.27, 1.50
FACE = (0.0, 0.755, 0.165, 0.97)
sm = lambda t: (lambda c: c * c * (3 - 2 * c))(np.clip(t, 0, 1))


def regrade(c, sat, val, hue=0.0, knee=None):
    hh, s, v = hsv(c); k = np.ones_like(v) if knee is None else sm((v - knee[0]) / (knee[1] - knee[0]))
    hh = (hh + hue) % 360; s = s * sat; v = v * (1 - (1 - val) * k)
    return np.array([colorsys.hsv_to_rgb(a / 360, b_, c_) for a, b_, c_ in zip(hh, s, v)]).reshape(-1, 3) * 255


def main():
    glb, p_alb, p_ao, p_nrm = sys.argv[1:5]
    j, b = G.load(glb); h = G.Hero(glb); ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_faceclear"), "run ysabeau_faceclear.py first"
    assert not ex.get("ysabeau_sunpaint"), "this GLB already has this pass"
    V = h.V.astype(float); F = h.F; UV = h.UV.astype(float); jn = list(h.jnames)
    dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))]); fd = dom[F[:, 0]]
    isb = lambda *p: np.array([x.startswith(p) for x in fd])
    wingf = np.array([d.startswith(("sb_3", "sb_7")) for d in dom])[F].any(1)
    lab = G.components(F, G.weld(V)); comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    tun = [c for c, (l, m, n) in comp.items() if n > 1200 and l[1] < 1.05 and m[1] > 1.5 and m[0] - l[0] < 0.5]; assert len(tun) == 1
    uvp = UV[F] * 1024; point = (uvp.max(1) - uvp.min(1)).max(1) < 1e-6; uvc = UV[F].mean(1)
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
    im = Image.open(p_alb); alb = np.asarray(im.convert("RGB")).astype(float); new = alb.copy(); ch = np.zeros(alb.shape[:2], bool)
    lum = lambda c: c @ np.array([0.30, 0.59, 0.11]); rep = []

    # 1 + 2: the jerkin
    faces = np.nonzero((lab == tun[0]) & ~point)[0]
    yy, xx, pp, ff = texels(V, UV, F, faces, 1024, 1024); src = alb[yy, xx]
    hh, ss_, vv = hsv(src); leather = (hh > 6) & (hh < 46) & (vv < 0.56) & (ss_ > 0.25); teal = (hh > 120) & (hh < 215) & (ss_ > 0.2)
    col = src.copy(); col[leather] = regrade(src[leather], SAT, VAL, HUE, (0.12, 0.30))
    rear = fn[ff, 2] < 0.15
    back = rear & ~teal & (pp[:, 1] > BELT_TOP) & (pp[:, 1] < TOP + 0.03); bl = back & leather
    base = np.median(col[bl], axis=0)
    canvas = np.zeros_like(alb); wgt = np.zeros(alb.shape[:2]); canvas[yy[bl], xx[bl]] = col[bl]; wgt[yy[bl], xx[bl]] = 1
    blur = ndimage.gaussian_filter(canvas, (2.5, 2.5, 0)) / np.maximum(ndimage.gaussian_filter(wgt, 2.5), 1e-6)[..., None]
    grain = col[back] - blur[yy[back], xx[back]]; out = ~leather[back] | (np.abs(col[back] - base).max(1) > 26); grain[out] = 0
    x, y = pp[back, 0], pp[back, 1]; rr = sm((-fn[ff[back], 2] - 0.1) / 0.4)
    m = 1 - 0.16 * sm(np.abs(x) / 0.15) ** 2 - 0.10 * sm((y - 1.40) / 0.10) - 0.12 * sm((BELT_TOP + 0.07 - y) / 0.07)
    m -= rr * (0.24 * np.exp(-(x / 0.0035) ** 2) + 0.13 * np.exp(-((np.abs(x) - 0.078) / 0.003) ** 2))
    m += rr * 0.05 * (np.exp(-((x - 0.006) / 0.004) ** 2) + np.exp(-((x + 0.006) / 0.004) ** 2))          # the seam's soft lips
    col[back] = np.clip((base + 0.2 * grain) * m[:, None], 0, 255)
    beltz = rear & ~teal & (pp[:, 1] > BELT_LO) & (pp[:, 1] <= BELT_TOP + 0.012) & ~back
    bm = np.median(col[beltz & leather], axis=0); pale = beltz & (~leather | (lum(col) > 1.2 * lum(bm)))
    col[pale] = bm
    ledge = rear & ~teal & (fn[ff, 1] > 0.45) & (pp[:, 1] > BELT_TOP - 0.02) & (pp[:, 1] < BELT_TOP + 0.02)   # the belt's top ledge faces the sky: the sun drew it as a pale line
    col[ledge] = bm * LEDGE
    new[yy, xx] = col; ch[yy, xx] = True; jm = np.zeros_like(ch); jm[yy, xx] = True
    rep.append(("jerkin back", src[bl].mean(0), col[bl].mean(0))); fr = leather & (fn[ff, 2] > 0.3); rep.append(("jerkin front", src[fr].mean(0), col[fr].mean(0)))
    rep.append(("belt back", src[beltz & leather].mean(0), col[beltz].mean(0)))
    back_yx = (yy[back], xx[back]); n_out = int(out.sum()); n_pale = int(pale.sum()); n_ledge = int(ledge.sum())

    # 1: bracers
    by, bx, _, _ = texels(V, UV, F, np.nonzero(isb("lowerarm_") & ~point & (lab != tun[0]))[0], 1024, 1024); s0 = alb[by, bx]
    hh, ss_, vv = hsv(s0); k = (hh > 6) & (hh < 46) & (vv < 0.50) & (ss_ > 0.25)
    new[by[k], bx[k]] = regrade(s0[k], SAT, VAL, HUE, (0.12, 0.30)); ch[by[k], bx[k]] = True; rep.append(("bracers", s0[k].mean(0), new[by[k], bx[k]].mean(0)))

    # 1: the caps' swatch, to the jerkin's saturation
    sw = [f for f in np.nonzero(point & ~wingf)[0] if np.abs(alb[int(uvp[f, 0, 1]), int(uvp[f, 0, 0])] - CAP).max() <= 6]; assert sw, "cap swatch not found"
    ky, kx = int(uvp[sw[0], 0, 1]), int(uvp[sw[0], 0, 0]); assert all(int(uvp[f, 0, 1]) == ky and int(uvp[f, 0, 0]) == kx for f in sw)
    blk = np.zeros_like(ch); blk[ky - 8:ky + 9, kx - 8:kx + 9] = True; blk &= np.abs(alb - alb[ky, kx]).max(2) <= 8
    new[blk] = regrade(alb[blk], 0.80, 1.0, HUE); ch |= blk; rep.append(("caps, strap", alb[blk].mean(0), new[blk].mean(0)))

    # 3: hair (the hair pieces, and the hair painted on the head outside the face)
    hairc = []
    for c, (l, mx, n) in comp.items():
        if n < 200 or mx[1] < 1.6 or c == tun[0]: continue
        f = np.nonzero((lab == c) & ~point)[0]
        if len(f) < 100 or wingf[f].any() or not set(fd[f]) <= {"Head", "neck_01", "spine_03"} | {d for d in fd[f] if d.startswith("sb_4")}: continue
        q = (uvc[f] * 1024).astype(int).clip(0, 1023); a_, s_, v_ = hsv(np.median(alb[q[:, 1], q[:, 0]], axis=0)[None])
        if 8 < a_[0] < 45 and s_[0] > 0.35 and v_[0] < 0.62: hairc.append(c)
    hf = np.isin(lab, hairc) | (isb("Head") & ~((uvc[:, 0] <= FACE[2]) & (uvc[:, 1] >= FACE[1]) & (uvc[:, 1] <= FACE[3])))
    hy, hx, _, _ = texels(V, UV, F, np.nonzero(hf & ~point & ~wingf)[0], 1024, 1024); s0 = alb[hy, hx]
    hh, ss_, vv = hsv(s0); k = (hh > 8) & (hh < 45) & (ss_ > 0.35) & (vv < 0.62) & ~jm[hy, hx]
    new[hy[k], hx[k]] = regrade(s0[k], HAIR_SAT, HAIR_VAL); ch[hy[k], hx[k]] = True; rep.append(("hair", s0[k].mean(0), new[hy[k], hx[k]].mean(0)))

    # 4: hands
    hand = np.array([d.startswith(("hand_", "index_", "middle_", "ring_", "pinky_", "thumb_")) for d in dom])[F].all(1)
    ay, ax, _, _ = texels(V, UV, F, np.nonzero(hand & ~point)[0], 1024, 1024); s0 = alb[ay, ax]
    hh, ss_, vv = hsv(s0); k = (vv > 0.6) & (ss_ < 0.45)
    new[ay[k], ax[k]] = s0[k] * HAND; ch[ay[k], ax[k]] = True; rep.append(("hands", s0[k].mean(0), new[ay[k], ax[k]].mean(0)))

    # gutter: 2 texels round what changed take the nearest new colour, where no other triangle draws
    used = np.zeros_like(ch); oy, ox, _, _ = texels(V, UV, F, np.nonzero(~point)[0], 1024, 1024); used[oy, ox] = True
    for f in np.nonzero(point)[0]: used[int(uvp[f, 0, 1]) - 8:int(uvp[f, 0, 1]) + 9, int(uvp[f, 0, 0]) - 8:int(uvp[f, 0, 0]) + 9] = True
    dist, (iy, ix) = ndimage.distance_transform_edt(~ch, return_indices=True); ring = (dist > 0) & (dist <= 2.5) & ~used
    new[ring] = new[iy[ring], ix[ring]]; ch |= ring
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(wingf & ~point)[0], 1024, 1024); assert not ch[wy, wx].any(), "a wing texel would change"
    for f in np.nonzero(wingf & point)[0]: assert not ch[int(uvp[f, 0, 1]), int(uvp[f, 0, 0])], "a wing swatch would change"
    save_like(im, new, ch, p_alb)
    for path, flat, keep in ((p_nrm, np.array([128.0, 128.0, 255.0]), 0.35), (p_ao, None, 0.4)):
        I = Image.open(path); a = np.asarray(I).astype(float).copy(); s = a.shape[0] / 1024.0
        sel = np.zeros(a.shape[:2], bool); sel[(back_yx[0] * s).astype(int), (back_yx[1] * s).astype(int)] = True
        tgt = flat if flat is not None else np.median(a[sel])
        a[sel] = tgt + (a[sel] - tgt) * keep; save_like(I, a, sel, path)
    print(f"[sunpaint] hair pieces {sorted(int(c) for c in hairc)}; back: {n_out} texels were not plain leather, pale belt texels {n_pale}, ledge texels {n_ledge}; gutter {int(ring.sum())}")
    for name, a, c in rep:
        print(f"[sunpaint] {name:13s} painted {a.round(0).astype(int)} -> {c.round(0).astype(int)}   sunlit before {np.minimum(a * SUN, 255).round(0).astype(int)} -> predicted {np.minimum(c * SUN, 255).round(0).astype(int)}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_sunpaint"] = 1; G.save(glb, j, b)


if __name__ == "__main__":
    main()
