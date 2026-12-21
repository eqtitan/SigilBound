"""Ysabeau's chest strap, as on her card: a brown leather band from her right shoulder across the chest to her left hip, with a
brass buckle at the shoulder line, painted texel by texel onto the torso where the texel's 3D point lies within the band (so the
band has straight edges whatever the faces are). The first card pass only repainted the small shard piece; at battle and hero-page
distance it did not read (fresh review of build 50234064296).
    python ysabeau_strap.py SRC_HD.glb SRC_albedo.jpg DST_albedo.jpg"""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

src, alb_in, alb_out = sys.argv[1:4]
h = G.Hero(src); V, F, UV = h.V, h.F, h.UV
names = h.jnames
dom = np.array([names[h.J[i][np.argmax(h.W[i])]] for i in range(len(V))])
sbw = np.array([sum(h.W[i][k] for k in range(4) if names[h.J[i][k]].startswith('sb_')) for i in range(len(V))])
lab = G.components(F, G.weld(V))                      # face labels
wing = np.zeros(lab.max() + 1, bool)
for f in np.where((sbw[F] > 0.01).any(1))[0]: wing[lab[f]] = True
TORSO = ['pelvis', 'spine_01', 'spine_02', 'spine_03', 'clavicle_r', 'clavicle_l']
cand = np.where(np.isin(dom[F], TORSO).all(1) & ~wing[lab])[0]

P0, P1 = np.array([-0.125, 1.43]), np.array([0.135, 1.00])   # her right shoulder -> her left hip (x, y), front and back alike
HALF, EDGE, STITCH = 0.027, 0.0045, 0.0025                  # half width, light stitched edge, its inner dark line
# round 3 (build 50241177858): at battle size the old mid-brown band (70,45,30) vanished into the olive vest; now a near-black
# band with light tan stitched edges, so it reads as a strap at 1x; the buckle sits at the shoulder line as on the card
BUCKLE_Y, BW, BH, FR = 1.395, 0.030, 0.026, 0.011          # buckle centre height, half width/height (along/across), frame
LEATHER, LEATHER_EDGE, STITCH_C = np.array([34, 21, 13]), np.array([150, 112, 66]), np.array([20, 13, 8])
BRASS, BRASS_DARK = np.array([205, 162, 78]), np.array([110, 82, 38])
d = (P1 - P0) / np.linalg.norm(P1 - P0); nrm2 = np.array([-d[1], d[0]])
tb = (BUCKLE_Y - P0[1]) / d[1]; BC = P0 + d * tb

img = np.array(Image.open(alb_in).convert('RGB')).astype(np.float32); H, W, _ = img.shape
# the image-to-3D strap piece on her LEFT upper chest (ysabeau_card.py painted it leather) crossed the card's strap as an X:
# back to the tunic's olive, so one strap reads, as on the card
def texels(faces):
    m = np.zeros((H, W), bool)
    from PIL import ImageDraw
    k = Image.new("L", (W, H), 0); d_ = ImageDraw.Draw(k)
    for f in faces: d_.polygon([tuple(p) for p in UV[f] * [W, H]], fill=255)
    return np.array(k) > 0
sel0 = (V[:, 0] > 0.07) & (V[:, 0] < 0.14) & (V[:, 1] > 1.29) & (V[:, 1] < 1.38) & (V[:, 2] > 0.10)
vlab = np.zeros(len(V), int); vlab[F.ravel()] = np.repeat(lab, 3)
old = [c for c in np.unique(vlab[sel0]) if (lab == c).sum() < 600]
oldm = texels(F[np.isin(lab, old)])
C3 = V[F].mean(1); tun = texels(F[np.isin(dom[F], TORSO).all(1) & ~wing[lab] & ~np.isin(lab, old) & (C3[:, 1] > 1.36) & (C3[:, 1] < 1.5) & (C3[:, 2] > 0.05)])
olive = np.median(img[tun & ~oldm & (img.sum(2) > 120)], axis=0)
if oldm.any():   # gone once ysabeau_trim.py has deleted the old sash
    lum = img[oldm].mean(1); img[oldm] = olive[None] * np.clip(0.85 + 0.25 * lum / max(lum.mean(), 1), 0.7, 1.15)[:, None]
print(f"[strap] old piece {len(old)} components, {oldm.sum()} texels -> olive {olive.round()}")
painted = 0
for f in cand:
    tri = F[f]; uv = UV[tri] * [W, H]; p3 = V[tri]
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); q = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], 1)
    a, b, c = uv; m = np.array([[b[0] - a[0], c[0] - a[0]], [b[1] - a[1], c[1] - a[1]]])
    if abs(np.linalg.det(m)) < 1e-9: continue
    st = np.linalg.solve(m, (q - a).T).T; w = np.stack([1 - st.sum(1), st[:, 0], st[:, 1]], 1)
    ok = (w >= -0.15).all(1)   # a texel past the edge too: the 3D band test still decides, and no gaps between faces; q, w = q[ok], w[ok]
    if not len(q): continue
    pt = w @ p3; xy = pt[:, :2] - P0
    along, across = xy @ d, np.abs(xy @ nrm2)
    front = pt[:, 2] > 0.0
    rel = pt[:, :2] - BC; ba, bc = np.abs(rel @ d), np.abs(rel @ nrm2)
    buckle = front & (ba <= BH) & (bc <= BW)
    band = (across <= HALF) & (along >= -0.02) & (along <= np.linalg.norm(P1 - P0) + 0.02)
    col = np.where((across > HALF - EDGE)[:, None], LEATHER_EDGE, LEATHER).astype(np.float32)
    col[(across > HALF - EDGE - STITCH) & (across <= HALF - EDGE)] = STITCH_C
    frame = buckle & ((ba > BH - FR) | (bc > BW - FR))
    col[buckle] = LEATHER_EDGE; col[frame] = BRASS
    col[buckle & ((np.abs(ba - (BH - FR)) < 0.0025) | (np.abs(bc - (BW - FR)) < 0.0025))] = BRASS_DARK
    sel = band | buckle
    if not sel.any(): continue
    px = np.clip(q[sel].astype(int), 0, [W - 1, H - 1])
    grain = 1.0 + 0.06 * np.sin(px[:, 0] * 0.9) * np.cos(px[:, 1] * 1.3)
    img[px[:, 1], px[:, 0]] = np.clip(col[sel] * grain[:, None], 0, 255); painted += sel.sum()
Image.fromarray(img.astype(np.uint8)).save(alb_out, quality=95)
print(f"[strap] {len(cand)} torso faces, {painted} texels painted (band {2 * HALF * 100:.1f} cm, buckle {2 * BH * 100:.0f}x{2 * BW * 100:.0f} cm)")
