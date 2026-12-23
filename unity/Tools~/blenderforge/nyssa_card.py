"""Repaints Nyssa's HD maps to match her portrait card (numpy + PIL, no Blender).

    py nyssa_card.py HERO_HD.glb SRC_ALBEDO.jpg OUT_DIR

Card: deep purple moth wings (dark plum at the root, violet to lilac outward, dark veins and a dark edge band) with
glowing violet eye-spots ringed in black; black-violet leather body and hood; steel daggers.
Writes OUT_DIR/SB_Hero_nyssa_HD_albedo.jpg, _glow.png (half size: eye-spot cores, eyes and brooch; the mask doubles
the PNG's brightness, HeroModels.MaskFromGlow, so 95-115 here burn at 190-230)
and _mat.png (blades as steel). Parts are found from the mesh, not from texel colour alone:
  wings   faces whose three vertices are bound >= 0.5 to wing_l / wing_r; pattern from each texel's rest 3D position
          (distance and angle from the wing bone in the wing's own plane); eye-spots where the source has its purple dots
  blades  hand-bound faces whose source paint is saturated purple, far from the wrist
  face    Head-bound faces with warm skin paint: kept, eyes found as the darkest skin texels get the glow
  rest    leather: sRGB ~51,38,59 median (dark-armour-brightness-targets: Vex's proven cloth), shading damped
"""
import sys, os, json, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G

glb, src, outd = sys.argv[1:4]
parts = json.load(open(sys.argv[4])) if len(sys.argv) > 4 else None   # nyssa_parts.py's PARTS.json (new parts' blocks)
h = G.Hero(glb); F, UV = h.F, h.UV
V0, Gm = h.skin()
names = [h.j['nodes'][k]['name'] for k in h.joints]
A = np.asarray(Image.open(src).convert("RGB")).astype(float) / 255
if parts and A.shape[0] < parts["atlas"][1]:   # the atlas grew a strip at the bottom: old paint on top
    A = np.r_[A, np.zeros((parts["atlas"][1] - A.shape[0], A.shape[1], 3))]
H, W = A.shape[:2]

def wsum(bone):
    bi = names.index(bone); return ((h.J == bi) * h.W).sum(1)
wl, wr = wsum("wing_l"), wsum("wing_r")
hand = wsum("hand_l") + wsum("hand_r"); head = wsum("Head")
fw_l = (wl[F] >= 0.5).all(1); fw_r = (wr[F] >= 0.5).all(1)

# ---- rasterise faces into the atlas: per texel face id + barycentrics (later faces win; wings drawn last)
fid = np.full((H, W), -1); bary = np.zeros((H, W, 3))
def raster(order):
    for t in order:
        uv = UV[F[t]] * [W, H]; xs, ys = uv[:, 0], uv[:, 1]
        x0, x1 = max(int(xs.min()), 0), min(int(xs.max()) + 1, W); y0, y1 = max(int(ys.min()), 0), min(int(ys.max()) + 1, H)
        if x0 >= x1 or y0 >= y1: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-12: continue
        l0 = ((ys[1] - ys[2]) * (X - xs[2]) + (xs[2] - xs[1]) * (Y - ys[2])) / den
        l1 = ((ys[2] - ys[0]) * (X - xs[2]) + (xs[0] - xs[2]) * (Y - ys[2])) / den; l2 = 1 - l0 - l1
        e = -0.02; m = (l0 >= e) & (l1 >= e) & (l2 >= e)
        if not m.any(): continue
        fid[y0:y1, x0:x1][m] = t; bary[y0:y1, x0:x1][m] = np.stack([l0, l1, l2], -1)[m]
wingf = fw_l | fw_r
raster(np.where(~wingf)[0]); raster(np.where(wingf)[0])
has = fid >= 0; T = np.where(has, fid, 0)
P = (V0[F[T]] * bary[..., None]).sum(2)  # rest position per texel (H,W,3)

L = A @ [0.3, 0.59, 0.11]; mx, mn = A.max(2), A.min(2); chroma = mx - mn
# face classes per texel
cls = np.zeros((H, W), int)  # 0 none, 1 leather, 2 wing_l, 3 wing_r, 4 blade, 5 skin
cls[has] = 1
inblk = np.zeros((H, W), bool)
if parts:
    for nm, (bu0, bv0, bu1, bv1) in parts["blocks"].items():
        inblk[int(bv0 * H) - 6:int(bv1 * H) + 6, int(bu0 * W) - 6:int(bu1 * W) + 6] = True
