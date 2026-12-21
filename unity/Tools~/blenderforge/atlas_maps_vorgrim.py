"""Vorgrim v3: the glow and metal maps for his whole atlas (character TD, 2026-12-21).

    python atlas_maps_vorgrim.py ACC_DIR BODY_MAT.png        (python with numpy, scipy, Pillow)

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
p = alb[:, x0:]; r, g, b = p[..., 0], p[..., 1], p[..., 2]; mx = p.max(2); mn = p.min(2); sat = (mx - mn) / np.maximum(mx, 1); lum = p @ np.array([0.299, 0.587, 0.114], np.float32)
lava = (r > 170) & (g > 80) & (b < 0.62 * g + 10) & (sat > 0.5) & (r > g)   # orange-yellow: sword cracks, cape embers (the tail's red has g < 80)
part_glow = ndi.gaussian_filter(np.where(lava, 28 + 30 * np.clip((lum - 120) / 80, 0, 1), 0).astype(np.float32), 1.5)
glow[:, x0:] = np.maximum(glow[:, x0:], part_glow)
Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).convert("RGB").resize(g0.size, Image.LANCZOS).save(gp)
mat = np.zeros((H // 4, W // 4, 3), np.float32); mat[..., 1] = 90
bm = np.asarray(Image.open(body_mat).convert("RGB").resize((x0 // 4, H // 4), Image.LANCZOS)).astype(np.float32); mat[:, :x0 // 4] = bm
steel = ndi.gaussian_filter(((sat < 0.22) & (lum > 45) & (lum < 215)).astype(np.float32), 3)
# only the sword's rectangle (the top half of the parts slot): the flat grey of the unused slot below must not turn metal
top = np.zeros_like(steel); top[:H // 2] = 1; steel *= top
sm = np.asarray(Image.fromarray((steel * 255).astype(np.uint8)).resize((W // 4 - x0 // 4, H // 4), Image.LANCZOS)).astype(np.float32) / 255
mat[:, x0 // 4:, 0] = 150 * sm; mat[:, x0 // 4:, 1] = 90 + 45 * sm
# two flat levels survive PNG compression; the blurred edges are the map is halved and stepped to 10 levels (229 KB otherwise)
mat = np.asarray(Image.fromarray(np.clip(mat, 0, 255).astype(np.uint8)).resize((W // 8, H // 8), Image.BOX)).astype(np.float32)
Image.fromarray((mat / 15).round().astype(np.uint8) * 15).save(os.path.join(d, "SB_Hero_vorgrim_HD_mat.png"), optimize=True)
print(f"[atlas-maps] parts glow texels {int(lava.sum())}, sword metal share of the slot {steel.mean() * 100:.0f}%, glow {g0.size}, mat {mat.shape[1]}x{mat.shape[0]}")
