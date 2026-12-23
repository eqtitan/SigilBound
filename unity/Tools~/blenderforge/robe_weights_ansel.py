"""Ansel v2.1 robe weights (regen-a, 2026-12-18). The remesh fused his bell sleeves to the robe: in the bind T-pose the
sleeves' drapes run down into the robe's flared sides, and i3d_rig's weights carry upper-arm / forearm influence down the
robe to the hem (arm weight > 0.1 on robe vertices down to y 0.7). In his own clips (Sig_Ansel_*, real build run
50434836797) a lifted arm drags a red strip of robe from the sleeve to the hip (Win, Ult, Cast) and both robe sides lift
out like fins (Support). This strips the arm share (upperarm, lowerarm, hand, and their twist bones) from every vertex below
the armpit inside the robe's reach, feathered over Y0..Y1 (and outside |x| X0..X1, where the sleeve bells hang under the
forearm), and hands it to the vertex's own body bones in proportion (spine/pelvis/thigh/clavicle; pelvis or spine by
height if it had none). Vertex count, order, UVs, positions and morphs stay.
    py robe_weights_ansel.py HERO.glb OUT.glb [--y 1.12,1.28] [--x 0.5,0.62]"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--y", default="1.12,1.28"); ap.add_argument("--x", default="0.5,0.62"); ap.add_argument("--cut", default="0.95,1.29,0.33")
ap.add_argument("--smooth", type=int, default=0); ap.add_argument("--wsmooth", type=int, default=0); ap.add_argument("--relax", type=int, default=40); ap.add_argument("--unflip", type=int, default=0)
ap.add_argument("--ref", help="REF prefix: REF.f32 posed positions + REF.jm.json joint skinning matrices of an arms-down frame "
                "with the OLD weights (dump.mjs); the robe's bind shape is rebuilt so that frame looks the same with the new weights")
a = ap.parse_args(); Y0, Y1 = (float(v) for v in a.y.split(",")); X0, X1 = (float(v) for v in a.x.split(","))
j, binb = g.load(a.glb); binb = bytearray(binb); p = j["meshes"][0]["primitives"][0]; A = p["attributes"]
P = g.acc(j, binb, A["POSITION"]).astype(float); JN = g.acc(j, binb, A["JOINTS_0"]).astype(np.int64); WT = g.acc(j, binb, A["WEIGHTS_0"]).astype(float)
names = [j["nodes"][k]["name"] for k in j["skins"][0]["joints"]]
armk = np.array([i for i, n in enumerate(names) if n and n.startswith(("upperarm", "lowerarm", "hand"))])
bodyk = np.array([i for i, n in enumerate(names) if n and n.startswith(("spine", "pelvis", "thigh", "clavicle", "neck"))])
isarm = np.isin(JN, armk); isbody = np.isin(JN, bodyk)
ty = np.clip((P[:, 1] - Y0) / (Y1 - Y0), 0, 1)                    # 0 below the feather: no arm share
tx = np.clip((np.abs(P[:, 0]) - X0) / (X1 - X0), 0, 1)            # 1 out in the sleeve bells: keep the arm share
keep = np.maximum(ty, tx)
# only the robe: inside its reach (|x| < CX) or the hem below C0; the sleeves and their bells keep their weights
c0_, c1_, cx_ = (float(v) for v in a.cut.split(",")) if a.cut else (0.95, 1.29, 0.33)
keep = np.where(P[:, 1] < c0_, 0.0, np.where(np.abs(P[:, 0]) < cx_, keep, 1.0))   # the hem below C0 is all robe
W2 = WT.copy(); J2 = JN.copy(); n = 0
for v in np.nonzero((WT * isarm).sum(1) > 1e-4)[0]:
    if keep[v] >= 1: continue
    arm = (WT[v] * isarm[v]).sum(); cut = arm * (1 - keep[v])
    w = WT[v] * np.where(isarm[v], keep[v], 1.0)
    bw = (w * isbody[v]).sum()
    if bw > 1e-4: w = w + (w * isbody[v]) / bw * cut
    else:
        # no body bone in its four: replace its smallest slot with spine_02 (above 1.1 m) or the pelvis
        k = names.index("spine_02" if P[v, 1] > 1.1 else "pelvis"); s = int(np.argmin(w)); J2[v, s] = k; w[s] += cut
    W2[v] = w / w.sum(); n += 1
print("[robe-w] reweighted", n, "vertices; arm share below %.2f m now %.3f (was %.3f)" % (Y0, (W2 * np.isin(J2, armk))[(P[:, 1] < Y0) & (np.abs(P[:, 0]) < X0)].sum(1).max(), (WT * isarm)[(P[:, 1] < Y0) & (np.abs(P[:, 0]) < X0)].sum(1).max()))
# smooth the new weights over the welded surface among the reweighted vertices (thin slivers between vertices whose body
# shares differ tear 3x in a jog); the result keeps each vertex's four largest
if a.wsmooth:
    Fi_ = g.acc(j, binb, p["indices"]).reshape(-1, 3).astype(np.int64)
    wid2 = np.unique(np.round(P / 1e-5).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); nw2 = wid2.max() + 1
    nj = len(names); Dn = np.zeros((nw2, nj)); c2 = np.zeros(nw2)
    np.add.at(Dn, (np.repeat(wid2, 4), J2.ravel()), W2.ravel()); np.add.at(c2, wid2, 1); Dn /= np.maximum(c2, 1)[:, None]
    chg = np.zeros(nw2, bool); chg[wid2[np.nonzero(np.abs(W2 - WT).sum(1) + (J2 != JN).any(1) > 1e-6)[0]]] = True
    ea2 = np.concatenate([wid2[Fi_[:, 0]], wid2[Fi_[:, 1]], wid2[Fi_[:, 2]]]); eb2 = np.concatenate([wid2[Fi_[:, 1]], wid2[Fi_[:, 2]], wid2[Fi_[:, 0]]])
    armmask = np.zeros(nj, bool); armmask[armk] = True
    for _ in range(a.wsmooth):
        S2 = np.zeros_like(Dn); k2 = np.zeros(nw2); np.add.at(S2, ea2, Dn[eb2]); np.add.at(S2, eb2, Dn[ea2]); np.add.at(k2, ea2, 1); np.add.at(k2, eb2, 1)
        nd = 0.5 * Dn + 0.5 * S2 / np.maximum(k2, 1)[:, None]
        nd[:, armmask] = Dn[:, armmask]            # arm shares stay as set (no arm weight creeps back into the robe)
        Dn = np.where(chg[:, None], nd, Dn); Dn /= Dn.sum(1, keepdims=True)
    for v in np.nonzero(chg[wid2])[0]:
        row = Dn[wid2[v]]; top = np.argsort(-row)[:4]; w = row[top]; w = w / w.sum(); J2[v] = top; W2[v] = w
    print("[robe-w] smoothed weights over %d welded vertices, %d rounds" % (chg.sum(), a.wsmooth))
# without the arms the robe keeps its T-pose flare (the arms used to pull its sides in): rebuild the bind shape of every
# reweighted vertex from an arms-down frame, bind = S_new^-1 * posed_old (and the normal likewise)
moved = np.nonzero(np.abs(W2 - WT).sum(1) + (J2 != JN).any(1) > 1e-6)[0]
if a.ref:
    import json
    X = np.fromfile(a.ref + ".f32", dtype=np.float32).reshape(-1, 3).astype(float)
    JM = np.array(json.load(open(a.ref + ".jm.json"))).reshape(-1, 4, 4).transpose(0, 2, 1)   # column-major -> row-major
    N = g.acc(j, binb, A["NORMAL"]).astype(float) if "NORMAL" in A else None
    S_new = np.einsum("vi,vijk->vjk", W2[moved], JM[J2[moved]]); S_old = np.einsum("vi,vijk->vjk", WT[moved], JM[JN[moved]])
    Si = np.linalg.inv(S_new)
    Pn = P.copy(); Pn[moved] = np.einsum("vjk,vk->vj", Si[:, :3, :3], X[moved]) + Si[:, :3, 3]
    # a vertex that lost only a sliver of arm weight barely moved with the arms: keep most of its bind (the full rebuild
    # folds the robe front's creases to a few mm, and the legs then stretch them 3x in a jog)
    cutw = ((WT - W2 * 0) * np.isin(JN, armk)).sum(1)[moved] - (W2 * np.isin(J2, armk)).sum(1)[moved]
    f_ = np.clip(cutw / 0.15, 0, 1)[:, None]; Pn[moved] = P[moved] + f_ * (Pn[moved] - P[moved])
    # smooth the move over the welded surface so neighbours move alike: no crease folds to a few mm in the new bind
    Fi = g.acc(j, binb, p["indices"]).reshape(-1, 3).astype(np.int64)
    wid_ = np.unique(np.round(P / 1e-5).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); nw = wid_.max() + 1
    ea = np.concatenate([wid_[Fi[:, 0]], wid_[Fi[:, 1]], wid_[Fi[:, 2]]]); eb = np.concatenate([wid_[Fi[:, 1]], wid_[Fi[:, 2]], wid_[Fi[:, 0]]])
    D = np.zeros((nw, 3)); cnt = np.zeros(nw); np.add.at(D, wid_, Pn - P); np.add.at(cnt, wid_, 1); D /= np.maximum(cnt, 1)[:, None]
    mv = np.zeros(nw, bool); mv[wid_[moved]] = True
    for _ in range(a.smooth):
        S_ = np.zeros((nw, 3)); c_ = np.zeros(nw); np.add.at(S_, ea, D[eb]); np.add.at(S_, eb, D[ea]); np.add.at(c_, ea, 1); np.add.at(c_, eb, 1)
        D = np.where(mv[:, None], 0.5 * D + 0.5 * S_ / np.maximum(c_, 1)[:, None], D)
    Pn = P + D[wid_]
    e_old = np.stack([np.linalg.norm(P[Fi[:, x]] - P[Fi[:, y]], axis=1) for x, y in ((0, 1), (1, 2), (2, 0))], 1)
    e_new = np.stack([np.linalg.norm(Pn[Fi[:, x]] - Pn[Fi[:, y]], axis=1) for x, y in ((0, 1), (1, 2), (2, 0))], 1)
    # creases the idle drape folds shut (an edge under half its old length) are opened back toward half their length,
    # else the tear check reads the unchanged posed edge as a 3x stretch of the new, shorter bind edge
    mvv = np.zeros(len(P), bool); mvv[moved] = True; E3 = np.concatenate([Fi[:, [0, 1]], Fi[:, [1, 2]], Fi[:, [2, 0]]])
    L0 = np.linalg.norm(P[E3[:, 0]] - P[E3[:, 1]], axis=1)
    for _ in range(a.relax):
        d = Pn[E3[:, 1]] - Pn[E3[:, 0]]; L = np.linalg.norm(d, axis=1); short = (L < 0.5 * L0) & (L0 > 0.01)
        if not short.any(): break
        push = np.where(short, (0.5 * L0 - L) / np.maximum(L, 1e-6) * 0.5, 0)[:, None] * d
        dP = np.zeros_like(Pn); np.add.at(dP, E3[:, 1], push); np.add.at(dP, E3[:, 0], -push)
        Pn = np.where(mvv[:, None], Pn + 0.5 * dP, Pn)
        Dw = np.stack([np.bincount(wid_, (Pn - P)[:, c], minlength=nw) for c in range(3)], 1) / np.maximum(np.bincount(wid_, minlength=nw), 1)[:, None]
        Pn = P + Dw[wid_]   # welded copies (UV seams) move together
    # triangles the rebuild turns over (the idle drape folds a panel onto itself) show their back from behind: pull
    # their vertices' move back toward the old bind until none is flipped
    def tnorm(Y):
        n = np.cross(Y[Fi[:, 1]] - Y[Fi[:, 0]], Y[Fi[:, 2]] - Y[Fi[:, 0]]); return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    n0 = tnorm(P); sc = np.ones(nw)
    for it in range(a.unflip):
        fl = np.einsum("ij,ij->i", tnorm(Pn), n0) < 0.2
        if not fl.any(): break
        hitw = np.unique(wid_[Fi[fl].ravel()]); sc[hitw] *= 0.75
        Dw = np.stack([np.bincount(wid_, (Pn - P)[:, c], minlength=nw) for c in range(3)], 1) / np.maximum(np.bincount(wid_, minlength=nw), 1)[:, None]
        Dw[hitw] *= 0.75; Pn = P + Dw[wid_]
    print("[robe-w] turned-over triangles left: %d (after %d rounds)" % ((np.einsum("ij,ij->i", tnorm(Pn), n0) < 0).sum(), it + 1))
    e_new = np.stack([np.linalg.norm(Pn[Fi[:, x]] - Pn[Fi[:, y]], axis=1) for x, y in ((0, 1), (1, 2), (2, 0))], 1)
    print("[robe-w] edges folded under 40%% of their length: %d" % ((e_new < 0.4 * e_old) & (e_old > 0.01)).sum())
    print("[robe-w] rebuilt the bind shape of %d robe vertices from %s: mean move %.1f cm, max %.1f cm" % (len(moved), os.path.basename(a.ref), np.linalg.norm(Pn[moved] - P[moved], axis=1).mean() * 100, np.linalg.norm(Pn[moved] - P[moved], axis=1).max() * 100))
    newP = Pn; newN = None
    if N is not None:
        n_ = np.einsum("vjk,vk->vj", S_old[:, :3, :3], N[moved]); n_ = np.einsum("vjk,vk->vj", Si[:, :3, :3], n_)
        newN = N.copy(); newN[moved] = n_ / np.maximum(np.linalg.norm(n_, axis=1, keepdims=True), 1e-9)
    P0, P = P, Pn
else: P0 = P
def add(arr, ct, typ):
    global binb
    dt = {5126: np.float32, 5123: np.uint16}[ct]; data = np.ascontiguousarray(arr, dtype=dt).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data; j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": 34962})
    j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": len(arr), "type": typ}); return len(j["accessors"]) - 1
# the fused drape webs: thin sheets running from each forearm's underside down to the robe hem (outside the robe's reach,
# between the hem and the sleeve). Whatever their weights, a lifted arm stretches them into a strip: their triangles are
# dropped (their vertices stay, unreferenced: count, order and UVs unchanged).
if a.cut:
    c0, c1, cx = (float(v) for v in a.cut.split(","))
    F = g.acc(j, binb, p["indices"]).reshape(-1, 3).astype(np.int64); Q = P0[F]   # the webs are found in the old bind
    inz = (Q[:, :, 1] > c0) & (Q[:, :, 1] < c1) & (np.abs(Q[:, :, 0]) > cx)
    web = inz.any(1) & (Q[:, :, 1] < c1 + 0.03).all(1)   # any corner in the web zone, none up in the sleeve proper
    fa = np.linalg.norm(np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]), axis=1) / 2
    print("[robe-w] dropped %d web triangles (%.0f cm2): right %d, left %d" % (web.sum(), fa[web].sum() * 1e4, (web & (Q[:, :, 0].mean(1) < 0)).sum(), (web & (Q[:, :, 0].mean(1) > 0)).sum()))
    F2 = F[~web]
    # cap the openings the cut leaves (sleeve underside, robe side) with existing vertices: ear-clip each new boundary loop
    wid = np.unique(np.round(P / 1e-5).astype(np.int64), axis=0, return_inverse=True)[1].ravel()
    def bedges(FF):
        from collections import Counter
        c = Counter(tuple(sorted((wid[t[i]], wid[t[(i + 1) % 3]]))) for t in FF for i in range(3))
        return {(wid[t[i]], wid[t[(i + 1) % 3]]): (t[i], t[(i + 1) % 3]) for t in FF for i in range(3) if c[tuple(sorted((wid[t[i]], wid[t[(i + 1) % 3]])))] == 1}
    old = set(tuple(sorted(k)) for k in bedges(F)); be = {k: v for k, v in bedges(F2).items() if tuple(sorted(k)) not in old}
    nxt = {}; vid = {}
    for (wa, wb), (va, vb) in be.items(): nxt[wb] = wa; vid[wa] = va; vid[wb] = vb   # walk against the edge: the cap faces out
    caps = []; seen = set(); loops = 0
    for w0 in list(nxt):
        if w0 in seen: continue
        loop = [w0]; seen.add(w0); w = nxt[w0]
        while w != w0 and w in nxt and w not in seen and len(loop) < 5000: loop.append(w); seen.add(w); w = nxt[w]
        if w != w0 or len(loop) < 3: continue
        loops += 1; L = list(loop); Xl = P[[vid[x] for x in L]]; c = Xl.mean(0)
        u, sv, vt = np.linalg.svd(Xl - c); Q2 = (Xl - c) @ vt[:2].T
        area2 = sum(Q2[i, 0] * Q2[(i + 1) % len(Q2), 1] - Q2[(i + 1) % len(Q2), 0] * Q2[i, 1] for i in range(len(Q2)))
        idx = list(range(len(L))); sgn = 1 if area2 > 0 else -1; guard = 0
        while len(idx) > 3 and guard < 20000:
            guard += 1; n_ = len(idx); best = None
            for k in range(n_):
                i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % n_]; a_, b_, c_ = Q2[i0], Q2[i1], Q2[i2]
                cr = sgn * ((b_[0] - a_[0]) * (c_[1] - a_[1]) - (b_[1] - a_[1]) * (c_[0] - a_[0]))
                if cr <= 1e-12: continue
                ok = True
                for m in idx:
                    if m in (i0, i1, i2): continue
                    p_ = Q2[m]; d1 = (b_[0]-a_[0])*(p_[1]-a_[1])-(b_[1]-a_[1])*(p_[0]-a_[0]); d2 = (c_[0]-b_[0])*(p_[1]-b_[1])-(c_[1]-b_[1])*(p_[0]-b_[0]); d3 = (a_[0]-c_[0])*(p_[1]-c_[1])-(a_[1]-c_[1])*(p_[0]-c_[0])
                    if sgn * d1 > 0 and sgn * d2 > 0 and sgn * d3 > 0: ok = False; break
                if ok: best = k; break
            if best is None: best = 0   # no clean ear (twisted loop): clip anyway
            k = best; caps.append((idx[k - 1], idx[k], idx[(k + 1) % len(idx)])); idx.pop(k)
        caps.append(tuple(idx))
        caps[-len(L) + 2:] = [(vid[L[x]], vid[L[y]], vid[L[z]]) for x, y, z in caps[-len(L) + 2:]]
    print("[robe-w] capped %d loops with %d triangles" % (loops, len(caps)))
    if caps:
        # the loop vertices sit on different UV islands (a cap through them smears trim and shadow across it): each cap
        # gets its own copies of its loop vertices, taken from the vertices the cut freed (count and order stay), all on
        # one plain robe texel
        UV = g.acc(j, binb, A["TEXCOORD_0"]).astype(float)
        if UV.max() > 1.5: UV /= 65535.0
        from PIL import Image
        alb = os.path.splitext(a.glb)[0] + "_albedo.jpg"; im = np.asarray(Image.open(alb).convert("RGB")).astype(float)
        cand = np.nonzero((np.abs(P0[:, 0]) < 0.15) & (P0[:, 1] > 0.8) & (P0[:, 1] < 0.9) & (P0[:, 2] < -0.1))[0]
        col = im[np.clip((UV[cand, 1] * im.shape[0]).astype(int), 0, im.shape[0] - 1), np.clip((UV[cand, 0] * im.shape[1]).astype(int), 0, im.shape[1] - 1)]
        pick = cand[np.argmin(np.linalg.norm(col - np.median(col, 0), axis=1))]; capuv = UV[pick].copy()
        free = sorted(set(F[web].ravel().tolist()) - set(F2.ravel().tolist()))
        used = sorted(set(v for t in caps for v in t))
        assert len(free) >= len(used), (len(free), len(used))
        dmap = dict(zip(used, free[:len(used)]))
        for s_, d_ in dmap.items():
            P[d_] = P[s_]; J2[d_] = J2[s_]; W2[d_] = W2[s_]; UV[d_] = capuv
            if a.ref and newN is not None: newN[d_] = newN[s_]
            if a.ref: newP[d_] = newP[s_]
        caps = [tuple(dmap[v] for v in t) for t in caps]
        print("[robe-w] cap vertices: %d copies on robe texel uv %s (from %d freed)" % (len(used), capuv.round(3).tolist(), len(free)))
        F2 = np.vstack([F2, np.array(caps, dtype=np.int64)])
    data = np.ascontiguousarray(F2.ravel(), dtype=np.uint32).tobytes()
    while len(binb) % 4: binb.append(0)
    off = len(binb); binb += data; j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(data), "target": 34963})
    j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5125, "count": F2.size, "type": "SCALAR"}); p["indices"] = len(j["accessors"]) - 1
    if caps: A["TEXCOORD_0"] = add(UV, 5126, "VEC2")
    if caps and not a.ref:
        A["POSITION"] = add(P, 5126, "VEC3"); j["accessors"][A["POSITION"]].update(min=P.min(0).tolist(), max=P.max(0).tolist())
        if "NORMAL" in A:
            N0 = g.acc(j, binb, A["NORMAL"]).astype(float); N0 = N0 / np.maximum(np.linalg.norm(N0, axis=1, keepdims=True), 1e-9)
            for s_, d_ in dmap.items(): N0[d_] = N0[s_]
            A["NORMAL"] = add(N0, 5126, "VEC3")
A["JOINTS_0"] = add(J2, 5123, "VEC4"); A["WEIGHTS_0"] = add(W2, 5126, "VEC4")
if a.ref:
    A["POSITION"] = add(newP, 5126, "VEC3"); j["accessors"][A["POSITION"]].update(min=newP.min(0).tolist(), max=newP.max(0).tolist())
    if newN is not None: A["NORMAL"] = add(newN, 5126, "VEC3")
j["buffers"][0]["byteLength"] = len(binb); g.save(a.out, j, binb); print("[robe-w] wrote", a.out)
