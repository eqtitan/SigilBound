"""Slide a hand-held chain weapon along its own axis inside the fist (pure numpy, like wing_chain.py / hoop_chain.py).

Ilsabet (regen worker A, 2026-12-14; the owner: "her flail is held upside down"): her flail was gripped at the top of
its handle, so the 22 cm haft left the fist on the little-finger side and the chain hung from the haft's far end. Her card
holds it the other way: the fist at the chain end of the handle, the chain leaving the little-finger side straight from
the fist, the long haft standing out of the thumb side. This moves every flail piece (the handle pieces rigid on the hand
and everything on the weapon's chain sb_<chain>_*) by --shift metres along the handle, toward its free end, and moves the
chain bones with it (node translation and inverse bind), so the fist closes over the chain end. Nothing else changes.

Usage: python flail_grip.py SRC.glb DST.glb [--hand hand_r] [--chain 64] [--shift 0.14]
"""
import sys, os, argparse, numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--hand", default="hand_r"); ap.add_argument("--chain", type=int, default=64)
    ap.add_argument("--shift", type=float, default=0.14)
    a = ap.parse_args()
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
    # the handle's axis (its longest principal direction), pointing away from the chain: toward the free end
    Gl = h.globals_(h.rest)
    root = Gl[h.joints[min(chain, key=lambda i: int(h.jnames[i].split("_")[2]))]][:3, 3]
    P = h.V[hv]; c0 = P.mean(0); u = np.linalg.svd(P - c0, full_matrices=False)[2][0]
    if np.dot(c0 - root, u) < 0: u = -u
    D = u * a.shift
    # vertices
    V = h.V.copy(); V[vs] += D
    prim = j["meshes"][0]["primitives"][0]
    G.write_acc(binb, j, prim["attributes"]["POSITION"], V.astype(np.float32))
    acc = j["accessors"][prim["attributes"]["POSITION"]]
    acc["min"] = [float(x) for x in V.min(0)]; acc["max"] = [float(x) for x in V.max(0)]
    # chain bones: the root's local translation (its parent's frame) and every chain joint's inverse bind
    ibm = np.array(h.IBM, dtype=np.float64)
    T = np.eye(4); T[:3, 3] = -D
    for i in chain:
        ibm[i] = ibm[i] @ T
        node = j["nodes"][h.joints[i]]
        par = next(k for k, n in enumerate(j["nodes"]) if h.joints[i] in n.get("children", []))
        if not j["nodes"][par].get("name", "").startswith(pre):   # only the chain's root hangs off a non-chain node
            Rp = Gl[par][:3, :3]
            t = np.array(node.get("translation", [0, 0, 0]), dtype=np.float64)
            node["translation"] = [float(x) for x in t + np.linalg.solve(Rp, D)]
    G.write_acc(binb, j, j["skins"][0]["inverseBindMatrices"], ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32))
    G.save(a.dst, j, binb)
    print(f"flail: {len(pieces)} pieces ({len(handle)} handle), {len(vs)} verts and {len(chain)} chain bones moved "
          f"{a.shift:.3f} m along the handle toward its free end, axis {np.round(u, 3).tolist()}")


if __name__ == "__main__":
    main()
