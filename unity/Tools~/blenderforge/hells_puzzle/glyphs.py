"""Hell's Puzzle glyph set: invented Sigilbound glyphs built from circles, arcs, dots, small triangles and short
spirals. Rules: not letters, not runes of a real alphabet, not religious/astrological/alchemical symbols (so no
circle with a centred dot, no eye-in-triangle, no crescent, no cross/star). Coordinates in a unit square [-1, 1]."""
import math
from PIL import Image, ImageDraw

def _arc(cx, cy, r, a0, a1, n=24):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def _tri(cx, cy, r, up=True):
    s = -1 if up else 1
    return [(cx + r * math.cos(math.radians(a)), cy + s * r * math.sin(math.radians(a))) for a in (90, 210, 330, 90)]

def _spiral(cx, cy, r, turns=1.5, n=60):
    return [(cx + r * (i / n) * math.cos(2 * math.pi * turns * i / n), cy + r * (i / n) * math.sin(2 * math.pi * turns * i / n)) for i in range(n + 1)]

# each glyph: list of ("line", pts) / ("dot", (x, y, r)); y down
GLYPHS = {
    "ember_ladder": [("line", _arc(0, -0.25, 0.32, 0, 360)), ("line", [(-0.35, 0.25), (0.35, 0.25)]), ("line", [(-0.25, 0.45), (0.25, 0.45)]), ("line", [(-0.15, 0.65), (0.15, 0.65)])],
    "split_ring": [("line", _arc(0, 0, 0.55, 20, 160)), ("line", _arc(0, 0, 0.55, 200, 340)), ("dot", (0.78, 0, 0.09)), ("dot", (-0.78, 0, 0.09))],
    "orbit": [("line", _arc(-0.1, 0.05, 0.2, 0, 360)), ("line", _arc(-0.1, 0.05, 0.6, -150, 60)), ("dot", (-0.1 + 0.6 * math.cos(math.radians(-150)), 0.05 + 0.6 * math.sin(math.radians(-150)), 0.09)), ("dot", (-0.1 + 0.6 * math.cos(math.radians(60)), 0.05 + 0.6 * math.sin(math.radians(60)), 0.09))],
    "twin_chevron": [("line", [(-0.35, -0.5), (0.1, 0), (-0.35, 0.5)]), ("line", [(0.05, -0.5), (0.5, 0), (0.05, 0.5)]), ("line", _arc(-0.62, 0, 0.13, 0, 360))],
    "chain_rings": [("line", _arc(-0.5, 0.1, 0.17, 0, 360)), ("line", _arc(0, 0.1, 0.17, 0, 360)), ("line", _arc(0.5, 0.1, 0.17, 0, 360)), ("line", [(-0.33, 0.1), (-0.17, 0.1)]), ("line", [(0.17, 0.1), (0.33, 0.1)]), ("dot", (0, -0.35, 0.09))],
    "tri_ring_tri": [("line", _tri(-0.45, -0.02, 0.24, True)), ("line", _arc(0, -0.05, 0.14, 0, 360)), ("line", _tri(0.45, -0.02, 0.24, True)), ("line", [(-0.75, 0.3), (0.75, 0.3)]), ("dot", (0, 0.55, 0.08))],
    "coil": [("line", _spiral(0.05, -0.05, 0.55)), ("dot", (-0.6, 0.55, 0.09))],
    "ring_bar": [("line", _arc(0.1, 0.15, 0.42, 0, 360)), ("line", [(-0.55, -0.4), (0.65, -0.4)]), ("dot", (-0.12, 0.32, 0.08))],
    "step_arcs": [("line", _arc(-0.2, 0.2, 0.45, 180, 270)), ("line", _arc(0.2, -0.2, 0.45, 0, 90)), ("line", [(-0.2, -0.25), (0.2, 0.25)]), ("dot", (-0.55, -0.5, 0.08)), ("dot", (0.55, 0.5, 0.08))],
    "dot_kite": [("dot", (0, -0.55, 0.09)), ("dot", (-0.4, 0, 0.09)), ("dot", (0.4, 0, 0.09)), ("line", _arc(0, 0.5, 0.18, 0, 360)), ("line", [(0, -0.4), (0, 0.3)])],
    "tri_chain": [("line", _tri(-0.5, 0, 0.22, True)), ("line", _tri(0, 0, 0.22, False)), ("line", _tri(0.5, 0, 0.22, True)), ("line", [(-0.7, 0.4), (0.7, 0.4)])],
}
ORDER = list(GLYPHS)

def render(name, size=256, width=None, ink=(52, 36, 28, 255), margin=0.0):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    w = width or max(2, size // 26)
    k = size / 2 * (1 - margin)
    P = lambda x, y: (size / 2 + x * k, size / 2 + y * k)
    for kind, data in GLYPHS[name]:
        if kind == "line":
            pts = [P(*p) for p in data]; d.line(pts, fill=ink, width=w, joint="curve")
            for p in (pts[0], pts[-1]): d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=ink)
        else:
            x, y, r = data; c = P(x, y); rr = r * k; d.ellipse([c[0] - rr, c[1] - rr, c[0] + rr, c[1] + rr], fill=ink)
    return im

if __name__ == "__main__":
    import sys
    sheet = Image.new("RGB", (6 * 160, 2 * 160), (222, 210, 186))
    for i, n in enumerate(ORDER):
        sheet.paste(render(n, 140), (10 + (i % 6) * 160, 10 + (i // 6) * 160), render(n, 140))
    sheet.save(sys.argv[1])
