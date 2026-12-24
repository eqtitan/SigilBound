"""Stage 5: held things keep clear of the hero's own body in every move (free, 2026-12-23).

    python arm_clear.py HERO.glb CONFIG.json [--measure] [CLIPS.glb [OUT.glb]]

Measures, on every frame, how deep the held things go into the head, trunk and legs (a distance field per bone in the hero's own bind
shape, so it is her real hair and plates, not a ball), then finds the smallest turn of the shoulder and elbow that clears them, evens it out over
time and writes the clip as Sig_<Hero>_<Move>, appended to the clip file: only the turned arm bones get new data, every other channel
shares the shared clip's, and no other clip changes by a byte. A clip that exists is written again in place.
merge_clips.mjs drops every Sig_ clip it is not given: run this again after the clip file is rebuilt or merged.
CONFIG: {"hero", "arms": {"l": {"prop": "shield bone"}, "r": {...}}, "margin": cm, "clips": {"Jog_Fwd_Loop": "Run", ...}}
"""
import sys, os, json, numpy as np
from scipy.spatial import cKDTree
from scipy.optimize import minimize
from scipy.ndimage import gaussian_filter1d, maximum_filter1d
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..")); import glb_io as g
ZONES = {"head": ("Head", "neck_01"), "trunk": ("spine_03", "clavicle_l", "clavicle_r"), "waist": ("spine_01", "spine_02", "pelvis"), "thigh_l": ("thigh_l",), "thigh_r": ("thigh_r",), "calf_l": ("calf_l",), "calf_r": ("calf_r",)}

