"""Paint a hero's new shield (shield_make.mjs) from the hero's own portrait.

Finds the largest free rectangles of the atlas that the model without its old shield leaves unused, and paints the shield's front,
back, edge and straps into them only. Writes albedo, normal, ao, glow (and mat, where the hero has one) and the places as JSON.

  python shield_tile.py ID CUT.glb HERO_STEM PORTRAIT.jpg OUT_STEM TILE.json
"""
import json, math, os, random, struct, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter

id_, cut, stem, portrait, out, tile = sys.argv[1:7]
S = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "shields.json")))[id_]
d = open(cut, "rb").read(); n = struct.unpack("<I", d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
p = j["meshes"][0]["primitives"][0]


def acc(i, f, size):
    a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; s = v.get("byteStride") or size
    o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from(f, b, o + s * q) for q in range(a["count"])]


uv = [(u / 65535, v / 65535) for u, v in acc(p["attributes"]["TEXCOORD_0"], "<2H", 4)]
ix = [x[0] for x in acc(p["indices"], "<H", 2)]
W = Image.open(stem + "_albedo.jpg").width
m = Image.new("L", (W, W)); D = ImageDraw.Draw(m)
for t in range(0, len(ix), 3): D.polygon([(uv[i][0] * W, uv[i][1] * W) for i in ix[t:t + 3]], fill=255, outline=255)
m = m.filter(ImageFilter.MaxFilter(5))


def largest(asp, most):
    """largest free rectangle of width : height = asp (in steps of 1 % of the atlas), at most `most` pixels high"""
    lo, hi, best = 8, most, None
    while lo <= hi:
        h = (lo + hi) // 2; w = max(4, round(h * asp)); hit = None
        # a summed table by running sums: free when no used pixel lies in the window
        if w < W and h < W:
            for y in range(0, W - h, 3):
                x = 0
                while x < W - w:
                    r = first(x, y, w, h)
                    if r is None: hit = (x, y, w, h); break
                    x = r + 1
                if hit: break
        if hit: best = hit; lo = h + 1
        else: hi = h - 1
    if not best: raise SystemExit("no room in the atlas")
    ImageDraw.Draw(m).rectangle([best[0], best[1], best[0] + best[2], best[1] + best[3]], fill=255); build()
    return best


def build():
    global SUM
    px = m.load(); SUM = [[0] * (W + 1) for _ in range(W + 1)]
    for y in range(W):
        r = 0; up, row = SUM[y], SUM[y + 1]
        for x in range(W):
            r += px[x, y] > 0; row[x + 1] = up[x + 1] + r


def first(x, y, w, h):
    a, b_ = SUM[y], SUM[y + h]
    if b_[x + w] - a[x + w] - b_[x] + a[x] == 0: return None
    lo, hi = x, x + w - 1                                  # the rightmost used column of the window
    while lo < hi:
        q = (lo + hi + 1) // 2
        if b_[x + w] - a[x + w] - b_[q] + a[q] > 0: lo = q
        else: hi = q - 1
    return lo


build()
x0, y0, x1, y1 = S["box"]; mx, my = "x" in S["sym"], "y" in S["sym"]
asp = S["size"][0] / S["size"][1] * (.5 if mx else 1) * (2 if my else 1)
front = largest(asp, 250); back = largest(1, 72); flat = largest(2, 14)
print(id_, "front", front, "back", back, "flat", flat, "of", W)

random.seed(3); K = 4
fw, fh = front[2] * K, front[3] * K
noise = Image.new("L", (fw, fh), 128)
for c, w in ((8, .5), (30, .4), (90, .35)):
    g = Image.new("L", (c, c)); g.putdata([random.randrange(256) for _ in range(c * c)]); noise = Image.blend(noise, g.resize((fw, fh), Image.BICUBIC), w)
