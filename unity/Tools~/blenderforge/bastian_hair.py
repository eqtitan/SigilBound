"""bastian_hair.py SRC_DIR DST_DIR  - Bastian's hair: the torn hairline and the pale lines down the back of his scalp.
Run once, after bastian_face.py.

Patches SB_Hero_bastian_HD.glb (UVs of the small hair pieces; 22 new vertices and 20 new triangles inside the head) and
SB_Hero_bastian_HD_albedo.jpg (hair islands and their gutter). No existing vertex, triangle or weight changes.

What was wrong (real build 50517909329):
  a. the hairline read as a torn edge for three reasons. (1) The head is hollow under the fringe: between the top edge of the
     face and the hair cap there is no scalp, so the gaps between the tufts and a triangle at each temple showed the scene
     behind him (the inside of the back of his hair is culled). (2) The kit's stray tufts on the forehead are separate
     triangles on UV islands 1-2 texels wide that the card pass never darkened: light grey spikes. (3) Other small hair
     pieces on such islands sample the gutter: pale slivers along the hair's edges.
  b. the pale pattern on the back of the scalp is the same gutter fault as the face (bastian_face.py): the hair is several
     UV islands, their gutter kept the kit's light grey, and bilinear sampling, ETC1S and the mips pull it over the seams.
     The game also takes a dark texel's hue from a blurred copy of the atlas, so skin and grey beside an island tinted it.
Fix:
  1. hair islands: texels much paler than their island take the nearest normal hair texel; the gutter within 8 texels of a
     hair island takes the nearest hair texel (only texels no face covers, split by nearest island).
     The forehead's top strip, the skin that showed between the tufts, is painted hair (above y 1.766 in the middle, falling
     to 1.745 at the temples): one even hairline with the tufts' tips over it, as on the card.
  2. small hair pieces (island under 4 texels wide or under 30 texels), the forehead tufts and the loose locks on the crown
     (pieces of up to 16 triangles) get one UV deep inside the largest hair island: plain hair colour at every mip level.
     The locks had their own islands, painted half as bright as the cap (16,14,15 against 33,28,25) with AO down to 2 of
     255: the game lifts such paint, tints it from the blurred atlas and rims it, so they read as dark purple flecks on the
     crown from the battle camera. On the plain texel they take the cap's colour, AO and flat normal.
     All hair texels become a grey of their own brightness (black hair, as on the card): the old warm near-black fell
     between ETC1S's 5-bit base colours, so blocks came out olive or red-brown and the game's dark lift made two browns
     of the islands either side of the back centre.
  3. a backstop inside the head behind the hairline, temple to temple: ten quads (22 vertices, 20 triangles: 18997 of the Epic
     band's 19000), 6 mm under the surface, facing out, hair coloured, 100% Head. Gaps now show hair roots, not the scene.
     (The face's small shading pieces cannot be re-used for it: they stand over real gaps in the face halves; taking ten of
     them away opened the nose bridge and the mouth corners.)
"""
import sys, os, shutil
import numpy as np
from PIL import Image, JpegImagePlugin
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from bastian_face import NAME, raster

lum = lambda c: c @ np.array([0.2126, 0.7152, 0.0722])
ZC = -0.005                      # the skull's vertical axis (x 0, z ZC)
ROWS = (1.700, 1.797)            # the backstop's bottom and top edge
ANG = np.radians(np.linspace(-100, 100, 11))
INSET = 0.006
LOCK_TRIS = 16                # hair pieces up to this many triangles are loose locks on the cap, not the cap
HAIRLINE = (1.766, 1.745)       # the hairline's height on the forehead: in the middle (|x| < 44 mm), at the temples (|x| 62 mm)
smooth = lambda e0, e1, x: np.clip((x - e0) / (e1 - e0), 0, 1) ** 2 * (3 - 2 * np.clip((x - e0) / (e1 - e0), 0, 1))


