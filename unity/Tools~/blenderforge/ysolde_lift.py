"""ysolde_lift.py - lift a skinned hero's bind (mesh + skeleton) by D metres (regen-a, 2026-12-18).

    python ysolde_lift.py SRC.glb DST.glb D

Ysolde's TRELLIS-2 body stands in a wide A-stance; i3d_rig's T-pose re-expression swings the legs straight about the hips,
which takes the boot soles (heels sit 15 cm under the ankle) 4-8 cm under the floor in the bind, and so in every standing
frame. This adds D to every POSITION y, to the top joint's translation, and folds T(-D) into every inverse bind matrix,
so the skin is unchanged relative to its bones and the whole hero stands D higher. The lift goes on the pelvis
(root's child), because the rest fix skips root."""
import sys, json, struct, numpy as np


def main():
    src, dst, d = sys.argv[1], sys.argv[2], float(sys.argv[3])
    b = bytearray(open(src, "rb").read()); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); bin0 = 20 + n + 8
    acc, bvs = j["accessors"], j["bufferViews"]

    def view(ai):
        a = acc[ai]; bv = bvs[a["bufferView"]]; st = bv.get("byteStride", 0); off = bin0 + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        return a, off, st
    for m in j["meshes"]:
        for p in m["primitives"]:
            a, off, st = view(p["attributes"]["POSITION"]); st = st or 12
            assert a["componentType"] == 5126
            for i in range(a["count"]):
                o = off + i * st + 4; struct.pack_into("<f", b, o, struct.unpack_from("<f", b, o)[0] + d)
            a["min"][1] += d; a["max"][1] += d
    sk = j["skins"][0]; joints = set(sk["joints"])
    a, off, st = view(sk["inverseBindMatrices"]); T = np.eye(4); T[1, 3] = -d
    for i in range(a["count"]):
        M = np.array(struct.unpack_from("<16f", b, off + i * 64)).reshape(4, 4).T
        struct.pack_into("<16f", b, off + i * 64, *(M @ T).T.flatten())
    kids = {c for nd in j["nodes"] for c in nd.get("children", [])}
    tops = [i for i in sk["joints"] if not any(i in j["nodes"][p].get("children", []) for p in joints)]
    # the game (RigExtras rest fix) and tear_check skip "root", so the lift goes on root's children (pelvis): its rest
    # differs from the clip skeleton's and the clip's pelvis motion is re-based on it (T1 + D (t - T0))
    for t in list(tops):
        if j["nodes"][t].get("name") == "root": tops.remove(t); tops += [c for c in j["nodes"][t].get("children", []) if c in joints]
    # the delta in the parent's frame (root carries the Armature's axis turn): parent world = inv(IBM of the parent joint)
    ibm = [np.array(struct.unpack_from("<16f", b, off + i * 64)).reshape(4, 4).T for i in range(a["count"])]
    par = {c: p for p in range(len(j["nodes"])) for c in j["nodes"][p].get("children", [])}
    for t in tops:
        pj = par.get(t); R = np.linalg.inv(ibm[sk["joints"].index(pj)] @ np.linalg.inv(T))[:3, :3] if pj in joints else np.eye(3)
        dl = np.linalg.solve(R, [0, d, 0])
        tr = j["nodes"][t].get("translation", [0, 0, 0]); j["nodes"][t]["translation"] = [tr[k] + float(dl[k]) for k in range(3)]
    js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * ((4 - len(js) % 4) % 4)
    rest = bytes(b[20 + n:]); out = struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(js) + len(rest)) + struct.pack("<II", len(js), 0x4E4F534A) + js + rest
    open(dst, "wb").write(out); print("lift", d, "top joints", [j["nodes"][t].get("name") for t in tops])


if __name__ == "__main__":
    main()
