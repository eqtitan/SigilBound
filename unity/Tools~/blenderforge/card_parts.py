"""Card parts built as geometry, no generation (regen-b, 2026-12-11): the thin or flat things on a portrait that image-to-3D
breaks or leaves out. The output feeds accessory_attach like any TRELLIS item (front = -Y, up = +Z).

    blender -b --factory-startup --python-use-system-env --python card_parts.py -- PART OUT.glb [--from DIR]

  aurex_halo      his card's sun: a flat gold ring with long tapering rays (back socket on spine_03, lifted behind the head).
                  The rays that would stand in his shoulders are left out. Its own emission map: the card's sun shines.
  aurex_ribbons   the card's two cream ribbons with gold edges, one from each shoulder blade, for back:chain with --sheet.
  silas_shield    the card's shield: a disc with a crescent bitten out of its upper front edge, bright metal rim along the whole
                  outline, a ring round the moon face (relief and paint from his own generated shield and its concept image in
                  --from DIR), pale eyes. The bite is where the upper arm passes when the forearm comes up.
  silas_cloak     a long plain cloak (back:chain). Also writes OUT_paint.png for --planar.
  silas_dagger    the sheathed dagger on his belt (hip_l).
"""
import bpy, bmesh, math, os, sys
import numpy as np
from PIL import Image, ImageFilter
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
part, out = argv[0], os.path.abspath(argv[1]); src = argv[argv.index("--from") + 1] if "--from" in argv else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")

def face(vs, uvs):
    f = bm.faces.new(vs)
    for l, uv in zip(f.loops, uvs): l[uvl].uv = uv
    return f

def save(img, glow=None, smooth=True, recalc=True):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    if recalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if not recalc:   # a sheet: both sides, 4 mm apart (cloth_shell takes only faces that look at it, from whichever side it picks)
        bm.normal_update(); flip = sum(f.normal.y for f in bm.faces) < 0
        if flip: bmesh.ops.reverse_faces(bm, faces=bm.faces)
        d = bmesh.ops.duplicate(bm, geom=list(bm.faces) + list(bm.edges) + list(bm.verts))["geom"]
        bmesh.ops.reverse_faces(bm, faces=[g for g in d if isinstance(g, bmesh.types.BMFace)])
        bmesh.ops.translate(bm, verts=[g for g in d if isinstance(g, bmesh.types.BMVert)], vec=Vector((0, -0.004, 0)))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(part); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = smooth
    ob = bpy.data.objects.new(part, me); bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new(part); mat.use_nodes = True; nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
    def tex(im, tag):
        f = out[:-4] + tag + ".png"; im.save(f); n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(f); n.image.pack(); os.remove(f); return n
    nt.links.new(tex(img, "_tex").outputs["Color"], bsdf.inputs["Base Color"])
    if glow is not None:
        nt.links.new(tex(glow, "_glow").outputs["Color"], bsdf.inputs["Emission Color"]); bsdf.inputs["Emission Strength"].default_value = 1
    me.materials.append(mat)
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
    print("[card] %s: %d tris -> %s" % (part, len(me.polygons), out))

def im8(a): return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))

