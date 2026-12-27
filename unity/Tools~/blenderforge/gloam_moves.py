"""Gloam Barrowgate's own battle clips (Sig_Gloam_*): a heavy animal that goes on its knuckles.

Keyed on HIS skeleton in body terms (hips, chest, where the head looks, where each fist and foot is) and solved for every
frame at 30 fps, so a planted fist or boot stays planted between the keys. numpy only, no Blender.

  python gloam_moves.py HERO.glb UBC_ANIMS.glb OUT_OWN.glb OUT_UBC.glb [OUT_PREVIEW.npz [clip,clip...]]
    HERO.glb       models/heroes_hd/SB_Hero_gloam_HD.glb (its rest pose is read, nothing is written to it)
    UBC_ANIMS.glb  the shared clips (its rest pose is read)
    OUT_OWN.glb    his skeleton with the clips: the humanoid clip set "gloam" (Core/Rig/RigProfiles.ClipSources), baked on
                   his own proportions so that fists and boots land where they are keyed here
    OUT_UBC.glb    the same clips told for the shared skeleton (merge: node ../models/merge_clips.mjs ubc_anims.glb
                   OUT_UBC.glb ubc_anims.glb prefix=Sig_Gloam_): the offline tools, the tests and the legacy path

Axes are glTF model space: X = his left, Y up, Z his front, metres. Angles: pitch + tips forward, yaw + turns to his left,
roll + leans to his left. Head: absolute (0 looks level ahead whatever the back does). Fists: h = wrist position,
k = where the knuckles (and the claw) point, b = where the back of the hand faces, e = where the elbow is pushed.
Feet: f = offset of the ankle from its rest place, t = heel lift in degrees, y = toes turned out.
"""
import json, struct, sys
import numpy as np
from titan_moves import load, acc, append, save

FPS = 30
N = lambda v: np.asarray(v, float) / max(1e-9, np.linalg.norm(v))

# ---------------------------------------------------------------- rotations
def ax(a, d):
    a = N(a); r = np.radians(d); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + np.sin(r) * K + (1 - np.cos(r)) * K @ K
def eul(p, y, r): return ax((0, 1, 0), y) @ ax((1, 0, 0), p) @ ax((0, 0, 1), -r)
def frame(d, h):            # columns: d, h made square to d, their cross
    d = N(d); h = N(h - d * np.dot(h, d)); return np.stack([d, h, np.cross(d, h)], 1)
def arc(a, b):
    a, b = N(a), N(b); c = np.cross(a, b); s = np.linalg.norm(c); d = np.dot(a, b)
    if s < 1e-8: return np.eye(3) if d > 0 else ax(np.cross(a, (0.3, 1, 0.2)), 180)
    return ax(c, np.degrees(np.arctan2(s, d)))
def toq(M):                 # x y z w
    t = np.trace(M)
    if t > 0: s = np.sqrt(t + 1) * 2; q = [(M[2, 1] - M[1, 2]) / s, (M[0, 2] - M[2, 0]) / s, (M[1, 0] - M[0, 1]) / s, s / 4]
    else:
        i = int(np.argmax(np.diag(M))); j, k = (i + 1) % 3, (i + 2) % 3; s = np.sqrt(max(1e-12, 1 + M[i, i] - M[j, j] - M[k, k])) * 2
        q = [0, 0, 0, (M[k, j] - M[j, k]) / s]; q[i] = s / 4; q[j] = (M[j, i] + M[i, j]) / s; q[k] = (M[k, i] + M[i, k]) / s
    return N(q)
def tom(q):
    x, y, z, w = N(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])

# ---------------------------------------------------------------- skeleton
class Rig:
    def __init__(s, path):
        s.j, s.b = load(path); nd = s.j["nodes"]; s.names = [n.get("name") for n in nd]; s.id = {n: i for i, n in enumerate(s.names)}
        s.par = {c: i for i, n in enumerate(nd) for c in n.get("children", [])}
        s.t = [np.array(n.get("translation", [0, 0, 0]), float) for n in nd]; s.r = [tom(n.get("rotation", [0, 0, 0, 1])) for n in nd]
        s.order = []
        def visit(i):
            if i in s.order: return
            if i in s.par: visit(s.par[i])
            s.order.append(i)
        for i in range(len(nd)): visit(i)
        s.P0, s.R0 = s.fk({}, None)
    def fk(s, local, pelvis):   # local: node -> 3x3 local rotation; pelvis: its local translation
        P, R = {}, {}
        for i in s.order:
            t = pelvis if (pelvis is not None and s.names[i] == "pelvis") else s.t[i]; r = local.get(i, s.r[i])
            if i in s.par: p = s.par[i]; P[i] = P[p] + R[p] @ t; R[i] = R[p] @ r
            else: P[i], R[i] = t, r
        return P, R

