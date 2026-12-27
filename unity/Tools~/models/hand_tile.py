"""Paint the materials of a hero's new hand item (hand_make.mjs) into the atlas space the old pieces leave free, a swatch for each.

  python hand_tile.py ID CUT.glb HERO_STEM OUT_STEM TILE.json
"""
import json, math, os, random, sys
from PIL import Image, ImageFilter
from atlas_room import Room

# material: colour, second colour, look, share of the largest swatch, glow (the game brightens the glow map a lot, so stay low), metal, gloss
M = {"nerys": {"pane": ([120, 172, 208], [206, 232, 244], "swirl", 1, .10, 0, 170), "ice": ([128, 188, 224], [226, 244, 250], "ice", .7, .16, 0, 180), "grip": ([44, 60, 92], [60, 84, 120], "wood", .3, 0, 60, 90)},
     "tobias": {"board": ([188, 138, 72], [150, 98, 44], "carved", 1, 0, 0, 110), "ribs": ([120, 70, 34], [74, 40, 20], "wood", .8, 0, 0, 120), "dark": ([52, 34, 24], [30, 20, 16], "wood", .4, 0, 0, 90), "string": ([206, 196, 170], [206, 196, 170], "flat", .12, 0, 0, 60)},
     "brann": {"iron": ([84, 60, 52], [44, 32, 30], "iron", 1, 0, 90, 90), "edge": ([112, 84, 70], [64, 46, 40], "iron", .6, 0, 130, 120), "glow": ([255, 128, 34], [226, 62, 14], "lava", .4, .3, 0, 60)}}
id_, cut, stem, out, tile = sys.argv[1:6]
W = Image.open(stem + "_albedo.jpg").width; room = Room(cut, W); spot, first = {}, None
for name, m in sorted(M[id_].items(), key=lambda x: -x[1][3]):
    r = room.best((1, 1.6, .6, 2.6, .38), int((first or 12000) * m[3] ** 2)); first = first or r[2] * r[3]; spot[name] = r
print(id_, spot, "of", W)
K = 200
def paint(m):
    c1, c2, look = m[:3]; random.seed(8)
    def cloud(a, b): g = Image.new("L", (a, b)); g.putdata([random.randrange(256) for _ in range(a * b)]); return g.resize((K, K), Image.BICUBIC).load()
    big, mid, fine, grain = cloud(5, 5), cloud(18, 18), cloud(90, 90), cloud(70, 5); col, hgt = Image.new("RGB", (K, K)), Image.new("L", (K, K)); C, H = col.load(), hgt.load()
    for y in range(K):
        for x in range(K):
            n = lambda c: (c[x, y] - 128) / 128; u, v = x / K, y / K; t, k, z = .5 + .5 * n(big), 1, 128
            if look == "wood": t = .5 + .5 * n(grain); k = 1 + .12 * n(fine); z += 30 * n(grain)
            elif look == "carved":                                            # u across the board, v from the tail to the neck
                t = .25 + .3 * n(grain); k = 1 + .06 * n(fine); e = min(u, 1 - u); d = math.hypot((u - .5) * .9, v - .59); a = math.atan2(v - .59, u - .5)
                if e < .035: t, z = 1.3, 170
                elif .13 < d < .145 or .165 < d < .172 or abs(math.sin(a * 6) * .03 + .205 - d) < .006: t, z = 1.5, 80
            elif look == "iron":
                k = 1 + .16 * n(fine) + .14 * n(mid); z += 24 * n(mid) + 14 * n(fine)
                if n(mid) * .6 + n(fine) * .5 > .52: k *= 1.35                 # scuffs down to the bright metal
            elif look == "lava": t = .5 + .5 * n(mid)
            elif look == "ice": t = max(0, min(1, .5 + .7 * n(mid) + .3 * n(fine))); z += 40 * n(mid)
            elif look == "swirl": s = math.sin(6 * (u + v * 2) + 5 * n(big) + 1.5 * n(mid)); t = max(0, min(1, .35 + .35 * s + .5 * max(0, v - .75) * 4 * .5)); z += 10 * s
            C[x, y] = tuple(int(max(0, min(255, (a + (b - a) * t) * k))) for a, b in zip(c1, c2)); H[x, y] = int(max(0, min(255, z)))
    return col, hgt
P = {n: paint(m) for n, m in M[id_].items()}
def nrm(h, w_, h_):
    q = h.filter(ImageFilter.GaussianBlur(1)).resize((w_, h_), Image.LANCZOS).load(); o = Image.new("RGB", (w_, h_)); r = o.load()
    for y in range(h_):
        for x in range(w_): dx = (q[max(0, x - 1), y] - q[min(w_ - 1, x + 1), y]) / 80; dy = (q[x, min(h_ - 1, y + 1)] - q[x, max(0, y - 1)]) / 80; l = math.sqrt(dx * dx + dy * dy + 1); r[x, y] = tuple(int(128 + 127 * t / l) for t in (dx, dy, 1))
    return o
def paste(name, make, ext):
    f = f"{stem}_{name}.{ext}"
    if not os.path.exists(f): return
    im = Image.open(f); k = im.width / W; mode = im.mode; im = im.convert("RGB")
    for n, (x, y, a, b) in spot.items(): a, b = max(1, round(a * k)), max(1, round(b * k)); im.paste(make(n, a, b), (round(x * k), round(y * k)))
    im.convert(mode).save(f"{out}_{name}.{ext}", **({"quality": {"albedo": 84, "normal": 88}.get(name, 85), "comment": b"sb-tex-v1", "optimize": True} if ext == "jpg" else {"optimize": True}))
A = lambda n, a, b: P[n][0].resize((a, b), Image.LANCZOS)
paste("albedo", A, "jpg"); paste("normal", lambda n, a, b: nrm(P[n][1], a, b), "jpg"); paste("ao", lambda n, a, b: Image.new("RGB", (a, b), (255, 255, 255)), "jpg")
paste("glow", lambda n, a, b: A(n, a, b).point(lambda c: int(c * M[id_][n][4])), "png"); paste("mat", lambda n, a, b: Image.new("RGB", (a, b), (M[id_][n][5], M[id_][n][6], 0)), "png")
json.dump({n: [(r[0] + 1.5) / W, (r[1] + 1.5) / W, max(.5, r[2] - 3) / W, max(.5, r[3] - 3) / W] for n, r in spot.items()}, open(tile, "w"))
