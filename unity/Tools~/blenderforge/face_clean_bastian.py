"""face_clean_bastian.py ORIG.glb GROWN_DIR OUT_DIR [--debug DBG.png]  - Bastian's under-eye streaks and temple dot (2026-12-20).

Real-build head close-ups (runs 50595230408 / 50595134761, claude/bastian-clips dd8f7baa) still showed dark streaks under
both eyes and down his cheeks after hero-solids' L493 pass. Cause: the kit face is two halves of ~30 x 45 texels on a full
1024 atlas, the eye holes inside them are ringed by black gutter, and the game takes a texel's HUE from the mip-2 (4 x 4)
blur (SigilCharacterPainted kEvenLod): the gutter round the eye holes and the grey kit shading inside them bled into the
eyelids and cheeks as purple-black smears. No repaint of 30 texels holds that.

Run first (models/):  node uv_grow.mjs bastian GROWN1 --extend 1536 --seed -0.026,1.674,0.081 \
    --box -0.13,0.13,1.55,1.82,-0.02,0.2 --match -0.026,1.674,0.081 --gain 4
  node uv_grow.mjs bastian GROWN --in GROWN1 --seed 0.028,1.670,0.078 --box ... --match 0.028,1.670,0.078 --gain 4
That gives each face half its own place in a new strip under the atlas at 4x the texel density (16x the texels), re-baked
from the old place, so the head looks as before. This script then:
  1. re-points the small kit shading pieces that L493 mapped onto the face skin (UVs inside a face half's OLD footprint,
     3D in the head box) through the same old -> new transform as their half, so they keep showing the skin under them;
  2. fills every texel within FILL px of a face half that no face covers with the nearest face texel (EDT), so the blur and
     the mip chain only ever see skin round the eye holes and the chart border;
  3. softens dark outliers in the cheek / under-eye band (between the brow line and the mouth, outside the nose and the
     mouth slit): a texel darker than DARK x its smooth local skin (masked gaussian of the non-dark texels) is pulled to
     that skin at KEEP x its brightness ratio, so soft shading stays and smears go;
  4. writes the GLB (texture coordinates only) and the albedo as the shipped JPEG (q82, comment sb-tex-v1), normal (768 px
     wide, q88, sb-tex-v1) and AO from GROWN_DIR.
"""
import sys, os, shutil
import numpy as np
from PIL import Image
from scipy import ndimage
import glb_io as G

NAME = "SB_Hero_bastian_HD"
HEAD = (-0.13, 0.13, 1.55, 1.82, -0.02, 0.2)      # bind metres, y up, hero faces +z
FILL, DARK, KEEP, SIG, HEADFILL = 10, 0.86, 0.94, 5.0, 4
NTILT, SLIVER = 0.4, 1.5                           # face normal-map tilt kept; UV altitude (albedo px) below which flat
BAND = (1.645, 1.700)                              # cheek / under-eye band (y); brows at ~1.71, mouth slit at ~1.636
NOSE_X, MOUTH = 0.018, (1.630, 1.645, 0.035)       # keep |x| < NOSE_X (nose, philtrum); mouth slit box y0, y1, |x|

args = [a for a in sys.argv[1:]]
dbg = None
if "--debug" in args: i = args.index("--debug"); dbg = args[i + 1]; del args[i:i + 2]
orig, grown, out = args
j0, b0 = G.load(orig); j1, b1 = G.load(f"{grown}/{NAME}.glb")
p0 = j0["meshes"][0]["primitives"][0]; p1 = j1["meshes"][0]["primitives"][0]
F = G.acc(j1, b1, p1["indices"]).reshape(-1, 3).astype(np.int64)
P = G.acc(j1, b1, p1["attributes"]["POSITION"]).astype(float)
UV1 = G.acc(j1, b1, p1["attributes"]["TEXCOORD_0"]).astype(float)
UV0 = G.acc(j0, b0, p0["attributes"]["TEXCOORD_0"]).astype(float)
n0 = len(UV0)
alb = np.asarray(Image.open(f"{grown}/{NAME}_albedo.png").convert("RGB")).astype(np.float32)
H, W = alb.shape[:2]
h0 = Image.open(orig.replace(".glb", "_albedo.jpg")).size[1]
UV0 = UV0.copy(); UV0[:, 1] *= h0 / H                  # old UVs in the extended atlas
cen = P[F].mean(1)
inhead = np.all([(cen[:, k] >= HEAD[2 * k]) & (cen[:, k] <= HEAD[2 * k + 1]) for k in range(3)], axis=0)

