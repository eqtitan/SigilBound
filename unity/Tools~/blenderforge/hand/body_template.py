"""Template body: the CC0 base body with proportion and face settings, on the game's 65-joint skeleton (free, 2026-12-22).

    python body_template.py OUT_DIR

Writes OUT_DIR/<name>.glb for every entry of BUILDS (same mesh, weights and UVs as the base; moved vertices and joints) and
OUT_DIR/scene.npz (the bodies posed by the game's clips) for render_template.py.
"""
import sys, os, json, struct, copy, numpy as np
BF = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")); sys.path.insert(0, BF); import glb_io as g
UBC = os.path.join(BF, "../../../godot/models/ubc/universal-base-characters")
# body settings, 1 = as the base. height scales everything last.
D0 = dict(height=1., head=1., neck=1., neck_w=1., shoulders=1., chest_w=1., chest_d=1., waist_w=1., waist_d=1., hips_w=1., hips_d=1., torso=1.,
          arm=1., arm_w=1., hand=1., leg=1., thigh_w=1., calf_w=1., foot=1.,
          jaw=0., chin=0., cheeks=0., nose=0., nose_w=0., eyes=0., lips=0., brow=0.)          # face settings in mm
BUILDS = {
 "base": ("Female", {}),
 "athletic": ("Female", dict(height=1.02, shoulders=1.10, chest_w=1.06, chest_d=1.02, waist_w=1.10, waist_d=1.10, hips_w=.95, arm_w=1.14, thigh_w=1.0, calf_w=1.05, neck_w=1.05, head=.98, jaw=2.5, chin=1, nose=1, lips=-1, brow=-1.5)),
 "heavy": ("Female", dict(height=1.05, head=.95, shoulders=1.28, chest_w=1.24, chest_d=1.28, waist_w=1.42, waist_d=1.45, hips_w=1.16, hips_d=1.18, arm_w=1.42, hand=1.14, thigh_w=1.18, calf_w=1.22, foot=1.10, neck_w=1.28, jaw=7, chin=3, cheeks=3, nose_w=2.5, brow=-2)),
 "slim": ("Female", dict(height=1.06, head=.93, shoulders=.95, chest_w=.92, chest_d=.92, waist_w=.95, hips_w=.90, arm=1.05, arm_w=.86, leg=1.08, thigh_w=.88, calf_w=.88, neck=1.12, neck_w=.9, jaw=-4, chin=3, cheeks=1.5, nose=2, eyes=1)),
 "short": ("Female", dict(height=.80, head=1.24, shoulders=1.12, chest_w=1.12, chest_d=1.15, waist_w=1.34, waist_d=1.32, hips_w=1.10, arm=.92, arm_w=1.26, hand=1.16, leg=.84, thigh_w=1.14, calf_w=1.22, foot=1.14, neck=.8, neck_w=1.2, jaw=5, chin=-2, cheeks=4, nose_w=2.5, eyes=1.5)),
 "male": ("Male", {}),
 "male_heavy": ("Male", dict(height=1.05, head=.94, shoulders=1.18, chest_w=1.16, chest_d=1.20, waist_w=1.24, waist_d=1.28, arm_w=1.28, hand=1.1, thigh_w=1.15, calf_w=1.15, neck_w=1.2)),
}
POSES = [("Idle_Loop", .3), ("Sword_Attack", .42), ("Crouch_Idle_Loop", .5), ("Hit_Kneel", .55), ("Jog_Fwd_Loop", .30)]

