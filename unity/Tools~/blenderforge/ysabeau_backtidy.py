"""Ysabeau, body pass 8 (L367), after ysabeau_legcalm.py: patches the GLB IN PLACE, once. No map changes.
  python ysabeau_backtidy.py HERO.glb

Wing vertices are never touched (asserted); no texel changes at all (the albedo is only read). What it does, and why (real build 50746133902):
  - Back collar: the neck piece is a skin drum whose lower flange ran out THROUGH the collar's inner wall to the tunic's
    outer wall, so it showed as a jagged skin edge in the collar and came through the tunic as loose flecks just below
    the neckline when she moved. Every skin vertex below the collar's rim now stays COLLAR_GAP inside the inner wall and
    moves with the collar (the nearest collar vertex's weights); skin triangles wholly under the rim's cover go. The
    black slivers on the rim at the nape (the "nape hole") were rim triangles sampling black texels: they take the
    caps' leather texel.
  - Seat: loose 1-3 triangle brown shards lay on the leggings under the hem (and a few on the thighs and as teeth over the
    waist ring). They are separate welded parts with nothing under them to hide; they go.
  - Hair: the pale fleck on the back lock and the grey-green shards at the tips are hair triangles whose stored normals
    stand across the triangle (under HAIR_NF), so the edge light takes them for a silhouette in the middle of the hair.
    Their vertices take the hair mass's own outward direction (from the head-to-nape line).
  - Shoulder caps: the gold band ran right round each cap, so it stopped dead where the cap sinks into the back. It now
    runs only round the arm side and tapers to a point towards the neck, front and back."""
import sys, os, numpy as np
from collections import Counter
from scipy.spatial import cKDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
from ysabeau_facetrim import unit

COLLAR_GAP = 0.004      # skin below the rim stays this far inside the collar's inner wall
COLLAR_DEEP = 0.012     # skin triangles this far under the wall's lower edge are never seen: removed
HAIR_NF = 0.6           # a hair triangle whose stored normals are under this against its own facing is a shard
HAIR_A, HAIR_B = np.array([0.0, 1.68, -0.01]), np.array([0.0, 1.42, -0.06])   # head-to-nape line of the hair mass
SHARD_MAX = 8           # a loose part of at most this many triangles


