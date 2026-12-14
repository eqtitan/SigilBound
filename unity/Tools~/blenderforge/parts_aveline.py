"""Aveline v3 parts in code (regen worker A, 2026-12-13), fitted on her rigged T-pose body for accessory_attach (":fitted"):
  wings  four fae wings (two upper, two lower) cut from her generated wing sheet along their traced outlines, double-sided
         (a mirrored back face: her shader culls back faces), roots on her upper back, spreading out, back and up/down
         as on her card; subdivided so gear-system's wing chains can bend them.
  hoop   her weaving hoop as on her card: a horizontal honey-wood ring wrapped in pale-green thread, round her hips,
         clear of the hanging arms (radius 0.58 m at 0.82 m: the hanging hands stay inside it).
    blender -b --python parts_aveline.py -- HERO_T_POSE.glb PARTS_DIR OUT_DIR    (PARTS_DIR = parts_aveline_tex.py output)
Writes OUT_DIR/aveline_wings.glb and OUT_DIR/aveline_hoop.glb (+ _glow.png beside it), each with the parts atlas embedded.
"""
import bpy, bmesh, sys, json, math
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index("--") + 1:]; hero, pdir, out = a[0], a[1], a[2]
J = json.load(open(pdir + "/parts.json")); IW, IH = J["size"]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=hero)
body = max((x for x in bpy.data.objects if x.type == "MESH"), key=lambda x: len(x.data.vertices))
dg = bpy.context.evaluated_depsgraph_get(); bm_e = body.evaluated_get(dg); me_e = bm_e.to_mesh()
P = [bm_e.matrix_world @ v.co for v in me_e.vertices]
def back_y(z, xw=0.06):   # the back surface (+y is back in Blender) at height z near the spine
    c = [p.y for p in P if abs(p.z - z) < 0.02 and abs(p.x) < xw]
    return max(c) if c else 0.1
print(f"[parts] back y at 1.32: {back_y(1.32):.3f}, at 1.22: {back_y(1.22):.3f}")
img = bpy.data.images.load(pdir + "/parts.png"); mat = bpy.data.materials.new("aveline_parts"); mat.use_nodes = True
tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
bsdf = mat.node_tree.nodes["Principled BSDF"]; mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.6

def new_obj(name, bm):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat); return o

def wing(bm, uvl, w, side, root, A, B, length):
    """w: traced outline (atlas px). The wing's own axis (root -> tip) maps to A, its width to B, scaled to length."""
    r = Vector(w["root"]); t = Vector(w["tip"]); ax = (t - r).normalized(); px = Vector((-ax.y, ax.x)); L = (t - r).length
    def to3(p):
        d = Vector(p) - r; s, q = d.dot(ax) / L, d.dot(px) / L
        if side < 0: q = -q
        return root + A * (s * length) + B * (q * length)
    pts = w["poly"]; vs = [bm.verts.new(to3(p)) for p in pts]
    f = bm.faces.new(vs); res = bmesh.ops.triangulate(bm, faces=[f], quad_method="BEAUTY", ngon_method="BEAUTY")["faces"]
    sub = bmesh.ops.subdivide_edges(bm, edges=list({e for g in res for e in g.edges}), cuts=1, use_grid_fill=True)
    faces = {g for g in res if g.is_valid} | {g for g in sub["geom"] if isinstance(g, bmesh.types.BMFace)}
    faces = [g for g in faces if g.is_valid]
    # UVs: invert to3 per corner (the atlas is the generated sheet itself)
    inv = lambda co: (lambda d: (lambda s, q: r + ax * (s * L) + px * ((q if side > 0 else -q) * L))(d.dot(A) / length, d.dot(B) / length))(co - root)
    for g in faces:
        for lp in g.loops:
            p = inv(lp.vert.co); lp[uvl].uv = (p.x / IW, 1 - p.y / IH)
    # the back face: a copy with flipped winding, 1 mm behind, same UVs
    n = A.cross(B).normalized(); m = {}
    for g in faces:
        nv = []
        for lp in g.loops:
            v = lp.vert
            if v not in m: m[v] = bm.verts.new(v.co - n * 0.001)
            nv.append((m[v], lp[uvl].uv.copy()))
        nf = bm.faces.new([x[0] for x in reversed(nv)])
        for lp, (_, uv) in zip(nf.loops, reversed(nv)): lp[uvl].uv = uv
    return len(faces)

