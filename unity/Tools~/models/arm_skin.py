"""Bare arms that are half sleeve: paints the dark faces of a hero's skin-tight arm surface in the arm's own skin colour.
Zephyrine (real build 47546367580, 2026-12-05): her arms are pale skin seen from above and dark green cloth from below,
split along a jagged per-triangle line ("white blotches on both upper sleeves"); her portrait has bare arms with bracers.
The mesh is sound and no second layer pokes through: the atlas simply paints half the arm's faces as sleeve.
For each arm (upperarm_*, lowerarm_* dominant faces): the skin faces (bright, low saturation) give the arm's skin colour and
the radius of the bare arm round the bone; every dark face no further from the bone than that radius (+ --slack) is the
false sleeve and its texels take the skin colour, a shade darker underneath. Bracers, guards and gloves stand off the
arm or are not dark, and stay.
    python arm_skin.py HERO [--out ALBEDO.jpg] [--dark 118] [--slack 0.012] [--dry]      (run from unity/Tools~/models)
Writes heroes_hd/SB_Hero_<HERO>_HD_albedo.jpg at its own size (quality 95; run compress-textures.py after)."""
import argparse, os, sys
import numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "blenderforge"))
import glb_io

ap = argparse.ArgumentParser(); ap.add_argument("hero"); ap.add_argument("--out", default="")
ap.add_argument("--dark", type=float, default=118.0); ap.add_argument("--slack", type=float, default=0.012); ap.add_argument("--dry", action="store_true")
a = ap.parse_args()
glb = os.path.join(HERE, "heroes_hd", f"SB_Hero_{a.hero}_HD.glb"); albp = glb[:-4] + "_albedo.jpg"
h = glb_io.Hero(glb); V, F, UV = h.V, h.F, h.UV
im = Image.open(albp).convert("RGB"); alb = np.asarray(im).astype(np.float32); H, W = alb.shape[:2]
LW = np.array([0.2126, 0.7152, 0.0722])
dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
G = h.globals_(h.rest); jp = lambda n: G[h.names.index(n)][:3, 3]
px = alb[np.clip((UV[:, 1] * H).astype(int), 0, H - 1), np.clip((UV[:, 0] * W).astype(int), 0, W - 1)]
lum = px @ LW; sat = (px.max(1) - px.min(1)) / np.maximum(px.max(1), 1)
# mesh pieces (welded by position): bracers, guards and gloves are their own pieces and are never touched
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
key = np.round(V / 1e-4).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel(); n_ = inv.max() + 1
Fw = inv[F]; r_ = np.concatenate([Fw[:, 0], Fw[:, 1], Fw[:, 2]]); c_ = np.concatenate([Fw[:, 1], Fw[:, 2], Fw[:, 0]])
_, lab = connected_components(coo_matrix((np.ones(len(r_)), (r_, c_)), shape=(n_, n_)), directed=False); piece = lab[inv]
mask = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mask); total = 0
mask2 = Image.new("L", (W, H), 0); dr2 = ImageDraw.Draw(mask2)
for s in ("_l", "_r"):
    segs = [(jp("clavicle" + s), jp("upperarm" + s)), (jp("upperarm" + s), jp("lowerarm" + s)), (jp("lowerarm" + s), jp("hand" + s))]
    def radius(p):
        best = 9.0
        for A, B in segs:
            d = B - A; t = np.clip((p - A) @ d / (d @ d), 0, 1); best = min(best, np.linalg.norm(p - (A + t * d)))
        return best
    # the shoulder's faces of the arm piece are weighted mostly to the clavicle (Zephyrine real build 47564160435: a dark patch
    # below the armhole when the arm hung, 68 such faces a side); only the arm's own piece is touched, so the vest stays
    onarm = np.isin(dom, ["upperarm" + s, "lowerarm" + s, "clavicle" + s])
    fa = [f for f in F if onarm[f].all()]
    if not fa: continue
    fa = np.array(fa); fl = lum[fa].mean(1); fs = sat[fa].mean(1); fr = np.array([radius(V[f].mean(0)) for f in fa])
    skin = (fl > 120) & (fs < 0.2)
    if skin.sum() < 20: print(f"[arm] {a.hero}{s}: no bare skin on this arm, skipped"); continue
    col = np.median(px[fa[skin]].reshape(-1, 3), axis=0); rmax = np.percentile(fr[skin], 97) + a.slack
    pc = piece[fa[:, 0]]; own = np.bincount(pc[skin]).argmax()   # the piece the bare skin belongs to: the arm itself
    psize = np.bincount(lab); decal = psize[pc] <= 8   # a flat quad of its own lying on the arm (Zephyrine: a dark rectangle on each upper arm); buckles have 16+ vertices
    bad = ((fr <= rmax) & (fl < a.dark) & (pc == own)) | (decal & (fr <= rmax + 0.015))   # the decal sits just off the surface
    # dark texels inside the arm's pale faces too (Zephyrine: a dark rectangle painted inside otherwise bare faces of each
    # upper arm; its corners sample pale, so the face test misses it). Small pieces on the arm are bracer buckles: never those
    for f in fa[(fr <= rmax) & (pc == own)]:
        pts2 = [(UV[v, 0] * W, UV[v, 1] * H) for v in f]
        dr2.polygon(pts2, fill=255); dr2.line(pts2 + [pts2[0]], fill=255, width=3)   # and the dark gutter texels its edge samples
    for f in fa[bad]:
        pts = [(UV[v, 0] * W, UV[v, 1] * H) for v in f]
        dr.polygon(pts, fill=255, outline=255); dr.line(pts + [pts[0]], fill=255, width=3)   # 1 px past the edges: no dark line left on a triangle's border
    total += int(bad.sum())
    print(f"[arm] {a.hero}{s}: skin {col.round()} on {int(skin.sum())} faces, bare-arm radius {rmax:.3f} m, {int(bad.sum())} dark sleeve faces of {len(fa)} repainted")
m = (np.asarray(mask) > 0) | ((np.asarray(mask2) > 0) & ((alb @ LW) < a.dark))
if total and not a.dry:
    rng = np.random.default_rng(1)
    # the arm's skin colour, a shade darker than the lit top (these faces look down), with the atlas's own fine grain
    out = alb.copy(); out[m] = col * 0.9 * (1 + rng.normal(0, 0.012, (int(m.sum()), 1)))
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(a.out or albp, quality=95)
    print(f"[arm] {a.hero}: {int(m.sum())} texels written to {a.out or albp}")
