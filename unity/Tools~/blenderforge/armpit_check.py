"""Does a generated body have armpits? (regen-b, the Silas trial, 2026-12-11) Slices a raw front-facing GLB (glTF: x across, y up)
every 5 mm from the neck down and finds, per side, the height where the arm first parts from the ribs. An arm fused to the ribs
far below the shoulder joint has no surface to stretch when it rises: Ashmira's parts 4-5 cm under her joint (10/10 test poses),
Zephyrine's 4 and 13 (5/10), Aurex's 15 (2/10), Silas's 20-21 (2/10). Heights are scaled to --height metres.
    python armpit_check.py BODY.glb [--height 1.85] [--shoulder 1.45]     --shoulder: the joint's height, when you know it
Without --shoulder it is taken as 79% of the height: wrong for horns, tall hats or big heads, so pass it for those."""
import argparse, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("--height", type=float, default=1.85); ap.add_argument("--shoulder", type=float, default=0)
a = ap.parse_args(); j, b = glb_io.load(a.glb); T = []
for m in j["meshes"]:
    for p in m["primitives"]:
        V = glb_io.acc(j, b, p["attributes"]["POSITION"]); T.append(V[glb_io.acc(j, b, p["indices"]).reshape(-1, 3).astype(int)])
T = np.concatenate(T).astype(float); lo, hi = T[..., 1].min(), T[..., 1].max(); k = a.height / (hi - lo)
T[..., 1] = (T[..., 1] - lo) * k; T[..., 0] = (T[..., 0] - (T[..., 0].min() + T[..., 0].max()) / 2) * k
sh = a.shoulder or 0.79 * a.height
def gaps(y, side):
    t = T[(T[..., 1].min(1) < y) & (T[..., 1].max(1) > y)]; iv = []
    for q in t:
        x = [(q[i][0] + (y - q[i][1]) / (q[(i + 1) % 3][1] - q[i][1]) * (q[(i + 1) % 3][0] - q[i][0])) * side for i in range(3) if (q[i][1] - y) * (q[(i + 1) % 3][1] - y) < 0]
        if len(x) == 2: iv.append((min(x), max(x)))
    iv.sort(); cur = None; g = 0
    for u, v in iv:
        if cur is not None and u > cur + 0.002 and cur > 0.06: g = max(g, u - cur)
        cur = v if cur is None else max(cur, v)
    return g
worst = 0
for name, side in (("left", 1), ("right", -1)):
    f = next((y for y in np.arange(sh + 0.08, sh - 0.45, -0.005) if gaps(y, side) > 0), None)
    if f is None: print(f"[armpit] {name}: the arm never parts from the body"); worst = 99; continue
    d = (sh - f) * 100; worst = max(worst, d); print(f"[armpit] {name}: arm parts from the ribs at {f:.2f} m, {d:.0f} cm under the shoulder joint ({sh:.2f} m); gap 10 cm lower {gaps(f - 0.10, side) * 100:.1f} cm")
print(f"[armpit] {os.path.basename(a.glb)}: " + ("OK (the arm parts within 6 cm)" if worst <= 6 else "WARN: the arm is fused to the ribs; expect stretched armpits when it rises"))
