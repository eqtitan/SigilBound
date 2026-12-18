"""Mark a kit hero's real gold trim as metal in SB_Hero_<id>_HD_mat.png (R metal, G smoothness), and keep yellow cloth
matte (Aurelia, 2026-12-05: under 1% of her was metal, so the shader's gold guess shone her yellow cape; a hero listed in
Resources/GoldMapped.txt gets no guess, so this map is her only source of shine).

Per mesh piece (welded island), using the albedo:
  - CLOTH pieces stay matte: a large piece whose median colour is a light, saturated yellow (a cape or tabard), and the
    hair layer (extras hairCap) and pieces coloured like it;
  - in every other piece, texels of gold/bronze hue (36-58 degrees) with saturation > --smin and value > --vmin are
    metal: bright gold (value > 0.55) smooth, darker bronze less so;
  - pieces given with --metal-piece (by their dominant bone and median hue, e.g. the helmet) are metal throughout.
What the existing map already marks (props: blade, shield rim) is kept.

    python gold_trim_map.py HEROES_HD_DIR HERO [--smin 0.42] [--vmin 0.30] [--cloth-area 0.4] [--metal-piece BONE:H0-H1[:MAXTRIS] ...] [--viz OUT.png]
      --cloth-area  share of the largest yellow piece's area a yellow piece needs to count as cloth (default 0.4)
      --viz         write the albedo with metal texels tinted magenta, to look at on the model
"""
import sys, os, argparse, colorsys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("dir"); ap.add_argument("hero")
ap.add_argument("--smin", type=float, default=0.42); ap.add_argument("--vmin", type=float, default=0.30)
ap.add_argument("--cloth-area", type=float, default=0.4); ap.add_argument("--metal-piece", nargs="*", default=[]); ap.add_argument("--viz")
a = ap.parse_args()
base = f"{a.dir}/SB_Hero_{a.hero}_HD"; h = G.Hero(base + ".glb"); V, F, uv = h.V, h.F, h.UV % 1.0
j, _ = G.load(base + ".glb")
prim = max((p for m in j["meshes"] for p in m["primitives"]), key=lambda p: j["accessors"][p["attributes"]["POSITION"]]["count"])
ncap = (prim.get("extras") or {}).get("hairCap", 0)
A = np.asarray(Image.open(base + "_albedo.jpg").convert("RGB")).astype(float); AH, AW = A.shape[:2]
matp = base + "_mat.png"
M = np.asarray(Image.open(matp).convert("RGB")).copy() if os.path.exists(matp) else np.zeros((512, 512, 3), np.uint8)
MH, MW = M.shape[:2]
wid = G.weld(V); comp = G.components(F, wid)
dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
area = 0.5 * np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1)
cu = uv[F].mean(1); fcol = A[np.clip((cu[:, 1] * AH).astype(int), 0, AH - 1), np.clip((cu[:, 0] * AW).astype(int), 0, AW - 1)] / 255
hsv = lambda c: np.array(colorsys.rgb_to_hsv(*c))
hair = np.zeros(len(F), bool)
if ncap: hair[len(F) - ncap:] = True
hair_hsv = hsv(np.median(fcol[hair], 0)) if hair.any() else None

pieces = {}
for c in np.unique(comp):
    f = np.nonzero(comp == c)[0]; m = hsv(np.median(fcol[f], 0)); vv = np.unique(F[f]); b, n = np.unique(dom[vv], return_counts=True)
    pieces[c] = dict(f=f, hsv=m, area=area[f].sum(), bone=b[n.argmax()])
yellow = {c: p for c, p in pieces.items() if 36 / 360 <= p["hsv"][0] <= 62 / 360 and p["hsv"][1] > 0.45 and p["hsv"][2] > 0.6}
big = max((p["area"] for p in yellow.values()), default=0)
cloth = {c for c, p in yellow.items() if p["area"] >= a.cloth_area * big and p["area"] > 0.02}
if hair_hsv is not None:   # pieces coloured like the hair (the shell above the cap layer) stay matte too
    cloth |= {c for c, p in pieces.items() if abs(p["hsv"][0] - hair_hsv[0]) < 0.02 and abs(p["hsv"][1] - hair_hsv[1]) < 0.12 and abs(p["hsv"][2] - hair_hsv[2]) < 0.12 and p["bone"] == "Head"}
def want_piece(p):
    for spec in a.metal_piece:
        parts = spec.split(":"); bone, hr = parts[0], parts[1]; h0, h1 = (float(x) / 360 for x in hr.split("-"))
        maxt = int(parts[2]) if len(parts) > 2 else 10 ** 9   # optional: only pieces up to this many triangles (a boss, not a sleeve)
        if p["bone"] == bone and h0 <= p["hsv"][0] <= h1 and len(p["f"]) <= maxt: return True
    return False

# rasterise each kept triangle into the mat map and decide per texel
before = (M[..., 0] > 128).mean(); ax = np.arange(MW) + 0.5
viz = A.copy() if a.viz else None; ncloth = sum(len(pieces[c]["f"]) for c in cloth)
for c, p in pieces.items():
    if c in cloth: continue
    whole = want_piece(p)
    for t in p["f"]:
        if hair[t]: continue
        q = uv[F[t]] * [MW, MH]; x0, y0 = np.floor(q.min(0)).astype(int); x1, y1 = np.ceil(q.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, MW - 1), min(y1, MH - 1)
        if x1 < x0 or y1 < y0: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        pa, pb, pc = q; d = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
        if abs(d) < 1e-9: continue
        w1 = ((xs - pa[0]) * (pc[1] - pa[1]) - (ys - pa[1]) * (pc[0] - pa[0])) / d; w2 = ((pb[0] - pa[0]) * (ys - pa[1]) - (pb[1] - pa[1]) * (xs - pa[0])) / d
        ins = (w1 >= -0.05) & (w2 >= -0.05) & (w1 + w2 <= 1.1)
        if not ins.any(): continue
        tx = (xs[ins] / MW * AW).astype(int).clip(0, AW - 1); ty = (ys[ins] / MH * AH).astype(int).clip(0, AH - 1)
        cc = A[ty, tx] / 255; mx = cc.max(1); mn = cc.min(1); s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
        hh = np.array([colorsys.rgb_to_hsv(*x)[0] for x in cc]) if len(cc) < 64 else np.vectorize(lambda r, g, b: colorsys.rgb_to_hsv(r, g, b)[0])(cc[:, 0], cc[:, 1], cc[:, 2])
        gold = whole | ((hh >= 36 / 360) & (hh <= 58 / 360) & (s > a.smin) & (mx > a.vmin))
        if not gold.any(): continue
        X = (xs[ins][gold]).astype(int); Y = (ys[ins][gold]).astype(int)
        M[Y, X, 0] = np.maximum(M[Y, X, 0], 210); M[Y, X, 1] = np.maximum(M[Y, X, 1], np.where(mx[gold] > 0.55, 215, 170).astype(np.uint8))
        if viz is not None: viz[ty[gold], tx[gold]] = [255, 0, 255]
Image.fromarray(M).save(matp)
if viz is not None: Image.fromarray(viz.astype(np.uint8)).save(a.viz)
print(f"{a.hero}: metal {before * 100:.1f}% -> {(M[..., 0] > 128).mean() * 100:.1f}% of the map; cloth kept matte: {len(cloth)} pieces, {ncloth} triangles; "
      f"hair layer {int(hair.sum())} triangles")
