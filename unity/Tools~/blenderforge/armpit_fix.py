"""Gives a FINISHED hero armpits, when his raw body or landmarks are gone (regen-b, 2026-12-11). Run it through models/armpit_fix.mjs,
which measures before and after. A hero that still has sources: use "armpits" and "soften" in his landmarks instead, it is cleaner.
    blender -b --factory-startup -P armpit_fix.py -- IN.glb OUT.glb [--hang 20] [--under 0.03] [--spread 0.22]
The arms are lowered to --hang degrees from straight down (about how image-to-3D bodies are generated), the fused sleeve is cut free
(armpits.cut), each side of the cut goes to its own bones, the weights spread at the shoulders only (armpits.soften), and the arms go
back up. Only the body's own piece is touched: capes, props, hair pieces, bones and textures stay byte for byte."""
import argparse, math, os, sys
import bpy, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import armpits, glb_io
from mathutils import Vector
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("out"); ap.add_argument("--hang", type=float, default=20); ap.add_argument("--under", type=float, default=0.03); ap.add_argument("--spread", type=float, default=0.22)
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
j, binb = glb_io.load(a.src); h = glb_io.Hero(a.src); mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n); prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]
if prim.get("targets"): sys.exit("[fix] this hero has face shapes; repair him through his landmarks")
jn = h.jnames; nj = len(jn); G = h.globals_(h.rest); V0, _ = h.skin(); up = lambda p: np.array([p[0], -p[2], p[1]])   # glTF -> z up, facing -Y
def arm(n, s): return n.endswith("_" + s) and n.split("_")[0] in ("upperarm", "lowerarm", "hand", "thumb", "index", "middle", "ring", "pinky")
trunk = np.array([n.split("_")[0] in ("pelvis", "spine", "clavicle") for n in jn]); arms = {s: np.array([arm(n, s) for n in jn]) for s in "lr"}
W = np.zeros((len(h.V), nj))
for k in range(4): np.add.at(W, (np.arange(len(h.V)), h.J[:, k]), h.W[:, k])
wid = glb_io.weld(V0, 1e-5); comp = glb_io.components(h.F, wid); Af, Tf = W[:, arms["l"] | arms["r"]].sum(1), W[:, trunk].sum(1)
border = {c: int(sum(((Af[h.F[comp == c]] > .5).any(1)) & ((Tf[h.F[comp == c]] > .5).any(1)))) for c in np.unique(comp)}
body = max(border, key=border.get); bf = comp == body; print(f"[fix] body piece: {bf.sum()} of {len(h.F)} triangles, {len(border)} pieces")
# lower the arms: each upper arm turned about the depth axis until shoulder -> elbow hangs --hang degrees out
loc = list(h.rest); D = {}
pos = {n: G[h.names.index(n)][:3, 3] for n in ("upperarm_l", "lowerarm_l", "upperarm_r", "lowerarm_r")}
for s, sg in (("l", 1), ("r", -1)):
    d = pos["lowerarm_" + s] - pos["upperarm_" + s]; cur = math.atan2(d[1], d[0]); want = math.atan2(-math.cos(math.radians(a.hang)), sg * math.sin(math.radians(a.hang)))
    t = want - cur; t = (t + math.pi) % (2 * math.pi) - math.pi; R = np.eye(4); R[:2, :2] = [[math.cos(t), -math.sin(t)], [math.sin(t), math.cos(t)]]
    T = np.eye(4); T[:3, 3] = pos["upperarm_" + s]; D[s] = T @ R @ np.linalg.inv(T)
M0 = np.stack([G[k] @ h.IBM[i] for i, k in enumerate(h.joints)]); sub = {s: {h.names.index("upperarm_" + s)} for s in "lr"}
for i in h.order:
    for s in "lr":
        if h.parent.get(i) in sub[s]: sub[s].add(i)
M1 = M0.copy()
for i, k in enumerate(h.joints):
    for s in "lr":
        if k in sub[s]: M1[i] = D[s] @ M0[i]
