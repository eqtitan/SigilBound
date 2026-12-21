"""Paint out the red mark on Dorian's forehead (regen-a, 2026-12-18). The generated mesh carried a small red scar
at the inner end of his left brow that his portrait does not have.

    blender -b --python tex_fix_dorian.py -- HERO.glb ALBEDO_IN ALBEDO_OUT [--at X,Y,Z] [--r 0.012] [--feather 0.008]
                                            [--from DX,DY,DZ] [--find]

A 3D clone stamp, not a texture-space fill: the forehead is split over many small UV charts, and filling each chart
from its own edge (the first try) left flat facets. Every atlas texel of the head's front faces gets its 3D position
(rasterised with barycentrics); texels within R of the mark centre (fading over FEATHER) take the colour of the surface
point FROM away (offsets tried in turn until one reads as skin: as bright as the ring round the stamp), looked up on the mesh with a BVH, so the source
can sit on any chart. Coordinates are Blender's import of the GLB (Z up, the face toward -Y).
--find prints where the reddest forehead texels are (the mark's centre) and writes nothing."""
import bpy, sys
import numpy as np
from PIL import Image
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

a = sys.argv[sys.argv.index("--") + 1:]
glb, src, dst = a[:3]
opt = lambda k, d: a[a.index(k) + 1] if k in a else d
vec = lambda s: np.array([float(x) for x in s.split(",")])
R, FE = float(opt("--r", 0.012)), float(opt("--feather", 0.008))
OFFS = [vec(x) for x in opt("--from", "0.025,0,0.012;-0.025,0,0.012;0,0,0.02").split(";")]   # tried in turn

bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glb)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.vertices)); me = o.data  # not bone shapes
P = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices])
uvl = me.uv_layers.active.data
im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32); H, W = im.shape[:2]
head = P[P[:, 2] > 1.70]; cx, cy = np.median(head[:, 0]), np.median(head[:, 1])
polys = [list(f.vertices) for f in me.polygons]
loopuv = [np.array([uvl[li].uv[:] for li in f.loop_indices]) for f in me.polygons]

# texel -> 3D for the head's front faces (triangulated fans)
py_, px_, pos = [], [], []
for fi, vs in enumerate(polys):
    q = P[vs]
    if not ((q[:, 2] > 1.68).all() and (q[:, 1] < cy).all() and (np.abs(q[:, 0] - cx) < 0.14).all()): continue
    for k in range(1, len(vs) - 1):
        tp = q[[0, k, k + 1]]; tu = loopuv[fi][[0, k, k + 1]]
        tx, ty = tu[:, 0] * W, (1 - tu[:, 1]) * H
        x0, x1 = int(max(0, np.floor(tx.min()))), int(min(W - 1, np.ceil(tx.max())))
        y0, y1 = int(max(0, np.floor(ty.min()))), int(min(H - 1, np.ceil(ty.max())))
        d = (ty[1] - ty[2]) * (tx[0] - tx[2]) + (tx[2] - tx[1]) * (ty[0] - ty[2])
        if x1 < x0 or y1 < y0 or abs(d) < 1e-9: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        l0 = ((ty[1] - ty[2]) * (gx - tx[2]) + (tx[2] - tx[1]) * (gy - ty[2])) / d
        l1 = ((ty[2] - ty[0]) * (gx - tx[2]) + (tx[0] - tx[2]) * (gy - ty[2])) / d
        l2 = 1 - l0 - l1; ins = (l0 >= -0.05) & (l1 >= -0.05) & (l2 >= -0.05)   # a little past the edge: the chart gutter
        if not ins.any(): continue
        b = np.stack([l0[ins], l1[ins], l2[ins]], 1)
        py_.append((gy[ins] - 0.5).astype(int)); px_.append((gx[ins] - 0.5).astype(int)); pos.append(b @ tp)
py_, px_, pos = np.concatenate(py_), np.concatenate(px_), np.concatenate(pos)
col = im[py_, px_]; red = col[:, 0] - 0.5 * (col[:, 1] + col[:, 2])

if "--find" in a:
    fh = (pos[:, 2] > 1.73) & (pos[:, 2] < 1.80)
    r = red[fh]; thr = np.percentile(r, 99.0); hot = pos[fh][r > thr]
    print(f"[tex] forehead texels {int(fh.sum())}, redness p50 {np.median(r):.1f} p99 {thr:.1f}")
    for z in np.unique(np.round(hot[:, 2], 2)):
        s = hot[np.round(hot[:, 2], 2) == z]; print(f"[tex]  z {z:.2f}: n {len(s)} x {np.median(s[:, 0]):.3f} y {np.median(s[:, 1]):.3f}")
    print(f"[tex] hot median {np.round(np.median(hot, 0), 3)}"); sys.exit(0)

C = vec(opt("--at", "0.03,-0.13,1.75"))
dist = np.linalg.norm(pos - C, axis=1); sel = dist < R + FE
w = np.clip((R + FE - dist[sel]) / FE, 0, 1); w = w * w * (3 - 2 * w)
V = [Vector(p) for p in P]
bvh = BVHTree.FromPolygons(V, polys)


def sample(u, v):
    x, y = u * W - 0.5, (1 - v) * H - 0.5; x0, y0 = int(np.floor(x)), int(np.floor(y)); fx, fy = x - x0, y - y0
    g = lambda yy, xx: im[min(H - 1, max(0, yy)), min(W - 1, max(0, xx))]
    return (g(y0, x0) * (1 - fx) + g(y0, x0 + 1) * fx) * (1 - fy) + (g(y0 + 1, x0) * (1 - fx) + g(y0 + 1, x0 + 1) * fx) * fy


def uv_at(hit, fi):
    """UV of a surface point, pulled 20% toward its triangle's centre: the forehead charts are a few texels wide,
    and a sample on a chart edge read the black gutter (the first stamp left a dark blob)."""
    vs = polys[fi]; best = None; bd = 1e9
    for k in range(1, len(vs) - 1):
        A, B, Cc = V[vs[0]], V[vs[k]], V[vs[k + 1]]
        tri = [loopuv[fi][j] for j in (0, k, k + 1)]
        t = barycentric_transform(hit, A, B, Cc, *(Vector((*u, 0.0)) for u in tri))
        cen = sum(tri) / 3.0; dd = np.linalg.norm(np.array([t.x, t.y]) - cen)
        if dd < bd: bd, best = dd, 0.8 * np.array([t.x, t.y]) + 0.2 * cen
    return best


ring = (dist > R + FE) & (dist < R + FE + 0.01)          # skin just outside the stamp: the brightness to match
ref = np.median(col[ring].mean(1)) if ring.any() else 0.0
out = im.copy(); n = nd = 0
for yy, xx, p, ww in zip(py_[sel], px_[sel], pos[sel], w):
    best = None
    for off in OFFS:                                     # first source that is skin, not a gutter texel or a dark spot
        hit, nrm, fi, _ = bvh.find_nearest(Vector(p + off))
        if hit is None: continue
        t = uv_at(hit, fi); c = sample(t[0], t[1])
        if c.mean() > 0.8 * ref: best = c; break
    if best is None: nd += 1; continue
    out[yy, xx] = (1 - ww) * im[yy, xx] + ww * best; n += 1
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(dst, quality=95)
print(f"[tex] stamp at {C} r {R} feather {FE}: {n} texels changed, {nd} left (no clean source), ring brightness {ref:.0f}")
