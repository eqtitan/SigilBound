"""Kaelith's crescent staff and eclipse ring, modelled (regen worker A, 2026-12-05).

Why: TRELLIS filled the staff's open crescent into a flat grey plate (artgen/sources/kaelith/kaelith_staff_concept.png has
an open black-silver crescent round a violet orb), and the shipped model's eclipse behind her head was a flat purple disc
(a real-build fault). Both are simple shapes, built here as closed solids:
  staff  a black shaft with silver bands and a pointed silver foot, a silver collar, an open crescent (a swept torus arc
         tapering to points) and a violet orb held in it
  ring   the eclipse as a thin dark ring with a violet rim, open in the middle (her head shows through it, no disc)

    blender -b --python props_kaelith.py -- staff|ring|fist|tiara OUT.glb
Blender space: the staff stands along +Z, 1 unit long; the ring stands in the XZ plane, 1 unit wide.
"""
import bpy, bmesh, sys, math, os, tempfile
import numpy as np
from PIL import Image

kind, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
N = 128
img = np.zeros((N, N, 3), np.float32)
x = np.linspace(0, 1, N)[None, :]
band = np.clip(1 - np.abs(x - 0.5) * 2, 0, 1)
img[:N // 4] = np.array([0.07, 0.06, 0.09]) + 0.12 * band[..., None]                       # black metal
img[N // 4:N // 2] = np.array([0.24, 0.24, 0.29]) + 0.16 * (band ** 2)[..., None]           # dark gunmetal (r1: a lit silver read white, the brightest thing on her)
img[N // 2:3 * N // 4] = np.array([0.42, 0.12, 0.62]) + 0.4 * (band ** 2)[..., None]         # violet
img[3 * N // 4:] = np.array([0.14, 0.08, 0.20]) + 0.1 * band[..., None]                      # dark violet
if kind == "fist":   # pale cool skin, slightly lighter down the middle of each part; the "dark" band = her dark nails
    img[:] = np.array([0.50, 0.385, 0.40]) + np.array([0.18, 0.165, 0.165]) * band[..., None]   # r3: her left hand as rendered (172,146,150), hue held at red: at a cooler pink the gown's violet hue pass (276-340) turned the fist mauve
    img[3 * N // 4:] = np.array([0.16, 0.10, 0.18])
tex = os.path.join(tempfile.gettempdir(), "kaelith_props_tex_%s.png" % kind)
Image.fromarray((img.clip(0, 1) * 255).astype(np.uint8)).save(tex)
REG = {"black": 0.12, "silver": 0.38, "violet": 0.62, "dark": 0.88, "light": 0.25}   # glTF v of each band ("light": the tiara's silver edge)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")

def face(vs, reg, us=None):
    f = bm.faces.new(vs)
    for i, l in enumerate(f.loops): l[uvl].uv = ((us[i] if us else 0.5), 1 - REG[reg])

def lathe(prof, reg, seg=14, c=(0, 0, 0)):
    rings = [[bm.verts.new((c[0] + r * math.cos(2 * math.pi * k / seg), c[1] + r * math.sin(2 * math.pi * k / seg), c[2] + z)) for k in range(seg)] for z, r in prof]
    for i in range(len(prof) - 1):
        for k in range(seg):
            k2 = (k + 1) % seg; face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]], reg, [k / seg, (k + 1) / seg, (k + 1) / seg, k / seg])
    b = bm.verts.new((c[0], c[1], c[2] + prof[0][0])); t = bm.verts.new((c[0], c[1], c[2] + prof[-1][0]))
    for k in range(seg):
        k2 = (k + 1) % seg; face([b, rings[0][k2], rings[0][k]], reg); face([t, rings[-1][k], rings[-1][k2]], reg)

def tube_arc(R, r_of, a0, a1, reg, segA=48, segr=10, cz=0.0, plane="xz"):
    """a swept tube along a circle arc of radius R (angles a0..a1), tube radius r_of(t), capped."""
    rings = []
    for i in range(segA + 1):
        t = i / segA; a = a0 + (a1 - a0) * t; r = r_of(t)
        cx, cz_ = R * math.cos(a), cz + R * math.sin(a); nx, nz = math.cos(a), math.sin(a)
        ring = []
        for j in range(segr):
            b = 2 * math.pi * j / segr; d = r * math.cos(b); y = r * math.sin(b)
            ring.append(bm.verts.new((cx + d * nx, y, cz_ + d * nz)))
        rings.append(ring)
    for i in range(segA):
        for j in range(segr):
            j2 = (j + 1) % segr; face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]], reg)
    for ring, flip in ((rings[0], True), (rings[-1], False)):
        c = bm.verts.new(tuple(sum(v.co[k] for v in ring) / len(ring) for k in range(3)))
        for j in range(segr):
            j2 = (j + 1) % segr; face([c, ring[j2], ring[j]] if flip else [c, ring[j], ring[j2]], reg)

