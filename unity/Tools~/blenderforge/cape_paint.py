"""cape_paint.py - repaint a spring cape to its card colour, keeping its painted folds, and lift its baked shading.

The cape is the whole connected piece that carries the sb_ spring bones (its top row hangs on the spine). Only texels that
belong to that piece alone are touched; trim and emblems are left as painted when --only picks the cloth by colour.
--to R,G,B     median colour the picked cloth texels move to; each texel keeps its brightness relative to the median, so the
               folds stay (game light reads cloth lighter and more saturated than the paint, L459: aim darker than the card)
--scale S      instead of --to: multiply the picked texels by S (sRGB), folds and hue kept as painted;
               also the texels round each one-point cape face's point (they sample one texel flat)
--cape-chains  the cape is the piece on the sb_2x cape chains only (a tail on its own chain, sb_30, belongs to the body piece)
--only red     pick texels whose red is at least 1.8x their green (a red cape with gold trim and emblem); default: all
--ao N         the cape's texels in the occlusion map are raised to at least N (an occlusion map baked for an older mesh left
               near-black blotches on the new cape: dark jagged notches at Clemence's armpits). Flattens the creases too:
               in sun the cape read as one flat sheet (Clemence, real build 51169296767)
--ao-range LO,HI   remap the cape's occlusion 0..255 linearly to LO..HI instead: lifts the near-black blotches but keeps
               the fold shading (use on the ORIGINAL occlusion map, not one --ao already flattened)
--clean-top CM the top CM of the cape (where it meets the shoulders) keeps no dark spots: its texels are painted at least 0.9x
               the median brightness and its occlusion is raised to the cape's median (Clemence: brown notches at both
               shoulder tops, painted dark and baked dark at once, in build 51169296767)
Usage: python cape_paint.py heroes_hd/SB_Hero_augustin_HD --to 74,27,30 --only red      (writes the maps in place; run
       compress-textures.py afterwards)
       python cape_paint.py heroes_hd/SB_Hero_augustin_HD --scale 0.90 --only red --cape-chains   (2026-12-23: his sunlit cape
       still read lighter than the card with ClothLiftOf 0.35, L487)
"""
import argparse
import os
import numpy as np
from PIL import Image
import glb_io as G
from gear_seat import uv_mask


def main():
    p = argparse.ArgumentParser(); p.add_argument("hero"); p.add_argument("--to"); p.add_argument("--scale", type=float); p.add_argument("--cape-chains", action="store_true"); p.add_argument("--only", default="all")
    p.add_argument("--ao", type=int, default=0); p.add_argument("--ao-range", default=""); p.add_argument("--clean-top", type=float, default=0)
    o = p.parse_args(); H = G.Hero(o.hero + ".glb")
    cb = [i for i, x in enumerate(H.jnames) if x.startswith("sb_2" if o.cape_chains else "sb_") and (not o.cape_chains or len(x.split("_")[1]) == 2)]
    if (o.to is None) == (o.scale is None): raise SystemExit("give --to or --scale")
    if not cb: raise SystemExit("no sb_ spring bones: no cape to paint")
    cape = (np.isin(H.J, cb) * H.W).sum(1)[H.F].mean(1) > .5
    comp = G.components(H.F, G.weld(H.V, 1e-5)); whole = np.isin(comp, np.unique(comp[cape]))
    al = Image.open(o.hero + "_albedo.jpg").convert("RGB"); A = np.asarray(al).astype(float); h, w = A.shape[:2]
    m = uv_mask(H.UV, H.F[whole], h, w, 2) & ~uv_mask(H.UV, H.F[~whole], h, w, 1)
    if o.scale:   # the cape's one-point faces (its inside on a painted corner, 9b0a494d6) draw the texels round their point
        px = H.UV[H.F[whole]] * [w, h]; d1, d2 = px[:, 1] - px[:, 0], px[:, 2] - px[:, 0]; one = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) < .1
        for x, y in np.unique(px[one].mean(1).astype(int), axis=0): m[max(0, y - 24):y + 25, max(0, x - 24):x + 25] = True
        m &= ~uv_mask(H.UV, H.F[~whole], h, w, 1)
    if o.only == "red": m &= (A[:, :, 0] >= 1.8 * A[:, :, 1]) & (A[:, :, 0] > 40)
    elif o.only != "all": raise SystemExit("--only is red or all")
    top = np.zeros(len(H.F), bool)
    if o.clean_top: c = H.V[H.F].mean(1)[:, 1]; top = whole & (c > H.V[np.unique(H.F[whole])][:, 1].max() - o.clean_top / 100)
    mt = (uv_mask(H.UV, H.F[top], h, w, 2) & m) if top.any() else np.zeros_like(m)
    lum = A[m].mean(1); ref = np.median(lum); was = np.median(A[m], 0); lo = np.where(mt[m], .9, .3)
    if o.scale: A[m] = np.clip(A[m] * o.scale, 0, 255)
    else: A[m] = np.clip(np.array([float(x) for x in o.to.split(",")]) * np.clip(lum / ref, lo, 1.8)[:, None], 0, 255)
    Image.fromarray(A.round().astype(np.uint8)).save(o.hero + "_albedo.jpg", quality=95, subsampling=0)
    print(f"cape: {int(whole.sum())} triangles ({int(top.sum())} in the clean top), {int(m.sum())} texels painted", was, "->", np.median(A[m], 0).round())
    if o.ao or o.ao_range:
        if not os.path.exists(o.hero + "_ao.jpg"): raise SystemExit("--ao/--ao-range given but the hero has no occlusion map")
        ao = Image.open(o.hero + "_ao.jpg"); O = np.asarray(ao.convert("L")).copy(); k = O.shape[0]
        mo = uv_mask(H.UV, H.F[whole], k, k, 1) & ~uv_mask(H.UV, H.F[~whole], k, k, 0); t = np.clip((H.UV[H.F[whole]].mean(1) * k).astype(int), 0, k - 1)
        before = np.percentile(O[t[:, 1], t[:, 0]], [5, 25, 50]).round(); O[mo] = (np.interp(O[mo], [0, 255], [float(x) for x in o.ao_range.split(",")]).round() if o.ao_range else np.maximum(O[mo], o.ao))
        if top.any(): mto = uv_mask(H.UV, H.F[top], k, k, 1) & mo; O[mto] = np.maximum(O[mto], np.median(O[mo]))
        print("cape occlusion p5/25/50", before, "->", np.percentile(O[t[:, 1], t[:, 0]], [5, 25, 50]).round())
        Image.fromarray(O).convert(ao.mode).save(o.hero + "_ao.jpg", quality=95, subsampling=0)


if __name__ == "__main__": main()
