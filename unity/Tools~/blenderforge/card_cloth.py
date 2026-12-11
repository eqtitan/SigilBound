"""Repaints a dark outfit to its portrait card's colour and brightness, folds kept (regen-b, Silas 2026-12-11).
Light multiplies albedo: Silas's cloth came out of TRELLIS at a median of (39, 36, 40), neutral and near black, so in the real
build he was a black shape with a magenta-edged blotch on his back (the darkest texels, where only the violet rim light was left)
and his face was lost. The card shows readable blue-violet folds. Body texels are split into skin (warm) and cloth (the rest):
cloth luma is spread between --lo and --hi (its 3rd and 97th percentile), and its hue moves --mix of the way to --hue;
skin is scaled by --skin. Pale details (buckle, medallion, eyes: luma over --keep) stay.
    python card_cloth.py ALBEDO.jpg --hue 35,32,53 [--lo 30] [--hi 78] [--mix 0.35] [--skin 1.4] [--keep 90] [--region 0.667]
Run it LAST, after the close-up paints, then compress-textures.py. It refuses a second run on the same file (a marker beside the
numbers: cloth already at the target), because the spread is absolute but the skin gain is not."""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
ap = argparse.ArgumentParser(); ap.add_argument("albedo"); ap.add_argument("--hue", required=True)
ap.add_argument("--lo", type=float, default=30); ap.add_argument("--hi", type=float, default=78); ap.add_argument("--mix", type=float, default=0.35)
ap.add_argument("--skin", type=float, default=1.4); ap.add_argument("--keep", type=float, default=90); ap.add_argument("--region", type=float, default=2 / 3)
ap.add_argument("--glb", default="", help="the model: hair (dark texels of faces on the Head bone) is only lifted by --hair, so black hair stays black")
ap.add_argument("--hair", type=float, default=1.15); ap.add_argument("--out", default=""); a = ap.parse_args()
LW = np.array([0.2126, 0.7152, 0.0722], np.float32); smooth = lambda x, p, q: (lambda t: t * t * (3 - 2 * t))(np.clip((x - p) / (q - p), 0, 1))
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32); W = int(im.shape[1] * a.region); b = im[:, :W]
L = b @ LW; warm = smooth(b[..., 0] / np.maximum(b[..., 2], 1), 1.15, 1.45) * smooth(L, 14, 30)   # 0 cloth .. 1 skin
pale = smooth(L, a.keep - 30, a.keep); cloth = (warm < 0.3) & (pale < 0.1) & (b.sum(-1) > 6)
p3, p50, p97 = np.percentile(L[cloth], [3, 50, 97])
if p50 > (a.lo + a.hi) / 2 * 0.88: sys.exit(f"[cloth] already at the target (median luma {p50:.0f}): not run twice")
nL = a.lo + (np.clip(L, 0, None) - p3) / (p97 - p3) * (a.hi - a.lo); nL = np.clip(nL, a.lo * 0.85, a.hi * 1.15)
hue = np.array([float(x) for x in a.hue.split(",")], np.float32); hue = hue / (hue @ LW)
own = b / np.maximum(L, 1)[..., None]; own = np.clip(own, 0.5, 2.0)
c = (own * (1 - a.mix) + hue * a.mix); c = c / (c @ LW)[..., None] * nL[..., None]
out = c * (1 - warm[..., None]) + b * (1 + (a.skin - 1) * (1 - smooth(L, 120, 190)))[..., None] * warm[..., None]
if a.glb:
    import glb_io
    h = glb_io.Hero(a.glb); top = h.J[np.arange(len(h.J)), h.W.argmax(1)]; names = h.jnames
    m = Image.new("L", (im.shape[1], im.shape[0]), 0); d = ImageDraw.Draw(m); on = np.array([n.lower() == "head" for n in names])[top]
    for f in h.F[on[h.F].all(1)]: d.polygon([tuple(x) for x in h.UV[f] * [im.shape[1], im.shape[0]]], fill=255, outline=255)
    hm = np.asarray(m.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)[:, :W, None] / 255 * (1 - warm[..., None])
    out = out * (1 - hm) + b * a.hair * hm
out = out * (1 - pale[..., None]) + b * pale[..., None]
im = im.copy(); im[:, :W] = np.clip(out, 0, 255); Image.fromarray((im + 0.5).clip(0, 255).astype(np.uint8)).save(a.out or a.albedo, quality=95)
n = out @ LW; print(f"[cloth] cloth luma 3/50/97% {p3:.0f}/{p50:.0f}/{p97:.0f} -> " + "/".join(f"{v:.0f}" for v in np.percentile(n[cloth], [3, 50, 97])) + f", median colour {np.median(out[cloth], 0).round().astype(int).tolist()}, skin x{a.skin}")
