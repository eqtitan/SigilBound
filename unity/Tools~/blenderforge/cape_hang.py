"""Hang a spring sheet cape closer to the back: less built slope (Leofric, owner "GO + fix side hang later" 2026-12-20, L454).

    py -3.13 cape_hang.py SRC.glb DST.glb [--keep 0.5] [--report]

The cape chains (sb_2x_i) were rigged sloping back from the collar: on Leofric 38 cm over the 1.03 m from the top joint to
the hem, against a back 14-24 cm behind his middle, so from the side the cape stood off him as a narrow wedge (review of
real build 50595130776: "narrow side hang"). The springs hang the cloth along its rest direction (gravity only pulls in the
upright band), so tuning wrap or gravity could not bring it in; the rest shape has to change.

This shears the cape toward the body about its top joint row: every chain's slope (dz per metre down, fitted per chain and
interpolated across x) keeps KEEP of itself, so a point d metres below the top row moves forward by (1 - KEEP) * slope * d.
Heights, widths and bone heights stay; the chain joints move with the cloth (node translations rewritten in each parent's
frame, inverse bind matrices recomputed), normals follow the shear, weights stay. A vertex partly on the chains moves by its
chain share. Run it on the rigged source before cape_shape.py / cape_blend.py / cape_patch.py.
"""
import sys, os, re, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--keep", type=float, default=0.5); ap.add_argument("--report", action="store_true")
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    rx = re.compile(r"^sb_(2\d)_(\d+)$")
    rest_g = h.globals_(h.rest)
    chains = {}
    for i, n in enumerate(h.names):
        m = rx.match(n)
        if m: chains.setdefault(int(m.group(1)), {})[int(m.group(2))] = i
    # each chain's slope: z = z0 - s * (y0 - y), least squares over its joints
    tops, slopes, y0s = [], [], []
    for c in sorted(chains):
        P = np.array([rest_g[chains[c][k]][:3, 3] for k in sorted(chains[c])])
        d = P[0, 1] - P[:, 1]
        s = float((d * (P[0, 2] - P[:, 2])).sum() / (d * d).sum())
        tops.append(P[0, 0]); slopes.append(s); y0s.append(P[0, 1])
    o = np.argsort(tops); tops = np.array(tops)[o]; slopes = np.array(slopes)[o]; y0 = float(np.mean(y0s))
    k = 1.0 - a.keep

    def dz(x, y):
        return k * np.interp(x, tops, slopes) * np.maximum(y0 - y, 0.0)

    # vertices: by their chain share
    isc = np.array([bool(rx.match(n)) for n in h.jnames])
    sw = sum(h.W[:, q] * isc[h.J[:, q]] for q in range(4))
    V = h.V.copy()
    mv = sw > 0
    D = dz(V[:, 0], V[:, 1]) * sw
    V[mv, 2] += D[mv]
    prim = j["meshes"][j["nodes"][next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)]["mesh"]]["primitives"][0]
    at = prim["attributes"]
    G.write_acc(binb, j, at["POSITION"], V)
    if h.N is not None:
        c = k * np.interp(V[:, 0], tops, slopes) * sw * (V[:, 1] < y0)   # dz'/dy = -c  ->  n' = (nx, ny + c nz, nz)
        N = h.N.copy(); N[:, 1] += c * N[:, 2]
        N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        G.write_acc(binb, j, at["NORMAL"], N)
    if "TANGENT" in at:
        T = G.acc(j, binb, at["TANGENT"]).copy()
        T[:, 2] -= (k * np.interp(V[:, 0], tops, slopes) * sw * (V[:, 1] < y0)) * T[:, 1]   # tangents move with the surface
        T[:, :3] /= np.maximum(np.linalg.norm(T[:, :3], axis=1, keepdims=True), 1e-9)
        G.write_acc(binb, j, at["TANGENT"], T)

    # joints: new global positions, then local translations in each parent's (unchanged) frame, parents first
    newp = {}
    for c in chains:
        for q, i in chains[c].items():
            p = rest_g[i][:3, 3].copy(); p[2] += float(dz(p[0], p[1])); newp[i] = p
    new_g = [g.copy() for g in rest_g]
    for i in h.order:
        if i in newp:
            par = h.parent[i]
            new_g[i][:3, 3] = newp[i]
            loc = np.linalg.inv(new_g[par]) @ new_g[i]
            j["nodes"][i]["translation"] = [float(x) for x in loc[:3, 3]]
        elif i in h.parent and h.parent[i] in newp:
            new_g[i] = new_g[h.parent[i]] @ G.trs(*h.rest[i])
    sk = j["skins"][j["nodes"][next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)]["skin"]]
    IBM = h.IBM.copy()
    for ji, nid in enumerate(h.joints):
        if nid in newp: IBM[ji] = np.linalg.inv(new_g[nid])
    G.write_acc(binb, j, sk["inverseBindMatrices"], IBM.transpose(0, 2, 1).reshape(-1, 16))
    G.save(a.dst, j, binb)
    if a.report:
        for c in sorted(chains):
            last = chains[c][max(chains[c])]
            print(f"sb_{c}: tip z {rest_g[last][2, 3]:.3f} -> {newp[last][2]:.3f}")
        print(f"keep {a.keep}: {int(mv.sum())} vertices moved, max {D.max() * 100:.1f} cm; {len(newp)} joints")


if __name__ == "__main__":
    main()