cls[has & fw_l[T]] = 2; cls[has & fw_r[T]] = 3
fmean_hand = hand[F].mean(1); fmean_head = head[F].mean(1)
purple = (A[..., 2] > A[..., 1] + 0.08) & (A[..., 0] > A[..., 1] + 0.03) & (chroma > 0.15)
blade_t = has & (fmean_hand[T] > 0.9) & purple
cls[blade_t] = 4
warm = (A[..., 0] > A[..., 2] + 0.03) & (A[..., 0] >= A[..., 1]) & (L > 0.07)
fcen = V0[F].mean(1); facezone = (fmean_head > 0.3) & (fcen[:, 1] > 1.42) & (fcen[:, 2] > 0.0)
cls[has & facezone[T] & warm] = 5
cls[inblk] = 0   # new parts are painted in their own blocks below

out = A.copy(); glow = np.zeros((H, W)); metal = np.zeros((H, W)); smooth = np.full((H, W), 90.0)

# ---- leather: Vex's proven dark cloth (sRGB 51,38,59 median), shading damped (L265)
lm = cls == 1
med = np.median(L[lm]); soft = 0.25
k = np.clip((L + soft) / (med + soft), 0.75, 1.35)
leather = np.array([33, 30, 36]) / 255   # proofs 50676008777 / 50682002691: 51,38,59 and 36,29,42 still read as flat indigo when lit; the card's leather is black with a violet sheen
out[lm] = leather * k[lm][:, None]
# brooch at the hood's point (card: a violet gem on a dark rim), measured on a front render of the rest pose
bc = np.array([0.0161, 1.295, 0.103])
db = np.linalg.norm(P - bc, axis=2) / 0.014
front = P[..., 2] > 0.07
gem = lm & front & (db < 0.72); rim = lm & front & (db >= 0.72) & (db < 1.0)
out[rim] = np.array([70, 66, 80]) / 255
hl = np.clip(1 - np.linalg.norm((P - bc - [-0.003, 0.004, 0]) , axis=2) / 0.004, 0, 1)
out[gem] = (np.array([120, 60, 200]) / 255) * (1 - hl[gem][:, None]) + hl[gem][:, None] * np.array([235, 200, 255]) / 255
glow[gem] = 75

# ---- blades: steel
bm = cls == 4
kb = np.clip((L + 0.2) / (np.median(L[bm]) + 0.2), 0.7, 1.4) if bm.any() else 1
out[bm] = (np.array([168, 170, 182]) / 255) * (kb[bm][:, None] if bm.any() else 1)
metal[bm] = 200; smooth[bm] = 170

