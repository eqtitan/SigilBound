"""Nyssa's card parts (numpy, no Blender): feathered antennae in place of the generator's rabbit-ear leaves.

    py nyssa_parts.py SRC_HD.glb DST_HD.glb PARTS.json

Card: two long antennae rise from the hood, a thin shaft that curves out and back, feathered along its upper three
quarters (a vane with comb-like barbs, broad seen from the front). Built as closed thin slabs (two faces 3 mm apart
plus walls, so nothing is see-through) around a tapered shaft tube, in soup triangles like the shipped mesh.
The old ears (Head-bound faces above the hood crown) are made degenerate, so no vertex index moves.
The atlas grows from 1024 x 1024 to 1024 x 1280 (old v scaled; the old atlas was full); every new part gets a block
in the new strip, and PARTS.json lists the blocks (u0, v0, u1, v1) so nyssa_card.py paints them. Weights: 100% Head here; physics_rig.py (tube mode, Ears kind sb_50 / sb_51, the
"nyssa" entry in models/physics/overrides.json) then puts each antenna on its own spring chain.
"""
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

src, dst, parts_json = sys.argv[1:4]
h = G.Hero(src); j, binb = G.load(src)
V, F, UV, N = h.V.copy(), h.F.copy(), h.UV.copy(), h.N.copy()
Jt, W = h.J.copy(), h.W.copy()
V0, Gm = h.skin()
assert np.abs(V0 - V).max() < 1e-4, "bind pose differs from the stored positions"
names = [h.j["nodes"][k]["name"] for k in h.joints]
ji = {n: i for i, n in enumerate(names)}
head_w = ((Jt == ji["Head"]) * W).sum(1)

# ---- remove the old ears (their texels become free)
CROWN = 1.655
old = (V[F][:, :, 1] > CROWN).all(1) & (head_w[F] > 0.9).all(1)
print("old ear faces removed:", int(old.sum()))

# ---- atlas: the old 1024 x 1024 atlas is full (12% free, in scraps), so it grows a 256-row strip at the bottom
# (1024 x 1280; Obrecht's atlas grew a column the same way, L423): old v scaled by 1024/1280, new parts in the strip
AW, AH0, AH = 1024, 1024, 1280
UV[:, 1] *= AH0 / AH
def px(x0, y0, x1, y1): return [x0 / AW, y0 / AH, x1 / AW, y1 / AH]
BLOCKS = {"antenna_l": px(8, 1032, 248, 1080), "antenna_r": px(8, 1088, 248, 1136), "capelet": px(256, 1032, 1016, 1272),
          "patch_leather": px(16, 1152, 120, 1264), "patch_wingroot": px(136, 1152, 240, 1264)}

# ---- faces that share their texels with a face of another kind (the generator overlapped UVs: her shoulder spikes
# sat on the face's skin texels, so the card paint gave them pale skin) move onto a flat dark-leather patch in the strip.
# Kinds as nyssa_card.py paints them: wing (all corners >= 0.5 on a wing bone), face (head-weighted, high, front),
# the rest. The card's rasteriser lets wing faces win, then later faces; a face whose texels mostly belong to a face of
# another kind is moved.
def kinds_of(F_):
    wl = ((Jt == ji["wing_l"]) * W).sum(1); wr = ((Jt == ji["wing_r"]) * W).sum(1)
    wing = (wl[F_] >= 0.5).all(1) | (wr[F_] >= 0.5).all(1)
    fc = V[F_].mean(1); face = (head_w[F_].mean(1) > 0.3) & (fc[:, 1] > 1.42) & (fc[:, 2] > 0)
    return np.where(wing, 2, np.where(face, 1, 0))
def overlap_moves(F_, live_):
    k = kinds_of(F_); fid_ = np.full((AH, AW), -1)
    order = np.r_[np.nonzero(live_ & (k != 2))[0], np.nonzero(live_ & (k == 2))[0]]
    cover = {}
    for t in order:
        uv = UV[F_[t]] * [AW, AH]; xs, ys = uv[:, 0], uv[:, 1]
        x0, x1 = max(int(xs.min()), 0), min(int(xs.max()) + 1, AW); y0, y1 = max(int(ys.min()), 0), min(int(ys.max()) + 1, AH)
        if x0 >= x1 or y0 >= y1: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-12: continue
        l0 = ((ys[1] - ys[2]) * (X - xs[2]) + (xs[2] - xs[1]) * (Y - ys[2])) / den
        l1 = ((ys[2] - ys[0]) * (X - xs[2]) + (xs[0] - xs[2]) * (Y - ys[2])) / den; m = (l0 >= -0.02) & (l1 >= -0.02) & (1 - l0 - l1 >= -0.02)
        if not m.any(): continue
        cover[t] = (y0 + np.nonzero(m)[0], x0 + np.nonzero(m)[1]); fid_[cover[t]] = t
    move = []
    for t, (yy, xx) in cover.items():
        win = fid_[yy, xx]
        if k[t] == 0 and (k[win] != 0).mean() > 0.5: move.append(t)
    return np.array(move, int)

