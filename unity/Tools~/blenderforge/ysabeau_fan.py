"""Ysabeau's wings as hand fans (owner decision 2026-12-18, decisions/ysabeau-fan-fold; L367). Patches the shipped GLB in place
(a kit rebuild would wipe her later patches, L359). Before: one soft-wing chain per wing (sb_35 left, sb_36 right) ran up the
middle of each fan, the membrane hung on it and on spine_03, and the strike fold swung that one chain down: the fan folded
into two flat panels and its four rods splayed as a star. Now each wing has a chain per rod (the fan's ribs), all rooted at the
rods' common pivot behind her spine: sb_35..38 on her left wing, sb_70..73 on her right (Core/Rig/RigChains.cs, 70-79 soft wing).
Each rod rides its own rib; each membrane vertex rides the two ribs either side of it by its angle about the pivot (and along
them by its distance), so when every rib of a wing turns to the same direction (SpringSolver.LayRot, one fan plane per anchor
for > 2 chains) the membrane between them closes like a hand fan's pleats, and opens again with them.
The old chains' nodes are reused (sb_35 stays, sb_36 becomes sb_70) and the new ones appended; 3 bones + a tip per rib as before
(the lying zig-zag, SpringSolver.LayChild, needs the joints; at the same distances on every rib). 8 x 3 = 24 spring joints (budget 48).
    python ysabeau_fan.py SRC.glb DST.glb"""
import sys, os, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

ANCHOR, J = "spine_03", 3
LEFT, RIGHT = [35, 36, 37, 38], [70, 71, 72, 73]   # ribs ordered from the lowest (straight down) to the highest
ROOT_BAND = 0.08   # bone lengths from the pivot where the membrane stays partly on the anchor (about 2 cm). The ribs turn about a pivot
                   # ON her back, so no join opens; physics_rig's 0.35 left a 9 cm stub of rod and membrane pointing back to the open fan
                   # when a rib turned 77 degrees. Rods take none: each is rigid on its rib.

src, dst = sys.argv[1:3]
h = G.Hero(src); j = h.j; _, binb = G.load(src); binb = bytearray(binb)
P, Gl = h.skin()
nodes = j["nodes"]; sk = j["skins"][0]; names = h.names; jn = list(h.jnames)
ai = names.index(ANCHOR); Ga = Gl[ai]; ia = np.linalg.inv(Ga); qa = G.qinv(G.mat_rot(Ga))
anchor_j = jn.index(ANCHOR)

# the wing: every island that carries an sb_ weight now
sbj = [k for k, n in enumerate(jn) if n.startswith("sb_")]
anysb = np.zeros(len(P), bool)
for q in range(4): anysb |= np.isin(h.J[:, q], sbj) & (h.W[:, q] > 0.01)
wid = G.weld(P); fl = G.components(h.F, wid); comp = np.full(len(P), -1)
for q in range(3): comp[h.F[:, q]] = fl
wcomps = np.unique(comp[anysb])
rods = [c for c in wcomps if (comp == c).sum() <= 40]
mem = [c for c in wcomps if (comp == c).sum() > 40]
assert len(rods) == 8 and len(mem) == 1, (len(rods), len(mem))
memv = np.nonzero(comp == mem[0])[0]

rod_info = []
for c in rods:
    vs = np.nonzero(comp == c)[0]; X = P[vs]; m = X.mean(0)
    ax = np.linalg.svd(X - m)[2][0]; t = (X - m) @ ax; a, b = X[t.argmin()], X[t.argmax()]
    if np.linalg.norm(a - [0, 1.36, -0.13]) > np.linalg.norm(b - [0, 1.36, -0.13]): a, b = b, a   # root = the end at the pivot
    rod_info.append(dict(vs=vs, root=a, tip=b, side=1 if b[0] > 0 else -1))
assert sum(r["side"] > 0 for r in rod_info) == 4

