"""Ysabeau, body pass 9 (L367), after ysabeau_backtidy.py: patches the GLB IN PLACE, once. Skin weights, plus the hair
normals of part D (which adds a few split vertices); no vertex moves, no texel changes. Wing vertices and wing weights are never touched (asserted).
  python ysabeau_neckfall.py HERO.glb

Why (real build 50763800946 failed the tear gate, Sword_Attack 2 area 208 against a limit of 190):
  - Pass 8 gave every skin vertex under the collar's rim the nearest collar vertex's weights, and left the row above on
    the Head: one edge carried the whole difference between clavicle and head, and tore in the sword swing (20 triangles,
    40 cm2). The neck now has a falloff: collar weights at the rim, running out to the vertex's own weights over
    NECK_FALL above it, inside the neck column only (the chin and jaw keep theirs).
  - The collar ring itself jumped between clavicle and neck_01 from one vertex to the next (older stretching at the back
    of the collar). Its weights are relaxed over the ring first (RELAX_IT rounds of neighbour averaging, the ring's
    outer edge held), so the skin under the rim takes an even mix.
  - The same relaxing on a small patch at the hem of the right hip (pelvis against spine_01). The leggings between the
    legs are left alone: their midline points already share both thighs, the stretch there is three long triangles
    of a coarse inseam, and relaxing it spread the stretch (48 -> 81 cm2).
  - D, hair (real build 50763800946, head shots 009-011, matched with the shot's own perspective camera): the big
    grey-green wedges behind her left ear and inside the lock by her right eye are hair triangles that FACE the camera
    while their stored normals point sideways. Pass 8 found them (normals under 0.6 against the facing) but aimed
    them along the hair mass's outward direction, which is right seen from behind and sideways seen from the front.
    They now take the hair's own surface normal (area-weighted over the welded point); where a fold is too sharp for
    one normal, that corner gets its own vertex with the triangle's facing."""
import sys, os, numpy as np
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_facetrim import ss, unit

NECK_FALL = 0.045       # the neck's weights run from the collar's to its own over this height above the rim
RELAX_IT = 12           # rounds of neighbour averaging
COLLAR_R, COLLAR_Y = 0.14, 1.44        # the collar ring: tunic vertices inside this radius of the neck axis, above this height
HAIR_NF = 0.6           # a hair triangle whose stored normals are under this against its own facing (as pass 8)
SPOTS = (((-0.12, 1.01, 0.06), 0.05),)   # older stretch spot, the hem at the right hip: bind centre, radius


