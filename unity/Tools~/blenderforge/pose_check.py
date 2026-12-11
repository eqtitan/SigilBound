"""Ten-pose skeleton check for a rigged hero GLB (Tripo Unity-humanoid rig or UBC rig).

blender -b -P pose_check.py -- IN.glb OUT_DIR

Steps (all automatic):
 1. Map bone names to roles (Tripo Unity names or UBC names).
 2. Rest checks: every limb/trunk joint inside the body (rays both ways across the limb) and near the centre of
    its cross-section; left/right symmetry of the limb joints; trunk leans.
 3. Ten poses set by world directions in the hero's own body frame (forward/left/up measured from the rig), so
    the poses mean the same on any rig regardless of bone roll.
 4. Per pose: stretched triangles (an edge longer than 1.8x or shorter than 0.45x its rest length), which bones own
    them, and the floor.
 5. A render per pose (front and side) and report.json.
"""
import bpy, math, sys, json, os
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = argv[0], argv[1]
SKIP = set(argv[2].split(',')) if len(argv) > 2 and argv[2] else set()  # vertex groups to report separately (e.g. cape)
os.makedirs(OUT, exist_ok=True)

ROLES = {
    'hips': ('Hips', 'pelvis'), 'spine': ('Spine', 'spine_01'), 'chest': ('Chest', 'spine_02'),
    'upperchest': ('UpperChest', 'spine_03'), 'neck': ('Neck', 'neck_01'), 'head': ('Head', 'head'),
    'uparm_l': ('Left_UpperArm', 'upperarm_l'), 'loarm_l': ('Left_LowerArm', 'lowerarm_l'), 'hand_l': ('Left_Hand', 'hand_l'),
    'uparm_r': ('Right_UpperArm', 'upperarm_r'), 'loarm_r': ('Right_LowerArm', 'lowerarm_r'), 'hand_r': ('Right_Hand', 'hand_r'),
    'upleg_l': ('Left_UpperLeg', 'thigh_l'), 'loleg_l': ('Left_LowerLeg', 'calf_l'), 'foot_l': ('Left_Foot', 'foot_l'),
    'upleg_r': ('Right_UpperLeg', 'thigh_r'), 'loleg_r': ('Right_LowerLeg', 'calf_r'), 'foot_r': ('Right_Foot', 'foot_r'),
}

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.find_armature() == arm]
names = {b.name for b in arm.data.bones}
B = {role: (t if t in names else (u if u in names else None)) for role, (t, u) in ROLES.items()}
missing = [r for r, n in B.items() if n is None]
MW = arm.matrix_world.copy()

def jpos(role):
    return arm.matrix_world @ arm.data.bones[B[role]].head_local

