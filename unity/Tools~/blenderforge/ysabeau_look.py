"""Ysabeau's face, skin, eyes, blade and the maps' gutters after the body pass (run after ysabeau_body.py, same 6 args):

    python ysabeau_look.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

The kit bake packs her body and face as ~150 tiny charts each (median 2 faces a chart, 1.8 texels/cm) on a BLACK
background. The game samples the albedo bilinear, with mips (ETC1S, 4x4 blocks) and takes its hue from a blurred mip
(SigilCharacterPainted kEvenLod 2), so the black between the charts bled into the skin and cloth: a darker, browner
face, smudged eyes, dark triangles on 1-2 texel faces and blotches across the torso (real builds 50434001018 / 50441473897,
not in the offline render, which samples the nearest texel). The 256 px AO is worse: one AO texel spans several
unrelated tiny charts, so each face got a random grey (a patchwork of dark squares under the game light).

1. AO: texels covered by small charts (under 3x3 AO texels) go to one even value (the median AO of the large body charts);
   large charts (wings, panels) keep theirs. Gutters are filled from the charts round them.
2. Albedo: the head island's skin (face and neck) is re-coloured from a 3D-smoothed colour per vertex (no 1-texel dark
   specks), toned to the card's skin under the game light; the eyeballs get light whites and a green iris (the card's);
   the blade goes the card's steel; then every texel no face covers is filled outward from the charts (push-pull), so
   bilinear, mips and ETC1S blocks see the chart's own colour instead of black.
3. Normal map: the face skin goes flat (its 1.8 texel/cm bake was streaks under the game light); gutters filled flat-ish
   from their charts.
Geometry, weights and UVs are not touched (the GLB is copied)."""
import sys, os, shutil, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like

SKIN_TARGET = np.array([196.0, 140.0, 104.0])   # median face albedo: the card's cheek (227,171,128) and shade (182,117,86) side,
                                                # minus the game's warm key (real build: albedo (121,81,55) showed as (125,62,43))
STEEL = np.array([168.0, 174.0, 180.0])         # the card's blade
# pass 4g: muted bronze (the shader's gold guess turned the brass plate into a bright yellow smear in every clip frame)
BUCKLE = np.array([108.0, 90.0, 64.0]); BUCKLE_IN = np.array([38.0, 30.0, 23.0])
LID_Y = 1.6655   # pass 4g: the lid colour starts here (1.660 covered the top 40 % of the eye: half-shut in game)
SCLERA = np.array([214.0, 206.0, 196.0]); IRIS = np.array([70.0, 104.0, 74.0])


def push_pull(img, known):
    """Fill the texels where known is False with a smooth extrapolation of the known ones (mip pyramid push-pull)."""
    img = img.astype(np.float64); w = known.astype(np.float64)
    levels = [(img * w[..., None], w)]
    while min(levels[-1][1].shape) > 1:
        c, ww = levels[-1]; h, w_ = ww.shape; h2, w2 = (h + 1) // 2, (w_ + 1) // 2
        cp = np.zeros((h2 * 2, w2 * 2, c.shape[2])); cp[:h, :w_] = c; wp = np.zeros((h2 * 2, w2 * 2)); wp[:h, :w_] = ww
        c2 = cp.reshape(h2, 2, w2, 2, -1).sum((1, 3)); w2_ = wp.reshape(h2, 2, w2, 2).sum((1, 3))
        levels.append((c2, w2_))
    col = levels[-1][0] / np.maximum(levels[-1][1], 1e-9)[..., None]
    for c, ww in reversed(levels[:-1]):
        h, w_ = ww.shape
        up = np.repeat(np.repeat(col, 2, 0), 2, 1)[:h, :w_]
        own = c / np.maximum(ww, 1e-9)[..., None]; a = np.clip(ww, 0, 1)[..., None]
        col = own * a + up * (1 - a)
    out = img.copy(); out[~known] = col[~known]
    return out


