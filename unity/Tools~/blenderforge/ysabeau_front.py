"""Ysabeau's front: the corset's centre seam and an open V collar (run after ysabeau_look.py, same 6 args):

    python ysabeau_front.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

1. The pale line that crossed the strap at the waist (real builds 056 / 068 / 080). The corset's centre front is two
   separate UV strips 20 cm long and under 2 texels wide (charts of 7 faces each). Bilinear and mip sampling reach the
   texels round such a sliver, which belong to other charts (pale ones beside it), so the seam drew a thin pale line down
   the corset; from the battle and hero cameras the curved centre line reads as a diagonal crossing the strap (an X).
   Each strip is moved to a free block of the atlas 6 texels wide and painted there from the corset texels nearest to
   each point in 3D (strap included), so its samples see only its own colour.
2. An open V collar as on her card: the jerkin's collar ring and the chest under it are painted skin inside a V (apex
   10 cm under the collar top), with a dark leather edge 1.2 cm wide and dark ends on the ring's lip; AO and normal map
   are evened there. The ring's sliver charts (under 3 texels wide) that cross the V move to free padded blocks, and
   the ring charts wholly inside the V point at one plain skin block, so no neighbouring dark texel draws the ring
   across the throat. The ring is not cut open (CUT_X=0): opening it showed the sleeves and the sky through the jerkin
   in posed frames.
Only the UVs of those charts change (their vertices are not shared with any other chart); positions, normals,
weights and faces stay byte for byte."""
import sys, os, shutil, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like
from ysabeau_look import push_pull, used_mask

