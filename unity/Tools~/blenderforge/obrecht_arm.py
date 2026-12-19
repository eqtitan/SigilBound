"""Obrecht's left upper arm, re-skinned in fresh stone plates (L333, L336).

    python obrecht_arm.py SRC_HD.glb OUT_DIR

The image-to-3D atlas paints his raised left upper arm as many small chips at different tones and contents, which read as
blocky flat patches in Interact (real build 49147488201). Evening the chip tones (tone_even), mirroring the right arm and
re-painting plates did not clear it. Here those faces stop using the chips: they get one cylinder unwrap round the arm
bone in a new atlas column, painted with fresh stone plates whose colours and spread are measured from his own forearm.
Pale old faces touching the set join it. Positions, weights and every other face are unchanged; the old u are scaled
into the left part of the widened maps.
"""
import sys, os
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

PADW = 256                                   # new albedo column (px)
UPX = 380                                    # px per metre of the arm unwrap (about his body's own density)
X0, X1 = 0.30, 0.71                          # the upper arm along its bone (rest x, T-pose)
XC, YC, ZC = 0.22, 1.58, -0.02               # the shoulder's back side next to the arm (below the cap)
PALE = 18                                    # a touching face this much paler than the set's mean joins it
RINGS = 4
LEVEL = 0.02                                 # seam levelling fall-off (m, gaussian sigma)
CELL = 0.17                                  # stone plate size on the arm (m)
CRACKW = 0.013                               # crack half-width (m)
ELB = 0.07                                   # elbow blend length (m) toward the forearm's tone


def _pnoise(h, w, P, scale, rng):
    """smooth noise, periodic in y with period P px, feature size `scale` px"""
    from scipy.ndimage import zoom
    ny = max(2, int(round(P / scale))); nx = int(np.ceil(w / scale)) + 3
    g = rng.normal(size=(ny, nx)); g = np.vstack([g, g, g, g[:1]])          # periodic rows
    up = zoom(g, (P / ny, scale), order=3)
    yy = np.arange(h) % int(round(P)); return up[np.clip(yy + int(round(P)), 0, up.shape[0] - 1)][:, :w]


def stone(h, w, P, cell, plate, crack, sd, cw, seed=7):
    from scipy.spatial import cKDTree
    rng = np.random.default_rng(seed)
    ny = max(1, int(round(P / cell))); cy = P / ny; nx = int(np.ceil(w / cell)) + 2
    gy, gx = np.mgrid[0:ny, -1:nx]
    sy = (gy + rng.uniform(.2, .8, gy.shape)) * cy; sx = (gx + rng.uniform(.2, .8, gx.shape)) * cell
    tone = rng.normal(size=gy.shape)
    pts = np.c_[np.r_[sx.ravel(), sx.ravel(), sx.ravel()], np.r_[sy.ravel() - P, sy.ravel(), sy.ravel() + P]]
    tn = np.r_[tone.ravel(), tone.ravel(), tone.ravel()]
    yy, xx = np.mgrid[0:h, 0:w].astype(float)
    wx = _pnoise(h, w, P, cell * 0.5, rng) * cell * 0.12; wy = _pnoise(h, w, P, cell * 0.5, rng) * cell * 0.12
    q = np.c_[(xx + wx).ravel(), ((yy + wy) % P).ravel()]
    d, k = cKDTree(pts).query(q, 2); edge = (d[:, 1] - d[:, 0]).reshape(h, w); cid = k[:, 0].reshape(h, w)
    width = cw * (1 + 0.35 * _pnoise(h, w, P, cell * 0.3, rng))
    c = np.clip(1 - edge / np.maximum(width, 0.5), 0, 1) ** 0.7                 # 1 on the crack
    inner = np.clip(edge / (cell * 0.35), 0, 1)                               # 0 at the border, 1 inside
    grain = _pnoise(h, w, P, 2.0, rng) * 0.35 + _pnoise(h, w, P, cell * 0.25, rng) * 0.65
    lum = sd * (0.6 * tn[cid] + 0.5 * grain) - sd * 0.9 * (1 - inner)
    col = plate[None, None, :] + lum[..., None]
    col = col * (1 - c[..., None]) + crack[None, None, :] * c[..., None]
    return np.clip(col, 0, 255)


