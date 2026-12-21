"""Ysabeau body pass 12 (after ysabeau_chestline.py): the bodice and the sleeves join the calm rect.

Real build 50793245030: a bright cream patch on her left side and back, from under the shoulder cap down the bodice, through
a third of the turntable. Tested offline with a world-fixed sun and a 24-step turn: the patch is there, it goes when the
edge light (_SigilEdge) is off and when the calm rect covers everything; so it is the same fault the leggings and the hair
had - broad cloth seen edge-on and facing the sun takes the full warm edge light.

The calm rect is one UV rect (tested at v and 1 - v). The jerkin's and the sleeves' charts are some 440 small islands spread
over the whole atlas, so the rect grows to x 0-414, y 256-768 (still centred on the middle row, so it is its own mirror) and
the atlas is repacked by whole islands, texel for texel:
  - every island and swatch in the new rect that is not calm cloth (head, hands, boots, bracers, ...) moves out, and
  - every island of the jerkin (bodice, waist cloth) and of the sleeves moves in.
A move is a shift by a multiple of 4 texels, so the albedo (1024), glow (512), AO (256) and normal map (768) all move by
whole texels and every texel keeps its value; no triangle changes shape, no vertex moves in space. Hands stay outside (skin
keeps the edge light, as her face does). No wing texel or wing vertex is touched; the wing ribs stay where they are in the
rect.

usage: python ysabeau_bodicecalm.py HERO.glb albedo ao normal glow"""
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation
from scipy.signal import fftconvolve
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import save_like
from ysabeau_facetrim import unit, texels

RECT = (0, 256, 414, 768)      # the new calm rect in albedo texels: x0, y0, x1, y1
PAD = 3                        # texels carried round every island; islands end up at least 2 * PAD apart
HAND = ("hand_", "index_", "middle_", "ring_", "pinky_", "thumb_")


