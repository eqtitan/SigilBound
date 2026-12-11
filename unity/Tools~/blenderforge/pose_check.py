"""Ten-pose skeleton check for a rigged hero GLB (Tripo Unity-humanoid rig or UBC rig).

blender -b -P pose_check.py -- IN.glb OUT_DIR [--only-score]      (--only-score: no renders)

Steps (all automatic):
 1. Map bone names to roles (Tripo Unity names or UBC names).
 2. Rest checks: every limb/trunk joint inside the body (rays both ways across the limb) and near the centre of
    its cross-section; left/right symmetry of the limb joints; trunk leans.
 3. Ten poses set by world directions in the hero's own body frame (forward/left/up measured from the rig), so
    the poses mean the same on any rig regardless of bone roll.
 4. Per pose: stretched triangles (an edge longer than 1.8x or shorter than 0.45x its rest length), which bones own
    them, and the floor. The PASS figure judges THE BODY ALONE (lead, 2026-12-11): held items, rigid pieces and a hanging
    cape add triangles that do not stretch, which hid bad skin (Ashmira: 10/10 with her cape, 6/10 without). What is
    left out is decided by geometry and weights, never by a part's name, and every piece left out is printed (PART
    lines) with its own stretched count. A piece is a run of triangles joined by shared points. Left out:
      item  a separate piece, not the largest, whose every point rides one bone (99% or more): it cannot stretch
      cape  a separate piece, not the largest, at least 30% on spring chains (sb_*), whose other weight and chain roots
            are on the chest, collarbones or neck
    Everything else is body: sleeves, skirts, tails, hair, and anything joined to the skin. The whole-model figure is
    printed beside it (whole=) and does not decide.
 5. A render per pose (front and side) and report.json.
"""
import bpy, math, sys, json, os
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
ONLY_SCORE = '--only-score' in argv; argv = [a for a in argv if a != '--only-score']
SRC, OUT = argv[0], argv[1]
if len(argv) > 2: sys.exit('pose_check: the third argument (groups to skip) is gone: a named group could hide a fault. See "judges THE BODY ALONE" above.')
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

# --- which triangles are body (see the header): pieces joined by shared points, judged by their weights
CHEST = {'spine_02', 'spine_03', 'neck_01', 'clavicle_l', 'clavicle_r', 'Chest', 'UpperChest', 'Neck', 'Left_Shoulder', 'Right_Shoulder'}
par, idx0, PARTS, TRI_PART = {}, [], [], []
def find(x):
    while par[x] != x: par[x] = par[par[x]]; x = par[x]
    return x
for mi, (co, tris) in enumerate(REST):
    ids = [(round(c.x * 2e4), round(c.y * 2e4), round(c.z * 2e4)) for c in co]; idx0.append(ids)
    for k in ids: par.setdefault(k, k)
    for t in tris:
        a, b, c = (find(ids[i]) for i in t); par[b] = a; par[find(ids[t[2]])] = a
acc = {}
for o, ids, (co, tris) in zip(meshes, idx0, REST):
    gn = {g.index: g.name for g in o.vertex_groups}
    for v, k in zip(o.data.vertices, ids):
        q = acc.setdefault(find(k), {'tris': 0, 'w': {}, 'one': None, 'rigid': True, 'n': 0, 'lo': Vector(co[v.index]), 'hi': Vector(co[v.index])})
        tot = sum(g.weight for g in v.groups) or 1; best = max(v.groups, key=lambda g: g.weight) if len(v.groups) else None; q['n'] += 1
        for a in range(3): q['lo'][a] = min(q['lo'][a], co[v.index][a]); q['hi'][a] = max(q['hi'][a], co[v.index][a])
        if best is None: q['rigid'] = False; continue
        for g in v.groups: q['w'][gn[g.group]] = q['w'].get(gn[g.group], 0) + g.weight / tot
        if best.weight / tot < 0.99 or (q['one'] not in (None, gn[best.group])): q['rigid'] = False
        q['one'] = gn[best.group]
    for t in tris: acc[find(ids[t[0]])]['tris'] += 1
main = max(acc, key=lambda k: acc[k]['tris'])
for k, q in acc.items():
    q['kind'] = 'body'
    if k != main:
        n = sum(q['w'].values()) or 1; chain = {b: w for b, w in q['w'].items() if b.startswith('sb_')}; cw = sum(chain.values())
        roots = set()
        for b in chain:
            e = arm.data.bones.get(b)
            while e is not None and e.name.startswith('sb_'): e = e.parent
            if e is not None: roots.add(e.name)
        other = {b: w for b, w in q['w'].items() if b not in chain}
        if q['rigid']: q['kind'] = 'item'
        elif cw / n >= 0.3 and roots and roots <= CHEST and sum(w for b, w in other.items() if b in CHEST) >= 0.9 * sum(other.values()): q['kind'] = 'cape'
    q['stretched'] = {}
