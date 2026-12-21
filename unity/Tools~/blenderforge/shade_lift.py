"""shade_lift.py - lift the baked occlusion where a part goes black in shade: the spring cape's patch and the skin of the face (Ulfgar, L460).

A cape tool paints the whole cape from one small patch of the albedo, and the occlusion map still holds whatever was baked there for the old
mesh: 32 of 255 on Ulfgar, 175 on Leofric and Stormbearer, so his cape sank into the dark ground.
--cape N   occlusion of the cape's patch (texels around it included, for the bilinear read) is raised to at least N
--skin N   occlusion of warm texels on the front of the head is raised to at least N
--tone R,G,B   optional gain on those skin texels in the albedo (run compress-textures.py afterwards)
Usage: python shade_lift.py heroes_hd/SB_Hero_ulfgar_HD [--cape 176] [--skin 165] [--tone 1.3,1.12,1.0]   (writes the maps in place)
"""
import argparse
import numpy as np
from PIL import Image
import glb_io as G
from gear_seat import uv_mask


def main():
    p = argparse.ArgumentParser(); p.add_argument("hero"); p.add_argument("--cape", type=int, default=176); p.add_argument("--skin", type=int, default=0); p.add_argument("--tone", default="")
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
    q = lambda I, f: np.percentile(I[tuple(np.clip((H.UV[H.F[f]].mean(1) * k).astype(int), 0, k - 1).T[::-1])], [5, 25, 50]).round().astype(int)
    print("cape", q(before, cape), "->", q(O, cape), "| skin", q(before, skin), "->", q(O, skin), f"({int(skin.sum())} triangles)")
    rest = ~cape & ~skin; d = np.abs(O.astype(int) - before)[tuple(np.clip((H.UV[H.F[rest]].mean(1) * k).astype(int), 0, k - 1).T[::-1])]; print(f"other parts: {int((d > 20).sum())} of {int(rest.sum())} triangles lighter by more than 20")
    Image.fromarray(O).convert(ao.mode).save(o.hero + "_ao.jpg", quality=95, subsampling=0)
    if o.tone:
        m = uv_mask(H.UV, H.F[skin], h, w, 1) & ~uv_mask(H.UV, H.F[~skin], h, w, 0); A[m] = np.clip(A[m] * [float(x) for x in o.tone.split(",")], 0, 255)
        Image.fromarray(A.round().astype(np.uint8)).save(o.hero + "_albedo.jpg", quality=95, subsampling=0); print("skin colour", np.median(np.asarray(al)[m], 0), "->", np.median(A[m], 0).round())


if __name__ == "__main__": main()
