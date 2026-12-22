"""Ysabeau, body pass 7 (L367), after ysabeau_bodyfit.py and ysabeau_facetrim.py: patches the GLB and its maps IN PLACE, once.
  python ysabeau_legcalm.py HERO.glb HERO_albedo.jpg HERO_ao.jpg [HERO_normal.jpg]

Wing vertices and wing texels are never touched (asserted). What it does, and why:
  - Leggings: their triangles lay as hundreds of 2-face charts all over the atlas, so they could not take the calm-edge
    switch (HeroModels.CalmEdgeOf, shader _CalmRect, L454), which works on ONE UV rect that holds nothing else. They move
    to two charts (front and back projection) in one free block that is its own mirror (1 - v); the
    paint is baked from the old texels. The script prints the rect for HeroModels.CalmEdgeOf (Tests~/CalmEdgeTests checks
    it against the model).
  - Collar: the head's skin ends in a zig-zag of triangles lying on the neck piece, each with ONE texel of its own (the
    mouth's fault again), so the teeth showed paler than the neck. The head's neck triangles and the neck piece now share
    one flat swatch texel and one AO value, and the teeth sit 3 mm under the neck piece with its normals, so the skin
    ends on one even line. The face chart's lowest rows fade to the swatch's tone.
  - Lips: narrower and fuller, and each lip's thickness runs out to nothing at its corner, so no thin dark stroke runs
    on past the lips."""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from scipy.ndimage import binary_dilation, distance_transform_edt, gaussian_filter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like
from ysabeau_facetrim import ss, unit, texels, hsv, slit, lips as lips_old, SC, FX, FY0, FY1, LIP_UP, LIP_LOW

LEG_SCALES = (220.0, 200.0, 182.0, 165.0, 150.0, 135.0)   # leggings charts: texels per metre, finest that fits (they had 182)
LIP_WU, LIP_WL = 0.0255, 0.0225              # half-widths of upper and lower lip (the mesh's mouth corners are at 0.033)


def lips(x, y):
    ax = np.abs(x); e = 0.0010; s = slit(x)
    tu = 0.0100 * np.clip(1 - (ax / LIP_WU) ** 2, 0, 1) ** 0.8 - 0.0014 * np.exp(-(x / 0.004) ** 2)
    tl = 0.0135 * np.clip(1 - (ax / LIP_WL) ** 2, 0, 1) ** 0.7
    up = ss(-e, e, s + tu - y) * ss(-e, e, y - s) * ss(0.0005, 0.0025, tu)
    low = ss(-e, e, y - (s - tl)) * ss(-e, e, s - y) * ss(0.0005, 0.0025, tl)
    return up, low


