# morw_skinpatch.py - Morwenna's upper-arm skin is drawn from one plain skin patch of her maps (review 2, real build 50434593712).
# Three passes (pocket fill twice, flat normal) left the grey-lilac oval with a dark outline on the back of her right upper
# arm, and every offline render was clean. The cause is the texture layout, not the surface: the image-to-3D unwrap put her
# arm skin in 42 thin UV strips (up to 362 x 57 albedo texels) shared with glove, sleeve and bodice texels, and her AO map
# is 256 x 256. Up close (mip 0, every offline render) the strips are skin; at battle and gallery size the GPU samples the
# smaller mip levels, where each strip is averaged with the dark texels around it, and the AO strips are dark from the
# start. So the arm reads as grey patches with dark edges wherever the arm hangs and its back faces the camera.
# This gives every upper-arm skin face (the same set as morw_flatnormal.py) its own vertex copies whose UVs sit, scaled
# down, in the middle of a free square of the atlas painted plain: skin colour in the albedo, flat in the normal map, the
# skin's AO, black in the glow. Positions, normals, weights and the face-shape morphs are the original vertices' (the new
# vertices are appended, so the morph indices stay valid); the faces are the same faces.
#   python morw_skinpatch.py DIR      (DIR holds SB_Hero_morwenna_HD.glb and its _albedo/_normal/_ao/_glow maps; in place)
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

BONES = ("upperarm_l", "upperarm_r"); SKIN_MIN = 120      # as morw_flatnormal.py
SKIN_SHARE = 0.95  # share of a face's texels that must be skin
SIDE = 0.07        # the patch's side in UV (108 albedo, 18 AO texels)
INNER = 0.25       # the skin UVs fill this share of the patch's middle, so the 4th mip level is still skin
GAP = 6            # albedo texels kept clear of any chart around the patch


