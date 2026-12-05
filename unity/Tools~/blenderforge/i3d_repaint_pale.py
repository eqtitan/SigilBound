"""Repaint the pale side an image-to-3D generator guessed for the part of a character the front image could not show
(Holt remodel 2026-12-03: TRELLIS painted his hidden right side and the back of his fur pelt pale grey, L098).

    python i3d_repaint_pale.py CLEAN.blend OUT.blend --box X0 X1 Y0 Y1 Z0 Z1 [--box ...] [--keep X0 X1 Y0 Y1 Z0 Z1 ...]
        [--vmin 0.5] [--smax 0.25] [--ref X0 X1 Y0 Y1 Z0 Z1] [--ref-all] [--dark VMAX]
    --dark VMAX repaints the near-black guess instead (Odo's hood back); --hot VMAX the red wash a generator guessed for a
    molten character's hidden back (Marrow, R1), keeping the brighter crack lines; --ref-all takes the target from every ref texel
    (a pale target such as Barley's cream fleece, which the saturation filter would otherwise drop).

Faces whose centre is inside any --box (Blender coords of the cleaned mesh: x = the character's left, -y = front, z up)
and outside every --keep box have their UV triangles masked; inside the mask, texels with value >= vmin and saturation
<= smax (pale grey-white) take the median colour of the --ref box's texels (the fur seen in the front image), scaled by
the texel's own brightness relative to the pale texels' median, so the generator's shading and fur strokes stay. The
packed texture is rewritten in OUT.blend; nothing else changes. Run it between i3d_prep.py and i3d_rig.py.
"""
import sys, argparse, colorsys
import bpy
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def boxes(v):
    return [tuple(float(x) for x in v[i:i + 6]) for i in range(0, len(v), 6)]


def inside(c, b):
    return b[0] <= c.x <= b[1] and b[2] <= c.y <= b[3] and b[4] <= c.z <= b[5]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    ap = argparse.ArgumentParser()
    ap.add_argument("src"); ap.add_argument("out")
    ap.add_argument("--box", nargs=6, action="append", required=True); ap.add_argument("--keep", nargs=6, action="append", default=[])
    ap.add_argument("--ref", nargs=6, required=True); ap.add_argument("--vmin", type=float, default=0.5); ap.add_argument("--smax", type=float, default=0.25)
    ap.add_argument("--dark", type=float, default=None, help="dark mode: repaint texels with value <= DARK instead (a back guessed near-black)")
    ap.add_argument("--green", action="store_true", help="target = median of the ref texels whose green beats red and blue (a green hood among skin and straps)")
    ap.add_argument("--hot", type=float, default=None, help="hot mode: repaint red-washed texels (red over 1.35x green and blue) whose value is <= HOT; brighter crack lines above HOT stay (Marrow's back, R1 2026-12-04)")
    ap.add_argument("--ref-all", action="store_true", help="target = median of every --ref texel (a pale target colour such as cream fleece)")
    a = ap.parse_args(argv)
    bx = [tuple(map(float, b)) for b in a.box]; kp = [tuple(map(float, b)) for b in a.keep]; rf = tuple(map(float, a.ref))
    bpy.ops.wm.open_mainfile(filepath=a.src)
    o = bpy.data.objects["Body"]; me = o.data; mw = o.matrix_world
    img = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
    W, H = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)   # bottom row first (Blender)
    uvl = me.uv_layers.active.data
    mk = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mk)
    ref = Image.new("L", (W, H), 0); drr = ImageDraw.Draw(ref)
    n_sel = 0
    for p in me.polygons:
        c = mw @ p.center
        tri = [(uvl[l].uv[0] * W, uvl[l].uv[1] * H) for l in p.loop_indices]   # pixel rows bottom-up, like px
        if inside(c, rf): drr.polygon(tri, fill=255)
        if any(inside(c, b) for b in bx) and not any(inside(c, b) for b in kp):
            dr.polygon(tri, fill=255); n_sel += 1
    # grown by a few texels: the island rims hold the same pale guess and bleed into the seams under filtering
    m = np.asarray(mk.filter(ImageFilter.MaxFilter(7))) > 0; r = np.asarray(ref) > 0
    rgb = px[:, :, :3]
    mx = rgb.max(2); mn = rgb.min(2); sat = np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0)
    pale = (m & (mx <= a.dark)) if a.dark is not None else (m & (mx >= a.vmin) & (sat <= a.smax))
    if a.hot is not None:
        pale = m & (rgb[:, :, 0] > 1.35 * rgb[:, :, 1]) & (rgb[:, :, 0] > 1.35 * rgb[:, :, 2]) & (mx <= a.hot)
    if not r.any() or not pale.any(): sys.exit(f"nothing to do: ref texels {int(r.sum())}, pale texels {int(pale.sum())}")
    good = r if a.ref_all else (r & (sat > a.smax))
    if a.green: good = r & (rgb[:, :, 1] > rgb[:, :, 0] * 1.05) & (rgb[:, :, 1] > rgb[:, :, 2] * 1.05)
    tgt = np.median(rgb[good], axis=0); tv = float(tgt.max()); pv = float(np.median(mx[pale]))
    k = (mx[pale] / pv)[:, None]
    if a.hot is not None: k = np.clip(0.8 + 0.4 * (mx[pale] / max(pv, 1e-6) - 1.0), 0.6, 1.2)[:, None]   # keep strokes at the stone's level
    if a.dark is not None: k = np.clip(0.75 + 0.5 * (mx[pale] / max(pv, 1e-6) - 1.0), 0.5, 1.2)[:, None]   # keep strokes, lift to the front's level
    rgb[pale] = np.clip(tgt[None, :] * k * min(1.0, 0.9 * tv / max(tv, 1e-6)), 0, 1)
    px[:, :, :3] = rgb
    img.pixels[:] = px.ravel().tolist(); img.pack()
    bpy.ops.wm.save_as_mainfile(filepath=a.out)
    print(f"[repaint] {n_sel} faces masked, {int(pale.sum())} pale texels -> rgb {np.round(tgt * 255).astype(int).tolist()} (ref {int(good.sum())} texels)")


if __name__ == "__main__":
    main()
