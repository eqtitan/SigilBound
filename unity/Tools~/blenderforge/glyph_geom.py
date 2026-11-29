"""Vector geometry for the Sam Kieth monogram: glyph outlines from real fonts (fontTools), flattened to polygons,
rendered both as SVG paths and as anti-aliased raster masks from the SAME polygons, so PNG == SVG."""
import math
import numpy as np, cv2
from PIL import Image, ImageDraw
from fontTools.ttLib import TTFont
from fontTools.pens.basePen import BasePen

FONTS = {"serif_b": "/usr/share/fonts/truetype/liberation/LiberationSerif-Bold.ttf",
         "serif": "/usr/share/fonts/truetype/liberation/LiberationSerif-Regular.ttf",
         "serif_bi": "/usr/share/fonts/truetype/freefont/FreeSerifBoldItalic.ttf",
         "caladea_b": "/usr/share/fonts/truetype/crosextra/Caladea-Bold.ttf",
         "caladea": "/usr/share/fonts/truetype/crosextra/Caladea-Regular.ttf", "freeserif": "/usr/share/fonts/truetype/freefont/FreeSerif.ttf",
         "serif_i": "/usr/share/fonts/truetype/liberation/LiberationSerif-Italic.ttf", "freeserif_i": "/usr/share/fonts/truetype/freefont/FreeSerifItalic.ttf"}
_cache = {}


class FlatPen(BasePen):
    def __init__(self, gs, steps=12):
        super().__init__(gs); self.c = []; self.cur = None; self.steps = steps
    def _moveTo(self, p): self.cur = [p]; self.c.append(self.cur)
    def _lineTo(self, p): self.cur.append(p)
    def _curveToOne(self, p1, p2, p3):
        p0 = self.cur[-1]
        for i in range(1, self.steps + 1):
            t = i / self.steps; u = 1 - t
            self.cur.append((u**3*p0[0]+3*u*u*t*p1[0]+3*u*t*t*p2[0]+t**3*p3[0], u**3*p0[1]+3*u*u*t*p1[1]+3*u*t*t*p2[1]+t**3*p3[1]))
    def _qCurveToOne(self, p1, p2):
        p0 = self.cur[-1]
        for i in range(1, self.steps + 1):
            t = i / self.steps; u = 1 - t
            self.cur.append((u*u*p0[0]+2*u*t*p1[0]+t*t*p2[0], u*u*p0[1]+2*u*t*p1[1]+t*t*p2[1]))
    def _closePath(self): pass
    def _endPath(self): pass


def font(key):
    if key not in _cache:
        f = TTFont(FONTS[key]); _cache[key] = (f, f.getGlyphSet(), f.getBestCmap(), f["head"].unitsPerEm,
                                                f["OS/2"].sCapHeight or 0.66 * f["head"].unitsPerEm)
    return _cache[key]


def glyph(key, ch):
    """contours in font units (y up) + advance width"""
    f, gs, cmap, upm, cap = font(key)
    name = cmap[ord(ch)]; p = FlatPen(gs); gs[name].draw(p)
    return [c for c in p.c if len(c) > 2], gs[name].width


def tx(contours, sx, sy, dx, dy, rot=0.0, ox=0.0, oy=0.0):
    """scale, then rotate around (ox,oy) in scaled space (rot radians, clockwise on screen), then translate"""
    cr, sr = math.cos(rot), math.sin(rot); out = []
    for c in contours:
        o = []
        for x, y in c:
            x, y = x * sx - ox, y * sy - oy
            o.append((x * cr - y * sr + dx, x * sr + y * cr + dy))
        out.append(o)
    return out


def bbox(contours):
    xs = [p[0] for c in contours for p in c]; ys = [p[1] for c in contours for p in c]
    return min(xs), min(ys), max(xs), max(ys)


