"""Paints clear eyes on a front eye close-up render (project_paint.mjs render HERO DIR eyes=0,0,0,Z,Y,0.06) for
projection back onto the hero's UVs. Ashmira's eyes shipped as a dull grey-brown smear where her portrait has bright
gold irises (lead, 2026-12-05: portraits are truth). Each --eye X,Y,HALF_W,HALF_H (pixels in the render) gets an almond
opening (two arcs), a shaded sclera, an iris (lighter centre, dark limbal ring), a pupil, a highlight and a dark upper
lash line; everything fades into the render over a few pixels so the lids and skin stay.
    python paint_irises.py EYES.png OUT.png --iris 238,178,44 --eye 170,172,118,42 --eye 830,172,118,42"""
import argparse
import numpy as np
from PIL import Image
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--iris", default="238,178,44"); ap.add_argument("--pupil", type=float, default=0.38, help="pupil radius / iris radius"); ap.add_argument("--eye", action="append", default=[])
ap.add_argument("--sclera", default="206,180,176"); ap.add_argument("--irisr", type=float, default=1.22, help="iris radius / half height: over 1, the lids cover its top and bottom (half-lidded)"); ap.add_argument("--lash", default="34,14,26")
a = ap.parse_args()
im = np.asarray(Image.open(a.src).convert("RGB")).astype(np.float32); H, W = im.shape[:2]
iris = np.array([float(x) for x in a.iris.split(",")]); scl = np.array([float(x) for x in a.sclera.split(",")]); lash = np.array([float(x) for x in a.lash.split(",")])
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); out = im.copy()
for spec in a.eye:
    cx, cy, hw, hh = (float(v) for v in spec.split(","))
    u = (xx - cx) / hw
    lid = hh * (1 - u * u)                                    # the opening's half height at this x (parabolic lids, pointed corners)
    v = yy - cy; edge = np.where(np.abs(u) < 1, lid - np.abs(v), -9.0)   # > 0 inside, px from the lid line
    inside = np.clip(edge / 3.0, 0, 1)[..., None]
    col = scl[None, None, :] * (1.0 - 0.28 * np.clip(-v / hh, 0, 1)[..., None] - 0.18 * np.abs(u)[..., None] ** 2)   # shaded under the upper lid and at the corners
    r = hh * a.irisr; d = np.hypot(xx - cx, v + hh * 0.10); t = np.clip(d / r, 0, 1)
    ic = iris[None, None, :] * (1.10 - 0.42 * t[..., None] ** 2.0)
    ic = np.where((t > 0.84)[..., None], iris * 0.40, ic)     # limbal ring
    ic = np.where((d < r * a.pupil)[..., None], np.array([18.0, 8.0, 6.0]), ic)   # pupil
    hl = np.hypot(xx - (cx - r * 0.34), v + r * 0.40) < r * 0.17
    ic = np.where(hl[..., None], np.array([255.0, 248.0, 226.0]), ic)
    k = np.clip((r - d) / 2.0, 0, 1)[..., None]; col = col * (1 - k) + ic * k
    out = out * (1 - inside) + col * inside
    # upper lash line: a dark band on the upper lid, thicker toward the outer corner
    band = np.where((np.abs(u) < 1.04), np.clip(1 - np.abs(v + lid) / (5.0 + 3.0 * np.abs(u)), 0, 1), 0.0)[..., None]
    out = out * (1 - band * 0.9) + lash * band * 0.9
    print(f"[iris] eye at ({cx:.0f}, {cy:.0f}), opening {2 * hw:.0f} x {2 * hh:.0f} px, iris radius {r:.0f} px")
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(a.out)
