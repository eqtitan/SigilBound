"""Bastian as on his portrait card (owner decision bastian-card-match, 2026-12-18): a patch of the shipped kit GLB in place
(a kit rebuild would wipe his later patches, L359). Pure numpy (glb_io) + PIL, no Blender, no generation.

Order of steps (run them in this order; every later tool reads what the one before wrote):
  1. python bastian_card.py SRC.glb DST.glb         this script: steps a-h below; writes DST + DST_albedo/_ao/_normal/_glow
  2. python flail_chain.py DST.glb DST.glb --anchor hand_l    links turned to interlock, links + ball on Chain sb_64 (L354)
  3. node ../models/bake-maps.mjs bastian --force --normal keep   AO from the new mesh (normal map is this script's)
  4. node ../models/tear_check.mjs bastian; node ../models/solid_check.mjs bastian; node ../models/prepare-models.mjs
Runtime side (not in this file): Core/Kit/SpringRigs.cs "bastian:chain" (the flail's chain settings, L354) and
Core/Kit/HeroAnim.cs HdOffGrip (HandGrip closes BOTH hands: the flail in the left fist, a bare fist on the right).

What this script does to the shipped kit GLB (the cape's spring chains sb_20..25 and every untouched vertex stay as they were;
checked at the end):
  a. finds the parts by shape and bone (asserted counts): the shirt shell, the brown elbow sleeves, the small shirt pieces
     (buttons, studs round the collar and shoulder bands, brooches, pendant), the head + neck skin, the hair, both forearm +
     hand skins, the cape, and the flail pieces on hand_r;
  b. deletes the elbow sleeves, every small shirt piece and the cape's tie band across the throat: the shirt shell becomes
     his bare torso (the kit body has no skin under the shirt, so the shell itself is the skin; nothing is left layered
     under it); the shirt's front placket and toggles are pressed flat onto the chest;
  c. tucks each short sleeve's end 3 mm under the forearm skin that starts under it (radius per angle measured on that skin,
     weights blended to the skin's), so the bare upper arm runs into the forearm with no step;
  d. moves the flail (handle, links, ball) from the right fist to the left: mirrored across x = 0 (positions, normals,
     winding) and re-bound to the mirrored bones; flail_chain.py then hangs it on a chain (step 2);
  e. adds new closed solids, each skinned with the weights of the surface under it, so they ride on it:
     - two leather straps crossing in an X over chest and belly (each a closed band round the torso cut by a slanted
       plane, 4-5 mm off the skin) and an iron ring where they cross;
     - an iron cuff (a thick ring) round the left wrist, rigid on lowerarm_l;
     - a hood lying back (make_hood): one closed cloth sheet draped round the neck and over the shoulders, its two sides
       meeting low across the throat, open at the face; a soft roll with drape folds, a neck lip rising behind the nape,
       a torn outer edge lying on the cape; its underside follows points spread over the cape/shirt faces (never their
       sparse vertices: the cape's faces are 80 cm long) and never drops more than 3.5 cm per row past the body's edge;
       weights from the shoulders, neck and back under it (never Head), smoothed so it bends as one piece (rigid enough
       that no spring chain is needed: it lies on the body in every clip);
  f. paints in texture space from each texel's 3D bind position (so UV island borders carry no seam, main L411, Obrecht re-skin): the torso as
     warm muscular skin (pecs, sternum, abs, obliques, shoulder blades and spine from a height field: albedo shading and
     the normal map from the same field), a torn rag at the waist (the shirt's remnant, jagged top and bottom), a shadow
     under the straps; the RIGHT arm from the shoulder to the knuckles as cracked grey stone (3D Voronoi plates, dark
     cracks, a jagged edge on the shoulder); the face, neck, left arm and hand recoloured to the card's warm skin with
     their painted detail kept (per-channel ratio on the ash bake); hair to near black; the cape to the card's warm dark
     grey; the new parts in free atlas rectangles (leather, iron, cloth);
  g. writes the normal map (repainted texels from the height field, new rectangles flat) and keeps the glow map black
     there; AO is re-baked by step 3;
  h. checks: old untouched vertices identical (position, normal, UV, weights), rest skin = bind, every new solid closed and
     facing out, triangles inside the Epic band (15-19k).
"""
import sys, os, json, numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

HERO = "bastian"
# card colours, as ratios on the ash bake (QUAT SKIN ash #b9b4c4 baked about 0.43x) and as baked albedo targets
SKIN_RATIO = np.array([1.40, 1.10, 1.06])    # ash (101,94,98) -> the card's skin: warm but not orange (card chest lit R/G 1.3, B/G 1.1 under its purple light)
HAIR_RATIO = np.array([0.36, 0.31, 0.29])    # grey -> near black
CAPE_RATIO = np.array([1.18, 1.12, 1.08])    # cape (57,51,62) -> the card's cool dark purple-grey cloak (66,53,64 shade .. 89,79,88 lit)
STONE = np.array([1.06, 1.06, 1.12])         # stone tint on the arm's own luminance (the card's stone is lighter than his skin)
LEATHER = np.array([52, 34, 24.0]); IRON = np.array([62, 62, 66.0]); CLOTH = np.array([70, 62, 70.0]); RAG = np.array([92, 80, 68.0])
TROUSER = np.array([22, 17, 14.0])


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ---------------------------------------------------------------- parts
class Mesh:
    def __init__(self, src):
        self.j, self.b = G.load(src); h = self.h = G.Hero(src)
        self.V = h.V.copy(); self.N = h.N.copy(); self.UV = h.UV.copy(); self.J = h.J.copy(); self.W = h.W.copy(); self.F = h.F.copy()
        self.names = h.jnames; self.ji = {n: i for i, n in enumerate(self.names)}
        lab = G.components(self.F, G.weld(self.V)); self.flab = lab
        self.vl = -np.ones(len(self.V), int)
        for c in range(3): self.vl[self.F[:, c]] = lab
        self.dom = np.array(self.names)[self.J[np.arange(len(self.V)), self.W.argmax(1)]]
        _, Gw = h.skin(); self.Gw = Gw
        self.joint = {n: Gw[h.names.index(n)][:3, 3].copy() for n in self.names}

    def isl(self, c): return np.where(self.vl == c)[0]


def find_parts(m):
    V, vl, dom = m.V, m.vl, m.dom; P = {}
    stats = {}
    for c in np.unique(vl[vl >= 0]):
        ids = np.where(vl == c)[0]; stats[c] = (ids, V[ids].min(0), V[ids].max(0))
    def one(pred, what):
        hits = [c for c, (ids, mn, mx) in stats.items() if pred(ids, mn, mx)]
        assert len(hits) == 1, (what, hits); return hits[0]
    frac = lambda ids, bones: np.isin(dom[ids], bones).mean()
    P["shirt"] = one(lambda i, mn, mx: len(i) > 1500 and mx[0] - mn[0] > 0.7 and mn[1] < 0.95 and 1.5 < mx[1] < 1.6, "shirt")
    P["head"] = one(lambda i, mn, mx: len(i) > 900 and frac(i, ["Head"]) > 0.7 and mn[1] < 1.48, "head")
    P["hair"] = one(lambda i, mn, mx: 300 < len(i) < 500 and frac(i, ["Head"]) > 0.99 and mx[1] > 1.79, "hair")
    P["fore_l"] = one(lambda i, mn, mx: len(i) > 2500 and mn[0] > 0.3, "fore_l")
    P["fore_r"] = one(lambda i, mn, mx: len(i) > 2500 and mx[0] < -0.3, "fore_r")
    P["cape"] = one(lambda i, mn, mx: len(i) > 600 and any(dom[k].startswith("sb_2") for k in i), "cape")
    P["sleeve_l"] = one(lambda i, mn, mx: 450 < len(i) < 600 and mn[0] > 0.1 and mx[0] < 0.6 and mx[1] > 1.5, "sleeve_l")
    P["sleeve_r"] = one(lambda i, mn, mx: 450 < len(i) < 600 and mx[0] < -0.1 and mn[0] > -0.6 and mx[1] > 1.5, "sleeve_r")
    torso_b = ["clavicle_l", "clavicle_r", "spine_03", "neck_01", "upperarm_l", "upperarm_r"]
    P["decor"] = sorted(c for c, (i, mn, mx) in stats.items()
                        if len(i) <= 80 and frac(i, torso_b) > 0.95 and np.abs(mn[0]) < 0.34 and np.abs(mx[0]) < 0.34
                        and mn[1] > 1.37 and mx[1] < 1.56)
    P["flail"] = sorted(c for c, (i, mn, mx) in stats.items() if (dom[i] == "hand_r").mean() > 0.95)
    # brows, lash lines and stray hair bits (grey like the hair): Head islands above the eyes
    P["brows"] = sorted(c for c, (i, mn, mx) in stats.items() if c not in (P["head"], P["hair"]) and frac(i, ["Head"]) > 0.9 and mn[1] >= 1.69)
    return P


