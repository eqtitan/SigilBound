"""Build the Hell's Puzzle accessory procedurally (TRELLIS fused the plates into one shell with ~20 irregular cells,
so the 12 plates, frame, lid and rods are modelled here and textured from the concept, hp_tex.py).

    python3 hp_tex.py ../../models/accessories/hells_puzzle/bone_source.png /tmp/hp_albedo.jpg /tmp/hp_glow.png
    bpyenv/bin/python hp_build.py -- ../../models/accessories/hells_puzzle /tmp/hp_albedo.jpg /tmp/hp_glow.png

Writes OUT_DIR/SB_Acc_hells_puzzle.glb: one skinned mesh, one material (albedo + emissive), bones
hp_root (the bail, where a socket or chain tip holds it) > hp_body > hp_plate_00..11 > hp_lid, hp_glow (emissive
multiplier as its scale), and the clip HellsPuzzle_Unfold (1.5 s, hp_anim.py). Blender frame: the box hangs from
hp_root along -Z, the eye faces -Y (a hero's front) and up."""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix, Quaternion
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hp_anim as AN
import hp_tex as TX

a = sys.argv[sys.argv.index("--") + 1:]; OUT, ALB, GLOW = a[:3]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
RC = 0.105                # circumradius: 21 cm across (owner decision 2026-11-29: 15 cm was ~10 px in battle)
S = RC / 0.06             # every detail below was tuned at RC 0.06
BEVEL, FRAME, DEPTH, GAP, PROUD = 0.0022 * S, 0.0068 * S, 0.008 * S, 0.0008 * S, 0.0014 * S