# moved vertices (same index, new UV) and the face halves they belong to
moved = np.zeros(len(UV1), bool); moved[:n0] = np.abs(UV1[:n0] - UV0).max(1) * W > 0.3
mf = np.where(moved[F].all(1))[0]
halves = []
cu = UV1[F[mf]].mean(1)[:, 0]
for side in (-1, 1):
    fs = mf[(cu < 0.5) if side < 0 else (cu >= 0.5)]     # the two halves sit apart in the new strip
    vs = np.unique(F[fs])
    A = np.c_[UV0[vs], np.ones(len(vs))]
    T, *_ = np.linalg.lstsq(A, UV1[vs], rcond=None)    # old -> new affine (scale + offset)
    err = np.abs(A @ T - UV1[vs]).max() * W
    lo, hi = UV0[vs].min(0), UV0[vs].max(0)
    halves.append(dict(faces=fs, T=T, lo=lo, hi=hi))
    print(f"half {side:+d}: {len(fs)} faces, affine max err {err:.3f} px, old footprint {np.round(lo * [W, H])}-{np.round(hi * [W, H])}")

# 1. re-point the shading pieces
uvn = UV1.copy(); npieces = 0; repointed = []
pad = 2.0 / W
for t in np.where(inhead & ~moved[F].all(1))[0]:
    for hv in halves:
        q = UV0[F[t]] if F[t].max() < n0 else None
        if q is None: continue
        if np.all((q >= hv["lo"] - pad) & (q <= hv["hi"] + pad)):
            uvn[F[t]] = np.c_[q, np.ones(3)] @ hv["T"]; npieces += 1; repointed.append(t); break
print(f"shading pieces re-pointed: {npieces} triangles")

