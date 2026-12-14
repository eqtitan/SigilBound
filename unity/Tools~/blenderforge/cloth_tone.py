"""Shift the colour of chosen pieces of a shipped HD hero's albedo (value, saturation, hue), e.g. to separate a cape
from armour of the same colour (L333: Aurelia's yellow cape merged with her new gold armour from behind; a golden
cream cape, value x1.0, saturation x0.8, hue +2, colour smoothed over 12 px (x1.06/x0.6 looked right in the preview but
near-white in the real build: judge pale cloth on real-build frames), keeps her yellow look and the portrait's cream/gold palette).

Pieces are position-welded islands: --piece BONE_REGEX:MINFACES:MAXFACES (any number). The UV coverage is grown 2 px
so the island edges and mip padding follow. Writes JPEG q82 with the sb-tex-v1 marker.

usage: py cloth_tone.py HERO.glb ALBEDO_IN ALBEDO_OUT --piece "^spine_03$:2000:3000" [--v 1.0] [--s 0.8] [--h 2] [--chroma-blur 12]
"""
import argparse, re, numpy as np
from PIL import Image, ImageDraw, ImageFilter
import glb_io as G


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("--piece", action="append", default=[])
    ap.add_argument("--v", type=float, default=1.0); ap.add_argument("--s", type=float, default=1.0); ap.add_argument("--h", type=float, default=0.0)
    ap.add_argument("--chroma-blur", type=float, default=0.0, help="px: smooth the colour (not the brightness) inside the pieces")
    a = ap.parse_args()
    specs = [(re.compile(p.split(":")[0]), int(p.split(":")[1]), int(p.split(":")[2])) for p in a.piece]
    h = G.Hero(a.glb); V, F = h.V, h.F
    lab = G.components(F, G.weld(V)); dom = h.J[np.arange(len(V)), h.W.argmax(1)]
    A = np.asarray(Image.open(a.src).convert("RGB")).astype(float); H, W = A.shape[:2]
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m); n = 0
    for c in np.unique(lab):
        sel = np.nonzero(lab == c)[0]; jn = h.jnames[np.bincount(dom[np.unique(F[sel])]).argmax()]
        if not any(rx.search(jn) and lo <= len(sel) <= hi for rx, lo, hi in specs): continue
        n += 1
        for t in F[sel]: d.polygon([tuple(h.UV[k] % 1.0 * (W, H)) for k in t], fill=255)
    m = np.asarray(m.filter(ImageFilter.MaxFilter(5))).astype(float)[..., None] / 255
    hsv = np.asarray(Image.fromarray(A.astype(np.uint8)).convert("HSV")).astype(float)
    hsv[..., 0] = (hsv[..., 0] + a.h / 360 * 256) % 256
    hsv[..., 1] = np.clip(hsv[..., 1] * a.s, 0, 255); hsv[..., 2] = np.clip(hsv[..., 2] * a.v, 0, 255)
    rgb = np.asarray(Image.fromarray(hsv.round().astype(np.uint8), "HSV").convert("RGB")).astype(float)
    if a.chroma_blur > 0:
        # keep the paint's light and dark (folds, wear) but smooth its colour: painted specks that hid in the old colour
        # (Aurelia's yellow cape: yellow dots down the back seam) and grey-purple JPEG noise show once a cape is paler
        L = rgb @ np.array([0.3, 0.59, 0.11]); L = np.maximum(L, 1.0)
        C = rgb / L[..., None]
        def blur(x, r=max(1, int(round(a.chroma_blur / 1.7)))):   # three box passes ~ a Gaussian of sigma CHROMA_BLUR
            for _ in range(3):
                for ax in (0, 1):
                    c = np.cumsum(np.pad(x, [(r + 1, r) if k == ax else (0, 0) for k in range(2)], mode="edge"), axis=ax)
                    x = (np.take(c, range(2 * r + 1, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
            return x
        w = m[..., 0]; den = np.maximum(blur(w), 1e-4)
        Cb = np.stack([blur(C[..., k] * w) / den for k in range(3)], -1)
        rgb = np.clip(L[..., None] * Cb, 0, 255)
    out = A * (1 - m) + rgb * m
    Image.fromarray(out.round().astype(np.uint8)).save(a.dst, "JPEG", quality=82, optimize=True, progressive=True, comment=b"sb-tex-v1")
    print(f"{n} pieces, {int((m[..., 0] > 0.5).sum())} texels -> {a.dst}")


if __name__ == "__main__":
    main()
