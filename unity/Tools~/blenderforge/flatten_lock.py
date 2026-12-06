"""Presses a hair lock that stands off the face back onto the head (regen-b, Zephyrine 2026-12-05: a thin generated lock stood
5 cm proud of her right temple, a flat glassy card in the close-ups; welded into the hair cap, so it can't be cut away). In the
bind-pose --box (glTF axes: x left, y up, z forward), a smooth surface z = f(x, y) (quadratic, refitted without the points more
than --rise above it) stands for the skull and forehead; vertices more than --rise in front of it move back to --gap in front.
    python flatten_lock.py IN.glb OUT.glb --box x0,x1,y0,y1,z0,z1 [--rise 0.02] [--gap 0.006]"""
import argparse, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io
ap = argparse.ArgumentParser(); ap.add_argument("inp"); ap.add_argument("out")
ap.add_argument("--box", required=True); ap.add_argument("--rise", type=float, default=0.02); ap.add_argument("--gap", type=float, default=0.006)
a = ap.parse_args()
bx = [float(v) for v in a.box.split(",")]
j, b = glb_io.load(a.inp); b = bytearray(b)
mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
pa = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]["POSITION"]
V = glb_io.acc(j, b, pa)
m = (V[:, 0] >= bx[0]) & (V[:, 0] <= bx[1]) & (V[:, 1] >= bx[2]) & (V[:, 1] <= bx[3]) & (V[:, 2] >= bx[4]) & (V[:, 2] <= bx[5])
P = V[m]
def basis(x, y): return np.stack([np.ones_like(x), x, y, x * x, x * y, y * y], 1)
keep = np.ones(len(P), bool)
for _ in range(6):
    c, *_ = np.linalg.lstsq(basis(P[keep, 0], P[keep, 1]), P[keep, 2], rcond=None)
    r = P[:, 2] - basis(P[:, 0], P[:, 1]) @ c
    keep = r < a.rise * 0.75
proud = r > a.rise
idx = np.where(m)[0][proud]
V2 = V.copy(); V2[idx, 2] = (basis(P[proud, 0], P[proud, 1]) @ c) + a.gap
glb_io.write_acc(b, j, pa, V2)
glb_io.save(a.out, j, b)
print(f"[lock] {os.path.basename(a.inp)}: {int(m.sum())} vertices in the box, {len(idx)} pressed back (up to {r.max():.3f} m proud)")