def rotvec(v): a = np.linalg.norm(v); return np.array([0, 0, 0, 1.]) if a < 1e-9 else np.r_[v / a * np.sin(a / 2), np.cos(a / 2)]
class Rig:
    def __init__(s, path, clips, cfg):
        h = s.h = g.Hero(path); s.cfg = cfg; s.C = clips; s.i = {n: k for k, n in enumerate(h.names)}; s.ji = {n: k for k, n in enumerate(h.jnames)}; dom = np.array(h.jnames)[h.J[np.arange(len(h.V)), h.W.argmax(1)]]; s.prop = {}
        V, N, F = h.V, h.N, h.F; wid = g.weld(V); comp = g.components(F, wid); vc = np.zeros(len(V), int); vc[F.ravel()] = np.repeat(comp, 3); held = np.zeros(len(V), bool)
        for a, q in cfg["arms"].items():                          # a held thing: whole loose pieces that reach far from their bone
            b = q["bone"]; o = np.linalg.inv(h.IBM[s.ji[b]])[:3, 3]; m = np.zeros(len(V), bool)
            for c in np.unique(vc[dom == b]):
                w = vc == c; lo, hi = V[w].min(0), V[w].max(0)
                if (dom[w] == b).all() and np.linalg.norm(hi - lo) > q.get("size", .12) and np.linalg.norm(V[w] - o, axis=1).max() > q.get("reach", .30): m |= w
            for extra in q.get("near", []): pass
            P = V[m]; held |= m; k = np.unique(np.round(P / .022).astype(int), axis=0, return_index=True)[1]; s.prop[a] = P[k]; print(f"[arm] {a}: {m.sum()} vertices held on {b}, {len(k)} points, size {np.round(P.max(0) - P.min(0), 2)}")
        s.zone = {}
        T = V[F]; A = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) / 2; rng = np.random.default_rng(1); fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
        for z, bones in ZONES.items():
            f = np.isin(dom[F], bones).all(1) & ~held[F].any(1)
            if not f.any(): continue
            idx = np.where(f)[0]; n = np.maximum(1, (A[idx] / .006 ** 2).astype(int)); t = np.repeat(idx, n); u, v = rng.random(len(t)), rng.random(len(t)); w = u + v > 1; u[w], v[w] = 1 - u[w], 1 - v[w]; p = T[t, 0] + u[:, None] * (T[t, 1] - T[t, 0]) + v[:, None] * (T[t, 2] - T[t, 0]); c = p.mean(0)
            s.zone[z] = s.field(p, bones[0])
        s.memo = {}; s.disc = None                                 # a round shield: centre, normal away from the arm, radius, in the shape's own space
        if cfg.get("shield"):
            P = s.prop[cfg["shield"]]; c = (P.min(0) + P.max(0)) / 2; n = np.linalg.svd(P - P.mean(0))[2][2]; o = np.linalg.inv(h.IBM[s.ji[cfg["arms"][cfg["shield"]]["bone"]]])[:3, 3]; n = n * np.sign(n @ (P.mean(0) - o)); c = c + n * (np.median((P - c) @ n)); s.disc = c, n, np.linalg.norm(P - c, axis=1).max()
    def field(s, p, bone, step=.012, pad=.10):
        """filled solid, not a skin: outside is what can be reached from the edge of the box without crossing the surface"""
        from scipy.ndimage import label, binary_dilation, distance_transform_edt, binary_closing, binary_erosion
        lo = p.min(0) - pad; n = np.ceil((p.max(0) + pad - lo) / step).astype(int) + 1; G = np.zeros(n, bool); G[tuple(np.round((p - lo) / step).astype(int).T)] = True; G = binary_closing(G, iterations=4)
        lab, _ = label(~G); solid = lab != lab[0, 0, 0]; d = (distance_transform_edt(~solid) - distance_transform_edt(solid)) * step; return bone, lo, step, d
    def local(s, clip, u):
        L = []; ch, dur = s.C.clips[clip]; x = u * dur; rise = s.ground(clip)
        for i, nm in enumerate(s.h.names):
            t1, r1, s1 = s.h.rest[i]
            if nm not in ch or nm not in s.C.rest or nm in ("root", "Armature"): L.append([t1, r1, s1]); continue
            t0, r0, _ = s.C.rest[nm]; c = ch[nm]; q = s.C.sample(*c["rotation"], x, True) if "rotation" in c else r0; q = s.held(clip, nm, q); k = s.look(clip, nm); q = q if k is None else g.qmul(q, k); p = s.C.sample(*c["translation"], x, False) if "translation" in c else t0; p = p + np.interp(u, np.linspace(0, 1, len(rise)), rise) * s.up() if rise is not None and nm == "pelvis" else p; D = g.qmul(r1, g.qinv(r0)); r = g.qmul(D, q); L.append([t1 + g.qmat(D) @ (p - t0), r / np.linalg.norm(r), s1])
        return L
    def ground(s, clip):
        """"ground": [clips]: his hips rise until neither trunk, head nor legs go under the floor, and the arms are cleared from there. A short body
        in a fall made for a tall one lay 30 cm deep; the game lifts the trunk, but its leg rule then put the shins back where the clip had them.
        In "feet" too: only the legs are written onto the floor (lying on his belly, where the trunk needs more), the game lifts the rest"""
        if clip not in s.cfg.get("ground", []): return None
        if clip not in s.memo: s.memo[clip] = None; s.memo[clip] = feet(s, clip, -.012, 61, None)
        return s.memo[clip]
    def held(s, clip, nm, q):
        """"hold": {clip: {arm: other clip}}: that arm keeps the other clip's first pose, where the shared move takes a held blade behind the head"""
        o = s.cfg.get("hold", {}).get(clip, {}).get(nm[-1]) if nm[:-2] in ("clavicle", "upperarm", "lowerarm", "hand") else None
        return q if o is None else s.C.sample(*s.C.clips[o][0][nm]["rotation"], 0., True)
    def look(s, clip, nm):
        """"look": {clip: degrees}: the chin up by so much, half in the neck, where a shared move bows a low helm over the face"""
        a = s.cfg.get("look", {}).get(clip, 0) if nm in ("neck_01", "Head") else 0
        return rotvec(s.h.IBM[s.ji[nm]][:3, :3] @ np.array([-np.radians(a / 2), 0, 0])) if a else None
    def up(s):
        """one metre up in the world, as a step of the pelvis translation of a shared clip"""
        k = s.i["pelvis"]; G = s.h.globals_(s.h.rest)[s.h.parent[k]][:3, :3]; D = g.qmat(g.qmul(s.h.rest[k][1], g.qinv(s.C.rest["pelvis"][1]))); return np.linalg.inv(G @ D) @ np.array([0, 1., 0])
    def chain(s, L):
        return s.h.globals_(L)
    def deep(s, G, a, th, L, zones=None, floor=True, disc=None):
        """depth (m, positive = inside the margin) of each held point, with the arm turned by th: shoulder rotation vector (3), elbow twist and bend (2)"""
        up, lo, ha = [s.i[f"{n}_{a}"] for n in ("upperarm", "lowerarm", "hand")]; par = s.h.parent[up]; M = G[par] @ g.trs(L[up][0], g.qmul(L[up][1], rotvec(th[:3])), L[up][2]); M = M @ g.trs(L[lo][0], g.qmul(L[lo][1], rotvec(np.array([th[4], th[3], 0]))), L[lo][2]); b = s.cfg["arms"][a]["bone"]
        if b.startswith("hand"): M = M @ g.trs(L[ha][0], g.qmul(L[ha][1], rotvec(np.array([th[5], 0, th[6]])) if len(th) > 5 else L[ha][1]), L[ha][2])
        P = s.prop[a] @ (M @ s.h.IBM[s.ji[b]])[:3, :3].T + (M @ s.h.IBM[s.ji[b]])[:3, 3]; out = {}
        for z, (bone, l0, st, d) in s.zone.items():
            I = np.linalg.inv(G[s.i[bone]] @ s.h.IBM[s.ji[bone]]); q = (P @ I[:3, :3].T + I[:3, 3] - l0) / st; k = np.floor(q).astype(int); ok = ((k >= 0) & (k < np.array(d.shape) - 1)).all(1); v = np.full(len(P), .1)
            if ok.any():
                k, f = k[ok], q[ok] - k[ok]; e = 0
                for c in range(8): o = np.array([c & 1, c >> 1 & 1, c >> 2 & 1]); e = e + np.prod(np.where(o, f, 1 - f), 1) * d[tuple((k + o).T)]
                v[ok] = e
            out[z] = -v
        out["floor"] = -P[:, 1]; S = M @ s.h.IBM[s.ji[b]]
        if s.disc and a == s.cfg["shield"]: out["disc"] = S[:3, :3] @ s.disc[0] + S[:3, 3], S[:3, :3] @ s.disc[1]
        if disc is not None:                                      # the other hand's blade stays on its own side of the shield
            q = P - disc[0]; e = q @ disc[1]; hilt = np.sign(e[np.linalg.norm(P - M[:3, 3], axis=1).argmin()]); rad = np.linalg.norm(q - e[:, None] * disc[1], axis=1); out["shield"] = np.minimum(.03 - hilt * e, s.disc[2] + .02 - rad)
        return out

