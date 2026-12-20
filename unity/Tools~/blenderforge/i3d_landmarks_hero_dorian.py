"""Dorian Lowe (Rare, Tide; regen worker A, chain heroes 2026-12-18): rebuilt from a TRELLIS-2 mesh of his body (sea
captain's double-breasted coat to mid-thigh, trousers, boots); the anchor on its chain is its own part (accessory_attach.py
+ anchor_dorian.py). The body is prepped with I3D_TURN=20 (TRELLIS-2 kept the concept's three-quarter stance) and remeshed
to 12,000 triangles (p0_part --remesh, then rebake_dorian.py). Joints from horizontal contour slices of the clean body
(1.85 m, facing -Y, his right at -X); trunk laid like the clip library (_libspine, L180)."""
import math
from i3d_landmarks_portrait import _hum, _libspine, _STD


def _ramp(z0, z1, top):   # share `top` at z0, fading to 0 at z1 (L099: blend shares must ramp, a hard edge tears)
    return lambda p: top * max(0.0, min(1.0, (z1 - p.z) / (z1 - z0)))


_HIP, _KNEE = {1: (0.12, 0.84), -1: (-0.12, 0.84)}, {1: (0.23, 0.47), -1: (-0.20, 0.47)}


def _in_leg(p, r=0.125):
    """Inside the trouser leg: within r of the line hip -> knee (x, z) at that height (the coat skirt hangs outside)."""
    s = 1 if p.x > 0 else -1; (hx, hz), (kx, kz) = _HIP[s], _KNEE[s]
    t = (hz - p.z) / (hz - kz); cx = hx + (kx - hx) * t; cy = 0.06
    return math.hypot(p.x - cx, p.y - cy) < r


def _coat_skirt(p):
    # |x| < 0.335: the coat's own width; the fists hang beside it at the same height (L099: the pelvis blend took the
    # hands, a third of each fist rode the pelvis and the hands drooped 90 degrees in the T-pose)
    return 0.54 < p.z < 0.88 and abs(p.x) < 0.335 and not _in_leg(p)


_SPINE = (0.88, 0.98, 1.10, 1.24, 1.50, 1.58, 1.85)
LANDMARKS = {"dorian": {**_STD,
    # P0-body rig recipe (HERO_PIPELINE P0 step 0): the remeshed body is closed, so no tearing, limb splits, caps or arm reach
    "tear": 99.0, "split_limbs": False, "fill_holes": False, "arm_reach": None,
    "joints": {**_hum(_SPINE, (0.28, 1.40),   # (x, z): _hum mirrors sh[0], sh[1] for the right side
                      ((0.37, 0.04, 1.16), (0.39, -0.07, 0.95), (0.41, -0.13, 0.80)),
                      ((-0.37, 0.04, 1.16), (-0.39, -0.07, 0.95), (-0.41, -0.13, 0.80)),
                      _HIP[1], ((0.23, 0.07, 0.47), (-0.20, 0.07, 0.47)), ((0.28, 0.08, 0.13), (-0.23, 0.08, 0.13)),
                      ((0.34, -0.17, 0.03), (-0.31, -0.16, 0.03))),
               **_libspine(_SPINE, -0.045)},
    "clav_z": 1.43,
    # sleeve cut free to 12 cm under the shoulder joint (L457): the coat flank stretched under the raised arm in
    # Sword_Attack (tear 594 -> 142 cm2); 0.08 also worked but put LOD0 over the Rare band (15,232 with the anchor)
    "armpits": 0.12,
    "rigid": [("Head", lambda p: (p.z > 1.62 and abs(p.x) < 0.12 and p.y < 0.035) or p.z > 1.76)],
    "blend": [
        # the coat skirt round the thighs (hem at 0.58): mostly on the pelvis, so the legs move inside it instead of
        # tearing it open; the share ramps to 0 at the waist (no hard edge, L099)
        ("pelvis", _ramp(0.62, 0.90, 0.8), _coat_skirt),
        # the standing collar round the neck and beside the face rides the chest, not the head
        ("spine_03", 0.85, lambda p: 1.48 < p.z < 1.76 and (p.y > 0.04 or abs(p.x) > 0.12) and not (p.z > 1.62 and abs(p.x) < 0.12 and p.y < 0.035)),
    ],
    "strip": [(("thigh_l", "thigh_r"), lambda p: p.z > 0.95),
              (("upperarm_l", "upperarm_r"), lambda p: abs(p.x) < 0.18 and p.z < 1.45)],
    "soften": (0.06, 0.16, 0.24),
    "glow_hue": (400, 400)}}
