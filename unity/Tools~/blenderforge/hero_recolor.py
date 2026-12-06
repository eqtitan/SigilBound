"""hero_recolor.py GLB ALBEDO [--hsv ...] [--zone ...] [--xmax U] : recolour a built hero's albedo toward its portrait card.

Wenna (2026-12-05, real-build review): her shell read navy-teal, her skin mustard and her loincloth near-black against a
card with a moss-green shell, olive-khaki skin and a maroon loincloth.

  --hsv H0,H1,SMIN,VMIN=HNEW,SK,VK   texels with hue in [H0,H1) degrees, saturation >= SMIN and value >= VMIN (0-1) get
                                     hue HNEW, saturation x SK and value x VK (shading kept). Repeatable.
  --zone X0,X1,Y0,Y1,Z0,Z1,VMAX=R,G,B   texels of faces whose rest-pose centre lies in the box and whose value is under
                                     VMAX take colour R,G,B (0-255), scaled by their own brightness. Repeatable.
  --xmax U                           only texels left of U (0-1) of the atlas change (keeps item atlases out).
The albedo is rewritten in place (JPEG, quality 92)."""
import sys, colorsys, bpy, numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
glb, alb = argv[0], argv[1]
hsv_rules, zones, xmax = [], [], 1.0
i = 2
while i < len(argv):
    k, v = argv[i], argv[i + 1]; i += 2
    if k == "--hsv":
        a, b = v.split("="); hsv_rules.append(([float(x) for x in a.split(",")], [float(x) for x in b.split(",")]))
    elif k == "--zone":
        a, b = v.split("="); zones.append(([float(x) for x in a.split(",")], [float(x) / 255 for x in b.split(",")]))
    elif k == "--xmax":
        xmax = float(v)

im = Image.open(alb).convert("RGB"); W, H = im.size
rgb = np.asarray(im).astype(np.float32) / 255
hsv = np.asarray(im.convert("HSV")).astype(np.float32) / 255
h, s, val = hsv[..., 0] * 360, hsv[..., 1], hsv[..., 2]
cols = np.arange(W)[None, :].repeat(H, 0); inside = cols < xmax * W
out = rgb.copy()
for (h0, h1, smin, vmin), (hn, sk, vk) in hsv_rules:
    m = inside & (h >= h0) & (h < h1) & (s >= smin) & (val >= vmin)
    hh = np.full(m.sum(), hn / 360); ss = np.clip(s[m] * sk, 0, 1); vv = np.clip(val[m] * vk, 0, 1)
    out[m] = np.array([colorsys.hsv_to_rgb(a, b, c) for a, b, c in zip(hh, ss, vv)], np.float32) if m.sum() else out[m]
    print(f"[recolor] hue {h0:.0f}-{h1:.0f} -> {hn:.0f}: {m.sum()} texels")
if zones:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
    for (x0, x1, y0, y1, z0, z1, vmax), col in zones:
        mask = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mask)
        for o in [o for o in bpy.data.objects if o.type == "MESH"]:
            uv = o.data.uv_layers.active.data
            for p in o.data.polygons:
                c = o.matrix_world @ p.center
                if x0 <= c.x <= x1 and y0 <= c.y <= y1 and z0 <= c.z <= z1:
                    pts = [(uv[li].uv[0] * W, (1 - uv[li].uv[1]) * H) for li in p.loop_indices]
                    area = abs(sum(pts[k][0] * pts[k - 1][1] - pts[k - 1][0] * pts[k][1] for k in range(len(pts)))) / 2 / (W * H)
                    if area > 0.0008: continue   # hole caps span huge UV triangles over other islands (Wenna's head went red)
                    d.polygon(pts, fill=255)
        m = (np.asarray(mask) > 0) & inside & (val < vmax)
        lum = (0.3 * rgb[..., 0] + 0.59 * rgb[..., 1] + 0.11 * rgb[..., 2])[m]
        tl = 0.3 * col[0] + 0.59 * col[1] + 0.11 * col[2]
        out[m] = np.clip(np.array(col)[None, :] * (lum / max(tl, 1e-3))[:, None] * 1.0, 0, 1)
        print(f"[recolor] zone {x0},{x1},{y0},{y1},{z0},{z1} -> {tuple(int(c * 255) for c in col)}: {m.sum()} texels")
Image.fromarray((out * 255).astype(np.uint8)).save(alb, quality=92)
print(f"[recolor] {alb}")
