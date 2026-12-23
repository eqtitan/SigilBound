"""Ysabeau's neck and corset after the hair pass (run after ysabeau_hair.py, same 6 args):

1. a closed neck filler inside her open collar. The kit neck skin ends in a sawtooth edge 1-4 cm above the collar and
   the collar is one-sided, so at a front close-up the teeth showed pale against whatever lay behind (her hair curtain
   or the sky) as dark wedges. The filler is a skin tube lofted from just inside the neck (y 1.535) down to just inside
   the collar ring (y 1.455), capped at both ends, its texels taken from the neck skin above it, its weights blended
   from the neck skin (top) to the collar (bottom), so the gap stays closed as she moves. Old vertices stay byte for
   byte (added, not moved).
2. the pale line that crossed her chest strap at the waist (a small X at battle size): a ridge in the corset's
   Blender-baked normal map along its centre-front seam (the albedo has no line there). The ridge texels under the
   corset's centre faces are set to the corset's own median normal. The map is read beside SRC (SRC_normal.jpg) or, if
   missing, from heroes_hd, and written beside DST.

    python ysabeau_body.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

The albedo and AO are copied unchanged."""
import sys, os, shutil, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_hair import set_geometry, vertex_rows, smooth, unit, paint, RECT_LIT, RECT_DARK, HAIR_RGB

AXIS = np.array([0.0, -0.040])       # neck axis (x, z) in model space
Y_TOP, Y_BOT = 1.535, 1.455          # filler top (inside the neck skin) and bottom (inside the collar)
Y_COLLAR = 1.485                     # height where the collar's inner side is measured
COLS, ROWS = 32, 6


def slice_hits(V, T, y, angles, nearest=True):
    """Distance from the neck axis to the triangles T (n,3 vertex ids) in the plane at height y, per angle (0 = front,
    +x = her left). nearest: the first hit going out from the axis; nan = none."""
    segs = []
    for f in T:
        P = V[f]; d = P[:, 1] - y; pts = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if (d[a] < 0) != (d[b] < 0):
                t = d[a] / (d[a] - d[b]); pts.append(P[a] + (P[b] - P[a]) * t)
        if len(pts) == 2: segs.append((pts[0][[0, 2]] - AXIS, pts[1][[0, 2]] - AXIS))
    S0 = np.array([s[0] for s in segs]); S1 = np.array([s[1] for s in segs]); out = []
    for a in angles:
        r = np.array([np.sin(a), np.cos(a)]); e = S1 - S0
        den = r[0] * e[:, 1] - r[1] * e[:, 0]; ok = np.abs(den) > 1e-12; den = np.where(ok, den, 1)
        t = (S0[:, 0] * e[:, 1] - S0[:, 1] * e[:, 0]) / den
        u = (S0[:, 0] * r[1] - S0[:, 1] * r[0]) / den
        hit = ok & (t > 0.005) & (u >= 0) & (u <= 1)
        out.append(float((t[hit].min() if nearest else t[hit].max())) if hit.any() else np.nan)
    return np.array(out)


def fill_nan(r):
    r = r.copy(); n = len(r); idx = np.arange(n); ok = ~np.isnan(r)
    return np.interp(idx, idx[ok], r[ok], period=n) if ok.sum() < n else r