# ---------------------------------------------------------------- geometry edits
def tuck_sleeves(m, P):
    """c. the short sleeve's end goes 3 mm under the forearm skin that starts under it."""
    V, W, J = m.V, m.W, m.J
    sh = m.isl(P["shirt"]); moved = []
    for side, s in (("l", 1), ("r", -1)):
        A = m.joint[f"upperarm_{side}"]; B = m.joint[f"lowerarm_{side}"]; ax = unit(B - A)
        sk = m.isl(P[f"fore_{side}"]); sk = sk[V[sk, 0] * s < 0.42]
        ts = (V[sk] - A) @ ax; rs_v = V[sk] - A - np.outer(ts, ax); rs = np.linalg.norm(rs_v, axis=1)
        t_skin0 = ts.min()
        up = np.array([0, 1.0, 0]); e1 = unit(np.cross(ax, up)); e2 = np.cross(e1, ax)
        ang_s = np.arctan2(rs_v @ e2, rs_v @ e1)
        sel = sh[(V[sh, 0] * s) > 0.25]
        for v in sel:
            t = (V[v] - A) @ ax; rv = V[v] - A - t * ax; r = np.linalg.norm(rv); a = np.arctan2(rv @ e2, rv @ e1)
            k = float(smooth(t_skin0 - 0.035, t_skin0 + 0.012, t))
            if k <= 0: continue
            tq = max(t, t_skin0 + 0.004)
            da = np.abs((ang_s - a + np.pi) % (2 * np.pi) - np.pi)
            near = (np.abs(ts - tq) < 0.012) & (da < np.radians(30))
            if near.sum() < 2: near = (np.abs(ts - tq) < 0.02) & (da < np.radians(50))
            r_sk = float(np.average(rs[near], weights=1 / (0.01 + da[near])))
            r_new = r * (1 - k) + (r_sk - 0.003) * k
            V[v] = A + t * ax + rv / max(r, 1e-9) * r_new
            q = sk[np.argmin(np.linalg.norm(V[sk] - V[v], axis=1))]
            w = {}
            for jj, ww in zip(J[v], W[v]): w[int(jj)] = w.get(int(jj), 0) + ww * (1 - k)
            for jj, ww in zip(J[q], W[q]): w[int(jj)] = w.get(int(jj), 0) + ww * k
            top = sorted(w.items(), key=lambda x: -x[1])[:4]; tot = sum(x[1] for x in top)
            J[v] = [x[0] for x in top] + [0] * (4 - len(top)); W[v] = [x[1] / tot for x in top] + [0] * (4 - len(top))
            moved.append(v)
    return np.array(moved, int)


def flatten_placket(m, P):
    """c2. the shirt's front placket and its toggles (small raised boxes down the centre) pressed onto the chest: each vertex
    in the centre strip takes the depth of a smooth fit (z = a + b x^2) to the chest beside the strip at its height."""
    V = m.V; sh = m.isl(P["shirt"]); X, Y, Z = V[sh, 0], V[sh, 1], V[sh, 2]; out = []
    strip = sh[(np.abs(X) < 0.045) & (Y > 1.10) & (Y < 1.475) & (Z > 0.04)]
    side = (np.abs(X) > 0.045) & (np.abs(X) < 0.085) & (Z > 0.04)
    for v in strip:
        near = side & (np.abs(Y - V[v, 1]) < 0.02)
        if near.sum() < 3: continue
        A_ = np.c_[np.ones(near.sum()), X[near] ** 2]; c, *_ = np.linalg.lstsq(A_, Z[near], rcond=None)
        z = c[0] + c[1] * V[v, 0] ** 2
        if abs(V[v, 2] - z) > 1e-4: V[v, 2] = z; out.append(v)
    return np.array(out, int)


def mirror_flail(m, P):
    """d. the flail pieces mirrored across x = 0 and bound to the mirrored bones (hand_r -> hand_l)."""
    ids = np.where(np.isin(m.vl, P["flail"]))[0]
    m.V[ids, 0] *= -1; m.N[ids, 0] *= -1
    rmap = {i: m.ji[n[:-2] + "_l"] for i, n in enumerate(m.names) if n.endswith("_r") and n[:-2] + "_l" in m.ji}
    for v in ids:
        m.J[v] = [rmap.get(int(j), int(j)) if w > 0 else int(j) for j, w in zip(m.J[v], m.W[v])]
    fm = np.isin(m.flab, P["flail"]); m.F[fm] = m.F[fm][:, ::-1]
    return ids


# ---------------------------------------------------------------- new solids
class Solid:
    """A new closed piece: vertices, faces (outward), uv in a unit square (placed into an atlas rect later), a kind for the paint."""
    def __init__(self, name, V, F, uv, kind):
        self.name, self.V, self.F, self.uv, self.kind = name, np.asarray(V, float), np.asarray(F, int), np.asarray(uv, float), kind
        self.J = self.W = None


def grid_faces(rows, cols, wrap_c=True, wrap_r=False, off=0):
    """quads of a (rows x cols) vertex grid, two triangles each; wrap = the last column/row joins the first."""
    F = []
    for r in range(rows - (0 if wrap_r else 1)):
        for c in range(cols - (0 if wrap_c else 1)):
            a = off + r * cols + c; b = off + r * cols + (c + 1) % cols
            d = off + ((r + 1) % rows) * cols + c; e = off + ((r + 1) % rows) * cols + (c + 1) % cols
            F += [(a, d, e), (a, e, b)]
    return F


def orient_out(V, F, centre_fn):
    """flip the faces whose normal points toward the inside (centre_fn gives the inside point for a face centre)."""
    F = np.asarray(F); c = V[F].mean(1); n = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    flip = ((c - centre_fn(c)) * n).sum(1) < 0; F[flip] = F[flip][:, ::-1]
    return F


def volume(V, F):
    return float((V[F[:, 0]] * np.cross(V[F[:, 1]], V[F[:, 2]])).sum() / 6)


def closed(F):
    e = np.sort(np.r_[F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]], 1)
    _, k = np.unique(e, axis=0, return_counts=True); return bool((k == 2).all())


def tube_along(path, nrm, prof, kind, name, closed_ends=True):
    """sweep a closed 2D profile (k x 2: across, out) along a path (n x 3) with surface normals nrm (n x 3); caps at both ends."""
    n = len(path); k = len(prof); t = np.gradient(path, axis=0); t = unit(t); nn = unit(nrm - (nrm * t).sum(1, keepdims=True) * t)
    bb = unit(np.cross(nn, t)); V = []
    for i in range(n):
        for (u, o) in prof: V.append(path[i] + bb[i] * u + nn[i] * o)
    V = np.array(V); F = grid_faces(n, k, wrap_c=True, wrap_r=False)
    cA = len(V); V = np.r_[V, [path[0] + nn[0] * prof[:, 1].mean()], [path[-1] + nn[-1] * prof[:, 1].mean()]]
    for c in range(k):
        F += [(cA, (c + 1) % k, c), (cA + 1, (n - 1) * k + c, (n - 1) * k + (c + 1) % k)]
    F = np.array(F)
    # outward: compare each side face with its section centre
    secc = np.repeat(path + nn * prof[:, 1].mean(), k, axis=0); secc = np.r_[secc, V[cA:cA + 2]]
    c = V[F].mean(1); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    side = np.arange(len(F)) < 2 * (n - 1) * k
    ins = secc[F[:, 0]]
    flip = side & (((c - ins) * fn).sum(1) < 0); F[flip] = F[flip][:, ::-1]
    F = orient_consistent(F, V)
    uv = np.zeros((len(V), 2)); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    for i in range(n):
        for c in range(k): uv[i * k + c] = (c / k, s[i] / max(s[-1], 1e-9))
    uv[cA:] = (0.5, 0.0), (0.5, 1.0)
    return Solid(name, V, F, uv, kind)


