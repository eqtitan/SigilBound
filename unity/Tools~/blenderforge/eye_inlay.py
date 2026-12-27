"""Modelled eyes for a hero whose painted ones are a blur (regen worker A, Fabian, 2026-12-11). No image model, no new texture.
    python eye_inlay.py -- HERO.glb ALBEDO.jpg PART.glb --eye CX,CY,HALF_W,HALF_H [--eye ...] --iris R,G,B [--skin R,G,B]
Metres in the hero's glTF space (y up, +z front). Each eye is a few thin closed pieces lying on the face: white (darker under
the lid), iris with a dark rim, pupil, highlight, lid lines. Flat colours, so they stay sharp where the atlas has only 2-3
texels a centimetre. Six swatches are painted into unused atlas texels; the last line printed is the band list for
append_part.mjs (part-UV v -> swatch colour). --skin: the old blur round the eye takes this tone."""
import bpy, bmesh, sys, math, argparse, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFilter
ap = argparse.ArgumentParser()
for k in ("glb", "alb", "part"): ap.add_argument(k)
ap.add_argument("--eye", action="append", required=True); ap.add_argument("--iris", default="140,98,44"); ap.add_argument("--skin")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:]); iris = [int(v) for v in a.iris.split(",")]
COL = [(226, 214, 198), (160, 142, 130), tuple(iris), tuple(int(v * .42) for v in iris), (17, 12, 12), (251, 248, 240), (54, 30, 24)]
WHITE, SHADE, IRIS, RIM, PUPIL, SPARK, LID = range(7); band = lambda k: (k + .5) / 7
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a.glb)
ob = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); me = ob.data
bm0 = bmesh.new(); bm0.from_mesh(me); tree = BVHTree.FromBMesh(bm0)
im = Image.open(a.alb).convert("RGB"); W, H = im.size; used = Image.new("L", (W, H)); dr = ImageDraw.Draw(used); uv = me.uv_layers.active.data
px = lambda l: (uv[l].uv[0] * W, (1 - uv[l].uv[1]) * H)
for p in me.polygons: dr.polygon([px(l) for l in p.loop_indices], fill=255, outline=255)
if a.skin:   # texels of the face round each eye
    m = Image.new("L", (W, H)); d2 = ImageDraw.Draw(m)
    for e in a.eye:
        cx, cy, w, h = map(float, e.split(","))
        for p in me.polygons:
            P = [me.vertices[i].co for i in p.vertices]; c = sum(P, Vector()) / len(P)
            if abs(c.x - cx) < w * 1.5 and -3.2 * h < c.z - cy < 0.7 * h and c.y < -0.05 and p.normal.y < -0.2: d2.polygon([px(l) for l in p.loop_indices], fill=255)
    s = np.asarray(m.filter(ImageFilter.GaussianBlur(1.5))).astype(float)[..., None] / 255; c = np.asarray(im).astype(float); t = np.array([float(v) for v in a.skin.split(",")])
    v = c.max(-1, keepdims=True); pale = np.clip((c.min(-1, keepdims=True) / np.maximum(v, 1) - .40) / .12, 0, 1)   # only dull texels: the blur, not the ruddy cheek
    k = s * pale; im = Image.fromarray((c * (1 - k) + t * np.clip(v / t.max(), .55, 1.1) * k).clip(0, 255).astype(np.uint8))
free = np.asarray(used.filter(ImageFilter.MaxFilter(9))) == 0; cum = np.pad(free.astype(int).cumsum(0).cumsum(1), ((1, 0), (1, 0))); B = 16; spots = []
for y in range(8, H - B - 8, B):
    for x in range(8, W - B - 8, B):
        if len(spots) < 7 and cum[y + B, x + B] - cum[y, x + B] - cum[y + B, x] + cum[y, x] == B * B: spots.append((x, y))
