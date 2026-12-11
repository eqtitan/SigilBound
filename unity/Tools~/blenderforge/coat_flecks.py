# After part_head.py: dark hair paint left on the coat's side of the cut takes the coat's colour (regen worker A, 2026-12-11).
#   python coat_flecks.py -- HERO.glb ALBEDO.jpg OUT.jpg --z 1.08,1.52 --colour 60,74,100 [--near 0.07] [--vmax 0.42]
# --near: only faces this close (metres) to the head's solid.
# The coat is every face without any Head weight (i3d_rig's "head_part" leaves it none; the beard's tip keeps 40%). Gold trim (brighter than --vmax) stays.
import bpy, sys, argparse, numpy as np
from PIL import Image, ImageDraw, ImageFilter
ap = argparse.ArgumentParser(); ap.add_argument("glb"); ap.add_argument("alb"); ap.add_argument("out"); ap.add_argument("--z", required=True)
ap.add_argument("--colour", required=True); ap.add_argument("--near", type=float, default=9.0); ap.add_argument("--vmax", type=float, default=0.42); a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a.glb)
ob = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = ob.data
P = [tuple(v.co) for v in me.vertices]; names = {g.index: g.name for g in ob.vertex_groups}
hw = [sum(g.weight for g in v.groups if names[g.group] == "Head") for v in me.vertices]; acc = [any(names[g.group].startswith("acc_") for g in v.groups) for v in me.vertices]
from mathutils.kdtree import KDTree
hv = [p for p, x in zip(P, hw) if x > 0.3]; kd = KDTree(len(hv)); [kd.insert(p, i) for i, p in enumerate(hv)]; kd.balance()
z0, z1 = map(float, a.z.split(",")); im = Image.open(a.alb).convert("RGB"); W, H = im.size; mk = Image.new("L", (W, H)); dr = ImageDraw.Draw(mk); uv = me.uv_layers.active.data; n = 0
for p in me.polygons:
    v = list(p.vertices); z = sum(P[i][2] for i in v) / len(v)
    if max(hw[i] for i in v) > 0.05 or acc[v[0]] or not z0 < z < z1 or min(kd.find(P[i])[2] for i in v) > a.near: continue
    dr.polygon([(uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H) for l in p.loop_indices], fill=255); n += 1
c = np.asarray(im).astype(float) / 255; val = c.max(-1); m = (np.asarray(mk) > 0) & (c[..., 0] > c[..., 2] * 1.02) & (val < a.vmax)
soft = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1))).astype(float)[..., None] / 255
tone = np.array(list(map(float, a.colour.split(",")))) / 255 * np.clip(0.7 + val, 0.75, 1.05)[..., None]
Image.fromarray(((c * (1 - soft) + tone * soft).clip(0, 1) * 255).astype(np.uint8)).save(a.out, quality=95); print("[flecks] %d coat faces, %d texels" % (n, m.sum()))