def main(d):
    P = lambda s: os.path.join(d, "SB_Hero_morwenna_HD" + s)
    h = G.Hero(P(".glb")); j, b = G.load(P(".glb")); F, UV = h.F.copy(), h.UV.copy()
    dom = h.J[np.arange(len(h.J)), h.W.argmax(1)]; ids = [h.jnames.index(x) for x in BONES]
    alb = Image.open(P("_albedo.jpg")).convert("RGB"); A = np.asarray(alb).astype(float); AH, AW, _ = A.shape
    # a face is skin when most of its texels are (sampled on a barycentric grid), so faces across the glove edge keep their
    # own texels and the edge stays the painted one
    g = np.array([(a, b_, 8 - a - b_) for a in range(9) for b_ in range(9 - a)], float) / 8
    pts = np.einsum("sk,fkc->fsc", g, UV[F])
    col = A[np.clip((pts[..., 1] * AH).astype(int), 0, AH - 1), np.clip((pts[..., 0] * AW).astype(int), 0, AW - 1)]
    share = (col.mean(2) > SKIN_MIN).mean(1)
    skin = np.where((np.isin(dom[F], ids).sum(1) >= 2) & (share >= SKIN_SHARE))[0]

    # free square: farthest from every chart (distance transform of the coverage mask)
    cov = Image.new("L", (AW, AH), 0); dr = ImageDraw.Draw(cov)
    for t in F: dr.polygon([(UV[k, 0] * AW, UV[k, 1] * AH) for k in t], fill=255, outline=255)
    free = ~np.asarray(cov).astype(bool); free[[0, -1], :] = False; free[:, [0, -1]] = False
    dist = ndimage.distance_transform_cdt(free, metric="chessboard")
    half = SIDE * AW / 2 + GAP
    if dist.max() < half: sys.exit(f"[morw_skinpatch] no free square of {2 * half:.0f} texels (largest {2 * dist.max()})")
    cy, cx = np.unravel_index(np.argmax(dist), dist.shape); cu, cv = (cx + 0.5) / AW, (cy + 0.5) / AH
    sx, sy = SIDE / 2, SIDE / 2 * AW / AH        # half side in u and v (square in albedo texels)

    # skin colour and AO from the skin faces' own texels at full size
    m = Image.new("L", (AW, AH), 0); dr = ImageDraw.Draw(m)
    for t in skin: dr.polygon([(UV[k, 0] * AW, UV[k, 1] * AH) for k in F[t]], fill=255)
    mm = np.asarray(m).astype(bool); skin_rgb = np.median(A[mm], 0)
    ao = Image.open(P("_ao.jpg")).convert("RGB"); O = np.asarray(ao).astype(float)
    om = np.asarray(m.resize(ao.size, Image.NEAREST)).astype(bool)
    ao_rgb = np.percentile(O[om], 75, axis=0) if om.any() else np.array([255.0] * 3)

    # new vertex copies for the skin faces, UVs scaled into the patch's middle, chart by chart
    vs = np.unique(F[skin]); new = {v: len(UV) + i for i, v in enumerate(vs)}
    r = np.repeat(np.arange(len(skin)), 3); M = coo_matrix((np.ones(len(r)), (r, F[skin].ravel())), shape=(len(skin), len(UV))).tocsr()
    _, lab = connected_components(M @ M.T, directed=False)
    big = max(np.ptp(UV[F[skin[lab == l]]].reshape(-1, 2), 0).max() for l in np.unique(lab))
    s = INNER * SIDE / big
    nuv = np.zeros((len(vs), 2))
    for l in np.unique(lab):
        fv = np.unique(F[skin[lab == l]]); cen = UV[fv].mean(0)
        for v in fv: nuv[new[v] - len(UV)] = (cu, cv) + (UV[v] - cen) * s * np.array([1, AW / AH])
    idx = np.array(vs)
    V = np.vstack([h.V, h.V[idx]]); N = np.vstack([h.N, h.N[idx]]); J = np.vstack([h.J, h.J[idx]]); W = np.vstack([h.W, h.W[idx]])
    UV2 = np.vstack([UV, nuv]); F2 = F.copy(); F2[skin] = np.vectorize(new.get)(F[skin])
    # morph targets are sparse (indices into the original vertices): a longer vertex list only needs a longer count
    prim = j["meshes"][0]["primitives"][0]
    for t in prim.get("targets", []):
        for ai in t.values():
            assert "sparse" in j["accessors"][ai] and "bufferView" not in j["accessors"][ai]; j["accessors"][ai]["count"] = len(V)
    b2 = G.set_geometry(j, b, V, N, UV2, J, W, F2); G.save(P(".glb"), j, b2)

    def paint(path, rgb, quality=None):
        im = Image.open(path).convert("RGB"); w, hh = im.size; dd = ImageDraw.Draw(im)
        dd.rectangle([(cu - sx) * w, (cv - sy) * hh, (cu + sx) * w, (cv + sy) * hh], fill=tuple(int(round(x)) for x in rgb))
        im.save(path, quality=quality) if quality else im.save(path)
    paint(P("_albedo.jpg"), skin_rgb, 95); paint(P("_normal.jpg"), (128, 128, 255), 95); paint(P("_ao.jpg"), ao_rgb, 95)
    if os.path.exists(P("_glow.png")): paint(P("_glow.png"), (0, 0, 0))
    print(f"[morw_skinpatch] {len(skin)} upper-arm skin faces, {len(vs)} new vertices ({len(np.unique(lab))} charts, scale {s:.3f}) "
          f"-> patch at uv ({cu:.3f}, {cv:.3f}) side {SIDE} (free {2 * dist.max()} texels); skin {skin_rgb.round()}, ao {ao_rgb.round()}")


if __name__ == "__main__":
    if len(sys.argv) != 2: print(__doc__ or "usage: morw_skinpatch.py DIR"); sys.exit(1)
    main(sys.argv[1])
