"""shade_lift.py - lift the baked occlusion where a part goes black in shade: the spring cape's patch and the skin of the face (Ulfgar, L476).

A cape tool paints the whole cape from one small patch of the albedo, and the occlusion map still holds whatever was baked there for the old
mesh: 32 of 255 on Ulfgar, 175 on Leofric and Stormbearer, so his cape sank into the dark ground.
--cape N   occlusion of the cape's patch (texels around it included, for the bilinear read) is raised to at least N
--skin N   occlusion of warm texels on the front of the head is raised to at least N
--tone R,G,B   optional gain on those skin texels in the albedo (run compress-textures.py afterwards)
--floor N  no texel of the map stays under N (patches of armour baked near-black went black in shade at battle size)
--beard R,G,B   beard strands (small pale head pieces and braids under y 1.66) and the skin behind them move most of the way to this
           colour with their own shading damped: strands that run from grey to white across their width read as a row of teeth
--cloth R,G,B   gain on the cape's patch in the albedo (a teal cape turned emerald in warm sun: paint it bluer than it should look)
Usage: python shade_lift.py heroes_hd/SB_Hero_ulfgar_HD [--cape 176] [--skin 165] [--tone 1.3,1.12,1.0]   (writes the maps in place)
"""
import argparse
import numpy as np
from PIL import Image
import glb_io as G
from gear_seat import uv_mask


def main():
    p = argparse.ArgumentParser(); p.add_argument("hero"); p.add_argument("--cape", type=int, default=176); p.add_argument("--skin", type=int, default=0); p.add_argument("--tone", default="")
    p.add_argument("--floor", type=int, default=0); p.add_argument("--beard", default=""); p.add_argument("--cloth", default="")
    o = p.parse_args(); H = G.Hero(o.hero + ".glb"); al = Image.open(o.hero + "_albedo.jpg").convert("RGB"); ao = Image.open(o.hero + "_ao.jpg")
    A = np.asarray(al).astype(float); O = np.asarray(ao.convert("L")).copy(); k = O.shape[0]; h, w = A.shape[:2]; before = O.copy()
    assert O.shape[0] == O.shape[1]
    cb = [i for i, x in enumerate(H.jnames) if x.startswith("sb_")]; cape = (np.isin(H.J, cb) * H.W).sum(1)[H.F].mean(1) > .5
    u = H.UV[H.F[cape]].reshape(-1, 2) * k; lo, hi = np.floor(u.min(0) - .5).astype(int), np.floor(u.max(0) + .5).astype(int)
    if (hi - lo).max() > k // 16: raise SystemExit("the cape is not painted from one small patch")
    O[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] = np.maximum(O[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1], o.cape)
    c = H.V[H.F].mean(1); uv = np.clip((H.UV[H.F].mean(1) * [w, h]).astype(int), 0, [w - 1, h - 1]); a = A[uv[:, 1], uv[:, 0]]
    skin = ((H.J == H.jnames.index("Head")) * H.W).sum(1)[H.F].mean(1) > .6
    skin &= (a[:, 0] - a[:, 2] > 18) & (c[:, 1] > 1.5) & (c[:, 1] < 1.8)
    if o.skin: m = uv_mask(H.UV, H.F[skin], k, k, 0); t = np.clip((H.UV[H.F[skin]].mean(1) * k).astype(int), 0, k - 1); m[t[:, 1], t[:, 0]] = True; O[m] = np.maximum(O[m], o.skin)
    beard = np.zeros(len(H.F), bool)
    if o.beard:
        hw = ((H.J == H.jnames.index("Head")) * H.W).sum(1); comp = G.components(H.F, G.weld(H.V, 1e-5))
        for k0 in np.unique(comp[(c[:, 1] < 1.66) & (c[:, 1] > 1.4) & (c[:, 2] > .02) & (np.abs(c[:, 0]) < .12)]):
            f = comp == k0; v = np.unique(H.F[f]); x = H.V[v]
            strand = 20 <= f.sum() <= 90 and hw[v].mean() > .8 and x[:, 1].max() < 1.66 and x[:, 1].min() > 1.53
            braid = 170 <= f.sum() <= 190 and .3 < hw[v].mean() < .5 and np.abs(x[:, 0]).max() < .05
            if strand or braid: beard |= f
        lip = (hw[H.F].mean(1) > .6) & (c[:, 1] > 1.585) & (c[:, 1] < 1.642) & (c[:, 2] > .06) & (np.abs(c[:, 0]) < .06) & (a.mean(1) < 95)   # the dark band over the mouth: his moustache
        beard |= lip | skin & (c[:, 1] < 1.632) & (c[:, 2] > .05); skin &= ~beard
        m = uv_mask(H.UV, H.F[beard], k, k, 0); t = np.clip((H.UV[H.F[beard]].mean(1) * k).astype(int), 0, k - 1); m[t[:, 1], t[:, 0]] = True; O[m] = np.maximum(O[m], 170)
    O = np.maximum(O, o.floor).astype(np.uint8)
    q = lambda I, f: np.percentile(I[tuple(np.clip((H.UV[H.F[f]].mean(1) * k).astype(int), 0, k - 1).T[::-1])], [5, 25, 50]).round().astype(int)
    print("cape", q(before, cape), "->", q(O, cape), "| skin", q(before, skin), "->", q(O, skin), f"({int(skin.sum())} triangles)")
    rest = ~cape & ~skin; d = np.abs(O.astype(int) - before)[tuple(np.clip((H.UV[H.F[rest]].mean(1) * k).astype(int), 0, k - 1).T[::-1])]; print(f"other parts: {int((d > 20).sum())} of {int(rest.sum())} triangles lighter by more than 20")
    Image.fromarray(O).convert(ao.mode).save(o.hero + "_ao.jpg", quality=95, subsampling=0)
    if o.cloth:
        comp0 = G.components(H.F, G.weld(H.V, 1e-5))
        whole = np.isin(comp0, np.unique(comp0[cape]))   # the cloth's top row hangs on the spine, not on the spring bones: same piece, same paint
        m = uv_mask(H.UV, H.F[whole], h, w, 4) & ~uv_mask(H.UV, H.F[~whole], h, w, 1); was = np.median(A[m], 0); A[m] = np.clip(A[m] * [float(x) for x in o.cloth.split(",")], 0, 255); print("cape paint", was, "->", np.median(A[m], 0).round())
        if not o.tone: o.tone = "1,1,1"
    if o.beard:
        m = uv_mask(H.UV, H.F[beard], h, w, 1) & ~uv_mask(H.UV, H.F[~beard], h, w, 0); lum = A[m].mean(1); ref = np.median(lum)
        A[m] = np.clip(np.array([float(x) for x in o.beard.split(",")]) * (1 + .35 * (np.clip(lum / ref, .4, 1.6) - 1))[:, None], 0, 255); print("beard", int(beard.sum()), "triangles")
        if not o.tone: o.tone = "1,1,1"
    if o.tone:
        m = uv_mask(H.UV, H.F[skin], h, w, 1) & ~uv_mask(H.UV, H.F[~skin], h, w, 0); A[m] = np.clip(A[m] * [float(x) for x in o.tone.split(",")], 0, 255)
        Image.fromarray(A.round().astype(np.uint8)).save(o.hero + "_albedo.jpg", quality=95, subsampling=0); print("skin colour", np.median(np.asarray(al)[m], 0), "->", np.median(A[m], 0).round())


if __name__ == "__main__": main()
