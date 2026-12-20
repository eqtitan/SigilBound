"""Google Play feature graphic (1024x500) and trailer title/end cards (1920x1080) from a real store-tour frame
(docs/sigilbound/store/LISTING.md "Feature graphic", TRAILER.md T1/T8). The layout: the key art (the Titan facing the
team) fills the frame with the Titan in the left two-thirds; a dark gradient on the right third carries the
SIGILBOUND wordmark (Cinzel Bold, the game's font) and one short line. Nothing important within 6% of the edges;
24-bit PNG, no alpha (Play's rule). Needs Pillow.

Usage:
  py tools/feature-graphic.py FRAME OUT.png [--focus-x 0.5] [--focus-y 0.55] [--zoom 1.0] [--line "..."] [--mockup]
  py tools/feature-graphic.py FRAME OUT.png --card      # 1920x1080 trailer card with the same layout
--focus-x/--focus-y: where the Titan is in FRAME (0..1); it lands at 38% of the graphic's width (zoom in if the frame is too narrow to move it there).
--mockup stamps "MOCKUP - not approved art" in the corner (use until the owner's GO).
"""
import argparse
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parent.parent
FONT_BOLD = REPO / "unity/Assets/Sigilbound/Resources/Fonts/Cinzel-Bold.ttf"
FONT_REG = REPO / "unity/Assets/Sigilbound/Resources/Fonts/Cinzel-Regular.ttf"
GOLD = (243, 196, 91)
CREAM = (246, 236, 214)


def crop_to(frame: Image.Image, w: int, h: int, fx: float, fy: float, zoom: float, place_x: float) -> Image.Image:
    fw, fh = frame.size
    ch = min(fh, fw * h / w) / zoom
    cw = ch * w / h
    left = fx * fw - place_x * cw
    top = fy * fh - 0.5 * ch
    left = max(0, min(fw - cw, left))
    top = max(0, min(fh - ch, top))
    return frame.crop((round(left), round(top), round(left + cw), round(top + ch))).resize((w, h), Image.LANCZOS)


def fit_font(path: Path, text: str, max_w: int, size: int) -> ImageFont.FreeTypeFont:
    while size > 8:
        f = ImageFont.truetype(str(path), size)
        if f.getlength(text) <= max_w:
            return f
        size -= 1
    return ImageFont.truetype(str(path), size)


def text_shadowed(img: Image.Image, xy, text, font, fill, anchor="mm", blur=6):
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).text(xy, text, font=font, fill=(0, 0, 0, 230), anchor=anchor)
    shadow = shadow.filter(ImageFilter.GaussianBlur(blur))
    img.alpha_composite(shadow)
    ImageDraw.Draw(img).text(xy, text, font=font, fill=fill + (255,), anchor=anchor)


def compose(frame: Image.Image, w: int, h: int, a) -> Image.Image:
    art = crop_to(frame.convert("RGB"), w, h, a.focus_x, a.focus_y, a.zoom, 0.38).convert("RGBA")
    # The right third darkens smoothly so the wordmark reads at any size.
    grad = Image.new("L", (w, 1))
    for x in range(w):
        t = max(0.0, (x / w - 0.52) / 0.48)
        grad.putpixel((x, 0), int(225 * min(1.0, t * 1.4) ** 1.2))
    shade = Image.new("RGBA", (w, h), (12, 6, 18, 255))
    shade.putalpha(grad.resize((w, h)))
    art.alpha_composite(shade)
    cx, cy = int(w * 0.80), int(h * 0.44)
    title = fit_font(FONT_BOLD, "SIGILBOUND", int(w * 0.30), int(h * 0.13))
    line = fit_font(FONT_REG, a.line, int(w * 0.31), int(h * 0.048))
    text_shadowed(art, (cx, cy), "SIGILBOUND", title, GOLD, blur=max(3, h // 80))
    d = ImageDraw.Draw(art)
    rule_w = int(w * 0.12)
    d.line((cx - rule_w, cy + int(h * 0.1), cx + rule_w, cy + int(h * 0.1)), fill=GOLD + (200,), width=max(1, h // 250))
    text_shadowed(art, (cx, cy + int(h * 0.17)), a.line, line, CREAM, blur=max(2, h // 120))
    if a.mockup:
        tag = ImageFont.truetype(str(FONT_REG), max(12, h // 30))
        d.text((int(w * 0.015), int(h * 0.02)), "MOCKUP - not approved art", font=tag, fill=(255, 255, 255, 170))
    return art.convert("RGB")


def main() -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("frame")
    p.add_argument("out")
    p.add_argument("--focus-x", type=float, default=0.5)
    p.add_argument("--focus-y", type=float, default=0.55)
    p.add_argument("--zoom", type=float, default=1.0)
    p.add_argument("--line", default="Summon heroes. Topple the Titan.")
    p.add_argument("--card", action="store_true")
    p.add_argument("--mockup", action="store_true")
    a = p.parse_args()
    w, h = (1920, 1080) if a.card else (1024, 500)
    out = compose(Image.open(a.frame), w, h, a)
    out.save(a.out, optimize=True)
    print(f"{a.out}: {w}x{h}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
