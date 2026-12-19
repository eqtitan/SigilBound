"""Ysabeau's jerkin tone (pass 4g, run after ysabeau_front.py and before ysabeau_vneck.py, same 6 args):

    python ysabeau_tone.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

In game the torso read mottled yellow, red and green (real build 50519441013, hero page 08). The kit paints the jerkin on
about 150 tiny charts whose texels differ in hue at the same brightness; the shader takes its hue from the LOD2 blur,
lifts dark paint and saturates the shadow side by 1.25, so those hue steps come out as coloured blotches. Each torso
texel is replaced by a bilateral average of the torso texels within about 2.5 cm in 3D (Gaussian 1.2 cm), weighted by
similar brightness, so the jerkin, the corset and the strap keep their own tones and edges but lose the hue noise;
40 % of each texel's own brightness detail is kept. The chroma left is pulled 35 % toward the jerkin's median hue.
Geometry and AO are copied unchanged."""
import sys, os, shutil, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_body import raster_pts, save_like
from ysabeau_look import push_pull, used_mask


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    h = G.Hero(src); V, F, UV = h.V, h.F, h.UV
    lab = G.components(F, G.weld(V))
    tor = next(c for c in np.unique(lab) if (lambda v: len(v) > 1000 and 1.50 < V[v, 1].max() < 1.53 and V[v, 1].min() < 1.0)(np.unique(F[lab == c])))
    tf = np.nonzero(lab == tor)[0]
    im = Image.open(src_alb); im.load(); AL = np.asarray(im.convert("RGB")).astype(float); lh, lw = AL.shape[:2]
    yy, xx, pp, ff, _ = raster_pts(V, UV, F, tf, lw, lh, 0.0)
    key = yy * lw + xx; _, first = np.unique(key, return_index=True); yy, xx, pp = yy[first], xx[first], pp[first]
    col = AL[yy, xx]; lum = col @ [0.299, 0.587, 0.114]
    tree = cKDTree(pp); d, idx = tree.query(pp, k=64, distance_upper_bound=0.025)
    ok = np.isfinite(d); idx = np.where(ok, idx, 0)
    w = np.exp(-0.5 * (np.where(ok, d, 1) / 0.012) ** 2) * np.exp(-0.5 * ((lum[idx] - lum[:, None]) / 16.0) ** 2) * ok
    sm = (w[..., None] * col[idx]).sum(1) / np.maximum(w.sum(1), 1e-9)[:, None]
    lsm = sm @ [0.299, 0.587, 0.114]
    out = sm + 0.4 * (lum - lsm)[:, None]
    # chroma 35 % toward the jerkin's median hue at each texel's brightness
    jer = (lsm > 55) & (lsm < 140); ratio = np.median(sm[jer] / np.maximum(lsm[jer], 1)[:, None], 0)
    lo = out @ [0.299, 0.587, 0.114]; out = out * 0.65 + (ratio[None] * lo[:, None]) * 0.35
    AL2 = AL.copy(); AL2[yy, xx] = np.clip(out, 0, 255)
    save_like(im, AL2, np.ones(AL2.shape[:2], bool), dst_alb)
    shutil.copyfile(src, dst); shutil.copyfile(src_ao, dst_ao)
    for ext in ("_normal.jpg", "_glow.png"):
        if os.path.exists(src[:-4] + ext): shutil.copyfile(src[:-4] + ext, dst[:-4] + ext)
    sd = lambda c: float(np.std((c / np.maximum(c.sum(1, keepdims=True), 1))[jer], 0).mean())
    print(f"[tone] {len(yy)} torso texels; chroma spread on the jerkin {sd(col):.4f} -> {sd(out):.4f}; jerkin hue ratio {ratio.round(3).tolist()}")


if __name__ == "__main__":
    main()
