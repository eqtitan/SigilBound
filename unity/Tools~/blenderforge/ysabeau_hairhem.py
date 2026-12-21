"""Ysabeau body pass 12, item 4 (after ysabeau_collartrim.py): the back hair ends in a tidy hem.

Real build 50793245030, head shots from the left and the right: a dark ragged clump at the hair tips behind her ear. The
back hair is one closed shell whose lower end is a row of long pointed tips (its lowest 6 cm hold 40 of its 408 welded
points); seen from the side they overlap as dark shards behind the shoulder. Here every vertex of that shell below HEM_Y
keeps its place across the back but its drop below the hem is cut to KEEP of what it was, so the tips become a short
scalloped hem. Weights, UVs and triangles are untouched; normals of the moved vertices are rebuilt from their triangles.

usage: python ysabeau_hairhem.py HERO.glb"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_facetrim import unit

HEM_Y, KEEP = 1.445, 0.3


def main():
    glb = sys.argv[1]
    j, b = G.load(glb); h = G.Hero(glb)
    ex = j.get("asset", {}).get("extras", {})
    assert ex.get("ysabeau_collartrim"), "run ysabeau_collartrim.py first"
    assert not ex.get("ysabeau_hairhem"), "this GLB already has this pass"
    V = h.V.astype(float).copy(); N = unit(h.N.astype(float)); F = h.F
    wid = G.weld(V); lab = G.components(F, wid); comp = {}
    for c in np.unique(lab):
        v = np.unique(F[lab == c]); comp[c] = (V[v].min(0), V[v].max(0), int((lab == c).sum()))
    back = [c for c, (l, m, n) in comp.items() if n > 700 and l[2] < -0.19 and m[1] > 1.7 and m[1] - l[1] < 0.4]
    assert len(back) == 1, back
    fs = np.nonzero(lab == back[0])[0]; vs = np.unique(F[fs]); mv = vs[V[vs, 1] < HEM_Y]
    jn = list(h.jnames); assert not any(jn[h.J[i][np.argmax(h.W[i])]].startswith(("sb_3", "sb_7")) for i in mv)
    low0 = V[vs, 1].min(); V[mv, 1] = HEM_Y - (HEM_Y - V[mv, 1]) * KEEP
    # normals of the moved points: area-weighted from the shell's triangles, shared by welded copies as before
    fn = np.cross(V[F[fs, 1]] - V[F[fs, 0]], V[F[fs, 2]] - V[F[fs, 0]]); acc = np.zeros((int(wid.max()) + 1, 3))
    for k in range(3): np.add.at(acc, wid[F[fs, k]], fn)
    ok = np.linalg.norm(acc[wid[mv]], axis=1) > 1e-12; N[mv[ok]] = unit(acc[wid[mv[ok]]])
    print(f"[hairhem] back hair {len(fs)} triangles, {len(vs)} vertices; {len(mv)} below y {HEM_Y} pulled up to {KEEP:.0%} of their drop: lowest point {low0:.3f} -> {V[vs, 1].min():.3f}")
    e = j.setdefault("asset", {}).setdefault("extras", {}); e["ysabeau_hairhem"] = 1
    out = G.set_geometry(j, b, V.astype(h.V.dtype), N.astype(h.N.dtype), h.UV, h.J, h.W, F); G.save(glb, j, out)


if __name__ == "__main__":
    main()
