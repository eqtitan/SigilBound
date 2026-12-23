"""Ansel v2.1 robe pleat (regen-a, 2026-12-18): the remesh left Z-folds (pleats) in the robe's flared side seams at the hips:
outward panel, a strip turned back toward the body, outward again. The game culls back faces, so from behind the turned-back
strip vanishes and the camera looks into the fold: a black slit under the belt at his right hip in every back frame (real
build, run 50414128313). This relaxes the pleats in the bind mesh: robe vertices (pelvis/thigh/spine weighted, hip band) of
faces turned toward the body are pulled to the mean of their welded neighbours and never inward of it, ITER passes, with the
one-ring as a soft border; then normals are recomputed there (area weighted across UV seams). Skin weights, UVs, morphs stay.
    py robe_unfold_ansel.py HERO.glb OUT.glb [--iter 12] [--side both|r|l] [--y 0.72,1.0] [--xmin 0.16]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--iter", type=int, default=12); ap.add_argument("--side", default="both"); ap.add_argument("--y", default="0.72,1.0")
ap.add_argument("--xmin", type=float, default=0.16); ap.add_argument("--dot", type=float, default=-0.05)
a = ap.parse_args(); y0, y1 = (float(v) for v in a.y.split(","))
j, binb = g.load(a.glb); binb = bytearray(binb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
P = g.acc(j, binb, A["POSITION"]).astype(float); N = g.acc(j, binb, A["NORMAL"]).astype(float)
F = g.acc(j, binb, p["indices"]).reshape(-1, 3).astype(np.int64)
names = [j["nodes"][k]["name"] for k in j["skins"][0]["joints"]]; JN = g.acc(j, binb, A["JOINTS_0"]); WT = g.acc(j, binb, A["WEIGHTS_0"])
rw = np.zeros(len(P))
for n in ("pelvis", "thigh_l", "thigh_r", "spine_01"):
    if n in names: rw += (WT * (JN == names.index(n))).sum(1)
wid = g.weld(P); nw = wid.max() + 1
X = np.zeros((nw, 3)); X[wid] = P; RW = np.zeros(nw); np.maximum.at(RW, wid, rw)
WF = wid[F]
def fnorm(X):
    fn = np.cross(X[WF[:, 1]] - X[WF[:, 0]], X[WF[:, 2]] - X[WF[:, 0]]); return fn / (np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15)
C = X[WF].mean(1); rad = np.c_[C[:, 0], np.zeros(len(C)), C[:, 2]]; rad /= np.linalg.norm(rad, axis=1, keepdims=True) + 1e-9
side = {"both": np.abs(C[:, 0]) > a.xmin, "r": C[:, 0] < -a.xmin, "l": C[:, 0] > a.xmin}[a.side]
band = (C[:, 1] > y0) & (C[:, 1] < y1) & side & (RW[WF].min(1) > 0.6)
bad = band & ((fnorm(X) * rad).sum(1) < a.dot)
print("[unfold] band", int(band.sum()), "faces turned toward the body", int(bad.sum()))
nb = [set() for _ in range(nw)]
for f in WF:
    for u, v in ((0, 1), (1, 2), (2, 0)): nb[f[u]].add(f[v]); nb[f[v]].add(f[u])
mov = np.zeros(nw, bool); mov[WF[bad].ravel()] = True
ring = mov.copy()
for v in np.nonzero(mov)[0]: ring[list(nb[v])] = True
ring &= RW > 0.6
wgt = np.where(mov, 1.0, np.where(ring, 0.4, 0.0))
ids = np.nonzero(wgt > 0)[0]
for it in range(a.iter):
    Xn = X.copy()
    for v in ids:
        m = X[list(nb[v])].mean(0)
        r0 = np.hypot(X[v, 0], X[v, 2]); rm = np.hypot(m[0], m[2])
        t = X[v] + (m - X[v]) * 0.5 * wgt[v]
        if np.hypot(t[0], t[2]) < min(r0, rm):     # never pulled inward of where it was or of the neighbours' mean
            k = min(r0, rm) / max(np.hypot(t[0], t[2]), 1e-9); t[0] *= k; t[2] *= k
        Xn[v] = t
    X = Xn
bad2 = band & ((fnorm(X) * rad).sum(1) < a.dot)
mv = np.linalg.norm(X[wid] - P, axis=1)
print("[unfold] moved", int((mv > 1e-6).sum()), "verts, max %.1f mm, median %.1f mm; faces turned toward the body now" % (mv.max() * 1000, np.median(mv[mv > 1e-6]) * 1000), int(bad2.sum()))
P2 = X[wid]
fn = np.cross(X[WF[:, 1]] - X[WF[:, 0]], X[WF[:, 2]] - X[WF[:, 0]]); acc = np.zeros((nw, 3))
for c in range(3): np.add.at(acc, WF[:, c], fn)
touched = np.zeros(nw, bool); touched[ids] = True
for v in ids:
    for u in nb[v]: touched[u] = True
tv = touched[wid]; nn = acc[wid[tv]]; N2 = N.copy(); N2[tv] = nn / (np.linalg.norm(nn, axis=1, keepdims=True) + 1e-15)
def add(arr, typ, target, mm=False):
    global binb
    data = np.ascontiguousarray(arr, np.float32).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data; j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": target})
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(arr), "type": typ}
    if mm: ac["min"] = [float(x) for x in arr.min(0)]; ac["max"] = [float(x) for x in arr.max(0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
A["POSITION"] = add(P2, "VEC3", 34962, True); A["NORMAL"] = add(N2, "VEC3", 34962)
j["buffers"][0]["byteLength"] = len(binb); g.save(a.out, j, binb); print("[unfold] wrote", a.out)
