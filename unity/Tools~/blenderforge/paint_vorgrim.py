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

# --- regions in the rig's landmark space (1.85 m tall, feet z 0, front -y, his left +x: i3d_landmarks_hero_vorgrim.py)
sc = 1.85 / (P[:, 1].max() - P[:, 1].min()); xm = (P[:, 0].max() + P[:, 0].min()) / 2; zm = (P[:, 2].max() + P[:, 2].min()) / 2
px_, py_, pz_ = (X[:, 0] - xm) * sc, -(X[:, 2] - zm) * sc, (X[:, 1] - P[:, 1].min()) * sc
dragon = (px_ > 0.165) & (pz_ > 1.43) & (px_ + (pz_ - 1.43) * 0.25 > 0.185)                      # the dragon-head pauldron
headr = (np.abs(px_) < 0.16) & ((pz_ > 1.585) | ((pz_ > 1.50) & (py_ < -0.105))) & ~dragon        # skull, snout, jaw, horns
M_ = lambda metres: metres / sc                                                                   # metres -> mesh units

# --- relief: convex edges and concave recesses of the mesh itself (per welded vertex, smoothed once), and the paint's own
# fine detail (luminance minus its blur inside the islands). Steel takes its contrast from these, not from an overall lift.
nw = pid.max() + 1; Pw = np.zeros((nw, 3)); Pw[pid] = P; E = np.concatenate([I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]]); Ew = pid[E]
acc = np.zeros(nw); cnt = np.zeros(nw); ln = np.zeros(nw); dv = Pw[Ew[:, 1]] - Pw[Ew[:, 0]]
np.add.at(acc, Ew[:, 0], -(dv * vn[Ew[:, 0]]).sum(1)); np.add.at(acc, Ew[:, 1], (dv * vn[Ew[:, 1]]).sum(1))
np.add.at(ln, Ew[:, 0], np.linalg.norm(dv, axis=1)); np.add.at(ln, Ew[:, 1], np.linalg.norm(dv, axis=1)); np.add.at(cnt, Ew[:, 0], 1); np.add.at(cnt, Ew[:, 1], 1)
conv = acc / np.maximum(ln, 1e-9)                                  # > 0 on a ridge, < 0 in a groove; about +-0.3 at a 35 degree fold
sm1 = np.zeros(nw); np.add.at(sm1, Ew[:, 0], conv[Ew[:, 1]]); np.add.at(sm1, Ew[:, 1], conv[Ew[:, 0]]); conv = 0.5 * conv + 0.5 * sm1 / np.maximum(cnt, 1)
cv = (conv[pid][I[t]] * b).sum(1).astype(np.float32)
def tex_blur(v, sigma):
    """gaussian of a per-texel value inside the covered texels only"""
    a = np.zeros((TH, TW), np.float32); a[cov] = v; m = cov.astype(np.float32)
    return (ndi.gaussian_filter(a, sigma) / np.maximum(ndi.gaussian_filter(m, sigma), 1e-4))[cov]
def ramp(u, stops):
    """piecewise-linear colour ramp over u in 0..1"""
    xs = np.linspace(0, 1, len(stops)); st = np.array(stops, np.float32)
    return np.stack([np.interp(u, xs, st[:, k]) for k in range(3)], 1).astype(np.float32)
def norm_l(v, sel, lo=4, hi=96):
    a, c = np.percentile(v[sel], [lo, hi]); return np.clip((v - a) / max(c - a, 1.0), 0, 1)
def near(sel, radius_m):
    """distance (m) from every texel to the nearest selected texel, capped at radius_m"""
    d = np.full(len(X), radius_m, np.float32)
    if sel.any(): dd, _ = cKDTree(X[sel]).query(X, distance_upper_bound=M_(radius_m)); d = np.minimum(np.where(np.isfinite(dd), dd * sc, radius_m), radius_m).astype(np.float32)
    return d

def reclass():
    global lv, rd, rest, Lr0, sat
    lv, rd, rest = classes(res); Lr0 = lum(res); mx_ = res.max(1); sat = (mx_ - res.min(1)) / np.maximum(mx_, 1)
def fill_from(good, sigma):
    """per texel: the blurred colour of the `good` texels around it"""
    m = np.zeros((TH, TW), np.float32); m[cov] = good; den = np.maximum(ndi.gaussian_filter(m, sigma), 1e-4); o = np.zeros((len(X), 3), np.float32)
    for k in range(3):
        a = np.zeros((TH, TW), np.float32); a[cov] = res[:, k] * good; o[:, k] = (ndi.gaussian_filter(a, sigma) / den)[cov]
    return o
reclass()
def smooth_fill(zone, src, k=16, feather=0.014, grain=0.6, core=None):
    """repaint zone from the src texels around it in 3D: distance-weighted mean of the k nearest (so the plate's light-to-dark
    run carries across), a nearby texel's fine grain on top. The core (the defect itself) is replaced whole; the feather runs
    over the good texels the zone was grown into, so no rim of the defect is left half-blended."""
    zi = np.where(zone)[0]; si = np.where(src)[0]
    if not len(zi) or len(si) < k: return 0
    Ls_ = lum(res); g_ = Ls_ - tex_blur(Ls_, 5.0); d_, j_ = cKDTree(X[si]).query(X[zi], k=k); d_ = d_ * sc
    wq = 1.0 / (d_ ** 2 + 0.004 ** 2); col = (res[si][j_] * wq[..., None]).sum(1) / wq.sum(1)[:, None]
    pick = j_[np.arange(len(zi)), np.random.default_rng(3).integers(0, k, len(zi))]
    col *= (1 + grain * g_[si][pick] / np.maximum(lum(col), 20))[:, None]; a_ = (np.clip(d_[:, 0] / feather, 0, 1) if core is None else 1 - np.clip(near(core, feather)[zi] / feather, 0, 1))[:, None]
    res[zi] = res[zi] * (1 - a_) + col * a_; return len(zi)
