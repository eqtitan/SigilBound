"""glow_tint.py - recolour a glowing emblem (Ulfgar's shield bolt read mint green; his card's is ice blue).

The emblem is every piece skinned to --bone whose texels glow in the _glow map. Its glow texels take --glow, keeping each texel's
strength (its brightest channel); its albedo texels move to --paint as their median, keeping their brightness relative to it.
Other pieces and other glow texels are not touched.
Usage: python glow_tint.py heroes_hd/SB_Hero_ulfgar_HD --bone lowerarm_l --glow 150,210,255 --paint 120,165,205   (in place;
       run compress-textures.py afterwards)
"""
import argparse
import numpy as np
from PIL import Image
import glb_io as G
from gear_seat import uv_mask


def main():
    p = argparse.ArgumentParser(); p.add_argument("hero"); p.add_argument("--bone", required=True); p.add_argument("--glow", required=True); p.add_argument("--paint", required=True)
    o = p.parse_args(); H = G.Hero(o.hero + ".glb"); gi = Image.open(o.hero + "_glow.png"); Gl = np.asarray(gi.convert("RGB")).astype(float); k = Gl.shape[0]
    t = np.clip((H.UV[H.F].mean(1) * k).astype(int), 0, k - 1); lit = Gl[t[:, 1], t[:, 0]].max(1) > 0
    b = H.jnames.index(o.bone); on = ((H.J == b) * H.W).sum(1)[H.F].mean(1) > .5; comp = G.components(H.F, G.weld(H.V, 1e-5))
    part = np.isin(comp, np.unique(comp[lit & on]))
    if not part.any(): raise SystemExit(f"no glowing piece on {o.bone}")
    m = uv_mask(H.UV, H.F[part], k, k, 1) & ~uv_mask(H.UV, H.F[~part], k, k, 0) & (Gl.max(2) > 0)
    s = Gl[m].max(1) / 255; was = np.median(Gl[m], 0); Gl[m] = np.array([float(x) for x in o.glow.split(",")]) * s[:, None]
    Image.fromarray(Gl.round().astype(np.uint8)).convert(gi.mode).save(o.hero + "_glow.png")
    al = Image.open(o.hero + "_albedo.jpg").convert("RGB"); A = np.asarray(al).astype(float); h, w = A.shape[:2]
    gm = np.asarray(Image.fromarray((Gl.max(2) > 0).astype(np.uint8) * 255).resize((w, h), Image.NEAREST)) > 0
    ma = uv_mask(H.UV, H.F[part], h, w, 1) & ~uv_mask(H.UV, H.F[~part], h, w, 0) & gm
    lum = A[ma].mean(1); wasa = np.median(A[ma], 0); A[ma] = np.clip(np.array([float(x) for x in o.paint.split(",")]) * np.clip(lum / np.median(lum), .4, 1.8)[:, None], 0, 255)
    Image.fromarray(A.round().astype(np.uint8)).save(o.hero + "_albedo.jpg", quality=95, subsampling=0)
    print(f"emblem: {int(part.sum())} triangles; glow {int(m.sum())} texels", was, "->", np.median(Gl[m], 0).round(), f"; paint {int(ma.sum())} texels", wasa, "->", np.median(A[ma], 0).round())


if __name__ == "__main__": main()
