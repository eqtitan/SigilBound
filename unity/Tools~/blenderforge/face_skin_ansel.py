"""Ansel v2: skin tone and tonsure as his portrait card, painted in the atlas (no generation).

    py face_skin_ansel.py HERO.glb ALBEDO_IN ALBEDO_OUT [--debug DIR]

Every atlas texel of a triangle on Head, neck_01, hand_l or hand_r gets its bind-pose 3D point (GLB frame: y up, facing
+z). Then, in that mask only:
  scalp   - the TRELLIS short crop (dark brown texels above the brow line and round the back) becomes skin, keeping its
            light/dark variation at a third, so the head is bald as the card;
  tonsure - the card's dark oval tuft on the crown (front of the top, ~7 x 5 cm), soft edged, with a few strands of texture;
  fringe  - a faint short-hair shadow low round the sides and back (card: the darker band above the ears);
  tone    - skin-hued texels (hue 0-40, saturation 0.15-0.7) scaled per channel by the card / model ratio of the
            70th-percentile skin colour (card 179,125,98 vs model 215,158,127: warmer and darker), so the face, neck,
            hands and new scalp all match.
Texels outside the mask (hood, robe, eyes' whites by saturation, censer) are untouched; the edit is dilated 3 px into the
chart padding so mip levels do not show the old colour."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
from PIL import Image, ImageFilter

glb, ain, aout = sys.argv[1:4]
dbg = sys.argv[sys.argv.index("--debug") + 1] if "--debug" in sys.argv else None
j, b = g.load(glb); prim = j["meshes"][0]["primitives"][0]; A = prim["attributes"]
P = g.acc(j, b, A["POSITION"]); UV = g.acc(j, b, A["TEXCOORD_0"]); JN = g.acc(j, b, A["JOINTS_0"]); WT = g.acc(j, b, A["WEIGHTS_0"])
F = g.acc(j, b, prim["indices"]).reshape(-1, 3)
names = [j["nodes"][k]["name"] for k in j["skins"][0]["joints"]]
dom = np.array([names[int(JN[v, WT[v].argmax()])] for v in range(len(P))])
img = np.asarray(Image.open(ain).convert("RGB")).astype(np.float64); H, W = img.shape[:2]
pos = np.full((H, W, 3), np.nan); bone = np.full((H, W), "", dtype=object)
KEEP = {"Head", "neck_01", "spine_03", "hand_l", "hand_r", "lowerarm_l", "lowerarm_r"}
for t in F:
    if not any(dom[v] in KEEP for v in t): continue
    uv = UV[t] * [W, H]; p = P[t]
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1 + 1, W)), np.arange(max(y0, 0), min(y1 + 1, H)))
    px = xs + 0.5; py = ys + 0.5
    (ax, ay), (bx, by), (cx, cy) = uv
    den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
    if abs(den) < 1e-12: continue
    l1 = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / den; l2 = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.02) & (l2 >= -0.02) & (l3 >= -0.02)
    if not m.any(): continue
    q = l1[m, None] * p[0] + l2[m, None] * p[1] + l3[m, None] * p[2]
    pos[ys[m], xs[m]] = q
    from collections import Counter
    bone[ys[m], xs[m]] = Counter(dom[v] for v in t).most_common(1)[0][0]
inm = ~np.isnan(pos[..., 0])
X, Y, Z = pos[..., 0], pos[..., 1], pos[..., 2]
mx = img.max(-1); mn = img.min(-1); sat = (mx - mn) / (mx + 1e-6); val = mx / 255
r, gg, bb_ = img[..., 0], img[..., 1], img[..., 2]
hue = np.degrees(np.arctan2(np.sqrt(3) * (gg - bb_), 2 * r - gg - bb_)) % 360
out = img.copy()
# the skull and face only: inside an ellipsoid round the head (the hood and its lining lie outside it); the neck as a
# short cylinder under it
ell = np.nan_to_num(np.sqrt((X / 0.088) ** 2 + ((Y - 1.745) / 0.125) ** 2 + ((Z - 0.022) / 0.105) ** 2), nan=9)
neckc = np.nan_to_num((np.sqrt((X / 0.075) ** 2 + ((Z - 0.01) / 0.08) ** 2) < 1) & (Y > 1.40) & (Y < 1.66), nan=False) & ~((hue > 27) & (hue < 70) & (sat > 0.3))   # not the mantle's shaded gold
head = inm & (bone == "Head") & (ell < 1.06)
# head outside the face: the TRELLIS crop, its dark temples and the ears' patchy paint become one smooth skin with only
# the fine light/dark variation of the old paint (high-pass, so the hair's darkness does not come through); the painted
# face (eyes, brows, nose, mouth) is kept and blended in over 1.2 cm
skin_ref = img[head & (Y > 1.70) & (Y < 1.77) & (Z > 0.08) & (sat > 0.2) & (mx > 150)]
sk = np.median(skin_ref, 0) if len(skin_ref) else np.array([228, 170, 138.0])
Lh = img.mean(-1)
Lb = np.asarray(Image.fromarray(np.clip(Lh, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(float)
hp = np.clip((Lh - Lb) / 255.0, -0.12, 0.12)[..., None]
sm = lambda v, w: np.clip(v / w, 0, 1)
wface = (sm(0.075 - np.abs(X), 0.012) * sm(1.785 - Y, 0.012) * sm(Y - 1.585, 0.012) * sm(Z - 0.035, 0.02))
wface = np.nan_to_num(wface)[..., None]
scalp = head & (wface[..., 0] < 0.5) & (Y > 1.715)
bald = sk * (1 + 0.6 * hp) * 0.97
cloth = ((sat > 0.38) & (hue > 28) & (hue < 60) & ((mx > 150) | (bone != "Head"))) | ((sat > 0.35) & ((hue > 330) | (hue < 12)) & np.nan_to_num(Y < 1.68))   # hood gold, red lining (low, round the neck): never skin
out = np.where((head & ~cloth)[..., None], out * wface + bald * (1 - wface), out)
# jaw stubble inside the face: lift the dark grey beard halfway to skin (a soft shadow stays, as on the card)
jaw = (head | neckc) & ~cloth & (Y < 1.70) & (Y > 1.58)
lift = (np.clip((0.82 * sk.mean() - out.mean(-1)) / 60.0, 0, 1) * 0.55 * jaw)[..., None]
out = out * (1 - lift) + (sk * 0.88 * (1 + 0.6 * hp)) * lift
# fringe: faint short hair low round the sides and back
fr = head & (Z < 0.04) & (Y > 1.70) & (Y < 1.775) & (np.abs(X) > 0.0)
fw = (np.clip(1 - np.abs(Y - 1.745) / 0.03, 0, 1) * np.clip((0.04 - Z) / 0.04, 0, 1) * 0.30)[..., None]
hair = np.array([70, 48, 36.0])
out = np.where((fr & ~cloth)[..., None], out * (1 - fw) + hair * fw, out)
# tonsure tuft: the dark oval on the crown, slightly forward of the top
d = np.sqrt((X / 0.036) ** 2 + ((Z - 0.035) / 0.028) ** 2)
tw = (np.clip((1.0 - d) / 0.25, 0, 1) * (Y > 1.80))[..., None]
rng = np.random.default_rng(3); n = rng.normal(0, 1, (H, W)); n = np.asarray(Image.fromarray(((n * 30) + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7))).astype(float) - 128
tuft = np.array([58, 40, 32.0])[None, None, :] + n[..., None] * 0.35
out = np.where(head[..., None], out * (1 - tw) + tuft * tw, out)
# skin tone toward the card, inside the mask only
mx2 = out.max(-1); mn2 = out.min(-1); sat2 = (mx2 - mn2) / (mx2 + 1e-6)
hue2 = np.degrees(np.arctan2(np.sqrt(3) * (out[..., 1] - out[..., 2]), 2 * out[..., 0] - out[..., 1] - out[..., 2])) % 360
eyes = np.nan_to_num(np.minimum(np.hypot(X - 0.0383, Y - 1.7397), np.hypot(X + 0.0383, Y - 1.7397)) < 0.026) & np.nan_to_num(Z > 0.06) & ((sat2 < 0.2) | (mx2 < 110))   # the painted whites, irises and lash line only
wrist = ((bone == "lowerarm_l") | (bone == "lowerarm_r")) & np.nan_to_num(np.hypot(Y - 1.418, Z - 0.02) < 0.072)   # the wrist skin inside the bell sleeve, not the gold cuff
hand = (bone == "hand_l") | (bone == "hand_r")
skinhue = ((hue2 < 40) | (hue2 > 350)) & (sat2 < 0.72) & (mx2 > 60)
hand = (bone == "hand_l") | (bone == "hand_r")
# the hands carry stray gold specks from the source paint: the hand's own median skin colour there
hs = inm & hand & (sat2 > 0.15) & (hue2 > 29) & (hue2 < 70)
hm = np.median(out[inm & hand & ~hs], 0) if (inm & hand & ~hs).any() else sk
out[hs] = hm
mx2 = out.max(-1); mn2 = out.min(-1); sat2 = (mx2 - mn2) / (mx2 + 1e-6)
hue2 = np.degrees(np.arctan2(np.sqrt(3) * (out[..., 1] - out[..., 2]), 2 * out[..., 0] - out[..., 1] - out[..., 2])) % 360
skinish = (hue2 < 45) | (hue2 > 340) | (sat2 < 0.15)   # pale highlights have no reliable hue
skin = inm & ~cloth & ~eyes & ((head & skinish) | ((hand | neckc | wrist) & skinish & (sat2 < 0.72)))
gain = np.array([0.77, 0.715, 0.675])   # ~ card / model at the 70th percentile (0.83, 0.79, 0.77), a little browner
out = np.where(skin[..., None], out * gain, out)
# dilate the edit 3 px into chart padding
delta = out - img; changed = np.abs(delta).sum(-1) > 1
dl = delta.copy(); ch = changed.copy()
for _ in range(3):
    s = np.zeros_like(dl); c = np.zeros(ch.shape)
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        s += np.roll(np.roll(dl * ch[..., None], dy, 0), dx, 1); c += np.roll(np.roll(ch, dy, 0), dx, 1)
    grow = ~ch & ~inm & (c > 0)
    dl[grow] = s[grow] / c[grow, None]; ch = ch | grow
res = np.clip(img + dl * ch[..., None], 0, 255).astype(np.uint8)
Image.fromarray(res).save(aout, quality=95) if aout.lower().endswith(".jpg") else Image.fromarray(res).save(aout)
print("[skin] mask texels", int(inm.sum()), "scalp", int(scalp.sum()), "skin toned", int(skin.sum()), "ref skin", sk.round())
if dbg:
    Image.fromarray((np.stack([scalp, skin, tw[..., 0] > 0.5], -1) * 255).astype(np.uint8)).save(os.path.join(dbg, "skin_masks.png"))
