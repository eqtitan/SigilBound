"""Normal and AO maps for Ambrose's shipped atlas, baked from his T-pose high-detail bake source (regen worker A, 2026-12-18).

    bpyenv python maps_ambrose.py -- SHIPPED.glb BAKE_SOURCE_TPOSE.glb OUT_DIR [NORMAL_W=1536] [AO_W=768]

Cycles selected-to-active bakes (tangent-space normal, ambient occlusion) from the 160k-triangle source i3d_rig.py carried
into the T-pose (SB_BAKE_SRC) onto the shipped mesh in its bind pose, cast from 12 mm outside the low surface inward.
The atlas's right third (accessory_attach's part slot: key ring and hook) gets a flat normal and white AO: the parts are
built procedurally or from their own small meshes and have no high-detail source. Writes SB_Hero_ambrose_HD_normal.png and
SB_Hero_ambrose_HD_ao.png (compress-textures.py makes the normal a JPEG; the AO is saved as a JPEG here) and a black
SB_Hero_ambrose_HD_glow.png at half the atlas size (he has no emissive paint)."""
import bpy, sys, os
import numpy as np
a = sys.argv[sys.argv.index("--") + 1:]
low_p, hi_p, out = a[:3]
NW = int(a[3]) if len(a) > 3 else 1536
AW = int(a[4]) if len(a) > 4 else 768
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=low_p)
low = max((o for o in bpy.context.scene.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); low.name = "LOW"
for m in list(low.modifiers): low.modifiers.remove(m)   # the bind pose (T-pose), as the source
low.parent = None
bpy.ops.import_scene.gltf(filepath=hi_p)
hi = max((o for o in bpy.context.scene.objects if o.type == "MESH" and o != low and not o.name.startswith("Icosphere")), key=lambda o: len(o.data.polygons))
for m in list(hi.modifiers): hi.modifiers.remove(m)
for o in list(bpy.context.scene.objects):
    if o not in (low, hi): bpy.data.objects.remove(o, do_unlink=True)
lv = np.array([low.matrix_world @ v.co for v in low.data.vertices]); hv = np.array([hi.matrix_world @ v.co for v in hi.data.vertices])
print("[maps] low", len(low.data.polygons), "faces, bbox", lv.min(0).round(3), lv.max(0).round(3))
print("[maps] hi ", len(hi.data.polygons), "faces, bbox", hv.min(0).round(3), hv.max(0).round(3))

sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"
sc.render.bake.use_selected_to_active = True; sc.render.bake.cage_extrusion = 0.012; sc.render.bake.max_ray_distance = 0.03
sc.render.bake.margin = 8
# the HD GLBs carry no material (the game binds NAME_albedo.jpg etc.): give the low one to hold the bake target
mat = bpy.data.materials.new("bake"); mat.use_nodes = True; low.data.materials.clear(); low.data.materials.append(mat); mats = [mat]
from PIL import Image
W0, H0 = Image.open(low_p[:-4] + "_albedo.jpg").size
aspect = H0 / W0


def bake(kind, w, samples):
    img = bpy.data.images.new(kind, w, round(w * aspect), alpha=False, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    for m in mats:
        n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; m.node_tree.nodes.active = n
    sc.cycles.samples = samples
    for o in bpy.context.scene.objects: o.select_set(True)
    bpy.context.view_layer.objects.active = low
    if kind == "NORMAL": bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT")
    else: bpy.ops.object.bake(type="AO")
    px = np.array(img.pixels[:]).reshape(img.size[1], img.size[0], 4)[::-1, :, :3]
    return px


def slot(px, val):   # accessory_attach: body in the left W*2/3, parts in the right third
    w = px.shape[1]; px[:, int(round(w * 2 / 3)) - 2:] = val; return px


from PIL import Image, ImageDraw, ImageFilter


def coverage(w, h):   # the texels the body's UV triangles cover (the parts slot is overwritten anyway)
    m = Image.new("L", (w, h), 0); d = ImageDraw.Draw(m); uv = low.data.uv_layers.active.data
    for p in low.data.polygons:
        d.polygon([(uv[li].uv[0] * w, (1 - uv[li].uv[1]) * h) for li in p.loop_indices], fill=255)
    return np.array(m) > 0


def fill(px, good, cover, it=40):
    """Texels in `cover` but not `good` take the mean of good neighbours, growing inward; then the margin outside the
    islands is padded the same way (16 px), so mip levels and bilinear lookups never reach the background."""
    px = px.copy(); good = good.copy()
    k = np.ones((3, 3))
    from numpy.lib.stride_tricks import sliding_window_view as sw
    target = cover | (np.array(Image.fromarray((cover * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(33))) > 0)
    for _ in range(it):
        todo = target & ~good
        if not todo.any(): break
        gp = np.pad(good.astype(float), 1); vp = np.pad(px * good[..., None], ((1, 1), (1, 1), (0, 0)))
        cnt = sw(gp, (3, 3)).sum((-1, -2)); acc = sw(vp, (3, 3), axis=(0, 1)).sum((-1, -2))
        new = todo & (cnt > 0)
        px[new] = acc[new] / cnt[new][:, None]; good = good | new
    return px


# the bake's island edges (2-3 texels) carry wild tangents (grazing rays and split tangents along UV seams), and the margin
# copies them outward: rainbow rims round every island. Drop the outer 3 texels of each island and any texel bent more than
# ~65 degrees from the surface, and refill them from the island inside.
n = bake("NORMAL", NW, 1)
cov = coverage(n.shape[1], n.shape[0])
core = np.array(Image.fromarray((cov * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(7))) > 0
v = n * 2 - 1
good = core & (v[..., 2] > 0.42)
print(f"[maps] normal: {cov.sum()} island texels, {(cov & ~good).sum()} rim or bent texels refilled")
n = fill(n, good, cov)
n[~(cov | (np.array(Image.fromarray((cov * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(33))) > 0))] = (0.5, 0.5, 1.0)
n = slot(n, (0.5, 0.5, 1.0))
Image.fromarray((np.clip(n, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "SB_Hero_ambrose_HD_normal.png"))
ao = bake("AO", AW, 64)
ca = coverage(ao.shape[1], ao.shape[0])
ao = fill(ao, np.array(Image.fromarray((ca * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3))) > 0, ca)
ao = slot(ao, (1.0, 1.0, 1.0))
g = np.clip(ao.mean(2), 0, 1)
Image.fromarray((g * 255 + 0.5).astype(np.uint8)).resize((AW // 2, round(AW * aspect) // 2), Image.LANCZOS).save(
    os.path.join(out, "SB_Hero_ambrose_HD_ao.jpg"), "JPEG", quality=90)
Image.new("RGB", (W0 // 4, H0 // 4), (0, 0, 0)).save(os.path.join(out, "SB_Hero_ambrose_HD_glow.png"))
print(f"[maps] normal {n.shape[1]}x{n.shape[0]}, ao {AW // 2}x{round(AW * aspect) // 2} (mean {g[:, :int(g.shape[1] * 2 / 3)].mean():.2f}), glow {W0 // 4}x{H0 // 4} -> {out}")
