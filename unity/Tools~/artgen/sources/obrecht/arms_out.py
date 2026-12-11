"""Obrecht's concept: the arms below the shoulder boulders turned DEG outward in the picture, so light shows between arm and chest up to
the boulder (free; the 3D generator fuses parts that touch). The turned arm lies under the body, so the boulder covers its top.
    python arms_out.py body_concept_1.png body_concept.png [DEG]"""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
im = Image.open(sys.argv[1]).convert("RGB"); deg = float(sys.argv[3]) if len(sys.argv) > 3 else 14; W, H = im.size; S = 3; mid = 433
A = np.asarray(im).astype(float); bg = np.median(A[:30].reshape(-1, 3), 0); fg = np.abs(A - bg).sum(-1) > 40
arm = [(60, 400), (166, 408), (180, 427), (215, 432), (262, 426), (272, 432), (271, 520), (262, 600), (250, 660), (245, 800), (60, 800)]   # left side of the picture
big = im.resize((W * S, H * S), Image.LANCZOS); out = Image.new("RGB", big.size, tuple(int(v) for v in bg)); body = fg.copy()
up = lambda m: Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)).resize((W * S, H * S), Image.BICUBIC)
for s in (1, -1):
    pts = [(x if s > 0 else 2 * mid - x, y) for x, y in arm]; m = Image.new("1", (W, H)); ImageDraw.Draw(m).polygon(pts, fill=1); m = np.asarray(m) & fg; body &= ~m
    # the arm's layer reaches up under the boulder, so no gap opens at the top when it turns
    top = [(x if s > 0 else 2 * mid - x, y) for x, y in [(190, 360), (262, 360), (266, 440), (185, 440)]]; t = Image.new("1", (W, H)); ImageDraw.Draw(t).polygon(top, fill=1)
    kw = dict(resample=Image.BICUBIC, center=((215 if s > 0 else 2 * mid - 215) * S, 395 * S)); out.paste(big.rotate(-deg * s, **kw), (0, 0), up(m | (np.asarray(t) & fg)).rotate(-deg * s, **kw))
out.paste(big, (0, 0), up(body)); out.resize((W, H), Image.LANCZOS).save(sys.argv[2])
# slivers of outline left by the cut: opened away, the largest piece kept, saved with a clear background for the 3D generator
im = Image.open(sys.argv[2]); A = np.asarray(im).astype(float); fg = np.abs(A - bg).sum(-1) > 40; m = Image.fromarray((fg * 255).astype(np.uint8))
op = m.filter(ImageFilter.MinFilter(15)).filter(ImageFilter.MaxFilter(19)); fg &= np.asarray(op) > 127
seed = Image.fromarray((fg * 255).astype(np.uint8)).copy(); ImageDraw.floodfill(seed, (mid, 560), 128); fg = np.asarray(seed) == 128; assert fg.mean() > 0.1, "empty cut-out"
al = Image.fromarray((fg * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7)); r = im.convert("RGBA"); r.putalpha(al); r = r.crop(r.getbbox()); k = int(max(r.size) * 1.1)
q = Image.new("RGBA", (k, k), (0, 0, 0, 0)); q.paste(r, ((k - r.width) // 2, (k - r.height) // 2)); q.resize((1024, 1024), Image.LANCZOS).save("body_cut.png")
