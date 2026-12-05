"""Repaint the front of a raw image-to-3D body's head from the image it was generated from (after P0, before i3d_prep).

    bpyenv/Scripts/python i3d_face_project.py BODY.glb CUT.png OUT.glb [--zmin 0.80] [--xmax 0.12] [--facing 0.3] [--feather 0.03]

Why (Brega, 2026-12-05): in a strict T-pose image the head is small (about 100 px wide), and TRELLIS paints it as a smear:
the helm's eye slots, nasal plate and mouth were gone, while the image itself shows them crisply. The image is the exact
front view the mesh was built from, so its opaque box registers to the mesh's box in x and z. Every texel of the head
region (above --zmin of the height, within --xmax of the height from the mid-line) whose surface faces the camera takes
the image's colour, blended by how squarely it faces (--facing = the cosine where the blend starts) and feathered at the
region's edge (--feather, fraction of the height). Geometry, UVs and every other texel are untouched, so a P0 PASS stays valid.
The body faces -Y by default (TRELLIS); pass --front 1 for one that came back facing +Y. Check the result from the front and the side before rigging.
"""
import bpy, sys, argparse, numpy as np
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument("body"); ap.add_argument("cut"); ap.add_argument("out")
ap.add_argument("--zmin", type=float, default=0.80); ap.add_argument("--xmax", type=float, default=0.12)
ap.add_argument("--facing", type=float, default=0.3); ap.add_argument("--feather", type=float, default=0.03)
ap.add_argument("--full", type=float, default=0.75, help="the facing cosine from which the image colour is used in full")
ap.add_argument("--zmax", type=float, default=2.0, help="top of the region (fraction of the height): stop under a hat brim, whose image would land doubled on a taller hat")
ap.add_argument("--dehue", default="", help="H0,H1,Z0,Z1,R,G,B: texels of any facing between heights Z0..Z1 (fractions) whose hue is in H0..H1 degrees and saturation over 0.35 become that colour (0-1) - a junk band the generator painted where the image shows nothing (Kettle's green neck band)")
ap.add_argument("--reuv", type=float, default=None, help="facing cosine: triangles of the region facing the camera at least this much get NEW UVs, a flat front projection in a free block of the atlas, painted straight from the image. For a P0 layout whose small face triangles overlap other triangles in UV (Kettle: black shards across the face that no repaint could cover)")
ap.add_argument("--reuv-bg", default="0.06,0.055,0.07", help="R,G,B (0-1) where the region shows the image's background (dark hair by default)")
ap.add_argument("--depale", default="", help="Z0,Z1,L,R,G,B: texels of any facing between heights Z0..Z1 (fractions) brighter than luma L with saturation under 0.3 become that colour - unpainted pale patches the solidify bake left (the underside of Kettle's hat brim)")
ap.add_argument("--front", type=float, default=-1.0, help="-1: the body faces -Y (TRELLIS default); 1: it faces +Y (the bodies that need I3D_TURN=180)")
ap.add_argument("--soften-zmax", type=float, default=None, help="top of the relaxed band if higher than --zmax (a jagged hat rim over the forehead)")
ap.add_argument("--soften", type=int, default=0, help="passes: relax the region's camera-facing surface BEFORE painting (a generated face of a dozen flat facets shades as a seam down the nose); the rim stays put")
ap.add_argument("--face-gain", type=float, default=1.0, help="with --reuv: brightness of the painted face (a face under a hat brim reads black in the game's light at 1.0)")
ap.add_argument("--dedark", default="", help="X0,Z0,Z1,L,R,G,B[;...]: triangles between heights Z0..Z1 and at least X0 (fraction of the height) from the mid-line: texels darker than luma L are lifted toward that colour, the darkest most")
ap.add_argument("--xmin", type=float, default=0.0, help="paint only triangles at least this far (fraction of the height) from the mid-line")
ap.add_argument("--reuv-min", type=float, default=0.06, help="smallest face block to accept (share of the atlas side); a smaller free block is refused and the layout is shrunk to make room (a 0.06 block is 60 px of face in the 1024 game atlas)")
ap.add_argument("--mottle", default="", help="Z0,Z1,UPMIN,R1,G1,B1,R2,G2,B2: upward-facing triangles in the band painted with a mottled two-colour mix (moss on a helm crown)")
ap.add_argument("--band", default="", help="X0,Z0,X1,Z1,W,R,G,B[,SIDE][;...]: paint a strap of width W along a line on the front (SIDE 1, default) or back (-1); model metres")
a = ap.parse_args(sys.argv[1:])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a.body)
o = next(x for x in bpy.context.scene.objects if x.type == "MESH"); me = o.data; mw = o.matrix_world
img = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
W, H = img.size; px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)
V = np.array([mw @ v.co for v in me.vertices]); lo, hi = V.min(0), V.max(0); HT = hi[2] - lo[2]
if a.soften:
    # the import splits vertices along UV seams: copies at one position are relaxed as ONE point, or the surface cracks open
    cx_ = (lo[0] + hi[0]) / 2; nm_ = mw.to_3x3(); mwi_ = mw.inverted()
    key_ = {}; gid = np.empty(len(V), int)
    for i_, p_ in enumerate(V): gid[i_] = key_.setdefault(tuple(np.round(p_, 5)), len(key_))
    G = len(key_); gp = np.zeros((G, 3)); gn = np.zeros((G, 3))
    for i_, v_ in enumerate(me.vertices): gp[gid[i_]] = V[i_]; gn[gid[i_]] += np.array(nm_ @ v_.normal)
    okg = (gp[:, 2] > lo[2] + HT * a.zmin) & (gp[:, 2] < lo[2] + HT * (a.soften_zmax or a.zmax)) & (np.abs(gp[:, 0] - cx_) < HT * a.xmax) & ((gn[:, 1] * a.front > 0) | ((np.abs(gp[:, 0] - cx_) < HT * a.xmax * 0.62) & (gp[:, 2] > lo[2] + HT * (a.zmin + 0.03)) & (gp[:, 2] < lo[2] + HT * (a.zmax - 0.015))))   # folds inside the face's core relax too
    nbr = [set() for _ in range(G)]
    for e_ in me.edges:
        a_, b_ = gid[e_.vertices[0]], gid[e_.vertices[1]]
        if a_ != b_: nbr[a_].add(b_); nbr[b_].add(a_)
    mov = [g for g in range(G) if okg[g] and nbr[g] and all(okg[h] for h in nbr[g])]
    for _ in range(a.soften):
        new = gp.copy()
        for g in mov: new[g] = 0.5 * gp[g] + 0.5 * gp[list(nbr[g])].mean(0)
        gp = new
    from mathutils import Vector as _Vec
    for i_, v_ in enumerate(me.vertices): v_.co = mwi_ @ _Vec(gp[gid[i_]])
    me.update(); V = np.array([mw @ v.co for v in me.vertices]); print(f"[face] soften: {len(mov)} points relaxed, {a.soften} passes")