def main():
    glb = sys.argv[1]; alb_p = sys.argv[2] if len(sys.argv) > 2 else glb.replace(".glb", "_albedo.jpg")   # the albedo is only read
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_legcalm"), "run ysabeau_legcalm.py first"
    assert not ex.get("ysabeau_backtidy"), "this GLB already has this pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); UV = h.UV.astype(float).copy(); F = h.F.copy()
    J = h.J.copy(); Wt = h.W.astype(float).copy(); jn = h.jnames
    V0, N0, UV0, F0 = V.copy(), N.copy(), UV.copy(), F.copy()
    wid = G.weld(V); lab = G.components(F, wid)
    dom = np.array([jn[J[i][np.argmax(Wt[i])]] for i in range(len(V))])
    comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()), set(dom[v]))
    pick = lambda test: [c for c, (lo, hi, n, d) in comp.items() if test(lo, hi, n, d)]
    wings = pick(lambda lo, hi, n, d: hi[0] - lo[0] > 0.3 and hi[1] - lo[1] > 0.5 and hi[2] < 0)
    tunic = pick(lambda lo, hi, n, d: n > 1000 and 0.9 < lo[1] < 1.1 and 1.45 < hi[1] < 1.6)
    neck = pick(lambda lo, hi, n, d: n > 200 and lo[1] > 1.43 and hi[1] < 1.56 and hi[0] - lo[0] < 0.2)
    head = pick(lambda lo, hi, n, d: n > 1000 and lo[1] > 1.45 and hi[1] > 1.7)
    hair = pick(lambda lo, hi, n, d: n >= 100 and hi[1] > 1.55 and lo[1] > 1.3 and any(x.startswith("sb_4") for x in d)
                or (n >= 200 and d <= {"Head", "neck_01", "spine_03"} and hi[1] > 1.6 and lo[1] > 1.3))
    hair = [c for c in hair if c not in head + neck]
    caps = pick(lambda lo, hi, n, d: n == 40 and d <= {"clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r"})
    assert len(tunic) == 1 and len(neck) == 1 and len(head) == 1 and len(wings) >= 1 and len(caps) == 2 and len(hair) >= 4, (tunic, neck, head, wings, caps, hair)
    wingv = np.unique(F[np.isin(lab, wings)])
    fn_of = lambda fs: unit(np.cross(V[F[fs, 1]] - V[F[fs, 0]], V[F[fs, 2]] - V[F[fs, 0]]))

    # ---- back collar ----
    tf = np.nonzero(lab == tunic[0])[0]; tv = np.unique(F[tf])
    cxz = V[tv[V[tv, 1] > 1.44]][:, [0, 2]].mean(0)
    ang = lambda p: np.arctan2(p[:, 0] - cxz[0], p[:, 2] - cxz[1]); rad = lambda p: np.hypot(p[:, 0] - cxz[0], p[:, 2] - cxz[1])
    e = Counter()
    for a_, b_ in ((0, 1), (1, 2), (2, 0)):
        for x, y in zip(wid[F[tf, a_]], wid[F[tf, b_]]): e[(min(x, y), max(x, y))] += 1
    rep = {}
    for i in tv: rep.setdefault(wid[i], i)
    bv = np.array(sorted({rep[k] for (x, y), n_ in e.items() if n_ == 1 for k in (x, y)}))
    loop = bv[(rad(V[bv]) < 0.11) & (V[bv, 1] > 1.46)]            # the neck hole: the inner wall's lower edge
    assert len(loop) >= 12, len(loop)
    la = ang(V[loop]); o = np.argsort(la); la, lr, ly = la[o], rad(V[loop])[o], V[loop, 1][o]
    per = lambda a, vals: np.interp(a, np.r_[la[-1] - 2 * np.pi, la, la[0] + 2 * np.pi], np.r_[vals[-1], vals, vals[0]])
    r_in = lambda a: per(a, lr); y_b = lambda a: per(a, ly)
    rimv = tv[(rad(V[tv]) < 0.12) & (V[tv, 1] > 1.47)]; ra = ang(V[rimv])
    def y_rim(a):
        d = np.abs((ra[None, :] - a[:, None] + np.pi) % (2 * np.pi) - np.pi)
        return np.where(d < np.radians(14), V[rimv, 1][None, :], -9).max(1)
    sv = np.unique(F[np.isin(lab, neck + head)]); sv = sv[V[sv, 1] < 1.56]
    a = ang(V[sv]); r = rad(V[sv]); under = V[sv, 1] < y_rim(a) - 0.002
    lim = r_in(a) - COLLAR_GAP; mv = under & (r > lim)
    k = np.where(mv, lim / np.maximum(r, 1e-9), 1.0)
    V[sv, 0] = cxz[0] + (V[sv, 0] - cxz[0]) * k; V[sv, 2] = cxz[1] + (V[sv, 2] - cxz[1]) * k
    collar = tv[(rad(V[tv]) < 0.13) & (V[tv, 1] > 1.44)]
    _, nn = cKDTree(V[collar]).query(V[sv[under]])
    J[sv[under]] = J[collar[nn]]; Wt[sv[under]] = Wt[collar[nn]]
    sf = np.nonzero(np.isin(lab, neck + head))[0]; fa = ang(V[F[sf]].reshape(-1, 3)).reshape(-1, 3)
    deep = (V[F[sf], 1] < y_b(fa.ravel()).reshape(-1, 3) - COLLAR_DEEP).all(1) & (V[F[sf], 1] < 1.56).all(1)
    drop = np.zeros(len(F), bool); drop[sf[deep]] = True
    n_collar, n_deep = int(mv.sum()), int(deep.sum())

    # ---- loose shards on the seat, the thighs and over the waist ring ----
    shards = pick(lambda lo, hi, n, d: n <= SHARD_MAX and (
        (d <= {"pelvis", "thigh_l", "thigh_r"} and 0.55 < (lo[1] + hi[1]) / 2 < 1.06)
        or (d <= {"spine_02", "spine_03"} and 1.24 < (lo[1] + hi[1]) / 2 < 1.30 and abs((lo[0] + hi[0]) / 2) > 0.09 and (lo[2] + hi[2]) / 2 < 0 and n >= 3)))
    drop |= np.isin(lab, shards)

    # ---- hair: shard triangles take the hair mass's outward direction ----
    hf = np.nonzero(np.isin(lab, hair))[0]; fn = fn_of(hf)
    bad = ((N[F[hf]] * fn[:, None, :]).sum(2) < HAIR_NF).any(1)
    hv = np.unique(F[hf[bad]])
    ab = HAIR_B - HAIR_A; t = np.clip(((V[hv] - HAIR_A) @ ab) / (ab @ ab), 0, 1)
    N[hv] = unit(V[hv] - (HAIR_A + t[:, None] * ab))

    # ---- shoulder caps: the gold band only round the arm side, tapering to a point towards the neck ----
    for c in caps:
        cf = np.nonzero(lab == c)[0]; uvk = np.round(UV[F[cf, 0]] * 1024).astype(int)
        keys, cnt = np.unique(uvk, axis=0, return_counts=True); assert len(keys) == 2 and sorted(cnt) == [16, 24], (keys, cnt)
        gold_uv, lea_uv = UV[F[cf[(uvk == keys[np.argmin(cnt)]).all(1)][0], 0]].copy(), UV[F[cf[(uvk == keys[np.argmax(cnt)]).all(1)][0], 0]].copy()
        gf = cf[(uvk == keys[np.argmin(cnt)]).all(1)]; cv = np.unique(F[cf])
        side = 1.0 if V[cv, 0].mean() > 0 else -1.0
        pw, pn = np.unique(wid[F[cf]], return_counts=True); assert pn.max() == 8 and (pn == 8).sum() == 1    # the pole: the one point 8 triangles share
        pole = V[cv[wid[cv] == pw[np.argmax(pn)]][0]]; cc = np.array([side * 0.175, 0.0, pole[2]])
        gv = np.unique(F[gf]); ph = np.arctan2(V[gv, 2] - cc[2], V[gv, 0] - cc[0]); kk = np.round(ph / (np.pi / 4)).astype(int) % 8
        R2, R3 = {}, {}
        for q in range(8):
            g = gv[kk == q]; ys = V[g, 1]; assert len(g) >= 2 and ys.max() - ys.min() > 0.004, (q, len(g))
            R3[q] = g[np.argmin(ys)]; R2[q] = g[np.argmax(ys)]
        cy = np.mean([V[R2[q], 1] for q in range(8)]) - 0.01; cc[1] = cy
        out_k = 0 if side > 0 else 4                                   # the ring point straight out along the arm
        tris = []                                                      # (three source vertices, gold?)
        for q in range(8):
            q1 = (q + 1) % 8; rel = (q - out_k) % 8                    # sectors rel 6,7,0,1 are the arm side
            if rel in (6, 7, 0, 1): tris += [((R2[q], R2[q1], R3[q1]), True), ((R2[q], R3[q1], R3[q]), True)]
            elif rel == 2: tris += [((R2[q], R2[q1], R3[q1]), False), ((R2[q], R3[q1], R3[q]), True)]      # full at q, a point at q+1
            elif rel == 5: tris += [((R2[q], R2[q1], R3[q]), False), ((R2[q1], R3[q1], R3[q]), True)]      # a point at q, full at q+1
            else: tris += [((R2[q], R2[q1], R3[q1]), False), ((R2[q], R3[q1], R3[q]), False)]
        assert len(tris) == len(gf)
        src = [(V[list(t3)].copy(), J[list(t3)].copy(), Wt[list(t3)].copy(), g_) for t3, g_ in tris]
        for f, (p, jj, ww, g_) in zip(gf, src):
            n_ = unit(np.cross(p[1] - p[0], p[2] - p[0]))
            if n_ @ (p.mean(0) - cc) < 0: p, jj, ww, n_ = p[::-1], jj[::-1], ww[::-1], -n_
            V[F[f]] = p; J[F[f]] = jj; Wt[F[f]] = ww; UV[F[f]] = gold_uv if g_ else lea_uv
            N[F[f]] = unit(0.12 * n_ + 0.88 * unit(p - cc))

    # ---- the nape hole: collar triangles that sample black texels (or, at the back, skin) take the caps' leather texel ----
    A = np.asarray(Image.open(alb_p).convert("RGB")).astype(float); Hh, Ww = A.shape[:2]
    cf_ = tf[(V[F[tf], 1] > 1.46).all(1) & (rad(V[F[tf]].mean(1)) < 0.13)]
    px = [np.clip((UV[F[cf_]].mean(1) * [Ww, Hh]).astype(int), 0, [Ww - 1, Hh - 1])] + [np.clip((UV[F[cf_, q]] * [Ww, Hh]).astype(int), 0, [Ww - 1, Hh - 1]) for q in range(3)]
    ca = sum(A[p_[:, 1], p_[:, 0]] for p_ in px) / 4
    hole = (ca.sum(1) < 120) | ((ca[:, 0] > 150) & (ca[:, 2] > 90) & (V[F[cf_], 2].mean(1) < cxz[1]))
    UV[F[cf_[hole]]] = lea_uv; n_hole = int(hole.sum())

    F = F[~drop]
    # ---- nothing else moved: the wings keep their vertices, and no vertex was added ----
    assert np.array_equal(V[wingv], V0[wingv]) and np.array_equal(N[wingv], N0[wingv]) and np.array_equal(UV[wingv], UV0[wingv])
    assert not drop[np.isin(lab, wings)].any() and len(V) == len(V0)
    capv = np.r_[np.unique(F0[np.isin(lab, caps)]), np.unique(F0[cf_[hole]])]; assert np.array_equal(np.delete(UV, capv, 0), np.delete(UV0, capv, 0))
    print(f"[backtidy] collar: {n_collar} skin vertices pulled {COLLAR_GAP * 1000:.0f} mm inside the inner wall, {int(under.sum())} now move with the collar, "
          f"{n_deep} hidden skin triangles removed, {n_hole} rim triangles off black texels; shards: {len(shards)} loose parts ({int(np.isin(lab, shards).sum())} triangles) removed; "
          f"hair: {int(bad.sum())} shard triangles, {len(hv)} vertices re-aimed; caps: gold band on 4 of 8 sectors with a taper each end; "
          f"triangles {len(F0)} -> {len(F)}")
    j.setdefault("asset", {}).setdefault("extras", {})["ysabeau_backtidy"] = 1
    out = G.set_geometry(j, b, V, N, UV, J, Wt, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
