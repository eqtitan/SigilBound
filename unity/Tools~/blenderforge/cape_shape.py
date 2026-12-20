"""Reshape a spring sheet cape's rest mesh: softer folds, a curve round the back, a curved hem (Leofric, owner fix-first
list 2026-12-19, L454).

    py -3 cape_shape.py SRC.glb DST.glb [--pleat 0.4] [--wrap 0.06] [--hem 0.06] [--corner 0.0] [--smooth 0.025]

Leofric's built cape carries deep pleats (8-10 cm from crest to trough every ~12 cm, and a 3 cm step at the centre seam).
Their steep sides catch the battle edge light as thin pale lines down the cape (run-back, turntable back view), and at the
hem they read as a zigzag of sharp tips in the hit. The sheet as a whole is flat across, so from behind it hangs as a board
with a ruler-straight bottom edge.

Per cape vertex (cape = more than half weighted to sb_2x_ chains, as cape_legs.mjs counts them), at its rest height:
  - base(x) = a quadratic fitted across that height's row (both layers); fold = z - base, averaged over neighbours within
    --smooth m (so the centre seam's step is smoothed away, and both layers of the two-sided sheet move alike);
  - z = base + --pleat x fold                                 (folds kept, shallower and rounder)
  - z += --wrap x (x / half width)^2 x (place down the cape)  (sides curve forward round him, more towards the hem;
                                                               +z is towards his body: the cape hangs at -z)
  - the hem rises by --hem x (x / half width)^2 (the sides a little shorter than the middle), squeezed over the lower third
    like cape_hem.py, so it curves and nothing above moves; --corner lifts the outer 45% of each side by up to that much
    more (a quadratic from 55% of the half width out), rounding the bottom corners.
Normals of the cape vertices are rebuilt from the new faces (per layer, welded by position). Vertex count, order, UVs,
joints and weights stay, so the chains and every index tool still fit.
"""
import sys, os, argparse, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--pleat", type=float, default=0.4); ap.add_argument("--wrap", type=float, default=0.06)
    ap.add_argument("--hem", type=float, default=0.06); ap.add_argument("--smooth", type=float, default=0.025)
    ap.add_argument("--corner", type=float, default=0.0)
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    cb = np.array([bool(re.match(r"^sb_2\d_", n)) for n in h.jnames])
    sw = sum(h.W[:, k] * cb[h.J[:, k]] for k in range(4)); cv = np.where(sw > 0.5)[0]
    V0 = h.V.copy(); P = V0[cv]
    top, hem = P[:, 1].max(), P[:, 1].min(); H = top - hem
    # base across each height band, and the fold
    base = np.zeros(len(cv)); half = np.zeros(len(cv))
    band = 0.02
    ys = P[:, 1]
    for y0 in np.arange(hem, top + band, band):
        s = np.where(np.abs(ys - y0) <= band)[0]
        if len(s) < 6: continue
        c = np.polyfit(P[s, 0], P[s, 2], 2)
        own = np.where(np.abs(ys - y0) <= band / 2)[0]
        base[own] = np.polyval(c, P[own, 0])
        half[own] = max(abs(P[s, 0].min()), abs(P[s, 0].max()))
    fold = P[:, 2] - base
    # smooth the fold over neighbours in (x, y) (both layers, the seam step)
    from collections import defaultdict
    cell = a.smooth; grid = defaultdict(list)
    for i, (x, y) in enumerate(P[:, :2]): grid[(int(x // cell), int(y // cell))].append(i)
    fs = np.zeros(len(cv))
    for i, (x, y) in enumerate(P[:, :2]):
        gx, gy = int(x // cell), int(y // cell); nb = []
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1): nb += grid.get((gx + dx, gy + dy), [])
        nb = np.array(nb); d = np.hypot(P[nb, 0] - x, P[nb, 1] - y); w = np.exp(-(d / (cell * 0.6)) ** 2)
        fs[i] = (w * fold[nb]).sum() / w.sum()
    down = (top - P[:, 1]) / H                                 # 0 at the collar, 1 at the hem
    u = np.clip(P[:, 0] / np.maximum(half, 1e-3), -1, 1)
    Z = base + a.pleat * fs + (P[:, 2] - base - fs)            # keep each layer's own offset from the smoothed fold
    Z += a.wrap * u ** 2 * down
    # curved hem: lift the sides, squeezed over the lower third
    Y = P[:, 1].copy(); zone = hem + H / 3
    # --corner rounds the two bottom corners on top of that (round 8: a square corner trailed as a pointed tip in the thrust)
    lift = a.hem * u ** 2 + a.corner * np.clip((np.abs(u) - 0.55) / 0.45, 0, 1) ** 2
    low = Y < zone
    Y[low] = zone - (zone - Y[low]) * (zone - hem - lift[low]) / (zone - hem)
    V = V0.copy(); V[cv, 1] = Y; V[cv, 2] = Z
    # rebuild cape normals from the faces, per layer (by the old normal's side), welded by position
    N = h.N.copy(); F = h.F
    isc = np.zeros(len(V), bool); isc[cv] = True
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    acc = np.zeros_like(V)
    for k in range(3): np.add.at(acc, F[:, k], fn)
    side = np.sign(h.N[:, 2]); key = {}
    for i in cv:
        kk = (round(V[i, 0] / 2e-4), round(V[i, 1] / 2e-4), round(V[i, 2] / 2e-4), side[i])
        key.setdefault(kk, []).append(i)
    for grp in key.values():
        s = acc[grp].sum(0); n = np.linalg.norm(s)
        if n > 1e-12: N[grp] = s / n
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["POSITION"], V); G.write_acc(binb, j, at["NORMAL"], N); G.save(a.dst, j, binb)
    flip = (np.einsum("ij,ij->i", N[cv], h.N[cv]) < 0).sum()
    print(f"cape_shape: {len(cv)} cape vertices; fold depth {np.ptp(fold):.3f} -> {np.ptp(a.pleat * fs):.3f} m; "
          f"hem {hem:.3f} m, sides up {a.hem:.3f}; wrap {a.wrap:.3f}; normals flipped vs old {flip} -> {a.dst}")


if __name__ == "__main__":
    main()
