"""Tripo rigged GLB (Unity humanoid spec) -> Sigilbound UBC 65-joint hero GLB, aligned to the clip library.

blender -b -P tripo_to_ubc.py -- TRIPO_RIGGED.glb OUT.glb REFERENCE(ubc_anims.glb or a shipped hero) [HEIGHT_M=1.8]

Steps:
 1. Face -Y (the library's forward) and scale to HEIGHT_M, feet on z=0.
 2. Weight repair: a vertex whose strongest bone segment is far away (cape or hair given to a finger or arm) is
    re-weighted by inverse distance to the two nearest trunk/limb bone segments.
 3. Merge Tripo-only bones into their UBC owners (eyes -> Head, Neck_Twist_A -> neck_01).
 4. Pose arms to the T-pose (along +-X) and legs straight down, bake the mesh in that pose, make it the rest pose.
 5. Rename to UBC names, add `root` above `pelvis`, and give every bone the reference skeleton's rest ROTATION
    (heads and lengths stay the hero's own), so RigExtras' re-expression D is identity and shared clips play as
    authored (L180, L065 pelvis tilt).
 6. Export with a single root node `Armature`.
"""
import bpy, sys, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, DST, REF = argv[0], argv[1], argv[2]
HEIGHT = float(argv[3]) if len(argv) > 3 else 1.8

MAP = {'Hips': 'pelvis', 'Spine': 'spine_01', 'Chest': 'spine_02', 'UpperChest': 'spine_03', 'Neck': 'neck_01', 'Head': 'Head'}
for S, s in (('Left', 'l'), ('Right', 'r')):
    MAP.update({f'{S}_Shoulder': f'clavicle_{s}', f'{S}_UpperArm': f'upperarm_{s}', f'{S}_LowerArm': f'lowerarm_{s}',
                f'{S}_Hand': f'hand_{s}', f'{S}_UpperLeg': f'thigh_{s}', f'{S}_LowerLeg': f'calf_{s}', f'{S}_Foot': f'foot_{s}',
                f'{S}_Toes': f'ball_{s}', f'{S}_ToesEnd': f'ball_leaf_{s}'})
    for f in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
        for t, n in (('Proximal', '01'), ('Intermediate', '02'), ('Distal', '03')):
            MAP[f'{S}_{f}{t}'] = f'{f.lower()}_{n}_{s}'
        MAP[f'{S}_{f}DistalEnd'] = f'{f.lower()}_04_leaf_{s}'
MERGE = {'Left_Eye': 'Head', 'Right_Eye': 'Head', 'Neck_Twist_A': 'Neck'}

bpy.ops.wm.read_factory_settings(use_empty=True)
# --- reference rest rotations ---
bpy.ops.import_scene.gltf(filepath=REF)
ref = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
REFROT = {b.name: (ref.matrix_world.to_3x3() @ b.matrix_local.to_3x3()).normalized() for b in ref.data.bones}
REFPAR = {b.name: (b.parent.name if b.parent else None) for b in ref.data.bones}
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.import_scene.gltf(filepath=SRC)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
ctx = bpy.context

