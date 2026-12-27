"""Paint the boulder tile that stone_arms.mjs puts on Kharra's arms: dark faceted stone with a glowing lava rim.

Finds the largest squares of the atlas that no triangle of the cut model uses and paints into them only, so the rest of the
hero's textures stay as they are. Writes albedo, normal, ao and glow next to the hero, and the tile's place as JSON.

  python stone_tile.py CUT.glb HERO_STEM OUT_STEM TILE.json
"""
import json, math, random, struct, sys
from PIL import Image, ImageDraw, ImageFilter

cut, stem, out, tile = sys.argv[1:5]
d = open(cut, "rb").read(); n = struct.unpack("<I", d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
p = j["meshes"][0]["primitives"][0]


def acc(i, k, f, size):
    a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; s = v.get("byteStride") or size
    o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from(f, b, o + s * q) for q in range(a["count"])]


uv = [(u / 65535, v / 65535) for u, v in acc(p["attributes"]["TEXCOORD_0"], 2, "<2H", 4)]
ix = [x[0] for x in acc(p["indices"], 1, "<H", 2)]
albedo = Image.open(stem + "_albedo.jpg").convert("RGB"); W = albedo.width
m = Image.new("L", (W, W)); D = ImageDraw.Draw(m)
for t in range(0, len(ix), 3): D.polygon([(uv[i][0] * W, uv[i][1] * W) for i in ix[t:t + 3]], fill=255, outline=255)
m = m.filter(ImageFilter.MaxFilter(5)); px = m.load()


def largest():
    best = (0, 0, 0); prev = [0] * (W + 1)
    for y in range(W - 1, -1, -1):
        row = [0] * (W + 1)
        for x in range(W - 1, -1, -1):
            if not px[x, y]: row[x] = 1 + min(prev[x], row[x + 1], prev[x + 1])
            if row[x] > best[0]: best = (row[x], x, y)
        prev = row
    return best


s1, x1, y1 = largest(); ImageDraw.Draw(m).rectangle([x1, y1, x1 + s1, y1 + s1], fill=255); s1 = min(s1, 256)
s2, x2, y2 = largest(); s2 = min(s2, 48)
print("stone", x1, y1, s1, "lava", x2, y2, s2, "of", W)

LAVA, GLOW = (236, 84, 22), (.28, .22, .15)    # the game brightens the glow map a lot: at full strength the lava burnt out to white
random.seed(5); K = 512
noise = Image.new("L", (K, K), 128)
for c, w in ((6, .5), (14, .4), (40, .3), (120, .2)):
    g = Image.new("L", (c, c)); g.putdata([random.randrange(256) for _ in range(c * c)]); noise = Image.blend(noise, g.resize((K, K), Image.BICUBIC), w)
np = noise.load(); col = Image.new("RGB", (K, K)); hgt = Image.new("L", (K, K)); glow = Image.new("RGB", (K, K)); C, H, G = col.load(), hgt.load(), glow.load()
seeds = [(random.random() * K, random.random() * K, random.uniform(.62, 1.3)) for _ in range(26)]
for y in range(K):
    for x in range(K):
        r = math.hypot(x - K / 2, y - K / 2) / (K / 2); q = (np[x, y] - 128) / 128
        a, e = sorted((math.hypot(x - sx, y - sy), sv) for sx, sy, sv in seeds)[:2]
        face, ridge = a[1], min(1, (e[0] - a[0]) / 14)                       # chipped faces, a paler edge between them
        t = max(0, min(1, (r + q * .10 - .50) / .14))                         # 0 stone, 1 lava
        v = 50 * face * (1 + .55 * q) * (1.14 - .14 * ridge) * (1 - .55 * max(0, min(1, (r - .36) / .2)))
        hot = max(0, 1 - abs(r + q * .10 - .80) / .2)
        lav = (190 + 60 * hot, 44 + 66 * hot, 12 + 14 * hot)
        C[x, y] = tuple(int(max(0, min(255, (1 - t) * v * k + t * l))) for k, l in zip((.95, .95, 1.12), lav))
        G[x, y] = tuple(int(max(0, min(255, t * l * g))) for l, g in zip(lav, GLOW))
        H[x, y] = int(max(0, min(255, 150 + 60 * q + 40 * (face - 1) * 3 - 22 * (1 - ridge) - 90 * t)))

def paste(name, make, ext):
    im = Image.open(f"{stem}_{name}.{ext}"); f = im.width / W; mode = im.mode; im = im.convert("RGB")
    box = lambda x, y, s: (round(x * f), round(y * f), max(1, round(s * f)))
    for src, (x, y, s) in ((0, box(x1, y1, s1)), (1, box(x2, y2, s2))): im.paste(make(src, s), (x, y))
    im = im.convert(mode)
    im.save(f"{out}_{name}.{ext}", **({"quality": 92} if ext == "jpg" else {})); print(name, im.size, mode)

paste("albedo", lambda k, s: Image.new("RGB", (s, s), LAVA) if k else col.resize((s, s), Image.LANCZOS), "jpg")
paste("glow", lambda k, s: Image.new("RGB", (s, s), tuple(int(l * g) for l, g in zip(LAVA, GLOW))) if k else glow.resize((s, s), Image.LANCZOS), "png")
paste("ao", lambda k, s: Image.new("RGB", (s, s), (255, 255, 255)), "jpg")
def nrm(k, s):
    o = Image.new("RGB", (s, s), (128, 128, 255))
    if k: return o
    h = hgt.resize((s, s), Image.LANCZOS).filter(ImageFilter.GaussianBlur(.6)); q, w = h.load(), o.load()
    for y in range(s):
        for x in range(s):
            dx = (q[max(0, x - 1), y] - q[min(s - 1, x + 1), y]) / 40; dy = (q[x, min(s - 1, y + 1)] - q[x, max(0, y - 1)]) / 40
            l = math.sqrt(dx * dx + dy * dy + 1); w[x, y] = tuple(int(128 + 127 * v / l) for v in (dx, dy, 1))
    return o
paste("normal", nrm, "jpg")
json.dump({"stone": [x1 / W, y1 / W, s1 / W], "lava": [x2 / W, y2 / W, s2 / W]}, open(tile, "w"))
