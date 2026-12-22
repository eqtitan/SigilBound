"""ysolde_atlas.py - fold accessory_attach's 1.5-wide atlas back to a square 1024 map (Rare band: 1024 textures).

    python ysolde_atlas.py SRC.glb SRC_albedo.jpg DST.glb DST_albedo.jpg [--box X,Y,S]

Regen-a chain heroes, 2026-12-18. accessory_attach puts the body's 1024 albedo on the left and the two handle textures
(one TRELLIS handle, mirrored for the left hand: the same picture twice) in the right third, 1536 x 1024. The body atlas
has free room between its UV islands: the largest free square (the body's UV islands rasterised, 4 px margin; --box to
force one) takes one copy of the handle texture, both handles' UVs move into it, and the map is cropped to 1024 x 1024.
Only TEXCOORD_0 changes (written in place). Run before ysolde_chain.py: the chain links take their UVs from the ring."""
import sys, os, argparse, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def free_square(F, px, py, item, margin=4):
    from PIL import ImageDraw
    from scipy import ndimage
    m = Image.new("L", (1024, 1024), 0); d = ImageDraw.Draw(m)
    for f in F:
        if not item[f].any(): d.polygon([(px[i], py[i]) for i in f], fill=255)
    free = ~ndimage.binary_dilation(np.asarray(m) > 0, iterations=margin)
    S = np.zeros((1025, 1025), np.int32)
    for y in range(1024):
        row = free[y]; up = S[y, 1:]; diag = S[y, :-1]; cur = S[y + 1]
        for x in range(1024):
            if row[x]: cur[x + 1] = 1 + min(up[x], cur[x], diag[x])
    y, x = np.unravel_index(S.argmax(), S.shape); n = int(S[y, x])
    pad = 2; return int(x - n) + pad, int(y - n) + pad, n - 2 * pad


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("alb"); ap.add_argument("dst"); ap.add_argument("dst_alb")
    ap.add_argument("--box", default="")
    a = ap.parse_args()
    im = Image.open(a.alb).convert("RGB"); AW, AH = im.size
    if (AW, AH) != (1536, 1024): sys.exit(f"expected a 1536x1024 atlas, got {im.size}")
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    UV = h.UV.copy(); px = UV[:, 0] * AW; py = UV[:, 1] * AH
    item = px >= 1024 - 0.5
    if a.box: bx, by, s = (int(x) for x in a.box.split(","))
    else: bx, by, s = free_square(h.F, px, py, item)
    slot = (py >= 512).astype(float)
    out = UV.copy()
    out[~item, 0] = px[~item] / 1024
    out[item, 0] = (bx + np.clip((px[item] - 1024) / 512, 0, 1) * s) / 1024
    out[item, 1] = (by + np.clip((py[item] - slot[item] * 512) / 512, 0, 1) * s) / 1024
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["TEXCOORD_0"], out)
    G.save(a.dst, j, binb)
    alb = im.crop((0, 0, 1024, 1024))
    alb.paste(im.crop((1024, 0, 1536, 512)).resize((s, s), Image.LANCZOS), (bx, by))
    alb.save(a.dst_alb, quality=95)
    print(f"atlas: {int(item.sum())} item verts -> {s} px box at {bx},{by}; {int((~item).sum())} body verts; 1024 x 1024")


if __name__ == "__main__":
    main()