def sweep(r, clip, fps=30):
    """per arm: frames x zones, the deepest point in cm (positive = that far inside)"""
    n = max(2, int(round(r.C.clips[clip][1] * fps))) + 1; out = {a: [] for a in r.prop}
    for f in range(n):
        L = r.local(clip, f / (n - 1)); G = r.chain(L)
        for a in r.prop: d = r.deep(G, a, np.zeros(5), L); out[a].append([100 * d[z].max() for z in list(r.zone) + ["floor"]])
    return {a: np.array(v) for a, v in out.items()}
def solve(r, clip, fps=30, log=print):
    """per arm and frame the shoulder rotation vector (3), forearm twist and elbow bend (2), for a held sword also the wrist (2, at most 40 degrees), as small and as smooth as clears her"""
    from scipy.optimize import least_squares
    dur = r.C.clips[clip][1]; n = max(2, int(round(dur * fps))) + 1; loop = "Loop" in clip; mar = r.cfg.get("margin", 1.5) / 100; res = {}; LL = [r.local(clip, f / (n - 1)) for f in range(n)]; GG = [r.chain(L) for L in LL]; fall = clip in r.cfg.get("floor", []); up = r.cfg.get("upright", {}).get(clip); SH = [None] * n
    for a in sorted(r.prop, key=lambda a: a != r.cfg.get("shield")):
        if clip not in r.cfg["arms"][a].get("only", [clip]): continue
        zs = list(r.zone) + (["shield"] if r.disc and a != r.cfg["shield"] else []); lean = lambda d: max(0, d["disc"][1][1] - up) if up is not None and "disc" in d else 0.
        m = 7 if r.cfg["arms"][a]["bone"].startswith("hand") else 5; bend = np.array([1, 1, 1, .8, 1.3, 1.2, 1.2])[:m]; sigs = np.maximum([2.2, 2, 1.7, 1.4, 1.1, .9, .7], r.cfg.get("smooth", {}).get(clip, 0))
        def cost(th, f, ref, k):
            d = r.deep(GG[f], a, th, LL[f], disc=SH[f]); q = [np.sort(np.maximum(d[z] + (mar if z != "shield" else 0), 0))[-12:] * 60 for z in zs] + [[3 * lean(d)]]; w = [np.sort(np.maximum(d["floor"] + .005, 0))[-12:] * 60] if fall else []; return np.concatenate(q + w + [.35 * bend * th * (.3 if k else 1), k * (th - ref)])
        worst = lambda T: [max(d[z].max() for z in zs + (["floor"] if fall else [])) for f in range(n) for d in [r.deep(GG[f], a, T[f], LL[f], disc=SH[f])]]
        shield = lambda T: [r.deep(GG[f], a, T[f], LL[f])["disc"] for f in range(n)] if r.disc and a == r.cfg["shield"] else SH
        O = np.zeros((n, m)); base = worst(O); tilt = max(lean(r.deep(GG[f], a, O[f], LL[f])) for f in range(n))
        if max(base) < .008 and tilt < .1: SH = shield(O); continue
        T = np.zeros((n, m)); order = list(np.argsort(base)[::-1]); done = np.zeros(n, bool)
        for rnd in range(len(sigs)):
            ref = T.copy(); k = [0, 1, 1.5, 2, 2.5, 3, 3][rnd]
            for f in (order if rnd == 0 else range(n)):
                best = None; starts = [ref[f]] if rnd else [np.zeros(m)] + [T[q] for q in (f - 1, f + 1) if 0 <= q < n and done[q]] + ([np.array(v + (0,) * (m - 5)) for v in ((.5, 0, 0, 0, 0), (-.5, 0, 0, 0, 0), (0, 0, .5, 0, 0), (0, 0, -.5, 0, 0), (0, .6, 0, 0, 0), (0, -.6, 0, 0, 0), (0, 0, 0, .9, 0), (0, 0, 0, -.9, 0))] if not done.any() else [])
                for x0 in starts: q = least_squares(cost, x0, args=(f, ref[f], k), bounds=([-1.9] * 5 + [-.7] * (m - 5), [1.9] * 5 + [.7] * (m - 5)), max_nfev=14); best = q if best is None or q.cost < best.cost else best
                T[f] = best.x; done[f] = True
            T = gaussian_filter1d(T, sigs[rnd], axis=0, mode="wrap" if loop else "nearest")
            if loop: T[-1] = T[0] = (T[0] + T[-1]) / 2
        after = worst(T); res[a] = T; SH = shield(T); step = np.degrees(np.linalg.norm(np.diff(T, axis=0), axis=1)).max()
        log(f"[arm] {clip} {a}: deepest {100 * max(base):.1f} -> {100 * max(after):.1f} cm (frame {int(np.argmax(after))} of {n}); largest turn {np.degrees(np.linalg.norm(T, axis=1)).max():.0f} deg, largest step {step:.1f} deg a frame")
    return res