class Body:
    def __init__(s, sex):
        p = os.path.join(UBC, f"Regular_{sex}_FullBody.gltf"); s.j = json.load(open(p)); s.b = bytearray(open(os.path.join(UBC, s.j["buffers"][0]["uri"]), "rb").read())
        j, b = s.j, bytes(s.b); s.parts = []
        for m in j["meshes"]:
            a = m["primitives"][0]["attributes"]; W = g.acc(j, b, a["WEIGHTS_0"]).astype(float)
            s.parts.append(dict(name=m["name"], pos=a["POSITION"], V=g.acc(j, b, a["POSITION"]), J=g.acc(j, b, a["JOINTS_0"]).astype(int), W=W / W.sum(1, keepdims=True), F=g.acc(j, b, m["primitives"][0]["indices"]).reshape(-1, 3).astype(int)))
        sk = j["skins"][0]; s.sk = sk; s.joints = sk["joints"]; s.IBM = g.acc(j, b, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        s.names = [n.get("name", "") for n in j["nodes"]]; s.jn = [s.names[k] for k in s.joints]; s.rest = [g.node_trs(n) for n in j["nodes"]]
        s.parent = {c: i for i, n in enumerate(j["nodes"]) for c in n.get("children", [])}; s.order = []
        def visit(i):
            if i in s.order: return
            if i in s.parent: visit(s.parent[i])
            s.order.append(i)
        for i in range(len(j["nodes"])): visit(i)
        s.B = np.linalg.inv(s.IBM); s.legr = 1.
        s.par = [s.joints.index(s.parent[k]) if s.parent.get(k) in s.joints else -1 for k in s.joints]
        G = s.globals_(s.rest); s.binderr = max(np.abs(G[k] - s.B[i]).max() for i, k in enumerate(s.joints))
    def globals_(s, L):
        G = [None] * len(L)
        for i in s.order: m = g.trs(*L[i]); G[i] = G[s.parent[i]] @ m if i in s.parent else m
        return G
    def face(s, d):
        """soft handles on the head, in bind space (x side, y up, z front); distances in mm"""
        V = s.parts[2]["V"]; eye = s.parts[1]["V"]; ey, ez = eye[:, 1].mean(), eye[:, 2].max(); ex = np.abs(eye[:, 0]).mean()
        f = V[(np.abs(V[:, 0]) < .004) & (V[:, 1] > ey - .13)]; nose = f[(f[:, 1] < ey - .01) & (f[:, 1] > ey - .06)]; nose = nose[nose[:, 2].argmax()]
        low = f[(f[:, 1] < nose[1] - .035) & (f[:, 2] > nose[2] - .045)]; chin = low[low[:, 1].argmin()]; my = nose[1] - .45 * (nose[1] - chin[1])
        H = [((sx * .052, chin[1] + .022, nose[2] - .070), .026, (sx * d["jaw"], 0, 0)) for sx in (-1, 1)] + [((0, chin[1], nose[2] - .02), .020, (0, -d["chin"], d["chin"] * .5))]
        H += [((sx * .050, ey - .035, nose[2] - .045), .020, (sx * d["cheeks"], 0, d["cheeks"] * .4)) for sx in (-1, 1)] + [(tuple(nose), .011, (0, -d["nose"] * .3, d["nose"]))]
        H += [((sx * .014, nose[1] - .002, nose[2] - .012), .008, (sx * d["nose_w"], 0, 0)) for sx in (-1, 1)] + [((0, my, nose[2] - .012), .014, (0, 0, d["lips"]))]
        H += [((sx * ex, ey + .018, ez), .014, (0, d["brow"], 0)) for sx in (-1, 1)]
        for p in s.parts:
            P = p["V"]; M = np.zeros_like(P)
            for c, r, m in H: M += np.exp(-((P - np.array(c)) ** 2).sum(1) / (2 * r * r))[:, None] * np.array(m) * .001
            for sx in (-1, 1):
                q = P - np.array([sx * ex, ey, ez]); M += q * (d["eyes"] * .001 / .015) * np.exp(-(q ** 2).sum(1) / (2 * .016 ** 2))[:, None]
            p["V"] = P + M
    def shape(s, over):
        d = {**D0, **over}; s.d = d; s.face(d); X = s.B[:, :3, 3].copy(); ch = {n: i for i, n in enumerate(s.jn)}; nJ = len(s.jn); S = np.zeros((nJ, 3, 3))
        def axis(a, b, ln, w): v = X[ch[b]] - X[ch[a]]; v /= np.linalg.norm(v); A = np.outer(v, v); return w * (np.eye(3) - A) + ln * A
        for i, n in enumerate(s.jn):
            e = "_l" if n.endswith("_l") else "_r"
            if n == "Head": S[i] = np.eye(3) * d["head"]
            elif n == "neck_01": S[i] = np.diag([d["neck_w"], d["neck"], d["neck_w"]])
            elif n == "spine_03": S[i] = np.diag([d["chest_w"], d["torso"], d["chest_d"]])
            elif n == "spine_02": S[i] = np.diag([(d["chest_w"] + d["waist_w"]) / 2, d["torso"], (d["chest_d"] + d["waist_d"]) / 2])
            elif n == "spine_01": S[i] = np.diag([d["waist_w"], d["torso"], d["waist_d"]])
            elif n == "pelvis": S[i] = np.diag([d["hips_w"], 1, d["hips_d"]])
            elif n.startswith("clavicle"): S[i] = np.diag([d["shoulders"], (1 + d["arm_w"]) / 2, (d["chest_d"] + d["arm_w"]) / 2])
            elif n.startswith("upperarm"): S[i] = axis(n, "lowerarm" + e, d["arm"], d["arm_w"])
            elif n.startswith("lowerarm"): S[i] = axis(n, "hand" + e, d["arm"], (1 + 2 * d["arm_w"]) / 3 if d["arm_w"] > 1 else d["arm_w"])
            elif n.startswith("thigh"): S[i] = axis(n, "calf" + e, d["leg"], d["thigh_w"])
            elif n.startswith("calf"): S[i] = axis(n, "foot" + e, d["leg"], d["calf_w"])
            elif n.startswith(("foot", "ball")): S[i] = np.eye(3) * d["foot"]
            elif n == "root": S[i] = np.eye(3)
            else: S[i] = np.eye(3) * d["hand"]
        Y = X.copy()
        for i in range(nJ):                                    # the joint list runs parent first
            if s.par[i] >= 0: assert s.par[i] < i; Y[i] = Y[s.par[i]] + S[s.par[i]] @ (X[i] - X[s.par[i]])
        floor0 = min(p["V"][:, 1].min() for p in s.parts)
        for p in s.parts:
            o = np.zeros_like(p["V"])
            for k in range(4): J = p["J"][:, k]; o += p["W"][:, k:k + 1] * (Y[J] + np.einsum("nij,nj->ni", S[J], p["V"] - X[J]))
            p["V"] = o
        dy = floor0 - min(p["V"][:, 1].min() for p in s.parts); r = [i for i, n in enumerate(s.jn) if n != "root"]; Y[r, 1] += dy; h = d["height"]
        for p in s.parts: p["V"][:, 1] += dy; p["V"] *= h
        Y *= h; s.legr = Y[ch["pelvis"], 1] / X[ch["pelvis"], 1]
        for i, k in enumerate(s.joints):
            s.B[i, :3, 3] = Y[i]; t, q, sc = s.rest[k]
            if s.par[i] >= 0: s.rest[k] = ((np.linalg.inv(s.B[s.par[i]]) @ s.B[i])[:3, 3], q, sc)
        s.IBM = np.linalg.inv(s.B); return s
    def save(s, path):
        j = copy.deepcopy(s.j); b = s.b[:]
        def put(ai, A):
            a = j["accessors"][ai]; bv = j["bufferViews"][a["bufferView"]]; o = bv.get("byteOffset", 0) + a.get("byteOffset", 0); w = A.shape[1] * 4; st = bv.get("byteStride", w)
            for r, row in enumerate(A.astype("<f4")): b[o + r * st:o + r * st + w] = row.tobytes()
        for p in s.parts: put(p["pos"], p["V"]); a = j["accessors"][p["pos"]]; a["min"], a["max"] = p["V"].min(0).tolist(), p["V"].max(0).tolist()
        put(s.sk["inverseBindMatrices"], s.IBM.transpose(0, 2, 1).reshape(-1, 16))
        for k in s.joints:
            n = j["nodes"][k]; assert "matrix" not in n; n["translation"] = [float(x) for x in s.rest[k][0]]
        j["buffers"][0].pop("uri", None); j.pop("images", None); j.pop("textures", None)
        for m in j.get("materials", []): [m.pop(k, None) for k in ("normalTexture", "occlusionTexture", "emissiveTexture", "extensions")]; m["pbrMetallicRoughness"] = dict(baseColorFactor=[.6, .56, .52, 1], metallicFactor=0, roughnessFactor=.7)
        g.save(path, j, bytes(b))
    def locals_(s, C, clip, u):
        ch, dur = C.clips[clip]; x = u * dur; L = []
        for i, nm in enumerate(s.names):
            t1, r1, s1 = s.rest[i]
            if nm not in ch or nm not in C.rest: L.append((t1, r1, s1)); continue
            t0, r0, _ = C.rest[nm]; c = ch[nm]; q = C.sample(*c["rotation"], x, True) if "rotation" in c else r0; p = C.sample(*c["translation"], x, False) if "translation" in c else t0
            Dq = g.qmul(r1, g.qinv(r0)); rq = g.qmul(Dq, q); L.append((t1 + g.qmat(Dq) @ (p - t0) * (s.legr if nm == "pelvis" else 1), rq / np.linalg.norm(rq), s1))
        return L
    def mats(s, C, clip, u): G = s.globals_(s.locals_(C, clip, u)); return np.stack([G[k] @ s.IBM[i] for i, k in enumerate(s.joints)])
    def pose(s, C, clip, u): M = s.mats(C, clip, u); return [skin(M, p['V'], p['J'], p['W']) for p in s.parts]

def skin(M, V, J, W):
    o = np.zeros_like(V)
    for k in range(J.shape[1]): m = M[J[:, k]]; o += W[:, k:k + 1] * (np.einsum('nij,nj->ni', m[:, :3, :3], V) + m[:, :3, 3])
    return o

REG = ["head", "torso", "arms", "hands", "legs", "feet"]
def region(n): return 0 if n in ("Head", "neck_01") else 1 if n.startswith(("spine", "pelvis", "clavicle", "root")) else 2 if n.startswith(("upperarm", "lowerarm")) else 4 if n.startswith(("thigh", "calf")) else 5 if n.startswith(("foot", "ball")) else 3
def stretch(b, A, Bv):
    """share of the body's area whose edges grow more than 1.7 times against the rest pose"""
    p = b.parts[2]; F = p["F"]; e = lambda V: np.stack([np.linalg.norm(V[F[:, i]] - V[F[:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
    a = np.linalg.norm(np.cross(A[F[:, 1]] - A[F[:, 0]], A[F[:, 2]] - A[F[:, 0]]), axis=1); return float(a[(e(Bv) / np.maximum(e(A), .002)).max(1) > 1.7].sum() / a.sum())
if __name__ == "__main__":
    OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); C = g.Clips(os.path.join(BF, "../models/ubc_anims.glb")); sc = {}
    for name, (sex, over) in BUILDS.items():
        b = Body(sex); assert b.binderr < 2e-3, b.binderr; raw = [p["V"].copy() for p in b.parts]; b.shape(over)
        if not over: assert max(np.abs(p["V"] - r).max() for p, r in zip(b.parts, raw)) < 1e-6
        b.save(os.path.join(OUT, name + ".glb")); V = b.parts[2]["V"]; rg = np.array([region(n) for n in b.jn])[b.parts[2]["J"][np.arange(len(V)), b.parts[2]["W"].argmax(1)]]; F = b.parts[2]["F"]; fr = np.sort(rg[F], 1)[:, 1]
        h = max(p["V"][:, 1].max() for p in b.parts); st = []
        for i, p in enumerate(b.parts): sc[f"{name}|F{i}"] = p["F"]; sc[f"{name}|bind|{i}"] = p["V"]
        sc[f"{name}|reg"] = fr
        for c, u in POSES:
            P = b.pose(C, c, u); st.append(f"{c} {100 * stretch(b, V, P[2]):.1f}%")
            for i, q in enumerate(P): sc[f"{name}|{c}|{i}"] = q
        print(f"[body] {name:10s} {h:.2f} m, {sum(len(p['F']) for p in b.parts)} tris (" + ", ".join(f"{r} {(fr == i).sum()}" for i, r in enumerate(REG)) + ") stretched area: " + ", ".join(st))
        if name in ("base", "athletic", "heavy", "slim", "short"):
            for f in range(125):
                t = f / 25; c, u = ("Jog_Fwd_Loop", (t / C.clips["Jog_Fwd_Loop"][1]) % 1) if t < 1.6 else ("Sword_Attack", min((t - 1.6) / C.clips["Sword_Attack"][1], 1)) if t < 1.6 + C.clips["Sword_Attack"][1] else ("Crouch_Idle_Loop", ((t - 1.6) / C.clips["Crouch_Idle_Loop"][1]) % 1)
                for i, q in enumerate(b.pose(C, c, u)): sc[f"{name}|v{f}|{i}"] = q.astype("f4")
    np.savez(os.path.join(OUT, "scene.npz"), **sc)
