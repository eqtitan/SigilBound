"""Gloam's skeleton, second sculpt: the same bones and names as before with his new proportions, and the stance he is sculpted in.
    python gloam_rig.py OLD_WELD.glb OUT_DIR   ->  OUT_DIR/rig.glb (rest pose, no new mesh), OUT_DIR/stance.npz (joints and bone turns)
He is sculpted in his prowl and turned back to the rest pose (gloam_build.py), so the muscles and folds are right where he is seen.
Positions here are x = his left, y = back, z = up; the glb and gloam_moves.py have y up and z to the front."""
import sys, os, numpy as np; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as g
REST = {"pelvis": (0, 0, .84), "spine_01": (0, .02, .97), "spine_02": (0, .04, 1.13), "spine_03": (0, .05, 1.30), "neck_01": (0, 0, 1.50), "Head": (0, -.07, 1.62), "clavicle_l": (.06, -.04, 1.42), "upperarm_l": (.455, .02, 1.43),
        "lowerarm_l": (.84, .02, 1.43), "hand_l": (1.27, .02, 1.43), "thigh_l": (.18, 0, .78), "calf_l": (.18, 0, .447), "foot_l": (.18, .02, .111)}
REST.update({k[:-1] + "r": (-v[0], v[1], v[2]) for k, v in list(REST.items()) if k.endswith("_l")})
STANCE = dict(p=(0, -.13, -.10), pr=(16, 0, 0), s=(34, 0, 0), hd=(14, 0, 0), lh=(.74, .64, .34), lk=(-.10, -.55, 1), lb=(.55, 1, .45), le=(1, .10, -.9), lf=(.10, 0, .0), ly=20, sl=0)
b2g = lambda p: np.array([p[0], p[2], -p[1]], float); g2b = lambda p: np.array([p[0], -p[2], p[1]], float)


def main():
    old, out = sys.argv[1:3]; h = g.Hero(old); j, bn = g.load(old); G0 = h.globals_(h.rest); node = dict(zip(h.jnames, h.joints)); name = {k: n for n, k in node.items()}
    G1 = {}; keep = lambda n: n.startswith("wisp") or n in ("root", "Armature", "rest_fit")
    for k in h.order:
        n = name.get(k); p = h.parent.get(k); G1[k] = G0[k].copy()
        if n in REST: G1[k][:3, 3] = b2g(REST[n])
        elif p is not None and not (n and keep(n)): G1[k][:3, 3] = G1[p][:3, 3] + G0[k][:3, 3] - G0[p][:3, 3]
        if n == "wisp": G1[k][:3, 3] = b2g((1.11, .14, .262))
        if n and n.startswith("wisp_"): G1[k][:3, 3] = G1[p][:3, 3] + G0[k][:3, 3] - G0[p][:3, 3]
    for k in h.order:
        if k not in name: continue
        p = h.parent.get(k); L = np.linalg.inv(G1[p]) @ G1[k] if p is not None else G1[k]; t, r, s = h.rest[k]; j["nodes"][k].pop("matrix", None); j["nodes"][k].update(translation=[float(x) for x in L[:3, 3]], rotation=[float(x) for x in r], scale=[float(x) for x in s])
    a = j["accessors"][j["skins"][0]["inverseBindMatrices"]]; o = j["bufferViews"][a["bufferView"]]["byteOffset"] + a.get("byteOffset", 0); ib = np.array([np.linalg.inv(G1[k]).T for k in h.joints], np.float32).tobytes(); bn = bytearray(bn); bn[o:o + len(ib)] = ib
    os.makedirs(out, exist_ok=True); g.save(f"{out}/rig.glb", j, bn)
    import gloam_moves as m; R = m.Rig(f"{out}/rig.glb"); d = m.K(**STANCE); f = m.mirror(d); d.update({k: f[k] for k in f if k[0] == "r"}); s = m.Solver(R); loc, tl = s.solve(d); P, Rw = R.fk(loc, tl); print("reach", s.warn)
    B = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0.]]); names = list(h.jnames); np.savez(f"{out}/stance.npz", names=names, pos=np.array([B @ P[R.id[n]] for n in names]), turn=np.array([B @ Rw[R.id[n]] @ R.R0[R.id[n]].T @ B.T for n in names]), rest=np.array([B @ R.P0[R.id[n]] for n in names]))
    for n in names:
        if n in REST and not n.endswith("_r"): print(n, np.round(B @ P[R.id[n]], 3))


if __name__ == "__main__": main()