def feet(r, clip, sole=-.018, n=121, bones=("foot", "ball", "calf")):
    """how far (m) her hips must rise through a shared clip so that no foot or shin goes under the floor: the shared moves were made
    for longer or shorter legs, and Ult_DashStrike put her in the ground to the shins. n even steps over the clip"""
    was = r.memo.get(clip, 0); r.memo[clip] = None               # the shared move itself, without the rise of "ground"
    h = r.h; dom = np.array(h.jnames)[h.J[np.arange(len(h.V)), h.W.argmax(1)]]; m = np.isin(dom, [f"{b}_{a}" for b in bones for a in "lr"]) if bones else np.array([d.startswith(("pelvis", "spine", "neck", "Head", "thigh", "calf", "foot", "ball")) for d in dom]); V = np.c_[h.V[m], np.ones(m.sum())]; need = []
    for u in np.linspace(0, 1, n):
        G = r.chain(r.local(clip, u)); M = np.stack([G[r.i[k]] @ I for k, I in zip(h.jnames, h.IBM)]); need.append(max(0., sole - np.einsum("nk,nkj,nj->n", h.W[m], M[h.J[m]][:, :, 1], V).min()))
    r.memo.pop(clip) if isinstance(was, int) else r.memo.update({clip: was})
    return gaussian_filter1d(maximum_filter1d(np.array(need), 5, mode="nearest"), 1.5, mode="nearest")
def cached(r, clip, hero):
    """solve() kept beside the hero file; the key covers her shape, the solver and her settings, so a change solves again"""
    import hashlib, inspect, pickle
    key = hashlib.sha1(b"".join(np.round(x, 3).astype("f4").tobytes() for k in sorted(r.prop) for x in [r.prop[k]]) + b"".join(np.round(r.zone[z][3], 3).astype("f4").tobytes() for z in sorted(r.zone)) + "".join(inspect.getsource(x) for x in (Rig, solve)).encode() + repr(sorted((k, v) for k, v in r.cfg.items() if k not in ("clips", "measure", "grip", "smooth", "hold"))).encode() + f"{clip} {r.cfg.get('smooth', {}).get(clip, 0)} {r.cfg.get('hold', {}).get(clip)}".encode()).hexdigest()[:16]; f = f"{hero}.{clip}.{key}.pkl"
    if os.path.exists(f): return pickle.load(open(f, "rb"))
    out = solve(r, clip, log=lambda *x: print(*x, flush=True)); pickle.dump(out, open(f + ".tmp", "wb")); os.replace(f + ".tmp", f); return out
