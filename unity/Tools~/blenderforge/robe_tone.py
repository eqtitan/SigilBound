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
      --bands     per-texel areas, by each texel's own place on the body, so an edge runs straight across the triangles:
                  KIND:x0,x1,y0,y1,z0,z1[,x0t,x1t] joined by ";", KIND gold | cloth | skin, later ones win; |x| is compared
                  (both sides at once); x0t,x1t are the x limits at y1, for a band that narrows
      --skin R,G,B  the colour "skin" bands are lifted to (the generator leaves palms and backs of hands dark)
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
POS = np.full((H, W, 3), np.nan, np.float32)   # where on the body each texel lies
if "bands" in opt:
    me.calc_loop_triangles()
    for t in me.loop_triangles:
        q = np.array([(uv[l].uv[0] * W - 0.5, (1 - uv[l].uv[1]) * H - 0.5) for l in t.loops]); P3 = V[list(t.vertices)]
        if q[:, 0].mean() > 0.667 * W: continue
        x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + 2, (W, H))
        d_ = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
        if abs(d_) < 1e-9 or x1 <= x0 or y1 <= y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
        b1 = ((X - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (Y - q[0, 1])) / d_; b2 = ((q[1, 0] - q[0, 0]) * (Y - q[0, 1]) - (X - q[0, 0]) * (q[1, 1] - q[0, 1])) / d_
        m = (b1 > -0.02) & (b2 > -0.02) & (b1 + b2 < 1.02); POS[Y[m], X[m]] = P3[0] + b1[m][:, None] * (P3[1] - P3[0]) + b2[m][:, None] * (P3[2] - P3[0])
    for _ in range(4):   # a few texels past each island's edge, so filtering never picks up the old colour
        for ax, st in ((0, 1), (0, -1), (1, 1), (1, -1)):
            o = np.roll(POS, st, ax); e = np.isnan(POS[..., 0]); POS[e] = o[e]
G = lambda i, r: np.array(i.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255
a = np.array(im).astype(np.float32) / 255; mx, mn = a.max(-1), a.min(-1); sat = (mx - mn) / np.maximum(mx, 1e-3); r, g, b = a[..., 0], a[..., 1], a[..., 2]
hue = np.degrees(np.arctan2(np.sqrt(3) * (g - b), 2 * r - g - b)); S = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
blur = lambda x, rad: G(Image.fromarray((np.clip(x, 0, 1) * 255).astype(np.uint8)), rad)
gold = blur(S(hue, *HUE) * S(sat, *SAT) * S(mx, 0.18, 0.30), 1.6); gold = np.maximum(S(gold, 0.30, 0.70) * (1 - G(L["cloth"], 1.5)), G(L["gold"], 1.5))
skin = blur(S(22 - hue, 0, 5) * S(sat, 0.22, 0.32) * S(mx, 0.45, 0.6), 2.0) if "keepskin" in opt else 0 * mx
palm = 0 * mx
for bd in opt.get("bands", "").split(";") if "bands" in opt else []:
    kind, n_ = bd.split(":"); n_ = [float(x) for x in n_.split(",")]; x0, x1, y0, y1, z0, z1 = n_[:6]; x0t, x1t = n_[6:8] if len(n_) > 6 else (x0, x1)
    ax_, py_, pz_ = np.abs(POS[..., 0]), POS[..., 1], POS[..., 2]; t = np.clip((py_ - y0) / max(y1 - y0, 1e-6), 0, 1); E = 0.0015
    in_ = lambda v, lo, hi: np.clip((v - lo) / E + 0.5, 0, 1) * np.clip((hi - v) / E + 0.5, 0, 1)
    c = np.nan_to_num(in_(ax_, x0 + (x0t - x0) * t, x1 + (x1t - x1) * t) * in_(py_, y0, y1) * in_(pz_, z0, z1))
    gold = gold * (1 - c) + (c if kind == "gold" else 0); palm = palm * (1 - c) + (c if kind == "skin" else 0)
body = np.array(L["body"]) > 0; inside = body.astype(np.float32); R = 14
def loc(x):   # local mean inside the body's own texels
    return blur(x * inside, R) / np.maximum(blur(inside, R), 0.02)
mean = loc(mx); fine = np.clip(mx / np.maximum(mean, 0.05), 0.70, 1.25); broad = (np.clip(mean, 0.12, 1) / 0.75) ** BROAD
shade = np.clip((1 + (fine - 1) * 0.8) * np.clip(broad, 0.72, 1.08), 0.5, 1.12)[..., None]
new = (CLOTH * (1 - gold[..., None]) + GOLD * gold[..., None]) * shade
k = np.clip(G(L["keep"], 2.0) * 2.2 + skin, 0, 1)   # full strength up to the faces' own edge: a fade inside it drew cream lines along the face's UV seams
k = k[..., None]; res = np.where(G(L["body"], 1.2)[..., None] > 0.02, new * (1 - k) + a * k, a)
if "skin" in opt:   # one skin colour with a compressed share of the painted shading (a per-channel lift left pink and white patches)
    sh = np.clip((blur(mx, 2.0) / 0.62) ** 0.35, 0.70, 1.05)[..., None] * np.array([1.0, 1.0, 1.0])
    sh[..., 1:] *= np.clip(sh[..., :1], 0, 1) ** 0.35   # darker skin is also a little redder
    res = res * (1 - palm[..., None]) + np.clip(rgb("skin", "") * sh, 0, 1) * palm[..., None]
Image.fromarray((res.clip(0, 1) * 255).astype(np.uint8)).save(out, quality=95); print("[robe] gold share %.2f, %d texels" % (float(gold[body].mean()), int(body.sum())))
