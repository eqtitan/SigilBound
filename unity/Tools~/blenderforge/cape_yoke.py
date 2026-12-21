"""cape_yoke.py - hang a sheet cape (cape_sheet.py) from the hero's own cape cord, and close the sheet's open edges.

    python cape_yoke.py SRC.glb DST.glb --cord X,Y,Z [--nu 57] [--rows 7] [--half 0.262]

cape_sheet hangs the sheet from a straight line behind the pauldrons (the clasp mount). A hero whose model carries a real cord or
rope with clasps (Stormbearer) then shows a gap between the cord and the cloth (build 50747393368). This adds a yoke: rows of cloth
from the cord's middle line, clasp to clasp, down over the shoulders into the sheet's own top row, weighted from the cord's bones to
the sheet's. It is kept clear of the armour. The two faces are then joined all round (top, sides, hem), so the cape is a closed
solid (SBTEAR holes: a rebuilt model's line allows none). Vertices no triangle uses (the dropped kit cape's) are removed.
--cord is any point near the cord: the nearest separate piece of the mesh is the cord. Run after cape_blend, before cape_patch.
"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402
from cape_sheet import HALF_THICK  # noqa: E402


def remap_shapes(j, binb, m):
    """Point the sparse face shapes at the renumbered vertices: m[old] = new, -1 for a dropped vertex (its row goes too)."""
    done, moved = set(), 0
    for me in j["meshes"]:
        for pr in me["primitives"]:
            for ai in [x for t in pr.get("targets", []) for x in t.values()]:
                sp = j["accessors"][ai].get("sparse")
                if sp is None or ai in done: continue
                done.add(ai); n = sp["count"]; si, sv = sp["indices"], sp["values"]; dt = np.dtype(G.CT[si["componentType"]]); vb = np.dtype(G.CT[j["accessors"][ai]["componentType"]]).itemsize * 3
                a = j["bufferViews"][si["bufferView"]].get("byteOffset", 0) + si.get("byteOffset", 0); b = j["bufferViews"][sv["bufferView"]].get("byteOffset", 0) + sv.get("byteOffset", 0)
                if (si["bufferView"], a) in done: raise SystemExit("two face shapes share one index list")
                done.add((si["bufferView"], a))
                old = np.frombuffer(bytes(binb[a:a + dt.itemsize * n]), dt).astype(int); rows = np.frombuffer(bytes(binb[b:b + vb * n]), np.uint8).reshape(n, vb); new = m[old]; k = new >= 0
                x, y = new[k].astype(dt).tobytes(), rows[k].tobytes(); binb[a:a + len(x)] = x; binb[b:b + len(y)] = y; sp["count"] = int(k.sum()); moved += int((new[k] != old[k]).sum())
    return moved


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--cord", required=True)
    ap.add_argument("--nu", type=int, default=57); ap.add_argument("--rows", type=int, default=7)
    ap.add_argument("--half", type=float, default=0.262); ap.add_argument("--air", type=float, default=0.008)
    ap.add_argument("--drape", type=float, default=0.05); ap.add_argument("--fade", type=float, default=0.42); ap.add_argument("--spread", type=float, default=1.12)
    a = ap.parse_args(); nu, R = a.nu, a.rows
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F
    comp = G.components(F, G.weld(V))
    isc = np.array([n.startswith("sb_2") for n in h.jnames]); chain = (W * isc[J]).sum(1) > 0.5
    first = int(np.nonzero(chain)[0].min()) // 1
    # cape_sheet appends the outer layer (nt rows of nu), then the inner one, as the last vertices
    capef = chain[F].any(1); lo = int(F[np.isin(comp, np.unique(comp[capef]))].min()); n = len(V) - lo
    assert n % (2 * nu) == 0 and lo <= first, "the cape is not cape_sheet's two layers of nu columns"
    nt = n // (2 * nu); O = lo + np.arange(nt * nu).reshape(nt, nu); I = O + nt * nu
    used = np.unique(F); pc = {c: np.unique(F[comp == c]) for c in np.unique(comp)}
    q = np.array([float(x) for x in a.cord.split(",")])
    body = {c: v for c, v in pc.items() if v.max() < lo}
    cord = min(body, key=lambda c: np.linalg.norm(V[body[c]] - q, axis=1).min() + (1 if len(body[c]) > 3000 else 0)); cv = body[cord]
    print(f"cord: {len(cv)} vertices {V[cv].min(0).round(3)}..{V[cv].max(0).round(3)}")
    V, N = V.copy(), N.copy(); M = (V[O[0]] + V[I[0]]) / 2; back = -1.0 if M[:, 2].mean() < 0 else 1.0
    # the cord's middle line at each column, and its nearest vertex's weights
    top = np.zeros((nu, 3)); near = np.zeros(nu, int)
    for c, x in enumerate(np.linspace(-1, 1, nu) * np.sign(M[-1, 0] - M[0, 0]) * a.half):
        w = np.exp(-((V[cv, 0] - x) / 0.012) ** 2) + 1e-12; top[c] = (V[cv] * w[:, None]).sum(0) / w.sum(); near[c] = cv[np.linalg.norm(V[cv] - top[c], axis=1).argmin()]
    for _ in range(3): top[1:-1] = (top[:-2] + 2 * top[1:-1] + top[2:]) / 4
    # the sheet's top line is straight and wider than the cord, so its corners stood up as points: ease them down and in to follow
    # the cord's curve (a.drape under it), fading out over a.fade down the sheet
    mid = (V[O] + V[I]) / 2; f = np.clip(1 - (mid[0, :, 1] - mid[:, :, 1]) / a.fade, 0, 1); f = f * f * (3 - 2 * f)
    dy = np.maximum(0, mid[0, :, 1] - (top[:, 1] - a.drape)); dx = top[:, 0] * a.spread - mid[0, :, 0]; dx = np.where(np.abs(mid[0, :, 0]) > np.abs(top[:, 0] * a.spread), dx, 0)
    for _ in range(3): dy[1:-1] = (dy[:-2] + 2 * dy[1:-1] + dy[2:]) / 4
    def gn(X): n_ = np.cross(np.gradient(X, axis=0), np.gradient(X, axis=1)); return n_ / np.maximum(np.linalg.norm(n_, axis=-1, keepdims=True), 1e-9)
    new = mid.copy(); new[..., 1] -= dy * f; new[..., 0] += dx * f; g0, g1 = gn(mid), gn(new); sg = np.sign((g0 * N[O]).sum(-1, keepdims=True))
    for L_, k in ((O, 1), (I, -1)):
        V[L_] += new - mid; q_ = N[L_] + (g1 - g0) * sg * k; N[L_] = q_ / np.linalg.norm(q_, axis=-1, keepdims=True)
    print(f"corners eased down up to {dy.max() * 100:.1f} cm and in up to {np.abs(dx).max() * 100:.1f} cm; rows still fall: {bool((np.diff(new[..., 1], axis=0) < 0).all())}")
    M = new[0]; M1 = new[1]
    # armour under it: points on every other triangle (not the head's hair, the cord or the clasps)
    head = (W * np.array([n_ in ("Head", "neck_01") for n_ in h.jnames])[J]).sum(1) > 0.3
    bf = np.array([len(pc[c]) > 400 and c != cord and pc[c].max() < lo for c in comp]) & ~head[F].any(1)
    T = V[F[bf]]; T = T[(T[:, :, 1].max(1) > 1.2)]; g = [(p, s, 1 - p - s) for p in np.linspace(0, 1, 5) for s in np.linspace(0, 1, 5) if p + s <= 1.001]
    S = np.concatenate([T[:, 0] * p + T[:, 1] * s + T[:, 2] * t for p, s, t in g])
    d = np.linalg.norm(M - top, axis=1)[:, None]; m0 = np.array([0, -0.35, back]) / np.hypot(0.35, 1) * d
    t1 = M1 - M; m1 = t1 / np.linalg.norm(t1, axis=1, keepdims=True) * d
    P = np.zeros((R + 1, nu, 3))
    for r in range(R + 1):
        t = r / R; P[r] = (2 * t**3 - 3 * t**2 + 1) * top + (t**3 - 2 * t**2 + t) * m0 + (-2 * t**3 + 3 * t**2) * M + (t**3 - t**2) * m1
    lift = np.zeros((R + 1, nu))
    for r in range(1, R):
        for c in range(nu):
            k = np.hypot(S[:, 0] - P[r, c, 0], S[:, 1] - P[r, c, 1]) < 0.014
            if k.any(): lift[r, c] = max(0, (S[k, 2] * back).max() + a.air - P[r, c, 2] * back)
    raw = lift.max()
    for _ in range(4):   # smooth the push so the cloth has no bumps, never less than needed
        s = lift.copy(); s[1:-1, 1:-1] = (lift[:-2, 1:-1] + lift[2:, 1:-1] + lift[1:-1, :-2] + lift[1:-1, 2:] + 2 * lift[1:-1, 1:-1]) / 6; s[0] = s[-1] = 0; lift = np.maximum(s, lift)
    P[..., 2] += lift * back
    full = np.concatenate([P, M1[None]]); du = np.gradient(full, axis=1); dv = np.gradient(full, axis=0); nn = np.cross(dv, du); nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
    if (nn[:R] * N[O[0]]).sum(-1).mean() < 0: nn = -nn
    t = (np.arange(R) / R)[:, None, None]; ny = nn[:R] * (1 - t**3) + N[O[0]] * t**3; ny /= np.linalg.norm(ny, axis=-1, keepdims=True)
    P = P[:R]; yo, yi = P + ny * HALF_THICK, P - ny * HALF_THICK
    YJ, YW = np.zeros((R, nu, 4), int), np.zeros((R, nu, 4))
    for r in range(R):
        s = r / R; s = s * s * (3 - 2 * s)
        for c in range(nu):
            acc = {}
            for v, k in ((near[c], 1 - s), (O[0, c], s)):
                for b, w in zip(J[v], W[v]): acc[b] = acc.get(b, 0) + w * k
            it = sorted(acc.items(), key=lambda x: -x[1])[:4]; tot = sum(w for _, w in it)
            for i, (b, w) in enumerate(it): YJ[r, c, i] = b; YW[r, c, i] = w / tot
    n0 = len(V); Yo = n0 + np.arange(R * nu).reshape(R, nu); Yi = Yo + R * nu
    uvo, uvi = np.repeat(UV[O[0]][None], R, 0), np.repeat(UV[I[0]][None], R, 0)
    V2 = np.concatenate([V, yo.reshape(-1, 3), yi.reshape(-1, 3)]); N2 = np.concatenate([N, ny.reshape(-1, 3), -ny.reshape(-1, 3)])
    UV2 = np.concatenate([UV, uvo.reshape(-1, 2), uvi.reshape(-1, 2)]); J2 = np.concatenate([J, YJ.reshape(-1, 4), YJ.reshape(-1, 4)]); W2 = np.concatenate([W, YW.reshape(-1, 4), YW.reshape(-1, 4)])
    def grid(A, sign):
        a0, a1, b0, b1 = A[:-1, :-1].ravel(), A[:-1, 1:].ravel(), A[1:, :-1].ravel(), A[1:, 1:].ravel()
        f = np.concatenate([np.stack([a0, a1, b1], 1), np.stack([a0, b1, b0], 1)])
        e = np.cross(V2[f[:, 1]] - V2[f[:, 0]], V2[f[:, 2]] - V2[f[:, 0]]); return f if (e * N2[f[:, 0]]).sum(1).mean() > 0 else f[:, [0, 2, 1]]
    AO, AI = np.concatenate([Yo, O]), np.concatenate([Yi, I])
    fo, fi = grid(np.concatenate([Yo, O[:1]]), 1), grid(np.concatenate([Yi, I[:1]]), 1)
    # the rim: outer border loop to inner border loop, wound against the outer face's own border edges so the solid is closed
    loop = np.r_[np.arange(nu), nu + np.arange(0)]; H = AO.shape[0]
    idx = [(0, c) for c in range(nu)] + [(r, nu - 1) for r in range(1, H)] + [(H - 1, c) for c in range(nu - 2, -1, -1)] + [(r, 0) for r in range(H - 2, 0, -1)]
    outer_f = np.concatenate([fo, F[(F >= O.min()).all(1) & (F <= O.max()).all(1)]]); edges = {(int(x), int(y)) for t_ in outer_f for x, y in ((t_[0], t_[1]), (t_[1], t_[2]), (t_[2], t_[0]))}
    rim = []
    for k in range(len(idx)):
        p, r_ = idx[k], idx[(k + 1) % len(idx)]; oa, ob, ia, ib = int(AO[p]), int(AO[r_]), int(AI[p]), int(AI[r_])
        if (oa, ob) in edges: rim += [(ob, oa, ia), (ob, ia, ib)]
        else: assert (ob, oa) in edges; rim += [(oa, ob, ib), (oa, ib, ia)]
    F2 = np.concatenate([F, fo, fi, np.array(rim)])
    keep = np.unique(F2); m = -np.ones(len(V2), int); m[keep] = np.arange(len(keep)); F2 = m[F2]; V2, N2, UV2, J2, W2 = (x[keep] for x in (V2, N2, UV2, J2, W2))
    print("cape_yoke: face shape rows renumbered:", remap_shapes(j, binb, m))   # or his jaw pulls the wrong strands of beard (Ulfgar, L460)
    # closed check on the cape alone: every edge used once each way
    cf = F2[(F2 >= m[O.min()]).all(1)]; e = np.concatenate([cf[:, [0, 1]], cf[:, [1, 2]], cf[:, [2, 0]]]); es = {tuple(x) for x in e.tolist()}
    openn = sum((y, x) not in es for x, y in es)
    mi = next(i for i, n_ in enumerate(j["nodes"]) if "mesh" in n_ and "skin" in n_); pr = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = pr["attributes"]
    def put(arr, ct, typ, norm=False):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}); binb.extend(arr.tobytes())
        ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": len(arr), "type": typ}
        if norm: ac["normalized"] = True
        if typ == "VEC3" and ct == 5126: ac["min"] = [float(x) for x in arr.min(0)]; ac["max"] = [float(x) for x in arr.max(0)]
        j["accessors"].append(ac); return len(j["accessors"]) - 1
    N2 = N2 / np.maximum(np.linalg.norm(N2, axis=1, keepdims=True), 1e-9)
    new = {"POSITION": put(V2.astype(np.float32), 5126, "VEC3"), "NORMAL": put(np.round(N2 * 32767).astype(np.int16), 5122, "VEC3", True),
           "TEXCOORD_0": put(np.round(np.clip(UV2, 0, 1) * 65535).astype(np.uint16), 5123, "VEC2", True), "JOINTS_0": put(J2.astype(np.uint8), 5121, "VEC4"), "WEIGHTS_0": put(W2.astype(np.float32), 5126, "VEC4")}
    at.clear(); at.update(new); big = F2.max() >= 65535; pr["indices"] = put(F2.reshape(-1).astype(np.uint32 if big else np.uint16), 5125 if big else 5123, "SCALAR")
    for t in pr.get("targets", []):   # sparse face shapes: more vertices only need a longer count
        for ai in t.values():
            if "sparse" in j["accessors"][ai] and "bufferView" not in j["accessors"][ai]: j["accessors"][ai]["count"] = len(V2)
    binb = G.drop_unused(j, binb); G.save(a.dst, j, binb)
    print(f"cape_yoke: {R} rows from the cord to the sheet's top row, pushed up to {raw * 100:.1f} cm off the armour; {len(rim)} rim triangles; open edges left {openn}; "
          f"{len(V2)} vertices ({len(V) - len(used)} unused dropped), {len(F2)} triangles")


if __name__ == "__main__":
    main()
