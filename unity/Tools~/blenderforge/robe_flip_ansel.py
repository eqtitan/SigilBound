"""Ansel v2.1 robe fix (regen-a, 2026-12-18): turn round the robe triangles that face INTO the body although nothing of the
mesh lies further out along the radial direction (the outer layer, wound inside out by the remesh at the flared side
panels). The game's hero shader culls back faces (SigilCharacterPainted _Cull = Back), so these read as a dark slit at his
right hip in every back frame of the real build (run 50414128313). Their winding is reversed and the normals of vertices
used only by flipped triangles are negated (shared vertices get the mean of their faces). Positions, UVs, skin and morphs
are untouched.
    py robe_flip_ansel.py HERO.glb OUT.glb [--y 0.45,1.15] [--x 0.4] [--dot -0.2]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--y", default="0.45,1.15"); ap.add_argument("--x", type=float, default=0.4); ap.add_argument("--dot", type=float, default=-0.2)
a = ap.parse_args(); y0, y1 = (float(v) for v in a.y.split(","))
j, binb = g.load(a.glb); binb = bytearray(binb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
P = g.acc(j, binb, A["POSITION"]).astype(float); N = g.acc(j, binb, A["NORMAL"]).astype(float)
F = g.acc(j, binb, p["indices"]).reshape(-1, 3).astype(np.int64)
C = P[F].mean(1); fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); fu = fn / (np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15)
rad = np.c_[C[:, 0], np.zeros(len(C)), C[:, 2]]; rad /= np.linalg.norm(rad, axis=1, keepdims=True) + 1e-9
pool = np.nonzero((C[:, 1] > y0 - 0.1) & (C[:, 1] < y1 + 0.15))[0]
T = P[F[pool]]; e1 = T[:, 1] - T[:, 0]; e2 = T[:, 2] - T[:, 0]
def outer(o, d):
    h = np.cross(d, e2); aa = (e1 * h).sum(1); ok = np.abs(aa) > 1e-12; f = 1 / np.where(ok, aa, 1); s = o - T[:, 0]
    u = f * (s * h).sum(1); q = np.cross(s, e1); v = f * (q @ d); t = f * (e2 * q).sum(1)
    return not (ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-4)).any()
cand = np.nonzero((C[:, 1] > y0) & (C[:, 1] < y1) & (np.abs(C[:, 0]) < a.x))[0]
flip = np.array([t for t in cand if fu[t] @ rad[t] < a.dot and outer(C[t] + rad[t] * 1e-4, rad[t])], np.int64)
print("[robe] flipping", len(flip), "outer-layer triangles that faced the body")
F2 = F.copy(); F2[flip] = F2[flip][:, ::-1]
fn2 = np.cross(P[F2[:, 1]] - P[F2[:, 0]], P[F2[:, 2]] - P[F2[:, 0]])
touched = np.unique(F[flip]); acc = np.zeros((len(P), 3))
for c in range(3): np.add.at(acc, F2[:, c], fn2)
N2 = N.copy(); bad = touched[(N[touched] * acc[touched]).sum(1) < 0]
N2[bad] = acc[bad] / (np.linalg.norm(acc[bad], axis=1, keepdims=True) + 1e-15)
print("[robe] re-pointed", len(bad), "vertex normals")
def add(arr, ctype, typ, target=None):
    global binb
    dt = {5126: np.float32, 5125: np.uint32}[ctype]; data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data; bv = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: bv["target"] = target
    j["bufferViews"].append(bv); j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ})
    return len(j["accessors"]) - 1
A["NORMAL"] = add(N2, 5126, "VEC3", 34962); p["indices"] = add(F2.ravel(), 5125, "SCALAR", 34963)
j["buffers"][0]["byteLength"] = len(binb); g.save(a.out, j, binb); print("[robe] wrote", a.out)
