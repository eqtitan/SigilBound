"""bastian_face.py SRC_DIR DST_DIR  - Bastian's face: the grey line down its middle and the dark wedges under the eyes (L478).

Patches SB_Hero_bastian_HD.glb (texture coordinates of 28 small face pieces only) and SB_Hero_bastian_HD_albedo.jpg (the two
face halves' centre-line texels, two jaw strips and the unused gutter round them). No vertex moves, no weights, no other map.

What was wrong (real build 50517909329, hero page close-up):
  a. the kit face is two mirrored UV islands of about 30 x 45 texels that meet on the centre line. The card pass recoloured the
     islands' own texels to warm skin, but the gutter round them kept the kit's grey skin, and the texels on the centre edge were
     half grey already. Bilinear sampling, ETC1S and the mip chain pull that grey over the edge: a grey line from the forehead to
     the chin. The halves also differed in tone by a few percent at the line.
  b. the kit's shading pieces (under-eye wedges, nose bridge and tip, nostril and philtrum bits, mouth corners, under-lip) are
     separate tiny triangles whose UV islands are 1-3 texels, some smaller than one texel. The card pass never recoloured them
     (grey), and the sub-texel ones sample the black gutter between islands (black wedge under one eye, grey under the other).
     Their AO and normal texels are as random (AO 0 on one wedge).
Fix:
  1. centre texels of each half (|x| < 8 mm) take the colour of the same half's band beside them at that height, the two halves
     are brought to their common mean at the line (offset fading out by 22 mm), and the gutter within 6 texels takes the nearest
     face texel (only texels no face covers, split by nearest island).
     The two thin jaw strips under the chin (5 texels wide) had gone grey the same way: their grey texels take the strip's own
     skin hue at their own brightness, and their gutter is filled 4 texels.
  2. every shading piece gets the UVs of the face skin right under it (closest point on its side's half), so it shows that
     skin's albedo, AO and normal at every mip level and stops being visible. The black mouth slit and the eyes are kept.
The JPEG is re-saved with the source's own quantisation tables, so blocks we did not touch stay the same within rounding, and
keeps the source's compress-textures.py mark (same tables, so it must not be compressed again; ApkSizeTests checks the mark).
"""
import sys, os, shutil
import numpy as np
from PIL import Image, JpegImagePlugin
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import glb_io as G

NAME = "SB_Hero_bastian_HD"
# the shading pieces: (centroid x, y, z, triangles). Matched by centroid (1.5 mm) and triangle count; every one must be found.
PIECES = [
    (-0.026, 1.686, 0.079, 1), (0.026, 1.686, 0.079, 1), (0.027, 1.691, 0.078, 2), (-0.027, 1.691, 0.078, 2),     # under-eye wedges
    (-0.001, 1.683, 0.099, 2), (0.001, 1.661, 0.112, 3),                                                          # nose bridge, nose tip
    (-0.014, 1.661, 0.094, 1), (0.014, 1.661, 0.094, 1), (0.018, 1.656, 0.090, 2), (-0.018, 1.656, 0.090, 2),     # nostril wings
    (0.009, 1.651, 0.100, 3), (-0.009, 1.649, 0.094, 2), (0.009, 1.649, 0.093, 2), (0.013, 1.649, 0.094, 1),      # under the nose
    (-0.013, 1.648, 0.095, 3), (0.005, 1.648, 0.106, 1), (0.013, 1.647, 0.092, 2), (0.006, 1.646, 0.096, 5),
    (0.001, 1.645, 0.103, 4), (0.001, 1.641, 0.093, 1),
    (0.000, 1.634, 0.094, 1), (0.004, 1.633, 0.094, 1), (-0.004, 1.633, 0.094, 1),                                # philtrum
    (-0.021, 1.625, 0.082, 2), (0.022, 1.625, 0.082, 2), (0.023, 1.624, 0.078, 1), (-0.023, 1.624, 0.078, 1),     # mouth corners
    (0.000, 1.612, 0.087, 4),                                                                                     # under-lip
]
JAW = [(-0.002, 1.590, 0.053, 16), (-0.001, 1.584, 0.034, 17)]
smooth = lambda e0, e1, x: np.clip((x - e0) / (e1 - e0), 0, 1) ** 2 * (3 - 2 * np.clip((x - e0) / (e1 - e0), 0, 1))


def raster(UVp, F, faces, S):
    """texels whose centre lies in a face: texel ids, face ids, barycentrics."""
    T, FI, BC = [], [], []
    for f in faces:
        p = UVp[F[f]]; e1 = p[1] - p[0]; e2 = p[2] - p[0]; cr = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(cr) < 1e-12: continue
        x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 0); x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int), S - 1)
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5); dx, dy = gx - p[0, 0], gy - p[0, 1]
        l1 = (dx * e2[1] - dy * e2[0]) / cr; l2 = (e1[0] * dy - e1[1] * dx) / cr; l0 = 1 - l1 - l2
        m = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
        T.append(gy[m].astype(int) * S + gx[m].astype(int)); FI.append(np.full(int(m.sum()), f)); BC.append(np.c_[l0[m], l1[m], l2[m]])
    return np.concatenate(T), np.concatenate(FI), np.concatenate(BC)