_rng = np.random.default_rng(7); mott = ndi.gaussian_filter(_rng.standard_normal((TH, TW)).astype(np.float32), 5.0); mott = (mott / mott.std())[cov]   # a filled patch is flat: it takes the plates' mottle
plate = rest & (sat < 0.30) & ~headr
# --- bake scraps: where the remesh baked two layers into one patch (plate and the cloth under it) the paint is a pinwheel of
# light and dark-red triangles (back fauld, left hip, back of the right pauldron). A patch is a scrap when its fine detail is
# strong over a whole neighbourhood, not along a line; it is repainted from the calm steel around it.
nz = tex_blur(np.abs(Lr0 - tex_blur(Lr0, 6.0)), 12.0); calm = plate & (nz < np.percentile(nz[plate], 60))
print("[paint] detail energy percentiles 50/90/97/99.5:", np.percentile(nz, [50, 90, 97, 99.5]).round(1))
scrap = (nz > np.where(pz_ > 1.2, 12.0, 15.0)) & ~headr & ~dragon & (w < 0.3) & ~lv   # above the waist there is no mail to mistake for a scrap
if scrap.any():
    scrap = near(scrap, 0.006) < 0.006; scrap &= ~headr & ~dragon & (w < 0.3)
    caped = (back > 0.5) & (np.abs(px_) < 0.24) & (pz_ > 0.9)   # his back under the cape keeps the plain fill
    res[scrap & caped] = (fill_from(calm & ~scrap, 22.0))[scrap & caped]
    open_ = (near(scrap & ~caped, 0.012) < 0.012) & ~caped & ~headr & ~dragon & ~lv & (rest | scrap); n_sf = smooth_fill(open_, calm & ~open_ & ~scrap, core=scrap & ~caped, feather=0.012)
    print(f"[paint] bake scraps outside the cape: {n_sf} texels refilled with the plate's own shading"); print(f"[paint] bake scraps: {int(scrap.sum())} texels repainted from the steel around them")
# --- his back above the belt: the generator's yellow glyphs on the back plates (and the dark rims they left) painted out
glyph = (back > 0.5) & (pz_ > 0.95) & ~headr & ~dragon & (lavaT | ((T0[:, 0] > T0[:, 1] * 1.04) & (T0[:, 1] > T0[:, 2] * 1.22) & (lum(T0) > 70) & restT))
if glyph.any():
    zone = (near(glyph, 0.014) < 0.014) & (back > 0.3) & ~headr & ~dragon & ~rd
    res[zone] = (fill_from(plate & ~zone & (back > 0.3), 26.0))[zone]; print(f"[paint] back glyphs: {int(glyph.sum())} texels, {int(zone.sum())} repainted")
reclass()
# --- the steel the concept never saw (back, sides, under the arms) takes the seen steel's tones, level by level: the
# generator lit it flat and pale, and matched only by its median it stayed silver beside the gunmetal front
seen = rest & (sat < 0.30) & (w > 0.6) & ~headr & ~dragon; unseen = rest & (sat < 0.30) & (w < 0.2) & ~headr & ~dragon
if seen.sum() > 2000 and unseen.sum() > 2000:
    q = np.linspace(1, 99, 50); a_ = np.percentile(Lr0[unseen], q); b_ = np.percentile(Lr0[seen], q)
    k_m = np.interp(Lr0, a_, b_) / np.maximum(Lr0, 1); wm = (1 - np.clip(w * 3, 0, 1)) * (rest & ~headr & ~dragon) * (1 - sm(0.25, 0.45, sat))
    res *= (1 + (k_m - 1) * wm)[:, None]; print(f"[paint] unseen steel median {np.median(Lr0[unseen]):.0f} -> {np.median(lum(res[unseen])):.0f} (seen {np.median(Lr0[seen]):.0f})")
reclass()
detail = Lr0 - tex_blur(Lr0, 9.0)
# --- horns: dark brown-black with ridges, a little lighter toward the tips (they came out olive under the steel grade)
horn = headr & ~lv & ((pz_ > 1.745) | ((np.abs(px_) > 0.088) & (pz_ > 1.66)) | ((pz_ > 1.655) & (np.abs(px_) > 0.035) & ~rd))   # the backs came out reddish: by place, not colour
if horn.any():
    u = np.clip(norm_l(Lr0, horn) + 0.9 * np.clip(detail / 40, -0.4, 0.4) + 0.5 * np.clip(cv, -0.4, 0.5), 0, 1)
    res[horn] = (ramp(u, [(9, 8, 8), (23, 20, 19), (50, 44, 40)]) * (1 + 0.3 * sm(1.76, 1.85, pz_))[:, None])[horn]