def evened(t0, low, t1, hand, rl, rh):
    """the forearm's roll about its own length, shared: half at the elbow, half at the wrist. The hand stays exactly where it was. A shared
    swing rolled 166 degrees at the elbow alone, and a bare elbow pinched to a point (Gorrum, 2026-12-24). Times and rotations of both bones, their rests"""
    roll = lambda q: 2 * np.arctan2(q[1], q[3]); e = np.unwrap([roll(g.qmul(g.qinv(rl), q)) for q in low]); w = np.unwrap([roll(g.qmul(q, g.qinv(rh))) for q in hand])
    e -= 2 * np.pi * np.round(np.median(e) / (2 * np.pi)); w -= 2 * np.pi * np.round(np.median(w) / (2 * np.pi)); f = (np.interp(t0, t1, w) - e) / 2; out = []
    for Q, a, first in ((low, f, True), (hand, np.interp(t1, t0, f), False)):
        O = []
        for q, x in zip(Q, a): y = g.qmul(q, rotvec(np.array([0, x, 0]))) if first else g.qmul(rotvec(np.array([0, -x, 0])), q); O.append(-y if O and O[-1] @ y < 0 else y)
        out.append(np.asarray(O))
    return out
def write(src, out, jobs, grip=None, held=lambda clip, nm, q: q, log=print, lift={}, look=lambda clip, nm: None, even=()):
    """jobs: new clip name -> (base clip, {arm: frames x 5 or 7}); appends or rewrites. grip: a clip whose
    first frame holds both hands closed; its fingers go into every new clip, since the shared ones open the hands around the sword
    (or {"l": clip, "r": clip}, a clip for each hand).
    lift: base clip -> (metres up over the clip, from feet(); the floor's up in the hips' own space)
    even: node name -> rest rotation, to share the forearm's roll between elbow and wrist (evened); "even": true in the json is both arms, "r" only the right (a shield would tip with its forearm)"""
    j, b = g.load(src); b = bytearray(b); names = [n.get("name", "") for n in j["nodes"]]; find = lambda n: next((x for x in j["animations"] if x["name"] == n), None); grips = grip if isinstance(grip, dict) else {"l": grip, "r": grip} if grip else {}; FIN = ("thumb", "index", "middle", "ring", "pinky")
    fist = {names[c["target"]["node"]]: g.acc(j, b, an["samplers"][c["sampler"]]["output"])[0].astype("<f4") for sd, clip in grips.items() for an in [find(clip)] for c in an["channels"] if c["target"]["path"] == "rotation" and names[c["target"]["node"]].startswith(FIN) and names[c["target"]["node"]].endswith("_" + sd)}; flat = {}
    def add(O):
        while len(b) % 4: b.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": O.nbytes}); b.extend(O.tobytes()); j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(O), "type": f"VEC{O.shape[1]}"}); return len(j["accessors"]) - 1
    for new, (base, T) in jobs.items():
        an0 = find(base); have = find(new)
        if have: j["animations"].remove(have)
        an = {"name": new, "channels": [dict(sampler=c["sampler"], target=dict(c["target"])) for c in an0["channels"]], "samplers": [dict(q) for q in an0["samplers"]]}
        for c in an["channels"]:
            nm = names[c["target"]["node"]]; a = nm[-1]
            if base in lift and nm == "pelvis" and c["target"]["path"] == "translation":
                q = an["samplers"][c["sampler"]]; t = g.acc(j, b, q["input"]).astype(float).ravel(); up, way = lift[base]; q["output"] = add((g.acc(j, b, q["output"]) + np.interp(t / t[-1], np.linspace(0, 1, len(up)), up)[:, None] * way).astype("<f4")); continue
            tilt = look(base, nm) if c["target"]["path"] == "rotation" else None
            if tilt is not None: q = an["samplers"][c["sampler"]]; q["output"] = add(np.asarray([g.qmul(x, tilt) for x in g.acc(j, b, q["output"]).astype(float)], "<f4")); continue
            hold = c["target"]["path"] == "rotation" and nm[:-2] in ("clavicle", "upperarm", "lowerarm", "hand") and held(base, nm, None)
            if c["target"]["path"] == "rotation" and nm in fist:
                q = an["samplers"][c["sampler"]]; k = (nm, j["accessors"][q["input"]]["count"])
                if k not in flat: flat[k] = add(np.tile(fist[nm], (k[1], 1)))
                q["output"] = flat[k]; continue
            if hold is not False and hold is not None and (nm.startswith("clavicle") or a not in T): q = an["samplers"][c["sampler"]]; q["output"] = add(np.tile(np.asarray(hold, "<f4"), (j["accessors"][q["input"]]["count"], 1))); continue
            if c["target"]["path"] != "rotation" or a not in T or nm[:-2] not in ("upperarm", "lowerarm", "hand") or (nm.startswith("hand") and T[a].shape[1] < 7): continue
            q = an["samplers"][c["sampler"]]; t = g.acc(j, b, q["input"]).astype(float).ravel(); Q = g.acc(j, b, q["output"]).astype(float); Q = Q if hold is None else np.tile(hold, (len(Q), 1)); th = np.stack([np.interp(t / t[-1] * (len(T[a]) - 1), np.arange(len(T[a])), T[a][:, k]) for k in range(T[a].shape[1])], 1); O = []
            for x, h in zip(Q, th): y = g.qmul(x, rotvec(h[:3] if nm.startswith("upper") else np.array([h[5], 0, h[6]]) if nm.startswith("hand") else np.array([h[4], h[3], 0]))); y /= np.linalg.norm(y); O.append(-y if O and O[-1] @ y < 0 else y)
            O = np.asarray(O, "<f4")
            q["output"] = add(O)
        for sd in [q for q in "lr" if "hand_" + q in even]:
            ch = {names[c["target"]["node"]]: an["samplers"][c["sampler"]] for c in an["channels"] if c["target"]["path"] == "rotation"}; two = [ch.get("lowerarm_" + sd), ch.get("hand_" + sd)]
            if None in two: continue
            (t0, q0), (t1, q1) = [(g.acc(j, b, q["input"]).astype(float).ravel(), g.acc(j, b, q["output"]).astype(float)) for q in two]
            for q, o in zip(two, evened(t0, q0, t1, q1, even["lowerarm_" + sd], even["hand_" + sd])): q["output"] = add(o.astype("<f4"))
        j["animations"].append(an)
    b = g.drop_unused(j, b); j["buffers"][0]["byteLength"] = len(b); g.save(out, j, b); log(f"[arm] {len(jobs)} clips written, {len(j['animations'])} in {os.path.basename(out)}")
