"""Turn the straight arms of a T-pose concept down to an A-pose, in the picture (hero pipeline P0, regen worker A, 2026-12-11).

Image models overshoot "arms at 45 degrees" to a T-pose or leave them by the ribs, and each try costs money. The arm is cut
off beyond the shoulder plate, turned about the shoulder joint and laid back UNDER the body, so the plate covers the cut.

    py pose_arms_2d.py IN.png OUT.png DEGREES --cut X --pivot X,Y --ribs X --under Y --mid X
      --cut    x of the cut on the LEFT side of the picture (the right side is mirrored about the body's middle)
      --pivot  the shoulder joint; --under  below this y, the strip between the cut and --ribs is arm, not body
      --ribs   x where the ribs start;  --mid  the body's middle line
"""
import sys, numpy as np
from PIL import Image, ImageFilter
a = sys.argv[1:]; opt = lambda k: a[a.index(k) + 1]
im = Image.open(a[0]).convert("RGB"); W, H = im.size; A = np.asarray(im).astype(np.float32); deg = float(a[2])
cut, ribs, under = float(opt("--cut")), float(opt("--ribs")), float(opt("--under")); px, py = map(float, opt("--pivot").split(","))
bg = np.median(np.r_[A[:30].reshape(-1, 3), A[-30:].reshape(-1, 3)], 0); fg = np.abs(A - bg).sum(-1) > 45
fg = np.asarray(Image.fromarray((fg * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(5))) > 127
mid = float(opt("--mid")); yy, xx = np.mgrid[0:H, 0:W]
S = 3; out = Image.new("RGB", (W * S, H * S), tuple(int(v) for v in bg)); body = fg.copy()
big = im.resize((W * S, H * S), Image.LANCZOS)
def mask(m): return Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)).resize((W * S, H * S), Image.BICUBIC)
for side in (1, -1):
    d = (xx - mid) * side * -1; dc, dr = mid - cut, mid - ribs        # distance from the middle, this side positive
    level = yy < H * .40
    arm = fg & level & (d > dr) & ((d > dc) | (yy > py - 34) & (yy < py + 46))   # the arm runs on under the plate to its joint
    body &= ~(fg & level & ((d > dc) | (d > dr) & (yy > under) & (yy < under + 46)))
    pv = (mid - side * (mid - px), py)
    kw = dict(resample=Image.BICUBIC, center=(pv[0] * S, pv[1] * S))
    ang = deg * side
    arm &= ~((yy < py - 26) & (d < dc + 14))   # no corner of the cut above the shoulder plate
    layer, m = big.rotate(ang, **kw), mask(arm).rotate(ang, **kw)
    out.paste(layer, (0, 0), m)
out.paste(big, (0, 0), mask(body)); out.resize((W, H), Image.LANCZOS).save(a[1]); print("[pose2d]", a[1], "middle", round(mid, 1))
