"""Paints an HD hero's _glow.png (the mask's blue channel = glow, HeroModels.MaskFromGlow) from mesh regions, for a
glow the game switches on per form (Ashmira's Ember Queen: horns and cape hem; CharacterView lerps _GlowColor).

    python paint_glow_mask.py -- HERO_HD.glb OUT_glow.png [--horn-above 0.06] [--horn-side 0.09] [--hem 0.15]

Regions, in the GLB's rest pose (Blender space, hero facing -Y):
  horns  faces whose vertices are all bound >= 0.99 to Head, more than HORN_ABOVE above the Head bone and more than
         HORN_SIDE from the middle (the horns, not the face or hair): a hot core along the horn, value 210
  hem    cape faces (any vertex on an sb_20..29 chain) in the lowest HEM share of the cape's height: 255 at the hem edge
         fading to 0 at the top of the band
The PNG is half the albedo atlas (the HD glow layout, accessory_attach.py), black elsewhere.
"""
import bpy, sys, os, argparse, math
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("out")
ap.add_argument("--horn-above", type=float, default=0.06); ap.add_argument("--horn-side", type=float, default=0.09)
ap.add_argument("--hem", type=float, default=0.15)
o = ap.parse_args(a)
from PIL import Image, ImageDraw

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=o.glb)
arm = next(x for x in bpy.context.scene.objects if x.type == "ARMATURE")
me = next(x for x in bpy.context.scene.objects if x.type == "MESH")
alb = Image.open(o.glb[:-4] + "_albedo.jpg"); AW, H = alb.size
W2, H2 = AW // 2, H // 2
img = Image.new("L", (W2, H2), 0); dr = ImageDraw.Draw(img)
gi = {g.index: g.name for g in me.vertex_groups}
head = arm.matrix_world @ arm.data.bones["Head"].head_local
M = me.matrix_world
P = [M @ v.co for v in me.data.vertices]
def w_of(v, name): return max((g.weight for g in v.groups if gi.get(g.group) == name), default=0.0)
def on_cape(v): return any(gi.get(g.group, "").startswith("sb_2") and g.weight > 0.05 for g in v.groups)
horn_v = {v.index for v in me.data.vertices if w_of(v, "Head") >= 0.99 and P[v.index].z > head.z + o.horn_above and abs(P[v.index].x) > o.horn_side}
cape_v = {v.index for v in me.data.vertices if on_cape(v)}
cz = [P[i].z for i in cape_v]; zlo, zhi = min(cz), max(cz); band = (zhi - zlo) * o.hem
uvl = me.data.uv_layers.active.data
nh = nc = 0
for poly in me.data.polygons:
    vs = list(poly.vertices)
    uv = [(uvl[li].uv[0] * W2, (1 - uvl[li].uv[1]) * H2) for li in poly.loop_indices]
    # faces whose UVs collapse onto one texel (the cape inside samples one plain swatch, accessory_attach.py) must not
    # paint it: every inner face would glow
    if max(u for u, _ in uv) - min(u for u, _ in uv) < 0.5 and max(v for _, v in uv) - min(v for _, v in uv) < 0.5: continue
    if all(i in horn_v for i in vs):
        dr.polygon(uv, fill=210); nh += 1
    elif all(i in cape_v for i in vs):
        z = sum(P[i].z for i in vs) / len(vs)
        if z < zlo + band:
            dr.polygon(uv, fill=int(255 * (1 - (z - zlo) / band) ** 0.7)); nc += 1
img = img.filter(__import__("PIL.ImageFilter", fromlist=["MaxFilter"]).MaxFilter(3))   # bleed 1 px past the UV edges
Image.merge("RGB", (img, img, img)).save(o.out)
print(f"[glow] {os.path.basename(o.out)}: {nh} horn faces, {nc} hem faces, {W2}x{H2}")