wings = {}
for side, ks in ((1, LEFT), (-1, RIGHT)):
    rs = [r for r in rod_info if r["side"] == side]
    piv = np.mean([r["root"] for r in rs], 0)
    D = [(r["tip"] - piv) / np.linalg.norm(r["tip"] - piv) for r in rs]
    # the fan's plane: summed cross products (as SpringSolver), b1 = straight down in it, b2 = outward-up
    ref = None; best = 2; nsum = np.zeros(3)
    for a_ in range(4):
        for b_ in range(a_ + 1, 4):
            c_ = D[a_] @ D[b_]
            if c_ < best: best = c_; ref = np.cross(D[a_], D[b_])
    for a_ in range(4):
        for b_ in range(a_ + 1, 4):
            cr = np.cross(D[a_], D[b_]); nsum += cr if cr @ ref >= 0 else -cr
    n = nsum / np.linalg.norm(nsum)
    b1 = np.array([0, -1.0, 0]); b1 -= n * (b1 @ n); b1 /= np.linalg.norm(b1)
    b2 = np.cross(n, b1)
    if b2[0] * side < 0: b2 = -b2
    ang = lambda v, b1=b1, b2=b2: math.atan2(v @ b2, v @ b1)   # bound now: a late-bound closure gave the left wing the right one's basis
    for r in rs: r["ang"] = ang(r["tip"] - piv); r["L"] = float(np.linalg.norm(r["tip"] - piv))
    rs.sort(key=lambda r: r["ang"])
    wings[side] = dict(piv=piv, ribs=rs, n=n, b1=b1, b2=b2, ks=ks, ang=ang)
    print(f"[fan] side {side:+d} pivot {piv.round(3)} rib angles {[round(math.degrees(r['ang'])) for r in rs]} lengths {[round(r['L'], 3) for r in rs]}")

# --- nodes: reuse sb_35_* (left, lowest rib -> stays sb_35) and sb_36_* (-> sb_70), append the rest
# Joints at the SAME distances on every rib (SEG, SEG x 2, then the tip): the lying fold Z-folds each rib (SpringSolver.LayChild,
# 170 degrees at every later joint, the side picked by where that joint sits), and ribs jointed at thirds of their own lengths
# picked opposite sides, so the folded fan splayed into a V while she knelt and a crumpled star face down (Defeat_Slump offline)
SEG = 0.18
def dists(r): return [0.0, SEG, 2 * SEG, r["L"]]
def chain_pts(w, r): u = (r["tip"] - w["piv"]) / r["L"]; return [w["piv"] + u * d for d in dists(r)]
old = {k: [names.index(f"sb_{k}_{i}") for i in range(J + 1)] for k in (35, 36)}
IBM = [M for M in h.IBM]          # per skin joint
jl_of = {}
for side in (1, -1):
    w = wings[side]
    for r, k in zip(w["ribs"], w["ks"]):
        pts = chain_pts(w, r)
        reuse = old[35] if k == 35 else old[36] if k == 70 else None
        jl = []
        for s_, p_ in enumerate(pts):
            tr = list(map(float, (ia @ np.r_[p_, 1])[:3] if s_ == 0 else p_ - pts[s_ - 1]))
            if reuse:
                ni = reuse[s_]; nd = nodes[ni]; nd["name"] = f"sb_{k}_{s_}"; nd["translation"] = tr
                if s_ == 0: nd["rotation"] = list(map(float, qa))
            else:
                nd = {"name": f"sb_{k}_{s_}", "translation": tr}
                if s_ == 0: nd["rotation"] = list(map(float, qa))
                nodes.append(nd); ni = len(nodes) - 1
                (nodes[ai] if s_ == 0 else nodes[prev]).setdefault("children", []).append(ni)
            prev = ni
            if s_ < J:
                M = np.eye(4); M[:3, 3] = p_; Minv = np.linalg.inv(M)
                if reuse:
                    ji = sk["joints"].index(ni); IBM[ji] = Minv
                else:
                    sk["joints"].append(ni); IBM.append(Minv); ji = len(sk["joints"]) - 1
                jl.append(ji)
        r["k"] = k; jl_of[k] = jl
assert len(sk["joints"]) <= 255

