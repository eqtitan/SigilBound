"""Predict a real-build tour frame for a new albedo (texture-only changes), from that build's own mesh dump.

Why (L329 addendum, 2026-12-12): Obrecht's arm repaint scored 8/10 offline and failed in the real build: a straight-edged
slab on the upper back in every back clip. motion_strip frames the whole clip from far away (the slab was a few pixels)
and lights with one lambert term, while the game adds AO, rim, sheen, lift and metal terms that doubled the slab's
contrast. This tool keeps everything the game did and changes only the paint:

    predicted = albedo_new(uv) * blur(real_frame) / blur(albedo_old(uv))      (linear light, via the dump's UVs)

The game's light is kept as a smoothed field (blurred over LIGHT_BLUR px), the new paint gives the detail.
It does not hold when the mesh changes (hull_fill, re-skins): then a new real build is the check.

Inputs come from a smoke artifact: the SBOBJ dump (obj-<hero>-<view>-<clip>-<frame>.obj, posed mesh + tour camera) and
the shot of the same frame (NNN-clip-<hero>-<view>-<clip>-<frame>.jpg, the centre square of a 1280x720 screen).

    python dump_relight.py DUMP.obj SHOT.jpg ALBEDO_OLD ALBEDO_NEW OUT.jpg [SCALE,TX,TY]

OUT.jpg = [real shot | predicted | changed texels in red]; one line per run: the seam score, i.e. the median luma step
across the boundary of the changed texels on screen, predicted vs real (a new straight edge shows as a high step).
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, binary_erosion

W, H = 1280, 720
LIGHT_BLUR = 6   # px at the 720 px shot


def srgb_to_lin(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0, 1)
    return 255.0 * np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def uv_buffer(obj):
    """Per-pixel UV of the nearest surface, rendered with the dump's own camera (Unity UV space, V up)."""
    V, T, F, cam = [], [], [], None
    for line in open(obj):
        if line.startswith("v "): V.append([float(x) for x in line.split()[1:4]])
        elif line.startswith("vt "): T.append([float(x) for x in line.split()[1:3]])
        elif line.startswith("f "): F.append([[int(i.split("/")[0]) - 1, int(i.split("/")[1]) - 1] for i in line.split()[1:4]])
        elif line.startswith("# cam"): cam = line.split()
    V, T, F = np.array(V), np.array(T), np.array(F)
    c = np.array(cam[3:6], float); fw = np.array(cam[7:10], float); up = np.array(cam[11:14], float)
    fov, asp = float(cam[15]), float(cam[17])
    fw /= np.linalg.norm(fw); rt = np.cross(up, fw); rt /= np.linalg.norm(rt); up = np.cross(fw, rt)
    d = V - c; z = d @ fw; t = np.tan(np.radians(fov) / 2)
    px = ((d @ rt) / (z * t * asp) * 0.5 + 0.5) * W; py = (0.5 - (d @ up) / (z * t) * 0.5) * H
    zb = np.full((H, W), np.inf); uvb = np.full((H, W, 2), np.nan)
    for f in F:
        vi, ti = f[:, 0], f[:, 1]; xs, ys, zs = px[vi], py[vi], z[vi]
        if (zs <= 0).any(): continue
        x0, x1 = int(max(0, np.floor(xs.min()))), int(min(W - 1, np.ceil(xs.max())))
        y0, y1 = int(max(0, np.floor(ys.min()))), int(min(H - 1, np.ceil(ys.max())))
        if x0 > x1 or y0 > y1: continue
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-12: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        a = ((ys[1] - ys[2]) * (gx - xs[2]) + (xs[2] - xs[1]) * (gy - ys[2])) / den
        b = ((ys[2] - ys[0]) * (gx - xs[2]) + (xs[0] - xs[2]) * (gy - ys[2])) / den
        g = 1 - a - b; m = (a >= 0) & (b >= 0) & (g >= 0)
        if not m.any(): continue
        iz = a / zs[0] + b / zs[1] + g / zs[2]
        yy, xx, zm = gy[m].astype(int), gx[m].astype(int), 1 / iz[m]
        ok = zm < zb[yy, xx]
        if not ok.any(): continue
        yy, xx = yy[ok], xx[ok]; aa, bb, gg, izm = a[m][ok], b[m][ok], g[m][ok], iz[m][ok]
        uv = (np.outer(aa / zs[0], T[ti[0]]) + np.outer(bb / zs[1], T[ti[1]]) + np.outer(gg / zs[2], T[ti[2]])) / izm[:, None]
        uvb[yy, xx] = np.mod(uv, 1); zb[yy, xx] = zm[ok]
    return uvb


def sample(img, uvb):
    h, w = img.shape[:2]; ok = ~np.isnan(uvb[..., 0])
    out = np.zeros(uvb.shape[:2] + (img.shape[2],))
    tx = np.clip((uvb[ok, 0] * w).astype(int), 0, w - 1); ty = np.clip(((1 - uvb[ok, 1]) * h).astype(int), 0, h - 1)
    out[ok] = img[ty, tx]
    return out, ok


