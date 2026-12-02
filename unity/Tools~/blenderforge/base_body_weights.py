"""Skin weights for an image-to-3D hero from the shared UBC base body (PLAN step 156, docs/sigilbound/art/BASE_BODY_PLAN.md).

Studio practice: garments copy their weights from a body that a rigger skinned once. The CC0 Quaternius Universal Base
Characters body (godot/models/ubc) is skinned on our exact 65-joint skeleton, so it is fitted to the hero's bind skeleton
(per-bone length along the bone, girth measured on the hero's mesh) and every hero vertex takes the weights of the nearest
points of the fitted body's surface. Then the weights are smoothed over the welded mesh (no seam between triangles of a
soup), finger weights go to the hand, held props go rigid on their bone, and the top four bones are written.

Run it after the joints sit in the body's centre (i3d_refit.mjs joints, restLike pelvis) and stray pieces are gone
(piece_fix.mjs). Vertex order, UVs and positions are unchanged, so face_lock.json still fits.

    python3 base_body_weights.py HERO IN.glb OUT.glb [--sheet DIR]

Needs numpy and scipy.
"""
import sys, os, json, numpy as np
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
UBC = os.path.join(ROOT, "godot", "models", "ubc", "universal-base-characters")

# Per-hero settings. base: Male | Female. props: boxes [x0,x1,y0,y1,z0,z1] left out of the girth measurement.
# rigid: rules, applied in order; each gives its bone 100% to the vertices it selects:
#   {"bone": B, "comp_dom": D}       every welded piece whose dominant bone (in the input) is D
#   {"bone": B, "box": [...]}        vertices of any piece inside the box
# smooth: weight smoothing passes over the welded mesh.
SHARP = float(os.environ.get("SB_SHARPEN", "3"))
HEROES = {
    "benedict": {
        # Sandstone golem with a sundial shield (its own piece, on the left forearm) and a mace (head and pommel are pieces
        # of their own on hand_r; the shaft is fused into his fist, beyond the wrist at x < -0.84).
        "base": "Male",
        "rigid": [{"bone": "lowerarm_l", "comp_dom": "lowerarm_l"}, {"bone": "hand_r", "comp_dom": "hand_r"},
                  {"bone": "hand_r", "box": [-2, -0.84, 0.3, 2.2, -2, 2]}],
        "smooth": 6, "sharpen": SHARP, "mode": os.environ.get("SB_MODE", "transfer"),
    },
}

CH = {"pelvis": "spine_01", "spine_01": "spine_02", "spine_02": "spine_03", "spine_03": "neck_01", "neck_01": "Head"}
for _s in "lr":
    CH.update({f"clavicle_{_s}": f"upperarm_{_s}", f"upperarm_{_s}": f"lowerarm_{_s}", f"lowerarm_{_s}": f"hand_{_s}",
               f"thigh_{_s}": f"calf_{_s}", f"calf_{_s}": f"foot_{_s}", f"foot_{_s}": f"ball_{_s}"})
FINGERS = ("index", "middle", "pinky", "ring", "thumb")


class Skinned:
    """The skinned mesh node of a .gltf or .glb: positions, faces, weights and bind joint matrices."""
    def __init__(self, path, node=None):
        if path.endswith(".gltf"):
            j = json.load(open(path)); b = open(os.path.join(os.path.dirname(path), j["buffers"][0]["uri"]), "rb").read()
        else:
            j, b = g.load(path)
        self.j, self.b = j, bytearray(b)
        cand = [i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n]
        self.mi = next(i for i in cand if node is None or j["nodes"][i].get("name") == node)
        prim = j["meshes"][j["nodes"][self.mi]["mesh"]]["primitives"][0]; self.at = at = prim["attributes"]
        self.V = g.acc(j, b, at["POSITION"]).astype(float)
        self.J = g.acc(j, b, at["JOINTS_0"]).astype(int)
        W = g.acc(j, b, at["WEIGHTS_0"]).astype(float); self.W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
        self.F = g.acc(j, b, prim["indices"]).reshape(-1, 3).astype(int)
        sk = j["skins"][j["nodes"][self.mi]["skin"]]
        IBM = g.acc(j, b, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        self.jnames = [j["nodes"][k].get("name") for k in sk["joints"]]
        self.bind = np.linalg.inv(IBM); self.IBM = IBM
        self.dom = self.J[np.arange(len(self.V)), self.W.argmax(1)]
    def jp(self, n): return self.bind[self.jnames.index(n)][:3, 3]


def seg_dist(P, a, b):
    ab = b - a; t = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-12), 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)