# the ears' roots stand as stubs on the hood: cut each ear at the hood's own height round its base (1.62 m), not
# only above the crown, and close the opening it leaves with a domed cap (below); the new antenna rises from the cap
cutv = np.unique(F[old]); cutv = cutv[V[cutv, 1] < 1.675]   # the ears' lowest removed rows: where each ear left the hood
bases = [np.median(V[cutv[np.sign(V[cutv, 0] - 0.004) == sgn]][:, [0, 2]], 0) for sgn in (1, -1)]
dxz = np.min([np.linalg.norm(V[:, [0, 2]] - b_, axis=1) for b_ in bases], 0)
old |= (head_w[F] > 0.9).all(1) & (dxz[F] < 0.045).all(1) & (V[F][:, :, 1] > 1.62).all(1)
F[old] = F[old][:, :1]
mv = overlap_moves(F, F[:, 0] != F[:, 1])
pu0, pv0, pu1, pv1 = BLOCKS["patch_leather"]; pc = [(pu0 + pu1) / 2, (pv0 + pv1) / 2]; dd = 0.25 * (pu1 - pu0)
for t in mv: UV[F[t]] = [[pc[0] - dd, pc[1] - dd / 2], [pc[0] + dd, pc[1] - dd / 2], [pc[0], pc[1] + dd / 2]]
print("faces moved off another kind's texels onto the leather patch:", len(mv))
# the generator webbed the inner wing to the upper arm: faces with a wing corner and an arm corner stretched into big
# pale sheets when she moved (571 cm2 at rest, 1900 cm2 in Sword_Attack). Their arm corners take their wing corner's
# weights (soup corners, so only these faces change): the sheet rides the wing. Their texels overlap her face skin,
# so they move to a flat wing-root patch too.
def wsum(names):
    w = np.zeros(len(W))
    for n in names: w += ((Jt == ji[n]) * W).sum(1)
    return w
