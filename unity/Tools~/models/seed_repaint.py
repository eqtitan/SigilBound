"""Seeded repaint of a dull patch on a hero albedo (hero pipeline P4, regen worker A, 2026-12-05).

A reviewer names a grey strip or a pale fleck; find one texel of it (for example by rendering the view with triangle ids,
as for Wynn's tunic slits) and give its UV here. The connected patch of dull, near-neutral texels round each seed is
flood-selected and refilled by diffusion from the coloured texels round it, then softened. Nothing outside the
selected patches changes.

    python seed_repaint.py ALBEDO.jpg u,v [u,v ...] [--sat 0.20] [--lo 0.22] [--hi 0.55] [--mask MASK.jpg]
      u, v      glTF texture coordinates (v down = image row), several seeds allowed
      --sat     max saturation of the patch texels; --lo / --hi value range (0..1)
Writes ALBEDO in place (quality 95); run compress-textures.py afterwards for the shipped encoding.
"""
import sys, argparse, numpy as np
from PIL import Image
from scipy import ndimage

ap = argparse.ArgumentParser()
ap.add_argument("albedo"); ap.add_argument("seeds", nargs="+")
ap.add_argument("--sat", type=float, default=0.20); ap.add_argument("--lo", type=float, default=0.22); ap.add_argument("--hi", type=float, default=0.55)
ap.add_argument("--mask", default="")
a = ap.parse_args()
im = np.array(Image.open(a.albedo).convert("RGB")).astype(np.float32) / 255; H, W = im.shape[:2]
mx = im.max(-1); mn = im.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3)
lab, _ = ndimage.label((sat < a.sat) & (mx > a.lo) & (mx < a.hi))
ids = set()
for s in a.seeds:
    u, v = map(float, s.split(",")); l = lab[min(H - 1, int((v % 1) * H)), min(W - 1, int((u % 1) * W))]
    if l: ids.add(l)
mask = np.isin(lab, list(ids))
out = im.copy(); known = ~mask
for _ in range(300):
    if known.all(): break
    acc = np.zeros_like(out); cnt = np.zeros(mx.shape)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        k = np.roll(np.roll(known, dy, 0), dx, 1); acc += np.roll(np.roll(out, dy, 0), dx, 1) * k[..., None]; cnt += k
    new = (~known) & (cnt > 0); out[new] = acc[new] / cnt[new][:, None]; known |= new
for _ in range(15):
    b = ndimage.uniform_filter(out, (3, 3, 1)); out[mask] = b[mask]
Image.fromarray((out * 255).clip(0, 255).astype(np.uint8)).save(a.albedo, quality=95)
if a.mask:
    vis = (im * 255).astype(np.uint8).copy(); vis[mask] = [255, 0, 255]; Image.fromarray(vis).save(a.mask)
print("[seed_repaint] %d patches, %d texels" % (len(ids), int(mask.sum())))