def main():
    glb, alb_p, ao_p = sys.argv[1:4]
    nm_p = sys.argv[4] if len(sys.argv) > 4 else alb_p.replace("_albedo", "_normal")
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_facetrim"), "run ysabeau_facetrim.py first"
    assert not ex.get("ysabeau_legcalm"), "this GLB already has this pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); nv0 = len(V)
    V0, UV0, F0 = V.copy(), UV.copy(), F.copy()
    lab = G.components(F, G.weld(V))
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    pick = lambda test: [c for c, (lo, hi, n) in comp.items() if test(lo, hi, n)]
    head = pick(lambda lo, hi, n: n > 800 and lo[1] < 1.50 and hi[1] > 1.75 and hi[2] > 0.10 and lo[0] < -0.08 and 0.08 < hi[0] < 0.12)
    neck = pick(lambda lo, hi, n: 300 < n < 600 and lo[1] > 1.44 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2 and hi[2] < 0.03)
    pants = pick(lambda lo, hi, n: n > 800 and lo[1] < 0.5 and 1.0 < hi[1] < 1.1 and hi[0] - lo[0] < 0.5)
    wings = pick(lambda lo, hi, n: hi[0] - lo[0] > 0.3 and hi[1] - lo[1] > 0.5 and hi[2] < 0)
    assert len(head) == 1 and len(neck) == 1 and len(pants) == 1 and len(wings) >= 1, (head, neck, pants, wings)
    head, neck, pants = head[0], neck[0], pants[0]
    fnr = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn = unit(fnr); fc = V[F].mean(1)

    im = Image.open(alb_p); im.load(); AL = np.asarray(im.convert("RGB")).astype(float); H, W = AL.shape[:2]
    ia = Image.open(ao_p); ia.load(); AO = np.asarray(ia.convert("L")).astype(float); ah, aw = AO.shape; ka = W // aw
    A2 = AL.copy(); O2 = AO.copy(); ch = np.zeros((H, W), bool); cha = np.zeros((ah, aw), bool)
    uvp = UV[F] * [W, H]; uvc = uvp.mean(1)
    point = (np.abs(uvp[:, 1] - uvp[:, 0]).max(1) < 1e-6) & (np.abs(uvp[:, 2] - uvp[:, 0]).max(1) < 1e-6)

    cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
    for t in uvp: dr.polygon([tuple(p) for p in t], fill=255, outline=255)
    used = np.asarray(cv) > 0
    for f in np.nonzero(point)[0]:
        x0, y0 = int(round(uvp[f, 0, 0])) - 8, int(round(uvp[f, 0, 1])) - 8
        if x0 >= 0 and y0 >= 0 and AL[y0 + 3:y0 + 13, x0 + 3:x0 + 13].reshape(-1, 3).std(0).max() < 6: used[y0:y0 + 16, x0:x0 + 16] = True
    wing_tex = np.zeros((H, W), bool)
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(np.isin(lab, wings))[0], W, H); wing_tex[wy, wx] = True
    busy = binary_dilation(used, iterations=4)
    def mcu(m):   # the 16 px JPEG blocks a mask touches: a changed texel re-encodes its whole block
        return np.kron(m.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))
    wing_mcu = mcu(wing_tex)
    def free_block(bw, bh):
        ii = np.pad(np.cumsum(np.cumsum(busy, 0), 1), ((1, 0), (1, 0)))
        s = ii[bh:, bw:] - ii[:-bh, bw:] - ii[bh:, :-bw] + ii[:-bh, :-bw]
        for by, bx in np.argwhere(s == 0):
            if by % 16 == 0 and bx % 16 == 0 and not wing_mcu[by:by + bh, bx:bx + bw].any(): return int(bx), int(by)   # whole JPEG blocks of its own
        raise AssertionError("no free atlas block")

    # ================= the face chart: where it is; the old lips out, the new ones in =================
    hv = np.unique(F[lab == head]); cx_ = np.round(UV[hv, 0] * W - 4 - (V[hv, 0] + FX) * SC, 1); cy_ = np.round(UV[hv, 1] * H - 4 - (FY1 - V[hv, 1]) * SC, 1)
    vals, cnt = np.unique(np.c_[cx_, cy_], axis=0, return_counts=True); fx0, fy0 = map(int, np.round(vals[np.argmax(cnt)]))
    assert cnt.max() > 300, "face chart not found"
    bw, bh = int(2 * FX * SC) + 8, int((FY1 - FY0) * SC) + 8
    gy, gx = np.mgrid[0:bh, 0:bw]; qx = (gx + 0.5 - 4) / SC - FX; qy = FY1 - (gy + 0.5 - 4) / SC
    tex = AL[fy0:fy0 + bh, fx0:fx0 + bw].copy()
    uo, lo_ = lips_old(qx, qy); hole = binary_dilation((uo + lo_) > 0.02, iterations=4)
    wgt = (~hole).astype(float); fill = np.stack([gaussian_filter(tex[..., k] * wgt, 7.0) for k in range(3)], -1) / np.maximum(gaussian_filter(wgt, 7.0), 1e-6)[..., None]
    soft = gaussian_filter(hole.astype(float), 1.5)[..., None]; tex = tex * (1 - soft) + fill * soft
    up_, low_ = lips(qx, qy)
    tex = tex * (1 - 0.9 * up_[..., None]) + LIP_UP * 0.9 * up_[..., None]
    tex = tex * (1 - 0.8 * low_[..., None]) + LIP_LOW * 0.8 * low_[..., None]

    # ================= collar: the head's neck triangles and the neck piece share one flat texel =================
    in_chart = (uvc[:, 0] >= fx0) & (uvc[:, 0] < fx0 + bw) & (uvc[:, 1] >= fy0) & (uvc[:, 1] < fy0 + bh)
    nf = np.nonzero((((lab == head) & (fc[:, 1] < FY0 + 0.006)) | (lab == neck)) & ~in_chart & ~point)[0]
    ny, nx, _, _ = texels(V, UV, F, np.nonzero((lab == neck) & ~point)[0], W, H)
    ntone = np.median(AL[ny, nx], 0) if len(ny) else np.median(tex[-12:].reshape(-1, 3), 0)
    nao = float(np.median(AO[np.clip((uvc[nf, 1] / ka).astype(int), 0, ah - 1), np.clip((uvc[nf, 0] / ka).astype(int), 0, aw - 1)]))
    sx, sy = free_block(32, 32)
    A2[sy:sy + 32, sx:sx + 32] = ntone; ch[sy:sy + 32, sx:sx + 32] = True; busy[sy - 4:sy + 36, sx - 4:sx + 36] = True; used[sy:sy + 32, sx:sx + 32] = True
    O2[sy // ka:(sy + 32) // ka, sx // ka:(sx + 32) // ka] = nao; cha[sy // ka:(sy + 32) // ka, sx // ka:(sx + 32) // ka] = True
    fade = ss(FY0 + 0.020, FY0 + 0.004, qy)[..., None]; tex = tex * (1 - fade) + ntone * fade
    A2[fy0:fy0 + bh, fx0:fx0 + bw] = tex; ch[fy0:fy0 + bh, fx0:fx0 + bw] = True
    def remap(faces):
        """one copy of each vertex the faces use; returns old ids and new ids"""
        nonlocal V, N, UV, J, Wt
        old = np.unique(F[faces]); new = np.arange(len(V), len(V) + len(old)); mp = np.full(len(V), -1); mp[old] = new
        V = np.vstack([V, V[old]]); N = np.vstack([N, N[old]]); UV = np.vstack([UV, UV[old]]); J = np.vstack([J, J[old]]); Wt = np.vstack([Wt, Wt[old]])
        F[faces] = mp[F[faces]]; return old, new
    hn = nf[lab[nf] == head]; kf = np.nonzero(lab == neck)[0]
    _, new = remap(nf); UV[new] = [(sx + 16) / W, (sy + 16) / H]
    # ... and the teeth themselves go 3 mm under the neck piece and take its normals, so the skin ends on one even line
    bc = np.array([[a, b_, 4 - a - b_] for a in range(5) for b_ in range(5 - a)]) / 4.0
    kp = np.einsum("sk,fkd->fsd", bc, V[F[kf]]).reshape(-1, 3); kn_ = np.repeat(fn[kf], len(bc), axis=0); kt = cKDTree(kp)
    kv = np.unique(F[kf]); kvt = cKDTree(V[kv])
    tv = np.unique(F[hn]); d, i = kt.query(V[tv]); s = ((V[tv] - kp[i]) * kn_[i]).sum(1)
    w = ss(1.520, 1.498, V[tv, 1]) * (d < 0.015) * (s > -0.003)
    V[tv] -= kn_[i] * ((s + 0.003) * w)[:, None]
    wn = (ss(1.532, 1.505, V[tv, 1]) * (d < 0.015))[:, None]; N[tv] = unit(N[tv] * (1 - wn) + N[kv][kvt.query(V[tv])[1]] * wn)
    n_teeth = int((w > 0).sum())

    # ================= leggings: two charts in one block of their own =================
    pf = np.nonzero(lab == pants)[0]; lo, hi, _ = comp[pants]
    oy, ox, op, _ = texels(V0, UV0, F0, pf, W, H); ocol = AL[oy, ox]; otree = cKDTree(op)
    pao = float(np.median(AO[oy // ka, ox // ka]))
    # The calm rect is tested at v and at 1 - v, so its mirror must hold nothing else either. The upper half of this atlas is
    # full, so the block lies ACROSS the middle row (it is its own mirror): the charts lie on their side, legs along u, at
    # the finest scale that fits there.
    lx = None
    for leg_sc in LEG_SCALES:
        cw, chh = int((hi[1] - lo[1]) * leg_sc) + 8, int((hi[0] - lo[0]) * leg_sc) + 8; chh += chh % 2; ly = H // 2 - chh // 2
        ok = [x for x in range(8, W - 2 * cw, 4) if not busy[ly:ly + chh, x:x + 2 * cw].any() and not wing_mcu[ly:ly + chh, x:x + 2 * cw].any()]
        if ok: lx = ok[len(ok) // 2]; break
    assert lx is not None, "no free block across the atlas's middle row"
    assert not wing_tex[ly:ly + chh, lx:lx + 2 * cw].any()
    leg_new = []
    for k, sel in enumerate((pf[fn[pf, 2] >= 0], pf[fn[pf, 2] < 0])):
        _, new = remap(sel); leg_new.append(new)
        UV[new] = np.c_[(lx + k * cw + 4 + (hi[1] - V[new, 1]) * leg_sc) / W, (ly + 4 + (V[new, 0] - lo[0]) * leg_sc) / H]
        ty, tx, tp, _ = texels(V, UV, F, sel, W, H)
        d, i = otree.query(tp, k=4); w = 1.0 / np.maximum(d, 1e-4) ** 2
        A2[ty, tx] = (w[..., None] * ocol[i]).sum(1) / w.sum(1)[:, None]; ch[ty, tx] = True; used[ty, tx] = True
    blk = np.zeros((H, W), bool); blk[ly:ly + chh, lx:lx + 2 * cw] = True
    kn = used & blk; gi = distance_transform_edt(~kn, return_distances=False, return_indices=True)
    A2[blk] = A2[gi[0][blk], gi[1][blk]]; ch |= blk                                   # the whole block is leggings paint
    O2[ly // ka:-(-(ly + chh) // ka), lx // ka:-(-(lx + 2 * cw) // ka)] = pao; cha[ly // ka:-(-(ly + chh) // ka), lx // ka:-(-(lx + 2 * cw) // ka)] = True
    if os.path.exists(nm_p):
        nm = Image.open(nm_p); nm.load(); kx = nm.size[0] / W
        for (x0, y0, w_, h_) in ((lx, ly, 2 * cw, chh), (sx, sy, 32, 32)):
            nm.paste((128, 128, 255), (int(x0 * kx), int(y0 * kx), int((x0 + w_) * kx) + 1, int((y0 + h_) * kx) + 1))
        nm.save(nm_p, quality="keep", subsampling="keep", optimize=True)

    # ---- save the maps ----
    assert not (mcu(ch) & wing_tex).any(), "a wing texel would change"
    save_like(im, A2, ch, alb_p)
    ia.paste(Image.fromarray(np.clip(O2, 0, 255).astype(np.uint8)).convert(ia.mode), (0, 0), Image.fromarray((cha * 255).astype(np.uint8)))
    ia.save(ao_p, quality="keep", subsampling="keep", optimize=True)
    x1 = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1 - AL.astype(int)).max(-1)
    print(f"[legcalm] albedo: {int(ch.sum())} texels changed; largest change outside them and their JPEG blocks {int(df[~binary_dilation(ch, iterations=16)].max())}; largest change on a wing texel {int(df[wing_tex].max())}")

    # ---- the calm rect holds the leggings and nothing else, at v and at 1 - v; the wings are as they were ----
    r = (lx / W, ly / H, (lx + 2 * cw) / W, (ly + chh) / H)
    ins = (UV[:, 0] >= r[0]) & (UV[:, 0] <= r[2]) & (((UV[:, 1] >= r[1]) & (UV[:, 1] <= r[3])) | ((1 - UV[:, 1] >= r[1]) & (1 - UV[:, 1] <= r[3])))
    legv = np.concatenate(leg_new); assert set(np.nonzero(ins)[0]) == set(legv), (int(ins.sum()), len(legv))
    wv = np.unique(F0[np.isin(lab, wings)]); wfm = np.isin(lab, wings)
    assert np.array_equal(V[wv], V0[wv]) and np.array_equal(UV[wv], UV0[wv]) and np.array_equal(F[wfm], F0[wfm]) and np.array_equal(V[:nv0], V0) and np.array_equal(UV[:nv0], UV0)
    print(f"[legcalm] leggings: {len(pf)} faces in two {cw}x{chh} charts at ({lx}, {ly}), {leg_sc:.0f} texels per metre, {len(legv)} vertices; neck: {len(nf)} faces on the swatch at ({sx}, {sy}), {n_teeth} tooth vertices under the neck piece; face chart at ({fx0}, {fy0}); triangles {len(F)}")
    print(f"[legcalm] HeroModels.CalmEdgeOf rect: new Vector4({r[0]:.5f}f, {r[1]:.5f}f, {r[2]:.5f}f, {r[3]:.5f}f)   vertices inside: {len(legv)}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_legcalm"] = 1; e["ysabeau_calm_rect"] = [round(float(x), 5) for x in r]
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
