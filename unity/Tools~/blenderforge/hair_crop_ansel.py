"""hair_crop_ansel.py HERO.glb ALBEDO_IN ALBEDO_OUT [--debug DBG.png]  - Ansel's thin cropped hair from his card (2026-12-20).

The real-build head close-ups (runs 50595230408 / 50595134761) showed him fully bald (only the L433 crown tuft), while his
portrait card has thin, close-cropped dark hair: a slightly receding front, a little temple recess, cut above the ears and
down to the nape. Cropped that short, hair sits flush on the scalp, so it is paint, not a new mesh part, and needs no
spring chain (L039 chains are for hair that swings).

Every albedo texel of the head (bind pose, y up, facing +z) gets a hair weight from its height above a hairline that runs
round the head: HL gives the hairline height at each azimuth from the front (az measured round the skull centre C).
The weight ramps over FEATHER (a soft, slightly broken hairline: the ramp is jittered by a fine 3D noise), ears are left
skin (|x| > EAR_X below EAR_TOP), and the colour is the card's dark brown with a fine grain (cropped hair reads as dense
stubble, not strands) and a slightly lighter, sparser fringe right at the hairline. Mesh and UVs are read only.
"""
import sys
import numpy as np
from PIL import Image
import glb_io as G

C = np.array([0.0, 0.030])                         # skull centre (x, z) for the azimuth
HL = [(0, 1.800), (20, 1.797), (40, 1.786), (55, 1.776), (70, 1.760), (90, 1.742), (110, 1.722), (135, 1.698), (160, 1.680), (180, 1.674)]
FEATHER, JIT = 0.0055, 0.0025                      # hairline ramp and its jitter (m)
EAR_X, EAR_TOP = 0.081, 1.742
BACK_Z = -0.095                                    # the skull's back is at z ~ -0.07; the cowl rim at -0.16
HAIR = np.array([42, 33, 29], np.float32)
COVER = 0.90                                       # skin shows through cropped hair a little
GRAIN = 0.16                                       # +- brightness grain inside the hair

