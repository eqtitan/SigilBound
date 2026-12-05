"""Darkens the pale centre of a small round detail on a hero (regen-b, Silas 2026-12-05: his collar medallion came out a flat
pale disc where the portrait has a dark medallion with a silver rim). Faces whose centre lies within --r of the point and on
the --side the hero faces, closer than --core x r to it, have their pale texels (luma over --pale) scaled by --gain; the
outer ring (the rim) keeps its colour.
    python darken_spot.py MODEL.glb ALBEDO.jpg --at X,Y,Z [--r 0.04] [--core 0.65] [--pale 110] [--gain 0.32] [--out OUT.jpg]
Positions are the GLB's bind pose (the hero faces +Z in glTF). Run from unity/Tools~/models."""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "blenderforge"))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo")
ap.add_argument("--at", required=True); ap.add_argument("--r", type=float, default=0.04); ap.add_argument("--core", type=float, default=0.65)
ap.add_argument("--pale", type=float, default=110.0); ap.add_argument("--gain", type=float, default=0.32); ap.add_argument("--out", default="")
a = ap.parse_args()
h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
c = np.array([float(x) for x in a.at.split(",")])
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32); H, W = im.shape[:2]
cen = V[F].mean(1); d = np.linalg.norm(cen - c, axis=1)
n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); front = n[:, 2] > 0
sel = (d < a.r * a.core) & front
mask = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mask)
for f in F[sel]:
    dr.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in f], fill=255)
m = (np.asarray(mask) > 0) & ((im @ np.array([0.2126, 0.7152, 0.0722])) > a.pale)
im[m] *= a.gain
Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).save(a.out or a.albedo, quality=95)
print(f"[spot] {os.path.basename(a.glb)}: {int(sel.sum())} faces in the core, {int(m.sum())} pale texels darkened x{a.gain}")
