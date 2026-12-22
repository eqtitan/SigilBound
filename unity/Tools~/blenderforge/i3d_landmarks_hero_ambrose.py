# Ambrose (Epic, warden; regen worker A, chain heroes 2026-12-18): rebuilt from a TRELLIS-2 mesh of his v3 base body
# (artgen/sources/ambrose/v2: A-pose, both arms clear of the coat, the greatcoat open at the front and split at the back,
# falling to mid-calf). The key ring (hip_l:hang) and the hook on a short chain (hand_r:swing) are separate parts
# (parts_ambrose.py, accessory_attach.py). Joints read off cross-sections of the remeshed body (front = -y).
import math, os
from i3d_landmarks_portrait import _STD

_LIB_TILT = (("spine_01", 5.8), ("spine_02", 1.3), ("spine_03", -13.0), ("neck", 16.8), ("head", 1.7))
def _libspine(h, y0, x=0.0, pelvis=16.4):
    """Trunk joints leaning like the clip library's skeleton (copy of origin/claude/regen-a-aveline's helper; main's has no
    pelvis lean, and an upright pelvis sinks the lying clips, L065)."""
    names = ("pelvis", "spine_01", "spine_02", "spine_03", "neck", "head", "head_top")
    J = {"pelvis": (x, y0 + (h[1] - h[0]) * math.tan(math.radians(pelvis)), h[0]), "spine_01": (x, y0, h[1])}
    y = y0
    for (bone, tilt), nxt, z0, z1 in zip(_LIB_TILT, names[2:], h[1:], h[2:]):
        y -= (z1 - z0) * math.tan(math.radians(tilt)); J[nxt] = (x, y, z1)
    return J
def _limbs(**kw):
    """left-side joints (x, y, z), mirrored to the right"""
    J = {}
    for k, p in kw.items(): J[k + "_l"] = p; J[k + "_r"] = (-p[0], p[1], p[2])
    return J
_grade = lambda z0, z1, s=1.0: (lambda p: s * min(1.0, max(0.0, (p.z - z0) / (z1 - z0))))

_COAT = []
def _coat(p):
    """the coat skirt below the belt (coat_ambrose.py: surface-distance split from the trousers, saved as a vertex set)"""
    if p.z >= 0.86: return False
    if not _COAT:
        import numpy as np
        from mathutils import kdtree
        pts = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artgen", "sources", "ambrose", "v2", "ambrose_coat.npy"))
        kd = kdtree.KDTree(len(pts))
        for i, q in enumerate(pts): kd.insert(q.tolist(), i)
        kd.balance(); _COAT.append(kd)
    return _COAT[0].find(p)[2] < 0.004

def _sm(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)
LANDMARKS = {"ambrose": {**_STD,
    # P0 body (one closed skin from the voxel remesh): no tearing, no limb splits, no caps, no arm reach (HERO_PIPELINE P0)
    "tear": 99.0, "split_limbs": False, "fill_holes": False, "arm_reach": None,
    "max_tris": 11000,   # the body is remeshed at 10,800 (p0_part --tris 10800); the armpit cut adds ~1,400
    # trunk heights: hips 0.89, belt 1.06, chest 1.30, the high collar round a short neck (1.56), jaw 1.62, crown 1.85
    "joints": {**_libspine((0.92, 1.03, 1.16, 1.30, 1.56, 1.64, 1.85), -0.03),
               # A-pose arms (centres of the sleeve sections at 1.20 / 1.05 m and of the glove), the shoulder under the cape
               **_limbs(shoulder=(0.29, 0.03, 1.44), elbow=(0.44, 0.07, 1.21), wrist=(0.515, 0.0, 0.97), handend=(0.56, -0.03, 0.83),
                        # legs inside the open coat (trouser tubes; their y given, a front ray would stop on the coat)
                        hip=(0.13, 0.04, 0.89), knee=(0.235, 0.06, 0.47), ankle=(0.275, 0.08, 0.11), toe=(0.30, -0.20, 0.02))},
    "clav_z": 1.46,
    # the sleeve parts from the ribs only 20 cm under the shoulder joint (1.24 m): the flank under the raised arm stretched into
    # a sheet in Sword_Attack (tear area 1290 cm2); cut free to 8 cm under the joint (armpits.py): 526
    "armpits": 0.08,
    "rigid": [("Head", lambda p: p.z > 1.68 and abs(p.x) < 0.13 and p.y < 0.10),       # skull, face, hair (not the collar behind)
              ("hand_l", lambda p: p.x > 0.47 and p.z < 0.95), ("hand_r", lambda p: p.x < -0.47 and p.z < 0.95)],   # gloves
    "blend": [("Head", _grade(1.58, 1.68), lambda p: 1.58 < p.z <= 1.68 and abs(p.x) < 0.11 and p.y < 0.06),   # jaw and chin
              # the coat skirt: a pelvis share graded from 0.75 at the belt to 0 at the hem, so it neither splits with the legs
              # nor stands still while they stride (Kettle/Mira/Lune, L243); the trousers inside stay on the legs
              ("pelvis", _grade(0.38, 0.86, 0.75), _coat),
              # above the coat set (0.80-1.06 m, round the hips, arms kept out): bone heat gave the hip front 50-60% thigh,
              # a hard step against the graded coat at 0.86 that folded when a thigh came up (Roll, Crouch, Jump_Land, the
              # Sword_Attack lunge; L243). A pelvis share of 0.6 faded out to the belt and toward the crotch.
              ("pelvis", lambda p: 0.6 * (1 - _sm(0.96, 1.06, p.z)) * _sm(0.10, 0.20, abs(p.x)),
               lambda p: 0.80 <= p.z < 1.06 and abs(p.x) < 0.40 and not _coat(p))],
    # the coat's shell and lining move as one (they lie 1-2 cm apart, but far apart along the surface)
    "layers": (lambda p: 0.36 < p.z < 0.88 and _coat(p), 0.03),
    "soften": (0.06, 0.18, 0.12),   # 0.04 everywhere left the knee and hip creases sharp in Roll/Crouch (--all 1409 -> 1130)
    "glow_hue": (400, 400)}}