def main(src, out_dir):
    h = G.Hero(src); j, b = G.load(src); V, N, UV, J, W, F = h.V, h.N, h.UV, h.J, h.W, h.F; jn = h.jnames
    stem = src[:-4]; alb = np.asarray(Image.open(stem + "_albedo.jpg").convert("RGB")).astype(float); H, W0 = alb.shape[:2]; WN = W0 + PADW
    ua = np.linalg.inv(h.IBM[jn.index("upperarm_l")])[:3, 3]
    dom = np.array([jn[J[i][np.argmax(W[i])]] for i in range(len(V))])
    cen = V[F].mean(1); fdom = dom[F]
    arm = (fdom == "upperarm_l").sum(1) >= 2
    cla = (fdom == "clavicle_l").sum(1) >= 2
    sel = (arm & (cen[:, 0] > X0) & (cen[:, 0] < X1)) | (cla & (cen[:, 0] > XC) & (cen[:, 1] < YC) & (cen[:, 2] < ZC))   # + the chipped shoulder back, not the cap
    # pale old chips touching the set (reviewer 2026-12-13: a pale straight-edged patch beside the shoulder cap in Interact
    # back 2-3, Sword_Idle back 0, Death01 back 2) join it: a face of the arm/shoulder that shares a corner with the set
    # and whose paint is PALE above the set's own mean
    g6 = np.linspace(0.05, 0.9, 6); bc = np.array([[p, q, 1 - p - q] for p in g6 for q in g6 if p + q < 0.95])
    fuv = np.einsum("kj,fjc->fkc", bc, UV[F])
    lum = alb[np.clip((fuv[..., 1] * H).astype(int), 0, H - 1), np.clip((fuv[..., 0] * W0).astype(int), 0, W0 - 1)].mean(-1).mean(1)
    key = np.unique(np.round(V / 1e-4).astype(np.int64), axis=0, return_inverse=True)[1].ravel()
    reg = np.isin(fdom, ["upperarm_l", "clavicle_l"]).sum(1) >= 2
    for _ in range(RINGS):
        touch = np.isin(key[F], key[F[sel]].ravel()).any(1)
        add = touch & reg & ~sel & (lum > lum[sel].mean() + PALE)
        if not add.any(): break
        sel = sel | add; print(f"[arm] +{add.sum()} pale faces touching the set")
    print(f"[arm] {sel.sum()} upper-arm faces re-skinned")


    # unwrap: along the bone -> column x, round the bone -> column y (seam under the arm)
    S3 = V[F[sel]].reshape(-1, 3); d = S3 - ua
    th = np.arctan2(d[:, 2], d[:, 1]); r = np.median(np.hypot(d[:, 1], d[:, 2]))
    # the column starts at the selection's own lowest x: shoulder faces with a corner left of XC came out negative and
    # read the old atlas's right edge (lava texels -> orange specks on the shoulder blade, reviewer 2026-12-13)
    XS = S3[:, 0].min(); along = (S3[:, 0] - XS) * UPX; round_ = (th + np.pi) * r * UPX
    # a triangle straddling the seam keeps its corners on one side
    T = round_.reshape(-1, 3); span = T.max(1) - T.min(1); wrap = span > np.pi * r * UPX
    T[wrap] = np.where(T[wrap] < np.pi * r * UPX, T[wrap] + 2 * np.pi * r * UPX, T[wrap]); round_ = T.ravel()
    cw, ch = int(np.ceil(along.max())) + 4, int(np.ceil(round_.max())) + 4
    assert cw <= PADW and ch <= H, (cw, ch)
    print(f"[arm] unwrap {cw}x{ch} px (radius {r * 100:.0f} cm)")
    # the whole column is stone, not just the unwrap: a flat grey fill beside it bled into the elbow seam as pale teeth
    yy, xx = np.mgrid[0:H, 0:PADW]
    # the bake is his own stone made fresh, not a copy of his back: a copied back carried its groove round the arm as a dark
    # ring, its mirrored edges as thin straight cracks, and read darker than the forearm (reviews 2026-12-13). Plates are a
    # periodic Voronoi round the arm (period = the unwrap's circumference, so no seam), cracks follow the cells' borders with
    # a wavy warp, plates darken toward their cracks; plate and crack colours, and the spread, come from his forearm's texels
    fore = (~sel) & ((fdom == "lowerarm_l").sum(1) >= 2)
    fs = np.einsum("kj,fjc->fkc", bc, UV[F[fore]]).reshape(-1, 2)
    ftx = alb[np.clip((fs[:, 1] * H).astype(int), 0, H - 1), np.clip((fs[:, 0] * W0).astype(int), 0, W0 - 1)]
    flum = ftx.mean(1); plate = np.median(ftx[(flum > np.percentile(flum, 30)) & (flum < np.percentile(flum, 80))], 0)
    crack = np.median(ftx[flum < np.percentile(flum, 4)], 0)
    sd = ftx[(flum > np.percentile(flum, 15))].mean(1).std()
    P = 2 * np.pi * r * UPX
    patch = stone(H, PADW, P, CELL * UPX, plate, crack, sd, CRACKW * UPX)
    # the plates' border shading and the cracks pull the mean down: the whole patch takes the forearm's own mean and spread
    # per channel (review: the arm read 15% darker than the forearm in every front view)
    pm = patch.reshape(-1, 3); patch = (patch - pm.mean(0)) / (pm.std(0) + 1e-6) * ftx.std(0) + ftx.mean(0)
    print(f"[arm] patch mean {np.round(pm.mean(0))} -> forearm {np.round(ftx.mean(0))}, spread {np.round(pm.std(0))} -> {np.round(ftx.std(0))}")
    print(f"[arm] stone from his forearm: plate {np.round(plate)}, crack {np.round(crack)}, spread {sd:.1f}; period {P:.0f} px")
    # seam levelling: a border between new and old paint on triangle edges reads as saw-teeth and straight tone edges
    # (reviews 2026-12-13). Each corner of the set that it shares with an old face takes the old faces' tone there; the
    # difference to the (blurred) patch is spread smoothly into the patch and fades out over about LEVEL metres
    from scipy.ndimage import gaussian_filter
    from scipy.spatial import cKDTree
    oldlum = alb[np.clip((fuv[..., 1] * H).astype(int), 0, H - 1), np.clip((fuv[..., 0] * W0).astype(int), 0, W0 - 1)].mean(1)  # per face RGB
    selk = key[F[sel]].ravel(); oth = ~sel; ok_ = key[F[oth]]
    acc = {}
    for fi, ks in zip(np.where(oth)[0], ok_):
        for kk in ks: acc.setdefault(kk, []).append(oldlum[fi])
    bnd = np.array([kk in acc for kk in selk])
    px_ = np.c_[2 + round_, 2 + along][bnd]                      # (row, col) in the column
    blur = np.stack([gaussian_filter(patch[..., c], 6, mode="wrap") for c in range(3)], -1)
    newc = blur[np.clip(px_[:, 0].astype(int), 0, H - 1), np.clip(px_[:, 1].astype(int), 0, PADW - 1)]
    oldc = np.array([np.mean(acc[kk], 0) for kk in selk[bnd]])
    off = oldc - newc
    pts = np.r_[px_, px_ + [P, 0], px_ - [P, 0]]; offs = np.r_[off, off, off]
    sg = LEVEL * UPX; tree = cKDTree(pts); yy2, xx2 = np.mgrid[0:H, 0:PADW]; q = np.c_[yy2.ravel(), xx2.ravel()]
    num = np.zeros((len(q), 3)); den = np.zeros(len(q))
    for i, nb in enumerate(tree.query_ball_point(q, 3 * sg)):
        if not nb: continue
        w = np.exp(-((pts[nb] - q[i]) ** 2).sum(1) / (2 * sg * sg)); num[i] = w @ offs[nb]; den[i] = w.sum()
    field = (num / np.maximum(den, 1.0)[:, None]).reshape(H, PADW, 3)
    patch = patch + field
    print(f"[arm] seam levelling: {bnd.sum()} border corners, mean |offset| {np.abs(off).mean():.1f}")
    patch = np.clip(patch, 0, 255)

    os.makedirs(out_dir, exist_ok=True); ob = os.path.join(out_dir, os.path.basename(stem))
    def widen(name, fill, put=None, keep=False):
        p = stem + "_" + name
        if not os.path.exists(p): return
        im = Image.open(p); mode = im.mode; w0, h0 = im.size; worig = w0
        # the widened width must be a whole multiple of 4 (KTX2 blocks) and keep the old part at exactly W0/WN of it: a
        # 512 px normal map widened to 597 px failed the texture gate, so such a map is first resized to a width that fits
        w1 = w0
        while (w1 * WN) % W0 or (w1 * WN // W0) % 4: w1 += 1
        if w1 != w0: im = im.resize((w1, h0), Image.LANCZOS); w0 = w1
        wn = w0 * WN // W0
        out = Image.new(mode, (wn, h0), fill if mode != "L" else fill[0]); out.paste(im, (0, 0))
        if put is not None:
            k = w0 / W0; pi = Image.fromarray(put.astype(np.uint8)).convert(mode)
            out.paste(pi.resize((max(1, round(PADW * k)), max(1, round(H * k))), Image.LANCZOS), (w0, 0))
        if keep: out = out.resize((worig, h0), Image.LANCZOS)
        return out
    widen("albedo.jpg", (110, 108, 106), patch).save(ob + "_albedo.png")
    widen("normal.jpg", (128, 128, 255)).save(ob + "_normal.png")
    widen("ao.jpg", (255, 255, 255), keep=True).save(ob + "_ao.jpg", quality=95)
    for nm, fill in (("glow.png", (0, 0, 0)), ("mat.png", (0, 0, 0))):
        im = widen(nm, fill)
        if im is not None: im.save(ob + "_" + nm)

    # geometry: the re-skinned faces get their own vertices (new uvs); every old u scales into the left part
    fu = W0 / WN; UV2 = UV.copy(); UV2[:, 0] *= fu
    sf = np.where(sel)[0]; nv = len(V); idx = F[sf].ravel()
    NV = np.c_[(W0 + 2 + along) / WN, (2 + round_) / H]
    assert NV[:, 0].min() >= W0 / WN and NV[:, 0].max() <= 1 and NV[:, 1].min() >= 0 and NV[:, 1].max() <= 1, "new UVs must stay in the new column (L336)"
    V2 = np.r_[V, V[idx]]; N2 = np.r_[N, N[idx]]; UV2 = np.r_[UV2, NV]; J2 = np.r_[J, J[idx]]; W2 = np.r_[W, W[idx]]
    F2 = F.copy(); F2[sf] = (nv + np.arange(len(idx))).reshape(-1, 3)
    used = np.zeros(len(V2), bool); used[F2.ravel()] = True; remap = np.cumsum(used) - 1
    V2, N2, UV2, J2, W2 = V2[used], N2[used], UV2[used], J2[used], W2[used]; F2 = remap[F2]
    nb = G.set_geometry(j, b, V2, N2, UV2, J2, W2, F2); G.save(ob + ".glb", j, nb)
    print(f"[arm] {os.path.basename(ob)}.glb: {len(V2)} vertices, {len(F2)} faces, atlas {WN}x{H}")


if __name__ == "__main__":
    main(*sys.argv[1:3])
