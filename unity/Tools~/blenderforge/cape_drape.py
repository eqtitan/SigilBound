"""Hang a cape from the shoulders instead of shrink-wrapping it to the back (cape standard, owner 2026-12-13: "The top of the
cape looks like its stuck to the back of the model instead of flowing"; docs/sigilbound/standards/CAPE_STANDARD.md 3).

    python cape_drape.py SRC.glb DST.glb [--blade 0.015] [--seat 0.03] [--min-deg 7] [--max-deg 25] [--ease 0.08] [--folds 0.012]

ubc.py make_cape (kit heroes) ray-casts the sheet onto the back, 3.5 cm off the body's own contour down to the seat, and weights
it to spine, pelvis and thighs; physics_rig.py then fits the chains to that shape. In motion the springs return to it, so the
cape reads as skin-tight on the back and buttocks. This patch, in place on the shipped GLB:

1. Shape: below the collar the sheet becomes one plane that starts at the collar itself and leans out (min-deg..max-deg from
   vertical) just enough to rest `blade` off the shoulder blades and clear the small of the back and the seat by `seat`; the kit
   cape's side wrap; soft vertical folds (`folds`) deepening to the hem. It moves as one smooth field (the old shape's low-pass
   replaced, then smoothed over 3 cm) so the sheet's two faces never cross, eased in over `ease` under the collar, and kept 2 cm
   off the body. Normals are rebuilt from the new shape. (A plane started `blade` behind the collar read as a hump: review 3.)
2. Chains: every sb_20..29 joint moves with the cloth at its height, so the bones lie in the cloth again (inverse binds rebuilt).
3. Weights: below the chain roots the cape is on its chains only - spine, pelvis, thigh and neck weights removed. The collar row
   (above the chain roots) keeps its shoulder anchor.
Vertex count, order, UVs and the chain topology stay, so the spring rig and every index tool still fit.
"""
import sys, os, argparse, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402