assert len(spots) == 7, "no free texels for the swatches"
dd = ImageDraw.Draw(im)
for (x, y), c in zip(spots, COL): dd.rectangle([x, y, x + B - 1, y + B - 1], fill=c)
im.save(a.alb, quality=97, subsampling=0)
bm = bmesh.new(); U = bm.loops.layers.uv.new("UVMap")
def seat(x, z):   # the face's front at (x, z)
    hit = tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0]; return hit.y if hit else 0.0
def piece(grid, lift, k):   # grid[i][j] = (x, z): a closed slab over the face
    n, m = len(grid), len(grid[0]); F = []; Bk = []
    for r in grid:
        ys = [seat(x, z) for x, z in r]; F.append([bm.verts.new((x, y - lift, z)) for (x, z), y in zip(r, ys)]); Bk.append([bm.verts.new((x, y + .006, z)) for (x, z), y in zip(r, ys)])
    def quad(*v):
        v = list(dict.fromkeys(v)); f = bm.faces.new(v); f.smooth = True
        for l in f.loops: l[U].uv = (.5, 1 - band(k))
    for i in range(n - 1):
        for j in range(m - 1): quad(F[i][j], F[i + 1][j], F[i + 1][j + 1], F[i][j + 1]); quad(Bk[i][j + 1], Bk[i + 1][j + 1], Bk[i + 1][j], Bk[i][j])
        quad(Bk[i][0], Bk[i + 1][0], F[i + 1][0], F[i][0]); quad(F[i][-1], F[i + 1][-1], Bk[i + 1][-1], Bk[i][-1])
    for j in range(m - 1): quad(F[0][j], F[0][j + 1], Bk[0][j + 1], Bk[0][j]); quad(Bk[-1][j], Bk[-1][j + 1], F[-1][j + 1], F[-1][j])
lin = lambda p, q, n: [p + (q - p) * i / (n - 1) for i in range(n)]
for e in a.eye:
    cx, cy, w, h = map(float, e.split(",")); arc = lambda x: max(.04, 1 - abs((x - cx) / w) ** 2.2); up = lambda x: cy + h * arc(x); lo = lambda x: cy - .8 * h * arc(x)
    X = lin(cx - w, cx + w, 15); r = .98 * h; iy = cy + .08 * h
    piece([[(x, lo(x) + (up(x) - lo(x)) * t) for t in (0, .35, .7)] for x in X], .0010, WHITE)
    piece([[(x, lo(x) + (up(x) - lo(x)) * t) for t in (.7, 1)] for x in X], .0010, SHADE)
    def disc(ox, oz, R, lift, k, clip=True):
        C = lin(ox - R * .995, ox + R * .995, 11); g = []
        for x in C:
            d = math.sqrt(max(R * R - (x - ox) ** 2, (R * .1) ** 2)); t, b = oz + d, oz - d
            if clip: t, b = min(t, up(x)), max(b, lo(x))
            g.append([(x, b), (x, (t + b) / 2), (x, t)])
        piece(g, lift, k)
    disc(cx, iy, r, .0018, RIM); disc(cx, iy, r * .82, .0025, IRIS); disc(cx, iy, r * .44, .0032, PUPIL); disc(cx - .34 * h, iy + .36 * h, r * .2, .0039, SPARK, False)
    Y = lin(cx - w * 1.06, cx + w * 1.06, 15)
    piece([[(x, up(x) - .10 * h), (x, up(x) + .24 * h * (.4 + .6 * arc(x)))] for x in Y], .0030, LID); piece([[(x, lo(x) - .07 * h), (x, lo(x) + .03 * h)] for x in X], .0016, LID)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces); pm = bpy.data.meshes.new("eyes"); bm.to_mesh(pm); n = len(pm.polygons)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
o = bpy.data.objects.new("eyes", pm); bpy.context.scene.collection.objects.link(o); bpy.ops.export_scene.gltf(filepath=a.part, export_format="GLB")
print("[eyes] %d triangles, swatches at %s" % (n, spots)); print("BANDS " + " ".join("%.3f-%.3f=%d,%d,%d" % (k / 7, (k + 1) / 7, *COL[k]) for k in range(7)))
