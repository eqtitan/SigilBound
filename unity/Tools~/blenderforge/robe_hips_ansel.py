"""Ansel's hip panels (round 3, real build cf01315b, front-Sig_Ansel_Support-3: a robe panel sticks out as a sharp point at his hip).
The robe's sides flared to 24 cm and rose in a ridge 5 cm clear of the belt. Robe vertices beyond a hip line that narrows
toward the belt are eased in (a quarter of the overshoot stays, so the flare reads but has no point), then the moved patch is
relaxed a little and its normals rebuilt. Count, order, UVs, weights and shapes stay.
    py robe_hips_ansel.py HERO.glb OUT.glb [--keep 0.25] [--relax 6]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--keep", type=float, default=0.25); ap.add_argument("--relax", type=int, default=6); a = ap.parse_args()
h = g.Hero(a.src); j, b = g.load(a.src); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]; V = h.V.astype(float); F = h.F
wid = g.weld(h.V); nw = wid.max() + 1; cnt = np.bincount(wid, minlength=nw); P = np.zeros((nw, 3)); np.add.at(P, wid, V); P /= cnt[:, None]
dn = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]; robe = np.zeros(nw, bool); robe[wid[np.isin(dn, ("pelvis", "thigh_l", "thigh_r", "spine_01"))]] = True
lim = np.interp(P[:, 1], [0.74, 0.80, 0.86, 0.95, 1.03, 1.10, 1.14, 1.20], [0.30, 0.245, 0.222, 0.206, 0.188, 0.166, 0.160, 0.160])
over = np.abs(P[:, 0]) - lim; mv = robe & (over > 0) & (P[:, 1] > 0.74) & (P[:, 1] < 1.20) & (np.abs(P[:, 0]) < 0.30)
Q = P.copy(); Q[mv, 0] = np.sign(P[mv, 0]) * (lim[mv] + over[mv] * a.keep)
e = np.r_[wid[F[:, [0, 1]]], wid[F[:, [1, 2]]], wid[F[:, [2, 0]]]]; e = np.r_[e, e[:, ::-1]]; deg = np.bincount(e[:, 0], minlength=nw)
for _ in range(a.relax):
    m = np.zeros((nw, 3)); np.add.at(m, e[:, 0], Q[e[:, 1]]); m /= np.maximum(deg, 1)[:, None]; Q[mv] = 0.6 * Q[mv] + 0.4 * m[mv]
ring = mv.copy(); ring[e[mv[e[:, 1]], 0]] = True
G_ = Q[wid]; fn = np.cross(G_[F[:, 1]] - G_[F[:, 0]], G_[F[:, 2]] - G_[F[:, 0]]); N = np.zeros((nw, 3))
for k in range(3): np.add.at(N, wid[F[:, k]], fn)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12); Nn = g.acc(j, b, A["NORMAL"]).astype(float); r = ring[wid]; Nn[r] = N[wid[r]]
V2 = V.copy(); V2[mv[wid]] = Q[wid[mv[wid]]]
g.write_acc(b, j, A["POSITION"], V2.astype(np.float32)); g.write_acc(b, j, A["NORMAL"], Nn.astype(np.float32)); g.save(a.dst, j, b)
print(f"{mv.sum()} robe vertices eased in, at most {np.linalg.norm(Q - P, axis=1).max() * 1000:.0f} mm")