THICK = 0.012   # ubc make_cape solidify thickness
BODY = ("spine", "pelvis", "thigh", "calf", "neck", "head", "clavicle", "upperarm")


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--blade", type=float, default=0.015); ap.add_argument("--seat", type=float, default=0.03)
    ap.add_argument("--min-deg", type=float, default=7.0); ap.add_argument("--max-deg", type=float, default=25.0)
    ap.add_argument("--smooth", type=float, default=0.06); ap.add_argument("--ease", type=float, default=0.08); ap.add_argument("--folds", type=float, default=0.012); ap.add_argument("--pin", type=float, default=0.05); ap.add_argument("--bones", type=int, default=5)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    V = h.V.copy(); W = h.W.copy(); Jt = h.J.copy()
    isb = np.array([n.startswith("sb_2") for n in h.jnames])
    capew = (W * isb[Jt]).sum(1)
    wid = G.weld(V); comp = G.components(h.F, wid)
    fcape = capew[h.F].mean(1) > 0.5
    if not fcape.any(): sys.exit("no cape (sb_20..29) on this hero")
    ci = np.bincount(comp[fcape]).argmax()
    cv = np.zeros(len(V), bool); cv[h.F[comp == ci].ravel()] = True
    bv = np.zeros(len(V), bool); bv[h.F[comp != ci].ravel()] = True
    Gl = h.globals_(h.rest)
    jn = [i for i, n in enumerate(h.names) if n.startswith("sb_2")]
    roots = [i for i in jn if h.names[i].endswith("_0")]
    root_y = float(np.mean([Gl[i][1, 3] for i in roots]))
    back = -1.0 if np.mean(V[cv, 2]) < np.mean(V[bv, 2]) else 1.0          # glTF: the back is -z on these rigs
    out = lambda p: p[..., 2] * back                                        # how far back a point is
    cx = float(np.median(V[cv, 0]))
    # the body's back profile along the centre line (2 cm rows), from the chain roots to the cape's hem
    lo = float(np.percentile(V[cv, 1], 1)); step = 0.02
    ys = np.arange(lo, root_y + 0.06, step)
    strip = bv & (np.abs(V[:, 0] - cx) < 0.10)
    prof = np.full(len(ys), -9.0)
    for k, y in enumerate(ys):
        m = strip & (np.abs(V[:, 1] - y) < step)
        if m.any(): prof[k] = out(V[m]).max()
    up = (ys > root_y - 0.25) & (ys <= root_y + 0.02) & (prof > -9)
    if not up.any(): sys.exit("no back found under the cape roots")
    # the pin: the collar line just under the chain roots; the cloth falls straight from there, clearing the shoulder blades by
    # `blade` and everything lower (the small of the back, the seat) by `seat`
    ok = np.nonzero(prof > -9)[0]; kpk = int(ok[np.argmin(np.abs(ys[ok] - (root_y - a.pin)))]); ypk = float(ys[kpk])
    sh = (ys > root_y - 0.08) & (ys < root_y + 0.04) & (prof > -9)     # the shoulder line's furthest-back point, not a dip under it
    blade = float(prof[sh].max() if sh.any() else prof[kpk]) + a.blade
    # the cape's inner face now, per row (centre strip)
    cstrip = cv & (np.abs(V[:, 0] - cx) < 0.04)   # the centre line only: the edges wrap forward round the shoulders
    inner = np.full(len(ys), np.nan)
    for k, y in enumerate(ys):
        m = cstrip & (np.abs(V[:, 1] - y) < step)
        if m.any(): inner[k] = out(V[m]).min()
    # one plane from the collar itself (owner review 2: starting it `blade` behind the collar and easing out made a hump under
    # the shoulders): it leans out just enough to clear the shoulder blades by `blade` and the small of the back and seat by `seat`
    blade = float(inner[kpk]) if not np.isnan(inner[kpk]) else float(prof[kpk]) + THICK
    below = (ys < ypk - 0.04) & (prof > -9)
    clear = np.where(ys[below] > root_y - 0.25, a.blade, a.seat)
    need = (prof[below] + clear - blade) / np.maximum(ypk - ys[below], 1e-3)
    slope = float(np.clip(max(math.tan(math.radians(a.min_deg)), need.max() if len(need) else 0), 0, math.tan(math.radians(a.max_deg))))
    line = lambda y: blade + slope * np.maximum(ypk - y, 0.0)               # the cape's inner face, wanted
    push = np.where(np.isnan(inner) | (ys >= ypk), 0.0, np.maximum(0.0, line(ys) - np.nan_to_num(inner, nan=9)))
    # monotone down the cape (a row never moves less than the row above it: the sheet falls, it does not fold back in), smoothed
    for k in range(len(ys) - 2, -1, -1): push[k] = max(push[k], push[k + 1]) if ys[k] < ypk else push[k]
    ker = np.ones(5) / 5; push = np.convolve(np.pad(push, 2, mode="edge"), ker, "valid")
    blend = np.clip((ypk + 0.03 - ys) / a.ease, 0, 1); push *= blend * blend * (3 - 2 * blend)   # eases in below the collar
    f = lambda y: np.interp(y, ys, push)
    # the cloth's large shape below the blades: a smooth drape (the straight fall, wrapped forward at the sides as the kit cape
    # was), not the body's contour - the ray-cast sheet kept two lobes over the seat, which from behind read as skin-tight. Detail
    # finer than SMOOTH (the cloth's thickness, small folds) is kept: new = drape + (old - old smoothed).
    ci_ = np.nonzero(cv)[0]; P = V[ci_]; o = out(P)
    low = np.empty(len(ci_))
    for s0 in range(0, len(ci_), 2048):
        q = P[s0:s0 + 2048]; dd = (q[:, None, 0] - P[None, :, 0]) ** 2 + (q[:, None, 1] - P[None, :, 1]) ** 2
        wk = np.exp(-dd / (2 * a.smooth ** 2)); low[s0:s0 + 2048] = (wk * o[None, :]).sum(1) / wk.sum(1)
    hw = {}   # half width of each 2 cm row
    for k, y in enumerate(ys):
        m = np.abs(P[:, 1] - y) < step
        if m.any(): hw[k] = (np.percentile(P[m, 0], 98) - np.percentile(P[m, 0], 2)) / 2
    kk = np.clip(np.round((P[:, 1] - ys[0]) / step).astype(int), 0, len(ys) - 1)
    half = np.array([hw.get(k, 0.2) for k in kk]); u = np.clip((P[:, 0] - cx) / np.maximum(half, 0.05), -1, 1)
    tdown = np.clip((ypk - P[:, 1]) / max(ypk - lo, 1e-3), 0, 1)
    # the drape replaces the cloth's shape outright below the collar (a high-pass of the old shape kept the seat lobes: review
    # 2026-12-13). Straight fall + the kit cape's side wrap + soft vertical folds that deepen to the hem; the sheet's two faces
    # (solidify, THICK apart) stay apart by which way each vertex's normal faces.
    drape = line(P[:, 1]) - u ** 2 * (0.10 + 0.06 * tdown) + a.folds * tdown * np.cos(u * math.pi * 2.5)
    # the sheet's local mid-surface (both faces within 1.5 cm average to it)
    mid = np.empty(len(ci_))
    for s0 in range(0, len(ci_), 2048):
        q = P[s0:s0 + 2048]; dd = (q[:, None, 0] - P[None, :, 0]) ** 2 + (q[:, None, 1] - P[None, :, 1]) ** 2
        wk = np.exp(-dd / (2 * 0.015 ** 2)); mid[s0:s0 + 2048] = (wk * o[None, :]).sum(1) / wk.sum(1)
    wgt = np.clip((ypk + 0.03 - P[:, 1]) / a.ease, 0, 1); wgt = wgt * wgt * (3 - 2 * wgt)   # eases in from the collar: no shelf under it
    # a smooth move field (drape minus the old shape's low-pass, then smoothed over 3 cm): a sharp per-vertex move pushed one face
    # of the 1.2 cm sheet through the other where the faces sit at different x (wrapped edges, folds) - patches in the render
    raw = wgt * (drape - low)
    mv = np.empty(len(P))
    for s0 in range(0, len(P), 2048):
        q = P[s0:s0 + 2048]; dd = (q[:, None, 0] - P[None, :, 0]) ** 2 + (q[:, None, 1] - P[None, :, 1]) ** 2
        wk = np.exp(-dd / (2 * 0.03 ** 2)); mv[s0:s0 + 2048] = (wk * raw[None, :]).sum(1) / wk.sum(1)
    newo = o + mv
    # never into the body: each cape vertex stays 2 cm outside the body's back in its own 2 cm column
    cell = {}
    for p in V[bv]:
        key = (int(np.floor(p[0] / 0.02)), int(np.floor(p[1] / 0.02))); cell[key] = max(cell.get(key, -9.0), float(p[2] * back))
    # as one smooth patch over both faces of the sheet (a per-vertex clamp pushed one face through the other: 2 cm rectangles)
    need = np.zeros(len(P))
    for t, p in enumerate(P):
        c_ = cell.get((int(np.floor(p[0] / 0.02)), int(np.floor(p[1] / 0.02))))
        if c_ is not None and wgt[t] > 0: need[t] = max(0.0, c_ + 0.02 + THICK - (newo[t] - (o[t] - mid[t])))
    if need.max() > 0:
        sm = np.empty(len(P))
        for s0 in range(0, len(P), 2048):
            q = P[s0:s0 + 2048]; dd = (q[:, None, 0] - P[None, :, 0]) ** 2 + (q[:, None, 1] - P[None, :, 1]) ** 2
            sm[s0:s0 + 2048] = (np.exp(-dd / (2 * 0.04 ** 2)) * need[None, :]).max(1)   # the largest need nearby, fading over 4 cm
        newo += sm
    d = np.zeros(len(V)); d[ci_] = newo - o
    V[:, 2] += back * d
    # a joint moves as the cloth around it (mean move of cape vertices within 5 cm of it)
    def jmove(p):
        m = (np.abs(P[:, 0] - p[0]) < 0.05) & (np.abs(P[:, 1] - p[1]) < 0.05)
        return float(np.mean((newo - o)[m])) if m.any() else float(f(p[1]))
    # chain joints move with the cloth at their height; their globals carry no rotation (physics_rig add_chain)
    newp = {i: Gl[i][:3, 3] + np.array([0, 0, back * jmove(Gl[i][:3, 3])]) for i in jn}
    for i in jn:
        par = h.parent[i]; n = j["nodes"][i]
        if h.names[par].startswith("sb_2"): n["translation"] = [float(x) for x in newp[i] - newp[par]]
        else: n["translation"] = [float(x) for x in (np.linalg.inv(Gl[par]) @ np.r_[newp[i], 1])[:3]]
    ibm = h.IBM.copy()
    for ji, ni in enumerate(h.joints):
        if ni in newp: M = np.eye(4); M[:3, 3] = newp[ni]; ibm[ji] = np.linalg.inv(M)
    # weights: below the chain roots, chains only
    body = np.array([any(h.jnames[k].lower().startswith(b) for b in BODY) and not isb[k] for k in range(len(h.jnames))])
    free = cv & (V[:, 1] < root_y - 0.02)
    moved_w = 0
    for i in np.nonzero(free)[0]:
        wb = W[i] * body[Jt[i]]
        if wb.sum() <= 1e-6 or (W[i] * isb[Jt[i]]).sum() <= 1e-6: continue
        W[i] = W[i] - wb; W[i] /= W[i].sum(); Jt[i] = np.where(W[i] > 0, Jt[i], 0); moved_w += 1
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    pr = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = pr["attributes"]
    if "NORMAL" in at and h.N is not None and not os.environ.get("SB_KEEP_N"):   # shading from the new shape: the old normals still drew the seat lobes
        Fc = h.F[comp == ci]; fn = np.cross(V[Fc[:, 1]] - V[Fc[:, 0]], V[Fc[:, 2]] - V[Fc[:, 0]])
        acc = np.zeros_like(V); [np.add.at(acc, Fc[:, c], fn) for c in range(3)]
        g = np.zeros((wid.max() + 1, 3)); np.add.at(g, wid, acc); nn = g[wid]
        nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
        flip = (nn * h.N).sum(1) < 0; nn[flip] *= -1   # keep each face's side
        N = h.N.copy(); N[cv] = nn[cv]; G.write_acc(binb, j, at["NORMAL"], N)
    sk = j["skins"][j["nodes"][mi]["skin"]]
    if a.bones: ibm, W, Jt = rechain(h, j, sk, newp, V, cv, W, Jt, ibm, a.bones)
    G.write_acc(binb, j, at["POSITION"], V); G.write_acc(binb, j, at["WEIGHTS_0"], W); G.write_acc(binb, j, at["JOINTS_0"], Jt)
    flat = ibm.transpose(0, 2, 1).reshape(-1, 16).astype(np.float32)
    ia = j["accessors"][sk["inverseBindMatrices"]]
    if ia["count"] == len(flat): G.write_acc(binb, j, sk["inverseBindMatrices"], flat)
    else:   # more joints: a new accessor at the end of the buffer (the old one stays, unused)
        while len(binb) % 16: binb.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binb), "byteLength": flat.nbytes}); binb += flat.tobytes()
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(flat), "type": "MAT4"})
        sk["inverseBindMatrices"] = len(j["accessors"]) - 1; j["buffers"][0]["byteLength"] = len(binb)
    G.save(a.dst, j, binb)
    gaps = []
    for frac in (0.3, 0.5, 0.7):   # air between the back and the cape's inner face, down the cape (centre line)
        y = ypk - frac * (ypk - lo); k = int(np.argmin(np.abs(ys - y)))
        m = (np.abs(V[:, 1] - y) < step) & cv & (np.abs(V[:, 0] - cx) < 0.10)
        gaps.append(f"{(out(V[m]).min() - prof[k]) * 100:.1f}" if prof[k] > -9 and m.any() else "-")
    print(f"blades at {ypk:.2f} m, fall {math.degrees(math.atan(slope)):.1f} deg; cape moved up to {d.max() * 100:.1f} cm; "
          f"{moved_w} vertices taken off the body; air off the back at 30/50/70% down: {' / '.join(gaps)} cm")


