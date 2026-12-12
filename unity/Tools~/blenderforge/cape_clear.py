"""Move a cape back off the armour it clips (owner 2026-12-04, Ulfgar: "why is his cape passing into his back armor?").

    bpyenv/Scripts/python cape_clear.py SRC.glb DST.glb [--margin 0.02] [--iters 12]

The cape is the welded island that carries the spring-chain (sb_*) weights. For each cape vertex the body's most-back
point in the same 2 cm (x, y) column is found (everything that is not the cape); where the cape sits less than `margin`
behind it (or the plate pokes out through it, in the rest pose) the vertex needs a push back (-z, glTF). The pushes are
spread over the cape (max over welded neighbours, then `iters` Laplacian passes, never below the vertex's own need) so
the cloth moves as a sheet with no crease, and lower vertices hang straight under the moved top. Only POSITION changes
(vertex count, order, UVs and weights stay, so the spring chains and every index tool still fit); the chains keep the
cape clear in motion with the collider inflate in Core/Kit/SpringRigs.cs.
"""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--margin", type=float, default=0.02); ap.add_argument("--iters", type=int, default=12)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    wid = G.weld(h.V); comp = G.components(h.F, wid)
    dom = h.J[np.arange(len(h.V)), h.W.argmax(1)]; dn = np.array([h.jnames[d] for d in dom])
    sbf = np.array([dn[f[0]].startswith("sb_") for f in h.F])
    if not sbf.any(): sys.exit("no sb_ chain triangles: no cape")
    ci = np.bincount(comp[sbf]).argmax()
    capeF = comp == ci
    cv = np.zeros(len(h.V), bool); cv[h.F[capeF].ravel()] = True
    bv = np.zeros(len(h.V), bool); bv[h.F[~capeF].ravel()] = True
    cell = {}
    for p in h.V[bv]:
        k = (int(np.floor(p[0] / 0.02)), int(np.floor(p[1] / 0.02))); cell[k] = min(cell.get(k, 9.0), p[2])
    need = np.zeros(len(h.V))
    for i in np.nonzero(cv)[0]:
        p = h.V[i]; k = (int(np.floor(p[0] / 0.02)), int(np.floor(p[1] / 0.02)))
        if k in cell and p[2] < 0.0:   # the back half of the cape only (the front edge wraps over the shoulders)
            need[i] = max(0.0, p[2] - cell[k] + a.margin)
    # spread over welded neighbours (positions shared across UV seams move together)
    nbr = [set() for _ in range(wid.max() + 1)]
    for f in h.F[capeF]:
        w = wid[f]
        for x in w:
            nbr[x].update(w)
    wn = np.zeros(wid.max() + 1); np.maximum.at(wn, wid[cv], need[cv]); own = wn.copy()
    keys = np.unique(wid[cv])
    wn2 = wn.copy()
    for x in keys: wn2[x] = max(wn[y] for y in nbr[x])
    wn = wn2
    for _ in range(a.iters):
        wn2 = wn.copy()
        for x in keys: wn2[x] = max(own[x], np.mean([wn[y] for y in nbr[x]]))
        wn = wn2
    push = np.where(cv, wn[wid], 0.0)
    V = h.V.copy(); V[:, 2] -= push
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["POSITION"], V); G.save(a.dst, j, binb)
    print(f"cape island {capeF.sum()} triangles; {int((need > 0).sum())} vertices needed a push (max {need.max() * 100:.1f} cm); moved {int((push > 1e-4).sum())} vertices, max {push.max() * 100:.1f} cm")


if __name__ == "__main__":
    main()
