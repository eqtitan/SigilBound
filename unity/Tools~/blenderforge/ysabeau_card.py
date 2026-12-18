"""Ysabeau to her card (hero-solids, 2026-12-17; gear-physics write-up ysabeau-card-mismatch.md). Patches the shipped kit
GLB and albedo in place (a kit rebuild would wipe her later patches, L359):
- wings: the flat mint panels become card parchment (warm tan, lighter between the ribs as if lit through, fine veins,
  a darker aged edge); the gold stick ribs become dark wood; the fan is scaled to WING_K about its root (vertices,
  the sb_35/36 bone offsets and their inverse bind matrices), so the chain layout, skinning and fold rules keep their shape
- chest: the torso faces that read the old gold rib texels (the flat yellow shard) become a brown leather strap with a
  brass buckle
- upper arms: the patchy skin bake (black/orange blotches) becomes a teal sleeve, as on her card
  python ysabeau_card.py IN.glb IN_albedo.jpg OUT.glb OUT_albedo.jpg [WING_K]"""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
import glb_io

src, alb, dst, dalb = sys.argv[1:5]; K = float(sys.argv[5]) if len(sys.argv) > 5 else 0.72
h = glb_io.Hero(src); j, binb = glb_io.load(src); binb = bytearray(binb)
dom = h.J[np.arange(len(h.V)), h.W.argmax(1)]; names = np.array([h.jnames[d] for d in dom], dtype=str)
P, _ = h.skin()
wid = glb_io.weld(h.V); fl = glb_io.components(h.F, wid)
comp = np.zeros(len(h.V), int)
for k in range(3): comp[h.F[:, k]] = fl
sbj = [i for i, n in enumerate(h.jnames) if n.startswith("sb_3")]
anysb = np.zeros(len(h.V), bool)
for k in range(4): anysb |= np.isin(h.J[:, k], sbj) & (h.W[:, k] > 0.01)
wing = np.isin(comp, np.unique(comp[anysb]))

img = Image.open(alb).convert("RGB"); W, H = img.size; A = np.array(img).astype(np.float32)
def fmask(faces):
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    for f in faces: d.polygon([(h.UV[i, 0] * W, h.UV[i, 1] * H) for i in f], fill=255)
    return np.array(m.filter(ImageFilter.MaxFilter(3))) > 0   # 1 px bleed past the island edge, as the bake does