def raster_pts(V, UV, F, faces, tw, th, tol=0.0):
    """Texels covered by the faces (UV space, map tw x th): rows, cols, 3D points, face ids, texel size in metres."""
    ys, xs, ps, fs, sz = [], [], [], [], []
    for fi in faces:
        f = F[fi]; P = np.c_[(UV[f, 0] % 1) * tw, (UV[f, 1] % 1) * th]
        e1 = P[1] - P[0]; e2 = P[2] - P[0]; cr = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(cr) < 1e-9: continue
        x0, x1 = int(np.floor(P[:, 0].min())), int(np.ceil(P[:, 0].max())); y0, y1 = int(np.floor(P[:, 1].min())), int(np.ceil(P[:, 1].max()))
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        dx, dy = gx - P[0, 0], gy - P[0, 1]; l1 = (dx * e2[1] - dy * e2[0]) / cr; l2 = (e1[0] * dy - e1[1] * dx) / cr; l0 = 1 - l1 - l2
        ins = (l0 >= -tol) & (l1 >= -tol) & (l2 >= -tol)
        if not ins.any(): continue
        a3 = float(np.linalg.norm(np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]]))); px = float((a3 / abs(cr)) ** 0.5)
        q = (l0[ins][:, None] * V[f[0]] + l1[ins][:, None] * V[f[1]] + l2[ins][:, None] * V[f[2]])
        yy = (gy[ins] - 0.5).astype(int); xx = (gx[ins] - 0.5).astype(int); ok = (yy >= 0) & (yy < th) & (xx >= 0) & (xx < tw)
        ys.append(yy[ok]); xs.append(xx[ok]); ps.append(q[ok]); fs.append(np.full(ok.sum(), fi)); sz.append(np.full(ok.sum(), px))
    return np.concatenate(ys), np.concatenate(xs), np.concatenate(ps), np.concatenate(fs), np.concatenate(sz)


