# morw_notch.py - Morwenna's right-shoulder notch (open-fault list, L330): with her arm lowered (Spell_Simple_Idle_Loop,
# Idle) a small open V showed the backdrop at the top front of her right upper arm, where the shoulder feathers'
# lower edge (clavicle_r), the arm skin (upperarm_r) and the bodice (spine_03) meet. The surfaces are closed; they part
# along the silhouette when the arm drops. Fix: the feathers' lower front edge is brought down over the arm top and the
# bodice junction, and pushed a few mm out along its normal so it lies on the skin. Only POSITION changes.
#   python morw_notch.py IN.glb OUT.glb ALBEDO [SIDE=r]   (run on the finished GLB, after own_bone; mirrored for "l")
# Feathers are told from skin by their paint (dark), not by weight: the bodice and shoulder skin carry clavicle weight too.
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G

DROP, OUT = 0.040, 0.004          # m: how far the lowest feather edge comes down, and out off the skin
SMOOTH = 3                        # passes easing the move over neighbours (without them, 3 cm folded triangles over: back faces)
Y_EDGE, Y_SPAN = 1.535, 0.07      # m: feathers below Y_EDGE move, the lowest of them fully (smoothstep over Y_SPAN)
X_IN, X_OUT = -0.09, -0.25        # m: the patch across the shoulder, full between them, easing out over 3 cm
Z_BACK = -0.03                    # m: only the front half (the notch is at the front of the arm)


def ss(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)


def main(src, dst, albedo, side="r"):
    j, b = G.load(src); b = bytearray(b); h = G.Hero(src); V = h.V.copy(); s = 1 if side == "r" else -1
    jn = list(h.jnames); cl = jn.index("clavicle_" + side)
    wcl = (h.W * (h.J == cl)).sum(1)
    x = V[:, 0] * s                                           # right side is -x
    from PIL import Image
    al = np.asarray(Image.open(albedo).convert("L"), float); hh, ww = al.shape
    lum = al[np.clip((h.UV[:, 1] % 1) * hh, 0, hh - 1).astype(int), np.clip((h.UV[:, 0] % 1) * ww, 0, ww - 1).astype(int)]
    feather = (wcl > 0.3) & (lum < 90)                        # pale corners are skin and never move
    tx = ss((X_IN - x) / 0.03) * ss((x - X_OUT) / 0.03)
    ty = ss((Y_EDGE - V[:, 1]) / Y_SPAN)
    tz = ss((V[:, 2] - Z_BACK) / 0.04)
    w = np.where(feather, tx * ty * tz, 0.0)
    # one move per position: corners split at UV seams share a position but not a normal or weight, and must stay welded;
    # where the feathers are welded to the skin (arm, bodice) the smallest move wins, so only the free feather edge comes down
    _, pid = np.unique(np.round(V / 1e-6).astype(np.int64), axis=0, return_inverse=True); pid = pid.ravel(); npid = pid.max() + 1
    wp = np.ones(npid); np.minimum.at(wp, pid, w)            # a position any skin corner touches stays put: the skin never moves
    Np = np.zeros((npid, 3)); np.add.at(Np, pid, h.N); Np /= np.linalg.norm(Np, axis=1, keepdims=True) + 1e-12
    # ease the move over the welded surface (pinned skin stays 0): a step between neighbours folds triangles over
    Fp = pid[h.F]; E = np.r_[Fp[:, [0, 1]], Fp[:, [1, 2]], Fp[:, [2, 0]]]
    pin = wp < 1e-9
    for _ in range(SMOOTH):
        acc = np.zeros(npid); cnt = np.zeros(npid)
        np.add.at(acc, E[:, 0], wp[E[:, 1]]); np.add.at(acc, E[:, 1], wp[E[:, 0]]); np.add.at(cnt, E[:, 0], 1); np.add.at(cnt, E[:, 1], 1)
        wp = np.where(pin, 0.0, 0.5 * wp + 0.5 * acc / np.maximum(cnt, 1))
    w = wp[pid]; N = Np[pid]
    V[:, 1] -= DROP * w
    V += N * (OUT * w)[:, None]
    prim = j["meshes"][next(n for n in j["nodes"] if "mesh" in n and "skin" in n)["mesh"]]["primitives"][0]
    G.write_acc(b, j, prim["attributes"]["POSITION"], V.astype(np.float32)); G.save(dst, j, b)
    print(f"[morw_notch] {int((w > 0.01).sum())} feather vertices brought down (up to {DROP * 100:.0f} cm) over the {side} arm top")


if __name__ == "__main__":
    main(*sys.argv[1:5])
