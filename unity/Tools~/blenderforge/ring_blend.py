"""Close the back of a gown's chain ring (docs/sigilbound/art/GEAR_PHYSICS.md): blend the cloth between the last and the first chain.

    python ring_blend.py SRC.glb DST.glb

accessory_attach.py --skirt blends every vertex between its two neighbouring chains, except across the back, where chain N-1
meets chain 0: there one side of the seam rode chain 0 alone and the other side chain N-1 alone (Seraphine, Kaelith 2026-12-11),
so the gown split open with a spike whenever the two chains moved apart. This gives the vertices between those two chains the same
blend as everywhere else round the ring. Only skirt chains (sb_0..19) in a full ring; only weights change. Pure numpy, no Blender."""
import sys, os, re, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save
import physics_classify as pc


def main():
    src, dst = sys.argv[1:3]; b = pc.Body(src); h = b.h; j, binb = glbio.load(src); binb = bytearray(binb)
    W, J = h.W.copy(), h.J.copy(); P = b.P; jn = h.jnames; at = {}
    for i, n in enumerate(jn):
        m = re.match(r"sb_(\d+)_(\d+)$", n)
        if m and int(m.group(1)) < 20: at[(int(m.group(1)), int(m.group(2)))] = i
    ks = sorted({k for k, _ in at})
    if len(ks) < 5: raise SystemExit("no skirt ring")
    c = np.mean([b.pos(f"sb_{k}_0") for k in ks], 0)
    az = {k: np.arctan2(*(b.pos(f"sb_{k}_0") - c)[[0, 2]]) for k in ks}; order = sorted(ks, key=lambda k: az[k])
    lo, hi = order[0], order[-1]; span = az[lo] + 2 * np.pi - az[hi]            # the sector across the back, from hi round to lo
    if span > 1.6: raise SystemExit(f"the ring is open at the back ({np.degrees(span):.0f} degrees): not a closed gown")
    kind = {i: ks_ for ks_, i in at.items()}; n = 0
    for v in range(len(P)):
        w = {}
        for q in range(4):
            if W[v, q] > 0: w[int(J[v, q])] = w.get(int(J[v, q]), 0) + float(W[v, q])
        sk = {i: x for i, x in w.items() if i in kind}
        if not sk or any(kind[i][0] not in (lo, hi) for i in sk): continue
        a = np.arctan2(P[v, 0] - c[0], P[v, 2] - c[2]); t = ((a - az[hi]) % (2 * np.pi)) / span
        if not 0 <= t <= 1: continue
        out = {i: x for i, x in w.items() if i not in kind}; lev = {}
        for i, x in sk.items(): lev[kind[i][1]] = lev.get(kind[i][1], 0) + x
        for s, x in lev.items():
            for k, f in ((hi, 1 - t), (lo, t)):
                if (k, s) in at and f * x > 1e-4: out[at[(k, s)]] = out.get(at[(k, s)], 0) + f * x
        top = sorted(out.items(), key=lambda q: -q[1])[:4]; s = sum(x for _, x in top)
        J[v] = [i for i, _ in top] + [0] * (4 - len(top)); W[v] = [x / s for _, x in top] + [0.0] * (4 - len(top)); n += 1
    pr = j["meshes"][0]["primitives"][0]["attributes"]; write_acc(binb, j, pr["JOINTS_0"], J); write_acc(binb, j, pr["WEIGHTS_0"], W); save(dst, j, binb)
    print(json.dumps(dict(chains=len(ks), back=f"sb_{hi}-sb_{lo}", span_deg=round(float(np.degrees(span))), verts=n)))


if __name__ == "__main__":
    main()
