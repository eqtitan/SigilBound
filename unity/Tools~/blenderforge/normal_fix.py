"""Vertex normals that point away from their own triangles. The game reads such a point as turned from the camera and adds its pale edge
light there: a grey-white patch with a ragged edge on dark cloth, over clean paint (Ysolde's nape, run 50811990270; L509).
shadow_view.mjs --mode facing shows them black. Each one gets the smooth normal of the surface round it.

    py normal_fix.py HERO.glb [--dry]      in place
"""
import sys, numpy as np
from scipy.spatial import cKDTree
import glb_io as G
from shape_facing import shapes
glb = sys.argv[1]; h = G.Hero(glb); V, F, N = h.V.astype(float), h.F, h.N.astype(float).copy(); N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
g = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); area = np.linalg.norm(g, axis=1); u = g / np.maximum(area, 1e-12)[:, None]
own = np.zeros_like(N); np.add.at(own, F.ravel(), np.repeat(g, 3, 0)); big = np.zeros(len(V)); np.maximum.at(big, F.ravel(), np.repeat(area, 3)); L = np.linalg.norm(own, axis=1); own /= np.maximum(L, 1e-12)[:, None]
j_, b_ = G.load(glb); D = shapes(j_, b_).get("Blink"); still = np.zeros(len(V), bool) if D is None else np.linalg.norm(D, axis=1) > 1e-4      # lids carry the direction of the shut eye on purpose
dot = np.unique(h.UV.round(4), axis=0, return_inverse=True, return_counts=True); still |= dot[2][dot[1].ravel()] >= 12                      # so do parts painted from one spot (the inside of a mouth)
tree = cKDTree(V[F].mean(1)); bad = np.where((L > 1e-10) & ((N * own).sum(1) < .35) & ~still)[0]; new = {}
for v in bad:                                                                             # triangles within 14 mm that face its way (70 degrees), by area and nearness: crumpled scraps come out smooth
    fs = np.array(tree.query_ball_point(V[v], .014), int); fs = fs[u[fs] @ own[v] > .34] if len(fs) else fs; m = own[v] * 1e-9
    if len(fs): m = m + (u[fs] * (area[fs] * np.exp(-(np.linalg.norm(V[F[fs]].mean(1) - V[v], axis=1) / .007) ** 2))[:, None]).sum(0)
    new[v] = m / np.linalg.norm(m)
for v, n in new.items(): N[v] = n
c = V[bad]; print(glb.split("/")[-1], len(bad), "of", len(V), "points; by height:", np.histogram(c[:, 1], bins=np.arange(0, 2.2, .2))[0].tolist() if len(bad) else "")
if "--dry" not in sys.argv: j, b = G.load(glb); b = bytearray(b); G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["NORMAL"], N); G.save(glb, j, b)
