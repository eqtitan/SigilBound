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
from ysabeau_hair import set_geometry, vertex_rows, smooth, unit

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
        r = r_top * (1 - s) + r_bot * s
        rows.append(np.c_[AXIS[0] + np.sin(ang) * r, np.full(COLS, y), AXIS[1] + np.cos(ang) * r])
    ring = np.array(rows)                                                     # (ROWS+1, COLS, 3)
    nV = np.r_[ring.reshape(-1, 3), [[AXIS[0], Y_TOP + 0.004, AXIS[1]]], [[AXIS[0], Y_BOT - 0.004, AXIS[1]]]]
    ct, cb = len(nV) - 2, len(nV) - 1; idx = lambda k, c: k * COLS + c % COLS; nF = []
    for k in range(ROWS):
        for c in range(COLS):
            a, b_, c2, d = idx(k, c), idx(k, c + 1), idx(k + 1, c + 1), idx(k + 1, c)
            nF += [(a, d, c2), (a, c2, b_)]
    for c in range(COLS):
        nF += [(ct, idx(0, c + 1), idx(0, c)), (cb, idx(ROWS, c), idx(ROWS, c + 1))]
    nF = np.array(nF)
    # outward: the side faces' normals point away from the axis
    fn = np.cross(nV[nF[:, 1]] - nV[nF[:, 0]], nV[nF[:, 2]] - nV[nF[:, 0]]); cen = nV[nF].mean(1)
    rad = np.c_[cen[:, 0] - AXIS[0], 0 * cen[:, 0], cen[:, 2] - AXIS[1]]
    side = np.arange(len(nF)) < 2 * ROWS * COLS
    if ((fn * rad).sum(1)[side] < 0).mean() > 0.5: nF = nF[:, ::-1]; fn = -fn
    assert ((fn * rad).sum(1)[side] > 0).all(), "filler faces not outward"
    vol = float((nV[nF[:, 0]] * np.cross(nV[nF[:, 1]], nV[nF[:, 2]])).sum() / 6); assert vol > 0, "filler not closed outward"
    # normals: radial (soft tube), caps up / down
    nN = np.zeros_like(nV); d2 = nV[:, [0, 2]] - AXIS; nN[:, 0] = d2[:, 0]; nN[:, 2] = d2[:, 1]
    nN[ct] = (0, 1, 0); nN[cb] = (0, -1, 0); nN /= np.maximum(np.linalg.norm(nN, axis=1, keepdims=True), 1e-9)

    # texels and weights from the skin above (neck skin vertices at y 1.50-1.56) and the collar around
    sk = hv[(V[hv, 1] > 1.50) & (V[hv, 1] < 1.56)]; ck = tv[(V[tv, 1] > 1.44) & (np.hypot(V[tv, 0] - AXIS[0], V[tv, 2] - AXIS[1]) < 0.13)]
    def nearest(pool, p):
        return pool[np.argmin(((V[pool] - p) ** 2).sum(1))]
    # one skin texel for the whole tube: neighbouring neck vertices sit on different atlas islands (copying their UVs
    # striped the tube); the texel is the most even-coloured spot among the neck-front vertices' own texels
    A = np.asarray(Image.open(src_alb).convert("RGB")).astype(float); ah, aw = A.shape[:2]; best = None
    for v in sk[(V[sk, 2] > -0.03)]:
        tx, ty = int((h.UV[v, 0] % 1) * aw), int((h.UV[v, 1] % 1) * ah)
        if not (6 <= tx < aw - 6 and 6 <= ty < ah - 6): continue
        patch = A[ty - 6:ty + 7, tx - 6:tx + 7].reshape(-1, 3); sc = patch.std(0).sum()
        if best is None or sc < best[0]: best = (sc, h.UV[v].copy(), patch.mean(0))
    skin_uv = best[1]
    nUV = np.zeros((len(nV), 2)); nJ = np.zeros((len(nV), 4), int); nW = np.zeros((len(nV), 4))
    for i, p in enumerate(nV):
        c = i % COLS if i < ct else None
        top = ring[0, c] if c is not None else p
        s_ = nearest(sk, top + np.r_[0, 0.015, 0]); nUV[i] = skin_uv
        k = i // COLS if i < ct else (0 if i == ct else ROWS)
        wb = float(smooth(0.3, 1.0, k / ROWS))
        ws = {}
        for src_v, w in ((s_, 1 - wb), (nearest(ck, p), wb)):
            for jj, ww in zip(h.J[src_v], h.W[src_v]):
                if ww > 0: ws[int(jj)] = ws.get(int(jj), 0) + w * ww
        top4 = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s4 = sum(w for _, w in top4)
        nJ[i] = [jj for jj, _ in top4] + [0] * (4 - len(top4)); nW[i] = [w / s4 for _, w in top4] + [0.0] * (4 - len(top4))

    n_old = len(V); raw0 = vertex_rows(j, b)
    j.setdefault("extras", {}).setdefault("sb_patches", []).append("ysabeau_neck_filler")
    b2 = set_geometry(j, b, np.r_[V, nV], np.r_[h.N, nN], np.r_[h.UV, nUV], np.r_[h.J, nJ], np.r_[h.W, nW], np.r_[F, nF + n_old], (), raw0)
    G.save(dst, j, b2)
    shutil.copyfile(src_alb, dst_alb); shutil.copyfile(src_ao, dst_ao)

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
    ndst = dst[:-4] + "_normal.jpg"
    # paste into the source image object and save with its own tables, so the other blocks decode as before
    msk = Image.fromarray((fix * 255).astype(np.uint8)); im.paste(Image.fromarray(out.astype(np.uint8)).convert(im.mode), (0, 0), msk)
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