def torus(centre, axis, R, r, nu=28, nv=10, kind="iron", name="ring", squash=1.0):
    axis = unit(np.asarray(axis, float)); e1 = unit(np.cross(axis, [0, 1, 0] if abs(axis[1]) < 0.9 else [1, 0, 0])); e2 = np.cross(axis, e1)
    V = []; uv = []
    for i in range(nu):
        a = 2 * np.pi * i / nu; rd = e1 * np.cos(a) + e2 * np.sin(a)
        for k in range(nv):
            b = 2 * np.pi * k / nv
            V.append(centre + rd * (R + r * np.cos(b)) + axis * r * np.sin(b) * squash); uv.append((i / nu, k / nv))
    V = np.array(V); F = np.array(grid_faces(nu, nv, True, True))
    ring = lambda c: centre + R * unit((c - centre) - ((c - centre) @ axis)[:, None] * axis)
    F = orient_consistent(orient_out(V, F, ring), V)
    return Solid(name, V, F, np.array(uv), kind)


def slice_loops(V, F, pn, pd):
    """closed polylines where the plane pn.x = pd cuts the triangles F; each point carries (face, barycentrics)."""
    d = V @ pn - pd; segs = []
    for f, tri in enumerate(F):
        s = d[tri]; pts = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if (s[a] < 0) != (s[b] < 0):
                t = s[a] / (s[a] - s[b]); bc = np.zeros(3); bc[a] = 1 - t; bc[b] = t; pts.append((V[tri[a]] + (V[tri[b]] - V[tri[a]]) * t, f, bc))
        if len(pts) == 2: segs.append(pts)
    # chain by nearest free endpoint (5 mm): the shirt has T-junctions along its placket, so shared edges do not always match
    A = np.array([sg[0][0] for sg in segs]); B = np.array([sg[1][0] for sg in segs]); used = np.zeros(len(segs), bool); loops = []
    for i0 in range(len(segs)):
        if used[i0]: continue
        used[i0] = True; loop = [segs[i0][0], segs[i0][1]]
        for end in (1, 0):                       # grow forward, then backward from the start
            while True:
                cur = loop[-1][0] if end else loop[0][0]
                da = np.linalg.norm(A - cur, axis=1); db = np.linalg.norm(B - cur, axis=1); da[used] = db[used] = 9
                ia, ib = int(np.argmin(da)), int(np.argmin(db))
                if min(da[ia], db[ib]) > 0.005: break
                if da[ia] <= db[ib]: i, nxt = ia, segs[ia][1]
                else: i, nxt = ib, segs[ib][0]
                used[i] = True
                if end: loop.append(nxt)
                else: loop.insert(0, nxt)
        loops.append(loop)
    return loops


def resample(P, step):
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; n = max(2, int(round(s[-1] / step)) + 1)
    q = np.linspace(0, s[-1], n); return np.stack([np.interp(q, s, P[:, c]) for c in range(3)], 1)


class Surface:
    """nearest point on a set of triangles (bind pose): position, normal, and the skin weights there."""
    def __init__(self, m, faces):
        self.m = m; self.F = m.F[faces]; self.A = m.V[self.F[:, 0]]; self.B = m.V[self.F[:, 1]]; self.C = m.V[self.F[:, 2]]
        self.Nf = unit(np.cross(self.B - self.A, self.C - self.A)); self.cen = (self.A + self.B + self.C) / 3

    def nearest(self, p, k=24):
        d = np.linalg.norm(self.cen - p, axis=1); cand = np.argsort(d)[:k]; best = None
        for f in cand:
            a, b, c = self.A[f], self.B[f], self.C[f]; q, bc = closest_on_tri(p, a, b, c)
            dd = np.linalg.norm(q - p)
            if best is None or dd < best[0]: best = (dd, f, q, bc)
        return best

    def weights(self, f, bc, remap=None):
        w = {}
        for vi, wb in zip(self.F[f], bc):
            for jj, ww in zip(self.m.J[vi], self.m.W[vi]):
                if ww <= 0: continue
                jj = int(jj)
                if remap: jj = remap.get(jj, jj)
                w[jj] = w.get(jj, 0) + wb * ww
        return w

    def normal_at(self, f, bc):
        return unit(sum(self.m.N[vi] * wb for vi, wb in zip(self.F[f], bc)))


def closest_on_tri(p, a, b, c):
    ab, ac, ap = b - a, c - a, p - a; d1, d2 = ab @ ap, ac @ ap
    if d1 <= 0 and d2 <= 0: return a, np.array([1, 0, 0.])
    bp = p - b; d3, d4 = ab @ bp, ac @ bp
    if d3 >= 0 and d4 <= d3: return b, np.array([0, 1, 0.])
    vc = d1 * d4 - d3 * d2
    if vc <= 0 and d1 >= 0 and d3 <= 0: v = d1 / (d1 - d3); return a + v * ab, np.array([1 - v, v, 0])
    cp = p - c; d5, d6 = ab @ cp, ac @ cp
    if d6 >= 0 and d5 <= d6: return c, np.array([0, 0, 1.])
    vb = d5 * d2 - d1 * d6
    if vb <= 0 and d2 >= 0 and d6 <= 0: w = d2 / (d2 - d6); return a + w * ac, np.array([1 - w, 0, w])
    va = d3 * d6 - d5 * d4
    if va <= 0 and (d4 - d3) >= 0 and (d5 - d6) >= 0:
        w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return b + w * (c - b), np.array([0, 1 - w, w])
    den = 1 / (va + vb + vc); v = vb * den; w = vc * den; return a + ab * v + ac * w, np.array([1 - v - w, v, w])


def top4(w):
    t = sorted(w.items(), key=lambda x: -x[1])[:4]; s = sum(x[1] for x in t)
    return [x[0] for x in t] + [0] * (4 - len(t)), [x[1] / s for x in t] + [0.0] * (4 - len(t))


def skin_from(solid, surf, remap=None, smooth_iter=0, fixed=None):
    """each vertex takes the weights of the nearest surface point; optional Laplacian smoothing over the solid's edges."""
    nj = len(surf.m.names); Wd = np.zeros((len(solid.V), nj))
    for i, p in enumerate(solid.V):
        if fixed is not None: Wd[i, surf.m.ji[fixed]] = 1; continue
        _, f, q, bc = surf.nearest(p)
        for jj, ww in surf.weights(f, bc, remap).items(): Wd[i, jj] += ww
    if smooth_iter:
        E = np.r_[solid.F[:, [0, 1]], solid.F[:, [1, 2]], solid.F[:, [2, 0]]]
        deg = np.bincount(E[:, 0], minlength=len(solid.V)) + np.bincount(E[:, 1], minlength=len(solid.V))
        for _ in range(smooth_iter):
            acc = np.zeros_like(Wd); np.add.at(acc, E[:, 0], Wd[E[:, 1]]); np.add.at(acc, E[:, 1], Wd[E[:, 0]])
            Wd = 0.5 * Wd + 0.5 * acc / np.maximum(deg, 1)[:, None]
    J = np.zeros((len(solid.V), 4), int); W = np.zeros((len(solid.V), 4))
    for i in range(len(solid.V)):
        o = np.argsort(-Wd[i])[:4]; w = Wd[i, o]; w = np.where(w > 1e-3, w, 0); J[i] = o; W[i] = w / w.sum()
    solid.J, solid.W = J, W


def make_strap(m, surf, shirt_faces, side, cross_y, top_x, width=0.034, lift=(0.0025, 0.0075), belt_y=1.095):
    """one strap: the shirt cut by a plane through the crossing (x 0, cross_y) and the shoulder top (top_x at y 1.51), normal
    across the torso; the part of the loop above the belt, swept with a rounded flat section, capped (ends under the belt)."""
    k = top_x / (1.51 - cross_y)                     # x = k (y - cross_y)
    pn = unit(np.array([1.0, -k, 0.0])); pd = pn @ np.array([0, cross_y, 0])
    loops = slice_loops(m.V, m.F[shirt_faces], pn, pd)
    loop = max(loops, key=len); P = np.array([p[0] for p in loop])
    # open the loop at its lowest point and keep the part above the belt
    lo = int(np.argmin(P[:, 1])); P = np.r_[P[lo:], P[:lo]]
    keep = P[:, 1] > belt_y; idx = np.where(keep)[0]; P = P[idx.min():idx.max() + 1]
    P = resample(P, 0.03)
    for _ in range(3): P[1:-1] = 0.5 * P[1:-1] + 0.25 * (P[:-2] + P[2:])
    # snap back onto the surface + normals there
    Q = []; Nn = []
    for p in P:
        _, f, q, bc = surf.nearest(p); Q.append(q); Nn.append(surf.normal_at(f, bc))
    Q = np.array(Q); Nn = np.array(Nn)
    for _ in range(2): Nn[1:-1] = unit(Nn[1:-1] * 0.5 + 0.25 * (Nn[:-2] + Nn[2:]))
    hw = width / 2; lo_, hi_ = lift; r = 0.0018
    prof = np.array([(-hw, lo_), (hw, lo_), (hw * 0.9, hi_), (-hw * 0.9, hi_)])
    s = tube_along(Q, Nn, prof, "leather", f"strap_{side}")
    return s, Q, Nn


