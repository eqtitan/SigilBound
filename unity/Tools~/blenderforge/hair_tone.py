"""Even out pale generator streaks in a hero's hair (hero pipeline P4, regen worker A, 2026-12-05).

TRELLIS paints the back and sides of a head it never saw with tan, grey and olive streaks (Wynn round-4 art review: a
pale striped band across his right temple from battle-right, flecks on the crown). The streaks share the hair's hue, so
a dull-texel inpaint misses them. This tool masks the texels of the hair faces only (faces bound to Head whose bind-pose
centre lies in one of the given boxes) and pulls every texel there toward the hair's median colour, keeping its relative
lightness inside a narrow band, so strand shading stays and the streaks go.

    blender -b --python hair_tone.py -- HERO.glb ALBEDO.jpg OUT.jpg BOX [BOX ...] [--lo 0.75] [--hi 1.12] [--mask M.png]
      BOX   x0,x1,y0,y1,z0,z1 in the model's glTF space (y up, z front)
      --lo / --hi   relative-lightness band kept (value / median value)
      --bones A,B   vertex groups the faces must be bound to (default Head; "any" = no bone filter)
      --colour R,G,B  target colour instead of the median
      --minr R      only faces at least R from the vertical axis x=0, z=0 (a crown's band, not the hair inside it)
      --own-median 1 relative lightness against the patch's own median value (a dark patch keeps its shading at the
                     target colour's brightness); default: against the target colour
      --skip-prefix P faces with a vertex mostly on a bone named P... are left out (sb_: a procedural gown)
      --not BOX[;BOX] faces centred in these boxes are excluded
      --keep-skin 1  never change skin-toned texels
      --detail PX    keep only shading finer than PX texels (value over its local blur): the broad tone becomes the target's
      --feather PX   soften the mask edge over PX texels (the new colour fades into the old outside the faces)
      --keep-gold 1  never change bright saturated warm texels (gold trim) inside the boxes
      --dull SAT    only texels with saturation under SAT change (grey generator strips on coloured cloth, e.g. Wynn's
                    tunic slits); the median then comes from the coloured texels of the mask
"""
import bpy, sys, numpy as np
from PIL import Image, ImageDraw

argv = sys.argv[sys.argv.index("--") + 1:]
opt = {}
pos = []
i = 0
while i < len(argv):
    if argv[i].startswith("--"):
        opt[argv[i][2:]] = argv[i + 1]; i += 2
    else:
        pos.append(argv[i]); i += 1
glb, alb, out, boxes = pos[0], pos[1], pos[2], [list(map(float, b.split(","))) for b in pos[3:]]
lo, hi = float(opt.get("lo", 0.75)), float(opt.get("hi", 1.12))
minr = float(opt.get("minr", 0))
nots = [list(map(float, x.split(","))) for x in opt["not"].split(";")] if "not" in opt else []

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
ob = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons))
me = ob.data
skip_v = None
if "skip-prefix" in opt:
    names = {g.index: g.name for g in ob.vertex_groups}
    skip_v = np.array([bool(v.groups) and names[max(v.groups, key=lambda g: g.weight).group].startswith(opt["skip-prefix"]) for v in me.vertices])
bones = opt.get("bones", "Head")
gis = set() if bones == "any" else {ob.vertex_groups[b].index for b in bones.split(",")}
w = np.ones(len(me.vertices)) if bones == "any" else np.zeros(len(me.vertices))
for v in me.vertices:
    for g in v.groups:
        if g.group in gis:
            w[v.index] += g.weight
# glTF (x, y, z) = Blender (x, z, -y)
V = np.array([(v.co.x, v.co.z, -v.co.y) for v in me.vertices])
im = Image.open(alb).convert("RGB"); W, H = im.size
mask = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(mask)
uv = me.uv_layers.active.data
n = 0
for p in me.polygons:
    vs = list(p.vertices)
    if w[vs].mean() < 0.9:
        continue
    if skip_v is not None and skip_v[vs].any():   # --skip-prefix sb_: not the faces on chain bones (a procedural gown)
        continue
    c = V[vs].mean(0)
    if not any(b[0] <= c[0] <= b[1] and b[2] <= c[1] <= b[3] and b[4] <= c[2] <= b[5] for b in boxes):
        continue
    if any(b[0] <= c[0] <= b[1] and b[2] <= c[1] <= b[3] and b[4] <= c[2] <= b[5] for b in nots):   # --not BOX[;BOX]: excluded
        continue
    if minr and (c[0] ** 2 + c[2] ** 2) ** 0.5 < minr:   # --minr: only the outer ring (a crown's band, not the hair inside it)
        continue
    pts = [(uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H) for l in p.loop_indices]
    dr.polygon(pts, fill=255); n += 1