if part == "aurex_halo":
    # u = 0..1 across a section (edge, crest, edge): deep gold at the edges, pale gold on the crest
    N = 128; x = np.linspace(0, 1, N); c = (1 - np.abs(x - 0.5) * 2) ** 1.3
    row = np.array([196, 138, 44.]) + (np.array([255, 226, 138.]) - np.array([196, 138, 44.])) * c[:, None]
    img = np.repeat(row[None], N, 0)
    R0, R1, T, SEG = 0.50, 0.60, 0.022, 96
    prof = [(R0, 0.0, 0.0), ((R0 + R1) / 2, -T, 0.5), (R1, 0.0, 1.0), ((R0 + R1) / 2, T, 0.5)]   # a bevelled band: crest in front and behind
    ring = [[bm.verts.new((r * math.cos(2 * math.pi * i / SEG), y, r * math.sin(2 * math.pi * i / SEG))) for r, y, _ in prof] for i in range(SEG)]
    us = [(0.02, 0.5), (0.5, 0.98), (0.98, 0.5), (0.5, 0.02)]
    for i in range(SEG):
        for j in range(4):
            k = (j + 1) % 4; n = (i + 1) % SEG
            face([ring[i][j], ring[n][j], ring[n][k], ring[i][k]], [(us[j][0], 0.2), (us[j][0], 0.8), (us[j][1], 0.8), (us[j][1], 0.2)])   # v spread: a strip with no area gets no glow texels
    nray = 0
    for i in range(16):
        deg = 90 + 22.5 * i; s = math.sin(math.radians(deg))
        if s < -0.45: continue
        L = 1.08 if i % 2 == 0 else 0.96; a0 = math.radians(deg); d = Vector((math.cos(a0), 0, s)); t = Vector((-s, 0, math.cos(a0))); w = 0.078
        b = d * (R1 - 0.03); tip = bm.verts.new(d * L); uu = [0.02, 0.5, 0.98, 0.5]; q = last = None
        for k in (0.0, 0.3, 0.6):   # four rings of points: item_mesh drops islands under 2 % of the item as TRELLIS crumbs, and a plain pyramid is one
            c_ = b.lerp(tip.co, k); w_, t_ = w * (1 - k), T * 0.9 * (1 - k)
            g = [bm.verts.new(c_ + t * w_), bm.verts.new(c_ + Vector((0, -t_, 0))), bm.verts.new(c_ - t * w_), bm.verts.new(c_ + Vector((0, t_, 0)))]
            if last:
                for j in range(4): n = (j + 1) % 4; face([last[j], last[n], g[n], g[j]], [(uu[j], 0.2), (uu[n], 0.2), (uu[n], 0.8), (uu[j], 0.8)])
            q = q or g; last = g
        for j in range(4): face([last[j], last[(j + 1) % 4], tip], [(uu[j], 0.2), (uu[(j + 1) % 4], 0.2), (0.5, 0.8)])
        face(q[::-1], [(0.02, 0.5)] * 4); nray += 1
    print("[card] halo:", nray, "rays"); save(im8(img), im8(img * 0.42), smooth=False)

elif part == "aurex_ribbons":
    N = 256; x = np.linspace(0, 1, N)[None, :]; y = np.linspace(0, 1, N)[:, None]
    fold = 0.88 + 0.12 * np.sin(y * 21 + x * 3) + 0.04 * np.sin(y * 47)
    img = np.array([238, 226, 200.])[None, None] * fold[..., None]
    edge = np.minimum(x, 1 - x) + 0 * y; img[edge < 0.11] = (np.array([206, 158, 70.]) * fold[..., None])[edge < 0.11]
    NL, NW = 40, 4
    for s in (-1, 1):
        rows = []
        for i in range(NL + 1):
            t = i / NL; cx = s * (0.30 + 0.34 * t ** 1.3 + 0.045 * math.sin(t * 8.5) * t ** 0.5); w = 0.085 + 0.03 * t
            rows.append([bm.verts.new((cx + w * (2 * j / NW - 1), 0.05 * math.sin(t * 9 + s) * t + 0.015 * math.sin(j * 1.7 + t * 5), 1 - 2.0 * t)) for j in range(NW + 1)])
        for i in range(NL):
            for j in range(NW):
                uv = [(a / NW, 1 - b / NL) for a, b in ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1))]
                face([rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]], uv)
    save(im8(img), recalc=False)

