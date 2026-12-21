"""Vorgrim v3 body paint (character TD, 2026-12-21): the approved concept projected onto the front of the remeshed body, the
generator's paint matched to it everywhere else, steel lifted to a medium grey for game light (L459), and the glow and
metal maps.

    python paint_vorgrim.py P0_BODY.glb CONCEPT_CLEAN.png CAM.npy OUT_DIR [CAM_HEAD.npy]      (python with numpy, scipy, Pillow)

P0_BODY.glb is p0_part's remesh (generated pose, the UVs the rig keeps, its 2048 albedo embedded). CAM.npy is the concept's
camera fitted to the mesh silhouette (camfit_vorgrim.py, kept as artgen/sources/vorgrim/v3/cam_body.npy: yaw, pitch, distance, scale, centre x, y; IoU 0.93), CAM_HEAD.npy the
same fit on the head alone. TRELLIS-2 kept the shapes but lost the paint that makes him read: the lava star and cracks came
back as a small dull-yellow mark, the eyes dark, the scales one flat crimson, the steel charcoal (median sRGB 54).
Writes OUT_DIR/body_albedo.jpg (2048), body_glow.png (1024: lava and eyes; the game doubles its brightness into the glow
mask) and body_mat.png (512: R metal, G smoothness; steel plates only).
A texel takes the concept's colour where the camera sees it, the surface faces it, and it is clear of silhouette and depth
edges (the fit is off by 3-6 px there); elsewhere the generator's colour, moved class by class (steel, scales, lava) onto
the concept's mean and spread so no seam shows between the two."""
import sys, io, os, numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as ndi
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glbmesh_min as glbmesh

src, concept, camf, out = sys.argv[1:5]
m = glbmesh.load(src); P, UV, I = m["P"], m["UV"], m["I"]
tex = np.asarray(Image.open(io.BytesIO(m["img"])).convert("RGB")).astype(np.float32); TH, TW = tex.shape[:2]
con = np.asarray(Image.open(concept).convert("RGB")).astype(np.float32); CH, CW = con.shape[:2]
cam = np.load(camf); camh = np.load(sys.argv[5]) if len(sys.argv) > 5 else None
sm = lambda e0, e1, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - e0) / (e1 - e0), 0, 1))
lum = lambda a: a @ np.array([0.299, 0.587, 0.114], np.float32)

def proj(p, P):
    yaw, pitch, d, s, cx, cy = p
    cyw, syw, cp, sp = np.cos(yaw), np.sin(yaw), np.cos(pitch), np.sin(pitch)
    x = P[:, 0] * cyw + P[:, 2] * syw; z = -P[:, 0] * syw + P[:, 2] * cyw; y = P[:, 1]
    y2 = y * cp - z * sp; z2 = y * sp + z * cp; k = d / (d - z2)
    return np.stack([cx + s * x * k, cy - s * y2 * k, z2], 1)
def viewdir(p):   # unit vector toward the camera, in mesh space (the gradient of proj's depth)
    yaw, pitch = p[0], p[1]
    return np.array([-np.sin(yaw) * np.cos(pitch), np.sin(pitch), np.cos(yaw) * np.cos(pitch)])

def raster(T2, W, H, depth=None):
    """triangle id and barycentrics per pixel; with depth (n,3): nearest wins (larger = nearer)"""
    tid = np.full((H, W), -1, np.int32); bc = np.zeros((H, W, 3), np.float32); zb = np.full((H, W), -1e9, np.float32)
    for f in range(len(T2)):
        a, b, c = T2[f]; x0 = max(int(np.floor(min(a[0], b[0], c[0]))), 0); x1 = min(int(np.ceil(max(a[0], b[0], c[0]))), W - 1)
        y0 = max(int(np.floor(min(a[1], b[1], c[1]))), 0); y1 = min(int(np.ceil(max(a[1], b[1], c[1]))), H - 1)
        if x1 < x0 or y1 < y0: continue
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
        w1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den; w2 = 1 - w0 - w1
        ins = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4)
        if depth is not None:
            z = w0 * depth[f, 0] + w1 * depth[f, 1] + w2 * depth[f, 2]; ins &= z > zb[y0:y1 + 1, x0:x1 + 1]
            zb[y0:y1 + 1, x0:x1 + 1][ins] = z[ins]
        tid[y0:y1 + 1, x0:x1 + 1][ins] = f
        bc[y0:y1 + 1, x0:x1 + 1][ins] = np.stack([w0, w1, w2], -1)[ins]
    return tid, bc, zb

