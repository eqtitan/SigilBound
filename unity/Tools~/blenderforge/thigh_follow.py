"""Ysolde: the top of her trousers was tied half to the pelvis over a hand's width, so on a raised leg the surface directions lagged behind
the shape by up to 60 degrees and the game's edge light turned the thigh pale (Run, BigHit; run 50811990270; L509). The blend band becomes
narrower: a leg point keeps its pelvis and spine share only near the joint, under the skirt. Front of the thigh only; the skirt itself is untouched.

    py thigh_follow.py HERO.glb ALBEDO.jpg      in place; run once
"""
import sys, numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import glb_io as G
glb, alb = sys.argv[1:3]
h = G.Hero(glb); V, F, U = h.V.astype(float), h.F, h.UV; J, W = h.J.copy(), h.W.astype(float).copy(); n = h.jnames
im = np.asarray(Image.open(alb).convert("RGB")).astype(int); c = U[F].mean(1); col = im[(c[:, 1] * im.shape[0]).astype(int).clip(0, im.shape[0] - 1), (c[:, 0] * im.shape[1]).astype(int).clip(0, im.shape[1] - 1)]
share = lambda b: ((J == n.index(b)) * W).sum(1)
leg = share("thigh_l") + share("thigh_r") + share("calf_l") + share("calf_r"); dark = (col.max(1) < 72) & (col[:, 0] - col[:, 2] < 18)
f = dark & (leg[F].max(1) > .25) & (c[:, 0] < .667); key = np.unique(np.round(V, 5), axis=0, return_inverse=True)[1].ravel()
pt = np.zeros(key.max() + 1, bool); pt[key[F[f]].ravel()] = True; other = np.zeros_like(pt); other[key[F[~f & (leg[F].max(1) > .25)]].ravel()] = True
pick = np.where((pt & ~other)[key])[0]; moved = 0; chg = []; mid = np.median(V[pick, 2])      # only the front of the thigh: it is the top of a raised leg; the back would push through the skirt
for v in pick:
    s = "l" if V[v, 0] * V[share("thigh_l").argmax(), 0] > 0 else "r"; t = n.index("thigh_" + s); up = [k for k in range(W.shape[1]) if W[v, k] > 0 and n[J[v, k]] in ("pelvis", "spine_01", "Hips")]
    k = [k for k in range(W.shape[1]) if W[v, k] > 0 and J[v, k] == t]
    if not up or not k: continue
    a, b_ = W[v, k].sum(), W[v, up].sum(); r = a / (a + b_); q = np.clip((r - .05) / .50, 0, 1); front = np.clip((V[v, 2] - mid) / .03 + .5, 0, 1); r2 = r + (max(r, q * q * (3 - 2 * q)) - r) * front; tot = a + b_
    W[v, k] = 0; W[v, k[0]] = tot * r2; W[v, up] *= (tot * (1 - r2)) / b_; moved += 1; chg.append(r2 - r)
print("trouser points", len(pick), "changed", moved, "mean shift", np.mean(chg).round(2) if chg else 0)
j, b = G.load(glb); b = bytearray(b); at = j["meshes"][0]["primitives"][0]["attributes"]; ac = j["accessors"][at["WEIGHTS_0"]]; print("weights as", ac["componentType"])
G.write_acc(b, j, at["WEIGHTS_0"], W); G.save(glb, j, b)