NECK_AX = np.array([0.0, -0.030])   # neck axis (x, z)


def lerp_deg(table, deg):
    xs = [t[0] for t in table]; return np.array([np.interp(deg, xs, [t[1][i] for t in table]) for i in range(len(table[0][1]))])


# hood: |theta| deg from the back -> (inner radius, outer radius, neck lip height, roll height)
HOOD = [(0, (0.090, 0.205, 0.085, 0.040)), (60, (0.090, 0.212, 0.068, 0.034)), (100, (0.088, 0.205, 0.050, 0.026)),
        (130, (0.084, 0.165, 0.032, 0.018)), (152, (0.080, 0.125, 0.018, 0.010)), (178, (0.076, 0.112, 0.012, 0.007))]
HOOD_END = 178   # the hood's two sides meet low across the throat (the card's drape; covers the shirt's collar notch)


def surface_points(V, F, step):
    """points spread over the triangles, about step apart, plus the corners."""
    out = [V[np.unique(F)]]
    for f in F:
        a, b, c = V[f]; n = int(np.ceil(max(np.linalg.norm(b - a), np.linalg.norm(c - a), np.linalg.norm(c - b)) / step))
        if n < 2: continue
        i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1)); k = (i + j) <= n; u, v = i[k] / n, j[k] / n
        out.append(a + np.outer(u, b - a) + np.outer(v, c - a))
    return np.concatenate(out)


def make_hood(under, nt=34, ns=6, thick=0.007, seed=5):
    """a closed cloth sheet draped round the neck: for each angle a section from the neck lip (s 0) out over the shoulder to a
    torn edge (s 1). The top rides on the cape/shirt below (highest point within 2 cm) plus a soft roll with drape folds;
    the underside lies on the body, so the roll is solid cloth (no hollow seen from the edge)."""
    rng = np.random.default_rng(seed); th = np.radians(np.linspace(-HOOD_END, HOOD_END, nt)); hxz = under[:, [0, 2]]; hy = under[:, 1]
    low = hy < 1.56
    def body_y(x, z):
        d = np.hypot(hxz[:, 0] - x, hxz[:, 1] - z); s = low & (d < 0.02)
        if not s.any(): s = low & (d < 0.04)
        return float(hy[s].max()) if s.any() else 1.45
    tear = 1 - 0.17 * (np.arange(nt) % 2) * rng.uniform(0.6, 1.0, nt)     # teeth on the outer edge
    tear[[0, -1]] = 1
    V = []; uv = []; ss = np.linspace(0, 1, ns)
    for i, t in enumerate(th):
        ri, ro, lip, roll = lerp_deg(HOOD, abs(np.degrees(t)))
        fold = 1 + 0.30 * np.sin(6.0 * t + 0.5) + 0.12 * np.sin(11.0 * t + 1.3)
        end = min(1.0, (np.radians(HOOD_END) - abs(t)) / np.radians(10)); taper = 0.6 + 0.4 * np.sqrt(end)
        rd = np.array([np.sin(t), 0, -np.cos(t)]); top = []; bot = []; prev = None
        for j, s_ in enumerate(ss):
            r = ri + (ro * (tear[i] if j == ns - 1 else 1) - ri) * s_ ** 0.9 * (taper if j else 1)
            x, z = NECK_AX[0] + rd[0] * r, NECK_AX[1] + rd[2] * r; yb = body_y(x, z)
            if prev is not None: yb = max(yb, prev - 0.035)    # past the body's edge the cloth hangs a little, it does not drop down the cape
            prev = yb
            bump = roll * fold * taper * np.sin(np.pi * min(1.0, s_ / 0.85)) ** 1.3 + lip * (0.8 + 0.2 * fold) * taper * max(0.0, 1 - s_ / 0.5) ** 1.4
            top.append((x, yb + 0.004 + bump + (thick if j < ns - 1 else 0.002), z)); bot.append((x, yb + 0.001, z))
        sec = top + bot[::-1]
        for k, p in enumerate(sec): V.append(p); uv.append((i / (nt - 1), k / len(sec)))
    V = np.array(V); k = 2 * ns; F = grid_faces(nt, k, wrap_c=True, wrap_r=False)
    cA = len(V); V = np.r_[V, [V[:k].mean(0), V[-k:].mean(0)]]
    for c in range(k): F += [(cA, (c + 1) % k, c), (cA + 1, (nt - 1) * k + c, (nt - 1) * k + (c + 1) % k)]
    F = orient_consistent(np.array(F), V)
    return Solid("hood", V, F, np.r_[np.array(uv), [[0, 0.5], [1, 0.5]]], "cloth")


def make_cuff(m, P, nu=18):
    A = m.joint["lowerarm_l"]; H = m.joint["hand_l"]; ax = unit(H - A); t0 = np.linalg.norm(H - A) - 0.048
    sk = m.isl(P["fore_l"]); sk = sk[m.dom[sk] == "lowerarm_l"]; ts = (m.V[sk] - A) @ ax; sl = sk[np.abs(ts - t0) < 0.028]
    rv = m.V[sl] - A - np.outer((m.V[sl] - A) @ ax, ax); r_max = np.percentile(np.linalg.norm(rv, axis=1), 95)
    ri = r_max + 0.004; ro = ri + 0.011; hl = 0.025; e = 0.003
    prof = [(-hl, ri), (hl, ri), (hl, ro - e), (hl - e, ro), (0.5 * hl, ro + 0.0015), (-0.5 * hl, ro + 0.0015), (-hl + e, ro), (-hl, ro - e)]
    cen = A + ax * t0; e1 = unit(np.cross(ax, [0, 1, 0])); e2 = np.cross(ax, e1); V = []; uv = []
    for i in range(nu):
        a = 2 * np.pi * i / nu; rd = e1 * np.cos(a) + e2 * np.sin(a)
        for k, (u, r) in enumerate(prof): V.append(cen + ax * u + rd * r); uv.append((i / nu, k / len(prof)))
    V = np.array(V); F = np.array(grid_faces(nu, len(prof), True, True))
    mid = lambda c: cen + ((c - cen) @ ax)[:, None] * ax + unit((c - cen) - ((c - cen) @ ax)[:, None] * ax) * (ri + ro) / 2
    F = orient_consistent(orient_out(V, F, mid), V)
    return Solid("cuff", V, F, np.array(uv), "iron"), (ri, ro, r_max)


def push_out(solid, surf, margin, only=None):
    n = 0
    for i, p in enumerate(solid.V):
        if only is not None and not only[i]: continue
        _, f, q, bc = surf.nearest(p); nq = surf.normal_at(f, bc); d = (p - q) @ nq
        if d < margin: solid.V[i] = p + nq * (margin - d); n += 1
    return n


CROSS_Y, TOP_X = 1.27, 0.135
REMAP_NAMES = {"Head": "neck_01", "upperarm_l": "clavicle_l", "upperarm_r": "clavicle_r", "lowerarm_l": "clavicle_l", "lowerarm_r": "clavicle_r"}


