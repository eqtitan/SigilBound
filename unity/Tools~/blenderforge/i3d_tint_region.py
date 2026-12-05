"""Tint a region of a rigged hero's albedo to a target colour, keeping its painted light and dark (remodel R1b review,
2026-12-05: Lune's head cap read blue-purple and gold; her card shows tan-brown feathers).

    python i3d_tint_region.py HERO.glb ALBEDO_IN ALBEDO_OUT --bone Head --target R,G,B [--ymin M] [--lum-max 0.75] [--sat-min 0]

Faces whose three vertices are dominated by --bone (and whose centre is above --ymin, model metres) are rasterised into the
atlas; inside them, texels darker than --lum-max (her white face disc stays) become target * (L / median L)."""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw

ap = argparse.ArgumentParser()
ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--bone", default="Head"); ap.add_argument("--target", required=True)
ap.add_argument("--ymin", type=float, default=-9); ap.add_argument("--lum-max", type=float, default=0.75); ap.add_argument("--sat-min", type=float, default=0.0)
a = ap.parse_args()
h = G.Hero(a.glb); V, F = h.V, h.F
img = Image.open(a.src).convert("RGB"); A = np.asarray(img).astype(float); H, W = A.shape[:2]
dom = h.J[np.arange(len(V)), h.W.argmax(1)]; b = h.jnames.index(a.bone)
sel = np.all(dom[F] == b, axis=1) & (V[F].mean(1)[:, 1] > a.ymin)
mask = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mask); uv = (h.UV % 1.0) * [W, H]
for f in np.nonzero(sel)[0]: d.polygon([tuple(uv[i]) for i in F[f]], fill=255)
M = np.asarray(mask) > 0
L = A.mean(2) / 255; mx, mn = A.max(2), A.min(2); S = np.where(mx > 1, (mx - mn) / np.maximum(mx, 1), 0)
pick = M & (L < a.lum_max) & (S >= a.sat_min)
tgt = np.array([float(c) for c in a.target.split(",")]); ref = float(np.median(L[pick])) if pick.any() else 1.0
k = np.clip(L / max(ref, 1e-3), 0.35, 1.9)
out = A.copy(); out[pick] = np.clip(tgt[None, :] * k[pick][:, None], 0, 255)
Image.fromarray(out.astype(np.uint8)).save(a.dst, quality=92)
print(f"[tint] {os.path.basename(a.glb)}: {int(sel.sum())} {a.bone} faces, {int(pick.sum())} texels -> {tuple(int(c) for c in tgt)} (median L {ref:.2f})")