fcomp = comp[h.F[:, 0]]
rng = np.random.default_rng(7)
def noise(scale):
    n = rng.random((H // scale + 2, W // scale + 2)).astype(np.float32)
    return np.array(Image.fromarray((n * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)).astype(np.float32) / 255.0

# wing components: membrane (greenish) or rib (yellowish) by their texels
mem_m = np.zeros((H, W), bool); rib_m = np.zeros((H, W), bool)
for c in np.unique(comp[wing]):
    m = fmask(h.F[fcomp == c]); px = A[m]
    if len(px) == 0: continue
    r, g, b = px.mean(0)
    (mem_m if g > r else rib_m)[m] = True
mem_m &= ~rib_m
# membrane: parchment, lit through (brighter away from the ribs and island edges), veins, aged edge
from scipy import ndimage
dist = ndimage.distance_transform_edt(mem_m)
lit = np.clip(dist / 18.0, 0, 1)
n1, n2 = noise(6), noise(2)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
vein = (np.abs(np.sin((xx * 0.9 + yy * 0.35 + n1 * 40) * 0.22)) < 0.06).astype(np.float32) * 0.5 \
     + (np.abs(np.sin((xx * -0.3 + yy * 0.8 + n1 * 30) * 0.15)) < 0.05).astype(np.float32) * 0.35
# the game lights the open fan from behind and above: these read ~1.5x brighter in the build than offline (review 50225003266)
base_edge = np.array([80, 58, 36], np.float32); base_mid = np.array([150, 128, 92], np.float32)
col = base_edge[None, None] * (1 - lit[..., None]) + base_mid[None, None] * lit[..., None]
col *= (0.9 + 0.12 * n1 + 0.06 * n2)[..., None]
col *= (1 - 0.22 * np.clip(vein, 0, 1))[..., None]
A[mem_m] = col[mem_m]
# ribs: dark wood with grain
grain = 0.85 + 0.15 * np.sin(yy * 0.9 + n2 * 6)
wood = np.array([56, 36, 22], np.float32)[None, None] * (grain * (0.92 + 0.1 * n1))[..., None]
A[rib_m] = wood[rib_m]

# chest: the flat yellow piece is a strap (the small spine_03 component through the shard spot, gold texels) -> brown
# leather, shaded by the old texels' light; the shard spot itself (its faces) -> a brass buckle
s = (P[:, 0] > 0.07) & (P[:, 0] < 0.14) & (P[:, 1] > 1.29) & (P[:, 1] < 1.38) & (P[:, 2] > 0.10)
strap_c = [c for c in np.unique(comp[s]) if (comp == c).sum() < 600]
sm = fmask(h.F[np.isin(fcomp, strap_c)])
lum = A[..., :3].mean(-1); lum = lum / max(lum[sm].mean(), 1)
A[sm] = (np.array([66, 43, 29], np.float32)[None] * np.clip(0.85 + 0.2 * lum[sm], 0.75, 1.1)[:, None])
sf = [f for f in h.F if s[f].all()]
A[fmask(sf)] = np.array([66, 43, 29], np.float32)   # the old shard faces: same dark leather as the strap
def area(f):
    a, b = h.UV[f[1]] - h.UV[f[0]], h.UV[f[2]] - h.UV[f[0]]; return abs(a[0] * b[1] - a[1] * b[0])
big = max(sf, key=area); cx, cy = h.UV[big].mean(0) * [W, H]          # small dull-brass buckle frame on the biggest face
bk = Image.new("L", (W, H), 0); ImageDraw.Draw(bk).rectangle([cx - 3, cy - 3, cx + 3, cy + 3], outline=255, width=2)
bm = np.array(bk) > 0
A[bm] = np.array([132, 104, 56], np.float32)
# the pale mint patch above it on the tunic front (the same flat piece, lit) -> the tunic's own olive, keeping its light
C = P[h.F].mean(1); uvc = h.UV[h.F].mean(1)
pxc = A[np.clip((uvc[:, 1] * H).astype(int), 0, H - 1), np.clip((uvc[:, 0] * W).astype(int), 0, W - 1)]
mint = ~np.isin(fcomp, strap_c) & (C[:, 1] > 1.36) & (C[:, 1] < 1.5) & (C[:, 2] > 0) & (pxc[:, 1] > pxc[:, 0] + 5) & (pxc.sum(1) > 250)
olive = np.median(pxc[~np.isin(fcomp, strap_c) & (C[:, 1] > 1.36) & (C[:, 1] < 1.5) & (C[:, 2] > 0) & ~mint & (pxc.sum(1) > 120)], axis=0); print("olive", olive)
mm = fmask(h.F[mint]); A[mm] = olive[None] * np.clip(0.8 + 0.3 * lum[mm], 0.7, 1.15)[:, None]
# upper arms: the arm pieces (not the shoulder faces of the torso) -> teal sleeve with soft folds
arm = np.isin(names, ["upperarm_l", "upperarm_r"])
armc = [c for c in np.unique(comp[arm]) if np.isin(names[comp == c], ["hand_l", "hand_r"]).any()]   # the arm pieces, not the torso
am = fmask([f for f in h.F if arm[f].all() and comp[f[0]] in armc])
sleeve = np.array([34, 86, 78], np.float32)[None, None] * (0.82 + 0.2 * n1 + 0.06 * n2)[..., None]
A[am] = sleeve[am]
Image.fromarray(np.clip(A, 0, 255).astype(np.uint8)).save(dalb, quality=92)

# wing scale about the fan root (sb_35_0 / sb_36_0 share it)
prim = j["meshes"][0]["primitives"][0]; ai = prim["attributes"]["POSITION"]
Mb = np.linalg.inv(h.IBM)                      # bind globals in mesh space
ji = {n: i for i, n in enumerate(h.jnames)}
R = Mb[ji["sb_35_0"]][:3, 3]
V = h.V.copy(); V[wing] = R + K * (V[wing] - R)
glb_io.write_acc(binb, j, ai, V)
for n in sbj:
    nm = h.jnames[n]
    if nm.endswith("_0"): continue
    Mb[n][:3, 3] = R + K * (Mb[n][:3, 3] - R)
sk = j["skins"][0]; IBM = np.linalg.inv(Mb).transpose(0, 2, 1).reshape(-1, 16)
glb_io.write_acc(binb, j, sk["inverseBindMatrices"], IBM)
for i, nd in enumerate(j["nodes"]):
    nm = nd.get("name", "")
    if nm.startswith(("sb_35_", "sb_36_")) and not nm.endswith("_0"):
        nd["translation"] = [float(x) * K for x in nd["translation"]]
glb_io.save(dst, j, binb)
print(f"[ysabeau_card] membrane {mem_m.sum()} px, ribs {rib_m.sum()} px, strap {sm.sum()} px, buckle {bm.sum()} px, mint patch {mm.sum()} px, sleeves {am.sum()} px; "
      f"wing x{K}: {wing.sum()} verts about {np.round(R, 3)}")