if kind == "staff":
    R = 0.011
    BANDS = (-0.40, -0.20, 0.0, 0.18)
    # shaft rings under each band, so the bands share vertices with the shaft (tear_check counts unattached pieces as float)
    lathe([(-0.5, 0.0005), (-0.47, 0.012), (-0.455, R)] + [(zc + d, R) for zc in BANDS for d in (-0.008, 0.008)] + [(0.28, R), (0.30, R)], "black")
    # every band starts and ends on one of the shaft's own rings (same z, radius and segments), so the two weld into one
    # piece; bands that only sat 0.2 mm proud of the shaft counted as floating pieces (tear_check float)
    for zc in BANDS:
        lathe([(zc - 0.008, R), (zc - 0.006, R + 0.003), (zc + 0.006, R + 0.003), (zc + 0.008, R)], "silver")
    lathe([(-0.47, 0.012), (-0.4625, 0.015), (-0.455, R)], "silver")
    lathe([(0.28, R), (0.30, 0.02), (0.33, 0.024), (0.35, 0.016), (0.37, 0.012)], "black")          # collar under the head
    # the crescent: an open arc round the orb, thick at the bottom, tapering to two points at the top
    Rc, cz = 0.095, 0.46   # r1: the portrait's crescent is large and open (at 0.075 it read as a small orb in a thin hook)
    tube_arc(Rc, lambda t: 0.004 + 0.014 * math.sin(math.pi * t) ** 0.7, math.radians(-90 + 150), math.radians(-90 - 150), "black", cz=cz)   # black crescent, as her portrait
    lathe([(cz - 0.045, 0.009), (cz - 0.03, 0.03), (cz, 0.042), (cz + 0.03, 0.03), (cz + 0.045, 0.002)], "violet", seg=18)   # the orb, its bottom ring shared with the stem (welded: one piece)
    lathe([(0.36, 0.012), (0.375, 0.014)], "black")
    # a short stem from the collar into the crescent's bottom
    lathe([(0.36, 0.009), (cz - 0.045, 0.009)], "black", seg=18)   # up to the orb, ending on the orb's own bottom ring (r3: the larger crescent left the orb floating free)
