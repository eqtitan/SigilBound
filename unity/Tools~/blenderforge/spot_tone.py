"""Re-tone stray paint by where it lies on the body and what colour it has (hero pipeline P4, regen worker A, 2026-12-11).

A picked triangle (pick_paint.mjs) ends at its own edge, so a repaint leaves saw-teeth; a whole-atlas hue shift moves skin and
lips too. Here each texel knows its own place on the body, the area fades out over 1.5 cm, and only texels of the stray colour
change: they take the target colour at their own lightness.

    blender -b --python spot_tone.py -- HERO.glb IN.jpg OUT.jpg SPOT [SPOT ...]
      SPOT   x0,x1,y0,y1,z0,z1:TEST:R,G,B[:KEEP]   box in glTF space (y up, z front) of the bind pose
      TEST   red (hue under about 25 degrees, clearly coloured: skin, not gold) | pale (light and near grey) | any
      KEEP   share of the texel's own light and dark kept (default 0.5)
      --umax 0.667   texels right of this hold other parts (weapon, gown) and are left alone
      --stats        print the median colour of each spot and write nothing
"""
import bpy, sys, numpy as np
from PIL import Image, ImageFilter
argv = sys.argv[sys.argv.index("--") + 1:]; umax = 0.667; stats = "--stats" in argv
if stats: argv.remove("--stats")
if "--umax" in argv: i = argv.index("--umax"); umax = float(argv[i + 1]); del argv[i:i + 2]
glb, src, dst, *spots = argv
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
me = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)).data
V = np.array([(v.co.x, v.co.z, -v.co.y) for v in me.vertices]); uv = me.uv_layers.active.data; me.calc_loop_triangles()
im = Image.open(src).convert("RGB"); W, H = im.size; a = np.asarray(im).astype(np.float32) / 255
POS = np.full((H, W, 3), np.nan, np.float32)
for t in me.loop_triangles:
    q = np.array([(uv[l].uv[0] * W - 0.5, (1 - uv[l].uv[1]) * H - 0.5) for l in t.loops]); P = V[list(t.vertices)]
    if q[:, 0].mean() > umax * W: continue
    d = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
    x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + 2, (W, H))
    if abs(d) < 1e-9 or x1 <= x0 or y1 <= y0: continue
    X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
    b = ((X - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (Y - q[0, 1])) / d
    c = ((q[1, 0] - q[0, 0]) * (Y - q[0, 1]) - (X - q[0, 0]) * (q[1, 1] - q[0, 1])) / d
    m = (b > -0.02) & (c > -0.02) & (b + c < 1.02)
    POS[Y[m], X[m]] = P[0] + b[m][:, None] * (P[1] - P[0]) + c[m][:, None] * (P[2] - P[0])
for _ in range(4):   # a few texels past each island's edge, so filtering never picks up the old colour
    for ax, st in ((0, 1), (0, -1), (1, 1), (1, -1)):
        o = np.roll(POS, st, ax); e = np.isnan(POS[..., 0]); POS[e] = o[e]
S = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
for s in spots:
    f = s.split(":"); bx = [float(x) for x in f[0].split(",")]; col = np.array([float(x) for x in f[2].split(",")]) / 255; keep = float(f[3]) if len(f) > 3 else 0.5
    mx, mn = a.max(-1), a.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3); hue = np.degrees(np.arctan2(np.sqrt(3) * (a[..., 1] - a[..., 2]), 2 * a[..., 0] - a[..., 1] - a[..., 2]))
    box = np.ones((H, W), np.float32)
    for k in range(3): box = box * S(POS[..., k], bx[2 * k], bx[2 * k] + 0.015) * (1 - S(POS[..., k], bx[2 * k + 1] - 0.015, bx[2 * k + 1]))
    box = np.nan_to_num(box)
    test = {"red": S(27 - np.abs(hue), 0, 5) * S(sat, 0.30, 0.42), "pale": S(mx, 0.22, 0.32) * S(0.35 - sat, 0, 0.1), "any": np.ones_like(mx)}[f[1]]
    k = np.asarray(Image.fromarray((box * test * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
    hit = k > 0.5; inn = box > 0.5
    med = lambda m: (np.median(a[m], 0) * 255).astype(int).tolist() if m.any() else None
    print(f"[spot] {f[0]} {f[1]}: {int(hit.sum())} of {int(inn.sum())} texels, median hit {med(hit)}, rest {med(inn & ~hit)}")
    if stats or not hit.any(): continue
    shade = np.clip(1 + (mx / max(float(np.median(mx[hit])), 0.05) - 1) * keep, 0.6, 1.25)[..., None]
    a = a * (1 - k[..., None]) + np.clip(col * shade, 0, 1) * k[..., None]
if not stats: Image.fromarray((a.clip(0, 1) * 255).astype(np.uint8)).save(dst, quality=95)