me.calc_loop_triangles()
cut = np.asarray(Image.open(a.cut).convert("RGBA")).astype(np.float32) / 255
al = cut[..., 3] > 0.5; rows = np.nonzero(al.any(1))[0]; cols = np.nonzero(al.any(0))[0]
r0, r1, c0, c1 = rows[0], rows[-1], cols[0], cols[-1]
def sample(x, z):   # mesh x (screen right = +x for a body facing -Y), z up -> image colour (bilinear), alpha
    fx = (x - lo[0]) / (hi[0] - lo[0]); fx = fx if a.front < 0 else 1 - fx       # seen from +Y, screen right is -x
    u = c0 + fx * (c1 - c0); v = r1 - (z - lo[2]) / HT * (r1 - r0)
    u = np.clip(u, 0, cut.shape[1] - 1.001); v = np.clip(v, 0, cut.shape[0] - 1.001)
    u0, v0 = np.floor(u).astype(int), np.floor(v).astype(int); fu, fv = (u - u0)[..., None], (v - v0)[..., None]
    c = cut[v0, u0] * (1 - fu) * (1 - fv) + cut[v0, u0 + 1] * fu * (1 - fv) + cut[v0 + 1, u0] * (1 - fu) * fv + cut[v0 + 1, u0 + 1] * fu * fv
    return c
