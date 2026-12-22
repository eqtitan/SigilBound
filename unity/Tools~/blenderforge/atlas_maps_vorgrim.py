"""Vorgrim v3: the glow and metal maps for his whole atlas (character TD, 2026-12-21).

    python atlas_maps_vorgrim.py ACC_DIR BODY_MAT.png [R,G,B of the head's scales]        (python with numpy, scipy, Pillow)

It also repaints the tail's tile (scales, ridge) and cleans the cape tile's background.
accessory_attach.py lays the body's albedo and glow in the atlas's left two thirds and the parts (greatsword, cape, tail) in
the right third, where the glow is black. This adds the parts' glow (the sword's lava cracks, the embers on the cape) to
ACC_DIR/SB_Hero_vorgrim_HD_glow.png and writes SB_Hero_vorgrim_HD_mat.png (R metal, G smoothness): paint_vorgrim.py's body map
on the left, and on the right the sword's steel (grey texels; the cape, grip and tail stay matte)."""
import sys, os, numpy as np
from PIL import Image
from scipy import ndimage as ndi
d, body_mat = sys.argv[1], sys.argv[2]
alb = np.asarray(Image.open(os.path.join(d, "SB_Hero_vorgrim_HD_albedo.jpg")).convert("RGB")).astype(np.float32); H, W = alb.shape[:2]; x0 = W * 2 // 3
gp = os.path.join(d, "SB_Hero_vorgrim_HD_glow.png"); g0 = Image.open(gp).convert("L"); glow = np.asarray(g0.resize((W, H), Image.BILINEAR)).astype(np.float32).copy()
# --- the parts' paint. Tail tile (u round the tube with the ridge at u = 0, v along it): accessory_attach paints a plain
# gradient, which read as a red tube; it gets rows of overlapping scales, a darker ridge and the head's red (argv 3).
# Cape tile: the cutout's background was left as stretched pale streaks, which showed as grey patches along the hem; every
# texel outside the cloth takes the nearest cloth colour.
red = np.array([float(v) for v in (sys.argv[3] if len(sys.argv) > 3 else "108,37,37").split(",")], np.float32)
T = W // 6; ty, tx = np.mgrid[0:T, 0:T].astype(np.float32); u_ = tx / T; v_ = ty / T
# irregular overlapping scales: jittered seeds, closer together toward the tip (v = 1) and on the underside (u = 0.5), each
# texel shaded by where it sits in its nearest seed's cell (light at the scale's root, dark where the next one overlaps it)
from scipy.spatial import cKDTree
rng = np.random.default_rng(5); seeds = []; yv = 0.0
while yv < 0.86:
    sp = 0.030 - 0.017 * (yv / 0.84); nu = int(0.34 / sp); off = rng.random()
    for k in range(nu + 3):
        uu = ((k + off + rng.normal(0, 0.22)) / nu) % 1.0; uu = uu + 0.06 * np.sin(2 * np.pi * uu)   # more, smaller scales round u = 0.5
        seeds.append((uu % 1.0 * 0.34, yv + rng.normal(0, 0.3) * sp, sp * rng.uniform(0.8, 1.25)))
    yv += sp * 0.62
