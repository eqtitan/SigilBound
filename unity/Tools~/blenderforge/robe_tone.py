"""One robe, two colours: cream cloth and gold trim, told apart by hue, with no box edges (hero pipeline P4, regen worker A).

TRELLIS paints the sides of a robe it never saw a dark taupe. Recolouring them box by box (hair_tone.py, Seraphine rounds
1-4) ate the gold trims and left ragged white blotches where a box or a saturation threshold cut across the cloth. Here
every texel of the body becomes a mix of CREAM and GOLD by how golden it is (hue and saturation, smoothed over a few texels),
keeps its fine folds, and only a share of its broad light and dark. Skin and the face box fade out softly.

    blender -b --python robe_tone.py -- HERO.glb IN.jpg OUT.jpg [--cloth 238,226,204] [--gold 204,152,58] [--broad 0.3]
        [--face x0,x1,y0,y1,z0,z1] [--goldbox BOX[;BOX]] [--skinbox BOX[;BOX]]     boxes in glTF space (y up, z front)
      --broad     share of the broad light/dark kept (0 = flat cloth with folds only)
      --hue, --sat   LO,HI: where a texel starts and finishes counting as gold (degrees; 0-1)
      --goldbox   faces centred here are gold all over (a sash or collar the generator left brown)
      --clothbox  faces centred here are cloth all over (scraps of trim the generator broke into dashes)
      --skinbox   faces centred here are skin: untouched (hands)
"""
import bpy, sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
argv = sys.argv[sys.argv.index("--") + 1:]; pos = []; opt = {}
while argv:
    a = argv.pop(0)
    if a.startswith("--"): opt[a[2:]] = argv.pop(0)
    else: pos.append(a)
glb, alb, out = pos; rgb = lambda k, d: np.array([float(x) for x in opt.get(k, d).split(",")]) / 255
boxes = lambda k: [list(map(float, b.split(","))) for b in opt[k].split(";")] if k in opt else []
CLOTH, GOLD, BROAD = rgb("cloth", "238,226,204"), rgb("gold", "204,152,58"), float(opt.get("broad", 0.3))
pair = lambda k, d: tuple(float(x) for x in opt.get(k, d).split(",")); HUE, SAT = pair("hue", "31,37"), pair("sat", "0.42,0.56")
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
me = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)).data
V = np.array([(v.co.x, v.co.z, -v.co.y) for v in me.vertices]); uv = me.uv_layers.active.data
im = Image.open(alb).convert("RGB"); W, H = im.size
L = {k: Image.new("L", (W, H), 0) for k in ("body", "keep", "gold", "cloth")}; D = {k: ImageDraw.Draw(v) for k, v in L.items()}
inb = lambda c, bs: any(b[0] <= c[0] <= b[1] and b[2] <= c[1] <= b[3] and b[4] <= c[2] <= b[5] for b in bs)
keep_b, gold_b, cloth_b = boxes("face") + boxes("skinbox"), boxes("goldbox"), boxes("clothbox")
for p in me.polygons:
    q = [(uv[l].uv[0], uv[l].uv[1]) for l in p.loop_indices]
    if sum(x for x, _ in q) / len(q) > 0.667: continue   # the right third holds the parts (weapon, halo, gown)
    pts = [(x * W, (1 - y) * H) for x, y in q]; c = V[list(p.vertices)].mean(0)
    for k, yes in (("body", True), ("keep", inb(c, keep_b)), ("gold", inb(c, gold_b)), ("cloth", inb(c, cloth_b))):
        if yes: D[k].polygon(pts, fill=255, outline=255)
G = lambda i, r: np.array(i.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255
a = np.array(im).astype(np.float32) / 255; mx, mn = a.max(-1), a.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3); r, g, b = a[..., 0], a[..., 1], a[..., 2]
hue = np.degrees(np.arctan2(np.sqrt(3) * (g - b), 2 * r - g - b)); S = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
blur = lambda x, rad: G(Image.fromarray((np.clip(x, 0, 1) * 255).astype(np.uint8)), rad)
gold = blur(S(hue, *HUE) * S(sat, *SAT) * S(mx, 0.18, 0.30), 1.6); gold = np.maximum(S(gold, 0.30, 0.70) * (1 - G(L["cloth"], 1.5)), G(L["gold"], 1.5))
skin = blur(S(22 - hue, 0, 5) * S(sat, 0.22, 0.32) * S(mx, 0.45, 0.6), 2.0) if "keepskin" in opt else 0 * mx
body = np.array(L["body"]) > 0; inside = body.astype(np.float32); R = 14
def loc(x):   # local mean inside the body's own texels
    return blur(x * inside, R) / np.maximum(blur(inside, R), 0.02)
mean = loc(mx); fine = np.clip(mx / np.maximum(mean, 0.05), 0.70, 1.25); broad = (np.clip(mean, 0.12, 1) / 0.75) ** BROAD
shade = np.clip((1 + (fine - 1) * 0.8) * np.clip(broad, 0.72, 1.08), 0.5, 1.12)[..., None]
new = (CLOTH * (1 - gold[..., None]) + GOLD * gold[..., None]) * shade
k = np.clip(G(L["keep"], 2.0) * 2.2 + skin, 0, 1)   # full strength up to the faces' own edge: a fade inside it drew cream lines along the face's UV seams
k = k[..., None]; res = np.where(G(L["body"], 1.2)[..., None] > 0.02, new * (1 - k) + a * k, a)
Image.fromarray((res.clip(0, 1) * 255).astype(np.uint8)).save(out, quality=95); print("[robe] gold share %.2f, %d texels" % (float(gold[body].mean()), int(body.sum())))
