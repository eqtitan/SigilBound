"""Ansel v2: a denser, smooth face on the rigged 12.6k body (i3d_rig output, before accessory_attach).

    py face_hd_ansel.py RIG.glb BAKE_SOURCE_TPOSE.glb OUT.glb

The voxel remesh left about 200 triangles on the whole face, so it rendered faceted and the blink had ~16 vertices to move.
Face triangles (in the GLB frame: y up, facing +z) are split 1-to-4; their neighbours across a split edge are split 1-to-2 or
1-to-3 so no T-junction opens (edges are matched by welded position, so a UV seam does not crack). New vertices take the
mean UV and the merged skin weights of their edge's ends. Every face vertex not on the patch border is then moved onto the
nearest point of the high-detail bake source (i3d_rig SB_BAKE_SRC output, same T-pose frame), so the patch gets the
source's nose, lids and lips instead of flat facets, and one gentle Laplacian pass takes out the voxel stair. Normals of the
head are recomputed smooth across UV seams. The atlas is unchanged (new UVs lie inside the old triangles).
Writes new accessors (the old ones stay in the buffer until repack-glb.mjs / compress-hd.mjs)."""
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from scipy.spatial import cKDTree

src, bake, out = sys.argv[1:4]
j, binb = g.load(src); binb = bytearray(binb)
prim = j["meshes"][0]["primitives"][0]; A = prim["attributes"]
P = g.acc(j, binb, A["POSITION"]); N = g.acc(j, binb, A["NORMAL"]); UV = g.acc(j, binb, A["TEXCOORD_0"])
JN = g.acc(j, binb, A["JOINTS_0"]).astype(np.int64); WT = g.acc(j, binb, A["WEIGHTS_0"])
F = g.acc(j, binb, prim["indices"]).reshape(-1, 3).astype(np.int64)
print("[face-hd] in", len(P), "verts", len(F), "tris")

def region(p):   # the face: front half of the head between the chin and the brow-top
    return (p[:, 1] > 1.59) & (p[:, 1] < 1.81) & (p[:, 2] > 0.0) & (np.abs(p[:, 0]) < 0.10)
inr = region(P); patch = inr[F].all(1)
wid = g.weld(P)
ekey = lambda a, b: (min(wid[a], wid[b]), max(wid[a], wid[b]))
split = set()
for t in np.nonzero(patch)[0]:
    a, b, c = F[t]; split.update([ekey(a, b), ekey(b, c), ekey(c, a)])

newP, newN, newUV, newJ, newW = [list(x) for x in (P, N, UV, JN, WT)]
mid = {}
def midpoint(a, b):
    k = (min(a, b), max(a, b))
    if k in mid: return mid[k]
    newP.append((P[a] + P[b]) / 2); n = N[a] + N[b]; newN.append(n / (np.linalg.norm(n) + 1e-12)); newUV.append((UV[a] + UV[b]) / 2)
    acc = {}
    for v in (a, b):
        for jj, ww in zip(JN[v], WT[v]):
            if ww > 0: acc[int(jj)] = acc.get(int(jj), 0) + ww / 2
    top = sorted(acc.items(), key=lambda x: -x[1])[:4]; s = sum(w for _, w in top)
    jj = [t[0] for t in top] + [0] * (4 - len(top)); ww = [t[1] / s for t in top] + [0.0] * (4 - len(top))
    newJ.append(np.array(jj)); newW.append(np.array(ww))
    mid[k] = len(newP) - 1; return mid[k]

tris = []
for t, (a, b, c) in enumerate(F):
    e = [ekey(a, b) in split, ekey(b, c) in split, ekey(c, a) in split]
    n = sum(e)
    if n == 0: tris.append((a, b, c)); continue
    if n == 3:
        ab, bc, ca = midpoint(a, b), midpoint(b, c), midpoint(c, a)
        tris += [(a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)]; continue
    # rotate so the split edges come first
    v = [a, b, c]
    while not e[0] or (n == 2 and not e[1]):
        v = v[1:] + v[:1]; e = e[1:] + e[:1]
    a, b, c = v
    if n == 1:
        ab = midpoint(a, b); tris += [(a, ab, c), (ab, b, c)]
    else:   # edges ab and bc split
        ab, bc = midpoint(a, b), midpoint(b, c); tris += [(a, ab, c), (ab, b, bc), (ab, bc, c)]
