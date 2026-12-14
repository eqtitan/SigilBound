"""Brings a kit hero's armour paint to its portrait's gold, in the albedo only (technical artist, 2026-12-13, L333).

Why: Aurelia's armour (helmet, pauldrons, cuirass, arms) was painted a dark bronze (value 0.22-0.32) while her portrait
card, which is the design truth, shows bright gold. A plain brightness gain turns dark paint flat and yellow; this keeps
each texel's light/dark ratio to its piece's mean (painted edges, creases and depth stay) and moves the piece's mean to
the target gold.

Per selected piece (a position-welded island; --piece BONE_REGEX:MINFACES:MAXFACES[:SCALE], any number; SCALE multiplies the
target for that piece: front-facing broad pieces render brighter, and a lit channel that clips turns gold lemon), texels of gold/bronze
hue (HUE0-HUE1 degrees, soft 4 degrees) with saturation over SMIN (soft 0.1) are recoloured:
    new = target * clamp(L / L_piece_mean, 0.3, 1.9) ** CONTRAST, blended by the texel's gold weight,
where L is the brightness blurred by SOFT px plus DETAIL x the fine detail, and the gold weight is blurred by SOFT px
(coherent regions instead of speckle on noisy paint).
Texels of other pieces, and other colours in a selected piece (hair, skin, cloth), are untouched; texel coverage is the
piece's UV triangles grown by PAD pixels into empty atlas only, so neighbouring charts never change.

  py armour_gold.py HERO.glb ALBEDO_IN ALBEDO_OUT --target R,G,B [--piece ...] [--hue 30,52] [--smin 0.22]
                    [--contrast 1.0] [--soft 2] [--detail 0.5] [--rmax 1.9] [--metal 210] [--smooth 140] [--skip-bones REGEX] [--mat MAT_IN MAT_OUT] [--viz OUT.png]
Writes JPEG quality 82 with the "sb-tex-v1" mark (compress-textures.py's format). Re-run bake/prepare afterwards.
"""
import argparse, re
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import glb_io as g