srgb2lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
zmax = lo[2] + HT * a.zmax; zmin = lo[2] + HT * a.zmin; xmax = HT * a.xmax; fe = HT * a.feather; cx = (lo[0] + hi[0]) / 2
uvl = me.uv_layers.active.data; nrm_m = mw.to_3x3()
painted = 0
reuv_tris = set()
if a.reuv is not None:
    G = 256; cov = np.zeros((G, G), bool)
    for t in me.loop_triangles:       # coarse coverage of the layout (triangle boxes)
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * G
        cov[max(0, int(UV[:, 1].min()) - 1):int(np.ceil(UV[:, 1].max())) + 2, max(0, int(UV[:, 0].min()) - 1):int(np.ceil(UV[:, 0].max())) + 2] = True
    bx = by = bs = None
    for b in [b_ for b_ in (0.20, 0.16, 0.13, 0.10, 0.08, 0.06) if b_ >= a.reuv_min - 1e-6]:
        n = int(np.ceil(b * G)); ii = np.cumsum(np.cumsum(np.pad(cov, ((1, 0), (1, 0))).astype(np.int32), 0), 1)
        occ = ii[n:, n:] - ii[:-n, n:] - ii[n:, :-n] + ii[:-n, :-n]; free = np.argwhere(occ == 0)
        if len(free): by, bx = free[0] / G; bs = b; break
    if bs is None:
        # a packed atlas: shrink the whole layout to 88% (image resampled, every UV scaled) and use the freed strip
        K_ = min(0.88, 1 - a.reuv_min - 0.015); small = np.asarray(Image.fromarray((np.clip(px, 0, 1) * 255).astype(np.uint8)).resize((int(W * K_), int(H * K_)), Image.LANCZOS)).astype(np.float32) / 255
        px[:] = 0; px[..., 3] = 1; px[:small.shape[0], :small.shape[1]] = small
        allu = np.empty(len(uvl) * 2, np.float32); uvl.foreach_get("uv", allu); allu = (allu.reshape(-1, 2) % 1.0) * K_; uvl.foreach_set("uv", allu.ravel())
        bx, by, bs = K_ + 0.005, 0.0, 1 - K_ - 0.01
        print(f"[face] reuv: atlas was full - layout shrunk to {K_:.2f}")
    x_lo, x_hi = cx - xmax, cx + xmax; z_lo, z_hi = zmin, min(zmax, hi[2])
    def to_uv(x, z):   # region (x, z) -> the block, a 4% margin inside it
        fu = min(1.0, max(0.0, (x - x_lo) / (x_hi - x_lo))); fu = fu if a.front < 0 else 1 - fu
        return bx + bs * (0.04 + 0.92 * fu), by + bs * (0.04 + 0.92 * min(1.0, max(0.0, (z - z_lo) / (z_hi - z_lo))))
    for t in me.loop_triangles:
        P = np.array([V[i] for i in t.vertices]); n = np.array(nrm_m @ t.normal); n /= np.linalg.norm(n) + 1e-12
        if n[1] * a.front < a.reuv: continue
        c_ = P.mean(0)
        if c_[2] < z_lo or c_[2] > z_hi or abs(c_[0] - cx) > xmax: continue      # its middle inside the region (corners are clamped to the block)
        for l, p in zip(t.loops, P): uvl[l].uv = to_uv(p[0], p[2])
        reuv_tris.add(t.index)
    # paint the whole block from the image (every texel, so no gaps and its own padding)
    X0, X1 = int(bx * W), int((bx + bs) * W); Y0, Y1 = int(by * H), int((by + bs) * H)
    us, vs = np.meshgrid((np.arange(X0, X1) + 0.5) / W, (np.arange(Y0, Y1) + 0.5) / H)
    fu = ((us - bx) / bs - 0.04) / 0.92; fu = fu if a.front < 0 else 1 - fu
    Xs = x_lo + np.clip(fu, 0, 1) * (x_hi - x_lo); Zs = z_lo + np.clip(((vs - by) / bs - 0.04) / 0.92, 0, 1) * (z_hi - z_lo)
    cc = sample(Xs, Zs); cc[..., :3] = np.clip(cc[..., :3] * a.face_gain, 0, 1); bgc = np.array([float(x) for x in a.reuv_bg.split(",")], np.float32)
    al_ = np.clip((cc[..., 3:4] - 0.5) / 0.4, 0, 1); px[Y0:Y1, X0:X1, :3] = cc[..., :3] * al_ + bgc * (1 - al_)   # outside the cut-out: the fill colour, not the image's white
    print(f"[face] reuv: {len(reuv_tris)} triangles moved to a free {bs:.2f} block at ({bx:.3f}, {by:.3f})")