def used_mask(V, UV, F, faces, w, h):
    yy, xx, _, _, _ = raster_pts(V, UV, F, faces, w, h, 0.0)
    m = np.zeros((h, w), bool); m[yy, xx] = True
    # faces smaller than a texel may hit no texel centre: mark their corners' texels
    c = (UV[F[faces]] % 1) * [w, h]; cx = np.clip(c[..., 0].astype(int), 0, w - 1); cy = np.clip(c[..., 1].astype(int), 0, h - 1)
    m[cy.ravel(), cx.ravel()] = True
    return m


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    h = G.Hero(src); V, F, UV = h.V, h.F, h.UV
    lab = G.components(F, G.weld(V)); ch = G.components(F, np.arange(len(V)))
    names = h.jnames; dom = np.array([names[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    allf = np.arange(len(F))
    # islands
    head_c = None
    for c in np.unique(lab):
        fs = np.nonzero(lab == c)[0]; v = np.unique(F[fs])
        if len(v) == 1316 and 1.46 < V[v, 1].min() < 1.49 and V[v, 1].max() > 1.75: head_c = c
    assert head_c is not None, "head island"
    fc = V[F].mean(1)
    eyes = []
    for c in np.unique(lab[(np.abs(fc[:, 0]) < 0.07) & (fc[:, 1] > 1.62) & (fc[:, 1] < 1.72) & (fc[:, 2] > 0.04)]):
        fs = np.nonzero(lab == c)[0]; v = np.unique(F[fs]); P = V[v]
        if 60 <= len(fs) <= 80 and 1.635 < P[:, 1].min() < 1.645 and P[:, 1].max() < 1.676 and P[:, 2].min() > 0.055: eyes.append(c)
    assert len(eyes) == 2, ("eyeballs", eyes)
    blade = [c for c in np.unique(lab) if (lab == c).sum() == 74 and (np.ptp(V[np.unique(F[lab == c])], 0) > 0.6).any()
             and np.mean(dom[np.unique(F[lab == c])] == "hand_r") > 0.9]
    assert len(blade) == 1, ("blade", blade)

    # ---- AO ----
    AOim = Image.open(src_ao); AOim.load(); AO = np.asarray(AOim.convert("RGB")).astype(float); oh, ow = AO.shape[:2]
    uvA = (UV[F] % 1) * [ow, oh]; tarea = 0.5 * np.abs((uvA[:, 1, 0] - uvA[:, 0, 0]) * (uvA[:, 2, 1] - uvA[:, 0, 1]) - (uvA[:, 2, 0] - uvA[:, 0, 0]) * (uvA[:, 1, 1] - uvA[:, 0, 1]))
    carea = np.bincount(ch, weights=tarea)
    small = carea[ch] < 9.0
    m_small = used_mask(V, UV, F, allf[small], ow, oh); m_big = used_mask(V, UV, F, allf[~small], ow, oh)
    yb, xb, _, _, _ = raster_pts(V, UV, F, allf[~small & ~np.char.startswith(dom[F[:, 0]].astype(str), "sb_")], ow, oh, 0.0)
    ao_even = float(np.median(AO[yb, xb, 0])) if len(yb) else 230.0
    ao_even = max(ao_even, 215.0)
    AO2 = AO.copy(); only_small = m_small & ~m_big
    AO2[only_small] = ao_even
    # texels shared by a big chart and small ones: the big chart's value stays
    AO2 = push_pull(AO2, m_small | m_big)
    # ---- albedo ----
    ALim = Image.open(src_alb); ALim.load(); AL = np.asarray(ALim.convert("RGB")).astype(float); lh, lw = AL.shape[:2]
    hf = np.nonzero(lab == head_c)[0]
    # per-vertex colour of the head island: median of its faces' texel colours, smoothed over the welded mesh
    wid = G.weld(V)
    def tex(uv):
        x = np.clip(((uv[:, 0] % 1) * lw).astype(int), 0, lw - 1); y = np.clip(((uv[:, 1] % 1) * lh).astype(int), 0, lh - 1); return AL[y, x]
    fcol = tex(UV[F[hf]].mean(1))
    vsum = np.zeros((wid.max() + 1, 3)); vcnt = np.zeros(wid.max() + 1)
    for k in range(3): np.add.at(vsum, wid[F[hf, k]], fcol); np.add.at(vcnt, wid[F[hf, k]], 1)
    vc = vsum / np.maximum(vcnt, 1)[:, None]
    # robust: replace vertex colours far darker than their neighbours (the dark specks), then smooth twice
    nb = [set() for _ in range(wid.max() + 1)]
    for f in wid[F[hf]]:
        for a in f:
            nb[a].update(f)
    hv = np.unique(wid[F[hf]])
    for it in range(3):
        new = vc.copy()
        for a in hv:
            n_ = list(nb[a]); med = np.median(vc[n_], 0)
            lum_a = vc[a].mean(); lum_m = med.mean()
            if it == 0 and lum_a < 0.75 * lum_m: new[a] = med
            else: new[a] = 0.5 * vc[a] + 0.5 * vc[n_].mean(0)
        vc = new
    # tone: per-channel gain so the face's median hits the target
    face_v = hv[(V[[np.nonzero(wid == a)[0][0] for a in hv], 1] > 1.58)]
    gain = SKIN_TARGET / np.median(vc[face_v], 0)
    vc = np.clip(vc * gain, 0, 255)
    yy, xx, pp, ff, _ = raster_pts(V, UV, F, hf, lw, lh, 0.15)
    # barycentric colour from the face's three (welded) vertices: recompute weights from the 3D point
    tri = V[F[ff]]; e0 = tri[:, 1] - tri[:, 0]; e1 = tri[:, 2] - tri[:, 0]; d = pp - tri[:, 0]
    d00 = (e0 * e0).sum(1); d01 = (e0 * e1).sum(1); d11 = (e1 * e1).sum(1); d20 = (d * e0).sum(1); d21 = (d * e1).sum(1)
    den = np.maximum(d00 * d11 - d01 * d01, 1e-20); b1 = (d11 * d20 - d01 * d21) / den; b2 = (d00 * d21 - d01 * d20) / den; b0 = 1 - b1 - b2
    cols = b0[:, None] * vc[wid[F[ff, 0]]] + b1[:, None] * vc[wid[F[ff, 1]]] + b2[:, None] * vc[wid[F[ff, 2]]]
    AL2 = AL.copy(); AL2[yy, xx] = cols
    def corners(faces, colf):
        # faces under a texel wide hit no texel centre: give the texels under their corners the face's colour
        c = (UV[F[faces]] % 1) * [lw, lh]; cx = np.clip(c[..., 0].astype(int), 0, lw - 1); cy = np.clip(c[..., 1].astype(int), 0, lh - 1)
        for k in range(3): AL2[cy[:, k], cx[:, k]] = colf
    corners(hf, vc[wid[F[hf]]].mean(1))
    lid = np.median(vc[face_v], 0) * 0.82
    # eyes: white with a green iris round the eye's own centre (the iris is a few texels: it reads as a darker green middle)
    for c in eyes:
        fs = np.nonzero(lab == c)[0]; v = np.unique(F[fs]); cen = V[v].mean(0)
        ey, ex, ep, _, _ = raster_pts(V, UV, F, fs, lw, lh, 0.15)
        r = np.hypot(ep[:, 0] - cen[0], (ep[:, 1] - cen[1]) * 1.0)
        k = np.clip((r - 0.0045) / 0.002, 0, 1)[:, None]
        # above the lash line the eyeball is the upper lid (white there read as a pale strip under the brow)
        up = np.clip((ep[:, 1] - LID_Y) / 0.002, 0, 1)[:, None]
        AL2[ey, ex] = (IRIS * (1 - k) + SCLERA * k) * (1 - up) + lid * up
        fcn = V[F[fs]].mean(1); kf = np.clip((np.hypot(fcn[:, 0] - cen[0], fcn[:, 1] - cen[1]) - 0.0045) / 0.002, 0, 1)[:, None]
        uf = np.clip((fcn[:, 1] - LID_Y) / 0.002, 0, 1)[:, None]
        corners(fs, (IRIS * (1 - kf) + SCLERA * kf) * (1 - uf) + lid * uf)
    # blade: the card's steel, lighter toward its edge side
    for c in blade:
        fs = np.nonzero(lab == c)[0]; by, bx, bp, _, _ = raster_pts(V, UV, F, fs, lw, lh, 0.15)
        AL2[by, bx] = STEEL; corners(fs, STEEL)
    # buckle (ysabeau_strap.py): a 2-texel brass frame with 1-texel dark lines came out of ETC1S as a yellow checker. Now a
    # plain brass plate with a dark leather centre, every part at least 3 texels wide, soft edged.
    TORSO = ["pelvis", "spine_01", "spine_02", "spine_03", "clavicle_r", "clavicle_l"]
    uvp = UV[F] * 1024; in_hair = np.zeros(len(F), bool)
    for (x0, y0, w, hh) in ((464, 552, 64, 72), (408, 720, 48, 88)):   # ysabeau_hair.py RECT_LIT / RECT_DARK: the face locks' ends are spine_03
        in_hair |= ((uvp[:, :, 0] > x0 - 2) & (uvp[:, :, 0] < x0 + w + 2) & (uvp[:, :, 1] > y0 - 2) & (uvp[:, :, 1] < y0 + hh + 2)).any(1)
    tf = np.where(np.isin(dom[F], TORSO).all(1) & ~in_hair)[0]
    ty, tx, tp, _, tpx = raster_pts(V, UV, F, tf, lw, lh, 0.15)
    P0, P1 = np.array([-0.125, 1.43]), np.array([0.135, 1.00]); dd = (P1 - P0) / np.linalg.norm(P1 - P0); n2 = np.array([-dd[1], dd[0]])
    BC = P0 + dd * ((1.395 - P0[1]) / dd[1]); rel = tp[:, :2] - BC; ba, bc = np.abs(rel @ dd), np.abs(rel @ n2)
    BW, BH = 0.030, 0.026; px = np.maximum(tpx, 1e-4)
    cov = np.clip((BH - ba) / px + 0.5, 0, 1) * np.clip((BW - bc) / px + 0.5, 0, 1) * (tp[:, 2] > 0)
    inner = np.clip((BH - 0.017 - ba) / px + 0.5, 0, 1) * np.clip((BW - 0.017 - bc) / px + 0.5, 0, 1)
    col = BUCKLE[None] * (1 - inner[:, None]) + BUCKLE_IN[None] * inner[:, None]
    m = cov > 0
    AL2[ty[m], tx[m]] = AL2[ty[m], tx[m]] * (1 - cov[m, None]) + col[m] * cov[m, None]
    used = used_mask(V, UV, F, allf, lw, lh)
    AL2 = push_pull(AL2, used)
    # ---- normal ----
    nsrc = src[:-4] + "_normal.jpg"
    NMim = Image.open(nsrc); NMim.load(); NM = np.asarray(NMim.convert("RGB")).astype(float); nh_, nw = NM.shape[:2]
    ny, nx, npp, _, _ = raster_pts(V, UV, F, hf, nw, nh_, 0.15)
    skin = (npp[:, 1] > 1.47)
    NM2 = NM.copy(); NM2[ny[skin], nx[skin]] = [128.0, 128.0, 255.0]
    NM2 = push_pull(NM2, used_mask(V, UV, F, allf, nw, nh_))
    # ---- write ----
    shutil.copyfile(src, dst)
    full = lambda a: np.ones(a.shape[:2], bool)
    save_like(ALim, AL2, full(AL2), dst_alb); save_like(AOim, AO2, full(AO2), dst_ao); save_like(NMim, NM2, full(NM2), dst[:-4] + "_normal.jpg")
    g = src[:-4] + "_glow.png"
    if os.path.exists(g): shutil.copyfile(g, dst[:-4] + "_glow.png")
    print(f"[look] AO: {int(only_small.sum())} small-chart texels -> {ao_even:.0f}, gutters filled; skin gain {gain.round(2).tolist()}; "
          f"eyes {eyes}, blade {blade}; albedo gutters {int((~used).sum())} texels filled; face normal flat on {int(skin.sum())} texels")


if __name__ == "__main__":
    main()
