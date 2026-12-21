"""Give a spring sheet cape its own texture patch (Leofric round 8, L454).

    py -3.13 cape_patch.py SRC.glb DST.glb TEXDIR HERO [--size 24] [--uvpx 8] [--inner-lift 1.0] [--inner-grey 0.0] [--report]

The cape's UVs shared a flat-colour patch with other parts (Leofric: 348 non-cape vertices inside the cape's UV box), so a
per-hero shader setting keyed on a UV rect (HeroModels.CalmEdgeOf, the painted shader's _CalmRect) could not single the
cape out. This finds a free square of SIZE texels (8-aligned, for the JPEG blocks) whose VERTICAL MIRROR is free as well,
so the shader can test uv and (u, 1 - v) and still touch nothing but the cape whichever way the loader flips V. It paints
the square in every map of the hero (albedo, normal, ao, glow, mat when present) with the colour at the centre of the
cape's old patch, and moves the cape's UVs (cape = vertices with sb_2x weight > 0.5) into the middle UVPX texels of it,
scaled uniformly (layout kept). Positions, normals, weights stay. Prints the box in image pixels (top-down) and in glTF
UV, for CalmEdgeOf.

--inner-lift F (round 10): a double-sided cape's inner layer (the one nearer the body, by the sign of the normal's z, as
cape_blend.py splits them) faces away from the light, so its paint read deep saturated navy beside the lit outside (Leofric
build 50584132819: a dark patch where the hem turns). Its UVs go to the bottom-left 8 px block of the square, painted with the
albedo moved --inner-grey of the way to its own grey and times F; the other maps keep the square's colour.

--albedo R,G,B (Pyrrhus): paint the albedo square this colour instead of the old patch's (the card's cape colour).
"""
import sys, os, re, argparse, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402
from PIL import Image, ImageDraw


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst"); ap.add_argument("texdir"); ap.add_argument("hero")
    ap.add_argument("--size", type=int, default=24); ap.add_argument("--uvpx", type=float, default=8.0)
    ap.add_argument("--inner-lift", type=float, default=1.0); ap.add_argument("--inner-grey", type=float, default=0.0)
    ap.add_argument("--albedo", default=None, help="R,G,B: paint the albedo square this colour instead of the old patch's")
    ap.add_argument("--report", action="store_true")
    ap.add_argument("--whole", action="store_true", help="move the whole loose piece the cape is in (after cape_yoke): a coarse sheet's collar rows lie outside the cape's UV box")
    a = ap.parse_args()
    h = G.Hero(a.src); j, binb = G.load(a.src); binb = bytearray(binb)
    m = [re.match(r"^sb_(2\d)_(\d+)$", n) for n in h.jnames]; isc = np.array([bool(x) for x in m])
    sw = sum(h.W[:, k] * isc[h.J[:, k]] for k in range(4)); cape = sw > 0.5
    inner = np.zeros(len(cape), bool)
    if a.inner_lift != 1.0 or a.inner_grey != 0.0:
        cv = np.where(cape)[0]; side = h.N[cv, 2] > 0; A, Bv = cv[side], cv[~side]
        body_z = float(np.median(h.V[:, 2]))
        if abs(h.V[A, 2].mean() - body_z) > abs(h.V[Bv, 2].mean() - body_z): A, Bv = Bv, A
        inner[A] = True
    # The cape's collar rows (less than half on the chains) sit in the same patch and share triangles with it: they move
    # too, or those triangles stretch across the atlas and sample other parts (a dotted teal line at the shoulder). So the
    # moved set grows from the cape over shared triangles, through every vertex whose UV is inside the cape's old box.
    lo0, hi0 = h.UV[cape].min(0) - 0.5 / 1024, h.UV[cape].max(0) + 0.5 / 1024   # half a texel: the collar row sits 0.00015 under it
    inbox = ((h.UV >= lo0) & (h.UV <= hi0)).all(1)
    grow = cape.copy()
    if a.whole:
        comp = G.components(h.F, G.weld(h.V)); own = np.isin(comp, np.unique(comp[cape[h.F].any(1)])); grow[h.F[own].ravel()] = True
        if (grow & ~cape).sum() > 1.5 * cape.sum() + 400: sys.exit("cape_patch --whole: the cape is joined to the body")
    while not a.whole:
        tri = grow[h.F].any(1)
        nxt = grow.copy(); nxt[h.F[tri].ravel()] = True; nxt &= inbox | cape
        if nxt.sum() == grow.sum(): break
        grow = nxt
    stretch = (grow[h.F].any(1) & ~grow[h.F].all(1)).sum()
    if a.report: print(f"  moved {grow.sum()} vertices ({cape.sum()} cape + {grow.sum() - cape.sum()} collar); triangles half in, half out {stretch}")
    cape = grow
    maps = {}
    for kind in ("albedo", "normal", "ao", "glow", "mat"):
        for ext in ("jpg", "png"):
            p = os.path.join(a.texdir, f"SB_Hero_{a.hero}_HD_{kind}.{ext}")
            if os.path.exists(p): maps[kind] = p
    S, SH = Image.open(maps["albedo"]).size   # width and height: Stormbearer's atlas is 1536 x 1024
    wh = np.array([S, SH])
    cov = Image.new("L", (S, SH), 0); d = ImageDraw.Draw(cov)
    UVp = h.UV * wh
    for f in h.F:
        if cape[f].all(): continue   # the cape's own triangles move
        d.polygon([tuple(UVp[i]) for i in f], fill=255, outline=255)
    occ = np.array(cov) > 0
    ii = np.pad(occ.cumsum(0).cumsum(1), ((1, 0), (1, 0))).astype(np.int64)
    B = a.size
    def free(y, x): return ii[y + B, x + B] - ii[y, x + B] - ii[y + B, x] + ii[y, x] == 0
    cands = [(y, x) for y in range(8, SH - B - 8, 8) for x in range(8, S - B - 8, 8)
             if free(y, x) and free(SH - y - B, x) and (y + B <= SH - y - B or y >= SH - y)]   # box and mirror apart
    if not cands: sys.exit("cape_patch: no free mirrored square of that size")
    y0, x0 = cands[0]
    old = h.UV[cape]; c = (old.min(0) + old.max(0)) / 2 * wh
    for kind, p in maps.items():
        im = Image.open(p); k, ky = im.size[0] / S, im.size[1] / SH   # maps can be smaller or larger than the albedo, or another shape
        px = im.getpixel((int(c[0] * k), int(c[1] * ky)))
        if kind == "albedo" and a.albedo:   # --albedo: the card's colour, not the old patch's (Pyrrhus, decisions/pyrrhus-cape-dark)
            px = tuple(int(t) for t in a.albedo.split(",")) + tuple(px[3:])
        ImageDraw.Draw(im).rectangle([int(x0 * k), int(y0 * ky), int((x0 + B) * k) - 1, int((y0 + B) * ky) - 1], fill=px)
        if kind == "albedo" and inner.any():
            q = np.array(px[:3], float); g = q @ np.array([0.2126, 0.7152, 0.0722])
            q = np.clip((q + (g - q) * a.inner_grey) * a.inner_lift, 0, 255).round().astype(int)
            ib = (int(x0 * k), int((y0 + 2 * B // 3) * ky), int((x0 + B // 3) * k) - 1, int((y0 + B) * ky) - 1)
            ImageDraw.Draw(im).rectangle(list(ib), fill=tuple(int(t) for t in q) + tuple(px[3:]))
            if a.report: print(f"  inner layer block {ib}: painted {tuple(int(t) for t in q)}")
        if p.endswith(".jpg"): im.save(p, quality=95)
        else: im.save(p)
        if a.report: print(f"  {kind}: painted {px}")
    lo, hi = old.min(0), old.max(0); span = float((hi - lo).max())
    sc = a.uvpx / wh / span
    mid = np.array([x0 + B / 2, y0 + B / 2]) / wh
    UV = h.UV.copy(); UV[cape] = mid + (old - (lo + hi) / 2) * sc
    if inner.any():   # the inner layer, a little smaller so bilinear filtering stays inside its 8 px block
        imid = np.array([x0 + B / 6, y0 + 5 * B / 6]) / wh
        il, ih = h.UV[inner].min(0), h.UV[inner].max(0)
        UV[inner] = imid + (h.UV[inner] - (il + ih) / 2) * np.minimum(sc, (B / 3 - 2) / wh / float((ih - il).max()))
        mixed = (inner[h.F].any(1) & ~inner[h.F].all(1)).sum()
        if a.report: print(f"  inner layer {inner.sum()} vertices; triangles joining the layers {mixed}")
    mi = next(i for i, n in enumerate(j["nodes"]) if "mesh" in n and "skin" in n)
    at = j["meshes"][j["nodes"][mi]["mesh"]]["primitives"][0]["attributes"]
    G.write_acc(binb, j, at["TEXCOORD_0"], UV); G.save(a.dst, j, binb)
    u0, v0, u1, v1 = x0 / S, y0 / SH, (x0 + B) / S, (y0 + B) / SH
    print(f"cape_patch: {cape.sum()} cape vertices -> box x {x0}..{x0 + B} y {y0}..{y0 + B} px (top-down) of {S} x {SH}; "
          f"glTF uv rect ({u0:.5f}, {v0:.5f}, {u1:.5f}, {v1:.5f}); cape uv now {UV[cape].min(0).round(5)}..{UV[cape].max(0).round(5)}")


if __name__ == "__main__":
    main()