for t in me.loop_triangles:
    if t.index in reuv_tris: continue
    P = np.array([V[i] for i in t.vertices])
    if P[:, 2].max() < zmin or np.abs(P[:, 0] - cx).min() > xmax: continue
    if np.abs(P[:, 0] - cx).min() < HT * a.xmin: continue      # --xmin: only what lies this far out from the mid-line (arms)
    n = np.array(nrm_m @ t.normal); n /= np.linalg.norm(n) + 1e-12; face = n[1] * a.front        # facing the camera
    if face <= a.facing: continue
    UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
    x0, x1 = int(np.floor(UV[:, 0].min())), int(np.ceil(UV[:, 0].max())); y0, y1 = int(np.floor(UV[:, 1].min())), int(np.ceil(UV[:, 1].max()))
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    d = (UV[1, 1] - UV[2, 1]) * (UV[0, 0] - UV[2, 0]) + (UV[2, 0] - UV[1, 0]) * (UV[0, 1] - UV[2, 1])
    if abs(d) < 1e-9: continue
    w0 = ((UV[1, 1] - UV[2, 1]) * (xs - UV[2, 0]) + (UV[2, 0] - UV[1, 0]) * (ys - UV[2, 1])) / d
    w1 = ((UV[2, 1] - UV[0, 1]) * (xs - UV[2, 0]) + (UV[0, 0] - UV[2, 0]) * (ys - UV[2, 1])) / d
    w2 = 1 - w0 - w1; inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
    # a sliver thinner than a texel covers no texel centre: splat its corners and middle (3x3), or it keeps its old paint
    # (Kettle's black hair shards across the face were such slivers)
    if (x1 - x0) < 3 or (y1 - y0) < 3 or inside.sum() < 4:
        kk = np.clip((face - a.facing) / (a.full - a.facing), 0, 1)
        for q, uvq in list(zip(P, UV)) + [(P.mean(0), UV.mean(0))]:
            if q[2] < zmin or q[2] > zmax or abs(q[0] - cx) > xmax: continue
            cq = sample(np.array(q[0]), np.array(q[2]))
            if cq[3] < 0.9: continue
            xi, yi = int(uvq[0]), int(uvq[1])
            ys_, xs_ = slice(max(0, yi - 1), min(H, yi + 2)), slice(max(0, xi - 1), min(W, xi + 2))
            px[ys_, xs_, :3] = px[ys_, xs_, :3] * (1 - kk) + cq[:3] * kk
    if not inside.any(): continue
    X = w0 * P[0, 0] + w1 * P[1, 0] + w2 * P[2, 0]; Z = w0 * P[0, 2] + w1 * P[1, 2] + w2 * P[2, 2]
    c = sample(X, Z)
    k = np.clip((face - a.facing) / (a.full - a.facing), 0, 1)                                      # squarely facing = full
    k = k * np.clip((Z - zmin) / fe, 0, 1) * np.clip((zmax - Z) / fe, 0, 1) * np.clip((xmax - np.abs(X - cx)) / fe, 0, 1) * (c[..., 3] > 0.9)
    k = np.where(inside, k, 0)[..., None]
    yy = np.clip(ys.astype(int), 0, H - 1); xx = np.clip(xs.astype(int), 0, W - 1)
    px[yy, xx, :3] = px[yy, xx, :3] * (1 - k) + srgb2lin(c[..., :3]) * k if img.colorspace_settings.name != "sRGB" else px[yy, xx, :3] * (1 - k) + c[..., :3] * k
    painted += int((k[..., 0] > 0.5).sum())