def raster(t, w, h):
    """texels (ys, xs, l1, l2, l3) of face t's UV footprint in a w x h map (new UVs)"""
    uv = uvn[F[t]] * [w, h] - 0.5
    x0, y0 = np.floor(uv.min(0)).astype(int); x1, y1 = np.ceil(uv.max(0)).astype(int)
    xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, w - 1) + 1), np.arange(max(y0, 0), min(y1, h - 1) + 1)); xs = xs.ravel(); ys = ys.ravel()
    a, bq, c = uv; den = (bq[1] - c[1]) * (a[0] - c[0]) + (c[0] - bq[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: return ys[:0], xs[:0], None
    l1 = ((bq[1] - c[1]) * (xs - c[0]) + (c[0] - bq[0]) * (ys - c[1])) / den
    l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den; l3 = 1 - l1 - l2
    m = (l1 >= -0.01) & (l2 >= -0.01) & (l3 >= -0.01)
    return ys[m], xs[m], np.c_[l1[m], l2[m], l3[m]]

# texel -> 3D for the face halves (new UVs); coverage of every face (texels no face covers are gutter)
cov = np.zeros((H, W), bool); pos = np.zeros((H, W, 3))
allf = np.concatenate([hv["faces"] for hv in halves])
for t in allf:
    ys, xs, l = raster(t, W, H)
    if l is None: continue
    cov[ys, xs] = True; pos[ys, xs] = l @ P[F[t]]
covall = np.zeros((H, W), bool); headcov = np.zeros((H, W), bool)
for t in range(len(F)):
    ys, xs, l = raster(t, W, H)
    if l is None: continue
    covall[ys, xs] = True
    if inhead[t]: headcov[ys, xs] = True
other = covall & ~cov
# the re-pointed pieces sit on the skin: each of their vertices takes the UV of the nearest face-half texel in 3D (the per-half
# affine left the centre-line pieces on chart-border texels: brown dots down the nose and under it)
from scipy.spatial import cKDTree
cy, cx = np.where(cov); kd = cKDTree(pos[cy, cx])
er = ndimage.binary_erosion(cov, iterations=2)
half_of = np.full((H, W), -1)
for k, hv in enumerate(halves):
    for t in hv["faces"]:
        ys, xs, l = raster(t, W, H)
        if l is not None: half_of[ys, xs] = k
trees = []
for k in range(len(halves)):
    ey, ex = np.where(er & (half_of == k)); trees.append((cKDTree(pos[ey, ex]), ey, ex))
# pieces = connected groups of re-pointed triangles (shared vertices); each group goes whole into the half nearest its centre
rp = np.array(repointed, np.int64); par = {}
def fd(a):
    while par.setdefault(a, a) != a: a = par[a]
    return a
for t in rp:
    for v in F[t][1:]: par[fd(v)] = fd(F[t][0])
groups = {}
for t in rp: groups.setdefault(fd(F[t][0]), []).append(t)
gaps = []
for g in groups.values():
    vs = np.unique(F[g]); c = P[vs].mean(0)
    k = int(np.argmin([tr[0].query(c)[0] for tr in trees])); tr, ey, ex = trees[k]
    d2, k2 = tr.query(P[vs]); uvn[vs] = np.c_[(ex[k2] + 0.5) / W, (ey[k2] + 0.5) / H]; gaps += list(d2)
if True:
    d2 = np.array(gaps); pv = rp
    print(f"pieces: {len(groups)} pieces, {len(d2)} vertices snapped to skin texels (median 3D gap {np.median(d2) * 1000:.1f} mm)")
lum = alb @ np.array([0.2126, 0.7152, 0.0722], np.float32)

# 3. dark outliers in the cheek band
y, x = pos[..., 1], pos[..., 0]
band = cov & (y > BAND[0]) & (y < BAND[1]) & (np.abs(x) > NOSE_X) & ~((y > MOUTH[0]) & (y < MOUTH[1]) & (np.abs(x) < MOUTH[2]))
med = np.median(lum[cov])
ok = cov & (lum > 0.8 * med)
wsum = ndimage.gaussian_filter(ok.astype(np.float32), SIG)
ref = np.stack([ndimage.gaussian_filter(alb[..., k] * ok, SIG) for k in range(3)], -1) / np.maximum(wsum, 1e-4)[..., None]
rl = ref @ np.array([0.2126, 0.7152, 0.0722], np.float32)
ratio = lum / np.maximum(rl, 1)
dark = band & (ratio < DARK)
new = alb.copy()
tgt = ref * np.clip(KEEP + (ratio - DARK) * 0.3, KEEP - 0.04, 1.0)[..., None]
new[dark] = tgt[dark]
# feather: 1-texel ring around the changed texels takes half the change
ring = ndimage.binary_dilation(dark) & ~dark & band
new[ring] = 0.5 * alb[ring] + 0.5 * tgt[ring] * (ratio[ring] < 0.97)[..., None] + 0.5 * alb[ring] * (ratio[ring] >= 0.97)[..., None]
print(f"cheek band: {band.sum()} texels, {dark.sum()} dark texels softened (median skin lum {med:.0f})")

# 2. gutter fill round both halves
dist, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
gut = ~covall & (dist <= FILL)
new[gut] = new[iy[gut], ix[gut]]
# the head's other small charts stay in place: their gutter (texels no face covers, within HEADFILL px) takes the nearest
# head texel, so the blur stops pulling black into the cheeks, temples and ears
hcov = headcov & ~cov
dist2, (iy2, ix2) = ndimage.distance_transform_edt(~hcov, return_indices=True)
gut2 = ~covall & ~gut & (dist2 <= HEADFILL)
new[gut2] = new[iy2[gut2], ix2[gut2]]
print(f"gutter: {gut.sum()} texels round the face halves, {gut2.sum()} round the other head charts")

os.makedirs(out, exist_ok=True)
# GLB: new texture coordinates only
b1 = bytearray(b1)
G.write_acc(b1, j1, p1["attributes"]["TEXCOORD_0"], uvn)
G.save(f"{out}/{NAME}.glb", j1, b1)
MARK = b"sb-tex-v1"
Image.fromarray(new.clip(0, 255).astype(np.uint8)).save(f"{out}/{NAME}_albedo.jpg", "JPEG", quality=82, optimize=True, progressive=True, comment=MARK)
nm = Image.open(f"{grown}/{NAME}_normal.png").convert("RGB")
if nm.width > 768: nm = nm.resize((768, round(nm.height * 768 / nm.width)), Image.LANCZOS)
# normal map: the face halves keep NTILT of their tilt (the mesh carries the face's shape; TRELLIS bake noise read as dark
# streaks), and UV slivers (altitude < SLIVER px: their tangent frame is ill-defined, the eye-crease wedges) go flat
na = np.asarray(nm).astype(np.float32); nh, nw = na.shape[:2]; flat = np.array([128, 128, 255], np.float32)
def alt(t):
    q = uvn[F[t]] * [W, H]; d1, d2 = q[1] - q[0], q[2] - q[0]; ar = abs(d1[0] * d2[1] - d1[1] * d2[0]); e = max(np.linalg.norm(q[k] - q[(k + 1) % 3]) for k in range(3))
    return ar / max(e, 1e-9)
nsl = 0
for t in allf:
    ys, xs, l = raster(t, nw, nh)
    if l is None: continue
    if alt(t) < SLIVER:
        nsl += 1; yy, xx = np.clip(np.r_[ys, ys + 1, ys - 1], 0, nh - 1), np.clip(np.r_[xs, xs + 1, xs - 1], 0, nw - 1); na[yy, xx] = flat
    else:
        na[ys, xs] = flat + (na[ys, xs] - flat) * NTILT
for t in repointed:
    ys, xs, l = raster(t, nw, nh)
    if l is not None and alt(t) < SLIVER: na[ys, xs] = flat
nm = Image.fromarray(na.clip(0, 255).astype(np.uint8))
print(f"normal map: face tilt x{NTILT}, {nsl} sliver triangles flat")
nm.save(f"{out}/{NAME}_normal.jpg", "JPEG", quality=88, optimize=True, progressive=True, comment=MARK)
Image.open(f"{grown}/{NAME}_ao.png").convert("L").save(f"{out}/{NAME}_ao.jpg", "JPEG", quality=90)
if dbg:
    d = new.copy(); d[dark] = [0, 255, 0]; d[gut] = [0, 0, 255]
    Image.fromarray(d.clip(0, 255).astype(np.uint8)).save(dbg)
print("wrote", out)
