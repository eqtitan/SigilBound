"""Ysabeau's close-up paint (L367 pass 14; runs on the SHIPPED files, after ysabeau_wingroots.py; same 6 args):

    python ysabeau_closeup.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

Real build 50526835247, six faults, all in the maps but one vertex:
1. Sleeves. The kit arm is one mesh from shoulder to fingertips: its teal paint stops in a ragged edge 2-8 cm short of the
   bracer and bare-arm skin shows in the gap (the peach patch at the elbow); the teal itself carries pink and pale
   texels and its AO runs from 110 to 250 (the blotches). Every arm texel from the armhole to 2.5 cm under the bracer's
   rim is painted one teal, with one AO value.
2. Torso. The jerkin's paint ran from lum 30 (sides, back) to 69 (front) with a smeared patch where the old shoulder
   buckle was, the corset was near-black with the strap crossing it front and back (the "brown triangle" under the hair),
   and the AO kept a dark blob from the old mid-back wing root. Jerkin and peplum are one olive, the corset one dark
   tone, the AO is levelled, and the strap is one even band from her right shoulder to the FRONT of her left hip, where
   it ends at the corset's lower rim. Nothing of it is left on her back or her side: any piece showing under the hair
   or the arm reads as a patch.
3. Buckles. A plain rounded bronze plate on the strap at her breastbone (the card's) and one at the front of her
   waist, each with a two-texel soft edge and no frame, slot or hole. ETC1 keeps one hue per 4x2 sub-block, so strap
   and bronze are the jerkin's own hue at other brightnesses (see STRAP_K); saturation stays under the gold guess.
4/5. Hair. Pass 12 meant to lift the hair above the shader's dark-paint band and missed it: (74, 54, 36) is linear
   luminance 0.042, the band ends at 0.07 (a gamma slip). So every lock still got the 2-3x element rim: the grey-green
   edge that made the locks round her face read as a rolled band, and the teal-grey "shards" where the locks' dark
   undersides show at grazing angles (behind the ear, at the tips). The two hair rectangles are brought to a median
   linear luminance of HAIR_Y with the strand contrast compressed, and their AO is lowered by the same factor so the
   hair is no lighter on screen (AO does not enter the shader's dark test, the albedo does).
   The dark tick at the hairline was a missing skin triangle: a wedge 1.1 cm wide at the top, open to the inside of the
   back hair. Its upper left corner (under the scalp hair) is moved onto its upper right corner, which closes it.
   That one weld group is the only geometry change; everything else in the GLB is byte-identical.
6. Skin. The face is re-toned so that it reads as the card's cheek (223, 164, 120) under the game's warm key instead of
   orange, and smoothed in 3D (bilateral, stronger on the forehead: its ~200 texels sit on a dozen charts whose
   colour steps were the facets). Neck, the V at her collar and her fingers follow the same tone map.
Afterwards each gutter texel within 8 texels of a change takes its nearest chart texel's colour.
Nothing else is touched: the script prints the largest change outside the touched texels."""
import sys, os, shutil, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import binary_dilation, distance_transform_edt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like
from ysabeau_look import used_mask
from ysabeau_hair import RECT_LIT, RECT_DARK

TEAL = np.array([36.0, 79.0, 71.0])        # the sleeve's own median
SLEEVE_TO = 0.445                           # |x| in the rest pose: 2.5 cm under the bracer's rim (0.42)
SLEEVE_AO = 222.0
JERKIN_LUM = 68.0
# ETC1 keeps ONE hue per 4x2 texel sub-block and varies only its brightness, so two paints of the same brightness and a
# different hue (a brown strap on the olive jerkin) come out as pink and grey blocks. Strap, buckles and the buckles' holes
# are therefore the jerkin's own hue (83, 66, 42; 35 deg) at other brightnesses:
STRAP_K = 0.52                              # dark brown leather (43, 34, 22), as before; a lighter tan band read pale and pixelated
STRAP_TOP = (-0.105, 1.470)                 # the strap's centre line in the front view (rest pose): her right shoulder ...
STRAP_HIP_X = 0.070                         # ... to the front of her left hip, where it ends at the corset's lower rim
STRAP_HW = 0.020                            # half width
BUCKLE_Y = 1.335                            # strap buckle: where the strap crosses her breastbone, as on the card
BRONZE_K = 1.75                             # mid-tone bronze (145, 116, 74): saturation 0.49, value 0.57: no gold guess (needs saturation over 0.5 and hue over 39 deg).
                                            # (148, 108, 60) with a lighter corner came out a yellow-orange flower under the warm key;
                                            # (118, 88, 56) sank into the strap and left only the dark hole, a stain