def in_box(P, bx):
    x0, x1, y0, y1, z0, z1 = bx
    return (P[:, 0] > x0) & (P[:, 0] < x1) & (P[:, 1] > y0) & (P[:, 1] < y1) & (P[:, 2] > z0) & (P[:, 2] < z1)


def fit_base(H, U, cfg, used):
    """The base body skinned onto the hero's joints with per-bone length and girth scales. Returns fitted positions."""
    keep = used.copy()
    for bx in cfg.get("props", []): keep &= ~in_box(H.V, bx)
    segs = list(CH.items())
    Dh = np.stack([seg_dist(H.V, H.jp(n), H.jp(c)) for n, c in segs], 1); nh = Dh.argmin(1)
    Du = np.stack([seg_dist(U.V, U.jp(n), U.jp(c)) for n, c in segs], 1); nu = Du.argmin(1)
    scale = {}
    for k, (n, c) in enumerate(segs):
        la = np.linalg.norm(U.jp(c) - U.jp(n)); lh = np.linalg.norm(H.jp(c) - H.jp(n))
        mh = keep & (nh == k); mu = (nu == k) & (U.dom == U.jnames.index(n))
        sr = 1.0
        if mh.sum() > 30 and mu.sum() > 30:
            sr = float(np.clip(0.85 * np.percentile(Dh[mh, k], 50) / np.percentile(Du[mu, k], 50), 0.6, cfg.get("rmax", 2.2)))
        scale[n] = (lh / max(la, 1e-6), sr)
    hh = keep & (H.V[:, 1] > H.jp("Head")[1] - 0.02) & (np.linalg.norm(H.V[:, [0, 2]] - H.jp("Head")[[0, 2]], axis=1) < 0.3)
    hu = U.V[:, 1] > U.jp("Head")[1] - 0.02
    hs = (np.percentile(H.V[hh, 1], 98) - H.jp("Head")[1]) / (np.percentile(U.V[hu, 1], 99) - U.jp("Head")[1]) if hh.sum() > 30 else 1.0
    scale["Head"] = (hs, hs)

    def S_of(n):
        if n in scale: a, r = scale[n]
        elif n.startswith(FINGERS + ("hand",)): r = min(scale[f"lowerarm_{n[-1]}"][1], 1.4); a = r
        elif n.startswith("ball"): a, r = scale[f"foot_{n[-1]}"]
        else: a, r = 1.0, 1.0
        return np.diag([r, a, r, 1.0])
    M = np.stack([H.bind[H.jnames.index(n)] @ S_of(n) @ U.IBM[i] for i, n in enumerate(U.jnames)])
    Vh = np.c_[U.V, np.ones(len(U.V))]; Vf = np.zeros((len(U.V), 3))
    for k in range(4): Vf += U.W[:, k:k + 1] * np.einsum("nij,nj->ni", M[U.J[:, k], :3, :], Vh)
    return Vf, scale


def surface_samples(V, F, W, per=6):
    """Points spread over every triangle (fixed barycentric pattern) with their interpolated dense weights."""
    bc = [(1 / 3, 1 / 3, 1 / 3)]
    for a in range(per + 1):
        for b in range(per + 1 - a):
            bc.append((a / per, b / per, 1 - (a + b) / per))
    bc = np.array(bc)
    P = np.einsum("kc,fcd->fkd", bc, V[F]).reshape(-1, 3)
    Ws = np.einsum("kc,fcj->fkj", bc, W[F]).reshape(-1, W.shape[1])
    return P, Ws


