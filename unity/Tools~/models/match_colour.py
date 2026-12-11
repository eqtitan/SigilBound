"""Moves one part's median colour to a target, keeping its shading (regen-b, Aurex 2026-12-11: TRELLIS made the blade of his
golden longsword pale straw, 221,208,165, where his portrait's is 243,212,128). Takes the faces rigid on --bone whose bind-pose z
(glTF: forward) is over --zmin, scales each channel by target / median, highlights rolled off under 255.
    python match_colour.py MODEL.glb ALBEDO.jpg --bone hand_r --zmin 0.35 --to 243,212,128 [--amount 1]
Run from unity/Tools~/models."""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "blenderforge"))
import glb_io
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("albedo"); ap.add_argument("--bone", required=True)
ap.add_argument("--zmin", type=float, default=-9); ap.add_argument("--to", required=True); ap.add_argument("--amount", type=float, default=1)
a = ap.parse_args(); h = glb_io.Hero(a.glb); V, F, UV = h.V, h.F, h.UV
on = ((h.W * (h.J == h.jnames.index(a.bone))).sum(1) > 0.95) & (V[:, 2] > a.zmin); sel = on[F].all(1)
im = np.asarray(Image.open(a.albedo).convert("RGB")).astype(np.float32); H, W = im.shape[:2]
mk = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mk)
for f in F[sel]: d.polygon([(UV[v, 0] * W, UV[v, 1] * H) for v in f], fill=255)
from PIL import ImageFilter
m = np.asarray(mk) > 0; pad = np.asarray(mk.filter(ImageFilter.MaxFilter(5))) > 0   # the padding round the part follows it
med = np.median(im[m], 0); to = np.array([float(x) for x in a.to.split(",")]); k = 1 + (to / med - 1) * a.amount
x = im[pad] * k; im[pad] = np.where(x > 235, 235 + (x - 235) * 0.4, x).clip(0, 255)
Image.fromarray(im.round().astype(np.uint8)).save(a.albedo, quality=95)
print(f"[match] {a.bone}: {int(sel.sum())} faces, median {med.round()} -> {np.median(im[m], 0).round()}")
