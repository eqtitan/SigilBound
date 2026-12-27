"""Paint a hero's new hat (hat_make.mjs) into the atlas space the old one leaves free: felt or steel, a band, a trimmed brim edge.

  python hat_tile.py ID CUT.glb HERO_STEM OUT_STEM TILE.json
"""
import json, math, os, random, sys
from PIL import Image, ImageFilter
from atlas_room import Room

id_, cut, stem, out, tile = sys.argv[1:6]
S = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "hats.json")))[id_]
W = Image.open(stem + "_albedo.jpg").width; room = Room(cut, W); hat = room.best((1.3, .8, 2, .5, 3, .3), 15000); spots = room.take(4, 9)
print(id_, "hat", hat, "spots", spots, "of", W)
K = 4; w, h = hat[2] * K, hat[3] * K; random.seed(9)
def cloud(cells, seed):
    random.seed(seed); g = Image.new("L", cells); g.putdata([random.randrange(256) for _ in range(cells[0] * cells[1])]); return g.resize((w, h), Image.BICUBIC).load()
big, mid, fine, streak = cloud((7, 6), 1), cloud((30, 24), 2), cloud((w // 3, h // 3), 3), cloud((60, 5), 4)
col = Image.new("RGB", (w, h)); hgt = Image.new("L", (w, h)); C, H = col.load(), hgt.load(); steel, straw = S["paint"] == "steel", S["paint"] == "straw"; band = S.get("bandwidth", .1)
for y in range(h):
    for x in range(w):
        u, v = x / w, y / h; n = lambda c: (c[x, y] - 128) / 128                # u: back of the head 0, front 1; v: brim edge 0, its root .4, crown top 1
        k = 1 + .1 * n(big) + .08 * n(mid) + (.07 if steel else .16) * n(fine) + .08 * n(streak); base, z = S["color"], 120 + 12 * n(fine)
        if v < .055: base, z = S["edge"], 175; k *= .85 if v > .045 else 1.05
        elif v < .4: k *= .72 + .34 * (1 - abs((v - .055) / .345 - .35)); k *= .8 if v < .075 else 1
        elif v < .4 + band: base, z = S["band"], 165; e = min(v - .4, .4 + band - v) / band; k *= .6 if e < .1 else 1 + .1 * math.sin(e * 9)
        else: t = (v - .4 - band) / (.6 - band); k *= (.62 + .38 * min(1, t * 6)) * (1.0 + .18 * t)
        if straw and not (.4 < v < .4 + band):                                   # rows of plait round the hat, strands across them
            q = v * 26; e = abs(q % 1 - .5) * 2; k *= (.62 + .45 * (1 - e ** 3)) * (1 + .2 * math.sin(u * 420 + (int(q) % 2) * 3 + q * 2)); z = int(150 - 60 * e ** 3)
        if steel:
            for q in (.0, .5, 1.0):                                              # riveted seams from the brow to the crown
                d_ = abs(u - q) * hat[2] / hat[3]
                if v > .4 + band and d_ < .03: k *= .45 if d_ > .024 else 1.18; z = 165
            if v < .4 + band and v > .4 and math.hypot((u * 9) % 1 - .5, ((v - .4) / band - .5) * 1.1) < .24: k *= 1.45; z = 210
        elif not straw and .4 > v > .066 and v < .084 and int(x / K / 2) % 2: k *= 1.35         # stitches along the brim's edge
        C[x, y] = tuple(int(max(0, min(255, c * k))) for c in base); H[x, y] = int(max(0, min(255, z)))
flat = [S.get("light", [200, 190, 170]), S.get("dark", [60, 55, 52]), S.get("glow", [0, 0, 0]), S["edge"]]
def strip(cs, w_, h_):
    im = Image.new("RGB", (4, 1)); im.putdata([tuple(c) for c in cs]); return im.resize((w_, h_), Image.NEAREST)
def nrm(w_, h_):
    q = hgt.filter(ImageFilter.GaussianBlur(2)).resize((w_, h_), Image.LANCZOS).load(); o = Image.new("RGB", (w_, h_)); r = o.load()
    for y in range(h_):
        for x in range(w_):
            dx = (q[max(0, x - 1), y] - q[min(w_ - 1, x + 1), y]) / 60; dy = (q[x, min(h_ - 1, y + 1)] - q[x, max(0, y - 1)]) / 60; l = math.sqrt(dx * dx + dy * dy + 1); r[x, y] = tuple(int(128 + 127 * t / l) for t in (dx, dy, 1))
    return o
def paste(name, a, b, ext):
    f = f"{stem}_{name}.{ext}"
    if not os.path.exists(f): return
    im = Image.open(f); k = im.width / W; mode = im.mode; im = im.convert("RGB")
    for make, (x, y, w_, h_) in ((a, hat), (b, spots)): w_, h_ = max(1, round(w_ * k)), max(1, round(h_ * k)); im.paste(make(w_, h_), (round(x * k), round(y * k)))
    im.convert(mode).save(f"{out}_{name}.{ext}", **({"quality": {"albedo": 84, "normal": 88}.get(name, 85), "comment": b"sb-tex-v1", "optimize": True} if ext == "jpg" else {"optimize": True}))
solid = lambda c: lambda w_, h_: Image.new("RGB", (w_, h_), c)
paste("albedo", lambda a, b: col.resize((a, b), Image.LANCZOS), lambda a, b: strip(flat, a, b), "jpg")
paste("normal", nrm, solid((128, 128, 255)), "jpg"); paste("ao", solid((255, 255, 255)), solid((255, 255, 255)), "jpg")
paste("glow", solid((0, 0, 0)), lambda a, b: strip([(0, 0, 0), (0, 0, 0), flat[2], (0, 0, 0)], a, b), "png")
paste("mat", solid((110, 120, 0) if steel else (0, 40, 0)), solid((0, 60, 0)), "png")
at = lambda i: [(spots[0] + spots[2] * (i + .5) / 4) / W, (spots[1] + spots[3] / 2) / W]
json.dump({"hat": [(hat[0] + 1.5) / W, (hat[1] + 1.5) / W, (hat[2] - 3) / W, (hat[3] - 3) / W], "light": at(0), "dark": at(1), "glow": at(2)}, open(tile, "w"))
