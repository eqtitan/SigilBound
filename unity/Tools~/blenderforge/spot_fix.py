"""Cleans the last small spots the real-build frames showed on three shipped HD heroes (paint and shading only: no
position, weight, UV or triangle changes, so every clip and chain stays as it was).

    py spot_fix.py dorian|ansel|ysolde SRC_PREFIX DST_PREFIX      (PREFIX.glb, PREFIX_albedo.jpg, PREFIX_normal.jpg)

dorian: pale chips on the coat (a vertex normal that points away from a surface that is smooth all round it) and the
        "peg" at his collar (gold piping also painted on the BACK of the lapel tips: seen from behind, a loose stick).
ansel:  black corners of the front robe panel, and skin-coloured flecks on the gold hem over the hips.
ysolde: scratches on the crown when she bows (noise in the relief map) and white pixels in the hair paint.
"""
import sys, shutil, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as gf
import glb_io as G

who, src, dst = sys.argv[1:4]
h = G.Hero(src + ".glb"); V, F, N, U = h.V.astype(float), h.F, h.N.astype(float), h.UV.astype(float)
A = np.asarray(Image.open(src + "_albedo.jpg").convert("RGB")).astype(float); H, W = A.shape[:2]
nm = np.asarray(Image.open(src + "_normal.jpg").convert("RGB")).astype(float); hn, wn = nm.shape[:2]
C = V[F].mean(1); g = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); gu = g / (np.linalg.norm(g, axis=1)[:, None] + 1e-12)
dom = np.array([h.jnames[k] for k in h.J[np.arange(len(V)), h.W.argmax(1)]])


def cover(faces, w, hh, grow=.6):
    """texels under these faces (grow: texels of slack round each one)"""
    m = np.zeros((hh, w), bool)
    for f in faces:
        t = U[F[f]] * [w, hh]; lo = np.floor(t.min(0) - 1).astype(int).clip(0); hi = np.ceil(t.max(0) + 1).astype(int)
        x, y = np.meshgrid(np.arange(lo[0], min(hi[0], w)) + .5, np.arange(lo[1], min(hi[1], hh)) + .5)
        if not x.size: continue
        s = np.sign((t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[1, 1] - t[0, 1]) * (t[2, 0] - t[0, 0])) or 1; ok = np.ones(x.shape, bool)
        for k in range(3):
            a, b = t[k], t[(k + 1) % 3]; e = b - a; ok &= s * (e[0] * (y - a[1]) - e[1] * (x - a[0])) / (np.hypot(*e) + 1e-9) > -grow
        m[lo[1]:lo[1] + ok.shape[0], lo[0]:lo[0] + ok.shape[1]] |= ok
    return m


def fill(bad, good, sig=(2, 5, 12, 40)):
    """bad texels take the colour of the nearest good ones"""
    out, left = A.copy(), bad.copy()
    for s in sig:
        w = gf(good.astype(float), s); c = np.stack([gf(A[..., k] * good, s) for k in range(3)], -1) / np.maximum(w, 1e-9)[..., None]
        ok = left & (w > .02); out[ok] = c[ok]; left &= ~ok
    print("  painted", int((bad & ~left).sum()), "texels, left", int(left.sum())); return out


R, Gr, B = A[..., 0], A[..., 1], A[..., 2]; keepN = True
if who == "dorian":
    w = G.weld(V); S = np.zeros((w.max() + 1, 3))
    for k in range(3): np.add.at(S, w[F[:, k]], g)
    S /= np.linalg.norm(S, axis=1)[:, None] + 1e-12; flat = np.ones(len(S))
    ar = np.linalg.norm(g, axis=1); top = np.zeros(len(S))              # tiny folded faces do not count as a crease
    for k in range(3): np.maximum.at(top, w[F[:, k]], ar)
    for k in range(3): q = ar > .15 * top[w[F[:, k]]]; np.minimum.at(flat, w[F[q, k]], (gu[q] * S[w[F[q, k]]]).sum(1))
    bad = (flat[w] > .55) & ((S[w] * N).sum(1) < .82) & (V[:, 1] < 1.56) & (V[:, 1] > .6) & ~np.array([("hand" in d or "_0" in d and "finger" in d or "weapon" in d) for d in dom])
    N[bad] = S[w][bad]; print("  normals", int(bad.sum()))
    lap = (abs(C[:, 0]) > .08) & (abs(C[:, 0]) < .23) & (C[:, 1] > 1.38) & (C[:, 1] < 1.505) & (C[:, 2] > .13)
    back = np.nonzero(lap & (gu[:, 2] < .05))[0]; front = np.nonzero(lap & (gu[:, 2] >= .05))[0]
    m = cover(back, W, H) & ~cover(front, W, H, 0); tan = m & (R > B * .95); print("  lapel back faces", len(back))
    A[tan] = np.array([42, 50, 66.]) * (.9 + .2 * np.random.default_rng(1).random((int(tan.sum()), 1)))