# --- the shoulder dragon: steel like the plates (dark recesses, light worn brow, snout and horn edges). The generator painted
# it brown (the scales class, which is how it came out olive) with its teeth as one pale band along the jaw. The whole head is
# repainted as steel; the band becomes a glowing mouth with two rows of separate pale teeth laid out along the band's own
# axis, and one glowing eye is set 3.5 cm above the middle of the jaw toward the skull. The concept's own dragon is not used:
# its head is drawn at another angle and its eye and mouth landed between the horns.
Lt0 = lum(T0); dbox = (px_ > 0.13) & (px_ < 0.42) & (pz_ > 1.36) & ~headr
pale = dbox & (T0[:, 0] - T0[:, 2] > 22) & (T0[:, 1] > 0.78 * T0[:, 0]) & (Lt0 > 95) & ~lavaT
dragon = dragon | (dbox & (near(dragon, 0.05) < 0.05) & (redT | pale))
dnear = np.zeros(len(X), bool); dsteel = dragon.copy(); mouth = np.zeros(len(X), bool); teeth_d = np.zeros(len(X), bool); mzone = np.zeros(len(X), bool); deye = np.zeros(len(X), bool)
if dragon.any():
    u = np.clip(0.36 + 0.3 * (norm_l(Lr0, dsteel, 3, 97) - 0.5) + 0.8 * np.clip(detail / 45, -0.4, 0.4) + 1.2 * np.clip(cv, -0.3, 0.5), 0, 1)
    res[dsteel] = ramp(u, [(7, 7, 9), (20, 20, 23), (36, 36, 40), (104, 104, 110)])[dsteel]
    dnear = (near(dragon, 0.05) < 0.05) & ~headr & (px_ > 0.13); band = dnear & (lv | lavaT)
    if band.sum() > 150:
        band &= pz_ < np.percentile(pz_[band], 70) + 0.02   # the jaw is the low band; the yellow between the horns is not
        c0 = np.median(X[band], 0); band &= np.linalg.norm(X - c0, axis=1) < M_(0.09); c0 = X[band].mean(0)
        _, _, Vt = np.linalg.svd(X[band] - c0, full_matrices=False); s_ = ((X - c0) @ Vt[0]) * sc; c_ = ((X - c0) @ Vt[1]) * sc
        hl = float(np.percentile(np.abs(s_[band]), 98)); hw = float(np.clip(np.percentile(np.abs(c_[band]), 92) + 0.004, 0.016, 0.024))
        mzone = (np.abs(s_) < hl + 0.004) & (np.abs(c_) < hw) & (near(band, 0.016) < 0.016) & ~headr; dragon = dragon | mzone
        pitch = 0.02; tri = 1 - np.abs(2 * ((s_ / pitch) % 1.0) - 1); tri2 = 1 - np.abs(2 * ((s_ / pitch + 0.5) % 1.0) - 1)
        teeth_d = mzone & (((hw - c_) / (1.2 * hw) < tri * 0.9) | ((c_ + hw) / (0.8 * hw) < tri2 * 0.85))
        mouth = mzone & ~teeth_d
        res[mouth] = ramp(np.clip(np.abs(c_) / hw, 0, 1), [(255, 204, 84), (242, 120, 28), (176, 62, 14)])[mouth]
        res[teeth_d] = np.array([224, 214, 188], np.float32)
        rim = mzone & ~teeth_d & (np.abs(c_) > hw * 0.8); res[rim] = np.array([30, 16, 10], np.float32); mouth &= ~rim
        stray = dnear & (lv | lavaT) & ~mzone; res[stray] = fill_from(plate & ~stray & ~mzone, 14.0)[stray]
        up = X[dragon].mean(0) - c0; up -= Vt[0] * (up @ Vt[0]); up /= max(np.linalg.norm(up), 1e-9)
        tgt = c0 + up * M_(0.035); cand = dragon & ~mzone; ke = np.where(cand)[0][np.argmin(np.linalg.norm(X[cand] - tgt, axis=1))]
        rel = (X - X[ke]) * sc; d_e = np.sqrt((rel @ Vt[0] / 0.015) ** 2 + (rel @ up / 0.0065) ** 2) * 0.009; deye = dragon & (d_e < 0.009) & (np.linalg.norm(rel, axis=1) < 0.02)   # an almond lying along the jaw
        res[deye] = ramp(np.clip(d_e / 0.009, 0, 1), [(255, 224, 110), (250, 150, 36), (190, 70, 16)])[deye]; dsteel &= ~deye & ~mzone
        print(f"[paint] shoulder dragon: {int(dragon.sum())} texels, jaw band {hl * 200:.1f} x {hw * 200:.1f} cm, {int(teeth_d.sum())} teeth texels, {int(mouth.sum())} glowing, eye {int(deye.sum())}")
    else: print("[paint] shoulder dragon: no teeth band found in the generator's paint")

