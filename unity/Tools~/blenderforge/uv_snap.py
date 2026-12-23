"""uv_snap.py IN.glb OUT.glb --tris T[,T...] [--into x,y,z]  - point stray triangles at the skin beside them (2026-12-20).

TRELLIS sometimes packs a single face (or a few) of a face's crease into its own tiny UV island at the atlas edge, painted
dark: Ambrose's right mouth corner (triangle 8224, one-face island at atlas x 18) read as a black triangular hole in the
real-build head close-ups. Repainting 24 texels at the edge of the atlas does not survive the game's mip-2 hue blur.
This gives every vertex of the listed triangles the UV of the closest point on the TARGET chart: the UV island holding
the face nearest --into (bind metres; default: the listed triangles' centre), the listed triangles excluded. So they show
the same albedo, AO and normal texels as the skin right beside them. Mesh, weights, morphs untouched; vertices of the
listed triangles that other faces also use are copied first (same attributes), so no other face changes.
Ambrose (2026-12-20): --tris 8224 --into -0.030,1.646,0.112 (the cheek chart beside the corner).
"""
import sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import glb_io as G

args = sys.argv[1:]
opt = lambda k, d=None: args[args.index(k) + 1] if k in args else d
src, dst = args[0], args[1]
tris = [int(x) for x in opt("--tris").split(",")]
j, b = G.load(src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
F = G.acc(j, b, p["indices"]).reshape(-1, 3).astype(np.int64); P = G.acc(j, b, A["POSITION"]).astype(float)
UV = G.acc(j, b, A["TEXCOORD_0"]).astype(float).copy()
n = len(P)
others = np.setdiff1d(np.arange(len(F)), tris)
shared = np.intersect1d(np.unique(F[tris]), np.unique(F[others]))
if len(shared): raise SystemExit(f"vertices {shared.tolist()} are also used by other faces; split them first (not needed so far)")
r = np.r_[F[:, 0], F[:, 1], F[:, 2]]; c = np.r_[F[:, 1], F[:, 2], F[:, 0]]
_, lab = connected_components(coo_matrix((np.ones(len(r)), (r, c)), shape=(n, n)), directed=False)
cen = P[F].mean(1)
into = np.array([float(v) for v in opt("--into").split(",")]) if opt("--into") else cen[tris].mean(0)
own = set(lab[F[tris, 0]].tolist())
cand = [t for t in others if lab[F[t, 0]] not in own]
t0 = cand[int(np.argmin(np.linalg.norm(cen[cand] - into, axis=1)))]
tgt = np.where(lab[F[:, 0]] == lab[F[t0, 0]])[0]
print(f"target chart: {len(tgt)} faces (nearest face {t0} at {cen[t0].round(3)})")

def closest(pnt, a, bb, cc):
    """closest point on triangle abc to p, as barycentric weights (Ericson, Real-Time Collision Detection 5.1.5)"""
    ab, ac, ap = bb - a, cc - a, pnt - a
    d1, d2 = ab @ ap, ac @ ap
    if d1 <= 0 and d2 <= 0: return np.array([1, 0, 0.])
    bp = pnt - bb; d3, d4 = ab @ bp, ac @ bp
    if d3 >= 0 and d4 <= d3: return np.array([0, 1, 0.])
    vc = d1 * d4 - d3 * d2
    if vc <= 0 and d1 >= 0 and d3 <= 0: v = d1 / (d1 - d3); return np.array([1 - v, v, 0])
    cp = pnt - cc; d5, d6 = ab @ cp, ac @ cp
    if d6 >= 0 and d5 <= d6: return np.array([0, 0, 1.])
    vb = d5 * d2 - d1 * d6
    if vb <= 0 and d2 >= 0 and d6 <= 0: w = d2 / (d2 - d6); return np.array([1 - w, 0, w])
    va = d3 * d6 - d5 * d4
    if va <= 0 and (d4 - d3) >= 0 and (d5 - d6) >= 0: w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return np.array([0, 1 - w, w])
    den = 1 / (va + vb + vc); v, w = vb * den, vc * den; return np.array([1 - v - w, v, w])

for v in np.unique(F[tris]):
    best = (1e9, None)
    for t in tgt:
        l = closest(P[v], *P[F[t]]); d = np.linalg.norm(l @ P[F[t]] - P[v])
        if d < best[0]: best = (d, l @ UV[F[t]])
    print(f"vertex {v}: {best[0] * 1000:.1f} mm from the chart, uv {UV[v].round(4)} -> {best[1].round(4)}")
    UV[v] = best[1]
G.write_acc(b, j, A["TEXCOORD_0"], UV)
G.save(dst, j, b)
print("wrote", dst)
