"""Dorian: small faces above his ears were baked almost black (occlusion 42 of 255), a black slot in every battle light (run 50811990270).
They take the median shade of the head round them and lie flat. Paint maps only, in place.

    py ear_slot.py HERO.glb HERO_ao.jpg HERO_normal.jpg
"""
import sys, numpy as np
from PIL import Image, ImageDraw
import glb_io as G
glb, aof, nmf = sys.argv[1:4]; h = G.Hero(glb); F, V, U = h.F, h.V, h.UV
ao = np.asarray(Image.open(aof).convert("L")).copy(); nm = np.asarray(Image.open(nmf).convert("RGB")).copy()
hd = (((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5)[F].all(1); c = V[F].mean(1); near = hd & (c[:, 1] > 1.70) & (c[:, 1] < 1.76) & (c[:, 2] < .125)
def mask(f, shape, grow=0):
    s = 4; im = Image.new("L", (shape[1] * s, shape[0] * s)); ImageDraw.Draw(im).polygon([tuple(p) for p in U[f] * [shape[1] * s, shape[0] * s]], fill=255)
    m = np.asarray(im).reshape(shape[0], s, shape[1], s).max((1, 3)) > 0
    for _ in range(grow): m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m
val = {f: np.median(ao[mask(F[f], ao.shape)]) for f in np.where(near)[0]}; bad = [f for f, v in val.items() if v < 70]; tone = np.median([v for v in val.values() if v >= 70])
ma = np.any([mask(F[f], ao.shape, 1) for f in bad], 0); mn = np.any([mask(F[f], nm.shape[:2], 1) for f in bad], 0)
keep_a, keep_n = np.zeros_like(ma), np.zeros_like(mn)
for f in np.where((U[F].max(1) >= U[F[bad]].min((0, 1)) - .01).all(1) & (U[F].min(1) <= U[F[bad]].max((0, 1)) + .01).all(1))[0]:
    if f not in bad: keep_a |= mask(F[f], ao.shape); keep_n |= mask(F[f], nm.shape[:2])
core_a, core_n = np.any([mask(F[f], ao.shape) for f in bad], 0), np.any([mask(F[f], nm.shape[:2]) for f in bad], 0)
print("faces", bad, "tone", tone, "| texels shared with others", (core_a & keep_a).sum(), "of", core_a.sum(), "| normals", (core_n & keep_n).sum(), "of", core_n.sum(), [V[F[f]].mean(0).round(3).tolist() for f in bad])
assert 1 <= len(bad) <= 8
ao[(ma & ~keep_a) | core_a] = tone; nm[(mn & ~keep_n) | core_n] = (128, 128, 255)
Image.fromarray(ao).save(aof, "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1"); Image.fromarray(nm).save(nmf, "JPEG", quality=88, optimize=True, comment=b"sb-tex-v1")