# --- game-light grade (L459, and the real-build measure on Ysabeau 2026-12-21: paint 147,125,90 drew 236,197,127 in battle
# sun (x1.6), 164,120,73 on the hero screen (about x1.0), 202,159,94 in the lit clip arena (x1.3)): gunmetal, median 52, so
# about 85-95 on a sunlit plate before the metal highlight; the contrast comes from worn edges (to about 135) and recesses (to about 26).
steel = rest & (sat < 0.30) & ~horn & ~dragon
med = np.median(Lr0[steel]); TARGET = 43.0
sel = rest & ~horn & ~dragon; Ls = np.maximum(Lr0[sel], 1)
wgt = (1 - sm(0.18, 0.45, sat[sel])) * sm(8, 22, Ls)               # how much of a texel is steel: leather, horn and mail keep their own level
gain = 1 + (TARGET / med - 1) * wgt
L2 = Ls * gain + wgt * (0.9 * detail[sel] + 44 * np.clip(cv[sel], 0, 0.6) / 0.6 * sm(0.08, 0.30, cv[sel]) - 26 * np.clip(-cv[sel], 0, 0.5) / 0.5)
L2 = np.maximum(L2, 0.35 * Ls); grey = res[sel].mean(1, keepdims=True)
res[sel] = (grey + (res[sel] - grey) * (1 - 0.25 * wgt[:, None])) * (L2 / Ls)[:, None]
up_ = steel & ~dragon & (w < 0.3); kk = 1 - (0.14 + 0.20 * sm(1.36, 1.46, pz_)) * (1 - np.clip(w / 0.3, 0, 1)); res[up_] *= kk[up_, None]   # back, pauldron tops, behind the head
Lq = lum(res); mxq = res.max(1); pale_ = (pz_ > 1.38) & ~headr & ~dragon & (Lq > 105) & ((mxq - res.min(1)) / np.maximum(mxq, 1) < 0.28) & (cv < 0.08) & (w < 0.5)
tb_ = np.clip(tex_blur(pale_.astype(np.float32), 2.5) * 1.6, 0, 1); kq = 1 + tb_ * ((62.0 + 0.3 * (Lq - 105)) / np.maximum(Lq, 1) - 1); sel_q = (tb_ > 0.02) & steel & ~dragon; res[sel_q] *= kq[sel_q, None]; print(f"[paint] pale flats above the chest brought down: {int(pale_.sum())} texels")   # broad pale faces, not worn edges
# A plate-edge highlight of the card, projected onto the flat plate of his left upper arm (the mesh has no edge there), drew a
# pale zigzag outline round a dark patch. It is masked by place, not by colour (a colour rule also caught real highlights on
# the elbow plates), and refilled from the plate around it.
zc = (px_ > 0.255) & (px_ < 0.345) & (py_ > -0.085) & (py_ < -0.015) & (pz_ > 1.25) & (pz_ < 1.345) & ~dragon & ~headr & ~lv
if zc.any():
    zz = (near(zc, 0.012) < 0.012) & ~dragon & ~headr & ~lv; Lz = lum(res); good = steel & ~zz & ~dragon & (near(zz, 0.05) < 0.05) & (Lz > 26) & (Lz < 100)
    print(f"[paint] left upper arm: {smooth_fill(zz, good, feather=0.012, core=zc)} texels of misplaced highlight refilled from {int(good.sum())} plate texels around")
print(f"[paint] steel: {steel.mean() * 100:.0f}% of the texels, median {med:.0f} -> {np.median(lum(res[steel])):.0f}, p5 {np.percentile(lum(res[steel]), 5):.0f}, p95 {np.percentile(lum(res[steel]), 95):.0f}; rgb median {np.median(res[steel], 0).round(0)}")
# --- scales (face, neck, arms, legs): the card's red with the scale pattern showing: fine detail doubled, a touch more colour
Lr = lum(res[rd])[:, None]; kd_ = np.where(headr[rd], 0.7, 0.25)   # the face shows its scales; the dark mail-like scales on the limbs stay calm
res[rd] = np.maximum((Lr + (res[rd] - Lr) * 1.15) * 0.92 * (1 + kd_ * np.clip(detail[rd] / np.maximum(Lr[:, 0], 25), -0.35, 0.3))[:, None], 0)
hd_ = rd & headr
Lh = lum(res[hd_]); res[hd_] = res[hd_] * (1 - 0.24 * sm(95, 190, Lh))[:, None] * np.array([0.98, 0.85, 0.80], np.float32)   # was pink in battle sun
if hd_.any():   # real build 50851811271 drew this red neon (battle 219,40,44, hero page 218,79,43; the card about 178,72,53): red down, green and blue up, in linear light
    _l = np.clip(res[hd_] / 255, 0, 1) ** 2.2 * np.array([0.64, 1.30, 1.12], np.float32); res[hd_] = 255 * _l ** (1 / 2.2)
# The scales off the head never took that change: the neck glowed red inside the collar, the armpits too, and his left upper arm showed
# red-brown between its bands where the card has dark steel, and two scraps lay on the hip plates. px_ > 0 is his left.
_n = rd & ~headr & ~dragon; _nk = ~headr & ~dragon & (np.abs(px_) < 0.2) & (pz_ > 1.36); _nk &= (_n | (tex_blur((_n & _nk).astype(np.float32), 3.0) > 0.45)) & (res[:, 1] < 0.62 * res[:, 0] + 12); _la = _n & (((px_ > 0.12) & (pz_ > 1.10)) | ((pz_ > 0.78) & (pz_ < 1.02) & (np.abs(px_) > 0.09))) & ~_nk; _o = _n & ~_nk & ~_la
_l = np.clip(res[_nk] / 255, 0, 1) ** 2.2; _lf = np.zeros(len(X), np.float32); _lf[_nk] = _l @ np.array([0.2126, 0.7152, 0.0722], np.float32); _q = (0.25 * _lf + 0.75 * tex_blur(_lf, 4.0) / np.maximum(tex_blur(_nk.astype(np.float32), 4.0), 1e-3))[_nk][:, None]   # mostly the blurred level: the generator's noise drew as speckle
_h = np.median(np.clip(res[hd_] / 255, 0, 1) ** 2.2, 0); _hq = float(_h @ np.array([0.2126, 0.7152, 0.0722])); res[_nk] = 255 * np.clip((_h / _hq).astype(np.float32) * _q * (_hq / max(float(np.median(_q)), 1e-4)), 0, 0.35) ** (1 / 2.2)   # the head's own hue and level: no seam at the jaw
_ja = _nk & (pz_ > 1.565); _jb = hd_ & (pz_ < 1.605)   # and the two sides of the head's lower limit meet at one brightness
if _ja.any() and _jb.any(): _g = float(np.median(lum(res[_jb])) / max(np.median(lum(res[_ja])), 1)); print("[paint] jaw line: neck gain", round(_g, 2)); res[_nk] *= (1 + (_g - 1) * sm(1.50, 1.58, pz_[_nk]))[:, None]
# a tan strap scrap along the rim of his right pauldron, 9 cm long
_tp = (px_ < -0.165) & (px_ > -0.245) & (pz_ > 1.375) & (pz_ < 1.50) & (py_ > -0.05) & (py_ < 0.11) & ~dragon & ~headr; _ts = _tp & (res[:, 0] > 1.13 * res[:, 2]) & (lum(res) > 34)
if _ts.any():
    _tz = _tp & (near(_ts, 0.008) < 0.008); _tg = steel & ~_tz & (near(_tz, 0.04) < 0.04) & (lum(res) > 26) & (lum(res) < 70)
    print("[paint] right pauldron rim:", smooth_fill(_tz, _tg, feather=0.006, grain=0.3, core=_ts), "texels of tan scrap refilled from", int(_tg.sum()))