SKIN_EDGE = np.array([66.0, 44.0, 28.0])      # dark leather edge of the V
APEX_Y, TOP_Y, HALF_TOP = 1.405, 1.53, 0.050   # V apex height, collar top, half width of the V at y 1.505
EDGE_W = 0.012
PAINT_V = os.environ.get("PAINT_V", "0") == "1"   # pass 4e painted V (rejected at close-up: blocky); pass 4f: ysabeau_vneck.py
CUT_X = float(os.environ.get("CUT_X", "0"))   # 0: the ring is not opened (cutting it showed through to the sleeves and background in posed frames)


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V, F, UV = h.V, h.F, h.UV
    lab = G.components(F, G.weld(V)); ch = G.components(F, np.arange(len(V)))
    fc = V[F].mean(1)
    tor = None
    for c in np.unique(lab):
        fs = np.nonzero(lab == c)[0]; v = np.unique(F[fs]); P = V[v]
        if len(v) > 1000 and 1.50 < P[:, 1].max() < 1.53 and P[:, 1].min() < 1.0 and abs(P[:, 0].mean()) < 0.02: tor = c
    assert tor is not None, "torso island"
    tf = np.nonzero(lab == tor)[0]

    ALim = Image.open(src_alb); ALim.load(); AL = np.asarray(ALim.convert("RGB")).astype(float); lh, lw = AL.shape[:2]
    AOim = Image.open(src_ao); AOim.load(); AO = np.asarray(AOim.convert("RGB")).astype(float); oh, ow = AO.shape[:2]
    nsrc = src[:-4] + "_normal.jpg"; NMim = Image.open(nsrc); NMim.load(); NM = np.asarray(NMim.convert("RGB")).astype(float); nh_, nw = NM.shape[:2]
    ao_even = float(np.median(AO[AO[:, :, 0] > 120, 0]))

    # ---- 1. seam strips ----
    strips = []
    for k in np.unique(ch[tf]):
        fs = np.nonzero(ch == k)[0]; v = np.unique(F[fs]); u = UV[v] * [lw, lh]; ext = u.max(0) - u.min(0); P = V[v]
        if ext.min() < 2.5 and np.ptp(P[:, 1]) > 0.15 and np.abs(P[:, 0]).max() < 0.02 and P[:, 2].min() > 0.05:
            others = np.setdiff1d(np.arange(len(F)), fs)
            assert not np.isin(v, F[others]).any(), "a seam strip shares a vertex"
            strips.append((fs, v))
    assert len(strips) == 2, ("centre seam strips", len(strips))
    # the collar ring's sliver charts (under 3 texels wide) that cross the V: their samples blend in neighbouring charts,
    # so the V paint cannot hold on them (a dark/pale line stayed across the throat); they move to free blocks too
    slope0 = (1.505 - APEX_Y) / HALF_TOP
    dv = ((V[:, 1] - APEX_Y) - slope0 * np.abs(V[:, 0])) / np.hypot(1, slope0)
    vin = (dv > 0.004) & (V[:, 2] > -0.035) & (V[:, 1] > 1.44)
    vnear = (dv > -0.02) & (V[:, 2] > -0.035) & (V[:, 1] > 1.44)
    n_collar = 0
    for k in (np.unique(ch[tf]) if PAINT_V else []):
        fs = np.nonzero(ch == k)[0]; v = np.unique(F[fs]); u = UV[v] * [lw, lh]; ext = u.max(0) - u.min(0)
        if ext.min() < 3 and vnear[v].any() and not vin[v].all() and ext.max() > 2 and V[v, 1].min() > 1.46:
            strips.append((fs, v)); n_collar += 1
    used = used_mask(V, UV, F, np.arange(len(F)), lw, lh)
    # reference colours: the torso's own texels near the centre front, by 3D point
    strip_f = np.concatenate([fs for fs, _ in strips])
    near = np.setdiff1d(tf[(np.abs(fc[tf, 0]) < 0.12) & (fc[tf, 2] > -0.04) & (fc[tf, 1] > 1.0)], strip_f)
    ry, rx, rp, _, _ = raster_pts(V, UV, F, near, lw, lh, 0.0); rcol = AL[ry, rx]
    newUV = UV.copy(); AL2 = AL.copy(); occupied = used.copy()
    for fs, v in strips:
        u = UV[v] * [lw, lh]; u0 = u.min(0); ext = u.max(0) - u.min(0)
        long_ax = int(np.argmax(ext)); Wt, Ht = 6, int(np.ceil(ext[long_ax])) + 1; pad = 3
        bw, bh = (Wt, Ht) if long_ax == 1 else (Ht, Wt)
        found = None
        for y0 in range(8, lh - bh - 2 * pad - 8, 2):
            for x0 in range(8, lw - bw - 2 * pad - 8, 2):
                if not occupied[y0:y0 + bh + 2 * pad, x0:x0 + bw + 2 * pad].any(): found = (x0 + pad, y0 + pad); break
            if found: break
        assert found, "no free atlas block"
        occupied[found[1] - pad:found[1] + bh + pad, found[0] - pad:found[0] + bw + pad] = True
        t = (u - u0) / np.maximum(ext, 1e-6)
        nu = np.zeros_like(u)
        if long_ax == 1: nu[:, 0] = found[0] + 0.5 + t[:, 0] * (Wt - 1); nu[:, 1] = found[1] + 0.5 + t[:, 1] * (Ht - 1)
        else: nu[:, 0] = found[0] + 0.5 + t[:, 0] * (Ht - 1); nu[:, 1] = found[1] + 0.5 + t[:, 1] * (Wt - 1)
        newUV[v] = nu / [lw, lh]
        # paint the block (and its padding) from the nearest corset texel in 3D
        sy, sx, sp, _, _ = raster_pts(V, newUV, F, fs, lw, lh, 0.8)
        for i in range(len(sy)):
            q = int(np.argmin(((rp - sp[i]) ** 2).sum(1))); AL2[sy[i], sx[i]] = rcol[q]
        for M_, mw, mh, val in ((AO, ow, oh, ao_even), (NM, nw, nh_, None)):
            k_ = mw / lw; X0, Y0 = int((found[0] - pad) * k_), int((found[1] - pad) * k_); X1, Y1 = int(np.ceil((found[0] + bw + pad) * k_)), int(np.ceil((found[1] + bh + pad) * k_))
            M_[Y0:Y1, X0:X1] = val if val is not None else np.array([128.0, 128.0, 255.0])
    # charts of the collar that lie wholly inside the V (the ring's lower step at the throat is several slivers under
    # 2 texels wide): all their UVs go to the centre of one free 8x8 block, painted plain skin below, so no neighbouring
    # chart's dark texels can show as a line across the throat
    skin_charts = []
    for k in (np.unique(ch[tf]) if PAINT_V else []):
        fs = np.nonzero(ch == k)[0]; v = np.unique(F[fs])
        if vin[v].all(): skin_charts.append(v)
    blk = None
    for y0 in range(8, lh - 24, 2):
        for x0 in range(8, lw - 24, 2):
            if not occupied[y0:y0 + 14, x0:x0 + 14].any(): blk = (x0 + 3, y0 + 3); break
        if blk: break
    if PAINT_V: occupied[blk[1] - 3:blk[1] + 11, blk[0] - 3:blk[0] + 11] = True
    for v in skin_charts: newUV[v] = (np.array(blk) + 4.0) / [lw, lh]
    strips = strips + [(None, v) for v in skin_charts]
    # write the moved UVs into the vertex buffer (normalized uint16, interleaved)
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]; a = j["accessors"][at["TEXCOORD_0"]]
    assert a["componentType"] == 5123 and a.get("normalized"), a
    bv = j["bufferViews"][a["bufferView"]]; st = bv["byteStride"]; base = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    bb = bytearray(b)
    for _, v in strips:
        for vi in v:
            q = np.clip(np.round(newUV[vi] * 65535), 0, 65535).astype("<u2").tobytes(); o = base + vi * st; bb[o:o + 4] = q
    # the collar ring's front inside the V is opened: its faces become degenerate (the index count stays; the neck
    # filler and neck skin lie behind them). Painting alone left the ring's lip as a line across the throat.
    Pf = V[F]; slope_ = (1.505 - APEX_Y) / HALF_TOP
    dd_ = ((Pf[:, :, 1] - APEX_Y) - slope_ * np.abs(Pf[:, :, 0])) / np.hypot(1, slope_)
    cut = (lab == tor) & (Pf[:, :, 2] > -0.035).all(1) & (np.abs(Pf[:, :, 0]) < CUT_X).all(1) & ((Pf[:, :, 1] > 1.478).all(1) & (dd_.mean(1) > 0.003) & (dd_ > -0.012).all(1) | (Pf[:, :, 1] > 1.474).all(1) & (dd_ > 0.01).all(1))
    assert cut.sum() <= 40, ("collar front faces", int(cut.sum()))
    ia = j["accessors"][j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["indices"]]; assert ia["componentType"] == 5123
    ibv = j["bufferViews"][ia["bufferView"]]; ib = ibv.get("byteOffset", 0) + ia.get("byteOffset", 0)
    for fi in np.nonzero(cut)[0]:
        o = ib + fi * 6; bb[o:o + 6] = np.array([F[fi, 0]] * 3, "<u2").tobytes()
    G.save(dst, j, bytes(bb))

    # ---- 2. open V collar ----
    if PAINT_V:
        hv_skin = []
        for c in np.unique(lab):
            fs = np.nonzero(lab == c)[0]; v = np.unique(F[fs])
            if len(v) == 1316 and 1.46 < V[v, 1].min() < 1.49: hv_skin = fs
        sy_, sx_, sp_, _, _ = raster_pts(V, UV, F, hv_skin, lw, lh, 0.0)
        neck = (sp_[:, 1] > 1.49) & (sp_[:, 1] < 1.54) & (sp_[:, 2] > 0.0)
        skin = np.median(AL[sy_[neck], sx_[neck]], 0)
        cf = tf[(fc[tf, 2] > -0.04) & (fc[tf, 1] > APEX_Y - 0.03)]
        movedf = np.isin(np.arange(len(F)), np.concatenate([fs for fs, _ in strips if fs is not None]))
        def rast(tw_, th_):   # moved slivers sit in padded blocks: paint them generously; elsewhere stay inside the chart
            a_ = raster_pts(V, newUV, F, cf[movedf[cf]], tw_, th_, 0.8); b_ = raster_pts(V, newUV, F, cf[~movedf[cf]], tw_, th_, 0.15)
            return [np.concatenate([x_, y_]) for x_, y_ in zip(a_, b_)]
        vy, vx, vp, _, vpx = rast(lw, lh)
        slope = (1.505 - APEX_Y) / HALF_TOP
        dsg = ((vp[:, 1] - APEX_Y) - slope * np.abs(vp[:, 0])) / np.hypot(1, slope)     # > 0 inside the V
        front = np.clip((vp[:, 2] + 0.035) / 0.02, 0, 1)
        px = np.maximum(vpx, 1e-4)
        inside = np.clip(dsg / px + 0.5, 0, 1) * front
        edge = np.clip((dsg + EDGE_W) / px + 0.5, 0, 1) * front * (1 - inside)
        m = (inside + edge) > 0
        col = AL2[vy, vx]
        col = col * (1 - edge[:, None]) + SKIN_EDGE * edge[:, None]
        col = col * (1 - inside[:, None]) + skin * inside[:, None]
        AL2[vy[m], vx[m]] = col[m]
        AL2[blk[1] - 3:blk[1] + 11, blk[0] - 3:blk[0] + 11] = skin
        # the collar ring's top lip where it ends at the V: dark leather like the V edge (skin there read as a pale tick)
        lipf = np.nonzero((lab == tor) & ~cut & (Pf[:, :, 1] > 1.478).all(1) & (Pf[:, :, 2] > -0.035).all(1) & (dd_.max(1) > -0.025) & (dd_.min(1) < 0.004))[0]
        ly, lx, _, _, _ = raster_pts(V, newUV, F, lipf[~movedf[lipf]], lw, lh, 0.15); AL2[ly, lx] = SKIN_EDGE
        ly, lx, _, _, _ = raster_pts(V, newUV, F, lipf[movedf[lipf]], lw, lh, 0.8); AL2[ly, lx] = SKIN_EDGE
        k_ = ow / lw; AO[int((blk[1] - 3) * k_):int(np.ceil((blk[1] + 11) * k_)), int((blk[0] - 3) * k_):int(np.ceil((blk[0] + 11) * k_))] = ao_even
        k_ = nw / lw; NM[int((blk[1] - 3) * k_):int(np.ceil((blk[1] + 11) * k_)), int((blk[0] - 3) * k_):int(np.ceil((blk[0] + 11) * k_))] = [128.0, 128.0, 255.0]
        for M_, mw, mh, val in ((AO, ow, oh, None), (NM, nw, nh_, None)):
            yy, xx, pp, _, _ = rast(mw, mh)
            d2 = ((pp[:, 1] - APEX_Y) - slope * np.abs(pp[:, 0])) / np.hypot(1, slope); w = np.clip((d2 + EDGE_W) / 0.008, 0, 1) * np.clip((pp[:, 2] + 0.035) / 0.02, 0, 1)
            tgt = np.array([ao_even] * 3) if M_ is AO else np.array([128.0, 128.0, 255.0])
            M_[yy, xx] = M_[yy, xx] * (1 - w[:, None]) + tgt * w[:, None]

    used2 = used_mask(V, newUV, F, np.arange(len(F)), lw, lh) | occupied & ~used
    AL2 = push_pull(AL2, used_mask(V, newUV, F, np.arange(len(F)), lw, lh) | (occupied & ~used))
    full = lambda a_: np.ones(a_.shape[:2], bool)
    save_like(ALim, AL2, full(AL2), dst_alb); save_like(AOim, AO, full(AO), dst_ao); save_like(NMim, NM, full(NM), dst[:-4] + "_normal.jpg")
    g = src[:-4] + "_glow.png"
    if os.path.exists(g): shutil.copyfile(g, dst[:-4] + "_glow.png")
    # checks: only the strips' UVs changed
    h2 = G.Hero(dst)
    assert np.array_equal(h2.F[~cut], F[~cut]) and (h2.F[cut] == h2.F[cut][:, :1]).all() and np.allclose(h2.V, V) and np.allclose(h2.N, h.N) and np.allclose(h2.W, h.W)
    ch_v = np.nonzero(np.abs(h2.UV - UV).max(1) > 1e-6)[0]
    assert np.isin(ch_v, np.concatenate([v for _, v in strips])).all()
    print(f"[front] seam strips 2, collar slivers moved {n_collar}, collar charts to skin {len(skin_charts)}, faces moved to free 6-texel blocks ({len(ch_v)} UVs); collar front: {int(cut.sum())} faces opened,; "
          f"V painted: {PAINT_V}")


if __name__ == "__main__":
    main()