def main():
    glb = sys.argv[1]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_backtidy"), "run ysabeau_backtidy.py first"
    assert not ex.get("ysabeau_neckfall"), "this GLB already has this pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float); F = h.F
    J = h.J.copy(); Wt = h.W.astype(float).copy(); jn = h.jnames; nj = len(jn)
    J0, W0 = J.copy(), Wt.copy()
    wid = G.weld(V); lab = G.components(F, wid)
    dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(len(V))])
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()), set(dom[v]))
    pick = lambda test: [c for c, (lo, hi, n, d) in comp.items() if test(lo, hi, n, d)]
    wings = pick(lambda lo, hi, n, d: any(x.startswith(("sb_3", "sb_7")) for x in d))
    tunic = pick(lambda lo, hi, n, d: n > 1000 and 0.9 < lo[1] < 1.1 and 1.45 < hi[1] < 1.6 and hi[0] - lo[0] < 0.5)
    neck = pick(lambda lo, hi, n, d: n > 200 and lo[1] > 1.43 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2)
    head = pick(lambda lo, hi, n, d: n > 1000 and lo[1] > 1.45 and hi[1] > 1.7)
    pants = pick(lambda lo, hi, n, d: n > 800 and lo[1] < 0.5 and 0.95 < hi[1] < 1.1 and d <= {"pelvis", "thigh_l", "thigh_r", "calf_l", "calf_r", "spine_01"})
    assert len(tunic) == 1 and len(neck) == 1 and len(head) == 1 and len(pants) == 1 and len(wings) >= 1, (tunic, neck, head, pants, wings)
    wingv = np.unique(F[np.isin(lab, wings)])

    D = np.zeros((len(V), nj))                                      # dense weights
    for k in range(4): np.add.at(D, (np.arange(len(V)), J[:, k]), Wt[:, k])
    nw = wid.max() + 1; cnt = np.bincount(wid, minlength=nw).astype(float)
    Dw = np.zeros((nw, nj)); np.add.at(Dw, wid, D); Dw /= cnt[:, None]          # one row per welded point
    Pw = np.zeros((nw, 3)); np.add.at(Pw, wid, V); Pw /= cnt[:, None]
    e = np.unique(np.sort(np.vstack([wid[F[:, [0, 1]]], wid[F[:, [1, 2]]], wid[F[:, [2, 0]]]]), axis=1), axis=0)
    e = e[e[:, 0] != e[:, 1]]

    def relax(free, its=RELAX_IT):
        """neighbour averaging of the weights of the welded points in `free`; every other point is held"""
        m = free[e[:, 0]] | free[e[:, 1]]; a, b_ = e[m, 0], e[m, 1]
        deg = np.zeros(nw); np.add.at(deg, a, 1); np.add.at(deg, b_, 1)
        for _ in range(its):
            acc = np.zeros((nw, nj)); np.add.at(acc, a, Dw[b_]); np.add.at(acc, b_, Dw[a])
            Dw[free] = 0.5 * Dw[free] + 0.5 * acc[free] / np.maximum(deg[free], 1)[:, None]
        return int(free.sum())

    inw = lambda verts: np.isin(np.arange(nw), wid[verts])
    # ---- the collar ring ----
    tv = np.unique(F[lab == tunic[0]]); cxz = V[tv[V[tv, 1] > 1.44]][:, [0, 2]].mean(0)
    rad = lambda p: np.hypot(p[:, 0] - cxz[0], p[:, 2] - cxz[1]); ang = lambda p: np.arctan2(p[:, 0] - cxz[0], p[:, 2] - cxz[1])
    ring = tv[(rad(V[tv]) < COLLAR_R) & (V[tv, 1] > COLLAR_Y)]
    n_ring = relax(inw(ring))
    # ---- older stretch spot: the hem at the right hip ----
    body = np.unique(F[np.isin(lab, tunic + pants)]); n_spot = []
    for c, r in SPOTS:
        n_spot.append(relax(inw(body[np.linalg.norm(V[body] - np.array(c), axis=1) < r])))
    # ---- the neck: collar weights at the rim, its own weights NECK_FALL above it ----
    collar = tv[(rad(V[tv]) < 0.13) & (V[tv, 1] > 1.44)]
    rimv = tv[(rad(V[tv]) < 0.12) & (V[tv, 1] > 1.47)]; ra = ang(V[rimv])
    def y_rim(a):
        d = np.abs((ra[None, :] - a[:, None] + np.pi) % (2 * np.pi) - np.pi)
        return np.where(d < np.radians(14), V[rimv, 1][None, :], -9).max(1)
    tfc = np.nonzero(lab == tunic[0])[0]
    from collections import Counter
    ec = Counter()
    for a_, b_ in ((0, 1), (1, 2), (2, 0)):
        for x, y in zip(wid[F[tfc, a_]], wid[F[tfc, b_]]): ec[(min(x, y), max(x, y))] += 1
    bw = np.array(sorted({k for (x, y), n_ in ec.items() if n_ == 1 for k in (x, y)}))
    loop = bw[(rad(Pw[bw]) < 0.11) & (Pw[bw, 1] > 1.46)]; la = ang(Pw[loop]); o = np.argsort(la)
    r_in = lambda a: np.interp(a, np.r_[la[o][-1] - 2 * np.pi, la[o], la[o][0] + 2 * np.pi], np.r_[rad(Pw[loop])[o][-1], rad(Pw[loop])[o], rad(Pw[loop])[o][0]])
    sw = np.unique(wid[np.unique(F[np.isin(lab, neck + head)])]); sw = sw[Pw[sw, 1] < 1.62]
    a = ang(Pw[sw]); hgt = Pw[sw, 1] - y_rim(a)
    g = 1 - ss(r_in(a) + 0.004, r_in(a) + 0.02, rad(Pw[sw]))        # the neck column only: chin and jaw keep their weights
    t = np.clip(hgt / NECK_FALL, 0, 1); t = np.where(hgt <= 0, 0.0, t) * g + (1 - g)
    t = np.where(hgt <= -0.002, 0.0, t)                              # under the rim: the collar's weights, as pass 8 set them
    _, nn = cKDTree(Pw[wid[collar]]).query(Pw[sw])
    Dw[sw] = (1 - t)[:, None] * Dw[wid[collar]][nn] + t[:, None] * Dw[sw]
    n_neck = int(((t > 0) & (t < 1)).sum())

    # ---- hair: a triangle whose stored normals stand across it gets normals from the hair's own surface ----
    hair = pick(lambda lo, hi, n, d: n >= 100 and hi[1] > 1.55 and lo[1] > 1.3 and any(x.startswith("sb_4") for x in d)
                or (n >= 200 and d <= {"Head", "neck_01", "spine_03"} and hi[1] > 1.6 and lo[1] > 1.3))
    hair = [c for c in hair if c not in head + neck]; assert len(hair) >= 4, hair
    hf = np.nonzero(np.isin(lab, hair))[0]
    fnr = np.cross(V[F[hf, 1]] - V[F[hf, 0]], V[F[hf, 2]] - V[F[hf, 0]]); fnh = unit(fnr)
    across = lambda: ((N[F[hf]] * fnh[:, None, :]).sum(2) < HAIR_NF)
    bad0 = across().any(1); hv = np.unique(F[hf[bad0]])
    accn = np.zeros((nw, 3)); np.add.at(accn, wid[F[hf]].ravel(), np.repeat(fnr, 3, axis=0))     # area-weighted, over the welded point
    N[hv] = unit(accn[wid[hv]])
    still = across(); F = F.copy(); addV = []                       # a fold too sharp for one normal: that corner gets its own vertex
    for fi, k in zip(*np.nonzero(still)):
        addV.append((F[hf[fi], k], fnh[fi])); F[hf[fi], k] = len(V) + len(addV) - 1
    n_bad, n_split = int(bad0.sum()), len(addV)
    if addV:
        src = np.array([a_ for a_, _ in addV])
        V = np.vstack([V, V[src]]); N = np.vstack([N, np.array([n_ for _, n_ in addV])]); UV = np.vstack([UV, UV[src]])
        J = np.vstack([J, J[src]]); Wt = np.vstack([Wt, Wt[src]]); J0 = np.vstack([J0, J0[src]]); W0 = np.vstack([W0, W0[src]])
        wid = np.r_[wid, wid[src]]
    assert not np.isin(hv, wingv).any()

    ch = inw(ring) | inw(np.unique(F[np.isin(lab, neck + head)]))
    for c, r in SPOTS: ch |= inw(body[np.linalg.norm(V[body] - np.array(c), axis=1) < r])
    ch[wid[wingv]] = False
    cv = np.nonzero(ch[wid])[0]
    top = np.argsort(-Dw[wid[cv]], axis=1)[:, :4]; tw = np.take_along_axis(Dw[wid[cv]], top, 1); tw /= tw.sum(1, keepdims=True)
    J[cv] = top.astype(J.dtype); Wt[cv] = tw
    assert np.array_equal(J[wingv], J0[wingv]) and np.array_equal(Wt[wingv], W0[wingv])
    un = np.setdiff1d(np.arange(len(V)), cv); assert np.array_equal(J[un], J0[un]) and np.array_equal(Wt[un], W0[un])
    print(f"[neckfall] collar ring: {n_ring} points relaxed; neck: {n_neck} points on the falloff over {NECK_FALL * 100:.1f} cm; "
          f"hip hem {n_spot[0]} points relaxed; {len(cv)} vertices re-weighted; hair: {n_bad} triangles with normals across them rebuilt from the surface, {n_split} corners split off")
    j.setdefault("asset", {}).setdefault("extras", {})["ysabeau_neckfall"] = 1
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