for ids, (co, tris) in zip(idx0, REST): TRI_PART.append([find(ids[t[0]]) for t in tris])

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
    if lying:  # rest the body on the floor: its lowest point to the floor
        dz = FLOOR - min(co[v].z for (co, tris), tp in zip(now, TRI_PART) for t, pk in zip(tris, tp) if acc[pk]['kind'] == 'body' for v in t)
    else:      # ground clamp: the lowest foot vertex on the floor (as the game's ground clamp does)
        fz = [c.z for (co, _), dm in zip(now, dom) for c, o in zip(co, dm) if o in FEET]
        dz = FLOOR - (min(fz) if fz else min(c.z for co, _ in now for c in co))
    now = [([c + Vector((0, 0, dz)) for c in co], tr) for co, tr in now]
    bad = 0; total = 0; owners = {}; wbad = 0; wtotal = 0
    for (rc, tris), (nc, _), dm, tp in zip(REFG, now, dom, TRI_PART):
        for t, pk in zip(tris, tp):
            worst = 1.0
            for i, j in ((0, 1), (1, 2), (2, 0)):
                r = (rc[t[i]] - rc[t[j]]).length
                if r < 1e-5: continue
                k = max((nc[t[i]] - nc[t[j]]).length / r, 1e-4)
                if abs(math.log(k)) > abs(math.log(worst)): worst = k
            ow = dm[t[0]] or '?'
            wtotal += 1
            if worst > 1.8 or worst < 0.45: wbad += 1
            if acc[pk]['kind'] != 'body':
                if worst > 1.8 or worst < 0.45: acc[pk]['stretched'][name] = acc[pk]['stretched'].get(name, 0) + 1
                continue
            total += 1
            if worst > 1.8 or worst < 0.45:
                bad += 1; owners[ow] = owners.get(ow, 0) + 1
    lowest = min(co[v].z for (co, tris), tp in zip(now, TRI_PART) for t, pk in zip(tris, tp) if acc[pk]['kind'] == 'body' for v in t)   # the body: a staff held low is not a sunk hero
    prop_cm = round((min(c.z for co, _ in now for c in co) - FLOOR) * 100, 1)
    floor_cm = round((lowest - FLOOR) * 100, 1)
    share = bad / max(total, 1)
    report['poses'][name] = {'stretched_tri_share_pct': round(share * 100, 3), 'stretched_owners': sorted(owners.items(), key=lambda x: -x[1])[:5],
                             'stretched_tris': bad, 'body_tris': total, 'whole_model_share_pct': round(wbad / max(wtotal, 1) * 100, 3), 'lowest_vs_floor_cm': floor_cm, 'lowest_any_part_cm': prop_cm,
                             'pass': share < 0.005 and (lying or floor_cm > -3.0)}
    pts = [c for co, _ in now for c in co]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    ctr = (lo + hi) / 2
    cam.data.ortho_scale = max(hi - lo) * 1.1
    ctr = ctr - Vector((0, 0, dz))  # the renders show the unshifted pose, so shift the camera by the same dz
    for view, d in () if ONLY_SCORE else (('front', fwd), ('side', -left)):
        cam.location = ctr + d * 5
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(OUT, f'{name}_{view}.png')
        bpy.ops.render.render(write_still=True)

report['stretch_reference'] = 'idle pose'
report['parts'] = sorted(({'kind': q['kind'], 'tris': q['tris'], 'main_bones': [b for b, _ in sorted(q['w'].items(), key=lambda x: -x[1])[:3]],
                           'centre_m': [round(x, 2) for x in (q['lo'] + q['hi']) / 2], 'size_m': [round(x, 2) for x in q['hi'] - q['lo']],
                           'stretched_by_pose': q['stretched']} for q in acc.values()), key=lambda x: -x['tris'])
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
    print('POSE', n, p['stretched_tri_share_pct'], p['stretched_owners'][:3], f"bad {p['stretched_tris']}/{p['body_tris']} whole={p['whole_model_share_pct']}", 'floor', p['lowest_vs_floor_cm'], 'PASS' if p['pass'] else 'FAIL')
out_parts = [q for q in report['parts'] if q['kind'] != 'body']; nb = sum(1 for q in report['parts'] if q['kind'] == 'body')
print(f"BODY {sum(q['tris'] for q in report['parts'] if q['kind'] == 'body')} triangles in {nb} piece(s) judged; {len(out_parts)} piece(s), {sum(q['tris'] for q in out_parts)} triangles left out:")
for q in out_parts[:12]: print('PART', q['kind'], q['tris'], 'tris on', q['main_bones'], 'centre', q['centre_m'], 'size', q['size_m'], 'stretched', q['stretched_by_pose'] or 'none')
if len(out_parts) > 12: print(f"PART ... and {len(out_parts) - 12} smaller, {sum(q['tris'] for q in out_parts[12:])} triangles (report.json has all)")
whole = sum(1 for p in report['poses'].values() if p['whole_model_share_pct'] < 0.5); print(f'WHOLE {whole}/10 poses under 0.5% with every part counted (for information)')
print('LEANS', leans); print('SYM', sym); print('MISSING', missing)
for r, v in rest.items():
    print('JOINT', r, 'side', v['side']['inside'], v['side']['off_centre'], 'depth', v['depth']['inside'], v['depth']['off_centre'])
