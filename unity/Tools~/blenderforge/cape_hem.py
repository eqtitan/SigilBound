"""Raise a cape's hem by squeezing its lower part upward (Stormbearer, build 49141405498 checks: cape_legs.mjs found the
bottom 15 cm of his mid-calf cape inside his legs in Hit_Chest, Hit_Kneel, Hit_Head and Defeat_Slump; in Hit_Kneel his
foot showed through the hem from behind. Leg, foot and swing-limit colliders did not move it, so the cloth is shortened).

    python cape_hem.py SRC.glb DST.glb --lift 0.16 [--top 1.0]

Cape vertices = more than half weighted to the cape chains (sb_2x_*, as cape_legs.mjs counts them). Their rest height y in
[hem, top] maps linearly onto [hem + lift, top], so the hem rises by `lift` and nothing above `top` moves; x and z stay.
Only POSITION changes (vertex count and order, UVs, weights and the hem stripe of the texture stay), so the spring chains and
every index tool still fit.
"""
import sys, os, argparse, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--lift", type=float, required=True); ap.add_argument("--top", type=float, default=1.0)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    jn = np.array(h.jnames); cape_bone = np.array([bool(re.match(r"^sb_2\d_", n)) for n in jn])
    sw = sum(h.W[:, k] * cape_bone[h.J[:, k]] for k in range(h.J.shape[1]))
    cv = sw > 0.5
    if not cv.any(): sys.exit("no cape vertices (sb_2x_ weights)")
    y = h.V[:, 1]; hem = y[cv].min()
    if a.top <= hem + a.lift: sys.exit(f"--top {a.top} must be above the new hem {hem + a.lift:.2f}")
    sel = cv & (y < a.top)
    V = h.V.copy(); V[sel, 1] = a.top - (a.top - y[sel]) * (a.top - hem - a.lift) / (a.top - hem)
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["POSITION"], V); G.save(a.dst, j, binb)
    print(f"cape vertices {int(cv.sum())}; hem {hem:.3f} -> {V[cv, 1].min():.3f} m; {int(sel.sum())} vertices below {a.top} m squeezed "
          f"by {(a.top - hem - a.lift) / (a.top - hem):.3f}")


if __name__ == "__main__":
    main()
