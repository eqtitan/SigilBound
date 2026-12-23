"""Ansel v2.1 (regen-a chain heroes, 2026-12-18): hang his censer on a real two-bone spring chain from the left fist.

    py censer_chain_ansel.py HERO.glb OUT.glb [--scale 0.82] [--tris 1000]

The shipped censer hung on ONE Chain bone (sb_64_0 + tip), and every spring chain needs at least two bones plus a tip
(SpringRigs / physics tests). Like Ambrose's hook (parts_ambrose.py): procedural interlocking oval links between the fist
and the censer's top ring, brass from the censer's own chain texels. Bind frame (T-pose, left arm along +x):
  link 0 (in the fist)        -> hand_l, rigid
  links 1, 2                  -> sb_64_0 (the existing bone, head at the fist)
  censer (scaled about its ring by --scale, decimated to --tris so the hero stays in the Rare band, moved down so its ring
  threads the last link)      -> sb_64_1 (the old tip node, now a joint, head at the ring), tip sb_64_2 below.
The hang ends 1-2 cm lower than before. Albedo, AO and normal maps are unchanged (links reuse censer UVs). The face morphs
are dropped (vertex count changes): run face-rig.mjs afterwards, then quantize (no prune: it would delete the tip) and repack."""
import sys, os, json, subprocess, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g

BL = os.environ.get("SB_BLENDER_PY", r"C:/Users/bstur/Documents/SigilBound/.claude/worktrees/recursing-hugle-2bfa83/unity/Tools~/blenderforge/bpyenv/Scripts/python.exe")
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--scale", type=float, default=0.82); ap.add_argument("--tris", type=int, default=1080)
ap.add_argument("--pitch", type=float, default=0.026); ap.add_argument("--links", type=int, default=3)
a = ap.parse_args()

j, binb = g.load(a.glb); binb = bytearray(binb)
sk = j["skins"][0]; J = sk["joints"]; names = [j["nodes"][k]["name"] for k in J]
IBM = g.acc(j, binb, sk["inverseBindMatrices"]).reshape(-1, 4, 4)
prim = j["meshes"][0]["primitives"][0]; A = prim["attributes"]
P = g.acc(j, binb, A["POSITION"]).astype(np.float64); N = g.acc(j, binb, A["NORMAL"]).astype(np.float64)
UV = g.acc(j, binb, A["TEXCOORD_0"]).astype(np.float64)
JN = g.acc(j, binb, A["JOINTS_0"]).astype(np.int64); WT = g.acc(j, binb, A["WEIGHTS_0"]).astype(np.float64)
F = g.acc(j, binb, prim["indices"]).reshape(-1, 3).astype(np.int64)
assert "sb_64_2" not in [n.get("name") for n in j["nodes"]], "already a two-bone chain"
k0 = names.index("sb_64_0"); kh = names.index("hand_l")
W0 = np.linalg.inv(IBM[k0].T)      # world bind of sb_64_0 (glTF column-major)
O = W0[:3, 3]; ax = W0[:3, 1] / np.linalg.norm(W0[:3, 1])   # local +y runs down the hang
u_ = W0[:3, 0] / np.linalg.norm(W0[:3, 0]); w_ = W0[:3, 2] / np.linalg.norm(W0[:3, 2])
cm = (WT * (JN == k0)).sum(1) > 0.5
ct = cm[F].all(1); print("[censer] censer", int(cm.sum()), "verts", int(ct.sum()), "tris; hero", len(F), "tris")
d = (P - O) @ ax; dmin = d[cm].min()

# brass pool: UVs of the censer's thin top (its chains near the ring)
rad = np.linalg.norm((P - O) - np.outer(d, ax), axis=1)
pool = UV[cm & (d < dmin + 0.06) & (rad < 0.02)]
print("[censer] brass texels from", len(pool), "chain vertices")

# links (bind frame)
L = a.links; PITCH = a.pitch; RMAJ, RMIN, ST = PITCH * 0.30, PITCH * 0.14, 1.8
NI, NK = 6, 3
LV, LN, LUV, LJ, LF = [], [], [], [], []
for jl in range(L):
    c = O + ax * (jl * PITCH)
    e1, e2 = (u_, w_) if jl % 2 == 0 else (w_, u_)
    base = len(LV)
    for i in range(NI):
        t = 2 * np.pi * i / NI
        for kq in range(NK):
            bq = 2 * np.pi * kq / NK + np.pi / 4; r = RMAJ + RMIN * np.cos(bq)
            p = c + e1 * r * np.cos(t) + e2 * RMIN * np.sin(bq) + ax * r * np.sin(t) * ST
            ctr = c + e1 * RMAJ * np.cos(t) + ax * RMAJ * np.sin(t) * ST
            n = p - ctr; LV.append(p); LN.append(n / (np.linalg.norm(n) + 1e-12))
            LUV.append(pool[(jl * 31 + i * NK + kq) % len(pool)]); LJ.append(kh if jl == 0 else k0)
    for i in range(NI):
        for kq in range(NK):
            q = [base + i * NK + kq, base + ((i + 1) % NI) * NK + kq, base + ((i + 1) % NI) * NK + (kq + 1) % NK, base + i * NK + (kq + 1) % NK]
            # outward winding: check against the normal
            fn = np.cross(LV[q[1]] - LV[q[0]], LV[q[2]] - LV[q[0]])
            if fn @ LN[q[0]] < 0: q = q[::-1]
            LF += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
