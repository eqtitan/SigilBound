"""Hero action sets by rarity (owner rule 2026-12-05; standard docs/sigilbound/standards/ACTION_SETS.md): each hero's own
clips, hand-authored like make_clips.py and added to ubc_anims.glb as Sig_<hero>_<move>. The game picks them through
Core/Kit/HeroActions.cs (attack, skill, victory, flourish, form showpieces) and Core/Kit/HeroUlts.cs (ultimates).

Poses are built in WORLD space (front = -Y, up = +Z, the hero's right = -X) by aiming bones along directions and turning
them about their heads, as make_clips.py does. 30 fps. Timing rules (Core/Kit/Impact.cs, ANIMATION_STANDARD.md 1):
  - a melee strike's contact (the weapon hand's full reach after its fastest frame) lands 0.12-0.40 s in, then >= 0.20 s
    of follow-through; Impact.ClipImpact holds the measured value (node ../models/clip_contacts.mjs ubc_anims.glb CLIP);
  - an ultimate's impact lands 0.30-0.80 s in (HeroUlts.Impact), then >= 0.20 s of recovery;
  - a cast or support releases about 0.35 s in (the game shows the effect 0.35 s after the cast starts);
  - multi-hit skills put their later blows about 0.3 s apart (Impact.MultiHitGap 0.26 s plus the holds);
  - gowned heroes (Seraphine, Kaelith) keep their knees and feet inside the gown: narrow steps, no kneels or lunges;
  - the contact blow is the fastest hand motion in the clip, so the measured contact is the blow (AnimStandardTests).
Loops (idles) end on their first pose. Hands holding a weapon or focus are curled into a grip (grip()).

    blender --background --python make_hero_clips.py -- ubc_anims.glb hero_clips.glb
    node ../models/merge_clips.mjs ubc_anims.glb hero_clips.glb ubc_anims.glb
The Blender file holds only the hero clips; the merge copies them into the clip file and leaves every other clip
byte-exact (a Blender round trip of the shared clips moved Ult_Whirlwind's measured contact by 2 frames).
"""
import bpy, sys, math, re
from mathutils import Matrix, Vector, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
PREFIX = "Sig_"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = 30
bpy.ops.import_scene.gltf(filepath=SRC)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for o in [o for o in bpy.data.objects if o.type == "MESH"]: bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    # Blender 4.2's importer names actions "<clip>_Armature" (L106); the game finds clips by their plain names.
    a.name = re.sub(r"_Armature$", "", re.sub(r"\.\d{3}$", "", a.name.split("|")[-1]))
for a in [a for a in bpy.data.actions if a.name.startswith(PREFIX) or a.name == "A_TPose"]: bpy.data.actions.remove(a)
existing = list(bpy.data.actions)
arm.animation_data_create(); arm.animation_data.action = None
mw = arm.matrix_world
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
V = lambda x, y, z: Vector((x, y, z)).normalized()
upd = lambda: bpy.context.view_layer.update()
NEW = []

# ------------------------------------------------------------------ pose helpers (as make_clips.py)
_level = {"l": 0.0, "r": 0.0}   # where each foot's floor is in this pose, above (+) or below the clip skeleton's (kneel_r drop/lift)
_levels = {}                    # key frame -> its levels, read by _plant
def reset():
    for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"; pb.matrix_basis = Matrix()
    if "_feet" in globals(): _feet.clear()
    _level.update(l=0.0, r=0.0)
    upd()

def head(bone): return mw @ arm.pose.bones[bone].head
# A limb's direction is joint to joint (the next joint's head), so aims never depend on how an importer lays bone tails.
_NEXT = {"upperarm_l": "lowerarm_l", "lowerarm_l": "hand_l", "upperarm_r": "lowerarm_r", "lowerarm_r": "hand_r",
         "thigh_l": "calf_l", "calf_l": "foot_l", "thigh_r": "calf_r", "calf_r": "foot_r", "foot_l": "ball_l", "foot_r": "ball_r",
         "hand_l": "middle_01_l", "hand_r": "middle_01_r", "pelvis": "spine_01", "spine_01": "spine_02", "spine_02": "spine_03",
         "spine_03": "neck_01", "neck_01": "Head", "clavicle_l": "upperarm_l", "clavicle_r": "upperarm_r"}
for _s in "lr":
    for _f in ("index", "middle", "ring", "pinky", "thumb"):
        _NEXT[f"{_f}_01_{_s}"] = f"{_f}_02_{_s}"; _NEXT[f"{_f}_02_{_s}"] = f"{_f}_03_{_s}"; _NEXT[f"{_f}_03_{_s}"] = f"{_f}_04_leaf_{_s}"
def tail(bone):
    n = _NEXT.get(bone)
    return head(n) if n in arm.pose.bones else mw @ arm.pose.bones[bone].tail

def turn(bone, q):
    pb = arm.pose.bones.get(bone)
    if pb is None: return
    w = mw @ pb.matrix; h = w.translation.copy()
    pb.matrix = mw.inverted() @ (Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ w); upd()

def rot(bone, axis, deg): turn(bone, Quaternion(axis, math.radians(deg)))

def aim(bone, d):
    cur = (tail(bone) - head(bone)).normalized()
    turn(bone, cur.rotation_difference(d.normalized()))

def blade(side): return (head("index_01_" + side) - head("pinky_01_" + side)).normalized()

def point_weapon(side, d): turn("hand_" + side, blade(side).rotation_difference(d.normalized()))

def move(bone, delta):
    pb = arm.pose.bones[bone]; w = mw @ pb.matrix; w.translation += delta
    pb.matrix = mw.inverted() @ w; upd()

# q and -q are the same pose, but interpolating between opposite signs runs the turn the long way round: every spin whipped
# backwards for a few frames (gear-physics: Stormbearer's cape ballooned; spin_check.mjs). Each key keeps the sign of the
# one before it, so a turn goes on the way it started as long as its keys are under 180 degrees apart.
_last = {}
def key(frame):
    _levels[frame] = dict(_level)
    for pb in arm.pose.bones:
        q = pb.rotation_quaternion.copy()
        if pb.name in _last and q.dot(_last[pb.name]) < 0: q.negate(); pb.rotation_quaternion = q
        _last[pb.name] = q
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=pb.name)
        if pb.name == "pelvis": pb.keyframe_insert("location", frame=frame, group=pb.name)

def new_action(name):
    _last.clear(); _levels.clear()
    act = bpy.data.actions.new(name); arm.animation_data.action = act; NEW.append(name); return act

def finish(plant=True):
    if plant: _plant()
    arm.animation_data.action = None; reset()

# The keys stand on the floor, but between two keys the hips and the legs blend apart and a foot dips through it (Ashmira's
# Ripen 16 cm, Zephyrine's ThousandWinds 20 cm; L340). Every frame whose ankle or toes are below their standing height gets
# that leg bent up to the floor, the knee kept in its own plane and the foot's direction kept.
LEG = ("thigh_", "calf_", "foot_")
def _plant(tol=0.004):
    act = arm.animation_data.action; sc = bpy.context.scene
    f0, f1 = (int(round(v)) for v in act.frame_range); poses, worst = {}, 0.0
    keys = sorted(_levels)
    def level(f, s):
        a = max(k for k in keys if k <= f); b = min(k for k in keys if k >= f)
        return _levels[a][s] + (_levels[b][s] - _levels[a][s]) * ((f - a) / (b - a) if b > a else 0)
    for f in range(f0, f1 + 1):
        sc.frame_set(f); upd()
        for s in "lr":
            hip, knee, ank, ball = (head(b + s) for b in ("thigh_", "calf_", "foot_", "ball_"))
            sink = max(FOOT0[s].z - ank.z, BALL0[s] - ball.z) + level(f, s)
            if sink > tol:
                worst = max(worst, sink); fd = ball - ank; tgt = ank + Vector((0, 0, sink)); L1, L2 = LEN[s]
                d = tgt - hip; dist = min(d.length, (L1 + L2) * 0.999); dn = d.normalized()
                up = (knee - hip) - dn * (knee - hip).dot(dn); up.normalize()
                c = max(-1, min(1, (L1 * L1 + dist * dist - L2 * L2) / (2 * L1 * dist)))
                aim("thigh_" + s, (dn * c + up * math.sqrt(1 - c * c)) * L1); aim("calf_" + s, hip + dn * dist - head("calf_" + s)); aim("foot_" + s, fd)
            for b in LEG: poses[f, b + s] = arm.pose.bones[b + s].rotation_quaternion.copy()
    if worst <= 0.01: return
    for s in "lr":
        for b in LEG:
            pb = arm.pose.bones[b + s]; last = None
            for f in range(f0, f1 + 1):
                q = poses[f, b + s]
                if last is not None and q.dot(last) < 0: q.negate()
                last = q; pb.rotation_quaternion = q; pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
    print(f"hero-clips planted {act.name}: {worst * 100:.1f} cm")

# ------------------------------------------------------------------ body helpers
def twist(deg):      # turn the chest about the vertical, spread over the spine (+ = chest turns to the hero's left)
    rot("spine_01", Z, deg * 0.4); rot("spine_02", Z, deg * 0.35); rot("spine_03", Z, deg * 0.25)

def lean(deg):       # bow forward (+) or arch back (-), spread over the spine
    rot("spine_01", X, deg * 0.45); rot("spine_02", X, deg * 0.35); rot("spine_03", X, deg * 0.2)

def tilt(deg):       # side bend (+ = toward the hero's left)
    rot("spine_01", Y, -deg * 0.5); rot("spine_02", Y, -deg * 0.5)

def nod(deg, yaw=0.0, roll=0.0):   # head: down (+), turn left (+), tilt
    rot("neck_01", X, deg * 0.4); rot("Head", X, deg * 0.6)
    if yaw: rot("neck_01", Z, yaw * 0.4); rot("Head", Z, yaw * 0.6)
    if roll: rot("Head", Y, -roll)

# ---- planted feet: a two-bone leg solver. A stance names where each foot stands on the floor; the pelvis moves, then
# each thigh and calf are aimed so the ankle lands on its mark with the knee bending forward (and a little out), and the
# foot is laid flat (or rolled onto its toes). Moving the hips again re-solves the legs, so feet never slide or sink.
reset()
FOOT0 = {s: head("foot_" + s).copy() for s in "lr"}
BALL0 = {s: head("ball_" + s).z for s in "lr"}
FOOTDIR0 = {s: (tail("foot_" + s) - head("foot_" + s)).normalized() for s in "lr"}
LEN = {s: ((head("calf_" + s) - head("thigh_" + s)).length, (head("foot_" + s) - head("calf_" + s)).length) for s in "lr"}
REST_KNEE_Y = head("calf_l").y
GROUND_KNEE = 0.09
_feet = {}   # side -> (target ankle position, toe raise); cleared by reset()

def _solve(side):
    tgt, toes = _feet[side]
    hip = head("thigh_" + side); L1, L2 = LEN[side]
    d = tgt - hip; dist = min(d.length, (L1 + L2) * 0.999); dn = d.normalized()
    sx = 1 if side == "l" else -1
    fwd = Vector((sx * 0.18, -1, 0))                                    # knees bend forward and slightly out
    n = dn.cross(fwd).normalized(); up = n.cross(dn).normalized()        # in-plane direction toward the knee side
    if up.dot(fwd) < 0: up = -up
    a = math.acos(max(-1, min(1, (L1 * L1 + dist * dist - L2 * L2) / (2 * L1 * dist))))
    knee = hip + (dn * math.cos(a) + up * math.sin(a)) * L1
    aim("thigh_" + side, knee - hip); aim("calf_" + side, (hip + dn * dist) - head("calf_" + side))
    fd = FOOTDIR0[side].copy()
    if toes > 0: fd = (fd + Vector((0, 0, -toes * 6))).normalized()      # heel up, onto the toes
    aim("foot_" + side, fd)

def _resolve():
    for s in list(_feet): _solve(s)

def feet(l=(0, 0), r=(0, 0), toes=0.0):
    """Plant the feet: l and r are (x, y) offsets from the rest stance in metres (front = -y, the hero's left = +x)."""
    for s, (x, y) in (("l", l), ("r", r)):
        _feet[s] = (FOOT0[s] + Vector((x, y, toes)), toes)
    _resolve()

def hips(x=0.0, y=0.0, z=0.0):
    move("pelvis", Vector((x, y, z))); _resolve()

def legs(fwd_l=0.0, back_r=0.0, drop=0.0, ahead=0.0, wide=0.05, bend=0.0):
    """A step stance: left foot forward by fwd_l x 0.55 m, right foot back by back_r x 0.55 m (negative: mirrored), the
    feet wider by `wide`, the pelvis lowered by `drop` (+ bend) and carried forward by `ahead`."""
    move("pelvis", Vector((0, -ahead, -drop - bend * 0.3)))
    feet(l=(wide * 0.8, -fwd_l * 0.55), r=(-wide * 0.8, back_r * 0.55))

def narrow(drop=0.0, sway=0.0, toes=0.0):
    """Gown-safe legs: feet under the hips, knees soft, a hip sway (x) and a rise onto the toes (toes > 0)."""
    move("pelvis", Vector((sway, 0, -drop * 0.5 + toes)))
    feet(l=(0.0, -0.02), r=(0.0, 0.02), toes=toes)

def crouch(depth=0.18, fwd=0.0, wide=0.08):
    move("pelvis", Vector((0, -fwd, -depth)))
    feet(l=(wide, -0.06 - fwd * 0.5), r=(-wide, -0.02 - fwd * 0.5))

def airborne(z=0.5, ahead=0.0, tuck=0.6):
    _feet.clear()
    aim("thigh_l", V(0.05, -0.8 * tuck, -0.6)); aim("calf_l", V(0, 0.7 * tuck + 0.1, -1))
    aim("thigh_r", V(-0.05, -0.5 * tuck, -0.8)); aim("calf_r", V(0, 0.9 * tuck + 0.1, -1))
    aim("foot_l", V(0, -0.2, -1)); aim("foot_r", V(0, -0.1, -1))
    move("pelvis", Vector((0, -ahead, z)))

def kneel_r(ahead=0.0, out=0.0, drop=0.0, lift=0.0):
    """Right knee down, left foot planted forward (not for gowned heroes). out: the knee set wider to her right (room for a tail).
    drop, lift: for a body whose legs are not the skeleton's lengths (floor_check.mjs on its mesh): the hips lower by drop to
    bring a hanging knee down, the planted foot higher by lift."""
    _feet.clear()
    aim("thigh_r", V(-0.05 - out, 0.12, -1)); aim("calf_r", V(0, 1, -0.04)); aim("foot_r", V(0, 0.9, -0.3))
    kn = head("calf_r"); move("pelvis", Vector((0, REST_KNEE_Y + 0.05 - kn.y - ahead, GROUND_KNEE - kn.z - drop)))
    _level.update(l=lift, r=-drop)
    _feet["l"] = (FOOT0["l"] + Vector((0.08, -0.42 - ahead, lift)), 0.0); _solve("l")

def arm_to(side, upper, lower):
    aim("upperarm_" + side, upper); aim("lowerarm_" + side, lower)

def hang(side, spread=0.15, fwd=0.0):
    sx = 1 if side == "l" else -1
    arm_to(side, V(sx * spread, -fwd, -1), V(sx * spread * 0.6, -0.18 - fwd, -1))

def hip_hand(side):  # fist on the hip, elbow out
    sx = 1 if side == "l" else -1
    arm_to(side, V(sx * 0.9, 0.25, -0.6), V(-sx * 0.55, -0.2, -0.75))

def grip(side, amount=1.0):
    """Curl the four fingers (and the thumb a little) toward the palm: a fist round a weapon or focus. Each joint turns
    about the knuckle line, in the sense that brings the fingertip toward the thumb's base."""
    axis_line = blade(side)
    tb = head("thumb_01_" + side)
    for f in ("index", "middle", "ring", "pinky"):
        for j, deg in (("01", 55), ("02", 70), ("03", 45)):
            b = f"{f}_{j}_{side}"
            if b not in arm.pose.bones: continue
            tip = tail(f"{f}_03_{side}")
            best = None
            for s in (1, -1):
                q = Quaternion(axis_line, math.radians(s * deg * amount))
                h = head(b); t2 = h + q @ (tip - h)
                d = (t2 - tb).length
                if best is None or d < best[0]: best = (d, q)
            turn(b, best[1])
    for j, deg in (("02", 25), ("03", 20)):
        b = f"thumb_{j}_{side}"
        if b in arm.pose.bones:
            tip = tail(f"thumb_03_{side}"); idx = head("index_02_" + side)
            best = None
            for s in (1, -1):
                q = Quaternion(axis_line, math.radians(s * deg * amount)); h = head(b); d = ((h + q @ (tip - h)) - idx).length
                if best is None or d < best[0]: best = (d, q)
            turn(b, best[1])

def open_hand(side, amount=0.22):  # a relaxed, slightly curled open hand (casters' gestures)
    grip(side, amount)

def roll_hand(side, deg):  # turn the hand about the forearm (a twirl of what it holds)
    turn("hand_" + side, Quaternion((tail("lowerarm_" + side) - head("lowerarm_" + side)).normalized(), math.radians(deg)))

def face_shield(d, side="l"):
    """Roll the forearm about its own axis so a shield bound to it faces d (the shield's face is the forearm's rest up,
    world +Z in the T-pose: unrolled, a forearm pointed forward holds it flat like a tray)."""
    pb = arm.pose.bones["lowerarm_" + side]
    n = ((mw @ pb.matrix).to_quaternion() @ (mw @ pb.bone.matrix_local).to_quaternion().inverted()) @ Z
    ax = (tail("lowerarm_" + side) - head("lowerarm_" + side)).normalized()
    a = (n - ax * n.dot(ax)).normalized(); t = (d - ax * d.dot(ax)).normalized()
    ang = a.angle(t) if a.length > 0 and t.length > 0 else 0.0
    turn("lowerarm_" + side, Quaternion(ax, ang if a.cross(t).dot(ax) > 0 else -ang))

def spin_held(side, deg):  # turn the hand about the held prop's own axis (a staff turned in the fingers)
    turn("hand_" + side, Quaternion(blade(side), math.radians(deg)))

# Ilsabet's flail since the pommel re-seat (blenderforge/flail_grip.py --turn --angle 145 --lift 30, L357): the fist holds the
# pommel and the handle leaves the thumb side; the chain hangs from the handle's tip. Measured on her model in the hand's
# own landmarks (x = fingers x blade, f = knuckles out from the wrist, b = index-to-pinky blade): handle = 0.48 x + 0.62 f
# + 0.62 b. flail(d) aims the HANDLE along d; the spring chain and ball trail its tip, so the ball keeps the clearance the
# old chain-from-the-fist aim had (the clips' d were written for the ball, and the handle is the lever that throws it).
def haft_r():
    f = (head("middle_01_r") - head("hand_r")).normalized(); b = blade("r"); b = (b - f * b.dot(f)).normalized()
    return (0.478 * f.cross(b) + 0.619 * f + 0.623 * b).normalized()

def flail(d):
    turn("hand_r", haft_r().rotation_difference(d.normalized()))

def turn_body(deg):  # the whole body about the vertical (spins), after the pose is built
    rot("pelvis", Z, deg)

def finish_pose(weapon_r=True, weapon_l=False, open_r=False, open_l=True):
    if weapon_r: grip("r")
    elif open_r: open_hand("r")
    if weapon_l: grip("l")
    elif open_l: open_hand("l")

# ------------------------------------------------------------------ shared ready stances
def ready_blade(fwd=0.0):
    reset(); legs(0.28, 0.22, 0.06, fwd)
    arm_to("r", V(-0.3, -0.2, -1), V(-0.1, -1, 0.1)); point_weapon("r", V(-0.1, -1, 0.6))
    arm_to("l", V(0.3, -0.2, -1), V(0.1, -1, 0.1))

def idle_caster(sway=0.0):
    reset(); narrow(0.02, sway)
    arm_to("r", V(-0.25, -0.15, -1), V(-0.1, -0.9, -0.35))
    arm_to("l", V(0.2, -0.05, -1), V(0.08, -0.3, -1))
    lean(2)


# ==================================================================== ASHMIRA (Mythical)
# Form 1 Orchard Warden: the pomegranate in her right hand, light and gracious. Form 2 Ember Queen: the seed-blade,
# a low predator stance, every move fast and fiery. Showpieces: the 0.8 s ignition and her own two ultimates.
def ash_warden(sway=0.0):
    idle_caster(sway); finish_pose(weapon_r=True)

def ash_queen(breath=0.0, shift=0.0):
    reset(); legs(0.42, 0.34, 0.13 + breath * 0.01, 0.0, wide=0.12, bend=0.12)
    hips(shift, 0, 0)
    lean(12 + breath); twist(-12)
    arm_to("r", V(-0.45, 0.35, -0.85), V(-0.3, 0.55, -0.75)); point_weapon("r", V(-0.25, 0.85, -0.45))   # blade low, behind
    arm_to("l", V(0.35, -0.75, -0.55), V(0.05, -0.9, 0.35))                                               # left claw forward
    nod(-8 - breath * 0.5, yaw=10)
    finish_pose(weapon_r=True, open_l=False); open_hand("l", 0.45)

# ---- Seed Toss (form 1 cast): a quick overhand flick of a burning seed. Release 10/27 (0.33 s).
new_action("Sig_Ashmira_SeedToss")
ash_warden(); key(0)
reset(); narrow(0.04); hips(0, 0.03, 0); twist(-24); lean(-4)
arm_to("r", V(-0.45, 0.65, 0.2), V(-0.2, 0.3, 1)); arm_to("l", V(0.35, -0.8, -0.35), V(0.1, -1, 0.1)); nod(-4, yaw=-12)
finish_pose(); key(6)
reset(); legs(0.25, 0.12, 0.05, 0.08); twist(20); lean(10)
arm_to("r", V(-0.15, -1, 0.35), V(0.05, -1, 0.15)); arm_to("l", V(0.5, 0.35, -0.75), V(0.3, 0.2, -1)); nod(2, yaw=8)
finish_pose(open_r=False, weapon_r=False); open_hand("r", 0.1); key(10)                    # release: the hand opens
reset(); legs(0.25, 0.12, 0.06, 0.1); twist(26); lean(14)
arm_to("r", V(0.25, -0.8, -0.45), V(0.4, -0.6, -0.65)); arm_to("l", V(0.5, 0.4, -0.7), V(0.3, 0.3, -1))
finish_pose(); key(14)
reset(); narrow(0.03); twist(6); lean(4); arm_to("r", V(-0.25, -0.35, -1), V(-0.1, -0.9, -0.4)); hang("l", 0.2)
finish_pose(); key(21)
ash_warden(); key(27)
finish()

# ---- Pomegranate Grace (form 1 support): cradled at the heart, then raised to the sky on her toes, the free arm open
# low with the palm up, chest arched; the hold keeps rising and sways, the free arm leads the way down. Release 11/36.
new_action("Sig_Ashmira_Grace")
ash_warden(); key(0)
reset(); narrow(0.06); lean(8); nod(14)
arm_to("r", V(-0.35, -0.8, -0.45), V(0.6, -0.6, 0.45)); arm_to("l", V(0.35, -0.8, -0.45), V(-0.6, -0.6, 0.4))
finish_pose(); key(5)
reset(); narrow(0.0, toes=0.03); lean(-4); nod(-2); arm_to("r", V(-0.85, -0.4, 0.0), V(-0.6, -0.7, 0.15)); arm_to("l", V(0.6, -0.4, -0.6), V(0.4, -0.6, -0.2))
finish_pose(); key(8)                                                                                     # out at her side, below her horn
reset(); narrow(0.0, toes=0.06); lean(-8); nod(4)
arm_to("r", V(-0.55, -0.75, 0.2), V(-0.3, -0.9, 0.25)); arm_to("l", V(0.8, -0.3, -0.45), V(0.6, -0.65, 0.1))
finish_pose(); key(11)
reset(); narrow(0.0, sway=0.02, toes=0.08); lean(-10); tilt(5); nod(2, roll=6)
arm_to("r", V(-0.5, -0.78, 0.25), V(-0.25, -0.92, 0.3)); arm_to("l", V(0.75, -0.35, -0.4), V(0.5, -0.75, 0.2))
finish_pose(); key(17)
reset(); narrow(0.0, sway=-0.015, toes=0.07); lean(-8); tilt(-3); nod(4, roll=-4)
arm_to("r", V(-0.58, -0.72, 0.2), V(-0.32, -0.88, 0.22)); arm_to("l", V(0.7, -0.3, -0.6), V(0.4, -0.7, -0.1))
finish_pose(); key(22)
reset(); narrow(0.02, toes=0.02); lean(-3); arm_to("r", V(-0.75, -0.3, 0.1), V(-0.5, -0.6, 0.35)); arm_to("l", V(0.45, -0.15, -0.9), V(0.2, -0.45, -0.85))
finish_pose(); key(28)
ash_warden(); key(36)
finish()

# ---- Ripen (form 1 support ultimate): down to one knee, the pomegranate pressed to the earth, then a surge of life in
# two beats (a half rise, then up onto her toes), the pomegranate arm higher than the open one, the hold breathing,
# the free arm leading the way down. Release 20/42 (0.67 s). The ignition follows it.
ASH_KNEEL = dict(drop=0.12, lift=0.08)   # her body: the knee hung 13 cm up and the planted foot stood 6 cm under the floor
new_action("Sig_Ashmira_Ripen")
ash_warden(); key(0)
reset(); kneel_r(**ASH_KNEEL); lean(26); nod(20)
arm_to("r", V(-0.25, -0.55, -1), V(-0.05, -0.35, -1)); arm_to("l", V(0.3, -0.6, -0.75), V(0, -0.4, -0.9))
finish_pose(); key(7)
reset(); kneel_r(**ASH_KNEEL); lean(30); nod(24); arm_to("r", V(-0.2, -0.6, -1), V(0, -0.3, -1)); arm_to("l", V(0.25, -0.65, -0.7), V(0, -0.35, -0.9))
finish_pose(); key(13)
reset(); crouch(0.2, 0.0, 0.1); lean(8); nod(2); arm_to("r", V(-0.9, -0.35, -0.05), V(-0.75, -0.55, 0.15)); arm_to("l", V(0.6, -0.5, -0.25), V(0.5, -0.6, 0.1))
finish_pose(); key(17)
reset(); narrow(0.0, toes=0.08); lean(-16); nod(-26)
arm_to("r", V(-0.75, -0.55, 0.3), V(-0.5, -0.8, 0.3)); arm_to("l", V(0.8, -0.2, 0.45), V(0.6, -0.15, 0.75))
finish_pose(); key(20)                                                                                   # release
reset(); narrow(0.0, sway=0.02, toes=0.08); lean(-18); tilt(4); nod(-28, roll=5)
arm_to("r", V(-0.72, -0.58, 0.32), V(-0.47, -0.82, 0.32)); arm_to("l", V(0.82, -0.2, 0.4), V(0.62, -0.15, 0.72))
finish_pose(); key(25)
reset(); narrow(0.0, sway=0.0, toes=0.06); lean(-13); nod(-22); arm_to("r", V(-0.78, -0.5, 0.25), V(-0.55, -0.75, 0.25)); arm_to("l", V(0.75, -0.2, 0.3), V(0.55, -0.2, 0.6))
finish_pose(); key(29)
reset(); narrow(0.01, toes=0.03); lean(-8); nod(-12); arm_to("r", V(-0.9, -0.3, -0.05), V(-0.65, -0.6, 0.15)); arm_to("l", V(0.55, -0.25, -0.6), V(0.25, -0.6, -0.4))
finish_pose(); key(33)
reset(); narrow(0.02); lean(-2); arm_to("r", V(-0.5, -0.25, -0.55), V(-0.2, -0.65, 0.35)); arm_to("l", V(0.4, -0.15, -0.9), V(0.15, -0.45, -0.85))
finish_pose(); key(37)
ash_warden(); key(42)
finish()

# ---- The ignition (form change, 0.8 s): from her Ripen finish she folds in round the fire, then bursts it out: the
# blade arm flung out and down to 40 degrees below level first, the other arm two frames behind, chest open, head back;
# she lands in the Ember Queen's stance.
new_action("Sig_Ashmira_Ignite")
reset(); narrow(0.0, toes=0.07); lean(-14); nod(-22); arm_to("r", V(-0.95, -0.2, 0.15), V(-0.85, -0.3, 0.05)); point_weapon("r", V(-0.55, 0.1, -0.8)); arm_to("l", V(0.8, -0.2, 0.45), V(0.6, -0.15, 0.75))
finish_pose(); key(0)
reset(); crouch(0.2, 0.0, 0.1); lean(30); nod(26)
arm_to("r", V(-0.45, -0.8, -0.45), V(0.5, -0.7, -0.3)); point_weapon("r", V(-0.5, 0.2, -0.85)); arm_to("l", V(0.3, -0.85, -0.3), V(-0.85, -0.4, 0.25))
finish_pose(); key(7)
reset(); legs(0.22, 0.2, -0.02, 0.0, wide=0.14); hips(0, 0, 0.04); lean(-22); nod(-28)
arm_to("r", V(-0.75, 0.2, -0.6), V(-0.7, 0.3, -0.65)); point_weapon("r", V(-0.6, 0.45, -0.65)); arm_to("l", V(0.55, -0.45, -0.4), V(0.2, -0.75, 0.1))
finish_pose(); key(12)                                                                                   # the burst
reset(); legs(0.28, 0.24, 0.04, 0.0, wide=0.14); lean(-18); nod(-22)
arm_to("r", V(-0.7, 0.3, -0.65), V(-0.6, 0.45, -0.65)); point_weapon("r", V(-0.5, 0.6, -0.6)); arm_to("l", V(0.75, 0.25, -0.6), V(0.65, 0.35, -0.65))
finish_pose(); key(15)
reset(); legs(0.36, 0.3, 0.1, 0.0, wide=0.13); lean(2); nod(-10); twist(-6)
arm_to("r", V(-0.55, 0.35, -0.75), V(-0.35, 0.55, -0.75)); arm_to("l", V(0.5, -0.45, -0.7), V(0.2, -0.9, 0.0))
finish_pose(); key(19)
ash_queen(); key(24)
finish()

# ---- Ember Queen idle (loop, 2 s): coiled, the blade low behind her, breathing deep and shifting her weight.
new_action("Sig_Ashmira_QueenIdle")
ash_queen(0.0, 0.0); key(0)
ash_queen(3.0, 0.03); key(16)
ash_queen(5.0, 0.0); key(30)
ash_queen(2.5, -0.03); key(45)
ash_queen(0.0, 0.0); key(60)
finish()

# ---- Seed-Blade (form 2 strike): blade up over the right shoulder, a diagonal cut down through the target at full
# reach with a lunge, follow-through low left, a wrist flourish back to the stance. Contact about 9/30.
new_action("Sig_Ashmira_SeedBlade")
ash_queen(); key(0)
reset(); legs(0.3, 0.3, 0.08, -0.05, wide=0.12); twist(-34); lean(-6)
arm_to("r", V(-0.8, 0.3, 0.55), V(-0.55, 0.35, 0.8)); point_weapon("r", V(-0.35, 0.75, 0.55)); arm_to("l", V(0.4, -0.85, -0.2), V(0, -1, 0.2))
nod(-6, yaw=-14); finish_pose(open_l=False); open_hand("l", 0.45); key(5)
reset(); legs(0.7, 0.55, 0.2, 0.3, wide=0.12); twist(26); lean(18)
arm_to("r", V(-0.1, -1, 0.02), V(0.15, -1, -0.05)); point_weapon("r", V(0.55, -0.8, -0.3)); arm_to("l", V(0.5, 0.45, -0.75), V(0.4, 0.3, -1))
nod(-4, yaw=6); finish_pose(open_l=False); open_hand("l", 0.45); key(9)                                 # contact
reset(); legs(0.7, 0.55, 0.22, 0.32, wide=0.12); twist(38); lean(22)
arm_to("r", V(0.45, -0.6, -0.65), V(0.7, -0.2, -0.7)); point_weapon("r", V(0.7, 0.4, -0.6)); arm_to("l", V(0.55, 0.5, -0.65), V(0.4, 0.4, -0.9))
finish_pose(open_l=False); open_hand("l", 0.45); key(13)
reset(); legs(0.5, 0.42, 0.15, 0.15, wide=0.12); twist(10); lean(14)
arm_to("r", V(-0.5, -0.3, -0.8), V(-0.45, -0.6, -0.6)); point_weapon("r", V(-0.5, -0.5, -0.7)); arm_to("l", V(0.4, -0.5, -0.7), V(0.1, -0.9, 0.0))
finish_pose(open_l=False); open_hand("l", 0.45); key(20)
ash_queen(); key(30)
finish()

# ---- Rising Cut (form 2 strike, chain hit 2): blade dropped low behind her left hip, then a rising diagonal cut up
# across the target at full reach with a short step, the blade finishing high on her right, back to the stance.
new_action("Sig_Ashmira_RisingCut")
ash_queen(); key(0)
reset(); legs(0.36, 0.34, 0.18, 0.0, wide=0.12); twist(-30); lean(20)
arm_to("r", V(0.55, -0.3, -0.75), V(0.6, 0.2, -0.75)); point_weapon("r", V(0.3, 0.7, -0.6)); arm_to("l", V(0.4, -0.7, -0.5), V(0.0, -0.95, 0.2))
nod(-4, yaw=-12); finish_pose(open_l=False); open_hand("l", 0.45); key(5)
reset(); legs(0.65, 0.5, 0.14, 0.28, wide=0.12); twist(24); lean(6)
arm_to("r", V(-0.25, -1, 0.25), V(-0.35, -0.9, 0.3)); point_weapon("r", V(-0.6, -0.5, 0.65)); arm_to("l", V(0.5, 0.4, -0.75), V(0.4, 0.3, -0.85))
nod(-6, yaw=8); finish_pose(open_l=False); open_hand("l", 0.45); key(8)                                  # contact
reset(); legs(0.65, 0.5, 0.13, 0.29, wide=0.12); twist(30); lean(1)
arm_to("r", V(-0.85, -0.6, 0.4), V(-0.8, -0.45, 0.5)); point_weapon("r", V(-0.85, -0.15, 0.5)); arm_to("l", V(0.5, 0.4, -0.75), V(0.4, 0.3, -0.85))
finish_pose(open_l=False); open_hand("l", 0.45); key(10)                                                  # the cut passes out to her right, not over her face
reset(); legs(0.65, 0.5, 0.12, 0.3, wide=0.12); twist(34); lean(-4)
arm_to("r", V(-0.6, -0.35, 0.75), V(-0.4, -0.1, 0.9)); point_weapon("r", V(-0.4, 0.3, 0.85)); arm_to("l", V(0.5, 0.4, -0.75), V(0.4, 0.3, -0.85))
finish_pose(open_l=False); open_hand("l", 0.45); key(12)
reset(); legs(0.48, 0.4, 0.14, 0.14, wide=0.12); twist(8); lean(12)
arm_to("r", V(-0.5, 0.0, -0.85), V(-0.3, 0.35, -0.85)); point_weapon("r", V(-0.25, 0.85, -0.45)); arm_to("l", V(0.4, -0.6, -0.65), V(0.05, -0.95, 0.25))
finish_pose(open_l=False); open_hand("l", 0.45); key(19)
ash_queen(); key(28)
finish()

