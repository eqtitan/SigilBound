"""Ambrose's sleeve tops (regen worker A, 2026-12-18): TRELLIS-2 painted black and white streaks on the upper arms where the
shoulder cape hid them in the generated A-pose; they read as torn cloth below the cape edge once the arms hang (Idle, menu).
Texels of the faces in the region whose brightness is far from the sleeve's median are replaced by the mean of the good
texels around them (normalised blur), so the sleeve's own shading stays.

    bpyenv python repaint_ambrose.py -- PREP/ambrose_clean.blend ALBEDO_IN.jpg ALBEDO_OUT.jpg"""
import bpy, sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
argv = sys.argv[sys.argv.index("--") + 1:]
src, ain, aout = argv
bpy.ops.wm.open_mainfile(filepath=src)
ob = bpy.data.objects["Body"]; me = ob.data; mw = ob.matrix_world; uv = me.uv_layers.active.data
im = Image.open(ain).convert("RGB"); W, H = im.size
from mathutils import Vector
SH, EL = Vector((0.29, 0.03, 1.44)), Vector((0.44, 0.07, 1.21))   # left shoulder and elbow (i3d_landmarks_hero_ambrose)
def region(c):   # the upper-arm sleeve tube (not the shoulder cape over it, which sits further out), both sides, A-pose
    q = Vector((abs(c.x), c.y, c.z)); ab = EL - SH; t = max(0.0, min(1.0, (q - SH).dot(ab) / ab.length_squared))
    return (q - (SH + ab * t)).length < 0.16 and t < 0.92 and abs(c.x) > 0.30
mk = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mk); n = 0
for p in me.polygons:
    if not region(mw @ p.center): continue
    d.polygon([(uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H) for l in p.loop_indices], fill=255); n += 1
mk = mk.filter(ImageFilter.MaxFilter(3))
A = np.asarray(im).astype(np.float32); M = np.asarray(mk) > 0
lum = A @ np.array([0.299, 0.587, 0.114], np.float32)
med = np.median(lum[M])
# texels far darker or paler than the sleeve's median (the streaks) are repainted; the blur reads only texels near the
# sleeve's own tone, so the streaks do not bleed into it
brown = (A[..., 0] > A[..., 2] + 6)   # the leather cuff and strap stay as painted
off = (lum < med - 18) | (lum > med + 22)
bad = M & off & ~brown; good = (M & ~off & ~brown).astype(np.float32)
out = A.copy()
r = 7
acc = np.asarray(Image.fromarray((A * good[..., None]).clip(0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r)).filter(ImageFilter.BoxBlur(r))).astype(np.float32)
wgt = np.asarray(Image.fromarray((good * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r)).filter(ImageFilter.BoxBlur(r))).astype(np.float32) / 255
fill = np.where(wgt[..., None] > 0.05, acc / np.maximum(wgt[..., None], 1e-3), np.median(A[good > 0], axis=0))
# blurring inside each UV island left tone steps at the island borders (patchy sleeves): one tone for the whole tube, the
# sleeve's median, mixed 25% with the blur so it is not a flat print; the baked normal/AO maps give it the folds
tone = np.median(A[good > 0], axis=0)
out[bad] = 0.6 * tone + 0.4 * fill[bad]
# soften the seams between kept and repainted texels inside the region
sm = np.asarray(Image.fromarray(out.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))).astype(np.float32)
edge = M & ~brown
out[edge] = 0.5 * out[edge] + 0.5 * sm[edge]
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(aout, quality=95)
print(f"[repaint] {n} faces, {int(M.sum())} texels in the region, median luma {med:.0f}, {int(bad.sum())} repainted -> {aout}")
