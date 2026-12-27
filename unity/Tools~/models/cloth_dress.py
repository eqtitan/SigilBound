"""Repaint a hero's cape or hood by where each point sits on the body: folds that fall from the shoulders, a trimmed hem, leaves, fur.

  python cloth_dress.py ID PARTS.json HERO_STEM OUT_STEM      (PARTS.json from cloth_dress.mjs, colours from cloth_dress.json)
"""
import json, math, os, random, sys
from PIL import Image, ImageDraw

id_, parts, stem, out = sys.argv[1:5]
S = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cloth_dress.json")))[id_]; D = json.load(open(parts))
A = Image.open(stem + "_albedo.jpg").convert("RGB"); W = A.width; px = A.load(); random.seed(3)
R = [random.random() for _ in range(4096)]
def vn(x, y, s=0):                                                             # smooth noise, -1..1
    xi, yi = math.floor(x), math.floor(y); fx, fy = x - xi, y - yi; fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    g = lambda a, b: R[(a * 73 + b * 179 + s * 991) & 4095]
    return 2 * ((g(xi, yi) * (1 - fx) + g(xi + 1, yi) * fx) * (1 - fy) + (g(xi, yi + 1) * (1 - fx) + g(xi + 1, yi + 1) * fx) * fy) - 1
keep = Image.new("L", (W, W)); K = ImageDraw.Draw(keep)                         # what the rest of the hero uses stays as it is
for t in D["other"]: K.polygon([(t[i * 2] * W, t[i * 2 + 1] * W) for i in range(3)], fill=255)
keep = keep.load(); old = A.copy().load(); done = Image.new("L", (W, W)); dp = done.load()
def leaves(u, v, size):                                                        # rows of overlapping leaves; u round the body, v down, metres
    best = None
    for q in range(2, -1, -1):
        row = math.floor(v / size) + q - 1; a = u / size + .5 * (row % 2) + .18 * vn(row, 7); c = math.floor(a); fx = a - c - .5; fy = v / size - row
        if 0 <= fy < 1.75:
            half = .56 * math.sin(math.pi * min(1, (fy / 1.75) * .72 + .28)) ** .8
            if abs(fx) < half: best = (fx, fy / 1.75, half, R[(c * 31 + row * 57) & 4095]); break
    return best
for s, tris in zip(S, D["parts"]):
    if not tris: raise SystemExit(f"{id_}: nothing matches {s['as']}")
    lo = min(t[i * 6 + 3] for t in tris for i in range(3)); hi = max(t[i * 6 + 3] for t in tris for i in range(3)); base, trim = s["color"], s["trim"]
    half = {}                                                                  # how far the front border of the cloth comes forward at each height
    for t in tris:
        for i in range(3): k = int(t[i * 6 + 3] * 40); half[k] = max(half.get(k, -9), t[i * 6 + 4])
    soft = {}
    for q in half: v = sorted(half.get(q + d, half[q]) for d in range(-5, 6)); soft[q] = sum(v[3:8]) / 5      # without the odd bump
    def shade(x, y, z, n, o):
        r = math.atan2(x, -(z - .02)) if s.get("hood") else x / .24; yq = y * 40 - .5; q0 = math.floor(yq); w0, w1 = (soft.get(q0 + e, .1) for e in (0, 1)); wide = w0 + (w1 - w0) * (yq - q0); down = (hi - y) / (hi - lo)
        if s["as"] == "lid": l = sum(o) / 3; return o if l < 150 else tuple(c * (1 + .12 * math.sin(math.hypot(x * 300, z * 300)) + .1 * vn(x * 160, z * 160)) for c in base)
        if s["as"] in ("hair", "scalp"):                                       # strands from the crown down; the scalp only above the hairline
            if s["as"] == "scalp" and y < 1.665 + max(0, z + .01) * .72: return o
            q = math.atan2(x, z + .02); f = .5 + .3 * vn(q * 26, y * 14) + .3 * vn(q * 70, y * 22, 3); k = .92 + .16 * vn(x * 40, z * 40); return tuple((b + (t - b) * f) * k for b, t in zip(base, trim))
        a = r + .12 * vn(r * 2, y * 5, 1); fold = math.sin(a * 11 + .8 * vn(1, y * 4, 2)) * .6 + math.sin(a * 23 + 2) * .25
        k = 1 + (.3 * down + .06) * fold + .1 * vn(x * 30, y * 30) + .06 * vn(x * 160, y * 160) - .1 * down; col = base; edge = min(y - lo, 9 if s.get("hood") else max(.001, wide - z) if y < hi - .16 else 9)
        inside = z > -.02 and n > .2 and not s.get("hood") and y < hi - .14
        if s["as"] == "leaves" and not inside:
            f = leaves(r * .17 if s.get("hood") else x * (1 + .5 * (1 - down)), -y, .042)
            if f: fx, fy, hw, q = f; col = [b + (t - b) * (q * .9) for b, t in zip(base, trim)]; k = k * .55 + .45; k *= (.62 + .5 * fy) * (1 - .55 * max(0, abs(fx) / hw - .72) / .28) * (1.22 if abs(fx) < .035 else 1) * (1 + .1 * math.sin((fy * 26 + abs(fx) * 20)))
            else: k *= .4
        elif s["as"].startswith("fur"):
            rim = edge < .055 or (s["as"] == "fur" and y > hi - .07) or (s["as"] == "furhood" and (z > .02 or y < lo + .05))
            if rim: col = trim; k = .86 + .2 * vn(x * 260, y * 90) + .16 * vn(x * 70 + 5, y * 60)
        elif edge < .03: col = trim; k = (.95 + .16 * fold + .1 * vn(x * 200, y * 200)) * (.6 if edge > .025 else 1.12 if .012 < edge < .017 else 1)
        elif edge < .036: k *= .6
        if inside: k *= .62
        return tuple(c * k for c in col)
    for t in tris:
        p = [(t[i * 6] * W, t[i * 6 + 1] * W, t[i * 6 + 2:i * 6 + 6]) for i in range(3)]; (ax, ay, a), (bx, by, b), (cx, cy, c) = p; det = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(det) < 1e-9: continue
        for y in range(max(0, int(min(ay, by, cy)) - 2), min(W, int(max(ay, by, cy)) + 3)):
            for x in range(max(0, int(min(ax, bx, cx)) - 2), min(W, int(max(ax, bx, cx)) + 3)):
                X, Y = x + .5, y + .5; u = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / det; v = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / det; w = 1 - u - v; m = min(u, v, w)
                if m < 0:                                                      # a two-pixel margin round each island
                    if keep[x, y] or dp[x, y] == 255: continue
                    l = math.sqrt(abs(det)); d = -m * abs(det) / max(1, math.hypot(ax - bx, ay - by), math.hypot(bx - cx, by - cy), math.hypot(cx - ax, cy - ay))
                    if d > 1.6 or (dp[x, y] and dp[x, y] >= 200 - int(d * 50)): continue
                    dp[x, y] = 200 - int(d * 50)
                elif keep[x, y] and s["as"] == "lid": continue
                else: dp[x, y] = 255
                q = shade(*[u * a[i] + v * b[i] + w * c[i] for i in range(4)], old[x, y]); px[x, y] = tuple(int(max(0, min(255, k))) for k in q)
A.save(out + "_albedo.jpg", quality=84, comment=b"sb-tex-v1", optimize=True); print(id_, "painted")
