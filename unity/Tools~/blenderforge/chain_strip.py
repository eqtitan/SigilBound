"""Take the spring chains of one kind off a shipped hero GLB, so physics_rig.py can build them again (docs/sigilbound/art/
GEAR_PHYSICS.md 8: capes rebuilt with 4-5 bones per chain; physics_rig refuses a GLB that already has chains).

    python chain_strip.py SRC.glb DST.glb [--kind cape]

For every vertex, the weight on the kind's chain joints (sb_20..29 for capes) goes back to the bone the chain hangs from
(the chain root's parent, usually spine_03), so the cloth rides that bone rigidly, as it did before it had chains. The
old chain nodes are renamed `old_sb_<k>_<i>` and keep their place in the skin (their weight is now 0): the runtime
(SpringBones parses `sb_` names only) and the tests no longer see them, and every vertex keeps its index, so face_lock,
face_rig and every other vertex-index tool still fit. Chains of other kinds are left as they are. Run physics_rig.py on DST
next, with the kind enabled in Tools~/models/physics/overrides.json. Pure numpy (glb_io), no Blender."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio

KIND = {"skirt": (0, 19), "cape": (20, 29), "tail": (30, 34), "wing": (35, 39), "hair": (40, 49)}


def main():
    a = sys.argv[1:]
    if len(a) < 2: raise SystemExit(__doc__)
    src, dst = a[0], a[1]; kind = a[a.index("--kind") + 1] if "--kind" in a else "cape"
    lo, hi = KIND[kind]
    j, binb = glbio.load(src); binb = bytearray(binb)
    nodes = j["nodes"]; names = [n.get("name", "") for n in nodes]
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []): parent[c] = i
    def chain_no(nm):
        p = nm.split("_")
        return int(p[1]) if len(p) == 3 and p[0] == "sb" and p[1].isdigit() and p[2].isdigit() else -1
    mine = [i for i, nm in enumerate(names) if lo <= chain_no(nm) <= hi]
    if not mine: raise SystemExit(f"{src}: no {kind} chains (sb_{lo}..{hi})")
    sk = j["skins"][0]; joints = sk["joints"]
    # each chain node -> the bone its chain hangs from (walk up until a node that is not one of this kind's chain nodes)
    anchor_of = {}
    for i in mine:
        p = parent[i]
        while p in mine: p = parent[p]
        anchor_of[i] = p
    jidx = {ni: k for k, ni in enumerate(joints)}
    remap = {}
    for i in mine:
        if i not in jidx: continue
        a_ = anchor_of[i]
        if a_ not in jidx: raise SystemExit(f"anchor {names[a_]} of {names[i]} is not a skin joint")
        remap[jidx[i]] = jidx[a_]
    mesh = j["meshes"][j["nodes"][next(k for k, n in enumerate(nodes) if "mesh" in n and "skin" in n)]["mesh"]]
    moved = 0
    for pr in mesh["primitives"]:
        at = pr["attributes"]
        if "JOINTS_0" not in at: continue
        J = glbio.acc(j, binb, at["JOINTS_0"]).astype(int); W = glbio.acc(j, binb, at["WEIGHTS_0"]).astype(float)
        for v in range(len(J)):
            ws = {}
            for q in range(4):
                if W[v, q] <= 0: continue
                jj = remap.get(int(J[v, q]), int(J[v, q]))
                if jj != int(J[v, q]): moved += 1
                ws[jj] = ws.get(jj, 0.0) + float(W[v, q])
            top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(x for _, x in top) or 1.0
            J[v] = [k for k, _ in top] + [0] * (4 - len(top)); W[v] = [x / s_ for _, x in top] + [0.0] * (4 - len(top))
        glbio.write_acc(binb, j, at["JOINTS_0"], J); glbio.write_acc(binb, j, at["WEIGHTS_0"], W)
    for i in mine: nodes[i]["name"] = "old_" + names[i]
    glbio.save(dst, j, binb)
    print(f"{os.path.basename(src)}: {len(mine)} {kind} chain nodes renamed old_sb_*, {moved} vertex weights moved to their anchors -> {dst}")


if __name__ == "__main__":
    main()