def closest_on_tris(p, A, B, C):
    """closest point on each triangle (A, B, C: n x 3) to p; returns the best triangle's index and barycentrics."""
    ab = B - A; ac = C - A; ap = p - A
    d1 = (ab * ap).sum(1); d2 = (ac * ap).sum(1); bp = p - B; d3 = (ab * bp).sum(1); d4 = (ac * bp).sum(1)
    cp = p - C; d5 = (ab * cp).sum(1); d6 = (ac * cp).sum(1)
    vc = d1 * d4 - d3 * d2; vb = d5 * d2 - d1 * d6; va = d3 * d6 - d5 * d4
    n = len(A); bc = np.zeros((n, 3)); den = np.maximum(va + vb + vc, 1e-30)
    v = vb / den; w = vc / den; bc[:] = np.c_[1 - v - w, v, w]                         # inside
    t = np.clip((d4 - d3) / np.maximum((d4 - d3) + (d5 - d6), 1e-30), 0, 1)
    m = (va <= 0) & ((d4 - d3) >= 0) & ((d5 - d6) >= 0); bc[m] = np.c_[np.zeros(n), 1 - t, t][m]           # edge BC
    t = np.clip(d2 / np.maximum(d2 - d6, 1e-30), 0, 1); m = (vb <= 0) & (d2 >= 0) & (d6 <= 0); bc[m] = np.c_[1 - t, np.zeros(n), t][m]   # AC
    t = np.clip(d1 / np.maximum(d1 - d3, 1e-30), 0, 1); m = (vc <= 0) & (d1 >= 0) & (d3 <= 0); bc[m] = np.c_[1 - t, t, np.zeros(n)][m]   # AB
    m = (d6 >= 0) & (d5 <= d6); bc[m] = [0, 0, 1]
    m = (d3 >= 0) & (d4 <= d3); bc[m] = [0, 1, 0]
    m = (d1 <= 0) & (d2 <= 0); bc[m] = [1, 0, 0]
    q = bc[:, :1] * A + bc[:, 1:2] * B + bc[:, 2:] * C; d = np.linalg.norm(q - p, axis=1); k = int(d.argmin())
    return k, bc[k], d[k]


