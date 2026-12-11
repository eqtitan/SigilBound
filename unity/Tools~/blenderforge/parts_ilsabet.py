"""Ilsabet Cometheart's modelled parts (regen worker A, 2026-12-11), to her card; every piece a closed solid, nothing generated.

    blender -b --python parts_ilsabet.py -- RIGGED_BODY.glb OUT_DIR
Writes into OUT_DIR:
  ilsabet_flail.glb   comet flail, long axis +Z, ball at the bottom, short free handle end at the top (action-sets: the chain leaves
                      the fist on the little-finger side). --grip 0.889 puts the palm 0.676 m above the ball's far side.
  ilsabet_plate.glb   on i3d_rig's T-pose body, for accessory_attach's `fitted` socket: the raised rims on the inner edge of both
                      shoulder plates (the card's tallest shape beside her neck) and the faceted amber gem in a bronze bezel.
  *_glow.png          what shines: the lava cracks of the ball and the gem (accessory_attach picks up ITEM_glow.png).
"""
import bpy, sys, math, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image

body_glb, out = sys.argv[sys.argv.index("--") + 1:][:2]; os.makedirs(out, exist_ok=True)

class Part:   # vertices, faces and one UV per face corner (u right, v DOWN in image space)
    def __init__(s): s.V, s.F, s.U = [], [], []
    def v(s, p): s.V.append(tuple(p)); return len(s.V) - 1
    def f(s, vs, uvs): s.F.append(tuple(vs)); s.U.append([(u, 1 - v) for u, v in uvs])
    def rings(s, rings, uvf, closed=True, caps=True):
        """Tube over rings of equal length; uvf(i, k) -> (u, v) with k up to n (the seam gets its own column)."""
        n = len(rings[0]); I = [[s.v(p) for p in r] for r in rings]
        for i in range(len(I) - 1 if not closed else len(I)):
            j = (i + 1) % len(I)
            for k in range(n):
                q = (k + 1) % n; s.f([I[i][k], I[i][q], I[j][q], I[j][k]], [uvf(i, k), uvf(i, k + 1), uvf(i + 1, k + 1), uvf(i + 1, k)])
        if caps and not closed:
            for i, rev in ((0, True), (len(I) - 1, False)):
                ids = I[i][::-1] if rev else I[i]; ks = list(range(n))[::-1] if rev else list(range(n))
                s.f(ids, [uvf(i, k) for k in ks])

def save(p, img, glow, name):
    me = bpy.data.meshes.new(name); me.from_pydata(p.V, [], p.F); uv = me.uv_layers.new(name="UV")
    for poly, us in zip(me.polygons, p.U):
        for li, u in zip(poly.loop_indices, us): uv.data[li].uv = u
        poly.use_smooth = True
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    openb = sum(1 for e in bm.edges if len(e.link_faces) != 2); bm.to_mesh(me); bm.free()
    f = os.path.join(out, name + "_tex.png"); Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(f)
    Image.fromarray((glow.clip(0, 1) * 255).astype(np.uint8)).save(os.path.join(out, name + "_glow.png"))
    for x in list(bpy.context.scene.objects): x.select_set(False)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.select_set(True)
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f)
    m.node_tree.links.new(t.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"]); me.materials.append(m)
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, name + ".glb"), export_format="GLB", use_selection=True)
    print(f"[parts] {name}: {len(me.polygons)} tris, open edges {openb}, z {min(v[2] for v in p.V):.3f}..{max(v[2] for v in p.V):.3f}")