elif kind == "fist":
    # her right hand closed on the staff (art and motion reviews: the open hand only touched the shaft with its heel). The
    # fist_r socket frame: +Z wrist -> knuckles (along the hand bone), -Y the thumb side (forward), +X the back of the hand.
    # The staff runs through the curled fingers along Y, on the line x = RX, z = RZ (its 1.55 cm haft plus 1 mm).
    from mathutils import Matrix, Vector
    RX, RZ, RR = -0.004, 0.058, 0.0165
    def blob(c, r, reg="black", seg=12, rings=8):
        res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(c)) @ Matrix.Diagonal((r[0], r[1], r[2], 1.0)), verts=res["verts"])
        for fc in {fc for v in res["verts"] for fc in v.link_faces}:
            for l in fc.loops: l[uvl].uv = (0.5, 1 - REG[reg])
    def finger(y, a0, a1, r0, r1, seg=14, segr=8):
        """a curled finger: a tube along an arc round the staff line in the XZ plane at height y (0 deg = +X, the back of
        the hand; 90 = +Z, past the knuckles; 180 = -X, the palm), tapering r0 -> r1, nail-dark at its tip, capped"""
        Rf = RR + r0; rings = []
        for i in range(seg + 1):
            t = i / seg; a = math.radians(a0 + (a1 - a0) * t); r = r0 + (r1 - r0) * t
            cx, cz = RX + Rf * math.cos(a), RZ + Rf * math.sin(a); nx, nz = math.cos(a), math.sin(a)
            rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * j / segr) * nx, y + r * math.sin(2 * math.pi * j / segr), cz + r * math.cos(2 * math.pi * j / segr) * nz)) for j in range(segr)])
        for i in range(seg):
            for j in range(segr):
                j2 = (j + 1) % segr; face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]], "dark" if i >= seg - 2 else "black", [j / segr, j / segr, (j + 1) / segr, (j + 1) / segr])   # shaded round each finger, so the four read apart
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            c = bm.verts.new(tuple(sum(v.co[k] for v in ring) / len(ring) for k in range(3)))
            for j in range(segr):
                j2 = (j + 1) % segr; face([c, ring[j2], ring[j]] if flip else [c, ring[j], ring[j2]], "dark" if not flip else "black")
    for y, r0 in ((-0.026, 0.0090), (-0.009, 0.0092), (0.008, 0.0088), (0.024, 0.0078)):   # index .. little finger
        finger(y, 15, 240, r0, r0 * 0.8)
    blob((0.017, 0.0, 0.034), (0.013, 0.040, 0.034))      # back of the hand, knuckles to wrist
    blob((-0.024, 0.004, 0.024), (0.014, 0.036, 0.026))   # heel of the palm under the staff
    blob((0.004, -0.036, 0.030), (0.015, 0.013, 0.021))   # thumb base
    blob((0.016, -0.032, 0.066), (0.009, 0.010, 0.017))   # thumb over the staff
    def lean(prof, reg):   # a tube whose centre moves toward the thumb side (-Y) as it runs up the arm: her sleeve sits 2.6 cm forward of the hand bone
        n0 = set(bm.verts); lathe(prof, reg, seg=16)
        for v in set(bm.verts) - n0: v.co.y -= 0.026 * max(0.0, min(1.0, -v.co.z / 0.06))
    lean([(-0.085, 0.024), (-0.05, 0.025), (-0.02, 0.026), (0.01, 0.027)], "black")   # r3: her wrist, running into the sleeve
    lean([(-0.080, 0.030), (-0.078, 0.037), (-0.052, 0.037), (-0.048, 0.034), (-0.047, 0.024)], "dark")   # a dark cuff band over the cut sleeve edge
    blob((0.0, 0.0, -0.008), (0.030, 0.036, 0.027))       # the wrist, over the cut sleeve end (r2: the cap showed beside a smaller one)
    for y in (-0.026, -0.009, 0.008, 0.024):                # knuckles on the back of the hand, where each finger starts
        blob((RX + (RR + 0.009) * math.cos(math.radians(15)) + 0.004, y, RZ + (RR + 0.009) * math.sin(math.radians(15))), (0.008, 0.0085, 0.008), seg=8, rings=6)
    # one skin: the hand's blocks fused and smoothed (as separate balls it read as a grey mannequin fist, review 2026-12-11),
    # 15% narrower so it matches her left hand; paler on the back, darker toward the palm and between the fingers
    for v in bm.verts: v.co.y *= 0.85
    cuff = {f for f in bm.faces if f.loops[0][uvl].uv.y < 0.25 and f.calc_center_median().z < -0.03}
    nail = [f.calc_center_median().copy() for f in bm.faces if f.loops[0][uvl].uv.y < 0.25 and f not in cuff]
    sk = bmesh.new(); bmv = {}
    for f_ in bm.faces:
        if f_ in cuff: continue
        for v in f_.verts:
            if v not in bmv: bmv[v] = sk.verts.new(v.co)
        sk.faces.new([bmv[v] for v in f_.verts])
    bmesh.ops.delete(bm, geom=[f_ for f_ in bm.faces if f_ not in cuff], context="FACES")
    bmesh.ops.recalc_face_normals(sk, faces=sk.faces)
    sm = bpy.data.meshes.new("skin"); sk.to_mesh(sm); sk.free(); so = bpy.data.objects.new("skin", sm); bpy.context.scene.collection.objects.link(so)
    for nm, ty, kw in (("r", "REMESH", dict(mode="VOXEL", voxel_size=0.0016)), ("s", "SMOOTH", dict(factor=0.5, iterations=5)), ("d", "DECIMATE", dict(ratio=0.10))):
        md = so.modifiers.new(nm, ty)
        for k_, v_ in kw.items(): setattr(md, k_, v_)
    ev = so.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    vs = [bm.verts.new(v.co) for v in ev.vertices]; n_ = [v.normal.copy() for v in ev.vertices]
    for p in ev.polygons:
        c = p.center; dark = any((c - q).length < 0.0045 for q in nail)
        f_ = bm.faces.new([vs[i] for i in p.vertices])
        for l, i in zip(f_.loops, p.vertices):
            back = max(0.0, min(1.0, 0.5 + 0.5 * n_[i].x - 0.35 * abs(n_[i].y)))   # fingers' sides and the palm fall darker
            l[uvl].uv = (0.08 + 0.40 * back, 1 - REG["dark" if dark else "black"])
    print("[props] hand fused: %d faces" % len(ev.polygons)); so.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear(); bpy.data.objects.remove(so)
