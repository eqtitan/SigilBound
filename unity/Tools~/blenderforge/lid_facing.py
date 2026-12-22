"""Gives closed eyelids and the inside of the mouth their directions back after normal_fix.py. The lids share their rim with a hidden back cover,
so the repair turned the rim backwards and the game's edge light drew a pale frame round the closed eyes (Bastian, run 50841339990; Ansel and
Ysolde had it too). The inside of Bastian's mouth needs one direction for all its faces; the repair gave each its own and it shone grey.

    py lid_facing.py HERO.glb [--mouth U,V]      in place; U,V = the dark spot in the texture that the mouth's inside reads (glTF UV)
"""
import sys, numpy as np
from scipy.spatial import cKDTree
import glb_io as G
from shape_facing import shapes, measure
f = sys.argv[1]; h = G.Hero(f); j, b = G.load(f); b = bytearray(b); V, F, N = h.V.astype(float), h.F, h.N.astype(float).copy(); D = shapes(j, b)["Blink"]; mv = np.linalg.norm(D, axis=1) > 1e-4; X = V + D
g = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); fr = np.zeros(len(V), bool); fr[F[g[:, 2] > .3 * np.linalg.norm(g, axis=1)]] = True                      # points on a face that looks forward when shut
own = np.zeros_like(V); k = g[:, 2] > 0; np.add.at(own, F[k].ravel(), np.repeat(g[k], 3, 0)); own /= np.linalg.norm(own, axis=1)[:, None] + 1e-15
bad = np.where(mv & fr & ((N * own).sum(1) < .5))[0]; ok = np.where(~mv & fr & ((N * own).sum(1) > .8) & (np.linalg.norm(V - X[mv].mean(0), axis=1) < .12))[0]
d, i = cKDTree(V[ok]).query(X[bad], 6); w = 1 / (d + .001); n = (N[ok][i] * w[..., None]).sum(1); n /= np.linalg.norm(n, axis=1)[:, None]
n = np.where(((n * own[bad]).sum(1) > .5)[:, None], n, own[bad]); N[bad] = n; print(f[-24:], "lid points turned forward:", len(bad))                                     # the light of the skin round the lid, or the lid's own front
if "--mouth" in sys.argv: uv = np.array([float(x) for x in sys.argv[sys.argv.index("--mouth") + 1].split(",")]); m = (np.abs(h.UV - uv) < 2e-3).all(1); N[m] = [0, 0, 1]; print("mouth points", m.sum())
if "--mouth" in sys.argv:                                                                  # the edges of the lips where they part lie flat, so they are seen edge-on and drew a pale line: turned to the front, softly
    c = V[m]; lo, hi = c.min(0), c.max(0); lip = ~m & ~mv & (V[:, 0] > lo[0] - .008) & (V[:, 0] < hi[0] + .008) & (V[:, 2] > hi[2] - .012) & (cKDTree(c).query(V)[0] < .010); k = np.clip((.8 - N[:, 2]) / .4, 0, 1) * lip
    N += (N * .35 + np.array([0, 0, .9]) - N) * k[:, None]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12; print("lip edge points", (k > .1).sum())
G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["NORMAL"], N); G.save(f, j, b)