Sd = np.array(seeds, np.float32); S3 = np.concatenate([Sd, Sd + [0.34, 0, 0], Sd - [0.34, 0, 0]]).astype(np.float32)
Q = np.stack([u_.ravel() * 0.34, v_.ravel() * 0.84], 1); dd, ii = cKDTree(S3[:, :2]).query(Q, k=2)
rr = dd[:, 0] / S3[ii[:, 0], 2]; edge = np.clip((dd[:, 1] - dd[:, 0]) / 0.004, 0, 1); down = (Q[:, 1] - S3[ii[:, 0], 1]) / S3[ii[:, 0], 2]
shade = ((0.90 - 0.22 * down - 0.10 * rr) * (0.62 + 0.38 * edge)).reshape(T, T) * (1 + 0.06 * rng.standard_normal(len(S3))[ii[:, 0]]).reshape(T, T)
du = np.minimum(u_, 1 - u_); ridge = np.clip(1 - du / 0.07, 0, 1); belly = np.clip(1 - np.abs(u_ - 0.5) / 0.16, 0, 1)
tail = red[None, None] * (np.clip(shade, 0.4, 1.05) * (1 - 0.5 * ridge) * (1 - 0.10 * belly))[..., None]
alb[H // 2:H // 2 + T, x0 + T:x0 + 2 * T] = np.clip(tail, 0, 255)
c = alb[H // 2:H // 2 + T, x0:x0 + T]; cl = c @ np.array([0.299, 0.587, 0.114], np.float32); cs = (c.max(2) - c.min(2)) / np.maximum(c.max(2), 1)
cloth = ((cs > 0.28) & (c[..., 0] > c[..., 1])) | (cl < 42); lab, n = ndi.label(cloth)
if n:
    cloth = ndi.binary_erosion(ndi.binary_fill_holes(lab == (1 + int(np.argmax(ndi.sum(cloth, lab, range(1, n + 1)))))), iterations=2)
    cloth &= ~ndi.binary_dilation((cl > 50) & (cs < 0.45) & (np.arange(T)[:, None] > 0.78 * T), iterations=3)   # the pale background left between the hem's tongues drew grey chips along the hem
    cloth &= ~((cl > 105) & (cs < 0.30))   # pale specks of the cutout's background caught between the hem's tongues
    iy, ix = ndi.distance_transform_edt(~cloth, return_distances=False, return_indices=True); fill = c[iy, ix]; low = np.arange(T)[:, None] > 0.78 * T; below = low & (~cloth | (((fill.max(2) - fill.min(2)) / np.maximum(fill.max(2), 1)) < 0.5)); fill[below] = np.array([24, 12, 9], np.float32)   # past the tongues: burnt cloth
    ember = ndi.gaussian_filter(((fill[..., 0] > 170) & (fill[..., 1] > 80)).astype(np.float32), 1.0)[..., None]
    fill = fill * (ember + (1 - ember) * (0.66 + 0.14 * np.clip((np.arange(T)[:, None, None] / T - 0.6) / 0.3, 0, 1)))   # drew pale brown-grey in sun and near-white side on (build 50851811271)
    fill[T - 50:, T - 50:] = np.array([20, 13, 11], np.float32)   # accessory_attach's swatch for the inner side: the fill above had painted it over
    alb[H // 2:H // 2 + T, x0:x0 + T] = fill
    print(f"[atlas-maps] cape tile: {int((~cloth).sum())} background texels take the cloth's colour; tail tile repainted with scales in {red.round(0)}")
# the blade: its light edge steel drew pale grey over the whole blade in sun; the card's blade is dark with a thin light edge
p = alb[:H // 2, x0:]; bl = p @ np.array([0.299, 0.587, 0.114], np.float32); bs = (p.max(2) - p.min(2)) / np.maximum(p.max(2), 1); k = np.clip((0.40 - bs) / 0.12, 0, 1)
new = np.minimum(bl, 12 + 0.46 * bl); alb[:H // 2, x0:] = p * (1 + k * (new / np.maximum(bl, 1) - 1))[..., None]
Image.fromarray(np.clip(alb, 0, 255).astype(np.uint8)).save(os.path.join(d, "SB_Hero_vorgrim_HD_albedo.jpg"), quality=93, subsampling=0)
p = alb[:, x0:]; r, g, b = p[..., 0], p[..., 1], p[..., 2]; mx = p.max(2); mn = p.min(2); sat = (mx - mn) / np.maximum(mx, 1); lum = p @ np.array([0.299, 0.587, 0.114], np.float32)
lava = (r > 170) & (g > 80) & (b < 0.62 * g + 10) & (sat > 0.5) & (r > g)   # orange-yellow: sword cracks, cape embers (the tail's red has g < 80)
part_glow = ndi.gaussian_filter(np.where(lava, 28 + 30 * np.clip((lum - 120) / 80, 0, 1), 0).astype(np.float32), 1.5)
glow[:, x0:] = np.maximum(glow[:, x0:], part_glow)
Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).convert("RGB").resize(g0.size, Image.LANCZOS).save(gp)
mat = np.zeros((H // 4, W // 4, 3), np.float32); mat[..., 1] = 90
bm = np.asarray(Image.open(body_mat).convert("RGB").resize((x0 // 4, H // 4), Image.LANCZOS)).astype(np.float32); mat[:, :x0 // 4] = bm
steel = ndi.gaussian_filter(((sat < 0.40) & (lum < 215)).astype(np.float32), 3)
# only the sword's rectangle (the top half of the parts slot): the flat grey of the unused slot below must not turn metal
top = np.zeros_like(steel); top[:H // 2] = 1; steel *= top
sm = np.asarray(Image.fromarray((steel * 255).astype(np.uint8)).resize((W // 4 - x0 // 4, H // 4), Image.LANCZOS)).astype(np.float32) / 255
mat[:, x0 // 4:, 0] = 30 * sm; mat[:, x0 // 4:, 1] = 90 + 45 * sm
# two flat levels survive PNG compression; the blurred edges are the map is halved and stepped to 10 levels (229 KB otherwise)
mat = np.asarray(Image.fromarray(np.clip(mat, 0, 255).astype(np.uint8)).resize((W // 8, H // 8), Image.BOX)).astype(np.float32)
Image.fromarray((mat / 15).round().astype(np.uint8) * 15).save(os.path.join(d, "SB_Hero_vorgrim_HD_mat.png"), optimize=True)
print(f"[atlas-maps] parts glow texels {int(lava.sum())}, sword metal share of the slot {steel.mean() * 100:.0f}%, glow {g0.size}, mat {mat.shape[1]}x{mat.shape[0]}")