if a.dehue:
    import colorsys
    h0, h1, z0, z1, r_, g_, b_ = [float(x) for x in a.dehue.split(",")]; z0 = lo[2] + HT * z0; z1 = lo[2] + HT * z1; n_d = 0
    mx = px[..., :3].max(-1); mn = px[..., :3].min(-1); sat = (mx - mn) / np.maximum(mx, 1e-6)
    r, g, b = px[..., 0], px[..., 1], px[..., 2]; d = np.maximum(mx - mn, 1e-6)
    hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    junk = (hue >= h0) & (hue <= h1) & (sat > 0.35) & (mx > 0.12)
    mask = np.zeros((H, W), bool)
    for t in me.loop_triangles:
        P = np.array([V[i] for i in t.vertices])
        if P[:, 2].max() < z0 or P[:, 2].min() > z1: continue
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
        x0, x1 = max(0, int(np.floor(UV[:, 0].min())) - 1), min(W - 1, int(np.ceil(UV[:, 0].max())) + 1); y0, y1 = max(0, int(np.floor(UV[:, 1].min())) - 1), min(H - 1, int(np.ceil(UV[:, 1].max())) + 1)
        mask[y0:y1 + 1, x0:x1 + 1] = True      # the triangle's texel box (plus padding): junk texels in it are repainted
    sel = junk & mask; px[sel, 0], px[sel, 1], px[sel, 2] = r_, g_, b_; n_d = int(sel.sum())
    print(f"[face] dehue: {n_d} texels repainted")
for spec_ in [x for x in a.depale.split(";") if x]:      # several bands: "Z0,Z1,L,R,G,B;Z0,Z1,L,R,G,B"
    vv_ = [float(x) for x in spec_.split(",")]; z0, z1, L_, r_, g_, b_ = vv_[:6]; ymin_ = vv_[6] if len(vv_) > 6 else -1e9   # optional 7th: only triangles wholly behind model y = YMIN (the back of a head)
    z0 = lo[2] + HT * z0; z1 = lo[2] + HT * z1
    mx = px[..., :3].max(-1); mn = px[..., :3].min(-1); pale = (px[..., :3].mean(-1) > L_) & ((mx - mn) / np.maximum(mx, 1e-6) < 0.3)
    mask = np.zeros((H, W), bool)
    for t in me.loop_triangles:
        if t.index in reuv_tris: continue
        P = np.array([V[i] for i in t.vertices])
        if P[:, 2].min() < z0 or P[:, 2].max() > z1: continue      # wholly inside the band
        if P[:, 1].min() < ymin_: continue
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
        mask[max(0, int(UV[:, 1].min()) - 1):int(np.ceil(UV[:, 1].max())) + 2, max(0, int(UV[:, 0].min()) - 1):int(np.ceil(UV[:, 0].max())) + 2] = True
    sel = pale & mask; px[sel, 0], px[sel, 1], px[sel, 2] = r_, g_, b_
    print(f"[face] depale: {int(sel.sum())} texels repainted")
