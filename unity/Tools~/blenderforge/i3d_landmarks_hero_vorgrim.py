# Vorgrim Ashscale v3 (Legendary; character TD, 2026-12-21, owner decision vorgrim-regenerate): rebuilt from a TRELLIS-2
# mesh of his approved concept (artgen/sources/vorgrim/v3/vorgrim_body_a2_clean.png): A-pose, arms clear of the body, legs
# apart to the crotch, no cloth panel, the dragon-head pauldron on his LEFT shoulder (+x). The greatsword, cape and tail are
# separate parts (build_vorgrim.sh, accessory_attach.py). Joints read off cross-sections of the remeshed body (front = -y).
import math
from i3d_landmarks_portrait import _STD, _near_line

_LIB_TILT = (("spine_01", 5.8), ("spine_02", 1.3), ("spine_03", -13.0), ("neck", 16.8), ("head", 1.7))
def _libspine(h, y0, x=0.0, pelvis=16.4):
    """Trunk joints leaning like the clip library's skeleton (the regen-a helper, i3d_landmarks_hero_ambrose.py; L180, L065)."""
    names = ("pelvis", "spine_01", "spine_02", "spine_03", "neck", "head", "head_top")
    J = {"pelvis": (x, y0 + (h[1] - h[0]) * math.tan(math.radians(pelvis)), h[0]), "spine_01": (x, y0, h[1])}
    y = y0
    for (bone, tilt), nxt, z0, z1 in zip(_LIB_TILT, names[2:], h[1:], h[2:]):
        y -= (z1 - z0) * math.tan(math.radians(tilt)); J[nxt] = (x, y, z1)
    return J
def _sm(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t)

# the dragon-head pauldron: everything above the left shoulder plates and outside the collar
_dragon = lambda p: p.x > 0.165 and p.z > 1.43 and p.x + (p.z - 1.43) * 0.25 > 0.185
# the head: skull, snout, jaw spikes, horns (the collar stands behind and beside the jaw below 1.58)
_head = lambda p: abs(p.x) < 0.16 and (p.z > 1.585 or (p.z > 1.50 and p.y < -0.105)) and not _dragon(p)
_SH = {1: ((0.27, 0.04, 1.38), (0.37, 0.04, 1.06)), -1: ((-0.27, 0.05, 1.38), (-0.355, 0.07, 1.05))}   # shoulder, elbow
def _armx(p):
    (sx, _, sz), (ex, _, ez) = _SH[1 if p.x > 0 else -1]
    return abs(sx) + (abs(ex) - abs(sx)) * min(1.0, (sz - p.z) / (sz - ez))   # the arm's centre line, straight down below the elbow
def _inner(p):
    """hips and tassets inside the hanging forearms and hands: nothing here may follow an arm bone (in the A-pose the hands hang
    3-9 cm from the tassets and bone heat gave those up to 60 % hand: a spike off the left tasset when the arm lifted)"""
    return p.z < 1.02 and abs(p.x) < _armx(p) - 0.07
def _flank(p):
    """share of the ribs and flanks beside the upper arms that goes to the spine (bone heat gave them 10-50 % upper arm: a shelf
    under the chest in the T-pose). Graded across 6 cm toward the arm and out toward the armpit, never a hard line (L243)."""
    return (1 - _sm(_armx(p) - 0.14, _armx(p) - 0.08, abs(p.x))) * (1 - _sm(1.22, 1.34, p.z)) * _sm(0.98, 1.04, p.z)
_thigh = lambda p: _sm(0.52, 0.64, p.z) * (1 - _sm(0.78, 0.90, p.z))
_leg = lambda p: 0.52 < p.z < 0.90 and abs(p.x) < _armx(p) - 0.07
_weld = lambda p: -0.312 < p.x < -0.238 and 0.035 < p.y < 0.155 and 0.990 < p.z < 1.045
_weld_cap = lambda p: -0.33 < p.x < -0.22 and 0.02 < p.y < 0.17 and 0.97 < p.z < 1.06
_ARMB = tuple(f"{b}_{s}" for b in ("clavicle", "upperarm", "lowerarm", "hand") for s in "lr")
_hand_l = _near_line((0.40, -0.05, 0.80), (0.40, -0.13, 0.62), 0.105)
_hand_r = _near_line((-0.41, 0.0, 0.78), (-0.45, -0.04, 0.62), 0.105)
_rigid = [("Head", _head),
          ("clavicle_l", _dragon),   # rides the shoulder girdle, not the upper arm: it stays clear of the head when the arm lifts
          ("hand_l", lambda p: p.x > 0.325 and _hand_l(p)), ("hand_r", lambda p: p.x < -0.325 and _hand_r(p))]   # gauntlets