def build(m, P):
    nd = {"decor": 41, "flail": 14, "brows": 6}
    for k, n in nd.items(): assert len(P[k]) == n, (k, len(P[k]), n)
    tucked = tuck_sleeves(m, P); flat = flatten_placket(m, P); flail = mirror_flail(m, P)
    drop = np.isin(m.flab, P["decor"] + [P["sleeve_l"], P["sleeve_r"]])
    # the cape's front band across the throat (its tie): the hood takes its place; the cut ends lie under the hood
    fc = m.V[m.F].mean(1); tie = (m.flab == P["cape"]) & (fc[:, 2] > -0.03) & (fc[:, 1] > 1.40); assert tie.sum() == 53, tie.sum()
    drop |= tie
    shirt_f = np.where(m.flab == P["shirt"])[0]
    neck_f = np.where((m.flab == P["head"]) & (m.V[m.F].mean(1)[:, 1] < 1.575))[0]
    cape_f = np.where(m.flab == P["cape"])[0]
    torso = Surface(m, shirt_f); body = Surface(m, np.r_[shirt_f, neck_f])
    remap = {m.ji[a]: m.ji[b] for a, b in REMAP_NAMES.items()}
    solids = []
    for side, tx in (("r", -TOP_X), ("l", TOP_X)):
        s, Q, Nn = make_strap(m, torso, shirt_f, side, CROSS_Y, tx); skin_from(s, torso); s.Q = Q; solids.append(s)
    # the crossing at the front: x = 0, y = CROSS_Y on the chest
    _, f, q, bc = torso.nearest(np.array([0, CROSS_Y, 0.2])); nq = torso.normal_at(f, bc)
    ring = torus(q + nq * 0.0095, nq, 0.019, 0.0052, nu=14, nv=6, kind="iron", name="ring"); skin_from(ring, torso); ring.Q = np.array([q, q]); solids.append(ring)
    cuff, cr = make_cuff(m, P); skin_from(cuff, torso, fixed="lowerarm_l"); solids.append(cuff)
    # the hood lying back: a soft draped sheet on the cape and shoulders round the neck, open at the face, torn outer edge
    under = surface_points(m.V, m.F[np.r_[cape_f, shirt_f]], 0.008)   # points on the faces (the cape's faces are up to 80 cm long)
    hood = make_hood(under)
    hood_body = Surface(m, np.r_[shirt_f, neck_f, cape_f])
    pc = push_out(hood, hood_body, 0.004)
    skin_from(hood, body, remap, smooth_iter=12)
    solids += [hood]
    info = dict(tucked=len(tucked) + len(flat), flattened=len(flat), flail_verts=len(flail), dropped_faces=int(drop.sum()), cuff=[round(x, 4) for x in cr],
                hood_pushed=pc)
    return drop, solids, info


def assemble(m, drop, solids, uv_of):
    """old faces minus the dropped ones, old vertices still used (in order), then the new solids."""
    F = m.F[~drop]; used = np.unique(F); keep = np.zeros(len(m.V), bool); keep[used] = True
    newi = -np.ones(len(m.V), int); newi[keep] = np.arange(keep.sum()); F = newi[F]
    V = [m.V[keep]]; N = [m.N[keep]]; UV = [m.UV[keep]]; J = [m.J[keep]]; W = [m.W[keep]]; Fs = [F]; off = keep.sum(); spans = {}
    for s in solids:
        n = vertex_normals_welded(s.V, s.F)
        V.append(s.V); N.append(n); UV.append(uv_of(s)); J.append(s.J); W.append(s.W); Fs.append(s.F + off)
        spans[s.name] = (off, off + len(s.V), len(np.concatenate(Fs[:-1])), len(np.concatenate(Fs))); off += len(s.V)
    return keep, np.concatenate(V), np.concatenate(N), np.concatenate(UV), np.concatenate(J), np.concatenate(W), np.concatenate(Fs), spans


def vertex_normals_welded(V, F):
    wid = G.weld(V, 1e-6); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n = np.zeros((wid.max() + 1, 3))
    for c in range(3): np.add.at(n, wid[F[:, c]], fn)
    return unit(n[wid])


def vertex_normals(V, F):
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); n = np.zeros_like(V)
    for c in range(3): np.add.at(n, F[:, c], fn)
    return unit(n)


def orient_consistent(F, V):
    """make the winding consistent over each closed solid (breadth first over shared edges), then outward (volume > 0)."""
    F = np.array(F); n = len(F); E = {}
    for fi, f in enumerate(F):
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])): E.setdefault((min(a, b), max(a, b)), []).append(fi)
    seen = np.zeros(n, bool)
    for s0 in range(n):
        if seen[s0]: continue
        seen[s0] = True; q = [s0]
        while q:
            fi = q.pop(); f = F[fi]
            for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
                for gj in E[(min(a, b), max(a, b))]:
                    if gj == fi or seen[gj]: continue
                    g = F[gj]; same = any((g[k], g[(k + 1) % 3]) == (a, b) for k in range(3))
                    if same: F[gj] = g[::-1]
                    seen[gj] = True; q.append(gj)
    if volume(V, F) < 0: F = F[:, ::-1]
    return F


def oriented(F):
    d = set()
    for f in F:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            if (a, b) in d: return False
            d.add((a, b))
    return all((b, a) in d for a, b in d)


# ---------------------------------------------------------------- uv for the new solids
def split_uv_seams(s):
    """faces whose uv jumps across the square (a wrapped loft) get copies of the low-side vertices at u + 1 / v + 1, so no
    face spans the whole rectangle; then the uvs are scaled back into the unit square. Positions are shared (welded)."""
    V, F, uv = list(s.V), s.F.copy(), list(map(tuple, s.uv)); extra = {}; J = list(s.J); W = list(s.W)
    for fi, f in enumerate(F):
        u = np.array([uv[v] for v in f])
        for ax in (0, 1):
            if u[:, ax].max() - u[:, ax].min() > 0.5:
                for c in range(3):
                    v = F[fi, c]
                    if uv[v][ax] < 0.5:
                        key = (v, ax)
                        if key not in extra:
                            nu = list(uv[v]); nu[ax] += 1; extra[key] = len(V); V.append(V[v]); uv.append(tuple(nu)); J.append(J[v]); W.append(W[v])
                        F[fi, c] = extra[key]
                u = np.array([uv[v] for v in F[fi]])
    uv = np.array(uv); uv = (uv - uv.min(0)) / np.maximum(uv.max(0) - uv.min(0), 1e-9)
    s.V, s.F, s.uv, s.J, s.W = np.array(V), F, uv, np.array(J), np.array(W)


def raster(UVp, F, size, faces=None):
    """texels covered by each face (UV in pixels): returns texel ids, face ids, barycentrics."""
    T = []; Fi = []; Bc = []
    for fi in (range(len(F)) if faces is None else faces):
        P = UVp[F[fi]]; x0, x1 = int(np.floor(P[:, 0].min())), int(np.ceil(P[:, 0].max())); y0, y1 = int(np.floor(P[:, 1].min())), int(np.ceil(P[:, 1].max()))
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        e1 = P[1] - P[0]; e2 = P[2] - P[0]; cr = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(cr) < 1e-12: continue
        dx, dy = gx - P[0, 0], gy - P[0, 1]; l1 = (dx * e2[1] - dy * e2[0]) / cr; l2 = (e1[0] * dy - e1[1] * dx) / cr; l0 = 1 - l1 - l2
        ins = (l0 >= -0.02) & (l1 >= -0.02) & (l2 >= -0.02)
        yy, xx = np.nonzero(ins); X = xx + x0; Y = yy + y0; ok = (X >= 0) & (X < size) & (Y >= 0) & (Y < size)
        T.append(Y[ok] * size + X[ok]); Fi.append(np.full(ok.sum(), fi)); Bc.append(np.c_[l0[ins][ok], l1[ins][ok], l2[ins][ok]])
        if not ok.any():   # a sliver covers no texel centre: it takes the texel under its centre (corners may lie in a neighbour chart)
            q = np.clip(np.floor(P.mean(0)).astype(int), 0, size - 1); T.append([q[1] * size + q[0]]); Fi.append([fi]); Bc.append([[1 / 3, 1 / 3, 1 / 3]])
    return np.concatenate(T), np.concatenate(Fi), np.concatenate(Bc)


def free_rects(cover, sizes, pad=4):
    """place rectangles (w, h) in texels where cover is False (grown by pad); returns [(x, y, w, h)]."""
    S = cover.shape[0]; occ = cover.copy()
    for _ in range(pad):
        g = occ.copy(); g[1:] |= occ[:-1]; g[:-1] |= occ[1:]; g[:, 1:] |= occ[:, :-1]; g[:, :-1] |= occ[:, 1:]; occ = g
    out = []
    for (w, h) in sizes:
        I = np.zeros((S + 1, S + 1), int); I[1:, 1:] = occ.cumsum(0).cumsum(1)
        best = None
        for y in range(pad, S - h - pad, 2):
            s = I[y + h, w:] - I[y, w:] - I[y + h, :-w] + I[y, :-w]
            xs = np.where(s[pad:S - w - pad] == 0)[0]
            if len(xs): best = (int(xs[0]) + pad, y); break
        assert best is not None, ("no free rect", w, h)
        x, y = best; out.append((x, y, w, h)); occ[max(0, y - pad):y + h + pad, max(0, x - pad):x + w + pad] = True
    return out