for spec_ in [x for x in a.dedark.split(";") if x]:      # limbs whose unseen backs the generator left near black
    vals_ = [float(x) for x in spec_.split(",")]; x0, z0, z1, L_, r_, g_, b_ = vals_[:7]; ymax_ = vals_[7] if len(vals_) > 7 else 1e9   # optional 8th value: only triangles wholly in front of model y = YMAX (a head, not the shell lip behind it)
    x0 *= HT; z0 = lo[2] + HT * z0; z1 = lo[2] + HT * z1
    lum = px[..., :3].mean(-1); mask = np.zeros((H, W), bool)
    for t in me.loop_triangles:
        P = np.array([V[i] for i in t.vertices])
        if P[:, 2].min() < z0 or P[:, 2].max() > z1 or np.abs(P[:, 0] - cx).min() < x0: continue
        if P[:, 1].max() > ymax_: continue   # model y (a body facing -Y has its head at negative y)
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
        mask[max(0, int(UV[:, 1].min())):int(np.ceil(UV[:, 1].max())) + 1, max(0, int(UV[:, 0].min())):int(np.ceil(UV[:, 0].max())) + 1] = True
    sel = mask & (lum < L_); k = (np.clip(1 - lum / L_, 0, 1) * 0.9)[..., None]
    px[..., :3] = np.where(sel[..., None], px[..., :3] * (1 - k) + np.array([r_, g_, b_], np.float32) * k, px[..., :3])
    print(f"[face] dedark: {int(sel.sum())} texels lifted toward the colour")
if a.mottle:   # Z0,Z1,UPMIN,R1,G1,B1,R2,G2,B2: texels of upward-facing triangles in the band become a mottled mix of two colours (moss)
    z0, z1, up_, r1, g1, b1, r2, g2, b2 = [float(x) for x in a.mottle.split(",")]; z0 = lo[2] + HT * z0; z1 = lo[2] + HT * z1
    rng = np.random.default_rng(7); G_ = 48
    noise = rng.random((G_ + 1, G_ + 1)).astype(np.float32)
    from PIL import Image as _I
    big = np.asarray(_I.fromarray((noise * 255).astype(np.uint8)).resize((W, H), _I.BICUBIC)).astype(np.float32) / 255
    fine = np.asarray(_I.fromarray((rng.random((G_ * 4, G_ * 4)) * 255).astype(np.uint8)).resize((W, H), _I.BICUBIC)).astype(np.float32) / 255
    from PIL import ImageDraw as _D
    mim = _I.new("L", (W, H), 0); dr_ = _D.Draw(mim); n_ = 0
    for t in me.loop_triangles:
        P = np.array([V[i] for i in t.vertices]); nz = (nrm_m @ t.normal).normalized()[2]
        if P[:, 2].min() < z0 or P[:, 2].max() > z1 or nz < up_: continue
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
        dr_.polygon([(float(u), float(v)) for u, v in UV], fill=255, outline=255); n_ += 1   # the triangle itself, not its box
    mask = np.asarray(mim) > 0
    k = np.clip(0.65 * big + 0.35 * fine, 0, 1)[..., None]
    col = np.array([r1, g1, b1], np.float32) * (1 - k) + np.array([r2, g2, b2], np.float32) * k
    cov_ = np.clip((big - 0.22) / 0.16, 0, 1)[mask][:, None]   # clumps: steel shows between the moss patches, as on a mossy card
    steel_ = np.array([0.36, 0.40, 0.41], np.float32)[None, :] * (0.75 + 0.5 * fine[mask])[:, None]   # weathered steel between the patches (the generator left the crown white)
    px[mask, :3] = steel_ * (1 - cov_) + col[mask] * (0.8 + 0.4 * fine[mask])[:, None] * cov_
    print(f"[face] mottle: {int(mask.sum())} texels from {n_} triangles")