args = sys.argv[1:]; dbg = None
if "--debug" in args: i = args.index("--debug"); dbg = args[i + 1]; del args[i:i + 2]
glb, src, dst = args
j, b = G.load(glb); p = j["meshes"][0]["primitives"][0]
F = G.acc(j, b, p["indices"]).reshape(-1, 3).astype(int); P = G.acc(j, b, p["attributes"]["POSITION"]).astype(float)
U = G.acc(j, b, p["attributes"]["TEXCOORD_0"]).astype(float)
alb = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); H, W = alb.shape[:2]
cen = P[F].mean(1)
sel = np.where((cen[:, 1] > 1.62) & (np.abs(cen[:, 0]) < 0.16) & (cen[:, 2] > -0.25) & (cen[:, 2] < 0.16))[0]
YS, XS, POS = [], [], []
for t in sel:
    uv = U[F[t]] * [W, H] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W - 1) + 1), np.arange(max(y0, 0), min(y1, H - 1) + 1)); xs = xs.ravel(); ys = ys.ravel()
    a, bq, c = uv; den = (bq[1] - c[1]) * (a[0] - c[0]) + (c[0] - bq[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: continue
    l1 = ((bq[1] - c[1]) * (xs - c[0]) + (c[0] - bq[0]) * (ys - c[1])) / den
    l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.08) & (l2 >= -0.08) & (l3 >= -0.08)          # a little past the edge: the gutter follows its face
    YS.append(ys[m]); XS.append(xs[m]); POS.append(np.c_[l1[m], l2[m], l3[m]] @ P[F[t]])
ys, xs, pos = np.concatenate(YS), np.concatenate(XS), np.concatenate(POS)
key = ys * W + xs; _, first = np.unique(key, return_index=True); ys, xs, pos = ys[first], xs[first], pos[first]

def noise3(q, scale, seed):
    """smooth value noise in [0, 1] at a 3D point set (trilinear over a hashed lattice)"""
    g = q / scale; i0 = np.floor(g).astype(np.int64); f = g - i0; f = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                k = (i0 + [dx, dy, dz]) @ np.array([73856093, 19349663, 83492791]) ^ seed
                h = ((k * 2654435761) % 4294967296) / 4294967296.0
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                out = out + w * h
    return out

az = np.degrees(np.abs(np.arctan2(pos[:, 0] - C[0], pos[:, 2] - C[1])))
hl = np.interp(az, [a for a, _ in HL], [h for _, h in HL])
hl = hl + (noise3(pos, 0.004, 11) - 0.5) * 2 * JIT
wgt = np.clip((pos[:, 1] - hl) / FEATHER + 0.5, 0, 1)
ear = (np.abs(pos[:, 0]) > EAR_X) & (pos[:, 1] < EAR_TOP)
wgt[ear] = 0
rng = np.random.default_rng(7)
gm = np.zeros((H, W), np.float32); gm[ys, xs] = rng.random(len(ys)) - 0.5
from scipy import ndimage
gm = ndimage.gaussian_filter(gm, 0.6) * 2.2
grain = 1 + gm[ys, xs] * 2 * GRAIN
fringe = np.clip(1 - np.abs(wgt - 0.5) * 2, 0, 1)             # 1 at the middle of the ramp
hair = HAIR[None] * grain[:, None] * (1 + 0.35 * fringe)[:, None]
col = alb[ys, xs]
# skin and scalp only: the cowl (yellow, b < 0.38 r) and the robe red behind the head keep their paint
skinlike = (col[:, 2] > 0.38 * col[:, 0]) & ~((col[:, 0] > 1.7 * col[:, 1]) & (col[:, 0] > 60))
wgt[~skinlike] = 0
wgt[pos[:, 2] < BACK_Z] = 0                              # the cowl's rim behind the skull
cl = col @ np.array([0.2126, 0.7152, 0.0722], np.float32)
a_ = wgt ** 1.3 * np.where((cl < 115) | (pos[:, 1] > 1.79), 1.0, COVER)   # the old L433 crown tuft (y > 1.79) is covered fully
new = col * (1 - a_[:, None]) + hair * a_[:, None]
out = alb.copy(); out[ys, xs] = new
# gutter: texels no face covers within GUT px of a hair texel take the nearest hair texel (else the mip-2 hue blur pulls the
# old skin from the gutter into the hair along every UV seam: orange flecks in lines)
GUT = 4
covall = np.zeros((H, W), bool)
for t in range(len(F)):
    uv = U[F[t]] * [W, H] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xx, yy = np.meshgrid(np.arange(max(x0, 0), min(x1, W - 1) + 1), np.arange(max(y0, 0), min(y1, H - 1) + 1)); xx = xx.ravel(); yy = yy.ravel()
    a, bq, c = uv; den = (bq[1] - c[1]) * (a[0] - c[0]) + (c[0] - bq[0]) * (a[1] - c[1])
    if abs(den) < 1e-12: continue
    l1 = ((bq[1] - c[1]) * (xx - c[0]) + (c[0] - bq[0]) * (yy - c[1])) / den
    l2 = ((c[1] - a[1]) * (xx - c[0]) + (a[0] - c[0]) * (yy - c[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= 0) & (l2 >= 0) & (l3 >= 0); covall[yy[m], xx[m]] = True
hm = np.zeros((H, W), bool); hm[ys[a_ > 0.5], xs[a_ > 0.5]] = True
dist, (iy, ix) = ndimage.distance_transform_edt(~hm, return_indices=True)
gut = ~covall & ~hm & (dist <= GUT)
out[gut] = out[iy[gut], ix[gut]]
print(f"gutter round the hair: {int(gut.sum())} texels")
print(f"{len(ys)} head texels; hair {int((wgt > 0.5).sum())} (full {int((wgt >= 1).sum())}), hairline ramp {int(((wgt > 0) & (wgt < 1)).sum())}, ears kept {int(ear.sum())}")
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(dst, quality=95)
if dbg:
    d = out.copy(); d[ys[(wgt > 0) & (wgt < 1)], xs[(wgt > 0) & (wgt < 1)]] = [0, 255, 0]
    Image.fromarray(d.clip(0, 255).astype(np.uint8)).save(dbg)
