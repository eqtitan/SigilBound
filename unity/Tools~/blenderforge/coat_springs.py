"""coat_springs.py - Ambrose's greatcoat below the belt as cloth: a C-shaped sheet on Skirt-kind chains instead of leg weights.

    python coat_springs.py SRC.glb DST.glb [--chains 8] [--bones 3]

Gear physics, 2026-12-21. The coat was skinned to the thighs and calves, so each half swung with its leg like a trouser and the open
front stood off him as a plank. Under the belt it is a clean double-walled shell 2-3 cm outside the trousers, so distance from the leg
centre tells them apart. sb_0..K-1 run round him from the left front edge over the back to the right one, under the pelvis; the back
slit has no chain of its own, so both its sides move together. Triangles that joined lining and trousers near the hem are cut and both
holes closed. Vertices are only appended: the face shapes' sparse indices stay valid. Run `node repack-glb.mjs` after it."""
import sys, os, argparse, collections, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402

TOP, LOW, HEM_MIN = 0.93, 0.80, 0.33      # cloth share 0 at TOP, 1 at LOW and below (m)
AX, AZ, CZ = 0.12, 0.04, 0.02             # leg centre (x, z); centre the angles are taken round
smooth = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--chains", type=int, default=8); ap.add_argument("--bones", type=int, default=3)
    a = ap.parse_args(); h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    if any(n.get("name", "").startswith("sb_0_") for n in j["nodes"]): sys.exit("already has a skirt")
    _, Gl = h.skin(); V, F = h.V, h.F; comp = G.components(F, G.weld(V)); body = np.zeros(len(V), bool); body[F[comp == np.bincount(comp).argmax()].ravel()] = True
    J, W = h.J.copy(), h.W.copy().astype(float); jn = list(h.jnames); pel = jn.index("pelvis")
    arm = np.array([any(k in n for k in ("clavicle", "upperarm", "lowerarm", "hand", "index", "middle", "ring", "pinky", "thumb")) for n in jn])
    onarm = (W * arm[J]).sum(1) > 0.05
    d = np.hypot(np.abs(V[:, 0]) - AX, V[:, 2] - AZ); phi = np.degrees(np.arctan2(V[:, 0], V[:, 2] - CZ)) % 360; rad = np.hypot(V[:, 0], V[:, 2] - CZ)
    front = np.minimum(phi, 360 - phi)
    coat = body & ~onarm & (V[:, 1] < 0.95) & (V[:, 1] > HEM_MIN) & (d > 0.172) & (front > np.where(V[:, 1] < 0.79, 14, 24)) & ((front > 46) | (rad > np.where(V[:, 1] < 0.79, 0.26, 0.29)))   # up at the belt its loose ends come closer
    # leg weights off every coat vertex, and off the hips above it (they pulled the coat's waist with the legs)
    legj = np.array([n.startswith(("thigh", "calf", "foot", "ball")) for n in jn]); hip = coat | (body & ~onarm & (V[:, 1] >= 0.95) & (V[:, 1] < 1.2))
    dense = np.zeros((len(V), len(jn))); np.add.at(dense, (np.repeat(np.arange(len(V)), 4), J.ravel()), W.ravel())
    dense[hip, pel] += dense[np.ix_(hip, legj)].sum(1); dense[np.ix_(hip, legj)] = 0
    # cut lining from trousers
    m = coat[F]; low = V[F][:, :, 1].max(1) < 0.80; web = m.any(1) & ~m.all(1) & low & body[F].all(1); K = F[~web]
    w = G.weld(V); E = collections.Counter(); O = {}
    for f in K:
        for x, y in ((0, 1), (1, 2), (2, 0)): E[tuple(sorted((w[f[x]], w[f[y]])))] += 1; O[(w[f[x]], w[f[y]])] = (f[x], f[y])
    webv = set(w[F[web]].ravel()); nxt = {k[0]: (k[1], v) for k, v in O.items() if E[tuple(sorted(k))] == 1 and k[0] in webv and k[1] in webv}
    addV, addN, addU, addD, addF, addC = [], [], [], [], [], []; loops = 0
    while nxt:
        s = c = next(iter(nxt)); ed = []
        while c in nxt: c2, v = nxt.pop(c); ed.append(v); c = c2
        if len(ed) < 2: continue
        ids = [e[0] for e in ed]; q = len(V) + len(addV); loops += 1
        addV.append(V[ids].mean(0)); addN.append(h.N[ids].mean(0)); addU.append(h.UV[ids[0]]); addD.append(dense[ids].mean(0)); addC.append(coat[ids].mean() > 0.5)
        addF += [(y, x, q) for x, y in ed]
    if addV:
        V = np.vstack([V, addV]); dense = np.vstack([dense, addD]); coat = np.r_[coat, addC]; K = np.vstack([K, addF])
    N = np.vstack([h.N] + ([addN] if addV else [])); UV = np.vstack([h.UV] + ([addU] if addV else []))
    phi = np.degrees(np.arctan2(V[:, 0], V[:, 2] - CZ)) % 360; rad = np.hypot(V[:, 0], V[:, 2] - CZ)
    c = coat & (V[:, 1] < LOW); p0, p1 = np.percentile(phi[c], [1, 99]); hem = np.percentile(V[c, 1], 1); nb = a.bones; ys = np.linspace(TOP - 0.05, hem, nb + 1)
    ph = np.linspace(p0, p1, a.chains); joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM); hand = h.names.index("pelvis"); Gh = Gl[hand]
    sc = np.linalg.norm(Gh[:3, :3], axis=0); q = G.mat_rot(np.r_[np.c_[(Gh[:3, :3] / sc).T, np.zeros(3)], [[0, 0, 0, 1]]]); first = {}
    for k, p in enumerate(ph):
        near = coat & (V[:, 1] < TOP) & (np.abs((phi - p + 180) % 360 - 180) < 14); fit = np.polyfit(V[near, 1], rad[near], 1)   # a straight line down the shell
        P = [np.array([np.polyval(fit, y) * np.sin(np.radians(p)), y, CZ + np.polyval(fit, y) * np.cos(np.radians(p))]) for y in ys]
        prev = None
        for i in range(nb + 1):
            n = {"name": f"sb_{k}_{i}"}
            if i == 0: n["translation"] = [float(x) for x in (np.linalg.inv(Gh) @ np.r_[P[0], 1])[:3]]; n["rotation"] = [float(x) for x in q]
            else: n["translation"] = [float(x) for x in P[i] - P[i - 1]]
            j["nodes"].append(n); ix = len(j["nodes"]) - 1; (j["nodes"][hand] if i == 0 else j["nodes"][prev]).setdefault("children", []).append(ix); prev = ix
            if i < nb: first[(k, i)] = len(joints); joints.append(ix); M = np.eye(4); M[:3, 3] = P[i]; ibm.append(np.linalg.inv(M))
    D = np.zeros((len(V), len(joints))); D[:, :dense.shape[1]] = dense; bl = ys[0] - ys[1]
    for v in np.where(coat)[0]:
        s = 1 - smooth(LOW, TOP, V[v, 1])
        if s <= 0: continue
        t = np.clip((phi[v] - p0) / (p1 - p0), 0, 1) * (a.chains - 1); k = min(int(t), a.chains - 2); u = t - k
        b = np.clip((ys[0] - V[v, 1]) / bl - 0.5, 0, nb - 1); i = min(int(b), nb - 2); e = b - i; D[v] *= 1 - s
        for kk, x in ((k, 1 - u), (k + 1, u)):
            for ii, z in ((i, 1 - e), (i + 1, e)): D[v, first[(kk, ii)]] += s * x * z
    o = np.argsort(-D, 1)[:, :4]; Wn = np.take_along_axis(D, o, 1); Wn /= Wn.sum(1, keepdims=True); o[Wn == 0] = 0
    if len(joints) > 255 or len(V) > 65535: sys.exit("over the 8-bit joint or 16-bit vertex limit")
    prim = next(m_ for m_ in j["meshes"] if "JOINTS_0" in m_["primitives"][0]["attributes"])["primitives"][0]
    for t in prim.get("targets", []):
        for ai in t.values():
            if "bufferView" in j["accessors"][ai]: sys.exit("a face shape is not sparse")
            j["accessors"][ai]["count"] = len(V)

    def add(arr, ct, typ, target=None, norm=False, mm=False, stride=0):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        bv = {"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}
        if target: bv["target"] = target
        if stride: bv["byteStride"] = stride
        j["bufferViews"].append(bv); binb.extend(arr.tobytes()); ac = {"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": int(arr.size if typ == "SCALAR" else len(arr)), "type": typ}
        if norm: ac["normalized"] = True
        if mm: ac["min"], ac["max"] = [float(x) for x in arr.min(0)], [float(x) for x in arr.max(0)]
        j["accessors"].append(ac); return len(j["accessors"]) - 1
    N16 = np.zeros((len(V), 4), np.int16); N16[:, :3] = np.round(N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9) * 32767); at = prim["attributes"]
    at["POSITION"] = add(V.astype(np.float32), 5126, "VEC3", 34962, mm=True); at["JOINTS_0"] = add(o.astype(np.uint8), 5121, "VEC4", 34962)
    at["WEIGHTS_0"] = add(Wn.astype(np.float32), 5126, "VEC4", 34962); at["NORMAL"] = add(N16, 5122, "VEC3", 34962, norm=True, stride=8)
    at["TEXCOORD_0"] = add(np.round(np.clip(UV, 0, 1) * 65535).astype(np.uint16), 5123, "VEC2", 34962, norm=True); prim["indices"] = add(K.astype(np.uint16).ravel(), 5123, "SCALAR", 34963)
    j["skins"][0]["joints"] = joints; j["skins"][0]["inverseBindMatrices"] = add(np.array(ibm).transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    j["buffers"][0]["byteLength"] = len(binb); G.save(a.dst, j, binb)
    print(f"coat: {coat.sum()} verts, angles {p0:.0f}-{p1:.0f}, hem {hem:.2f}, {a.chains} x {nb} bones; cut {web.sum()} tris, closed {loops} holes with {len(addF)}; total {len(K)} tris (was {len(F)}), {len(joints)} joints")


if __name__ == "__main__":
    main()