# the bake scrap on his right hip plate (jagged maroon and near-black triangles), masked by place: a colour rule took the straps too
_hp = (px_ < -0.19) & (py_ > -0.082) & (py_ < 0.078) & (pz_ > 0.856) & (pz_ < 0.978) & ~lv
if _hp.any():
    _hz = (near(_hp, 0.010) < 0.010) & (px_ < -0.15); _Lh = lum(res); _hg = rest & ~_hz & (near(_hz, 0.045) < 0.045) & (sat < 0.25) & (_Lh > 26) & (_Lh < 80) & (px_ < -0.15) & (pz_ > 0.80) & (pz_ < 1.0)
    print("[paint] hip plate:", smooth_fill(_hz, _hg, k=48, feather=0.010, grain=0.25, core=_hp), "texels refilled from", int(_hg.sum()), "plate texels around"); res[_hz] = lum(res[_hz])[:, None] * np.array([1.03, 0.99, 0.98], np.float32)
_q = lum(res[_la])[:, None]; res[_la] = np.clip(14 + 0.62 * _q, 0, 60) * np.array([1.03, 0.99, 0.98], np.float32)
_q = lum(res[_o])[:, None]; res[_o] = (_q + (res[_o] - _q) * 0.62) * 0.85
_mx = res.max(1); _st = (_mx - res.min(1)) / np.maximum(_mx, 1); _yl = (res[:, 0] >= res[:, 1]) & (res[:, 1] > 1.25 * res[:, 2]) & (res[:, 1] > 0.72 * res[:, 0]) & (_st > 0.22) & ~headr & ~dragon & (~lv | ((pz_ > 1.36) & (np.abs(px_) > 0.10))) & ~rd
_belt = _yl & (np.abs(px_) < 0.24) & (pz_ > 0.90) & (pz_ < 1.12); _tan = _yl & (pz_ > 1.30) & (np.abs(px_) > 0.10)
print("[paint] scales off the head: neck", int(_nk.sum()), "left arm", int(_la.sum()), "others", int(_o.sum()), "; olive belt", int(_belt.sum()), "heights", np.percentile(pz_[_belt], [5, 50, 95]).round(3) if _belt.any() else "", "; tan scraps on the shoulders", int(_tan.sum()))
_q = lum(res[_belt])[:, None]; res[_belt] = _q * np.array([1.30, 0.93, 0.74], np.float32)   # the front's brown leather
_q = lum(res[_tan])[:, None]; res[_tan] = np.minimum(_q, 48) * np.array([1.03, 0.99, 0.98], np.float32)
# olive leftovers on the head (a patch along the jaw, the middle crest spike's tip): his card has no green, so they take the head's red
# at their own brightness. The horns and the pale teeth keep theirs.
_gr = headr & (res[:, 1] > 0.74 * res[:, 0]) & (res[:, 1] > 1.08 * res[:, 2]) & (Lr0 < 118) & ((np.abs(px_) < 0.032) | (pz_ < 1.655))
if _gr.any() and hd_.any():
    _gz = np.clip(1 - near(_gr, 0.004) / 0.004, 0, 1) * (headr & ((np.abs(px_) < 0.032) | (pz_ < 1.655)) & (Lr0 < 118)); _gz = np.maximum(_gz, _gr); _hm = np.median(res[hd_], 0)
    _gc = _hm * np.clip(lum(res) / lum(_hm[None])[0], 0.45, 1.1)[:, None]; res = (res * (1 - _gz[:, None]) + _gc * _gz[:, None]).astype(np.float32); print("[paint] head: olive to red", int(_gr.sum()))
if hd_.any(): print("[paint] head scales median rgb", np.median(res[hd_], 0).round(0), "(the tail's colour: atlas_maps_vorgrim.py)")
# his own teeth along the lip (pale in the concept) and the yellow eyes, grown to 4 mm so they read on the hero screen
teeth_h = headr & (w > 0.4) & (Lr0 > 118) & (sat < 0.38) & (pz_ < 1.66) & (py_ < -0.06)
res[teeth_h] = res[teeth_h] * 0.3 + np.array([226, 216, 190], np.float32) * 0.7
# Fangs: separate pale triangles hanging from the lip, each placed by its own 3D point on the outer surface of the snout
# (two beside the snout's tip and two along each side of the jaw, lip rising 1.5 mm per cm toward the cheek).
def outer(sel, a_, b_, depth, cell=0.004, tol=0.005):
    """of the texels in sel, those on the outermost layer along depth (largest) per (a_, b_) cell"""
    idx = np.where(sel)[0]; key = (np.floor(a_[idx] / cell).astype(np.int64) << 20) + np.floor(b_[idx] / cell).astype(np.int64) + 500000
    o = np.argsort(key); ks = key[o]; st = np.r_[0, np.where(np.diff(ks))[0] + 1]; mx_ = np.maximum.reduceat(depth[idx][o], st)
    m = np.zeros(len(X), bool); m[idx[o]] = depth[idx][o] >= np.repeat(mx_, np.diff(np.r_[st, len(o)])) - tol; return m