LANDMARKS = {"vorgrim": {**_STD,
    # P0 body (one closed skin from the voxel remesh): no tearing, no limb splits, no caps, no arm reach
    "tear": 99.0, "split_limbs": False, "fill_holes": False, "arm_reach": None,
    "max_tris": 20500,   # remeshed at 18,000 (p0_part --tris 18000); the armpit cut adds faces
    # trunk heights: hips 0.90, belt 1.02, breastplate 1.14-1.44, collar 1.50, jaw 1.58, crown 1.74 (horn tips 1.85)
    "joints": {**_libspine((0.90, 1.00, 1.12, 1.26, 1.48, 1.56, 1.76), 0.02),
               # A-pose arms, each side read on its own (his stance is a little turned: right leg back, left forward)
               "shoulder_l": (0.27, 0.04, 1.38), "elbow_l": (0.37, 0.04, 1.06), "wrist_l": (0.40, -0.06, 0.85), "handend_l": (0.40, -0.11, 0.70),
               "shoulder_r": (-0.27, 0.05, 1.38), "elbow_r": (-0.355, 0.07, 1.05), "wrist_r": (-0.405, 0.00, 0.83), "handend_r": (-0.44, -0.03, 0.68),
               "hip_l": (0.13, 0.00, 0.86), "knee_l": (0.19, -0.02, 0.50), "ankle_l": (0.235, -0.01, 0.12), "toe_l": (0.27, -0.25, 0.02),
               "hip_r": (-0.13, 0.04, 0.86), "knee_r": (-0.18, 0.07, 0.50), "ankle_r": (-0.205, 0.14, 0.12), "toe_r": (-0.26, -0.07, 0.02)},
    # his right elbow rests on the waist behind him and the remesh welded the two (11 faces under the couter): lifted with the
    # arm they stretched into dark shards from elbow to hip. Cut the weld and close both sides.
    "trim": [_weld], "trim_cap": _weld_cap,
    "clav_z": 1.42,
    "armpits": 0.10,
    "rigid": _rigid, "rigid_after": _rigid,
    "strip": [(_ARMB, _inner)],
    "blend": [("Head", lambda p: _sm(1.50, 1.585, p.z), lambda p: 1.50 < p.z <= 1.585 and abs(p.x) < 0.12 and p.y < 0.02 and not _dragon(p)),   # throat and chin
              # the breast and back plates are one stiff shell: most of the chest on spine_03, graded in from the belt and out at the collar
              ("spine_03", lambda p: 0.75 * _sm(1.06, 1.26, p.z) * (1 - _sm(0.20, 0.27, abs(p.x))),
               lambda p: 1.06 < p.z < 1.60 and abs(p.x) < 0.27 and not _dragon(p) and not _head(p)
                         and not (1.50 < p.z <= 1.585 and abs(p.x) < 0.12 and p.y < 0.02)),   # the high collar stays with the plates
              # bone heat gave the thighs up to 45 % shin 20 cm above the knee: a bent knee dragged the inner thigh sideways and folded
              # it, and the folds, seen edge-on, flashed white on the dark plate. From 14 cm above the knee the thigh carries itself
              ("thigh_l", _thigh, lambda p: p.x > 0 and _leg(p)), ("thigh_r", _thigh, lambda p: p.x <= 0 and _leg(p)),
              # tassets and the pointed front plate hang from the belt over the thighs: a pelvis share graded from 0.8 at the belt
              # to 0 just under their lower edge, so they neither split with the legs nor stand still while he strides (L243)
              ("pelvis", lambda p: 0.8 * _sm(0.60, 0.92, p.z) * (1 - _sm(0.98, 1.10, p.z)), lambda p: 0.60 < p.z < 1.10 and abs(p.x) < _armx(p) - 0.07),
              ("spine_02", lambda p: 0.9 * _flank(p), lambda p: 0.98 < p.z < 1.34 and abs(p.x) < _armx(p) - 0.08)],
    "soften": (0.05, 0.16, 0.12),
    "glow_hue": (400, 400)}}   # the glow map is painted by paint_vorgrim.py, not picked by hue