MARK = b"sb-tex-v1"


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb"); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--target", required=True); ap.add_argument("--piece", action="append", default=[])
    ap.add_argument("--hue", default="30,52"); ap.add_argument("--smin", type=float, default=0.22)
    ap.add_argument("--contrast", type=float, default=1.0); ap.add_argument("--pad", type=int, default=4)
    ap.add_argument("--soft", type=float, default=2.0); ap.add_argument("--detail", type=float, default=0.5)
    ap.add_argument("--mat", nargs=2, metavar=("MAT_IN", "MAT_OUT"), help="also mark the recoloured gold metal in the _mat.png")
    ap.add_argument("--skip-bones", help="triangles whose dominant bone matches stay untouched (a glove on the arm piece)")
    ap.add_argument("--rmax", type=float, default=1.9, help="cap on the light ratio (painted highlight streaks become jagged white foil above ~1.4)")
    ap.add_argument("--metal", type=int, default=210, help="mask R for the recoloured gold; the shader drops 85%% of the diffuse at 255, so full metal goes peach-tan on the unlit side")
    ap.add_argument("--smooth", type=int, default=140, help="mask smoothness (G) for the gold; the shader floors the metal lobe at 0.55 (140)")
    ap.add_argument("--viz")
    a = ap.parse_args()
    target = np.array([float(x) for x in a.target.split(",")])
    h0, h1 = (float(x) for x in a.hue.split(","))
    h = g.Hero(a.glb); V, F = h.V, h.F
    wid = g.weld(V); lab = g.components(F, wid)
    dom = h.J[np.arange(len(V)), h.W.argmax(1)]
    img = Image.open(a.src).convert("RGB"); W, H = img.size
    al = np.asarray(img).astype(float) / 255
    mx = al.max(2); mn = al.min(2); sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    r, gg, b = al[..., 0], al[..., 1], al[..., 2]
    hue = np.degrees(np.arctan2(np.sqrt(3) * (gg - b), 2 * r - gg - b)) % 360
    wraw = smooth(h0 - 4, h0, hue) * (1 - smooth(h1, h1 + 4, hue)) * smooth(a.smin - 0.1, a.smin, sat)
    # coherent regions, not texel speckle: the painted noise flips single texels in and out of the hue window
    wblur = np.asarray(Image.fromarray((wraw * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(a.soft))).astype(float) / 255
    wgold = smooth(0.35, 0.65, wblur)
    luma = al @ np.array([0.3, 0.59, 0.11])
    # shading from the blurred brightness (painted edges, creases, depth), fine detail at DETAIL strength: a 3x gain
    # on noisy dark paint would otherwise turn every JPEG speck into a blotch
    lblur = np.asarray(Image.fromarray((luma * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(a.soft))).astype(float) / 255
    lshade = lblur + a.detail * (luma - lblur)
    # every piece's coverage, to keep padding off other charts
    allm = Image.new("L", (W, H), 0); da = ImageDraw.Draw(allm)
    for t in F: da.polygon([tuple(h.UV[k] * (W, H)) for k in t], fill=255)
    other_free = np.asarray(allm) == 0
    skip_rx = re.compile(a.skip_bones) if a.skip_bones else None
    specs = []
    for p in a.piece:
        f = p.split(":"); specs.append((re.compile(f[0]), int(f[1]), int(f[2]), float(f[3]) if len(f) > 3 else 1.0))
    out = al.copy(); vizm = np.zeros((H, W))
    for c in np.unique(lab):
        sel = np.where(lab == c)[0]
        vs = np.unique(F[sel]); jn = h.jnames[np.bincount(dom[vs]).argmax()]
        hit = [k for rx, lo, hi, k in specs if rx.search(jn) and lo <= len(sel) <= hi]
        if not hit: continue
        scale = hit[0]
        m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
        skip = Image.new("L", (W, H), 0); dk = ImageDraw.Draw(skip)
        for t in F[sel]:
            tb = h.jnames[np.bincount(dom[t]).argmax()]
            (dk if skip_rx and skip_rx.search(tb) else d).polygon([tuple(h.UV[k] * (W, H)) for k in t], fill=255)
        core = (np.asarray(m) > 0) & ~(np.asarray(skip) > 0)
        grown = np.asarray(m.filter(ImageFilter.MaxFilter(2 * a.pad + 1))) > 0
        M = core | (grown & other_free & ~(np.asarray(skip.filter(ImageFilter.MaxFilter(3))) > 0))
        w = wgold * M
        if w[core].sum() < 1: continue
        Lm = (lshade * w)[core].sum() / w[core].sum()
        ratio = np.clip(lshade / max(Lm, 1e-3), 0.3, a.rmax) ** a.contrast
        new = target[None, None, :] * scale / 255 * ratio[..., None]
        out = out * (1 - w[..., None]) + np.clip(new, 0, 1) * w[..., None]
        vizm = np.maximum(vizm, w)
        print(f"{jn:12s} faces {len(sel):5d} texels {int(core.sum()):6d} gold share {w[core].mean():.2f} mean luma {Lm*255:.0f} -> {(target@[.3,.59,.11]):.0f}")
    Image.fromarray((out * 255).round().astype(np.uint8)).save(a.dst, "JPEG", quality=82, optimize=True, progressive=True, comment=MARK)
    if a.mat:
        # the same weight marks the gold metal (gold_trim_map.py's values: R 210 metal, G 215 smooth on bright gold, 170 on
        # darker): shine covers exactly the recoloured armour; whatever the map already marks is kept
        M = np.asarray(Image.open(a.mat[0]).convert("RGB")).copy(); MH, MW = M.shape[:2]
        wm = np.asarray(Image.fromarray((vizm * 255).astype(np.uint8)).resize((MW, MH), Image.BILINEAR)).astype(float) / 255
        lm = np.asarray(Image.fromarray((out @ np.array([0.3, 0.59, 0.11]) * 255).astype(np.uint8)).resize((MW, MH), Image.BILINEAR)) / 255
        on = wm > 0.5
        M[..., 0] = np.where(on, a.metal, M[..., 0])   # set, not max: one metal value over the whole gold set
        M[..., 1] = np.where(on, a.smooth, M[..., 1]).astype(np.uint8)   # one smoothness: a tight lobe on lumpy kit normals breaks into jagged foil
        Image.fromarray(M).save(a.mat[1])
        print(f"metal map: {(M[..., 0] > 128).mean() * 100:.1f}% of the atlas")
    if a.viz:
        v = al * (1 - vizm[..., None]) + np.array([1, 0, 1]) * vizm[..., None]
        Image.fromarray((v * 255).round().astype(np.uint8)).save(a.viz)


if __name__ == "__main__":
    main()