fang = np.zeros(len(X), bool); hz = headr | rd
frontz = outer(hz & (np.abs(px_) < 0.05) & (pz_ > 1.515) & (pz_ < 1.55) & (py_ < -0.12), px_, pz_, -py_)
for cxf in (-0.030, -0.011, 0.011, 0.030):
    t_ = (1.539 - pz_) / 0.011; fang |= frontz & (t_ > 0) & (t_ < 1) & (np.abs(px_ - cxf) < 0.0055 * (1 - t_))
for sgn in (-1, 1):
    sidez = outer(hz & (px_ * sgn > 0.02) & (pz_ > 1.515) & (pz_ < 1.565) & (py_ < -0.10) & (py_ > -0.172), py_, pz_, px_ * sgn)
    for cyf in (-0.158, -0.138, -0.118):
        t_ = (1.539 + (cyf + 0.18) * 0.15 - pz_) / (0.011 - 0.02 * (cyf + 0.158)); fang |= sidez & (t_ > 0) & (t_ < 1) & (np.abs(py_ - cyf) < 0.0055 * (1 - t_))
fang &= ~dragon; res[fang] = np.array([232, 222, 196], np.float32); teeth_h = teeth_h | fang; print(f"[paint] head: {int(fang.sum())} fang texels")
eyes0 = (res[:, 0] > 185) & (res[:, 1] > 140) & (res[:, 2] < 115) & headr & (pz_ > 1.62) & (pz_ < 1.72) & (py_ < -0.05)
# The card's eyes are narrow slits under a heavy brow, slanting down to the snout. Round 17 mm discs read as two lamps on the hero page.
de = np.full(len(X), 9.0, np.float32)
for sgn in (-1, 1):
    e_ = eyes0 & (px_ * sgn > 0)
    if not e_.any(): continue
    c_ = np.array([np.median(q[e_]) for q in (px_, py_, pz_)]); print(f"[paint] head: eye {sgn} from {int(e_.sum())} texels at {c_.round(3)}"); t_ = np.array([sgn * 0.45, 0.80, 0.40]); t_ /= np.linalg.norm(t_)
    u_ = np.array([0, 0, 1.0]) - t_[2] * t_; u_ /= np.linalg.norm(u_); r_ = np.stack([px_, py_, pz_], 1) - c_
    d_ = np.hypot(r_ @ t_ / 0.0135, r_ @ u_ / 0.0048); d_[np.linalg.norm(r_, axis=1) > 0.03] = 9; de = np.minimum(de, d_)
socket = headr & (near(eyes0, 0.013) < 0.013) | (headr & (de < 1.7)); res[socket] = np.array([44, 14, 10], np.float32) + 0.25 * (res[socket] * (lum(res[socket]) < 90)[:, None])
eyes = (de < 1) & headr; print(f'[paint] head: {int(teeth_h.sum())} teeth texels, {int(eyes.sum())} eye texels')
res[eyes] = ramp(np.clip(de, 0, 1), [(255, 206, 60), (250, 176, 34), (196, 92, 14)])[eyes]   # amber, not near-white: the glow lies on top

# the shoulder dragon is the same grey steel as his plates on the card; the grade left it near black, a lump with two horns
ds_ = dragon & dsteel & ~mouth & ~deye & ~teeth_d; ref_ = steel & ~dragon & (w > 0.25) & (pz_ > 1.2)
if ds_.any():
    ld = lum(res); gn = float(np.clip(1.15 * np.median(ld[ref_]) / max(np.median(ld[ds_]), 1), 1.0, 2.2)); top_ = np.minimum(gn, 150 / np.maximum(ld, 1)); print(f"[paint] shoulder dragon: steel median {np.median(ld[ds_]):.0f} against the plates' {np.median(ld[ref_]):.0f}, lifted x{gn:.2f}")
    tint = np.median(res[ref_], 0); tint /= lum(tint); res[ds_] = (0.25 * res[ds_] + 0.75 * ld[ds_][:, None] * tint) * np.maximum(top_, 1)[ds_][:, None]   # and their tint, not blue
    ld = lum(res); mr_ = 1.15 * float(np.median(ld[ref_])); tgt_ = np.minimum(mr_ * np.clip(ld / mr_, 0.05, 6) ** 0.55, 1.45 * mr_); res[ds_] *= (tgt_ / np.maximum(ld, 1))[ds_][:, None]   # calm contrast: the lift alone made the snout's worn paint a pale blotch with a black hole (hero page, build 51214730517)

