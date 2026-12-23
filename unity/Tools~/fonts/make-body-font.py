#!/usr/bin/env python3
"""Build the game's body face (Resources/Fonts/SigilBody-*.ttf) from Proza Libre (SIL OFL 1.1, no reserved font name).

Two changes to the original, which is why the files carry their own name:
  1. The symbols the interface writes inside a sentence (stars, check, arrows) are added from Noto Sans Symbols 2 (OFL).
     IMGUI draws nothing for a character the bundled font lacks, so without them "★★★★" would be blank.
  2. Glyphs are scaled to SCALE, so a line is as wide as it was in the old face and every fitted layout keeps its room.

Usage: make-body-font.py <dir with the source .ttf files> <out dir>
Sources (github.com/google/fonts, ofl/prozalibre and ofl/notosanssymbols2):
  ProzaLibre-Medium.ttf  ProzaLibre-Bold.ttf  NotoSansSymbols2-Regular.ttf
Needs: pip install fonttools
"""
import sys
from pathlib import Path
from fontTools import subset
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

SCALE = 0.93
SYMBOLS = "★☆✦✓✕▶▲▼◆●"
ARROW = "→"  # Noto Sans Symbols 2 has none: drawn here
TEXT = [*range(0x20, 0x7F), *range(0xA0, 0x180), *map(ord, "–—‘’‚“”„•…‹›€™−×")]


def draw_scaled(glyphset, name, k, dy=0.0):
    pen = TTGlyphPen(None)
    glyphset[name].draw(TransformPen(pen, (k, 0, 0, k, 0, dy)))
    return pen.glyph()


def add(font, char, glyph, width):
    name = "sb%04X" % ord(char)
    font.setGlyphOrder(font.getGlyphOrder() + [name])
    font["glyf"][name] = glyph
    font["hmtx"][name] = (int(round(width)), glyph.xMin if glyph.numberOfContours else 0)
    for table in font["cmap"].tables:
        if table.isUnicode():
            table.cmap[ord(char)] = name


def build(src, symbols, out, style):
    font = TTFont(src)
    opt = subset.Options(layout_features=["kern", "liga", "mark", "mkmk", "ccmp", "locl"], hinting=False, notdef_outline=True, name_IDs=["*"])
    s = subset.Subsetter(opt)
    s.populate(unicodes=TEXT)
    s.subset(font)
    # A larger em makes the same outlines draw smaller: every width, kern and line metric scales together.
    upem = font["head"].unitsPerEm
    font["head"].unitsPerEm = int(round(upem / SCALE))
    sym = TTFont(symbols)
    gs, cmap = sym.getGlyphSet(), sym.getBestCmap()
    k = font["head"].unitsPerEm / sym["head"].unitsPerEm * 0.92
    cap = font["OS/2"].sCapHeight or upem * 0.7
    for ch in SYMBOLS:
        g = draw_scaled(gs, cmap[ord(ch)], k)
        g.recalcBounds(None)
        dy = cap / 2 - (g.yMin + g.yMax) / 2  # centred on the capitals
        g = draw_scaled(gs, cmap[ord(ch)], k, dy)
        g.recalcBounds(None)
        add(font, ch, g, gs[cmap[ord(ch)]].width * k)
    u, t, m = upem / 1000, 38 * upem / 1000, cap / 2
    pen = TTGlyphPen(None)
    for pts in ([(60, m - t), (60, m + t), (760, m + t), (760, m - t)], [(560, m + 230 * u), (830, m), (560, m - 230 * u), (500, m - 170 * u), (690, m), (500, m + 170 * u)]):
        pen.moveTo((pts[0][0] * u if pts[0][0] else 0, pts[0][1]))
        for x, y in pts[1:]:
            pen.lineTo((x * u, y))
        pen.closePath()
    g = pen.glyph()
    g.recalcBounds(None)
    add(font, ARROW, g, 890 * u)
    for rec in font["name"].names:
        text = {1: "Sigil Body", 4: f"Sigil Body {style}", 6: f"SigilBody-{style}", 16: "Sigil Body", 3: f"SigilBody-{style}"}.get(rec.nameID)
        if text:
            rec.string = text
    font["maxp"].recalc(font)
    font.save(out)
    have = font.getBestCmap()
    lost = [c for c in SYMBOLS + ARROW + "·×–—…−" if ord(c) not in have]
    print(out, Path(out).stat().st_size, "bytes; missing:", lost or "none")


if __name__ == "__main__":
    src, out = Path(sys.argv[1]), Path(sys.argv[2])
    for style in ("Medium", "Bold"):
        build(src / f"ProzaLibre-{style}.ttf", src / "NotoSansSymbols2-Regular.ttf", out / f"SigilBody-{style}.ttf", style)
