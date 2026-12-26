"""Shorten and lift the muzzle of an animal hood so the wearer's face shows (Nettle, review 2026-12-10: the generated fox muzzle
reached 13 cm past his face and hid his eyes from the battle camera and the hero page; his card has a short fox nose on the brow
and a boy's smiling face below it). Works on the rigged GLB: only vertices of the head bone above --y0 and in front of --z0 move,
so the face below, the weights, UVs, rig and face morphs stay.

  depth:  z' = z0 + (z - z0) * --keep        (a 20 cm muzzle with keep 0.4 becomes 8 cm)
  lift:   y' = y + --lift * smooth(how far in front of z0), so the muzzle's lower edge rises off the eyes
Both fade in over --fade metres above --y0. Normals are rebuilt for the moved triangles.

    python hood_short.py HERO.glb OUT.glb --y0 1.49 --z0 0.10 [--keep 0.4] [--lift 0.05] [--fade 0.03]
"""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
ap.add_argument("--y0", type=float, required=True); ap.add_argument("--z0", type=float, required=True)
ap.add_argument("--keep", type=float, default=0.4); ap.add_argument("--lift", type=float, default=0.05); ap.add_argument("--fade", type=float, default=0.03)
a = ap.parse_args()
h = G.Hero(a.src); V, F = h.V.astype(float), h.F
dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
sm = lambda t: (lambda c: c * c * (3 - 2 * c))(np.clip(t, 0, 1))
m = (dom == "Head") & (V[:, 1] > a.y0) & (V[:, 2] > a.z0)
w = sm((V[:, 1] - a.y0) / a.fade) * m
P = V.copy(); d = V[:, 2] - a.z0; reach = max(d[m].max(), 1e-6)
P[:, 2] = V[:, 2] - w * d * (1 - a.keep); P[:, 1] = V[:, 1] + w * a.lift * sm(d / (0.5 * reach))
j, b = G.load(a.src); b = bytearray(b)
pr = max((p for q in j["meshes"] for p in q["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
assert j["accessors"][pr["attributes"]["POSITION"]]["count"] == len(V), "one main primitive expected"
G.write_acc(b, j, pr["attributes"]["POSITION"], P.astype(np.float32))
if "NORMAL" in pr["attributes"]:
    N = G.acc(j, b, pr["attributes"]["NORMAL"]).astype(float); t = F[(w[F] > 0).any(1)]; wid = G.weld(V)
    fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); acc = np.zeros((wid.max() + 1, 3))
    for k in range(3): np.add.at(acc, wid[F[:, k]], fn)
    n = acc[wid]; n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12; mv = np.unique(t); N[mv] = n[mv]
    G.write_acc(b, j, pr["attributes"]["NORMAL"], N.astype(np.float32))
G.save(a.dst, j, b)
print(f"{os.path.basename(a.src)}: muzzle of {int((w > 0).sum())} vertices, front {V[m, 2].max():.3f} -> {P[m, 2].max():.3f} m, lifted up to {a.lift * 100:.0f} cm")
