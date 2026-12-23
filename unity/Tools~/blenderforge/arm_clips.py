"""Vorgrim's own fall, for a hero with a greatsword: the body of one clip, the weapon arm of another, handed over part way.
Vorgrim (build 51198775687): Death01 swings the sword arm across his chest while he drops, so the point went into the breastplate in
19 of 65 frames; Sig_Ilsabet_Death holds the arm out and stays clear, but leaves the blade 45 cm in the air once he lies still. The
new clip is Death01 with the right arm taken from Ilsabet's until he is down, then eased over to Death01's, which lies on the floor.
The clip is APPENDED to ubc_anims.glb (new data for the arm's bones only, every other channel shares Death01's data), so no other clip
changes by a byte. merge_clips.mjs drops every Sig_ clip it is not given, so after the clip file is rebuilt
or merged, run this again; a clip that exists is rewritten in place.
    python arm_clips.py [CLIPS.glb] [OUT.glb]
"""
import os, re, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import glb_io as G
JOBS = [
    # base clip, arm source, new clip, arm bones, seconds the arm goes over from the source to the base clip's own, then the stretch
    # that is evened out (fades in over the first two, out over the last two) and by how many frames: the source arm jumps from 2 to
    # 14 m/s at the blade's tip in one frame as the body drops
    ("Death01", "Sig_Ilsabet_Death", "Sig_Vorgrim_Death", r"^(clavicle|upperarm|lowerarm|hand|index|middle|ring|pinky|thumb).*_r$", (0.80, 1.30), (0.45, 0.65, 0.95, 1.20), 2.5),
]
a = sys.argv[1:]; f = a[0] if a else os.path.join(HERE, "..", "models", "ubc_anims.glb"); out = a[1] if len(a) > 1 else f
j, b = G.load(f); b = bytearray(b); names = [n.get("name", "") for n in j["nodes"]]
clip = lambda n: next((x for x in j["animations"] if x["name"] == n), None)
def track(an, node):
    c = next((c for c in an["channels"] if c["target"]["node"] == node and c["target"]["path"] == "rotation"), None)
    if c is None: return None
    s = an["samplers"][c["sampler"]]; return G.acc(j, b, s["input"]).astype(float).ravel(), G.acc(j, b, s["output"]).astype(float)
def at(tr, t):
    T, Q = tr; k = int(np.clip(np.searchsorted(T, t, side="right") - 1, 0, len(T) - 1)); m = min(k + 1, len(T) - 1)
    return slerp(Q[k], Q[m], 0 if m == k else float(np.clip((t - T[k]) / (T[m] - T[k]), 0, 1)))
def slerp(p, q, u):
    p, q = p / np.linalg.norm(p), q / np.linalg.norm(q); d = float(p @ q)
    if d < 0: q, d = -q, -d
    if d > 0.9995: r = p + (q - p) * u; return r / np.linalg.norm(r)
    w = np.arccos(d); return (np.sin((1 - u) * w) * p + np.sin(u * w) * q) / np.sin(w)
for BASE, ARM, NEW, BONES, (t0, t1), soft, sig in JOBS:
    base, arm, have = clip(BASE), clip(ARM), clip(NEW)
    an = have or {"name": NEW, "channels": [{"sampler": c["sampler"], "target": dict(c["target"])} for c in base["channels"]], "samplers": [dict(s) for s in base["samplers"]]}
    n = 0
    for c in an["channels"]:
        node = c["target"]["node"]
        if c["target"]["path"] != "rotation" or not re.match(BONES, names[node]): continue
        B, A = track(base, node), track(arm, node)
        if A is None: continue
        Q = []
        for t, q in zip(*B):
            u = float(np.clip((t - t0) / (t1 - t0), 0, 1)); r = slerp(at(A, t), q, u * u * (3 - 2 * u))
            Q.append(-r if Q and Q[-1] @ r < 0 else r)
        Q = np.asarray(Q); T = B[0]; dt = float(np.median(np.diff(T))); E = Q.copy()
        for k, t in enumerate(T):
            u = float(np.interp(t, soft, (0, 1, 1, 0)))
            if u > 0:
                w = np.exp(-0.5 * ((T - t) / (sig * dt)) ** 2); m = (Q * w[:, None]).sum(0); E[k] = slerp(Q[k], m, u)
        Q = np.asarray(E, np.float32); s = an["samplers"][c["sampler"]]; n += 1
        if have:
            ac = j["accessors"][s["output"]]; bv = j["bufferViews"][ac["bufferView"]]; o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0)
            b[o:o + Q.nbytes] = Q.tobytes(); continue
        while len(b) % 4: b.append(0)
        off = len(b); b += Q.tobytes()
        j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": Q.nbytes})
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(Q), "type": "VEC4"})
        s["output"] = len(j["accessors"]) - 1
    if not have: j["animations"].append(an)
    print(f"[arm_clips] {NEW}: {n} arm tracks of {ARM} on {BASE}, handed over {t0:.2f}-{t1:.2f} s")
j["buffers"][0]["byteLength"] = len(b); G.save(out, j, b); print(f"[arm_clips] {len(j['animations'])} clips in {os.path.basename(out)}")