def rechain(h, j, sk, newp, V, cv, W, Jt, ibm, nb):
    """Each cape strand (sb_2k_0 .. tip) becomes nb equal bones along its own line (owner's spec 4-6 bones; CAPE_STANDARD 2): the
    existing nodes are moved, new ones added under the tip, the new joints get inverse binds, and each cape vertex's chain weight is
    shared out again by its height along its strand (its mix between strands kept). Three bones of ~28 cm bent at two points only,
    so a soft hem kinked the sheet into a board with a lump (review 4, 2026-12-13)."""
    names = h.names; strands = sorted({n[:5] for n in names if n.startswith("sb_2") and n.endswith("_0")})
    joints = list(sk["joints"]); ibm = list(ibm); jpos = {}
    for st in strands:
        old = []
        k = 0
        while f"{st}_{k}" in names: old.append(names.index(f"{st}_{k}")); k += 1
        pts = np.array([newp[i] for i in old]); seg = np.linalg.norm(np.diff(pts, axis=0), axis=1); cum = np.r_[0, np.cumsum(seg)]
        tgt = np.linspace(0, cum[-1], nb + 1)
        P = np.array([np.interp(tgt, cum, pts[:, c]) for c in range(3)]).T
        nodes = list(old)
        while len(nodes) < nb + 1:   # new nodes under the old tip
            j["nodes"].append({"name": f"{st}_{len(nodes)}"}); ni = len(j["nodes"]) - 1
            j["nodes"][nodes[-1]].setdefault("children", []).append(ni); nodes.append(ni)
        for q in range(1, nb + 1):
            j["nodes"][nodes[q]]["translation"] = [float(x) for x in P[q] - P[q - 1]]
            j["nodes"][nodes[q]].pop("rotation", None)
        for q in range(nb):   # bone nodes are joints; the tip is not
            if nodes[q] not in joints: joints.append(nodes[q]); ibm.append(np.eye(4))
            M = np.eye(4); M[:3, 3] = P[q]; ibm[joints.index(nodes[q])] = np.linalg.inv(M)
        jpos[st] = (P, [joints.index(nodes[q]) for q in range(nb)])
    sk["joints"] = joints; ibm = np.array(ibm)
    jn = [names[i] if i < len(names) else j["nodes"][i]["name"] for i in joints]
    W2 = W.copy(); J2 = Jt.copy()
    for v in np.nonzero(cv)[0]:
        share = {}; rest = {}
        for c in range(4):
            if W[v, c] <= 0: continue
            n = jn[Jt[v, c]]
            if n.startswith("sb_2") and n[:5] in jpos: share[n[:5]] = share.get(n[:5], 0) + W[v, c]
            else: rest[Jt[v, c]] = rest.get(Jt[v, c], 0) + W[v, c]
        if not share: continue
        acc = dict(rest)
        for st, wsum in share.items():
            P, ji = jpos[st]
            ys = P[:, 1]; t = float(np.interp(-V[v, 1], -ys, np.arange(nb + 1)))   # place down the strand, 0 .. nb
            c = t - 0.5; b0 = int(np.clip(np.floor(c), 0, nb - 1)); b1 = min(b0 + 1, nb - 1); f = float(np.clip(c - b0, 0, 1))
            if c < 0: b0 = b1 = 0; f = 0.0
            acc[ji[b0]] = acc.get(ji[b0], 0) + wsum * (1 - f); acc[ji[b1]] = acc.get(ji[b1], 0) + wsum * f
        top = sorted(acc.items(), key=lambda x: -x[1])[:4]; tot = sum(w for _, w in top)
        W2[v] = 0; J2[v] = 0
        for c, (ji_, w) in enumerate(top): W2[v, c] = w / tot; J2[v, c] = ji_
    print(f"re-chained {len(strands)} strands to {nb} bones of {np.mean([np.linalg.norm(np.diff(jpos[s][0], axis=0), axis=1).mean() for s in strands]) * 100:.0f} cm; {len(joints)} joints")
    return ibm, W2, J2


if __name__ == "__main__":
    main()