LV, LN, LUV, LF = np.array(LV), np.array(LN), np.array(LUV), np.array(LF)
ring_at = (L - 1) * PITCH + RMAJ * ST * 0.55        # the censer's ring top threads the last link's lower loop
print("[censer] %d links of %.1f cm, %d tris; censer ring at %.3f m below the fist" % (L, PITCH * 100, len(LF), ring_at))

def decimate(V, UV, F, target):
    """shortest-edge collapse on the welded censer (Blender's collapse stops at 1,124 of 1,200 on this mesh: it is already at
    its own floor), skipping collapses that pinch the surface (link condition) or flip a face; then every new triangle takes
    its UVs from the affine map of the nearest original triangle facing the same way; normals smooth by position."""
    from scipy.spatial import cKDTree
    key = np.round(V / 1e-5).astype(np.int64); _, wid = np.unique(key, axis=0, return_inverse=True); wid = wid.ravel()
    X = np.zeros((wid.max() + 1, 3)); X[wid] = V; T_ = wid[F].copy(); alive = np.ones(len(T_), bool)
    def nfaces(): return int(alive.sum())
    tried = set()
    while nfaces() > target:
        tf = T_[alive]; E = np.r_[tf[:, [0, 1]], tf[:, [1, 2]], tf[:, [2, 0]]]; E = np.unique(np.sort(E, 1), axis=0)
        L_ = np.linalg.norm(X[E[:, 0]] - X[E[:, 1]], axis=1); done = False
        for ei in np.argsort(L_):
            u, v = E[ei]
            if (u, v) in tried: continue
            tried.add((u, v))
            fu = np.nonzero(alive & (T_ == u).any(1))[0]; fv = np.nonzero(alive & (T_ == v).any(1))[0]
            nu = set(T_[fu].ravel()) - {u}; nv = set(T_[fv].ravel()) - {v}
            shared = [f for f in fu if v in T_[f]]
            if len(shared) != 2 or len(nu & nv) > 3: continue   # mostly the link condition; this censer is full of tiny handles
            m = (X[u] + X[v]) / 2; ok = True
            for f in set(fu) | set(fv):
                if f in shared: continue
                t = T_[f]; a0 = X[t]; n0 = np.cross(a0[1] - a0[0], a0[2] - a0[0])
                a1 = a0.copy(); a1[(t == u) | (t == v)] = m; n1 = np.cross(a1[1] - a1[0], a1[2] - a1[0])
                if n0 @ n1 <= 0.2 * np.linalg.norm(n0) * np.linalg.norm(n1): ok = False; break
            if not ok: continue
            X[u] = m; T_[T_ == v] = u; alive[shared] = False; done = True; break
        if not done: break
    NF = T_[alive]
    T = V[F]; C = T.mean(1); fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-15
    kd = cKDTree(C)
    acc = np.zeros_like(X)
    for f in NF: acc[f] += np.cross(X[f[1]] - X[f[0]], X[f[2]] - X[f[0]])
    XN = acc / (np.linalg.norm(acc, axis=1, keepdims=True) + 1e-15)
    ov, ouv, on, of = [], [], [], []
    for f in NF:
        P3 = X[f]; c = P3.mean(0); nf = np.cross(P3[1] - P3[0], P3[2] - P3[0]); nf /= np.linalg.norm(nf) + 1e-15
        dist, ids = kd.query(c, 8); i = ids[np.argmin(dist - 0.01 * (fn[ids] @ nf))]
        t = T[i]; e1, e2 = t[1] - t[0], t[2] - t[0]; b = (np.linalg.inv(np.c_[e1, e2, np.cross(e1, e2)]) @ (P3 - t[0]).T).T[:, :2]
        uv = UV[F[i, 0]] + b[:, :1] * (UV[F[i, 1]] - UV[F[i, 0]]) + b[:, 1:2] * (UV[F[i, 2]] - UV[F[i, 0]])
        base = len(ov); ov += list(P3); ouv += list(uv); on += list(XN[f]); of.append([base, base + 1, base + 2])
    print("[censer] decimated", len(F), "->", len(of), "tris")
    return np.array(ov), np.clip(np.array(ouv), 0.0, 1.0), np.array(on), np.array(of)