# ---- Orchard Blaze (form 2 area cast, 2 hits): a low sweep left (wave 1 at 11), a full spin, a high sweep back
# (wave 2 at 22), then the blade swung down beside her.
new_action("Sig_Ashmira_Blaze")
ash_queen(); key(0)
reset(); crouch(0.24, 0.05, 0.14); twist(-40); lean(14)
arm_to("r", V(-0.9, 0.4, -0.3), V(-0.8, 0.6, -0.1)); point_weapon("r", V(-0.4, 0.9, 0.0)); arm_to("l", V(0.5, -0.8, 0.0), V(0.2, -1, 0.2))
finish_pose(open_l=False); open_hand("l", 0.5); key(6)
reset(); legs(0.4, 0.36, 0.18, 0.05, wide=0.14); twist(42); lean(12)
arm_to("r", V(0.4, -0.95, -0.1), V(0.85, -0.5, -0.05)); point_weapon("r", V(0.95, 0.2, 0.0)); arm_to("l", V(0.9, 0.35, -0.2), V(0.8, 0.5, -0.2))
finish_pose(open_l=False); open_hand("l", 0.5); key(11)                                                  # wave 1
for k, a in enumerate((90, 180, 270)):
    reset(); legs(0.3, 0.3, 0.12, 0.0, wide=0.14); arm_to("r", V(-1, -0.1, 0.05), V(-1, -0.2, 0.1)); point_weapon("r", V(-1, -0.3, 0.1))
    arm_to("l", V(0.35, -0.6, -0.6), V(-0.8, -0.5, 0.3)); turn_body(a); finish_pose(open_l=False); open_hand("l", 0.5); key(13 + k * 3)
reset(); legs(0.45, 0.4, 0.14, 0.08, wide=0.14); twist(-36); lean(6)
arm_to("r", V(-0.6, -0.8, 0.45), V(-0.9, -0.3, 0.35)); point_weapon("r", V(-0.9, 0.3, 0.3)); arm_to("l", V(0.6, 0.4, -0.5), V(0.5, 0.4, -0.7))
finish_pose(open_l=False); open_hand("l", 0.5); key(22)                                                  # wave 2
reset(); legs(0.4, 0.36, 0.16, 0.06, wide=0.14); twist(-20); lean(14)
arm_to("r", V(-0.5, -0.4, -0.75), V(-0.3, -0.5, -0.8)); point_weapon("r", V(-0.3, -0.4, -1)); arm_to("l", V(0.6, -0.3, -0.6), V(0.4, -0.6, -0.5))
finish_pose(open_l=False); open_hand("l", 0.5); key(29)
ash_queen(); key(40)
finish()

# ---- Heart of the Pyre (form 2 ultimate, runs in): gathers low with the blade reversed, leaps with both knees tucked
# under her (the cape hangs clear of the shins), back arched, the blade held reversed overhead in both hands, and plunges it into the
# ground before the target. Impact 21-22/42 (0.70 s, measured).
def pyre_air(z, ahead, arch):
    _feet.clear()
    aim("thigh_l", V(0.06, -1, 0.15)); aim("calf_l", V(0, 0.35, -1)); aim("foot_l", V(0, -0.3, -1))
    aim("thigh_r", V(-0.05, -0.3, -1)); aim("calf_r", V(0, 0.6, -1)); aim("foot_r", V(0, 0.8, -0.6))   # tucked under her: trailing back, the shin went through her cape (run 48842621862)
    move("pelvis", Vector((0, -ahead, z))); lean(-arch); nod(-arch * 0.6)
new_action("Sig_Ashmira_Pyre")
ash_queen(); key(0)
reset(); crouch(0.3, 0.05, 0.12); lean(26); nod(10)
arm_to("r", V(-0.4, 0.2, -0.9), V(0.3, -0.5, -0.8)); point_weapon("r", V(0.0, 0.3, -1)); arm_to("l", V(0.3, -0.3, -0.9), V(-0.3, -0.6, -0.7))
finish_pose(open_l=False); open_hand("l", 0.5); key(8)
reset(); pyre_air(0.4, 0.1, 14)
arm_to("r", V(-0.45, -0.75, 0.5), V(0.45, -0.1, 0.9)); point_weapon("r", V(0, -0.2, -1)); arm_to("l", V(0.45, -0.75, 0.5), V(-0.45, -0.1, 0.9))   # up IN FRONT of the horns: straight up, the blade cut through them (run 48842621862)
finish_pose(weapon_l=True); key(14)
reset(); pyre_air(0.5, 0.22, 20)
arm_to("r", V(-0.45, -0.75, 0.5), V(0.45, -0.1, 0.9)); point_weapon("r", V(0, -0.2, -1)); arm_to("l", V(0.45, -0.75, 0.5), V(-0.45, -0.1, 0.9))
finish_pose(weapon_l=True); key(18)
reset(); kneel_r(0.35, out=0.22, **ASH_KNEEL); lean(34); nod(14)     # knee set wide: her tail (behind the left leg) looped under this knee in the real build
arm_to("r", V(-0.08, -1, -0.45), V(0.05, -0.85, -0.6)); point_weapon("r", V(0, -0.35, -1)); arm_to("l", V(0.08, -1, -0.45), V(-0.05, -0.85, -0.6))
finish_pose(weapon_l=True); key(22)                                                                       # impact
key(28)
reset(); legs(0.4, 0.35, 0.16, 0.15, wide=0.12); lean(16); nod(-4)
arm_to("r", V(-0.4, -0.4, -0.6), V(-0.4, -0.2, -0.8)); point_weapon("r", V(-0.3, 0.6, -0.6)); arm_to("l", V(0.4, -0.6, -0.5), V(0.1, -0.9, 0.1))
finish_pose(open_l=False); open_hand("l", 0.45); key(34)
ash_queen(); key(42)
finish()

# ---- Victory (both forms, held at the end): a little crouch, the hand raised high on her toes, then lowered beside her
# face with the held item pointing up and out (the seed-blade clears her face in form 2), her left fist on her hip,
# weight over her left leg, head tilted.
new_action("Sig_Ashmira_Win")
ash_warden(); key(0)
reset(); narrow(0.08); lean(6); arm_to("r", V(-0.3, -0.3, -0.9), V(-0.1, -0.7, -0.6)); hang("l", 0.2); finish_pose(); key(8)
reset(); narrow(0.03, toes=0.04); lean(-3); nod(-10); arm_to("r", V(-0.95, -0.15, 0.0), V(-0.8, -0.2, 0.45)); point_weapon("r", V(-0.6, 0.0, 0.8)); arm_to("l", V(0.5, 0.0, -0.6), V(0.35, -0.3, -0.7)); finish_pose(); key(12)   # up round her side, never past her face
reset(); narrow(0.0, toes=0.08); lean(-10); nod(-24); arm_to("r", V(-0.75, 0.0, 0.7), V(-0.45, 0.0, 0.9)); point_weapon("r", V(-0.3, 0.0, 0.95)); arm_to("l", V(0.6, 0.0, -0.4), V(0.4, -0.2, -0.6))
finish_pose(); key(15)
reset(); narrow(0.0, sway=0.05); feet(l=(0.0, -0.02), r=(-0.08, 0.05)); tilt(-6); lean(-3); nod(-4, yaw=-10, roll=8)
arm_to("r", V(-0.9, -0.25, 0.3), V(-0.5, -0.3, 0.85)); point_weapon("r", V(-0.5, 0.05, 0.85)); hip_hand("l"); finish_pose(); key(26)   # hand well out: clear of her horn from the battle camera
reset(); narrow(0.0, sway=0.055); feet(l=(0.0, -0.02), r=(-0.08, 0.05)); tilt(-7); lean(-3); nod(-3, yaw=-12, roll=9)
arm_to("r", V(-0.9, -0.25, 0.28), V(-0.5, -0.3, 0.83)); point_weapon("r", V(-0.5, 0.05, 0.85)); hip_hand("l"); finish_pose(); key(40)
finish()

# ---- Flourish (form 1, hero page): weight onto one hip, the pomegranate lifted to her face and rolled in her fingers,
# her head tilting toward it, the free hand settling on her hip, then back.
new_action("Sig_Ashmira_Flourish")
ash_warden(); key(0)
reset(); narrow(0.02, 0.035); tilt(-4); lean(2); nod(10, yaw=-12, roll=-8); arm_to("r", V(-0.35, -0.6, -0.4), V(0.3, -0.7, 0.55)); hang("l", 0.2)
finish_pose(); key(12)
reset(); narrow(0.01, 0.04, toes=0.02); tilt(-5); lean(-3); nod(-8, yaw=-16, roll=-8); arm_to("r", V(-0.85, -0.45, -0.1), V(-0.6, -0.7, 0.2)); roll_hand("r", 60); hip_hand("l")
finish_pose(); key(19)                                                                                    # out to her right and low first, so the rise never crosses her face or horn
reset(); narrow(0.0, 0.045, toes=0.04); tilt(-6); lean(-8); nod(8, yaw=-18, roll=-8); arm_to("r", V(-0.5, -0.8, 0.1), V(0.0, -0.95, 0.3)); roll_hand("r", 110); hip_hand("l")
finish_pose(); key(26)
reset(); narrow(0.0, 0.04, toes=0.03); tilt(-5); lean(-6); nod(8, yaw=-14, roll=-6); arm_to("r", V(-0.52, -0.78, 0.12), V(-0.03, -0.94, 0.32)); roll_hand("r", 220); hip_hand("l")
finish_pose(); key(40)
reset(); narrow(0.02, 0.015); tilt(-1); nod(4, yaw=-4); arm_to("r", V(-0.3, -0.35, -0.85), V(-0.1, -0.85, -0.2)); hang("l", 0.2)
finish_pose(); key(52)
ash_warden(); key(64)
finish()

# ==================================================================== ZEPHYRINE (Legendary, twin katanas, Gale)
# A wind dancer with a blade in each hand: light on her feet, iai draws, spins, the cape and ponytail always moving.
def zep_ready():
    reset(); legs(0.3, 0.26, 0.08, 0.0, wide=0.1); twist(-10); lean(6)
    arm_to("r", V(-0.25, -0.3, -1), V(0.25, -1, -0.15)); point_weapon("r", V(0.35, -0.6, 0.65))
    arm_to("l", V(0.3, -0.35, -0.9), V(-0.2, -1, -0.1)); point_weapon("l", V(0.25, -0.75, -0.45)); nod(-4)
    finish_pose(weapon_l=True)

# ---- Wind Edge (strike): an iai draw from the left hip into a flat cut at chest height at full reach, the left blade
# trailing low behind; the follow-through carries out to her right at shoulder height. Contact measured (about 7/24).
new_action("Sig_Zephyrine_WindEdge")
zep_ready(); key(0)
reset(); legs(0.36, 0.32, 0.14, 0.0, wide=0.1); twist(-38); lean(12)
arm_to("r", V(0.45, -0.7, -0.6), V(0.85, 0.2, -0.45)); point_weapon("r", V(0.2, 0.9, -0.2)); arm_to("l", V(0.4, -0.2, -0.9), V(-0.2, -0.6, -0.4)); point_weapon("l", V(-0.2, -0.6, -0.7))
nod(-2, yaw=-18); finish_pose(weapon_l=True); key(4)
reset(); legs(0.75, 0.6, 0.2, 0.36, wide=0.1); twist(28); lean(12)
arm_to("r", V(-0.15, -1, 0.12), V(-0.2, -1, 0.06)); point_weapon("r", V(-0.5, -0.85, 0.0)); arm_to("l", V(0.45, 0.3, -0.85), V(0.2, 0.5, -0.8)); point_weapon("l", V(0.2, 0.9, -0.3))
nod(-2, yaw=4); finish_pose(weapon_l=True); key(7)                                                       # contact
reset(); legs(0.75, 0.6, 0.2, 0.36, wide=0.1); twist(40); lean(10)
arm_to("r", V(-0.95, -0.2, 0.1), V(-0.9, 0.15, 0.1)); point_weapon("r", V(-0.6, 0.75, 0.05)); arm_to("l", V(0.35, -0.7, -0.6), V(-0.2, -0.95, 0.1)); point_weapon("l", V(-0.3, -0.9, 0.2))
finish_pose(weapon_l=True); key(11)
reset(); legs(0.5, 0.4, 0.12, 0.15, wide=0.1); twist(14); lean(8)
arm_to("r", V(-0.6, -0.4, -0.6), V(-0.3, -0.8, 0.4)); point_weapon("r", V(-0.2, 0.2, 1)); roll_hand("r", 160); arm_to("l", V(0.4, -0.3, -0.85), V(-0.1, -0.9, -0.2)); point_weapon("l", V(0.2, -0.7, -0.5))
finish_pose(weapon_l=True); key(16)
zep_ready(); key(24)
finish()

# ---- Twin Cut (strike, chain hit 2): the left blade leads this time: a backhand cut across from her right hip to full
# reach on her left, the right blade held high in guard, then both blades turned back to the ready stance.
new_action("Sig_Zephyrine_TwinCut")
zep_ready(); key(0)
reset(); legs(-0.3, -0.28, 0.14, 0.0, wide=0.1); twist(34); lean(12)
arm_to("l", V(-0.45, -0.65, -0.6), V(-0.85, 0.2, -0.45)); point_weapon("l", V(-0.2, 0.9, -0.2)); arm_to("r", V(-0.75, -0.25, 0.6), V(-0.55, -0.3, 0.75)); point_weapon("r", V(-0.25, -0.2, 0.95))
nod(-2, yaw=18); finish_pose(weapon_l=True); key(4)
reset(); legs(-0.72, -0.58, 0.2, 0.34, wide=0.1); twist(-28); lean(12)
arm_to("l", V(0.15, -1, 0.12), V(0.2, -1, 0.06)); point_weapon("l", V(0.5, -0.85, 0.0)); arm_to("r", V(-0.75, -0.2, 0.6), V(-0.55, -0.25, 0.75)); point_weapon("r", V(-0.25, -0.15, 0.95))
nod(-2, yaw=-4); finish_pose(weapon_l=True); key(7)                                                      # contact
reset(); legs(-0.72, -0.58, 0.2, 0.34, wide=0.1); twist(-40); lean(10)
arm_to("l", V(0.95, -0.2, 0.1), V(0.9, 0.15, 0.1)); point_weapon("l", V(0.6, 0.75, 0.05)); arm_to("r", V(-0.75, -0.25, 0.55), V(-0.55, -0.3, 0.72)); point_weapon("r", V(-0.25, -0.15, 0.95))
finish_pose(weapon_l=True); key(11)
reset(); legs(-0.45, -0.36, 0.12, 0.15, wide=0.1); twist(-12); lean(8)
arm_to("l", V(0.65, -0.25, -0.75), V(0.45, -0.85, -0.1)); point_weapon("l", V(0.6, -0.7, -0.2)); arm_to("r", V(-0.3, -0.3, -0.9), V(0.2, -1, -0.1)); point_weapon("r", V(0.3, -0.6, 0.6))
finish_pose(weapon_l=True); key(16)
zep_ready(); key(24)
finish()

# ---- Gale Dance (area skill + haste for allies): the right blade out at shoulder height, the left blade low at her hip;
# a pirouette on her left foot with the right knee lifted (release 11); she lands in a low lunge, both blades swept low
# to her right.
def zep_spin_legs():
    narrow(0.0, toes=0.07); _feet.pop("r", None)
    aim("thigh_r", V(-0.25, -0.9, -0.3)); aim("calf_r", V(0.45, 0.75, -1)); aim("foot_r", V(0.2, 0.2, -1))   # foot tucked to the standing knee
new_action("Sig_Zephyrine_GaleDance")
zep_ready(); key(0)
reset(); zep_spin_legs(); lean(8); tilt(-8); arm_to("r", V(-0.85, -0.15, 0.45), V(-0.75, -0.2, 0.6)); point_weapon("r", V(-0.7, -0.3, 0.6))
arm_to("l", V(0.35, -0.3, -0.9), V(-0.6, -0.7, -0.3)); point_weapon("l", V(-0.6, 0.5, -0.6)); nod(-10); finish_pose(weapon_l=True); key(5)
for k, a in enumerate((70, 150, 230, 300, 360)):
    reset(); zep_spin_legs(); lean(8); tilt(-8); arm_to("r", V(-0.85, -0.05, 0.45), V(-0.75, -0.1, 0.6)); point_weapon("r", V(-0.75, 0.1, 0.6))
    arm_to("l", V(0.35, -0.3, -0.9), V(-0.6, -0.7, -0.3)); point_weapon("l", V(-0.6, 0.5, -0.6)); nod(-8); turn_body(a); finish_pose(weapon_l=True); key(7 + k * 3)
reset(); legs(0.62, 0.5, 0.24, 0.15, wide=0.1); lean(18); twist(-18)
arm_to("r", V(-0.7, -0.5, -0.5), V(-0.5, -0.6, -0.6)); point_weapon("r", V(-0.6, -0.2, -0.8))
arm_to("l", V(0.4, -0.6, -0.6), V(-0.3, -0.9, -0.2)); point_weapon("l", V(-0.5, -0.6, -0.5)); nod(-6); finish_pose(weapon_l=True); key(25)
zep_ready(); key(36)
finish()

# ---- Thousand Winds (ultimate, runs in, 4 hits): a coil held for a breath, a dashing cut at full reach (impact 15/62), a backhand (24), a
# rising cut (33), then a spinning leap with the arms drawn in and a downward finisher (47), landing low. The first cut is the
# fastest stroke (3 frames), so it is the measured contact; the finisher takes 5.
new_action("Sig_Zephyrine_ThousandWinds")
zep_ready(); key(0)
reset(); crouch(0.26, 0.0, 0.12); twist(-34); lean(22)
arm_to("r", V(0.5, -0.6, -0.6), V(0.85, 0.3, -0.4)); point_weapon("r", V(0.3, 0.9, -0.2)); arm_to("l", V(0.4, -0.3, -0.9), V(-0.1, -0.7, -0.5))
finish_pose(weapon_l=True); key(7)
hips(0, 0, -0.03); key(12)       # she holds the coil for a breath: the ultimate's opening close-up needs half a second before the cut
reset(); legs(0.8, 0.65, 0.22, 0.45, wide=0.1); twist(32); lean(16)
arm_to("r", V(-0.18, -1, 0.04), V(-0.3, -1, 0.0)); point_weapon("r", V(-0.7, -0.7, 0.0)); arm_to("l", V(0.45, 0.3, -0.85), V(0.15, -0.35, -0.9))
finish_pose(weapon_l=True); key(15)                                                  # hit 1 (impact)
reset(); legs(0.6, 0.5, 0.16, 0.4, wide=0.1); twist(44); lean(10)
arm_to("r", V(-0.95, -0.2, 0.15), V(-0.9, 0.3, 0.15)); point_weapon("r", V(-0.4, 0.9, 0.2)); arm_to("l", V(0.4, -0.5, -0.75), V(-0.2, -0.9, -0.2))
finish_pose(weapon_l=True); key(20)
reset(); legs(-0.55, -0.45, 0.18, 0.42, wide=0.1); twist(-30); lean(12)
arm_to("r", V(0.25, -1, 0.1), V(0.6, -0.8, 0.1)); point_weapon("r", V(0.9, -0.3, 0.05)); arm_to("l", V(0.7, 0.4, -0.5), V(0.6, 0.5, -0.4))
finish_pose(weapon_l=True); key(24)                                                  # hit 2: backhand
reset(); crouch(0.24, 0.4, 0.12); twist(-10); lean(24)
arm_to("r", V(-0.3, -0.5, -0.8), V(-0.1, -0.4, -0.9)); point_weapon("r", V(0, -0.6, -0.8)); arm_to("l", V(0.5, 0.2, -0.8), V(0.4, 0.1, -0.9))
finish_pose(weapon_l=True); key(29)
reset(); legs(0.3, 0.2, 0.0, 0.42, wide=0.08); hips(0, 0, 0.06); twist(8); lean(-14)
arm_to("r", V(-0.7, -0.45, 0.55), V(-0.55, -0.35, 0.75)); point_weapon("r", V(-0.35, -0.2, 0.9)); arm_to("l", V(0.6, 0.3, -0.6), V(0.5, 0.3, -0.7))
finish_pose(weapon_l=True); key(33)                                                  # hit 3: rising cut
for k, a in enumerate((90, 180, 270, 360)):
    reset(); airborne(0.4 + 0.05 * k, 0.42, 0.65)
    arm_to("r", V(-0.15, 0.05, 1), V(0.1, 0.05, 1)); point_weapon("r", V(0, 0.64, 0.77))     # hand on the spin axis (a slow hand), the blade raised back above her head (steeper than the 33-degree battle camera)
    arm_to("l", V(0.35, -0.4, -0.85), V(-0.6, -0.6, -0.4)); point_weapon("l", V(-0.2, -0.3, -0.93)); turn_body(a); finish_pose(weapon_l=True); key(35 + k * 2)
reset(); airborne(0.5, 0.42, 0.6); lean(-10); arm_to("r", V(-0.15, 0.2, 1), V(0.05, 0.3, 0.95)); point_weapon("r", V(0, 0.64, 0.77))
arm_to("l", V(0.5, -0.3, -0.8), V(0.2, -0.7, -0.6)); point_weapon("l", V(0.2, -0.3, -0.93)); finish_pose(weapon_l=True); key(42)
reset(); airborne(0.3, 0.42, 0.5); lean(6); arm_to("r", V(-0.8, -0.35, 0.45), V(-0.65, -0.65, 0.3)); point_weapon("r", V(-0.75, -0.6, 0.2))
arm_to("l", V(0.6, 0.1, -0.4), V(0.4, 0.0, -0.2)); point_weapon("l", V(0.4, 0.3, -0.85)); finish_pose(weapon_l=True); key(44)          # the blade comes down round her right side, never across her face
reset(); kneel_r(0.42, drop=-0.05); lean(30); twist(6)          # hips 5 cm higher: her kneeling toes went 8 cm under the floor
arm_to("r", V(-0.1, -1, -0.5), V(-0.05, -0.8, -0.6)); point_weapon("r", V(0, -0.5, -0.9)); arm_to("l", V(0.55, 0.55, 0.6), V(0.4, 0.6, 0.7))
finish_pose(weapon_l=True); key(47)                                                  # hit 4: finisher
key(51)
reset(); legs(0.4, 0.3, 0.1, 0.2, wide=0.1); lean(8); arm_to("r", V(-0.3, -0.3, -0.9), V(0.1, -1, -0.1)); point_weapon("r", V(0.3, -0.6, 0.6))
arm_to("l", V(0.3, -0.3, -0.9), V(-0.1, -0.9, -0.2)); finish_pose(weapon_l=True); key(56)
zep_ready(); key(62)
finish()

# ---- Victory (held): a chiburi flick, then the blade held low at her side (clear of her face from every battle view), chin up, cape settling.
new_action("Sig_Zephyrine_Win")
zep_ready(); key(0)
reset(); legs(0.35, 0.3, 0.1, 0.05, wide=0.1); twist(22); lean(6); arm_to("r", V(-0.9, -0.3, -0.2), V(-0.9, 0.2, -0.3)); point_weapon("r", V(-0.4, 0.4, -0.8))
arm_to("l", V(0.4, -0.2, -0.9), V(0, -0.5, -0.8)); finish_pose(weapon_l=True); key(8)
reset(); narrow(0.0, sway=-0.03); tilt(5); lean(-4); nod(-8, yaw=20)
arm_to("r", V(-0.4, 0.05, -0.95), V(-0.25, -0.45, -0.85)); point_weapon("r", V(-0.4, -0.35, -0.85))
arm_to("l", V(0.3, -0.1, -1), V(0.05, -0.3, -1)); finish_pose(weapon_l=True); key(20)
reset(); narrow(0.0, sway=-0.035); tilt(6); lean(-5); nod(-10, yaw=22)
arm_to("r", V(-0.4, 0.05, -0.95), V(-0.25, -0.45, -0.85)); point_weapon("r", V(-0.4, -0.35, -0.85))
arm_to("l", V(0.3, -0.1, -1), V(0.05, -0.3, -1)); finish_pose(weapon_l=True); key(40)
finish()

# ---- Flourish: the katana spun once round her hand, then a flick of the head (ponytail) back to the ready stance.
new_action("Sig_Zephyrine_Flourish")
zep_ready(); key(0)
for k, d in enumerate((0, 120, 240, 360)):
    reset(); legs(0.3, 0.26, 0.08, 0.0, wide=0.1); twist(-14); lean(5)
    arm_to("r", V(-0.45, -0.45, -0.7), V(-0.2, -1, 0.25)); point_weapon("r", V(-0.3, -0.5, 0.8)); roll_hand("r", d)
    arm_to("l", V(0.3, -0.35, -0.9), V(-0.2, -1, -0.1)); nod(-6 if k < 3 else 4, yaw=(-14 if k < 3 else 16)); finish_pose(weapon_l=True)
    key(8 + k * 4)
zep_ready(); key(38)
finish()


# ==================================================================== SERAPHINE (Legendary support, the Seventh Bell)
# Her gown hangs close: any bend at the knee pushes the legs through its front (a 2 cm dip already moves the knee 9 cm),
# so in this section and Kaelith's the body dips with the spine, never with the legs.
_narrow = narrow
def narrow(drop=0.0, sway=0.0, **kw): _narrow(min(drop, 0.004), sway, **kw)
# Gown and wings: her feet stay under her (narrow); all the life is in her arms, chest and head. The bell is in her right hand.
def ser_idle(sway=0.0):
    reset(); narrow(0.02, sway); lean(1)
    arm_to("r", V(-0.3, -0.2, -0.95), V(-0.15, -0.85, -0.4)); arm_to("l", V(0.15, -0.15, -1), V(-0.3, -0.6, -0.5)); nod(4)
    finish_pose(weapon_r=True); open_hand("l", 0.3)

# ---- Bell Toll (attack cast): the bell lifted high (70 degrees) with her chest turned away, then struck down toward the
# foe to below level with a lean and a snap of the wrist (release 11), a rebound, and back.
new_action("Sig_Seraphine_BellToll")
ser_idle(); key(0)
reset(); narrow(0.0, sway=0.02, toes=0.04); lean(-8); twist(-26); arm_to("r", V(-0.82, 0.25, 0.55), V(-0.6, 0.2, 0.8)); arm_to("l", V(0.5, -0.4, -0.7), V(0.2, -0.8, -0.3))
nod(-10, yaw=-12); finish_pose(); key(6)
reset(); narrow(0.02, toes=0.02); lean(2); twist(-6); arm_to("r", V(-0.95, -0.25, 0.25), V(-0.85, -0.45, 0.3)); arm_to("l", V(0.5, -0.1, -0.8), V(0.25, -0.4, -0.7)); nod(-3, yaw=-4); finish_pose(); key(9)   # down round her side
reset(); narrow(0.04); lean(14); twist(16); arm_to("r", V(-0.25, -0.85, -0.45), V(-0.1, -0.85, -0.5)); roll_hand("r", -25); arm_to("l", V(0.45, 0.25, -0.8), V(0.3, 0.1, -1))
nod(6); finish_pose(); key(11)                                                                           # release
reset(); narrow(0.03); lean(9); twist(12); arm_to("r", V(-0.3, -0.9, -0.1), V(-0.15, -0.9, 0.1)); arm_to("l", V(0.45, 0.2, -0.85), V(0.3, 0.1, -1))
finish_pose(); key(15)
reset(); narrow(0.02, -0.01); lean(3); twist(3); arm_to("r", V(-0.3, -0.5, -0.7), V(-0.15, -0.9, -0.1)); arm_to("l", V(0.2, -0.1, -1), V(-0.2, -0.6, -0.6))
finish_pose(); open_hand("l", 0.3); key(21)
ser_idle(); key(30)
finish()

# ---- The Seventh Bell (team heal and shield): the bell brought to her heart in prayer, raised high in a wide V with her open hand (both arms over her head crossed her face)
# on her toes (release 12), rung softly three times side to side.
new_action("Sig_Seraphine_SeventhBell")
ser_idle(); key(0)
reset(); narrow(0.05); lean(10); nod(22); arm_to("r", V(-0.35, -0.8, -0.45), V(0.65, -0.6, 0.45)); arm_to("l", V(0.35, -0.8, -0.45), V(-0.65, -0.6, 0.45))
finish_pose(weapon_l=True); key(7)
reset(); narrow(0.0, toes=0.04); lean(-4); nod(-10); arm_to("r", V(-0.95, -0.1, 0.2), V(-0.8, -0.15, 0.5)); arm_to("l", V(0.95, -0.1, 0.1), V(0.8, -0.25, 0.4))
finish_pose(); open_hand("l", 0.3); key(10)                                                               # out and up her side
reset(); narrow(0.0, toes=0.07); lean(-10); nod(-24); arm_to("r", V(-0.84, 0.05, 0.58), V(-0.6, 0.05, 0.82)); arm_to("l", V(0.84, 0.0, 0.56), V(0.62, 0.0, 0.8))
finish_pose(weapon_l=True); key(12)                                                                      # release
for k, s in enumerate((1, -1, 1)):
    reset(); narrow(0.0, sway=0.02 * s, toes=0.05); lean(-8); tilt(5 * s); nod(-20, roll=5 * s)
    arm_to("r", V(-0.84 + 0.04 * s, 0.05, 0.58), V(-0.58 + 0.16 * s, 0.05, 0.82)); arm_to("l", V(0.84 + 0.04 * s, 0.0, 0.56), V(0.62, 0.0, 0.8))
    finish_pose(weapon_l=True); key(17 + k * 5)
reset(); narrow(0.01, toes=0.02); lean(-2); nod(-4); arm_to("r", V(-0.3, -0.5, -0.8), V(-0.1, -0.95, 0.3)); arm_to("l", V(0.3, -0.1, -1), V(0.1, -0.4, -0.9))
finish_pose(); open_hand("l", 0.25); key(29)
reset(); narrow(0.03); lean(3); arm_to("r", V(-0.4, -0.6, -0.5), V(-0.2, -0.9, -0.1)); arm_to("l", V(0.3, -0.3, -0.85), V(0.0, -0.7, -0.5))
finish_pose(); open_hand("l", 0.3); key(33)
ser_idle(); key(40)
finish()

# ---- Requiem (support ultimate): the bell swung down and back as she coils, then round in a circle in front of her and
# up (the path passes before her face, clear of the halo), held high, the other arm flung wide, head back
# (release 20/48, 0.67 s).
new_action("Sig_Seraphine_Requiem")
ser_idle(); key(0)
reset(); narrow(0.06); lean(16); twist(-24); nod(14); arm_to("r", V(-0.4, 0.75, -0.55), V(-0.3, 0.8, -0.4)); arm_to("l", V(0.4, -0.6, -0.6), V(0.0, -0.9, -0.3))
finish_pose(); key(8)
for k, (u, l) in enumerate(((V(-0.9, -0.3, 0.2), V(-0.85, -0.3, 0.35)), (V(-0.8, -0.2, 0.55), V(-0.65, -0.2, 0.75)), (V(-0.85, 0.02, 0.55), V(-0.62, 0.02, 0.8)))):
    reset(); narrow(0.0, toes=0.03 + 0.02 * k); lean(4 - 8 * k); twist(-10 + 12 * k); nod(4 - 8 * k)
    arm_to("r", u, l); arm_to("l", V(0.4, -0.4, -0.85 + 0.3 * k), V(-0.1, -0.8, -0.4 + 0.4 * k)); finish_pose(); open_hand("l", 0.25); key(12 + k * 3)
reset(); narrow(0.0, toes=0.08); lean(-14); nod(-24); arm_to("r", V(-0.84, 0.05, 0.58), V(-0.6, 0.05, 0.82)); arm_to("l", V(0.95, -0.2, 0.3), V(0.9, -0.25, 0.4))
finish_pose(); open_hand("l", 0.15); key(20)                                                             # release
reset(); narrow(0.0, sway=0.015, toes=0.07); lean(-12); tilt(3); nod(-21); arm_to("r", V(-0.85, 0.05, 0.56), V(-0.62, 0.05, 0.8)); arm_to("l", V(0.93, -0.2, 0.25), V(0.88, -0.25, 0.35))
finish_pose(); open_hand("l", 0.15); key(31)
reset(); narrow(0.01, toes=0.03); lean(-3); nod(-6); arm_to("r", V(-0.35, -0.5, -0.8), V(-0.15, -0.95, 0.3)); arm_to("l", V(0.35, -0.2, -0.9), V(0.15, -0.45, -0.85))
finish_pose(); open_hand("l", 0.2); key(36)
reset(); narrow(0.03); lean(2); arm_to("r", V(-0.45, -0.6, -0.45), V(-0.2, -0.9, -0.05)); arm_to("l", V(0.4, -0.2, -0.85), V(0.1, -0.6, -0.6))
finish_pose(); open_hand("l", 0.3); key(41)
ser_idle(); key(48)
finish()

# ---- Victory (held): a small curtsy inside the gown, then the bell raised at her shoulder, left hand on her heart.
new_action("Sig_Seraphine_Win")
ser_idle(); key(0)
reset(); narrow(0.1); lean(14); nod(18); arm_to("r", V(-0.6, -0.2, -0.7), V(-0.5, -0.3, -0.6)); arm_to("l", V(0.6, -0.2, -0.7), V(0.5, -0.3, -0.6))
finish_pose(); open_hand("l", 0.2); key(10)
reset(); narrow(0.0, sway=0.02); tilt(-4); lean(-4); nod(-6, yaw=8, roll=-7)
arm_to("r", V(-0.85, -0.25, 0.35), V(-0.6, -0.3, 0.85)); arm_to("l", V(0.25, -0.75, -0.55), V(-0.75, -0.6, 0.25))
finish_pose(); open_hand("l", 0.15); key(22)
reset(); narrow(0.0, sway=0.022); tilt(-4.5); lean(-4); nod(-7, yaw=9, roll=-8)
arm_to("r", V(-0.85, -0.25, 0.35), V(-0.6, -0.3, 0.85)); arm_to("l", V(0.25, -0.75, -0.55), V(-0.75, -0.6, 0.25))
finish_pose(); open_hand("l", 0.15); key(40)
finish()