# ---- wings
spot_src = (A[..., 2] > A[..., 0] - 0.02) & (A[..., 2] > A[..., 1] + 0.06) & (L < 0.45)
for c, bone in ((2, "wing_l"), (3, "wing_r")):
    m = cls == c
    if not m.any(): continue
    root = (Gm[h.joints[names.index(bone)]])[:3, 3]
    pts = P[m]
    # wing plane by PCA
    q = pts - pts.mean(0); _, _, vt = np.linalg.svd(q, full_matrices=False); e1, e2 = vt[0], vt[1]
    rel = pts - root; x, y = rel @ e1, rel @ e2
    rho = np.hypot(x, y); th = np.arctan2(y, x)
    # outer edge per angle bin
    nb = 90; bi = ((th + np.pi) / (2 * np.pi) * nb).astype(int) % nb
    edge = np.zeros(nb)
    for b in range(nb):
        s = rho[bi == b]
        edge[b] = np.percentile(s, 99.5) if len(s) > 20 else 0
    for _ in range(3): edge = np.maximum(edge, 0.5 * (np.roll(edge, 1) + np.roll(edge, -1)) * 0.98)
    r = np.clip(rho / np.maximum(edge[bi], 1e-3), 0, 1.2)
    # base gradient: dark plum root -> deep purple -> violet -> lilac, then the dark edge band
    stops = np.array([[0.00, 34, 18, 46], [0.25, 50, 26, 74], [0.55, 80, 42, 118], [0.82, 108, 68, 146], [0.92, 90, 56, 124], [0.96, 34, 22, 40], [1.20, 26, 18, 30]])   # darker than first cut: sunlit backs read pink-lilac (proof 50676008777)
    col = np.stack([np.interp(r, stops[:, 0], stops[:, i]) for i in (1, 2, 3)], -1) / 255
    # veins: thin dark lines radiating from the root, fading in the edge band
    thw = th + 0.10 * np.sin(rho * 9.0 + th * 3.0) * r  # veins bend outward
    vk = 9.0; ph = (thw * vk / np.pi) % 1.0; vd = np.minimum(ph, 1 - ph)
    vw = 0.035 + 0.035 * (1 - r)
    vein = np.clip(1 - vd / vw, 0, 1) * np.clip((0.95 - r) / 0.2, 0, 1) * np.clip((r - 0.08) / 0.1, 0, 1)
    col = col * (1 - 0.55 * vein[:, None])
    # keep a little of the source's folds (damped)
    Lw = L[m]; lwm = np.median(Lw[~spot_src[m]])
    col = col * np.clip((Lw + 0.5) / (lwm + 0.5), 0.85, 1.12)[:, None]
    # eye-spots at the source's purple dots (clustered in 3D)
    sp = spot_src[m]
    cents = []
    if sp.any():
        sp_pts = pts[sp]; left = np.ones(len(sp_pts), bool)
        while left.any():
            i0 = np.where(left)[0][0]; cpt = sp_pts[i0]
            for _ in range(5):
                nn = left & (np.linalg.norm(sp_pts - cpt, axis=1) < 0.05); cpt = sp_pts[nn].mean(0)
            nn = left & (np.linalg.norm(sp_pts - cpt, axis=1) < 0.06)
            if nn.sum() > 40:
                rad = np.percentile(np.linalg.norm(sp_pts[nn] - cpt, axis=1), 95)
                cents.append((cpt, max(rad, 0.02)))
            left &= ~nn
    g = np.zeros(len(pts))
    for cpt, rad in cents:
        R = 1.7 * rad  # card eye-spots are bigger than the dots
        d = np.linalg.norm(pts - cpt, axis=1) / R
        core = np.clip((0.40 - d) / 0.08, 0, 1); ring = np.clip(1 - np.abs(d - 0.64) / 0.26, 0, 1) * (d > 0.38)   # a wider ring: 1 px at battle size in daylight (proof 50682002691)
        halo = np.clip(1 - np.abs(d - 0.92) / 0.1, 0, 1)
        col = col * (1 - ring[:, None] * 0.85) + halo[:, None] * (np.array([130, 96, 170]) / 255 - col) * 0.5
        col = col * (1 - core[:, None]) + core[:, None] * np.array([100, 50, 170]) / 255
        g = np.maximum(g, core * 22)   # 95 blew the cores out to white lamps at game size (proof 50676008777)
    out[m] = col; glow[m] = g
    print(bone, "texels", m.sum(), "eye-spots", len(cents), [round(float(c[1]), 3) for c in cents])

# ---- skin: cooled toward the card's pale lilac; eyes glow violet (card: masked face, violet eyes)
sm = cls == 5
if sm.any():
    sk = A[sm]; skl = sk @ [0.3, 0.59, 0.11]
    out[sm] = 0.8 * (0.5 * sk + 0.5 * skl[:, None] * np.array([1.0, 0.9, 1.12]))
    # eye centres measured on a front render of the rest pose (her head sits 1.4 cm right of x = 0)
    eyes = [np.array([-0.0077, 1.5001, 0.0961]), np.array([0.0365, 1.5014, 0.0954])]
    hm = has & facezone[T]
    pe = P[hm]; oc = out[hm]; gg = glow[hm]
    for ec in eyes:
        d = np.linalg.norm((pe - ec) * [1, 2.0, 0.5], axis=1) / 0.0085  # almond: wide, short
        iris = np.clip((1 - d) / 0.3, 0, 1)
        oc = oc * (1 - iris[:, None]) + iris[:, None] * np.array([160, 95, 240]) / 255
        gg = np.maximum(gg, iris * 115)
    out[hm] = oc; glow[hm] = gg
print("classes:", {n: int((cls == i).sum()) for i, n in enumerate(["none", "leather", "wing_l", "wing_r", "blade", "skin"])})
print("leather median sRGB:", np.round(np.median(out[lm], 0) * 255).astype(int))