def save_like(im, arr, changed, dst):
    """Paste the changed texels into the source JPEG and save with its own tables, so the other blocks decode as before."""
    msk = Image.fromarray((changed * 255).astype(np.uint8)); im.paste(Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).convert(im.mode), (0, 0), msk)
    im.save(dst, quality="keep", subsampling="keep", progressive=bool(im.info.get("progressive")), optimize=True)


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V, F, names = h.V, h.F, h.jnames
    assert any(n.startswith("sb_40") for n in h.names), "run ysabeau_hair.py first"
    assert not any(n == "ysabeau_neck_filler" for n in j.get("extras", {}).get("sb_patches", [])), "already patched"
    lab = G.components(F, G.weld(V)); vl = -np.ones(len(V), int)
    for c in np.unique(lab): vl[np.unique(F[lab == c])] = c
    dom = np.array([names[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    # the head island (skin from the crown down to the neck teeth) and the jerkin island with the collar
    cand = [c for c in np.unique(vl) if c >= 0]
    def isl_stats(c):
        v = np.where(vl == c)[0]; return v, V[v]
    head_c = next(c for c in cand if len(isl_stats(c)[0]) == 1316 and 1.46 < isl_stats(c)[1][:, 1].min() < 1.49)
    hv, HP = isl_stats(head_c)
    assert HP[:, 1].min() > 1.46 and HP[:, 1].min() < 1.49 and len(hv) == 1316, ("head island", HP[:, 1].min(), len(hv))
    tor_c = None
    for c in cand:
        v, P = isl_stats(c)
        if len(v) > 1000 and 1.50 < P[:, 1].max() < 1.53 and P[:, 1].min() < 1.0 and abs(P[:, 0].mean()) < 0.02: tor_c = c
    assert tor_c is not None
    tv, TP = isl_stats(tor_c)

    ang = np.linspace(0, 2 * np.pi, COLS, endpoint=False)
    r_top = fill_nan(slice_hits(V, F[lab == head_c], Y_TOP, ang)) - 0.006          # 6 mm inside the neck skin
    r_col = fill_nan(slice_hits(V, F[lab == tor_c], Y_COLLAR, ang)) - 0.004       # 4 mm inside the collar
    r_bot = np.minimum(r_col, r_top + 0.05)
    assert np.isfinite(r_top).all() and np.isfinite(r_bot).all()
    rows = []
    for k in range(ROWS + 1):
        t = k / ROWS; y = Y_TOP + (Y_BOT - Y_TOP) * t; s = float(smooth(0.0, 0.75, t))
        r_lo = r_bot
        if y < Y_COLLAR - 0.002:
            # pass 4e: below the collar's inner lip the front of the tube widens up to 8 mm, staying 4 mm inside the jerkin, so looking down past the lip
            # (head bowed, camera above) shows this skin instead of the empty inside of the jerkin (a dark notch, real 011)
            front_ = np.cos(ang) > np.cos(np.radians(70))
            r_lo = np.minimum(fill_nan(slice_hits(V, F[lab == tor_c], y, ang)) - 0.004, r_bot + 0.008)
            r_lo = np.where(front_, np.maximum(r_lo, r_bot), r_bot)
        r = r_top * (1 - s) + r_lo * s
        rows.append(np.c_[AXIS[0] + np.sin(ang) * r, np.full(COLS, y), AXIS[1] + np.cos(ang) * r])
    ring = np.array(rows)                                                     # (ROWS+1, COLS, 3)
    # pass 4c: every column of the tube is its own strip of vertices with the texel of the neck skin right above it
    # (UV, AO and normal map of that spot), so under the game light the skin's sawtooth edge lies on the same shading
    # (pass 4b: one texel for the whole tube; the skin's teeth showed darker on it in the real build, 184 / 183)
    sk_f = np.nonzero((lab == head_c) & (V[F].mean(1)[:, 1] > 1.49) & (V[F].mean(1)[:, 1] < 1.56))[0]
    fcen = V[F[sk_f]].mean(1); fuv = h.UV[F[sk_f]].mean(1)
    ck = tv[(V[tv, 1] > 1.44) & (np.hypot(V[tv, 0] - AXIS[0], V[tv, 2] - AXIS[1]) < 0.13)]
    sk = hv[(V[hv, 1] > 1.50) & (V[hv, 1] < 1.56)]
    def nearest(pool, p):
        return pool[np.argmin(((V[pool] - p) ** 2).sum(1))]
    def weights(p, k, top):
        s_ = nearest(sk, top + np.r_[0, 0.015, 0]); wb = float(smooth(0.3, 1.0, k / ROWS)); ws = {}
        for src_v, w in ((s_, 1 - wb), (nearest(ck, p), wb)):
            for jj, ww in zip(h.J[src_v], h.W[src_v]):
                if ww > 0: ws[int(jj)] = ws.get(int(jj), 0) + w * ww
        top4 = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s4 = sum(w for _, w in top4)
        return [jj for jj, _ in top4] + [0] * (4 - len(top4)), [w / s4 for _, w in top4] + [0.0] * (4 - len(top4))
    A = np.asarray(Image.open(src_alb).convert("RGB")).astype(float); ah, aw = A.shape[:2]
    nV, nN, nUV, nJ, nW, nF = [], [], [], [], [], []
    TEX = 0.3 / aw                                                   # a third of a texel: defined tangents, one colour
    col_uv = []
    for c in range(COLS):
        am = ang[c] + np.pi / COLS; rm_ = 0.5 * (r_top[c] + r_top[(c + 1) % COLS]) + 0.006
        tgt = np.array([AXIS[0] + np.sin(am) * rm_, Y_TOP - 0.01, AXIS[1] + np.cos(am) * rm_])
        q = int(np.argmin(((fcen - tgt) ** 2).sum(1))); col_uv.append(fuv[q])
        base = len(nV)
        for k in range(ROWS + 1):
            for e, cc in enumerate((c, c + 1)):
                p = ring[k, cc % COLS]; nV.append(p); d2 = p[[0, 2]] - AXIS; n_ = np.array([d2[0], 0, d2[1]]); nN.append(n_ / np.linalg.norm(n_))
                nUV.append(fuv[q] + np.array([(e - 0.5) * TEX, (k / ROWS - 0.5) * TEX]))
                jj, ww = weights(p, k, ring[0, cc % COLS]); nJ.append(jj); nW.append(ww)
        for k in range(ROWS):
            a, b_, c2, d = base + 2 * k, base + 2 * k + 1, base + 2 * k + 3, base + 2 * k + 2
            nF += [(a, d, c2), (a, c2, b_)]
        for capk, yc, ny in ((0, Y_TOP + 0.004, 1.0), (ROWS, Y_BOT - 0.004, -1.0)):
            ci = len(nV); p = np.array([AXIS[0], yc, AXIS[1]]); nV.append(p); nN.append(np.array([0, ny, 0.0])); nUV.append(fuv[q])
            jj, ww = weights(p, capk, ring[0, c]); nJ.append(jj); nW.append(ww)
            a, b_ = base + 2 * capk, base + 2 * capk + 1
            nF.append((ci, b_, a) if capk == 0 else (ci, a, b_))
    nV = np.array(nV); nN = np.array(nN); nUV = np.array(nUV); nJ = np.array(nJ, int); nW = np.array(nW); nF = np.array(nF)
    fn = np.cross(nV[nF[:, 1]] - nV[nF[:, 0]], nV[nF[:, 2]] - nV[nF[:, 0]]); cen = nV[nF].mean(1)
    rad = np.c_[cen[:, 0] - AXIS[0], 0 * cen[:, 0], cen[:, 2] - AXIS[1]]
    side = np.ones(len(nF), bool); side[[i for i in range(len(nF)) if (i % (2 * ROWS + 2)) >= 2 * ROWS]] = False
    if ((fn * rad).sum(1)[side] < 0).mean() > 0.5: nF = nF[:, ::-1]; fn = -fn
    assert ((fn * rad).sum(1)[side] > 0).all(), "filler faces not outward"
    ci_ = np.nonzero(~side)[0]; want = np.sign(nV[nF[ci_]].mean(1)[:, 1] - 0.5 * (Y_TOP + Y_BOT)); flip = ci_[fn[ci_, 1] * want < 0]
    nF[flip] = nF[flip][:, ::-1]; fn = np.cross(nV[nF[:, 1]] - nV[nF[:, 0]], nV[nF[:, 2]] - nV[nF[:, 0]])
    capn = fn[~side][:, 1] * np.sign(nV[nF[~side]].mean(1)[:, 1] - 0.5 * (Y_TOP + Y_BOT)); assert (capn > 0).all(), "filler caps not outward"
    pw = G.weld(nV, 1e-7); vol = float((nV[nF[:, 0]] * np.cross(nV[nF[:, 1]], nV[nF[:, 2]])).sum() / 6); assert vol > 0, "filler not closed outward"
    skin_uv = np.array(col_uv).mean(0); best = (0, skin_uv, A[(np.array(col_uv)[:, 1] * ah).astype(int), (np.array(col_uv)[:, 0] * aw).astype(int)].mean(0))

    n_old = len(V); raw0 = vertex_rows(j, b)
    j.setdefault("extras", {}).setdefault("sb_patches", []).append("ysabeau_neck_filler")
    b2 = set_geometry(j, b, np.r_[V, nV], np.r_[h.N, nN], np.r_[h.UV, nUV], np.r_[h.J, nJ], np.r_[h.W, nW], np.r_[F, nF + n_old], (), raw0)
    G.save(dst, j, b2)

    # 2. the normal-map ridge along the corset's centre-front seam
    nsrc = src[:-4] + "_normal.jpg"
    if not os.path.exists(nsrc): nsrc = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "heroes_hd", "SB_Hero_ysabeau_HD_normal.jpg")
    im = Image.open(nsrc); im.load(); Nm = np.asarray(im.convert("RGB")).astype(int); th, tw = Nm.shape[:2]
    fc = V[F].mean(1); fl = lab
    sel = (fl == tor_c) & (np.abs(fc[:, 0]) < 0.03) & (fc[:, 2] > 0) & (fc[:, 1] > 1.06) & (fc[:, 1] < 1.30)
    wide = (fl == tor_c) & (np.abs(fc[:, 0]) < 0.07) & (fc[:, 2] > 0) & (fc[:, 1] > 1.06) & (fc[:, 1] < 1.30)
    def raster(faces, tol=0.15):
        m = np.zeros((th, tw), bool)
        for f in F[faces]:
            P = np.c_[(h.UV[f, 0] % 1) * tw, (h.UV[f, 1] % 1) * th]
            x0, x1 = int(np.floor(P[:, 0].min())), int(np.ceil(P[:, 0].max())); y0, y1 = int(np.floor(P[:, 1].min())), int(np.ceil(P[:, 1].max()))
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
            e1 = P[1] - P[0]; e2 = P[2] - P[0]; cr = e1[0] * e2[1] - e1[1] * e2[0]
            if abs(cr) < 1e-9: continue
            dx, dy = gx - P[0, 0], gy - P[0, 1]; l1 = (dx * e2[1] - dy * e2[0]) / cr; l2 = (e1[0] * dy - e1[1] * dx) / cr
            ins = (l1 >= -tol) & (l2 >= -tol) & (l1 + l2 <= 1 + tol)
            yy, xx = np.nonzero(ins); yy += y0; xx += x0; ok = (yy >= 0) & (yy < th) & (xx >= 0) & (xx < tw)
            m[yy[ok], xx[ok]] = True
        return m
    m_sel = raster(np.nonzero(sel)[0]); m_wide = raster(np.nonzero(wide)[0])
    ref = Nm[m_wide & ~m_sel]; med = np.median(ref, 0) if len(ref) else np.array([128, 128, 255])
    dev = np.abs(Nm - med).sum(2)
    # the centre strip is a sliver 1-2 texels wide in the atlas: the ridge is mostly in the padding round it, which the
    # game samples (bilinear, mips). Take the strip grown by 4 texels, minus texels any other face covers.
    def grow(m, n):
        for _ in range(n):
            g = m.copy(); g[1:] |= m[:-1]; g[:-1] |= m[1:]; g[:, 1:] |= m[:, :-1]; g[:, :-1] |= m[:, 1:]; m = g
        return m
    region = grow(m_sel, 4); ry, rx = np.nonzero(region)
    uvb = (h.UV[F] % 1) * [tw, th]; lo = uvb.min(1); hi = uvb.max(1)
    near = np.nonzero(~sel & (hi[:, 0] >= rx.min() - 1) & (lo[:, 0] <= rx.max() + 1) & (hi[:, 1] >= ry.min() - 1) & (lo[:, 1] <= ry.max() + 1))[0]
    m_oth = raster(near, tol=0.0)
    fix = (region & ~m_oth & (dev > 8)) | (m_sel & (dev > 8))
    out = Nm.copy(); out[fix] = med.astype(int)
    # 3. pass 4c: the forehead. The kit's AO and normal maps were baked with the cap and goggles on: the skin under the cap
    # edge kept a dark band, a diamond-checker of occlusion and a checker in the normal map from the brows up. With the cap
    # gone they showed under the game light as a rolled band and a fringe of dark teeth below the hairline (real build 184/185;
    # the offline renderer draws neither map). Above the brows the AO goes to the cheeks' own level and the normal to flat.
    AOim = Image.open(src_ao); AOim.load(); AO = np.asarray(AOim.convert("RGB")).astype(float); oh, ow = AO.shape[:2]
    hf = np.nonzero(lab == head_c)[0]; of = np.nonzero(lab != head_c)[0]
    def forehead_w(mw, mh):
        """Per-texel weight (0..1) of 'above the brows' on the head island, grown 2 texels into the padding round it
        (the forehead is a few AO texels; bilinear and mip sampling reach the padding), never onto another face's texels."""
        yy, xx, pp, _, _ = raster_pts(V, h.UV, F, hf, mw, mh, 0.1)
        w_ = np.clip((pp[:, 1] - 1.682) / (1.698 - 1.682), 0, 1); w_ = w_ * w_ * (3 - 2 * w_)
        Wm = np.zeros((mh, mw)); np.maximum.at(Wm, (yy, xx), w_)
        Hm = np.zeros((mh, mw), bool); Hm[yy, xx] = True
        oy, ox, _, _, _ = raster_pts(V, h.UV, F, of, mw, mh, 0.0); Om = np.zeros((mh, mw), bool); Om[oy, ox] = True
        Om &= ~Hm
        for _ in range(2):
            g = Wm.copy(); g[1:] = np.maximum(g[1:], Wm[:-1]); g[:-1] = np.maximum(g[:-1], Wm[1:])
            g[:, 1:] = np.maximum(g[:, 1:], Wm[:, :-1]); g[:, :-1] = np.maximum(g[:, :-1], Wm[:, 1:])
            Wm = np.where(Hm | ~Om, np.maximum(Wm, np.where(Hm, Wm, g)), Wm)
        return Wm, yy, xx, pp
    Wo, ry_, rx_, rp_ = forehead_w(ow, oh)
    cheek = (rp_[:, 1] > 1.60) & (rp_[:, 1] < 1.66) & (rp_[:, 2] > 0.03)
    ao_ref = float(np.median(AO[ry_[cheek], rx_[cheek], 0]))
    AO2 = AO * (1 - Wo[:, :, None]) + ao_ref * Wo[:, :, None]; ao_fix = Wo > 0
    Wn, _, _, _ = forehead_w(tw, th)
    out = out.astype(float); out = out * (1 - Wn[:, :, None]) + np.array([128.0, 128.0, 255.0]) * Wn[:, :, None]
    fix = fix | (Wn > 0)
    # 4. pass 4c: strand relief on the hair (pass 4d: shallower; full-depth AO grooves read as a comb of dark teeth
    # under the hair's front edge, real build 010). Its normal map was flat and its AO one grey, so under the game light the shell
    # shaded as one smooth dome (a cap or hood). The strands painted in the albedo become ridges (normal) and grooves (AO).
    for rect, seed, shade, lo, hi in ((RECT_LIT, 11, 1.0, 0.84, 1.0), (RECT_DARK, 23, 0.8, 0.72, 0.85)):
        x0, y0, w, hh = rect
        lum = paint(rect, HAIR_RGB, seed, shade).astype(float).mean(2); Hh = lum / lum.mean()
        for M_, mw, mh, kind in ((out, tw, th, "n"), (AO2, ow, oh, "o")):
            k = mw / 1024.0; X0, Y0, X1, Y1 = int(x0 * k), int(y0 * k), int((x0 + w) * k), int((y0 + hh) * k)
            Hs = np.asarray(Image.fromarray(Hh.astype(np.float32), mode="F").resize((X1 - X0, Y1 - Y0), Image.BILINEAR))
            if kind == "n":
                gx = np.gradient(Hs, axis=1) / max(k, 1e-6) * 1.2; gy = np.gradient(Hs, axis=0) / max(k, 1e-6) * 0.6
                nn = np.dstack([-gx, -gy, np.ones_like(gx)]); nn /= np.linalg.norm(nn, axis=2, keepdims=True)
                M_[Y0:Y1, X0:X1] = (nn * 0.5 + 0.5) * 255; fix[Y0:Y1, X0:X1] = True
            else:
                t_ = np.clip((Hs - Hs.min()) / max(Hs.max() - Hs.min(), 1e-6), 0, 1)
                M_[Y0:Y1, X0:X1] = (255 * (lo + (hi - lo) * t_))[:, :, None]; ao_fix[Y0:Y1, X0:X1] = True
    save_like(AOim, AO2, ao_fix, dst_ao)
    # 5. pass 4c: the chest strap (ysabeau_strap.py painted it texel by texel: a near-black band, 1-texel tan edges and a dark
    # stitch line inside them). The game ships the albedo as ETC1S (one colour line per 4x4 block): the 1-texel tan edges came
    # out as dotted lilac lines and the dark fill took the corset's colour, so the band read as two pale stitched lines that
    # met at the waist (real build 229 / 253 / 243). Repainted over it, 5 mm wider each side (covers the old edges): a warm
    # leather fill and edges of the same hue, only lighter, over 1.5 texels with a soft (anti-aliased) boundary, no stitch line.
    SP0, SP1 = np.array([-0.125, 1.43]), np.array([0.135, 1.00]); BUCKLE_Y, BW, BH = 1.395, 0.030, 0.026   # as in ysabeau_strap.py
    ALim = Image.open(src_alb); ALim.load(); AL = np.asarray(ALim.convert("RGB")).astype(float); lh, lw = AL.shape[:2]
    sbw = np.array([sum(h.W[i][k] for k in range(4) if names[h.J[i][k]].startswith("sb_")) for i in range(len(V))])
    wing = np.zeros(lab.max() + 1, bool)
    for fi in np.where((sbw[F] > 0.01).any(1))[0]: wing[lab[fi]] = True
    TORSO = ["pelvis", "spine_01", "spine_02", "spine_03", "clavicle_r", "clavicle_l"]
    uvp = h.UV[F] * 1024; in_hair = np.zeros(len(F), bool)
    for (x0, y0, w, hh) in (RECT_LIT, RECT_DARK):
        in_hair |= ((uvp[:, :, 0] > x0 - 2) & (uvp[:, :, 0] < x0 + w + 2) & (uvp[:, :, 1] > y0 - 2) & (uvp[:, :, 1] < y0 + hh + 2)).any(1)
    cand = np.where(np.isin(dom[F], TORSO).all(1) & ~wing[lab] & ~in_hair)[0]   # not the face locks' ends (spine_03, hair texels)
    by, bx, bp, _, bpx = raster_pts(V, h.UV, F, cand, lw, lh, 0.15)
    d_ = (SP1 - SP0) / np.linalg.norm(SP1 - SP0); n2 = np.array([-d_[1], d_[0]]); Ls = float(np.linalg.norm(SP1 - SP0))
    xy = bp[:, :2] - SP0; along = xy @ d_; across = np.abs(xy @ n2)
    BC = SP0 + d_ * ((BUCKLE_Y - SP0[1]) / d_[1]); rel = bp[:, :2] - BC
    buckle = (bp[:, 2] > 0) & (np.abs(rel @ d_) <= BH) & (np.abs(rel @ n2) <= BW)
    HALF, EDGE = 0.032, 0.010
    # pass 4g: the card's dark brown, low saturation, edges a little darker, both just above the dark-lift band (the shader lifts dark paint with the blurred jerkin hue: the old fill read
    # red-orange in game and the lighter edges as thin pale lines)
    FILL, EDGEC = np.array([84.0, 66.0, 50.0]), np.array([74.0, 58.0, 44.0])
    px = np.maximum(bpx, 1e-4)
    cov = np.clip((HALF - across) / px + 0.5, 0, 1) * ((along >= -0.02) & (along <= Ls + 0.02)) * ~buckle
    ed = np.clip((across - (HALF - EDGE)) / px + 0.5, 0, 1)
    colr = FILL[None] * (1 - ed[:, None]) + EDGEC[None] * ed[:, None]
    grain = 1.0 + 0.05 * np.sin(bx * 0.9) * np.cos(by * 1.3)
    m = cov > 0
    AL2 = AL.copy(); AL2[by[m], bx[m]] = AL[by[m], bx[m]] * (1 - cov[m, None]) + colr[m] * grain[m, None] * cov[m, None]
    al_fix = np.zeros((lh, lw), bool); al_fix[by[m], bx[m]] = True
    save_like(ALim, AL2, al_fix, dst_alb)
    print(f"[body] forehead: AO -> cheek level {ao_ref:.0f} on {int(ao_fix.sum())} AO texels; normal flat above the brows; "
          f"hair strand relief in the normal and AO maps; strap repainted on {int(m.sum())} texels (band {2 * HALF * 100:.1f} cm)")
    ndst = dst[:-4] + "_normal.jpg"
    # paste into the source image object and save with its own tables, so the other blocks decode as before
    msk = Image.fromarray((fix * 255).astype(np.uint8)); im.paste(Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).convert(im.mode), (0, 0), msk)
    im.save(ndst, quality="keep", subsampling="keep", progressive=bool(im.info.get("progressive")), optimize=True)
    after = np.asarray(Image.open(ndst).convert("RGB")).astype(int); diff = np.abs(after - Nm).max(2)
    print(f"[body] neck filler skin texel {(skin_uv * [aw, ah]).round().astype(int).tolist()} colour {best[2].round().astype(int).tolist()}")
    print(f"[body] neck filler: {len(nV)} verts, {len(nF)} faces (closed, outward), top r {r_top.min():.3f}-{r_top.max():.3f}, "
          f"bottom r {r_bot.min():.3f}-{r_bot.max():.3f}; verts {n_old} -> {n_old + len(nV)}")
    print(f"[body] normal map: {int(fix.sum())} ridge texels set to the corset median {med.round().astype(int).tolist()} "
          f"(of {int(m_sel.sum())} centre texels); elsewhere mean diff {diff[~m_sel].mean():.3f}, share > 8: {(diff[~m_sel] > 8).mean():.5f}")

    # checks on the written file
    h2 = G.Hero(dst); P2, _ = h2.skin()
    assert np.abs(P2 - h2.V).max() < 2e-4, ("rest skin moved", float(np.abs(P2 - h2.V).max()))
    j2, bb2 = G.load(dst)
    same = np.array_equal(vertex_rows(j2, bb2)[:n_old], raw0) and np.array_equal(h2.F[:len(F)], F)
    assert same, "an old vertex, weight, UV or face changed"
    print(f"[body] old geometry identical: {same}")


if __name__ == "__main__":
    main()
