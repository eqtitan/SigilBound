"""Bastian, round 5: the scowling brute of portrait_bastian.jpg instead of a slim young man. This file moves the head he has; no
triangle is added (he is 3 under his band) and his body stays as it is.

    py bastian_brute.py SRC.glb DST.glb

Jaw, chin and neck widen, the brow ridge comes forward, the brows drop to a V over the eyes, the nose gets broad and blunt, the
corners of the mouth turn down. Normals follow the change of shape and keep their creases."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
src, dst = sys.argv[1:3]; h = G.Hero(src); F, V0 = h.F, h.V.astype(float); V = V0.copy(); bones = [h.jnames.index(b) for b in ("neck_01", "Head")]
W = (np.isin(h.J, bones) * h.W).sum(1); head = W > .5; ss = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1)); bump = lambda x, c, r: np.exp(-((x - c) / r) ** 2)
_, k = np.unique(np.round(V0, 5), axis=0, return_inverse=True); k = k.ravel(); m = k.max() + 1; T = k[F]
_, cc = connected_components(coo_matrix((np.ones(2 * len(T)), (np.r_[T[:, 0], T[:, 1]], np.r_[T[:, 1], T[:, 2]])), (m, m)), False); part = cc[k]
x, y, z = V0.T; ax = np.abs(x); sg = np.sign(x)
skin = part == np.bincount(part[head]).argmax()
lo, hi = np.full(len(V), 9.), np.full(len(V), -9.)
for p in np.unique(part[head]): i = part == p; lo[i], hi[i] = y[i].min(), y[i].max()
brow = head & ~skin & (z > .05) & (lo > 1.70) & (hi < 1.73)                          # the two brow bars
eye = head & ~skin & (z > .045) & (lo > 1.675) & (hi < 1.716) & ~brow                  # eyeballs, lids and lashes: they only follow
face = ss(.02, .06, z)                                                                 # front of the head
# 1 width: jaw and neck, everything at that height together (skin, ears, hair)
a = np.interp(y, [1.50, 1.545, 1.60, 1.63, 1.655, 1.685, 1.715, 1.74], [0, .20, .25, .24, .16, .09, .04, 0]); V[:, 0] += x * a
# 2 a broad square chin, forward and a little lower
c = ss(1.622, 1.600, y) * ss(1.555, 1.580, y) * ss(.03, .07, z); V[:, 0] += sg * .013 * c * ss(0, .014, ax) * ss(.075, .035, ax); V[:, 2] += .010 * c * ss(.06, .03, ax); V[:, 1] -= .005 * c
# 3 brow ridge: forward over the eyes; the forehead slopes back
r = bump(y, 1.7135, .013) * ss(.070, .050, ax) * face; V[:, 2] += np.where(eye, 0, .0085 * r); V[:, 2] -= .006 * ss(1.735, 1.77, y) * face * skin
# 4 nose: broad, blunt, its tip pulled in and down
n = bump(y, 1.654, .015) * ss(.030, .017, ax) * ss(.088, .097, z) * skin; V[:, 0] += x * .55 * n; b = bump(y, 1.685, .018) * ss(.024, .010, ax) * ss(.075, .09, z) * skin; V[:, 0] += x * .35 * b
tip = ss(.103, .114, z) * bump(y, 1.656, .014) * skin; V[:, 2] -= .0055 * tip; V[:, 1] -= .002 * tip
# 5 mouth: wider, corners down; cheeks fuller beside it
w = bump(y, 1.627, .010) * face * skin; V[:, 0] += x * .16 * w * ss(.045, .02, ax); V[:, 1] -= .0055 * w * ss(.010, .024, ax) * ss(.050, .030, ax)
# 6 brows: the bar tips down to the nose and gets heavier
u = np.clip((ax - .010) / .05, 0, 1); drop = .0110 * (1 - u) ** 1.3
V[:, 1] -= drop * ss(1.7045, 1.7125, y) * ss(1.762, 1.727, y) * face * skin                 # the forehead has a hole under each brow: its rim comes down with them
if brow.any(): mid = 1.7150; V[brow, 1] = (mid + (y - mid) * 1.15 - drop + .0010 * u)[brow]; V[brow, 2] += .0015; V[brow, 0] -= (sg * .0025 * (1 - u))[brow]
V[~head] = V0[~head] + (V - V0)[~head] * np.clip(W[~head] / .5, 0, 1)[:, None]
# 7 the back of the mouth hangs lower, or the open jaw shows a slit right through his head
back = head & (np.abs(np.abs(V[:, 0]) - .0319) < .0004) & (np.abs(V[:, 1] - 1.6196) < .0004) & (np.abs(V[:, 2] - .0699) < .0006); print("mouth back", back.sum()); assert back.sum() >= 2; V[back, 1] = 1.6060
def smooth(P): N = np.zeros((m, 3)); q = P[F]; c = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); [np.add.at(N, T[:, i], c) for i in range(3)]; return (N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12))[k]
j, bb = G.load(src); bb = bytearray(bb); A = j["meshes"][0]["primitives"][0]["attributes"]; N = G.acc(j, bb, A["NORMAL"]).astype(float); mv = np.linalg.norm(V - V0, axis=1) > 1e-6; near = np.zeros(len(V), bool); near[F[mv[F].any(1)]] = True
N2 = N + smooth(V) - smooth(V0); N2 /= np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-9); N[near] = N2[near]
G.write_acc(bb, j, A["POSITION"], V.astype(np.float32)); G.write_acc(bb, j, A["NORMAL"], N.astype(np.float32)); G.save(dst, j, bb)
q0, q1 = V0[F], V[F]; c0, c1 = (np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]) for q in (q0, q1)); f = head[F].all(1); print("moved", mv.sum(), "most", np.linalg.norm(V - V0, axis=1).max().round(4), " brow", brow.sum(), "eye", eye.sum(), " faces turned over", ((c0 * c1).sum(1) < 0)[f].sum())
