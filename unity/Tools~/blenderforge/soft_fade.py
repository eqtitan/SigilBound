"""The soft face shadow (HeroModels.SoftShadeOf) stopped dead where its UV rect does: an angular edge at the temple (L508). This stores a
fade in the vertex colour's alpha, 0 on the rect's rim and 1 from RADIUS millimetres inward; the shader multiplies the lifted share by it.

    py soft_fade.py HERO.glb u0,v0,u1,v1 [RADIUS=24]      in place; may be run again. RADIUS 0: no fade (Bastian, Ysolde: their rect ends under hair and collar, and
    a fade would bring the shadow back on her cheek); they carry the colour too, so nothing rests on what Unity fills in for a mesh without one
"""
import sys, numpy as np
from scipy.spatial import cKDTree
import glb_io as G
glb, r = sys.argv[1], [float(x) for x in sys.argv[2].split(",")]; R = float(sys.argv[3]) / 1000 if len(sys.argv) > 3 else .024
h = G.Hero(glb); V, U, F = h.V.astype(float), h.UV, h.F; e = 1e-6
inside = (U[:, 0] >= r[0] - e) & (U[:, 0] <= r[2] + e) & (U[:, 1] >= r[1] - e) & (U[:, 1] <= r[3] + e); c = inside[F]; assert (c.all(1) | ~c.any(1)).all(), "a triangle crosses the rect"
key = np.unique(np.round(V, 4), axis=0, return_inverse=True)[1].ravel(); n = key.max() + 1
i_, o_ = np.zeros(n, bool), np.zeros(n, bool); i_[key[np.unique(F[c.all(1)])]] = True; o_[key[np.unique(F[~c.any(1)])]] = True
rim = np.where((i_ & o_)[key] & inside)[0]; assert len(rim), "the rect's area touches nothing else"
d = cKDTree(V[rim]).query(V)[0]; q = np.clip(d / max(R, 1e-9), 0, 1) if R else np.ones(len(V)); w = np.where(inside, q * q * (3 - 2 * q), 1)
col = np.full((len(V), 4), 255, np.uint8); col[:, 3] = np.round(w * 255)
j, b = G.load(glb); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]
if "COLOR_0" in A: col[:, :3] = np.round(G.acc(j, bytes(b), A["COLOR_0"])[:, :3] * 255); ac = j["accessors"][A["COLOR_0"]]; o = j["bufferViews"][ac["bufferView"]]["byteOffset"]; assert ac["count"] == len(V); b[o:o + col.nbytes] = col.tobytes()
else:
    b += b"\0" * (-len(b) % 4); j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": col.nbytes, "byteStride": 4, "target": 34962}); b += col.tobytes()
    j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "byteOffset": 0, "componentType": 5121, "normalized": True, "count": len(V), "type": "VEC4"}); A["COLOR_0"] = len(j["accessors"]) - 1; j["buffers"][0]["byteLength"] = len(b)
G.save(glb, j, b); print(glb, "rim points", len(rim), "| inside", inside.sum(), "full", (w[inside] >= .999).sum(), "faded", (w[inside] < .999).sum())
