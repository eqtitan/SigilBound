"""Ambrose's two hanging parts, made ready for accessory_attach.py (regen worker A, 2026-12-18). Free (no generation):

    bpyenv python parts_ambrose.py -- KEYS_RAW.glb HOOK_RAW.glb OUT_DIR

1. OUT_DIR/ambrose_keys.glb: the TRELLIS key ring scaled to KEYS_H metres tall, loose chips dropped, decimated, with its OWN
   armature (bone keys_root from the top of the ring straight down, every vertex 100% on it), as `hip_l:hang` wants: the
   ring hangs from its top on the short Chain-kind spring chain accessory_attach adds at the left hip.
2. OUT_DIR/ambrose_hook.glb: the TRELLIS cargo hook (generated without a chain) scaled to HOOK_H, with LINKS procedural
   interlocking oval iron links above its eye (UVs from the hook's own iron texels), a plain mesh with its long axis up, for
   `hand_r:swing --along`: the top link sits in the fist, the links and the hook hang below it on Chain-kind spring bones.
   Each link is its own piece, sized so accessory_attach's crumb filter (pieces under 2% of the largest) keeps it.
Prints the --size / --grip / --swing values to pass to accessory_attach."""
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
KEYS, HOOK, OUT = argv[0], argv[1], argv[2]
KEYS_H, HOOK_H = 0.52, 0.30          # metres: ring + keys; hook eye to the bottom of its curve (concept B: a big ring, a cargo hook)
LINKS, PITCH = 4, 0.032              # chain above the hook: 4 links of 3.2 cm (13 cm), short as the owner asked
MAXV_HOOK, MAX_TRIS_KEYS = 1400, 2600


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=path)
    ms = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for e in [x for x in bpy.data.objects if x != o]: bpy.data.objects.remove(e, do_unlink=True)
    return o


def islands(bm):
    bm.verts.ensure_lookup_table(); seen = set(); out = []
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; seen.add(v.index); cur = []
        while st:
            u = st.pop(); cur.append(u)
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen: seen.add(w.index); st.append(w)
        out.append(cur)
    return sorted(out, key=len, reverse=True)


def clean_scale(o, height, max_tris):
    """weld, drop chips (pieces under 2% of the largest that sit more than 1 cm off it), stand on z, scale to height"""
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    isl = islands(bm); big = isl[0]
    from mathutils.kdtree import KDTree
    kd = KDTree(len(big))
    for i, v in enumerate(big): kd.insert(v.co, i)
    kd.balance()
    kill = []
    for c in isl[1:]:
        if len(c) < 0.02 * len(big) and min(kd.find(v.co)[2] for v in c) > 0.01: kill += c
    bmesh.ops.delete(bm, geom=kill, context="VERTS"); bm.to_mesh(o.data); bm.free()
    print(f"[parts] {o.name}: {len(isl)} pieces, dropped {len(kill)} chip vertices")
    P = [v.co for v in o.data.vertices]; lo = Vector([min(p[i] for p in P) for i in range(3)]); hi = Vector([max(p[i] for p in P) for i in range(3)])
    k = height / (hi.z - lo.z); c = (lo + hi) / 2
    o.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation(Vector((-c.x, -c.y, -lo.z))))
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if tris > max_tris:
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        m = o.modifiers.new("dec", "DECIMATE"); m.ratio = max_tris / tris; bpy.ops.object.modifier_apply(modifier=m.name)
    o.data.update()
    return k