def main():
    glb, alb_p, ao_p, nm_p, gl_p = sys.argv[1:6]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_chestline"), "run ysabeau_chestline.py first"
    assert not ex.get("ysabeau_bodicecalm"), "this GLB already has this pass"
    old = ex["ysabeau_calm_rect"]
    V = h.V.astype(float); UV = h.UV.astype(float).copy(); UV0 = UV.copy(); F = h.F
    jn = list(h.jnames); dom = np.array([jn[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
    wingv = np.array([d.startswith("sb_3") or d.startswith("sb_7") for d in dom]); wf = wingv[F].any(1)
    handf = np.array([d.startswith(HAND) for d in dom])[F].sum(1) >= 2

    maps = {}
    for key, p in (("alb", alb_p), ("ao", ao_p), ("nm", nm_p), ("gl", gl_p)):
        im = Image.open(p); im.load(); a = np.asarray(im).copy(); maps[key] = [im, a, np.zeros(im.size[::-1], bool), p, a.copy()]
    W, H = maps["alb"][0].size; assert (W, H) == (1024, 1024)
    uvp = UV[F] * [W, H]; lo = uvp.min(1); hi = uvp.max(1)
    point = (hi - lo).max(1) < 1e-6
    isl = np.full(len(F), -1); real = np.nonzero(~point)[0]
    isl[real] = G.components(F[real], G.weld(np.c_[UV, np.zeros(len(UV))]))

    # ---- the parts ----
    lab = G.components(F, G.weld(V)); comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    tunic = [c for c, (l, m, n) in comp.items() if n > 1200 and l[1] < 1.05 and m[1] > 1.5 and m[0] - l[0] < 0.5]
    arms = [c for c, (l, m, n) in comp.items() if n > 1500 and l[1] > 1.3 and m[1] < 1.52 and m[0] - l[0] > 0.6]
    assert len(tunic) == 1 and len(arms) == 2, (tunic, arms)
    cloth = (lab == tunic[0]) | (np.isin(lab, arms) & ~handf)
    armf = np.isin(lab, arms)

    def in_rect(r, uv):
        return (uv[..., 0] >= r[0]) & (uv[..., 0] <= r[2]) & (((uv[..., 1] >= r[1]) & (uv[..., 1] <= r[3])) | ((1 - uv[..., 1] >= r[1]) & (1 - uv[..., 1] <= r[3])))
    in_old = in_rect(old, UV[F]).all(1); assert not (in_rect(old, UV[F]).any(1) & ~in_old).any()
    x0, y0, x1, y1 = RECT; assert y0 + y1 == H
    new = (x0 / W, y0 / H, old[2], y1 / H); assert abs(old[2] * W - x1) < 0.6 and old[0] >= new[0] and old[1] >= new[1] and old[3] <= new[3]
    zone = np.zeros((H, W), bool); zone[y0:y1, x0:x1 + 1] = True

    def tri_mask(fs):
        cv = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(cv)
        for t in uvp[fs]: dr.polygon([tuple(p) for p in t], fill=255, outline=255)
        return np.asarray(cv) > 0
    def block_of(f):
        x, y = int(round(uvp[f, 0, 0])), int(round(uvp[f, 0, 1])); m = np.zeros((H, W), bool); m[max(y - 8, 0):y + 8, max(x - 8, 0):x + 8] = True; return m
    used = tri_mask(np.arange(len(F)))
    pts = {}
    for f in np.nonzero(point)[0]: pts.setdefault((int(round(uvp[f, 0, 0])), int(round(uvp[f, 0, 1]))), []).append(f)
    for fs in pts.values(): used |= block_of(fs[0])
    wy, wx, _, _ = texels(V, UV, F, np.nonzero(wf)[0], W, H); wing_tex = np.zeros((H, W), bool); wing_tex[wy, wx] = True
    mcu = lambda m: np.kron(m.reshape(H // 16, 16, W // 16, 16).any((1, 3)), np.ones((16, 16), bool))
    wing_mcu = mcu(wing_tex)
    assert not (wf & ~in_old & (hi[:, 0] >= x0 - 8) & (lo[:, 0] <= x1 + 8) & (hi[:, 1] >= y0 - 8) & (lo[:, 1] <= y1 + 8)).any(), "a wing chart stands in the new rect"

    # ---- who moves ----
    jobs = []                                   # (faces, mask, to_inside, what)
    n_isl = {"in": 0, "out": 0, "stay_in": 0, "mixed": 0}
    for c in np.unique(isl[real]):
        fs = np.nonzero(isl == c)[0]
        if wf[fs].any() or in_old[fs].all(): continue
        share = cloth[fs].mean(); is_cloth = share > 0.5
        if 0 < share < 1: n_isl["mixed"] += 1
        bx0, by0 = np.floor(lo[fs].min(0)).astype(int); bx1, by1 = np.ceil(hi[fs].max(0)).astype(int)
        inside = bx0 >= x0 + 1 and bx1 <= x1 - 1 and by0 >= y0 + 1 and by1 <= y1 - 1
        touches = bx1 >= x0 - 2 * PAD and bx0 <= x1 + 2 * PAD and by1 >= y0 - 2 * PAD and by0 <= y1 + 2 * PAD
        if is_cloth and inside: n_isl["stay_in"] += 1; continue
        if not is_cloth and not touches: continue
        vs = np.unique(F[fs]); oth = np.setdiff1d(np.nonzero(np.isin(F, vs).any(1))[0], fs)
        assert len(oth) == 0 or point[oth].all(), "an island shares vertices with another"
        jobs.append((fs, tri_mask(fs), is_cloth, ("jerkin" if (lab[fs] == tunic[0]).mean() > 0.5 else "sleeve") if is_cloth else ("hand" if armf[fs].mean() > 0.5 else "other")))
    Vn, Nn, UVn, Jn, Wn = [h.V], [h.N], [UV], [h.J], [h.W]; F = F.copy(); nv = len(V); n_split = 0
    for (px_, py_), fs in pts.items():
        fs = np.array(fs); mk = block_of(fs[0])
        if in_old[fs].all() or wf[fs].any() or not (binary_dilation(mk, iterations=2 * PAD) & zone).any(): continue
        assert not cloth[fs].any(), "a cloth swatch outside the old rect: not handled"
        vs = np.unique(F[fs]); oth = np.setdiff1d(np.nonzero(np.isin(F, vs).any(1))[0], fs)
        if len(oth):                             # a swatch vertex also used by a real chart: the point faces get their own
            mp = np.full(nv + 1, -1); mp[vs] = np.arange(nv, nv + len(vs)); nv += len(vs); n_split += len(vs)
            Vn.append(h.V[vs]); Nn.append(h.N[vs]); UVn.append(UV[vs]); Jn.append(h.J[vs]); Wn.append(h.W[vs]); F[fs] = mp[F[fs]]
        jobs.append((fs, mk, False, "swatch"))
    UV = np.vstack(UVn) if n_split else UV

    # ---- pack: evacuees first (largest first), then the cloth into the rect ----
    busy = binary_dilation(used, iterations=PAD) | wing_mcu
    edge = np.zeros((H, W), bool); edge[:4] = edge[-4:] = True; edge[:, :2] = edge[:, -4:] = True
    zin = np.zeros((H, W), bool); zin[y0 + 2:y1 - 1, x0 + 2:x1 - 1] = True
    zout = ~binary_dilation(zone, iterations=2 * PAD)
    def shift_maps(mask, dx, dy):
        """copy the texels under mask (albedo scale) by (dx, dy) in every map, from the maps as they were; multiples of 4"""
        for key, (im, arr, chg, _, src) in maps.items():
            k = W // arr.shape[1] if W % arr.shape[1] == 0 else None
            if k:
                m = mask.reshape(H // k, k, W // k, k).any((1, 3)); sx, sy = dx // k, dy // k
            else:                                # the normal map: 768, three texels for four
                s = arr.shape[1] / W; yy, xx = np.nonzero(mask); m = np.zeros(arr.shape[:2], bool)
                for oy in (0.0, 0.999):
                    for ox in (0.0, 0.999): m[np.minimum(((yy + oy) * s).astype(int), arr.shape[0] - 1), np.minimum(((xx + ox) * s).astype(int), arr.shape[1] - 1)] = True
                sx, sy = int(round(dx * s)), int(round(dy * s)); assert abs(sx - dx * s) < 1e-9 and abs(sy - dy * s) < 1e-9
            yy, xx = np.nonzero(m); arr[yy + sy, xx + sx] = src[yy, xx]; chg[yy + sy, xx + sx] = True
    moved = {"jerkin": [0, 0], "sleeve": [0, 0], "hand": [0, 0], "other": [0, 0], "swatch": [0, 0]}
    written = np.zeros((H, W), bool)
    order = sorted(range(len(jobs)), key=lambda i: (jobs[i][2], -int(jobs[i][1].sum())))
    for i in order:
        fs, mask, to_in, what = jobs[i]
        m = binary_dilation(mask, iterations=PAD); yy, xx = np.nonzero(m); ya, xa = yy.min(), xx.min(); sub = m[ya:yy.max() + 1, xa:xx.max() + 1]
        own = binary_dilation(mask, iterations=2 * PAD + 1)
        # blocked: other islands (not its own old place unless something was written there), the wrong side of the rect, the atlas edge
        blocked = (busy & ~(own & ~written)) | edge | ~(zin if to_in else zout)
        hit = fftconvolve(blocked.astype(np.float32), sub[::-1, ::-1].astype(np.float32), mode="valid")
        ok = hit < 0.5
        oy, ox = np.nonzero(ok); sel = ((oy - ya) % 4 == 0) & ((ox - xa) % 4 == 0); oy, ox = oy[sel], ox[sel]
        good = None
        for k in np.argsort(oy * 4096 + ox) if to_in else np.argsort(-(oy * 4096) + ox):   # cloth fills the rect from the top, evacuees the atlas from the foot
            dy, dx = int(oy[k] - ya), int(ox[k] - xa)
            if not blocked[yy + dy, xx + dx].any(): good = (dx, dy); break                   # the FFT sum is rounded: make sure
        assert good is not None, f"no free atlas space for a {what} island of {len(fs)} triangles ({int(mask.sum())} texels)"
        dx, dy = good
        shift_maps(m, dx, dy); vs = np.unique(F[fs]); UV[vs] += [dx / W, dy / H]
        busy &= ~(own & ~written)                                  # its old place is free again
        dst = np.zeros((H, W), bool); dst[yy + dy, xx + dx] = True; written |= dst; busy |= binary_dilation(dst, iterations=PAD)
        moved[what][0] += 1; moved[what][1] += len(fs)

    if n_split:
        Vv, Nv, Jv, Wv = np.vstack(Vn), np.vstack(Nn), np.vstack(Jn), np.vstack(Wn)
    else:
        Vv, Nv, Jv, Wv = h.V, h.N, h.J, h.W

    # ---- save the maps ----
    alb_im, A2, ach, _, A0 = maps["alb"]; AL0 = np.asarray(alb_im.convert("RGB")).astype(int)
    assert not (mcu(ach) & wing_tex).any(), "a wing texel would change"
    save_like(alb_im, A2, ach, alb_p)
    for key in ("ao", "nm"):
        im, arr, chg, p, _ = maps[key]; im.paste(Image.fromarray(arr).convert(im.mode), (0, 0), Image.fromarray((chg * 255).astype(np.uint8)))
        im.save(p, quality="keep", subsampling="keep", optimize=True)
    im, arr, chg, p, _ = maps["gl"]; Image.fromarray(arr, im.mode).save(p, optimize=True)
    x1_ = np.asarray(Image.open(alb_p).convert("RGB")).astype(int); df = np.abs(x1_ - AL0).max(-1)

    # ---- checks ----
    ins = in_rect(new, UV); fin = ins[F]; cross = int(((fin.sum(1) > 0) & (fin.sum(1) < 3)).sum()); fin = fin.all(1)
    clothI = np.array([cloth[isl == c].mean() > 0.5 for c in range(isl.max() + 1)])
    cloth_isl = np.zeros(len(F), bool); cloth_isl[real] = clothI[isl[real]]
    cloth_isl[point] = cloth[point]
    assert cross == 0, cross
    assert fin[cloth_isl].all(), "cloth left outside the rect"
    assert not (fin & ~cloth_isl & ~in_old).any(), "something else is in the rect"
    assert fin[in_old].all()
    # every triangle samples the texels it sampled before (albedo as written, before the JPEG)
    A2i = A2.astype(int); A0i = A0.astype(int); uv_new = UV[F].mean(1) * [W, H]; uv_old = UV0[h.F].mean(1) * [W, H] if not n_split else None
    if uv_old is not None:
        a = A2i[np.clip(uv_new[:, 1].astype(int), 0, H - 1), np.clip(uv_new[:, 0].astype(int), 0, W - 1)]; c = A0i[np.clip(uv_old[:, 1].astype(int), 0, H - 1), np.clip(uv_old[:, 0].astype(int), 0, W - 1)]
        assert np.array_equal(a, c), "a triangle's texel changed"
    wv = np.nonzero(wingv)[0]; assert np.array_equal(UV[wv], UV0[wv])
    hands_in = int((fin & handf & armf).sum())
    for k, (n, t) in moved.items(): print(f"[bodicecalm] {k}: {n} islands, {t} triangles moved {'into' if k in ('jerkin', 'sleeve') else 'out of'} the rect")
    print(f"[bodicecalm] cloth islands already inside {n_isl['stay_in']}; islands with both sleeve and hand triangles {n_isl['mixed']} (go with their larger share); hand triangles in the rect {hands_in}; "
          f"cloth triangles in the rect {int((fin & cloth).sum())} of {int(cloth.sum())}; vertices {len(V)} -> {len(Vv)}")
    print(f"[bodicecalm] albedo texels written {int(ach.sum())}; largest change on a wing texel {int(df[wing_tex].max())}")
    print(f"[bodicecalm] HeroModels.CalmEdgeOf rect: new Vector4({new[0]:.5f}f, {new[1]:.5f}f, {new[2]:.5f}f, {new[3]:.5f}f)   vertices inside: {int(ins.sum())}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_bodicecalm"] = 1; e["ysabeau_calm_rect"] = [round(float(x), 5) for x in new]
    out = G.set_geometry(j, b, Vv, Nv, UV, Jv, Wv, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
