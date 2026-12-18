"""Ansel v2 (Rare monk; regen-a chain heroes, 2026-12-18): rebuilt from a TRELLIS-2 mesh of his picked concept (A: censer in
his left hand, sources in artgen/sources/ansel/v2). Body only here: knee-length red robe over trousers and boots, gold mantle
with a hood round the neck, gold stola down the front, wide bell sleeves; the censer is its own part (accessory_attach
hand_l:swing). Joints read off cross-sections of the 494k-triangle source in the i3d_prep frame (1.85 m, feet z 0, facing -y)
and the prep front/side grids. Loaded by i3d_rig.py after the older tables (this entry wins).

No tearing (Aveline v3's recipe): with the default tear step (2.5x) the bell sleeves, fused to the hips at 0.92-1.0 m, tore
551 faces into floating red shards in the T-pose; untorn, the weights are spread by surface distance (soften) instead."""
import math
from i3d_landmarks_portrait import _STD, _limbs, _LIB_TILT

_grade = lambda z0, z1, s=1.0: (lambda p: s * min(1.0, max(0.0, (p.z - z0) / (z1 - z0))))


def _libspine(h, y0, x=0.0, pelvis=0.0):
    """As i3d_landmarks_portrait._libspine, plus the pelvis bone's own lean (the clip library's is 16.4 degrees; level, the
    lying clips sink through the floor, L065). Same as the helper on claude/regen-a-aveline."""
    names = ("pelvis", "spine_01", "spine_02", "spine_03", "neck", "head", "head_top")
    J = {"pelvis": (x, y0 + (h[1] - h[0]) * math.tan(math.radians(pelvis)), h[0]), "spine_01": (x, y0, h[1])}
    y = y0
    for (bone, tilt), nxt, z0, z1 in zip(_LIB_TILT, names[2:], h[1:], h[2:]):
        y -= (z1 - z0) * math.tan(math.radians(tilt)); J[nxt] = (x, y, z1)
    return J


LANDMARKS = {"ansel": {**_STD,
    "tear": 99.0, "split_limbs": False, "fill_holes": False, "arm_reach": None, "max_tris": 13000,
    "joints": {**_libspine((0.98, 1.08, 1.20, 1.33, 1.55, 1.63, 1.85), 0.0, pelvis=16.4),
               **_limbs((0.205, 0.0, 1.43), (0.265, 0.02, 1.17), (0.315, -0.01, 0.92), (0.32, -0.04, 0.74),
                        (0.10, 0.93), (0.155, 0.01, 0.50), (0.195, 0.045, 0.10), (0.27, -0.14, 0.02))},
    "clav_z": 1.46,
    # the hands hang below the bell sleeves (0.72-0.88 m, outside the robe); the head above the chin, without the hood that
    # rises behind it (y > 0.07)
    "rigid": [("hand_l", lambda p: p.x > 0.262 and 0.70 < p.z < 0.875), ("hand_r", lambda p: p.x < -0.262 and 0.70 < p.z < 0.875),
              ("Head", lambda p: p.z > 1.645 and abs(p.x) < 0.10 and p.y < 0.07)],
    # the knee-length robe (0.56-0.95 m) graded onto the pelvis toward the hips, as Lune's and Kettle's (L172); the jaw and
    # throat graded onto Head below the chin
    "blend": [("pelvis", _grade(0.56, 0.90, 0.7), lambda p: 0.56 < p.z < 0.95 and abs(p.x) < 0.30 and not (abs(p.x) > 0.25 and p.z > 0.70)),
              ("Head", _grade(1.57, 1.645), lambda p: 1.57 < p.z <= 1.645 and abs(p.x) < 0.10 and p.y < 0.04)],
    # no leg weight above the hips, no upper-arm weight on the chest and back (as Aveline v3)
    "strip": [(("thigh_l", "thigh_r"), lambda p: p.z > 1.0),
              (("upperarm_l", "upperarm_r"), lambda p: (p.z < 1.34 and abs(p.x) < 0.15) or (abs(p.x) < 0.11 and p.y > 0.0))],
    "soften": (0.06, 0.16, 0.24),
    # (no hem trim: cutting the hem underside free of the trousers left 404 cm of open edge and changed no frame)
    "glow_hue": (400, 400)}}
