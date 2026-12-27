"""Paint a hero's new apron (apron_make.mjs) into the atlas space the old board leaves free: leather or linen, seams, a pocket.

  python apron_tile.py ID CUT.glb HERO_STEM OUT_STEM TILE.json
"""
import json, math, os, random, sys
from PIL import Image, ImageFilter
from atlas_room import Room

id_, cut, stem, out, tile = sys.argv[1:6]
S = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "aprons.json")))[id_]
W = Image.open(stem + "_albedo.jpg").width; room = Room(cut, W); box = room.best((.5, .8, 1.2, 2), 26000); trim = room.take(2, 14)
print(id_, "cloth", box, "trim", trim, "of", W)
w, h = 300, 520; random.seed(4)
def cloud(cx, cy):
    g = Image.new("L", (cx, cy)); g.putdata([random.randrange(256) for _ in range(cx * cy)]); return g.resize((w, h), Image.BICUBIC).load()
big, mid, fine, fold = cloud(5, 8), cloud(22, 36), cloud(150, 260), cloud(9, 2)
col, hgt = Image.new("RGB", (w, h)), Image.new("L", (w, h)); C, H = col.load(), hgt.load(); hide = S["leather"]
for y in range(h):
    for x in range(w):
        u, v = x / w, y / h; n = lambda c: (c[x, y] - 128) / 128; e = min(u, 1 - u, v * 1.7, (1 - v) * 1.7)          # e: how far in from the edge
        k = 1 + .16 * n(big) + .12 * n(mid) + (.1 if hide else .05) * n(fine) + .16 * n(fold) * max(0, (v - .4) / .6); z = 130 + 14 * n(fine) + 26 * n(fold) * v; base = S["color"]
        if e < .035: base = S["trim"]; k *= .92; z += 34
        elif e < .05: k *= .62; z -= 30
        elif .058 < e < .068 and int((y if min(u, 1 - u) == e else x) / 5) % 2: k *= 1.45; z += 20
        if S["pocket"] and .3 < u < .7 and .5 < v < .68:
            q = min((u - .3) * 1.0, (.7 - u) * 1.0, (v - .5) * 1.7, (.68 - v) * 1.7)
            if q < .012: k *= .5; z -= 40
            elif v < .53: k *= .82; z += 24
            else: k *= 1.07; z += 12
        k *= 1.06 - .16 * v
        if S.get("scorch"): s = max(0, n(mid) * .7 + n(big) * .6 - .35 + .5 * max(0, v - .55)); k *= 1 - min(.6, s)
        C[x, y] = tuple(int(max(0, min(255, c * k))) for c in base); H[x, y] = int(max(0, min(255, z)))
def nrm(w_, h_):
    q = hgt.filter(ImageFilter.GaussianBlur(1)).resize((w_, h_), Image.LANCZOS).load(); o = Image.new("RGB", (w_, h_)); r = o.load()
    for y in range(h_):
        for x in range(w_):
            dx = (q[max(0, x - 1), y] - q[min(w_ - 1, x + 1), y]) / 70; dy = (q[x, min(h_ - 1, y + 1)] - q[x, max(0, y - 1)]) / 70; l = math.sqrt(dx * dx + dy * dy + 1); r[x, y] = tuple(int(128 + 127 * t / l) for t in (dx, dy, 1))
    return o
def paste(name, a, b, ext):
    f = f"{stem}_{name}.{ext}"
    if not os.path.exists(f): return
    im = Image.open(f); k = im.width / W; mode = im.mode; im = im.convert("RGB")
    for make, (x, y, w_, h_) in ((a, box), (b, trim)): w_, h_ = max(1, round(w_ * k)), max(1, round(h_ * k)); im.paste(make(w_, h_), (round(x * k), round(y * k)))
    im.convert(mode).save(f"{out}_{name}.{ext}", **({"quality": {"albedo": 84, "normal": 88}.get(name, 85), "comment": b"sb-tex-v1", "optimize": True} if ext == "jpg" else {"optimize": True}))
solid = lambda c: lambda w_, h_: Image.new("RGB", (w_, h_), c)
paste("albedo", lambda a, b: col.resize((a, b), Image.LANCZOS), solid(tuple(S["trim"])), "jpg"); paste("normal", nrm, solid((128, 128, 255)), "jpg")
paste("ao", solid((255, 255, 255)), solid((255, 255, 255)), "jpg"); paste("glow", solid((0, 0, 0)), solid((0, 0, 0)), "png"); paste("mat", solid((0, 70 if hide else 30, 0)), solid((0, 60, 0)), "png")
f = lambda r: [(r[0] + 1.5) / W, (r[1] + 1.5) / W, (r[2] - 3) / W, (r[3] - 3) / W]
json.dump({"cloth": f(box), "trim": f(trim)}, open(tile, "w"))