# His throat. The generator left a flat orange cut-out there with a jagged olive edge and light and dark specks (Close-up from his
# left, build 51226471283). The card has a soft amber glow down the middle that fades into the red scales, with dark folds across it.
_ts = ~headr & ~dragon & (np.abs(px_) < 0.09) & (py_ < -0.025) & (py_ > -0.097) & (pz_ > 1.385) & (pz_ < 1.56); _r, _g, _b = res.T
_to = _ts & (_r > 125) & (_g > 60) & (_b < 0.62 * _g + 10) & (_r > 1.2 * _g); _tr = _ts & (_r > 1.5 * _g) & (_r > 1.5 * _b) & ~_to & (_r > 40)
if _to.sum() > 200:
    _tz = _ts & (_to | _tr | (near(_to, 0.007) < 0.007)); _red = np.median(res[_tr & (near(_to, 0.012) >= 0.012)], 0); _c = np.median(np.stack([px_, pz_], 1)[_to], 0)
    _u, _v = (px_[_tz] - _c[0]) / 0.030, (pz_[_tz] - _c[1]) / 0.042; _a = np.exp(-(_u ** 2 + _v ** 2) * 0.9)[:, None]
    _w = pz_[_tz] - 0.45 * np.abs(px_[_tz]) + 0.003 * np.sin(px_[_tz] * 75 + 1) + 0.002 * np.sin(px_[_tz] * 160)
    _fold = 1 - (0.20 * (0.55 + 0.45 * np.sin(px_[_tz] * 90 + pz_[_tz] * 140)) * np.clip(0.5 + 0.5 * np.sin(_w * 2 * np.pi / 0.024), 0, 1) ** 2)[:, None]
    res[_tz] = (_red + (np.array([176, 98, 40], np.float32) - _red) * _a) * _fold; print(f"[paint] throat: {int(_to.sum())} orange texels redrawn as a soft glow over {int(_tz.sum())}, red {_red.round(0)}")
# --- lava: the card's own web, traced crack by crack in the front plane. The projected paint gave a few wide yellow fields with the
# web lost around them (seen at 3x on the hero page, 2026-12-22), so what is left of it on the torso goes back to steel first.
lvsrc = lv & ~headr & ~(back > 0.5) & (w > 0.25) & ~dragon & ~dnear
hot = lvsrc & (Lr0 > 150); cx, cz = 0.0, (float(np.median(pz_[hot])) if hot.any() else 1.3)
tors = (np.abs(px_) < 0.23) & (pz_ > 1.02) & (pz_ < 1.45) & (py_ < 0.0) & (back < 0.3) & ~headr & ~dragon & ~dnear
old = tors & (pz_ < cz + 0.125) & ((lv & (Lr0 > 60)) | lvsrc)   # below the collar: his amber throat is lava-coloured too, and the card has it
old &= ~((np.abs(px_) < 0.09) & (pz_ > cz + 0.09) & (py_ > np.percentile(py_[tors & (pz_ > cz + 0.09)], 35))); zone = tors & (near(old, 0.012) < 0.012)
n_old = smooth_fill(zone, tors & plate & ~zone & (Lr0 > 25) & (Lr0 < 90), feather=0.004, core=zone); print(f"[paint] lava: {n_old} torso texels of the old smears back to steel, star at z {cz:.3f}")
# strokes: points in millimetres from the star's heart (x to his left, z up), then the width share at the start and at the end
WEB = [([(-2, 62), (1, 20), (0, -30), (3, -95)], 1.0, 0.5), ([(-4, 30), (-22, 62), (-40, 85), (-46, 118)], 0.8, 0.35), ([(4, 30), (28, 60), (58, 82), (88, 104)], 0.8, 0.35),
       ([(0, -6), (-30, -22), (-62, -34), (-104, -54), (-126, -74)], 1.5, 0.6), ([(0, -6), (32, -22), (52, -36), (90, -48), (140, -52), (186, -44), (214, -30)], 1.5, 0.5),
       ([(-104, -54), (-92, -104), (-68, -145), (-44, -182), (-60, -240)], 0.8, 0.5), ([(-62, -34), (-42, -80), (0, -135)], 0.8, 0.8), ([(0, -135), (28, -112), (70, -82), (90, -48)], 0.8, 0.8),
       ([(0, -135), (-3, -190), (-1, -244)], 0.8, 0.5), ([(90, -48), (102, -98), (130, -130), (100, -182), (84, -238)], 0.9, 0.5), ([(130, -130), (172, -158), (214, -160)], 0.8, 0.5),
       ([(140, -52), (158, -90), (130, -130)], 0.7, 0.7), ([(-68, -145), (-30, -122), (0, -135)], 0.6, 0.6), ([(-92, -104), (-136, -124), (-170, -120)], 0.6, 0.4), ([(100, -182), (52, -160), (0, -190)], 0.6, 0.5)]
_r = np.random.default_rng(11); pts = []; wid = []
def walk(x, z, ang, length, wd, depth=0):   # the bracers keep seeded random cracks (the lead's wish)
    n = int(length / 0.002)
    for i in range(n):
        ang += _r.normal(0, 0.035) + (0.7 * _r.choice([-1, 1]) if _r.random() < 0.018 else 0)
        x += 0.002 * np.cos(ang); z += 0.002 * np.sin(ang); pts.append((x, z)); wid.append(wd * (1 - 0.5 * i / n))
        if depth < 2 and _r.random() < 0.012: walk(x, z, ang + _r.choice([-1, 1]) * _r.uniform(0.6, 1.1), length * 0.45, wd * 0.75, depth + 1)
for q, w0, w1 in WEB:
    q = np.array(q, float) / 1000; L_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; t = np.arange(0, L_[-1], 0.001); jag = ndi.gaussian_filter1d(_r.standard_normal((len(t) + 40, 2)), 5, axis=0)[20:-20] * 0.009
    jag *= np.minimum(1, np.minimum(t, L_[-1] - t) / 0.012)[:, None]   # the ends stay put, so the cracks still meet
    pts += [tuple(p) for p in np.stack([cx + np.interp(t, L_, q[:, 0]), cz + np.interp(t, L_, q[:, 1])], 1) + jag]; wid += list(np.interp(t, [0, L_[-1]], [w0, w1]))