def main():
    src, dst = sys.argv[1:3]
    os.makedirs(dst, exist_ok=True)
    h = G.Hero(f"{src}/{NAME}.glb"); V, F, UV = h.V, h.F, h.UV.copy()
    im0 = Image.open(f"{src}/{NAME}_albedo.jpg"); S = im0.size[0]; A0 = np.asarray(im0.convert("RGB")).astype(float)
    # pieces = sets of triangles joined through shared vertices
    e = np.r_[F[:, [0, 1]], F[:, [1, 2]]]
    _, lab = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(len(V), len(V))), directed=False)
    comp = lab[F[:, 0]]; ids = np.unique(comp)
    tris = {c: np.where(comp == c)[0] for c in ids}
    cen = {c: V[F[tris[c]]].reshape(-1, 3).mean(0) for c in ids}
    hj = h.jnames.index("Head"); wh = (h.W * (h.J == hj)).sum(1)
    halves = [c for c in ids if len(tris[c]) >= 90 and wh[F[tris[c]]].mean() > 0.9 and V[F[tris[c]]][..., 2].max() > 0.105
              and V[F[tris[c]]][..., 1].min() < 1.6]
    assert len(halves) == 2, halves
    half = {("L" if cen[c][0] < 0 else "R"): c for c in halves}; assert set(half) == {"L", "R"}

    # ---- 1. albedo: the halves' centre texels, their tone at the line, the gutter
    UVp = UV * S
    Tall, Fall, _ = raster(UVp, F, range(len(F)), S)
    owner = np.full(S * S, -1); owner[Tall] = comp[Fall]
    A = A0.reshape(-1, 3).copy(); tex = {}
    for sd, c in half.items():
        T, Fi, Bc = raster(UVp, F, tris[c], S); P = (Bc[:, :, None] * V[F[Fi]]).sum(1); tex[sd] = (T, P)
    def band_mean(T, P, lo, hi, y, sig=0.005):
        m = (np.abs(P[:, 0]) >= lo) & (np.abs(P[:, 0]) < hi); w = np.exp(-0.5 * ((y[:, None] - P[m, 1][None]) / sig) ** 2)
        return (w[:, :, None] * A[T[m]][None]).sum(1) / np.maximum(w.sum(1), 1e-9)[:, None]
    for sd in "LR":                                                    # centre texels take the band beside them
        T, P = tex[sd]; ax = np.abs(P[:, 0]); w = 1 - smooth(0.004, 0.008, ax); sel = w > 0
        ref = band_mean(T, P, 0.008, 0.016, P[sel, 1])
        A[T[sel]] = A[T[sel]] * (1 - w[sel, None]) + ref * w[sel, None]
    own = {sd: (lambda y, sd=sd: band_mean(*tex[sd], 0.0, 0.016, y)) for sd in "LR"}
    new = {}
    for sd in "LR":                                                    # both halves meet at their mean on the line
        T, P = tex[sd]; ax = np.abs(P[:, 0]); w = 1 - smooth(0.0, 0.022, ax); sel = w > 0; y = P[sel, 1]
        mid = 0.5 * (own["L"](y) + own["R"](y)); new[sd] = (T[sel], A[T[sel]] + w[sel, None] * (mid - own[sd](y)))
    for sd in "LR": A[new[sd][0]] = np.clip(new[sd][1], 0, 255)
    # the two thin jaw strips under the chin (5 texels wide, grey from the same gutter): grey texels take the strip's own skin hue
    lum = lambda c: c @ np.array([0.2126, 0.7152, 0.0722]); jaw = []; jawT = []
    for x, y, z, n in JAW:
        cand = [c for c in ids if len(tris[c]) == n and np.linalg.norm(cen[c] - [x, y, z]) < 0.0015]
        assert len(cand) == 1, ("jaw strip not found once", (x, y, z, n), cand)
        T, _, _ = raster(UVp, F, tris[cand[0]], S); T = np.unique(T); c0 = A[T]; sat = (c0.max(1) - c0.min(1)) / np.maximum(c0.max(1), 1)
        good = sat > 0.22; assert good.sum() >= 20, ("no skin texels on the jaw strip", int(good.sum()))
        ref = np.median(c0[good], 0); w = 1 - smooth(0.14, 0.24, sat)
        A[T] = c0 * (1 - w[:, None]) + ref[None] * (lum(c0) / lum(ref))[:, None] * w[:, None]; jaw.append(cand[0]); jawT.append(T)
    covered = (owner >= 0).reshape(S, S)
    dist, (iy, ix) = ndimage.distance_transform_edt(~covered, return_indices=True)
    near = owner.reshape(S, S)[iy, ix]
    fill = (~covered) & (((dist <= 6) & np.isin(near, halves)) | ((dist <= 4) & np.isin(near, jaw)))
    A = A.reshape(S, S, 3); A[fill] = A[iy[fill], ix[fill]]
    changed = np.zeros((S, S), bool); changed[fill] = True
    for sd in "LR": changed.reshape(-1)[tex[sd][0]] = True
    for T in jawT: changed.reshape(-1)[T] = True
    halves = halves + jaw
    out = np.where(changed[..., None], np.clip(np.round(A), 0, 255), A0).astype(np.uint8)
    other = covered & ~np.isin(owner.reshape(S, S), halves)
    assert (out[other] == A0[other].astype(np.uint8)).all(), "a texel of another piece changed"
    Image.fromarray(out).save(f"{dst}/{NAME}_albedo.jpg", qtables=im0.quantization, subsampling=JpegImagePlugin.get_sampling(im0),
                               optimize=True, progressive=True, comment=im0.info.get("comment", b""))

    # ---- 2. the shading pieces show the face skin under them
    moved = 0; used = set()
    tri = {sd: (V[F[tris[c]][:, 0]], V[F[tris[c]][:, 1]], V[F[tris[c]][:, 2]]) for sd, c in half.items()}
    small = [c for c in ids if len(tris[c]) <= 6]
    for x, y, z, n in PIECES:
        cand = [c for c in small if len(tris[c]) == n and np.linalg.norm(cen[c] - [x, y, z]) < 0.0015 and c not in used]
        assert len(cand) == 1, ("piece not found once", (x, y, z, n), cand)
        c = cand[0]; used.add(c); sd = "L" if cen[c][0] < 0 else "R"; hf = F[tris[half[sd]]]
        for v in np.unique(F[tris[c]]):
            k, bc, d = closest_on_tris(V[v], *tri[sd]); assert d < 0.012, ("piece far from the face", c, d)
            UV[v] = bc @ h.UV[hf[k]]; moved += 1
    j, b = G.load(f"{src}/{NAME}.glb"); b = bytearray(b)
    mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    G.write_acc(b, j, j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]["TEXCOORD_0"], UV)
    G.save(f"{dst}/{NAME}.glb", j, b)
    for ext in ("_normal.jpg", "_ao.jpg", "_glow.png"):
        if os.path.abspath(src) != os.path.abspath(dst): shutil.copyfile(f"{src}/{NAME}{ext}", f"{dst}/{NAME}{ext}")
    h2 = G.Hero(f"{dst}/{NAME}.glb")
    assert np.array_equal(h2.V, h.V) and np.array_equal(h2.F, h.F) and np.array_equal(h2.W, h.W) and np.array_equal(h2.J, h.J)
    duv = np.abs(h2.UV - h.UV).max(1) > 1e-6
    print(f"[face] halves {half}; face texels {sum(len(tex[s][0]) for s in 'LR')}, gutter texels filled {int(fill.sum())}; "
          f"pieces {len(used)}, vertices re-pointed {moved}, uv changed {int(duv.sum())} of {len(V)}; positions, faces, weights identical")


if __name__ == "__main__":
    main()