up = (jpos('head') - jpos('hips')).normalized()
left = jpos('uparm_l') - jpos('uparm_r')
left = (left - up * left.dot(up)).normalized()
fwd = left.cross(up).normalized()
allz = [(o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices]
height = max(allz) - min(allz)

dg = bpy.context.evaluated_depsgraph_get()
ALLMESH = [o for o in bpy.data.objects if o.type == 'MESH']
def ray(origin, d, maxd):
    best = None
    for o in ALLMESH:
        inv = o.matrix_world.inverted()
        ok, loc, nor, idx = o.ray_cast(inv @ origin, (inv.to_3x3() @ d).normalized(), distance=maxd, depsgraph=dg)
        if ok:
            dist = (o.matrix_world @ loc - origin).length
            best = dist if best is None or dist < best else best
    return best

rest = {}
for role, bn in B.items():
    if bn is None: continue
    p = jpos(role); b = arm.data.bones[bn]
    axis = ((arm.matrix_world @ b.tail_local) - p).normalized()
    res = {}
    for nm, d in (('side', left), ('depth', fwd)):
        d = d - axis * d.dot(axis)
        if d.length < 1e-3: d = (up - axis * up.dot(axis))
        d = d.normalized()
        a, c = ray(p, d, height), ray(p, -d, height)
        inside = a is not None and c is not None
        res[nm] = {'inside': inside, 'off_centre': round(abs(a - c) / (a + c), 2) if inside else None,
                   'gap_cm': [round(a * 100, 1) if a else None, round(c * 100, 1) if c else None]}
    rest[role] = res

def lean(a, b):
    v = jpos(b) - jpos(a)
    return round(math.degrees(math.atan2(v.dot(fwd), v.dot(up))), 1)
leans = {'pelvis': lean('hips', 'spine'), 'spine': lean('spine', 'chest'), 'chest': lean('chest', 'upperchest'), 'upperchest': lean('upperchest', 'neck'), 'neck': lean('neck', 'head')}
sym = {}
for a, b in (('uparm_l', 'uparm_r'), ('loarm_l', 'loarm_r'), ('upleg_l', 'upleg_r'), ('loleg_l', 'loleg_r'), ('foot_l', 'foot_r')):
    pa, pr = jpos(a), jpos(b)
    mir = pr - 2 * left * (pr - jpos('hips')).dot(left)
    sym[a[:-2]] = round((pa - mir).length * 100, 1)

def geom(evaluated):
    out = []
    dgr = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        src = o.evaluated_get(dgr) if evaluated else o
        m = src.to_mesh()
        mw = o.matrix_world
        co = [mw @ v.co for v in m.vertices]
        m.calc_loop_triangles()
        out.append((co, [tuple(t.vertices) for t in m.loop_triangles]))
        src.to_mesh_clear()
    return out
REST = geom(False)
FLOOR = min(min(c.z for c in co) for co, _ in REST)
dom = []
for o in meshes:
    gn = {g.index: g.name for g in o.vertex_groups}
    dom.append([gn.get(max(v.groups, key=lambda g: g.weight).group) if len(v.groups) else None for v in o.data.vertices])

def D(f=0, l=0, u=0):
    return (fwd * f + left * l + up * u).normalized()
POSES = {
    'tpose':    {'uparm_l': D(l=1), 'loarm_l': D(l=1), 'uparm_r': D(l=-1), 'loarm_r': D(l=-1)},
    'idle':     {'uparm_l': D(l=.3, u=-1), 'loarm_l': D(f=.15, l=.25, u=-1), 'uparm_r': D(l=-.3, u=-1), 'loarm_r': D(f=.15, l=-.25, u=-1)},
    'walk':     {'upleg_l': D(f=.45, u=-1), 'loleg_l': D(f=.15, u=-1), 'upleg_r': D(f=-.35, u=-1), 'loleg_r': D(f=-.6, u=-1),
                 'uparm_l': D(f=-.4, l=.2, u=-1), 'uparm_r': D(f=.4, l=-.2, u=-1)},
    'run':      {'upleg_l': D(f=.9, u=-1), 'loleg_l': D(f=-.3, u=-1), 'upleg_r': D(f=-.5, u=-1), 'loleg_r': D(f=-1.2, u=-.6),
                 'uparm_l': D(f=-.7, l=.2, u=-1), 'loarm_l': D(f=.6, u=-.3), 'uparm_r': D(f=.7, l=-.2, u=-1), 'loarm_r': D(f=1, u=.3)},
    'overhead': {'uparm_r': D(l=-.3, u=1), 'loarm_r': D(f=-.3, l=-.1, u=1), 'uparm_l': D(f=.3, l=.4, u=-1)},
    'thrust':   {'uparm_r': D(f=1, l=-.2), 'loarm_r': D(f=1), 'uparm_l': D(f=-.2, l=.4, u=-1), 'upleg_l': D(f=.5, u=-1), 'loleg_l': D(u=-1)},
    'cast':     {'uparm_l': D(f=1, l=.25, u=.2), 'loarm_l': D(f=1, u=.3), 'uparm_r': D(f=1, l=-.25, u=.2), 'loarm_r': D(f=1, u=.3)},
    'crouch':   {'upleg_l': D(f=.8, l=.15, u=-.6), 'loleg_l': D(f=-.25, u=-1), 'upleg_r': D(f=.8, l=-.15, u=-.6), 'loleg_r': D(f=-.25, u=-1),
                 'uparm_l': D(f=.5, l=.3, u=-1), 'uparm_r': D(f=.5, l=-.3, u=-1)},
    'kneel':    {'upleg_l': D(f=1, u=-.1), 'loleg_l': D(u=-1), 'upleg_r': D(f=-.15, u=-1), 'loleg_r': D(f=-1, u=-.1),
                 'uparm_l': D(l=.3, u=-1), 'uparm_r': D(f=.3, l=-.3, u=-1)},
    'lying':    {'_root': 'back', 'uparm_l': D(l=1, u=-.3), 'uparm_r': D(l=-1, u=-.3)},
}
ORDER = ['uparm_l', 'loarm_l', 'uparm_r', 'loarm_r', 'upleg_l', 'loleg_l', 'upleg_r', 'loleg_r']

def reset():
    for pb in arm.pose.bones: pb.matrix_basis = Matrix()
    arm.matrix_world = MW.copy()
    bpy.context.view_layer.update()

def aim(role, target):
    pb = arm.pose.bones[B[role]]
    cur = arm.matrix_world @ pb.matrix
    y = (cur.to_3x3() @ Vector((0, 1, 0))).normalized()
    q = y.rotation_difference(target)
    loc = cur.to_translation()
    new = Matrix.Translation(loc) @ q.to_matrix().to_4x4() @ Matrix.Translation(-loc) @ cur
    pb.matrix = arm.matrix_world.inverted() @ new
    bpy.context.view_layer.update()

# Stretch reference: the relaxed idle pose (arms down), the shape closest to how the hero was generated. A T-pose
# rest is itself a stretched shape for an A-pose source, so measuring against the rest would blame every pose.
reset()
for role in ORDER:
    if role in POSES['idle'] and B[role]: aim(role, POSES['idle'][role])
REFG = geom(True)
reset()

sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.light = 'FLAT'
sc.render.resolution_x = 420; sc.render.resolution_y = 560
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'

report = {'source': SRC, 'missing_roles': missing, 'height_m': round(height, 3), 'rest_joints': rest,
          'trunk_lean_deg': leans, 'symmetry_cm': sym, 'poses': {}}
for name, spec in POSES.items():
    reset()
    lying = spec.get('_root') == 'back'
    Rl = Matrix.Rotation(math.radians(-90), 4, left)
    if lying:
        piv = jpos('hips')
        arm.matrix_world = Matrix.Translation(piv) @ Rl @ Matrix.Translation(-piv) @ MW
        bpy.context.view_layer.update()
    for role in ORDER:
        if role in spec and B[role]:
            t = spec[role]
            aim(role, (Rl.to_3x3() @ t) if lying else t)
    now = geom(True)
    FEET = {B['foot_l'], B['foot_r'], 'ball_l', 'ball_r', 'ball_leaf_l', 'ball_leaf_r', 'Left_Toes', 'Right_Toes', 'Left_ToesEnd', 'Right_ToesEnd'}
    if lying:  # rest the body on the floor: lowest vertex to the floor
        dz = FLOOR - min(c.z for co, _ in now for c in co)
    else:      # ground clamp: the lowest foot vertex on the floor (as the game's ground clamp does)
        fz = [c.z for (co, _), dm in zip(now, dom) for c, o in zip(co, dm) if o in FEET]
        dz = FLOOR - (min(fz) if fz else min(c.z for co, _ in now for c in co))
    now = [([c + Vector((0, 0, dz)) for c in co], tr) for co, tr in now]
    bad = 0; total = 0; owners = {}; skipped = 0
    for (rc, tris), (nc, _), dm in zip(REFG, now, dom):
        for t in tris:
            worst = 1.0
            for i, j in ((0, 1), (1, 2), (2, 0)):
                r = (rc[t[i]] - rc[t[j]]).length
                if r < 1e-5: continue
                k = max((nc[t[i]] - nc[t[j]]).length / r, 1e-4)
                if abs(math.log(k)) > abs(math.log(worst)): worst = k
            ow = dm[t[0]] or '?'
            if ow in SKIP:
                if worst > 1.8 or worst < 0.45: skipped += 1
                continue
            total += 1
            if worst > 1.8 or worst < 0.45:
                bad += 1; owners[ow] = owners.get(ow, 0) + 1
    lowest = min(c.z for co, _ in now for c in co)
    floor_cm = round((lowest - FLOOR) * 100, 1)
    share = bad / max(total, 1)
    report['poses'][name] = {'stretched_tri_share_pct': round(share * 100, 3), 'stretched_owners': sorted(owners.items(), key=lambda x: -x[1])[:5],
                             'skipped_group_stretched': skipped, 'lowest_vs_floor_cm': floor_cm,
                             'pass': share < 0.005 and (lying or floor_cm > -3.0)}
    pts = [c for co, _ in now for c in co]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    ctr = (lo + hi) / 2
    cam.data.ortho_scale = max(hi - lo) * 1.1
    ctr = ctr - Vector((0, 0, dz))  # the renders show the unshifted pose, so shift the camera by the same dz
    for view, d in (('front', fwd), ('side', -left)):
        cam.location = ctr + d * 5
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(OUT, f'{name}_{view}.png')
        bpy.ops.render.render(write_still=True)

report['stretch_reference'] = 'idle pose'
# Alignment gates (before any pose can count): trunk leans match the clip library (ubc_anims.glb, measured the same
# way) within 10 degrees, every trunk and limb joint sits inside the body both ways, no UBC role missing.
LIB = {'pelvis': 14.2, 'spine': 3.6, 'chest': -1.0, 'upperchest': -15.2, 'neck': 14.6}
lean_off = {k: round(leans[k] - LIB[k], 1) for k in LIB}
outside = [r for r, v in rest.items() if r not in ('hand_l', 'hand_r') and not (v['side']['inside'] or v['depth']['inside'])]
align_ok = all(abs(x) <= 10 for x in lean_off.values()) and not outside and not missing
report['alignment'] = {'lean_off_library_deg': lean_off, 'joints_outside_body': outside, 'pass': align_ok}
passed = sum(1 for p in report['poses'].values() if p['pass'])
report['summary'] = f'alignment {"PASS" if align_ok else "FAIL"}; {passed}/10 poses pass'
print('ALIGN', report['alignment'])
json.dump(report, open(os.path.join(OUT, 'report.json'), 'w'), indent=1)
print('SUMMARY', report['summary'])
for n, p in report['poses'].items():
    print('POSE', n, p['stretched_tri_share_pct'], p['stretched_owners'][:3], 'skip', p['skipped_group_stretched'], 'floor', p['lowest_vs_floor_cm'], 'PASS' if p['pass'] else 'FAIL')
print('LEANS', leans); print('SYM', sym); print('MISSING', missing)
for r, v in rest.items():
    print('JOINT', r, 'side', v['side']['inside'], v['side']['off_centre'], 'depth', v['depth']['inside'], v['depth']['off_centre'])