# ---- Flourish: the bell lifted beside her ear and rung once softly; she listens, eyes down, and smiles.
new_action("Sig_Seraphine_Flourish")
ser_idle(); key(0)
reset(); narrow(0.02, 0.015); tilt(-5); nod(6, yaw=-14, roll=-10); arm_to("r", V(-0.5, -0.4, -0.2), V(0.3, -0.3, 0.9)); arm_to("l", V(0.15, -0.15, -1), V(-0.3, -0.6, -0.5))
finish_pose(); open_hand("l", 0.3); key(14)
reset(); narrow(0.02, 0.018); tilt(-6); nod(8, yaw=-16, roll=-12); arm_to("r", V(-0.5, -0.4, -0.15), V(0.4, -0.3, 0.85)); roll_hand("r", 25); arm_to("l", V(0.15, -0.15, -1), V(-0.3, -0.6, -0.5))
finish_pose(); open_hand("l", 0.3); key(19)
reset(); narrow(0.02, 0.018); tilt(-6); nod(10, yaw=-16, roll=-12); arm_to("r", V(-0.5, -0.4, -0.2), V(0.3, -0.3, 0.9)); arm_to("l", V(0.15, -0.15, -1), V(-0.3, -0.6, -0.5))
finish_pose(); open_hand("l", 0.3); key(36)
ser_idle(); key(56)
finish()


# ==================================================================== STORMBEARER (Legendary defender, shield + blade, Gale)
narrow = _narrow
# His armoured soles hang 2-3 cm below the skeleton's (floor_check.mjs on his mesh), so his planted feet stand that much higher.
_legs = legs
def storm_legs(*a, **kw):
    _legs(*a, **kw); _level.update(l=0.024, r=0.024)
    for s in list(_feet): _feet[s] = (_feet[s][0] + Vector((0, 0, 0.024)), _feet[s][1])
    _resolve()
legs = storm_legs
# A wall of plate: wide planted stance, the shield (left forearm) leads, slow and heavy, every move ends braced.
def storm_guard(breath=0.0):
    reset(); legs(0.32, 0.3, 0.1 + breath, 0.0, wide=0.13); twist(14); lean(6)
    arm_to("l", V(0.25, -0.75, -0.6), V(-0.35, -0.9, 0.15))                   # shield forward, across the chest
    face_shield(V(0.25, -1, 0.1))
    arm_to("r", V(-0.6, 0.1, -0.85), V(-0.5, -0.65, 0.25)); point_weapon("r", V(-0.5, -0.4, 0.77))   # spear tipped out: upright, the shaft crossed his face in the ultimate's close-up (real build 51990677607)
    nod(-4); finish_pose(weapon_l=True)

# ---- Gale Bash (strike): the shield pulled in to his chest, then driven out face-first with a step, the forearm across
# his body so the face meets the foe (contact measured), held, and back to the guard.
new_action("Sig_Stormbearer_GaleBash")
storm_guard(); key(0)
storm_guard(); twist(4); arm_to("r", V(-0.65, 0.1, -0.8), V(-0.6, -0.5, 0.1)); point_weapon("r", V(-0.75, -0.3, 0.55)); finish_pose(weapon_l=True); key(3)      # spear tipped out wide before it draws back past his face
reset(); legs(0.3, 0.32, 0.14, -0.06, wide=0.13); twist(-26); lean(2)
arm_to("l", V(0.5, 0.5, -0.75), V(-0.6, -0.6, 0.1)); face_shield(V(0.3, -1, 0)); arm_to("r", V(-0.75, 0.2, -0.65), V(-0.75, -0.1, 0.2)); point_weapon("r", V(-0.35, 0.15, 0.95))
nod(-6); finish_pose(weapon_l=True); key(6)
reset(); legs(0.75, 0.6, 0.2, 0.34, wide=0.13); twist(22); lean(12)
arm_to("l", V(0.4, -0.88, -0.42), V(-0.6, -0.8, -0.1)); face_shield(V(0, -1, 0)); arm_to("r", V(-0.75, 0.35, -0.6), V(-0.75, 0.0, 0.2)); point_weapon("r", V(-0.35, 0.2, 0.95))
nod(-2); finish_pose(weapon_l=True); key(9)                                                               # contact
reset(); legs(0.75, 0.6, 0.21, 0.35, wide=0.13); twist(20); lean(14)
arm_to("l", V(0.42, -0.83, -0.5), V(-0.68, -0.72, -0.12)); face_shield(V(0, -1, 0.05)); arm_to("r", V(-0.75, 0.35, -0.6), V(-0.75, 0.0, 0.2)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(13)
reset(); legs(0.45, 0.4, 0.12, 0.12, wide=0.13); twist(16); lean(8)
arm_to("l", V(0.3, -0.8, -0.5), V(-0.45, -0.85, 0.15)); face_shield(V(0.2, -1, 0.1)); arm_to("r", V(-0.7, 0.2, -0.75), V(-0.7, -0.25, 0.2)); point_weapon("r", V(-0.3, -0.05, 0.95))
finish_pose(weapon_l=True); key(19)
storm_guard(); twist(4); arm_to("r", V(-0.65, 0.1, -0.8), V(-0.6, -0.5, 0.1)); point_weapon("r", V(-0.75, -0.3, 0.55)); finish_pose(weapon_l=True); key(23)     # and tipped out wide again on the way back: it crossed his face
storm_guard(); key(27)
finish()

# ---- Storm Thrust (strike, chain hit 2): the spear drawn back level at his shoulder behind the shield, then driven
# straight out at the foe with a long lunge (contact measured), the shield kept face-on, and drawn back to the guard.
new_action("Sig_Stormbearer_StormThrust")
storm_guard(); key(0)
reset(); legs(0.3, 0.34, 0.14, -0.05, wide=0.13); twist(-18); lean(2)
arm_to("r", V(-0.55, 0.6, -0.4), V(-0.15, -0.95, 0.15)); point_weapon("r", V(0, -1, 0.1)); arm_to("l", V(0.3, -0.75, -0.55), V(-0.4, -0.9, 0.15)); face_shield(V(0.2, -1, 0.1))
nod(-4); finish_pose(weapon_l=True); key(6)
reset(); legs(0.75, 0.48, 0.2, 0.36, wide=0.13); twist(20); lean(12)
arm_to("r", V(-0.15, -1, 0.0), V(-0.05, -1, 0.0)); point_weapon("r", V(0, -1, 0.0)); arm_to("l", V(0.4, -0.6, -0.65), V(-0.3, -0.9, 0.2)); face_shield(V(0.2, -1, 0.1))
nod(-2); finish_pose(weapon_l=True); key(10)                                                             # contact
reset(); legs(0.75, 0.48, 0.21, 0.37, wide=0.13); twist(18); lean(13)
arm_to("r", V(-0.15, -1, 0.02), V(-0.05, -1, 0.02)); point_weapon("r", V(0, -1, 0.02)); arm_to("l", V(0.4, -0.6, -0.65), V(-0.3, -0.9, 0.2)); face_shield(V(0.2, -1, 0.1))
finish_pose(weapon_l=True); key(14)
reset(); legs(0.45, 0.4, 0.12, 0.12, wide=0.13); twist(14); lean(8)
arm_to("r", V(-0.6, 0.25, -0.85), V(-0.5, -0.7, 0.3)); point_weapon("r", V(-0.55, -0.5, 0.67)); arm_to("l", V(0.25, -0.75, -0.6), V(-0.35, -0.9, 0.15)); face_shield(V(0.25, -1, 0.1))
finish_pose(weapon_l=True); key(21)
storm_guard(); key(30)
finish()

# ---- Storm Aegis (team shields, taunt): the shield raised high with the blade to the sky, then slammed down planted
# before him in a wide braced stance, head up in a battle cry (release 11).
new_action("Sig_Stormbearer_Aegis")
storm_guard(); key(0)
reset(); legs(0.3, 0.28, 0.07, 0.0, wide=0.13); lean(-2); nod(-8)
arm_to("l", V(0.9, -0.2, -0.25), V(0.75, -0.55, 0.2)); face_shield(V(0.6, -0.8, 0.0)); arm_to("r", V(-0.9, 0.25, -0.2), V(-0.85, 0.05, 0.4)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(3)       # both arms out at his sides first, so neither shield nor spear passes his face on the way up
reset(); legs(0.25, 0.22, 0.04, 0.0, wide=0.13); lean(-10); nod(-14)
arm_to("l", V(0.98, -0.05, 0.05), V(0.78, -0.15, 0.6)); face_shield(V(0.75, -0.65, 0.0)); arm_to("r", V(-0.86, 0.08, 0.52), V(-0.66, 0.08, 0.76)); point_weapon("r", V(-0.2, 0.12, 1))
finish_pose(weapon_l=True); key(6)
reset(); legs(0.5, 0.45, 0.24, 0.05, wide=0.18); lean(16); nod(-18)
arm_to("l", V(0.15, -0.9, -0.55), V(0.0, -0.4, -1)); face_shield(V(0, -1, 0)); arm_to("r", V(-0.75, 0.35, -0.6), V(-0.75, 0.05, 0.2)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(11)                                                                       # release: planted
reset(); legs(0.5, 0.45, 0.25, 0.05, wide=0.18); lean(10); nod(-26)
arm_to("l", V(0.15, -0.9, -0.55), V(0.0, -0.4, -1)); face_shield(V(0, -1, 0)); arm_to("r", V(-0.85, 0.3, -0.4), V(-0.8, 0.0, 0.35)); point_weapon("r", V(-0.3, 0.18, 1))
finish_pose(weapon_l=True); key(22)
storm_guard(); key(34)
finish()

# ---- Tempest (area ultimate, in place): the blade raised and the shield flung wide as the storm gathers, one heavy
# spin, then the blade driven into the ground on one knee (impact 22/42, 0.73 s), the gale bursting outward.
new_action("Sig_Stormbearer_Tempest")
storm_guard(); key(0)
reset(); legs(0.3, 0.28, 0.07, 0.0, wide=0.13); lean(-2); nod(-8)
arm_to("l", V(0.9, -0.2, -0.25), V(0.75, -0.55, 0.2)); face_shield(V(0.6, -0.8, 0.0)); arm_to("r", V(-0.9, 0.25, -0.2), V(-0.85, 0.05, 0.4)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(4)       # both arms out at his sides first, so neither shield nor spear passes his face on the way up
reset(); legs(0.3, 0.28, 0.02, 0.0, wide=0.14); lean(-12); nod(-16)
arm_to("r", V(-0.86, 0.08, 0.52), V(-0.66, 0.08, 0.76)); point_weapon("r", V(-0.2, 0.12, 1)); arm_to("l", V(0.98, -0.05, 0.05), V(0.78, -0.15, 0.6)); face_shield(V(0.75, -0.65, 0.0))
finish_pose(weapon_l=True); key(8)
for k, a in enumerate((90, 180, 270, 360)):
    reset(); legs(0.4, 0.4, 0.14, 0.0, wide=0.15); lean(4)
    arm_to("r", V(-0.75, 0.0, 0.65), V(-0.6, 0.0, 0.8)); point_weapon("r", V(-0.75, 0.1, 0.65)); arm_to("l", V(0.3, -0.5, -0.8), V(-0.65, -0.7, 0.3)); face_shield(V(0.1, -1, 0.1))
    turn_body(a); finish_pose(weapon_l=True); key(10 + k * 2)
reset(); legs(0.4, 0.4, 0.2, 0.05, wide=0.15); lean(-8); nod(-10)
arm_to("r", V(-0.85, 0.0, 0.55), V(-0.65, -0.05, 0.75)); point_weapon("r", V(-0.3, 0.0, 1)); arm_to("l", V(0.6, -0.5, -0.4), V(0.2, -0.9, 0.1))
finish_pose(weapon_l=True); key(17)
reset(); legs(0.4, 0.4, 0.22, 0.08, wide=0.15); lean(2); nod(-9)
arm_to("r", V(-0.9, -0.1, 0.05), V(-0.8, -0.4, 0.1)); point_weapon("r", V(-0.75, -0.6, 0.15)); arm_to("l", V(0.6, -0.5, -0.5), V(0.1, -0.9, 0.0))
finish_pose(weapon_l=True); key(19)                                                                       # brought round flat at his side, under his face
reset(); legs(0.4, 0.4, 0.24, 0.1, wide=0.15); lean(10); nod(-8)          # spear levelled forward first: its head never dips under the floor
arm_to("r", V(-0.75, -0.6, 0.1), V(-0.5, -0.85, 0.0)); point_weapon("r", V(0.1, -1, 0.05)); arm_to("l", V(0.25, -0.75, -0.6), V(-0.35, -0.9, 0.15)); face_shield(V(0.2, -1, 0.1))
finish_pose(weapon_l=True); key(20)
reset(); kneel_r(0.15, lift=0.024); lean(28); nod(-6)
arm_to("r", V(-0.15, -0.9, -0.1), V(-0.05, -0.6, -0.6)); point_weapon("r", V(0, -0.75, -0.45))      # angled: only the tip bites
arm_to("l", V(0.8, -0.1, -0.7), V(0.6, -0.5, -0.6)); face_shield(V(0.6, -1, 0.0))   # out over his left knee, below the halo
finish_pose(weapon_l=True); key(22)                                                                       # impact
key(28)
reset(); legs(0.45, 0.4, 0.16, 0.08, wide=0.14); lean(12); arm_to("r", V(-0.6, -0.1, -0.85), V(-0.5, -0.65, 0.25)); point_weapon("r", V(-0.55, -0.45, 0.7))
arm_to("l", V(0.4, -0.6, -0.75), V(0.0, -0.9, -0.1)); finish_pose(weapon_l=True); key(35)
storm_guard(); key(42)
finish()

# ---- Victory (held): spear and shield raised high in a wide V (a clash overhead put the spear across his face), then the shield lowered
# at his side and the spear held upright out at his right.
new_action("Sig_Stormbearer_Win")
storm_guard(); key(0)
reset(); legs(0.3, 0.28, 0.07, 0.0, wide=0.13); lean(-2); nod(-8)
arm_to("l", V(0.9, -0.2, -0.25), V(0.75, -0.55, 0.2)); face_shield(V(0.6, -0.8, 0.0)); arm_to("r", V(-0.9, 0.25, -0.2), V(-0.85, 0.05, 0.4)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(5)       # both arms out at his sides first, so neither shield nor spear passes his face on the way up
reset(); legs(0.25, 0.22, 0.04, 0.0, wide=0.13); lean(-8); nod(-16)
arm_to("l", V(0.98, -0.05, 0.05), V(0.78, -0.15, 0.6)); face_shield(V(0.75, -0.65, 0.0)); arm_to("r", V(-0.88, 0.05, 0.5), V(-0.68, 0.05, 0.74)); point_weapon("r", V(-0.15, 0.1, 1))
finish_pose(weapon_l=True); key(10)
reset(); legs(0.25, 0.22, 0.05, 0.0, wide=0.13); lean(-6); nod(-12)
arm_to("l", V(0.98, -0.05, 0.05), V(0.78, -0.15, 0.6)); face_shield(V(0.75, -0.65, 0.0)); arm_to("r", V(-0.84, 0.05, 0.56), V(-0.62, 0.05, 0.8)); point_weapon("r", V(-0.2, 0.1, 1))
finish_pose(weapon_l=True); key(14)
reset(); legs(0.22, 0.2, 0.02, 0.0, wide=0.15); lean(-3); nod(-6, yaw=8)
arm_to("l", V(0.55, -0.1, -0.85), V(0.35, -0.3, -0.9)); face_shield(V(0.3, -1, 0.1)); arm_to("r", V(-0.88, 0.08, -0.45), V(-0.72, -0.02, 0.45)); point_weapon("r", V(-0.1, 0.05, 1))
finish_pose(weapon_l=True); key(28)
reset(); legs(0.22, 0.2, 0.025, 0.0, wide=0.15); lean(-3); nod(-7, yaw=9)
arm_to("l", V(0.55, -0.1, -0.85), V(0.35, -0.3, -0.9)); face_shield(V(0.3, -1, 0.1)); arm_to("r", V(-0.88, 0.08, -0.45), V(-0.72, -0.02, 0.45)); point_weapon("r", V(-0.1, 0.05, 1))
finish_pose(weapon_l=True); key(44)
finish()

# ---- Flourish: rolls his shoulders, taps the blade twice on the shield rim, scans left and right, braces again.
new_action("Sig_Stormbearer_Flourish")
storm_guard(); key(0)
reset(); legs(0.3, 0.28, 0.08, 0.0, wide=0.13); twist(10); lean(2); rot("clavicle_l", Y, -8); rot("clavicle_r", Y, 8); nod(-10)
arm_to("l", V(0.25, -0.75, -0.6), V(-0.35, -0.9, 0.15)); arm_to("r", V(-0.35, 0.05, -1), V(-0.15, -0.8, 0.3)); point_weapon("r", V(-0.1, -0.5, 0.85))
finish_pose(weapon_l=True); key(10)
for k in range(2):
    reset(); legs(0.32, 0.3, 0.1, 0.0, wide=0.13); twist(18); lean(6)
    arm_to("l", V(0.25, -0.75, -0.55), V(-0.35, -0.9, 0.2)); arm_to("r", V(-0.1, -0.7, -0.6), V(0.5, -0.7, 0.3)); point_weapon("r", V(0.75, -0.45, 0.35))
    finish_pose(weapon_l=True); key(16 + k * 6)
    reset(); legs(0.32, 0.3, 0.1, 0.0, wide=0.13); twist(18); lean(6)
    arm_to("l", V(0.25, -0.75, -0.55), V(-0.35, -0.9, 0.2)); arm_to("r", V(-0.15, -0.6, -0.7), V(0.4, -0.75, 0.45)); point_weapon("r", V(0.5, -0.5, 0.7))
    finish_pose(weapon_l=True); key(19 + k * 6)
for k, yaw in enumerate((30, -30)):
    storm_guard(); twist(yaw * 0.45); nod(0, yaw=yaw * 0.7); hips(0.02 if yaw > 0 else -0.02); key(34 + k * 12)
storm_guard(); key(66)
finish()

# ---- Block (reaction, 16 frames; the game plays it at 1.4x): he drops behind the shield, its face to the foe and its rim
# under his chin, gives a hand's breadth as the blow lands, and opens out again; the spear stays upright at his side.
new_action("Sig_Stormbearer_Block")
storm_guard(); key(0)
reset(); legs(0.36, 0.34, 0.16, -0.02, wide=0.14); twist(20); lean(10); nod(6)
arm_to("l", V(0.35, -0.86, -0.42), V(-0.65, -0.7, 0.0)); face_shield(V(0.1, -1, 0.05)); arm_to("r", V(-0.7, 0.3, -0.7), V(-0.75, 0.0, 0.2)); point_weapon("r", V(-0.35, 0.2, 0.95))
finish_pose(weapon_l=True); key(4)
reset(); legs(0.36, 0.38, 0.19, -0.07, wide=0.14); twist(12); lean(5); nod(8)
arm_to("l", V(0.4, -0.74, -0.55), V(-0.7, -0.65, 0.02)); face_shield(V(0.1, -1, 0.08)); arm_to("r", V(-0.7, 0.35, -0.7), V(-0.75, 0.05, 0.2)); point_weapon("r", V(-0.38, 0.22, 0.95))
finish_pose(weapon_l=True); key(7)
key(9)
storm_guard(); key(16)
finish()


legs = _legs
# ==================================================================== ILSABET (Legendary, comet flail, Flame)
# Heavy and fierce: big wind-ups, the flail's ball leads every swing (flail() aims the chain), slams that shake the ground.
# The carry (Flail rule in WEAPONS_INVENTORY.md: grip at the pommel end, handle out from her body, chain slack, no spin).
# WHERE it is held is set by the game's cameras, not by one view (L395): the battle camera (az 35, el 33), the battle
# gallery (90/33), the clip tour (55/33 and -125/33) and the hero page (20/8) all look at her, and a ball within half a
# metre of her lines up with her body from one of them wherever it hangs - except behind and to her right (120-165
# degrees round from her front, 0.5 m or more out). Forward it was drawn over her legs (gallery, tour front); out at her
# side over her knee (gallery); so: handle out and back, the ball trailing behind her right hip (real builds
# 50227469454, 50235406526; offline sweep il/screengap2). The mirrored battle angle (-35) hides it behind her.
ILS_GUARD = (V(-0.38, 0.12, -0.92), V(-0.6, 0.35, -0.72), V(-0.6, 0.62, 0.5))
# Lying down (death on her back, defeat on her front): the arm laid out to her right, the flail beyond her hand.
ILS_DOWN = (V(-1, 0.05, -0.1), V(-1, -0.15, 0.0), V(-0.85, -0.45, 0.0))
# Walking, running, kneeling (big hit, defeat): cocked higher and further back, so the ball hangs at chest height behind
# her right shoulder, above anything her legs reach (the striding rear leg kicked up through the low carry, gallery camera).
ILS_RUN = (V(-0.5, 0.62, -0.6), V(-0.5, 0.75, 0.42), V(-0.45, 0.8, 0.4))
def ils_guard(q=None, down=0.0, pose=None):
    g = pose or ILS_GUARD
    u, l, h = ((a.lerp(b, down)).normalized() for a, b in zip(g, ILS_DOWN)) if down > 0 else g
    if q is not None: u, l, h = q @ u, q @ l, q @ h
    arm_to("r", u, l); flail(h)

def ils_idle(breath=0.0):
    reset(); legs(0.3, 0.28, 0.08 + breath, 0.0, wide=0.12); twist(-8); lean(5)
    ils_guard()
    arm_to("l", V(0.25, -0.1, -1), V(0.1, -0.5, -0.8)); nod(-3)
    finish_pose(open_l=False); grip("l", 0.6)

# ---- Comet Lash (strike): the hammer heaved back high behind her, brought over and down at full reach (contact about
# 11/32), crashing low in front, then heaved back onto her shoulder.
new_action("Sig_Ilsabet_CometLash")
ils_idle(); key(0)
reset(); legs(0.3, 0.34, 0.12, -0.06, wide=0.12); twist(-36); lean(-10); nod(-8)
arm_to("r", V(-0.45, 0.55, 0.7), V(-0.2, 0.75, 0.6)); flail(V(0.0, 0.9, 0.0)); arm_to("l", V(0.85, 0.0, 0.2), V(0.7, -0.4, 0.4))       # free arm flung out: the two-handed pull crossed her face
finish_pose(open_l=False); grip("l", 0.6); key(4)
reset(); legs(0.55, 0.48, 0.16, 0.16, wide=0.12); twist(-8); lean(6); nod(-2)
arm_to("r", V(-0.85, -0.35, 0.45), V(-0.6, -0.5, 0.65)); flail(V(-0.3, 0.1, 0.95)); arm_to("l", V(0.65, -0.65, -0.3), V(0.45, -0.85, -0.2))
finish_pose(open_l=False); grip("l", 0.6); key(7)
reset(); legs(0.75, 0.6, 0.22, 0.34, wide=0.12); twist(22); lean(22)
arm_to("r", V(-0.1, -1, 0.1), V(0.0, -1, -0.05)); flail(V(0.0, -0.9, 0.3)); arm_to("l", V(0.1, -1, 0.1), V(-0.05, -1, -0.05))
finish_pose(weapon_l=True); key(9)                                                                       # contact
reset(); legs(0.85, 0.65, 0.4, 0.45, wide=0.12); twist(12); lean(40)
arm_to("r", V(-0.5, -0.5, -0.71), V(-0.45, -0.45, -0.77)); flail(V(-0.25, -0.15, -0.96)); arm_to("l", V(-0.25, -0.8, -0.55), V(-0.3, -0.75, -0.6))
finish_pose(weapon_l=True); key(15)
key(19)
reset(); legs(0.6, 0.5, 0.22, 0.25, wide=0.12); twist(-4); lean(18)
arm_to("r", V(-0.92, -0.15, 0.1), V(-0.75, 0.0, 0.62)); flail(V(-0.7, 0.2, 0.65)); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))   # heaved up and out to her right off the ground, not dragged past her legs
finish_pose(open_l=False); grip("l", 0.6); key(22)
reset(); legs(0.45, 0.4, 0.14, 0.12, wide=0.12); twist(-6); lean(10)
ils_guard(); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))
finish_pose(open_l=False); grip("l", 0.6); key(25)
ils_idle(); key(32)
finish()

# ---- Backswing (strike, chain hit 2): the flail whirled out to her right at waist height and swung flat across the
# foe at full reach (contact measured), the ball carrying on past her left side, then let down to her side.
new_action("Sig_Ilsabet_Backswing")
ils_idle(); key(0)
reset(); legs(0.3, 0.34, 0.16, -0.04, wide=0.13); twist(-40); lean(8)
arm_to("r", V(-0.9, 0.3, -0.3), V(-0.85, 0.45, -0.2)); flail(V(-0.6, 0.8, 0.0)); arm_to("l", V(0.3, -0.5, -0.8), V(-0.1, -0.85, -0.3))
nod(-4, yaw=-10); finish_pose(open_l=False); grip("l", 0.6); key(6)
reset(); legs(0.72, 0.58, 0.22, 0.34, wide=0.13); twist(18); lean(14)
arm_to("r", V(-0.15, -1, -0.05), V(0.05, -1, -0.05)); flail(V(0.2, -1, 0.0)); arm_to("l", V(0.5, 0.3, -0.8), V(0.3, 0.2, -0.95))
nod(-2); finish_pose(open_l=False); grip("l", 0.6); key(10)                                              # contact
reset(); legs(0.72, 0.58, 0.22, 0.36, wide=0.13); twist(38); lean(12)
arm_to("r", V(0.45, -0.8, -0.3), V(0.75, -0.55, -0.3)); flail(V(0.9, 0.3, -0.1)); arm_to("l", V(0.5, 0.35, -0.8), V(0.3, 0.25, -0.95))
finish_pose(open_l=False); grip("l", 0.6); key(14)
reset(); legs(0.45, 0.4, 0.14, 0.12, wide=0.12); twist(-4); lean(8)
ils_guard(); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))
finish_pose(open_l=False); grip("l", 0.6); key(22)
ils_idle(); key(32)
finish()

# ---- Meteor Ring (area, 2 hits): the hammer swung low behind, then round her in a full spin at arm's length (wave 1
# at 11), up and over into a ground slam (wave 2 at 22).
new_action("Sig_Ilsabet_MeteorRing")
ils_idle(); key(0)
reset(); crouch(0.2, 0.0, 0.14); twist(-40); lean(16)
arm_to("r", V(-0.8, 0.5, -0.35), V(-0.7, 0.7, -0.2)); flail(V(-0.4, 0.9, 0)); arm_to("l", V(-0.4, 0.4, -0.8), V(-0.6, 0.6, -0.5))
finish_pose(weapon_l=True); key(6)
for k, a in enumerate((60, 150, 240, 330)):
    reset(); legs(0.36, 0.36, 0.16, 0.0, wide=0.15); lean(-6)
    arm_to("r", V(-0.75, -0.65, 0.0), V(-0.6, -0.8, 0.05)); flail(V(-0.5, -0.85, 0.1)); arm_to("l", V(-0.6, -0.7, -0.05), V(-0.5, -0.85, 0.0))
    turn_body(a); finish_pose(weapon_l=True); key(9 + k * 2)                                              # wave 1 at 11
reset(); legs(0.36, 0.36, 0.06, 0.0, wide=0.15); lean(-14); nod(-12)
arm_to("r", V(-0.8, 0.15, 0.6), V(-0.6, 0.2, 0.78)); flail(V(-0.3, 0.6, 0.6)); arm_to("l", V(0.8, 0.15, 0.6), V(0.6, 0.2, 0.78))
finish_pose(weapon_l=True); key(18)
reset(); legs(0.75, 0.6, 0.42, 0.3, wide=0.15); lean(40); nod(4)
arm_to("r", V(-0.12, -0.68, -0.72), V(-0.05, -0.62, -0.78)); flail(V(-0.06, -0.25, -0.97)); arm_to("l", V(0.08, -0.85, -0.5), V(0.0, -0.8, -0.6))
finish_pose(weapon_l=True); key(22)                                                                      # wave 2
key(24)
reset(); legs(0.55, 0.5, 0.24, 0.1, wide=0.14); lean(18)
arm_to("r", V(-0.85, 0.3, 0.05), V(-0.65, 0.35, 0.62)); flail(V(-0.6, 0.45, 0.65)); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))   # heaved up and out to her right off the ground, not dragged past her legs
finish_pose(open_l=False); grip("l", 0.6); key(26)
reset(); legs(0.4, 0.38, 0.14, 0.05, wide=0.13); lean(10); ils_guard()
arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8)); finish_pose(open_l=False); grip("l", 0.6); key(34)
ils_idle(); key(42)
finish()

# ---- Starfall (ultimate, runs in): crouches with the hammer low, leaps high with it raised overhead, back arched like a
# drawn bow, and comes down like a comet: the hammer smashed into the ground before the target (impact 23/46, 0.77 s).
new_action("Sig_Ilsabet_Starfall")
ils_idle(); key(0)
reset(); crouch(0.3, 0.0, 0.12); lean(24); twist(-14)
arm_to("r", V(-0.3, 0.3, -0.9), V(-0.1, 0.5, -0.85)); flail(V(0, 0.8, -0.5)); arm_to("l", V(-0.1, 0.25, -0.95), V(-0.2, 0.45, -0.85))
finish_pose(weapon_l=True); key(7)
reset(); airborne(0.55, 0.1, 0.55); lean(-20); nod(-18)
arm_to("r", V(-0.15, 0.4, 0.9), V(0.05, 0.6, 0.8)); flail(V(0, 0.95, 0.2)); arm_to("l", V(0.15, 0.4, 0.9), V(-0.05, 0.6, 0.8))
finish_pose(weapon_l=True); key(13)
reset(); airborne(0.68, 0.25, 0.7); lean(-28); nod(-14)
arm_to("r", V(-0.12, 0.55, 0.8), V(0.0, 0.8, 0.55)); flail(V(0, 0.9, -0.3)); arm_to("l", V(0.12, 0.55, 0.8), V(0.0, 0.8, 0.55))
finish_pose(weapon_l=True); key(18)
reset(); airborne(0.35, 0.33, 0.5); lean(10); arm_to("r", V(-0.85, -0.45, 0.2), V(-0.55, -0.8, 0.15)); flail(V(-0.85, 0.2, 0.35)); arm_to("l", V(0.85, -0.45, 0.2), V(0.55, -0.8, 0.15))
finish_pose(weapon_l=True); key(21)
reset(); legs(0.85, 0.65, 0.44, 0.48, wide=0.14); lean(42); nod(6)
arm_to("r", V(-0.1, -0.75, -0.65), V(-0.05, -0.65, -0.76)); flail(V(-0.06, -0.25, -0.97)); arm_to("l", V(0.1, -0.95, -0.3), V(0.0, -0.85, -0.5))
finish_pose(weapon_l=True); key(23)                                                                      # impact
key(25)
reset(); legs(0.6, 0.5, 0.24, 0.25, wide=0.13); lean(20)
arm_to("r", V(-0.92, -0.15, 0.1), V(-0.75, 0.0, 0.62)); flail(V(-0.7, 0.2, 0.65)); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))   # heaved up and out to her right off the ground, not dragged past her legs
finish_pose(open_l=False); grip("l", 0.6); key(28)
reset(); legs(0.45, 0.4, 0.16, 0.15, wide=0.13); lean(12); twist(-6)
ils_guard(); arm_to("l", V(0.3, -0.2, -0.95), V(0.1, -0.5, -0.8))
finish_pose(open_l=False); grip("l", 0.6); key(37)
ils_idle(); key(46)
finish()

# ---- Victory (held): the flail swung up and out, then held out at her right side with the ball hanging, left fist on her hip,
# weight on one leg, chin up.
new_action("Sig_Ilsabet_Win")
ils_idle(); key(0)
reset(); legs(0.3, 0.28, 0.1, 0.0, wide=0.12); twist(-12); lean(6)
arm_to("r", V(-0.75, -0.3, -0.35), V(-0.6, -0.5, 0.2)); flail(V(-0.5, -0.2, -0.7)); arm_to("l", V(0.3, -0.2, -0.9), V(0.1, -0.5, -0.8))
finish_pose(open_l=False); grip("l", 0.6); key(3)                                                         # already rising
reset(); legs(0.3, 0.28, 0.12, 0.0, wide=0.12); twist(-20); lean(8)
arm_to("r", V(-0.9, 0.2, 0.0), V(-0.7, 0.3, 0.6)); flail(V(-0.7, 0.3, 0.6)); arm_to("l", V(0.3, -0.2, -0.9), V(0.1, -0.5, -0.8))
finish_pose(open_l=False); grip("l", 0.6); key(9)
reset(); narrow(0.0, sway=0.03); tilt(-5); lean(-3); nod(-10, yaw=-6)
arm_to("r", V(-0.8, 0.45, -0.1), V(-0.6, 0.55, 0.55)); flail(V(-0.5, 0.55, 0.65)); hip_hand("l")     # held well out at her side, handle up and out, the ball hanging from its tip clear of her leg
finish_pose(open_l=False); key(20)
reset(); narrow(0.0, sway=0.036); tilt(-6); lean(-3); nod(-11, yaw=-7)
arm_to("r", V(-0.8, 0.45, -0.08), V(-0.6, 0.55, 0.57)); flail(V(-0.48, 0.55, 0.68)); hip_hand("l")
finish_pose(open_l=False); key(40)
finish()

# ---- Flourish: the flail whirled twice in an upright wheel out at her right side, then let down to her side (a circle
# before her crossed the ball over her left thigh, real build 50235406526).
new_action("Sig_Ilsabet_Flourish")
ils_idle(); key(0)
for k in range(9):                          # two circles: up, out, down, in ... (frames 6..38), the ball clear in front of her
    ang = math.radians(k * 90)
    reset(); legs(0.3, 0.28, 0.09, 0.0, wide=0.12); twist(-10); lean(3)
    arm_to("r", V(-0.65, 0.5, -0.55), V(-0.6, 0.55, 0.55)); flail(V(-0.64, 0.77, 0) * 0.45 + (V(-0.77, -0.64, 0) * math.sin(ang) + V(0, 0, 1) * math.cos(ang)) * 0.9)
    arm_to("l", V(0.25, -0.1, -1), V(0.1, -0.5, -0.8)); nod(-6, yaw=-8); finish_pose(open_l=False); grip("l", 0.6); key(6 + k * 4)
reset(); legs(0.3, 0.28, 0.09, 0.0, wide=0.12); twist(-4); lean(4)
ils_guard(); arm_to("l", V(0.25, -0.1, -1), V(0.1, -0.5, -0.8)); nod(-4)
finish_pose(open_l=False); grip("l", 0.6); key(48)
ils_idle(); key(56)
finish()


