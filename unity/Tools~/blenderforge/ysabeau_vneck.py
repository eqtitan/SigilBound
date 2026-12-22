"""Ysabeau's open V collar (pass 4f, run after ysabeau_front.py, same 6 args):

    python ysabeau_vneck.py SRC.glb SRC_albedo.jpg SRC_ao.jpg DST.glb DST_albedo.jpg DST_ao.jpg

Her card shows the jerkin open in a small V at the throat; the kit collar is a closed ring. Pass 4e painted the V on
the kit's own UV charts there (about 150 tiny charts, 5.6 mm per texel): at the hero close-up it read as blocky,
mottled pixels. Here the front of the collar and the top of the chest (|x| < 3.6 cm, y > 1.44, front-facing faces)
get a chart of their own, a planar x/y projection at about 1.2 mm per texel in a free block of the atlas, and the V is
painted there analytically, anti-aliased over one texel:
  - skin inside the V (3.5 cm deep under the collar's top, 4.2 cm wide at the top), one even tone taken from her neck;
  - the collar's own trim colour in a 6 mm band along both sides of the V;
  - everywhere else the region keeps exactly what it showed before (old albedo and AO sampled at the same surface
    point; the normal map is carried over by turning it from each old face's tangent frame into the new one).
Vertices the region shares with faces outside it are duplicated (same position, normal, weights; new UV only), so the
mesh shape and the old vertices stay byte for byte; the region's faces point at the copies."""
import sys, os, shutil, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from ysabeau_hair import set_geometry, vertex_rows
from ysabeau_body import raster_pts, save_like
from ysabeau_look import push_pull, used_mask

X_HALF, Y_LO, Y_HI = 0.036, 1.44, 1.53        # the region (face centroids)
V_TOP_Y, V_APEX_Y, V_HALF = 1.497, 1.462, 0.021  # V: top of the collar at the centre, apex, half width at the top
TRIM = 0.006                                    # trim band along each side of the V
PAD = 3


def bilinear(A, u, v):
    h, w = A.shape[:2]; x = (u % 1) * w - 0.5; y = (v % 1) * h - 0.5; x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    ax = (x - x0)[:, None]; ay = (y - y0)[:, None]; g = lambda yy, xx: A[np.clip(yy, 0, h - 1), np.clip(xx, 0, w - 1)].astype(float)
    return (g(y0, x0) * (1 - ax) + g(y0, x0 + 1) * ax) * (1 - ay) + (g(y0 + 1, x0) * (1 - ax) + g(y0 + 1, x0 + 1) * ax) * ay


def bary(P, tri):
    a, b, c = tri; v0, v1, v2 = b - a, c - a, P - a
    d00, d01, d11 = (v0 * v0).sum(), (v0 * v1).sum(), (v1 * v1).sum(); d20, d21 = (v2 * v0).sum(1), (v2 * v1).sum(1)
    den = d00 * d11 - d01 * d01; l1 = (d11 * d20 - d01 * d21) / den; l2 = (d00 * d21 - d01 * d20) / den
    return np.c_[1 - l1 - l2, l1, l2]


def tbn(Pt, Ut):
    """Per-face tangent frame as Unity builds it from glTF UVs (v flipped on import): T = dP/du, B = -dP/dv(glTF)."""
    e1, e2 = Pt[1] - Pt[0], Pt[2] - Pt[0]; d1, d2 = Ut[1] - Ut[0], Ut[2] - Ut[0]; r = d1[0] * d2[1] - d2[0] * d1[1]
    if abs(r) < 1e-14: return None
    T = (e1 * d2[1] - e2 * d1[1]) / r; B = (e2 * d1[0] - e1 * d2[0]) / r
    return T / np.linalg.norm(T), -B / np.linalg.norm(B)