# smooth normals across the UV splits (weld by position)
key = np.round(P * 1e5).astype(np.int64); _, pid = np.unique(key, axis=0, return_inverse=True); pid = pid.ravel()
fn = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); vn = np.zeros((pid.max() + 1, 3))
for k in range(3): np.add.at(vn, pid[I[:, k]], fn)
vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12); N = vn[pid]

# texel -> surface point and normal
tid, bc, _ = raster(UV[I] * [TW, TH], TW, TH); cov = tid >= 0; t = tid[cov]; b = bc[cov].astype(np.float64)
X = (P[I[t]] * b[:, :, None]).sum(1); Nn = (N[I[t]] * b[:, :, None]).sum(1); Nn /= np.maximum(np.linalg.norm(Nn, axis=1, keepdims=True), 1e-12)
print(f"[paint] {cov.sum()} texels on {len(I)} triangles")

cmask = np.abs(con - 228).max(2) > 26; lab, n = ndi.label(cmask); cmask = lab == 1 + np.argmax(ndi.sum(cmask, lab, range(1, n + 1)))
def project(c, sel=None):
    """weight and concept colour per covered texel for camera c"""
    SS = 2; q = proj(c, P); T2 = q[I][:, :, :2] * SS
    _, _, zb = raster(T2, CW * SS, CH * SS, q[I][:, :, 2])
    # depth edges: where the nearest surface jumps more than 1.5 cm within 3 px the fit's error would paint the wrong layer
    zf = np.where(zb < -1e8, -5, zb); jump = (ndi.maximum_filter(zf, 7) - ndi.minimum_filter(zf, 7)) > 0.015
    edge_d = ndi.distance_transform_edt(~jump) / SS; sil_d = ndi.distance_transform_edt(cmask)
    qx = proj(c, X); u = qx[:, 0]; v = qx[:, 1]
    ui = np.clip((u * SS).astype(int), 0, CW * SS - 1); vi = np.clip((v * SS).astype(int), 0, CH * SS - 1)
    vis = (qx[:, 2] > zb[vi, ui] - 0.006) & (u > 0) & (u < CW - 1) & (v > 0) & (v < CH - 1)
    facing = Nn @ viewdir(c)
    w = vis * sm(0.22, 0.55, facing) * sm(2.0, 7.0, edge_d[vi, ui]) * sm(2.0, 8.0, sil_d[np.clip(v.astype(int), 0, CH - 1), np.clip(u.astype(int), 0, CW - 1)])
    col = np.stack([ndi.map_coordinates(con[..., k], [v - 0.5, u - 0.5], order=1, mode="nearest") for k in range(3)], 1)
    return w.astype(np.float32), col.astype(np.float32)

w, col = project(cam)
if camh is not None:   # the head from its own fit (the body fit is 4-6 px off at the horns and jaw)
    wh, colh = project(camh); head = sm(0.325, 0.345, X[:, 1]).astype(np.float32) * (np.abs(X[:, 0]) < 0.09) * ~((X[:, 0] > 0.085) & (X[:, 1] < 0.36))
    w = w * (1 - head) + wh * head; col = col * (1 - head[:, None]) + colh * head[:, None]
print(f"[paint] concept covers {(w > 0.5).mean() * 100:.1f}% of the texels")

# classes on both paints: lava (bright orange-yellow), scales (red), steel and the rest
def classes(a, lo=150):
    r, g, b_ = a[:, 0], a[:, 1], a[:, 2]; mx = a.max(1); mn = a.min(1); sat = (mx - mn) / np.maximum(mx, 1)
    lava = (r > lo) & (g > 70) & (b_ < 0.62 * g + 10) & (sat > 0.5) & (r > g * 0.97)
    red = ~lava & (r > 1.35 * g) & (r > 1.35 * b_) & (r > 55)
    return lava, red, ~lava & ~red
T0 = tex[cov]; out_c = T0.copy(); solid = w > 0.6
lavaT, redT, restT = classes(T0, 112);   # the generator's lava is duller
lavaC, redC, restC = classes(col)
for name, ct, cc in (("steel", restT, restC), ("scales", redT, redC)):
    a = T0[ct & solid]; b2 = col[cc & solid]
    if len(a) < 500 or len(b2) < 500: print("[paint] class", name, "too small to match"); continue
    ma, sa, mb, sb = a.mean(0), a.std(0), b2.mean(0), b2.std(0); k = np.clip(sb / np.maximum(sa, 1), 0.6, 1.8)
    out_c[ct] = (T0[ct] - ma) * k + mb
    print(f"[paint] {name}: generator mean {ma.round(0)} -> concept {mb.round(0)} (spread x{k.round(2)})")
