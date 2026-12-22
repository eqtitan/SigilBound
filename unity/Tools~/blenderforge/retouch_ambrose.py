"""Retouch Ambrose's shipped albedo atlas (regen worker A, 2026-12-18, lead review of the menu view):
the hair read green (the TRELLIS texture's hair is a mottled olive), the card's is near-black and slicked back; and a pale
blotchy patch sat on his left shoulder cape. Faces are picked on the prep mesh (A-pose, front = -y, his left = +x), whose UVs
the rig keeps; accessory_attach puts the 2048 body at the atlas's left (u * 2/3 of the atlas width).

    bpyenv python retouch_ambrose.py -- PREP/ambrose_clean.blend ATLAS_IN.jpg ATLAS_OUT.jpg"""
import bpy, sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=a[0])
ob = bpy.data.objects["Body"]; me = ob.data; mw = ob.matrix_world; uv = me.uv_layers.active.data
A = np.array(Image.open(a[1]).convert("RGB")).astype(np.float32)
H = A.shape[0]; W = H   # body square at the left of the atlas


def mask(test, grow=0):
    """texels of the faces whose centre passes `test`; grow > 0 also paints a disc of that radius (px) round faces whose UV
    area is a sliver (under 40 texels: the remesh squeezed part of the front tuft into slivers, which sample their neighbours)"""
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m); n = 0
    for p in me.polygons:
        c = mw @ p.center
        if not test(c): continue
        pts = [(uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H) for l in p.loop_indices]
        d.polygon(pts, fill=255); n += 1
        if grow:
            ar = 0.5 * abs(sum(pts[i][0] * pts[i - 1][1] - pts[i - 1][0] * pts[i][1] for i in range(len(pts))))
            if ar < 40:
                cx = sum(q[0] for q in pts) / len(pts); cy = sum(q[1] for q in pts) / len(pts)
                d.ellipse((cx - grow, cy - grow, cx + grow, cy + grow), fill=255)
    m = m.filter(ImageFilter.MaxFilter(3))
    print("[retouch]", n, "faces")
    return np.array(m) > 0


B = A[:, :W]
R, G, Bl = B[..., 0], B[..., 1], B[..., 2]
L = 0.3 * R + 0.59 * G + 0.11 * Bl
# 1. hair: the scalp above the brow and the back of the head; skin (pink: red well over blue) is kept
# (above 1.78 m it is all hair: the card's is slicked back; its reddish texels there read as mottled spots)
hair = (mask(lambda c: c.z > 1.70 and abs(c.x) < 0.15) & ~((R - Bl > 22) & (R > 70))) | (mask(lambda c: c.z > 1.78 and abs(c.x) < 0.15, grow=5) & ~((R - Bl > 18) & (R > 80)))
v = np.clip(L * 0.55, 0, 255)
out = np.stack([v + 6, v + 6, v + 10], -1)              # near-black, a cold blue-black like the card
near = np.array(Image.fromarray((hair * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(11))) > 0
hair = hair | (near & (G > R + 3) & (G >= Bl - 2) & (L < 80))   # green texels just outside (sliver neighbours, seams)
B[hair] = out[hair]
print("[retouch] hair texels", int(hair.sum()))
# 2. the pale patch on the left shoulder cape: texels much lighter than the cape's own median go to the coat grey
sh = mask(lambda c: c.x > 0.14 and 1.30 < c.z < 1.72 and not (abs(c.x) < 0.16 and c.z > 1.58))
med = np.median(B[sh], 0); ml = float(np.median(L[sh]))
pale = sh & (L > ml + 14)
pm = np.array(Image.fromarray((pale * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(2))) / 255.0
feather = np.array(Image.fromarray((sh * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(3))) / 255.0
pm = (pm * feather)[..., None]
tone = med[None, None, :] * (0.92 + 0.08 * (L / max(ml, 1)))[..., None].clip(0.8, 1.2)
B[:] = B * (1 - pm) + tone * pm
print(f"[retouch] shoulder: median {med.round(1)}, {int(pale.sum())} pale texels repainted")
A[:, :W] = B
Image.fromarray(np.clip(A, 0, 255).astype(np.uint8)).save(a[2], quality=95)