def main():
    src, dst = sys.argv[1:3]
    os.makedirs(dst, exist_ok=True)
    h = G.Hero(f"{src}/{NAME}.glb"); V, F, UV, N = h.V.copy(), h.F, h.UV.copy(), h.N.copy()
    im0 = Image.open(f"{src}/{NAME}_albedo.jpg"); S = im0.size[0]; A0 = np.asarray(im0.convert("RGB")).astype(float)
    e = np.r_[F[:, [0, 1]], F[:, [1, 2]]]
    _, lab = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(len(V), len(V))), directed=False)
    comp = lab[F[:, 0]]; ids = np.unique(comp)
    tris = {c: np.where(comp == c)[0] for c in ids}
    cen = {c: V[F[tris[c]]].reshape(-1, 3).mean(0) for c in ids}
    hj = h.jnames.index("Head"); wh = (h.W * (h.J == hj)).sum(1)
    UVp = UV * S
    Tall, Fall, _ = raster(UVp, F, range(len(F)), S)
    owner = np.full(S * S, -1); owner[Tall] = comp[Fall]; A = A0.reshape(-1, 3).copy()
    texels = {c: np.where(owner == c)[0] for c in ids}

    assert len(F) == 18977, ("run this once, on the mesh bastian_face.py wrote", len(F))
    face_piece = {}

    # ---- which pieces are hair
    def colour(c):
        if len(texels[c]): return np.median(A[texels[c]], 0)
        u = (UV[F[tris[c]]].reshape(-1, 2).mean(0) * S).astype(int); return A[min(u[1], S - 1) * S + min(u[0], S - 1)]
    hair, tuft = [], []
    for c in ids:
        if c in face_piece or wh[F[tris[c]]].mean() < 0.95 or cen[c][1] < 1.63: continue
        if cen[c][2] > 0.055 and cen[c][1] < 1.745: continue                       # brows, lashes, eyes, nose, mouth
        col = colour(c); sat = (col.max() - col.min()) / max(col.max(), 1)
        if cen[c][1] > 1.75 and cen[c][2] > 0.03 and len(tris[c]) <= 8: tuft.append(c)   # the forehead tufts, whatever their colour
        elif lum(col) < 70 and sat < 0.3: hair.append(c)
    size = {c: (UVp[F[tris[c]]].reshape(-1, 2).max(0) - UVp[F[tris[c]]].reshape(-1, 2).min(0)).min() for c in hair}
    big = [c for c in hair if len(texels[c]) >= 30 and size[c] >= 4 and len(tris[c]) > LOCK_TRIS]
    small = [c for c in hair if c not in big] + tuft
    assert len(big) >= 3 and len(tuft) >= 4, (len(big), len(tuft))

    # ---- 1. hair islands: pale texels, gutter
    changed = np.zeros(S * S, bool); pale_n = 0
    for c in big:
        T = texels[c]; L = lum(A[T]); med = np.median(L); pale = L > 1.8 * med + 15
        if pale.any() and (~pale).sum() >= 10:
            ty, tx = T // S, T % S; ok = np.where(~pale)[0]
            for i in np.where(pale)[0]:
                k = ok[np.argmin((ty[ok] - ty[i]) ** 2 + (tx[ok] - tx[i]) ** 2)]; A[T[i]] = A[T[k]]
            changed[T[pale]] = True; pale_n += int(pale.sum())
    # no hue in the hair: every hair texel becomes a grey of its own brightness (the card's hair is black). A warm near-black
    # like (33,28,25) does not survive ETC1S: its base colours have 5 bits a channel (steps of 8), so one block lands on
    # (33,33,25), olive, and the next on (33,25,25), red-brown; the game then lifts paint this dark about 2.8x and boosts its
    # saturation, and the islands read as two browns with olive patches. A grey is on that grid at every brightness.
    allT = np.concatenate([texels[c] for c in big])
    A[allT] = np.repeat(lum(A[allT])[:, None], 3, 1); changed[allT] = True
    # the forehead's top strip (the skin between the tufts, above the row of vertices at y 1.766) is hair: one even hairline
    halves = [c for c in ids if len(tris[c]) >= 90 and wh[F[tris[c]]].mean() > 0.9 and V[F[tris[c]]][..., 2].max() > 0.105
              and V[F[tris[c]]][..., 1].min() < 1.6]
    assert len(halves) == 2, halves
    c0 = max(big, key=lambda c: len(texels[c])); hair_col = np.median(A[texels[c0]], 0); line_n = 0
    for c in halves:
        T, Fi, Bc = raster(UVp, F, tris[c], S); P = (Bc[:, :, None] * V[F[Fi]]).sum(1); ax = np.abs(P[:, 0])
        yl = HAIRLINE[0] + (HAIRLINE[1] - HAIRLINE[0]) * np.clip((ax - 0.044) / 0.018, 0, 1)
        w = smooth(yl - 0.003, yl + 0.003, P[:, 1]); sel = w > 0
        A[T[sel]] = A[T[sel]] * (1 - w[sel, None]) + hair_col[None] * w[sel, None]; changed[T[sel]] = True; line_n += int(sel.sum())
    covered = (owner >= 0).reshape(S, S)
    dist, (iy, ix) = ndimage.distance_transform_edt(~covered, return_indices=True)
    near = owner.reshape(S, S)[iy, ix]
    fill = (~covered) & (((dist <= 8) & np.isin(near, big)) | ((dist <= 6) & np.isin(near, halves)))
    A = A.reshape(S, S, 3); A[fill] = A[iy[fill], ix[fill]]; changed = changed.reshape(S, S) | fill
    out = np.where(changed[..., None], np.clip(np.round(A), 0, 255), A0).astype(np.uint8)
    other = covered & ~np.isin(owner.reshape(S, S), big + halves)
    assert (out[other] == A0[other].astype(np.uint8)).all(), "a texel of another piece changed"
    Image.fromarray(out).save(f"{dst}/{NAME}_albedo.jpg", qtables=im0.quantization, subsampling=JpegImagePlugin.get_sampling(im0),
                               optimize=True, progressive=True, comment=im0.info.get("comment", b""))

    # ---- 2. one plain hair texel for the small pieces: the texel deepest inside the largest hair island
    m0 = (owner == c0).reshape(S, S)
    d0 = ndimage.distance_transform_edt(m0); ay, ax = np.unravel_index(d0.argmax(), d0.shape)
    assert d0[ay, ax] >= 4, ("no texel 4 deep in the hair island", float(d0[ay, ax]))
    anchor = np.array([(ax + 0.5) / S, (ay + 0.5) / S])
    sv = np.unique(np.concatenate([F[tris[c]].ravel() for c in small])); UV[sv] = anchor

    # ---- 3. the backstop behind the hairline: 2 rows x 11 columns of new vertices, 10 quads
    surf = wh[F].min(1) > 0.9
    r3 = np.random.RandomState(1).dirichlet([1, 1, 1], (len(F), 12))                     # points spread over the faces
    Pt = (r3[surf][:, :, :, None] * V[F[surf]][:, None, :, :]).sum(2).reshape(-1, 3)
    th = np.arctan2(Pt[:, 0], Pt[:, 2] - ZC); rad = np.hypot(Pt[:, 0], Pt[:, 2] - ZC)
    nc = len(ANG); BV = np.zeros((2 * nc, 3)); BN = np.zeros((2 * nc, 3))
    for ri, y in enumerate(ROWS):
        for ci, a in enumerate(ANG):
            m = (np.abs(th - a) < np.radians(13)) & (np.abs(Pt[:, 1] - y) < 0.012)
            assert m.sum() >= 5, ("no surface over the backstop", y, float(np.degrees(a)))
            r = rad[m].min() - INSET
            BV[ri * nc + ci] = [r * np.sin(a), y, ZC + r * np.cos(a)]; BN[ri * nc + ci] = [np.sin(a), 0, np.cos(a)]
    # seen from outside, counter-clockwise: bottom at the lower angle, bottom at the higher angle, top higher, top lower
    BF = np.array([t for c in range(nc - 1) for t in ((c, c + 1, nc + c + 1), (c, nc + c + 1, nc + c))])
    for t in BF:
        n = np.cross(BV[t[1]] - BV[t[0]], BV[t[2]] - BV[t[0]]); mid = BV[t].mean(0)
        assert n @ [mid[0], 0, mid[2] - ZC] > 0, "backstop face points inward"
    n_old, f_old = len(V), len(F); assert f_old + len(BF) <= 19000, "over the Epic triangle band"
    vt = int(np.where(wh > 0.9999)[0][0])                                             # a vertex bound to the Head alone: its record is the template

    j, b = G.load(f"{src}/{NAME}.glb"); b = bytearray(b)
    mi = next(i for i, nd in enumerate(j["nodes"]) if "mesh" in nd and "skin" in nd)
    prim = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]; at = prim["attributes"]
    G.write_acc(b, j, at["TEXCOORD_0"], UV)
    # grow the vertex and index buffer views (the file holds: [head] indices [pad] vertices [rest])
    acs = j["accessors"]; ia = acs[prim["indices"]]; ibv = j["bufferViews"][ia["bufferView"]]
    vbv = j["bufferViews"][acs[at["POSITION"]]["bufferView"]]; st = vbv["byteStride"]
    assert all(acs[k]["bufferView"] == acs[at["POSITION"]]["bufferView"] for k in at.values()) and ia["componentType"] == 5123
    assert vbv["byteLength"] == st * n_old and ibv["byteLength"] == 2 * 3 * f_old and n_old + len(BV) < 65536
    i0, i1 = ibv["byteOffset"], ibv["byteOffset"] + ibv["byteLength"]; v0, v1 = vbv["byteOffset"], vbv["byteOffset"] + vbv["byteLength"]
    assert i1 <= v0 and not any(i0 < o.get("byteOffset", 0) < v1 and o is not vbv for o in j["bufferViews"])
    rec = bytes(b[v0 + vt * st: v0 + (vt + 1) * st]) * len(BV)
    idx = bytes(b[i0:i1]) + (BF + n_old).astype("<u2").tobytes(); idx += b"\0" * ((4 - len(idx) % 4) % 4)
    nb = bytearray(b[:i0]) + idx; nv0 = len(nb); nb += bytes(b[v0:v1]) + rec; tail = len(nb) - v1; nb += b[v1:]
    for o in j["bufferViews"]:
        if o is not vbv and o is not ibv and o.get("byteOffset", 0) >= v1: o["byteOffset"] += tail
    ibv["byteLength"] = 2 * 3 * (f_old + len(BF)); vbv["byteOffset"] = nv0; vbv["byteLength"] = st * (n_old + len(BV))
    ia["count"] = 3 * (f_old + len(BF))
    for k in at.values(): acs[k]["count"] = n_old + len(BV)
    j["buffers"][0]["byteLength"] = len(nb); b = nb
    G.write_acc(b, j, at["POSITION"], np.r_[V, BV]); G.write_acc(b, j, at["NORMAL"], np.r_[N, BN])
    G.write_acc(b, j, at["TEXCOORD_0"], np.r_[UV, np.tile(anchor, (len(BV), 1))])
    G.save(f"{dst}/{NAME}.glb", j, b)
    for ext in ("_normal.jpg", "_ao.jpg", "_glow.png"):
        if os.path.abspath(src) != os.path.abspath(dst): shutil.copyfile(f"{src}/{NAME}{ext}", f"{dst}/{NAME}{ext}")
    h2 = G.Hero(f"{dst}/{NAME}.glb"); hj2 = h2.jnames.index("Head")
    assert np.array_equal(h2.V[:n_old], h.V) and np.array_equal(h2.F[:f_old], h.F) and np.array_equal(h2.W[:n_old], h.W) and np.array_equal(h2.J[:n_old], h.J)
    assert np.abs(h2.N[:n_old] - h.N).max() < 1e-4 and np.abs(h2.V[n_old:] - BV).max() < 1e-6 and np.array_equal(h2.F[f_old:], BF + n_old)
    assert ((h2.W[n_old:] * (h2.J[n_old:] == hj2)).sum(1) > 0.999).all() and np.abs(h2.IBM - h.IBM).max() == 0
    P2, _ = h2.skin(); assert np.abs(P2 - h2.V).max() < 2e-4, "rest skin moved"
    duv = np.abs(h2.UV[:n_old] - h.UV).max(1) > 1e-6
    print(f"[hair] hair islands {len(big)} ({sum(len(texels[c]) for c in big)} texels, {pale_n} pale ones evened), gutter texels filled "
          f"{int(fill.sum())}; hairline texels {line_n}; small pieces + tufts {len(small) - len(tuft)} + {len(tuft)} on the plain hair texel {anchor.round(4).tolist()}, "
          f"uv changed {int(duv.sum())} of {n_old}; backstop +{len(BV)} vertices +{len(BF)} triangles -> {len(h2.V)} vertices, "
          f"{len(h2.F)} triangles (Epic band top 19000); old positions, normals, faces, weights identical")


if __name__ == "__main__":
    main()
