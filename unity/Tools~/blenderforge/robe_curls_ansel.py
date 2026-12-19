"""Ansel v2.1 robe side curls (regen-a, 2026-12-18). After robe_weights_ansel.py the robe's thin side curls (hip, both
sides) show their inside from behind: a dark vertical strip at the robe side in back views. This flattens the listed
triangles' vertices into the surrounding robe (Laplacian, welded, boundary fixed). Only bind positions change; count,
order, UVs, weights unchanged. The list (artgen/sources/ansel/v2/robe_curls_tris.txt) came from z-buffer back-face
visibility in back views (az 140-220) of shoulder-lowered poses; opening the folds back up (edge relax) or adding front
views made spikes or raised tear, so neither is used.
    py robe_curls_ansel.py HERO.glb OUT.glb TRIS.txt [iters=40] [OLD.glb open]
Pass 2 (front-left hip slit, review 3): robe_curls_front_tris.txt with iters 20 and OLD.glb = the pre-reweight v2.1 GLB,
open 0.34: after flattening, edges shorter than 0.34x their length in OLD are pushed back open (tear_check reads a
shrunken bind edge as a 3x stretch); on this small set it leaves no spikes."""
import sys, numpy as np
import os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
src, out = sys.argv[1], sys.argv[2]; tris = np.array([int(v) for l in open(sys.argv[3]) if not l.startswith("#") for v in l.split()]); iters = int(sys.argv[4]) if len(sys.argv) > 4 else 40
j, b = g.load(src); b = bytearray(b); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
F = g.acc(j, b, p["indices"]).reshape(-1, 3).astype(int); P = g.acc(j, b, A["POSITION"]).astype(float)
wid = np.unique(np.round(P / 1e-5).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); nw = wid.max() + 1
W = np.zeros((nw, 3)); c = np.bincount(wid, minlength=nw); 
for k in range(3): W[:, k] = np.bincount(wid, P[:, k], minlength=nw) / np.maximum(c, 1)
sel = np.zeros(nw, bool); sel[wid[F[tris].ravel()]] = True
ea = np.concatenate([wid[F[:, 0]], wid[F[:, 1]], wid[F[:, 2]]]); eb = np.concatenate([wid[F[:, 1]], wid[F[:, 2]], wid[F[:, 0]]])
for _ in range(iters):
    S = np.zeros((nw, 3)); k = np.zeros(nw); np.add.at(S, ea, W[eb]); np.add.at(S, eb, W[ea]); np.add.at(k, ea, 1); np.add.at(k, eb, 1)
    W = np.where(sel[:, None], S / np.maximum(k, 1)[:, None], W)
if len(sys.argv) > 6:
    FR = float(sys.argv[6]); j0, b0 = g.load(sys.argv[5]); P0 = g.acc(j0, b0, j0["meshes"][0]["primitives"][0]["attributes"]["POSITION"]).astype(float)
    W0 = np.stack([np.bincount(wid, P0[:, k], minlength=nw) / np.maximum(c, 1) for k in range(3)], 1)
    L0 = np.linalg.norm(W0[ea] - W0[eb], axis=1)
    for _ in range(60):
        dd = W[eb] - W[ea]; L = np.linalg.norm(dd, axis=1); sh = (L < FR * L0) & (L0 > 0.008)
        if not sh.any(): break
        push = np.where(sh, (FR * L0 - L) / np.maximum(L, 1e-6) * 0.5, 0)[:, None] * dd
        dP = np.zeros_like(W); np.add.at(dP, eb, push); np.add.at(dP, ea, -push); W = np.where(sel[:, None], W + 0.5 * dP, W)
P2 = W[wid]; print("moved", sel.sum(), "welded verts, max %.1f cm" % (np.linalg.norm(P2 - P, axis=1).max() * 100))
data = np.ascontiguousarray(P2, dtype=np.float32).tobytes()
while len(b) % 4: b.append(0)
off = len(b); b += data; j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": 34962})
j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(P2), "type": "VEC3", "min": P2.min(0).tolist(), "max": P2.max(0).tolist()}); A["POSITION"] = len(j["accessors"]) - 1
j["buffers"][0]["byteLength"] = len(b); g.save(out, j, b)
