"""Re-point an existing shoulder-guard inside (added by rim_line.py) at a better texel of its own guard.

  py lining_reuv.py HERO_GLB BEFORE_GLB MAP_PREFIX

The inside's triangles are the ones BEFORE_GLB (the hero before the lining) does not have. Each side's inside
gets one UV, chosen by rim_line.patch() from the UVs of the guard corners within 3 cm of it and their
triangles' centres (no glow, flat, plain, dark, and on even baked shadow AO_MIN or more, closest to SHADE in paint x AO). Only TEXCOORD_0 of the inside's own vertices changes: no texel of
any map is touched, so nothing that shares a texel can change.
"""
import sys, numpy as np, glb_io as G
from scipy.spatial import cKDTree
from rim_line import patch

SHADE = 1400   # paint brightness x AO to aim at: Malachar's inside (9 x 124 = 1100) reads right in the game, a touch above
AO_MIN = 100   # baked shadow at the chosen texel: the guard's outside sits near 147, Hask's first inside on 14 read as a hole


def main():
    src, before, maps = sys.argv[1:4]
    Hb = G.Hero(before); kb = np.round(np.asarray(Hb.V) / 0.0005).astype(np.int64); old = {tuple(sorted(map(tuple, kb[f]))) for f in np.asarray(Hb.F)}
    H = G.Hero(src); V = np.asarray(H.V); F = np.asarray(H.F); UV = np.asarray(H.UV, float).copy()
    k = np.round(V / 0.0005).astype(np.int64); new = np.array([tuple(sorted(map(tuple, k[f]))) not in old for f in F])
    lv = np.unique(F[new]); ov = np.setdiff1d(np.unique(F[~new]), lv)
    print(f"inside: {new.sum()} triangles, {len(lv)} vertices")
    tree = cKDTree(V[ov])
    for side in (1, -1):
        sv = lv[np.sign(V[lv, 0]) == side]
        if not len(sv): continue
        near = np.unique(np.concatenate(tree.query_ball_point(V[sv], 0.03)))
        nv = set(ov[near].tolist()); tri = [t for t in F[~new] if t[0] in nv]
        cand = np.r_[UV[ov[near]], np.array([(UV[t] % 1).mean(0) for t in tri])]   # corners sit on island edges: triangle centres too
        print(f"side {'left' if side > 0 else 'right'}: {len(sv)} inside vertices, {len(cand)} guard corners and triangle centres to choose from")
        UV[sv] = patch(maps, cand, ao_min=AO_MIN, shade=SHADE)
    j, b = G.load(src); b = bytearray(b)
    at = j["meshes"][j["nodes"][next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(b, j, at["TEXCOORD_0"], UV); G.save(src, j, b); print("wrote", src)


if __name__ == "__main__":
    main()