n_t = len(pts)
arm = (np.abs(px_) > 0.40) & (np.abs(px_) < 0.62) & (py_ < 0.0) & (back < 0.3) & steel
for sgn in (-1, 1):
    m_ = arm & (px_ * sgn > 0)
    if m_.sum() > 500:
        zc = float(np.median(pz_[m_]))
        for _ in range(4): walk(sgn * _r.uniform(0.42, 0.56), zc + _r.uniform(-0.03, 0.03), _r.uniform(0, 2 * np.pi), _r.uniform(0.05, 0.09), 0.55, 1)
dl = np.full(len(X), 1.0, np.float32); P_ = np.array(pts, np.float32); Wd = np.array(wid, np.float32); sel = np.where(tors | arm)[0]
dd, ii = cKDTree(P_).query(np.stack([px_[sel], pz_[sel]], 1), k=12); pick = (dd / Wd[ii]).argmin(1); r0 = np.arange(len(sel)); ok = (ii[r0, 0] < n_t) == tors[sel]
dl[sel] = np.where(ok, dd[r0, pick] / Wd[ii[r0, pick]], 1.0)   # a thin crack is a far one
print(f"[paint] lava: {n_t} torso crack points, {len(pts) - n_t} on the bracers, {int((dl < 0.005).sum())} texels")
can = ~headr & ~eyes & ~mzone & ~deye & (back < 0.5) & (steel | tors) & ~dragon
# half widths on a full stroke: hot core 1.3 mm, orange 5 mm, scorch 11 mm; the star is a slim upright flame, 36 mm wide and 112 mm tall, with a yellow heart
sx, sz = np.abs(px_ - cx) / 0.018, np.abs(pz_ - cz) / 0.056; st_ = np.where(tors, sx + sz + 1.2 * sx * sz, 9).astype(np.float32)
scorch = np.maximum(1 - sm(0.005, 0.011, dl), 1 - sm(1.0, 1.7, st_)) * can; res *= (1 - 0.55 * scorch)[:, None]; res += (np.array([40, 16, 8], np.float32)[None] * (0.55 * scorch)[:, None])
orange = np.maximum(1 - sm(0.0025, 0.005, dl), 1 - sm(0.8, 1.1, st_)) * can; res = res * (1 - orange)[:, None] + np.array([240, 104, 22], np.float32) * orange[:, None]
star = (1 - sm(0.25, 0.7, st_)) * can; core = np.maximum(0.6 * (1 - sm(0.0006, 0.0022, dl)) * can, star)
res = res * (1 - core)[:, None] + np.array([255, 196, 76], np.float32) * core[:, None]
mouthg = np.zeros(len(X), np.float32); mouthg[mouth] = 1   # the teeth carry no glow, so they stay pale against it
print(f"[paint] lava: {int((orange > 0.5).sum())} orange, {int((core > 0.5).sum())} hot core")
_tor = (pz_ > 1.1) & (pz_ < 1.45) & (np.abs(px_) < 0.2) & steel
for _n, _m in (("front torso", _tor & (py_ < 0) & (w > 0.6)), ("back torso", _tor & (back > 0.5)), ("arms unseen", steel & (np.abs(px_) > 0.3) & (w < 0.2))):
    if _m.any(): print(f"[paint] {_n}: albedo L p10/50/90 {np.percentile(lum(res[_m]), [10, 50, 90]).round(0)}")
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

# --- glow (the game doubles the map into the glow mask, then the hero's glow colour and bloom): L459 keeps markings at 20-30
# so they do not bloom into blobs. Here the orange edges sit at 24 (inside that band) and only the yellow core, a
# hairline and the star's heart, goes to 34-44: the core must outshine the edge to read as molten, and a thin line blooms
# as a line. The eyes were 6 mm discs at 90 and blew out to white close up while hardly showing full body: bigger and dimmer (40); the mouth 34.
glow = np.zeros((TH, TW), np.float32)
gv = np.maximum.reduce([24 * orange, 34 * core, 44 * star, 34 * mouthg, np.where(deye, 60, 0).astype(np.float32), np.where(eyes, 40, 0).astype(np.float32)])
glow[cov] = gv; glow = ndi.gaussian_filter(glow, 1.0)
Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).convert("RGB").resize((TW // 2, TH // 2), Image.LANCZOS).save(os.path.join(out, "body_glow.png"))
# --- metal: steel plates and the shoulder dragon (not scales, leather, lava, horns, teeth): one low level, 30 / 135; the rest matte 0 / 90.
# At 150, and only where the paint was light, the shader's hard-edged metal highlight drew white blotches on scraps of plate from behind (L513)
mt = np.zeros((TH, TW, 3), np.float32); mt[..., 1] = 90
st = np.zeros((TH, TW), np.float32); st[cov] = (steel | dsteel) & (orange < 0.3) & ~mouth
st = ndi.gaussian_filter(st, 2.0); mt[..., 0] = 30 * st; mt[..., 1] = 90 + 45 * st
Image.fromarray(np.clip(mt, 0, 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(os.path.join(out, "body_mat.png"))
print(f"[paint] glow texels {int((gv > 1).sum())} (eyes {int(eyes.sum())}), peak {gv.max():.0f}, metal share {st[cov].mean() * 100:.0f}% -> {out}")
