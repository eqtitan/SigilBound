"""Straighten an image-to-3D hero that was rigged in the pose the generator made (Poppy, 2026-12-24; lessons L330, L166).

    python3 i3d_straight.py SRC.glb DST.glb HERO        then  i3d_soft.py DST DST HERO

i3d_rig.py raises the arms into the T-pose, but takes the legs and the trunk as they come. A hero generated mid-step
keeps bent knees in the rest pose, and every shared clip (played relative to that rest, Client/RigExtras.cs) adds the
crouch again: the body leans, a leg sticks out, both feet leave the ground. Works on the shipped GLB, numpy only:
  1. "undo": puts a badly raised arm back in the generated pose (its weights hold the T-pose step, as in i3d_unpose.py);
  2. takes the joints measured on that mesh (table below, hero metres, +x = the hero's left, +y up, +z front);
  3. weights the legs, and an undone arm, by the distance along the measured limb;
  4. turns every limb segment onto the clip library's rest direction, both legs made equally long, soles on the floor,
     the body on the middle line;
  5. gives every bone the library's own rest rotation, so the shared clips play on the hero as they were made.
"""
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from i3d_soft import ramp, segd

LIB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "ubc_anims.glb")
HEROES = {
    "poppy": dict(
        cx=-0.11, floor=0.008, sole=0.10,                      # the body's middle line; how far the ankle stands above the sole
        # the arm the rig raised about a wrong elbow: its landmarks (i3d_landmarks_portrait.py), depth on the nearest fit
        undo=dict(side="r", elbow=(-0.30, 1.05), wrist=(-0.55, 0.92), signs=(-1, 1)),
        arm=dict(side="r", pts=[(-0.23, 1.18, 0.0), (-0.37, 1.045, -0.025), (-0.515, 0.945, 0.03), (-0.66, 0.89, 0.04)], r=0.10),
        legs=dict(l=[(-0.02, 0.77, -0.01), (0.065, 0.40, 0.205), (0.07, 0.03, 0.165)],
                  r=[(-0.20, 0.74, -0.01), (-0.21, 0.36, 0.235), (-0.165, -0.045, 0.205)], r_=0.11, top=(0.70, 0.60)),
        trunk=dict(pelvis=(0.80, 0.0), spine_01=(0.90, 0.01), spine_02=(0.99, 0.02), spine_03=(1.09, 0.02), neck_01=(1.25, -0.01), Head=(1.31, 0.0)),
        hole=dict(box=((-0.2, 0.0), (0.6, 1.0), (-0.12, 0.12)), axis=(-0.094, -0.01)),   # torn out of her right thigh by the old T-pose step
        clav=(0.03, 1.21, 0.03), move=dict(upperarm_l=(0.04, 1.20, 0.0))),   # her landmark lay 11 cm out along the arm
}