BELT_K = 1.45                               # the belt buckle faces the key light square on
SKIN = np.array([214.0, 175.0, 152.0])      # albedo that reads as the card's cheek (223, 164, 120) under the game's warm key: the old
                                            # median (210, 149, 110) came out G/R 0.60-0.67 and B/R 0.35-0.43 (real frame 009, proxy), the card is 0.74 and 0.54
HAIR_Y = 0.072                              # median linear luminance of the hair paint (was 0.035 lit, 0.018 underside)
HAIR_POW = 0.25                             # strand contrast kept (in linear luminance)
HAIR_AO = (80.0, 36.0)                      # AO of the lit / underside rectangle (were 235 / 200): direct light x(0.5 + 0.5 ao), ambient x ao
LUM = np.array([0.299, 0.587, 0.114]); YW = np.array([0.2126, 0.7152, 0.0722])
lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
gam = lambda c: np.where(c <= 0.0031308, c * 12.92, 1.055 * np.clip(c, 0, None) ** (1 / 2.4) - 0.055)


def ss(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def texels(V, UV, F, faces, w, h):
    yy, xx, pp, ff, _ = raster_pts(V, UV, F, faces, w, h, 0.0)
    _, first = np.unique(yy * w + xx, return_index=True)
    return yy[first], xx[first], pp[first], ff[first]


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V = h.V.astype(float); F, UV = h.F, h.UV
    lab = G.components(F, G.weld(V))
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    pick = lambda test: [c for c, (lo, hi, n) in comp.items() if test(lo, hi, n)]
    tor = pick(lambda lo, hi, n: n > 1000 and 1.50 < hi[1] < 1.53 and lo[1] < 1.0 and hi[0] < 0.3)
    head = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and lo[0] < -0.08 and hi[0] > 0.08 and hi[0] < 0.12)
    arms = pick(lambda lo, hi, n: n > 1500 and max(abs(lo[0]), abs(hi[0])) > 0.8 and hi[1] < 1.5 and lo[1] > 1.3)
    neck = pick(lambda lo, hi, n: 300 < n < 600 and lo[1] > 1.44 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2 and hi[2] < 0.03)
    assert len(tor) == 1 and len(head) == 1 and len(arms) == 2 and len(neck) == 1, (tor, head, arms, neck)
    tor, head, neck = tor[0], head[0], neck[0]
    fc = V[F].mean(1)
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn /= np.linalg.norm(fn, axis=1)[:, None] + 1e-12

    im = Image.open(src_alb); im.load(); AL = np.asarray(im.convert("RGB")).astype(float); H, W = AL.shape[:2]
    ia = Image.open(src_ao); ia.load(); AO = np.asarray(ia.convert("L")).astype(float); ah, aw = AO.shape; ka = W // aw
    A2 = AL.copy(); O2 = AO.copy(); ch = np.zeros((H, W), bool); cha = np.zeros((ah, aw), bool)
    def put(yy, xx, col, m=None):
        if m is not None: yy, xx, col = yy[m], xx[m], (col[m] if np.ndim(col) == 2 else col)
        A2[yy, xx] = col; ch[yy, xx] = True
    # One AO texel covers 4x4 albedo texels and the charts are tiny, so an AO texel is often shared with another part
    # (sleeve and bracer): it is changed only where at least 60 % of the charted albedo texels under it are the part's own.
    uy, ux, _, _ = texels(V, UV, F, np.arange(len(F)), W, H)
    total = np.zeros((ah, aw)); np.add.at(total, (uy // ka, ux // ka), 1)
    def put_ao(yy, xx, fnc):
        own = np.zeros((ah, aw)); np.add.at(own, (yy // ka, xx // ka), 1)
        ay, ax = np.nonzero((own > 0) & (own >= 0.6 * total))
        O2[ay, ax] = fnc(O2[ay, ax]); cha[ay, ax] = True
        return float(own[ay, ax].sum() / max(own.sum(), 1))

    # ---- 6. skin tone map (the head's own median -> SKIN) ----
    hy, hx, hp, hf = texels(V, UV, F, np.nonzero(lab == head)[0], W, H)
    hc = AL[hy, hx]; hl = hc @ LUM
    med = np.median(hc[hl > 120], 0); target = SKIN
    tone = lambda c: target * (np.maximum(c, 1) / med) ** 0.8
    # 3D bilateral: 1.2 cm, colour 28; on the forehead 1.7 cm and no colour test (its facets are chart-to-chart colour steps)
    tree = cKDTree(hp); d, idx = tree.query(hp, k=96, distance_upper_bound=0.035); ok = np.isfinite(d); idx = np.where(ok, idx, 0)
    fore = (ss(1.690, 1.705, hp[:, 1]) * ss(0.02, 0.04, hp[:, 2]))[:, None]
    sig = 0.012 + 0.005 * fore; rng = 28.0 + 200.0 * fore
    wgt = np.exp(-0.5 * (np.where(ok, d, 1) / sig) ** 2) * np.exp(-0.5 * (np.linalg.norm(hc[idx] - hc[:, None], axis=2) / rng) ** 2) * ok
    hs = (wgt[..., None] * hc[idx]).sum(1) / np.maximum(wgt.sum(1), 1e-9)[:, None]
    put(hy, hx, np.clip(tone(hs), 0, 255))
    ny, nx, _, _ = texels(V, UV, F, np.nonzero(lab == neck)[0], W, H)
    put(ny, nx, np.clip(tone(AL[ny, nx]), 0, 255))

    # ---- 1. sleeves, and the fingers' skin ----
    for a in arms:
        ay, ax, ap, af = texels(V, UV, F, np.nonzero(lab == a)[0], W, H)
        sl = np.abs(ap[:, 0]) <= SLEEVE_TO
        put(ay, ax, TEAL, sl); cov_s = put_ao(ay[sl], ax[sl], lambda o: np.full_like(o, SLEEVE_AO))
        c = AL[ay, ax]; l = c @ LUM
        wsk = (ss(95, 125, l) * (c[:, 0] > c[:, 1] * 1.15) * (np.abs(ap[:, 0]) > 0.60))[:, None]
        m = wsk[:, 0] > 0.02
        put(ay, ax, np.clip(c * (1 - wsk) + tone(c) * wsk, 0, 255), m)

    # ---- 2. torso: jerkin / corset / strap, 3. buckles ----
    tf = np.nonzero(lab == tor)[0]
    ty, tx, tp, tfid = texels(V, UV, F, tf, W, H)
    tc = AL[ty, tx]; tl = tc @ LUM
    skin = (tc[:, 0] > 140) & (tc[:, 0] > 1.2 * tc[:, 1]) & (tp[:, 1] > 1.40)          # the V at her collar
    rings = np.unique(F[tf]); ry = V[rings, 1]
    y_lo = float(np.median(ry[(ry > 1.095) & (ry < 1.118)])); y_hi = float(np.median(ry[(ry > 1.255) & (ry < 1.275)]))
    ang = np.degrees(np.arctan2(tp[:, 0], tp[:, 2] + 0.03))
    # the corset lies between two vertex rings; each rim's height is read per 30 degrees round her and the paint follows
    # that line texel by texel (by whole faces the rim came out ragged: the faces along it are uneven)
    ra = np.degrees(np.arctan2(V[rings, 0], V[rings, 2] + 0.03))
    def rim(lo, hi, dflt):
        cen = np.arange(-180, 180, 30) + 15.0; val = []
        for c0 in cen:
            m = (ry > lo) & (ry < hi) & (np.abs((ra - c0 + 180) % 360 - 180) < 25); val.append(np.median(ry[m]) if m.sum() >= 3 else dflt)
        return np.interp(ang, np.r_[cen[-1] - 360, cen, cen[0] + 360], np.r_[val[-1], val, val[0]])
    cor = (tp[:, 1] > rim(1.095, 1.118, y_lo)) & (tp[:, 1] < rim(1.255, 1.275, y_hi))
    # the strap: a band round the plane through this line (a plane cut gives one straight band)
    a_ = (y_lo - STRAP_TOP[1]) / (STRAP_HIP_X - STRAP_TOP[0]); b_ = STRAP_TOP[1] - a_ * STRAP_TOP[0]; nrm = np.hypot(a_, 1.0)
    dist = (a_ * tp[:, 0] - tp[:, 1] + b_) / nrm; hw = STRAP_HW
    front = (np.abs(ang) < 100) & (fn[tfid, 2] > -0.35)
    dom = (front & (cor | (tp[:, 1] > y_lo + 0.02))) | (tp[:, 1] > 1.43)                               # where the strap shows: the front, and over her shoulder
    strap = dom * ss(hw + 0.006, hw - 0.006, np.abs(dist))                              # two texels of smooth edge: no staircase
    jer_ref = (~cor) & (~skin) & (tp[:, 1] > y_hi + 0.02) & (tl > 55) & (tl < 72)
    jerkin = np.median(tc[jer_ref], 0); jerkin = jerkin * JERKIN_LUM / (jerkin @ LUM)
    corset = np.median(tc[cor & (tl < 25)], 0)
    STRAP, BRONZE, BELT_BRONZE = jerkin * STRAP_K, jerkin * BRONZE_K, jerkin * BELT_K
    out = np.where(cor[:, None], corset[None], jerkin[None]).astype(float)
    out = out * (1 - strap[:, None]) + STRAP[None] * strap[:, None]
    # buckles: plain rounded plates with a two-texel soft edge. Frames, slots and holes are 1-2 texel details on charts of
    # two faces each: after ETC1S they came out as blocky blobs with dark specks.
    def plate(u, v, hx, hy, r=0.010, soft=0.006):
        qx = u - hx + r; qy = v - hy + r
        d = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
        return ss(soft, -soft, d)
    by = BUCKLE_Y; bx = (by - b_) / a_
    w = front * (tp[:, 2] > 0.03) * plate(np.abs(tp[:, 0] - bx), np.abs(tp[:, 1] - by), 0.030, 0.024)
    out = out * (1 - w[:, None]) + BRONZE[None] * w[:, None]
    cy = y_lo + 0.026                                                                   # belt buckle: front centre, just above the corset's lower rim
    w = (tp[:, 2] > 0.03) * (fn[tfid, 2] > 0.3) * plate(np.abs(tp[:, 0]), np.abs(tp[:, 1] - cy), 0.026, 0.020)
    out = out * (1 - w[:, None]) + BELT_BRONZE[None] * w[:, None]
    put(ty, tx, np.where(skin[:, None], np.clip(tone(tc), 0, 255), out))
    cov_t = put_ao(ty, tx, lambda o: 224 + (np.maximum(o, 200) - 224) * 0.35)

    # ---- 4/5. hair above the dark band, no lighter on screen ----
    hair_known = np.zeros((H, W), bool)
    for (x0, y0, w_, h_), hao in zip((RECT_LIT, RECT_DARK), HAIR_AO):
        r = AL[y0:y0 + h_, x0:x0 + w_] / 255; L = lin(r); Y = L @ YW
        ymed = float(np.median(Y)); Yn = HAIR_Y * (np.maximum(Y, 1e-4) / ymed) ** HAIR_POW
        A2[y0:y0 + h_, x0:x0 + w_] = np.clip(gam(L * (Yn / np.maximum(Y, 1e-4))[..., None]), 0, 1) * 255
        ch[y0:y0 + h_, x0:x0 + w_] = True; hair_known[y0:y0 + h_, x0:x0 + w_] = True
        ys = slice(y0 // ka, (y0 + h_ + ka - 1) // ka); xs = slice(x0 // ka, (x0 + w_ + ka - 1) // ka)
        O2[ys, xs] = hao; cha[ys, xs] = True

    # ---- gutters next to the changed texels ----
    allf = np.arange(len(F))
    known = used_mask(V, UV, F, allf, W, H) | hair_known
    # each gutter texel takes its nearest chart texel's colour: an average of the charts round it (push-pull) put the
    # jerkin's olive into the bilinear edge of the near-black corset charts, a pale seam down the corset's front
    gi = distance_transform_edt(~known, return_distances=False, return_indices=True)
    g = (~known) & binary_dilation(ch, iterations=8)
    A2[g] = A2[gi[0][g], gi[1][g]]; ch_all = ch | g
    cha_all = cha                                                                        # AO gutters stay: a filled one would reach the next part
    save_like(im, A2, ch_all, dst_alb)
    ia.paste(Image.fromarray(np.clip(O2, 0, 255).astype(np.uint8)).convert(ia.mode), (0, 0), Image.fromarray((cha_all * 255).astype(np.uint8)))
    ia.save(dst_ao, quality="keep", subsampling="keep", optimize=True)
    for nm, s_, d_, m_ in (("albedo", src_alb, dst_alb, ch_all), ("ao", src_ao, dst_ao, cha_all)):
        x0 = np.asarray(Image.open(s_).convert("RGB")).astype(int); x1 = np.asarray(Image.open(d_).convert("RGB")).astype(int)
        df = np.abs(x1 - x0).max(-1); grow = binary_dilation(m_, iterations=16)               # a JPEG block is 8-16 px
        print(f"[closeup] {nm}: {int(m_.sum())} texels changed; outside them (and their JPEG blocks) the largest change is {int(df[~grow].max())}")

    # ---- 5. the hairline wedge (one weld group moves; everything else identical) ----
    hv = np.unique(F[lab == head])
    A = hv[np.argmin(np.linalg.norm(V[hv] - np.array([-0.0175, 1.7508, 0.0495]), axis=1))]
    B = hv[np.argmin(np.linalg.norm(V[hv] - np.array([-0.0061, 1.7518, 0.0503]), axis=1))]
    assert np.linalg.norm(V[A] - [-0.0175, 1.7508, 0.0495]) < 1e-3 and np.linalg.norm(V[B] - [-0.0061, 1.7518, 0.0503]) < 1e-3, (V[A], V[B])
    rows = np.nonzero(np.linalg.norm(V - V[A], axis=1) < 2e-4)[0]
    V2 = h.V.copy(); V2[rows] = h.V[B]
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    ai = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]["POSITION"]
    binb = bytearray(b); G.write_acc(binb, j, ai, V2.astype(np.float32)); G.save(dst, j, binb)
    h2 = G.Hero(dst); same = np.ones(len(V), bool); same[rows] = False
    assert np.array_equal(h2.V[same], h.V[same]) and np.array_equal(h2.F, h.F) and np.array_equal(h2.UV, h.UV) and np.array_equal(h2.J, h.J) and np.array_equal(h2.W, h.W)
    for ext in ("_normal.jpg", "_glow.png"):
        if os.path.exists(src[:-4] + ext) and os.path.abspath(src) != os.path.abspath(dst): shutil.copyfile(src[:-4] + ext, dst[:-4] + ext)
    print(f"[closeup] skin median {med.round(0).tolist()} -> {target.round(0).tolist()}; jerkin {jerkin.round(0).tolist()}, corset {corset.round(0).tolist()}, "
          f"strap y = {a_:.3f} x + {b_:.3f}, half width {hw * 100:.1f} cm, corset y {y_lo:.3f}-{y_hi:.3f}; hairline wedge: {len(rows)} vertex rows moved {np.linalg.norm(h.V[B] - h.V[A]) * 100:.1f} cm; AO texels levelled under {cov_s:.0%} of the last sleeve, {cov_t:.0%} of the torso")


if __name__ == "__main__":
    main()