def apply_xf(objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    ctx.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# 1. face -Y and scale: parent everything under an empty, rotate/scale it, apply.
def wpos(n): return arm.matrix_world @ arm.data.bones[n].head_local
upv = (wpos('Head') - wpos('Hips')).normalized()
lft = wpos('Left_UpperArm') - wpos('Right_UpperArm'); lft = (lft - upv * lft.dot(upv)).normalized()
fwd = lft.cross(upv).normalized()
# rotation taking (lft, fwd, up) -> (+X, -Y, +Z)
Msrc = Matrix((lft, fwd, upv)).transposed()
Mdst = Matrix(((1, 0, 0), (0, -1, 0), (0, 0, 1))).transposed()
R = (Mdst @ Msrc.inverted()).to_4x4()
zs = [(o.matrix_world @ v.co) for o in meshes for v in o.data.vertices]
for o in [arm] + meshes:
    o.matrix_world = R @ o.matrix_world
ctx.view_layer.update()
zs = [(o.matrix_world @ v.co) for o in meshes for v in o.data.vertices]
h = max(p.z for p in zs) - min(p.z for p in zs); k = HEIGHT / h
cx = sum(p.x for p in zs) / len(zs); cy = sum(p.y for p in zs) / len(zs); z0 = min(p.z for p in zs)
T = Matrix.Diagonal((k, k, k, 1)) @ Matrix.Translation((-cx, -cy, -z0))
for o in [arm] + meshes:
    o.matrix_world = T @ o.matrix_world
ctx.view_layer.update()
apply_xf([arm] + meshes)
for o in meshes:
    for m in o.modifiers:
        if m.type == 'ARMATURE': m.object = arm

# 2. weight repair (distance to the owning bone segment)
def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length
SEG = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.data.bones}
BODY = [n for n in SEG if not any(x in n for x in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky', 'Eye', 'ToesEnd'))]
LIMIT = {}
for n in SEG:
    small = any(x in n for x in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky', 'Eye', 'Toes', 'Hand'))
    LIMIT[n] = (0.06 if small else 0.16) * HEIGHT
fixed = 0
for o in meshes:
    gi = {g.name: g for g in o.vertex_groups}
    idx = {g.index: g.name for g in o.vertex_groups}
    for v in o.data.vertices:
        if not v.groups: continue
        top = max(v.groups, key=lambda g: g.weight)
        bn = idx.get(top.group)
        if bn not in SEG: continue
        if seg_dist(v.co, *SEG[bn]) <= LIMIT[bn]: continue
        ds = sorted((seg_dist(v.co, *SEG[n]), n) for n in BODY)[:2]
        w = [1 / max(d, 1e-4) ** 2 for d, _ in ds]; s = sum(w)
        for g in list(v.groups): o.vertex_groups[idx[g.group]].remove([v.index])
        for (d, n), wi in zip(ds, w):
            if n not in gi: gi[n] = o.vertex_groups.new(name=n)
            gi[n].add([v.index], wi / s, 'REPLACE')
        fixed += 1
print('WEIGHT_FIXED', fixed)

# 3. merge Tripo-only bones' weights
for o in meshes:
    for src, dst in MERGE.items():
        g = o.vertex_groups.get(src)
        if not g: continue
        dg = o.vertex_groups.get(dst) or o.vertex_groups.new(name=dst)
        for v in o.data.vertices:
            for gg in v.groups:
                if gg.group == g.index and gg.weight > 0:
                    dg.add([v.index], gg.weight, 'ADD')
        o.vertex_groups.remove(g)

# 4. pose to T and bake as rest
ctx.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
def aim(n, target):
    pb = arm.pose.bones[n]
    cur = arm.matrix_world @ pb.matrix
    y = (cur.to_3x3() @ Vector((0, 1, 0))).normalized()
    q = y.rotation_difference(target)
    loc = cur.to_translation()
    pb.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(loc) @ q.to_matrix().to_4x4() @ Matrix.Translation(-loc) @ cur)
    ctx.view_layer.update()
for S, sx in (('Left', 1), ('Right', -1)):
    for n in (f'{S}_UpperArm', f'{S}_LowerArm', f'{S}_Hand'):
        aim(n, Vector((sx, 0, 0)))
    for n in (f'{S}_UpperLeg', f'{S}_LowerLeg'):
        aim(n, Vector((0, 0, -1)))
bpy.ops.object.mode_set(mode='OBJECT')
for o in meshes:
    ctx.view_layer.objects.active = o
    for m in list(o.modifiers):
        if m.type == 'ARMATURE':
            bpy.ops.object.modifier_apply(modifier=m.name)
ctx.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')

# 5. drop merged bones, rename, add root, copy reference rest rotations
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
for n in MERGE:
    if n in eb: eb.remove(eb[n])
for b in eb:
    if b.name in MAP: b.name = MAP[b.name]
root = eb.new('root'); root.head = (0, 0, 0); root.tail = (0, 0.1, 0)
eb['pelvis'].parent = root
for b in eb:
    if b.name in REFROT and b.name != 'root':
        L = b.length; Rm = REFROT[b.name]
        b.tail = b.head + (Rm @ Vector((0, 1, 0))) * L
        b.align_roll(Rm @ Vector((0, 0, 1)))
bpy.ops.object.mode_set(mode='OBJECT')
for o in meshes:
    for g in o.vertex_groups:
        if g.name in MAP: g.name = MAP[g.name]
    m = o.modifiers.new('Armature', 'ARMATURE'); m.object = arm
    o.parent = arm
arm.name = 'Armature'; arm.data.name = 'Armature'
names = [b.name for b in arm.data.bones]
missing = [n for n in REFROT if n not in names]
extra = [n for n in names if n not in REFROT]
print('UBC_MISSING', missing); print('UBC_EXTRA', extra); print('BONES', len(names))
bpy.ops.export_scene.gltf(filepath=DST, export_format='GLB', export_yup=True, export_skins=True, export_animations=False)
print('WROTE', DST)