# ---------------------------------------------------------------- a pose
BASE = dict(p=(0, 0, 0), pr=(0, 0, 0), s=(0, 0, 0), hd=(0, 0, 0),
            lh=(1.03, 1.30, 0), lk=(1, 0, 0), lb=(0, 1, 0), le=(0.2, 0.1, -1),
            rh=(-1.03, 1.30, 0), rk=(-1, 0, 0), rb=(0, 1, 0), re=(-0.2, 0.1, -1),
            lf=(0, 0, 0), lt=0, ly=0, rf=(0, 0, 0), rt=0, ry=0, sl=0, sr=0)
def K(base=None, **kw):
    d = dict(base or BASE); d.update(kw); return d
def mirror(d):
    m = dict(d); fl = lambda v: (-v[0], v[1], v[2]); sw = {"l": "r", "r": "l"}
    for a in ("h", "k", "b", "e", "f"): m["l" + a], m["r" + a] = fl(d["r" + a]), fl(d["l" + a])
    m["lt"], m["rt"], m["ly"], m["ry"], m["sl"], m["sr"] = d["rt"], d["lt"], d["ry"], d["ly"], d["sr"], d["sl"]
    m["p"] = fl(d["p"])
    for a in ("pr", "s", "hd"): m[a] = (d[a][0], -d[a][1], -d[a][2])
    return m

