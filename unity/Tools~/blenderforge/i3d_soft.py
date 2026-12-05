"""Soft re-weight of an image-to-3D hero's trunk and coat (PLAN step 159 step 2, BASE_BODY_PLAN section 11, L156).

TRELLIS heroes were weighted by bone heat on a fused soup: the upper arms took the chest and back, the thighs split a long
coat down the middle and the Head took a mantle down to the waist (Wystan). This replaces those weights with designed
ones, blended in by smooth ramps (no hard edges, L099):
  trunk   vertices inside the torso (|x| < x0, ramping out to x1, between y0 and y1 with ramps; optional "front" z ramp)
          go to the spine chain, graded by height between the joints (pelvis .. neck_01). This also takes the Head-owned
          mantle below y1. Recentre the trunk joints FIRST (i3d_refit.mjs recentre:HERO): with the spine on the chest and
          the arm pivots deep in the body, trunk weights only move the tear to the shoulder blades (L156).
  coat    (tried on Wystan, not used) vertices below the belt and farther than d0..d1 from both leg axes go to the pelvis
          at the belt, blending to the thighs (split left/right by x) at the hem; optional "back" / "xmax" ramps.
  keep    bone-name parts whose dominant vertices are never touched (hands, forearms: Wystan's staff strip).
Weights keep 4 influences, renormalised; untouched vertices keep their own. Judge on VISIBLE tear from the battle
cameras, not the stretch share of all triangles: the share counted hidden inner layers and called the coat fix worse
while the frames showed the back whole (L156). Run tear_check / i3d_group_audit before and after.
Usage: python3 i3d_soft.py SRC.glb DST.glb HERO     (Wystan: refit recentre:wystan -> compress-hd -> this)
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g

SOFT = {
    # Wystan (2026-12-05): trunk only. Every coat setting tried (pelvis at the belt -> thighs at the hem, back panel only,
    # wide left/right split, any pelvis share) tore the coat where TRELLIS fused it to the trousers and let the legs
    # through it in Jog and Death01 (visible tear up); the shipped leg weights stay. Coat options kept for other heroes.
    "wystan": dict(trunk=dict(x0=0.12, x1=0.36, y0=(0.74, 0.84), y1=(1.30, 1.42)),
                   keep=["hand", "lowerarm", "index", "middle", "ring", "pinky", "thumb"],
                   chain=["pelvis", "spine_01", "spine_02", "spine_03", "neck_01"]),
}


def ramp(v, a, b):
    """0 below a, 1 above b (smoothstep); a > b gives the falling ramp."""
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def jp(H, n): return np.linalg.inv(H.IBM[H.jnames.index(n)])[:3, 3]


def segd(P, a, b):
    ab = b - a; t = np.clip(((P - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)


def legdist(H):
    out = []
    for s in "lr":
        a, b, c = jp(H, f"thigh_{s}"), jp(H, f"calf_{s}"), jp(H, f"foot_{s}")
        out.append(np.minimum(segd(H.V, a, b), segd(H.V, b, c)))
    return np.min(out, 0)


def chain_weights(H, names, y):
    """Dense (n, nj) weights grading along the joint chain by height."""
    ys = np.array([jp(H, n)[1] for n in names]); idx = [H.jnames.index(n) for n in names]
    D = np.zeros((len(y), len(H.jnames)))
    k = np.clip(np.searchsorted(ys, y) - 1, 0, len(ys) - 2)
    t = np.clip((y - ys[k]) / (ys[k + 1] - ys[k]), 0, 1)
    D[np.arange(len(y)), np.array(idx)[k]] += 1 - t
    D[np.arange(len(y)), np.array(idx)[k + 1]] += t
    return D


def soft(H, p):
    V = H.V; n = len(V); nj = len(H.jnames)
    D = np.zeros((n, nj)); np.add.at(D, (np.repeat(np.arange(n), 4), H.J.ravel()), H.W.ravel())
    x, y = V[:, 0], V[:, 1]
    dom = H.J[np.arange(n), H.W.argmax(1)]
    keep = np.isin(dom, [i for i, nm in enumerate(H.jnames) if any(k in nm for k in p.get("keep", []))])
    if "coat" in p:
        c = p["coat"]; d = legdist(H)
        a = ramp(d, c["d0"], c["d1"]) * ramp(y, c["belt"][1], c["belt"][0]) * ~keep
        if "back" in c: a = a * ramp(V[:, 2], c["back"][0], c["back"][1])     # only the panel behind the legs (z falls)
        if "xmax" in c: a = a * ramp(np.abs(x), c["xmax"][1], c["xmax"][0])
        pel = c["p_hem"] + (c["p_belt"] - c["p_hem"]) * np.clip((y - c["y_hem"]) / (c["belt"][0] - c["y_hem"]), 0, 1)
        sl = ramp(x, -c["split"], c["split"])          # +x is the hero's left
        T = np.zeros((n, nj)); T[:, H.jnames.index("pelvis")] = pel
        T[:, H.jnames.index("thigh_l")] = (1 - pel) * sl; T[:, H.jnames.index("thigh_r")] = (1 - pel) * (1 - sl)
        D = D * (1 - a[:, None]) + T * a[:, None]
    if "trunk" in p:
        t = p["trunk"]
        a = ramp(np.abs(x), t["x1"], t["x0"]) * ramp(y, *t["y0"]) * ramp(y, t["y1"][1], t["y1"][0]) * ~keep
        if "front" in t: a = a * ramp(V[:, 2], *t["front"])                   # only the chest side (z rises to the front)
        T = chain_weights(H, p["chain"], y)
        D = D * (1 - a[:, None]) + T * a[:, None]
    top = np.argsort(-D, 1)[:, :4]; W = np.take_along_axis(D, top, 1)
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    changed = np.abs(np.sort(W, 1) - np.sort(H.W, 1)).max(1) > 1e-3
    return top.astype(np.uint16), W.astype(np.float32), int(changed.sum())


def patch(src, dst, hero, p=None):
    H = g.Hero(src); J, W, nch = soft(H, p or SOFT[hero])
    j, b = g.load(src); binb = bytearray(b)
    mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    g.write_acc(binb, j, at["JOINTS_0"], J); g.write_acc(binb, j, at["WEIGHTS_0"], W)
    g.save(dst, j, binb)
    return nch


if __name__ == "__main__":
    src, dst, hero = sys.argv[1:4]
    print(f"[soft] {hero}: {patch(src, dst, hero)} vertices re-weighted -> {dst}")