def letter(key, ch, cap_h, cx, cy, slant=0.0, sx=1.0):
    """glyph scaled so its cap height == cap_h (width x sx), its bbox centred on (cx,cy), screen coords (y down)"""
    cs, adv = glyph(key, ch); capu = font(key)[4]; k = cap_h / capu
    c = tx(cs, k * sx, -k, 0, 0)
    if slant: c = [[(x - slant * y, y) for x, y in cc] for cc in c]
    x0, y0, x1, y1 = bbox(c)
    return tx(c, 1, 1, cx - (x0 + x1) / 2, cy - (y0 + y1) / 2)


def text_line(key, s, cap_h, cx, baseline, tracking=0.0):
    """a line of text centred on cx, baseline y, returns contours"""
    capu = font(key)[4]; k = cap_h / capu; gl = [glyph(key, ch) for ch in s]
    total = sum(a for _, a in gl) * k + tracking * cap_h * (len(s) - 1)
    x = cx - total / 2; out = []
    for cs, adv in gl:
        out += tx(cs, k, -k, x, baseline); x += adv * k + tracking * cap_h
    return out


def text_arc(key, s, cap_h, c, r, center_deg, top=True, tracking=0.08):
    """text on a circle: top=True reads along the top arc (letters point outward), else along the bottom (upright)"""
    capu = font(key)[4]; k = cap_h / capu; gl = [glyph(key, ch) for ch in s]
    widths = [a * k for _, a in gl]; total = sum(widths) + tracking * cap_h * (len(s) - 1)
    ang_total = total / r; a = math.radians(center_deg) - ang_total / 2; out = []
    for (cs, adv), w in zip(gl, widths):
        mid = a + (w / 2) / r
        if top:
            px, py = c[0] + r * math.sin(mid), c[1] - r * math.cos(mid); rot = mid
            g = tx(cs, k, -k, px, py, rot, w / 2, 0)
        else:
            px, py = c[0] + r * math.sin(mid), c[1] + r * math.cos(mid); rot = -mid
            g = tx(cs, k, -k, px, py, rot, w / 2, 0)  # baseline on the circle, cap line toward the centre
        out += g; a += (w + tracking * cap_h) / r
    return out


def circle(cx, cy, r, n=180):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def ring(cx, cy, r, w):
    return [circle(cx, cy, r + w / 2), circle(cx, cy, r - w / 2)[::-1]]


def poly_ring(pts_outer, pts_inner):
    return [pts_outer, pts_inner[::-1]]


def offset_poly(pts, d):
    """offset a convex-ish closed polygon outward by d (mitre)"""
    n = len(pts); out = []
    area = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n))
    s = 1 if area > 0 else -1
    for i in range(n):
        p0, p1, p2 = pts[i - 1], pts[i], pts[(i + 1) % n]
        def nrm(a, b):
            dx, dy = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dy); return (s * dy / L, -s * dx / L)
        n1, n2 = nrm(p0, p1), nrm(p1, p2); bx, by = n1[0] + n2[0], n1[1] + n2[1]; L = math.hypot(bx, by)
        bx, by = bx / L, by / L; cosh = bx * n1[0] + by * n1[1]
        out.append((p1[0] + bx * d / cosh, p1[1] + by * d / cosh))
    return out


# ---------------- raster ----------------
def mask(contours, size, scale, ss=1):
    """even-odd fill -> bool array (size x size) at `scale` px per unit"""
    m = np.zeros((size, size), np.uint8)
    for c in contours:
        im = Image.new("L", (size, size), 0)
        ImageDraw.Draw(im).polygon([(x * scale, y * scale) for x, y in c], fill=1)
        m ^= np.array(im)
    return m.astype(bool)


def dil(m, r):
    if r <= 0: return m
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * int(r) + 1, 2 * int(r) + 1))
    return cv2.dilate(m.astype(np.uint8), k).astype(bool)


def ero(m, r):
    if r <= 0: return m
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * int(r) + 1, 2 * int(r) + 1))
    return cv2.erode(m.astype(np.uint8), k).astype(bool)


def svg_path(contours, **attrs):
    d = " ".join("M" + " L".join(f"{x:.2f},{y:.2f}" for x, y in c) + " Z" for c in contours)
    a = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in attrs.items())
    return f'<path d="{d}" fill-rule="evenodd" {a}/>'