def register(unlit, shot_l):
    """The dump's header camera does not land on the shot (build 48929: the mesh came out 1.47x smaller and offset), so
    fit shot = s * screen + (tx, ty) by edge correlation between the unlit dump render and the shot."""
    from scipy.ndimage import sobel, map_coordinates, gaussian_filter
    g = lambda a: gaussian_filter(np.hypot(sobel(a, 0), sobel(a, 1)), 2)
    gu, gr = g(unlit), g(shot_l)[::3, ::3]; gr = gr - gr.mean()
    yy, xx = np.mgrid[0:H:3, 0:H:3].astype(float)
    def score(sc, tx, ty):
        w = map_coordinates(gu, [(yy - ty) / sc, (xx - tx) / sc + (W - H) // 2], order=1, cval=0); w = w - w.mean()
        return (w * gr).sum() / np.sqrt((w * w).sum() * (gr * gr).sum() + 1e-9)
    best = (-1, 1.0, 0, 0)
    for sc in np.arange(0.8, 1.8, 0.025):
        for tx in range(-450, 250, 10):
            for ty in range(-450, 250, 10):
                c = score(sc, tx, ty)
                if c > best[0]: best = (c, sc, tx, ty)
    c0, s0, x0, y0 = best
    for sc in np.arange(s0 - 0.03, s0 + 0.031, 0.005):
        for tx in range(x0 - 10, x0 + 11, 2):
            for ty in range(y0 - 10, y0 + 11, 2):
                c = score(sc, tx, ty)
                if c > best[0]: best = (c, sc, tx, ty)
    return best


def main():
    obj, shot, a_old, a_new, out = sys.argv[1:6]
    real = np.asarray(Image.open(shot).convert("RGB")).astype(float)
    side = real.shape[0]
    A0 = np.asarray(Image.open(a_old).convert("RGB")).astype(float)
    full = uv_buffer(obj)
    un, okf = sample(A0, full)
    if len(sys.argv) > 6:   # a fit from an earlier run of the same tour camera (the search takes minutes)
        sc, tx, ty = (float(x) for x in sys.argv[6].split(",")); corr = float("nan")
    else:
        corr, sc, tx, ty = register(un @ np.array([0.2126, 0.7152, 0.0722]), real @ np.array([0.2126, 0.7152, 0.0722]))
    print(f"registered: edge corr {corr:.2f} scale {sc:.3f} offset {tx},{ty} (below 0.5: do not trust the result)")
    yy, xx = np.mgrid[0:side, 0:side]
    uvb = full[np.clip(((yy - ty) / sc).astype(int), 0, H - 1), np.clip(((xx - tx) / sc + (W - H) // 2).astype(int), 0, W - 1)]
    A1 = np.asarray(Image.open(a_new).convert("RGB").resize((A0.shape[1], A0.shape[0]))).astype(float)
    s0, ok = sample(srgb_to_lin(A0), uvb); s1, _ = sample(srgb_to_lin(A1), uvb)
    # the game's light, smoothed: blur(real) / blur(old albedo) over the body (normalised convolution). A per-pixel ratio
    # divides by near-black where the old paint was dark (Obrecht's old bands) and sprays noise; the smoothed field keeps
    # the broad light (key, rim, AO, sheen) and the new paint supplies the detail.
    from scipy.ndimage import gaussian_filter
    m = ok.astype(float)[..., None]; sig = (LIGHT_BLUR, LIGHT_BLUR, 0)
    light = gaussian_filter(srgb_to_lin(real) * m, sig) / np.maximum(gaussian_filter(s0 * m, sig), 1e-4)
    pred = real.copy(); pl = lin_to_srgb(s1 * np.clip(light, 0, 4)); pred[ok] = pl[ok]
    chg, _ = sample((np.abs(A1 - A0).sum(2, keepdims=True) > 40).astype(float), uvb); chg = (chg[..., 0] > 0.5) & ok
    over = pred.copy(); over[chg] = over[chg] * 0.5 + np.array([255, 0, 0]) * 0.5
    Image.fromarray(np.concatenate([real, pred, over], 1).astype(np.uint8)).save(out, quality=92)
    lum = lambda im: im @ np.array([0.2126, 0.7152, 0.0722])
    if chg.sum() > 50:
        ins = chg & ~binary_erosion(chg, iterations=4); outs = binary_dilation(chg, iterations=4) & ~chg & ok
        for nm, im in (("real", real), ("predicted", pred)):
            L = lum(im); print(f"{nm:9s} changed-edge luma inside {np.median(L[ins]):6.1f} outside {np.median(L[outs]):6.1f} step {abs(np.median(L[ins]) - np.median(L[outs])):5.1f}")
    else:
        print("no changed texels on screen")


if __name__ == "__main__":
    main()