# ==================================================================== KAELITH (Legendary, shadow staff, Hp)
def narrow(drop=0.0, sway=0.0, **kw): _narrow(min(drop, 0.004), sway, **kw)   # her gown too (see Seraphine)
# A shadow queen in a long gown with great bat wings: regal, slow, the gestures large and deliberate. Her long staff is in
# her right hand and is aimed on every pose (upright at rest, its head at the foe on a release), never across her body.
# Her wings carry no bones, so they cannot flare (a model change, not a clip one).
def kae_idle(sway=0.0):
    reset(); narrow(0.02, sway); lean(-2); nod(-4)
    arm_to("r", V(-0.8, 0.1, -0.7), V(-0.72, -0.12, 0.2)); point_weapon("r", V(-0.12, 0.1, 1))   # out at her side: in front of her shoulder the shaft crossed her face
    arm_to("l", V(0.25, -0.05, -1), V(0.1, -0.35, -0.95))
    finish_pose(weapon_r=True); open_hand("l", 0.35)

# ---- Shadow Orb (attack, drain): the staff drawn back and up, its head swung down at the foe (release 11), then she
# pulls it back upright toward her chest as she draws the life out (the drain).
new_action("Sig_Kaelith_ShadowOrb")
kae_idle(); key(0)
reset(); narrow(0.03, sway=-0.015); twist(-18); lean(-6); arm_to("r", V(-0.6, 0.25, -0.2), V(-0.3, -0.2, 0.95)); point_weapon("r", V(-0.1, 0.45, 0.9))
arm_to("l", V(0.45, -0.6, -0.55), V(0.2, -0.9, -0.1)); nod(-6, yaw=-8); finish_pose(); open_hand("l", 0.3); key(6)
reset(); narrow(0.035, sway=0.0); twist(-2); lean(1); arm_to("r", V(-0.85, -0.3, -0.3), V(-0.65, -0.65, 0.3)); point_weapon("r", V(-0.75, -0.45, 0.45))
arm_to("l", V(0.45, -0.3, -0.75), V(0.2, -0.5, -0.6)); nod(-4, yaw=6); finish_pose(); open_hand("l", 0.25); key(9)          # the swing comes round her right side, clear of her face
reset(); narrow(0.04, sway=0.015); twist(14); lean(8); arm_to("r", V(-0.35, -0.95, 0.05), V(-0.2, -1, 0.15)); point_weapon("r", V(-0.05, -1, 0.3))
arm_to("l", V(0.45, 0.2, -0.85), V(0.2, 0.0, -1)); nod(0); finish_pose(); open_hand("l", 0.2); key(11)          # release
reset(); narrow(0.03); twist(6); lean(2); arm_to("r", V(-0.85, 0.0, -0.55), V(-0.75, -0.2, 0.35)); point_weapon("r", V(-0.18, 0.08, 1))
arm_to("l", V(0.3, -0.7, -0.6), V(-0.4, -0.75, 0.4)); nod(-6); finish_pose(); open_hand("l", 0.6); key(18)       # the drain: left hand claws in
kae_idle(); key(30)
finish()

# ---- Night Regalia (taunt + regeneration on herself): the staff raised high in a wide V with her free arm, chest out,
# chin raised in challenge (release 11).
new_action("Sig_Kaelith_Regalia")
kae_idle(); key(0)
reset(); narrow(0.05); lean(8); nod(12); arm_to("r", V(-0.85, 0.05, -0.55), V(-0.78, -0.12, 0.3)); point_weapon("r", V(-0.2, 0.08, 1))
arm_to("l", V(0.4, -0.6, -0.7), V(-0.4, -0.7, 0.3)); finish_pose(); open_hand("l", 0.4); key(6)
reset(); narrow(0.0, toes=0.04); lean(-12); nod(-16); arm_to("r", V(-0.85, 0.05, 0.6), V(-0.68, 0.05, 0.8)); point_weapon("r", V(-0.3, 0.05, 1))
arm_to("l", V(0.8, -0.2, 0.7), V(0.6, -0.2, 0.9)); finish_pose(); open_hand("l", 0.2); key(11)                   # release
reset(); narrow(0.0, toes=0.035); lean(-10); nod(-14); arm_to("r", V(-0.86, 0.05, 0.55), V(-0.7, 0.05, 0.76)); point_weapon("r", V(-0.3, 0.05, 1))
arm_to("l", V(0.8, -0.18, 0.65), V(0.62, -0.18, 0.85)); finish_pose(); open_hand("l", 0.2); key(22)
kae_idle(); key(36)
finish()

# ---- Eclipse Tide (area ultimate, drain): the staff raised high in both hands, head back; swung down at her side, hands
# in front of her hips; then the staff thrust out at the foes, her free hand flung open (release 20/48, 0.67 s), and
# the free hand clawing back as the tide drains them; the staff returns upright.
new_action("Sig_Kaelith_EclipseTide")
kae_idle(); key(0)
reset(); narrow(0.0, toes=0.02); lean(-6); nod(-8); arm_to("r", V(-0.95, -0.1, 0.1), V(-0.8, -0.1, 0.55)); point_weapon("r", V(-0.3, 0.0, 1))
arm_to("l", V(0.4, -0.1, -0.9), V(0.2, -0.4, -0.85)); finish_pose(); open_hand("l", 0.3); key(4)
reset(); narrow(0.0, toes=0.05); lean(-14); nod(-22); arm_to("r", V(-0.82, 0.08, 0.6), V(-0.62, 0.08, 0.82)); point_weapon("r", V(-0.2, 0.1, 1))
arm_to("l", V(0.82, 0.08, 0.6), V(0.55, 0.1, 0.86)); finish_pose(); open_hand("l", 0.25); key(9)          # both arms wide and high, clear of her face from either side
reset(); narrow(0.02, toes=0.02); lean(-4); nod(-12); arm_to("r", V(-0.98, 0.1, -0.05), V(-0.9, 0.05, 0.15)); point_weapon("r", V(-0.75, 0.2, 0.6))
arm_to("l", V(0.85, -0.2, 0.0), V(0.75, -0.5, 0.1)); finish_pose(); open_hand("l", 0.3); key(13)
reset(); narrow(0.03); lean(4); nod(-6); arm_to("r", V(-0.55, -0.45, -0.7), V(-0.3, -0.85, -0.3)); point_weapon("r", V(-0.7, -0.2, 0.7))
arm_to("l", V(0.45, -0.5, -0.7), V(0.2, -0.85, -0.3)); finish_pose(); open_hand("l", 0.4); key(16)
reset(); narrow(0.06); lean(14); nod(-2); arm_to("r", V(-0.3, -0.95, -0.1), V(-0.15, -1, 0.0)); point_weapon("r", V(-0.1, -1, 0.15))
arm_to("l", V(0.6, -0.8, -0.1), V(0.55, -0.85, 0.05)); finish_pose(); open_hand("l", 0.1); key(20)                # release
reset(); narrow(0.07); lean(16); nod(0); arm_to("r", V(-0.28, -0.96, -0.05), V(-0.13, -1, 0.05)); point_weapon("r", V(-0.05, -1, 0.1))
arm_to("l", V(0.5, -0.85, 0.0), V(0.3, -0.9, 0.2)); finish_pose(); open_hand("l", 0.3); key(24)                    # pushed further: the tide rolls out
reset(); narrow(0.06); lean(12); nod(-4); arm_to("r", V(-0.3, -0.92, -0.15), V(-0.15, -0.98, 0.05)); point_weapon("r", V(-0.1, -0.95, 0.3))
arm_to("l", V(0.55, -0.7, -0.4), V(-0.2, -0.8, 0.35)); finish_pose(); open_hand("l", 0.65); key(28)
reset(); narrow(0.05); lean(8); nod(-5); arm_to("r", V(-0.85, -0.35, -0.3), V(-0.65, -0.6, 0.3)); point_weapon("r", V(-0.75, -0.4, 0.5))
arm_to("l", V(0.45, -0.75, -0.5), V(-0.35, -0.75, 0.4)); finish_pose(); open_hand("l", 0.62); key(32)                # the staff comes back up round her right side, clear of her face
reset(); narrow(0.04); lean(4); nod(-6); arm_to("r", V(-0.88, 0.0, -0.45), V(-0.78, -0.2, 0.3)); point_weapon("r", V(-0.25, 0.08, 1))
arm_to("l", V(0.35, -0.75, -0.55), V(-0.5, -0.65, 0.45)); finish_pose(); open_hand("l", 0.6); key(37)
reset(); narrow(0.03); lean(0); nod(-5); arm_to("r", V(-0.84, 0.06, -0.6), V(-0.75, -0.15, 0.25)); point_weapon("r", V(-0.16, 0.1, 1))
arm_to("l", V(0.3, -0.1, -1), V(0.1, -0.4, -0.9)); finish_pose(); open_hand("l", 0.35); key(43)
kae_idle(); key(48)
finish()

# ---- Victory (held): one hand on her hip, the staff raised high out to her right, looking down her nose at the fallen.
new_action("Sig_Kaelith_Win")
kae_idle(); key(0)
reset(); narrow(0.0, sway=-0.03); tilt(5); lean(-6); nod(10, yaw=12, roll=6)
arm_to("r", V(-0.84, 0.06, 0.55), V(-0.68, 0.04, 0.76)); point_weapon("r", V(-0.2, 0.06, 1)); hip_hand("l"); finish_pose(open_l=False); key(16)
reset(); narrow(0.0, sway=-0.034); tilt(5.5); lean(-6); nod(11, yaw=13, roll=7)
arm_to("r", V(-0.84, 0.06, 0.55), V(-0.68, 0.04, 0.76)); point_weapon("r", V(-0.2, 0.06, 1)); hip_hand("l"); finish_pose(open_l=False); key(40)
finish()

# ---- Flourish: the staff held upright before her, its head at eye level, turned slowly in her fingers as she gazes
# into it, then lowered.
new_action("Sig_Kaelith_Flourish")
kae_idle(); key(0)
reset(); narrow(0.02, 0.008); lean(-1); nod(-5, yaw=-6); arm_to("r", V(-0.7, -0.55, -0.55), V(-0.5, -0.8, 0.0)); point_weapon("r", V(-0.8, -0.45, 0.4))
arm_to("l", V(0.2, -0.45, -0.75), V(-0.2, -0.6, 0.0)); finish_pose(); open_hand("l", 0.3); key(6)        # brought round low and tilted out, then raised before her: never across her face
for k, d in enumerate((0, 90, 180)):
    reset(); narrow(0.02, 0.015 + 0.003 * k); tilt(-3); lean(-2); nod(-6 + 2 * k, yaw=-12, roll=-6)
    arm_to("r", V(-0.25, -0.85, -0.3), V(0.05, -0.75, 0.65)); point_weapon("r", V(0, -0.1, 1)); spin_held("r", d)
    arm_to("l", V(0.15, -0.85, -0.25), V(-0.45, -0.55, 0.7)); finish_pose(); open_hand("l", 0.25); key(14 + k * 11)
reset(); narrow(0.02, 0.008); lean(-1); nod(-5, yaw=-4); arm_to("r", V(-0.7, -0.55, -0.55), V(-0.5, -0.8, 0.0)); point_weapon("r", V(-0.8, -0.45, 0.4))
arm_to("l", V(0.2, -0.45, -0.75), V(-0.2, -0.6, 0.0)); finish_pose(); open_hand("l", 0.3); key(48)
kae_idle(); key(56)
finish()

# Her rebuilt staff (regen-a) is rigid on hand_r along the fist's index-to-pinky line, like every weapon here, so it stands
# upright only where a clip aims it. The shared walk, hits and defeat swing it level or bury it in the floor, so she
# gets her own (all gown-safe: feet under the hips, knees together).

# ---- Dusk Reach (basic attack, 20 frames like a quick cast): the staff stays planted upright at her side; her free hand
# draws back to her ribs, gathering, then is flung out at the foe, fingers spread (release 9/20, the caster beat 0.45),
# held a moment, and withdrawn. The shared cast laid her staff level like a lance (regen-a's motion review).
new_action("Sig_Kaelith_DuskReach")
kae_idle(); key(0)
reset(); narrow(0.04, sway=0.012); twist(16); lean(-4); nod(-5, yaw=-10)
arm_to("r", V(-0.8, 0.1, -0.7), V(-0.72, -0.12, 0.2)); point_weapon("r", V(-0.12, 0.1, 1))
arm_to("l", V(0.7, 0.45, -0.6), V(0.05, -0.75, 0.2)); finish_pose(); open_hand("l", 0.7); key(5)
reset(); narrow(0.05, sway=-0.012); twist(-18); lean(8); nod(-3, yaw=10)
arm_to("r", V(-0.8, 0.1, -0.7), V(-0.72, -0.12, 0.2)); point_weapon("r", V(-0.12, 0.1, 1))
arm_to("l", V(0.3, -0.95, -0.12), V(0.12, -1, 0.02)); finish_pose(); open_hand("l", 0.05); key(9)                      # release
reset(); narrow(0.05, sway=-0.01); twist(-16); lean(7); nod(-4, yaw=9)
arm_to("r", V(-0.8, 0.1, -0.7), V(-0.72, -0.12, 0.2)); point_weapon("r", V(-0.12, 0.1, 1))
arm_to("l", V(0.32, -0.94, -0.16), V(0.14, -1, 0.05)); finish_pose(); open_hand("l", 0.15); key(12)
kae_idle(); key(20)
finish()

# ---- Glide (run and walk): short gliding steps under the gown, the staff carried upright at her side and planted with
# each step's rhythm, the free hand low and open. 40 frames like the shared walk (two steps, loops).
new_action("Sig_Kaelith_Glide")
for k, s in enumerate((1, 0, -1, 0, 1)):
    reset(); move("pelvis", Vector((0.012 * s, 0, 0.012 if s == 0 else -0.004)))
    feet(l=(0.0, -0.13 * s), r=(0.0, 0.13 * s)); lean(2); twist(-4 * s); nod(-4, yaw=2 * s)
    arm_to("r", V(-0.8, 0.12 - 0.04 * s, -0.7), V(-0.72, -0.1 - 0.04 * s, 0.2)); point_weapon("r", V(-0.12, 0.12 - 0.03 * s, 1))
    arm_to("l", V(0.25, -0.05 + 0.12 * s, -1), V(0.12, -0.35 + 0.15 * s, -0.95))
    finish_pose(); open_hand("l", 0.35); key(k * 10)
finish()

# ---- Hit (light): a flinch back from the chest, the staff kept upright, the free hand up to ward. 10 frames.
new_action("Sig_Kaelith_Hit")
kae_idle(); key(0)
reset(); narrow(0.03); lean(-10); nod(-12, yaw=8)
arm_to("r", V(-0.8, 0.22, -0.65), V(-0.75, 0.0, 0.25)); point_weapon("r", V(-0.22, 0.22, 1))
arm_to("l", V(0.45, -0.6, -0.6), V(-0.1, -0.8, 0.55)); finish_pose(); open_hand("l", 0.15); key(3)   # struck
kae_idle(); key(10)
finish()

# ---- Big hit: thrown back a half step, she catches herself on the staff (planted beside her right foot, upright),
# head turned away, then straightens. 14 frames.
new_action("Sig_Kaelith_BigHit")
kae_idle(); key(0)
reset(); move("pelvis", Vector((0, 0.05, -0.002))); feet(l=(0.0, 0.04), r=(0.0, 0.1)); lean(-14); tilt(-6); nod(-16, yaw=18, roll=-8)
arm_to("r", V(-0.8, 0.25, -0.65), V(-0.75, 0.02, 0.2)); point_weapon("r", V(-0.24, 0.24, 1))
arm_to("l", V(0.7, 0.1, -0.5), V(0.5, -0.2, 0.2)); finish_pose(); open_hand("l", 0.1); key(4)         # struck
reset(); move("pelvis", Vector((0, 0.045, -0.002))); feet(l=(0.0, 0.03), r=(0.0, 0.08)); lean(6); tilt(-3); nod(10, yaw=8)
arm_to("r", V(-0.82, 0.08, -0.65), V(-0.74, -0.1, 0.2)); point_weapon("r", V(-0.15, 0.12, 1))
arm_to("l", V(0.4, -0.3, -0.85), V(0.15, -0.6, -0.6)); finish_pose(); open_hand("l", 0.3); key(9)    # leaning on the staff
kae_idle(); key(14)
finish()

# ---- Defeat (held, PvP losses): she sags and bows over, upright on her feet (a deep knee bend put her knees through the gown), her right hand hanging on the planted
# staff at her side, the free hand in her lap, head bowed. Held from frame 46 (the shared defeat lasts 66 frames).
new_action("Sig_Kaelith_Defeat")
kae_idle(); key(0)
reset(); narrow(0.08); lean(10); nod(14)
arm_to("r", V(-0.82, 0.02, -0.62), V(-0.74, -0.15, 0.3)); point_weapon("r", V(-0.12, 0.05, 1))
arm_to("l", V(0.3, -0.3, -0.9), V(0.1, -0.5, -0.8)); finish_pose(); open_hand("l", 0.3); key(16)      # the strength goes
reset(); narrow(0.07, sway=-0.02); lean(26); tilt(4); nod(26, yaw=-6)
arm_to("r", V(-0.85, -0.12, -0.35), V(-0.72, -0.25, 0.5)); point_weapon("r", V(-0.1, 0.0, 1))
arm_to("l", V(0.2, -0.6, -0.8), V(-0.35, -0.6, -0.7)); finish_pose(); open_hand("l", 0.4); key(36)    # sinking onto the staff
reset(); narrow(0.08, sway=-0.025); lean(30); tilt(5); nod(32, yaw=-8, roll=4)
arm_to("r", V(-0.85, -0.14, -0.32), V(-0.72, -0.27, 0.53)); point_weapon("r", V(-0.1, 0.0, 1))
arm_to("l", V(0.2, -0.62, -0.78), V(-0.37, -0.6, -0.7)); finish_pose(); open_hand("l", 0.45); key(46)
key(66)                                                                                                  # held
finish()


# ==================================================================== WYNN (Rare archer, a falcon on his left shoulder)
narrow = _narrow
# Rebuilt model (regen-a, claude/regen-a-5be3d7 @e5ab68f4): the bow is rigid in his RIGHT hand (its long axis along the
# fist's index-to-pinky line, 1.05 m), the falcon perches upright on his LEFT pauldron (rigid on clavicle_l), so it reads in
# every shared clip and his left hand is free. He draws short, to the chest, so the draw hand stays clear of the bird beside
# his head. Signature touches (ACTION_SETS.md, Rare): his own idle (an easy archer's stance, a glance to his bird) and his
# own shot (draw and loose); a victory too. Moves, hits and deaths stay shared.
def bow_aim(d):  # the bow's long axis runs along the fist's index-to-pinky line, like the other weapons (measured: 1.05 m)
    point_weapon("r", d)

def wynn_idle(breath=0.0, sway=0.0, look=14.0):
    reset(); legs(0.14, 0.12, 0.006, 0.0, wide=0.06); hips(sway, 0, 0); lean(3 - breath * 0.4); twist(-6)
    arm_to("l", V(0.35, 0.05, -1), V(0.05, -0.55, -0.85)); grip("l", 0.35)               # free hand easy at his belt
    arm_to("r", V(-0.3, 0.05, -1), V(-0.15, -0.4, -0.9)); bow_aim(V(-0.15, -0.35, 1))
    nod(-3, yaw=look)                                                                   # a look to the bird on his shoulder
    finish_pose(weapon_r=True, open_l=False)

# ---- Idle (loop, 2 s): an easy archer's stance, weight rocking, a turn of the head to the falcon on his shoulder and out.
new_action("Sig_Wynn_Idle")
wynn_idle(); key(0)
wynn_idle(2.0, 0.012, 30); key(15)
wynn_idle(3.0, 0.0, 6); key(30)
wynn_idle(1.5, -0.012, -16); key(45)
wynn_idle(); key(60)
finish()

# ---- Loose (his shot): the bow raised and turned upright at arm's length toward the foe, the left hand drawing the
# string short to his chest (well below the bird on his shoulder), a held beat of tension, the release (11-12): the
# draw hand flicks out and back, the bow arm kicks, and he settles.
new_action("Sig_Wynn_Loose")
wynn_idle(); key(0)
reset(); legs(0.28, 0.26, 0.035, 0.02, wide=0.09); twist(-14); lean(2)
arm_to("r", V(-0.25, -0.95, 0.1), V(-0.15, -1, 0.1)); bow_aim(V(0, -0.15, 1))
arm_to("l", V(0.55, -0.75, -0.4), V(-0.2, -0.98, 0.0)); nod(-2, yaw=-6)
finish_pose(weapon_r=True, open_l=False); grip("l", 0.7); key(6)
reset(); legs(0.32, 0.3, 0.045, 0.02, wide=0.09); twist(-22); lean(1)
arm_to("r", V(-0.18, -1, 0.12), V(-0.1, -1, 0.12)); bow_aim(V(0, -0.1, 1))
arm_to("l", V(0.6, -0.5, -0.62), V(-0.3, -0.95, 0.0)); nod(-2, yaw=-8)
finish_pose(weapon_r=True, open_l=False); grip("l", 0.7); key(10)                                         # full draw
reset(); legs(0.32, 0.3, 0.05, 0.0, wide=0.09); twist(-12); lean(-2)
arm_to("r", V(-0.2, -0.98, 0.2), V(-0.12, -0.95, 0.28)); bow_aim(V(0, 0.1, 1))
arm_to("l", V(0.85, 0.1, -0.45), V(0.7, -0.7, 0.05)); nod(-4, yaw=-4)
finish_pose(weapon_r=True, open_l=False); open_hand("l", 0.15); key(12)                                   # release: fingers open
reset(); legs(0.24, 0.22, 0.035, 0.0, wide=0.08); twist(-8); lean(1)
arm_to("r", V(-0.25, -0.8, -0.45), V(-0.15, -0.7, -0.6)); bow_aim(V(-0.1, -0.5, 0.85)); arm_to("l", V(0.45, -0.05, -0.9), V(0.15, -0.55, -0.8))
nod(-3, yaw=4); finish_pose(weapon_r=True, open_l=False); grip("l", 0.4); key(18)
wynn_idle(); key(28)
finish()

# ---- Victory (held): the bow raised high through the front, his free fist set on his hip, head turned to his falcon,
# a small breath and a look back out over the field.
new_action("Sig_Wynn_Win")
wynn_idle(); key(0)
reset(); legs(0.21, 0.19, 0.03, 0.0, wide=0.09); lean(-1); nod(-4, yaw=10)
arm_to("r", V(-0.95, -0.15, 0.1), V(-0.8, -0.2, 0.5)); bow_aim(V(-0.45, 0.0, 0.9)); arm_to("l", V(0.45, 0.0, -0.9), V(0.1, -0.5, -0.85))
finish_pose(weapon_r=True, open_l=False); grip("l", 0.5); key(8)      # raised round his side, clear of his face
def wynn_win(look, bob):
    reset(); legs(0.2, 0.18, 0.02 + bob * 0.004, 0.0, wide=0.09); hips(0.02, 0, 0); lean(-4 - bob * 0.5); nod(-10 + abs(look) * 0.1, yaw=look)
    arm_to("r", V(-0.72, 0.0, 0.7), V(-0.5, 0.0, 0.88)); bow_aim(V(-0.3, 0.05, 1)); hip_hand("l")
    finish_pose(weapon_r=True, open_l=False)
wynn_win(14, 0); key(14)
wynn_win(36, 1.0); key(24)
wynn_win(20, 0.4); key(32)
wynn_win(28, 0.8); key(40)
finish()

# ---- A held arm through the shared clips (first built for Wynn's falcon on the fist). Each shared clip is copied frame by frame, every bone as the original, except the left arm, which is
# re-posed into the falconer hold in the body's facing - so feet, hips and the reaction itself are untouched.
def chest_yaw_q():
    fwd = (mw @ arm.pose.bones["spine_03"].matrix).to_quaternion() @ (mw @ arm.pose.bones["spine_03"].bone.matrix_local).to_quaternion().inverted() @ Vector((0, -1, 0))
    fwd.z = 0
    if fwd.length < 1e-4: return Quaternion()
    return Vector((0, -1, 0)).rotation_difference(fwd.normalized())

def falconer_layer(src, name, arms=None, plant=True):
    sa = next((a for a in existing if a.name == src), None)
    if sa is None: print("[hero-clips] no source clip", src, flush=True); return
    f0, f1 = int(sa.frame_range[0]), int(sa.frame_range[1])
    act = new_action(name)
    curves = {}
    for fc in sa.fcurves:
        mt = re.match(r'pose\.bones\["(.+)"\]\.(rotation_quaternion|location|scale)$', fc.data_path)
        if mt: curves[(mt.group(1), mt.group(2), fc.array_index)] = fc
    for f in range(f0, f1 + 1):
        # read the shared clip's own curves (a scene re-evaluation after an action switch kept the last pose)
        reset()
        for pb in arm.pose.bones:
            q = [curves[(pb.name, "rotation_quaternion", i)].evaluate(f) if (pb.name, "rotation_quaternion", i) in curves else pb.rotation_quaternion[i] for i in range(4)]
            pb.rotation_quaternion = Quaternion(q)
            if any((pb.name, "location", i) in curves for i in range(3)):
                pb.location = Vector([curves[(pb.name, "location", i)].evaluate(f) if (pb.name, "location", i) in curves else 0.0 for i in range(3)])
        upd()
        # held in the body's facing, not the chest's: the shared jog swings the chest enough to carry the bird across it
        if arms: arms()
        else:
            aim("upperarm_l", V(0.75, -0.45, -0.5)); aim("lowerarm_l", V(0.45, -0.9, 0.02))
            point_weapon("l", V(0.15, 0, 1)); grip("l", 0.8)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "pelvis": pb.keyframe_insert("location", frame=f, group=pb.name)
    finish(plant=plant)

# Zephyrine's run: the shared jog's own legs (her first keyed run lifted her feet 3 cm and slid), low and leaning, both
# katanas swept back and down behind her hips, edges trailing, so no fist ever pumps a blade up past her face (the shared
# jog did, side on, with her rebuilt blades). The arms swing only a little from the shoulder, with the stride.
def zep_run_arms():
    s = max(-1.0, min(1.0, (head("foot_r").y - head("foot_l").y) / 0.9))
    lean(8); nod(-6)
    arm_to("r", V(-0.32, 0.42 - 0.12 * s, -0.85), V(-0.2, 0.75 - 0.1 * s, -0.62)); point_weapon("r", V(-0.3, 0.85, -0.45))
    arm_to("l", V(0.32, 0.42 + 0.12 * s, -0.85), V(0.2, 0.75 + 0.1 * s, -0.62)); point_weapon("l", V(0.3, 0.85, -0.45))
    grip("r"); grip("l")
falconer_layer("Jog_Fwd_Loop", "Sig_Zephyrine_Run", zep_run_arms, plant=False)

# Ilsabet's flail through the shared move, hit and death clips: the same copy, with her right arm re-posed into the guard
# (ILS_GUARD) - in the body's facing for the walk, run and hits (the shared walk swung the hand by her thigh and the ball
# between her knees), in the chest's own frame for the fall (so the flail goes down with her, out to her side, never
# over her face).
def ils_layer(src, name, chest=False, pose=None, still=False):
    sa = next((a for a in existing if a.name == src), None)
    if sa is None: print("[hero-clips] no source clip", src, flush=True); return
    f0, f1 = int(sa.frame_range[0]), int(sa.frame_range[1])
    new_action(name)
    curves = {}
    for fc in sa.fcurves:
        mt = re.match(r'pose\.bones\["(.+)"\]\.(rotation_quaternion|location|scale)$', fc.data_path)
        if mt: curves[(mt.group(1), mt.group(2), fc.array_index)] = fc
    for f in range(f0, f1 + 1):
        reset()
        for pb in arm.pose.bones:
            pb.rotation_quaternion = Quaternion([curves[(pb.name, "rotation_quaternion", i)].evaluate(f) if (pb.name, "rotation_quaternion", i) in curves else pb.rotation_quaternion[i] for i in range(4)])
            if any((pb.name, "location", i) in curves for i in range(3)):
                pb.location = Vector([curves[(pb.name, "location", i)].evaluate(f) if (pb.name, "location", i) in curves else 0.0 for i in range(3)])
        upd()
        down = 0.0
        if chest:
            sp = arm.pose.bones["spine_03"]
            q = (mw @ sp.matrix).to_quaternion() @ (mw @ sp.bone.matrix_local).to_quaternion().inverted()
            z = head("spine_03").z
            if f == f0: z0 = z
            t = min(1.0, max(0.0, ((z0 - z) / z0 - 0.4) / 0.3)); down = t * t * (3 - 2 * t)   # laid out as her chest comes down past kneeling height (kneeling drops it about 40%: blended earlier, the ball lay at her knees)
            q = chest_yaw_q().slerp(q, down)   # upright (kneeling) she keeps the carry of her stance; only lying down does it turn with her chest
        else:
            q = None if still else chest_yaw_q()
        ils_guard(q, down, pose); grip("r", 1.0)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "pelvis": pb.keyframe_insert("location", frame=f, group=pb.name)
    finish(plant=False)   # the shared clip's own feet, untouched

ils_layer("Walk_Loop", "Sig_Ilsabet_Walk", pose=ILS_RUN, still=True)
ils_layer("Jog_Fwd_Loop", "Sig_Ilsabet_Run", pose=ILS_RUN, still=True)
ils_layer("Hit_Chest", "Sig_Ilsabet_Hit")
ils_layer("Hit_Kneel", "Sig_Ilsabet_BigHit", pose=ILS_RUN, still=True)
ils_layer("Hit_Head", "Sig_Ilsabet_HitHead")
ils_layer("Death01", "Sig_Ilsabet_Death", chest=True)
ils_layer("Spell_Simple_Enter", "Sig_Ilsabet_Support", still=True)   # the free hand casts; the shared clip hung the flail arm straight down
ils_layer("Spell_Simple_Shoot", "Sig_Ilsabet_Shoot", still=True)
ils_layer("Defeat_Slump", "Sig_Ilsabet_Defeat", chest=True, pose=ILS_RUN)

# Not used now: regen-a moved Wynn's falcon to his shoulder (e5ab68f4), so the shared move and hit clips read as they are.
# Kept as the tool for any hero whose prop needs a held arm through the shared clips.

# ==================================================================== KETTLE (Common gravedigger, two long grave hooks)
# A model fix, not a tier upgrade (ACTION_SETS: Commons share; a model that cannot wear the shared clips gets its own): on
# remodel-b's Kettle (aaa/kettle-portrait) the shared hunched idle hid his face under his tall hat, and the reverse-grip
# guard and slash put a hook behind his head and the shafts inside his sleeves. Both hooks run along the fist's index-to-pinky
# line (measured, about 0.64 m). Here his head stays up, the hooks are held forward, out from his body, and never pass behind
# his head or along his forearms.
def kettle_idle(breath=0.0, sway=0.0):
    reset(); legs(0.24, 0.22, 0.06, 0.0, wide=0.1); hips(sway, 0, 0); lean(-4 - breath * 0.4); nod(-8 - breath * 0.5)   # chest up, chin up: his face under the brim
    arm_to("r", V(-0.3, -0.55, -0.8), V(-0.15, -0.95, 0.2)); point_weapon("r", V(-0.25, -0.75, 0.6))
    arm_to("l", V(0.3, -0.55, -0.8), V(0.15, -0.95, 0.2)); point_weapon("l", V(0.25, -0.75, 0.6))
    finish_pose(weapon_l=True)

# ---- Idle (loop, 2 s; also his ready stance): head up, both hooks held forward and angled out, a slow sway and breath.
new_action("Sig_Kettle_Idle")
kettle_idle(); key(0)
kettle_idle(2.0, 0.012); nod(0, yaw=8); key(15)
kettle_idle(3.0, 0.0); key(30)
kettle_idle(1.5, -0.012); nod(0, yaw=-8); key(45)
kettle_idle(); key(60)
finish()

# ---- Hook Slash (his strike, Grave Hook): both hooks cocked up and out beside his hat, the right hook swept down and across
# his front at full reach with a step (contact measured), the left hook following across in front of his legs, his chin up
# throughout so his face stays under the brim, and a pull back to the stance.
new_action("Sig_Kettle_HookSlash")
kettle_idle(); key(0)
reset(); legs(0.27, 0.26, 0.08, -0.02, wide=0.1); twist(-8); lean(-6); nod(-9)                       # elbows bent, fists ahead of his chest: no level-arms pass
arm_to("r", V(-0.55, -0.45, -0.5), V(-0.45, -0.75, 0.45)); point_weapon("r", V(-0.6, -0.55, 0.55))
arm_to("l", V(0.55, -0.45, -0.5), V(0.45, -0.75, 0.45)); point_weapon("l", V(0.6, -0.55, 0.55))
finish_pose(weapon_l=True); key(3)
reset(); legs(0.3, 0.3, 0.1, -0.04, wide=0.1); twist(-18); lean(-8); nod(-10)                      # both hooks cocked up and out beside his hat
arm_to("r", V(-0.95, -0.1, 0.3), V(-0.7, -0.2, 0.7)); point_weapon("r", V(-0.5, 0.5, 0.7))
arm_to("l", V(0.9, -0.2, 0.35), V(0.65, -0.3, 0.7)); point_weapon("l", V(0.5, 0.5, 0.7))
finish_pose(weapon_l=True); key(6)
reset(); legs(0.7, 0.55, 0.18, 0.3, wide=0.1); twist(16); lean(8); nod(-6)                          # right hook swept down and across his front
arm_to("r", V(-0.05, -1, 0.05), V(0.35, -0.95, -0.05)); point_weapon("r", V(0.55, -0.6, -0.55))
arm_to("l", V(0.65, -0.45, 0.2), V(0.35, -0.7, 0.55)); point_weapon("l", V(0.1, -0.4, 0.9))
finish_pose(weapon_l=True); key(9)                                                                        # contact
reset(); legs(0.7, 0.55, 0.19, 0.32, wide=0.1); twist(-10); lean(9); nod(-6)                        # the left hook follows across, in front of his legs
arm_to("r", V(0.25, -0.85, -0.45), V(0.45, -0.75, -0.4)); point_weapon("r", V(0.6, -0.3, -0.7))
arm_to("l", V(0.1, -1, -0.15), V(-0.3, -0.95, -0.1)); point_weapon("l", V(-0.55, -0.7, -0.4))
finish_pose(weapon_l=True); key(13)
reset(); legs(0.45, 0.4, 0.12, 0.12, wide=0.1); twist(4); lean(0); nod(-8)
arm_to("r", V(-0.3, -0.6, -0.75), V(-0.1, -0.95, 0.15)); point_weapon("r", V(-0.2, -0.8, 0.5))
arm_to("l", V(0.35, -0.55, -0.75), V(0.15, -0.95, 0.2)); point_weapon("l", V(0.25, -0.8, 0.5))
finish_pose(weapon_l=True); key(20)
kettle_idle(); key(28)
finish()