def rot(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


def about(R, p, q):
    """4x4: turn by R about p, then carry p to q."""
    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = np.asarray(q) - R @ np.asarray(p); return M


def world_rest(path):
    j, _ = g.load(path); par = {c: i for i, n in enumerate(j["nodes"]) for c in n.get("children", [])}
    def W(i):
        m = g.trs(*g.node_trs(j["nodes"][i])); return W(par[i]) @ m if i in par else m
    return {n.get("name"): W(i) for i, n in enumerate(j["nodes"])}, {n.get("name"): g.node_trs(n) for n in j["nodes"]}


def quat(R):
    """Unit quaternion (x, y, z, w) of a rotation matrix: the eigenvector of Horn's symmetric matrix."""
    K = np.array([[R[0, 0] - R[1, 1] - R[2, 2], R[0, 1] + R[1, 0], R[0, 2] + R[2, 0], R[2, 1] - R[1, 2]],
                  [0, R[1, 1] - R[0, 0] - R[2, 2], R[1, 2] + R[2, 1], R[0, 2] - R[2, 0]],
                  [0, 0, R[2, 2] - R[0, 0] - R[1, 1], R[1, 0] - R[0, 1]], [0, 0, 0, R[0, 0] + R[1, 1] + R[2, 2]]])
    q = np.linalg.eigh(np.triu(K) + np.triu(K, 1).T)[1][:, -1]
    return q if q[3] >= 0 else -q


def undo(H, V, D, u):
    ix = H.jnames.index; hd = lambda n: np.linalg.inv(H.IBM[ix(n)])[:3, 3]; s = u["side"]
    S, E, W = hd("upperarm_" + s), hd("lowerarm_" + s), hd("hand_" + s)
    deep = lambda a, xy, L, sg: np.array([*xy, a[2] + sg * np.sqrt(max(0, L * L - (xy[0] - a[0]) ** 2 - (xy[1] - a[1]) ** 2))])
    e = deep(S, u["elbow"], np.linalg.norm(E - S), u["signs"][0]); w = deep(e, u["wrist"], np.linalg.norm(W - E), u["signs"][1])
    R1 = rot(E - S, e - S); X1 = about(R1, S, S); h = (X1 @ [*E, 1])[:3]; X2 = about(rot(R1 @ (W - E), w - h) @ R1, E, h)
    a = D[:, ix("upperarm_" + s)]; b = D[:, ix("lowerarm_" + s)] + D[:, ix("hand_" + s)]
    M = np.eye(4)[None] * (1 - a - b)[:, None, None] + np.linalg.inv(X1)[None] * a[:, None, None] + np.linalg.inv(X2)[None] * b[:, None, None]
    M = np.linalg.inv(M); return np.einsum("nij,nj->ni", M, np.c_[V, np.ones(len(V))])[:, :3], M[:, :3, :3]


def along(V, pts):
    """Distance along the polyline at the closest point (runs below 0 before the first joint), and distance to it."""
    best = np.full(len(V), 9.0); at = np.zeros(len(V)); run = 0.0
    for k in range(len(pts) - 1):
        a, b = pts[k], pts[k + 1]; L = np.linalg.norm(b - a); t = (V - a) @ (b - a) / L
        tc = np.clip(t, -0.2 if k == 0 else 0, L); d = np.linalg.norm(V - a - tc[:, None] * (b - a) / L, axis=1)
        m = d < best; best[m] = d[m]; at[m] = run + tc[m]; run += L
    return at, best


def fill(V, N, UV, D, F, box, axis):
    """Close the torn holes of a limb that stands upright: rim, middle ring and centre, laid on the limb's own round."""
    w = np.unique(V.round(4), axis=0, return_inverse=True)[1].ravel(); E = {}
    for f in F:
        for a, b in ((0, 1), (1, 2), (2, 0)): E.setdefault((w[f[a]], w[f[b]]), (f[a], f[b]))
    lo, hi = np.array(box).T; rim = {}
    for (a, b), (i, k) in E.items():
        if (b, a) not in E and all((V[q] > lo).all() and (V[q] < hi).all() for q in (i, k)): rim.setdefault(b, []).append((a, k))   # the hole runs against its faces
    loops = []
    while any(rim.values()):   # holes may touch in a point: a walk that comes back to a corner closes one of them there
        path = [next(a for a, e in rim.items() if e)]; vs = []
        while rim.get(path[-1]):
            a, k = rim[path[-1]].pop(); vs.append(k)
            if a in path: m = path.index(a); loops.append(np.array(vs[m:])); path, vs = path[:m + 1], vs[:m]
            else: path.append(a)
        assert not vs, "an open edge that closes no hole: widen the box"
    on = lambda q: np.stack([axis[0] + q[:, 2] * np.cos(q[:, 0]), q[:, 1], axis[1] + q[:, 2] * np.sin(q[:, 0])], 1)
    for R in loops:
        n = len(R); d = V[R][:, [0, 2]] - axis; ang = np.unwrap(np.arctan2(d[:, 1], d[:, 0])); y = V[R][:, 1]
        P = np.stack([ang, y, np.hypot(*d.T)], 1); c = P.mean(0); mid = (P + c) / 2; an = np.r_[ang, mid[:, 0], c[0]]
        k = R[np.argmin(np.abs(y - c[1]))]                      # one skin colour: the rim's own at half height
        T = np.array([t for i in range(n) for q in [(i + 1) % n] for t in ((i, q, n + q), (i, n + q, n + i), (n + i, n + q, 2 * n))]) + len(V)
        print(f"[straight] filled a hole of {n} edges with {len(T)} faces, {y.min():.2f} to {y.max():.2f} m up")
        V, N, UV, D, F = (np.r_[V, V[R], on(mid), on(c[None])], np.r_[N, np.stack([np.cos(an), 0 * an, np.sin(an)], 1)], np.r_[UV, UV[[k] * (2 * n + 1)]],
                          np.r_[D, D[R], (D[R] + D[R].mean(0)) / 2, D[R].mean(0)[None]], np.r_[F, T])
    return V, N, UV, D, F


def straight(src, dst, hero):
    p = HEROES[hero]; H = g.Hero(src); n = len(H.V); nj = len(H.jnames); ix = H.jnames.index
    D = np.zeros((n, nj)); np.add.at(D, (np.repeat(np.arange(n), 4), H.J.ravel()), H.W.ravel()); D /= D.sum(1, keepdims=True)
    LW, LL = world_rest(LIB); V, RN = undo(H, H.V, D, p["undo"]) if "undo" in p else (H.V.copy(), np.eye(3)[None].repeat(n, 0))
    old = {b: np.linalg.inv(H.IBM[ix(b)])[:3, 3] for b in H.jnames}
    lib = lambda a, b: LW[b][:3, 3] - LW[a][:3, 3]
    # joints in the generated pose, and the new rest
    legs = {s: [np.array(q, float) for q in p["legs"][s]] for s in "lr"}
    ln = lambda s, k: np.linalg.norm(legs[s][k + 1] - legs[s][k]); T, C = ((ln("l", k) + ln("r", k)) / 2 for k in (0, 1))
    hipy = (legs["l"][0][1] + legs["r"][0][1]) / 2; dT, dC = (lib("thigh_l", "calf_l"), lib("calf_l", "foot_l")); dT, dC = dT / np.linalg.norm(dT), dC / np.linalg.norm(dC)
    up = p["floor"] + p["sole"] - (T * dT[1] + C * dC[1]) - hipy; shift = np.array([-p["cx"], up, 0.0])
    X = {b: about(np.eye(3), np.zeros(3), shift) for b in H.jnames}; J = {b: old[b] + shift for b in H.jnames}
    for b, (y, z) in p["trunk"].items(): J[b] = np.array([0, y + up, z])
    for b, q in p.get("move", {}).items(): J[b] = np.array(q) + shift
    for s, sg in (("l", 1), ("r", -1)): J["clavicle_" + s] = np.array([sg * p["clav"][0], p["clav"][1] + up, p["clav"][2]])
    x, y = V[:, 0], V[:, 1]
    for s, sg in (("l", 1), ("r", -1)):
        P = legs[s]; hip = np.array([sg * abs(legs["l"][0][0] - legs["r"][0][0]) / 2, hipy + up, P[0][2]]); knee = hip + T * dT; ank = knee + C * dC
        for b, a0, a1, q, d, L in (("thigh_", P[0], P[1], hip, dT, T), ("calf_", P[1], P[2], knee, dC, C)):
            u = (a1 - a0) / np.linalg.norm(a1 - a0); St = np.eye(3) + (L / np.linalg.norm(a1 - a0) - 1) * np.outer(u, u)   # both legs one length
            X[b + s] = about(rot(u, d) @ St, a0, q); J[b + s] = q
        X["foot_" + s] = X["ball_" + s] = about(np.eye(3), P[2], ank); J["foot_" + s] = ank; J["ball_" + s] = ank + [0, -0.07, 0.11]
        at, dist = along(V, P); L0 = ln(s, 0); L1 = L0 + ln(s, 1); mid = -p["legs"]["r_"]
        a = (dist < p["legs"]["r_"]) * (sg * (x - p["cx"]) > -0.02) * ramp(y, *p["legs"]["top"])
        a = np.maximum(a, (y < 0.52) * (sg * (x - p["cx"] - 0.03) > 0) * (np.abs(x - p["cx"]) < 0.3))                              # below the skirt it is all leg
        kn = ramp(at, L0 - 0.05, L0 + 0.05); ft = ramp(y, P[2][1] + 0.035, P[2][1] - 0.015); toe = ramp(V[:, 2], P[2][2] + 0.09, P[2][2] + 0.13) * ft
        N = np.zeros((n, nj)); N[:, ix("thigh_" + s)] = (1 - kn) * (1 - ft); N[:, ix("calf_" + s)] = kn * (1 - ft); N[:, ix("foot_" + s)] = ft - toe; N[:, ix("ball_" + s)] = toe
        # the rest of the old leg share is skirt: it hangs from the hips
        ot = [ix(b + s) for b in ("thigh_", "calf_", "foot_", "ball_")]; D[:, ix("pelvis")] += D[:, ot].sum(1); D[:, ot] = 0
        D = D * (1 - a[:, None]) + N * a[:, None]
    if "arm" in p:
        s = p["arm"]["side"]; P = [np.array(q, float) for q in p["arm"]["pts"]]; at, dist = along(V, P); L0 = np.linalg.norm(P[1] - P[0]); L1 = L0 + np.linalg.norm(P[2] - P[1])
        a = (dist < p["arm"]["r"]) * ramp(at, 0.02, 0.07)
        el = ramp(at, L0 - 0.04, L0 + 0.04); wr = ramp(at, L1 - 0.03, L1 + 0.03)
        N = np.zeros((n, nj)); N[:, ix("upperarm_" + s)] = 1 - el; N[:, ix("lowerarm_" + s)] = el * (1 - wr); N[:, ix("hand_" + s)] = wr
        D = D * (1 - a[:, None]) + N * a[:, None]
        q = P[0] + shift
        for k, (b, c) in enumerate((("upperarm_", "lowerarm_"), ("lowerarm_", "hand_"), ("hand_", None))):
            d = lib(b + s, c + s) if c else lib("lowerarm_" + s, "hand_" + s); d = d / np.linalg.norm(d); u = P[k + 1] - P[k]
            X[b + s] = about(rot(u, d), P[k], q); J[b + s] = q; q = q + d * np.linalg.norm(u)
    top = np.argsort(-D, 1)[:, :4]; W = np.take_along_axis(D, top, 1); W /= W.sum(1, keepdims=True)
    M = np.stack([X[b] for b in H.jnames]); Mv = np.einsum("nk,nkij->nij", W, M[top])
    Vn = np.einsum("nij,nj->ni", Mv, np.c_[V, np.ones(n)])[:, :3]
    Nn = np.einsum("nij,nj->ni", np.linalg.inv(np.einsum("nij,njk->nik", Mv[:, :3, :3], RN)).transpose(0, 2, 1), H.N); Nn /= np.maximum(np.linalg.norm(Nn, axis=1, keepdims=True), 1e-9)
    F, UV = H.F, H.UV
    if "hole" in p:
        Vn, Nn, UV, D, F = fill(Vn, Nn, UV, D, F, p["hole"]["box"], np.array(p["hole"]["axis"]))
        top = np.argsort(-D, 1)[:, :4]; W = np.take_along_axis(D, top, 1); W /= W.sum(1, keepdims=True)
    # nodes: every bone the library's own world turn; bones past the hands and balls keep the library's local pose
    G = H.globals_(H.rest); nodes = H.j["nodes"]; done = {}
    far = lambda b: any(q in b for q in ("index", "middle", "ring", "pinky", "thumb", "leaf"))
    for i in H.order:
        b = H.names[i]; pa = done.get(H.parent.get(i), np.eye(4))
        if b in H.jnames and b in LW and b != "root":
            if far(b): m = pa @ g.trs(*(H.rest[i][0] if "leaf" not in b else LL[b][0], LL[b][1], [1, 1, 1]))
            else: m = LW[b].copy(); m[:3, :3] /= np.linalg.norm(m[:3, :3], axis=0); m[:3, 3] = J[b]
            loc = np.linalg.inv(pa) @ m; nodes[i].pop("matrix", None); nodes[i]["translation"] = [float(v) for v in loc[:3, 3]]; nodes[i]["rotation"] = [float(v) for v in quat(loc[:3, :3])]
        else: m = pa @ g.trs(*H.rest[i])
        done[i] = m
    IB = np.stack([np.linalg.inv(done[k]) for k in H.joints]).transpose(0, 2, 1).reshape(-1, 16)
    j, b = g.load(src); j["nodes"] = nodes; binb = bytearray(b); mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    g.write_acc(binb, j, j["skins"][j["nodes"][mi]["skin"]]["inverseBindMatrices"], IB.astype(np.float32))
    binb = g.set_geometry(j, binb, Vn, Nn, UV, top, W, F)
    g.save(dst, j, binb)
    print(f"[straight] {hero}: thigh {T:.3f} calf {C:.3f}, body up {up:+.3f} and {-p['cx']:+.3f} to the middle, lowest point {Vn[:, 1].min():.3f}")


if __name__ == "__main__": straight(*sys.argv[1:4])
