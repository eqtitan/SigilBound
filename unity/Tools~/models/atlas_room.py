"""Free space in a hero's texture atlas, for the tools that paint a new part (shield_tile.py, hat_tile.py)."""
import json, struct
from PIL import Image, ImageDraw, ImageFilter


class Room:
    """the atlas of a model, W pixels wide: every pixel a triangle uses (and two round it) is taken"""
    def __init__(self, glb, W):
        d = open(glb, "rb").read(); n = struct.unpack("<I", d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]; p = j["meshes"][0]["primitives"][0]
        def acc(i, f, size):
            a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; s = v.get("byteStride") or size; o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
            return [struct.unpack_from(f, b, o + s * q) for q in range(a["count"])]
        uv = [(u / 65535, v / 65535) for u, v in acc(p["attributes"]["TEXCOORD_0"], "<2H", 4)]; ix = [x[0] for x in acc(p["indices"], "<H", 2)]
        self.W = W; m = Image.new("L", (W, W)); D = ImageDraw.Draw(m)
        for t in range(0, len(ix), 3): D.polygon([(uv[i][0] * W, uv[i][1] * W) for i in ix[t:t + 3]], fill=255, outline=255)
        self.m = m.filter(ImageFilter.MaxFilter(5)); self.build()

    def build(self):
        W, px = self.W, self.m.load(); self.S = [[0] * (W + 1) for _ in range(W + 1)]
        for y in range(W):
            r = 0; up, row = self.S[y], self.S[y + 1]
            for x in range(W): r += px[x, y] > 0; row[x + 1] = up[x + 1] + r

    def last(self, x, y, w, h):
        """the rightmost taken column of a window, or None when it is free"""
        a, b = self.S[y], self.S[y + h]
        if b[x + w] - a[x + w] - b[x] + a[x] == 0: return None
        lo, hi = x, x + w - 1
        while lo < hi:
            q = (lo + hi + 1) // 2
            if b[x + w] - a[x + w] - b[q] + a[q] > 0: lo = q
            else: hi = q - 1
        return lo

    def best(self, shapes, area):
        """the largest free rectangle over several shapes (width : height), up to `area` pixels"""
        got = max((self.find(a, int((area / a) ** .5)) for a in shapes), key=lambda r: r[2] * r[3] if r else 0)
        return self.mark(got)

    def take(self, asp, most):
        """the largest free rectangle of width : height = asp, at most `most` pixels high; it is taken from then on"""
        return self.mark(self.find(asp, most))

    def mark(self, r):
        if not r: raise SystemExit("no room in the atlas")
        ImageDraw.Draw(self.m).rectangle([r[0], r[1], r[0] + r[2], r[1] + r[3]], fill=255); self.build()
        return r

    def find(self, asp, most):
        lo, hi, best, W = 8, most, None, self.W
        while lo <= hi:
            h = (lo + hi) // 2; w = max(4, round(h * asp)); hit = None
            for y in range(0, W - h, 3) if w < W and h < W else ():
                x = 0
                while x < W - w:
                    r = self.last(x, y, w, h)
                    if r is None: hit = (x, y, w, h); break
                    x = r + 1
                if hit: break
            if hit: best = hit; lo = h + 1
            else: hi = h - 1
        return best