rng = np.random.default_rng(5); N = 1024
noise = lambda s: np.asarray(Image.fromarray((rng.random((N // s, N // s)) * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)).astype(np.float32) / 255
wear = 0.5 * noise(4) + 0.3 * noise(16) + 0.2 * noise(64)

# ---------------------------------------------------------------- flail
# texture: top half the ball (longitude x latitude), then iron (handle fittings, chain), then the leather grip
img = np.zeros((N, N, 3), np.float32); glow = np.zeros((N, N, 3), np.float32); h = N // 2
lat = (np.arange(h) + .5) / h * math.pi; lon = (np.arange(N) + .5) / N * 2 * math.pi
D = np.stack([np.sin(lat)[:, None] * np.cos(lon)[None], np.sin(lat)[:, None] * np.sin(lon)[None], np.repeat(np.cos(lat)[:, None], N, 1)], -1)
seeds = rng.normal(size=(30, 3)); seeds /= np.linalg.norm(seeds, axis=1, keepdims=True)
for _ in range(12):   # spread the plates of the crust evenly
    d = seeds[:, None] - seeds[None]; r = np.linalg.norm(d, axis=-1) + np.eye(30); seeds += 0.02 * (d / r[..., None] ** 3).sum(1); seeds /= np.linalg.norm(seeds, axis=1, keepdims=True)
J = D + 0.10 * np.stack([np.sin(7 * D[..., 1] + 3 * D[..., 2]), np.sin(8 * D[..., 2] + 2 * D[..., 0]), np.sin(7 * D[..., 0] + 4 * D[..., 1])], -1)   # ragged, not straight, cracks
dist = np.sort(np.linalg.norm(J[:, :, None] - seeds[None, None], axis=-1), -1); edge = dist[..., 1] - dist[..., 0]
heat = 0.55 + 0.45 * np.sin(2.3 * D[..., 0] + 1.7 * D[..., 2] + 1); w = 0.035 + 0.05 * heat
crack = np.clip(1 - edge / w, 0, 1); halo = np.clip(1 - edge / (w * 3.2), 0, 1) ** 2
crust = np.array([.085, .070, .065]) * (0.6 + 0.9 * wear[:h, :, None]) + np.array([.05, .04, .035]) * np.clip(edge[..., None] * 2, 0, 1)
lava = np.array([.95, .30, .04]) + (np.array([1, .80, .30]) - np.array([.95, .30, .04])) * (crack[..., None] ** 1.5)
k = np.clip(crack * 2.2, 0, 1)[..., None]; img[:h] = (crust + np.array([.40, .10, .01]) * halo[..., None]) * (1 - k) + lava * k
glow[:h] = lava * k + np.array([.28, .07, .005]) * halo[..., None] * (1 - k)
q = N // 4; iron = np.array([.17, .16, .165]); u = np.linspace(0, 1, N)[None, :, None]
img[h:h + q] = iron * (0.65 + 0.7 * wear[h:h + q, :, None]) + 0.10 * np.clip(wear[h:h + q, :, None] - .6, 0, 1) * 4 * np.array([1, .85, .7])
wrap = (np.arange(q)[:, None] / q * 9 + np.arange(N)[None] / N) % 1   # leather wound round the grip
img[h + q:] = np.array([.10, .060, .045]) * (0.55 + 0.75 * np.clip(np.sin(wrap * math.pi), 0, 1) ** .6)[..., None] * (0.8 + 0.4 * wear[h + q:, :, None])
BALL = lambda a, b: (a, 0.003 + b * 0.494); IRON = lambda a, b: (a, 0.51 + (b % 1.0001) * 0.23); GRIP = lambda a, b: (a, 0.76 + b * 0.23)

p = Part(); seg = 12
ring = lambda r, z, n=seg: [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for i in range(n)]
def lathe(prof, uv, n=seg):
    L = len(prof) - 1; p.rings([ring(max(r, 4e-4), z, n) for z, r in prof], lambda i, k: uv(k / n, i / L), closed=False)
R = 0.082                                                              # the ball: 16 cm across
lathe([(R - R * math.cos(math.pi * i / 16), R * math.sin(math.pi * i / 16) * (1 + 0.012 * math.sin(5 * i))) for i in range(17)], lambda a, b: BALL(a, 1 - b), 24)
top = 2 * R
lathe([(top - .016, .020), (top - .002, .020), (top + .004, .015), (top + .012, .011), (top + .016, .004)], IRON)   # cap the chain is forged into
def link(zc, half, wid, r, turn, n=12, m=6):
    c, s_ = math.cos(turn), math.sin(turn); rr = []
    for i in range(n):
        t = 2 * math.pi * i / n; st = half - wid; x, z = wid * math.sin(t), wid * math.cos(t) + (st if math.cos(t) > 1e-6 else -st if math.cos(t) < -1e-6 else 0)
        nx, nz = math.sin(t), math.cos(t)
        rr.append([((x + nx * r * math.cos(a)) * c - r * math.sin(a) * s_, (x + nx * r * math.cos(a)) * s_ + r * math.sin(a) * c, zc + z + nz * r * math.cos(a)) for a in (2 * math.pi * j / m for j in range(m))])
    p.rings(rr, lambda i, k: IRON(k / m * .25 + .1, i / n))
LK, PITCH, HALF, WID, RR = 8, 0.0345, 0.0205, 0.0105, 0.0042           # half = centre line; links hook through each other
z0 = top + .012 + HALF - .004
for i in range(LK): link(z0 + i * PITCH, HALF, WID, RR, math.pi / 2 * (i % 2))
hb = z0 + (LK - 1) * PITCH + HALF - .004                                # bottom of the handle: its eye holds the last link
lathe([(hb, .004), (hb + .004, .011), (hb + .012, .013), (hb + .016, .0195), (hb + .026, .0195), (hb + .030, .0155)], IRON)
g0, g1 = hb + .028, 0.724
lathe([(g0, .0145)] + [(g0 + (g1 - g0) * t, .0150 + .0012 * math.sin(t * math.pi)) for t in np.linspace(.08, .92, 7)] + [(g1, .0145)], GRIP)
lathe([(g1 - .004, .0155), (g1, .0190), (g1 + .010, .0190), (g1 + .014, .015), (g1 + .022, .0175), (g1 + .030, .012), (g1 + .034, .003)], IRON)
L = g1 + .034; gripz = 0.674
print(f"[parts] flail length {L:.3f} m, --size {L:.3f} --grip {gripz / L:.4f}, handle from {hb:.3f}")
bpy.ops.wm.read_factory_settings(use_empty=True); save(p, img, glow, "ilsabet_flail")

# ---------------------------------------------------------------- rims and gem, on the body
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=body_glb)
o = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.polygons)); mw = o.matrix_world
BV = [mw @ v.co for v in o.data.vertices]; tree = BVHTree.FromPolygons(BV, [f.vertices[:] for f in o.data.polygons])
alb = np.asarray(Image.open(body_glb[:-4] + "_albedo.jpg").convert("RGB")).astype(np.float32) / 255; AH, AW = alb.shape[:2]
img = np.zeros((N, N, 3), np.float32); glow = np.zeros((N, N, 3), np.float32)
# upper half: blackened plate like her own, its lit shoulder-plate median; then a bronze strip; the gem at the bottom
UVL = o.data.uv_layers.active.data; px = lambda f: alb[min(AH - 1, int((1 - UVL[f.loop_indices[0]].uv[1]) * AH)), min(AW - 1, int(UVL[f.loop_indices[0]].uv[0] * AW))]
cen = [(f, sum((BV[i] for i in f.vertices), Vector()) / len(f.vertices)) for f in o.data.polygons]
plate = np.median([px(f) for f, c in cen if .13 < abs(c.x) < .20 and c.z > 1.53], 0)
img[:h] = plate * (0.75 + 0.5 * wear[:h, :, None]); vv = np.linspace(0, 1, q)[:, None, None]
img[h:h + q] = np.array([.215, .150, .115]) * (0.7 + 0.6 * wear[h:h + q, :, None])
gy, gx = np.mgrid[0:q, 0:N] / np.array([q, N])[:, None, None]
amber = np.array([.80, .34, .03]) + (np.array([1, .78, .25]) - np.array([.80, .34, .03])) * np.clip(1 - np.hypot(gx - .5, gy - .4) * 1.5, 0, 1)[..., None]
img[h + q:] = amber; glow[h + q:] = amber * 0.55
PLATE = lambda a, b: (.1 + a * .22, .05 + b * .14); BRONZE = lambda a, b: (.1 + a * .4, .51 + b * .23); GEM = lambda a, b: (a, .76 + b * .23)
p = Part()
for side in (1, -1):
    rr = []
    for i in range(15):
        t = i / 14; th_ = math.radians(-58 + 112 * t)   # round the neck: front, side, back
        x, y = .148 * math.cos(th_), .008 + .104 * math.sin(th_)                           # an oval standing collar, open in front and behind
        e = math.sin(math.pi * t) ** .6; z = tree.ray_cast(Vector((side * x, y, 1.598)), Vector((0, 0, -1)))[0].z
        rad = Vector((side * math.cos(th_), math.sin(th_) * .8, 0)).normalized()
        hh = -.020 + .066 * e * (1.12 - .35 * t); ax = (Vector((0, 0, 1)) + rad * .34).normalized(); nx = (rad - Vector((0, 0, .34))).normalized()
        b = Vector((side * x, y, z))- ax * .050; th = .0045; T = b + ax * (hh + .050); m_ = b + ax * (hh + .043)
        rr.append([b - nx * th, m_ - nx * th, T - nx * .006, T + ax * .004, T + nx * .006, m_ + nx * th, b + nx * th])
    # per-face strips: the bead faces take bronze on all four corners
    I = [[p.v(c) for c in r] for r in rr]; n = 7
    for i in range(len(I) - 1):
        for k_ in range(n):
            k2 = (k_ + 1) % n; fn = BRONZE if k_ in (1, 2, 3, 4) else PLATE; a0, a1 = i / 14, (i + 1) / 14
            p.f([I[i][k_], I[i][k2], I[i + 1][k2], I[i + 1][k_]], [fn(a0, k_ / n), fn(a0, (k_ + 1) / n), fn(a1, (k_ + 1) / n), fn(a1, k_ / n)])
    for i in (0, len(I) - 1): p.f(I[i], [PLATE(.5 + .02 * math.cos(2 * math.pi * k_ / n), .5 + .02 * math.sin(2 * math.pi * k_ / n)) for k_ in range(n)])
# gem: where the generated orange blob sits, large enough to cover it
org = [c for f, c in cen if abs(c.x) < .04 and 1.33 < c.z < 1.53 and c.y < -.08 and px(f)[0] > .40 and px(f)[0] > 2.4 * px(f)[2] and px(f)[1] > 1.4 * px(f)[2]]   # orange, not skin
zc = (min(c.z for c in org) + max(c.z for c in org)) / 2; hz = max(.036, (max(c.z for c in org) - min(c.z for c in org)) / 2 + .004); hx = max(.021, max(abs(c.x) for c in org) + .004)
front = lambda x, z: tree.ray_cast(Vector((x, -.6, z)), Vector((0, 1, 0)))[0]
A, B = front(.03, zc + hz), front(.03, zc - hz); up = Vector((0, A.y - B.y, A.z - B.z)).normalized(); nrm = Vector((0, -up.z, up.y)); right = Vector((1, 0, 0))
C0 = Vector((0, min(c.y for c in org), zc)); off = max((c - C0).dot(nrm) for c in org)
C = C0 + nrm * (off - .004)
out6 = lambda s, d: [C + right * (hx * s * a) + up * (hz * s * b) + nrm * d for a, b in ((0, 1), (.92, .28), (.92, -.28), (0, -1), (-.92, -.28), (-.92, .28))]
def stack(levels, fn):
    I = [[p.v(c) for c in out6(s, d)] for s, d in levels]; m = len(I) - 1
    for i in range(m):
        for k_ in range(6): p.f([I[i][k_], I[i][(k_ + 1) % 6], I[i + 1][(k_ + 1) % 6], I[i + 1][k_]], [fn(k_ / 6, i / m), fn((k_ + 1) / 6, i / m), fn((k_ + 1) / 6, (i + 1) / m), fn(k_ / 6, (i + 1) / m)])
    for i in (0, m): p.f(I[i], [fn(.5 + .1 * math.cos(k_), .5 + .1 * math.sin(k_)) for k_ in range(6)])
stack([(1.12, -.022), (1.24, 0.000), (1.18, .005), (.98, .005), (.96, .001)], BRONZE)      # bezel
stack([(.95, -.015), (.98, .003), (.60, .0105), (.42, .0115)], GEM)                          # faceted stone
print(f"[parts] gem at z {zc:.3f}, {2 * hx * 100:.1f} x {2 * hz * 100:.1f} cm over {len(org)} orange faces; plate colour {(plate * 255).round()}")
save(p, img, glow, "ilsabet_plate")