wingv = wsum(["wing_l", "wing_r"]); armv = wsum(["upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "hand_l", "hand_r"])
live0 = F[:, 0] != F[:, 1]
bridge = np.nonzero(live0 & (wingv[F] >= 0.5).any(1) & (armv[F] >= 0.5).any(1))[0]
shared = np.bincount(F[live0].ravel(), minlength=len(V))
for t in bridge:
    src = F[t][np.argmax(wingv[F[t]])]
    for v in F[t]:
        if wingv[v] < 0.5 and shared[v] == 1: Jt[v] = Jt[src]; W[v] = W[src]
pu0, pv0, pu1, pv1 = BLOCKS["patch_wingroot"]; pc = [(pu0 + pu1) / 2, (pv0 + pv1) / 2]; dd = 0.25 * (pu1 - pu0)
for t in bridge: UV[F[t]] = [[pc[0] - dd, pc[1] - dd / 2], [pc[0] + dd, pc[1] - dd / 2], [pc[0], pc[1] + dd / 2]]
print("wing-arm web faces bound to their wing:", len(bridge))
print("ear faces removed in all:", int(old.sum()), "bases", np.round(bases, 3).tolist())

newV, newUV, newF = [], [], []
def tri(a, b, c, ua, ub, uc):
    base = len(newV); newV.extend([a, b, c]); newUV.extend([ua, ub, uc]); newF.append([base, base + 1, base + 2])
def quad(a, b, c, d, ua, ub, uc, ud):
    tri(a, b, c, ua, ub, uc); tri(a, c, d, ua, uc, ud)

# ---- caps over the openings the cut ears leave (open crown edges near each base, ordered into loops, fanned to a
# raised centre); the antenna root goes at the cap's centre
wid = G.weld(V, 2e-4); live = F[:, 0] != F[:, 1]
E = np.r_[wid[F[live]][:, [0, 1]], wid[F[live]][:, [1, 2]], wid[F[live]][:, [2, 0]]]
key = np.sort(E, 1); ue, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True)
bnd = E[cnt[inv.ravel()] == 1]              # directed open edges, in their face's winding
Pw = np.zeros((wid.max() + 1, 3)); Pw[wid] = V
rep = {int(w): int(i) for i, w in enumerate(wid)}   # a stored vertex per welded id (for UVs)
near = np.min([np.linalg.norm(Pw[:, [0, 2]] - b_, axis=1) for b_ in bases], 0)
bnd = bnd[(near[bnd] < 0.06).all(1) & (Pw[bnd][:, :, 1] > 1.58).all(1)]
roots = {}
nxt = {int(a_): int(b_) for a_, b_ in bnd}
seen = set()
for st in list(nxt):
    if st in seen: continue
    loop = [st]; seen.add(st); cur = nxt.get(st)
    while cur is not None and cur != st and cur not in seen and len(loop) < 400:
        loop.append(cur); seen.add(cur); cur = nxt.get(cur)
    if cur != st or len(loop) < 3: print("open chain of", len(loop), "edges left (not a loop)"); continue
    P_ = Pw[loop]; c = P_.mean(0); side = 1 if c[0] > 0.004 else -1
    rad = float(np.linalg.norm(P_ - c, axis=1).mean())
    nrm = np.zeros(3)
    for i in range(len(loop)): nrm += np.cross(P_[i] - c, P_[(i + 1) % len(loop)] - c)
    nrm /= np.linalg.norm(nrm) + 1e-12
    out_dir = np.array([0, 1.0, 0]) + (c - np.array([0.004, 1.49, -0.01])) * 2; out_dir /= np.linalg.norm(out_dir)
    capn = -nrm if nrm @ out_dir < 0 else nrm   # the hole's outward side
    top = c + capn * rad * 0.12   # a low dome: a tall cone read as a horn at the antenna base in the real build
    uvt = UV[rep[loop[0]]]
    for i in range(len(loop)):
        a_, b_ = P_[i], P_[(i + 1) % len(loop)]
        ua, ub = UV[rep[loop[i]]], UV[rep[loop[(i + 1) % len(loop)]]]
        if np.cross(a_ - top, b_ - top) @ capn >= 0: tri(top, a_, b_, uvt, ua, ub)
        else: tri(top, b_, a_, uvt, ub, ua)
    if side not in roots or rad > roots[side][1]: roots[side] = (top, rad)
    print(f"cap: side {side}, {len(loop)} edges, radius {rad:.3f}, centre {np.round(c, 3).tolist()}")

def bez(p0, p1, p2, p3, t):
    t = np.asarray(t)[:, None]; return (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3

blocks = {"patch_leather": BLOCKS["patch_leather"], "patch_wingroot": BLOCKS["patch_wingroot"]}; antenna = {}
HX = 0.004  # her head sits a little right of x = 0
for side, nm in ((1, "antenna_l"), (-1, "antenna_r")):
    blk = BLOCKS[nm]; blocks[nm] = blk
    u0, v0, u1, v1 = blk
    def UVat(t, s):  # t along the antenna -> u, s across (-1..1) -> v
        return [u0 + (u1 - u0) * t, v0 + (v1 - v0) * (0.5 + 0.5 * s)]
    R = roots[side][0] - [0, 0.006, 0] if side in roots else np.array([HX + side * 0.045, 1.632, 0.030])
    P1 = R + [side * 0.012, 0.085, -0.012]; P2 = R + [side * 0.07, 0.21, -0.035]; T = R + [side * 0.16, 0.27, -0.065]
    n = 80; ts = np.linspace(0, 1, n + 1); C = bez(R, P1, P2, T, ts)
    antenna[nm] = {"root": [round(float(x), 4) for x in R], "tip": [round(float(x), 4) for x in T]}
    tg = np.gradient(C, axis=0); tg /= np.linalg.norm(tg, axis=1, keepdims=True)
    fwd = np.array([0, 0, 1.0])
    sd = np.cross(tg, fwd); sd /= np.linalg.norm(sd, axis=1, keepdims=True)   # across the vane, in the x-y plane
    nv = np.cross(sd, tg); nv /= np.linalg.norm(nv, axis=1, keepdims=True)    # the vane's normal (about +z)
    # shaft: 4-sided tube, radius 3.2 mm at the root to 1.2 mm at the tip (corners at +-sd and +-nv, so the vane can
    # share the shaft's own vertices: one welded piece, which physics_rig's tube mode walks end to end)
    rr = 0.0032 - 0.002 * ts; K = 4
    ring = [[C[i] + rr[i] * (np.cos(a) * sd[i] + np.sin(a) * nv[i]) for a in np.linspace(0, 2 * np.pi, K, endpoint=False)] for i in range(n + 1)]
    for i in range(n):
        for k in range(K):
            k2 = (k + 1) % K
            quad(ring[i][k], ring[i + 1][k], ring[i + 1][k2], ring[i][k2], UVat(ts[i], 0), UVat(ts[i + 1], 0), UVat(ts[i + 1], 0.05), UVat(ts[i], 0.05))
    tip = C[-1] + tg[-1] * 0.004
    for k in range(K): tri(ring[n][k], tip, ring[n][(k + 1) % K], UVat(1, 0), UVat(1, 0), UVat(1, 0))
    # vane: from t = 0.22 to the tip, half-width up to 3.4 cm, comb-like barbs swept toward the tip
    i0 = int(np.ceil(0.22 * n)); vidx = list(range(i0, n + 1)); vt = ts[i0:]
    def width(t): return 0.034 * np.clip(np.sin(np.pi * (t - 0.22) / 0.78), 0, 1) ** 0.75
    NB = 13
    for sgn in (1, -1):
        # outline: barb tips and notches, swept toward the tip; the inner edge is the shaft's +nv / -nv corners
        top, bot, uvs, inner = [], [], [], []
        for i, t in zip(vidx, vt):
            ph = ((t - 0.22) / 0.78 * NB) % 1.0
            w = width(t) * (0.62 + 0.38 * (1 - abs(ph * 2 - 1)) ** 0.6)
            t2 = min(1.0, t + 0.028 * w / 0.034); j2 = min(int(round(t2 * n)), n)
            p = C[j2] + sgn * sd[j2] * w; th = rr[i]
            top.append(p + nv[j2] * th); bot.append(p - nv[j2] * th); uvs.append(UVat(t2, sgn * w / 0.034))
            inner.append((ring[i][1], ring[i][3], UVat(t, 0)))
        for i in range(len(vt) - 1):
            a, b = inner[i], inner[i + 1]
            if sgn > 0:
                quad(a[0], top[i], top[i + 1], b[0], a[2], uvs[i], uvs[i + 1], b[2])
                quad(a[1], b[1], bot[i + 1], bot[i], a[2], b[2], uvs[i + 1], uvs[i])
                quad(top[i], bot[i], bot[i + 1], top[i + 1], uvs[i], uvs[i], uvs[i + 1], uvs[i + 1])
            else:
                quad(a[0], b[0], top[i + 1], top[i], a[2], b[2], uvs[i + 1], uvs[i])
                quad(a[1], bot[i], bot[i + 1], b[1], a[2], uvs[i], uvs[i + 1], b[2])
                quad(top[i], top[i + 1], bot[i + 1], bot[i], uvs[i], uvs[i + 1], uvs[i + 1], uvs[i])
        # close the vane's root end
        a = inner[0]; quad(a[0], a[1], bot[0], top[0], a[2], a[2], uvs[0], uvs[0]) if sgn > 0 else quad(a[0], top[0], bot[0], a[1], a[2], uvs[0], uvs[0], a[2])

# ---- capelet (card: a smooth dark cloak over the shoulders, closed at the brooch, open below it, tattered hem).
# Built as a shell of columns round her: rays from inside the neck, every few degrees round and down, find the outside
# of her body (the first solid each ray leaves, ignoring wings and the head), each column runs from a clean collar line
# (down to the brooch in front) to a toothed hem (kept high at the back, clear of the wing roots; ends at mid upper arm
# on the sides), then smoothed, set off the body with a clearance and closed as a 4 mm slab. Weights come from the
# body under it; physics_rig.py hangs its flaps on Cape chains (overrides.json "nyssa" boxes).
def raycast(O, D, A, B, C):
    e1, e2 = B - A, C - A; T = np.full((len(D), len(A)), np.inf)
    for c0 in range(0, len(D), 128):
        d = D[c0:c0 + 128][:, None, :]
        p = np.cross(d, e2[None]); det = (p * e1[None]).sum(2)
        ok = np.abs(det) > 1e-12; inv = np.where(ok, 1 / np.where(ok, det, 1), 0)
        tv = (O - A)[None]; u = (tv * p).sum(2) * inv
        q = np.cross(tv, e1[None]); v = (d * q).sum(2) * inv; t = (e2[None] * q).sum(2) * inv
        hit = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-5)
        T[c0:c0 + 128] = np.where(hit, t, np.inf)
    return T

def capelet():
    live_ = F[:, 0] != F[:, 1]
    hw_ = ((Jt == ji["Head"]) * W).sum(1)
    wingj = [ji[n] for n in ("wing_l", "wing_r") if n in ji]
    domv = Jt[np.arange(len(V)), W.argmax(1)]
    bodyv = ~np.isin(domv, wingj)
    fb = live_ & bodyv[F].all(1) & ~(V[F][:, :, 1] > 1.52).all(1)
    A, B, C = V[F[fb, 0]], V[F[fb, 1]], V[F[fb, 2]]
    C0 = np.array([0.004, 1.47, -0.01])
    NPH, NT, NB, NR = 128, 64, 13, 25   # NB rows on the shoulders, the rest on the arm drape / the back drape
    phis = np.linspace(-np.pi, np.pi, NPH, endpoint=False) + np.pi / NPH
    ths = np.radians(np.linspace(12, 84, NT))
    PH, TH = np.meshgrid(phis, ths, indexing="ij")
    D = np.stack([np.sin(PH) * np.cos(TH), -np.sin(TH), np.cos(PH) * np.cos(TH)], -1).reshape(-1, 3)
    T = raycast(C0, D, A, B, C)
    # the outermost surface each ray crosses near her shoulders (not past mid arm, not below the chest): the cloak
    # drapes over shoulder pieces and arms, not under them
    Pt = C0[None, None, :] + D[:, None, :] * np.where(np.isfinite(T), T, 0)[..., None]
    near = np.isfinite(T) & (np.linalg.norm(Pt[..., [0, 2]] - C0[[0, 2]], axis=2) < 0.27) & (Pt[..., 1] > 1.15)
    tout = np.where(near.any(1), np.where(near, T, -np.inf).max(1), np.nan).reshape(NPH, NT)
    del Pt
    for i in range(NPH):   # fill misses along each column
        ok = np.isfinite(tout[i])
        if ok.sum() >= 2: tout[i] = np.interp(np.arange(NT), np.nonzero(ok)[0], tout[i][ok])
    Ph = C0 + D.reshape(NPH, NT, 3) * tout[..., None]
    a = np.abs(phis)
    y_top = np.interp(a, [0, 0.22, 0.6, 1.0, np.pi], [1.268, 1.30, 1.395, 1.43, 1.43])   # front corners under the brooch (1.28-1.31), which shows between them
    rng = np.random.default_rng(7)
    NTOOTH = 14; ph01 = (phis + np.pi) / (2 * np.pi) * NTOOTH
    tid = np.floor(ph01).astype(int) % NTOOTH; fr = ph01 - np.floor(ph01)
    # 23 deep teeth read as a spiky ruff (proof 50676008777): 14 shallower ones
    depth = (0.016 + 0.018 * rng.random(NTOOTH))[tid]; skew = (0.35 + 0.3 * rng.random(NTOOTH))[tid]
    tooth = depth * np.where(fr < skew, fr / skew, (1 - fr) / (1 - skew)) ** 1.4
    y_hem = np.interp(a, [0, 0.3, 0.6, 0.9, 1.4, 1.9, 2.4, np.pi], [1.235, 1.25, 1.262, 1.255, 1.255, 1.30, 1.335, 1.345]) - 0.7 * tooth   # in front the edge sweeps from the brooch out over the bust to the arm, as on the card
    y_open = np.interp(a, [0, 0.06, 0.25, 0.5], [1.25, 1.24, 1.215, 1.10])   # the opening below the brooch
    # the long drape (owner "GO + longer capelet later", 2026-12-20): past the shoulder cap each column goes on, either down the
    # upper arm (A0..A1: a half sleeve open underneath, on the arm's own weights, so it hangs outside a lowered arm as on the card
    # and a raised arm carries it) or, behind the shoulders, down her back to the waist, behind the arms (A1 on; Cape chains).
    # The two are slit apart below the shoulder: the arm carries one, the springs the other.
    A0, A1 = 1.02, 1.93; ARM_R = 0.060
    # her mesh arms hang 6-11 cm below their bones: centre line (y, z) at x = 0.24 and its slope along x, measured per side
    ARM = {1: (np.array([1.300, 0.005]), np.array([-0.30, 0.25])), -1: (np.array([1.310, 0.045]), np.array([-0.36, 0.28]))}
    y_long = np.interp(a, [A1, 2.05, 2.25, 2.5, np.pi], [1.12, 1.05, 0.99, 0.955, 0.94]) - 1.5 * tooth
    side = np.sign(phis); u_ = np.clip((np.pi - a) / (np.pi - A1), 0, 1)   # 0 at the spine, 1 at the back drape's front edge
    x_hang = side * 0.225 * u_; z_hang = -0.128 + 0.034 * u_ ** 2
    cols = []; sleeve = (a > A0) & (a < A1)
    def even(path, n):
        sg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; ss = np.linspace(0, sg[-1], n)
        return np.stack([np.interp(ss, sg, path[:, c]) for c in range(3)], 1)
    for i in range(NPH):
        P_ = Ph[i]
        if not np.isfinite(P_).all(): cols.append(None); continue
        if a[i] > 1.0:   # behind her neck the collar runs up inside the hood's rim (over it, it stood up as a frilled lip when she ran)
            dxz = P_[:, [0, 2]] - C0[[0, 2]]; r_ = np.linalg.norm(dxz, axis=1); up = P_[:, 1] > 1.37
            if up.any() and not up.all():
                r0 = r_[~up][0]; cap = r0 - 0.25 * (P_[:, 1] - 1.37); k = np.where(up & (r_ > cap), cap / np.maximum(r_, 1e-6), 1.0)
                P_ = P_.copy(); P_[:, [0, 2]] = C0[[0, 2]] + dxz * k[:, None]
        seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P_, axis=0), axis=1))]
        y = P_[:, 1]; rxz = np.linalg.norm(P_[:, [0, 2]] - C0[[0, 2]], axis=1)
        def s_at_y(yy):
            k = np.nonzero(y <= yy)[0]
            if not len(k): return None
            k = k[0]
            if k == 0: return 0.0
            f = (y[k - 1] - yy) / max(y[k - 1] - y[k], 1e-9); return seg[k - 1] + f * (seg[k] - seg[k - 1])
        s0 = s_at_y(y_top[i]); s1 = s_at_y(max(y_hem[i], y_open[i]))
        if a[i] > 1.0 and a[i] < 2.4:
            k = np.nonzero(rxz > 0.225)[0]   # the shoulder cap ends here; the drapes go on from it
            if len(k): s1 = min(s1 if s1 is not None else 1e9, seg[k[0]])
        if s0 is None or s1 is None or s1 - s0 < 0.012: cols.append(None); continue
        path = even(np.stack([np.interp(np.linspace(s0, s1, 24), seg, P_[:, c]) for c in range(3)], 1), NB)
        p0 = path[-1]; t = np.linspace(0, 1, 40)[1:, None]; ext = None
        if sleeve[i]:
            psi = np.radians(125) * (2 * (a[i] - A0) / (A1 - A0) - 1)   # round the arm: -125 in front, 0 on top, 125 behind
            xe = np.interp(a[i], [A0, 1.25, 1.5, 1.75, A1], [0.25, 0.33, 0.395, 0.405, 0.37]) - tooth[i]
            rr = ARM_R + 0.012 * np.cos(2 * np.pi * (a[i] - A0) / 0.3)   # soft folds along the arm
            c0_, c1_ = ARM[int(side[i])]; x1 = max(xe, abs(p0[0]) + 0.02); xx = abs(p0[0]) + (x1 - abs(p0[0])) * t
            on = c0_ + c1_ * (xx - 0.24) + rr * np.array([np.cos(psi), -np.sin(psi)])
            f = np.clip(t / 0.5, 0, 1); f = f * f * (3 - 2 * f)
            ext = np.c_[side[i] * xx, p0[1:] + (on - p0[1:]) * f]
        elif a[i] >= A1 and y_long[i] < p0[1] - 0.01:
            yy = p0[1] + (y_long[i] - p0[1]) * t; f = np.clip((p0[1] - yy) / 0.10, 0, 1); f = f * f * (3 - 2 * f)
            fold = 0.009 * np.sin(phis[i] * 11.0 + 0.6) * np.clip((p0[1] - yy) / 0.2, 0, 1)
            ext = np.c_[p0[0] + (x_hang[i] - p0[0]) * f, yy, p0[2] + (z_hang[i] - p0[2]) * f - fold]
        col = np.full((NR, 3), np.nan); col[:NB] = path
        if ext is not None: col[NB:] = even(np.r_[p0[None], ext], NR - NB + 1)[1:]
        cols.append(col)
    # columns as a grid; the front gap splits it, the back joins round
    G_ = np.array([c if c is not None else np.full((NR, 3), np.nan) for c in cols])
    ok = np.isfinite(G_).all(2); vid = -np.ones((NPH, NR), int); vid[ok] = np.arange(ok.sum()); P = G_[ok]
    onarm = np.where(sleeve[:, None], np.clip((np.arange(NR) - (NB - 4)) / 10, 0, 1), 0)[ok]   # 0 on the shoulder .. 1 down the arm
    Fc = []
    for i in range(NPH):
        k = (i + 1) % NPH
        for j in range(NR - 1):
            if not (ok[i, j] and ok[k, j] and ok[i, j + 1] and ok[k, j + 1]): continue
            if j >= NB - 1 and sleeve[i] != sleeve[k]: continue   # the slit between the arm's drape and the back's
            Fc += [[vid[i, j], vid[k, j], vid[k, j + 1]], [vid[i, j], vid[k, j + 1], vid[i, j + 1]]]
    Fc = np.array(Fc)
    nb = [set() for _ in range(len(P))]
    for f in Fc:
        for q in range(3): nb[f[q]].update((f[(q + 1) % 3], f[(q + 2) % 3]))
    nbl = [np.array(sorted(x)) for x in nb]
    def lap(Q): return np.array([Q[n_].mean(0) for n_ in nbl]) - Q
    def vnorm(Q):
        fn2 = np.cross(Q[Fc[:, 1]] - Q[Fc[:, 0]], Q[Fc[:, 2]] - Q[Fc[:, 0]])
        Nq = np.zeros_like(Q); np.add.at(Nq, Fc.ravel(), np.repeat(fn2, 3, 0)); return Nq / (np.linalg.norm(Nq, axis=1, keepdims=True) + 1e-12)
    for _ in range(6): P = P + 0.5 * lap(P); P = P - 0.52 * lap(P)
    Nq = vnorm(P)
    if ((Nq * (P - C0)).sum(1) < 0).mean() > 0.5: Fc = Fc[:, ::-1]; Nq = -Nq
    O = P + Nq * 0.010
    bodyp = V[bodyv & (hw_ < 0.5)]
    for _ in range(5):
        for c0 in range(0, len(O), 256):
            Q = O[c0:c0 + 256]; dm = np.sqrt(((Q[:, None, :] - bodyp[None]) ** 2).sum(2).min(1))
            O[c0:c0 + 256] += Nq[c0:c0 + 256] * np.clip(0.014 - dm, 0, None)[:, None]
        O = O + 0.25 * lap(O); Nq = vnorm(O)
    # tuck her old shoulder spikes and the top of her arm under the cloth (never a wing corner: it notched the wings' front edge): a mesh point within 10 cm of the
    # cloak that stands out through it (nearest cloak point not on a cloth edge) or lies just below it moves to 15 mm under it, with every corner that
    # shares the point, so nothing comes loose. Deleting those faces instead opened 150-220 cm of holes (tear_check).
    e_ = np.sort(np.r_[Fc[:, [0, 1]], Fc[:, [1, 2]], Fc[:, [2, 0]]], 1); ue_, ct_ = np.unique(e_, axis=0, return_counts=True)
    edge_ = np.zeros(len(O), bool); edge_[ue_[ct_ == 1].ravel()] = True
    up_, wid_ = np.unique(V.round(5), axis=0, return_inverse=True); wid_ = wid_.ravel(); mv = np.zeros_like(up_)
    wingp = np.ones(len(up_), bool); wingp[wid_[bodyv]] = False   # points only wing corners use
    for w_ in np.nonzero(~wingp & (np.abs(up_[:, 0]) > 0.15) & (np.abs(up_[:, 0]) < 0.42) & (up_[:, 1] > 1.18))[0]:
        dv = up_[w_] - O; d2 = (dv ** 2).sum(1); q = int(d2.argmin()); sd = float(dv[q] @ Nq[q])
        # behind the shoulders the spikes stand out through the slit: there a cloth edge counts too
        slit = abs(up_[w_, 0]) < 0.32 and up_[w_, 2] < 0.0 and up_[w_, 1] > 1.29
        if d2[q] < 0.10 ** 2 and (slit or not edge_[q]) and sd > -0.015: mv[w_] = -Nq[q] * (sd + 0.015)
    # what is left of the spikes stands 7-12 cm off her upper arm and came out behind the shoulder whenever the arm swung away
    # from the cloth: fold those points onto the arm (6 cm round its centre line), so they stay down in every pose
    armv = np.zeros(len(V), bool)
    for n_ in ("upperarm_l", "upperarm_r"): armv |= ((Jt == ji[n_]) * W).sum(1) > 0.5
    armp = np.zeros(len(up_), bool); armp[wid_[armv]] = True; armp[wid_[~bodyv]] = False
    for w_ in np.nonzero(armp & (np.abs(up_[:, 0]) > 0.13) & (np.abs(up_[:, 0]) < 0.46))[0]:
        q0 = up_[w_] + mv[w_]; c0_, c1_ = ARM[1 if q0[0] > 0 else -1]; off = q0[1:] - (c0_ + c1_ * (abs(q0[0]) - 0.24)); rr = np.linalg.norm(off)
        if rr > 0.06: mv[w_, 1:] += off * (0.06 / rr - 1)
    V[:] = V + mv[wid_]
    print("capelet: mesh points tucked under the cloak", int((np.abs(mv).sum(1) > 0).sum()))
    # the floating shard by her right elbow (a loose 46-face island of the generator's): the longer drape hangs beside it
    fl = np.nonzero(F[:, 0] != F[:, 1])[0]; par = np.arange(len(up_))
    def find(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for t_ in wid_[F[fl]]:
        r0 = find(t_[0]); par[find(t_[1])] = r0; par[find(t_[2])] = r0
    rt = np.array([find(x) for x in wid_[F[fl, 0]]]); _, iv, ct = np.unique(rt, return_inverse=True, return_counts=True)
    cen = V[F[fl]].mean(1); lone = np.zeros(len(fl), bool)
    for k_ in np.nonzero(ct < 60)[0]:
        m_ = iv.ravel() == k_; c_ = cen[m_].mean(0); lone[m_] = -0.6 < c_[0] < -0.2 and 1.1 < c_[1] < 1.4
    F[fl[lone]] = F[fl[lone]][:, :1]; print("capelet: floating shard faces removed", int(lone.sum()))
    In = O - Nq * 0.004
    # weights: 12 nearest body vertices (not the head, the wings or the arms), top 4
    # only the shoulder girdle and the trunk: the cloak rides the shoulders and the arms move under it
    armj = [ji[n] for n in ("upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "hand_l", "hand_r") if n in ji]
    armw_ = sum(((Jt == j_) * W).sum(1) for j_ in armj)
    src = np.nonzero(bodyv & (hw_ < 0.5) & (armw_ < 0.2))[0]
    Jc = np.zeros((len(O), 4), int); Wc = np.zeros((len(O), 4))
    for c0 in range(0, len(O), 256):
        d2 = ((O[c0:c0 + 256, None, :] - V[src][None]) ** 2).sum(2); nn = np.argpartition(d2, 12, 1)[:, :12]
        for r in range(len(nn)):
            ws = {}
            for v_ in src[nn[r]]:
                for q in range(4): ws[Jt[v_, q]] = ws.get(Jt[v_, q], 0) + W[v_, q]
            top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; sw = sum(x for _, x in top)
            Jc[c0 + r, :len(top)] = [k_ for k_, _ in top]; Wc[c0 + r, :len(top)] = [x / sw for _, x in top]
    # smooth the weights over the cloak (neighbouring vertices took them from different body pieces: the shoulder
    # spikes vs the arm, so edges stretched 4-9x in idle); dense over the joints used, 40 passes, then top 4
    ua = {1: ji["upperarm_l"], -1: ji["upperarm_r"]}
    used = np.unique(np.r_[Jc[Wc > 0], ua[1], ua[-1]]); Wd = np.zeros((len(O), len(used)))
    for q in range(4): np.add.at(Wd, (np.arange(len(O)), np.searchsorted(used, Jc[:, q])), Wc[:, q])
    for _ in range(40): Wd = 0.4 * Wd + 0.6 * np.array([Wd[n_].mean(0) for n_ in nbl])
    # the arm's drape: over to the upper arm by the distance along it (nearest-vertex weights came from her shoulder spikes)
    fa_ = onarm * onarm * (3 - 2 * onarm)
    for _ in range(6): fa_ = 0.5 * fa_ + 0.5 * np.array([fa_[n_].mean() for n_ in nbl])
    Wd *= (1 - fa_)[:, None]
    for sg_, j_ in ua.items(): Wd[:, np.searchsorted(used, j_)] += fa_ * (np.sign(O[:, 0]) == sg_)
    top = np.argsort(-Wd, 1)[:, :4]; tw = np.take_along_axis(Wd, top, 1); tw /= tw.sum(1, keepdims=True)
    Jc = used[top]; Wc = tw
    bu0, bv0, bu1, bv1 = BLOCKS["capelet"]
    ii, jj = np.nonzero(ok)
    uvc = np.c_[bu0 + (bu1 - bu0) * (ii + 0.5) / NPH, bv0 + (bv1 - bv0) * (0.02 + 0.96 * jj / (NR - 1))]
    E = np.r_[Fc[:, [0, 1]], Fc[:, [1, 2]], Fc[:, [2, 0]]]; key = np.sort(E, 1)
    ue, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True); bE = E[cnt[inv.ravel()] == 1]
    n_ = len(O)
    walls = []
    for p_, q_ in bE: walls += [[q_, p_, p_ + n_], [q_, p_ + n_, q_ + n_]]
    Fall = np.concatenate([Fc, Fc[:, ::-1] + n_, np.array(walls)])
    print(f"capelet: {ok.any(1).sum()} columns x {NB}-{NR} rows, {len(Fc)} faces a side, {len(bE)} edge walls")
    return np.r_[O, In], np.r_[uvc, uvc], np.r_[Jc, Jc], np.r_[Wc, Wc], Fall

blocks["capelet"] = BLOCKS["capelet"]
cP, cUV, cJ, cW, cF = capelet()

nV = np.array(newV); nF = np.array(newF) + len(V); nUV = np.array(newUV)
# outward winding check: each face should face away from its part's shaft
fn = np.cross(nV[np.array(newF)[:, 1]] - nV[np.array(newF)[:, 0]], nV[np.array(newF)[:, 2]] - nV[np.array(newF)[:, 0]])
fa = np.linalg.norm(fn, axis=1); keep = fa > 1e-12
fnn = np.where(keep[:, None], fn / np.maximum(fa, 1e-12)[:, None], 0)
nN = np.repeat(fnn, 3, 0)
nJ = np.zeros((len(nV), 4), int); nJ[:, 0] = ji["Head"]; nW = np.zeros((len(nV), 4)); nW[:, 0] = 1
V2 = np.r_[V, nV]; N2 = np.r_[N, nN]; UV2 = np.r_[UV, nUV]; J2 = np.r_[Jt, nJ]; W2 = np.r_[W, nW]; F2 = np.r_[F, nF[keep]]
# capelet as soup (one stored vertex per corner, like the shipped mesh)
cs = cF.ravel(); cpos = cP[cs]; cfn = np.cross(cpos[1::3] - cpos[0::3], cpos[2::3] - cpos[0::3]); cfa = np.linalg.norm(cfn, axis=1)
cfn = np.repeat(cfn / np.maximum(cfa, 1e-12)[:, None], 3, 0)
# the strip that joins the last column to the first at her spine: carry on past the block's right edge (painted gutter), or it
# squeezes the whole cloak texture into one quad, a dotted line down her back (proof 50743475967)
cuv = cUV[cs].reshape(-1, 3, 2); bw = BLOCKS["capelet"][2] - BLOCKS["capelet"][0]; wrap = np.ptp(cuv[:, :, 0], axis=1) > bw / 2
cuv[wrap, :, 0] += np.where(cuv[wrap, :, 0] < BLOCKS["capelet"][0] + bw / 2, bw, 0); cuv = cuv.reshape(-1, 2)
print("capelet: spine strip faces rewrapped", int(wrap.sum()))
cF2 = np.arange(len(cs)).reshape(-1, 3) + len(V2); okc = cfa > 1e-12
V2 = np.r_[V2, cpos]; N2 = np.r_[N2, cfn]; UV2 = np.r_[UV2, cuv]; J2 = np.r_[J2, cJ[cs]]; W2 = np.r_[W2, cW[cs]]; F2 = np.r_[F2, cF2[okc]]
# the cut ears' faces leave the mesh, and their corners with them (a zero-area face gives its vertices a zero rebuilt
# normal, which the model-pack check fails: zero-normals.mjs)
F2 = F2[F2[:, 0] != F2[:, 1]]
usedv = np.zeros(len(V2), bool); usedv[F2.ravel()] = True; remap = np.cumsum(usedv) - 1
V2, N2, UV2, J2, W2 = V2[usedv], N2[usedv], UV2[usedv], J2[usedv], W2[usedv]; F2 = remap[F2]
cap_first = int(remap[len(V) + len(nV)])
print("unused vertices dropped:", int((~usedv).sum()), "capelet first vertex:", cap_first)
out = G.set_geometry(j, binb, V2, N2, UV2, J2, W2, F2)
G.save(dst, j, out)
json.dump({"atlas": [AW, AH], "old_atlas_rows": AH0, "blocks": blocks, "antenna": antenna, "capelet_first_vertex": cap_first}, open(parts_json, "w"), indent=1)
print("added", int(keep.sum()), "faces,", len(nV), "vertices; blocks", blocks)