def main():
    a = sys.argv[1:]
    sheet = a[a.index("--sheet") + 1] if "--sheet" in a else None
    a = [x for i, x in enumerate(a) if x != "--sheet" and (i == 0 or a[i - 1] != "--sheet")]
    hero, src, dst = a[:3]; cfg = HEROES[hero]
    H = Skinned(src)
    base = cfg.get("base", "Male")
    U = Skinned(os.path.join(UBC, f"Regular_{base}_FullBody.gltf"), f"Regular{base}")
    used = np.zeros(len(H.V), bool); used[H.F.ravel()] = True     # vertices still drawn (piece_fix drops triangles only)
    wid = g.weld(H.V, 2e-4); fc = g.components(H.F, wid)
    vc = np.full(len(H.V), -1)
    for c in range(3): vc[H.F[:, c]] = fc
    rigid = np.full(len(H.V), -1)
    for r in cfg.get("rigid", []):
        b = H.jnames.index(r["bone"]); sel = np.zeros(len(H.V), bool)
        if "comp_dom" in r:
            d0 = H.jnames.index(r["comp_dom"])
            for c in np.unique(vc[used]):
                m = vc == c
                if (H.dom[m] == d0).mean() > 0.9: sel |= m
        if "box" in r: sel |= in_box(H.V, r["box"]) & used
        rigid[sel & (rigid < 0)] = b
        print(f"[base] rigid {r}: {int(sel.sum())} vertices")
    Vf, scale = fit_base(H, U, cfg, used & (rigid < 0))
    print(f"[base] {hero}: {base} body fitted; length/girth", {k: (round(v[0], 2), round(v[1], 2)) for k, v in scale.items()})

    # dense base weights in the HERO's joint order; fingers fold into the hand (no finger bones on image-to-3D fists)
    nj = len(H.jnames); Wu = np.zeros((len(U.V), nj))
    for k in range(4):
        names = [U.jnames[i] for i in U.J[:, k]]
        idx = [H.jnames.index(f"hand_{n[-1]}" if n.startswith(FINGERS) else n) for n in names]
        np.add.at(Wu, (np.arange(len(U.V)), idx), U.W[:, k])

    # nearest surface points of the fitted body, inverse-distance blended (k nearest samples)
    P, Ws = surface_samples(Vf, U.F, Wu)
    T = cKDTree(P); d, ix = T.query(H.V, k=12)
    w = 1.0 / np.maximum(d, 1e-4) ** 2; w /= w.sum(1, keepdims=True)
    Wh = np.einsum("nk,nkj->nj", w, Ws[ix])

    # smoothing over the welded mesh (soups: triangles share positions, not indices); rigid vertices are fixed
    nw = wid.max() + 1
    Wr = np.zeros((nw, nj)); cnt = np.zeros(nw); np.add.at(Wr, wid, Wh); np.add.at(cnt, wid, 1); Wr /= np.maximum(cnt, 1)[:, None]
    fixed = np.zeros(nw, bool); fixed[wid[rigid >= 0]] = True
    Wfix = np.zeros((nw, nj)); Wfix[wid[rigid >= 0], rigid[rigid >= 0]] = 1.0
    Wr[fixed] = Wfix[fixed]
    E = wid[np.r_[H.F[:, [0, 1]], H.F[:, [1, 2]], H.F[:, [2, 0]]]]
    E = E[E[:, 0] != E[:, 1]]
    for _ in range(cfg.get("smooth", 6)):
        acc = np.zeros_like(Wr); deg = np.zeros(nw)
        np.add.at(acc, E[:, 0], Wr[E[:, 1]]); np.add.at(acc, E[:, 1], Wr[E[:, 0]])
        np.add.at(deg, E[:, 0], 1); np.add.at(deg, E[:, 1], 1)
        nb = acc / np.maximum(deg, 1)[:, None]
        upd = (deg > 0) & ~fixed
        Wr[upd] = 0.5 * Wr[upd] + 0.5 * nb[upd]
    # repair mode: keep the hero's own weights where they are plausible; take the base body's only where the old dominant
    # bone is clearly wrong (its segment much farther than the base body's choice: a torn bit left on the wrong bone)
    if cfg.get("mode") == "repair":
        segs = {n: (H.jp(n), H.jp(c)) for n, c in CH.items()}
        segs.update({n: (H.jp(n), H.jp(n) + (H.jp(n) - H.jp(f"lowerarm_{n[-1]}")) * 0.5) for n in ("hand_l", "hand_r")})
        segs["Head"] = (H.jp("Head"), H.jp("Head") + np.array([0, 0.15, 0]))
        def segd(P, names):
            out = np.full(len(P), 9.0)
            for n in set(names):
                if n not in segs: continue
                m = np.array([x == n for x in names]); a, b = segs[n]; out[m] = seg_dist(P[m], a, b)
            return out
        old_dom = [H.jnames[i] for i in H.dom]
        Wo = np.zeros((len(H.V), nj))
        for k in range(4): np.add.at(Wo, (np.arange(len(H.V)), H.J[:, k]), H.W[:, k])
        Wn = Wr[wid]; new_dom = [H.jnames[i] for i in Wn.argmax(1)]
        bad = (segd(H.V, old_dom) > segd(H.V, new_dom) + cfg.get("repair_margin", 0.08)) & (rigid < 0)
        Wm = np.where(bad[:, None], Wn, Wo); Wm[rigid >= 0] = 0; Wm[np.where(rigid >= 0)[0], rigid[rigid >= 0]] = 1
        print(f"[base] repair: {int((bad & used).sum())} vertices take base-body weights")
        Wr2 = np.zeros((nw, nj)); np.add.at(Wr2, wid, Wm); Wr = Wr2 / np.maximum(cnt, 1)[:, None]
        for _ in range(2):
            acc = np.zeros_like(Wr); deg = np.zeros(nw)
            np.add.at(acc, E[:, 0], Wr[E[:, 1]]); np.add.at(acc, E[:, 1], Wr[E[:, 0]]); np.add.at(deg, E[:, 0], 1); np.add.at(deg, E[:, 1], 1)
            bw = np.zeros(nw); np.maximum.at(bw, wid, bad.astype(float)); upd = (deg > 0) & ~fixed & (bw > 0)
            Wr[upd] = 0.5 * Wr[upd] + 0.5 * (acc / np.maximum(deg, 1)[:, None])[upd]

    # sharpen: a rock block or plate follows mostly one bone; blends stay near the joints (sharpen = exponent)
    p = cfg.get("sharpen", 1.0)
    if p != 1.0:
        Wr = np.power(np.maximum(Wr, 0), p); Wr /= np.maximum(Wr.sum(1, keepdims=True), 1e-12)
    Wh = Wr[wid]

    # top four, normalised
    top = np.argsort(-Wh, 1)[:, :4]; tw = np.take_along_axis(Wh, top, 1)
    tw[tw < 0.01] = 0; tw /= np.maximum(tw.sum(1, keepdims=True), 1e-9)
    order = np.argsort(top, 1); top = np.take_along_axis(top, order, 1); tw = np.take_along_axis(tw, order, 1)
    g.write_acc(H.b, H.j, H.at["JOINTS_0"], top); g.write_acc(H.b, H.j, H.at["WEIGHTS_0"], tw)
    g.save(dst, H.j, H.b)
    dom = top[np.arange(len(top)), tw.argmax(1)]
    u, n = np.unique(dom[used], return_counts=True)
    print(f"[base] wrote {dst}; dominant bones:", " ".join(f"{H.jnames[i]}:{c}" for i, c in sorted(zip(u, n), key=lambda t: -t[1])))
    if sheet:
        os.makedirs(sheet, exist_ok=True)
        np.savez(os.path.join(sheet, f"{hero}_basefit.npz"), V=Vf, F=U.F, W=Wu)
    for ext in ("_albedo.jpg", "_glow.png", "_mat.png", "_normal.jpg", "_ao.jpg"):
        s2, d2 = src[:-4] + ext, dst[:-4] + ext
        if os.path.exists(s2) and os.path.abspath(s2) != os.path.abspath(d2):
            open(d2, "wb").write(open(s2, "rb").read())


if __name__ == "__main__":
    main()