elif kind == "tiara":
    # her tiara as the card has it (art review r1: TRELLIS gave rounded lumps): a thin gunmetal band round the front of
    # her head from ear to ear, seven black spikes rising from it (the middle one tallest), leaning back a little with the
    # head, and a violet gem at the front. Built in the hero's own space (Blender: z up, the face toward -Y), from her
    # head measured at brow height (front 0.115 m, sides 0.086-0.10 m, the old lumps at 1.78-1.82 m): the band's ellipse
    # (0.118 front, 0.099 sides, 1.770-1.786 m, dipping to 1.750 at the front) stands outside them. Appended rigid on Head by models/append_part.mjs.
    RXT, RZT, Z0, Z1, TH = 0.094, 0.118, 1.770, 1.786, 0.004   # a thin band on the card's line across her brow; r4: closer at the sides
    VDROP, VW = 0.020, math.radians(16)   # its lower edge dips to a point over the middle of her brow, as on the card
    def ell(t, d=0.0):   # a point on the band's ellipse at angle t (0 = front), pushed d outward; r4: its ends (past
        # 60 deg) taper 8 mm inward into the hair, so they no longer stick out past her silhouette
        e = 0.008 * max(0.0, (abs(t) - math.radians(60)) / math.radians(25))
        x, y = RXT * math.sin(t), -RZT * math.cos(t); n = math.hypot(x, y); return x + (d - e) * x / n, y + (d - e) * y / n
    A = [math.radians(-85 + 170 * i / 80) for i in range(81)]   # fine enough for the V point; r4: ends at +-85 deg, in the hair
    rows = []
    for t in A:
        xo, yo = ell(t, TH / 2); xi, yi = ell(t, -TH / 2)
        zb = Z0 - VDROP * max(0.0, 1 - abs(t) / VW)
        rows.append([bm.verts.new((xo, yo, zb)), bm.verts.new((xo, yo, Z1)), bm.verts.new((xi, yi, Z1)), bm.verts.new((xi, yi, zb))])
    for i in range(len(rows) - 1):
        for k in range(4):
            k2 = (k + 1) % 4; face([rows[i][k], rows[i][k2], rows[i + 1][k2], rows[i + 1][k]], "light" if k == 1 else "silver")   # r4: the top face a lighter silver edge
    face(rows[0][::-1], "silver"); face(rows[-1], "silver")
    for deg, hgt in ((0, 0.040), (20, 0.034), (-20, 0.034), (40, 0.027), (-40, 0.027), (62, 0.019), (-62, 0.019)):   # r4: the middle one lower (at 5.8 cm it read as a horn in profile)
        t = math.radians(deg); w = math.radians(5.0 if deg else 6.0)
        p = [ell(t - w, TH / 2 + 0.001), ell(t + w, TH / 2 + 0.001), ell(t + w, -TH / 2), ell(t - w, -TH / 2)]   # rising from the band's outer face
        base = [bm.verts.new((x, y, Z1 - 0.004)) for x, y in p]
        cx, cy = ell(t, 0.0); lean = 0.15 * hgt   # r4: a slight lean back, not lying on the hair
        tip = bm.verts.new((cx * (1 - lean / math.hypot(cx, cy)), cy * (1 - lean / math.hypot(cx, cy)), Z1 + hgt))
        for k in range(4): face([base[k], base[(k + 1) % 4], tip], "black")
        face(base[::-1], "black")
    gx, gy = ell(0.0, TH / 2 + 0.003); gz = Z0 - 0.004   # the gem in the V
    g = [bm.verts.new(c) for c in ((gx, gy - 0.004, gz), (gx - 0.008, gy, gz), (gx, gy, gz + 0.012), (gx + 0.008, gy, gz), (gx, gy, gz - 0.009), (gx, gy + 0.004, gz))]
    for a_, b_ in ((1, 2), (2, 3), (3, 4), (4, 1)):
        face([g[0], g[a_], g[b_]], "violet"); face([g[5], g[b_], g[a_]], "violet")
elif kind == "ring":
    tube_arc(0.45, lambda t: 0.028, 0.0, 2 * math.pi - 0.001, "dark", segA=96, segr=12)
    tube_arc(0.485, lambda t: 0.012, 0.0, 2 * math.pi - 0.001, "violet", segA=96, segr=10)   # the eclipse's violet rim, just outside the dark ring and overlapping it
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces)
me = bpy.data.meshes.new("kaelith_" + kind); bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = kind != "tiara"   # the tiara's band and spikes stay crisp
ob = bpy.data.objects.new("kaelith_" + kind, me); bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("kaelith_" + kind); mat.use_nodes = True
bsdf = mat.node_tree.nodes["Principled BSDF"]; ti = mat.node_tree.nodes.new("ShaderNodeTexImage")
ti.image = bpy.data.images.load(tex); mat.node_tree.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_image_format="AUTO")
print("[props] %s %d tris -> %s" % (kind, len(me.polygons), out))
