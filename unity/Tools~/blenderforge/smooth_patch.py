"""Smooths a hard step out of a small patch of a rigged hero GLB, in place (regen-b, Aurex 2026-12-10: TRELLIS ended his right
sideburn in a square 1 cm step at ear height; paint can't hide an edge the light catches). Vertices inside --box (bind pose,
glTF: x left, y up, z forward) are averaged with their neighbours --iters times, fading to nothing over --fade metres at the
box's border. Vertices at one position (UV seams) move together, so no seam opens; weights, UVs and triangles are untouched.
    python smooth_patch.py IN.glb OUT.glb --box=x0,x1,y0,y1,z0,z1 [--iters 12] [--fade 0.012]
Run it before face-rig.mjs (its morphs are offsets from these positions)."""
import argparse, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("inp"); ap.add_argument("out"); ap.add_argument("--box", required=True)
ap.add_argument("--iters", type=int, default=12); ap.add_argument("--fade", type=float, default=0.012)
a = ap.parse_args()
b = np.array([float(x) for x in a.box.split(",")]).reshape(3, 2)
j, binb = glb_io.load(a.inp); binb = bytearray(binb)
mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; pa = prim["attributes"]["POSITION"]
V = glb_io.acc(j, binb, pa); F = glb_io.acc(j, binb, prim["indices"]).reshape(-1, 3).astype(int)
_, wid = np.unique(np.round(V / 2e-4).astype(np.int64), axis=0, return_inverse=True); wid = wid.ravel(); n = wid.max() + 1
cnt = np.bincount(wid, minlength=n)[:, None]
P = np.stack([np.bincount(wid, V[:, k], n) for k in range(3)], 1) / cnt
E = np.unique(np.sort(np.concatenate([wid[F][:, [0, 1]], wid[F][:, [1, 2]], wid[F][:, [2, 0]]]), axis=1), axis=0); E = E[E[:, 0] != E[:, 1]]
deg = np.bincount(E.ravel(), minlength=n)[:, None]
w = np.clip(np.min(np.concatenate([P - b[:, 0], b[:, 1] - P], 1), 1) / a.fade, 0, 1)[:, None]
Q = P.copy()
for _ in range(a.iters):
    s = np.zeros_like(Q); np.add.at(s, E[:, 0], Q[E[:, 1]]); np.add.at(s, E[:, 1], Q[E[:, 0]])
    Q += (s / np.maximum(deg, 1) - Q) * 0.5 * w
V2 = V + (Q - P)[wid]
glb_io.write_acc(binb, j, pa, V2); glb_io.save(a.out, j, binb)
mv = np.linalg.norm(Q - P, axis=1); print(f"[smooth] {os.path.basename(a.inp)}: {int((mv > 1e-4).sum())} positions moved, at most {mv.max() * 1000:.1f} mm")