m = np.array(mask) > 0
a = np.array(im).astype(np.float32) / 255
val = a.max(-1)
sat = (val - a.min(-1)) / np.maximum(val, 1e-3)
if "keep-gold" in opt:   # --keep-gold 1: bright saturated warm texels (gold trim) are never changed
    r_, g_, b_ = a[..., 0], a[..., 1], a[..., 2]
    m = m & ~((sat > 0.38) & (val > 0.5) & (r_ > b_ * 1.5) & (g_ > b_ * 1.15))
if "keep-skin" in opt:   # --keep-skin 1: warm, mid-saturated, light texels (skin) are never changed
    r_, g_, b_ = a[..., 0], a[..., 1], a[..., 2]
    m = m & ~((r_ > b_ * 1.3) & (val > 0.45) & (sat > 0.18) & (sat < 0.6) & ~((sat > 0.38) & (g_ > b_ * 1.4)))
if "dull" in opt:
    # mid greys only (dark trousers seen through a slit stay); the median from the bright coloured cloth round them
    vlo, vhi = float(opt.get("vlo", 0.28)), float(opt.get("vhi", 0.8))
    good = m & (sat >= float(opt["dull"])) & (val > vlo); m = m & (sat < float(opt["dull"])) & (val > vlo) & (val < vhi)
    med = np.median(a[good], axis=0) if good.any() else None
else:
    med = None
if "colour" in opt:   # --colour R,G,B: the target colour instead of a median (a narrow slit band has no clean cloth)
    med = np.array(list(map(float, opt["colour"].split(",")))) / 255
elif med is None:
    med = np.median(a[m], axis=0)
vmed = med.max()
if "own-median" in opt and m.any():   # --own-median 1: lightness relative to the patch's own median, not the target's (a dark
    vmed = float(np.median(val[m]))      # patch then keeps its shading at the target's brightness instead of turning grey)
rel = np.clip(val / max(vmed, 1e-3), lo, hi)
if "detail" in opt and m.any():   # --detail PX: keep only the fine shading (value over its local blur inside the mask), so a
    from PIL import ImageFilter    # patch painted darker or lighter overall takes the target's tone and keeps its folds
    R = float(opt["detail"]); mf = m.astype(np.float32)
    def box(x, r):   # separable box blur by cumulative sums (no scipy in Blender's Python); three passes ~ a Gaussian
        r = max(1, int(r))
        for ax in (0, 1):
            c = np.cumsum(np.pad(x, [(r + 1, r) if k == ax else (0, 0) for k in (0, 1)], mode="edge"), axis=ax)
            x = (np.take(c, range(2 * r + 1, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
        return x
    bl = lambda x: box(box(box(x.astype(np.float64), R / 1.7), R / 1.7), R / 1.7)
    local = bl(val * mf) / np.maximum(bl(mf), 1e-3)
    rel = np.clip(val / np.maximum(local, 1e-3), lo, hi)
b = a.copy()
b[m] = (med[None, :] * rel[m][:, None])
if "feather" in opt:   # --feather PX: blend the new colour in over a soft mask edge (no texel staircase at the boundary)
    from PIL import ImageFilter
    soft = np.array(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(float(opt["feather"])))).astype(np.float32) / 255
    soft = np.maximum(soft, m * 1.0) if "feather-in" not in opt else soft
    full = a.copy(); full[...] = med[None, None, :] * np.clip(val / max(vmed, 1e-3), lo, hi)[..., None]
    ring = (soft > 0) & ~m
    b[ring] = a[ring] * (1 - soft[ring])[:, None] + full[ring] * soft[ring][:, None]
# keep a little of the original detail where the texel was already close to the median hue
d = np.abs(a - med[None, None, :]).sum(-1)
keep = m & (d < 0.12) & ("dull" not in opt)
b[keep] = 0.5 * a[keep] + 0.5 * b[keep]
Image.fromarray((b.clip(0, 1) * 255).astype(np.uint8)).save(out, quality=95)
if "mask" in opt:
    vis = (a * 255).astype(np.uint8).copy(); vis[m] = [255, 0, 255]; Image.fromarray(vis).save(opt["mask"])
print("[hair_tone] %d faces, %d texels, median %s" % (n, int(m.sum()), (med * 255).astype(int).tolist()))