def main():
    src, src_alb, src_ao, dst, dst_alb, dst_ao = sys.argv[1:7]
    j, b = G.load(src); h = G.Hero(src); V, F, UV, N = h.V, h.F, h.UV, h.N
    lab = G.components(F, G.weld(V))
    tor = next(c for c in np.unique(lab) if (lambda v: len(v) > 1000 and 1.50 < V[v, 1].max() < 1.53 and V[v, 1].min() < 1.0)(np.unique(F[lab == c])))
    head = next(c for c in np.unique(lab) if (lambda v: len(v) == 1316 and 1.46 < V[v, 1].min() < 1.49)(np.unique(F[lab == c])))
    fc = V[F].mean(1); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); fn /= np.linalg.norm(fn, axis=1)[:, None] + 1e-12
    reg = np.nonzero((lab == tor) & (np.abs(fc[:, 0]) < X_HALF) & (fc[:, 1] > Y_LO) & (fc[:, 1] < Y_HI) & (fc[:, 2] > -0.01) & (fn[:, 2] > -0.3))[0]
    assert 10 <= len(reg) <= 200, len(reg)

    AL = np.asarray(Image.open(src_alb).convert("RGB")).astype(float); lh, lw = AL.shape[:2]
    AO = np.asarray(Image.open(src_ao).convert("RGB")).astype(float); oh, ow = AO.shape[:2]
    NM = np.asarray(Image.open(src[:-4] + "_normal.jpg").convert("RGB")).astype(float); nh, nw = NM.shape[:2]

    # free block in the albedo atlas
    used = used_mask(V, UV, F, np.arange(len(F)), lw, lh)
    rv = np.unique(F[reg]); lo = V[rv, :2].min(0); hi = V[rv, :2].max(0); ext = hi - lo
    ii = np.pad(used.astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    best = None
    for tex in np.arange(0.0010, 0.0030, 0.0001):          # metres per texel, finest that fits
        bw, bh = int(np.ceil(ext[0] / tex)) + 1 + 2 * PAD, int(np.ceil(ext[1] / tex)) + 1 + 2 * PAD
        s = ii[bh:, bw:] - ii[:-bh, bw:] - ii[bh:, :-bw] + ii[:-bh, :-bw]; r = np.argwhere(s == 0)
        if len(r): best = (tex, r[0][1], r[0][0], bw, bh); break
    assert best, "no free block"
    tex, bx, by, bw, bh = best

    # duplicate shared vertices; region faces point at the copies
    outside = np.ones(len(F), bool); outside[reg] = False
    shared = np.isin(rv, F[outside]); n_old = len(V)
    newid = {int(v): (n_old + k) for k, v in enumerate(rv[shared])}
    remap = np.arange(n_old);
    for v, nid in newid.items(): remap[v] = nid
    F2 = F.copy(); F2[reg] = np.vectorize(lambda v: newid.get(int(v), int(v)))(F[reg])
    dup = rv[shared]
    V2 = np.r_[V, V[dup]]; N2 = np.r_[N, N[dup]]; J2 = np.r_[h.J, h.J[dup]]; W2 = np.r_[h.W, h.W[dup]]; UV2 = np.r_[UV, UV[dup]]
    # the region's own vertices (copies or exclusive old ones) get the planar UVs
    rv2 = np.unique(F2[reg])
    UV2[rv2, 0] = (bx + PAD + 0.5 + (V2[rv2, 0] - lo[0]) / tex) / lw
    UV2[rv2, 1] = (by + PAD + 0.5 + (hi[1] - V2[rv2, 1]) / tex) / lh          # image row grows downward with -y
    raw = vertex_rows(j, b)
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    ua = j["accessors"][j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]["TEXCOORD_0"]]
    assert ua["componentType"] == 5123 and ua.get("normalized"); uo = ua.get("byteOffset", 0)
    excl = rv[~shared]                         # old vertices only the region uses: their rows change in the UV bytes only
    raw[excl, uo:uo + 4] = np.clip(np.round(UV2[excl] * 65535), 0, 65535).astype("<u2").view(np.uint8).reshape(-1, 4)
    b2 = set_geometry(j, b, V2, N2, UV2, J2, W2, F2, (), raw)
    G.save(dst, j, b2)

    # colours
    hv_f = np.nonzero(lab == head)[0]
    sy, sx, sp, _, _ = raster_pts(V, UV, F, hv_f, lw, lh, 0.0)
    m = (sp[:, 1] > 1.49) & (sp[:, 1] < 1.54) & (sp[:, 2] > 0.0); SKIN = np.median(AL[sy[m], sx[m]], 0)
    oy, ox, op_, _, _ = raster_pts(V, UV, F, hv_f, ow, oh, 0.0); mo = (op_[:, 1] > 1.49) & (op_[:, 1] < 1.54) & (op_[:, 2] > 0.0)
    AO_SKIN = float(np.median(AO[oy[mo], ox[mo], 0]))
    ring = np.nonzero((lab == tor) & (fc[:, 1] > 1.482) & (fc[:, 2] > -0.01) & (fn[:, 2] > 0.3) & (np.abs(fc[:, 0]) > 0.035) & (np.abs(fc[:, 0]) < 0.07))[0]
    ry, rx, _, _, _ = raster_pts(V, UV, F, ring, lw, lh, 0.0); TRIM_RGB = np.median(AL[ry, rx], 0)

    slope = (V_TOP_Y - V_APEX_Y) / V_HALF; nrm = np.hypot(1, slope)
    def vmask(P):
        d = ((P[:, 1] - V_APEX_Y) - slope * np.abs(P[:, 0])) / nrm                   # > 0 inside the V
        return d

    def paint(A, size, kind):
        th, tw = size; k = tw / lw
        yy, xx, pp, ff, _ = raster_pts(V2, UV2, F2, reg, tw, th, 0.05)
        # one texel of the block can be covered by several faces: keep the frontmost (largest normal z)
        order = np.argsort(fn[ff, 2]); yy, xx, pp, ff = yy[order], xx[order], pp[order], ff[order]
        out = np.zeros((len(yy), 3))
        for f in np.unique(ff):
            s_ = ff == f; bc = bary(pp[s_], V[F[f]])
            uv = bc @ UV[F[f]]
            if kind == "nm":
                o = tbn(V[F[f]], UV[F[f]]); n_ = tbn(V2[F2[f]], UV2[F2[f]])
                c = bilinear(A, uv[:, 0], uv[:, 1]) / 127.5 - 1
                nv = bc @ N[F[f]]; nv /= np.linalg.norm(nv, axis=1)[:, None]
                if o is None or n_ is None: out[s_] = [128, 128, 255]; continue
                w = c[:, :1] * o[0] + c[:, 1:2] * o[1] + c[:, 2:3] * nv
                T2, B2 = n_; e = np.c_[(w * T2).sum(1), (w * B2).sum(1), (w * nv).sum(1)]
                e /= np.linalg.norm(e, axis=1)[:, None]; out[s_] = (e + 1) * 127.5
            else:
                out[s_] = bilinear(A, uv[:, 0], uv[:, 1])
        if kind != "nm":
            # the old charts there are 5.6 mm texels: sampled at 1.3 mm they come out as blocks, which framed the V in steps.
            # Smooth them (normalised Gaussian, 4 mm) except at the region's rim, where they must meet the old charts.
            from scipy import ndimage
            Y0b, X0b = yy.min(), xx.min(); hb, wb = yy.max() - Y0b + 1, xx.max() - X0b + 1
            img = np.zeros((hb, wb, 3)); msk = np.zeros((hb, wb)); img[yy - Y0b, xx - X0b] = out; msk[yy - Y0b, xx - X0b] = 1
            sg = 0.004 / tex * (tw / lw)
            num = np.stack([ndimage.gaussian_filter(img[..., c] * msk, sg) for c in range(3)], -1); den = ndimage.gaussian_filter(msk, sg)
            sm = num / np.maximum(den, 1e-6)[..., None]
            rim = np.clip(ndimage.distance_transform_edt(msk) / max(2.0, 3 * sg), 0, 1)
            w_ = rim[yy - Y0b, xx - X0b][:, None]; out = out * (1 - w_) + sm[yy - Y0b, xx - X0b] * w_
        d = vmask(pp); px = tex
        ins = np.clip(d / px + 0.5, 0, 1); trim = np.clip((d + TRIM) / px + 0.5, 0, 1) * (1 - ins)
        if kind == "al": out = out * (1 - trim[:, None]) + TRIM_RGB * trim[:, None]; out = out * (1 - ins[:, None]) + SKIN * ins[:, None]
        elif kind == "ao": out = out * (1 - ins[:, None]) + AO_SKIN * ins[:, None]
        else: out = out * (1 - ins[:, None]) + np.array([128.0, 128.0, 255.0]) * ins[:, None]
        A2 = A.copy(); A2[yy, xx] = out
        X0, Y0 = int(bx * k), int(by * k); X1, Y1 = int(np.ceil((bx + bw) * k)), int(np.ceil((by + bh) * k))
        cov = np.zeros(A.shape[:2], bool); cov[yy, xx] = True
        cb = cov[Y0:Y1, X0:X1]                     # the block's padding: extend the region's own texels
        A2[Y0:Y1, X0:X1] = np.where(cb[..., None], A2[Y0:Y1, X0:X1], push_pull(A2[Y0:Y1, X0:X1], cb))
        return A2, int(cov.sum())

    AL2, n_al = paint(AL, (lh, lw), "al"); AO2, _ = paint(AO, (oh, ow), "ao"); NM2, _ = paint(NM, (nh, nw), "nm")
    for img, arr, path in ((src_alb, AL2, dst_alb), (src_ao, AO2, dst_ao), (src[:-4] + "_normal.jpg", NM2, dst[:-4] + "_normal.jpg")):
        im = Image.open(img); im.load(); save_like(im, arr, np.ones(arr.shape[:2], bool), path)
    g = src[:-4] + "_glow.png"
    if os.path.exists(g): shutil.copyfile(g, dst[:-4] + "_glow.png")
    h2 = G.Hero(dst)
    assert np.allclose(h2.V[:n_old], V) and np.allclose(h2.V[n_old:], V[dup]) and np.allclose(h2.W[:n_old], h.W)
    assert np.array_equal(h2.F[outside], F[outside])
    print(f"[vneck] region {len(reg)} faces, {len(dup)} vertices duplicated, {len(rv) - len(dup)} re-UVed; block {bw}x{bh} at "
          f"({bx},{by}), {tex * 1000:.2f} mm/texel; skin {SKIN.round().astype(int).tolist()} trim {TRIM_RGB.round().astype(int).tolist()}")


if __name__ == "__main__":
    main()
