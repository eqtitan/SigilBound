"""Pull a stray spike of a generated body back to the surface it sticks out of (Nettle, 2026-12-10: one corner of his tunic
skirt stood 10 cm off his right hip as a dark shard). Rest pose, GLB metres (+x the hero's left): vertices of --bones inside the
y and z range and beyond --at on the --side (+1 or -1) keep only --keep of the distance past it.

    python squash_spike.py HERO.glb --bones thigh_r --side -1 --at 0.20 --y 0.69,0.82 --z -0.06,0.09 [--keep 0.08]
"""
import sys, os, argparse
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("--bones", required=True); ap.add_argument("--side", type=int, required=True)
ap.add_argument("--at", type=float, required=True); ap.add_argument("--y", required=True); ap.add_argument("--z", required=True); ap.add_argument("--keep", type=float, default=0.08)
argv = []
for x in sys.argv[1:]: argv[-1:] = [argv[-1] + "=" + x] if argv and argv[-1].startswith("--") and "=" not in argv[-1] else ([argv[-1]] if argv else []) + [x]
a = ap.parse_args(argv)
h = G.Hero(a.glb); V = h.V.astype(float); dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
y0, y1 = map(float, a.y.split(",")); z0, z1 = map(float, a.z.split(",")); out = V[:, 0] * a.side - a.at
m = (out > 0) & np.isin(dom, a.bones.split(",")) & (V[:, 1] > y0) & (V[:, 1] < y1) & (V[:, 2] > z0) & (V[:, 2] < z1)
P = V.copy(); P[m, 0] = a.side * (a.at + out[m] * a.keep); j, b = G.load(a.glb); b = bytearray(b)
G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["POSITION"], P.astype(np.float32)); G.save(a.glb, j, b)
print(f"{os.path.basename(a.glb)}: {int(m.sum())} vertices pulled in, {out[m].max() * 100 if m.any() else 0:.0f} cm past the surface -> {out[m].max() * a.keep * 100 if m.any() else 0:.0f} cm")
