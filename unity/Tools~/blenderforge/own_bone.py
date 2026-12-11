"""Give a rigid item (atlas right third, bound to one bone) a bone of its own, so Core/Rig/FallPose.cs can move it.
Made for Morwenna's crown: standing on its edge behind her head it went 18 cm into the floor when she lay down.
The bone's pivot and turn are solved on the lying pose: the ring ends flat on the floor, --out metres beyond her head.
    python own_bone.py -- HERO.glb PARENT NEW_BONE [--clip Death01] [--out 0.17]
Writes the GLB in place and prints the axis (glTF, the new bone's own space) and degrees for the FallPose row."""
import os, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import glb_io as G
a = sys.argv[sys.argv.index("--") + 1:]; f, par, new = a[:3]; opt = lambda k, d: a[a.index(k) + 1] if k in a else d
h = G.Hero(f); j, b = G.load(f); b = bytearray(b); assert new not in h.names, "already has " + new
hi = h.jnames.index(par); item = (h.UV[:, 0] > 0.667) & (h.J[np.arange(len(h.J)), h.W.argmax(1)] == hi) & (h.W.max(1) > 0.99); assert item.sum() > 20
clips = G.Clips(os.path.join(HERE, "..", "models", "ubc_anims.glb")); pose, g = h.skin(clips.local_pose(h, opt("--clip", "Death01"), 0.99))
Q = pose[item]; c = (Q.min(0) + Q.max(0)) / 2; M = g[h.names.index(par)] @ h.IBM[hi]; n = np.linalg.svd(Q - Q.mean(0))[2][2]
out = c - g[h.names.index("pelvis")][:3, 3]; out[1] = 0; out /= np.linalg.norm(out); up = np.array([0, 1.0, 0]); ax = np.cross(up, out)   # turning about ax tips the ring's top edge outward
n = n if n @ out > 0 else -n; th = np.arctan2(n @ up, n @ out) + np.pi / 2                                # its face from outward to straight down
def turn(P, p, t): d = P - p; return p + d * np.cos(t) + np.cross(ax, d) * np.sin(t) + np.outer(d @ ax, ax) * (1 - np.cos(t))
s, e = float(opt("--out", 0.17)), 0.0
for _ in range(20):                                                                                      # the pivot that also puts it on the floor
    goal = c + out * s + up * e; mid = (c + goal) / 2; d = goal - c; p = mid + np.cross(ax, d) / (2 * np.tan(th / 2)); R = turn(Q, p, th); e += 0.008 - R[:, 1].min()
piv = (np.linalg.inv(M) @ np.r_[p, 1])[:3]; axl = np.linalg.inv(M[:3, :3]) @ ax; axl /= np.linalg.norm(axl)
rest = h.globals_(h.rest); pw = rest[h.names.index(par)]; T = np.eye(4); T[:3, 3] = piv; L = h.IBM[hi] @ T
j["nodes"].append({"name": new, "matrix": [float(x) for x in L.T.ravel()]}); t, r, sc = G.node_trs(j["nodes"][-1])
j["nodes"][-1] = {"name": new, "translation": t.tolist(), "rotation": r.tolist(), "scale": sc.tolist()}; ni = len(j["nodes"]) - 1
j["nodes"][h.names.index(par)].setdefault("children", []).append(ni)
mn = next(x for x in j["nodes"] if "mesh" in x and "skin" in x); sk = j["skins"][mn["skin"]]; sk["joints"].append(ni); Ti = np.linalg.inv(T)
ib = np.concatenate([h.IBM, Ti[None]]).transpose(0, 2, 1).astype("<f4").tobytes(); b += b"\0" * (-len(b) % 4)
j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(ib)}); b += ib; j["buffers"][0]["byteLength"] = len(b)
j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(h.IBM) + 1, "type": "MAT4"}); sk["inverseBindMatrices"] = len(j["accessors"]) - 1
pr = j["meshes"][mn["mesh"]]["primitives"][0]["attributes"]; J = h.J.copy(); J[item] = len(sk["joints"]) - 1
w0 = h.W[item].argmax(1); Jn = h.J[item].copy(); Jn[np.arange(len(Jn)), w0] = len(sk["joints"]) - 1; J[item] = Jn
G.write_acc(b, j, pr["JOINTS_0"], J); G.save(f, j, b)
print(f"[own_bone] {new}: {int(item.sum())} vertices, axis {axl.round(4).tolist()}, {np.degrees(th):.1f} degrees, lowest {Q[:,1].min():.2f} -> {turn(Q,p,th)[:,1].min():.3f} m, top {turn(Q,p,th)[:,1].max():.2f} m")