# ==================================================================== own idles (ACTION_SETS.md: Legendary and each Mythical form)
# 2 s loops (60 frames) that end on their first pose; feet stay planted (the leg solver re-plants them after every hip move).
# Each one breathes (chest rise, a small dip) and shifts the weight with the hero's own character; the hero also readies in it.
def idle_loop(name, base, beats):
    """beats: per key (15, 30, 45) a function laid over base() - the 0 and 60 keys are base() itself."""
    new_action(name)
    base(); key(0)
    for k, extra in zip((15, 30, 45), beats):
        base(); extra(); key(k)
    base(); key(60)
    finish()

def breath(up, dip=0.0, sway=0.0):
    def f():
        lean(-up * 0.8); rot("spine_03", X, -up * 0.6); rot("clavicle_l", Y, -up * 0.8); rot("clavicle_r", Y, up * 0.8)
        if dip or sway: hips(sway, 0, -dip)
    return f

def both(*fs):
    def f():
        for g in fs: g()
    return f

# Ashmira, Orchard Warden (form 1): weight rocking hip to hip, the pomegranate weighed in her hand, a glance at the field.
idle_loop("Sig_Ashmira_WardenIdle", ash_warden, (
    both(breath(2.0, 0.008, 0.025), lambda: tilt(-3), lambda: roll_hand("r", 18), lambda: nod(-2, yaw=6)),
    both(breath(3.0, 0.012, 0.0), lambda: nod(-3, yaw=-4)),
    both(breath(2.0, 0.008, -0.025), lambda: tilt(3), lambda: roll_hand("r", -14), lambda: nod(-2, yaw=-10)),
))
# Zephyrine: light on her toes, a small bounce, the blades turning in her hands like a fencer between bouts.
idle_loop("Sig_Zephyrine_Idle", zep_ready, (
    both(breath(1.5, 0.02, 0.012), lambda: roll_hand("r", 22), lambda: roll_hand("l", -18), lambda: nod(0, yaw=8)),
    both(breath(2.5, 0.0, 0.0), lambda: nod(-2, yaw=-6)),
    both(breath(1.5, 0.02, -0.012), lambda: roll_hand("r", -16), lambda: roll_hand("l", 20), lambda: nod(0, yaw=-10)),
))
narrow = lambda drop=0.0, sway=0.0, **kw: _narrow(min(drop, 0.004), sway, **kw)   # the gowned stance again (Seraphine, Kaelith): with the free one her idle stood 5 cm under the floor
# Seraphine: serene, a slow sway inside the gown, the bell lifting a little on each breath, head tilting as if listening.
idle_loop("Sig_Seraphine_Idle", ser_idle, (
    both(breath(2.0, 0.0, 0.015), lambda: tilt(-3), lambda: nod(-2, roll=-5)),
    both(breath(3.0, 0.0, 0.0), lambda: roll_hand("r", 10)),
    both(breath(2.0, 0.0, -0.015), lambda: tilt(3), lambda: nod(-2, roll=5)),
))
narrow = _narrow
# Stormbearer: a planted wall, slow heavy breaths, the shield settling, eyes scanning.
legs = storm_legs
idle_loop("Sig_Stormbearer_Idle", storm_guard, (
    both(breath(2.5, 0.015, 0.0), lambda: nod(0, yaw=10)),
    both(breath(3.5, 0.025, 0.01), lambda: nod(1, yaw=0)),
    both(breath(2.5, 0.015, 0.0), lambda: nod(0, yaw=-10)),
))
legs = _legs
# Ilsabet: restless power, weight rolling between her feet, the flail swaying at her side, chin up.
idle_loop("Sig_Ilsabet_Idle", ils_idle, (
    both(breath(2.0, 0.015, 0.03), lambda: twist(6), lambda: nod(-3, yaw=8)),
    both(breath(3.0, 0.02, 0.0), lambda: roll_hand("r", 12)),
    both(breath(2.0, 0.015, -0.03), lambda: twist(-6), lambda: nod(-3, yaw=-6)),
))
narrow = lambda drop=0.0, sway=0.0, **kw: _narrow(min(drop, 0.004), sway, **kw)
# Kaelith: regal and still, the staff upright, a slow deep breath, her gaze sweeping down over the field.
idle_loop("Sig_Kaelith_Idle", kae_idle, (
    both(breath(2.5, 0.0, 0.01), lambda: nod(4, yaw=10)),
    both(breath(3.5, 0.0, 0.0), lambda: nod(6, yaw=0)),
    both(breath(2.5, 0.0, -0.01), lambda: nod(4, yaw=-10)),
))
narrow = _narrow


# ==================================================================== BATCH 2: Ulfgar, Azura, Vaelith, Solenne (Legendary)
# One pose per line. stand: how the feet and hips are set (a function), r = (upper arm, forearm, weapon), l = (upper arm,
# forearm[, shield facing]); lift: how far a hero's own soles hang below the skeleton's (floor_check on the mesh).
_lift = 0.0
def stand(*a, **kw):
    def f():
        legs(*a, **kw)
        if _lift:
            _level.update(l=_lift, r=_lift)
            for s in list(_feet): _feet[s] = (_feet[s][0] + Vector((0, 0, _lift)), _feet[s][1])
            _resolve()
    return f
def gown(drop=0.0, sway=0.0, toes=0.0): return lambda: narrow(min(drop, 0.004), sway, toes=toes)
def pose(on, r, l, tw=0.0, le=0.0, ti=0.0, head=(0, 0, 0), grip_l=False, open_l=0.3, body=0.0, spin=0.0):
    reset(); on(); twist(tw); lean(le); tilt(ti); nod(head[0], yaw=head[1], roll=head[2])
    arm_to("l", V(*l[0]), V(*l[1]))
    if len(l) > 2: face_shield(V(*l[2]))
    arm_to("r", V(*r[0]), V(*r[1])); point_weapon("r", V(*r[2]))
    if spin: spin_held("r", spin)
    if body: turn_body(body)
    finish_pose(weapon_l=grip_l, open_l=False)
    if not grip_l: open_hand("l", open_l)
def clip(name, *keys):
    """keys: (frame, pose arguments as a dict) or (frame, a function that sets the pose), or a frame alone: the pose held."""
    new_action(name)
    for k in keys:
        if isinstance(k, int): key(k); continue
        f, p = k
        p() if callable(p) else pose(**p)
        key(f)
    finish()

# ---------------- ULFGAR STORMWALL (defender, long axe and round shield, Gale): a wall that hits back. Low, wide and heavy.
ULF_SH = ((0.25, -0.75, -0.6), (-0.35, -0.9, 0.15), (0.25, -1, 0.1))
def ulf_guard(b=0.0):
    pose(stand(0.36, 0.34, 0.12 + b, 0.0, wide=0.15), ((-0.75, 0.1, -0.7), (-0.6, -0.55, 0.1), (-0.6, -0.3, 0.75)), ULF_SH, tw=12, le=8, head=(-5, 0, 0), grip_l=True)
clip("Sig_Ulfgar_WallBash", (0, ulf_guard),       # the shield dropped low and drawn in, then driven up and out rim first, his weight under it
    (5, dict(on=stand(0.34, 0.36, 0.2, -0.08, wide=0.15), r=((-0.8, 0.25, -0.55), (-0.75, -0.1, 0.2), (-0.6, 0.1, 0.8)), l=((0.45, 0.45, -0.8), (-0.55, -0.65, -0.2), (0.2, -1, 0.2)), tw=-28, le=14, head=(-10, 14, 0), grip_l=True)),
    (9, dict(on=stand(0.75, 0.5, 0.16, 0.32, wide=0.15), r=((-0.85, 0.35, -0.4), (-0.8, 0.1, 0.2), (-0.6, 0.2, 0.75)), l=((0.35, -0.95, -0.2), (-0.5, -0.85, 0.2), (0, -1, -0.1)), tw=22, le=6, head=(-8, -10, 0), grip_l=True)),
    (13, dict(on=stand(0.75, 0.5, 0.17, 0.33, wide=0.15), r=((-0.85, 0.35, -0.4), (-0.8, 0.1, 0.2), (-0.6, 0.2, 0.75)), l=((0.37, -0.88, -0.3), (-0.55, -0.8, 0.15), (0, -1, -0.05)), tw=20, le=8, head=(-8, -8, 0), grip_l=True)),
    (20, dict(on=stand(0.5, 0.4, 0.13, 0.12, wide=0.15), r=((-0.8, 0.2, -0.6), (-0.7, -0.35, 0.15), (-0.6, -0.1, 0.78)), l=((0.3, -0.8, -0.5), (-0.45, -0.85, 0.15), (0.2, -1, 0.1)), tw=16, le=8, head=(-5, 0, 0), grip_l=True)),
    (28, ulf_guard))
clip("Sig_Ulfgar_AxeHew", (0, ulf_guard),         # the axe hauled up out at his right, then hewn down in front of him at full reach
    (5, dict(on=stand(0.3, 0.36, 0.08, -0.06, wide=0.15), r=((-0.85, 0.2, 0.45), (-0.65, 0.2, 0.75), (-0.5, 0.45, 0.75)), l=((0.35, -0.7, -0.6), (-0.4, -0.9, 0.1), (0.2, -1, 0.1)), tw=-24, le=-4, head=(-4, 16, 0), grip_l=True)),
    (8, dict(on=stand(0.6, 0.45, 0.14, 0.2, wide=0.15), r=((-0.7, -0.65, 0.3), (-0.55, -0.8, 0.3), (-0.45, -0.6, 0.65)), l=((0.55, -0.4, -0.7), (0.0, -0.9, 0.0), (0.3, -1, 0.1)), tw=6, le=10, head=(0, 0, 0), grip_l=True)),
    (10, dict(on=stand(0.75, 0.5, 0.2, 0.34, wide=0.15), r=((-0.2, -1, -0.15), (-0.15, -1, -0.25), (-0.1, -0.85, -0.5)), l=((0.7, 0.1, -0.65), (0.35, -0.6, -0.2), (0.5, -1, 0.1)), tw=26, le=20, head=(-6, -10, 0), grip_l=True)),
    (14, dict(on=stand(0.75, 0.5, 0.2, 0.29, wide=0.15), r=((-0.22, -0.97, -0.25), (-0.17, -0.95, -0.35), (-0.12, -0.8, -0.58)), l=((0.7, 0.1, -0.65), (0.35, -0.6, -0.2), (0.5, -1, 0.1)), tw=23, le=19, head=(-6, -10, 0), grip_l=True)),
    (22, dict(on=stand(0.5, 0.4, 0.14, 0.12, wide=0.15), r=((-0.7, -0.3, -0.7), (-0.6, -0.75, -0.1), (-0.65, -0.6, 0.4)), l=((0.4, -0.65, -0.6), (-0.25, -0.9, 0.1), (0.3, -1, 0.1)), tw=16, le=12, head=(-5, 0, 0), grip_l=True)),
    (31, ulf_guard))
_beat = lambda hit: dict(on=stand(0.3, 0.3, 0.1, 0.0, wide=0.16), r=(((-0.35, -0.75, -0.5), (0.3, -0.85, 0.1), (-0.1, -0.85, 0.5)) if hit else ((-0.7, -0.4, -0.55), (-0.45, -0.75, 0.2), (-0.65, -0.35, 0.7))), l=((0.4, -0.75, -0.5), (-0.4, -0.9, 0.2), (0.0, -1, 0.1)), tw=8, le=4, head=(-6, 0, 0), grip_l=True)
clip("Sig_Ulfgar_HoldLine", (0, ulf_guard), (4, _beat(True)), (7, _beat(False)), (10, _beat(True)),       # axe beaten twice on the shield, then arms flung wide in a roar behind it
    (15, dict(on=stand(0.42, 0.4, 0.14, 0.0, wide=0.2), r=((-0.92, 0.1, 0.25), (-0.75, -0.1, 0.65), (-0.45, 0.0, 0.9)), l=((0.85, -0.45, -0.1), (0.45, -0.75, 0.45), (0.5, -1, 0)), le=-8, head=(-20, 0, 0), grip_l=True)),
    (24, dict(on=stand(0.42, 0.4, 0.16, 0.0, wide=0.2), r=((-0.92, 0.1, 0.22), (-0.75, -0.1, 0.62), (-0.48, 0.0, 0.9)), l=((0.8, -0.5, -0.15), (0.38, -0.8, 0.42), (0.4, -1, 0)), le=-6, head=(-18, 0, 0), grip_l=True)),
    (36, ulf_guard))
def ulf_air(z, r, le, hd):
    def f():
        reset(); airborne(z, 0.1, 0.75); lean(le); nod(hd); arm_to("l", V(0.75, -0.2, 0.65), V(0.45, -0.4, 0.85)); face_shield(V(0.3, -1, 0.2))
        arm_to("r", V(*r[0]), V(*r[1])); point_weapon("r", V(*r[2])); finish_pose(weapon_l=True)
    return f
def ulf_slam(k=0.0):
    reset(); kneel_r(0.12, drop=-0.035, lift=_lift); lean(32 - 3 * k); nod(-12)
    arm_to("l", V(0.4, -0.85, -0.45), V(0.05, -0.55, -0.85)); face_shield(V(0.2, -1, 0.1))
    arm_to("r", V(-0.7, -0.75, -0.2), V(-0.5, -0.75, -0.45)); point_weapon("r", V(-0.45, -0.85, -0.1)); finish_pose(weapon_l=True)
clip("Sig_Ulfgar_Avalanche", (0, ulf_guard),      # he gathers, leaps with axe and shield overhead, and comes down on one knee with both: the ground goes (impact 20)
    (7, dict(on=stand(0.3, 0.3, 0.26, 0.0, wide=0.16), r=((-0.8, 0.35, -0.5), (-0.75, 0.0, -0.3), (-0.8, 0.2, 0.2)), l=((0.6, 0.2, -0.8), (0.1, -0.7, -0.4), (0.4, -1, 0.2)), le=26, head=(-14, 0, 0), grip_l=True)),
    (13, ulf_air(0.42, ((-0.8, -0.1, 0.6), (-0.55, 0.0, 0.85), (-0.45, 0.2, 0.85)), -10, -10)),
    (17, ulf_air(0.46, ((-0.8, -0.05, 0.6), (-0.55, 0.1, 0.85), (-0.45, 0.3, 0.8)), -12, -6)),
    (20, ulf_slam), 26, (28, lambda: ulf_slam(1)),
    (32, dict(on=stand(0.55, 0.38, 0.24, 0.1, wide=0.15), r=((-0.75, -0.45, -0.5), (-0.55, -0.75, -0.2), (-0.55, -0.7, 0.2)), l=((0.38, -0.8, -0.5), (-0.1, -0.8, -0.4), (0.22, -1, 0.1)), tw=4, le=22, head=(-10, 0, 0), grip_l=True)),
    (37, dict(on=stand(0.45, 0.4, 0.18, 0.06, wide=0.15), r=((-0.75, 0.0, -0.7), (-0.6, -0.6, 0.0), (-0.65, -0.4, 0.5)), l=((0.35, -0.75, -0.6), (-0.25, -0.9, 0.0), (0.25, -1, 0.1)), tw=8, le=14, head=(-6, 0, 0), grip_l=True)),
    (45, ulf_guard))
_ulf_up = lambda d: dict(on=stand(0.22, 0.2, 0.04 + d, 0.0, wide=0.16), r=((-0.8, 0.0, 0.62 - d * 4), (-0.5, 0.0, 0.88), (-0.35, 0.0, 0.95)), l=((0.55, -0.15, -0.85), (0.1, -0.6, -0.5), (0.4, -1, 0.1)), le=-8, head=(-16 + d * 100, 0, 0), grip_l=True)
clip("Sig_Ulfgar_Win", (0, ulf_guard), (9, _ulf_up(0.0)), (14, _ulf_up(0.07)), (19, _ulf_up(0.0)), (24, _ulf_up(0.07)), (29, _ulf_up(0.0)), (44, _ulf_up(0.01)))      # the axe pumped at the sky twice, then held
clip("Sig_Ulfgar_Flourish", (0, ulf_guard),       # he turns the axe over in his fist, hefts it, and settles the shield on his arm
    (12, dict(on=stand(0.28, 0.26, 0.07, 0.0, wide=0.15), r=((-0.7, -0.35, -0.6), (-0.55, -0.75, 0.2), (-0.55, -0.35, 0.8)), l=((0.45, -0.3, -0.85), (-0.1, -0.85, -0.2), (0.4, -1, 0.1)), tw=-6, le=2, head=(6, -22, 0), grip_l=True, spin=90)),
    (22, dict(on=stand(0.28, 0.26, 0.07, 0.0, wide=0.15), r=((-0.7, -0.35, -0.6), (-0.55, -0.75, 0.25), (-0.55, -0.3, 0.8)), l=((0.45, -0.3, -0.85), (-0.1, -0.85, -0.2), (0.4, -1, 0.1)), tw=-6, le=2, head=(6, -22, 0), grip_l=True, spin=180)),
    (34, dict(on=stand(0.34, 0.32, 0.14, 0.0, wide=0.16), r=((-0.75, 0.1, -0.7), (-0.6, -0.55, 0.1), (-0.6, -0.3, 0.75)), l=((0.35, -0.9, -0.3), (-0.35, -0.85, 0.35), (0.2, -1, 0.1)), tw=16, le=6, head=(-4, 18, 0), grip_l=True, spin=180)),
    (50, ulf_guard))
idle_loop("Sig_Ulfgar_Idle", ulf_guard, (both(breath(3.0, 0.012), lambda: nod(0, yaw=-9)), both(breath(4.0, 0.022)), both(breath(3.0, 0.012), lambda: nod(0, yaw=9))))

# ---------------- AZURA DEEPSTAR (attacker, a long star-headed spear, Tide): a dancer's reach. Her skirt ends at the shin: short steps.
AZ_L = ((0.4, -0.2, -0.85), (0.15, -0.65, -0.4))
def az_ready(sway=0.0):
    pose(stand(0.16, 0.16, 0.02, 0.0, wide=0.05), ((-0.75, 0.0, -0.7), (-0.6, -0.45, 0.25), (-0.4, -0.25, 0.88)), AZ_L, tw=-8, le=-1, head=(-3, 8, 0))
    if sway: hips(sway, 0, 0)
clip("Sig_Azura_StarThrust", (0, az_ready),       # drawn back level at her side, then the whole length sent out at the foe
    (5, dict(on=stand(0.16, 0.22, 0.06, -0.06, wide=0.05), r=((-0.6, 0.65, -0.35), (-0.3, -0.9, 0.05), (-0.08, -1, 0.02)), l=((0.3, -0.9, -0.15), (0.0, -1, 0.05)), tw=-30, le=2, head=(-2, 26, 0))),
    (9, dict(on=stand(0.45, 0.3, 0.1, 0.18, wide=0.05), r=((-0.2, -1, -0.02), (-0.08, -1, 0.0), (0, -1, -0.03)), l=((0.6, 0.5, -0.5), (0.5, 0.45, -0.55)), tw=30, le=10, head=(-4, -20, 0))),
    (13, dict(on=stand(0.45, 0.3, 0.1, 0.15, wide=0.05), r=((-0.21, -0.98, -0.05), (-0.09, -1, -0.03), (0, -1, -0.05)), l=((0.62, 0.48, -0.5), (0.52, 0.42, -0.55)), tw=26, le=9, head=(-4, -18, 0))),
    (20, dict(on=stand(0.28, 0.22, 0.05, 0.06, wide=0.05), r=((-0.65, -0.35, -0.65), (-0.45, -0.85, 0.1), (-0.5, -0.75, 0.4)), l=((0.5, 0.0, -0.8), (0.25, -0.5, -0.5)), tw=8, le=4, head=(-3, -4, 0))),
    (28, az_ready))
def az_whirl(a, z=0.0): return dict(on=stand(0.14, 0.12, 0.02 - z, 0.0, wide=0.05), r=((-0.85, 0.0, 0.5), (-0.6, 0.0, 0.8), (-0.95, 0.0, 0.3)), l=((0.85, 0.0, 0.1), (0.8, -0.1, 0.35)), le=-3, head=(-4, 0, 0), body=a)
clip("Sig_Azura_TidalCrash", (0, az_ready), (4, az_whirl(0)), (6, az_whirl(100)), (8, az_whirl(200)), (10, az_whirl(300)),       # one turn with the spear out wide like a wave, brought down across the field
    (13, dict(on=stand(0.36, 0.28, 0.1, 0.1, wide=0.05), r=((-0.45, -0.9, -0.1), (-0.3, -0.95, -0.15), (-0.25, -0.9, -0.3)), l=((0.75, 0.35, 0.2), (0.7, 0.2, 0.4)), tw=18, le=14, head=(-6, -12, 0), body=360)),
    (19, dict(on=stand(0.36, 0.28, 0.1, 0.1, wide=0.05), r=((-0.5, -0.85, -0.18), (-0.35, -0.9, -0.2), (-0.3, -0.88, -0.32)), l=((0.75, 0.3, 0.12), (0.7, 0.1, 0.35)), tw=16, le=14, head=(-6, -10, 0), body=360)),
    (27, dict(on=stand(0.24, 0.2, 0.04, 0.04, wide=0.05), r=((-0.7, -0.25, -0.65), (-0.55, -0.75, 0.15), (-0.5, -0.55, 0.65)), l=((0.55, 0.0, -0.7), (0.35, -0.45, -0.2)), tw=2, le=4, head=(-3, 0, 0), body=360)),
    (35, lambda: (az_ready(), turn_body(360))))
clip("Sig_Azura_AbyssalSpear", (0, az_ready),     # she sinks and draws the spear back, holds it like a breath, runs it through (impact 17), heaves it up and lets it fall
    (3, dict(on=stand(0.17, 0.2, 0.05, -0.03, wide=0.05), r=((-0.9, 0.3, -0.45), (-0.75, -0.55, 0.05), (-0.6, -0.75, 0.25)), l=((0.4, -0.6, -0.55), (0.1, -0.9, -0.1)), tw=-20, le=3, head=(-3, 18, 0))),
    (7, dict(on=stand(0.2, 0.28, 0.1, -0.08, wide=0.06), r=((-0.65, 0.65, -0.25), (-0.4, -0.85, -0.1), (-0.1, -1, -0.05)), l=((0.3, -0.95, 0.0), (0.05, -1, 0.1)), tw=-34, le=8, head=(-4, 30, 0))),
    (14, dict(on=stand(0.2, 0.28, 0.115, -0.1, wide=0.06), r=((-0.65, 0.7, -0.25), (-0.4, -0.8, -0.1), (-0.1, -1, -0.05)), l=((0.32, -0.93, 0.0), (0.07, -1, 0.1)), tw=-36, le=9, head=(-4, 32, 0))),
    (17, dict(on=stand(0.5, 0.34, 0.12, 0.24, wide=0.06), r=((-0.18, -1, 0.0), (-0.06, -1, 0.02), (0, -1, 0.0)), l=((0.65, 0.6, -0.3), (0.55, 0.6, -0.3)), tw=34, le=12, head=(-5, -24, 0))),
    (23, dict(on=stand(0.5, 0.34, 0.12, 0.2, wide=0.06), r=((-0.2, -0.98, -0.03), (-0.08, -1, 0.0), (0, -1, 0.02)), l=((0.65, 0.58, -0.3), (0.55, 0.55, -0.3)), tw=30, le=11, head=(-5, -22, 0))),
    (30, dict(on=stand(0.3, 0.22, 0.0, 0.14, wide=0.05), r=((-0.85, -0.4, 0.45), (-0.65, -0.35, 0.7), (-0.6, -0.4, 0.7)), l=((0.75, -0.2, 0.3), (0.65, -0.25, 0.6)), tw=4, le=-8, head=(-14, -4, 0))),
    (37, dict(on=stand(0.3, 0.22, 0.02, 0.12, wide=0.05), r=((-0.9, -0.32, 0.32), (-0.7, -0.3, 0.65), (-0.65, -0.35, 0.7)), l=((0.75, -0.15, 0.2), (0.65, -0.2, 0.5)), tw=2, le=-6, head=(-10, -2, 0))),
    (41, dict(on=stand(0.26, 0.2, 0.03, 0.08, wide=0.05), r=((-0.95, -0.12, 0.0), (-0.8, -0.25, 0.45), (-0.7, -0.25, 0.68)), l=((0.62, -0.1, -0.35), (0.45, -0.4, 0.1)), tw=-2, le=-2, head=(-6, 1, 0))),
    (45, dict(on=stand(0.22, 0.18, 0.04, 0.04, wide=0.05), r=((-0.85, -0.1, -0.5), (-0.7, -0.45, 0.25), (-0.65, -0.3, 0.7)), l=((0.45, -0.1, -0.8), (0.2, -0.55, -0.4)), tw=-4, le=2, head=(-3, 4, 0))),
    (54, az_ready))
_az_win = lambda d: dict(on=stand(0.1, 0.08, 0.0, 0.0, wide=0.03), r=((-0.8, -0.1, 0.55 - d), (-0.55, -0.05, 0.82), (-0.3, 0.0, 0.95)), l=((0.6, 0.15, -0.7), (-0.35, -0.25, -0.65)), ti=-3, le=-5, head=(-12, 6, 0))
clip("Sig_Azura_Win", (0, az_ready), (6, az_whirl(0)), (12, _az_win(0.0)), (28, _az_win(0.05)), (44, _az_win(0.02)))      # the spear lifted to the sky, her free hand on her hip
clip("Sig_Azura_Flourish", (0, az_ready),         # the spear turned in her fingers, the star at eye level, a last look down its length
    *[(10 + k * 9, dict(on=stand(0.12, 0.1, 0.01, 0.0, wide=0.04), r=((-0.7, -0.35, -0.55), (-0.55, -0.65, 0.4), (-0.4, -0.2, 0.9)), l=((0.35, -0.6, -0.6), (-0.1, -0.7, 0.45)), ti=-2, tw=-6, head=(-4, -20, -4), spin=120 * k)) for k in range(4)],
    (52, lambda: (az_ready(), spin_held("r", 360), finish_pose(open_l=False), open_hand("l", 0.3))))
idle_loop("Sig_Azura_Idle", az_ready, (both(breath(2.0), lambda: hips(0.018, 0, 0), lambda: nod(0, yaw=-8)), both(breath(3.0), lambda: nod(-2)), both(breath(2.0), lambda: hips(-0.018, 0, 0), lambda: nod(0, yaw=6))))

# ---------------- VAELITH, THE LAST PYRE (attacker, a burning sword, phoenix wings, Flame): upright and unhurried, every cut wide of the wings.
VA_L = ((0.55, 0.05, -0.8), (0.4, -0.45, -0.5))
def va_ready(b=0.0):
    pose(stand(0.28, 0.26, 0.06 + b, 0.0, wide=0.09), ((-0.65, -0.05, -0.75), (-0.5, -0.75, -0.05), (-0.5, -0.6, 0.6)), VA_L, tw=10, le=1, head=(-5, -4, 0))
clip("Sig_Vaelith_PyreBrand", (0, va_ready),      # the blade lifted out at his right shoulder, burned down across the foe to his left hip
    (4, dict(on=stand(0.26, 0.32, 0.08, -0.05, wide=0.09), r=((-0.9, 0.05, 0.35), (-0.75, -0.1, 0.65), (-0.65, 0.2, 0.75)), l=((0.5, -0.7, -0.4), (0.3, -0.85, 0.1)), tw=-28, le=-2, head=(-4, 20, 0))),
    (8, dict(on=stand(0.65, 0.5, 0.16, 0.28, wide=0.09), r=((-0.2, -1, -0.05), (-0.05, -1, -0.12), (0.25, -0.9, -0.25)), l=((0.75, 0.45, -0.35), (0.7, 0.3, -0.35)), tw=26, le=12, head=(-5, -12, 0))),
    (12, dict(on=stand(0.65, 0.5, 0.17, 0.28, wide=0.09), r=((0.2, -0.85, -0.5), (0.45, -0.75, -0.45), (0.8, -0.35, -0.4)), l=((0.75, 0.45, -0.3), (0.7, 0.3, -0.3)), tw=36, le=12, head=(-5, -18, 0))),
    (19, dict(on=stand(0.42, 0.36, 0.1, 0.1, wide=0.09), r=((-0.35, -0.65, -0.65), (-0.2, -0.95, -0.15), (-0.2, -0.85, 0.35)), l=((0.6, 0.15, -0.7), (0.45, -0.35, -0.5)), tw=18, le=6, head=(-5, -6, 0))),
    (27, va_ready))
clip("Sig_Vaelith_Ashwake", (0, va_ready),        # the second cut: from his left hip back out to the right, level, embers off the edge
    (5, dict(on=stand(0.3, 0.32, 0.12, 0.0, wide=0.09), r=((0.25, -0.75, -0.6), (0.6, -0.65, -0.35), (0.85, 0.1, -0.35)), l=((0.45, 0.1, -0.85), (0.3, -0.4, -0.7)), tw=34, le=10, head=(-4, -20, 0))),
    (8, dict(on=stand(0.65, 0.5, 0.16, 0.28, wide=0.09), r=((-0.25, -1, 0.02), (-0.3, -0.95, 0.03), (-0.45, -0.9, 0.05)), l=((0.7, 0.35, -0.5), (0.6, 0.2, -0.5)), tw=4, le=10, head=(-5, 0, 0))),
    (11, dict(on=stand(0.65, 0.5, 0.16, 0.28, wide=0.09), r=((-0.95, -0.3, 0.1), (-0.9, -0.1, 0.15), (-0.85, 0.4, 0.2)), l=((0.6, -0.45, -0.55), (0.4, -0.75, -0.1)), tw=-20, le=8, head=(-5, 14, 0))),
    (18, dict(on=stand(0.4, 0.34, 0.1, 0.1, wide=0.09), r=((-0.8, -0.2, -0.45), (-0.65, -0.65, 0.05), (-0.6, -0.5, 0.55)), l=((0.55, -0.1, -0.75), (0.4, -0.5, -0.4)), tw=0, le=4, head=(-5, 0, 0))),
    (26, va_ready))
clip("Sig_Vaelith_CinderRain", (0, va_ready),     # sword and open hand raised to call the fire, thrown down once, and again
    (7, dict(on=stand(0.24, 0.22, 0.02, 0.0, wide=0.09), r=((-0.8, 0.0, 0.6), (-0.6, 0.0, 0.8), (-0.4, 0.05, 0.9)), l=((0.8, -0.1, 0.55), (0.65, -0.1, 0.75)), le=-8, head=(-18, 0, 0), open_l=0.15)),
    (11, dict(on=stand(0.42, 0.36, 0.12, 0.08, wide=0.09), r=((-0.65, -0.75, -0.1), (-0.5, -0.85, 0.0), (-0.45, -0.88, -0.1)), l=((0.65, -0.75, 0.05), (0.5, -0.85, 0.1)), le=12, head=(-8, 0, 0), open_l=0.1)),
    (16, dict(on=stand(0.3, 0.28, 0.05, 0.02, wide=0.09), r=((-0.85, -0.2, 0.45), (-0.65, -0.2, 0.75), (-0.5, -0.15, 0.85)), l=((0.8, -0.2, 0.45), (0.65, -0.2, 0.7)), le=-4, head=(-14, 0, 0), open_l=0.15)),
    (20, dict(on=stand(0.45, 0.38, 0.14, 0.1, wide=0.09), r=((-0.75, -0.6, -0.25), (-0.6, -0.75, -0.2), (-0.65, -0.7, -0.2)), l=((0.75, -0.6, -0.2), (0.6, -0.75, -0.1)), le=14, head=(-8, 0, 0), open_l=0.1)),
    26, (35, va_ready))
clip("Sig_Vaelith_LastPyre", (0, va_ready),       # the blade held up before the fire, a long breath, then one falling cut with everything behind it (impact 17) and the burn drawn out sideways
    (7, dict(on=stand(0.24, 0.3, 0.06, -0.06, wide=0.09), r=((-0.85, 0.1, 0.5), (-0.6, 0.1, 0.8), (-0.4, 0.3, 0.85)), l=((0.55, -0.75, -0.1), (0.35, -0.9, 0.25)), tw=-24, le=-8, head=(-8, 16, 0), open_l=0.12)),
    (13, dict(on=stand(0.24, 0.32, 0.08, -0.09, wide=0.09), r=((-0.85, 0.18, 0.48), (-0.6, 0.2, 0.78), (-0.4, 0.45, 0.8)), l=((0.5, -0.8, -0.05), (0.3, -0.92, 0.25)), tw=-30, le=-10, head=(-8, 20, 0), open_l=0.12)),
    (15, dict(on=stand(0.55, 0.42, 0.12, 0.16, wide=0.09), r=((-0.65, -0.6, 0.5), (-0.5, -0.75, 0.4), (-0.4, -0.6, 0.7)), l=((0.7, -0.1, -0.5), (0.6, -0.3, -0.3)), tw=0, le=6, head=(-5, 0, 0))),
    (17, dict(on=stand(0.8, 0.55, 0.22, 0.4, wide=0.09), r=((-0.15, -1, -0.12), (-0.05, -1, -0.2), (0.05, -0.92, -0.38)), l=((0.75, 0.55, -0.2), (0.7, 0.5, -0.2)), tw=28, le=20, head=(-8, -14, 0))),
    (24, dict(on=stand(0.8, 0.55, 0.23, 0.4, wide=0.09), r=((-0.17, -0.97, -0.2), (-0.07, -0.97, -0.28), (0.03, -0.9, -0.42)), l=((0.75, 0.53, -0.2), (0.7, 0.48, -0.2)), tw=28, le=21, head=(-8, -14, 0))),
    (30, dict(on=stand(0.6, 0.45, 0.14, 0.26, wide=0.09), r=((-0.95, -0.25, 0.0), (-0.9, -0.05, 0.05), (-0.85, 0.45, 0.05)), l=((0.65, -0.35, -0.5), (0.5, -0.6, -0.1)), tw=-14, le=6, head=(-5, 10, 0))),
    (39, dict(on=stand(0.4, 0.34, 0.09, 0.08, wide=0.09), r=((-0.8, -0.15, -0.5), (-0.65, -0.65, 0.0), (-0.6, -0.5, 0.55)), l=((0.55, -0.05, -0.75), (0.4, -0.5, -0.45)), tw=2, le=3, head=(-5, 0, 0))),
    (48, va_ready))
