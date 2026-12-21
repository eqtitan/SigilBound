"""Move a hero's head and neck skin pieces, whole, into free atlas space, so one UV rect holds them and nothing else (Bastian,
round 3: HeroModels.SoftShadeOf needs such a rect).

    py uv_gather.py HERO.glb OUT.glb X0 Y0 WIDTH --bones neck_01,Head --y 1.53,1.72 --map IN OUT [--map ...]

The first map is the albedo (X0 Y0 WIDTH in its pixels). Every piece moves by a whole number of texels in every map (steps of 8
albedo pixels), so nothing is resampled. Geometry, weights and vertex order stay as they are."""
import sys, os, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
for k in ("x0", "y0", "width"): ap.add_argument(k, type=int)
ap.add_argument("--bones", required=True); ap.add_argument("--y", required=True); ap.add_argument("--map", nargs=2, action="append"); a = ap.parse_args()
h = G.Hero(a.src); F, V, U = h.F, h.V, h.UV.astype(float).copy(); n = len(V); alb = np.asarray(Image.open(a.map[0][0]).convert("RGB")).astype(float); H, W = alb.shape[:2]
_, cc = connected_components(coo_matrix((np.ones(2 * len(F)), (np.r_[F[:, 0], F[:, 1]], np.r_[F[:, 1], F[:, 2]])), (n, n)), False); fc = cc[F[:, 0]]
hi = [i for i, m in enumerate(h.jnames) if m in a.bones.split(",")]; hw = np.where(np.isin(h.J, hi), h.W, 0).sum(1)[F].mean(1); c = V[F].mean(1); y0, y1 = map(float, a.y.split(","))
q = U[F].mean(1) * [W, H]; col = alb[np.clip(q[:, 1].astype(int), 0, H - 1), np.clip(q[:, 0].astype(int), 0, W - 1)]; pieces = []
for i in np.unique(fc):
    f = fc == i; m = col[f].mean(0)
    if hw[f].mean() < 0.2 or not y0 < c[f][:, 1].mean() < y1 or m.mean() < 60 or m[0] < 1.05 * m[2]: continue        # skin only: not the hair, not the cowl
    p = U[np.unique(F[f])] * [W, H]
    if p[:, 1].min() > 1021 and p[:, 1].max() < a.y0: continue                                                     # already down here
    pieces.append((i, p.min(0), p.max(0)))
pieces.sort(key=lambda r: -(r[2][1] - r[1][1])); x, y, row = a.x0, a.y0, 0; shift = {}
for i, lo, hi_ in pieces:
    bw, bh = [int(np.ceil((hi_[k] - np.floor(lo[k] / 8) * 8) / 8) * 8) + 16 for k in (0, 1)]                        # 8 px of its own gutter on each side
    if x + bw > a.x0 + a.width: x, y, row = a.x0, y + row, 0
    shift[i] = np.array([x + 8, y + 8]) - (np.floor(lo / 8) * 8).astype(int); x += bw; row = max(row, bh)
print(len(pieces), "pieces moved,", "rows end at", y + row, "of", H); assert y + row <= H
for src, dst in a.map:
    I = Image.open(src); im = np.asarray(I.convert("RGB" if I.mode != "L" else "L")).copy(); h_, w_ = im.shape[:2]; s0 = im.copy(); sx, sy = w_ / W, h_ / H; r = max(1, round(6 * sx))
    for i, d in shift.items():
        m = Image.new("L", (w_, h_), 0); dr = ImageDraw.Draw(m)
        for t in F[fc == i]: dr.polygon([tuple(v) for v in U[t] * [w_, h_]], fill=255, outline=255)
        m = np.asarray(m) > 0; ys, xs = np.where(m); d_ = d * [sx, sy]; assert np.allclose(d_, d_.round()), (src, d_); d_ = d_.round().astype(int)
        y_, x_ = slice(max(0, ys.min() - r), ys.max() + r + 1), slice(max(0, xs.min() - r), xs.max() + r + 1); k = m[y_, x_]; _, (iy, ix) = ndimage.distance_transform_edt(~k, return_indices=True)
        im[y_.start + d_[1]:y_.stop + d_[1], x_.start + d_[0]:x_.stop + d_[0]] = s0[y_, x_][iy, ix]                   # its gutter is its own colour
    O = Image.fromarray(im)
    if dst.endswith(".png"): O.save(dst, optimize=True)
    else: O.save(dst, "JPEG", quality=88 if (src != a.map[0][0]) else 82, optimize=True, progressive=src == a.map[0][0], comment=b"sb-tex-v1")
for i, d in shift.items(): v = cc == i; U[v] += d / [W, H]
j, b = G.load(a.src); b = bytearray(b); A = j["meshes"][0]["primitives"][0]["attributes"]; G.write_acc(b, j, A["TEXCOORD_0"], U.astype(np.float32)); G.save(a.dst, j, b)
U2 = G.Hero(a.dst).UV; inn = U2[:, 1] > 1021.5 / H; print("rect holds", inn.sum(), "vertices, v", U2[inn][:, 1].min(), U2[inn][:, 1].max(), "above it max", U2[~inn][:, 1].max(), "crossing", ((lambda q: (q > 0) & (q < 3))(inn[F].sum(1))).sum())
