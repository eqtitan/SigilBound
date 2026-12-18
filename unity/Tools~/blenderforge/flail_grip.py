"""Re-seat a hand-held chain weapon in the fist (pure numpy, like wing_chain.py / hoop_chain.py).

Ilsabet (regen worker A, 2026-12-14). Her flail was built with the fist near the top (pommel) of the handle, the haft
and chain leaving the little-finger side, so with her arm down the handle hung below the fist and the chain from its
tip: the owner read it as "held upside down". Her card holds it like a sword hilt: the fist at the pommel end, the
handle standing out of the THUMB side, the chain fixed to the handle's far tip, so the handle is the lever that swings
the ball (owner, 2026-12-14: "The bat is used to swing the chained ball").

--turn (the fix): turns every flail piece (the handle pieces rigid on the hand and everything on the weapon's chain
sb_<chain>_*) 180 degrees about the vertical through the fist, so the handle leaves the thumb side, and seats the palm
--palm-to metres below the pommel tip (it was --palm-from). The chain bones turn with it (the root's local transform
and every chain joint's inverse bind), so the chain and ball physics hang from the handle's tip. Normals turn too.
--shift S (the first try, rejected by the owner): slides the flail S metres along the handle, toward its free end.
Nothing else changes.

Usage: python flail_grip.py SRC.glb DST.glb --turn [--angle 180] [--lift 0] [--palm-from 0.084] [--palm-to 0.058] [--hand hand_r] [--chain 64]
       python flail_grip.py SRC.glb DST.glb --shift 0.14
"""
import sys, os, argparse, numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--hand", default="hand_r"); ap.add_argument("--chain", type=int, default=64)
    ap.add_argument("--shift", type=float, default=None)
    ap.add_argument("--turn", action="store_true")
    ap.add_argument("--palm-from", type=float, default=0.084)   # pommel tip to palm centre as built (0.758 - 0.674)
    ap.add_argument("--palm-to", type=float, default=0.058)     # after the turn: a short pommel under the little finger
    ap.add_argument("--angle", type=float, default=180.0)       # turn about the vertical through the fist, degrees
    ap.add_argument("--lift", type=float, default=0.0)          # then raise the handle's tip this many degrees above level
    a = ap.parse_args()
    if a.turn == (a.shift is not None): sys.exit("give exactly one of --turn or --shift")
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    hi = h.jnames.index(a.hand)
    pre = f"sb_{a.chain}_"
    chain = [i for i, n in enumerate(h.jnames) if n.startswith(pre)]
    if not chain: sys.exit("no chain " + pre)
    allowed = set(chain) | {hi}
    wid = G.weld(h.V); comp = G.components(h.F, wid)
    pieces, handle = [], []
    for c in np.unique(comp):
        vs = np.unique(h.F[comp == c].ravel())
        used = set(h.J[vs][h.W[vs] > 0].ravel().tolist())
        if not used <= allowed: continue
        pieces.append(vs)
        if used == {hi}: handle.append(vs)
    if not handle: sys.exit("no handle pieces rigid on " + a.hand)
    vs = np.unique(np.concatenate(pieces)); hv = np.unique(np.concatenate(handle))
    # the handle's axis (its longest principal direction), pointing away from the chain: toward the pommel
    Gl = h.globals_(h.rest)
    root = Gl[h.joints[min(chain, key=lambda i: int(h.jnames[i].split("_")[2]))]][:3, 3]
    P = h.V[hv]; c0 = P.mean(0); u = np.linalg.svd(P - c0, full_matrices=False)[2][0]
    if np.dot(c0 - root, u) < 0: u = -u
    M = np.eye(4)
    if a.turn:
        top = c0 + u * float(np.max((P - c0) @ u))                # the pommel tip on the axis
        palm = top - u * a.palm_from                               # where the palm sits now (stays put)
        seat = top - u * a.palm_to                                 # the handle point that goes into the palm
        t = np.radians(a.angle); R = np.array([[np.cos(t), 0, np.sin(t)], [0, 1, 0], [-np.sin(t), 0, np.cos(t)]])
        if a.lift:   # tip up: about the level axis across the handle, through the palm
            d = R @ (-u); k = np.cross(d, [0.0, 1.0, 0.0]); k /= np.linalg.norm(k)
            th = -np.radians(a.lift); K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
            Rl = np.eye(3) + np.sin(th) * K + (1 - np.cos(th)) * K @ K
            if (Rl @ d)[1] < d[1]: Rl = Rl.T
            R = Rl @ R
        M[:3, :3] = R; M[:3, 3] = palm - R @ seat                  # X' = palm + R (X - seat)
        what = f"turned {a.angle:.0f} deg, tip raised {a.lift:.0f} deg, about the vertical through the fist (palm {a.palm_to:.3f} m under the pommel tip)"
    else:
        M[:3, 3] = u * a.shift
        what = f"moved {a.shift:.3f} m along the handle toward its free end"
    # vertices and normals
    V = h.V.copy(); V[vs] = V[vs] @ M[:3, :3].T + M[:3, 3]
    prim = j["meshes"][0]["primitives"][0]
    G.write_acc(binb, j, prim["attributes"]["POSITION"], V.astype(np.float32))
    if "NORMAL" in prim["attributes"] and h.N is not None:
        N = np.array(h.N, dtype=np.float64); N[vs] = N[vs] @ M[:3, :3].T
        G.write_acc(binb, j, prim["attributes"]["NORMAL"], N.astype(np.float32))
    if "TANGENT" in prim["attributes"]: sys.exit("tangents present: turn them too before using this")
    # chain bones: the root's local transform (its parent's frame) and every chain joint's inverse bind
    ibm = np.array(h.IBM, dtype=np.float64); Minv = np.linalg.inv(M)
    for i in chain:
        ibm[i] = ibm[i] @ Minv
        node = j["nodes"][h.joints[i]]
        par = next(k for k, n in enumerate(j["nodes"]) if h.joints[i] in n.get("children", []))
        if not j["nodes"][par].get("name", "").startswith(pre):   # only the chain's root hangs off a non-chain node
            L = np.linalg.inv(Gl[par]) @ M @ Gl[h.joints[i]]
            node["translation"] = [float(x) for x in L[:3, 3]]
            node["rotation"] = [float(x) for x in G.mat_rot(L)]
    G.write_acc(binb, j, j["skins"][0]["inverseBindMatrices"], ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32))
    G.save(a.dst, j, binb)
    print(f"flail: {len(pieces)} pieces ({len(handle)} handle), {len(vs)} verts and {len(chain)} chain bones {what}, "
          f"axis {np.round(u, 3).tolist()}")


if __name__ == "__main__":
    main()