# --- weights
W = h.W.copy(); Jt = h.J.copy()
wingv = np.r_[memv, np.concatenate([r["vs"] for r in rod_info])]
W[wingv] = 0; Jt[wingv] = 0; W[wingv, 0] = 1; Jt[wingv, 0] = anchor_j      # the wing's base weight: rigid on the anchor
def tents(spv):
    out = []
    for bb in range(J):
        t = 1.0 if (bb == 0 and spv <= 0.5) or (bb == J - 1 and spv >= J - 0.5) else max(0.0, 1 - abs(spv - (bb + 0.5)))
        out.append(t)
    return out
def setw(i, ws, mix):
    ws = {kk: v * mix for kk, v in ws.items()}
    ws[anchor_j] = ws.get(anchor_j, 0) + (1 - mix)
    top = sorted(((kk, v) for kk, v in ws.items() if v > 1e-6), key=lambda kv: -kv[1])[:4]; s_ = sum(v for _, v in top)
    Jt[i] = [kk for kk, _ in top] + [0] * (4 - len(top)); W[i] = [v / s_ for _, v in top] + [0.0] * (4 - len(top))
def rib_ws(r, d, share, ws):
    ds = dists(r); d = float(np.clip(d, 0, r["L"])); b = 0 if d < ds[1] else 1 if d < ds[2] else 2
    spv = b + (d - ds[b]) / (ds[b + 1] - ds[b])     # bone units, by each bone's own length
    for bb, t in enumerate(tents(spv)):
        if t > 0: ws[jl_of[r["k"]][bb]] = ws.get(jl_of[r["k"]][bb], 0) + share * t
    return spv
for r in rod_info:                                   # each rod rides its own rib
    w = wings[r["side"]]
    for i in r["vs"]:
        ws = {}; d = float((P[i] - w["piv"]) @ ((r["tip"] - w["piv"]) / r["L"]))
        rib_ws(r, d, 1.0, ws); setw(i, ws, 1.0)
cnt = {1: 0, -1: 0}
for i in memv:                                       # the membrane rides the two ribs either side of it
    side = 1 if P[i, 0] - (wings[1]["piv"][0] + wings[-1]["piv"][0]) / 2 >= 0 else -1
    w = wings[side]; v = P[i] - w["piv"]; a = w["ang"](v); rs = w["ribs"]
    rho = float(np.hypot(v @ w["b1"], v @ w["b2"]))
    if a <= rs[0]["ang"]: pair = [(rs[0], 1.0)]
    elif a >= rs[-1]["ang"]: pair = [(rs[-1], 1.0)]
    else:
        k = max(q for q in range(len(rs) - 1) if rs[q]["ang"] <= a)
        t = (a - rs[k]["ang"]) / (rs[k + 1]["ang"] - rs[k]["ang"]); pair = [(rs[k], 1 - t), (rs[k + 1], t)]
    ws = {}; spv = 0
    for r, sh in pair: spv += sh * rib_ws(r, rho, sh, ws)
    setw(i, ws, float(np.clip(spv / ROOT_BAND, 0, 1))); cnt[side] += 1
print(f"[fan] membrane verts left {cnt[1]} right {cnt[-1]}; rods {sum(len(r['vs']) for r in rod_info)} verts; skin joints {len(sk['joints'])}")

# --- write: weights, then the IBMs (relocated to the buffer's end with the new count)
at = j["meshes"][0]["primitives"][0]["attributes"]
G.write_acc(binb, j, at["JOINTS_0"], Jt); G.write_acc(binb, j, at["WEIGHTS_0"], W)
acc = j["accessors"][sk["inverseBindMatrices"]]; bv = j["bufferViews"][acc["bufferView"]]
binb += bytearray((-len(binb)) % 4)
bv["byteOffset"] = len(binb); acc["byteOffset"] = 0; bv.pop("byteStride", None)
data = b"".join(np.asarray(M.T, np.float32).tobytes() for M in IBM)
binb += bytearray(data); bv["byteLength"] = len(data); acc["count"] = len(IBM); j["buffers"][0]["byteLength"] = len(binb)
G.save(dst, j, binb)
print(f"[fan] wrote {dst}")
