"""ysabeau_sailpaint.py SRC.glb     (run on the final body, BEFORE ysabeau_wingbuild.py; replaces ysabeau_sailcalm.py; L367 pass 23)
Paints the wings' canvas new into free space inside her calm rect (Client/HeroModels.CalmEdgeOf, read from the source) in
every map beside SRC, and prints the patch for ysabeau_wingbuild.py: YS_WING="pu0=...,pv0=...,pu1=...,pv1=...".
Why paint: with both faces sharing a sky normal the light no longer shades the sails, so they drew as one flat yellow-cream
tone in sun (real build 50807400699). The patch is ONE half panel, u from a rib (0) to mid-panel (1), v from the root (0)
to the trailing edge (1): muted beige-grey canvas, darker beside the rib and toward the root, lighter mid-panel, one faint
light seam along the panel and two across. wingbuild maps every rib column to u 0 and every middle line to u 1, so all
panels, both wings and both faces are alike and mirror about the middle line. Smooth gradients only (no noise: no blotches),
edge colours carried PAD texels past the patch for mipmaps. Normal map flat, AO plain, glow black in the same block.
Free = no body face of SRC maps there (3 texel margin) and it is not the rods' texel block. No vertex is touched here."""
import sys, os, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw, ImageFilter
src = sys.argv[1]; base = os.path.splitext(src)[0]; h = G.Hero(src); R = 1024; PAD = int(os.environ.get('YS_PAD', '8'))   # texels kept clear of body paint and carried past the patch (lower it only if no free block is found)
cs = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Sigilbound', 'Client', 'HeroModels.cs'), encoding='utf8').read()
m = re.search(r'\["ysabeau"\] = \(new Vector4\(([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f\)', cs[cs.index('CalmEdgeOf ='):]); rect = [float(x) for x in m.groups()]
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
uu = np.clip((np.arange(w) - PAD) / (PW - 1), 0, 1)[None, :]; vv = np.clip((np.arange(hh) - PAD) / (PH - 1), 0, 1)[:, None]
# Colour is picked for the GAME's light, not the offline render (L459). Calibration, real build 50807400699: the old patch,
# painted 147,125,90, drew 236,197,126 in the battle sun and on the hero screen and 199,158,96 in the clip arena, a gain in
# linear light of about 2.87, 2.72, 2.05 (sun) and 1.96, 1.67, 1.15 (arena). The card's sail is 150,130,79 (117,109,62 in
# its shade to 172,148,97). The hero screen is darker than the battle sun: the old patch drew about 169,134,88 there (median
# of still 07), so a colour aimed at the card in sun goes muddy on the hero screen. BASE below is aimed at the hero screen:
# mid-panel predicted about 138,115,83 there and 188,161,110 in the battle sun. One build's calibration: confirm in the next.
# Pass 24: two builds now give two points per light (old patch 147,125,90 in 50807400699; mid-panel 122,107,86 in 50820975778):
#   hero screen 164,120,73 and 129,93,73   battle sun 236,197,127 and 203,163,111   clip arena (lit) 202,159,94 and 159,123,86
# A power law per channel through both (blue's slope = the mean of red's and green's: its paint barely moved) says the hero
# screen eats green (power 1.30 red, 1.62 green), which made the sails mauve-brown planks beside the jerkin. Mid-panel
# 122,118,82 is predicted 129,110,66 on the hero screen (near the card's 150,130,79 hue, a step darker), 203,183,111 in the sun
# and 159,145,81 in the arena. Seams fainter (they drew as pinkish lines on the hero screen).
# The shipped shade is a step lighter and a little warmer than that: the hero screen is what the owner sees first, and the sun
# value stays under the old too-yellow 236,197,126 (the script prints the prediction).
BASE = np.array([126.5, 117.0, 80.5])[None, None, :]
g = lambda x, c, sd: np.exp(-((x - c) / sd) ** 2)
f = 1.0 - 0.30 * np.exp(-uu / 0.16) - 0.20 * np.exp(-vv / 0.14) + 0.07 * uu + 0.025 * g(uu, 0.55, 0.05) + 0.02 * (g(vv, 0.42, 0.022) + g(vv, 0.76, 0.022))
rgb = np.clip(BASE * f[:, :, None], 0, 255).astype(np.uint8)
for suf, fill in (('_albedo.jpg', None), ('_normal.jpg', (128, 128, 255)), ('_ao.jpg', (235, 235, 235)), ('_glow.png', (0, 0, 0))):
    p = base + suf
    if not os.path.exists(p): print('sailpaint: no', os.path.basename(p)); continue
    t = Image.open(p); mode = t.mode; t = t.convert('RGB'); sc = t.size[0] / R
    blk = Image.fromarray(rgb) if fill is None else Image.new('RGB', (w, hh), fill)
    blk = blk.resize((max(1, int(round(w * sc))), max(1, int(round(hh * sc)))), Image.BILINEAR); t.paste(blk, (int(round(dx * sc)), int(round(dy * sc))))
    t = t.convert(mode) if mode != 'RGB' else t
    t.save(p, quality=95, subsampling=0) if suf.endswith('.jpg') else t.save(p)
lin = lambda c: np.where(c <= 10.31, c / 3294.6, ((c / 255 + 0.055) / 1.055) ** 2.4); srgb = lambda l: np.round(255 * np.where(l <= 0.0031308, l * 12.92, 1.055 * np.clip(l, 0, 1) ** (1 / 2.4) - 0.055))
for nm, (pu, pv) in (('mid-panel', (1.0, 0.55)), ('beside a rib', (0.05, 0.55)), ('root', (0.5, 0.03))):
    c = rgb[PAD + int(pv * (PH - 1)), PAD + int(pu * (PW - 1))].astype(float)
    pr = lambda gn, pw: srgb(np.array(gn) * lin(c) ** np.array(pw)).astype(int)   # the two-build fit above: gain x paint ^ power, in linear light
    print('sailpaint: %-12s painted %s  predicted hero screen %s  sun %s  arena %s' % (nm, c.astype(int), pr([1.84, 2.46, 1.99], [1.30, 1.62, 1.46]), pr([2.36, 4.16, 2.13], [0.84, 1.27, 1.05]), pr([2.99, 4.98, 3.34], [1.32, 1.68, 1.50])))
print('sailpaint: patch %dx%d at (%d,%d) in rect %s' % (PW, PH, dx + PAD, dy + PAD, rect))
print('sailpaint: the patch is inside HeroModels.SoftShade2Of, no change there' if not moved else 'sailpaint: THE PATCH MOVED. Set HeroModels.SoftShade2Of["ysabeau"] and the rect in Tests~/SoftShadeTests.cs to ' + row)
print('YS_WING="pu0=%.5f,pv0=%.5f,pu1=%.5f,pv1=%.5f"' % ((dx + PAD + 0.5) / R, (dy + PAD + 0.5) / R, (dx + PAD + PW - 0.5) / R, (dy + PAD + PH - 0.5) / R))
