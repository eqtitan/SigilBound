"""Vorgrim's back, route A (owner, 2026-12-13): a closed torso shell under his old fused cape, then the old cloth that
fans out as plates in the roll is dropped. The image-to-3D body has no skin under that cloth (L307), so every drop used
to open a see-through hole; with the shell in place a hole shows the shell (dark cloth) instead of the floor.

The shell is a lofted tube from the hip to the neck: at each height a ring follows the torso's own outline (body
vertices led by pelvis, spine, neck or clavicle bones, the old cape and the tail left out), as the largest radius in
each of RING angular bins around the slice's centre, smoothed, then pulled INSET inward so it hides under the body
wherever there is body. Its ends are capped. Each shell point takes the skin weights of its nearest body corners
(inverse-distance blend of K), so it bends with the torso. Painted with the old cape's darkest texel.
Old-cape triangles that stretch more than STRETCH in some frame of some clip are dropped; the rest (the collar trim,
the cloth by the tail) stay. Run after cape_swap.mjs.

usage: vorgrim_shell.py SRC DST MASK_JSON ALBEDO CLIPS_GLB [STRETCH_M=0.03] [INSET_M=0.02] [Y0=0.80] [Y1=1.56]
"""
import json, sys
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter1d
import glb_io as G

RING, STEP, K = 48, 0.02, 8