# --- dodecahedron, a face on top, a vertex of the top face toward +Y (the bail) ---
phi = (1 + 5 ** 0.5) / 2
V = [Vector((x, y, z)) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
for s1 in (-1, 1):
    for s2 in (-1, 1):
        V += [Vector((0, s1 / phi, s2 * phi)), Vector((s1 / phi, s2 * phi, 0)), Vector((s2 * phi, 0, s1 / phi))]
bm = bmesh.new()
for v in V: bm.verts.new(v)
bmesh.ops.convex_hull(bm, input=bm.verts)
bmesh.ops.dissolve_limit(bm, angle_limit=0.01, verts=bm.verts, edges=bm.edges)
bm.faces.ensure_lookup_table(); assert len(bm.faces) == 12, len(bm.faces)
n0 = bm.faces[0].normal.copy()
R1 = n0.rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4()
bm.transform(R1); bm.normal_update()
top = max(bm.faces, key=lambda f: f.normal.z)
tv = max(top.verts, key=lambda v: v.co.y); ang = math.atan2(tv.co.x, tv.co.y)
bm.transform(Matrix.Rotation(ang, 4, "Z"))
bm.verts.ensure_lookup_table(); k = RC / bm.verts[0].co.length; bm.transform(Matrix.Scale(k, 4)); bm.normal_update()
bm.faces.ensure_lookup_table()
top = max(bm.faces, key=lambda f: f.normal.z); BAIL = max(top.verts, key=lambda v: v.co.y).co.copy()
# hanging: the bail vertex straight above the centre; UP_BOX is the hanging "up" in the box frame
UP_BOX = BAIL.normalized()
HANG = UP_BOX.rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4()

# face order: 0 top, 1-5 upper ring (1 = front-top = facing -Y after hanging... in box frame the face opposite the bail), 6-10 lower, 11 bottom
F = [(f.calc_center_median().copy(), f.normal.copy(), [v.co.copy() for v in f.verts]) for f in bm.faces]
def az(n): return (math.atan2(n.x, -n.y)) % (2 * math.pi)
topi = max(range(12), key=lambda i: F[i][1].z); boti = min(range(12), key=lambda i: F[i][1].z)
upper = sorted([i for i in range(12) if 0 < F[i][1].z < 0.9], key=lambda i: az(F[i][1]))
lower = sorted([i for i in range(12) if -0.9 < F[i][1].z < 0], key=lambda i: az(F[i][1]))
ORDER = [topi] + upper + lower + [boti]
FACES = [F[i] for i in ORDER]

# --- UV helpers (atlas pixels, y down) ---
def px_uv(x, y): return (x / 1024.0, 1.0 - y / 1024.0)
def basis(n):
    up = UP_BOX - n * UP_BOX.dot(n)
    if up.length < 1e-4: up = Vector((0, 1, 0)) - n * n.y
    up.normalize(); right = up.cross(n).normalized()
    return right, up
def strip_uv(face, region, scale=4000.0):
    scale = scale / S
    x0, y0, x1, y1 = TX.LAYOUT[region]; n = face.normal if face.normal.length > 0 else Vector((0, 0, 1))
    r, u = basis(n.normalized()); c = face.calc_center_median()
    for l in face.loops:
        d = l.vert.co - c
        x = (x0 + x1) / 2 + max(-0.45, min(0.45, d.dot(r) * scale / (x1 - x0))) * (x1 - x0)
        y = (y0 + y1) / 2 - max(-0.45, min(0.45, d.dot(u) * scale / (y1 - y0))) * (y1 - y0)
        l[uvl].uv = px_uv(x, y)

def finish(bm2, name, groups_of):
    me = bpy.data.meshes.new(name); bm2.to_mesh(me); ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    return ob

parts = []   # (object, bone name)
# --- body: bevelled frame, inset pockets (seam walls + glowing core floor) ---
body = bm.copy(); uvl = body.loops.layers.uv.new("UVMap")
orig = list(body.faces)
bev = bmesh.ops.bevel(body, geom=list(body.edges), offset=BEVEL, segments=2, affect="EDGES", profile=0.5)
for f in bev["faces"]: strip_uv(f, "iron_hi")
bevset = set(bev["faces"]); orig = [f for f in body.faces if f not in bevset]; assert len(orig) == 12, len(orig)
ins = bmesh.ops.inset_individual(body, faces=orig, thickness=FRAME, depth=0.0)
for f in ins["faces"]: strip_uv(f, "iron")
ext = bmesh.ops.extrude_discrete_faces(body, faces=orig)
POCKET = {}
for f in ext["faces"]:
    n = f.normal.copy(); bmesh.ops.translate(body, vec=-n * DEPTH, verts=list(f.verts))
    strip_uv(f, "core")
    c = f.calc_center_median()
    POCKET[min(range(12), key=lambda i: (FACES[i][0] - c - n * DEPTH).length)] = [v.co.copy() for v in f.verts]
    for e in f.edges:
        for g in e.link_faces:
            if g is not f: strip_uv(g, "seam")
body.normal_update()
# bail ring
tor = bmesh.new(); tu = tor.loops.layers.uv.new("UVMap")
SEG, SID, RMAJ, RMIN = 14, 6, 0.0068 * S, 0.0021 * S
vs = [[tor.verts.new(Vector(((RMAJ + RMIN * math.cos(b)) * math.cos(a_), 0, (RMAJ + RMIN * math.cos(b)) * math.sin(a_) )) + Vector((0, RMIN * math.sin(b), 0)))
       for b in [2 * math.pi * j / SID for j in range(SID)]] for a_ in [2 * math.pi * i / SEG for i in range(SEG)]]
for i in range(SEG):
    for j in range(SID):
        f = tor.faces.new([vs[i][j], vs[(i + 1) % SEG][j], vs[(i + 1) % SEG][(j + 1) % SID], vs[i][(j + 1) % SID]])
x0, y0, x1, y1 = TX.LAYOUT["chain"]
for f in tor.faces:
    for l in f.loops:
        p = l.vert.co; l[tu].uv = px_uv(x0 + 10 + (math.atan2(p.z, p.x) % (2 * math.pi)) / (2 * math.pi) * (x1 - x0 - 20), y0 + 10 + (0.5 + 0.5 * math.atan2(p.y, (p.x ** 2 + p.z ** 2) ** 0.5 - RMAJ) / math.pi) * (y1 - y0 - 20))
# ring plane contains the hanging axis; place it so its bottom sits on the vertex
Rring = Vector((0, 0, 1)).rotation_difference(UP_BOX).to_matrix().to_4x4()
tor.transform(Matrix.Translation(BAIL + UP_BOX * (RMAJ + 0.0005)) @ Rring)
ROOT = BAIL + UP_BOX * (2 * RMAJ + RMIN)   # top of the ring: where a chain or socket holds it
me_t = bpy.data.meshes.new("bail"); tor.to_mesh(me_t)
body_ob = finish(body, "hp_body_mesh", None); parts.append((body_ob, "hp_body"))
bail_ob = bpy.data.objects.new("hp_bail", me_t); bpy.context.collection.objects.link(bail_ob); parts.append((bail_ob, "hp_body"))

# --- plates, rods ---
PLATE_INFO = []
for i, (c, n, _) in enumerate(FACES):
    pv = POCKET[i]; pc = sum(pv, Vector()) / len(pv)
    s = 1 - GAP / (pv[0] - pc).length
    bot = [pc + (p - pc) * s for p in pv]
    p2 = bmesh.new(); uv2 = p2.loops.layers.uv.new("UVMap")
    B = [p2.verts.new(p) for p in bot]; T = [p2.verts.new(p + n * (DEPTH + PROUD)) for p in bot]
    fb = p2.faces.new(list(reversed(B))); ft = p2.faces.new(T)
    sides = [p2.faces.new([B[j], B[(j + 1) % 5], T[(j + 1) % 5], T[j]]) for j in range(5)]
    p2.normal_update()
    bv = bmesh.ops.bevel(p2, geom=[e for e in p2.edges if all(v in T for v in e.verts)], offset=0.0012 * S, segments=2, affect="EDGES", profile=0.6)
    p2.faces.ensure_lookup_table()
    topf = max(p2.faces, key=lambda f: f.calc_center_median().dot(n) * 10 + (1 if abs(f.normal.dot(n)) > 0.999 else 0))
    rgt, up = basis(n); cx0, cy0, cx1, cy1 = TX.CELL(i); tc = topf.calc_center_median()
    rad = max((v.co - tc).length for v in topf.verts)
    for f in p2.faces:
        if f is topf:
            for l in f.loops:
                d = l.vert.co - tc
                l[uv2].uv = px_uv(cx0 + 128 + d.dot(rgt) / rad * 112, cy0 + 128 - d.dot(up) / rad * 112)
    uvl = uv2
    for f in p2.faces:
        if f is not topf: strip_uv(f, "plate_side")
    # rod: hexagonal pin from the plate bottom into the core (hidden while shut, seen when the plate slides out)
    rgt2, up2 = rgt, up; RR, RL = 0.0022 * S, 0.040 * S
    ring_a = [p2.verts.new(pc + (rgt2 * math.cos(t) + up2 * math.sin(t)) * RR) for t in [2 * math.pi * j / 6 for j in range(6)]]
    ring_b = [p2.verts.new(v.co - n * RL) for v in ring_a]
    for j in range(6):
        f = p2.faces.new([ring_a[j], ring_b[j], ring_b[(j + 1) % 6], ring_a[(j + 1) % 6]]); strip_uv(f, "rod", 2000)
    p2.normal_update()
    ob = finish(p2, f"hp_plate_{i:02d}_mesh", None); parts.append((ob, f"hp_plate_{i:02d}"))
    PLATE_INFO.append((pc, n, rgt, up, tc, rad))

# --- eye lid on the top plate: an almond dome over the keyhole, hinged on its far (bail-side) edge ---
pc, n, rgt, up, tc, rad = PLATE_INFO[0]
W, H, DOME = 92 / 112 * rad * 1.12, 44 / 112 * rad * 1.25, 0.0035 * S
lid = bmesh.new(); lu = lid.loops.layers.uv.new("UVMap"); NX, NY = 12, 8
CUT = -0.25   # the lid covers the almond down to 25% below its middle: a sliver of iris shows (half-lidded)
grid = []
for iy in range(NY + 1):
    row = []
    yy = CUT + (1 - CUT) * iy / NY
    for ix in range(NX + 1):
        xx = -1 + 2 * ix / NX
        half = (1 - min(1, abs(yy)) ** 2) ** 0.5
        x = xx * half * W; y = yy * H
        z = 0.0008 * S + DOME * max(0.0, 1 - (x / W) ** 2 - (y / H) ** 2) ** 0.5
        p = tc + rgt * x + up * y + n * z
        row.append(lid.verts.new(p))
    grid.append(row)
x0, y0, x1, y1 = TX.LAYOUT["lid"]
for iy in range(NY):
    for ix in range(NX):
        f = lid.faces.new([grid[iy][ix], grid[iy][ix + 1], grid[iy + 1][ix + 1], grid[iy + 1][ix]])
        for l, (jx, jy) in zip(f.loops, [(ix, iy), (ix + 1, iy), (ix + 1, iy + 1), (ix, iy + 1)]):
            l[lu].uv = px_uv(x0 + 4 + jx / NX * (x1 - x0 - 8), y1 - 4 - jy / NY * (y1 - y0 - 18))
lid.normal_update()
fx = [f for f in lid.faces]
if sum(f.normal.dot(n) for f in fx) < 0: bmesh.ops.reverse_faces(lid, faces=fx)
sol = bmesh.ops.solidify(lid, geom=list(lid.faces), thickness=0.0012 * S) if hasattr(bmesh.ops, "solidify") else None
HINGE = tc + up * H + n * 0.0012 * S
lid_ob = finish(lid, "hp_lid_mesh", None); parts.append((lid_ob, "hp_lid"))

# --- armature ---
arm_d = bpy.data.armatures.new("hp_rig"); arm = bpy.data.objects.new("SB_Acc_hells_puzzle_rig", arm_d); bpy.context.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT"); eb = arm_d.edit_bones
def mk(name, head, ydir, xdir, parent=None, L=None, deform=True):
    L = (L or 0.012) * S
    b = eb.new(name); b.head = head; b.tail = head + ydir.normalized() * L
    zdir = xdir.normalized().cross(ydir.normalized()); b.align_roll(zdir)
    if parent: b.parent = eb[parent]
    b.use_deform = deform; return b
L0 = 0.012 * S
mk("hp_root", ROOT, UP_BOX, UP_BOX.orthogonal())
mk("hp_body", Vector(), UP_BOX, UP_BOX.orthogonal(), "hp_root")
mk("hp_glow", ROOT, UP_BOX, UP_BOX.orthogonal(), "hp_root", L=0.006, deform=False)
for i, (pc, n, rgt, up, tc, rad) in enumerate(PLATE_INFO):
    mk(f"hp_plate_{i:02d}", pc, n, rgt, "hp_body")   # local X = the plate's horizontal axis: tilt lifts its top edge away
pc, n, rgt, up, tc, rad = PLATE_INFO[0]
mk("hp_lid", HINGE, n, rgt, "hp_plate_00", L=0.008)
bpy.ops.object.mode_set(mode="OBJECT")

# --- join, weights, hanging transform ---
for ob, bn in parts:
    vg = ob.vertex_groups.new(name=bn); vg.add(list(range(len(ob.data.vertices))), 1.0, "REPLACE")
bpy.ops.object.select_all(action="DESELECT")
for ob, _ in parts: ob.select_set(True)
bpy.context.view_layer.objects.active = body_ob; bpy.ops.object.join(); mesh = body_ob; mesh.name = "SB_Acc_hells_puzzle"
M = Matrix.Translation(-(HANG @ ROOT)) @ HANG
mesh.data.transform(M)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
for b in arm_d.edit_bones: b.transform(M)
bpy.ops.object.mode_set(mode="OBJECT")
mesh.parent = arm; md = mesh.modifiers.new("Armature", "ARMATURE"); md.object = arm
bm3 = bmesh.new(); bm3.from_mesh(mesh.data); bmesh.ops.remove_doubles(bm3, verts=bm3.verts, dist=1e-6); bm3.normal_update(); bm3.to_mesh(mesh.data); bm3.free()
mesh.data.shade_flat() if hasattr(mesh.data, "shade_flat") else None
tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)