elif who == "ansel":
    limb = np.array([any(s in d for s in ("hand", "arm", "thumb", "index", "middle", "ring", "pinky", "foot", "ball")) for d in dom])[F].any(1)
    pan = np.nonzero((abs(C[:, 0]) < .1) & (C[:, 1] > .64) & (C[:, 1] < .84) & (C[:, 2] > .17) & (gu[:, 2] > .5) & ~limb)[0]
    m = cover(pan, W, H); gold = (R > 90) & (Gr > R * .52); red = (R > 62) & (Gr < R * .45)
    A = fill(m & ~gold & ~red, m & red); R, Gr, B = A[..., 0], A[..., 1], A[..., 2]
    rim = np.nonzero((abs(C[:, 0]) > .14) & (C[:, 1] > .66) & (C[:, 1] < 1.0) & ~limb)[0]
    m = cover(rim, W, H); skin = (R > 88) & (B > R * .44) & (Gr > R * .5); gold = (R > 80) & (Gr > R * .5) & (B < R * .42)
    A = fill(m & gf(skin.astype(float), .8).__gt__(.25) & ~gold, gold, (3, 8, 20)); R, Gr, B = A[..., 0], A[..., 1], A[..., 2]
    edge = np.nonzero((C[:, 0] > .148) & (C[:, 0] < .172) & (C[:, 1] > .80) & (C[:, 1] < .87) & (C[:, 2] > .14) & (C[:, 2] < .175) & ~limb)[0]
    rest = np.setdiff1d(np.arange(len(F)), edge); m = cover(edge, W, H) & ~cover(rest, W, H, 0); gold = (R > 85) & (Gr > R * .52) & (B < R * .45); A = fill(m & ~gold & ~((R > 62) & (Gr < R * .45)), gold, (2, 5, 12)); R, Gr, B = A[..., 0], A[..., 1], A[..., 2]
    thigh = np.array(["thigh" in d for d in dom])[F].all(1)
    q = np.array([A[cover([f], W, H, .2)].mean(0) if t and c[2] > .095 else [0, 0, 0] for f, (t, c) in enumerate(zip(thigh, C))])   # face colour
    leg = np.nonzero(thigh & ~((q[:, 1] > q[:, 0] * .5) & (q[:, 0] > 80) & (q[:, 2] < q[:, 0] * .48)) & (C[:, 2] < .135) & (abs(C[:, 0]) > .12) & (abs(C[:, 0]) < .195) & (C[:, 1] > .62) & (C[:, 1] < .79) & (C[:, 2] > .095))[0]
    m = cover(leg, W, H) & ~cover(np.setdiff1d(np.arange(len(F)), leg), W, H, 0) & (R > 34); A[m] = (np.array([36, 14, 15.]) * (.85 + .3 * A.mean(-1)[..., None] / 60).clip(.8, 1.15))[m]; print("  leg", int(m.sum()))
elif who == "ysolde":
    U_ = (U[F].mean(1) * [W, H]).astype(int).clip(0, [W - 1, H - 1]); c = A[U_[:, 1], U_[:, 0]]
    hair = (V[F][..., 1].min(1) > 1.70) & (c[:, 0] < 105) & (c[:, 1] > c[:, 2] * 1.08) & (c[:, 0] > c[:, 1] * 1.2) & (U_[:, 0] < W * .67)
    f = np.nonzero(hair)[0]; other = np.nonzero(~hair)[0]; print("  hair faces", len(f))
    m = cover(f, W, H, 0) & ~cover(other, W, H, 0); lum = A.mean(-1); wm = gf(m.astype(float), 5); base = gf(lum * m, 5) / np.maximum(wm, 1e-6); hot = m & (abs(lum - base) > 8); hot = m & (gf(hot.astype(float), .8) > .2)
    A = fill(hot, m & ~hot, (1.5, 3, 8))
    mn = cover(f, wn, hn, .3) & ~cover(other, wn, hn, 0); soft = np.stack([gf(nm[..., k], 3) for k in range(3)], -1)
    d = nm - soft; nm[mn] = (np.array([128, 128, 255.]) + .5 * (soft - [128, 128, 255]) + .15 * d)[mn]; keepN = False
j, b = G.load(src + ".glb"); b = bytearray(b)
if who == "dorian": G.write_acc(b, j, max((p for m_ in j["meshes"] for p in m_["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])["attributes"]["NORMAL"], N)
G.save(dst + ".glb", j, b)
Image.fromarray(A.clip(0, 255).round().astype(np.uint8)).save(dst + "_albedo.jpg", quality=82, comment=b"sb-tex-v1")
if keepN: shutil.copy(src + "_normal.jpg", dst + "_normal.jpg")
else: Image.fromarray(nm.clip(0, 255).round().astype(np.uint8)).save(dst + "_normal.jpg", quality=88, comment=b"sb-tex-v1")