# ---------------------------------------------------------------- procedural paint (3D bind positions -> colour, height)
def _hash3(ix, iy, iz, seed=0):
    h = (ix * 73856093) ^ (iy * 19349663) ^ (iz * 83492791) ^ (seed * 2654435761)
    h = (h ^ (h >> 13)) * 1274126177; h = h ^ (h >> 16)
    return (h & 0xFFFFFF) / float(0xFFFFFF)


def vnoise(P, scale, seed=0):
    """3D value noise in 0..1 (trilinear on a hashed lattice)."""
    Q = P / scale; i = np.floor(Q).astype(np.int64); f = Q - i; f = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                out = out + w * _hash3(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)
    return out


def fbm(P, scale, oct=3, seed=0):
    a, s, t, n = 1.0, scale, 0.0, 0.0
    for o in range(oct): t += a * vnoise(P, s, seed + o); n += a; a *= 0.5; s *= 0.5
    return t / n


def voronoi(P, cell, seed=7):
    """distance gap F2 - F1 to jittered seeds on a cell grid, and the nearest seed's random value."""
    Q = P / cell; base = np.floor(Q).astype(np.int64); d1 = np.full(len(P), 9.0); d2 = np.full(len(P), 9.0); val = np.zeros(len(P))
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                c = base + [dx, dy, dz]
                jit = np.stack([_hash3(c[:, 0], c[:, 1], c[:, 2], seed + k) for k in range(3)], 1) * 0.8 + 0.1
                d = np.linalg.norm(Q - (c + jit), axis=1); v = _hash3(c[:, 0], c[:, 1], c[:, 2], seed + 9)
                nb = d < d1; d2 = np.where(nb, d1, np.minimum(d2, d)); val = np.where(nb, v, val); d1 = np.where(nb, d, d1)
    return (d2 - d1) * cell, val


def gauss(x): return np.exp(-0.5 * x * x)


def torso_fields(P):
    """anatomy on the bare torso (bind pose, +z front, +x his left): groove depth D and highlight Hh (0..~1)."""
    x, y, z = P[:, 0], P[:, 1], P[:, 2]; ax = np.abs(x)
    front = smooth(-0.05, 0.0, z); back = smooth(-0.06, -0.11, z)
    D = np.zeros(len(P)); Hh = np.zeros(len(P))
    pecband = smooth(0.006, 0.02, ax) * (1 - smooth(0.15, 0.19, ax))
    y_pec = 1.318 + 0.055 * (ax / 0.16) ** 2
    D += front * pecband * (gauss((y - y_pec) / 0.0085) + 0.45 * gauss((y - y_pec + 0.018) / 0.014))
    Hh += front * gauss(np.hypot((ax - 0.085) / 0.06, (y - 1.378) / 0.045))
    D += 0.8 * front * gauss(x / 0.007) * smooth(1.30, 1.32, y) * (1 - smooth(1.44, 1.47, y))
    D += front * gauss(x / 0.0055) * smooth(1.11, 1.13, y) * (1 - smooth(1.30, 1.32, y))
    absx = 1 - smooth(0.05, 0.075, ax)
    for yl in (1.262, 1.214, 1.168):
        D += 0.8 * front * gauss((y - yl) / 0.0055) * absx
        Hh += 0.6 * front * gauss(np.hypot((ax - 0.033) / 0.022, (y - yl - 0.024) / 0.016))
    D += 0.7 * front * gauss((ax - 0.074) / 0.007) * smooth(1.11, 1.14, y) * (1 - smooth(1.29, 1.32, y))
    for k in range(3):   # serratus fingers on the flanks
        D += 0.35 * front * gauss(((y - (1.33 - 0.035 * k)) + (ax - 0.12) * 0.9) / 0.0055) * smooth(0.10, 0.115, ax) * (1 - smooth(0.145, 0.165, ax))
    D += 1.2 * front * gauss(np.hypot(x / 0.006, (y - 1.125) / 0.008))
    clav = smooth(0.02, 0.04, ax) * (1 - smooth(0.14, 0.17, ax))
    Hh += 0.3 * front * gauss((y - (1.492 - 0.06 * ax)) / 0.012) * clav
    D += 0.45 * front * gauss(np.hypot((ax - 0.092) / 0.0065, (y - 1.352) / 0.0065))
    D += 0.8 * back * gauss(x / 0.008) * smooth(1.08, 1.12, y) * (1 - smooth(1.47, 1.50, y))
    D += 0.6 * back * gauss((ax - 0.072) / 0.008) * smooth(1.30, 1.33, y) * (1 - smooth(1.44, 1.47, y))
    D += 0.5 * back * gauss(((y - 1.452) + (ax - 0.08) * 0.35) / 0.007) * smooth(0.06, 0.08, ax) * (1 - smooth(0.17, 0.2, ax))
    Hh += 0.5 * back * gauss(np.hypot((ax - 0.11) / 0.05, (y - 1.28) / 0.08))
    return D, Hh


def stone_fields(P):
    gap, val = voronoi(P, 0.034); gap2, _ = voronoi(P, 0.09, seed=21)
    crack = np.maximum(1 - smooth(0.0012, 0.0042, gap), 0.8 * (1 - smooth(0.0015, 0.006, gap2)))
    grit = fbm(P, 0.012, 3, seed=3)
    return crack, val, grit


def stone_edge(P):
    """x of the stone/skin border on his right shoulder (jagged); stone where x < edge."""
    return -0.168 + 0.024 * (fbm(P, 0.03, 2, seed=11) - 0.5) * 2


def rag_lines(P):
    phi = np.arctan2(P[:, 0], P[:, 2] + 0.03)
    tri = lambda t: np.abs((t / np.pi) % 2 - 1) * 2 - 1
    top = 1.172 + 0.016 * tri(phi * 14 + 0.4) + 0.008 * (fbm(P, 0.02, 2, seed=5) - 0.5)
    bot = 0.958 + 0.022 * tri(phi * 11 + 1.3) + 0.008 * (fbm(P, 0.02, 2, seed=6) - 0.5)
    return top, bot


def seg_dist(P, Q):
    """distance from points P to the polyline Q."""
    d = np.full(len(P), 9.0)
    for a, b in zip(Q[:-1], Q[1:]):
        ab = b - a; t = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-12), 0, 1); d = np.minimum(d, np.linalg.norm(P - (a + t[:, None] * ab), axis=1))
    return d


# atlas rectangles (w, h texels); the shipped atlas only has narrow vertical gaps, so long parts run down the rectangle
SIZES = {"strap_r": (12, 96), "strap_l": (12, 96), "ring": (16, 16), "cuff": (24, 24), "hood": (24, 96)}
SWAP = {"hood"}   # uv (along, around) -> (around, along)
MARK = b"sb-tex-v1"


def lum(c): return c @ np.array([0.299, 0.587, 0.114])


