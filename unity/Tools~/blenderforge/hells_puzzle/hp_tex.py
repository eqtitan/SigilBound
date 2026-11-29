"""Hell's Puzzle atlas (1024 albedo + 512 glow). Bone and iron are projected from the cleaned concept input
(models/accessories/hells_puzzle/bone_source.png, a plate of the cleaned input with its glyph inpainted); glyphs are
ours (glyphs.py). Layout (pixels, y down) is shared with hp_build.py (LAYOUT).

    python3 hp_tex.py BONE_SOURCE.png OUT_albedo.jpg OUT_glow.png [glyph_order.txt]"""
import sys, math, random, numpy as np
sys.path.insert(0, __file__.rsplit('/', 1)[0]); import glyphs
from PIL import Image, ImageDraw, ImageFilter, ImageChops

LAYOUT = {   # name: (x0, y0, x1, y1)
    "iron": (0, 0, 512, 128), "iron_hi": (512, 0, 768, 64), "seam": (768, 0, 1024, 64), "plate_side": (512, 64, 1024, 128),
    "lid": (0, 128, 256, 256), "chain": (256, 128, 512, 256), "rod": (512, 128, 768, 256), "core": (768, 128, 1024, 256),
}
CELL = lambda i: ((i % 4) * 256, 256 + (i // 4) * 256, (i % 4) * 256 + 256, 256 + (i // 4) * 256 + 256)
EYE_CELL = 0
SEAM_RGB = (255, 74, 28)

def noise(w, h, s, seed, amp):
    r = np.random.default_rng(seed)
    n = r.normal(0, 1, (max(2, h // s), max(2, w // s)))
    im = Image.fromarray(((n - n.min()) / (np.ptp(n) + 1e-6) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return (np.asarray(im, float) / 255 - 0.5) * amp

def iron(w, h, seed, base=(44, 42, 46), amp=20):
    a = np.zeros((h, w, 3)) + base
    n = noise(w, h, 24, seed, amp) + noise(w, h, 6, seed + 1, amp * 0.5)
    a += n[..., None]
    a[..., 0] += noise(w, h, 40, seed + 2, 10)   # warm rust tint
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

def pent(cx, cy, r, rot=-90):
    return [(cx + r * math.cos(math.radians(rot + 72 * k)), cy + r * math.sin(math.radians(rot + 72 * k))) for k in range(5)]

def bone_cell(src, seed):
    t = src.crop((40, 30, 170, 170)).resize((256, 256), Image.BICUBIC)
    if seed % 2: t = t.transpose(Image.FLIP_LEFT_RIGHT)
    if seed % 3 == 1: t = t.transpose(Image.ROTATE_90)
    a = np.asarray(t, float)
    a += noise(256, 256, 16, seed, 14)[..., None]
    # aged edges: darker toward the pentagon border
    m = Image.new("L", (256, 256), 0); ImageDraw.Draw(m).polygon(pent(128, 128, 112), fill=255)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(14)), float) / 255
    a = a * (0.72 + 0.28 * m[..., None])
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im); rnd = random.Random(seed)
    for _ in range(5):   # chips near the edge
        k = rnd.random() * 5; ang = math.radians(-90 + 72 * k); rr = 100 + rnd.random() * 10
        x, y = 128 + rr * math.cos(ang), 128 + rr * math.sin(ang); s = 3 + rnd.random() * 5
        d.ellipse([x - s, y - s, x + s, y + s], fill=(150, 136, 112))
    return im

def eye_cell(base, glow):
    """The keyhole: a half-lidded almond eye cut in the top plate (iron rim, ember iris). The lid is its own mesh."""
    d = ImageDraw.Draw(base); g = ImageDraw.Draw(glow)
    W, H = 92, 44
    alm = [(128 + W * math.cos(t) * 1.0, 128 + H * math.sin(t) * abs(math.sin(t)) ** 0.25 * (1 if math.sin(t) >= 0 else 1)) for t in np.linspace(0, 2 * math.pi, 80)]
    def scaled(s): return [(128 + (x - 128) * s, 128 + (y - 128) * s) for x, y in alm]
    d.polygon(scaled(1.18), fill=(54, 52, 56)); d.polygon(scaled(1.06), fill=(92, 90, 96))   # iron rim + highlight
    d.polygon(alm, fill=(28, 10, 8))
    d.ellipse([128 - 30, 128 - 30, 128 + 30, 128 + 30], fill=(170, 30, 18))     # iris
    d.ellipse([128 - 7, 128 - 26, 128 + 7, 128 + 26], fill=(18, 6, 4))         # slit pupil = the keyhole
    g.polygon(alm, fill=(60, 60, 60)); g.ellipse([128 - 30, 128 - 30, 128 + 30, 128 + 30], fill=(255, 255, 255))
    g.ellipse([128 - 7, 128 - 26, 128 + 7, 128 + 26], fill=(40, 40, 40))

def build(src_png, out_albedo, out_glow, order_out=None):
    src = Image.open(src_png).convert("RGB")
    src = src.crop((330, 470, 520, 670)) if src.width >= 1024 else src.crop((30, 30, 220, 230))   # the whole input, or bone_source.png
    A = Image.new("RGB", (1024, 1024), (90, 80, 70)); G = Image.new("RGB", (1024, 1024), (0, 0, 0))
    A.paste(iron(512, 128, 1), LAYOUT["iron"][:2])
    A.paste(iron(256, 64, 2, base=(96, 94, 102), amp=14), LAYOUT["iron_hi"][:2])
    A.paste(iron(256, 128, 3, base=(54, 52, 56)), LAYOUT["chain"][:2])
    A.paste(iron(256, 128, 4, base=(62, 60, 66)), LAYOUT["lid"][:2])
    A.paste(iron(256, 128, 5, base=(48, 46, 50)), LAYOUT["rod"][:2])
    # lid: highlight band along its rim (v near the top of the region = rim, see hp_build)
    d = ImageDraw.Draw(A); d.rectangle([0, 128, 255, 140], fill=(112, 110, 118))
    seam = Image.new("RGB", (256, 64), (96, 18, 8)); A.paste(seam, LAYOUT["seam"][:2])
    core = Image.new("RGB", (256, 128), (112, 20, 8)); A.paste(core, LAYOUT["core"][:2])
    side = np.asarray(bone_cell(src, 9).resize((512, 64)), float) * 0.78; A.paste(Image.fromarray(side.astype(np.uint8)), LAYOUT["plate_side"][:2])
    G.paste(Image.new("RGB", (256, 64), (255, 255, 255)), LAYOUT["seam"][:2])
    G.paste(Image.new("RGB", (256, 128), (255, 255, 255)), LAYOUT["core"][:2])
    names = []
    for i in range(12):
        x0, y0, x1, y1 = CELL(i)
        cell = bone_cell(src, i + 11); gcell = Image.new("RGB", (256, 256))
        if i == EYE_CELL: eye_cell(cell, gcell); names.append("eye")
        else:
            gname = glyphs.ORDER[(i - 1) % len(glyphs.ORDER)]; names.append(gname)
            gi = glyphs.render(gname, 256, width=12, margin=0.42, ink=(46, 30, 24, 255))
            cell.paste(gi, (0, 0), gi)
        A.paste(cell, (x0, y0)); G.paste(gcell, (x0, y0))
    A.save(out_albedo, quality=90); G.resize((512, 512), Image.BILINEAR).save(out_glow)
    if order_out: open(order_out, "w").write("\n".join(names) + "\n")
    return names

if __name__ == "__main__":
    print(build(*sys.argv[1:4], sys.argv[4] if len(sys.argv) > 4 else None))
