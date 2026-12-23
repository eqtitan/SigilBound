"""glow_tint.py - recolour a glowing emblem (Ulfgar's shield bolt read mint green; his card's is ice blue).

The emblem is every piece skinned to --bone whose texels glow in the _glow map. Its glow texels take --glow, keeping each texel's
strength (its brightest channel); its albedo texels move to --paint as their median, keeping their brightness relative to it.
Other pieces and other glow texels are not touched.
The game takes only the glow map's brightness (HeroModels.MaskFromGlow / ktx-worker buildMask: (3r+6g+b)/10*2); the colour is the
hero's element, or its HeroModels.GlowColorOf row. --strength S sets the emblem's mask to S (0..1) and --core F / --core-strength C /
--core-paint R,G,B give the texels deepest inside the stroke (the inner F of its half-width) a stronger mask and a near-white paint, so a
narrow white core sits inside a wider coloured stroke (Ulfgar: at full strength the bolt read near-white in sun, build 51170947054).
--fringe N carries the paint N texels past the glow, onto no other piece's texels.
Usage: python glow_tint.py heroes_hd/SB_Hero_ulfgar_HD --bone lowerarm_l --glow 150,210,255 --paint 120,165,205   (in place;
       run compress-textures.py afterwards)
"""
import argparse
import numpy as np
from PIL import Image
import glb_io as G
from gear_seat import uv_mask


def core_of(mask, frac=None):
    """the texels of mask deeper than frac of its widest half-width (frac: --core): the stroke's middle line"""
    from scipy import ndimage
    d = ndimage.distance_transform_edt(mask); f = CORE if frac is None else frac
    return mask & (d >= max(1.0, f * d.max()))


CORE = 0.0
def main():
    global CORE
    p = argparse.ArgumentParser(); p.add_argument("hero"); p.add_argument("--bone", required=True); p.add_argument("--glow", required=True); p.add_argument("--paint", required=True); p.add_argument("--strength", type=float); p.add_argument("--core", type=float, default=0); p.add_argument("--core-strength", type=float, default=0); p.add_argument("--core-paint", default=""); p.add_argument("--fringe", type=int, default=0)
    o = p.parse_args(); CORE = o.core; H = G.Hero(o.hero + ".glb"); gi = Image.open(o.hero + "_glow.png"); Gl = np.asarray(gi.convert("RGB")).astype(float); k = Gl.shape[0]
    t = np.clip((H.UV[H.F].mean(1) * k).astype(int), 0, k - 1); lit = Gl[t[:, 1], t[:, 0]].max(1) > 0
    b = H.jnames.index(o.bone); on = ((H.J == b) * H.W).sum(1)[H.F].mean(1) > .5; comp = G.components(H.F, G.weld(H.V, 1e-5))
    part = np.isin(comp, np.unique(comp[lit & on]))
    if not part.any(): raise SystemExit(f"no glowing piece on {o.bone}")
    m = uv_mask(H.UV, H.F[part], k, k, 1) & ~uv_mask(H.UV, H.F[~part], k, k, 0) & (Gl.max(2) > 0)
    s = Gl[m].max(1) / 255; was = np.median(Gl[m], 0); gc = np.array([float(x) for x in o.glow.split(",")])
    if o.strength is None: Gl[m] = gc * s[:, None]
    else:   # the mask the game builds is (3r+6g+b)/10*2: scale the glow colour so it lands on the asked strength
        lum1 = (gc[0] * 3 + gc[1] * 6 + gc[2]) / 10 * 2 / 255; st = np.full(int(m.sum()), o.strength)
        if o.core > 0: st[core_of(m)[m]] = o.core_strength
        Gl[m] = np.clip(gc[None, :] * (st / lum1)[:, None], 0, 255)
    Image.fromarray(Gl.round().astype(np.uint8)).convert(gi.mode).save(o.hero + "_glow.png")
    al = Image.open(o.hero + "_albedo.jpg").convert("RGB"); A = np.asarray(al).astype(float); h, w = A.shape[:2]
    gm = np.asarray(Image.fromarray((Gl.max(2) > 0).astype(np.uint8) * 255).resize((w, h), Image.NEAREST)) > 0
    others = uv_mask(H.UV, H.F[~part], h, w, 0); ma = uv_mask(H.UV, H.F[part], h, w, 1) & ~others & gm
    core = core_of(ma) if o.core > 0 else None   # the stroke's middle, measured before the fringe widens it
    if o.fringe:   # the old paint's rim round the emblem (a mint line round Ulfgar's blue bolt, which filtering and mips blend in):
        from scipy import ndimage   # the same paint --fringe texels out, never onto another piece's texels
        ma = ma | (ndimage.binary_dilation(ma, iterations=o.fringe) & ~others)
    lum = A[ma].mean(1); wasa = np.median(A[ma], 0); A[ma] = np.clip(np.array([float(x) for x in o.paint.split(",")]) * np.clip(lum / np.median(lum), .4, 1.8)[:, None], 0, 255)
    if core is not None and o.core_paint: A[core] = [float(x) for x in o.core_paint.split(",")]
    Image.fromarray(A.round().astype(np.uint8)).save(o.hero + "_albedo.jpg", quality=95, subsampling=0)
    print(f"emblem: {int(part.sum())} triangles; glow {int(m.sum())} texels", was, "->", np.median(Gl[m], 0).round(), f"; paint {int(ma.sum())} texels", wasa, "->", np.median(A[ma], 0).round())


if __name__ == "__main__": main()
