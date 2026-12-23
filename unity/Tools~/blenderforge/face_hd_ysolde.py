"""Ysolde v2.2 copy of face_hd_ansel.py (regen-a, 2026-12-18): Ysolde's face box (eyes at 1.708, chin 1.60), and the hair
strand TRELLIS-2 fused across her right forehead and temple is cut back to the hairline: its vertices (hair-dark in the
albedo, inside the forehead / temple zones) are not projected onto the bake source (which has the strand too) but set onto
a quadratic surface fitted to the surrounding skin, so the forehead reads smooth; ysolde_faceskin.py then paints it skin.

    py face_hd_ysolde.py RIG.glb BAKE_SOURCE_TPOSE.glb OUT.glb RIG_ALBEDO.jpg

Ansel v2: a denser, smooth face on the rigged 12.6k body (i3d_rig output, before accessory_attach).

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

src, bake, out, albp = sys.argv[1:5]
from PIL import Image
j, binb = g.load(src); binb = bytearray(binb)
prim = j["meshes"][0]["primitives"][0]; A = prim["attributes"]
P = g.acc(j, binb, A["POSITION"]); N = g.acc(j, binb, A["NORMAL"]); UV = g.acc(j, binb, A["TEXCOORD_0"])
JN = g.acc(j, binb, A["JOINTS_0"]).astype(np.int64); WT = g.acc(j, binb, A["WEIGHTS_0"])
F = g.acc(j, binb, prim["indices"]).reshape(-1, 3).astype(np.int64)
print("[face-hd] in", len(P), "verts", len(F), "tris")

def region(p):   # the face: front half of the head between the chin and the brow-top
    return (p[:, 1] > 1.585) & (p[:, 1] < 1.80) & (p[:, 2] > 0.02) & (np.abs(p[:, 0]) < 0.085)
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
near = (BP[:, 1] > 1.52) & (BP[:, 1] < 1.84) & (BP[:, 2] > -0.02); tree = cKDTree(BP[near]); BPn = BP[near]
wid2 = g.weld(P2)
inr2 = region(P2)
border = set()
for tri in F2:
    if not inr2[tri].all():
        for v in tri:
            if inr2[v]: border.add(wid2[v])
# the strand: hair-dark texels in the forehead zone (above the brows, under the hairline) and the right temple beside the eye
alb = np.asarray(Image.open(albp).convert("RGB")).astype(float) / 255; th, tw = alb.shape[:2]
tv = alb[np.clip((UV2[:, 1] % 1) * th, 0, th - 1).astype(int), np.clip((UV2[:, 0] % 1) * tw, 0, tw - 1).astype(int)].max(1)
def zone(p):   # under the hairline arc, inside the face oval, front (same in ysolde_faceskin.py)
    hl = 1.772 - 1.6 * p[:, 0] ** 2
    oval = (p[:, 0] / 0.078) ** 2 + ((p[:, 1] - 1.69) / 0.105) ** 2 < 1
    return oval & (p[:, 1] < hl) & (p[:, 1] > 1.64) & (p[:, 2] > 0.04)
strand = zone(P2) & (tv < 0.45)
# grow by one ring over the zone so the strand's edge goes too
for _ in range(1):
    grow = np.zeros(len(P2), bool)
    for tri in F2:
        if strand[tri].any(): grow[tri] = True
    strand = strand | (grow & zone(P2))
sw = np.zeros(wid2.max() + 1, bool); np.logical_or.at(sw, wid2, strand); strand = sw[wid2]   # per welded vertex: UV-seam twins stay together
np.save(out[:-4] + "_strand.npy", np.nonzero(strand)[0])
mov = np.array([inr2[v] and wid2[v] not in border and not strand[v] for v in range(len(P2))])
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

# strand vertices onto a quadratic z(x, y) fitted to the skin round them (front face, not hair-dark, not the eyes)
eyes_ = np.hypot((np.abs(P2[:, 0]) - 0.0336) / 0.02, (P2[:, 1] - 1.708) / 0.012) <= 1
def fit(excl):
    sk = inr2 & ~excl & (tv > 0.5) & (P2[:, 1] > 1.66) & ~eyes_
    X = P2[sk]; A_ = np.c_[np.ones(len(X)), X[:, 0], X[:, 1], X[:, 0] ** 2, X[:, 0] * X[:, 1], X[:, 1] ** 2]
    cf_ = np.linalg.lstsq(A_, X[:, 2], rcond=None)[0]
    return lambda Q: np.c_[np.ones(len(Q)), Q[:, 0], Q[:, 1], Q[:, 0] ** 2, Q[:, 0] * Q[:, 1], Q[:, 1] ** 2] @ cf_, int(sk.sum())
# the strand's lit rim is not dark: anything in the zone standing 3 mm off the skin fit is strand too (two refits)
for _ in range(2):
    zf_, nsk = fit(strand)
    up = ((P2[:, 1] > 1.732) & ~((np.abs(P2[:, 0]) < 0.018) & (P2[:, 1] < 1.75))) | ((P2[:, 0] < -0.052) & (P2[:, 1] > 1.69))   # forehead and right temple only: not the nose, brow ridge or cheeks
    strand = strand | (zone(P2) & up & ~eyes_ & (P2[:, 2] > zf_(P2) + 0.003))
    sw = np.zeros(wid2.max() + 1, bool); np.logical_or.at(sw, wid2, strand); strand = sw[wid2]
zf_, nsk = fit(strand); X = P2[:0]
# strand vertices: a membrane in depth (z only, 80 Jacobi passes over the welded graph, everything else fixed), so the
# forehead under the cut-back strand is the smooth surface spanned by the skin and hairline round it: no ridge, no lumps
S0 = P2[strand].copy()
ws = sorted({wid2[v] for v in np.nonzero(strand)[0]}); zpos = {k: pos[k][2] for k in pos}
for _ in range(80):
    zn = {k: np.mean([zpos[n] for n in nb[k]]) for k in ws}
    for k in ws: zpos[k] = min(zn[k], zpos[k] + 0.0)   # only ever pushes back (a lock in front goes; the head is not pulled out)
for v in np.nonzero(strand)[0]: P2[v, 2] = zpos[wid2[v]]
push = S0[:, 2] - P2[strand, 2]; S = S0
print("[face-hd] strand", int(strand.sum()), "verts set onto a membrane, max push %.1f mm, median %.1f mm" % (push.max() * 1000, np.median(push) * 1000))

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
