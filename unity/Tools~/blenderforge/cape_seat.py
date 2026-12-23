"""Seat a cape's top edge on the body it hangs from:  py cape_seat.py SRC DST [GAP] [Y_FULL] [Y_NONE] [CAP]
The cape is the welded mesh piece holding the cape chain (sb_20..sb_24) vertices. Cape vertices at or above Y_FULL move
toward the nearest point of the other pieces until GAP (m) is left; the move fades to none at Y_NONE.
Augustin (2026-12-23): his cape's collar stood 4.6 cm off his back; only his long tail touching its hem had kept it
attached in tear_check. Built as  py cape_seat.py short.glb seated.glb 0.02 1.36 1.18 0.03  (between tail_shrink.py and spring_rig.py)."""
import sys, numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
import glb_io as G
src, dst = sys.argv[1], sys.argv[2]
GAP = float(sys.argv[3]) if len(sys.argv) > 3 else 0.02; YF = float(sys.argv[4]) if len(sys.argv) > 4 else 1.36; YN = float(sys.argv[5]) if len(sys.argv) > 5 else 1.18
CAP = float(sys.argv[6]) if len(sys.argv) > 6 else 0.03   # no vertex moves further than this (the collar keeps its shape)
H = G.Hero(src); V = H.V; F = H.F
q = np.round(V / 2e-4).astype(np.int64); _, wid = np.unique(q, axis=0, return_inverse=True); wid = wid.ravel(); n = wid.max() + 1
E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
_, lab = connected_components(coo_matrix((np.ones(len(E)), (wid[E[:, 0]], wid[E[:, 1]])), shape=(n, n)), directed=False); L = lab[wid]
dom = np.array([H.jnames[H.J[v][np.argmax(H.W[v])]] for v in range(len(V))]).astype(str)
cape = np.isin(L, np.unique(L[np.char.startswith(dom, "sb_2")]))
t = cKDTree(V[~cape]); d, i = t.query(V[cape]); near = V[~cape][i]
w = np.clip((V[cape, 1] - YN) / (YF - YN), 0, 1); w = w * w * (3 - 2 * w)
move = np.minimum(np.maximum(d - GAP, 0), CAP) * w; dirn = (near - V[cape]) / np.maximum(d, 1e-9)[:, None]
P = V.copy(); P[cape] += dirn * move[:, None]
print(f"cape verts {cape.sum()}, moved {(move > 1e-4).sum()}, most {move.max():.3f} m; nearest gap {d.min():.3f} -> {cKDTree(V[~cape]).query(P[cape])[0].min():.3f}")
j, binb = G.load(src); binb = bytearray(binb)
G.write_acc(binb, j, j["meshes"][0]["primitives"][0]["attributes"]["POSITION"], P.astype(np.float32)); G.save(dst, j, binb)
