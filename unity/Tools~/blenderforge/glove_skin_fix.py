"""Paint out skin-coloured specks on a dark glove (Morwenna, rover L2 sheet 2026-12-05: "the back of her raised left hand
shows a black glove speckled with pale skin", in both builds 47545208812 / 47545211796). The glove is one mesh piece
and nothing pokes through it: kit atlases give each triangle its own chart, and some of the glove's charts were painted
from the hand's skin.

For each hand (hand_<s> and its finger bones), the pieces whose median colour is dark (a glove) are taken; inside them,
every triangle whose texels are skin-coloured (warm skin: hue 8-40 deg, saturation 0.18-0.7; or pale skin: saturation
under 0.25; luminance above --lum in both cases) is repainted in
the glove's own median colour, keeping a little of the texel's light/dark variation. Bare hands (a light piece) are
left alone. Only the albedo changes.

    python glove_skin_fix.py HEROES_HD_DIR HERO [--lum 55] [--dark 45] [--cuff 0.06] [--dry]
"""
import sys, os, argparse, colorsys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("dir"); ap.add_argument("hero")
ap.add_argument("--lum", type=float, default=55); ap.add_argument("--dark", type=float, default=45); ap.add_argument("--dry", action="store_true"); ap.add_argument("--cuff", type=float, default=0.06)
a = ap.parse_args()
base = f"{a.dir}/SB_Hero_{a.hero}_HD"; h = G.Hero(base + ".glb"); V, F, uv = h.V, h.F, h.UV % 1.0
img = Image.open(base + "_albedo.jpg"); A = np.asarray(img.convert("RGB")).astype(float).copy(); H, W = A.shape[:2]
dom = np.array(h.jnames)[h.J[np.arange(len(V)), h.W.argmax(1)]]
FING = ("index", "middle", "ring", "pinky", "thumb")
LW = np.array([0.2126, 0.7152, 0.0722])
wid = G.weld(V); comp = G.components(F, wid)

def tri_texels(t):
    q = uv[F[t]] * [W, H]; x0, y0 = np.floor(q.min(0)).astype(int); x1, y1 = np.ceil(q.max(0)).astype(int)
    x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, W - 1), min(y1, H - 1)
    if x1 < x0 or y1 < y0: return None
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    pa, pb, pc = q; d = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
    if abs(d) < 1e-9: return None
    w1 = ((xs - pa[0]) * (pc[1] - pa[1]) - (ys - pa[1]) * (pc[0] - pa[0])) / d; w2 = ((pb[0] - pa[0]) * (ys - pa[1]) - (pb[1] - pa[1]) * (xs - pa[0])) / d
    # padding: kit charts are a few texels wide, and the GPU samples (bilinearly, at every mip) past a tiny chart's edge, so
    # take about 1.5 texels round the triangle (only skin-coloured texels are ever changed)
    pad = 1.5 / max(np.sqrt(abs(d)), 1.0)
    ins = (w1 >= -pad) & (w2 >= -pad) & (w1 + w2 <= 1 + 2 * pad)
    return (ys[ins] - 0.5).astype(int), (xs[ins] - 0.5).astype(int)

def skinlike(c):
    """Warm skin, or pale skin like Morwenna's (light, nearly grey): either is a speck on a dark glove."""
    hh, ss, _ = colorsys.rgb_to_hsv(*(c / 255)); L = c @ LW
    return L > a.lum and ((8 / 360 <= hh <= 40 / 360 and 0.18 <= ss <= 0.7) or ss < 0.25)

total = 0
for s in ("l", "r"):
    hand = np.array([(b == "hand_" + s) or (b.endswith("_" + s) and b.split("_")[0] in FING) for b in dom])
    fh = hand[F].any(1)   # a triangle at the wrist or between fingers counts too
    # and the glove's cuff: forearm faces within --cuff metres of the wrist (the glove runs over the wrist onto the forearm)
    Gm = h.globals_(h.rest); wr = Gm[h.names.index("hand_" + s)][:3, 3]
    fh |= (np.char.startswith(dom.astype(str)[F[:, 0]], "lowerarm_" + s)) & (np.linalg.norm(V[F].mean(1) - wr, axis=1) < a.cuff)
    for c in np.unique(comp[fh]):
        # only the hand's own faces: the same piece can run on up the arm as a pale sleeve (Morwenna), which must stay
        f = np.nonzero(fh & (comp == c))[0]
        cols = []; texs = {}
        for t in f:
            tx = tri_texels(t)
            if tx is None or not len(tx[0]): continue
            texs[t] = tx; cols.append(A[tx].mean(0))
        if not cols: continue
        cols = np.array(cols); med = np.median(cols, 0)
        if med @ LW > a.dark: continue                      # a bare hand or a light glove: leave it
        # per texel: a speck can be part of a triangle's chart, so judge every texel, not the triangle's mean
        n_t = 0; n_x = 0
        for t, (y, x) in texs.items():
            c = A[y, x]; L = c @ LW; mx = c.max(1); mn = c.min(1); ss = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
            hh = np.array([colorsys.rgb_to_hsv(*(q / 255))[0] for q in c])
            sk = (L > a.lum) & (((hh >= 8 / 360) & (hh <= 40 / 360) & (ss >= 0.18) & (ss <= 0.7)) | (ss < 0.25))
            if not sk.any(): continue
            n_t += 1; n_x += int(sk.sum())
            if not a.dry: A[y[sk], x[sk]] = np.clip(med[None, :] * (0.9 + 0.1 * np.clip(L[sk] / 120.0, 0, 1.5))[:, None], 0, 255)
        print(f"  {s}: glove piece of {len(f)} triangles, median {med.astype(int)}: skin-coloured texels in {n_t} triangles ({n_x} texels)")
        total += n_t
if not a.dry and total:
    Image.fromarray((A + 0.5).astype(np.uint8)).save(base + "_albedo.jpg", quality=95)
    # the APK check fails any hero texture that skipped the compression pass (Morwenna proof 47589365354), so run it here
    import subprocess
    subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "compress-textures.py"), a.dir], check=True)
print(f"{a.hero}: {total} skin-coloured glove triangles {'found (dry run)' if a.dry else 'repainted and recompressed'}")