# the generator's dull-yellow lava (the back and sides keep it): moved onto the concept's orange
if lavaC.any() and lavaT.any():
    tgt = col[lavaC & solid].mean(0); out_c[lavaT] = T0[lavaT] / np.maximum(lum(T0[lavaT])[:, None], 1) * lum(T0[lavaT])[:, None] * 0.15 + tgt * np.array([1.0, 0.92, 0.85]) * 0.85
    print(f"[paint] lava target {tgt.round(0)}; generator lava texels {lavaT.sum()}, concept lava texels {(lavaC & (w > 0.3)).sum()}")
# his back (never seen by the concept): the generator scattered dull-yellow smears over the back plate and shoulders. They are not
# the chest's crack web, and recoloured orange they read as glowing blobs behind him at battle size: painted over as plain steel.
back = sm(0.1, 0.5, -Nn[:, 2]).astype(np.float32) * (1 - np.clip(w * 3, 0, 1))
smear = lavaT & (back > 0.5)
if smear.any() and (restT & (back > 0.5)).any():
    out_c[smear] = np.median(out_c[restT & (back > 0.5)], 0) * (0.9 + 0.1 * lum(T0[smear])[:, None] / max(float(lum(T0[smear]).mean()), 1.0))
    print(f"[paint] back: {int(smear.sum())} smear texels painted steel")
res = out_c * (1 - w[:, None]) + col * w[:, None]

# --- black chips on the plates: where the decimated tasset's inner side pokes through its face the remesh baked near-black
# triangles (three on his right tasset from the front). A near-black vertex whose neighbours within 5.5 cm are mostly lit
# steel takes their median colour; texels follow their triangle's corners.
from scipy.spatial import cKDTree
vi_tex = (np.clip((UV[:, 1] * TH).astype(int), 0, TH - 1), np.clip((UV[:, 0] * TW).astype(int), 0, TW - 1))
full = tex.copy(); full[cov] = res; vc = full[vi_tex]; vl = lum(vc); vsat = (vc.max(1) - vc.min(1)) / np.maximum(vc.max(1), 1)
kd = cKDTree(P); R_ = 0.03; poke = np.zeros(len(P), np.float32); fixc = vc.copy()
hipbox = (P[:, 1] > -0.14) & (P[:, 1] < 0.03) & (np.abs(P[:, 0]) > 0.08) & (np.abs(P[:, 0]) < 0.215) & (P[:, 2] > -0.02)   # tasset fronts beside the hands
for i in np.where((vl < 30) | (hipbox & (vl < 40)))[0]:   # (before the grade: lit steel is about 45-75 here)
    nb = np.array(kd.query_ball_point(P[i], R_)); lit = nb[(vl[nb] > 42) & (vsat[nb] < 0.3)]
    # beside the hands the remesh also left dark red-black scraps of the finger gaps on the tasset face: a lower bar there
    if len(nb) >= 5 and len(lit) >= (0.3 if hipbox[i] else 0.5) * len(nb): poke[i] = 1; fixc[i] = np.median(vc[lit], 0)
pk = (poke[I[t]] * b).sum(1).astype(np.float32); pc = (fixc[I[t]] * b[:, :, None]).sum(1).astype(np.float32)
pk = np.clip(pk * 2.5, 0, 1) * (lum(res) < 40)
res = res * (1 - pk[:, None]) + pc * pk[:, None]
print(f"[paint] black chips: {int(poke.sum())} vertices, {int((pk > 0.5).sum())} texels repainted")