for spec_ in [x for x in a.band.split(";") if x]:   # X0,Z0,X1,Z1,W,R,G,B[,SIDE]: a strap painted along a line (metres, model x/z) on the front (SIDE 1) or back (-1)
    vv_ = [float(x) for x in spec_.split(",")]; x0, z0, x1, z1, w_, r_, g_, b_ = vv_[:8]; side_ = vv_[8] if len(vv_) > 8 else 1.0
    from PIL import Image as _I, ImageDraw as _D
    bandm = np.zeros((H, W), bool); n_ = 0
    d_ = np.array([x1 - x0, z1 - z0]); L2 = float(d_ @ d_)
    for t in me.loop_triangles:
        P = np.array([V[i] for i in t.vertices]); c_ = P.mean(0); ny = (nrm_m @ t.normal).normalized()[1]
        if ny * -a.front * side_ < 0.15: continue                     # facing the chosen side
        u_ = float(np.clip(((c_[0] - x0) * d_[0] + (c_[2] - z0) * d_[1]) / L2, 0, 1))
        if np.hypot(c_[0] - (x0 + u_ * d_[0]), c_[2] - (z0 + u_ * d_[1])) > w_ / 2 + 0.03: continue
        UV = np.array([uvl[l].uv[:] for l in t.loops]) % 1.0 * [W, H]
        # per texel: barycentric position on the triangle, painted where it lies within W/2 of the line (smooth edges)
        x_lo, x_hi = int(np.floor(UV[:, 0].min())), int(np.ceil(UV[:, 0].max())); y_lo, y_hi = int(np.floor(UV[:, 1].min())), int(np.ceil(UV[:, 1].max()))
        if x_hi - x_lo < 1 or y_hi - y_lo < 1: continue
        X_, Y_ = np.meshgrid(np.arange(x_lo, x_hi + 1) + 0.5, np.arange(y_lo, y_hi + 1) + 0.5)
        (ax, ay), (bx, by), (cx2, cy2) = UV; den = (by - cy2) * (ax - cx2) + (cx2 - bx) * (ay - cy2)
        if abs(den) < 1e-9: continue
        w0 = ((by - cy2) * (X_ - cx2) + (cx2 - bx) * (Y_ - cy2)) / den; w1 = ((cy2 - ay) * (X_ - cx2) + (ax - cx2) * (Y_ - cy2)) / den; w2 = 1 - w0 - w1
        ins = (w0 >= -0.05) & (w1 >= -0.05) & (w2 >= -0.05)
        PX = w0 * P[0, 0] + w1 * P[1, 0] + w2 * P[2, 0]; PZ = w0 * P[0, 2] + w1 * P[1, 2] + w2 * P[2, 2]
        uu = np.clip(((PX - x0) * d_[0] + (PZ - z0) * d_[1]) / L2, 0, 1); dist = np.hypot(PX - (x0 + uu * d_[0]), PZ - (z0 + uu * d_[1]))
        hit = ins & (dist <= w_ / 2)
        yy, xx = np.nonzero(hit); yy = yy + y_lo; xx = xx + x_lo; ok_ = (yy >= 0) & (yy < H) & (xx >= 0) & (xx < W)
        bandm[yy[ok_], xx[ok_]] = True; n_ += 1
    m_ = bandm
    rng_ = np.random.default_rng(3); grain = rng_.random((H, W)).astype(np.float32)
    px[m_, :3] = np.array([r_, g_, b_], np.float32) * (0.85 + 0.25 * grain[m_])[:, None]
    print(f"[face] band: {n_} triangles, {int(m_.sum())} texels")
img.pixels.foreach_set(px.ravel()); img.update(); img.pack()
for x in bpy.context.selected_objects: x.select_set(False)
o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=a.out, export_format="GLB", use_selection=True, export_yup=True)
print(f"[face] painted about {painted} texels of {W}x{H} from {a.cut}; wrote {a.out}")