WING_SCALE = 1.15   # reviewer 2026-12-13: the card's wings are larger
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); cnt = 0
for side in (1, -1):
    for (wi, z, ang, back, length) in ((0, 1.33, 55, 0.30, 0.80), (1, 1.24, -22, 0.40, 0.58)):
        A = Vector((side * math.cos(math.radians(ang)), back, math.sin(math.radians(ang)))).normalized()
        B = Vector((0, 1, 0)).cross(A).normalized()                       # in the wing plane, perpendicular to its axis
        if B.z < 0: B = -B
        B = B * side                                                       # width toward the same edge on both sides
        root = Vector((side * 0.045, back_y(z) + 0.012, z))
        cnt += wing(bm, uvl, J["wings"][wi], side, root, A, B, length * WING_SCALE)
bm.normal_update(); o = new_obj("aveline_wings", bm); print(f"[parts] wings: {len(o.data.polygons)} faces")
# hoop
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); R, r, NS, NR, zc = 0.58, 0.022, 64, 8, 0.82
X0, X1 = J["hoop_strip"]; rows = []
for i in range(NS + 1):
    th = 2 * math.pi * i / NS; c = Vector((math.cos(th) * R, math.sin(th) * R, zc)); rd = Vector((math.cos(th), math.sin(th), 0))
    rows.append([bm.verts.new(c + rd * (r * math.cos(2 * math.pi * j / NR)) + Vector((0, 0, r * math.sin(2 * math.pi * j / NR)))) for j in range(NR + 1)])
for i in range(NS):
    for j in range(NR):
        f = bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]))
        for lp, (ii, jj) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
            lp[uvl].uv = ((X0 + (X1 - X0) * jj / NR) / IW, 1 - (ii * 4 % (NS + 1)) / NS * 0.98 if False else 1 - ((ii / NS * 4) % 1.0001) * 0.98)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
# loose threads: thin three-sided tubes on the bright strip of the atlas
S0, S1 = J["thread_strip"]; THR_R, THR_SEG = 0.0035, 8
def thread(p0, p1, sag):
    d = (p1 - p0); n1 = d.cross(Vector((0, 0, 1))); n1 = (n1 if n1.length > 1e-6 else d.cross(Vector((1, 0, 0)))).normalized(); n2 = d.cross(n1).normalized()
    ring = []
    for k in range(THR_SEG + 1):
        t = k / THR_SEG; c = p0.lerp(p1, t) - Vector((0, 0, sag * 4 * t * (1 - t)))
        ring.append([bm.verts.new(c + (n1 * math.cos(2 * math.pi * q / 3) + n2 * math.sin(2 * math.pi * q / 3)) * THR_R) for q in range(3)])
    for k in range(THR_SEG):
        for q in range(3):
            f = bm.faces.new((ring[k][q], ring[k][(q + 1) % 3], ring[k + 1][(q + 1) % 3], ring[k + 1][q]))
            for lp, (kk, qq) in zip(f.loops, ((k, q), (k, q + 1), (k + 1, q + 1), (k + 1, q))): lp[uvl].uv = ((S0 + (S1 - S0) * qq / 3) / IW, 1 - (0.05 + 0.9 * kk / THR_SEG))
hoop_at = lambda deg: Vector((math.cos(math.radians(deg)) * R, math.sin(math.radians(deg)) * R, zc))
for d0, d1 in ((-150, -60), (-120, -30), (-140, -45), (-105, -20)):   # front is -90 (Blender -y); every chord stays >= 0.33 m from the centre
    thread(hoop_at(d0), hoop_at(d1), 0.03)
arm = next(x for x in bpy.data.objects if x.type == "ARMATURE"); strands = []
for side in ("l", "r"):
    hb, fb = arm.pose.bones["hand_" + side], arm.pose.bones["lowerarm_" + side]
    h = arm.matrix_world @ hb.head; tip = h + (h - arm.matrix_world @ fb.head).normalized() * 0.08
    s_ = 1 if h.x > 0 else -1
    for k, deg in enumerate((-50, -10, 25)):                         # to the ring on her own side, front to back
        th = (0 if s_ > 0 else 180) + (deg if s_ > 0 else -deg); end = hoop_at(th)
        start = tip + Vector((0, 0, -0.012 * (k - 1)))
        thread(start, end, 0.0); strands.append({"a": list(start), "b": list(end), "boneA": "hand_" + side, "boneB": "pelvis"})
json.dump(strands, open(f"{out}/aveline_hoop_strands.json", "w"))
import shutil; shutil.copy(pdir + "/parts_glow.png", f"{out}/aveline_hoop_glow.png")
bm.normal_update()
o2 = new_obj("aveline_hoop", bm)
for p in o2.data.polygons: p.use_smooth = True
print(f"[parts] hoop: {len(o2.data.polygons)} faces with {len(strands)} hand threads and 4 chords, radius {R} m at {zc} m")
for ob, fn in ((o, "aveline_wings.glb"), (o2, "aveline_hoop.glb")):
    for x in bpy.context.selected_objects: x.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=f"{out}/{fn}", export_format="GLB", use_selection=True, export_image_format="AUTO")
