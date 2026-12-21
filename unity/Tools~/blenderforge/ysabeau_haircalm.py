"""Ysabeau, body pass 10 (L367), after ysabeau_neckfall.py: patches the GLB and its four maps IN PLACE, once.
  python ysabeau_haircalm.py HERO.glb HERO_albedo.jpg HERO_ao.jpg HERO_normal.jpg HERO_glow.png [all|walls]

Wing vertices and wing texels are never touched (asserted). What it does, and why:
  - Real build 50763800946, head shots 009-011: grey-green ragged shards behind her left ear and inside the lock by her
    right eye. They are true side walls of the hair seen edge-on, so the element rim and the sun's edge light draw them
    as edges inside the silhouette; no normal serves the front and the back at once (pass 9). The shader has one calm
    rect per hero (HeroModels.CalmEdgeOf, _CalmRect, L454) and hers holds the leggings.
  - The hair's two strand swatches move, texel for texel (whole-texel shifts in steps of 4, so the AO, normal and glow
    maps and the ETC blocks move exactly too; no resampling), into a strip directly under the leggings block, and the rect
    grows down to hold them. The shader tests v and 1 - v, so the rect stays centred on the atlas's middle row and the
    same strip above the leggings must be empty: the few charts and swatches that stood there move, texel for texel, to
    free atlas space.
  - "walls" moves only the hair triangles that are not part of the hair's outer shell (their own copy of the swatches);
    "all" moves every hair triangle. The script prints the rect for HeroModels.CalmEdgeOf (Tests~/CalmEdgeTests checks it)."""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import unit, texels

PAD = 4                 # texels kept clear around every chart
WALL_OUT = 0.035        # a hair triangle is outer shell when nothing of the hair or head lies within this of it, outwards


