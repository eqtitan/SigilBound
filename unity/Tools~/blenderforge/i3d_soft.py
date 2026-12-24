"""Soft re-weight of an image-to-3D hero's trunk and coat (PLAN step 159 step 2, BASE_BODY_PLAN section 11, L478).

TRELLIS heroes were weighted by bone heat on a fused soup: the upper arms took the chest and back, the thighs split a long
coat down the middle and the Head took a mantle down to the waist (Wystan). This replaces those weights with designed
ones, blended in by smooth ramps (no hard edges, L099):
  trunk   vertices inside the torso (|x| < x0, ramping out to x1, between y0 and y1 with ramps; optional "front" z ramp)
          go to the spine chain, graded by height between the joints (pelvis .. neck_01). This also takes the Head-owned
          mantle below y1. Recentre the trunk joints FIRST (i3d_refit.mjs recentre:HERO): with the spine on the chest and
          the arm pivots deep in the body, trunk weights only move the tear to the shoulder blades (L478).
  coat    (tried on Wystan, not used) vertices below the belt and farther than d0..d1 from both leg axes go to the pelvis
          at the belt, blending to the thighs (split left/right by x) at the hem; optional "back" / "xmax" ramps.
          "cx" moves the middle (Poppy stands 12 cm beside x 0); "behind" (z0, z1, x0, x1) takes everything behind the back at
          full strength out to x0 (Neve's hair, fused to her gown: it bends down the back with the spine).
  legs    bone heat left the backs of the calves and the feet on the pelvis, so each stride pulled a sheet out of the leg.
          Vertices within r of the leg's middle line (rows: y, left x, left z, right x, right z, r) go to thigh / calf /
          foot / ball with short blends at the knee and ankle; cloth outside r is not touched. "top" ramps it out.
  move    [box, from-bones, to-bone]: hands the share of some bones inside a box to one other bone (cape corners that
          followed the floating blades, halo rays split between the head and the chest); "soft" in the box ramps its y ends.
  cut     [box, bones A, bones B]: drops the few faces in a box that weld a part of A to a part of B (knees that touch in
          the generated pose). Look at the frames: a cut face is a hole.
  keep    bone-name parts whose dominant vertices are never touched (hands, forearms: Wystan's staff strip).
Weights keep 4 influences, renormalised; untouched vertices keep their own. Judge on VISIBLE tear from the battle
cameras, not the stretch share of all triangles: the share counted hidden inner layers and called the coat fix worse
while the frames showed the back whole (L478). Run tear_check / i3d_group_audit before and after.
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
    # 2026-12-24, after i3d_refit recentre:HERO (joints in the middle first), L478 follow-up:
    "neve": dict(trunk=dict(x0=0.14, x1=0.28, y0=(0.90, 0.96), y1=(1.46, 1.56), behind=(-0.10, -0.13, 0.31, 0.34)),
                 legs=dict(rows=[(0.0, 0.12, 0.0, -0.12, 0.0, 0.22), (0.12, 0.10, -0.03, -0.10, -0.03, 0.18),
                                 (0.2, 0.10, -0.04, -0.10, -0.04, 0.10), (0.5, 0.11, -0.02, -0.10, -0.02, 0.105),
                                 (0.75, 0.10, 0.03, -0.09, 0.03, 0.09)], top=(0.62, 0.74)),
                 keep=["hand", "lowerarm", "index", "middle", "ring", "pinky", "thumb"],
                 chain=["pelvis", "spine_01", "spine_02", "spine_03", "neck_01"]),
    "aurex": dict(trunk=dict(x0=0.15, x1=0.26, y0=(0.84, 0.94), y1=(1.28, 1.38)),
                  legs=dict(rows=[(0.0, 0.12, 0.02, -0.10, -0.02, 0.22), (0.12, 0.11, -0.01, -0.09, -0.05, 0.14),
                                  (0.25, 0.13, -0.04, -0.12, -0.08, 0.13), (0.38, 0.12, -0.03, -0.12, -0.05, 0.135), (0.5, 0.11, -0.02, -0.12, -0.03, 0.15),
                                  (0.8, 0.09, -0.01, -0.11, -0.02, 0.115)], top=(0.66, 0.78)),
                  move=[(dict(x=(-0.33, 0.33), y=(0.2, 0.45), z=(-0.5, -0.12)), ["spine_0", "clavicle"], "pelvis"),
                        (dict(x=(-0.262, 0.262), y=(0.44, 0.95), z=(-0.5, -0.06)), ["spine_0", "clavicle"], "pelvis"),
                        (dict(x=(-0.6, 0.6), y=(1.6, 2.0), z=(-0.5, -0.05)), ["Head", "neck", "clavicle"], "spine_03"),
                        (dict(x=(0.09, 0.6), y=(1.47, 1.61), z=(-0.5, -0.06)), ["Head", "neck", "clavicle"], "spine_03"),
                        (dict(x=(-0.6, -0.108), y=(1.47, 1.61), z=(-0.5, -0.06)), ["Head", "neck", "clavicle"], "spine_03"),
                        (dict(x=(-0.108, 0.09), y=(1.47, 1.61), z=(-0.5, -0.115)), ["Head", "neck", "clavicle"], "spine_03"),
                        (dict(x=(0.04, 0.16), y=(0.34, 0.82), z=(0.098, 0.2), soft=0.12), ["pelvis", "calf"], "thigh_l"),
                        (dict(x=(-0.16, -0.04), y=(0.34, 0.82), z=(0.098, 0.2), soft=0.12), ["pelvis", "calf"], "thigh_r")],
                  cut=[(dict(x=(-0.03, 0.04), y=(0.4, 0.6)), ["thigh_l", "calf_l"], ["thigh_r", "calf_r"]),
                       (dict(y=(0.05, 0.2), z=(-0.13, -0.07)), ["spine_03"], ["spine_03"])],   # a chip that floated by his foot
                  keep=["hand", "lowerarm", "index", "middle", "ring", "pinky", "thumb"],
                  chain=["pelvis", "spine_01", "spine_02", "spine_03", "neck_01"]),
    "poppy": dict(trunk=dict(cx=-0.12, x0=0.09, x1=0.16, y0=(0.88, 0.96), y1=(1.18, 1.25)),
                  move=[(dict(x=(-0.5, 0.3), y=(0.62, 0.9), z=(0.17, 0.5)), ["thigh"], "pelvis")],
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


def inbox(V, box):
    m = np.ones(len(V), bool)
    for k, ax in enumerate("xyz"):
        if ax in box: m &= (V[:, k] > box[ax][0]) & (V[:, k] < box[ax][1])
    return m


def cut_faces(H, J, W, cuts):
    """Faces to keep: False for one inside a cut box whose corners are led by bones of both sides."""
    keep = np.ones(len(H.F), bool); dom = J[np.arange(len(J)), W.argmax(1)][H.F]
    for box, A, B in cuts:
        ia, ib = ([i for i, nm in enumerate(H.jnames) if any(q in nm for q in S)] for S in (A, B))
        keep &= ~(inbox(H.V, box)[H.F].all(1) & np.isin(dom, ia).any(1) & np.isin(dom, ib).any(1))
    return keep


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
        side = ramp(np.abs(x - t.get("cx", 0)), t["x1"], t["x0"])
        if "behind" in t: side = np.maximum(side, ramp(V[:, 2], *t["behind"][:2]) * ramp(np.abs(x), t["behind"][3], t["behind"][2]))
        a = side * ramp(y, *t["y0"]) * ramp(y, t["y1"][1], t["y1"][0]) * ~keep
        if "front" in t: a = a * ramp(V[:, 2], *t["front"])                   # only the chest side (z rises to the front)
        T = chain_weights(H, p["chain"], y)
        D = D * (1 - a[:, None]) + T * a[:, None]
    if "legs" in p:
        R = np.array(p["legs"]["rows"]); at = lambda k: np.interp(y, R[:, 0], R[:, k])
        for s, cx, cz in (("l", at(1), at(2)), ("r", at(3), at(4))):
            d = np.hypot(x - cx, V[:, 2] - cz); same = x > 0 if s == "l" else x < 0
            a = (d < at(5)) * same * ramp(y, p["legs"]["top"][1], p["legs"]["top"][0]) * ~keep
            kn, an, ba = (jp(H, f"{b}_{s}") for b in ("calf", "foot", "ball"))
            below = ramp(y, kn[1] + 0.05, kn[1] - 0.05); foot = ramp(y, an[1] + 0.03, an[1] - 0.02)
            toe = ramp(V[:, 2], ba[2] - 0.02, ba[2] + 0.02) * foot
            T = np.zeros((n, nj))
            for b, w in ((f"thigh_{s}", 1 - below), (f"calf_{s}", below * (1 - foot)), (f"foot_{s}", foot * (1 - toe)), (f"ball_{s}", toe)):
                T[:, H.jnames.index(b)] = w
            D = D * (1 - a[:, None]) + T * a[:, None]
    for box, src, dst in p.get("move", []):
        a = inbox(V, box).astype(float)
        if "soft" in box: a *= ramp(y, box["y"][0], box["y"][0] + box["soft"]) * ramp(y, box["y"][1], box["y"][1] - box["soft"])
        fr = [i for i, nm in enumerate(H.jnames) if any(q in nm for q in src) and nm != dst]
        share = D[:, fr] * a[:, None]; D[:, fr] -= share; D[:, H.jnames.index(dst)] += share.sum(1)
    top = np.argsort(-D, 1)[:, :4]; W = np.take_along_axis(D, top, 1)
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    changed = np.abs(np.sort(W, 1) - np.sort(H.W, 1)).max(1) > 1e-3
    return top.astype(np.uint16), W.astype(np.float32), int(changed.sum())


def patch(src, dst, hero, p=None):
    p = p or SOFT[hero]; H = g.Hero(src); J, W, nch = soft(H, p)
    j, b = g.load(src); binb = bytearray(b)
    mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    g.write_acc(binb, j, at["JOINTS_0"], J); g.write_acc(binb, j, at["WEIGHTS_0"], W)
    if "cut" in p:
        keep = cut_faces(H, J, W, p["cut"]); acc = j["accessors"][j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["indices"]]
        idx = H.F[keep].ravel(); bv = j["bufferViews"][acc["bufferView"]]; o = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        raw = idx.astype({5123: np.uint16, 5125: np.uint32}[acc["componentType"]]).tobytes()
        binb[o:o + len(raw)] = raw; acc["count"] = len(idx)
        print(f"[soft] {hero}: {int((~keep).sum())} faces cut")
    g.save(dst, j, binb)
    return nch


if __name__ == "__main__":
    src, dst, hero = sys.argv[1:4]
    print(f"[soft] {hero}: {patch(src, dst, hero)} vertices re-weighted -> {dst}")