def planks(n, base, lean=0.0, bow=0.0):
    """boards side by side across the tile, with grain, dark gaps and a few nails; lean and bow bend them"""
    c = Image.new("RGB", (fw, fh)); C = c.load(); g = noise.resize((max(8, fw // 3), max(8, fh // 40))).resize((fw, fh), Image.BICUBIC).load(); f = noise.load(); tone = [random.uniform(.84, 1.12) for _ in range(99)]
    for y in range(fh):
        for x in range(fw):
            q = (x / fw + lean * y / fh + bow * (1 - x / fw) ** 2) * n; k = q - math.floor(q); e = min(k, 1 - k) * fw / n
            v = tone[int(math.floor(q)) % 99] * (.38 if e < K * .7 else .72 if e < K * 1.6 else 1) * (1 + .5 * (g[x, y] - 128) / 128 + .22 * (f[x, y] - 128) / 128)
            C[x, y] = tuple(int(max(0, min(255, i * v))) for i in base)
    return c


def bar(c, pts, w, base, nails=0):
    """a raised bar with a dark underside and a light upper edge"""
    D = ImageDraw.Draw(c)
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        for ww, k, off in ((w * 1.35, .3, w * .12), (w, .72, 0), (w * .78, 1, 0), (w * .3, 1.3, -w * .18)):
            D.line((ax * fw + off, ay * fh + off, bx * fw + off, by * fh + off), fill=tuple(min(255, int(v * k)) for v in base), width=max(1, round(ww * fw)))
    for i in range(nails):
        t = (i + .5) / nails; x, y, r = (pts[0][0] + (pts[-1][0] - pts[0][0]) * t) * fw, (pts[0][1] + (pts[-1][1] - pts[0][1]) * t) * fh, w * fw * .2
        D.ellipse((x - r, y - r, x + r, y + r), fill=tuple(int(v * .45) for v in base)); D.ellipse((x - r * .7, y - r * .8, x + r * .5, y + r * .4), fill=tuple(min(255, int(v * 1.35)) for v in base))


def disc(c, x, y, r, base, tall=1.0):
    D = ImageDraw.Draw(c)
    for i in range(24, 0, -1):
        t = i / 24; k = .35 if t > .93 else .75 + .55 * (1 - t) if t < .72 else .62 + .5 * abs(t - .82) * 5; q = r * fw * t
        D.ellipse((x * fw - q, y * fh - q * tall, x * fw + q, y * fh + q * tall), fill=tuple(min(255, int(v * k)) for v in base))


def sail():                                                # Edric: canvas on a timber frame, with the mill sail's lattice arms
    c = Image.new("RGB", (fw, fh)); C, f = c.load(), noise.load()
    for y in range(fh):
        for x in range(fw): v = 1 + .3 * (f[x, y] - 128) / 128 + .05 * ((x // 3 + y // 3) % 2) - .22 * (1 - abs(x / fw - .5) * 2) * (y / fh > .5); C[x, y] = tuple(int(max(0, min(255, i * v))) for i in (146, 129, 98))
    ax, ay, bx, by = 1.0, 1.0, .2, .1; dx, dy = bx - ax, by - ay; nx, ny = .2, -.055   # the arm from the hub to the corner
    P = lambda t, u: (ax + dx * t + nx * u, ay + dy * t + ny * u); D = ImageDraw.Draw(c); D.polygon([(p[0] * fw, p[1] * fh) for p in (P(.22, -1), P(.98, -1), P(.98, 1), P(.22, 1))], fill=(176, 160, 124))
    for i in range(5):
        t0, t1 = .22 + .152 * i, .22 + .152 * (i + 1); bar(c, [P(t0, -1), P(t1, 1)], .022, (92, 64, 40)); bar(c, [P(t0, 1), P(t1, -1)], .022, (92, 64, 40))
    for u in (-1, 1): bar(c, [P(.14, u), P(1.0, u)], .045, (104, 72, 44))
    bar(c, [P(.98, -1.1), P(.98, 1.1)], .045, (104, 72, 44)); bar(c, [P(.2, -1.1), P(.2, 1.1)], .045, (104, 72, 44))
    bar(c, [(0, .985), (1, .985)], .1, (100, 68, 42), 4); disc(c, 1, 1, .2, (120, 84, 52), 1)
    return c


def longboard():                                           # Perrin: a tall boat-board shield with a steel spine and boss
    c = planks(3.2, (104, 74, 47)); bar(c, [(.985, 0), (.985, 1)], .13, (98, 103, 111), 7); disc(c, 1, 1, .36, (132, 138, 150), 1.25); return c


def hull():                                                # Thessaly: a ship's bow, slate-blue planks under a steel prow
    c = planks(1, (50, 68, 82)); C = c.load(); f = noise.load(); g = noise.resize((max(8, fw // 40), max(8, fh // 6))).resize((fw, fh), Image.BICUBIC).load(); tone = [random.uniform(.84, 1.14) for _ in range(40)]
    for y in range(fh):
        for x in range(fw):
            q = (y / fh * 1.5 - .42 * (1 - x / fw) ** 1.4 * -1) * 9; k = q - math.floor(q); e = min(k, 1 - k) * fh / 13
            v = tone[int(q) % 40] * (.36 if e < K * .7 else .7 if e < K * 1.7 else 1) * (1 + .4 * (g[x, y] - 128) / 128 + .2 * (f[x, y] - 128) / 128); C[x, y] = tuple(int(max(0, min(255, i * v))) for i in (50, 68, 82))
    bar(c, [(.0, .33), (.55, .30), (1, .2)], .13, (88, 102, 114)); bar(c, [(.98, 0), (.98, 1)], .2, (88, 102, 114), 9); disc(c, .99, .2, .16, (124, 144, 160)); return c


if S.get("paint"): col = globals()[S["paint"]]()
else:
    src = Image.open(portrait).convert("RGB"); PW, PH = src.size
    if y1 > PH:                                                # below the picture's edge: the part above it, mirrored
        big = Image.new("RGB", (PW, y1)); big.paste(src); big.paste(src.crop((0, 2 * PH - y1, PW, PH)).transpose(Image.FLIP_TOP_BOTTOM), (0, PH)); src = big
    if x1 > PW:
        big = Image.new("RGB", (x1, src.height)); big.paste(src); big.paste(src.crop((2 * PW - x1, 0, PW, src.height)).transpose(Image.FLIP_LEFT_RIGHT), (PW, 0)); src = big
    col = src.crop((x0, y0, x1, y1)).resize((fw, fh), Image.LANCZOS)
    # the portrait's own light is evened out a little, and dark paint is lifted: the game lights the model itself
    lum = col.convert("L"); soft = lum.filter(ImageFilter.GaussianBlur(fw / 5)); mean = sum(lum.resize((32, 32), Image.BOX).get_flattened_data()) / 1024
    gain = max(1, S.get("bright", 78) / mean)
    A, B_ = col.load(), soft.load()
    for y in range(fh):
        for x in range(fw):
            k = (mean / max(12, B_[x, y])) ** .45 * gain; A[x, y] = tuple(min(255, int(255 * (1 - math.exp(-c * k / 255 * 1.12)) * 1.16)) for c in A[x, y])
# inside of the outline; what lies outside takes the nearest paint, so the background never shows at the rim
if S.get("round"): pts = [(fw * (1 - math.sin(a / 40 * math.pi / 2)) if mx else 0, fh * (1 - math.cos(a / 40 * math.pi / 2))) for a in range(41)] + [(fw, fh)]
else: pts = [((x - x0) / (x1 - x0) * fw, (y - y0) / (y1 - y0) * fh) for x, y in S["outline"]] + ([(fw, fh)] if mx and my else [])
mask = Image.new("L", (fw, fh)); ImageDraw.Draw(mask).polygon(pts, fill=255)
pad = Image.new("L", (fw + 80, fh + 80), 0); pad.paste(mask, (40, 40))
if mx: pad.paste(mask.crop((fw - 1, 0, fw, fh)).resize((40, fh)), (fw + 40, 40))
if my: pad.paste(pad.crop((0, fh + 39, fw + 80, fh + 40)).resize((fw + 80, 40)), (0, fh + 40))
safe = pad.filter(ImageFilter.MinFilter(9)).crop((40, 40, fw + 40, fh + 40))
def spread(im, keep):
    for r in (3, 8, 20, 60, 200):
        k = keep.filter(ImageFilter.GaussianBlur(r)); q = Image.composite(im, Image.new("RGB", im.size), keep).filter(ImageFilter.GaussianBlur(r))
        o = im.load(); a, c, e = keep.load(), k.load(), q.load()
        nk = keep.copy(); w = nk.load()
        for y in range(im.height):
            for x in range(im.width):
                if a[x, y] < 128 and c[x, y] > 24: o[x, y] = tuple(min(255, int(v * 255 / c[x, y])) for v in e[x, y]); w[x, y] = 255
        keep = nk
    return im
col = spread(col, safe.point(lambda v: 255 if v > 127 else 0))
hgt = col.convert("L").filter(ImageFilter.GaussianBlur(K * .8)).point(lambda v: v // 2 + 40)
if "paintrim" in S:                                        # a clean metal rim where the portrait's is hidden or cut off
    px_m = fw / (S["size"][0] * (.5 if mx else 1)); w = int(S["rim"] * px_m * 1.02); inner = pad
    for _ in range(max(1, w // 4)): inner = inner.filter(ImageFilter.MinFilter(9))
    inner = inner.crop((40, 40, fw + 40, fh + 40)); C, N_, I_ = col.load(), noise.load(), inner.load(); H = hgt.load(); r0 = S["paintrim"]
    dark = inner.filter(ImageFilter.GaussianBlur(K * 1.6)).load()
    for y in range(fh):
        for x in range(fw):
            q = (N_[x, y] - 128) / 128
            if I_[x, y] < 128: e = 1 - .5 * dark[x, y] / 255; C[x, y] = tuple(int(max(0, min(255, c * e * (1.05 + .35 * q)))) for c in r0); H[x, y] = 185 + int(20 * q)
            else: e = .45 + .55 * max(0, dark[x, y] - 128) / 127; C[x, y] = tuple(int(c * e) for c in C[x, y])
glow = Image.new("RGB", (fw, fh)); kind = S.get("glow")
if kind:
    G, C = glow.load(), col.load()
    for y in range(fh):
        for x in range(fw):
            r, g, q = C[x, y]
            if kind == "hot": t = max(0, min(1, (r - q - 95) / 70)) * (r > 150)
            else: t = max(0, min(1, (r + g - 330) / 90)) * (.4 if r > q else 0) * (mask.getpixel((x, y)) > 0 and I_[x, y] > 128)
            G[x, y] = (int(r * t), int(g * t), int(q * t))
wood = Image.new("RGB", (288, 288)); Q = wood.load(); wn = noise.resize((40, 288)).resize((288, 288)).load(); wh = Image.new("L", (288, 288)); Y = wh.load(); base = S.get("back", [86, 62, 42])
for y in range(288):
    for x in range(288):
        s = min(x % 72, 71 - x % 72); e = .45 if s < 2 else 1; k = e * (1 + .45 * (wn[x, y] - 128) / 128) * (1 + .08 * ((x // 72) % 2)); iron = 118 < y < 134 or 40 < y < 52 or 236 < y < 248
        Q[x, y] = (72, 70, 72) if iron else tuple(int(max(0, min(255, c * k))) for c in base); Y[x, y] = 170 if iron else int(110 * e)
edge = S.get("edge") or S.get("paintrim") or list(col.resize((8, 8), Image.BOX).getpixel((0, 6)))
strips = Image.new("RGB", (flat[2], flat[3]), tuple(int(c * .8) for c in edge)); ImageDraw.Draw(strips).rectangle([flat[2] // 2, 0, flat[2], flat[3]], fill=(74, 50, 34))


def nrm(h, w_, h_):
    h = h.resize((w_, h_), Image.LANCZOS); o = Image.new("RGB", (w_, h_)); q, w = h.load(), o.load()
    for y in range(h_):
        for x in range(w_):
            dx = (q[max(0, x - 1), y] - q[min(w_ - 1, x + 1), y]) / 46; dy = (q[x, min(h_ - 1, y + 1)] - q[x, max(0, y - 1)]) / 46
            l = math.sqrt(dx * dx + dy * dy + 1); w[x, y] = tuple(int(128 + 127 * v / l) for v in (dx, dy, 1))
    return o


def paste(name, make, ext):
    f = f"{stem}_{name}.{ext}"
    if not os.path.exists(f): return
    im = Image.open(f); k = im.width / W; mode = im.mode; im = im.convert("RGB")
    for q, (x, y, w, h) in enumerate((front, back, flat)): w, h = max(1, round(w * k)), max(1, round(h * k)); im.paste(make(q, w, h), (round(x * k), round(y * k)))
    im = im.convert(mode); im.save(f"{out}_{name}.{ext}", **({"quality": {"albedo": 84, "normal": 88}.get(name, 85), "comment": b"sb-tex-v1", "optimize": True} if ext == "jpg" else {"optimize": True}))


paste("albedo", lambda q, w, h: (col, wood, strips)[q].resize((w, h), Image.LANCZOS), "jpg")
paste("glow", lambda q, w, h: glow.resize((w, h), Image.LANCZOS) if q == 0 else Image.new("RGB", (w, h)), "png")
paste("ao", lambda q, w, h: Image.new("RGB", (w, h), (255, 255, 255)), "jpg")
paste("normal", lambda q, w, h: nrm((hgt, wh)[q], w, h) if q < 2 else Image.new("RGB", (w, h), (128, 128, 255)), "jpg")
M = S.get("metal", [0, 60]); paste("mat", lambda q, w, h: Image.new("RGB", (w, h), (M[0], M[1], 0) if q == 0 else (0, 60, 0)), "png")
u = lambda r, i=1.5: [(r[0] + i) / W, (r[1] + i) / W, (r[2] - 2 * i) / W, (r[3] - 2 * i) / W]
json.dump({"front": u(front), "back": u(back), "edge": [(flat[0] + flat[2] * .25) / W, (flat[1] + flat[3] / 2) / W], "strap": [(flat[0] + flat[2] * .75) / W, (flat[1] + flat[3] / 2) / W]}, open(tile, "w"))