def main():
    glb, alb_p, ao_p, nm_p, gl_p = sys.argv[1:6]; mode = sys.argv[6] if len(sys.argv) > 6 else "all"
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_neckfall"), "run ysabeau_neckfall.py first"
    assert not ex.get("ysabeau_haircalm"), "this GLB already has this pass"
    lx0, ly0, lx1, ly1 = [int(round(x * 1024)) for x in ex["ysabeau_calm_rect"]]
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); nv0 = len(V); V0, UV0, F0 = V.copy(), UV.copy(), F.copy()
    jn = list(h.jnames); dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(nv0)])
    wingv = np.array([d.startswith("sb_3") or d.startswith("sb_7") for d in dom]); wf = wingv[F].any(1)

    maps = {}
    for key, p in (("alb", alb_p), ("ao", ao_p), ("nm", nm_p), ("gl", gl_p)):
        im = Image.open(p); im.load(); maps[key] = [im, np.asarray(im).copy(), np.zeros(im.size[::-1], bool), p]
    W, H = maps["alb"][0].size; assert (W, H) == (1024, 1024)
    uvp = UV[F] * [W, H]; lo = uvp.min(1); hi = uvp.max(1)
    point = (hi - lo).max(1) < 1e-6
    chart = np.full(len(F), -1); real = np.nonzero(~point)[0]
    chart[real] = G.components(F[real], G.weld(np.c_[UV, np.zeros(len(UV))]))

    def tri_mask(fs):
        cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
        for t in uvp[fs]: dr.polygon([tuple(p) for p in t], fill=255, outline=255)
        return np.asarray(cv) > 0
    def block_of(f):      # a point chart's flat swatch: the 16 px block around its texel
        x, y = int(round(uvp[f, 0, 0])), int(round(uvp[f, 0, 1])); m = np.zeros((H, W), bool); m[y - 8:y + 8, x - 8:x + 8] = True; return m
    used = tri_mask(np.arange(len(F)))
    pts = {}
    for f in np.nonzero(point)[0]: pts.setdefault((int(round(uvp[f, 0, 0])), int(round(uvp[f, 0, 1]))), []).append(f)
    for fs in pts.values(): used |= block_of(fs[0])
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(wf)[0], W, H); wing_tex = np.zeros((H, W), bool); wing_tex[wy, wx] = True
    wing_mcu = np.kron(wing_tex.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))

    # ---- the hair: the charts on its two strand swatches ----
    lab = G.components(F, G.weld(V))
    big = [c for c in np.unique(chart[real]) if (chart == c).sum() > 1000 and (hi[chart == c].max(0) - lo[chart == c].min(0)).max() < 120 and not wf[chart == c].any()]
    assert len(big) == 2, big
    boxes = [(lo[chart == c].min(0), hi[chart == c].max(0)) for c in big]
    inbox = lambda k: ((lo >= boxes[k][0] - 1).all(1) & (hi <= boxes[k][1] + 1).all(1) & ~wf)
    hair_k = [np.nonzero(inbox(0))[0], np.nonzero(inbox(1))[0]]; hf = np.concatenate(hair_k)
    assert not wingv[F[hf]].any() and len(hf) > 3000, len(hf)
    hair_parts = np.unique(lab[hf])

    # ---- the rect: the leggings block, grown down by the hair's strip, centred on the middle row ----
    sw = [(int(np.floor(bx[0][0])) - 3, int(np.floor(bx[0][1])) - 3, int(np.ceil(bx[1][0])) + 3, int(np.ceil(bx[1][1])) + 3) for bx in boxes]
    top = ly1 + PAD; place = []; x = lx0 + 2 * PAD
    for (x0, y0, x1, y1) in sw:
        dx = -((x0 - x) // 4) * 4; dy = -((y0 - top) // 4) * 4; place.append((dx, dy)); x = x1 + dx + 2 * PAD
    ry1 = -(-max(s[3] + d[1] for s, d in zip(sw, place)) // 4) * 4 + PAD; ry0 = H - ry1
    assert x <= lx1 and ry0 < ly0 and (ly0 + ly1) == H, (x, ry0, ry1)
    zone = np.zeros((H, W), bool); zone[ry0 - PAD:ry1 + PAD, lx0 - PAD:lx1 + PAD] = True
    legs = (lo[:, 0] >= lx0) & (hi[:, 0] <= lx1) & (lo[:, 1] >= ly0) & (hi[:, 1] <= ly1)

    # ---- whatever else stands in the rect moves out, texel for texel ----
    busy = binary_dilation(used, iterations=PAD) | zone | wing_mcu
    def shift_maps(mask, dx, dy):
        """copy the texels under mask (albedo scale) by (dx, dy) in every map; shifts are multiples of 4"""
        for key, (im, arr, chg, _) in maps.items():
            k = W // arr.shape[1] if W % arr.shape[1] == 0 else None
            if k:
                m = mask.reshape(H // k, k, W // k, k).any((1, 3)); sx, sy = dx // k, dy // k
            else:                                            # the normal map: 768, three texels for four
                s = arr.shape[1] / W; yy, xx = np.nonzero(mask); m = np.zeros(arr.shape[:2], bool)
                for oy in (0.0, 0.999):
                    for ox in (0.0, 0.999): m[np.minimum(((yy + oy) * s).astype(int), arr.shape[0] - 1), np.minimum(((xx + ox) * s).astype(int), arr.shape[1] - 1)] = True
                sx, sy = int(round(dx * s)), int(round(dy * s)); assert abs(sx - dx * s) < 1e-9 and abs(sy - dy * s) < 1e-9
            yy, xx = np.nonzero(m); maps[key][1][yy + sy, xx + sx] = arr[yy, xx]; chg[yy + sy, xx + sx] = True
    moved = []
    def move_out(faces, mask, what):
        nonlocal busy
        m = binary_dilation(mask, iterations=PAD); yy, xx = np.nonzero(m); own = binary_dilation(mask, iterations=2 * PAD)
        free = ~(busy & ~own) & ~zone & ~wing_mcu
        for dy in [d for d in range(-(yy.min() // 4) * 4 + 8, H - 8 - yy.max(), 4) if yy.min() + d > ry1 + PAD] + [d for d in range(-(yy.min() // 4) * 4 + 8, 0, 4) if yy.max() + d < ry0 - PAD]:
            for dx in range(-(xx.min() // 4) * 4 + 8, W - 8 - xx.max(), 4):
                if free[yy + dy, xx + dx].all():
                    shift_maps(m, dx, dy); vs = np.unique(F[faces]); UV[vs] += [dx / W, dy / H]
                    busy[yy + dy, xx + dx] = True; busy |= binary_dilation(np.roll(np.roll(m, dy, 0), dx, 1), iterations=PAD)
                    moved.append(f"{what} ({len(faces)} triangles) by ({dx}, {dy})"); return
        raise AssertionError(f"no free atlas space for {what}: {len(faces)} triangles, texels x {xx.min()}-{xx.max()}, y {yy.min()}-{yy.max()}; rect rows {ry0}-{ry1}")
    inz = lambda fs: zone[np.clip(lo[fs, 1].astype(int), 0, H - 1).min():np.clip(hi[fs, 1].astype(int), 0, H - 1).max() + 1,
                          np.clip(lo[fs, 0].astype(int), 0, W - 1).min():np.clip(hi[fs, 0].astype(int), 0, W - 1).max() + 1].any()
    for c in np.unique(chart[real]):
        fs = np.nonzero(chart == c)[0]
        if legs[fs].all() or np.isin(fs, hf).all() or not inz(fs): continue
        mk = tri_mask(fs)
        if not (mk & zone).any(): continue
        assert not wf[fs].any(), "a wing chart stands in the rect"
        vs = np.unique(F[fs]); oth = np.setdiff1d(np.nonzero(np.isin(F, vs).any(1))[0], fs)
        assert len(oth) == 0 or point[oth].all(), "chart shares vertices with another"
        move_out(fs, mk, "chart")
    for (px, py), fs in pts.items():
        fs = np.array(fs); mk = block_of(fs[0])
        if not (mk & zone).any(): continue
        assert not wf[fs].any()
        vs = np.unique(F[fs]); oth = np.setdiff1d(np.nonzero(np.isin(F, vs).any(1))[0], fs)
        if len(oth):                                          # a swatch vertex also used by a real chart: the point faces get their own
            old = vs; new = np.arange(len(V), len(V) + len(old)); mp = np.full(len(V), -1); mp[old] = new
            V = np.vstack([V, V[old]]); N = np.vstack([N, N[old]]); UV = np.vstack([UV, UV[old]]); J = np.vstack([J, J[old]]); Wt = np.vstack([Wt, Wt[old]])
            F[fs] = mp[F[fs]]
        move_out(fs, mk, "swatch")

    # ---- the hair's swatches into the strip; in "walls" only the triangles that are not outer shell ----
    if mode == "walls":
        fnr = np.cross(V[F[hf, 1]] - V[F[hf, 0]], V[F[hf, 2]] - V[F[hf, 0]]); fn = unit(fnr); fc = V[F[hf]].mean(1)
        from scipy.spatial import cKDTree
        shell = np.nonzero(np.isin(lab, hair_parts) | (dom[np.minimum(F, nv0 - 1)] == "Head").all(1))[0]
        bc = np.array([[a, c_, 3 - a - c_] for a in range(4) for c_ in range(4 - a)]) / 3.0
        sp = np.einsum("sk,fkd->fsd", bc, V[F[shell]]).reshape(-1, 3); tr = cKDTree(sp)
        wall = np.zeros(len(hf), bool)
        for t in (0.012, 0.02, WALL_OUT):
            d, _ = tr.query(fc + fn * t); wall |= d < t * 0.55
        sel = [hk[wall[np.searchsorted(hf, hk)]] if np.all(np.diff(hf) > 0) else None for hk in hair_k]
        if sel[0] is None:
            idx = {f: i for i, f in enumerate(hf)}; sel = [np.array([f for f in hk if wall[idx[f]]], int) for hk in hair_k]
    else:
        sel = hair_k
    n_hair_moved = 0; hair_new = []
    for (x0, y0, x1, y1), (dx, dy), fs in zip(sw, place, sel):
        m = np.zeros((H, W), bool); m[y0:y1, x0:x1] = True; shift_maps(m, dx, dy)
        old = np.unique(F[fs]); new = np.arange(len(V), len(V) + len(old)); mp = np.full(len(V), -1); mp[old] = new
        V = np.vstack([V, V[old]]); N = np.vstack([N, N[old]]); UV = np.vstack([UV, UV[old]]); J = np.vstack([J, J[old]]); Wt = np.vstack([Wt, Wt[old]])
        F[fs] = mp[F[fs]]; UV[new] += [dx / W, dy / H]; hair_new.append(new); n_hair_moved += len(fs)
    # drop the vertices nothing uses any more
    keep = np.zeros(len(V), bool); keep[F.ravel()] = True; keep[:nv0] |= wingv
    idx = np.cumsum(keep) - 1; V, N, UV, J, Wt = V[keep], N[keep], UV[keep], J[keep], Wt[keep]; F = idx[F]

    # ---- save the maps ----
    alb_im, A2, ach, _ = maps["alb"]; AL0 = np.asarray(alb_im.convert("RGB")).astype(int)
    mcu = lambda m: np.kron(m.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))
    assert not (mcu(ach) & wing_tex).any(), "a wing texel would change"
    save_like(alb_im, A2, ach, alb_p)
    for key in ("ao", "nm"):
        im, arr, chg, p = maps[key]; im.paste(Image.fromarray(arr).convert(im.mode), (0, 0), Image.fromarray((chg * 255).astype(np.uint8)))
        im.save(p, quality="keep", subsampling="keep", optimize=True)
    im, arr, chg, p = maps["gl"]; Image.fromarray(arr, im.mode).save(p, optimize=True)
    x1_ = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1_ - AL0).max(-1)
    print(f"[haircalm] albedo: {int(ach.sum())} texels written; largest change on a wing texel {int(df[wing_tex].max())}")

    # ---- the rect holds the leggings and the moved hair and nothing else, at v and at 1 - v; the wings are as they were ----
    r = (lx0 / W, ry0 / H, lx1 / W, ry1 / H)
    ins = (UV[:, 0] >= r[0]) & (UV[:, 0] <= r[2]) & (((UV[:, 1] >= r[1]) & (UV[:, 1] <= r[3])) | ((1 - UV[:, 1] >= r[1]) & (1 - UV[:, 1] <= r[3])))
    fin = ins[F]; cross = int(((fin.sum(1) > 0) & (fin.sum(1) < 3)).sum())
    legf = np.nonzero(legs)[0]; want = np.zeros(len(V), bool); want[np.unique(F[legf])] = True
    for fs in sel: want[np.unique(F[fs])] = True
    assert np.array_equal(ins, want) and cross == 0, (int(ins.sum()), int(want.sum()), cross)
    wv = np.nonzero(wingv)[0]; nw = idx[wv]
    assert np.array_equal(V[nw], V0[wv]) and np.array_equal(UV[nw], UV0[wv]) and np.array_equal(V[F[wf]], V0[F0[wf]]) and np.array_equal(UV[F[wf]], UV0[F0[wf]])
    assert np.allclose(V[F], V0[F0]) and len(F) == len(F0)
    for s in moved: print("[haircalm] moved out of the rect:", s)
    print(f"[haircalm] hair ({mode}): {n_hair_moved} of {len(hf)} triangles on the swatches at {[(s[0] + d[0], s[1] + d[1]) for s, d in zip(sw, place)]}; vertices {nv0} -> {len(V)}")
    print(f"[haircalm] HeroModels.CalmEdgeOf rect: new Vector4({r[0]:.5f}f, {r[1]:.5f}f, {r[2]:.5f}f, {r[3]:.5f}f)   vertices inside: {int(ins.sum())}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_haircalm"] = mode; e["ysabeau_calm_rect"] = [round(float(x), 5) for x in r]
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