if __name__ == "__main__":
    A = [x for x in sys.argv[1:] if not x.startswith("--")]; cfg = json.load(open(A[1])); src = A[2] if len(A) > 2 else os.path.join(HERE, "../../models/ubc_anims.glb"); r = Rig(A[0], g.Clips(src), cfg); zs = list(r.zone) + ["floor"]
    if "--measure" in sys.argv:
        print("[arm] deepest point in cm @ share of the clip, only where it goes in:")
        for c in cfg.get("measure", list(cfg["clips"])):
            if c not in r.C.clips: print("   ", c, "missing"); continue
            w = sweep(r, c); print(f"   {c:22s}" + "  ".join(f"{a}: " + (", ".join(f"{z} {v[:, k].max():.0f} @{v[:, k].argmax() / (len(v) - 1):.2f}" for k, z in enumerate(zs) if v[:, k].max() > .5) or "clear") for a, v in w.items()))
    else:
        from concurrent.futures import ProcessPoolExecutor
        H = cfg["hero"].capitalize(); todo = list(cfg["clips"].items())
        with ProcessPoolExecutor(int(os.environ.get("JOBS", 3))) as ex: R = list(ex.map(cached, [r] * len(todo), [c for c, _ in todo], [A[0]] * len(todo)))
        write(src, A[3] if len(A) > 3 else src, {f"Sig_{H}_{n}": (c, t) for (c, n), t in zip(todo, R)}, cfg.get("grip"), r.held, lift={c: (feet(r, c) if c in cfg.get("feet", []) else r.ground(c), r.up()) for c in {*cfg.get("feet", []), *cfg.get("ground", [])}}, look=r.look, even={n: r.C.rest[n][1] for sd in ("lr" if cfg.get("even") is True else cfg.get("even") or "") for n in ("lowerarm_" + sd, "hand_" + sd)})