_va_win = lambda d: dict(on=stand(0.16, 0.14, 0.01, 0.0, wide=0.08), r=((-0.8, -0.05, 0.6 - d), (-0.55, 0.0, 0.85), (-0.35, 0.0, 0.94)), l=((0.75, 0.05, -0.55), (0.65, -0.35, -0.3)), le=-7, head=(-14, 0, 0), open_l=0.15)
clip("Sig_Vaelith_Win", (0, va_ready), (10, _va_win(0.0)), (26, _va_win(0.05)), (44, _va_win(0.02)))
clip("Sig_Vaelith_Flourish", (0, va_ready),       # he brings the blade level out at his side and warms his open hand along it
    (12, dict(on=stand(0.2, 0.18, 0.03, 0.0, wide=0.09), r=((-0.7, -0.45, -0.5), (-0.4, -0.85, 0.1), (0.55, -0.7, 0.2)), l=((0.35, -0.7, -0.55), (-0.1, -0.9, 0.2)), tw=-4, le=2, head=(14, 4, 0), open_l=0.1)),
    (26, dict(on=stand(0.2, 0.18, 0.03, 0.0, wide=0.09), r=((-0.7, -0.45, -0.5), (-0.4, -0.85, 0.1), (0.55, -0.7, 0.2)), l=((0.55, -0.6, -0.5), (0.25, -0.9, 0.2)), tw=-4, le=2, head=(14, 12, 0), open_l=0.1)),
    (36, dict(on=stand(0.24, 0.22, 0.05, 0.0, wide=0.09), r=((-0.85, -0.25, -0.3), (-0.7, -0.6, 0.2), (-0.7, -0.5, 0.5)), l=((0.55, -0.1, -0.75), (0.4, -0.55, -0.4)), tw=6, head=(-4, -6, 0))),
    (48, va_ready))
idle_loop("Sig_Vaelith_Idle", va_ready, (both(breath(2.5, 0.01), lambda: nod(0, yaw=9)), both(breath(3.5, 0.016), lambda: roll_hand("r", 8)), both(breath(2.5, 0.01), lambda: nod(0, yaw=-9))))

# ---------------- SOLENNE DAWNBORN (sustain, a long sun hammer, Light): a saint's calm. Her gown is full: the feet stay under it, the swing is all back and arms.
SO_L = ((0.35, -0.1, -0.92), (0.2, -0.5, -0.8))
def so_ready(sway=0.0):
    pose(gown(sway=sway), ((-0.8, 0.0, -0.68), (-0.65, -0.35, 0.2), (-0.35, -0.12, 0.93)), SO_L, le=-1, head=(-3, 0, 0))
clip("Sig_Solenne_SunHammer", (0, so_ready),      # lifted out over her right shoulder, brought down in front of her
    (5, dict(on=gown(), r=((-0.88, 0.2, 0.4), (-0.7, 0.15, 0.7), (-0.5, 0.35, 0.8)), l=((0.35, -0.8, -0.4), (0.15, -0.9, 0.0)), tw=-26, le=-8, head=(-4, 18, 0))),
    (8, dict(on=gown(), r=((-0.65, -0.7, 0.3), (-0.5, -0.8, 0.3), (-0.45, -0.6, 0.65)), l=((0.6, -0.3, -0.6), (0.5, -0.4, -0.4)), tw=4, le=6, head=(-2, 0, 0))),
    (10, dict(on=gown(), r=((-0.2, -1, -0.1), (-0.12, -1, -0.2), (-0.05, -0.9, -0.42)), l=((0.7, 0.3, -0.5), (0.65, 0.2, -0.4)), tw=26, le=20, head=(-8, -14, 0))),
    (15, dict(on=gown(), r=((-0.22, -0.97, -0.17), (-0.14, -0.97, -0.26), (-0.07, -0.88, -0.47)), l=((0.7, 0.28, -0.5), (0.65, 0.18, -0.4)), tw=25, le=21, head=(-8, -14, 0))),
    (23, dict(on=gown(), r=((-0.75, -0.3, -0.55), (-0.6, -0.7, 0.05), (-0.55, -0.55, 0.6)), l=((0.45, 0.0, -0.85), (0.3, -0.4, -0.7)), tw=6, le=6, head=(-3, 0, 0))),
    (32, so_ready))
clip("Sig_Solenne_DawnVigil", (0, so_ready),      # her open hand to her heart, then given out to her allies as the hammer rises like a lamp
    (6, dict(on=gown(), r=((-0.8, -0.1, -0.6), (-0.62, -0.5, 0.35), (-0.35, -0.15, 0.93)), l=((0.3, -0.45, -0.8), (-0.55, -0.5, 0.55)), le=4, head=(10, 0, 0))),
    (12, dict(on=gown(toes=0.02), r=((-0.82, -0.1, 0.45), (-0.6, -0.1, 0.8), (-0.35, 0.0, 0.94)), l=((0.75, -0.6, 0.15), (0.65, -0.6, 0.45)), le=-9, head=(-16, 6, 0), open_l=0.1)),
    (22, dict(on=gown(toes=0.02), r=((-0.82, -0.1, 0.4), (-0.6, -0.1, 0.78), (-0.35, 0.0, 0.94)), l=((0.78, -0.55, 0.1), (0.68, -0.58, 0.42)), le=-8, head=(-14, 4, 0), open_l=0.1)),
    (36, so_ready))
clip("Sig_Solenne_SaintsLight", (0, so_ready),    # she bows round the light, holds it, then opens to the sky on her toes, hammer high (release 20), and stands in it
    (8, dict(on=gown(), r=((-0.7, -0.4, -0.6), (-0.55, -0.7, 0.05), (-0.6, -0.4, 0.68)), l=((0.3, -0.6, -0.7), (-0.5, -0.65, 0.3)), le=18, head=(20, 0, 0))),
    (14, dict(on=gown(), r=((-0.7, -0.42, -0.6), (-0.55, -0.7, 0.03), (-0.62, -0.42, 0.65)), l=((0.3, -0.62, -0.68), (-0.5, -0.63, 0.33)), le=21, head=(22, 0, 0))),
    (20, dict(on=gown(toes=0.03), r=((-0.72, 0.0, 0.68), (-0.45, 0.0, 0.9), (-0.25, 0.05, 0.96)), l=((0.78, -0.1, 0.6), (0.65, -0.1, 0.75)), le=-14, head=(-24, 0, 0), open_l=0.1)),
    (32, dict(on=gown(toes=0.03), r=((-0.75, 0.0, 0.64), (-0.48, 0.0, 0.88), (-0.27, 0.05, 0.95)), l=((0.82, -0.1, 0.52), (0.7, -0.1, 0.7)), le=-12, head=(-22, 0, 0), open_l=0.1)),
    (42, dict(on=gown(), r=((-0.85, -0.05, -0.2), (-0.65, -0.25, 0.6), (-0.35, -0.08, 0.93)), l=((0.6, -0.2, -0.6), (0.45, -0.5, -0.3)), le=-4, head=(-8, 0, 0))),
    (52, so_ready))
_so_win = lambda d: dict(on=gown(), r=((-0.8, -0.05, 0.5 - d), (-0.58, -0.05, 0.8), (-0.3, 0.0, 0.95)), l=((0.35, -0.4, -0.8), (-0.55, -0.45, 0.6)), le=-6, head=(-10, -4, 0))
clip("Sig_Solenne_Win", (0, so_ready), (12, _so_win(0.0)), (28, _so_win(0.05)), (46, _so_win(0.02)))       # the hammer held up like the dawn, her hand on her heart
clip("Sig_Solenne_Flourish", (0, so_ready),       # the hammer turned slowly on its shaft, its light over her face, a small nod to it
    *[(12 + k * 11, dict(on=gown(), r=((-0.78, -0.25, -0.5), (-0.6, -0.45, 0.55), (-0.35, -0.15, 0.93)), l=((0.35, -0.5, -0.75), (-0.2, -0.85, 0.2)), ti=-2, head=(-2 + 6 * (k == 2), -22, -4), spin=120 * k)) for k in range(4)],
    (58, lambda: (so_ready(), spin_held("r", 360))))
idle_loop("Sig_Solenne_Idle", so_ready, (both(breath(2.5), lambda: hips(0.012, 0, 0), lambda: nod(0, yaw=7)), both(breath(3.5), lambda: nod(-2)), both(breath(2.5), lambda: hips(-0.012, 0, 0), lambda: nod(0, yaw=-7))))


# ==================================================================== BATCH 3: Nocturne, Aelira, Morwenna (Legendary)
# ---------------- NOCTURNE (attacker, a great hooked blade, Shadow): a hunter. Low and still, the blade trailing behind him, then one long line.
NO_L = ((0.4, -0.7, -0.6), (0.0, -0.85, 0.15))
def no_ready(b=0.0):
    pose(stand(0.42, 0.36, 0.15 + b, 0.0, wide=0.12), ((-0.75, 0.25, -0.65), (-0.6, 0.15, -0.6), (-0.6, 0.75, -0.12)), NO_L, tw=-14, le=14, head=(-14, 12, 0), open_l=0.4)
clip("Sig_Nocturne_NightEdge", (0, no_ready),     # from the trail behind him, up and across in one drawn line to his left shoulder
    (4, dict(on=stand(0.36, 0.3, 0.15, -0.04, wide=0.12), r=((-0.7, 0.55, -0.5), (-0.6, 0.45, -0.5), (-0.45, 0.85, -0.05)), l=((0.35, -0.85, -0.35), (0.0, -0.95, 0.1)), tw=-34, le=16, head=(-12, 28, 0), open_l=0.4)),
    (8, dict(on=stand(0.75, 0.3, 0.15, 0.2, wide=0.12), r=((-0.45, -0.9, -0.2), (-0.35, -0.95, 0.0), (-0.45, -0.9, 0.05)), l=((0.75, 0.2, -0.5), (0.65, 0.1, -0.4)), tw=14, le=14, head=(-12, -6, 0), open_l=0.4)),
    (11, dict(on=stand(0.75, 0.3, 0.15, 0.2, wide=0.12), r=((0.15, -0.95, 0.05), (0.35, -0.85, 0.2), (0.85, -0.35, 0.3)), l=((0.75, 0.45, -0.4), (0.7, 0.35, -0.3)), tw=36, le=10, head=(-10, -20, 0), open_l=0.4)),
    (18, dict(on=stand(0.55, 0.33, 0.14, 0.1, wide=0.12), r=((-0.45, -0.6, -0.6), (-0.35, -0.85, -0.1), (-0.5, -0.8, 0.2)), l=((0.6, 0.0, -0.7), (0.4, -0.5, -0.2)), tw=12, le=12, head=(-12, -2, 0), open_l=0.4)),
    (28, no_ready))
clip("Sig_Nocturne_Reap", (0, no_ready),          # the second cut: the hook brought over from high on his right, pulled down through the foe
    (5, dict(on=stand(0.4, 0.4, 0.12, -0.05, wide=0.12), r=((-0.88, 0.1, 0.4), (-0.7, 0.05, 0.7), (-0.6, 0.4, 0.7)), l=((0.4, -0.8, -0.35), (0.15, -0.95, 0.15)), tw=-28, le=4, head=(-8, 20, 0), open_l=0.4)),
    (9, dict(on=stand(0.72, 0.32, 0.16, 0.2, wide=0.12), r=((-0.25, -1, -0.05), (-0.15, -1, -0.15), (-0.1, -0.92, -0.35)), l=((0.75, 0.4, -0.35), (0.7, 0.3, -0.3)), tw=26, le=20, head=(-12, -12, 0), open_l=0.4)),
    (13, dict(on=stand(0.72, 0.32, 0.17, 0.19, wide=0.12), r=((-0.3, -0.9, -0.3), (-0.22, -0.92, -0.35), (-0.18, -0.85, -0.45)), l=((0.75, 0.38, -0.38), (0.7, 0.28, -0.33)), tw=22, le=20, head=(-12, -10, 0), open_l=0.4)),
    (21, dict(on=stand(0.5, 0.34, 0.15, 0.08, wide=0.12), r=((-0.7, -0.3, -0.65), (-0.6, -0.65, -0.3), (-0.8, -0.55, -0.1)), l=((0.5, -0.4, -0.65), (0.2, -0.75, -0.05)), tw=0, le=15, head=(-13, 6, 0), open_l=0.4)),
    (30, no_ready))
_no_whirl = lambda a: dict(on=stand(0.32, 0.32, 0.2, 0.0, wide=0.14), r=((-0.92, -0.1, -0.05), (-0.9, -0.1, 0.0), (-0.98, 0.05, 0.05)), l=((0.8, 0.0, -0.3), (0.75, -0.15, 0.0)), le=14, head=(-12, 0, 0), body=a, open_l=0.4)
clip("Sig_Nocturne_EclipseStrike", (0, no_ready), (4, _no_whirl(0)), (6, _no_whirl(100)), (8, _no_whirl(200)), (10, _no_whirl(300)),      # a low full turn with the blade out level: a ring of shadow
    (13, dict(on=stand(0.6, 0.45, 0.2, 0.15, wide=0.14), r=((-0.4, -0.92, -0.1), (-0.3, -0.95, -0.05), (-0.2, -0.95, -0.1)), l=((0.75, 0.35, -0.2), (0.7, 0.3, 0.0)), tw=20, le=16, head=(-12, -10, 0), body=360, open_l=0.4)),
    (19, dict(on=stand(0.6, 0.45, 0.21, 0.15, wide=0.14), r=((-0.45, -0.88, -0.18), (-0.35, -0.92, -0.12), (-0.25, -0.93, -0.15)), l=((0.75, 0.32, -0.25), (0.7, 0.25, -0.05)), tw=18, le=16, head=(-12, -8, 0), body=360, open_l=0.4)),
    (27, dict(on=stand(0.5, 0.4, 0.17, 0.06, wide=0.13), r=((-0.78, -0.1, -0.62), (-0.68, -0.5, -0.4), (-0.9, -0.3, -0.15)), l=((0.55, -0.3, -0.65), (0.25, -0.7, 0.0)), tw=0, le=14, head=(-13, 6, 0), body=360, open_l=0.4)),
    (36, lambda: (no_ready(), turn_body(360))))
clip("Sig_Nocturne_HuntersEnd", (0, no_ready),    # he sinks until only the blade shows behind him, waits, and is through them (impact 17), the blade held out past the foe
    (6, dict(on=stand(0.42, 0.34, 0.2, -0.05, wide=0.14), r=((-0.7, 0.6, -0.4), (-0.6, 0.55, -0.4), (-0.4, 0.9, 0.02)), l=((0.3, -0.9, -0.3), (-0.05, -0.95, 0.15)), tw=-34, le=20, head=(-20, 28, 0), open_l=0.5)),
    (14, dict(on=stand(0.42, 0.34, 0.22, -0.06, wide=0.14), r=((-0.68, 0.64, -0.38), (-0.58, 0.6, -0.38), (-0.38, 0.92, 0.04)), l=((0.32, -0.88, -0.32), (-0.03, -0.95, 0.12)), tw=-37, le=22, head=(-22, 31, 0), open_l=0.5)),
    (17, dict(on=stand(0.85, 0.36, 0.2, 0.26, wide=0.13), r=((-0.15, -1, -0.08), (-0.05, -1, -0.05), (0.05, -1, -0.05)), l=((0.7, 0.65, -0.15), (0.65, 0.65, -0.05)), tw=34, le=20, head=(-16, -20, 0), open_l=0.4)),
    (25, dict(on=stand(0.85, 0.36, 0.21, 0.26, wide=0.13), r=((-0.17, -0.98, -0.12), (-0.07, -1, -0.09), (0.03, -1, -0.08)), l=((0.7, 0.62, -0.18), (0.65, 0.6, -0.08)), tw=32, le=20, head=(-16, -19, 0), open_l=0.4)),
    (32, dict(on=stand(0.65, 0.34, 0.16, 0.18, wide=0.13), r=((-0.9, -0.4, -0.05), (-0.85, -0.45, 0.1), (-0.85, -0.5, 0.1)), l=((0.65, 0.0, -0.6), (0.5, -0.35, -0.2)), tw=0, le=12, head=(-12, 0, 0), open_l=0.4)),
    (39, dict(on=stand(0.5, 0.34, 0.15, 0.08, wide=0.12), r=((-0.85, -0.05, -0.45), (-0.75, -0.3, -0.35), (-0.95, 0.1, -0.05)), l=((0.5, -0.4, -0.65), (0.2, -0.75, 0.0)), tw=-8, le=13, head=(-13, 8, 0), open_l=0.4)),
    (48, no_ready))
_no_win = lambda d: dict(on=stand(0.2, 0.18, 0.03, 0.0, wide=0.1), r=((-0.8, -0.15, -0.45 - d), (-0.75, -0.45, 0.2), (-0.75, -0.2, 0.65)), l=((0.5, 0.05, -0.85), (0.3, -0.3, -0.85)), tw=-8, le=-2, head=(-4, 16, 0), open_l=0.4)
clip("Sig_Nocturne_Win", (0, no_ready), (12, _no_win(0.0)), (28, _no_win(0.05)), (46, _no_win(0.02)))      # he straightens, the blade lifted once off his shoulder's side, and looks for the next one
clip("Sig_Nocturne_Flourish", (0, no_ready),      # the blade brought round to his front, his fingers run along its flat, let go into the dark again
    (13, dict(on=stand(0.3, 0.28, 0.1, 0.0, wide=0.12), r=((-0.7, -0.5, -0.5), (-0.45, -0.85, 0.05), (0.5, -0.75, 0.12)), l=((0.35, -0.7, -0.6), (-0.1, -0.9, 0.1)), tw=-6, le=8, head=(8, 4, 0), open_l=0.2)),
    (27, dict(on=stand(0.3, 0.28, 0.1, 0.0, wide=0.12), r=((-0.7, -0.5, -0.5), (-0.45, -0.85, 0.05), (0.5, -0.75, 0.12)), l=((0.6, -0.55, -0.5), (0.35, -0.9, 0.1)), tw=-6, le=8, head=(8, 16, 0), open_l=0.2)),
    (38, dict(on=stand(0.36, 0.32, 0.13, 0.0, wide=0.12), r=((-0.85, -0.25, -0.45), (-0.75, -0.5, -0.1), (-0.95, -0.25, 0.1)), l=((0.5, -0.5, -0.65), (0.15, -0.8, 0.05)), tw=-4, le=12, head=(-10, 8, 0), open_l=0.4)),
    (50, no_ready))
idle_loop("Sig_Nocturne_Idle", no_ready, (both(breath(2.0, 0.014), lambda: nod(0, yaw=-14)), both(breath(3.0, 0.024), lambda: roll_hand("r", 8)), both(breath(2.0, 0.014), lambda: nod(0, yaw=10))))

# casters with a held focus: both arms by direction, the focus hand closed, the other open
def cast(r, l, hold="r", tw=0.0, le=0.0, ti=0.0, head=(0, 0, 0), toes=0.0, sway=0.0, open_=0.2, body=0.0, turn=0.0):
    reset(); narrow(0.004, sway, toes=toes); twist(tw); lean(le); tilt(ti); nod(head[0], yaw=head[1], roll=head[2])
    arm_to("l", V(*l[0]), V(*l[1])); arm_to("r", V(*r[0]), V(*r[1]))
    if turn: roll_hand(hold, turn)
    if body: turn_body(body)
    grip(hold); open_hand("l" if hold == "r" else "r", open_)
def cclip(name, *keys):
    """as clip(), for cast(): keys are (frame, function) or (frame, cast arguments), or a frame alone: the pose held."""
    clip(name, *[k if isinstance(k, int) or callable(k[1]) else (k[0], (lambda p: lambda: cast(**p))(k[1])) for k in keys])

# ---------------- AELIRA TIDECROWNED (support, a great conch, Tide): a queen in deep water. Every move is a swell: it gathers, crests and runs out.
def ae_ready(sway=0.0):
    cast(((-0.7, -0.1, -0.75), (-0.6, -0.7, -0.25)), ((0.5, -0.1, -0.85), (0.35, -0.6, -0.45)), sway=sway, le=-2, head=(-3, 4, 0))
cclip("Sig_Aelira_TidalGrace", (0, ae_ready),     # the open hand drawn back like a tide going out, then sent forward: the wave leaves at 11
    (6, dict(r=((-0.72, 0.0, -0.72), (-0.62, -0.65, -0.25)), l=((0.75, 0.45, -0.2), (0.6, -0.1, 0.6)), tw=22, le=-6, head=(-3, -14, 0))),
    (11, dict(r=((-0.75, 0.1, -0.6), (-0.65, -0.6, -0.1)), l=((0.25, -0.98, 0.0), (0.05, -1, 0.1)), tw=-24, le=8, head=(-4, 18, 0), open_=0.08)),
    (17, dict(r=((-0.75, 0.08, -0.62), (-0.65, -0.62, -0.1)), l=((0.3, -0.95, -0.05), (0.12, -1, 0.05)), tw=-21, le=7, head=(-4, 16, 0), open_=0.08)),
    (30, ae_ready))
cclip("Sig_Aelira_QueensTide", (0, ae_ready),     # she sounds the conch: drawn in, lifted before her, and the tide comes in with her open arm
    (6, dict(r=((-0.6, -0.4, -0.7), (-0.1, -0.95, 0.2)), l=((0.45, -0.45, -0.75), (-0.2, -0.85, 0.2)), le=9, head=(10, 0, 0))),
    (12, dict(r=((-0.85, -0.5, 0.15), (-0.65, -0.65, 0.45)), l=((0.8, -0.35, 0.3), (0.65, -0.4, 0.65)), le=-10, head=(-14, 0, 0), toes=0.02, open_=0.1)),
    (22, dict(r=((-0.87, -0.46, 0.1), (-0.68, -0.63, 0.4)), l=((0.85, -0.3, 0.2), (0.72, -0.4, 0.55)), le=-9, head=(-12, 0, 0), toes=0.02, open_=0.1)),
    (36, ae_ready))
cclip("Sig_Aelira_SunkenCrown", (0, ae_ready),    # she bends low over the water, both hands down in it, and raises the drowned crown over everyone (release 20)
    (8, dict(r=((-0.5, -0.65, -0.75), (-0.25, -0.8, -0.55)), l=((0.5, -0.65, -0.75), (0.25, -0.8, -0.55)), le=20, head=(14, 0, 0))),
    (14, dict(r=((-0.48, -0.68, -0.72), (-0.22, -0.85, -0.45)), l=((0.48, -0.68, -0.72), (0.22, -0.85, -0.45)), le=23, head=(16, 0, 0))),
    (20, dict(r=((-0.88, -0.05, 0.48), (-0.68, -0.1, 0.72)), l=((0.75, -0.15, 0.6), (0.5, -0.15, 0.85)), le=-12, head=(-20, 0, 0), toes=0.03, open_=0.1)),
    (32, dict(r=((-0.92, -0.05, 0.4), (-0.74, -0.1, 0.66)), l=((0.82, -0.15, 0.5), (0.6, -0.15, 0.78)), le=-10, head=(-18, 0, 0), toes=0.03, open_=0.1)),
    (42, dict(r=((-0.8, -0.25, -0.35), (-0.6, -0.7, 0.1)), l=((0.78, -0.2, -0.35), (0.65, -0.55, 0.05)), le=-4, head=(-8, 2, 0))),
    (52, ae_ready))
_ae_win = lambda d: dict(r=((-0.75, -0.35, -0.5 + d), (-0.45, -0.75, 0.45)), l=((0.85, -0.1, 0.0 + d), (0.75, -0.3, 0.55)), le=-6, ti=-2, head=(-10, 6, 0), open_=0.12)
cclip("Sig_Aelira_Win", (0, ae_ready), (13, _ae_win(0.0)), (29, _ae_win(-0.06)), (46, _ae_win(-0.02)))     # the queen receives it: hand out to her people, chin up
cclip("Sig_Aelira_Flourish", (0, ae_ready),       # she lifts the conch beside her head and listens to the sea in it
    (14, dict(r=((-0.95, -0.25, -0.1), (-0.65, -0.35, 0.65)), l=((0.45, -0.3, -0.85), (-0.1, -0.75, -0.25)), ti=-3, head=(2, -10, -10))),
    (32, dict(r=((-0.95, -0.25, -0.06), (-0.63, -0.33, 0.7)), l=((0.45, -0.3, -0.85), (-0.12, -0.75, -0.2)), ti=-4, head=(5, -12, -12))),
    (54, ae_ready))
idle_loop("Sig_Aelira_Idle", ae_ready, (both(breath(2.5), lambda: hips(0.012, 0, 0), lambda: nod(0, yaw=-8)), both(breath(3.5), lambda: nod(-2)), both(breath(2.5), lambda: hips(-0.012, 0, 0), lambda: nod(0, yaw=6))))

# ---------------- MORWENNA ABYSS-CROWNED (attacker, a dark orb in her LEFT hand, Shadow): still water over a long drop. She hardly moves until she does.
def mo_ready(sway=0.0):
    cast(((-0.45, 0.1, -0.9), (-0.25, -0.35, -0.9)), ((0.5, -0.5, -0.7), (0.15, -0.85, 0.45)), hold="l", sway=sway, le=-2, ti=1, head=(2, 6, 3))
cclip("Sig_Morwenna_AbyssalTouch", (0, mo_ready), # the orb swept back to her hip, then set out at the foe at arm's length: it takes (release 11)
    (6, dict(hold="l", r=((-0.4, -0.7, -0.6), (-0.1, -0.95, 0.1)), l=((0.75, 0.4, -0.5), (0.65, -0.35, 0.2)), tw=24, le=-4, head=(2, -18, 0))),
    (11, dict(hold="l", r=((-0.75, 0.4, -0.45), (-0.65, 0.2, -0.5)), l=((0.2, -1, 0.15), (0.03, -1, 0.22)), tw=-26, le=10, head=(4, 20, 0))),
    (17, dict(hold="l", r=((-0.73, 0.35, -0.5), (-0.63, 0.12, -0.55)), l=((0.24, -0.97, 0.1), (0.08, -1, 0.17)), tw=-23, le=9, head=(4, 18, 0))),
    (30, mo_ready))
cclip("Sig_Morwenna_DrownInDark", (0, mo_ready),  # she gathers the orb between her hands and bows over it; it is lifted, and thrown open at one foe (release 18), held there while they go under
    (6, dict(hold="l", r=((-0.45, -0.65, -0.65), (0.35, -0.9, 0.0)), l=((0.45, -0.65, -0.65), (-0.3, -0.9, 0.1)), le=14, head=(18, 0, 0))),
    (10, dict(hold="l", r=((-0.9, -0.35, -0.15), (-0.75, -0.55, 0.35)), l=((0.85, -0.4, -0.15), (0.7, -0.55, 0.4)), le=2, head=(2, 0, 0))),
    (14, dict(hold="l", r=((-0.85, -0.1, 0.4), (-0.55, -0.15, 0.82)), l=((0.85, -0.1, 0.4), (0.5, -0.15, 0.85)), le=-10, head=(-12, 0, 0), toes=0.025)),
    (18, dict(hold="l", r=((-0.55, -0.85, 0.0), (-0.35, -0.95, 0.1)), l=((0.35, -0.95, 0.02), (0.12, -1, 0.08)), tw=-10, le=14, head=(4, 8, 0), open_=0.05)),
    (31, dict(hold="l", r=((-0.6, -0.8, -0.08), (-0.4, -0.9, 0.05)), l=((0.38, -0.92, -0.05), (0.15, -1, 0.03)), tw=-10, le=15, head=(6, 8, 0), open_=0.3)),
    (40, dict(hold="l", r=((-0.6, -0.3, -0.7), (-0.4, -0.7, -0.4)), l=((0.5, -0.65, -0.5), (0.2, -0.9, 0.3)), tw=-2, le=4, head=(4, 6, 0))),
    (50, mo_ready))
_mo_win = lambda d: dict(hold="l", r=((-0.8, 0.15, -0.55 + d), (0.4, -0.35, -0.7)), l=((0.65, -0.55, -0.35 + d), (0.3, -0.6, 0.75)), ti=2, le=-5, head=(-2, 16, 4))
cclip("Sig_Morwenna_Win", (0, mo_ready), (13, _mo_win(0.0)), (29, _mo_win(-0.05)), (46, _mo_win(-0.02)))   # hand on her hip, the orb held up beside her: she looks at what she took
cclip("Sig_Morwenna_Flourish", (0, mo_ready),     # the orb rolled in her fingers while the other hand passes over it
    (13, dict(hold="l", r=((-0.4, -0.7, -0.45), (0.4, -0.8, 0.35)), l=((0.45, -0.6, -0.65), (0.05, -0.9, 0.3)), head=(12, 8, 4), turn=25)),
    (27, dict(hold="l", r=((-0.6, -0.65, -0.35), (0.05, -0.9, 0.45)), l=((0.45, -0.6, -0.65), (0.05, -0.9, 0.3)), head=(12, 4, 2), turn=-25)),
    (39, dict(hold="l", r=((-0.6, -0.2, -0.75), (-0.4, -0.6, -0.4)), l=((0.5, -0.55, -0.65), (0.12, -0.88, 0.4)), head=(4, 10, 4))),
    (52, mo_ready))
idle_loop("Sig_Morwenna_Idle", mo_ready, (both(breath(2.0), lambda: hips(0.01, 0, 0), lambda: nod(0, yaw=8)), both(breath(3.0), lambda: roll_hand("l", 12)), both(breath(2.0), lambda: hips(-0.01, 0, 0), lambda: nod(0, yaw=-6))))


# ==================================================================== BATCH 4: Pyrrhus, Leofric, Aldric, Ondessa (Legendary)
# ---------------- PYRRHUS SUNDERFLAME (defender, war hammer and round shield, Flame): a forge that walks. Every blow is struck as on an anvil.
PY_SH = ((0.4, -0.55, -0.75), (-0.2, -0.95, 0.0), (0.35, -1, 0.1))
def py_guard(b=0.0):
    pose(stand(0.3, 0.32, 0.1 + b, 0.0, wide=0.14), ((-0.75, 0.15, -0.65), (-0.75, -0.35, 0.35), (-0.55, 0.1, 0.85)), PY_SH, tw=10, le=6, head=(-5, 4, 0), grip_l=True)
clip("Sig_Pyrrhus_SunderBash", (0, py_guard),     # the hammer swung in level from his right, through the foe's guard and on past it
    (5, dict(on=stand(0.3, 0.38, 0.13, -0.07, wide=0.15), r=((-0.75, 0.6, -0.25), (-0.75, 0.6, 0.1), (-0.5, 0.85, 0.15)), l=((0.35, -0.75, -0.5), (-0.4, -0.9, 0.05), (0.2, -1, 0.1)), tw=-34, le=6, head=(-6, 26, 0), grip_l=True)),
    (9, dict(on=stand(0.68, 0.45, 0.16, 0.26, wide=0.15), r=((-0.35, -0.95, -0.12), (-0.2, -1, 0.0), (0.1, -1, 0.05)), l=((0.75, 0.2, -0.55), (0.45, -0.55, -0.1), (0.6, -1, 0.1)), tw=26, le=12, head=(-6, -14, 0), grip_l=True)),
    (12, dict(on=stand(0.68, 0.45, 0.16, 0.26, wide=0.15), r=((-0.05, -1, -0.12), (0.2, -0.98, 0.0), (0.75, -0.65, 0.1)), l=((0.8, 0.3, -0.5), (0.55, -0.45, -0.1), (0.7, -0.9, 0.1)), tw=36, le=12, head=(-6, -22, 0), grip_l=True)),
    (20, dict(on=stand(0.48, 0.38, 0.13, 0.12, wide=0.15), r=((-0.72, -0.42, -0.55), (-0.65, -0.72, 0.1), (-0.55, -0.6, 0.55)), l=((0.55, -0.3, -0.7), (0.0, -0.9, -0.1), (0.45, -1, 0.1)), tw=18, le=9, head=(-5, -4, 0), grip_l=True)),
    (30, py_guard))
clip("Sig_Pyrrhus_AnvilFall", (0, py_guard),      # the second blow, straight down: the hammer hauled up out at his right and let fall in front of him
    (5, dict(on=stand(0.26, 0.34, 0.06, -0.05, wide=0.15), r=((-0.9, 0.15, 0.38), (-0.7, 0.2, 0.7), (-0.45, 0.6, 0.65)), l=((0.45, -0.6, -0.65), (-0.2, -0.95, 0.1), (0.3, -1, 0.1)), tw=-20, le=-5, head=(-4, 14, 0), grip_l=True)),
    (9, dict(on=stand(0.62, 0.46, 0.2, 0.24, wide=0.15), r=((-0.32, -0.92, -0.25), (-0.25, -0.9, -0.35), (-0.15, -0.85, -0.5)), l=((0.75, 0.05, -0.6), (0.4, -0.65, -0.1), (0.55, -1, 0.1)), tw=20, le=22, head=(-8, -8, 0), grip_l=True)),
    (14, dict(on=stand(0.62, 0.46, 0.2, 0.23, wide=0.15), r=((-0.34, -0.88, -0.32), (-0.27, -0.85, -0.42), (-0.17, -0.8, -0.56)), l=((0.75, 0.05, -0.6), (0.4, -0.65, -0.1), (0.55, -1, 0.1)), tw=18, le=22, head=(-8, -7, 0), grip_l=True)),
    (22, dict(on=stand(0.45, 0.38, 0.14, 0.1, wide=0.15), r=((-0.7, -0.3, -0.65), (-0.65, -0.7, 0.05), (-0.65, -0.45, 0.6)), l=((0.5, -0.4, -0.7), (-0.05, -0.95, 0.0), (0.4, -1, 0.1)), tw=14, le=11, head=(-6, 0, 0), grip_l=True)),
    (31, py_guard))
_py_ring = lambda hit: dict(on=stand(0.34, 0.34, 0.12, 0.0, wide=0.17), r=(((-0.4, -0.7, -0.55), (0.1, -0.95, 0.05), (0.35, -0.75, 0.5)) if hit else ((-0.8, -0.25, -0.45), (-0.75, -0.45, 0.45), (-0.5, 0.0, 0.85))), l=((0.5, -0.7, -0.45), (-0.3, -0.9, 0.2), (0.0, -1, 0.1)), tw=6, le=6, head=(-6, 0, 0), grip_l=True)
clip("Sig_Pyrrhus_FlameBulwark", (0, py_guard), (5, _py_ring(False)), (9, _py_ring(True)),       # one ring of the hammer on the shield's rim, then the shield is driven out before everyone and held
    (15, dict(on=stand(0.55, 0.45, 0.2, 0.12, wide=0.18), r=((-0.85, 0.35, -0.35), (-0.8, 0.2, 0.4), (-0.5, 0.35, 0.8)), l=((0.2, -0.98, -0.12), (-0.25, -0.92, 0.3), (0.0, -1, 0.05)), tw=8, le=12, head=(-12, -4, 0), grip_l=True)),
    (25, dict(on=stand(0.55, 0.45, 0.21, 0.12, wide=0.18), r=((-0.85, 0.35, -0.38), (-0.8, 0.2, 0.36), (-0.52, 0.35, 0.78)), l=((0.22, -0.96, -0.16), (-0.27, -0.92, 0.27), (0.0, -1, 0.05)), tw=8, le=12, head=(-12, -4, 0), grip_l=True)),
    (37, py_guard))