P2 = np.array(newP); N2 = np.array(newN); UV2 = np.array(newUV); J2 = np.array(newJ); W2 = np.array(newW); F2 = np.array(tris, np.int64)
print("[face-hd] patch", int(patch.sum()), "tris ->", len(F2), "tris total,", len(P2), "verts")

# project the patch interior onto the high-detail source, then one gentle Laplacian pass (welded)
bj, bb = g.load(bake); bp = bj["meshes"][0]["primitives"][0]
BP = g.acc(bj, bb, bp["attributes"]["POSITION"])
near = (BP[:, 1] > 1.55) & (BP[:, 1] < 1.85) & (BP[:, 2] > -0.02); tree = cKDTree(BP[near]); BPn = BP[near]
wid2 = g.weld(P2)
inr2 = region(P2)
border = set()
for tri in F2:
    if not inr2[tri].all():
        for v in tri:
            if inr2[v]: border.add(wid2[v])
mov = np.array([inr2[v] and wid2[v] not in border for v in range(len(P2))])
groups = {}
for v in np.nonzero(mov)[0]: groups.setdefault(wid2[v], []).append(v)
gi = list(groups); gp = np.array([P2[groups[k][0]] for k in gi])
d, ix = tree.query(gp, k=8)
w = 1.0 / (d + 1e-4); proj = (BPn[ix] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
print("[face-hd] projected", len(gi), "welded verts, median move %.2f mm, max %.2f mm" % (np.median(np.linalg.norm(proj - gp, axis=1)) * 1000, np.linalg.norm(proj - gp, axis=1).max() * 1000))
for k, p in zip(gi, proj):
    for v in groups[k]: P2[v] = p
nb = {}
for tri in F2:
    for x, y in ((0, 1), (1, 2), (2, 0)):
        a, b = wid2[tri[x]], wid2[tri[y]]; nb.setdefault(a, set()).add(b); nb.setdefault(b, set()).add(a)
pos = {}
for v in range(len(P2)): pos.setdefault(wid2[v], P2[v])
for it in range(1):
    newpos = {k: pos[k] * 0.6 + 0.4 * np.mean([pos[n] for n in nb[k]], 0) for k in gi}
    pos.update(newpos)
for k in gi:
    for v in groups[k]: P2[v] = pos[k]

# smooth normals over the head (welded, area weighted)
fn = np.cross(P2[F2[:, 1]] - P2[F2[:, 0]], P2[F2[:, 2]] - P2[F2[:, 0]])
accn = np.zeros((wid2.max() + 1, 3))
for c in range(3): np.add.at(accn, wid2[F2[:, c]], fn)
head = (P2[:, 1] > 1.55) & (np.abs(P2[:, 0]) < 0.13) & (P2[:, 2] > -0.12)
nn = accn[wid2[head]]; nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-12
N2[head] = nn

# write new accessors / buffer views at the end of the buffer
def add(arr, ctype, typ, target=None, mm=False):
    global binb
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[ctype]
    data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    bv = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: bv["target"] = target
    j["bufferViews"].append(bv)
    a = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
    if mm: a["min"] = [float(x) for x in np.min(arr, 0)]; a["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(a); return len(j["accessors"]) - 1
A["POSITION"] = add(P2, 5126, "VEC3", 34962, True); A["NORMAL"] = add(N2, 5126, "VEC3", 34962)
A["TEXCOORD_0"] = add(UV2, 5126, "VEC2", 34962); A["JOINTS_0"] = add(J2, 5123, "VEC4", 34962); A["WEIGHTS_0"] = add(W2, 5126, "VEC4", 34962)
prim["indices"] = add(F2.ravel(), 5125, "SCALAR", 34963)
j["buffers"][0]["byteLength"] = len(binb)
g.save(out, j, binb)
print("[face-hd] wrote", out, len(F2), "tris")