class Solver:
    def __init__(s, rig):
        s.g = rig; P0, R0, I = rig.P0, rig.R0, rig.id; s.warn = {}
        s.fr = {}
        for sd in "lr":
            sx = 1 if sd == "l" else -1
            for a, b, h in (("upperarm_", "lowerarm_", (0, -sx, 0)), ("lowerarm_", "hand_", (0, -sx, 0)), ("thigh_", "calf_", (1, 0, 0)), ("calf_", "foot_", (1, 0, 0))):
                s.fr[a + sd] = (frame(P0[I[b + sd]] - P0[I[a + sd]], np.array(h, float)), np.linalg.norm(P0[I[b + sd]] - P0[I[a + sd]]))
            s.fr["hand_" + sd] = (frame((sx, 0, 0), np.array((0, 1.0, 0))), 0)
        s.ankle0 = {sd: P0[I["foot_" + sd]].copy() for sd in "lr"}; s.top = {}
        # the boots and the fists with their claws, as they are: neither ever goes through the ground
        s.low = {}; n = next((i for i, x in enumerate(rig.j["nodes"]) if "skin" in x), None)
        if n is not None:
            A = rig.j["meshes"][rig.j["nodes"][n]["mesh"]]["primitives"][0]["attributes"]; V, J, W = (np.asarray(acc(rig.j, rig.b, A[k])) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0")); sk = rig.j["skins"][0]["joints"]; ib = acc(rig.j, rig.b, rig.j["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
            for sd in "lr":
                for nm, kids in (("foot_", ("foot_", "ball_", "ball_leaf_")), ("hand_", ("hand_",))):
                    ids = [sk.index(I[k + sd]) for k in kids if k + sd in I and I[k + sd] in sk]; m = (W * np.isin(J.astype(int), ids)).sum(1) > .6; s.low[nm + sd] = V[m] - P0[I[nm + sd]]
            s.floor = V[:, 1].min()
    def limb(s, S, T, pole, la, lb, tag):
        d = T - S; L = np.linalg.norm(d); m = (la + lb) * 0.995; n = abs(la - lb) + 0.02
        if L > m: s.warn[tag] = max(s.warn.get(tag, 0), L - m); L = m
        L = max(L, n); a = N(d); p = N(pole - a * np.dot(pole, a)); c = (la * la + L * L - lb * lb) / (2 * la * L); c = np.clip(c, -1, 1)
        E = S + a * c * la + p * np.sqrt(1 - c * c) * la; W = S + a * L
        return E, W, N(np.cross(p, a))
    def solve(s, d):
        g, I, P0, R0 = s.g, s.g.id, s.g.P0, s.g.R0; W = {}; q = lambda *a: eul(*a)   # W: world turn of each bone from its rest
        W["pelvis"] = q(*d["pr"]); sp = np.array(d["s"], float); cur = W["pelvis"]
        for n, f in (("spine_01", .35), ("spine_02", .35), ("spine_03", .30)): cur = cur @ q(*(sp * f)); W[n] = cur
        hd = q(*d["hd"]); rel = cur.T @ hd; v = toq(rel); v = v if v[3] >= 0 else -v; ang = 2 * np.arctan2(np.linalg.norm(v[:3]), v[3])
        W["neck_01"] = cur @ (ax(v[:3], np.degrees(ang) * .45) if ang > 1e-6 else np.eye(3)); W["Head"] = hd
        for sd, sx, up in (("l", 1, d["sl"]), ("r", -1, d["sr"])): W["clavicle_" + sd] = cur @ ax((0, 0, 1), sx * up)
        pel = P0[I["pelvis"]] + np.array(d["p"], float)
        # world positions down the trunk
        pos = {"pelvis": pel}
        for n, p in (("spine_01", "pelvis"), ("spine_02", "spine_01"), ("spine_03", "spine_02"), ("neck_01", "spine_03"), ("Head", "neck_01"), ("clavicle_l", "spine_03"), ("clavicle_r", "spine_03"),
                     ("upperarm_l", "clavicle_l"), ("upperarm_r", "clavicle_r"), ("thigh_l", "pelvis"), ("thigh_r", "pelvis")):
            pos[n] = pos[p] + W[p] @ (P0[I[n]] - P0[I[p]])
        for sd in "lr":
            sx = 1 if sd == "l" else -1
            Fu, lu = s.fr["upperarm_" + sd]; Ff, lf = s.fr["lowerarm_" + sd]; Fh, _ = s.fr["hand_" + sd]
            S = pos["upperarm_" + sd]; s.top[sd] = S; T = np.array(d[sd + "h"], float); k = N(d[sd + "k"]); b = np.array(d[sd + "b"], float); b = N(b - k * np.dot(k, b))
            if s.low: T[1] = max(T[1], s.floor + .004 - ((frame(k, b) @ Fh.T) @ s.low["hand_" + sd].T)[1].min())
            E, H, h = s.limb(S, T, N(d[sd + "e"]), lu, lf, "arm_" + sd)
            pos["lowerarm_" + sd], pos["hand_" + sd] = E, H
            W["upperarm_" + sd] = frame(E - S, h) @ Fu.T
            f = N(H - E); R = frame(f, h) @ Ff.T; k = N(d[sd + "k"]); b = np.array(d[sd + "b"], float); b = N(b - k * np.dot(k, b))
            want = arc(k, f) @ b; have = R @ np.array((0, 1.0, 0)); have = N(have - f * np.dot(have, f)); want = N(want - f * np.dot(want, f))
            tw = np.degrees(np.arctan2(np.dot(np.cross(have, want), f), np.dot(have, want))); s.tw = getattr(s, "tw", {})
            last = s.tw.get(sd)                                   # keep the roll continuous from frame to frame
            if last is not None: tw += 360 * round((last - tw) / 360)
            s.tw[sd] = tw
            W["lowerarm_" + sd] = ax(f, tw) @ R; W["hand_" + sd] = frame(k, b) @ Fh.T
            Fu, lu = s.fr["thigh_" + sd]; Ff, lf = s.fr["calf_" + sd]; S = pos["thigh_" + sd]
            t, y = d[sd + "t"], sx * d[sd + "y"]
            A = s.ankle0[sd] + np.array(d[sd + "f"], float); Q = ax((0, 1, 0), y) @ ax((1, 0, 0), t)
            ball = P0[I["ball_" + sd]] - P0[I["foot_" + sd]]
            if t > 0: A = A + ax((0, 1, 0), y) @ ball - Q @ ball                     # the heel comes up over the ball
            if s.low: A[1] = max(A[1], s.floor + d[sd + "f"][1] - (Q @ s.low["foot_" + sd].T)[1].min())
            E, H, h = s.limb(S, A, N((sx * .35 + np.sin(np.radians(y)) * .6, .15, 1)), lu, lf, "leg_" + sd)
            W["thigh_" + sd] = frame(E - S, h) @ Fu.T; W["calf_" + sd] = frame(H - E, h) @ Ff.T; W["foot_" + sd] = Q
        loc = {}; Rw = {}
        for i in g.order:
            n = g.names[i]; p = g.par.get(i)
            if n in W: Rw[i] = W[n] @ R0[i]; loc[i] = Rw[p].T @ Rw[i]
            else: Rw[i] = (Rw[p] @ g.r[i]) if p is not None else g.r[i]
        pp = g.par[I["pelvis"]]; tl = Rw[pp].T @ (pel - P0[pp])
        return loc, tl

# ---------------------------------------------------------------- keys -> frames
def pchip(x, y, t):
    x = np.asarray(x, float); y = np.asarray(y, float); n = len(x)
    if n == 1: return np.repeat(y[:1], len(t), 0)
    h = np.diff(x); dl = np.diff(y, axis=0) / h[:, None]; m = np.zeros_like(y)
    for i in range(1, n - 1):
        a, b = dl[i - 1], dl[i]; w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; ok = a * b > 0
        with np.errstate(divide="ignore", invalid="ignore"): m[i] = np.where(ok, (w1 + w2) / (w1 / a + w2 / b), 0)
    k = np.clip(np.searchsorted(x, t, side="right") - 1, 0, n - 2); s = ((t - x[k]) / h[k])[:, None]; H = h[k][:, None]
    return (2 * s**3 - 3 * s**2 + 1) * y[k] + (s**3 - 2 * s**2 + s) * H * m[k] + (-2 * s**3 + 3 * s**2) * y[k + 1] + (s**3 - s**2) * H * m[k + 1]
VEC = ("p", "pr", "s", "hd", "lh", "le", "rh", "re", "lf", "rf"); NUM = ("lt", "ly", "rt", "ry", "sl", "sr")
def cyc(x, y, t, L):   # a loop's curve runs on through its seam
    x = np.asarray(x, float); y = np.asarray(y, float); return pchip(np.concatenate([x[:-1] - L, x, x[1:] + L]), np.concatenate([y[:-1], y, y[1:]]), t)
def frames(keys, loop=False):
    fr = [k[0] for k in keys]; L = fr[-1]; t = np.arange(0, L + 1, dtype=float); C = {}
    f = (lambda y: cyc(fr, y, t, L)) if loop else (lambda y: pchip(fr, y, t))
    for v in VEC: C[v] = f([k[1][v] for k in keys])
    for v in NUM: C[v] = f([[k[1][v]] for k in keys])[:, 0]
    for sd in "lr":        # the hand's own turn, as a quaternion
        qs = []
        for _, k in keys:
            q = toq(frame(np.array(k[sd + "k"], float), np.array(k[sd + "b"], float)))
            if qs and np.dot(q, qs[-1]) < 0: q = -q
            qs.append(q)
        Q = f(qs); M = [tom(q) for q in Q]; C[sd + "k"] = [m[:, 0] for m in M]; C[sd + "b"] = [m[:, 1] for m in M]
    return [{k: (C[k][i] if not np.isscalar(C[k][i]) else float(C[k][i])) for k in C} for i in range(len(t))]

CLIPS = {}
def clip(name, *keys, loop=False): CLIPS["Sig_Gloam_" + name] = (keys, loop)
from gloam_set import build
build(clip, K, mirror)

def main():
    hero, ubc, own_out, ubc_out = sys.argv[1:5]
    H, U = Rig(hero), Rig(ubc); sol = Solver(H); done = {}
    for name, (keys, loop) in CLIPS.items():
        sol.warn = {}; sol.tw = {}
        done[name] = [sol.solve(d) for d in frames(keys, loop)]
        if name[10:] in ("Stance", "Walk", "Run"): print("   shoulder", sol.top["l"].round(2), "arm", round(sol.fr["upperarm_l"][1] + sol.fr["lowerarm_l"][1], 2))
        print(f"{name}: {len(done[name]) - 1} frames" + ("  OUT OF REACH " + ", ".join(f"{k} {v * 100:.0f} cm" for k, v in sol.warn.items()) if sol.warn else ""))
    if len(sys.argv) > 5:
        pick = sys.argv[6].split(",") if len(sys.argv) > 6 else None; np.savez_compressed(sys.argv[5], **skin(H, {k: v for k, v in done.items() if not pick or k[10:] in pick}))
    done.pop("Sig_Gloam_Stance", None)               # only the pose he is sculpted in, for the pictures
    write(H, H, done, own_out); write(H, U, done, ubc_out)

def write(H, G, done, out):
    """The clips on skeleton G (its nodes only, no mesh). On the shared skeleton each turn is told from that skeleton's rest,
    the way the game's legacy path and the offline tools read it back (tear_check.mjs poseWorld: hero = D * clip)."""
    nodes = [{k: v for k, v in n.items() if k in ("name", "children", "translation", "rotation", "scale")} for n in G.j["nodes"]]
    j = {"asset": {"version": "2.0", "generator": "gloam_moves.py"}, "scene": 0, "scenes": [{"nodes": [i for i in range(len(nodes)) if i not in G.par]}], "nodes": nodes, "accessors": [], "bufferViews": [], "animations": []}
    b = bytearray(); times = {}
    for name, fr in done.items():
        n = len(fr); a = {"name": name, "channels": [], "samplers": []}
        if n not in times: times[n] = append(j, b, np.arange(n) / FPS, 5126, "SCALAR", True)
        def chan(node, path, arr, typ):
            a["samplers"].append({"input": times[n], "output": append(j, b, arr, 5126, typ), "interpolation": "LINEAR"}); a["channels"].append({"sampler": len(a["samplers"]) - 1, "target": {"node": node, "path": path}})
        for i in sorted(fr[0][0]):
            nm = H.names[i]; g = G.id[nm]; D = G.r[g] @ H.r[i].T; qs = []
            if G is not H and same(H, G, nm): D = np.eye(3)
            for loc, _ in fr:
                q = toq(D @ loc[i]); qs.append(-q if qs and np.dot(q, qs[-1]) < 0 else q)
            chan(g, "rotation", np.array(qs), "VEC4")
        i = H.id["pelvis"]; g = G.id["pelvis"]; D = G.r[g] @ H.r[i].T
        chan(g, "translation", np.array([G.t[g] + D @ (t - H.t[i]) for _, t in fr]), "VEC3"); j["animations"].append(a)
    save(out, j, b)
def same(H, G, nm):
    a, b = H.id[nm], G.id[nm]; q = abs(np.dot(toq(H.r[a]), toq(G.r[b]))); return 2 * np.degrees(np.arccos(min(1, q))) < .5 and np.linalg.norm(H.t[a] - G.t[b]) < 2e-3

def skin(H, done):
    n = next(i for i, x in enumerate(H.j["nodes"]) if "skin" in x); pr = H.j["meshes"][H.j["nodes"][n]["mesh"]]["primitives"][0]; A = pr["attributes"]; sk = H.j["skins"][0]
    P, J, W = (np.asarray(acc(H.j, H.b, A[k])) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0")); J = J.astype(int); ib = acc(H.j, H.b, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    P = np.c_[P, np.ones(len(P))]; out = {"tri": acc(H.j, H.b, pr["indices"]).reshape(-1, 3).astype(int), "uv": acc(H.j, H.b, A["TEXCOORD_0"])}
    for name, fr in done.items():
        V = []
        for loc, tl in fr:
            pos, R = H.fk(loc, tl); M = np.zeros((len(sk["joints"]), 4, 4)); M[:, 3, 3] = 1
            for k, jn in enumerate(sk["joints"]): M[k, :3, :3] = R[jn]; M[k, :3, 3] = pos[jn]
            M = M @ ib; V.append(sum(W[:, k:k + 1] * np.einsum("nij,nj->ni", M[J[:, k]], P)[:, :3] for k in range(4)).astype(np.float32))
        out[name] = np.array(V)
    return out

if __name__ == "__main__": main()
