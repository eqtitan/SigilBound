"""ysolde_pelvis.py - turn a hero's pelvis bone frame to the clip skeleton's rest rotation, keeping every bind position (regen-a, 2026-12-18).

    python ysolde_pelvis.py SRC.glb DST.glb QX,QY,QZ,QW

The game (RigExtras) and tear_check re-base the clip's pelvis channel on the hero's rest: r = D q, t = T1 + D (t - T0) with
D = hero rest * inverse(clip rest). Ysolde's landmarks put the pelvis straight under spine_01, so her pelvis rest is 16 deg
off the clip skeleton's; D then turns the clip's whole pelvis travel by 16 deg, and Death01's 0.85 m fall ends with her
body 15-20 cm through the floor. Giving the pelvis node the clip's rest rotation (QX..QW, local, from tear_check's R.rest)
makes D the identity. The pelvis children get new local transforms so their world binds are unchanged; the pelvis inverse
bind is rebuilt; no vertex moves."""
import sys, json, struct, numpy as np


def q2m(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def m2q(m):
    t = np.trace(m)
    if t > 0: s = np.sqrt(t + 1) * 2; return [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    i = int(np.argmax(np.diag(m))); j, k = (i + 1) % 3, (i + 2) % 3; s = np.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
    q = [0, 0, 0, 0]; q[i] = 0.25 * s; q[j] = (m[j, i] + m[i, j]) / s; q[k] = (m[k, i] + m[i, k]) / s; q[3] = (m[k, j] - m[j, k]) / s; return q


def trs(n):
    M = np.eye(4); M[:3, :3] = q2m(n.get("rotation", [0, 0, 0, 1])) * np.array(n.get("scale", [1, 1, 1])); M[:3, 3] = n.get("translation", [0, 0, 0]); return M


def main():
    src, dst, qs = sys.argv[1], sys.argv[2], [float(x) for x in sys.argv[3].split(",")]
    b = bytearray(open(src, "rb").read()); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); bin0 = 20 + n + 8
    N = j["nodes"]; par = {c: p for p in range(len(N)) for c in N[p].get("children", [])}

    def world(i): return world(par[i]) @ trs(N[i]) if i in par else trs(N[i])
    pi = next(i for i, x in enumerate(N) if x.get("name") == "pelvis")
    kids = N[pi].get("children", []); Wk = {c: world(c) for c in kids}
    N[pi]["rotation"] = list(qs); Wp = world(pi)
    for c in kids:
        L = np.linalg.inv(Wp) @ Wk[c]; N[c]["translation"] = L[:3, 3].tolist(); N[c]["rotation"] = [float(x) for x in m2q(L[:3, :3])]
        N[c].pop("matrix", None)
    sk = j["skins"][0]; a = j["accessors"][sk["inverseBindMatrices"]]; bv = j["bufferViews"][a["bufferView"]]
    off = bin0 + bv.get("byteOffset", 0) + a.get("byteOffset", 0); k = sk["joints"].index(pi)
    # IBM is relative to the skinned mesh node's world; the mesh node and the armature share the scene root here
    mesh_node = next(i for i, x in enumerate(N) if x.get("skin") is not None)
    old = np.array(struct.unpack_from("<16f", b, off + k * 64)).reshape(4, 4).T
    Wp_old_check = np.linalg.inv(old)
    struct.pack_into("<16f", b, off + k * 64, *np.linalg.inv(np.linalg.inv(world(mesh_node)) @ Wp).T.flatten())
    js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * ((4 - len(js) % 4) % 4)
    rest = bytes(b[20 + n:]); out = struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(js) + len(rest)) + struct.pack("<II", len(js), 0x4E4F534A) + js + rest
    open(dst, "wb").write(out)
    print("pelvis frame ->", [round(x, 4) for x in qs], "bind origin moved", round(float(np.linalg.norm(Wp_old_check[:3, 3] - (np.linalg.inv(world(mesh_node)) @ Wp)[:3, 3])), 5), "kids", [N[c].get("name") for c in kids])


if __name__ == "__main__":
    main()