# --- material ---
mat = bpy.data.materials.new("M_Acc_HellsPuzzle"); mat.use_nodes = True; nt = mat.node_tree; bs = nt.nodes["Principled BSDF"]
ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load(os.path.abspath(ALB)); nt.links.new(ta.outputs[0], bs.inputs["Base Color"])
tg = nt.nodes.new("ShaderNodeTexImage"); tg.image = bpy.data.images.load(os.path.abspath(GLOW)); nt.links.new(tg.outputs[0], bs.inputs["Emission Color"])
bs.inputs["Emission Strength"].default_value = 1.0; bs.inputs["Roughness"].default_value = 0.6
mesh.data.materials.clear(); mesh.data.materials.append(mat)

# --- clip: sampled every frame from hp_anim (no curve surprises) ---
sc = bpy.context.scene; sc.render.fps = AN.FPS; sc.frame_start = 0; sc.frame_end = int(AN.LENGTH * AN.FPS)
act = bpy.data.actions.new("HellsPuzzle_Unfold"); ad = arm.animation_data_create(); ad.action = act
for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"
for fr in range(sc.frame_end + 1):
    t = fr / AN.FPS
    for i in range(12):
        d, tilt = AN.plate(i, t); pb = arm.pose.bones[f"hp_plate_{i:02d}"]
        pb.location = (0, d * S, 0); pb.rotation_quaternion = Quaternion((1, 0, 0), math.radians(-tilt))
        pb.keyframe_insert("location", frame=fr); pb.keyframe_insert("rotation_quaternion", frame=fr)
    pb = arm.pose.bones["hp_lid"]; pb.rotation_quaternion = Quaternion((1, 0, 0), math.radians(-AN.lid(t))); pb.keyframe_insert("rotation_quaternion", frame=fr)
    pb = arm.pose.bones["hp_body"]; pb.rotation_quaternion = Quaternion((0, 1, 0), math.radians(AN.shiver(t))); pb.keyframe_insert("rotation_quaternion", frame=fr)
    g = AN.glow(t); pb = arm.pose.bones["hp_glow"]; pb.scale = (g, g, g); pb.keyframe_insert("scale", frame=fr)
for fc in (act.fcurves if hasattr(act, "fcurves") else []):
    for kp in fc.keyframe_points: kp.interpolation = "LINEAR"
sc.frame_set(0)
out = os.path.join(OUT, "SB_Acc_hells_puzzle.glb")
bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True); mesh.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_skins=True, export_animations=True,
                          export_frame_range=True, export_force_sampling=True, export_yup=True, export_materials="EXPORT", export_image_format="AUTO")
print(f"[hp] {tris} tris, {len(arm_d.bones)} bones, plates order {ORDER}, {os.path.getsize(out)//1024} KB -> {out}")
