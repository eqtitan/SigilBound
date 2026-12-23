"""ysolde_chain.py - Ysolde's whip chain: interlocking iron links on a Chain-kind spring chain from the RIGHT handle's ring.

    python ysolde_chain.py SRC.glb DST.glb FRAME.json [--bones 12] [--low 0.45] [--clear 0.14] [--gap 0.06]

Regen-a chain heroes, 2026-12-18 (concept A: a chain whip, a wooden handle in each hand, the chain hanging slack in one low
loop in front of her knees). SRC is the compressed hero (accessory_attach -> compress-hd) with both handles rigid on
hand_r / hand_l; FRAME.json is models/ysolde_chain_frame.mjs's pose of the hands and legs in the design frame (Idle_Loop u 0,
her Home idle, the stance closest to the concept).

The game's spring solver hangs a chain from ONE anchor; a chain held at both ends is not supported. So the chain hangs from
the right handle's ring only (sb_64_0 under hand_r) and its free end rests a few cm from the left handle's ring in the
design frame; it is not attached to the left hand. The whip moves are keyed afterwards by gear-physics.

1. finds each handle (a loose piece 100% on its hand bone) and its ring (the end that points out of the fist);
2. lays the loop in the design frame: right ring -> a low point in front of the knees (--low m above the floor, --clear m in
   front of the front knee) -> --gap m short of the left ring, as two cubic curves with a level tangent at the bottom;
3. carries it into the bind pose rigidly with the right hand (bind = hand_r bind @ hand_r pose^-1 @ design), so in the
   design frame the chain's animated rest IS the loop;
4. --bones spring bones sb_64_0..N-1 plus the tip sb_64_N along it (nodes rotation-free in the world, like hoop_chain.py);
5. builds oval links (every second one turned a quarter turn about the chain, pitch = the link's inner length so they
   interlock), each bound 100% to the bone whose span holds its centre, UVs on the ring's own iron texels.
Vertices are appended; the primitive gets new accessors (interleaved like compress-hd's: POSITION, JOINTS_0, WEIGHTS_0,
NORMAL int16, TEXCOORD_0 uint16), so run `node repack-glb.mjs` after it to drop the old ones. Pure numpy (glb_io)."""
import sys, os, json, argparse, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402

A_HALF, B_HALF, WIRE = 0.024, 0.014, 0.0055       # link centreline half-length / half-width, wire radius (m)
PITCH = 2 * (A_HALF - WIRE)                       # = the inner length: the next link's end wire sits in this one's end
SEG, SID = [int(x) for x in os.environ.get("SB_LINK", "8,4").split(",")]   # round the link, round the wire (8,4 = 64 triangles a link; 8,3 = 48)


def mat(a): return np.array(a, float).reshape(4, 4).T


def bezier(p0, p1, p2, p3, n=200):
    t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t ** 2 * p2 + t ** 3 * p3


def handle(h, comp, bone):
    bi = h.jnames.index(bone)
    best = None
    for c in np.unique(comp):
        vs = np.unique(h.F[comp == c].ravel())
        if len(vs) > 2000: continue
        w = (h.W[vs] * (h.J[vs] == bi)).sum(1)
        if (w > 0.999).all() and (best is None or len(vs) > len(best)): best = vs
    if best is None: sys.exit("no handle on " + bone)
    P = h.V[best]; c = P.mean(0); U = np.linalg.svd(P - c)[2]; ax = U[0]
    if ax[2] < 0: ax = -ax                          # the hand socket points the ring forward (+Z in the bind pose)
    s = (P - c) @ ax; top = s.max()
    ring = best[s > top - 0.022]
    return best, h.V[ring].mean(0), ax, ring