clip("Sig_Pyrrhus_SunderQuake", (0, py_guard),    # he drops back a step and winds the hammer up behind him, heaves it over his shoulder, and breaks the ground from a deep wide stride (impact 17)
    (6, dict(on=stand(0.3, 0.42, 0.2, -0.1, wide=0.16), r=((-0.7, 0.55, -0.5), (-0.65, 0.6, -0.35), (-0.45, 0.85, -0.1)), l=((0.35, -0.85, -0.3), (-0.3, -0.9, 0.2), (0.1, -1, 0.1)), tw=-34, le=12, head=(-10, 28, 0), grip_l=True)),
    (12, dict(on=stand(0.26, 0.3, 0.02, 0.0, wide=0.15), r=((-0.85, 0.1, 0.55), (-0.6, 0.15, 0.8), (-0.35, 0.65, 0.7)), l=((0.85, -0.25, -0.1), (0.55, -0.6, 0.4), (0.6, -1, 0.1)), tw=-14, le=-12, head=(-14, 8, 0), grip_l=True)),
    (17, dict(on=stand(0.8, 0.62, 0.34, 0.26, wide=0.18), r=((-0.35, -0.9, -0.35 - 0), (-0.25, -0.78, -0.55 - 0), (-0.15, -0.9, -0.38)), l=((0.75, -0.2, -0.6), (0.35, -0.8, -0.25), (0.45, -1, 0.1)), tw=16, le=27, head=(-14, -8, 0), grip_l=True)),
    (27, dict(on=stand(0.8, 0.62, 0.34, 0.26, wide=0.18), r=((-0.35, -0.9, -0.35 - 0.05), (-0.25, -0.78, -0.55 - 0.05), (-0.15, -0.9, -0.38)), l=((0.75, -0.2, -0.6), (0.35, -0.8, -0.25), (0.45, -1, 0.1)), tw=16, le=26, head=(-14, -8, 0), grip_l=True)),
    (33, dict(on=stand(0.6, 0.45, 0.24, 0.16, wide=0.16), r=((-0.65, -0.55, -0.5), (-0.55, -0.75, -0.2), (-0.55, -0.75, 0.15)), l=((0.55, -0.4, -0.7), (0.0, -0.85, -0.2), (0.4, -1, 0.1)), tw=6, le=20, head=(-10, 0, 0), grip_l=True)),
    (39, dict(on=stand(0.4, 0.36, 0.16, 0.05, wide=0.14), r=((-0.75, -0.1, -0.68), (-0.7, -0.55, 0.15), (-0.65, -0.3, 0.6)), l=((0.45, -0.5, -0.72), (-0.12, -0.9, -0.05), (0.38, -1, 0.1)), tw=8, le=12, head=(-7, 2, 0), grip_l=True)),
    (48, py_guard))
_py_win = lambda d: dict(on=stand(0.16, 0.16, 0.02, 0.0, wide=0.14), r=((-0.8, 0.1, 0.4 - d), (-0.7, 0.15, 0.7), (-0.25, 0.8, 0.5)), l=((0.55, -0.1, -0.85), (0.2, -0.55, -0.6), (0.45, -1, 0.1)), tw=-6, le=-6, head=(-10, 12, 0), grip_l=True)
clip("Sig_Pyrrhus_Win", (0, py_guard), (9, _py_ring(False)), (13, _py_ring(True)), (24, _py_win(0.0)), (36, _py_win(0.06)), (50, _py_win(0.02)))      # one last ring on the shield, and the hammer goes up over his shoulder
clip("Sig_Pyrrhus_Flourish", (0, py_guard),       # he holds the hammer's head up like iron from the fire, turns it to see the other face, and nods
    (12, dict(on=stand(0.24, 0.24, 0.05, 0.0, wide=0.14), r=((-0.6, -0.5, -0.6), (-0.5, -0.8, 0.15), (-0.45, -0.5, 0.75)), l=((0.5, -0.2, -0.85), (0.05, -0.8, -0.4), (0.4, -1, 0.1)), tw=-4, le=2, head=(2, 20, 0), grip_l=True)),
    (24, dict(on=stand(0.24, 0.24, 0.05, 0.0, wide=0.14), r=((-0.6, -0.5, -0.6), (-0.5, -0.8, 0.15), (-0.45, -0.5, 0.75)), l=((0.5, -0.2, -0.85), (0.05, -0.8, -0.4), (0.4, -1, 0.1)), tw=-4, le=2, head=(4, 20, 0), grip_l=True, spin=90)),
    (34, dict(on=stand(0.24, 0.24, 0.05, 0.0, wide=0.14), r=((-0.6, -0.5, -0.6), (-0.5, -0.8, 0.15), (-0.45, -0.5, 0.75)), l=((0.5, -0.2, -0.85), (0.05, -0.8, -0.4), (0.4, -1, 0.1)), tw=-4, le=3, head=(10, 18, 0), grip_l=True, spin=90)),
    (50, py_guard))
idle_loop("Sig_Pyrrhus_Idle", py_guard, (both(breath(3.0, 0.014), lambda: nod(0, yaw=-8)), both(breath(4.0, 0.024), lambda: roll_hand("r", 6)), both(breath(3.0, 0.014), lambda: nod(0, yaw=8))))

# ---------------- LEOFRIC TIDEWARDEN (defender, long spear and tall shield, Tide): a breakwater. He gives ground like water and comes back with all of it.
LE_SH = ((0.3, -0.72, -0.62), (-0.4, -0.9, 0.1), (0.2, -1, 0.05))
def le_guard(b=0.0):
    pose(stand(0.34, 0.34, 0.1 + b, 0.0, wide=0.11), ((-0.78, 0.3, -0.57), (-0.7, -0.65, 0.1), (-0.48, -0.68, 0.55)), LE_SH, tw=14, le=5, head=(-4, -4, 0), grip_l=True)
clip("Sig_Leofric_TideThrust", (0, le_guard),     # drawn back with the ebb behind the shield, then the spear run out over its edge
    (5, dict(on=stand(0.3, 0.4, 0.13, -0.09, wide=0.11), r=((-0.65, 0.6, -0.35), (-0.4, -0.88, 0.05), (-0.1, -1, 0.05)), l=((0.3, -0.85, -0.4), (-0.4, -0.9, 0.15), (0.1, -1, 0.05)), tw=-28, le=6, head=(-5, 24, 0), grip_l=True)),
    (9, dict(on=stand(0.72, 0.44, 0.16, 0.28, wide=0.11), r=((-0.22, -1, -0.02), (-0.1, -1, 0.0), (0, -1, -0.02)), l=((0.75, 0.1, -0.6), (0.35, -0.7, -0.2), (0.55, -1, 0.1)), tw=28, le=11, head=(-6, -18, 0), grip_l=True)),
    (13, dict(on=stand(0.72, 0.44, 0.16, 0.26, wide=0.11), r=((-0.23, -0.98, -0.05), (-0.11, -1, -0.03), (0, -1, -0.04)), l=((0.75, 0.1, -0.6), (0.35, -0.7, -0.2), (0.55, -1, 0.1)), tw=25, le=11, head=(-6, -16, 0), grip_l=True)),
    (21, dict(on=stand(0.48, 0.38, 0.12, 0.1, wide=0.11), r=((-0.65, -0.15, -0.7), (-0.5, -0.85, 0.05), (-0.25, -0.9, 0.3)), l=((0.5, -0.45, -0.68), (-0.05, -0.92, 0.0), (0.35, -1, 0.05)), tw=16, le=8, head=(-5, -8, 0), grip_l=True)),
    (30, le_guard))
clip("Sig_Leofric_FlukeSlam", (0, le_guard),      # the spear lifted out at his right and brought down flat across the foe, a whale's tail on the water
    (5, dict(on=stand(0.3, 0.36, 0.06, -0.05, wide=0.12), r=((-0.9, 0.1, 0.35), (-0.72, 0.05, 0.7), (-0.75, 0.25, 0.6)), l=((0.4, -0.65, -0.6), (-0.3, -0.92, 0.1), (0.25, -1, 0.05)), tw=-24, le=-5, head=(-5, 18, 0), grip_l=True)),
    (9, dict(on=stand(0.62, 0.42, 0.18, 0.22, wide=0.12), r=((-0.38, -0.92, -0.2), (-0.28, -0.94, -0.22), (-0.15, -0.95, -0.25)), l=((0.75, 0.0, -0.62), (0.35, -0.7, -0.15), (0.5, -1, 0.1)), tw=22, le=18, head=(-8, -10, 0), grip_l=True)),
    (14, dict(on=stand(0.62, 0.42, 0.18, 0.21, wide=0.12), r=((-0.4, -0.88, -0.27), (-0.3, -0.92, -0.27), (-0.17, -0.94, -0.28)), l=((0.75, 0.0, -0.62), (0.35, -0.7, -0.15), (0.5, -1, 0.1)), tw=20, le=18, head=(-8, -9, 0), grip_l=True)),
    (22, dict(on=stand(0.46, 0.37, 0.13, 0.1, wide=0.11), r=((-0.7, -0.15, -0.68), (-0.6, -0.78, 0.0), (-0.4, -0.85, 0.25)), l=((0.48, -0.45, -0.7), (-0.08, -0.93, 0.0), (0.33, -1, 0.05)), tw=17, le=9, head=(-5, -6, 0), grip_l=True)),
    (31, le_guard))
clip("Sig_Leofric_SeaWall", (0, le_guard),        # spear stood upright at his side, the shield carried across like a rising sea and set down in front of them all
    (7, dict(on=stand(0.24, 0.26, 0.04, -0.03, wide=0.13), r=((-0.92, 0.1, -0.4), (-0.8, -0.42, 0.25), (-0.2, -0.05, 1)), l=((0.88, -0.35, -0.05), (0.65, -0.65, 0.3), (0.7, -0.8, 0.0)), tw=-10, le=-5, head=(-8, 4, 0), grip_l=True)),
    (14, dict(on=stand(0.5, 0.42, 0.22, 0.1, wide=0.15), r=((-0.9, 0.05, -0.45), (-0.78, -0.48, 0.2), (-0.18, -0.05, 1)), l=((0.25, -0.92, -0.35), (-0.35, -0.9, -0.05), (0.0, -1, 0.0)), tw=8, le=13, head=(-12, 0, 0), grip_l=True)),
    (25, dict(on=stand(0.5, 0.42, 0.23, 0.1, wide=0.15), r=((-0.9, 0.05, -0.47), (-0.78, -0.48, 0.17), (-0.18, -0.05, 1)), l=((0.27, -0.9, -0.38), (-0.37, -0.9, -0.08), (0.0, -1, 0.0)), tw=8, le=13, head=(-12, 0, 0), grip_l=True)),
    (37, le_guard))
def le_air(z, r, le, hd):
    def f():
        reset(); airborne(z, 0.08, 0.7); lean(le); nod(hd); arm_to("l", V(0.85, -0.3, 0.1), V(0.55, -0.7, 0.4)); face_shield(V(0.4, -1, 0.1))
        arm_to("r", V(*r[0]), V(*r[1])); point_weapon("r", V(*r[2])); finish_pose(weapon_l=True)
    return f
clip("Sig_Leofric_Breach", (0, le_guard),         # he goes under behind the shield, breaks the surface spear first, and comes down with the sea on top of them (impact 21)
    (7, dict(on=stand(0.34, 0.34, 0.3, 0.0, wide=0.14), r=((-0.75, 0.3, -0.6), (-0.7, -0.35, -0.25), (-0.45, -0.85, 0.1)), l=((0.25, -0.85, -0.45), (-0.45, -0.85, 0.2), (0.1, -1, 0.05)), le=24, head=(-16, 0, 0), grip_l=True)),
    (13, le_air(0.45, ((-0.82, -0.1, 0.6), (-0.5, -0.1, 0.88), (-0.3, -0.15, 0.95)), -8, -14)),
    (17, le_air(0.48, ((-0.85, 0.0, 0.55), (-0.6, 0.0, 0.8), (-0.65, -0.05, 0.75)), -6, -4)),
    (21, dict(on=stand(0.6, 0.5, 0.3, 0.12, wide=0.16), r=((-0.45, -0.85, -0.3), (-0.35, -0.88, -0.35), (-0.2, -0.95, -0.25)), l=((0.75, -0.15, -0.55), (0.3, -0.75, -0.15), (0.45, -1, 0.1)), tw=12, le=26, head=(-14, -4, 0), grip_l=True)),
    (29, dict(on=stand(0.6, 0.5, 0.3, 0.12, wide=0.16), r=((-0.47, -0.82, -0.35), (-0.37, -0.86, -0.38), (-0.22, -0.95, -0.27)), l=((0.75, -0.15, -0.57), (0.3, -0.75, -0.17), (0.45, -1, 0.1)), tw=12, le=25, head=(-14, -4, 0), grip_l=True)),
    (38, dict(on=stand(0.44, 0.4, 0.17, 0.06, wide=0.13), r=((-0.72, -0.1, -0.68), (-0.6, -0.78, -0.05), (-0.35, -0.85, 0.3)), l=((0.45, -0.5, -0.68), (-0.12, -0.92, -0.02), (0.3, -1, 0.05)), tw=13, le=13, head=(-8, -4, 0), grip_l=True)),
    (47, le_guard))
_le_win = lambda d: dict(on=stand(0.12, 0.12, 0.0, 0.0, wide=0.11), r=((-0.92, 0.0, -0.4 + d), (-0.8, -0.42, 0.3), (-0.12, 0.0, 1)), l=((0.45, -0.35, -0.8), (-0.35, -0.85, -0.15), (0.2, -1, 0.05)), le=-4, head=(-8, 6, 0), grip_l=True)
clip("Sig_Leofric_Win", (0, le_guard), (10, _le_win(0.12)), (14, _le_win(-0.02)), (30, _le_win(0.0)), (46, _le_win(-0.02)))      # the butt of the spear knocked once on the ground: the watch is kept
clip("Sig_Leofric_Flourish", (0, le_guard),       # the spear stood up and turned in his fist while he looks out along the coast, left and right
    (12, dict(on=stand(0.18, 0.18, 0.03, 0.0, wide=0.11), r=((-0.92, 0.0, -0.42), (-0.8, -0.5, 0.25), (-0.18, -0.05, 1)), l=((0.45, -0.35, -0.8), (-0.2, -0.88, -0.2), (0.25, -1, 0.05)), le=-1, head=(-5, 26, 0), grip_l=True)),
    (24, dict(on=stand(0.18, 0.18, 0.03, 0.0, wide=0.11), r=((-0.92, 0.0, -0.42), (-0.8, -0.5, 0.25), (-0.18, -0.05, 1)), l=((0.45, -0.35, -0.8), (-0.2, -0.88, -0.2), (0.25, -1, 0.05)), le=-1, head=(-5, 4, 0), grip_l=True, spin=90)),
    (36, dict(on=stand(0.18, 0.18, 0.03, 0.0, wide=0.11), r=((-0.92, 0.0, -0.42), (-0.8, -0.5, 0.25), (-0.18, -0.05, 1)), l=((0.45, -0.35, -0.8), (-0.2, -0.88, -0.2), (0.25, -1, 0.05)), le=-1, head=(-5, -24, 0), grip_l=True, spin=90)),
    (45, dict(on=stand(0.26, 0.26, 0.06, 0.0, wide=0.11), r=((-0.88, 0.15, -0.48), (-0.78, -0.58, 0.18), (-0.62, -0.35, 0.72)), l=((0.38, -0.55, -0.72), (-0.3, -0.9, -0.05), (0.22, -1, 0.05)), tw=7, le=2, head=(-4, -14, 0), grip_l=True, spin=45)),
    (54, le_guard))
idle_loop("Sig_Leofric_Idle", le_guard, (both(breath(2.5, 0.012), lambda: hips(0.014, 0, 0), lambda: nod(0, yaw=10)), both(breath(3.5, 0.02), lambda: nod(-2)), both(breath(2.5, 0.012), lambda: hips(-0.014, 0, 0), lambda: nod(0, yaw=-8))))

# ---------------- SIR ALDRIC TWINSHADE (defender, longsword and starred shield, Shadow): a duellist in plate. Each move has an echo.
AL_SH = ((0.35, -0.7, -0.6), (-0.3, -0.93, 0.15), (0.3, -1, 0.1))
def al_guard(b=0.0):
    pose(stand(0.28, 0.3, 0.07 + b, 0.0, wide=0.1), ((-0.85, 0.22, -0.45), (-0.82, -0.3, 0.42), (-0.4, -0.65, 0.7)), AL_SH, tw=12, le=3, head=(-3, -3, 0), grip_l=True)
clip("Sig_Aldric_TwinStrike", (0, al_guard),      # the first of the pair: high on his right, down across to his left hip
    (4, dict(on=stand(0.28, 0.27, 0.07, -0.05, wide=0.1), r=((-0.9, 0.2, 0.3), (-0.75, 0.15, 0.65), (-0.5, 0.55, 0.7)), l=((0.4, -0.7, -0.55), (-0.3, -0.93, 0.15), (0.25, -1, 0.1)), tw=-24, le=0, head=(-4, 18, 0), grip_l=True)),
    (8, dict(on=stand(0.57, 0.27, 0.105, 0.22, wide=0.1), r=((-0.25, -0.97, -0.08), (-0.1, -0.98, -0.15), (0.15, -0.95, -0.25)), l=((0.78, 0.15, -0.55), (0.45, -0.6, 0.0), (0.6, -1, 0.1)), tw=26, le=12, head=(-6, -14, 0), grip_l=True)),
    (12, dict(on=stand(0.57, 0.27, 0.105, 0.21, wide=0.1), r=((0.05, -0.9, -0.42), (0.35, -0.75, -0.5), (0.7, -0.5, -0.5)), l=((0.8, 0.25, -0.5), (0.55, -0.5, 0.0), (0.7, -0.9, 0.1)), tw=34, le=13, head=(-7, -20, 0), grip_l=True)),
    (20, dict(on=stand(0.38, 0.23, 0.075, 0.09, wide=0.1), r=((-0.6, -0.35, -0.68), (-0.45, -0.85, 0.1), (-0.15, -0.9, 0.35)), l=((0.55, -0.35, -0.68), (0.05, -0.9, 0.05), (0.45, -1, 0.1)), tw=18, le=7, head=(-4, -8, 0), grip_l=True)),
    (29, al_guard))
clip("Sig_Aldric_SecondCut", (0, al_guard), (4, dict(on=stand(0.3, 0.26, 0.1, -0.01, wide=0.1), r=((-0.55, -0.55, -0.65), (-0.2, -0.95, -0.2), (-0.1, -0.95, -0.3)), l=((0.5, -0.65, -0.3), (-0.05, -0.93, 0.3), (0.3, -1, 0.1)), tw=18, le=6, head=(-4, -10, 0), grip_l=True)),       # and its echo: the blade comes back the other way, level, from behind the shield
    (8, dict(on=stand(0.32, 0.27, 0.12, -0.02, wide=0.1), r=((0.05, -0.85, -0.45), (0.65, -0.7, -0.1), (0.9, 0.05, 0.1)), l=((0.55, -0.65, -0.1), (0.1, -0.9, 0.35), (0.35, -1, 0.1)), tw=30, le=8, head=(-5, -18, 0), grip_l=True)),
    (10, dict(on=stand(0.52, 0.27, 0.098, 0.18, wide=0.1), r=((-0.35, -0.95, 0.0), (-0.3, -0.97, 0.02), (-0.15, -1, 0.02)), l=((0.72, 0.05, -0.6), (0.35, -0.7, 0.0), (0.5, -1, 0.1)), tw=2, le=9, head=(-6, 2, 0), grip_l=True)),
    (12, dict(on=stand(0.52, 0.27, 0.098, 0.18, wide=0.1), r=((-0.8, -0.55, 0.02), (-0.85, -0.5, 0.08), (-0.95, -0.25, 0.12)), l=((0.65, -0.25, -0.65), (0.2, -0.85, 0.0), (0.45, -1, 0.1)), tw=-18, le=7, head=(-6, 16, 0), grip_l=True)),
    (21, dict(on=stand(0.36, 0.23, 0.075, 0.07, wide=0.1), r=((-0.85, -0.1, -0.45), (-0.78, -0.4, 0.35), (-0.65, -0.5, 0.55)), l=((0.45, -0.55, -0.62), (-0.1, -0.93, 0.1), (0.35, -1, 0.1)), tw=0, le=5, head=(-4, 6, 0), grip_l=True)),
    (31, al_guard))
clip("Sig_Aldric_SecondShadow", (0, al_guard),    # blade laid along the shield's edge, a bow of the head; then he opens both, and there are two of him
    (7, dict(on=stand(0.2, 0.16, 0.05, 0.0, wide=0.1), r=((-0.55, -0.7, -0.45), (0.0, -0.95, 0.25), (0.45, -0.25, 0.85)), l=((0.55, -0.7, -0.4), (-0.2, -0.95, 0.15), (0.0, -1, 0.1)), le=6, head=(12, 0, 0), grip_l=True)),
    (13, dict(on=stand(0.36, 0.27, 0.098, 0.04, wide=0.11), r=((-0.92, -0.2, -0.1), (-0.85, -0.35, 0.35), (-0.75, -0.45, 0.6)), l=((0.88, -0.4, -0.15), (0.45, -0.85, 0.25), (0.25, -1, 0.05)), le=2, head=(-10, 0, 0), grip_l=True)),
    (24, dict(on=stand(0.36, 0.27, 0.105, 0.04, wide=0.11), r=((-0.92, -0.2, -0.15), (-0.85, -0.35, 0.3), (-0.77, -0.45, 0.57)), l=((0.86, -0.42, -0.2), (0.42, -0.87, 0.22), (0.25, -1, 0.05)), le=2, head=(-10, 0, 0), grip_l=True)),
    (36, al_guard))
clip("Sig_Aldric_EclipseWall", (0, al_guard),     # he covers the light with the shield and holds it there; the blade goes up in its dark, and the whole wall of it comes down on them (impact 19)
    (6, dict(on=stand(0.26, 0.24, 0.05, -0.03, wide=0.11), r=((-0.85, 0.2, -0.45), (-0.8, 0.1, -0.35), (-0.75, 0.45, -0.35)), l=((0.9, -0.25, 0.3), (0.65, -0.3, 0.75), (0.45, -0.9, 0.2)), tw=-8, le=-7, head=(-14, -6, 0), grip_l=True)),
    (10, dict(on=stand(0.26, 0.24, 0.06, -0.04, wide=0.11), r=((-0.9, 0.22, -0.25), (-0.88, 0.1, -0.05), (-0.8, 0.45, 0.0)), l=((0.9, -0.25, 0.33), (0.63, -0.3, 0.78), (0.45, -0.9, 0.2)), tw=-12, le=-8, head=(-15, -4, 0), grip_l=True)),
    (15, dict(on=stand(0.28, 0.29, 0.04, -0.06, wide=0.11), r=((-0.88, 0.12, 0.45), (-0.65, 0.12, 0.78), (-0.4, 0.5, 0.8)), l=((0.6, -0.6, -0.35), (0.0, -0.95, 0.25), (0.3, -1, 0.1)), tw=-24, le=-6, head=(-8, 18, 0), grip_l=True)),
    (19, dict(on=stand(0.62, 0.27, 0.173, 0.24, wide=0.11), r=((-0.32, -0.93, -0.2), (-0.2, -0.93, -0.3), (0.05, -0.92, -0.42)), l=((0.72, -0.1, -0.6), (0.3, -0.8, 0.0), (0.45, -1, 0.1)), tw=24, le=22, head=(-10, -11, 0), grip_l=True)),
    (27, dict(on=stand(0.62, 0.27, 0.173, 0.23, wide=0.11), r=((-0.34, -0.9, -0.26), (-0.22, -0.9, -0.36), (0.03, -0.9, -0.46)), l=((0.72, -0.1, -0.62), (0.3, -0.8, -0.03), (0.45, -1, 0.1)), tw=22, le=22, head=(-10, -10, 0), grip_l=True)),
    (36, dict(on=stand(0.36, 0.24, 0.098, 0.07, wide=0.11), r=((-0.75, -0.1, -0.62), (-0.68, -0.68, 0.15), (-0.35, -0.85, 0.42)), l=((0.48, -0.5, -0.65), (-0.1, -0.93, 0.08), (0.36, -1, 0.1)), tw=15, le=9, head=(-6, -5, 0), grip_l=True)),
    (46, al_guard))
_al_win = lambda d: dict(on=stand(0.2, 0.18, 0.04, 0.0, wide=0.08), r=((-0.88, -0.15, -0.5 + d), (-0.7, -0.55, 0.45), (-0.15, -0.05, 1)), l=((0.5, -0.05, -0.88), (0.2, -0.55, -0.7), (0.5, -1, 0.0)), tw=8, le=4, head=(-7 + 60 * d, 0, 0), grip_l=True)
clip("Sig_Aldric_Win", (0, al_guard), (11, _al_win(0.0)), (20, _al_win(0.12)), (32, _al_win(0.0)), (46, _al_win(-0.02)))      # the blade upright before him in salute, a short bow, and up again
clip("Sig_Aldric_Flourish", (0, al_guard),        # the blade brought level out at his side, sighted along, turned to its other edge
    (12, dict(on=stand(0.2, 0.2, 0.04, 0.0, wide=0.1), r=((-0.85, -0.35, -0.3), (-0.75, -0.6, 0.2), (-0.75, -0.6, 0.25)), l=((0.45, -0.35, -0.8), (-0.15, -0.88, -0.2), (0.3, -1, 0.1)), tw=-10, le=0, head=(0, 24, 4), grip_l=True)),
    (24, dict(on=stand(0.2, 0.2, 0.04, 0.0, wide=0.1), r=((-0.85, -0.35, -0.3), (-0.75, -0.6, 0.2), (-0.75, -0.6, 0.25)), l=((0.45, -0.35, -0.8), (-0.15, -0.88, -0.2), (0.3, -1, 0.1)), tw=-10, le=0, head=(0, 24, 4), grip_l=True, spin=90)),
    (35, dict(on=stand(0.2, 0.2, 0.04, 0.0, wide=0.1), r=((-0.85, -0.35, -0.3), (-0.75, -0.6, 0.2), (-0.75, -0.6, 0.25)), l=((0.45, -0.35, -0.8), (-0.15, -0.88, -0.2), (0.3, -1, 0.1)), tw=-10, le=0, head=(4, 22, 2), grip_l=True, spin=180)),
    (52, lambda: (al_guard(), spin_held("r", 360), grip("r", 0.0))))
idle_loop("Sig_Aldric_Idle", al_guard, (both(breath(2.5, 0.01), lambda: nod(0, yaw=-9)), both(breath(3.5, 0.018), lambda: roll_hand("r", 7)), both(breath(2.5, 0.01), lambda: nod(0, yaw=9))))

# ---------------- ONDESSA MIREBLOOM (keeper, a long wisp-lit staff, Shadow): something old in a slow marsh. Her hands move as if through water.
ON_L = ((0.45, -0.25, -0.85), (0.3, -0.75, -0.3))
def on_ready(sway=0.0):
    pose(stand(0.14, 0.14, 0.02, 0.0, wide=0.05), ((-0.86, 0.02, -0.52), (-0.74, -0.6, 0.12), (-0.28, -0.1, 0.95)), ON_L, tw=-6, le=2, head=(2, 6, 3), open_l=0.25)
    if sway: hips(sway, 0, 0)
clip("Sig_Ondessa_MireGrasp", (0, on_ready),      # the open hand let down low, turned over, and closed as it comes up: something under the foe takes hold (release 11)
    (6, dict(on=stand(0.16, 0.24, 0.07, -0.04, wide=0.06), r=((-0.8, 0.15, -0.5), (-0.7, -0.4, 0.3), (-0.3, -0.1, 0.95)), l=((0.5, -0.35, -0.85), (0.35, -0.75, -0.6)), tw=20, le=8, head=(8, -10, 0), open_l=0.05)),
    (11, dict(on=stand(0.4, 0.28, 0.08, 0.14, wide=0.06), r=((-0.85, 0.3, -0.4), (-0.75, -0.15, 0.4), (-0.35, 0.0, 0.93)), l=((0.25, -0.97, -0.1), (0.08, -0.98, 0.25)), tw=-24, le=10, head=(-2, 16, 0), open_l=0.05)),
    (17, dict(on=stand(0.4, 0.28, 0.08, 0.13, wide=0.06), r=((-0.85, 0.3, -0.42), (-0.75, -0.15, 0.38), (-0.35, 0.0, 0.93)), l=((0.27, -0.93, -0.2), (0.1, -0.95, 0.32)), tw=-22, le=9, head=(-2, 15, 0), open_l=0.75)),
    (31, on_ready))
clip("Sig_Ondessa_WispRing", (0, on_ready),       # the staff's light carried in one slow circle round them, her free hand following it
    (6, dict(on=stand(0.16, 0.16, 0.04, 0.0, wide=0.06), r=((-0.85, -0.4, -0.42), (-0.72, -0.68, 0.1), (-0.5, -0.3, 0.8)), l=((0.6, -0.55, -0.5), (0.2, -0.9, 0.2)), tw=-12, le=4, head=(4, 8, 0), open_l=0.15)),
    (12, dict(on=stand(0.2, 0.2, 0.03, 0.0, wide=0.07), r=((-0.9, -0.25, 0.1), (-0.75, -0.3, 0.6), (-0.7, -0.3, 0.65)), l=((0.85, -0.3, 0.05), (0.7, -0.4, 0.5)), tw=-8, le=-7, head=(-12, 4, 0), open_l=0.08)),
    (23, dict(on=stand(0.2, 0.2, 0.03, 0.0, wide=0.07), r=((-0.92, -0.22, 0.02), (-0.78, -0.3, 0.55), (-0.72, -0.25, 0.65)), l=((0.88, -0.25, -0.02), (0.75, -0.38, 0.42)), tw=-8, le=-6, head=(-10, 4, 0), open_l=0.08)),
    (31, dict(on=stand(0.17, 0.17, 0.03, 0.0, wide=0.06), r=((-0.9, -0.05, -0.42), (-0.75, -0.55, 0.3), (-0.45, -0.2, 0.88)), l=((0.7, -0.3, -0.5), (0.55, -0.65, 0.05)), tw=-7, le=-1, head=(-3, 5, 1), open_l=0.18)),
    (40, on_ready))
clip("Sig_Ondessa_DrownTheLight", (0, on_ready),  # she draws the lights in to the staff, lifts it as they gather, and lays it down level: every light goes under (release 19)
    (7, dict(on=stand(0.16, 0.16, 0.06, 0.0, wide=0.06), r=((-0.55, -0.6, -0.6), (-0.25, -0.95, 0.1), (0.05, -0.25, 0.97)), l=((0.55, -0.55, -0.6), (-0.1, -0.95, 0.05)), le=10, head=(14, 0, 0), open_l=0.5)),
    (13, dict(on=stand(0.12, 0.12, 0.0, 0.0, wide=0.05), r=((-0.88, -0.1, 0.45), (-0.6, -0.1, 0.8), (-0.4, 0.1, 0.92)), l=((0.88, -0.1, 0.35), (0.65, -0.15, 0.75)), le=-9, head=(-16, 0, 0), open_l=0.08)),
    (19, dict(on=stand(0.42, 0.32, 0.14, 0.12, wide=0.08), r=((-0.55, -0.8, -0.25), (-0.4, -0.9, -0.15), (-0.6, -0.8, -0.05)), l=((0.55, -0.8, -0.25), (0.35, -0.9, -0.3)), le=18, head=(-4, 0, 0), open_l=0.05)),
    (31, dict(on=stand(0.42, 0.32, 0.16, 0.12, wide=0.08), r=((-0.57, -0.75, -0.35), (-0.42, -0.88, -0.22), (-0.62, -0.78, -0.08)), l=((0.57, -0.75, -0.38), (0.37, -0.85, -0.4)), le=20, head=(-3, 0, 0), open_l=0.05)),
    (41, dict(on=stand(0.26, 0.22, 0.08, 0.05, wide=0.06), r=((-0.88, -0.1, -0.5), (-0.72, -0.65, 0.1), (-0.5, -0.45, 0.75)), l=((0.5, -0.45, -0.72), (0.32, -0.85, -0.3)), tw=-3, le=9, head=(0, 3, 1), open_l=0.2)),
    (46, dict(on=stand(0.2, 0.18, 0.05, 0.02, wide=0.055), r=((-0.84, -0.08, -0.58), (-0.7, -0.65, 0.14), (-0.4, -0.25, 0.9)), l=((0.48, -0.35, -0.8), (0.31, -0.8, -0.3)), tw=-5, le=5, head=(1, 5, 2), open_l=0.22)),
    (54, on_ready))
_on_win = lambda d: dict(on=stand(0.1, 0.1, 0.01, 0.0, wide=0.05), r=((-0.75, -0.2, -0.6), (-0.6, -0.65, 0.35), (-0.15, 0.0, 1)), l=((0.55, -0.55, -0.55 + d), (0.3, -0.7, 0.6)), ti=-3, le=-3, head=(-2, -16, -5), open_l=0.12)
clip("Sig_Ondessa_Win", (0, on_ready), (14, _on_win(0.0)), (30, _on_win(0.06)), (48, _on_win(0.02)))       # a wisp settles on her raised palm and she watches it
clip("Sig_Ondessa_Flourish", (0, on_ready),       # both hands about the staff's light, her head bent to hear what it says, then let go
    (14, dict(on=stand(0.12, 0.12, 0.02, 0.0, wide=0.05), r=((-0.65, -0.35, -0.65), (-0.45, -0.85, 0.15), (-0.1, -0.2, 0.98)), l=((0.45, -0.65, -0.55), (-0.25, -0.85, 0.35)), ti=2, le=4, head=(8, 14, 10), open_l=0.15)),
    (32, dict(on=stand(0.12, 0.12, 0.02, 0.0, wide=0.05), r=((-0.65, -0.35, -0.65), (-0.45, -0.85, 0.18), (-0.1, -0.2, 0.98)), l=((0.45, -0.65, -0.55), (-0.22, -0.85, 0.4)), ti=3, le=5, head=(11, 16, 12), open_l=0.08)),
    (54, on_ready))
idle_loop("Sig_Ondessa_Idle", on_ready, (both(breath(3.0), lambda: hips(0.014, 0, 0), lambda: nod(0, yaw=-9)), both(breath(4.0), lambda: nod(3)), both(breath(3.0), lambda: hips(-0.014, 0, 0), lambda: nod(0, yaw=7))))


