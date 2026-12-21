"""ysabeau_sailpaint.py SRC.glb [--albedo]     (--albedo: repaint the patch in the albedo only, other maps byte for byte; run on the final body, BEFORE ysabeau_wingbuild.py; replaces ysabeau_sailcalm.py; L367 pass 23)
Paints the wings' canvas new into free space inside her calm rect (Client/HeroModels.CalmEdgeOf, read from the source) in
every map beside SRC, and prints the patch for ysabeau_wingbuild.py: YS_WING="pu0=...,pv0=...,pu1=...,pv1=...".
Why paint: with both faces sharing a sky normal the light no longer shades the sails, so they drew as one flat yellow-cream
tone in sun (real build 50807400699). The patch is ONE half panel, u from a rib (0) to mid-panel (1), v from the root (0)
to the trailing edge (1): warm tan outer cloth, greyer-green inner cloth, a dark stitched seam between them at half length,
soft folds from the root, darker beside the rib (pass 25; the design is at OUTER/INNER below). wingbuild maps every rib column to u 0 and every middle line to u 1, so all
panels, both wings and both faces are alike and mirror about the middle line. Smooth gradients only (no noise: no blotches),
edge colours carried PAD texels past the patch for mipmaps. Normal map flat, AO plain, glow black in the same block.
Free = no body face of SRC maps there (3 texel margin) and it is not the rods' texel block. No vertex is touched here."""
import sys, os, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw, ImageFilter
src = sys.argv[1]; base = os.path.splitext(src)[0]; h = G.Hero(src); R = 1024; PAD = int(os.environ.get('YS_PAD', '8'))   # texels kept clear of body paint and carried past the patch (lower it only if no free block is found)
cs = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Sigilbound', 'Client', 'HeroModels.cs'), encoding='utf8').read()
m = re.search(r'\["ysabeau"\] = new CalmEdge \{ rect = new Vector4\(([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f\)', cs[cs.index('CalmEdgeOf ='):]); rect = [float(x) for x in m.groups()]
names = [h.names[j] for j in h.joints]; rib = np.array([bool(re.match(r'sb_(3[5-8]|7[0-3])_', n)) for n in names])
wingv = (rib[h.J] & (h.W > 0)).any(1); body = h.F[~wingv[h.F].any(1)]
im = Image.new('L', (R, R), 0); d = ImageDraw.Draw(im)
for f in body: d.polygon([(h.UV[i, 0] * R, h.UV[i, 1] * R) for i in f], fill=255, outline=255)
occ = np.asarray(im.filter(ImageFilter.MaxFilter(2 * PAD + 1))) > 0
# the rods' one plain texel block (ysabeau_wingbuild.rod_texel) lies in the rect and is used by wing faces only: keep it
occ = occ.copy()
wuv, wn = np.unique(np.round(h.UV[wingv], 5), axis=0, return_counts=True)   # the rods share one UV; the sails' own old patch is free to paint over
for u, v in wuv[wn >= 100]:
    if rect[0] < u < rect[2] and rect[1] < v < rect[3]: occ[max(0, int(v * R) - 10):int(v * R) + 11, max(0, int(u * R) - 10):int(u * R) + 11] = True
