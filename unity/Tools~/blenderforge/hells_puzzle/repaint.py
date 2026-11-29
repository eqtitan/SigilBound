"""Paint our own glyphs over the Gemini input's plates (it drifted to eye-in-triangle and crescent motifs).
    python3 repaint.py GEMINI.png CLEAN.png   (also writes CLEAN_noglyph.png and CLEAN_mask.png)
The plate quads are hand-placed for that one image (Hell's Puzzle input A_i3d_a_1); edit PL for another."""
import sys, numpy as np, cv2
sys.path.insert(0, __file__.rsplit('/', 1)[0]); import glyphs
from PIL import Image, ImageFilter
src, dst = sys.argv[1:3]
im = np.array(Image.open(src).convert('RGB'))
# glyph quads (TL, TR, BR, BL) in pixels, inset inside each bone plate, and the glyph to paint
PL = [
    ((612, 270), (735, 305), (742, 410), (617, 412), 'split_ring'),
    ((172, 470), (246, 452), (250, 615), (178, 632), 'coil'),
    ((345, 495), (492, 483), (495, 645), (355, 652), 'orbit'),
    ((600, 492), (745, 502), (748, 668), (606, 664), 'chain_rings'),
    ((258, 722), (395, 745), (408, 848), (272, 830), 'tri_chain'),
    ((462, 712), (608, 704), (614, 842), (472, 852), 'ember_ladder'),
    ((632, 742), (770, 706), (775, 802), (647, 856), 'twin_chevron'),
    ((814, 456), (860, 440), (862, 620), (816, 632), 'dot_kite'),
]
lum = cv2.cvtColor(im, cv2.COLOR_RGB2GRAY)
mask = np.zeros(lum.shape, np.uint8)
for *q, g in PL:
    poly = np.array(q, np.int32); c = poly.mean(0)
    big = ((poly - c) * 1.15 + c).astype(np.int32)
    m = np.zeros_like(mask); cv2.fillPoly(m, [big], 255)
    q0 = np.zeros_like(mask); cv2.fillPoly(q0, [poly], 255); lvl = np.percentile(lum[q0 > 0], 70)
    bone = ((lum > lvl * 0.8) & (m > 0)).astype(np.uint8) * 255
    plate = cv2.morphologyEx(bone, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (21, 21)))
    mask |= ((lum < lvl * 0.8) & (plate > 0)).astype(np.uint8) * 255
mask = cv2.dilate(mask, np.ones((5, 5), np.uint8))
clean = cv2.inpaint(im, mask, 9, cv2.INPAINT_TELEA)
Image.fromarray(clean).save(dst.replace(".png", "_noglyph.png"))
out = Image.fromarray(clean).convert("RGBA")
for *q, g in PL:
    gi = glyphs.render(g, 256, width=13, margin=0.06)
    H = cv2.getPerspectiveTransform(np.float32([[0, 0], [256, 0], [256, 256], [0, 256]]), np.float32(q))
    w = cv2.warpPerspective(np.array(gi), H, (im.shape[1], im.shape[0]), flags=cv2.INTER_CUBIC)
    lay = Image.fromarray(w).filter(ImageFilter.GaussianBlur(0.8))
    out.alpha_composite(lay)
out.convert('RGB').save(dst)
Image.fromarray(mask).save(dst.replace('.png', '_mask.png'))