# ==================================================================== BATCH 5: Obrecht, Nyssa, Wick (Legendary)
# ---------------- OBRECHT, THE LAST HEARTH (a stone giant with a fire-iron poker, Flame): a chimney that stood up. Slow to start, very hard to stop. His arms stay wide of his belly.
_lift = 0.02   # his stone soles
OB_L = ((0.55, -0.08, -0.83), (0.48, -0.57, -0.6))
def ob_guard(b=0.0):
    pose(stand(0.2, 0.22, 0.06 + b, 0.0, wide=0.14), ((-0.85, -0.12, -0.5), (-0.7, -0.62, 0.05), (-0.6, -0.35, 0.7)), OB_L, tw=6, le=5, head=(-4, 0, 0), open_l=0.75)
clip("Sig_Obrecht_PokerSlam", (0, ob_guard),      # the poker hauled up out at his right and dropped on them, hook first, with the whole chimney's weight
    (6, dict(on=stand(0.2, 0.26, 0.04, -0.05, wide=0.14), r=((-0.92, 0.1, 0.3), (-0.75, 0.05, 0.65), (-0.6, 0.4, 0.7)), l=((0.54, -0.27, -0.8), (0.4, -0.78, -0.46)), tw=-18, le=-4, head=(-4, 12, 0), open_l=0.75)),
    (10, dict(on=stand(0.48, 0.36, 0.098, 0.2, wide=0.15), r=((-0.5, -0.86, -0.2), (-0.4, -0.88, -0.28), (-0.25, -0.88, -0.42)), l=((0.63, 0.07, -0.77), (0.56, -0.38, -0.64)), tw=14, le=15, head=(-6, -8, 0), open_l=0.75)),
    (15, dict(on=stand(0.48, 0.36, 0.098, 0.19, wide=0.15), r=((-0.52, -0.83, -0.26), (-0.42, -0.85, -0.34), (-0.27, -0.85, -0.47)), l=((0.62, 0.06, -0.78), (0.55, -0.39, -0.65)), tw=13, le=15, head=(-6, -7, 0), open_l=0.75)),
    (24, dict(on=stand(0.34, 0.28, 0.07, 0.08, wide=0.14), r=((-0.8, -0.35, -0.5), (-0.68, -0.72, -0.02), (-0.6, -0.65, 0.4)), l=((0.57, -0.03, -0.81), (0.52, -0.51, -0.61)), tw=9, le=9, head=(-5, -3, 0), open_l=0.75)),
    (35, ob_guard))
clip("Sig_Obrecht_RakeOut", (0, ob_guard),        # the second blow, the way a fire is raked: the hook swung in level from his right and dragged across
    (5, dict(on=stand(0.2, 0.28, 0.08, -0.06, wide=0.14), r=((-0.86, 0.4, -0.3), (-0.8, 0.45, 0.05), (-0.65, 0.75, 0.12)), l=((0.52, -0.35, -0.77), (0.34, -0.77, -0.51)), tw=-26, le=5, head=(-5, 20, 0), open_l=0.75)),
    (8, dict(on=stand(0.44, 0.34, 0.084, 0.18, wide=0.15), r=((-0.62, -0.78, -0.12), (-0.5, -0.86, 0.0), (-0.3, -0.95, 0.03)), l=((0.63, 0.08, -0.78), (0.59, -0.34, -0.64)), tw=12, le=10, head=(-6, -8, 0), open_l=0.75)),
    (11, dict(on=stand(0.44, 0.34, 0.084, 0.18, wide=0.15), r=((-0.5, -0.7, -0.45), (-0.15, -0.97, -0.05), (0.4, -0.9, 0.0)), l=((0.64, 0.14, -0.76), (0.62, -0.3, -0.65)), tw=24, le=10, head=(-6, -15, 0), open_l=0.75)),
    (20, dict(on=stand(0.32, 0.28, 0.09, 0.08, wide=0.14), r=((-0.78, -0.4, -0.48), (-0.62, -0.77, 0.02), (-0.5, -0.7, 0.4)), l=((0.58, 0.0, -0.81), (0.55, -0.47, -0.61)), tw=13, le=7, head=(-5, -5, 0), open_l=0.75)),
    (32, ob_guard))
clip("Sig_Obrecht_Hearthguard", (0, ob_guard),    # the poker stood on its end like a gatepost, his chest set square, and the open arm says: get behind me
    (7, dict(on=stand(0.16, 0.18, 0.09, 0.0, wide=0.15), r=((-0.82, -0.35, -0.42), (-0.6, -0.75, 0.2), (-0.25, -0.1, 0.96)), l=((0.5, -0.38, -0.77), (0.26, -0.82, -0.46)), tw=0, le=10, head=(4, 0, 0), open_l=0.6)),
    (13, dict(on=stand(0.22, 0.22, 0.07, 0.04, wide=0.17), r=((-0.88, -0.3, -0.3), (-0.68, -0.7, 0.12), (-0.2, -0.05, 0.98)), l=((0.95, -0.15, -0.1), (0.88, -0.4, 0.2)), tw=0, le=-5, head=(-8, 0, 0), open_l=0.15)),
    (25, dict(on=stand(0.22, 0.22, 0.08, 0.04, wide=0.17), r=((-0.88, -0.3, -0.33), (-0.68, -0.7, 0.09), (-0.2, -0.05, 0.98)), l=((0.95, -0.18, -0.15), (0.87, -0.44, 0.14)), tw=0, le=-4, head=(-7, 0, 0), open_l=0.15)),
    (38, ob_guard))
clip("Sig_Obrecht_FlueRoar", (0, ob_guard),       # he bends over his own fire and draws a breath through it, down and down, then stands up out of it with his arms thrown wide: the flue roars (release 18)
    (7, dict(on=stand(0.2, 0.2, 0.084, 0.0, wide=0.16), r=((-0.72, -0.5, -0.55), (-0.45, -0.88, -0.1), (-0.5, -0.8, -0.3)), l=((0.45, -0.31, -0.88), (0.35, -0.73, -0.56)), tw=0, le=14, head=(8, 0, 0), open_l=0.8)),
    (13, dict(on=stand(0.2, 0.2, 0.126, -0.02, wide=0.17), r=((-0.7, -0.48, -0.6), (-0.4, -0.9, -0.12), (-0.45, -0.82, -0.32)), l=((0.41, -0.28, -0.91), (0.31, -0.73, -0.58)), tw=0, le=20, head=(10, 0, 0), open_l=0.9)),
    (18, dict(on=stand(0.3, 0.24, 0.06, 0.08, wide=0.18), r=((-0.95, 0.0, 0.05), (-0.88, -0.2, 0.35), (-0.85, 0.0, 0.5)), l=((0.95, 0.0, 0.05), (0.88, -0.2, 0.35)), tw=0, le=-10, head=(-14, 0, 0), open_l=0.1)),
    (31, dict(on=stand(0.3, 0.24, 0.07, 0.08, wide=0.18), r=((-0.95, 0.0, 0.0), (-0.88, -0.24, 0.3), (-0.85, -0.03, 0.47)), l=((0.95, 0.0, 0.0), (0.88, -0.24, 0.3)), tw=0, le=-9, head=(-13, 0, 0), open_l=0.1)),
    (41, dict(on=stand(0.24, 0.23, 0.08, 0.03, wide=0.15), r=((-0.88, -0.08, -0.38), (-0.75, -0.52, 0.12), (-0.68, -0.25, 0.65)), l=((0.63, -0.06, -0.73), (0.6, -0.51, -0.48)), tw=3, le=2, head=(-6, 0, 0), open_l=0.5)),
    (52, ob_guard))
_ob_win = lambda d: dict(on=stand(0.12, 0.12, 0.03, 0.0, wide=0.14), r=((-0.92, -0.1, 0.2 + d), (-0.7, -0.15, 0.7), (-0.35, -0.05, 0.93)), l=((0.54, 0.0, -0.84), (0.33, -0.36, -0.82)), tw=0, le=-4, head=(-8, 4, 0), open_l=0.8)
clip("Sig_Obrecht_Win", (0, ob_guard), (12, _ob_win(0.05)), (20, _ob_win(-0.12)), (28, _ob_win(0.05)), (46, _ob_win(0.0)))      # the poker lifted over the village, twice: the fire is still in
clip("Sig_Obrecht_Flourish", (0, ob_guard),       # he looks down at the fire in his chest and warms his open hand at it
    (14, dict(on=stand(0.14, 0.16, 0.06, 0.0, wide=0.14), r=((-0.85, -0.1, -0.5), (-0.72, -0.6, 0.05), (-0.65, -0.4, 0.62)), l=((0.53, -0.44, -0.73), (-0.05, -0.92, -0.35)), tw=-3, le=6, head=(16, 4, 0), open_l=0.12)),
    (34, dict(on=stand(0.14, 0.16, 0.07, 0.0, wide=0.14), r=((-0.85, -0.1, -0.5), (-0.72, -0.6, 0.05), (-0.65, -0.4, 0.62)), l=((0.52, -0.43, -0.75), (-0.07, -0.89, -0.42)), tw=-3, le=7, head=(18, 7, 0), open_l=0.3)),
    (54, ob_guard))
idle_loop("Sig_Obrecht_Idle", ob_guard, (both(breath(2.5, 0.012), lambda: hips(0.012, 0, 0), lambda: nod(0, yaw=9)), both(breath(4.0, 0.024), lambda: nod(-2)), both(breath(2.5, 0.012), lambda: hips(-0.012, 0, 0), lambda: nod(0, yaw=-9))))

# ---------------- NYSSA DUSKWING (attacker, two curved daggers, moth wings, Shadow): she settles without a sound and is gone again. Low, quick, both blades always apart from her face.
_lift = 0.032   # her soles
def ny(on, r, l, tw=0.0, le=0.0, ti=0.0, head=(0, 0, 0), body=0.0):
    reset(); on(); twist(tw); lean(le); tilt(ti); nod(head[0], yaw=head[1], roll=head[2])
    arm_to("l", V(*l[0]), V(*l[1])); point_weapon("l", V(*l[2])); arm_to("r", V(*r[0]), V(*r[1])); point_weapon("r", V(*r[2]))
    if body: turn_body(body)
    finish_pose(weapon_l=True)
def nyk(**kw): return lambda: ny(**kw)
def ny_ready(b=0.0):
    ny(stand(0.34, 0.3, 0.13 + b, 0.0, wide=0.09), ((-0.72, 0.1, -0.66), (-0.55, -0.8, -0.1), (-0.35, -0.9, 0.2)), ((0.7, -0.2, -0.66), (0.42, -0.88, -0.08), (0.3, -0.93, 0.15)), tw=-8, le=14, head=(-12, 5, 0))
clip("Sig_Nyssa_DuskSlash", (0, ny_ready),        # the first of two: the right blade from behind her hip, up and across the foe at full reach
    (4, nyk(on=stand(0.34, 0.34, 0.16, -0.05, wide=0.09), r=((-0.8, 0.5, -0.4), (-0.75, 0.2, -0.55), (-0.5, 0.8, -0.25)), l=((0.5, -0.75, -0.45), (0.1, -0.98, 0.0), (0.3, -0.9, 0.25)), tw=-28, le=12, head=(-10, 22, 0))),
    (8, nyk(on=stand(0.6, 0.38, 0.17, 0.26, wide=0.09), r=((-0.3, -0.88, -0.38), (-0.18, -0.97, -0.12), (0.2, -0.97, -0.05)), l=((0.75, 0.45, -0.45), (0.65, 0.3, -0.6), (0.4, 0.75, -0.4)), tw=26, le=14, head=(-10, -14, 0))),
    (11, nyk(on=stand(0.6, 0.38, 0.17, 0.26, wide=0.09), r=((-0.05, -0.9, -0.42), (0.28, -0.95, -0.15), (0.88, -0.45, -0.1)), l=((0.75, 0.5, -0.42), (0.65, 0.35, -0.6), (0.4, 0.78, -0.4)), tw=34, le=14, head=(-10, -20, 0))),
    (18, nyk(on=stand(0.45, 0.34, 0.15, 0.12, wide=0.09), r=((-0.55, -0.45, -0.65), (-0.3, -0.93, -0.05), (-0.05, -0.98, 0.15)), l=((0.72, 0.1, -0.62), (0.55, -0.6, -0.45), (0.4, -0.85, -0.1)), tw=10, le=14, head=(-11, -4, 0))),
    (26, ny_ready))
clip("Sig_Nyssa_WingCut", (0, ny_ready),             # and the second: she turns through it, the left blade opened outward past the foe, the right folded back like a wing
    (5, nyk(on=stand(0.34, 0.3, 0.16, -0.03, wide=0.09), r=((-0.72, -0.35, -0.55), (-0.55, -0.8, 0.05), (-0.4, -0.9, 0.2)), l=((-0.25, -0.65, -0.7), (-0.85, 0.0, -0.45), (-0.35, 0.85, -0.3)), tw=34, le=14, head=(-10, -20, 0))),
    (8, nyk(on=stand(0.56, 0.36, 0.17, 0.24, wide=0.09), r=((-0.8, 0.35, -0.4), (-0.75, 0.15, -0.55), (-0.5, 0.75, -0.3)), l=((0.4, -0.86, -0.38), (0.25, -0.95, -0.15), (0.05, -1, -0.08)), tw=-24, le=13, head=(-10, 12, 0))),
    (11, nyk(on=stand(0.56, 0.36, 0.17, 0.24, wide=0.09), r=((-0.8, 0.45, -0.38), (-0.75, 0.25, -0.55), (-0.5, 0.8, -0.3)), l=((0.82, -0.52, -0.28), (0.85, -0.52, -0.08), (0.9, -0.42, -0.02)), tw=-34, le=13, head=(-10, 20, 0))),
    (19, nyk(on=stand(0.44, 0.33, 0.15, 0.12, wide=0.09), r=((-0.75, 0.2, -0.6), (-0.62, -0.62, -0.35), (-0.42, -0.88, 0.0)), l=((0.72, -0.35, -0.58), (0.55, -0.82, -0.02), (0.5, -0.85, 0.1)), tw=-14, le=14, head=(-11, 10, 0))),
    (28, ny_ready))
clip("Sig_Nyssa_EyesInTheDark", (0, ny_ready),    # she folds down over crossed blades, then rises with everything open: every eye on her wings looks at them (release 11)
    (6, nyk(on=stand(0.24, 0.22, 0.2, 0.0, wide=0.09), r=((-0.55, -0.6, -0.6), (0.3, -0.9, -0.3), (0.45, -0.75, -0.5)), l=((0.55, -0.55, -0.65), (-0.2, -0.88, -0.45), (-0.4, -0.7, -0.6)), le=22, head=(4, 0, 0))),
    (11, nyk(on=stand(0.24, 0.22, 0.03, 0.05, wide=0.1), r=((-0.94, 0.05, -0.05), (-0.92, -0.2, 0.2), (-0.8, -0.35, 0.45)), l=((0.94, 0.05, -0.05), (0.92, -0.2, 0.2), (0.8, -0.35, 0.45)), le=-7, head=(-10, 0, 0))),
    (21, nyk(on=stand(0.24, 0.22, 0.04, 0.05, wide=0.1), r=((-0.94, 0.03, -0.12), (-0.92, -0.24, 0.14), (-0.8, -0.38, 0.42)), l=((0.94, 0.03, -0.12), (0.92, -0.24, 0.14), (0.8, -0.38, 0.42)), le=-6, head=(-9, 0, 0))),
    (33, ny_ready))
def ny_air(z, ahead, r, l, le, hd):
    def f():
        reset(); airborne(z, ahead, 0.75); lean(le); nod(hd)
        arm_to("l", V(*l[0]), V(*l[1])); point_weapon("l", V(*l[2])); arm_to("r", V(*r[0]), V(*r[1])); point_weapon("r", V(*r[2])); finish_pose(weapon_l=True)
    return f
clip("Sig_Nyssa_DeathmothStrike", (0, ny_ready),  # she sinks, goes up without a sound, hangs there with the blades spread, and drops on one foe with both (impact 20)
    (6, nyk(on=stand(0.28, 0.26, 0.26, 0.0, wide=0.1), r=((-0.75, 0.45, -0.5), (-0.7, 0.2, -0.6), (-0.5, 0.75, -0.35)), l=((0.75, 0.45, -0.5), (0.7, 0.2, -0.6), (0.5, 0.75, -0.35)), le=26, head=(-20, 0, 0))),
    (12, ny_air(0.55, 0.08, ((-0.92, 0.0, 0.35), (-0.8, -0.05, 0.6), (-0.7, -0.2, 0.7)), ((0.92, 0.0, 0.35), (0.8, -0.05, 0.6), (0.7, -0.2, 0.7)), -8, -6)),
    (16, ny_air(0.58, 0.14, ((-0.88, 0.05, 0.45), (-0.7, 0.0, 0.72), (-0.65, 0.05, 0.75)), ((0.88, 0.05, 0.45), (0.7, 0.0, 0.72), (0.65, 0.05, 0.75)), -4, 4)),
    (20, nyk(on=stand(0.62, 0.42, 0.26, 0.2, wide=0.11), r=((-0.42, -0.86, -0.28), (-0.25, -0.92, -0.3), (-0.05, -0.93, -0.35)), l=((0.42, -0.86, -0.28), (0.25, -0.92, -0.3), (0.05, -0.93, -0.35)), le=26, head=(-16, 0, 0))),
    (28, nyk(on=stand(0.62, 0.42, 0.26, 0.2, wide=0.11), r=((-0.45, -0.82, -0.35), (-0.28, -0.9, -0.34), (-0.08, -0.92, -0.38)), l=((0.45, -0.82, -0.35), (0.28, -0.9, -0.34), (0.08, -0.92, -0.38)), le=25, head=(-15, 0, 0))),
    (37, nyk(on=stand(0.46, 0.35, 0.18, 0.08, wide=0.1), r=((-0.68, -0.15, -0.68), (-0.45, -0.87, -0.15), (-0.25, -0.95, 0.0)), l=((0.67, -0.35, -0.62), (0.38, -0.9, -0.15), (0.22, -0.96, 0.0)), tw=-4, le=18, head=(-13, 3, 0))),
    (46, ny_ready))
_ny_win = lambda d: dict(on=stand(0.14, 0.14, 0.03, 0.0, wide=0.04), r=((-0.85, 0.15, -0.5 + d), (-0.8, -0.35, 0.3), (-0.6, -0.4, 0.6)), l=((0.78, -0.1, -0.6), (0.6, -0.55, -0.45), (0.45, -0.75, -0.4)), tw=-10, ti=-3, le=-4, head=(-6, 14, -4))
clip("Sig_Nyssa_Win", (0, ny_ready), (11, nyk(**_ny_win(0.0))), (28, nyk(**_ny_win(0.1))), (46, nyk(**_ny_win(0.03))))       # up out of the crouch, one blade lifted out at her side, wings settling
clip("Sig_Nyssa_Flourish", (0, ny_ready),         # she stands and turns first one blade in her fingers, then the other, watching neither
    (12, nyk(on=stand(0.18, 0.18, 0.05, 0.0, wide=0.05), r=((-0.8, -0.05, -0.55), (-0.68, -0.65, 0.2), (-0.6, -0.7, 0.3)), l=((0.72, 0.0, -0.66), (0.5, -0.7, -0.45), (0.35, -0.85, -0.3)), tw=-6, le=3, head=(-5, 18, 0))),
    (24, lambda: (ny(stand(0.18, 0.18, 0.05, 0.0, wide=0.05), ((-0.8, -0.05, -0.55), (-0.68, -0.65, 0.2), (-0.6, -0.7, 0.3)), ((0.78, -0.05, -0.55), (0.66, -0.65, 0.18), (0.6, -0.72, 0.28)), le=3, head=(-5, 0, 0)), roll_hand("r", 60))),
    (36, lambda: (ny(stand(0.18, 0.18, 0.05, 0.0, wide=0.05), ((-0.72, 0.0, -0.66), (-0.5, -0.7, -0.45), (-0.35, -0.85, -0.3)), ((0.78, -0.05, -0.55), (0.66, -0.65, 0.18), (0.6, -0.72, 0.28)), tw=6, le=3, head=(-5, -18, 0)), roll_hand("l", -60))),
    (54, ny_ready))
idle_loop("Sig_Nyssa_Idle", ny_ready, (both(breath(2.0, 0.016), lambda: hips(0.016, 0, 0), lambda: nod(0, yaw=9)), both(breath(3.0, 0.028), lambda: roll_hand("r", 10)), both(breath(2.0, 0.016), lambda: hips(-0.016, 0, 0), lambda: nod(0, yaw=-11))))

# ---------------- SAINT WICK OF THE LAMPS (support, a lamplighter's pole, Flame): the boy who lit the street lamps. Easy on his feet, the lamp always kept upright and out of his eyes.
_lift = 0.0
WI_L = ((0.42, -0.1, -0.9), (0.28, -0.6, -0.5))
def wi_ready(sway=0.0):
    pose(stand(0.16, 0.14, 0.02, 0.0, wide=0.05), ((-0.86, 0.0, -0.52), (-0.74, -0.6, 0.12), (-0.26, -0.12, 0.95)), WI_L, tw=-4, le=1, head=(-2, 5, 0), open_l=0.3)
clip("Sig_Wick_LampSpark", (0, wi_ready),         # the pole tipped back over his shoulder and cast forward like a line: the spark goes off the hook (release 11)
    (6, dict(on=stand(0.16, 0.24, 0.05, -0.05, wide=0.06), r=((-0.9, 0.3, -0.15), (-0.8, 0.1, 0.55), (-0.5, 0.5, 0.75)), l=((0.45, -0.8, -0.35), (0.2, -0.95, 0.1)), tw=-20, le=-3, head=(-3, 16, 0), open_l=0.15)),
    (11, dict(on=stand(0.42, 0.28, 0.08, 0.15, wide=0.06), r=((-0.5, -0.86, -0.1), (-0.35, -0.93, 0.05), (-0.3, -0.9, 0.38)), l=((0.72, 0.25, -0.55), (0.6, -0.2, -0.65)), tw=18, le=9, head=(-5, -12, 0), open_l=0.2)),
    (17, dict(on=stand(0.42, 0.28, 0.08, 0.14, wide=0.06), r=((-0.52, -0.83, -0.16), (-0.37, -0.92, 0.0), (-0.32, -0.89, 0.36)), l=((0.72, 0.22, -0.57), (0.6, -0.22, -0.65)), tw=16, le=8, head=(-5, -10, 0), open_l=0.2)),
    (30, wi_ready))
clip("Sig_Wick_HearthRite", (0, wi_ready),        # his head bowed over his open hand, a word said to the flame; then the lamp lifted and the hand held out to all of them
    (7, dict(on=stand(0.14, 0.14, 0.04, 0.0, wide=0.05), r=((-0.85, -0.2, -0.48), (-0.72, -0.65, 0.15), (-0.35, -0.2, 0.92)), l=((0.45, -0.6, -0.65), (-0.15, -0.9, 0.3)), tw=-2, le=7, head=(16, 4, 0), open_l=0.12)),
    (13, dict(on=stand(0.24, 0.18, 0.03, 0.05, wide=0.06), r=((-0.92, -0.15, 0.1), (-0.76, -0.25, 0.6), (-0.4, -0.1, 0.9)), l=((0.82, -0.5, -0.1), (0.72, -0.65, 0.22)), le=-5, head=(-10, 0, 0), open_l=0.08)),
    (24, dict(on=stand(0.24, 0.18, 0.03, 0.05, wide=0.06), r=((-0.92, -0.15, 0.05), (-0.77, -0.27, 0.55), (-0.4, -0.1, 0.9)), l=((0.85, -0.46, -0.14), (0.76, -0.62, 0.18)), le=-4, head=(-9, 0, 0), open_l=0.08)),
    (37, wi_ready))
clip("Sig_Wick_KindleAll", (0, wi_ready),         # he brings the lamp down low and shields it with his hand until it takes, then up on his toes with the pole as high as it will go: every lamp in the street (release 19)
    (7, dict(on=stand(0.2, 0.18, 0.12, 0.0, wide=0.07), r=((-0.78, -0.4, -0.5), (-0.6, -0.75, -0.2), (-0.35, -0.85, 0.3)), l=((0.5, -0.7, -0.5), (0.0, -0.97, -0.1)), tw=4, le=15, head=(10, -4, 0), open_l=0.12)),
    (14, dict(on=stand(0.2, 0.18, 0.14, 0.0, wide=0.07), r=((-0.77, -0.42, -0.5), (-0.58, -0.77, -0.2), (-0.33, -0.86, 0.3)), l=((0.5, -0.7, -0.48), (-0.04, -0.97, -0.06)), tw=4, le=17, head=(11, -5, 0), open_l=0.25)),
    (19, dict(on=stand(0.16, 0.12, 0.0, 0.05, wide=0.06), r=((-0.8, -0.1, 0.62), (-0.5, -0.1, 0.86), (-0.3, -0.05, 0.95)), l=((0.88, -0.2, 0.2), (0.75, -0.25, 0.6)), le=-9, head=(-16, 6, 0), open_l=0.05)),
    (31, dict(on=stand(0.16, 0.12, 0.0, 0.05, wide=0.06), r=((-0.84, -0.1, 0.55), (-0.55, -0.1, 0.83), (-0.32, -0.05, 0.94)), l=((0.9, -0.2, 0.12), (0.78, -0.27, 0.54)), le=-8, head=(-14, 6, 0), open_l=0.05)),
    (41, dict(on=stand(0.16, 0.13, 0.01, 0.02, wide=0.055), r=((-0.9, -0.06, -0.15), (-0.74, -0.45, 0.42), (-0.3, -0.1, 0.94)), l=((0.68, -0.18, -0.55), (0.52, -0.55, 0.0)), tw=-2, le=-2, head=(-7, 5, 0), open_l=0.18)),
    (52, wi_ready))
_wi_win = lambda d: dict(on=stand(0.1, 0.1, 0.0, 0.0, wide=0.05), r=((-0.84, 0.0, -0.54), (-0.72, -0.62, 0.15), (-0.24, -0.08, 0.96)), l=((0.85, -0.1, 0.25 + d), (0.45, -0.2, 0.85)), ti=2, le=-3, head=(-6, -10, 3), open_l=0.05)
clip("Sig_Wick_Win", (0, wi_ready), (10, _wi_win(0.0)), (17, _wi_win(0.18)), (24, _wi_win(-0.02)), (31, _wi_win(0.18)), (46, _wi_win(0.05)))      # a wave to the street, twice, as he did on his rounds
clip("Sig_Wick_Flourish", (0, wi_ready),          # one more lamp: up on his toes, the hook held to something only he can see, and a nod when it catches
    (13, dict(on=stand(0.14, 0.1, -0.0, 0.02, wide=0.05), r=((-0.82, -0.25, 0.5), (-0.55, -0.3, 0.78), (-0.35, -0.2, 0.92)), l=((0.55, 0.05, -0.8), (0.4, -0.3, -0.75)), ti=3, le=-4, head=(-18, 14, 0), open_l=0.25)),
    (28, dict(on=stand(0.14, 0.1, -0.0, 0.02, wide=0.05), r=((-0.8, -0.28, 0.52), (-0.53, -0.33, 0.78), (-0.33, -0.22, 0.92)), l=((0.55, 0.05, -0.8), (0.4, -0.3, -0.75)), ti=3, le=-4, head=(-19, 15, 0), open_l=0.25)),
    (38, dict(on=stand(0.14, 0.12, 0.01, 0.0, wide=0.05), r=((-0.88, -0.08, -0.3), (-0.74, -0.5, 0.35), (-0.28, -0.12, 0.95)), l=((0.45, -0.1, -0.88), (0.3, -0.55, -0.55)), le=0, head=(8, 6, 0), open_l=0.3)),
    (54, wi_ready))
idle_loop("Sig_Wick_Idle", wi_ready, (both(breath(2.0), lambda: hips(0.016, 0, 0), lambda: nod(0, yaw=-10)), both(breath(3.0), lambda: nod(-2)), both(breath(2.0), lambda: hips(-0.016, 0, 0), lambda: nod(0, yaw=8))))


# ==================================================================== BATCH 6: Aveline (Legendary)
# ---------------- AVELINE SKYLOOM (support, a weaver's hoop in her left hand, wings and a long gown, Gale): she weaves the wind, so the hoop is the loom and the empty right hand is the thread. Small steps, long arms.
_lift = 0.0
def av(on, l, r, tw=0.0, le=0.0, ti=0.0, head=(0, 0, 0), roll=0.0, body=0.0):
    reset(); on(); twist(tw); lean(le); tilt(ti); nod(head[0], yaw=head[1], roll=head[2])
    arm_to("l", V(*l[0]), V(*l[1])); arm_to("r", V(*r[0]), V(*r[1]))
    if roll: roll_hand("l", roll)
    if body: turn_body(body)
    finish_pose(weapon_r=False, open_r=True, weapon_l=True)
def avk(**kw): return lambda: av(**kw)
def av_ready():
    av(gown(0.0), ((0.6, -0.25, -0.76), (0.55, -0.75, -0.35)), ((-0.36, -0.02, -0.93), (-0.3, -0.5, -0.72)), tw=5, le=1, head=(-3, -4, 0))
clip("Sig_Aveline_ShuttleStrike", (0, av_ready),  # the hoop drawn back at her left like a shuttle, then sent through them at full reach, her empty hand trailing the thread
    (5, avk(on=gown(0.004), l=((0.8, 0.5, -0.35), (0.8, 0.4, 0.05)), r=((-0.5, -0.6, -0.6), (-0.3, -0.9, -0.1)), tw=26, le=-2, head=(-3, -20, 0))),
    (9, avk(on=gown(0.004), l=((0.35, -0.92, -0.12), (0.18, -0.98, 0.02)), r=((-0.65, 0.1, -0.7), (-0.55, -0.45, -0.6)), tw=-22, le=9, head=(-6, 16, 0))),
    (14, avk(on=gown(0.004), l=((0.38, -0.88, -0.22), (0.22, -0.96, -0.05)), r=((-0.65, 0.12, -0.7), (-0.55, -0.42, -0.62)), tw=-20, le=8, head=(-6, 14, 0))),
    (27, av_ready))
clip("Sig_Aveline_WovenGale", (0, av_ready),      # one pull of thread drawn across the hoop, then both arms opened: the cloth of the wind laid over all of them
    (7, avk(on=gown(0.004), l=((0.5, -0.7, -0.5), (0.25, -0.95, -0.05)), r=((-0.4, -0.75, -0.5), (0.35, -0.92, -0.05)), tw=6, le=5, head=(10, -5, 0))),
    (13, avk(on=gown(0.0), l=((0.85, -0.45, 0.1), (0.75, -0.55, 0.38)), r=((-0.85, -0.45, 0.1), (-0.75, -0.6, 0.3)), le=-6, head=(-9, 0, 0))),
    (24, avk(on=gown(0.0), l=((0.88, -0.42, 0.02), (0.78, -0.55, 0.3)), r=((-0.88, -0.42, 0.02), (-0.78, -0.6, 0.2)), le=-5, head=(-8, 0, 0))),
    (37, av_ready))
clip("Sig_Aveline_FourWinds", (0, av_ready),      # she gathers the four threads low, one hand over the hoop, then rises with the hoop high and the other hand let go behind it (release 19)
    (7, avk(on=gown(0.004), l=((0.6, -0.55, -0.6), (0.3, -0.9, -0.3)), r=((-0.6, -0.55, -0.6), (0.1, -0.95, -0.3)), tw=-6, le=10, head=(12, 0, 0))),
    (14, avk(on=gown(0.004), l=((0.62, -0.5, -0.62), (0.32, -0.88, -0.36)), r=((-0.6, -0.5, -0.65), (0.12, -0.93, -0.36)), tw=-9, le=13, head=(14, 3, 0))),
    (19, avk(on=gown(0.0), l=((0.72, -0.15, 0.7), (0.5, -0.15, 0.86)), r=((-0.92, -0.15, 0.2), (-0.8, -0.3, 0.5)), le=-9, head=(-15, 6, 0))),
    (31, avk(on=gown(0.0), l=((0.76, -0.15, 0.64), (0.54, -0.15, 0.83)), r=((-0.94, -0.15, 0.12), (-0.83, -0.32, 0.42)), le=-8, head=(-13, 6, 0))),
    (41, avk(on=gown(0.0), l=((0.72, -0.3, -0.3), (0.62, -0.7, 0.1)), r=((-0.7, -0.25, -0.45), (-0.6, -0.72, 0.1)), le=-2, head=(-6, 0, 0))),
    (52, av_ready))
_av_win = lambda d: dict(on=gown(0.0), l=((0.8, -0.15, 0.35 + d), (0.5, -0.2, 0.82)), r=((-0.62, -0.25, -0.72), (-0.45, -0.75, -0.25)), ti=-3, le=-4, head=(-8, 10, 3))
clip("Sig_Aveline_Win", (0, av_ready), (12, avk(**_av_win(0.0))), (20, avk(**_av_win(0.14))), (28, avk(**_av_win(0.02))), (46, avk(**_av_win(0.07))))      # the hoop lifted to the light, to see how the cloth has come out
clip("Sig_Aveline_Flourish", (0, av_ready),       # she draws one thread out of the air, long and slow, and lays it on the hoop
    (14, avk(on=gown(0.0), l=((0.55, -0.6, -0.55), (0.3, -0.94, -0.05)), r=((-0.88, -0.2, 0.25), (-0.75, -0.35, 0.5)), tw=-8, le=-2, head=(-6, 16, 0))),
    (32, avk(on=gown(0.0), l=((0.55, -0.62, -0.53), (0.28, -0.95, -0.02)), r=((-0.45, -0.72, -0.5), (0.3, -0.94, 0.0)), tw=5, le=4, head=(11, -5, 0))),
    (54, av_ready))
idle_loop("Sig_Aveline_Idle", av_ready, (both(breath(2.0, 0.0, 0.012), lambda: roll_hand("l", 8), lambda: nod(0, yaw=8)), both(breath(3.0), lambda: nod(-2)), both(breath(2.0, 0.0, -0.012), lambda: roll_hand("l", -6), lambda: nod(0, yaw=-8))))

# ------------------------------------------------------------------ chain-weapon heroes (template, off unless CHAIN_SETS names them)
import os
if os.environ.get("CHAIN_SETS"): exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "chain_set.py")).read(), globals())

# ------------------------------------------------------------------ export everything
tr = arm.animation_data.nla_tracks
for t in list(tr): tr.remove(t)
for a in [a for a in bpy.data.actions if a.name in NEW]:   # only the hero clips: ../models/merge_clips.mjs adds them to the untouched file
    t = tr.new(); t.name = a.name; t.strips.new(a.name, int(a.frame_range[0]), a); t.mute = True
for o in bpy.context.selected_objects: o.select_set(False)
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True, export_skins=True, export_animations=True,
                          export_animation_mode="NLA_TRACKS", export_apply=False, export_yup=True)
print("[hero-clips] wrote", OUT, len(NEW), "hero clips (merge with ../models/merge_clips.mjs)", flush=True)
for n in NEW:
    a = bpy.data.actions[n]; print("[sig]", n, "frames", int(a.frame_range[1]), flush=True)