# ---- new parts (nyssa_parts.py): painted in their own blocks
if parts:
    cls[inblk] = 0
    for nm, (bu0, bv0, bu1, bv1) in parts["blocks"].items():
        y0, y1, x0, x1 = int(bv0 * H) - 6, int(bv1 * H) + 6, int(bu0 * W) - 6, int(bu1 * W) + 6
        yy, xx = np.mgrid[y0:y1, x0:x1]
        u = np.clip((xx + .5 - bu0 * W) / ((bu1 - bu0) * W), 0, 1); v = np.clip((yy + .5 - bv0 * H) / ((bv1 - bv0) * H), 0, 1)
        if nm.startswith("antenna"):
            # feather: u along the antenna, v across (0.5 = shaft). Smoky lilac vane, dark shaft, barb lines swept to the tip,
            # darker at the vane's root and its edge
            t, sd_ = u, (v - 0.5) * 2; a = np.abs(sd_)
            base = np.array([118, 96, 140]) / 255 * (0.75 + 0.3 * np.clip((t - 0.2) / 0.5, 0, 1))[..., None]
            barb = 0.5 + 0.5 * np.cos((t * 90 - a * 14) * np.pi)
            col = base * (0.82 + 0.18 * barb[..., None]) * (1 - 0.35 * np.clip((a - 0.75) / 0.25, 0, 1))[..., None]
            shaft = np.clip(1 - a / 0.08, 0, 1)
            col = col * (1 - shaft[..., None]) + shaft[..., None] * np.array([52, 40, 62]) / 255
            out[y0:y1, x0:x1] = col
        elif nm == "patch_leather":
            # flat leather for faces moved off another kind's texels (nyssa_parts.py: her shoulder spikes)
            out[y0:y1, x0:x1] = leather * 0.95
        elif nm == "patch_wingroot":
            # the wing-arm web faces (nyssa_parts.py), at the wing root's dark plum
            out[y0:y1, x0:x1] = np.array([50, 28, 68]) / 255
        elif nm == "capelet":
            # cloak: u round her (columns), v collar (0) to hem (1). Charcoal, a step lighter than the
            # leather so it reads as its own layer; a few broad soft folds, a worn darker hem, a faint cloth grain. The long back
            # in (70, 64, 78) with 38 folds read as pale streaked hair in the game's light (proof 50743475967)
            rng = np.random.default_rng(11)
            fold = 0.5 + 0.5 * np.cos(u * 2 * np.pi * 15 + 1.3 * np.sin(u * 2 * np.pi * 7))
            fold = fold * np.clip(v * 1.6, 0.25, 1)          # folds open toward the hem
            grain = 1 + 0.05 * (rng.random(u.shape) - 0.5)
            shade = (0.92 + 0.13 * fold) * (1.06 - 0.22 * np.clip((v - 0.7) / 0.3, 0, 1)) * grain
            col = np.array([43, 39, 48]) / 255 * shade[..., None]   # the card's cloak is charcoal grey, lighter than the near-black leather
            out[y0:y1, x0:x1] = col
        cls[y0:y1, x0:x1] = 9

# ---- dilate painted classes into the gutter (8 passes) so mips don't pull the old paint in
changed = cls > 0
o2 = out.copy(); g2 = glow.copy(); filled = changed.copy()
for _ in range(8):
    acc = np.zeros_like(o2); ga = np.zeros_like(g2); n = np.zeros((H, W))
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        sh = np.roll(filled, (dy, dx), (0, 1)); acc += np.roll(o2, (dy, dx), (0, 1)) * sh[..., None]; ga += np.roll(g2, (dy, dx), (0, 1)) * sh; n += sh
    new = (~filled) & (n > 0)
    o2[new] = acc[new] / n[new][:, None]; g2[new] = ga[new] / n[new]; filled |= new
os.makedirs(outd, exist_ok=True)
Image.fromarray((np.clip(o2, 0, 1) * 255).round().astype(np.uint8)).save(os.path.join(outd, "SB_Hero_nyssa_HD_albedo.jpg"), quality=95)
gi = Image.fromarray(np.clip(g2, 0, 255).astype(np.uint8)).resize((W // 2, H // 2), Image.BILINEAR)
Image.merge("RGB", (gi, gi, gi)).save(os.path.join(outd, "SB_Hero_nyssa_HD_glow.png"))
mt = Image.fromarray(np.stack([metal, smooth, np.zeros_like(metal)], -1).astype(np.uint8)).resize((W // 2, H // 2), Image.NEAREST)
mt.save(os.path.join(outd, "SB_Hero_nyssa_HD_mat.png"))
