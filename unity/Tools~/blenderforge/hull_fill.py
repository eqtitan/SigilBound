# hull_fill.py - Obrecht's hollow shoulder and arm stones (L269): per arm bone, vertices deeper than D0 inside the convex hull of that bone's vertices
# are pushed out toward the nearest hull plane by ALPHA of the excess depth; the push is smoothed over neighbours, normals
# recomputed where moved. hull_fill.py SRC.glb OUT.glb ALPHA D0 [bones]  (Obrecht: two passes, 1.0 0.005 then 1.0 0.0, bones clavicle_l,clavicle_r,upperarm_l,upperarm_r)
import sys, numpy as np
import os; sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'models'))
from normal_fix import read, view, body
from scipy.spatial import ConvexHull
src, out, ALPHA, D0 = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4])
BONES = (sys.argv[5] if len(sys.argv) > 5 else "upperarm_l,upperarm_r,lowerarm_l,lowerarm_r").split(",")
b, j, off = read(src); prim, names = body(j); at = prim["attributes"]
P, wP = view(b, j, off, at["POSITION"]); N, wN = view(b, j, off, at["NORMAL"])
Jn, _ = view(b, j, off, at["JOINTS_0"]); Wt, _ = view(b, j, off, at["WEIGHTS_0"])
F = view(b, j, off, prim["indices"])[0].astype(int).reshape(-1, 3)
P = P.astype(float).copy(); dom = np.array([names[int(Jn[v, Wt[v].argmax()])] for v in range(len(P))])
key = {}; q = np.round(P / 1e-5).astype(np.int64); wid = np.array([key.setdefault(tuple(x), len(key)) for x in q]); n = len(key)
Q = np.zeros((n, 3)); np.add.at(Q, wid, P); Q /= np.bincount(wid, minlength=n)[:, None]
E = set()
for a, bb, cc in wid[F]:
    for u, v in ((a, bb), (bb, cc), (cc, a)):
        if u != v: E.add((min(u, v), max(u, v)))
E = np.array(sorted(E))
D = np.zeros((n, 3)); total = 0
for bn in BONES:
    idx = np.unique(wid[dom == bn])
    if len(idx) < 10: continue
    eq = ConvexHull(Q[idx]).equations; s = -(Q[idx] @ eq[:, :3].T + eq[:, 3])   # distance inside each plane
    k = s.argmin(1); dep = s[np.arange(len(idx)), k]
    push = np.clip(dep - D0, 0, None) * ALPHA
    D[idx] = eq[k, :3] * push[:, None]; total += int((push > 0).sum())
for _ in range(3):   # smooth the push field so neighbouring vertices move together
    S_ = np.zeros_like(D); c = np.zeros(n)
    np.add.at(S_, E[:, 0], D[E[:, 1]]); np.add.at(S_, E[:, 1], D[E[:, 0]]); np.add.at(c, E[:, 0], 1); np.add.at(c, E[:, 1], 1)
    D = 0.5 * D + 0.5 * S_ / np.maximum(c, 1)[:, None]
Q2 = Q + D; P2 = Q2[wid]
fn = np.cross(P2[F[:, 1]] - P2[F[:, 0]], P2[F[:, 2]] - P2[F[:, 0]]); NN = np.zeros((n, 3))
for t in range(3): np.add.at(NN, wid[F[:, t]], fn)
NN /= np.linalg.norm(NN, axis=1, keepdims=True) + 1e-12
mv = (np.linalg.norm(D, axis=1) > 1e-5)[wid]; N2 = N.astype(float).copy(); N2[mv] = NN[wid[mv]]
wP(P2.astype(np.float32)); wN(N2); open(out, "wb").write(bytes(b))
print(f"alpha {ALPHA} d0 {D0}: pushed {total} welded verts, moved {int(mv.sum())} verts, max shift {np.linalg.norm(D,axis=1).max():.3f}")
