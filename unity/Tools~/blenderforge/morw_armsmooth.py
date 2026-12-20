# morw_armsmooth.py - Morwenna's upper-arm skin shades as one smooth arm (review 3, real build 50517912215).
# After morw_skinpatch.py her arm skin is one plain colour at every mip level, and the build still showed the grey-mauve
# oval with a dark rim and a pale "L" mark below it on the back of her upper arm. Offline shading (stored and geometric
# normals) shows why: the image-to-3D surface curls in there, under the shoulder spikes, to meet the purple sleeve flap,
# making an oval hollow, plus a thin notch near the glove edge, so the light draws a shadowed dish with a lit rim.
# Texture and normal-map fixes could not reach it.
# 1. Taubin smoothing (no shrinking) of the skin's inner positions (every face around them is an upper-arm skin face,
#    found as the faces whose UVs sit in the plain skin patch); the edges at the glove, flap and spikes stay put, and a
#    move is capped. This removes the notch and softens the hollow.
# 2. Normals of the skin: mostly a round arm's (out from the upper-arm bone), half that at the skin's edges. Where the
#    surface turns away from the round arm (the hollow), the hollow's mean normal is used instead: it points out of the
#    dish's opening, so the hollow is lit like the arm surface it stands in for.
#   python morw_armsmooth.py DIR     (DIR holds SB_Hero_morwenna_HD.glb after morw_skinpatch.py; in place)
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G

PASSES = 100    # Taubin passes
STEP, MU = 0.5, 0.53  # Taubin shrink and inflate steps
CAP = 0.03      # largest total move of a vertex (m)
HOLLOW = 0.6    # round-arm vs surface normal agreement below which a skin position is in the hollow
RADIAL = 0.8    # share of the round-arm normal in the skin's normals (half at the skin's edges)


def main(d):
    path = os.path.join(d, "SB_Hero_morwenna_HD.glb")
    h = G.Hero(path); j, b = G.load(path)
    V, N, UV, F = h.V.copy(), h.N.copy(), h.UV, h.F
    dom = h.J[np.arange(len(h.J)), h.W.argmax(1)]; ids = [h.jnames.index(x) for x in ("upperarm_l", "upperarm_r")]
    # skin faces: upper-arm faces whose three UVs sit within the patch square (side 0.07, skin UVs fill its middle)
    cen = UV[F].mean(1)
    arm = np.isin(dom[F], ids).sum(1) >= 2
    pc = np.median(cen[arm], 0)  # most upper-arm faces are skin faces in the patch
    inpatch = (np.abs(UV[F] - pc) < 0.035).all((1, 2))
    skin = arm & inpatch
    if skin.sum() < 200: sys.exit(f"[morw_armsmooth] only {skin.sum()} patch skin faces at uv {pc}; run morw_skinpatch.py first")

    # weld by position so UV seams don't split the surface
    _, pid = np.unique(np.round(V, 5), axis=0, return_inverse=True); pid = pid.ravel(); n = pid.max() + 1
    P = np.zeros((n, 3)); P[pid] = V
    PF = pid[F]
    allface = np.zeros(n, int); np.add.at(allface, PF.ravel(), 1)
    skinface = np.zeros(n, int); np.add.at(skinface, PF[skin].ravel(), 1)
    inner = (skinface == allface) & (allface > 0)
    edges = np.vstack([PF[:, [0, 1]], PF[:, [1, 2]], PF[:, [2, 0]]]); edges = np.unique(np.sort(edges, 1), axis=0)
    deg = np.zeros(n); np.add.at(deg, edges.ravel(), 1)

    def normals(Q):
        fn = np.cross(Q[PF[:, 1]] - Q[PF[:, 0]], Q[PF[:, 2]] - Q[PF[:, 0]])
        Nn = np.zeros((n, 3)); np.add.at(Nn, PF.ravel(), np.repeat(fn, 3, 0))
        return Nn / (np.linalg.norm(Nn, axis=1, keepdims=True) + 1e-12)

    Q = P.copy()
    def lap_of(Q):
        s = np.zeros((n, 3)); np.add.at(s, edges[:, 0], Q[edges[:, 1]]); np.add.at(s, edges[:, 1], Q[edges[:, 0]])
        return s / np.maximum(deg, 1)[:, None] - Q

    for _ in range(PASSES):
        Q[inner] += STEP * lap_of(Q)[inner]
        Q[inner] -= MU * lap_of(Q)[inner]
        dd = Q - P; ln = np.linalg.norm(dd, axis=1); over = ln > CAP
        Q[over] = P[over] + dd[over] / ln[over, None] * CAP
    moved = np.linalg.norm(Q - P, axis=1)
    mset = moved > 1e-5

    # normals of every skin position (all copies of a position alike, so UV seams stay smooth): a plain round arm, out
    # from the upper-arm bone, full share inside the skin, half at its edges, blended with the smoothed surface's own
    Nq = normals(Q)
    bind = lambda nm: np.linalg.inv(h.IBM[h.jnames.index(nm)])[:3, 3]
    pdom = np.zeros(n, int); pdom[pid] = dom
    sk = skinface > 0; Nr = Nq.copy()
    for side in ("l", "r"):
        A, B = bind("upperarm_" + side), bind("lowerarm_" + side); u = (B - A) / np.linalg.norm(B - A)
        m = sk & (pdom == h.jnames.index("upperarm_" + side))
        d = Q[m] - A; r = d - np.outer(d @ u, u); Nr[m] = r / (np.linalg.norm(r, axis=1, keepdims=True) + 1e-12)
        # the hollow: skin whose surface turns away from the round arm (it curls in toward the sleeve flap). A dish's mean
        # normal points out of its opening, so the hollow is lit like the arm surface it stands in for.
        hol = m & ((Nr * Nq).sum(1) < HOLLOW)
        if hol.any():
            o = Nq[hol].sum(0); o /= np.linalg.norm(o) + 1e-12; Nr[hol] = o
            print(f"[morw_armsmooth] {side}: hollow {int(hol.sum())} positions, opening {np.round(o, 2)}")
    w = np.where(inner, RADIAL, RADIAL * 0.5)[:, None]
    Nb = w * Nr + (1 - w) * Nq; Nb /= np.linalg.norm(Nb, axis=1, keepdims=True) + 1e-12
    V2 = Q[pid]; N2 = N.copy(); sel = sk[pid]; N2[sel] = Nb[pid][sel]
    G.save(path, j, G.set_geometry(j, b, V2, N2, UV, h.J, h.W, F))
    print(f"[morw_armsmooth] {int(skin.sum())} skin faces, {int(inner.sum())} inner positions; moved {int(mset.sum())} "
          f"(mean {moved[mset].mean() * 1000:.1f} mm, max {moved.max() * 1000:.1f} mm); normals redone on {int(sk.sum())}")


if __name__ == "__main__":
    if len(sys.argv) != 2: print("usage: morw_armsmooth.py DIR"); sys.exit(1)
    main(sys.argv[1])