def main():
    a = sys.argv[1:]
    if len(a) < 2: sys.exit(__doc__)
    src, dst = a[:2]; mp = lambda p, k: p[:-4] + f"_{k}"
    m = Mesh(src); P = find_parts(m)
    assert not any(n.startswith("sb_64") for n in m.h.names), "flail chain present: run on the shipped GLB before flail_chain.py"
    A0 = np.asarray(Image.open(mp(src, "albedo.jpg")).convert("RGB")).astype(float); S = A0.shape[0]
    drop, solids, info = build(m, P)
    for s in solids: split_uv_seams(s)
    oldF = m.F[~drop]; T, _, _ = raster(m.UV * S, oldF, S); cover = np.zeros((S, S), bool); cover.flat[T] = True
    order = sorted(solids, key=lambda s: -SIZES[s.name][0] * SIZES[s.name][1])
    rects = dict(zip([s.name for s in order], free_rects(cover, [SIZES[s.name] for s in order])))
    def uv_of(s):
        x, y, w, h = rects[s.name]; u = s.uv[:, ::-1] if s.name in SWAP else s.uv
        return np.c_[(x + 1.5 + u[:, 0] * (w - 3)) / S, (y + 1.5 + u[:, 1] * (h - 3)) / S]
    keep, V, N, UV, J, W, F, spans = assemble(m, drop, solids, uv_of)
    names = {P["shirt"]: "shirt", P["head"]: "head", P["hair"]: "hair", P["fore_l"]: "fore_l", P["fore_r"]: "fore_r", P["cape"]: "cape"}
    names.update({c: "hair" for c in P["brows"]})
    part = np.array([names.get(int(c), "other") for c in m.flab[~drop]] + [""] * (len(F) - int((~drop).sum())), object)
    for nm, (v0, v1, f0, f1) in spans.items(): part[f0:f1] = nm
    kinds = {s.name: s.kind for s in solids}
    # the shirt's collar (the up-facing faces round the neck above the collar seam, and its rim): hood cloth, edge on the seam
    T0 = m.V[m.F]; c0 = T0.mean(1); n0 = np.cross(T0[:, 1] - T0[:, 0], T0[:, 2] - T0[:, 0]); n0 /= np.linalg.norm(n0, axis=1)[:, None] + 1e-12
    rN0 = np.hypot(c0[:, 0] - NECK_AX[0], c0[:, 2] - NECK_AX[1]); sh0 = m.flab == P["shirt"]
    col0 = sh0 & (((rN0 < 0.15) & (n0[:, 1] > 0.5) & (c0[:, 1] > 1.40) & ~((np.abs(c0[:, 0]) < 0.05) & (c0[:, 1] < 1.455))) | ((rN0 < 0.12) & (c0[:, 1] > 1.455)))
    collar = np.r_[col0[~drop], np.zeros(len(F) - int((~drop).sum()), bool)]

    # ---- texels of every face we paint, with their bind-pose 3D point
    paint_f = np.where(part != "other")[0]
    T, Fi, Bc = raster(UV * S, F, S, paint_f)
    Pt = (Bc[:, :, None] * V[F[Fi]]).sum(1); pt = part[Fi]
    A = A0.copy().reshape(-1, 3); H = np.full(len(T), np.nan); newmask = np.zeros(S * S, bool)
    def setc(sel, col): A[T[sel]] = np.clip(col, 0, 255)
    # recoloured skin (face, neck, left arm, hand), hair, cape: the bake's own detail kept
    for nm, ratio in (("head", SKIN_RATIO), ("fore_l", SKIN_RATIO), ("hair", HAIR_RATIO), ("cape", CAPE_RATIO)):
        sel = pt == nm; setc(sel, A0.reshape(-1, 3)[T[sel]] * ratio)
    # the scalp painted under the hair (light grey, shows between the hair's tufts as white spikes): hair colour
    sel = np.where(pt == "head")[0]; c0 = A0.reshape(-1, 3)[T[sel]]
    y0 = 1.705 + 0.05 * smooth(0.02, 0.07, Pt[sel, 2])              # the forehead (front) keeps its skin up to the hairline
    hs = (smooth(y0, y0 + 0.03, Pt[sel, 1]) * smooth(100, 115, lum(c0)))[:, None]
    setc(sel, c0 * (SKIN_RATIO * (1 - hs) + HAIR_RATIO * hs))
    neck = (pt == "head") & (Pt[:, 1] < 1.52); S0 = np.median(A0.reshape(-1, 3)[T[neck]], 0) * SKIN_RATIO
    arm = (pt == "fore_l") & (Pt[:, 0] < 0.40); S_arm = np.median(A0.reshape(-1, 3)[T[arm]], 0) * SKIN_RATIO
    armr = (pt == "fore_r") & (Pt[:, 0] > -0.40); L_st = np.median(lum(A0.reshape(-1, 3)[T[armr]]))
    # right forearm + hand: stone on its own shading
    sel = pt == "fore_r"; p = Pt[sel]; crack, val, grit = stone_fields(p)
    L = lum(A0.reshape(-1, 3)[T[sel]])[:, None]
    setc(sel, L * STONE * (0.88 + 0.24 * val[:, None]) * (0.92 + 0.16 * grit[:, None]) * (1 - 0.5 * crack[:, None]))
    H[sel] = -0.0028 * crack + 0.0010 * (val - 0.5); newmask[T[sel]] = True
    # the shirt shell: bare torso, stone shoulder, rag at the waist
    sel = np.where(pt == "shirt")[0]; p = Pt[sel]; x, y = p[:, 0], p[:, 1]
    D, Hh = torso_fields(p)
    base = S0[None] * (1 - smooth(0.17, 0.30, x))[:, None] + S_arm[None] * smooth(0.17, 0.30, x)[:, None]
    skin = base * (1 - 0.32 * np.clip(D, 0, 1.4))[:, None] * (1 + 0.10 * Hh)[:, None] * (0.95 + 0.10 * fbm(p, 0.025, 2, seed=2))[:, None]
    hsk = -0.0035 * np.clip(D, 0, 1.4) + 0.0025 * Hh
    dS = np.min([seg_dist(p, s.Q) for s in solids if s.name.startswith("strap")], 0)
    sh = 1 - smooth(0.017, 0.024, dS); skin *= (1 - 0.3 * sh)[:, None]
    dR = np.linalg.norm(p - next(s.Q[0] for s in solids if s.name == "ring"), axis=1); skin *= (1 - 0.35 * (1 - smooth(0.02, 0.03, dR)))[:, None]
    col = skin; h = hsk
    # stone where the vertex weights say upper arm (right) and x is past the jagged edge
    wsel = Fi[sel]; jr = [m.ji["upperarm_r"], m.ji["lowerarm_r"], m.ji["clavicle_r"]]
    wv = np.array([[(W[v] * np.isin(J[v], jr)).sum() for v in F[f]] for f in wsel]); wr = (Bc[sel] * wv).sum(1)
    edge = stone_edge(p); st = (x < edge) & (wr > 0.3)
    crack, val, grit = stone_fields(p)
    stone = L_st * STONE[None] * (0.88 + 0.24 * val[:, None]) * (0.92 + 0.16 * grit[:, None]) * (1 - 0.5 * crack[:, None])
    stone *= (1 - 0.55 * gauss((x - edge) / 0.0035))[:, None]
    col = np.where(st[:, None], stone, col); h = np.where(st, -0.0028 * crack + 0.0010 * (val - 0.5), h)
    top, bot = rag_lines(p); rg = y < top
    streak = vnoise(p * np.array([1, 0.15, 1]), 0.012, seed=4)
    rag = RAG[None] * (0.78 + 0.36 * streak[:, None]) * (1 - 0.40 * gauss((y - top + 0.004) / 0.004))[:, None]
    rag = np.where((y < bot)[:, None], TROUSER[None] * (0.9 + 0.2 * streak[:, None]), rag)
    col = np.where(rg[:, None], rag, col); h = np.where(rg, 0.0008 * streak - 0.0015 * gauss((y - top) / 0.004), h)
    # the shirt's stand collar round the neck base: the hood's cloth neck wrap (the hood lies on it), not a flap of skin
    cw = collar[Fi[sel]].astype(float)
    wrap = CLOTH[None] * (0.78 + 0.22 * fbm(p, 0.02, 2, seed=14))[:, None] * (0.80 + 0.20 * smooth(1.43, 1.50, y))[:, None]
    col = col * (1 - cw[:, None]) + wrap * cw[:, None]; h = h * (1 - cw) + 0.0006 * fbm(p, 0.02, 2, seed=14) * cw
    setc(sel, col); H[sel] = h; newmask[T[sel]] = True
    # the neck inside the collar's front notch: plain neck skin (the bake left it grey in the shirt's shadow)
    sel = np.where((pt == "head") & (Pt[:, 1] < 1.50) & (Pt[:, 2] > 0.0))[0]; p = Pt[sel]
    setc(sel, S0[None] * (0.92 + 0.12 * fbm(p, 0.02, 2, seed=15))[:, None])
    # new solids
    for nm in spans:
        sel = pt == nm; p = Pt[sel]; k = kinds[nm]
        if k == "leather": c = LEATHER[None] * (0.85 + 0.3 * fbm(p, 0.01, 2, seed=8))[:, None]
        elif k == "iron":
            c = IRON[None] * (0.8 + 0.4 * fbm(p, 0.006, 2, seed=9))[:, None]
            rust = smooth(0.58, 0.7, fbm(p, 0.01, 2, seed=10)); c = c * (1 - rust[:, None]) + np.array([72, 46, 30.0]) * rust[:, None]
        else:
            n1 = fbm(p, 0.03, 3, seed=12); fold = vnoise(p * np.array([1, 0.25, 1]), 0.02, seed=13)
            c = CLOTH[None] * (0.82 + 0.25 * n1 + 0.15 * fold)[:, None]
            if nm == "hood":   # fold valleys darker, the neck lip's inside in shadow, a worn darker band at the torn edge
                t = np.arctan2(p[:, 0] - NECK_AX[0], -(p[:, 2] - NECK_AX[1])); r = np.hypot(p[:, 0] - NECK_AX[0], p[:, 2] - NECK_AX[1])
                ro = np.interp(np.degrees(np.abs(t)), [h[0] for h in HOOD], [h[1][1] for h in HOOD])
                fold = np.sin(6.0 * t + 0.5) + 0.4 * np.sin(11.0 * t + 1.3)
                c *= (0.88 + 0.10 * fold)[:, None] * (1 - 0.35 * smooth(0.105, 0.09, r))[:, None] * (1 - 0.25 * smooth(0.80, 0.97, r / ro))[:, None]
        setc(sel, c); H[sel] = 0.0; newmask[T[sel]] = True
    A = A.reshape(S, S, 3)

    # ---- normal map from the height field: slope along each face's u / v directions (bake-maps convention n = (-dh/du, +dh/drow, 1))
    hv = ~np.isnan(H); idx = np.where(hv)[0]; p = Pt[idx]; e = 0.0015; f_of = Fi[idx]; ptn = pt[idx]
    def field(q, names_):
        out = np.zeros(len(q))
        for nm in np.unique(names_):
            mm = names_ == nm; qq = q[mm]
            if nm == "fore_r": c_, v_, _ = stone_fields(qq); out[mm] = -0.0028 * c_ + 0.0010 * (v_ - 0.5)
            elif nm == "shirt": out[mm] = shirt_height(qq, m, solids)
            else: out[mm] = 0
        return out
    grad = np.zeros((len(idx), 3))
    for d in range(3):
        dv = np.zeros(3); dv[d] = e; grad[:, d] = (field(p + dv, ptn) - field(p - dv, ptn)) / (2 * e)
    Fv = V[F[f_of]]; Uv = UV[F[f_of]] * S
    e1 = Fv[:, 1] - Fv[:, 0]; e2 = Fv[:, 2] - Fv[:, 0]; d1 = Uv[:, 1] - Uv[:, 0]; d2 = Uv[:, 2] - Uv[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)
    dPdu = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / det[:, None]; dPdv = (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / det[:, None]
    su = (grad * unit(dPdu)).sum(1); sv = (grad * unit(dPdv)).sum(1)
    nrm = unit(np.c_[-su, sv, np.ones(len(su))])
    NM = np.zeros((S * S, 3)); NM[:, 2] = 1; NM[T[idx]] = nrm; nmask = np.zeros(S * S, bool); nmask[T[idx]] = True
    # padding: grow repainted colour and normals into the gutters (texels no face covers), 6 texels
    allT, _, _ = raster(UV * S, F, S); covered = np.zeros(S * S, bool); covered[allT] = True
    A, NM = pad(A.reshape(-1, 3), NM, newmask | nmask, covered, S, 6)
    A = A.reshape(S, S, 3)
    # write the maps
    alb = Image.fromarray(np.clip(A, 0, 255).round().astype(np.uint8))
    alb.save(mp(dst, "albedo.jpg"), "JPEG", quality=82, optimize=True, progressive=True, comment=MARK)
    N0 = Image.open(mp(src, "normal.jpg")).convert("RGB"); ns = N0.size[0]
    nimg = Image.fromarray(((NM.reshape(S, S, 3) * 0.5 + 0.5) * 255).round().clip(0, 255).astype(np.uint8)).resize((ns, ns), Image.BOX)
    mk = Image.fromarray((np.asarray(pad_mask((newmask | nmask).reshape(S, S), covered.reshape(S, S), 6)).astype(np.uint8) * 255)).resize((ns, ns), Image.BOX)
    Nout = np.asarray(N0).astype(float); wgt = (np.asarray(mk).astype(float) / 255)[..., None]
    Nout = Nout * (1 - wgt) + np.asarray(nimg).astype(float) * wgt
    Image.fromarray(Nout.round().astype(np.uint8)).save(mp(dst, "normal.jpg"), "JPEG", quality=88, optimize=True, progressive=True, comment=MARK)
    for k in ("ao.jpg", "glow.png"):
        if os.path.abspath(mp(src, k)) != os.path.abspath(mp(dst, k)): Image.open(mp(src, k)).save(mp(dst, k)) if k.endswith("png") else open(mp(dst, k), "wb").write(open(mp(src, k), "rb").read())

    # ---- the GLB
    j, b = m.j, bytearray(m.b)
    j.setdefault("extras", {}).setdefault("sb_patches", []).append("bastian_card")
    b2 = G.set_geometry(j, b, V, N, UV, J, W, F); G.save(dst, j, b2)
    report(m, keep, info, solids, spans, dst, src, rects)


def shirt_height(p, m, solids):
    D, Hh = torso_fields(p); h = -0.0035 * np.clip(D, 0, 1.4) + 0.0025 * Hh
    edge = stone_edge(p); crack, val, _ = stone_fields(p)
    h = np.where((p[:, 0] < edge) & (p[:, 1] > 1.30), -0.0028 * crack + 0.0010 * (val - 0.5), h)
    top, bot = rag_lines(p); streak = vnoise(p * np.array([1, 0.15, 1]), 0.012, seed=4)
    return np.where(p[:, 1] < top, 0.0008 * streak - 0.0015 * gauss((p[:, 1] - top) / 0.004), h)


def grow(m, n):
    for _ in range(n):
        g = m.copy(); g[1:] |= m[:-1]; g[:-1] |= m[1:]; g[:, 1:] |= m[:, :-1]; g[:, :-1] |= m[:, 1:]; m = g
    return m


def pad_mask(mask, covered, n):
    out = mask.copy()
    for _ in range(n): out = (grow(out, 1) & ~covered) | out
    return out


def pad(A, NM, mask, covered, S, n):
    """copy the repainted texels' colour and normal into neighbouring gutter texels (not covered by any face)."""
    A = A.reshape(S, S, 3).copy(); NM = NM.reshape(S, S, 3).copy(); mk = mask.reshape(S, S).copy(); cov = covered.reshape(S, S)
    for _ in range(n):
        acc = np.zeros((S, S, 3)); accn = np.zeros((S, S, 3)); cnt = np.zeros((S, S))
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sm = np.roll(mk, (dy, dx), (0, 1)); acc += np.roll(A, (dy, dx), (0, 1)) * sm[..., None]; accn += np.roll(NM, (dy, dx), (0, 1)) * sm[..., None]; cnt += sm
        new = (cnt > 0) & ~mk & ~cov
        A[new] = acc[new] / cnt[new][:, None]; NM[new] = unit(accn[new]); mk |= new
    return A.reshape(-1, 3), NM.reshape(-1, 3)


def report(m, keep, info, solids, spans, dst, src, rects):
    h0 = m.h; h2 = G.Hero(dst); n_old = int(keep.sum())
    P2, _ = h2.skin(); assert np.abs(P2 - h2.V).max() < 2e-4, ("rest skin moved", float(np.abs(P2 - h2.V).max()))
    old = np.where(keep)[0]
    same = (np.abs(h2.V[:n_old] - h0.V[old]).max(1) < 1e-6) & (np.abs(h2.UV[:n_old] - h0.UV[old]).max(1) < 1e-4) & (np.abs(h2.W[:n_old] - h0.W[old]).max(1) < 1e-4) & (h2.J[:n_old] == h0.J[old]).all(1)
    print(json.dumps(info))
    print(f"[card] old vertices kept {n_old} of {len(h0.V)}; identical {int(same.sum())}, changed {int((~same).sum())} "
          f"(expected: the tucked sleeve ends {info['tucked']} + the mirrored flail {info['flail_verts']})")
    assert (~same).sum() <= info["tucked"] + info["flail_verts"], "an untouched vertex changed"
    for s in solids:
        wid = G.weld(s.V, 1e-6); Fw = wid[s.F]
        print(f"[card] {s.name}: {len(s.V)} verts, {len(s.F)} tris, closed {closed(Fw)}, oriented {oriented(Fw)}, volume {volume(s.V, s.F) * 1e6:.1f} cm3, rect {rects[s.name]}")
        assert closed(Fw) and oriented(Fw) and volume(s.V, s.F) > 0, s.name
    print(f"[card] {len(h2.V)} verts, {len(h2.F)} tris (Epic band 15000-19000)")


if __name__ == "__main__":
    main()
