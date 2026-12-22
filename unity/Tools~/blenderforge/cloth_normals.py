"""Cloth faces whose stored normals point against the face (L520).

Usage: py cloth_normals.py SRC.glb OUT.glb [--prefix sb_2] [--agree 0.3]

A face whose corner normals point the other way from the face itself is lit as if seen edge-on or from behind: the painted
shader's rim treats dot(n, v) < 0 as a silhouette, so the face gets the full rim colour and the dark-paint edge boost. Bastian's
cape lining (26 triangles, 157 cm2 behind his legs and out to both knees) read near-white lilac from the front for that reason
(build 51145124346 turntable 3.6-4.7 s), and the calm-edge fix (L519) could not reach it because those faces look straight at
the camera.

Every corner of a face touching a bone named PREFIX* whose normal agrees with its face by less than AGREE gets a normal from its
faces (area weighted, shared between the flagged corners of one point so the cloth stays smooth). A point that a good corner
also uses is split: the flagged faces get a copy with every attribute (skin, UV, colour, face-shape deltas), so the good
faces keep their normals. Nothing else changes. Run it twice: a split point can leave a corner of a neighbour off (Bastian 2 faces, 2 cm2). Pure numpy; repack the result with models/repack-glb.mjs.
"""
import argparse, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--prefix", default="sb_2", help="dominant bone name prefix of the cloth (Bastian's cape chains sb_20..sb_25)")
ap.add_argument("--agree", type=float, default=0.3, help="mean dot(face normal, corner normal) below which a face is flipped")
a = ap.parse_args()

j, binb = G.load(a.src); binb = bytearray(binb)
h = G.Hero(a.src)
mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = prim["attributes"]
V, N, UV, J, W, F = h.V.copy(), h.N.copy(), h.UV.copy(), h.J.copy(), h.W.copy(), h.F.copy()
COL = G.acc(j, binb, at["COLOR_0"]).copy() if "COLOR_0" in at else None

def acc_any(ai):
    """dense or sparse accessor (face shapes are sparse)"""
    ac = j["accessors"][ai]
    if "bufferView" in ac: return G.acc(j, binb, ai).copy()
    out = np.zeros((ac["count"], G.NC[ac["type"]])); sp = ac.get("sparse")
    if sp:
        def raw(d, ctype, n, nc):
            bv = j["bufferViews"][d["bufferView"]]; o = bv.get("byteOffset", 0) + d.get("byteOffset", 0)
            return np.frombuffer(bytes(binb[o:o + n * nc * np.dtype(G.CT[ctype]).itemsize]), G.CT[ctype]).reshape(n, nc)
        ii = raw(sp["indices"], sp["indices"]["componentType"], sp["count"], 1).ravel()
        out[ii] = raw(sp["values"], ac["componentType"], sp["count"], G.NC[ac["type"]])
    return out
TG = [{k: acc_any(t[k]) for k in t} for t in prim.get("targets", [])]

jn = h.jnames
dom = np.array([jn[J[i, W[i].argmax()]] for i in range(len(V))])
fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); ar = np.linalg.norm(fn, axis=1)
fu = fn / np.maximum(ar, 1e-12)[:, None]
Nn = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
cd = np.einsum("fk,fvk->fv", fu, Nn[F])                      # each corner's normal against its own face
cloth = np.array([any(dom[v].startswith(a.prefix) for v in t) for t in F])
badc = cloth[:, None] & (cd < a.agree) & (ar[:, None] > 1e-12)   # per corner: one bad corner of a hem face was enough to light it (build 51145124346)
print(f"[normals] {badc.any(1).sum()} {a.prefix}* faces with {badc.sum()} corners against their face, {(ar[badc.any(1)] / 2 * 1e4).sum():.0f} cm2")
if not badc.any(): sys.exit(0)