# censer: decimate then scale about its ring and move down
cv = np.nonzero(cm)[0]; loc = -np.ones(len(P), np.int64); loc[cv] = np.arange(len(cv))
CF = loc[F[ct]]
tmp = os.path.splitext(a.out)[0] + "_censer"; os.makedirs(tmp, exist_ok=True)
CV, CUV, CN, CF2 = decimate(P[cv], UV[cv], CF, a.tris)
dd = (CV - O) @ ax; radv = (CV - O) - np.outer(dd, ax)
CV = O + np.outer(ring_at + a.scale * (dd - dmin), ax) + a.scale * radv
print("[censer] censer %d -> %d tris, length %.3f -> %.3f m, hang ends %.3f m below the fist (was %.3f)" %
      (len(CF), len(CF2), d[cm].max() - dmin, (d[cm].max() - dmin) * a.scale, ring_at + a.scale * (d[cm].max() - dmin), d[cm].max()))

# new joint sb_64_1 (the old tip node), tip sb_64_2
tip_node = next(i for i, n in enumerate(j["nodes"]) if n.get("name") == "sb_64_1")
j["nodes"][tip_node]["translation"] = [0.0, float(ring_at), 0.0]
j["nodes"].append({"name": "sb_64_2", "translation": [0.0, float(a.scale * (d[cm].max() - dmin) * 0.8), 0.0]})
j["nodes"][tip_node]["children"] = [len(j["nodes"]) - 1]
for sc in j.get("scenes", []): pass
W1 = W0 @ np.array([[1, 0, 0, 0], [0, 1, 0, ring_at], [0, 0, 1, 0], [0, 0, 0, 1.0]])
W2t = W1 @ np.array([[1, 0, 0, 0], [0, 1, 0, j["nodes"][-1]["translation"][1]], [0, 0, 1, 0], [0, 0, 0, 1.0]])
IBM2 = IBM.copy()
if tip_node in J: k1 = J.index(tip_node); IBM2[k1] = np.linalg.inv(W1).T      # the old tip was exported as a (non-deforming) joint
else: J.append(tip_node); k1 = len(J) - 1; IBM2 = np.concatenate([IBM2, np.linalg.inv(W1).T[None]], 0)
J.append(len(j["nodes"]) - 1); IBM2 = np.concatenate([IBM2, np.linalg.inv(W2t).T[None]], 0)   # tip sb_64_2, like Blender exports it

# assemble: body (censer removed) + links + censer
keep_v = ~cm; kv = np.nonzero(keep_v)[0]; rem = -np.ones(len(P), np.int64); rem[kv] = np.arange(len(kv))
BF_ = rem[F[~ct]]; assert (BF_ >= 0).all(), "a body triangle uses a censer vertex"
nb = len(kv); nl = len(LV)
P2 = np.vstack([P[kv], LV, CV]); N2 = np.vstack([N[kv], LN, CN]); UV2 = np.vstack([UV[kv], LUV, CUV])
oneh = lambda jj, n: (np.tile([jj, 0, 0, 0], (n, 1)), np.tile([1.0, 0, 0, 0], (n, 1)))
lj = np.array([[x, 0, 0, 0] for x in LJ]); lw = np.tile([1.0, 0, 0, 0], (nl, 1)); cj, cw = oneh(k1, len(CV))
J2 = np.vstack([JN[kv], lj, cj]); W2 = np.vstack([WT[kv], lw, cw])
F2 = np.vstack([BF_, LF + nb, CF2 + nb + nl])
print("[censer] hero", len(F), "->", len(F2), "tris;", len(P2), "verts; joints", len(J))

def add(arr, ctype, typ, target=None, mm=False):
    global binb
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[ctype]
    data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data
    bv = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
    if target: bv["target"] = target
    j["bufferViews"].append(bv)
    ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
    if mm: ac["min"] = [float(x) for x in np.min(arr, 0)]; ac["max"] = [float(x) for x in np.max(arr, 0)]
    j["accessors"].append(ac); return len(j["accessors"]) - 1
A["POSITION"] = add(P2, 5126, "VEC3", 34962, True); A["NORMAL"] = add(N2, 5126, "VEC3", 34962)
A["TEXCOORD_0"] = add(UV2, 5126, "VEC2", 34962); A["JOINTS_0"] = add(J2, 5123, "VEC4", 34962); A["WEIGHTS_0"] = add(W2, 5126, "VEC4", 34962)
prim["indices"] = add(F2.ravel(), 5125, "SCALAR", 34963)
sk["inverseBindMatrices"] = add(IBM2.reshape(-1, 16), 5126, "MAT4")
prim.pop("targets", None); j["meshes"][0].pop("extras", None); j["meshes"][0].pop("weights", None)
j["buffers"][0]["byteLength"] = len(binb)
g.save(a.out, j, binb)
print("[censer] wrote", a.out)