def link(centre, t, n):
    """Oval link: centreline ellipse (A_HALF along t, B_HALF along n x t), wire radius WIRE. Returns verts, normals, quads."""
    b = np.cross(t, n); b /= np.linalg.norm(b)
    V, N = [], []
    for i in range(SEG):
        th = 2 * math.pi * i / SEG
        cl = t * A_HALF * math.cos(th) + b * B_HALF * math.sin(th)
        out = t * math.cos(th) / A_HALF + b * math.sin(th) / B_HALF; out /= np.linalg.norm(out)
        for k in range(SID):
            ph = 2 * math.pi * k / SID + math.pi / SID
            nn = out * math.cos(ph) + n * math.sin(ph)
            V.append(centre + cl + nn * WIRE); N.append(nn)
    Q = [(i * SID + k, i * SID + (k + 1) % SID, ((i + 1) % SEG) * SID + (k + 1) % SID, ((i + 1) % SEG) * SID + k)
         for i in range(SEG) for k in range(SID)]
    return np.array(V), np.array(N), Q


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("frame")
    ap.add_argument("--bones", type=int, default=12); ap.add_argument("--low", type=float, default=0.45)
    ap.add_argument("--clear", type=float, default=0.14); ap.add_argument("--gap", type=float, default=0.06)
    ap.add_argument("--albedo", default="", help="the hero's albedo: link UVs only on the ring's grey iron texels (not the brass ferrule)")
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    if any(n.get("name", "").startswith("sb_64_") for n in j["nodes"]): sys.exit("already has sb_64")
    rest_skin, Gl = h.skin()
    if np.abs(rest_skin - h.V).max() > 1e-3: sys.exit("the rest pose is not the bind pose")
    comp = G.components(h.F, G.weld(h.V))
    hr, ring_r, ax_r, ringv = handle(h, comp, "hand_r")
    hl, ring_l, ax_l, _ = handle(h, comp, "hand_l")
    F = json.load(open(a.frame))["nodes"]
    pose = {k: mat(v["pose"]) for k, v in F.items()}; bind = {k: mat(v["bind"]) for k, v in F.items()}
    to_pose = lambda bone, p: (pose[bone] @ np.linalg.inv(bind[bone]) @ np.r_[p, 1])[:3]
    # design frame (GLB model space: +Y up, +Z her front, her right = -X)
    P0 = to_pose("hand_r", ring_r); RL = to_pose("hand_l", ring_l)
    knee_z = max(pose["calf_l"][2, 3], pose["calf_r"][2, 3]) + 0.06          # the front of the forward knee
    E = RL + (P0 - RL) * np.array([1, 0, 1]) / max(np.linalg.norm((P0 - RL) * np.array([1, 0, 1])), 1e-6) * a.gap - np.array([0, 0.03, 0])
    B = np.array([(P0[0] + E[0]) / 2, a.low, knee_z + a.clear])
    hdir = (E - P0) * np.array([1, 0, 1]); hdir /= np.linalg.norm(hdir)
    span = np.linalg.norm((E - P0) * np.array([1, 0, 1]))
    c1 = bezier(P0, P0 + np.array([0, -(P0[1] - B[1]) * 0.55, 0]) + np.array([0, 0, (B[2] - P0[2]) * 0.3]), B - hdir * span * 0.3, B)
    c2 = bezier(B, B + hdir * span * 0.3, E + np.array([0, -(E[1] - B[1]) * 0.55, 0]) + np.array([0, 0, (B[2] - E[2]) * 0.3]), E)
    C = np.vstack([c1, c2[1:]])
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; L = s[-1]
    at = lambda q: np.array([np.interp(q, s, C[:, i]) for i in range(3)])
    nlinks = int((L - A_HALF) // PITCH)
    Lc = A_HALF + (nlinks - 1) * PITCH + A_HALF                                 # the chain ends at the last link's far end
    print(f"chain: {L:.2f} m path, {nlinks} links ({Lc:.2f} m), ring_r {np.round(P0, 3)}, bottom {np.round(B, 3)}, end {np.round(E, 3)} (left ring {np.round(RL, 3)})")
    # into the bind pose, rigidly with the right hand
    back = bind["hand_r"] @ np.linalg.inv(pose["hand_r"])
    tob = lambda p: (back @ np.r_[p, 1])[:3]
    rot = back[:3, :3] / np.linalg.norm(back[:3, :3], axis=0)
    # bones
    nb = a.bones; bl = Lc / nb
    J = [tob(at(k * bl)) for k in range(nb + 1)]
    hand = h.names.index("hand_r"); Gh = Gl[hand]
    joints = list(j["skins"][0]["joints"]); ibm = list(h.IBM)
    Rb = Gh[:3, :3] / np.linalg.norm(Gh[:3, :3], axis=0); sc = np.linalg.norm(Gh[:3, :3], axis=0).mean()
    q = G.mat_rot(np.r_[np.c_[Rb.T, np.zeros(3)], [[0, 0, 0, 1]]])
    idx = []
    for k in range(nb + 1):
        node = {"name": f"sb_64_{k}"}
        if k == 0: node["translation"] = [float(x) for x in (np.linalg.inv(Gh) @ np.r_[J[0], 1])[:3]]; node["rotation"] = [float(x) for x in q]
        else: node["translation"] = [float(x) for x in (J[k] - J[k - 1])]
        j["nodes"].append(node); idx.append(len(j["nodes"]) - 1)
        (j["nodes"][hand] if k == 0 else j["nodes"][idx[k - 1]]).setdefault("children", []).append(idx[-1])
        if k < nb:
            joints.append(idx[-1]); M = np.eye(4); M[:3, 3] = J[k]; ibm.append(np.linalg.inv(M))
    j0 = len(h.joints)
    # links
    up = np.array([0, 1.0, 0])
    nV, nN, nF, nJ = [], [], [], []
    base = len(h.V)
    for i in range(nlinks):
        sc_ = A_HALF + i * PITCH
        t = at(min(L, sc_ + 0.01)) - at(max(0, sc_ - 0.01)); t /= np.linalg.norm(t)
        e1 = np.cross(t, up)
        if np.linalg.norm(e1) < 1e-3: e1 = np.cross(t, [0, 0, 1.0])
        e1 /= np.linalg.norm(e1); e2 = np.cross(t, e1)
        V, N, Q = link(at(sc_), t, e1 if i % 2 == 0 else e2)
        V = np.array([tob(v) for v in V]); N = N @ rot.T
        b = min(nb - 1, int(sc_ // bl))
        off = base + sum(len(x) for x in nV)
        nV.append(V); nN.append(N); nJ.append(np.full(len(V), j0 + b))
        nF += [(off + q_[0], off + q_[1], off + q_[2]) for q_ in Q] + [(off + q_[0], off + q_[2], off + q_[3]) for q_ in Q]
    V = np.vstack([h.V] + nV); NN = np.vstack([h.N] + nN); Fn = np.vstack([h.F, np.array(nF)])
    # UVs: the right ring's iron texels, cycled
    pool = h.UV[ringv]; nadd = len(V) - len(h.V)
    if a.albedo:
        from PIL import Image
        al = np.asarray(Image.open(a.albedo).convert("RGB")).astype(float); H_, W_ = al.shape[:2]
        c = al[np.clip((pool[:, 1] * H_).astype(int), 0, H_ - 1), np.clip((pool[:, 0] * W_).astype(int), 0, W_ - 1)]
        grey = (c.max(1) - c.min(1)) < 0.18 * np.maximum(c.max(1), 1)
        if grey.sum() >= 8: pool = pool[grey]
        print(f"chain: {len(pool)} grey iron texels for the links")
    UVn = np.vstack([h.UV, pool[np.arange(nadd) % len(pool)]])
    Jn = np.vstack([h.J, np.c_[np.concatenate(nJ), np.zeros((nadd, 3), int)]]); Wn = np.vstack([h.W, np.c_[np.ones(nadd), np.zeros((nadd, 3))]])
    if Jn.max() > 255: sys.exit("joint index > 255")
    # interleaved vertex buffer, same layout as compress-hd's (stride 44)
    n = len(V); buf = np.zeros((n, 44), np.uint8)
    buf[:, 0:12] = V.astype(np.float32).view(np.uint8).reshape(n, 12)
    buf[:, 12:16] = Jn.astype(np.uint8)
    buf[:, 16:32] = Wn.astype(np.float32).view(np.uint8).reshape(n, 16)
    NNn = NN / np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9)
    buf[:, 32:38] = np.round(NNn * 32767).astype(np.int16).view(np.uint8).reshape(n, 6)
    buf[:, 40:44] = np.round(np.clip(UVn, 0, 1) * 65535).astype(np.uint16).view(np.uint8).reshape(n, 4)
    mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]
    while len(binb) % 4: binb.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": buf.nbytes, "byteStride": 44, "target": 34962}); binb.extend(buf.tobytes())
    bv = len(j["bufferViews"]) - 1
    def acc(off, ct, typ, norm=False, mm=None):
        d = {"bufferView": bv, "byteOffset": off, "componentType": ct, "count": n, "type": typ}
        if norm: d["normalized"] = True
        if mm is not None: d["min"], d["max"] = [float(x) for x in mm[0]], [float(x) for x in mm[1]]
        j["accessors"].append(d); return len(j["accessors"]) - 1
    at_ = prim["attributes"]
    at_["POSITION"] = acc(0, 5126, "VEC3", mm=(V.min(0), V.max(0))); at_["JOINTS_0"] = acc(12, 5121, "VEC4")
    at_["WEIGHTS_0"] = acc(16, 5126, "VEC4"); at_["NORMAL"] = acc(32, 5122, "VEC3", True); at_["TEXCOORD_0"] = acc(40, 5123, "VEC2", True)
    def add(arr, ct, typ, target=None):
        arr = np.ascontiguousarray(arr)
        while len(binb) % 4: binb.append(0)
        d = {"buffer": 0, "byteOffset": len(binb), "byteLength": arr.nbytes}
        if target: d["target"] = target
        j["bufferViews"].append(d); binb.extend(arr.tobytes())
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": ct, "count": int(arr.size if typ == "SCALAR" else len(arr)), "type": typ})
        return len(j["accessors"]) - 1
    prim["indices"] = add(Fn.astype(np.uint32 if n > 65535 else np.uint16).ravel(), 5125 if n > 65535 else 5123, "SCALAR", 34963)
    j["skins"][0]["joints"] = joints
    j["skins"][0]["inverseBindMatrices"] = add(np.array(ibm).transpose(0, 2, 1).reshape(-1, 16).astype(np.float32), 5126, "MAT4")
    j["buffers"][0]["byteLength"] = len(binb)
    G.save(a.dst, j, binb)
    print(f"chain: sb_64_0..{nb} ({nb} spring bones + tip, {bl * 100:.1f} cm each) on hand_r; {nlinks} links, {nadd} verts, {len(nF)} tris; total tris {len(Fn)}")


if __name__ == "__main__":
    main()