def blend(M, w): return np.einsum("vj,jab->vab", w, M)
H = np.c_[h.V, np.ones(len(h.V))]; P1 = np.einsum("vab,vb->va", blend(M1, W)[:, :3], H)
# the body piece as one mesh welded by position, colours by corner
vid = np.unique(h.F[bf]); inv = np.unique(glb_io.weld(V0[vid], 1e-4), return_inverse=True)[1].ravel(); _, first = np.unique(inv, return_index=True)
Wm = np.zeros((len(first), nj)); np.add.at(Wm, inv, W[vid]); W[vid] = (Wm / Wm.sum(1, keepdims=True))[inv]; P1 = np.einsum("vab,vb->va", blend(M1, W)[:, :3], H)   # one set of weights per point: seams stay shut
of = np.full(len(h.V), -1); of[vid] = inv; rep = vid[first]; F = of[h.F[bf]]; ok = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])
me = bpy.data.meshes.new("body"); me.from_pydata([up(p) for p in P1[rep]], [], F[ok].tolist()); ob = bpy.data.objects.new("body", me); bpy.context.collection.objects.link(ob)
uv = me.uv_layers.new(name="UV"); uv.data.foreach_set("uv", h.UV[h.F[bf][ok]].reshape(-1))
for n in jn: ob.vertex_groups.new(name=n)
for i, r in enumerate(rep):
    for g in np.nonzero(W[r] > 1e-4)[0]: ob.vertex_groups[int(g)].add([i], float(W[r, g]), "REPLACE")
tp = lambda n, s: up((D[s] @ np.r_[pos[n + "_" + s], 1])[:3])
xz = lambda p: (abs(p[0]), p[2])
done = armpits.cut(ob, xz(tp("upperarm", "l")), xz(tp("lowerarm", "l")), under=a.under, right=(xz(tp("upperarm", "r")), xz(tp("lowerarm", "r"))), label=True)
if not done: sys.exit("[fix] nothing was cut; file not written")
me = ob.data; nv = len(me.vertices); X = np.array([tuple(v.co) for v in me.vertices]); w = np.zeros((nv, nj)); lab = np.array([q.value for q in me.attributes["pit_side"].data])
for v in me.vertices:
    for g in v.groups: w[v.index, g.group] = g.weight
# new points have no weights: filled smoothly from their neighbours
free = w.sum(1) < 0.995; w[~free] /= w[~free].sum(1, keepdims=True); E = np.array([e.vertices[:] for e in me.edges]); w[free] = 0
for _ in range(300):
    acc_, cnt = np.zeros_like(w), np.zeros(nv)
    for p, q in ((0, 1), (1, 0)):
        np.add.at(acc_, E[:, p], w[E[:, q]]); np.add.at(cnt, E[:, p], (w[E[:, q]].sum(1) > 0).astype(float))
    w[free] = acc_[free] / np.maximum(cnt[free, None], 1)
w /= np.maximum(w.sum(1, keepdims=True), 1e-9); moved = free.copy()
# each side of the cut to its own bones, eased in over 4 cm under the new armpit
for side, (p0, no, zf, zt) in done.items():
    s = "l" if side > 0 else "r"; am = arms[s]; d = (X - np.array(p0)) @ np.array(no); Aw = w[:, am].sum(1); Tw = w[:, trunk].sum(1)
    d = np.where(lab != 0, lab, np.where(X[:, 2] < zf, Aw - Tw, d))   # on the cut: as cut() labelled it; under it arm and ribs are apart already
    z = X[:, 2]; f = np.clip((zt + 0.01 - z) / 0.04, 0, 1) * np.clip((z - (zf - 0.12)) / 0.06, 0, 1) * (X[:, 0] * side > 0.04)
    ui, li = jn.index("upperarm_" + s), [i for i, n in enumerate(jn) if n.startswith("spine_0")]
    sp = [G[h.joints[i]][1, 3] for i in li]
    for v in np.nonzero((f > 0) & (((d > 0) & (Aw > 0.02) & (Tw > 0.02)) | ((d <= 0) & (Aw > 0.02))))[0]:
        t = w[v].copy()
        if d[v] > 0: t[ui] += t[trunk].sum(); t[trunk] = 0
        else:
            if t[trunk].sum() < 0.05: t[li[int(np.argmin(np.abs(np.array(sp) + 0.06 - z[v])))]] += 1
            t[am] = 0
        w[v] = (1 - f[v]) * w[v] + f[v] * t / t.sum(); moved[v] = True
for v in range(nv):
    for g in list(me.vertices[v].groups): ob.vertex_groups[g.group].remove([v])
    for g in np.nonzero(w[v] > 1e-4)[0]: ob.vertex_groups[int(g)].add([v], float(w[v, g]), "REPLACE")
J = {f"shoulder_{s}": Vector(tp("upperarm", s)) for s in "lr"}; J.update({f"hip_{s}": Vector((0, 0, -9)) for s in "lr"})
armpits.soften(ob, (0.0, a.spread, 0.0), J)
w2 = np.zeros((nv, nj))
for v in me.vertices:
    for g in v.groups: w2[v.index, g.group] = g.weight