PW, PH = 48, 96; w, hh = PW + 2 * PAD, PH + 2 * PAD
x0, y0, x1, y1 = int(np.ceil(rect[0] * R)) + 2, int(np.ceil(rect[1] * R)) + 2, int(rect[2] * R) - 2, int(rect[3] * R) - 2
# the rect is tested at v and 1 - v: stay inside both
y0, y1 = max(y0, R - int(rect[3] * R) + 2), min(y1, R - int(np.ceil(rect[1] * R)) - 2)
sub = occ[y0:y1, x0:x1].astype(int); ii = np.pad(sub.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
s = ii[hh:, w:] - ii[:-hh, w:] - ii[hh:, :-w] + ii[:-hh, :-w]; ys, xs = np.where(s == 0)
assert len(ys), 'no free %dx%d block inside the calm rect %s' % (w, hh, rect)
k = np.argmax(xs + ys * 0)   # the free block furthest right (beside the old patch)
dx, dy = x0 + xs[k], y0 + ys[k]
# The sails take no cast shadow inside HeroModels.SoftShade2Of's rect: keep the patch where that rect is while it is free there.
m2 = re.search(r'\["ysabeau"\] = \(new Vector4\(([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f\)', cs[cs.index('SoftShade2Of ='):]) if 'SoftShade2Of =' in cs else None
moved = True
if m2:
    r2 = [float(x) for x in m2.groups()]; hx, hy = int(r2[0] * R) + 4 - PAD - x0, int(r2[1] * R) + 4 - PAD - y0
    if 0 <= hy < s.shape[0] and 0 <= hx < s.shape[1] and s[hy, hx] == 0: dx, dy = x0 + hx, y0 + hy; moved = False
row = '(new Vector4(%.4ff, %.4ff, %.4ff, %.4ff), 1f)' % ((dx + PAD - 3.5) / R, (dy + PAD - 3.5) / R, (dx + PAD + PW + 3.5) / R, (dy + PAD + PH + 3.5) / R)
# Colour is picked for the GAME's light, not the offline render (L459). Three builds painted the patch 147,125,90 (50807400699),
# 120,105,84 (50820975778) and 132,123,84 (50835742643); a two-build fit steered the third to flat mustard (hue 42-45, the card
# is 35-37), so the fit is now through all three, per light: saturation about the luminance, then contrast and a gain per channel
# in log linear light (worst error 4 on the hero screen and in the arena, 10 in sun; S/sailfit2.py of pass 25):
FIT = {'hero screen': (1.26, 1.42, (0.726, 0.611, 0.935)), 'sun': (1.12, 1.02, (1.052, 0.934, 0.665)), 'arena': (1.36, 1.16, (0.677, 0.568, 0.732))}
lin = lambda c: ((np.asarray(c, float) / 255 + 0.055) / 1.055) ** 2.4; srgb = lambda l: np.round(255 * (1.055 * np.clip(l, 0, 1) ** (1 / 2.4) - 0.055))
def predict(c, light):
    k, gn, off = FIT[light]; l = lin(c); y = (l * [0.2126, 0.7152, 0.0722]).sum(-1, keepdims=True)
    return srgb(np.exp(np.log(np.clip(y + k * (l - y), 1e-5, None)) * gn + np.array(off)))
# The card's sail: warm tan outer cloth, a thin dark stitched seam across each panel at half its length, greyer, greener and a
# little darker cloth on the body side, soft folds fanning from the root, darker beside the ribs. Smooth only, no noise. The two
# tones meet in a soft change with the seam on it (never a hard diagonal like the old shadow), the same on every panel.
OUTER, INNER = np.array([134.0, 118.0, 88.0]), np.array([117.0, 108.0, 83.0])
g = lambda x, c, sd: np.exp(-((x - c) / sd) ** 2)
def paint(uu, vv, tex):   # uu, vv in 0..1 over the patch; tex = texels of the 1024 layout per pixel of this map
    t = np.clip((vv - 0.42) / 0.16, 0, 1); t = t * t * (3 - 2 * t)
    col = INNER[None, None, :] + (OUTER - INNER)[None, None, :] * (t + 0 * uu)[:, :, None]
    f = 1.0 - 0.22 * np.exp(-uu / 0.16) - 0.10 * np.exp(-vv / 0.14) + 0.045 * g(uu, 0.78, 0.13) - 0.05 * g(uu, 0.45, 0.10) * (0.4 + 0.6 * vv)
    f = f - 0.30 * g(vv, 0.5, 1.3 / 96)                                                      # the seam, about 2.5 texels wide
    f = f - 0.13 * g(vv, 0.5, 4.0 / 96) * g(((uu * 47 + 3) % 8) - 4, 0, 1.0)                 # six stitch marks across it
    return np.clip(col * f[:, :, None], 0, 255).astype(np.uint8)
only_albedo = '--albedo' in sys.argv   # repaint in place: leave the other maps byte for byte
for suf, fill in (('_albedo.jpg', None), ('_normal.jpg', (128, 128, 255)), ('_ao.jpg', (235, 235, 235)), ('_glow.png', (0, 0, 0))):
    p = base + suf
    if fill is not None and only_albedo: continue
    if not os.path.exists(p): print('sailpaint: no', os.path.basename(p)); continue
    t = Image.open(p); mode = t.mode; t = t.convert('RGB'); sc = t.size[0] / R; bw, bh = max(1, int(round(w * sc))), max(1, int(round(hh * sc)))
    uu = np.clip(((np.arange(bw) + 0.5) / sc - 0.5 - PAD) / (PW - 1), 0, 1)[None, :]; vv = np.clip(((np.arange(bh) + 0.5) / sc - 0.5 - PAD) / (PH - 1), 0, 1)[:, None]
    blk = Image.fromarray(paint(uu, vv, 1 / sc)) if fill is None else Image.new('RGB', (bw, bh), fill)
    t.paste(blk, (int(round(dx * sc)), int(round(dy * sc))))
    t = t.convert(mode) if mode != 'RGB' else t
    t.save(p, quality=95, subsampling=0) if suf.endswith('.jpg') else t.save(p)
hue = lambda c: (60 * (c[1] - c[2]) / max(1e-6, c[0] - c[2])) if c[0] >= c[1] >= c[2] else float('nan')
one = lambda pu, pv: paint(np.array([[pu]]), np.array([[pv]]), 1)[0, 0].astype(float)
for nm, (pu, pv) in (('outer cloth', (1.0, 0.80)), ('inner cloth', (1.0, 0.30)), ('outer by rib', (0.05, 0.80)), ('seam', (1.0, 0.5))):
    c = one(pu, pv)
    print('sailpaint: %-12s painted %s' % (nm, c.astype(int)) + ''.join('  %s %s hue %.0f' % (k, predict(c, k).astype(int), hue(predict(c, k))) for k in FIT))
print('sailpaint: patch %dx%d at (%d,%d) in rect %s' % (PW, PH, dx + PAD, dy + PAD, rect))
print('sailpaint: the patch is inside HeroModels.SoftShade2Of, no change there' if not moved else 'sailpaint: THE PATCH MOVED. Set HeroModels.SoftShade2Of["ysabeau"] and the rect in Tests~/SoftShadeTests.cs to ' + row)
print('YS_WING="pu0=%.5f,pv0=%.5f,pu1=%.5f,pv1=%.5f"' % ((dx + PAD + 0.5) / R, (dy + PAD + 0.5) / R, (dx + PAD + PW - 0.5) / R, (dy + PAD + PH - 0.5) / R))