# --- game-light grade (L459): steel to a medium grey; dark steel lifted more than light, edges keep their highlights
lv, rd, rest = classes(res); L = lum(res); mx = res.max(1); mn = res.min(1); sat = (mx - mn) / np.maximum(mx, 1)
steel = rest & (sat < 0.30)
med = np.median(L[steel]); TARGET = 82.0   # dark steel, but a medium grey: bright-steel heroes sit at 120-140, the old near-black Vorgrim at 26
# one smooth curve for everything that is not scales or lava, weighted by how grey the texel is (1 under 18 % saturation, 0 over
# 45 %: leather, horn and mail stay darker and keep their colour) and easing out under luminance 22, so crevices stay dark.
# A hard steel/not-steel switch left white and dark speckles side by side on the mail and belt.
gam = np.log(TARGET / 255) / np.log(med / 255); Lr_ = np.maximum(L[rest], 1)
gain = np.full(len(Lr_), TARGET / med); wgt = (1 - sm(0.18, 0.45, sat[rest])) * sm(8, 22, Lr_)
gain = 1 + (gain - 1) * wgt + 0.15 * (1 - wgt) * sm(8, 22, Lr_)
grey = res[rest].mean(1, keepdims=True); res[rest] = (grey + (res[rest] - grey) * (1 - 0.2 * wgt[:, None])) * gain[:, None]
print(f"[paint] steel: {steel.mean() * 100:.0f}% of the texels, median {med:.0f} -> {np.median(lum(res[steel])):.0f}, p10 {np.percentile(lum(res[steel]), 10):.0f}, p90 {np.percentile(lum(res[steel]), 90):.0f}")
# the back plates take the front's level: the generator lit them flat and pale, the concept's front is darker and richer
fr_ = steel & (w > 0.6); bk_ = steel & (back > 0.5)
if fr_.sum() > 500 and bk_.sum() > 500:
    kb = float(np.clip(np.median(lum(res[fr_])) / max(np.median(lum(res[bk_])), 1.0), 0.6, 1.2)); res[rest] *= (1 + (kb - 1) * back[rest])[:, None]
    print(f"[paint] back steel x{kb:.2f} to the front's median")
# scales: a little more value, a little less saturation than the swatch (game light adds both)
Lr = lum(res[rd])[:, None]; res[rd] = (Lr + (res[rd] - Lr) * 0.9) * 1.08
hd_ = rd & (X[:, 1] > 0.33) & (np.abs(X[:, 0]) < 0.09)
if hd_.any(): print("[paint] head scales median rgb", np.median(res[hd_], 0).round(0), "(the tail's colour: accessory_attach --tail)")
# lava: bright but under white, so the bloom has headroom and the cracks stay lines
res[lv] = np.minimum(res[lv] * 1.05, [255, 200, 110])
res = np.clip(res, 0, 255)

alb = tex.copy(); alb[cov] = res
# pad the islands (16 px) so mips never reach the old paint outside them
good = cov.copy(); px = alb.copy()
for _ in range(16):
    todo = ~good & ndi.binary_dilation(good)
    if not todo.any(): break
    acc = np.stack([ndi.uniform_filter(px[..., k] * good, 3) for k in range(3)], -1); cnt = ndi.uniform_filter(good.astype(np.float32), 3)
    px[todo] = acc[todo] / np.maximum(cnt[todo], 1e-6)[:, None]; good |= todo
# the rest of the atlas takes its nearest island's colour: a few decimated triangles have collapsed UVs that land between the
# islands, and on the generator's near-black background they showed as black chips on his right tasset
idx = ndi.distance_transform_edt(~good, return_distances=False, return_indices=True); px = px[idx[0], idx[1]]
os.makedirs(out, exist_ok=True)
Image.fromarray(np.clip(px + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(out, "body_albedo.jpg"), quality=93)

# --- glow: lava and eyes. Core 62 (the game doubles it: about half mask), fading with the paint's own brightness, so thin
# cracks glow less than the star and nothing reaches the full mask (blobs at battle size, L459, L411)
lv2, _, _ = classes(res); Lg = lum(res)
glow = np.zeros((TH, TW), np.float32); gv = np.where(lv2, 30 + 34 * sm(120, 200, Lg), 0)
eyes = (res[:, 0] > 190) & (res[:, 1] > 150) & (res[:, 2] < 110) & (X[:, 1] > 0.33) & (np.abs(X[:, 0]) < 0.09)   # yellow eyes on the head
gv = np.where(eyes, 70, gv); glow[cov] = gv
glow = ndi.gaussian_filter(glow, 1.2)
Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).convert("RGB").resize((TW // 2, TH // 2), Image.LANCZOS).save(os.path.join(out, "body_glow.png"))
# --- metal: steel plates (not scales, leather, lava, horns): metal 150, smoothness 135; the rest matte 0 / 90
mt = np.zeros((TH, TW, 3), np.float32); mt[..., 1] = 90
st = np.zeros((TH, TW), np.float32); st[cov] = steel & (lum(res) > 60)
st = ndi.gaussian_filter(st, 2.0); mt[..., 0] = 150 * st; mt[..., 1] = 90 + 45 * st
Image.fromarray(np.clip(mt, 0, 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(os.path.join(out, "body_mat.png"))
print(f"[paint] glow texels {int((gv > 0).sum())} (eyes {int(eyes.sum())}), metal share {st[cov].mean() * 100:.0f}% -> {out}")
