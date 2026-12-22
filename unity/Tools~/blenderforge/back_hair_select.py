"""Select the kit head's long back hair (kit_head.back_hair: a fan of flat strands from under the helm rim to the
shoulders, rigid on Head) in a shipped hero, so models/drop_tris.mjs can remove it (owner rule 2026-12-05 "portraits
are truth": Ulfgar's card shows beard and braids, no hair below the helm at the back; in the game the fan read as one
flat white card standing off the helmet).

A triangle is back hair when all three corners are 100% on Head, its centre is behind the head (z under the head's
median z by --back), below --top (the helm rim) and its albedo texel is hair-coloured: neutral (max-min under --sat)
and lighter than --lum, plus the neutral triangles joined to those (the strands' shaded sides). Beard and braids are in front and stay; helm, wings and neck are darker or coloured and stay.

    python back_hair_select.py HERO.glb OUT.json [--top Y] [--back 0.02] [--lum 95] [--sat 45]"""
import sys, os, json, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--top", type=float, default=1.74); ap.add_argument("--back", type=float, default=0.02)
ap.add_argument("--lum", type=float, default=95); ap.add_argument("--sat", type=float, default=45)
a = ap.parse_args()
h = G.Hero(a.glb); V, F = h.V, h.F
A = np.asarray(Image.open(a.glb.replace(".glb", "_albedo.jpg")).convert("RGB")).astype(float); H, W = A.shape[:2]
hb = h.jnames.index("Head"); wh = np.zeros(len(V))
for k in range(4): wh += np.where(h.J[:, k] == hb, h.W[:, k], 0)
allh = (wh[F] > 0.99).all(1); C = V[F].mean(1); zc = np.median(V[wh > 0.99][:, 2])
cu = (h.UV % 1.0)[F].mean(1); col = A[np.clip((cu[:, 1] * H).astype(int), 0, H - 1), np.clip((cu[:, 0] * W).astype(int), 0, W - 1)]
m = allh & (C[:, 2] < zc - a.back) & (C[:, 1] < a.top) & (col.mean(1) > a.lum) & (col.max(1) - col.min(1) < a.sat)
# the strands are closed tubes: their shaded side faces are darker than --lum. Grow the selection through shared corners
# (positions welded to 0.5 mm) over Head-only triangles behind the head that are still neutral in colour.
key = np.round(V / 0.0005).astype(np.int64); _, wid = np.unique(key, axis=0, return_inverse=True); wid = wid.ravel()
cand = allh & (C[:, 2] < zc - a.back) & (C[:, 1] < a.top + 0.02) & (col.max(1) - col.min(1) < a.sat)
seed = int(m.sum())
while True:
    hit = np.zeros(wid.max() + 1, bool); hit[wid[F[m]].ravel()] = True
    new = cand & ~m & hit[wid[F]].any(1)
    if not new.any(): break
    m |= new
print(f"  grown through shared corners: {seed} -> {int(m.sum())}")
# keep only strand-shaped pieces: long and thin. The hair on the back of the skull under the helm is the same colour and
# joined to nothing else; removing it opened the back of the head (first try, 2026-12-05).
sel = np.nonzero(m)[0]; par = np.arange(wid.max() + 1)
def find(x):
    while par[x] != x: par[x] = par[par[x]]; x = par[x]
    return x
for f in sel:
    r = find(wid[F[f, 0]]); par[find(wid[F[f, 1]])] = r; par[find(wid[F[f, 2]])] = r
cid = np.array([find(wid[F[f, 0]]) for f in sel]); kept = 0
for c in np.unique(cid):
    P = V[F[sel[cid == c]]].reshape(-1, 3); e = P.max(0) - P.min(0)
    if e[1] > 0.12 and max(e[0], e[2]) < 0.07: kept += 1
    else: m[sel[cid == c]] = False; print(f"  not a strand, kept on the model: {int((cid == c).sum())} triangles, size {e.round(3)}")
print(f"  strands: {kept}")
json.dump(np.nonzero(m)[0].tolist(), open(a.out, "w"))
print(f"{os.path.basename(a.glb)}: {int(m.sum())} back-hair triangles of {len(F)} (y {C[m, 1].min():.2f}..{C[m, 1].max():.2f}, z {C[m, 2].min():.2f}..{C[m, 2].max():.2f}, median colour {np.median(col[m], 0).astype(int)})")
rest = allh & (C[:, 2] < zc - a.back) & (C[:, 1] < a.top) & ~m
print(f"  left behind the head under the rim: {int(rest.sum())} triangles, median colour {np.median(col[rest], 0).astype(int) if rest.any() else None}, lum 10/50/90% {np.percentile(col[rest].mean(1), [10, 50, 90]).round(0) if rest.any() else None}")
