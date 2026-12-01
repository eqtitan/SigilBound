"""Cut-out for pale, translucent parts (fae wings, veils) on a flat background, where cutout.py's flood fill eats them.

    python3 cutout_soft.py IN.png OUT.png [--diff 4] [--close 7] [--hole X,Y ...] [--min-area 400] [--solid 60] [--shadow-below Y]

A pixel is foreground when any channel differs from the flat background colour (median of the border) by more than
--diff; the mask is closed (--close px), its holes are filled (so a wing's pale membrane between the veins becomes a
solid sheet for TRELLIS), and small specks are dropped; --shadow-below Y drops the neutral light-grey halo (soft shadow) below row Y. --hole X,Y re-opens the enclosed background region that
contains (X, Y) inside a solid ring (--solid) - e.g. the inside of a hoop with threads strung across it. Writes OUT and OUT_chk.jpg (magenta).
"""
import argparse
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--diff", type=float, default=4); ap.add_argument("--close", type=int, default=7)
ap.add_argument("--hole", nargs="*", default=[]);
ap.add_argument("--solid", type=float, default=60); ap.add_argument("--shadow-below", type=int)
ap.add_argument("--min-area", type=int, default=400)
a = ap.parse_args()
im = Image.open(a.src).convert("RGB"); rgb = np.asarray(im).astype(float)
border = np.concatenate([rgb[:4].reshape(-1, 3), rgb[-4:].reshape(-1, 3), rgb[:, :4].reshape(-1, 3), rgb[:, -4:].reshape(-1, 3)])
bgc = np.median(border, 0)
fg = np.abs(rgb - bgc).max(-1) > a.diff
r = a.close; yy, xx = np.mgrid[-r:r + 1, -r:r + 1]; disk = xx * xx + yy * yy <= r * r
fg = ndimage.binary_closing(fg, disk, border_value=0)
fg = ndimage.binary_fill_holes(fg)
lab, n = ndimage.label(fg); sizes = ndimage.sum(fg, lab, range(1, n + 1))
fg = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s >= a.min_area])
d = np.abs(rgb - bgc).max(-1)
if a.shadow_below is not None:
    # soft grey shadow/occlusion halo the generator paints beside a gown: neutral (chroma < 8) and light (> 140)
    chroma = rgb.max(-1) - rgb.min(-1); sh = (chroma < 8) & (rgb.max(-1) > 140); sh[:a.shadow_below] = False
    fg &= ~sh; fg = ndimage.binary_opening(fg, np.ones((3, 3)))
    lab, n = ndimage.label(fg); sizes = ndimage.sum(fg, lab, range(1, n + 1))
    fg = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s >= a.min_area])
solid = ndimage.binary_closing(d >= a.solid, np.ones((5, 5)))
inside = ndimage.binary_fill_holes(solid) & ~solid
lab2, _ = ndimage.label(inside)
for h in a.hole:
    x, y = map(int, h.split(","))
    # the region enclosed by a solid ring (the hoop's rim, d >= --solid) around (x, y): its faint threads and tint go
    if lab2[y, x] == 0: print("hole seed is not inside a closed solid ring:", h); continue
    fg &= ~ndimage.binary_dilation(lab2 == lab2[y, x], iterations=1)
alpha = Image.fromarray((fg * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(1))
res = im.convert("RGBA"); res.putalpha(alpha); res.save(a.out)
chk = Image.new("RGBA", im.size, (255, 0, 255, 255)); chk.alpha_composite(res)
chk.convert("RGB").save(a.out.rsplit(".", 1)[0] + "_chk.jpg", quality=88)
print(f"{a.out}: background {1 - fg.mean():.0%} of the image (bg colour {bgc.round().tolist()})")