w2 /= np.maximum(w2.sum(1, keepdims=True), 1e-9); near = np.min([np.linalg.norm(X - np.array(J[f"shoulder_{s}"]), axis=1) for s in "lr"], axis=0) < 0.40
w = np.where((near | moved)[:, None], w2, w)
# arms back up: the hanging shape is the truth, so the rest pose is its inverse under the new weights
Xg = np.c_[X[:, 0], X[:, 2], -X[:, 1], np.ones(nv)]; V2 = np.einsum("vab,vb->va", np.linalg.inv(blend(M1, w)), Xg)[:, :3]
me.calc_loop_triangles(); tri = np.array([t.vertices[:] for t in me.loop_triangles]); tl = np.array([t.loops[:] for t in me.loop_triangles]); U = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get("uv", U); U = U.reshape(-1, 2)
c = np.cross(V2[tri[:, 1]] - V2[tri[:, 0]], V2[tri[:, 2]] - V2[tri[:, 0]]); N = np.zeros((nv, 3))
for k in range(3): np.add.at(N, tri[:, k], c)
N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
co = np.c_[tri.reshape(-1), np.round(U[tl.reshape(-1)] * 65535)].astype(np.int64); cu, ci = np.unique(co, axis=0, return_inverse=True); ci = ci.ravel()
rest_v = np.unique(h.F[~bf]) if (~bf).any() else np.zeros(0, int); ro = np.full(len(h.V), -1); ro[rest_v] = np.arange(len(rest_v)) + len(cu)
top = np.argsort(-w, 1)[:, :4]; tw = np.take_along_axis(w, top, 1); tw /= tw.sum(1, keepdims=True)
new = {"POSITION": np.r_[V2[cu[:, 0]], h.V[rest_v]], "NORMAL": np.r_[N[cu[:, 0]], h.N[rest_v]], "TEXCOORD_0": np.r_[cu[:, 1:] / 65535.0, h.UV[rest_v]], "JOINTS_0": np.r_[top[cu[:, 0]], h.J[rest_v]], "WEIGHTS_0": np.r_[tw[cu[:, 0]], h.W[rest_v]]}
idx = np.r_[ci.reshape(-1, 3), ro[h.F[~bf]].reshape(-1, 3)].astype(np.uint32)
old = {prim["attributes"][k]: k for k in new}; out = bytearray(); views = []
def put(raw, target=None, stride=None):
    while len(out) % 4: out.append(0)
    v = {"buffer": 0, "byteOffset": len(out), "byteLength": len(raw)}
    if target: v["target"] = target
    if stride: v["byteStride"] = stride
    out.extend(raw); views.append(v); return len(views) - 1
for i, ac in enumerate(j["accessors"]):
    if i in old:
        k = old[i]; x = new[k]; ct = ac["componentType"]; dt = np.dtype(glb_io.CT[ct])
        if ac.get("normalized"): x = np.round(x * {5120: 127, 5121: 255, 5122: 32767, 5123: 65535}[ct])
        raw = x.astype(dt); size = dt.itemsize * raw.shape[1]; st = (size + 3) // 4 * 4; buf = np.zeros((len(raw), st), np.uint8); buf[:, :size] = raw.view(np.uint8).reshape(len(raw), size)
        ac["bufferView"] = put(buf.tobytes(), 34962, st); ac["count"] = len(raw)
        if "min" in ac: ac["min"], ac["max"] = [float(q) for q in raw.min(0)], [float(q) for q in raw.max(0)]
    elif i == prim["indices"]:
        big = len(new["POSITION"]) > 65535; ac["componentType"] = 5125 if big else 5123; ac["count"] = idx.size; ac["bufferView"] = put(idx.astype(np.uint32 if big else np.uint16).tobytes(), 34963)
    else:
        bv = j["bufferViews"][ac["bufferView"]]; dt = np.dtype(glb_io.CT[ac["componentType"]]); size = dt.itemsize * glb_io.NC[ac["type"]]; st = bv.get("byteStride", size); o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0)
        ac["bufferView"] = put(b"".join(binb[o + q * st:o + q * st + size] for q in range(ac["count"])))
    ac.pop("byteOffset", None)
for im in j.get("images", []):
    if "bufferView" in im: bv = j["bufferViews"][im["bufferView"]]; im["bufferView"] = put(binb[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]])
while len(out) % 4: out.append(0)
j["bufferViews"] = views; j["buffers"] = [{"byteLength": len(out)}]; glb_io.save(a.out, j, out)
print(f"[fix] wrote {a.out}: {len(h.F)} -> {len(idx)} triangles, {len(h.V)} -> {len(new['POSITION'])} points")
