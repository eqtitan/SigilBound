"""The inner walls of Ysolde's hair loops face the head, so from the front they are seen edge-on and the game's edge light drew white slivers
round the dark gap beside her jaw (run 50811990270); that light takes no baked shade, so only the surface direction can calm it. Hair points
whose triangles face inwards get a direction turned to the front.

    py loop_inside.py HERO.glb ALBEDO.jpg      in place; normals only
"""
import sys, numpy as np
from PIL import Image
import glb_io as G
glb, alb = sys.argv[1:3]; h = G.Hero(glb); V, F, U = h.V.astype(float), h.F, h.UV; N = h.N.astype(float).copy(); im = np.asarray(Image.open(alb).convert("RGB")).astype(int)
g = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); own = np.zeros_like(N); np.add.at(own, F.ravel(), np.repeat(g, 3, 0)); own /= np.linalg.norm(own, axis=1)[:, None] + 1e-12
hd = ((h.J == h.jnames.index("Head")) * h.W).sum(1) > .5; c = V[hd & (V[:, 1] > np.percentile(V[hd, 1], 60))].mean(0); px = im[(U[:, 1] * im.shape[0]).astype(int).clip(0, im.shape[0] - 1), (U[:, 0] * im.shape[1]).astype(int).clip(0, im.shape[1] - 1)]
rad = (V - c) * [1, 0, 1]; r = np.linalg.norm(rad, axis=1); rad /= r[:, None] + 1e-9; hair = (hd | (V[:, 1] > V[hd, 1].min())) & (px.max(1) < 105) & (r > .055) & (rad[:, 2] > -.6) & np.isin(np.arange(len(V)), F)
k = np.clip((.25 - (own * rad).sum(1)) / .5, 0, 1) * hair; t = own * .45 + np.array([0, .1, .9]); t /= np.linalg.norm(t, axis=1)[:, None]; N = N * (1 - k[:, None]) + t * k[:, None]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9
print("inner hair points turned:", (k > .3).sum()); j, b = G.load(glb); b = bytearray(b); G.write_acc(b, j, j["meshes"][0]["primitives"][0]["attributes"]["NORMAL"], N); G.save(glb, j, b)