def main(src, dst, mask_path, albedo, clips_path, stretch=0.03, inset=0.02, y0=0.80, y1=1.56):
    h = G.Hero(src); j, b = G.load(src)
    V, N, UV, F = h.V.astype(float), h.N.astype(float), h.UV.astype(float), h.F.copy()
    nv, nj = len(V), len(h.jnames); jn = np.array(h.jnames)
    mask = np.array(json.load(open(mask_path))); inm = np.zeros(nv, bool); inm[mask[mask < nv]] = True
    dom = jn[h.J[np.arange(nv), h.W.argmax(1)]].astype(str)
    torso = ~inm & np.array([d.startswith(("pelvis", "spine", "neck", "clavicle")) for d in dom])
    # drop the stretching old-cape triangles
    cand = np.where(inm[F].all(1))[0]; Fc = F[cand]; C = G.Clips(clips_path)
    def el(X): return np.stack([np.linalg.norm(X[Fc[:, a]] - X[Fc[:, c]], axis=1) for a, c in ((0, 1), (1, 2), (2, 0))], 1)
    L0 = el(V); g = np.zeros(len(cand))
    for n in [c for c in C.clips if isinstance(c, str)]:
        for u in np.linspace(0, 1, 9):
            X, _ = h.skin(C.local_pose(h, n, u)); g = np.maximum(g, (el(X) - L0).max(1))
    drop = np.zeros(len(F), bool); drop[cand[g > stretch]] = True
    # rings
    P = V[torso]; ys = np.arange(y0, y1 + 1e-9, STEP); ang = np.linspace(0, 2 * np.pi, RING, endpoint=False)
    rings = []
    for y in ys:
        s = P[np.abs(P[:, 1] - y) < STEP * 0.75]
        if len(s) < 12: s = P[np.abs(P[:, 1] - y) < STEP * 2]
        c = s[:, [0, 2]].mean(0); d = s[:, [0, 2]] - c; a = np.arctan2(d[:, 1], d[:, 0]) % (2 * np.pi); r = np.linalg.norm(d, axis=1)
        bins = (a / (2 * np.pi) * RING).astype(int) % RING; R = np.full(RING, np.nan)
        for k in range(RING):
            if (bins == k).any(): R[k] = r[bins == k].max()
        ok = ~np.isnan(R); R = np.interp(np.arange(RING), np.where(ok)[0], R[ok], period=RING)
        R = gaussian_filter1d(R, 1.0, mode="wrap"); R = np.maximum(R - inset, 0.02)
        rings.append(np.stack([c[0] + R * np.cos(ang), np.full(RING, y), c[1] + R * np.sin(ang)], 1))
    rings = np.array(rings)
    rings[:, :, [0, 2]] = gaussian_filter1d(rings[:, :, [0, 2]], 1.0, axis=0, mode="nearest")   # smooth along height
    SP = list(rings.reshape(-1, 3)); tris = []; nr = len(ys)
    def vid(i, k): return i * RING + k % RING
    for i in range(nr - 1):
        for k in range(RING):
            a, b_, c, d = vid(i, k), vid(i, k + 1), vid(i + 1, k), vid(i + 1, k + 1)
            tris += [[a, c, b_], [b_, c, d]]
    bot = len(SP); SP.append(rings[0].mean(0)); top = len(SP); SP.append(rings[-1].mean(0))
    for k in range(RING):
        tris.append([vid(0, k), vid(0, k + 1), bot]); tris.append([vid(nr - 1, k), top, vid(nr - 1, k + 1)])
    SP = np.array(SP); tris = np.array(tris)
    # make every triangle face outward from the axis
    cen = SP[tris].mean(1); fn = np.cross(SP[tris[:, 1]] - SP[tris[:, 0]], SP[tris[:, 2]] - SP[tris[:, 0]])
    axis = np.stack([np.interp(cen[:, 1], ys, rings[:, :, 0].mean(1)), cen[:, 1], np.interp(cen[:, 1], ys, rings[:, :, 2].mean(1))], 1)
    out = cen - axis; out[np.abs(cen[:, 1] - y0) < 1e-6, 1] = -1; out[np.abs(cen[:, 1] - y1) < STEP, 1] += 0
    flip = (fn * out).sum(1) < 0; tris[flip] = tris[flip][:, ::-1]
    fn = np.cross(SP[tris[:, 1]] - SP[tris[:, 0]], SP[tris[:, 2]] - SP[tris[:, 0]]); fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    # weights: inverse-distance blend of the K nearest torso corners
    Wd = np.zeros((nv, nj)); np.put_along_axis(Wd, h.J.astype(int), h.W, 1)
    ti = np.where(torso)[0]; dd, ii = cKDTree(V[ti]).query(SP, K); w_ = 1 / np.maximum(dd, 1e-3)
    SW = (Wd[ti[ii]] * w_[..., None]).sum(1) / w_.sum(1)[:, None]
    # paint: the old cape's darkest texel
    img = np.asarray(Image.open(albedo).convert("L"), float); H_, W_ = img.shape
    oc = np.unique(F[inm[F].all(1)])
    lum = img[(np.clip(UV[oc, 1], 0, 1) * (H_ - 1)).astype(int), (np.clip(UV[oc, 0], 0, 1) * (W_ - 1)).astype(int)]
    dark = UV[oc[np.argmin(lum)]]
    corners = tris.ravel(); nc = len(corners)
    k4 = np.zeros((nc, 4), int); w4 = np.zeros((nc, 4))
    for i, n_ in enumerate(corners):
        w = SW[n_]; t = np.argsort(-w)[:4]; k4[i] = t; w4[i] = w[t] / w[t].sum()
    V2 = np.vstack([V, SP[corners]]); N2 = np.vstack([N, np.repeat(fn, 3, 0)]); UV2 = np.vstack([UV, np.tile(dark, (nc, 1))])
    J2 = np.vstack([h.J, k4]); W2 = np.vstack([h.W, w4]); F2 = np.vstack([F[~drop], nv + np.arange(nc).reshape(-1, 3)])
    G.save(dst, j, G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2))
    print(f"[shell] dropped {int(drop.sum())} of {len(cand)} old-cape triangles (stretch over {stretch * 100:.0f} cm); "
          f"shell {len(tris)} triangles in {nr} rings, {inset * 100:.0f} cm inside the torso; triangles {len(F)} -> {len(F2)}")


if __name__ == "__main__":
    a = sys.argv[1:]
    main(a[0], a[1], a[2], a[3], a[4], *(float(x) for x in a[5:9]))
