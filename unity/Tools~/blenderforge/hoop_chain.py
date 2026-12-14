"""hoop_chain.py - put a rigid hoop round the hips on one stiff spring bone that the floor can tip (Chain kind, sb_64).

    python hoop_chain.py SRC.glb DST.glb [--bone pelvis] [--min-reach 0.3]

Aveline v3 (regen worker A, 2026-12-14; gear-system's review): her weaving hoop was bound 100% to the pelvis, so lying in
Death01 it stood upright and half of it went through the floor. The hoop pieces (connected pieces whose weights are only
--bone and the hands, reaching more than --min-reach from the bone: the ring, the thread chords and the hand threads) move
from --bone to a chain sb_64_0 (its root at the ring's centre, rotation-free like wing_chain.py) with sb_64_1 and its tip sb_64_2
on the ring's axis, pointing down. The game's spring solver (SpringRigs "aveline:chain") holds it there while she stands; lying, gravity
pulls the level axis down and the ring lies flat round her instead of standing through the floor.
"""
import sys, os, argparse, math, numpy as np

AXIS = 0.22   # tip length (m): shorter than her lying hip height, so a tip pointing down clears the floor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def quat_of(R):
    w = math.sqrt(max(0.0, 1 + R[0, 0] + R[1, 1] + R[2, 2])) / 2
    return [(R[2, 1] - R[1, 2]) / (4 * w), (R[0, 2] - R[2, 0]) / (4 * w), (R[1, 0] - R[0, 1]) / (4 * w), w]


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--bone", default="pelvis"); ap.add_argument("--min-reach", type=float, default=0.3)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    if any(n.get("name", "").startswith("sb_64_") for n in j["nodes"]): sys.exit("already has sb_64")
    bi = h.jnames.index(a.bone); bnode = h.joints[bi]
    ok = {bi} | {h.jnames.index(n) for n in ("hand_l", "hand_r") if n in h.jnames}
    wid = G.weld(h.V); comp = G.components(h.F, wid)
    Gl = h.globals_(h.rest); bp = Gl[bnode][:3, 3]
    hoop = []
    for c in np.unique(comp):
        vs = np.unique(h.F[comp == c].ravel())
        used = set(h.J[vs][h.W[vs] > 0].ravel().tolist())
        if not used <= ok or bi not in used: continue
        if np.linalg.norm((h.V[vs] - bp)[:, [0, 2]], axis=1).max() < a.min_reach: continue
        hoop.append(vs)
    if not hoop: sys.exit("no hoop pieces on " + a.bone)
    vs = np.unique(np.concatenate(hoop))
    ring = vs[(h.W[vs] * (h.J[vs] == bi)).sum(1) > 0.999]
    P = h.V[ring]; centre = np.array([np.median(P[:, 0]), np.median(P[:, 1]), np.median(P[:, 2])])
    R = float(np.median(np.linalg.norm((P - centre)[:, [0, 2]], axis=1)))
    # the tip: on the ring's axis, AXIS m BELOW its centre, so gravity holds it while she stands. Lying (face up or down), the axis lies
    # level and gravity pulls the tip down, which turns the ring flat round her. Tried and rejected (2026-12-14): a tip on the ring (the
    # floor stops it about 22 degrees into the turn, the ring still stood through the floor); an axis pointing up (gravity flipped it
    # over in a kneel and the ring stayed upright when she stood).
    tip = centre + np.array([0.0, -AXIS, 0.0])
    Rb = Gl[bnode][:3, :3] / np.linalg.norm(Gl[bnode][:3, :3], axis=0)
    joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM)
    n0 = {"name": "sb_64_0", "translation": [float(x) for x in (np.linalg.inv(Gl[bnode]) @ np.r_[centre, 1])[:3]], "rotation": [float(x) for x in quat_of(Rb.T)]}
    j["nodes"].append(n0); i0 = len(j["nodes"]) - 1; j["nodes"][bnode].setdefault("children", []).append(i0)
    # two bones and a tip (the physics standard wants every chain >= 2 bones + tip): sb_64_1 halfway down the axis, sb_64_2 its end
    half = (tip - centre) / 2
    j["nodes"].append({"name": "sb_64_1", "translation": [float(x) for x in half]}); i1 = len(j["nodes"]) - 1
    j["nodes"].append({"name": "sb_64_2", "translation": [float(x) for x in half]}); i2 = len(j["nodes"]) - 1
    j["nodes"][i0]["children"] = [i1]; j["nodes"][i1]["children"] = [i2]
    joints.append(i0); M = np.eye(4); M[:3, 3] = centre; ibm.append(np.linalg.inv(M)); jn = len(joints) - 1
    NJ = h.J.copy(); NW = h.W.copy()
    sel = NJ[vs] == bi; sub = NJ[vs]; sub[sel] = jn; NJ[vs] = sub
    print(f"hoop: {len(hoop)} pieces, {len(vs)} verts from {a.bone} -> sb_64_0 (centre y {centre[1]:.2f} m, radius {R:.2f} m), tip on the axis")
    j["skins"][0]["joints"] = joints
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    def add(arr, ctype, typ):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}); binb.extend(arr.tobytes())
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ})
        return len(j["accessors"]) - 1
    at["JOINTS_0"] = add(NJ.astype(np.uint8), 5121, "VEC4")
    at["WEIGHTS_0"] = add(NW.astype(np.float32), 5126, "VEC4")
    j["skins"][0]["inverseBindMatrices"] = add(np.array(ibm).transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    j["buffers"][0]["byteLength"] = len(binb)
    G.save(a.dst, j, binb)


if __name__ == "__main__":
    main()
