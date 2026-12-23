"""Paint a hero's forearms and hands as dark plate, keeping the texture's grain, and clear their glow.

  py arm_paint.py PREFIX R,G,B [KNUCKLE_R,G,B]     (PREFIX = ../models/heroes_hd/SB_Hero_<id>_HD)

Malachar (2026-12-22): his card shows dark plate and dark gauntlets on both arms. The model's forearms and hands were
painted pale grey (albedo about 66-93 against 10-20 on his armour) and read almost white in the sun; about 100 small
knuckle pieces on his right fist were bright lilac AND marked in the glow map, so the fist glowed white-lilac.
The cause of the glow is that glow mask: this clears it for the painted pieces and paints them dark like the gauntlet.

Selection: triangles whose three vertices are all weighted mostly to lowerarm_*, hand_* or a finger bone, except
pieces of a shield bound to a forearm (any forearm-weighted piece lying within 3 cm of the shield board's box: board,
frame, planks, bars, rivets, chain links). Texels
also used by any other triangle are left alone (reported); paint grows 6 texels into unused texels for mip bleed.
"""
import sys, numpy as np
from PIL import Image, ImageDraw
import glb_io as G
import shield_paint as SP

FINGERS = ("thumb", "index", "middle", "ring", "pinky")


def raster(uvs, tris, w, h, grow=1):
    im = Image.new("L", (w, h), 0); d = ImageDraw.Draw(im)
    for t in tris:
        p = [(float(uvs[v][0] * w), float(uvs[v][1] * h)) for v in t]
        d.polygon(p, fill=255, outline=255)
    m = np.asarray(im) > 0
    for _ in range(grow):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m


def dom_is_forearm(dom, vs):
    n = [dom[v] for v in vs]; return max(set(n), key=n.count).startswith("lowerarm_")


def main():
    prefix = sys.argv[1]; col = np.array([float(x) for x in sys.argv[2].split(",")])
    knuck = np.array([float(x) for x in sys.argv[3].split(",")]) if len(sys.argv) > 3 else col
    H = G.Hero(prefix + ".glb"); F = H.F; UV = H.UV
    dom = [H.jnames[H.J[v][int(np.argmax(H.W[v]))]] for v in range(len(H.V))]
    arm = np.array([d.startswith(("lowerarm_", "hand_")) or d.startswith(FINGERS) for d in dom])
    sel = arm[F].all(1)
    try:
        fl, parts = SP.parts(H, H.V, F)
        bv = H.V[np.unique(F[fl == parts["board"][0]])]; lo, hi = bv.min(0) - 0.03, bv.max(0) + 0.03
        for c in np.unique(fl[sel]):
            vs = np.unique(F[fl == c])
            if dom_is_forearm(dom, vs) and ((H.V[vs] > lo) & (H.V[vs] < hi)).all(1).mean() >= 0.9: sel[fl == c] = False
    except SystemExit:
        pass   # no shield on a forearm
    alb = np.asarray(Image.open(prefix + "_albedo.jpg").convert("RGB"), float); th, tw = alb.shape[:2]
    glow_img = Image.open(prefix + "_glow.png"); glow = np.asarray(glow_img).copy(); gh, gw = glow.shape[:2]
    gsel = np.zeros(len(F), bool)   # painted triangles that sample the glow mask (the knuckle pieces)
    for i in np.nonzero(sel)[0]:
        u = UV[F[i]]; x = np.clip((u[:, 0] * gw).astype(int), 0, gw - 1); y = np.clip((u[:, 1] * gh).astype(int), 0, gh - 1)
        if glow[y, x, :3].max() > 20: gsel[i] = True
    paint = raster(UV, F[sel & ~gsel], tw, th); kn = raster(UV, F[gsel], tw, th); rest = raster(UV, F[~sel], tw, th)
    shared = (paint | kn) & rest
    print(f"arm triangles {sel.sum()} (knuckles {gsel.sum()}), texels painted {(paint & ~rest).sum()} + knuckles {(kn & ~rest).sum()}, "
          f"shared with other pieces and left alone {shared.sum()}")
    lum = alb.mean(-1); out = alb.copy()
    for m, c in ((paint & ~rest & ~kn, col), (kn & ~rest, knuck)):
        if not m.any(): continue
        g = np.clip(lum[m] / max(np.median(lum[m]), 1), 0.8, 1.2)[:, None]
        out[m] = c * g
    used = raster(UV, F, tw, th, grow=0); grown = (paint | kn) & ~rest
    for _ in range(6):   # pad into texels no triangle uses
        nb = grown | np.roll(grown, 1, 0) | np.roll(grown, -1, 0) | np.roll(grown, 1, 1) | np.roll(grown, -1, 1)
        new = nb & ~grown & ~used
        if not new.any(): break
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            src = np.roll(grown, (dy, dx), (0, 1)) & new
            out[src] = np.roll(out, (dy, dx), (0, 1))[src]
        grown = grown | new
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(prefix + "_albedo.jpg", quality=95)
    gk = raster(UV, F[gsel], gw, gh); gr = raster(UV, F[~sel], gw, gh)
    clear = gk & ~gr
    glow[clear, :3] = 0
    Image.fromarray(glow, glow_img.mode).save(prefix + "_glow.png")
    print(f"glow texels cleared {clear.sum()} (left: {(gk & gr).sum()} shared)")


if __name__ == "__main__":
    main()