# per original point: the bad corners share one new normal (area-weighted mean of their faces); a point any good corner also uses is split
acc_n = np.zeros((len(V), 3)); good_use = np.zeros(len(V), bool)
for f, k in zip(*np.nonzero(badc)): acc_n[F[f, k]] += fn[f]
for f, k in zip(*np.nonzero(~badc)): good_use[F[f, k]] = True
bv = np.unique(F[badc]); newid = {}; nv0 = len(V); add_idx = []
for v in bv:
    if good_use[v]: newid[v] = nv0 + len(add_idx); add_idx.append(v)
    else: newid[v] = v
add_idx = np.array(add_idx, int)
V2 = np.vstack([V, V[add_idx]]); UV2 = np.vstack([UV, UV[add_idx]]); J2 = np.vstack([J, J[add_idx]]); W2 = np.vstack([W, W[add_idx]])
N2 = np.vstack([N, N[add_idx]]); C2 = np.vstack([COL, COL[add_idx]]) if COL is not None else None
T2 = [{k: np.vstack([t[k], t[k][add_idx]]) for k in t} for t in TG]
for v in bv:
    n = acc_n[v]; N2[newid[v]] = n / max(np.linalg.norm(n), 1e-12)
F2 = F.copy()
for f, k in zip(*np.nonzero(badc)): F2[f, k] = newid[F[f, k]]
print(f"[normals] {len(bv)} points: {len(add_idx)} split from good corners, {len(bv) - len(add_idx)} turned in place; points {nv0} -> {len(V2)}")

def add(arr, ctype, typ, target=None, mm=False):
    global binb
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[ctype]
    data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    b = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: b["target"] = target
    j["bufferViews"].append(b)
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
def add_sparse(arr):
    global binb
    nz = np.nonzero(np.abs(arr).max(1) > 0)[0]
    ib = np.ascontiguousarray(nz, np.uint32).tobytes(); vb = np.ascontiguousarray(arr[nz], np.float32).tobytes()
    views = []
    for data in (ib, vb):
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": len(data)}); binb += data; views.append(len(j["bufferViews"]) - 1)
    ac = {"componentType": 5126, "count": len(arr), "type": "VEC3", "min": [float(x) for x in arr.min(0)], "max": [float(x) for x in arr.max(0)],
          "sparse": {"count": int(len(nz)), "indices": {"bufferView": views[0], "componentType": 5125}, "values": {"bufferView": views[1]}}}
    j["accessors"].append(ac); return len(j["accessors"]) - 1

def add_like(arr, ai, target=34962, mm=False):
    """a new accessor in the original's component type (the shipped models keep normals, UVs, joints and colours as small
    integers, compress-hd.mjs): float32 everywhere grew Bastian's model by half"""
    global binb
    o = j["accessors"][ai]; ct = o["componentType"]; dt = np.dtype(G.CT[ct]); arr = np.asarray(arr, float)
    if o.get("normalized"):
        mx = {5120: 127, 5121: 255, 5122: 32767, 5123: 65535}[ct]
        arr = np.clip(np.round(arr * mx), -mx if ct in (5120, 5122) else 0, mx)
    elif ct != 5126: arr = np.round(arr)
    data = np.ascontiguousarray(arr.astype(dt)).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": target})
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": len(arr), "type": o["type"]}
    if o.get("normalized"): ac["normalized"] = True
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
N2 = N2 / np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-9)
old_at = dict(at)
at["POSITION"] = add_like(V2, old_at["POSITION"], mm=True); at["NORMAL"] = add_like(N2, old_at["NORMAL"])
at["TEXCOORD_0"] = add_like(UV2, old_at["TEXCOORD_0"]); at["JOINTS_0"] = add_like(J2, old_at["JOINTS_0"])
at["WEIGHTS_0"] = add_like(W2, old_at["WEIGHTS_0"])
if C2 is not None: at["COLOR_0"] = add_like(C2, old_at["COLOR_0"])
prim["indices"] = add(F2.ravel(), 5123 if len(V2) < 65536 else 5125, "SCALAR", 34963)   # u16 while it fits, as shipped
if T2: prim["targets"] = [{k: add_sparse(t[k]) for k in t} for t in T2]
j["buffers"][0]["byteLength"] = len(binb)
G.save(a.out, j, binb)
print("[normals] wrote", a.out, "- repack it (models/repack-glb.mjs)")