elif part == "silas_shield":
    D, RB, ANG = 1.02, 0.40, math.radians(150); C = np.array([D * math.cos(ANG), D * math.sin(ANG)])
    FR, RR = 0.37, 0.46   # the face disc, the outer edge of the ring round it
    def outline(th):
        u = np.array([math.cos(th), math.sin(th)]); b = u @ C; q = b * b - (C @ C - RB * RB)
        return min(1.0, b - math.sqrt(q)) if q > 0 and b > 0 else 1.0
    ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
    edge = lambda x, z: np.minimum(1 - np.hypot(x, z), np.hypot(x - C[0], z - C[1]) - RB)   # distance to the outline
    # the moon face's relief from his generated shield
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(src, "silas_shield.glb"))
    ob = max((o for o in set(bpy.data.objects) - before if o.type == "MESH"), key=lambda o: len(o.data.polygons)); bpy.context.view_layer.update()
    V = [ob.matrix_world @ v.co for v in ob.data.vertices]; bvh = BVHTree.FromPolygons(V, [tuple(p.vertices) for p in ob.data.polygons])
    for o_ in set(bpy.data.objects) - before: bpy.data.objects.remove(o_, do_unlink=True)
    lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
    cx, cz, Rs = (lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2, (hi[0] - lo[0]) / 2; KF = 0.45   # his generated face fills 0.45 of the radius
    def relief(x, z):
        h = bvh.ray_cast(Vector((cx + x / FR * KF * Rs, lo[1] - 1, cz + z / FR * KF * Rs)), Vector((0, 1, 0)))
        return (lo[1] - h[0].y) / Rs if h[0] is not None else None
    rim_level = np.median([r for r in (relief(FR * math.cos(t), FR * math.sin(t)) for t in np.linspace(0, 6.28, 40)) if r is not None])
    def height(x, z):
        r = math.hypot(x, z); y = 0.13 * (1 - r * r) + 0.035 * (1 - ss(0.055, 0.075, edge(x, z)))
        if r < RR: y += 0.035 * (1 - ss(RR - 0.02, RR, r)) if r > FR else 0.0
        if r < FR:
            h = relief(x, z); y += 0.0 if h is None else float(np.clip(h - rim_level, -0.1, 0.22)) * (FR / KF) * (1 - ss(FR * 0.86, FR, r))
        return y
    a0 = math.asin(RB / D); near = [ANG + s * a0 * k for s in (-1, 1) for k in (0.25, 0.5, 0.72, 0.87, 0.95, 0.985, 0.999, 1.01)] + [ANG]
    ths = sorted(set([t for t in np.linspace(0, 2 * math.pi, 73)[:-1] if abs((t - ANG + math.pi) % (2 * math.pi) - math.pi) > a0 * 1.06] + [t % (2 * math.pi) for t in near]))
    n = len(ths); uvf = lambda x, z: (0.5 + 0.49 * x, 0.5 + 0.49 * z)
    def rad(th, i):   # rings: the face, its ring, the plate, the rim, the outline
        R = outline(th); r = [0.06, 0.12, 0.18, 0.24, 0.30, FR, FR + 0.01, RR - 0.02, RR]
        if i < len(r): return r[i]
        e = R - min(0.075, (R - RR) * 0.4); return [RR + (e - RR) * 0.5, e, R - (R - e) * 0.75, R][i - len(r)]
    NR = 13; rings = [[(rad(t, i) * math.cos(t), rad(t, i) * math.sin(t)) for t in ths] for i in range(NR)]
    VV = [[bm.verts.new((x, -height(x, z), z)) for x, z in g] for g in rings]; c0 = bm.verts.new((0, -height(0, 0), 0))
    for k in range(n):
        q = (k + 1) % n; face([c0, VV[0][k], VV[0][q]], [uvf(0, 0), uvf(*rings[0][k]), uvf(*rings[0][q])])
        for i in range(NR - 1): face([VV[i][k], VV[i + 1][k], VV[i + 1][q], VV[i][q]], [uvf(*rings[a][b]) for a, b in ((i, k), (i + 1, k), (i + 1, q), (i, q))])
    # back: the same outline 3 cm deeper, hollow along the dome, plain (accessory_attach --dark-back paints it)
    B1 = [bm.verts.new((x, 0.045, z)) for x, z in rings[-1]]; B0 = [bm.verts.new((0.4 * x, 0.0, 0.4 * z)) for x, z in rings[-1]]; bc = bm.verts.new((0, -0.01, 0))
    rimuv = uvf(0, -0.945)
    for k in range(n):
        q = (k + 1) % n
        face([VV[-1][k], B1[k], B1[q], VV[-1][q]], [rimuv] * 4); face([B1[k], B0[k], B0[q], B1[q]], [rimuv] * 4); face([B0[k], bc, B0[q]], [rimuv] * 3)
    # paint
    S = 1024; gx, gz = np.meshgrid((np.arange(S) + 0.5) / S, 1 - (np.arange(S) + 0.5) / S); X, Z = (gx - 0.5) / 0.49, (gz - 0.5) / 0.49
    r = np.hypot(X, Z); e = edge(X, Z); th = np.degrees(np.arctan2(Z, X)) % 360
    rng = np.random.default_rng(7); brush = np.asarray(Image.fromarray((rng.random((S, S)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5))).astype(float); brush = (brush - brush.mean()) / brush.std()
    plate = np.array([74, 70, 98.])[None, None] * (1.0 + 0.035 * brush)[..., None]
    lit = np.where((th > 60) & (th < 120), 1.22, np.where((th > 180) & (th < 240), 1.12, np.where((th > 300) | (th < 20), 0.86, 1.0)))   # the card's plate is built of panels
    plate *= lit[..., None] * (0.85 + 0.3 * np.clip(r, 0, 1))[..., None]
    for deg in (20, 60, 120, 180, 240, 300):   # panel seams
        dd = np.abs(X * math.sin(math.radians(deg)) - Z * math.cos(math.radians(deg))); side = X * math.cos(math.radians(deg)) + Z * math.sin(math.radians(deg)) > 0
        plate[(dd < 0.007) & side & (r > RR)] = [40, 38, 54]
    metal = np.array([138, 134, 156.])[None, None] * (1.0 + 0.05 * brush)[..., None]
    img = np.where((e < 0.066)[..., None], metal * (0.8 + 0.35 * ss(0.0, 0.03, e) - 0.25 * ss(0.045, 0.066, e))[..., None], plate)
    img[(e >= 0.066) & (e < 0.078)] = [36, 34, 48]
    cimg = Image.open(os.path.join(src, "silas_shield_concept.png")).convert("L"); W, Hh = cimg.size; con = np.asarray(cimg).astype(float)
    cxp, cyp, frp = 0.4965 * W, 0.5 * Hh, 0.146 * W   # the face's disc on his shield concept
    px = np.clip((cxp + X / FR * frp).astype(int), 0, W - 1); py = np.clip((cyp - Z / FR * frp).astype(int), 0, Hh - 1)
    lum = con[py, px]; fc = np.array([132, 128, 154.])[None, None] * np.clip(lum / np.median(lum[r < FR * 0.8]), 0.35, 1.5)[..., None]
    img = np.where((r < FR)[..., None], fc, img)
    ringm = (r >= FR) & (r < RR); img = np.where(ringm[..., None], metal * (0.75 + 0.35 * np.sin(np.clip((r - FR) / (RR - FR), 0, 1) * math.pi))[..., None], img)
    img[np.abs(r - RR) < 0.008] = [36, 34, 48]
    for sx in (-1, 1):   # blank pale eyes
        d2 = ((X / FR - sx * 0.385 + 0.015) / 0.165) ** 2 + ((Z / FR - 0.205) / 0.085) ** 2; m = 1 - ss(0.75, 1.1, d2); img = img * (1 - m[..., None]) + np.array([232, 230, 246.]) * m[..., None]
    save(im8(img))

elif part == "silas_cloak":
    S = 1024; x = np.linspace(0, 1, S)[None, :]; y = np.linspace(0, 1, S)[:, None]; NX, NZ = 48, 80
    phase = lambda x, y: np.sin((x - 0.5) * (31 - 9 * y) + 0.9 * np.sin(y * 3)) * 0.4 + np.sin((x - 0.5) * (17 - 5 * y) + 1.3 + y) * 0.4 + np.sin((x - 0.5) * 9 - 0.8) * 0.2
    f = phase(x, y); amp = 0.25 + 0.75 * y
    img = np.array([52, 48, 70.])[None, None] * (1 + 0.5 * f * amp + 0.1 * (1 - y))[..., None]
    rng = np.random.default_rng(3); g = np.asarray(Image.fromarray((rng.random((S, S)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(float); img *= (1 + 0.03 * (g - g.mean()) / g.std())[..., None]
    hem = np.maximum(np.maximum(0.02 - x, x - 0.98), y - 0.985) > 0; img[hem] *= 1.35   # a stitched edge
    im8(img).convert("RGBA").save(out[:-4] + "_paint.png")
    vs = [[bm.verts.new(((i / NX - 0.5) * 1.0, 0.075 * float(phase(i / NX, j / NZ)) * (0.2 + 0.8 * j / NZ), 1 - 2.1 * j / NZ - 0.10 * (2 * i / NX - 1) ** 2 * (1 - j / NZ) ** 4)) for i in range(NX + 1)] for j in range(NZ + 1)]
    for j in range(NZ):
        for i in range(NX): face([vs[j][i + 1], vs[j][i], vs[j + 1][i], vs[j + 1][i + 1]], [((i + 1) / NX, 1 - j / NZ), (i / NX, 1 - j / NZ), (i / NX, 1 - (j + 1) / NZ), ((i + 1) / NX, 1 - (j + 1) / NZ)])
    save(im8(img), recalc=False)

elif part == "silas_dagger":
    img = np.zeros((64, 64, 3)); img[:, :20] = [56, 48, 54]; img[:, 20:42] = [150, 146, 168]; img[:, 42:] = [40, 36, 48]   # leather, metal, grip
    img *= (0.85 + 0.3 * np.abs(np.sin(np.linspace(0, 9, 64))))[:, None, None]
    def tube(prof, u, sx=1.0, sy=0.5, n=12):
        g = [[bm.verts.new((sx * r * math.cos(2 * math.pi * k / n), sy * r * math.sin(2 * math.pi * k / n), z)) for k in range(n)] for z, r in prof]
        for a, b, i in zip(g, g[1:], range(99)):
            for k in range(n): q = (k + 1) % n; face([a[k], b[k], b[q], a[q]], [(u, i / 8 % 1)] * 4)
        for ringv, z in ((g[0], prof[0][0]), (g[-1], prof[-1][0])):
            c = bm.verts.new((0, 0, z))
            for k in range(n): face([c, ringv[k], ringv[(k + 1) % n]], [(u, 0.5)] * 3)
    tube([(0.16, 0.030), (0.02, 0.028), (-0.12, 0.022), (-0.17, 0.016)], 0.15)               # sheath
    tube([(-0.155, 0.021), (-0.185, 0.018), (-0.205, 0.004)], 0.48)                            # chape
    tube([(0.175, 0.033), (0.135, 0.033)], 0.48)                                              # throat
    tube([(0.20, 0.052), (0.18, 0.056), (0.172, 0.050)], 0.48, sy=0.3)                        # guard
    tube([(0.30, 0.017), (0.25, 0.019), (0.195, 0.016)], 0.85, sy=0.8)                        # grip
    tube([(0.335, 0.006), (0.325, 0.022), (0.305, 0.022), (0.296, 0.012)], 0.48, sy=0.8)      # pommel
    save(im8(img))
else: sys.exit("unknown part " + part)