# ---- 1. keys on their own armature
o = load(KEYS); o.name = "ambrose_keys"
clean_scale(o, KEYS_H, MAX_TRIS_KEYS)
top = max(v.co.z for v in o.data.vertices)
arm = bpy.data.objects.new("keys_rig", bpy.data.armatures.new("keys_rig")); bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; arm.select_set(True); bpy.ops.object.mode_set(mode="EDIT")
b = arm.data.edit_bones.new("keys_root"); b.head = Vector((0, 0, top - 0.01)); b.tail = Vector((0, 0, top - 0.01 - KEYS_H * 0.8))
bpy.ops.object.mode_set(mode="OBJECT")
g = o.vertex_groups.new(name="keys_root"); g.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
o.parent = arm; md = o.modifiers.new("Armature", "ARMATURE"); md.object = arm
for x in bpy.context.selected_objects: x.select_set(False)
o.select_set(True); arm.select_set(True)
bpy.ops.export_scene.gltf(filepath=f"{OUT}/ambrose_keys.glb", export_format="GLB", use_selection=True, export_skins=True,
                          export_animations=False, export_image_format="JPEG", export_jpeg_quality=92)
print(f"[parts] keys: {sum(len(p.vertices) - 2 for p in o.data.polygons)} tris, {KEYS_H} m, root bone at z {top - 0.01:.3f}")

# ---- 2. hook with a short chain above its eye
o = load(HOOK); o.name = "ambrose_hook"
clean_scale(o, HOOK_H, 10 ** 9)
n = len(o.data.vertices)
if n > MAXV_HOOK:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    m = o.modifiers.new("dec", "DECIMATE"); m.ratio = MAXV_HOOK / n; bpy.ops.object.modifier_apply(modifier=m.name)
top = max(v.co.z for v in o.data.vertices)
# eye ring centre: the hook's top 6 cm
eye = [v.co for v in o.data.vertices if v.co.z > top - 0.06]
ex = sum(p.x for p in eye) / len(eye); ey = sum(p.y for p in eye) / len(eye)
uvl = o.data.uv_layers.active
near = {v.index for v in o.data.vertices if v.co.z > top - 0.03}
pool = [uvl.data[li].uv.copy() for p in o.data.polygons for li in p.loop_indices if o.data.loops[li].vertex_index in near]
RMAJ, RMIN, ST = PITCH * 0.30, PITCH * 0.14, 1.8   # 1.8: each link 1.45 pitches long, so neighbours interlock
bm = bmesh.new(); bm.from_mesh(o.data); uvb = bm.loops.layers.uv.active
start = Vector((ex, ey, top - 0.012))   # the lowest link threads through the eye
for j in range(LINKS):
    c = start + Vector((0, 0, (j + 0.5) * PITCH)); rot = Matrix.Rotation(math.pi / 2 * ((j + 1) % 2), 3, "Z")
    vs = []
    for i in range(12):
        t = 2 * math.pi * i / 12
        for kq in range(6):
            bq = 2 * math.pi * kq / 6; r = RMAJ + RMIN * math.cos(bq)
            vs.append(bm.verts.new(c + rot @ Vector((r * math.cos(t), RMIN * math.sin(bq), r * math.sin(t) * ST))))
    for i in range(12):
        for kq in range(6):
            f = bm.faces.new((vs[i * 6 + kq], vs[((i + 1) % 12) * 6 + kq], vs[((i + 1) % 12) * 6 + (kq + 1) % 6], vs[i * 6 + (kq + 1) % 6]))
            for t_, l in enumerate(f.loops): l[uvb].uv = pool[(i * 6 + kq + t_) % len(pool)]
bm.normal_update(); bm.to_mesh(o.data); bm.free()
H = max(v.co.z for v in o.data.vertices)
for x in bpy.context.selected_objects: x.select_set(False)
o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.gltf(filepath=f"{OUT}/ambrose_hook.glb", export_format="GLB", use_selection=True, export_image_format="JPEG", export_jpeg_quality=92)
# accessory_attach (k = 1 when --size = H): the top link stays in the fist, the rest swings
TOPZ = start.z + (LINKS - 0.6) * PITCH; TIP = HOOK_H * 0.45
print(f"[parts] hook: {sum(len(p.vertices) - 2 for p in o.data.polygons)} tris, {H:.3f} m with {LINKS} links")
print(f"[parts] accessory_attach: --size ambrose_hook={H:.3f} --grip ambrose_hook={(H - 0.012) / H:.3f} --along ambrose_hook "
      f"--swing ambrose_hook={TOPZ:.3f},{TIP:.3f},3")
