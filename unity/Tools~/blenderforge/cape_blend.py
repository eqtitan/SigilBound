"""Blend a spring sheet cape's skin weights across its strands (Leofric, owner fix-first list 2026-12-19, L411).

    py -3 cape_blend.py SRC.glb DST.glb [--report] [--top 0.11] [--topshare 0.45]

A sheet cape hangs on side-by-side chains sb_2x_0..n (accessory_attach / physics_rig). The built weights tie nearly every
cape vertex to ONE strand (0.96 typical), so where two neighbouring strands swing apart the cloth folds sharply along the
border between them: pale ridge lines down the cape (the edge light catches each crease), hard paper-like pieces and
spiky tips at the hem, and stepped edges where the strands lie at different heights between the legs.

Here each cape vertex keeps its weight profile ALONG the chain (which joints, how much) and its body share (collar
weights), but the cape share is split ACROSS the two strands it lies between, linearly by its place between them at its
own height, so the skinned cloth is a smooth surface between the strands (a bilinear patch, at most 2 x 2 cape joints).
Outside the outermost strands the edge strand keeps it all. Only JOINTS_0 / WEIGHTS_0 change (positions, normals, UVs,
vertex order stay), so the chains, the solver and every index tool still fit.
"""
import sys, os, argparse, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--report", action="store_true")
    ap.add_argument("--top", type=float, default=0.11); ap.add_argument("--topshare", type=float, default=0.45)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    jn = h.jnames
    m = [re.match(r"^sb_(2\d)_(\d+)$", n) for n in jn]
    chains = sorted({int(x.group(1)) for x in m if x})
    nj = 1 + max(int(x.group(2)) for x in m if x)
    jid = {(int(x.group(1)), int(x.group(2))): i for i, x in enumerate(m) if x}
    bind = np.linalg.inv(h.IBM)[:, :3, 3]                      # joint positions at bind
    P = np.array([[bind[jid[(c, i)]] for i in range(nj)] for c in chains])   # (C, nj, 3)
    order = np.argsort(P[:, 0, 0]); chains = [chains[k] for k in order]; P = P[order]
    C = len(chains)
    isc = np.array([bool(x) for x in m])
    sw = sum(h.W[:, k] * isc[h.J[:, k]] for k in range(4)); cv = np.where(sw > 0.5)[0]
    cidx = {c: k for k, c in enumerate(chains)}
    J = h.J.copy(); W = h.W.copy(); before = []
    for v in cv:
        prof = np.zeros(nj); body = {}
        for k in range(4):
            w = W[v, k]
            if w <= 0: continue
            x = m[J[v, k]]
            if x: prof[int(x.group(2))] += w
            else: body[J[v, k]] = body.get(J[v, k], 0) + w
        before.append(int((prof > 0).sum()))
        s = prof.sum(); t = float((prof * np.arange(nj)).sum() / s)
        i0 = min(int(np.floor(t)), nj - 2); g = t - i0
        Q = P[:, i0] * (1 - g) + P[:, i0 + 1] * g           # each strand's point at this vertex's height
        x = h.V[v]
        # the pair of neighbouring strands it lies between, by x alone (the strands are ordered in x at every joint).
        # Round 9: the nearest segment in 3D was a near tie for the hem, 20 cm below the last joint, so neighbouring hem
        # vertices fell to different pairs ((23,22) then (22,21)) and one swung with the wrong pair: a point jutting
        # 5-9 cm from the hem centre in every clip (the build's "centre point on the back hem", L411).
        xs = Q[:, 0]
        k = int(np.clip(np.searchsorted(xs, x[0]) - 1, 0, C - 2))
        f = float(np.clip((x[0] - xs[k]) / (xs[k + 1] - xs[k]), 0.0, 1.0))
        # keep the two biggest along-chain joints
        top = np.argsort(prof)[::-1][:2]; top = [i for i in top if prof[i] > 0]
        ap_ = {i: prof[i] for i in top}; sa = sum(ap_.values())
        new = dict()
        for i, w in ap_.items():
            for kk, ff in ((k, 1 - f), (k + 1, f)):
                if ff > 1e-4: new[jid[(chains[kk], i)]] = new.get(jid[(chains[kk], i)], 0) + s * w / sa * ff
        for b, w in body.items(): new[b] = new.get(b, 0) + w
        items = sorted(new.items(), key=lambda kv: -kv[1])[:4]
        tot = sum(w for _, w in items)
        J[v] = [b for b, _ in items] + [0] * (4 - len(items))
        W[v] = [w / tot for _, w in items] + [0.0] * (4 - len(items))
    # Top rows (round 9, L411): the collar row above the cape is all body (spine_03) and the first cape row 2.7 cm below it
    # all strand root, so when the roots swing the cloth creases along that line (seam edges stretched x1.31 in the jog and
    # thrust): the build's "ragged, stringy top edge" in run-2. The top --top m of the cape keep a body share that eases
    # from --topshare at the top row to 0 (smoothstep), on the seam's own body joint. It stays under 0.5 so every cape
    # vertex is still counted as cape (sb_2x weight > 0.5) by cape_legs, cape_patch and the tests.
    isc_v = np.zeros(len(h.V), bool); isc_v[cv] = True
    seam = set()
    for t in h.F:
        for p, q in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            if isc_v[p] != isc_v[q]: seam.add(int(q if isc_v[p] else p))
    seam = sorted(seam); eased = 0
    if seam and a.top > 0:
        bw = {}
        for v in seam:
            for k in range(4):
                if W[v, k] > 0: bw[J[v, k]] = bw.get(J[v, k], 0) + W[v, k]
        bj = max(bw, key=bw.get)
        ytop = h.V[cv, 1].max()
        for v in cv:
            s = (h.V[v, 1] - (ytop - a.top)) / a.top
            if s <= 0: continue
            s = min(s, 1.0); b = a.topshare * s * s * (3 - 2 * s)
            new = {}
            for k in range(4):
                if W[v, k] > 0: new[J[v, k]] = new.get(J[v, k], 0) + W[v, k] * (1 - b)
            new[bj] = new.get(bj, 0) + b
            items = sorted(new.items(), key=lambda kv: -kv[1])[:4]; tot = sum(w for _, w in items)
            J[v] = [q for q, _ in items] + [0] * (4 - len(items)); W[v] = [w / tot for _, w in items] + [0.0] * (4 - len(items))
            eased += 1
        if a.report: print(f"top rows: {eased} cape vertices ease to {h.jnames[bj]} over {a.top:.2f} m (share {a.topshare:.2f} at the top)")
    # Double-sided capes are two layers a few mm apart (Leofric: 2 x 2109 vertices, 2.7-5.9 mm). Each layer was bracketed
    # on its own, so a pair could differ by up to 0.37 in weight and part in motion: the inner layer showed through the
    # outer as a dark crack and ragged edges (round 7 build 50561319344, L411). Each vertex and its nearest vertex on the
    # other layer (by the sign of the normal's z) get the same weights: the OUTER layer's (the one farther from the body),
    # so the visible surface moves as it did and the inner one follows it 3-6 mm behind. The mean pulled the outer layer
    # towards the body and the shield's rim showed through it at the shoulder in the thrust (gear_shots attack-1).
    side = h.N[cv, 2] > 0
    A, Bv = cv[side], cv[~side]
    body_z = float(np.median(h.V[:, 2]))   # the body's middle: the outer layer lies farther from it
    if abs(h.V[A, 2].mean() - body_z) > abs(h.V[Bv, 2].mean() - body_z): A, Bv = Bv, A   # A = inner, Bv = outer
    paired = 0; worst = 0.0
    if len(A) and len(Bv):
        dd = np.linalg.norm(h.V[A][:, None] - h.V[Bv][None], axis=2)
        nb = dd.argmin(1)
        for ia, ib in zip(A, Bv[nb]):
            dense = {}
            for k in range(4):
                if W[ib, k] > 0: dense[J[ib, k]] = dense.get(J[ib, k], 0) + W[ib, k]
            worst = max(worst, sum(abs(dense.get(J[ia, k], 0) - W[ia, k]) for k in range(4)))
            J[ia] = J[ib]; W[ia] = W[ib]; paired += 1
        if a.report:
            print(f"layers inner {len(A)} + outer {len(Bv)} (outer mean z {h.V[Bv, 2].mean():.3f}, inner {h.V[A, 2].mean():.3f}, body {body_z:.3f}); pairs {paired}, one-to-one {len(set(nb.tolist()))}; "
                  f"gap {dd.min(1).min() * 1000:.1f}-{dd.min(1).max() * 1000:.1f} mm; largest change {worst:.2f}")
    after = [(W[v] > 1e-4).sum() for v in cv]
    if a.report:
        print(f"strands {chains} x {nj} joints; cape vertices {len(cv)}; cape joints per vertex before "
              f"{np.bincount(before).tolist()}, influences after {np.bincount(after).tolist()}")
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["JOINTS_0"], J); G.write_acc(binb, j, at["WEIGHTS_0"], W); G.save(a.dst, j, binb)
    print(f"cape_blend: {len(cv)} cape vertices blended across {C} strands -> {a.dst}")


if __name__ == "__main__":
    main()
