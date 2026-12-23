"""ysabeau_sailcalm.py SRC.glb     (run on the final body, BEFORE ysabeau_wingbuild.py; L367 pass 22)
Copies the wings' painted parchment patch into free space inside her calm rect (Client/HeroModels.CalmEdgeOf, read from
the source so a moved rect is followed) in every map beside SRC (_albedo.jpg, _normal.jpg, _ao.jpg, _glow.png), and prints
the UV offset for ysabeau_wingbuild.py: YS_WING="sdu=...,sdv=...". Inside the rect at keep 0 an edge-on surface takes no
rim, sheen or kick, which the sails need once both faces share a sky-leaning normal (their normal then points away from a
camera in front, and SigilCharacterPainted counts that as an edge: rim over the whole sail). No vertex is touched here.
Free = no body face of SRC maps there (rasterised at 1024 with a 3 texel margin) and it is not the rods' texel block."""
import sys, os, re, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G
from PIL import Image, ImageDraw, ImageFilter
src = sys.argv[1]; base = os.path.splitext(src)[0]; h = G.Hero(src); R = 1024; PAD = 3
cs = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Sigilbound', 'Client', 'HeroModels.cs'), encoding='utf8').read()
m = re.search(r'\["ysabeau"\] = new CalmEdge \{ rect = new Vector4\(([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f, ([0-9.]+)f\)', cs[cs.index('CalmEdgeOf ='):]); rect = [float(x) for x in m.groups()]
SAIL = np.array([[0.4117, 0.5745], [0.4900, 0.4625], [0.4117, 0.4506]]); SAIL = SAIL.mean(0) + 0.7 * (SAIL - SAIL.mean(0))   # as ysabeau_wingbuild.SAIL_UV
names = [h.names[j] for j in h.joints]; rib = np.array([bool(re.match(r'sb_(3[5-8]|7[0-3])_', n)) for n in names])
wingv = (rib[h.J] & (h.W > 0)).any(1); body = h.F[~wingv[h.F].any(1)]
im = Image.new('L', (R, R), 0); d = ImageDraw.Draw(im)
for f in body: d.polygon([(h.UV[i, 0] * R, h.UV[i, 1] * R) for i in f], fill=255, outline=255)
occ = np.asarray(im.filter(ImageFilter.MaxFilter(2 * PAD + 1))) > 0
# the rods' one plain texel block (ysabeau_wingbuild.rod_texel) lies in the rect and is used by wing faces only: keep it
occ = occ.copy()
for u, v in h.UV[wingv]:
    if rect[0] < u < rect[2] and rect[1] < v < rect[3]: occ[max(0, int(v * R) - 10):int(v * R) + 11, max(0, int(u * R) - 10):int(u * R) + 11] = True
s0 = np.floor(SAIL.min(0) * R).astype(int) - PAD; s1 = np.ceil(SAIL.max(0) * R).astype(int) + PAD; w, hh = s1 - s0
assert not occ[s0[1] + PAD:s1[1] - PAD, s0[0] + PAD:s1[0] - PAD].all(), 'the parchment patch is gone from the atlas'
x0, y0, x1, y1 = int(np.ceil(rect[0] * R)) + 2, int(np.ceil(rect[1] * R)) + 2, int(rect[2] * R) - 2, int(rect[3] * R) - 2
# the rect is tested at v and 1 - v: stay inside both
y0, y1 = max(y0, R - int(rect[3] * R) + 2), min(y1, R - int(np.ceil(rect[1] * R)) - 2)
sub = occ[y0:y1, x0:x1].astype(int); ii = np.pad(sub.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
s = ii[hh:, w:] - ii[:-hh, w:] - ii[hh:, :-w] + ii[:-hh, :-w]; ys, xs = np.where(s == 0)
assert len(ys), 'no free %dx%d block inside the calm rect %s' % (w, hh, rect)
k = np.argmax(xs + ys * 0)   # the free block furthest right (beside the old patch)
dx, dy = x0 + xs[k], y0 + ys[k]
for suf in ('_albedo.jpg', '_normal.jpg', '_ao.jpg', '_glow.png'):
    p = base + suf
    if not os.path.exists(p): print('sailcalm: no', os.path.basename(p)); continue
    t = Image.open(p); sc = t.size[0] / R
    box = tuple(int(round(v * sc)) for v in (s0[0], s0[1], s1[0], s1[1])); t.paste(t.crop(box), (int(round(dx * sc)), int(round(dy * sc))))
    t.save(p, quality=95, subsampling=0) if suf.endswith('.jpg') else t.save(p)
print('sailcalm: patch %dx%d from (%d,%d) to (%d,%d) in rect %s' % (w, hh, s0[0], s0[1], dx, dy, rect))
print('YS_WING="sdu=%.5f,sdv=%.5f"' % ((dx - s0[0]) / R, (dy - s0[1]) / R))
