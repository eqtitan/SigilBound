import math
"""Joint landmarks for roster heroes remodelled from their portraits (owner decision 2026-11-27: the portrait is
canon) with image-to-3D meshes (TRELLIS via fal.ai, cleaned by i3d_prep.py), rigged by i3d_rig.py. Same format
as i3d_landmarks.py: meshes 1.85 m tall, feet at z 0, facing -Y, the character's right is -X; a joint is (x, z)
(y = centre of the first solid layer from the front) or (x, y, z). rigid: (bone, test) overrides; blend: (bone,
share, test) gives long robes part of their weight on a calmer bone; tear: edge-stretch factor above which faces
are dropped when the mesh leaves its own pose."""


def _near_line(a, b, r):
    """Test: within r of the segment a-b (a held spear, a sword, a log club)."""
    from mathutils import Vector
    A, B = Vector(a), Vector(b)
    def t(p):
        ab = B - A; u = max(0.0, min(1.0, (p - A).dot(ab) / ab.length_squared))
        return (p - (A + ab * u)).length < r
    return t


def _near_poly(pts, r):
    tests = [_near_line(a, b, r) for a, b in zip(pts, pts[1:])]
    return lambda p: any(t(p) for t in tests)


def _near(c, r):
    from mathutils import Vector
    C = Vector(c)
    return lambda p: (p - C).length < r


def _limb(a, b, r, skip=0.07):
    """Test: within r of the bone a-b but more than skip from the joint a (which keeps its heat blend)."""
    from mathutils import Vector
    A = Vector(a); near = _near_line(a, b, r)
    return lambda p: near(p) and (p - A).length > skip


def _legs(hip, knee_l, knee_r, ank_l, ank_r, toe_l, toe_r):
    return {"hip_l": (hip[0], hip[1]), "hip_r": (-hip[0], hip[1]), "knee_l": knee_l, "knee_r": knee_r,
            "ankle_l": ank_l, "ankle_r": ank_r, "toe_l": toe_l, "toe_r": toe_r}


def _hum(spine, sh, arm_l, arm_r, hip, knees, ankles, toes):
    """Joints from compact specs: spine = (pelvis, spine_01, spine_02, spine_03, neck, head, head_top) heights (or
    (y, z) pairs to pin y); sh = (x, z) of the left shoulder (mirrored); arm_l / arm_r = (elbow, wrist, handend);
    hip = (x, z); knees / ankles / toes = (left, right)."""
    names = ("pelvis", "spine_01", "spine_02", "spine_03", "neck", "head", "head_top")
    j = {n: ((0, v) if not isinstance(v, tuple) else (0, v[0], v[1])) for n, v in zip(names, spine)}
    j["shoulder_l"] = sh; j["shoulder_r"] = (-sh[0], sh[1])
    for s, arm in (("l", arm_l), ("r", arm_r)):
        j["elbow_" + s], j["wrist_" + s], j["handend_" + s] = arm
    j.update(_legs(hip, knees[0], knees[1], ankles[0], ankles[1], toes[0], toes[1]))
    return j


_STD = {"tear": 2.5, "fill_holes": True, "arm_reach": 0.14, "split_limbs": True}
BATCH = {}


LANDMARKS = {
    # boar pelt with the boar's head on his right shoulder, spear in his left hand (as the portrait)
    "brannoc": {
        "joints": {
            "pelvis": (0, 0.93), "spine_01": (0, 1.03), "spine_02": (0, 1.15), "spine_03": (0, 1.28), "neck": (0, 1.47),
            "head": (0, 1.53), "head_top": (0, 1.75),
            "shoulder_l": (0.22, 1.38), "elbow_l": (0.32, 0.0, 1.15), "wrist_l": (0.39, -0.13, 1.06), "handend_l": (0.42, -0.20, 1.03),
            "shoulder_r": (-0.22, 1.38), "elbow_r": (-0.36, 0.0, 1.12), "wrist_r": (-0.40, -0.05, 0.90), "handend_r": (-0.40, -0.06, 0.80),
            **_legs((0.10, 0.88), (0.17, 0.48), (-0.17, 0.48), (0.18, 0.12), (-0.18, 0.12), (0.20, -0.20, 0.02), (-0.22, -0.20, 0.02)),
        },
        "tear": 2.5, "fill_holes": True,
        "rigid": [("hand_l", lambda p: p.x > 0.295 and p.z > 0.08 and _near_line((0.31, -0.11, 0.05), (0.44, -0.27, 1.86), 0.04)(p)),
                  ("hand_l", lambda p: p.x > 0.37 and p.z > 1.42),
                  # the boar's head and the pelt over the shoulders ride the chest, not the arm
                  ("spine_03", lambda p: p.x < -0.13 and p.z > 1.42), ("spine_03", lambda p: p.x < -0.13 and p.z > 1.22 and p.y < -0.12),
                  # the pelt cloak down the back: torso, not arms or legs
                  ("spine_02", lambda p: p.y > 0.16 and 0.65 < p.z <= 1.42), ("pelvis", lambda p: p.y > 0.16 and p.z <= 0.65)],
        "glow_hue": (400, 400),
    },
    # frog-skin hood; regenerated (2026-11-28) with the log club held down at his right side and both arms clear
    # (the first mesh had it over his shoulder with the arm folded against the chest, and tore apart)
    "odo": {**_STD,
        "joints": _hum((0.75, 0.88, 1.03, 1.18, 1.45, 1.52, 1.80), (0.40, 1.30),
                       ((0.48, 0.12, 1.02), (0.53, 0.12, 0.75), (0.55, 0.10, 0.62)), ((-0.48, 0.12, 1.02), (-0.47, 0.10, 0.75), (-0.45, 0.05, 0.62)),
                       (0.15, 0.68), ((0.20, 0.35), (-0.20, 0.35)), ((0.25, 0.10), (-0.18, 0.10)), ((0.27, -0.18, 0.02), (-0.22, -0.18, 0.02))),
        "rigid": [("hand_r", _near_line((-0.50, -0.82, 0.52), (-0.45, 0.82, 0.78), 0.19)),
                  ("lowerarm_l", _limb((0.48, 0.12, 1.02), (0.53, 0.12, 0.75), 0.11, 0.06)), ("lowerarm_r", _limb((-0.48, 0.12, 1.02), (-0.47, 0.12, 0.75), 0.11, 0.06)),
                  ("upperarm_l", _limb((0.40, 0.12, 1.30), (0.48, 0.12, 1.02), 0.11, 0.10)), ("upperarm_r", _limb((-0.40, 0.12, 1.30), (-0.48, 0.12, 1.02), 0.11, 0.10)),
                  # the hood's cape down the back: torso
                  ("spine_02", lambda p: p.y > 0.25 and 0.65 < p.z < 1.35), ("pelvis", lambda p: p.y > 0.25 and p.z <= 0.65)],
        "glow_hue": (400, 400),
    },
    # sigil-shard crown, high collar, floor-length cloak; the orb and its chain in his left hand (as the portrait)
    "vex": {
        "joints": {
            "pelvis": (0, -0.10, 0.92), "spine_01": (0, -0.10, 1.02), "spine_02": (0, -0.10, 1.14), "spine_03": (0, -0.10, 1.27),
            "neck": (0, -0.12, 1.47), "head": (0, -0.10, 1.53), "head_top": (0, -0.10, 1.68),
            "shoulder_l": (0.24, 1.40), "elbow_l": (0.27, -0.12, 1.13), "wrist_l": (0.29, -0.33, 1.22), "handend_l": (0.31, -0.42, 1.25),
            "shoulder_r": (-0.24, 1.40), "elbow_r": (-0.26, 1.08), "wrist_r": (-0.22, 0.85), "handend_r": (-0.20, 0.76),
            **_legs((0.10, 0.88), (0.12, -0.06, 0.48), (-0.12, -0.06, 0.48), (0.13, -0.06, 0.09), (-0.12, -0.06, 0.09),
                    (0.15, -0.25, 0.02), (-0.14, -0.25, 0.02)),
        },
        "tear": 2.5, "fill_holes": True, "arm_reach": 0.15,
        "rigid": [("hand_l", _near((0.33, -0.42, 1.38), 0.14)), ("hand_l", lambda p: 0.22 < p.x < 0.36 and 0.86 < p.z < 1.18 and p.y < -0.18),
                  ("Head", lambda p: p.z > 1.62),
                  # the cloak's back and its flared hem hang from the shoulders and hips
                  ("spine_02", lambda p: p.y > 0.12 and 0.9 < p.z < 1.40), ("pelvis", lambda p: p.y > 0.12 and p.z <= 0.9),
                  ("pelvis", lambda p: abs(p.x) > 0.30 and p.z < 0.75)],
        # the front of the robe between and around the legs: half on the pelvis, so it sways rather than splits
        "blend": [("pelvis", 0.5, lambda p: p.z < 0.88 and abs(p.x) < 0.32)],
        "glow_hue": (280, 330),
    },
    # sunburst disc and banners on his back; both hands on the pommel of a sword held point-down in front
    "aurex": {
        "joints": {
            "pelvis": (0, 0.92), "spine_01": (0, 1.02), "spine_02": (0, 1.14), "spine_03": (0, 1.26), "neck": (0, 1.40),
            "head": (0, 1.45), "head_top": (0, 1.62),
            "shoulder_l": (0.24, 1.36), "elbow_l": (0.33, 0.0, 1.12), "wrist_l": (0.12, -0.12, 1.08), "handend_l": (0.03, -0.20, 1.07),
            "shoulder_r": (-0.24, 1.36), "elbow_r": (-0.33, 0.0, 1.12), "wrist_r": (-0.12, -0.12, 1.08), "handend_r": (-0.03, -0.20, 1.07),
            **_legs((0.10, 0.88), (0.16, 0.50), (-0.18, 0.50), (0.20, 0.10), (-0.20, 0.10), (0.27, -0.15, 0.02), (-0.24, -0.15, 0.02)),
        },
        "tear": 2.5, "arm_reach": 0.13, "split_limbs": True, "fill_holes": True, "fill_max": 1.6, "cap_sample": (0.0, -0.2, 1.25),  # the belly the crossed forearms hid is one big hole: cap it in the breastplate white
        "rigid": [("hand_r", lambda p: abs(p.x) < 0.075 and p.y < -0.14 and p.z < 1.02),
                  ("hand_r", lambda p: abs(p.x) < 0.17 and p.y < -0.12 and 0.72 < p.z < 0.84),
                  # the forearms and gauntlets crossed in front of the belly: rigid (bone heat bleeds them into the torso)
                  ("hand_r", lambda p: p.x <= 0 and _near((-0.07, -0.17, 1.08), 0.08)(p)), ("hand_l", lambda p: p.x > 0 and _near((0.07, -0.17, 1.08), 0.08)(p)),
                  ("lowerarm_r", _limb((-0.33, 0.0, 1.12), (-0.12, -0.12, 1.08), 0.08, 0.06)), ("lowerarm_l", _limb((0.33, 0.0, 1.12), (0.12, -0.12, 1.08), 0.08, 0.06)),
                  # sunburst rays, cross-bar and banners: rigid on the chest
                  ("spine_03", lambda p: p.y > 0.08 and abs(p.x) > 0.25), ("spine_03", lambda p: abs(p.x) > 0.30 and 0.45 < p.z < 1.0),
                  ("spine_03", lambda p: 1.37 < p.z < 1.47 and abs(p.x) > 0.36),
                  ("spine_03", lambda p: p.z > 1.52 and (abs(p.x) > 0.13 or p.y > 0.13))],
        # the tabard in front and the coat tails behind the legs: mostly on the pelvis (a wide stance would stretch them into sheets)
        "blend": [("pelvis", 0.75, lambda p: 0.2 < p.z < 0.88 and abs(p.x) < 0.27 and (p.y > 0.06 or p.y < -0.12))],
        "glow_hue": (400, 400),
    },
}

# ---- portrait-canon batch (27 roster heroes, 2026-11-28) ----
BATCH["fennick"] = {**_STD,
    "joints": _hum((0.62, 0.72, 0.85, 0.98, 1.22, 1.27, 1.75), (0.20, 1.08),
                   ((0.30, -0.02, 0.85), (0.32, -0.25, 0.93), (0.36, -0.37, 0.93)), ((-0.30, 0.82), (-0.42, 0.60), (-0.45, 0.48)),
                   (0.10, 0.55), ((0.14, 0.30), (-0.14, 0.30)), ((0.17, 0.08), (-0.17, 0.08)), ((0.15, -0.15, 0.02), (-0.20, -0.15, 0.02))),
    "rigid": [("hand_l", _near_line((0.37, -0.02, 0.03), (0.45, -0.62, 1.45), 0.05)), ("hand_l", _near((0.45, -0.62, 1.45), 0.15)),
              ("spine_03", lambda p: p.y > 0.14 and p.z > 0.6)],
    "glow_hue": (400, 400)}
BATCH["holt"] = {**_STD,
    "joints": _hum((0.80, 0.92, 1.05, 1.20, 1.45, 1.52, 1.80), (0.38, 1.30),
                   ((0.50, 0.0, 1.05), (0.50, -0.12, 0.92), (0.52, -0.20, 0.90)), ((-0.48, 1.0), (-0.45, 0.72), (-0.45, 0.62)),
                   (0.15, 0.75), ((0.18, 0.35), (-0.18, 0.35)), ((0.20, 0.10), (-0.20, 0.10)), ((0.22, -0.18, 0.02), (-0.22, -0.18, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.36 and p.z < 0.70),
              ("hand_l", _near_line((0.50, -0.07, 0.42), (0.60, -0.20, 1.30), 0.06)), ("hand_l", _near((0.66, -0.25, 1.40), 0.21))],
    "blend": [("pelvis", 0.6, lambda p: p.z < 0.75 and p.y < -0.10 and abs(p.x) < 0.33)],
    "glow_hue": (400, 400)}
BATCH["kharra"] = {**_STD,
    "joints": _hum((0.98, 1.08, 1.22, 1.36, 1.62, 1.68, 1.85), (0.33, 1.48),
                   ((0.40, 1.25), (0.47, 1.05), (0.47, 0.80)), ((-0.42, 1.20), (-0.38, 0.95), (-0.38, 0.82)),
                   (0.13, 0.92), ((0.20, 0.48), (-0.20, 0.48)), ((0.22, 0.10), (-0.22, 0.10)), ((0.30, -0.20, 0.02), (-0.30, -0.20, 0.02))),
    "rigid": [("hand_l", lambda p: p.x > 0.36 and 0.68 < p.z < 1.35)],
    "glow_hue": (8, 45)}
BATCH["marrow"] = {**_STD,   # regenerated (2026-11-28): the broken pillar hangs from his right hand
    "joints": _hum((0.95, 1.05, 1.20, 1.35, 1.60, 1.66, 1.84), (0.38, 1.48),
                   ((0.47, 1.15), (0.48, 0.90), (0.47, 0.76)), ((-0.47, 1.15), (-0.45, 0.92), (-0.43, 0.78)),
                   (0.14, 0.88), ((0.20, 0.45), (-0.20, 0.45)), ((0.22, 0.10), (-0.20, 0.10)), ((0.27, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.30 and p.z < 0.72)],
    "glow_hue": (8, 45)}

BATCH["obrecht"] = {**_STD,
    "joints": _hum((0.70, 0.82, 0.98, 1.15, 1.42, 1.48, 1.68), (0.40, 1.38),
                   ((0.48, 1.0), (0.52, 0.70), (0.52, 0.55)), ((-0.48, 1.0), (-0.52, 0.70), (-0.52, 0.55)),
                   (0.17, 0.62), ((0.20, 0.35), (-0.20, 0.35)), ((0.22, 0.08), (-0.22, 0.08)), ((0.25, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_l", _near_line((0.55, -0.85, 0.55), (0.55, 0.86, 0.55), 0.08)), ("hand_l", lambda p: p.y < -0.6 and p.x > 0.3),
              ("spine_03", lambda p: p.y > 0.25 and p.z > 0.8 and p.x < 0.3)],
    "glow_hue": (8, 45)}
BATCH["saskia"] = {**_STD,
    "joints": _hum((1.00, 1.10, 1.22, 1.36, 1.55, 1.60, 1.80), (0.14, 1.48),
                   ((0.22, 1.18), (0.26, 0.95), (0.26, 0.86)), ((-0.22, 1.18), (-0.30, -0.20, 0.95), (-0.32, -0.25, 0.88)),
                   (0.08, 0.95), ((0.12, 0.50), (-0.12, 0.50)), ((0.14, 0.10), (-0.12, 0.10)), ((0.15, -0.15, 0.02), (-0.13, -0.15, 0.02))),
    "rigid": [("hand_r", _near_poly([(-0.55, -0.90, 0.15), (-0.32, -0.25, 0.92), (-0.08, 0.85, 1.85)], 0.05)),
              ("hand_r", _near_line((-0.55, -0.95, 0.15), (-0.45, -0.55, 0.55), 0.10))],
    "blend": [("pelvis", 0.6, lambda p: 0.4 < p.z < 0.95 and abs(p.x) < 0.32)],
    "glow_hue": (8, 45)}
BATCH["barley"] = {**_STD,
    "joints": _hum((0.85, 0.97, 1.12, 1.27, 1.55, 1.62, 1.85), (0.30, 1.40),
                   ((0.42, 1.08), (0.43, 0.85), (0.43, 0.76)), ((-0.42, 1.08), (-0.43, 0.85), (-0.43, 0.76)),
                   (0.13, 0.78), ((0.18, 0.40), (-0.18, 0.40)), ((0.18, 0.10), (-0.18, 0.10)), ((0.22, -0.18, 0.02), (-0.20, -0.18, 0.02))),
    "rigid": [("hand_r", lambda p: p.y < -0.18 and 0.6 < p.z < 1.05 and -0.55 < p.x < -0.25),
              ("hand_l", lambda p: p.y < -0.18 and 0.6 < p.z < 1.05 and 0.25 < p.x < 0.55),
              # the fleece cloak hangs from the shoulders around the arms: chest and hips
              ("spine_03", lambda p: p.z > 1.25 and abs(p.x) > 0.15 and not (abs(p.x) < 0.14 and p.z > 1.5)),
              ("spine_02", lambda p: (abs(p.x) > 0.5 or p.y > 0.15) and 0.65 < p.z <= 1.25), ("pelvis", lambda p: (abs(p.x) > 0.5 or p.y > 0.15) and p.z <= 0.65)],
    "glow_hue": (400, 400)}
BATCH["corran"] = {**_STD,
    "joints": _hum((0.95, 1.05, 1.18, 1.30, 1.45, 1.55, 1.72), (0.20, 1.40),
                   ((0.30, 1.08), (0.38, 0.80), (0.40, 0.70)), ((-0.25, -0.05, 1.18), (-0.28, -0.20, 1.27), (-0.30, -0.27, 1.30)),
                   (0.10, 0.88), ((0.14, 0.48), (-0.12, 0.48)), ((0.17, 0.10), (-0.10, 0.10)), ((0.22, -0.15, 0.02), (-0.08, -0.20, 0.02))),
    "rigid": [("hand_r", _near_poly([(-0.25, -0.10, 0.0), (-0.27, -0.19, 0.6), (-0.29, -0.26, 1.0), (-0.30, -0.30, 1.35), (-0.30, -0.34, 1.85)], 0.06)),
              ("hand_r", lambda p: p.x < -0.26 and p.z > 1.45)],
    "blend": [("pelvis", 0.6, lambda p: 0.55 < p.z < 0.95 and abs(p.x) < 0.25)],
    "glow_hue": (400, 400)}
BATCH["nettle"] = {**_STD,
    "joints": _hum((0.95, 1.05, 1.17, 1.30, 1.42, 1.50, 1.75), (0.22, 1.35),
                   ((0.30, 1.05), (0.33, 0.85), (0.35, 0.76)), ((-0.30, 1.05), (-0.33, 0.85), (-0.35, 0.76)),
                   (0.10, 0.88), ((0.13, 0.48), (-0.13, 0.48)), ((0.16, 0.10), (-0.13, 0.10)), ((0.20, -0.20, 0.02), (-0.18, -0.20, 0.02))),
    "rigid": [("hand_r", lambda p: p.y < -0.15 and p.x < -0.22 and 0.55 < p.z < 0.95), ("hand_l", lambda p: p.x > 0.30 and 0.55 < p.z < 0.75),
              ("pelvis", lambda p: p.y > 0.15 and p.z < 0.95), ("pelvis", lambda p: p.x < -0.33 and p.z < 0.6),   # the tail
              ("spine_03", lambda p: p.y > 0.12 and p.z >= 0.95), ("spine_03", lambda p: p.z > 1.38 and abs(p.x) > 0.13 and p.y > 0.0)],
    "glow_hue": (400, 400)}
BATCH["tansy"] = {**_STD,
    "joints": _hum((0.98, 1.07, 1.17, 1.28, 1.40, 1.45, 1.62), (0.18, 1.28),
                   ((0.27, 1.0), (0.30, 0.80), (0.32, 0.72)), ((-0.25, 1.02), (-0.36, 0.85), (-0.38, 0.76)),
                   (0.09, 0.92), ((0.13, 0.48), (-0.13, 0.48)), ((0.15, 0.12), (-0.13, 0.12)), ((0.22, -0.15, 0.02), (-0.20, -0.15, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.30 and 0.55 < p.z < 0.98), ("Head", lambda p: p.z > 1.55)],
    "blend": [("pelvis", 0.5, lambda p: 0.6 < p.z < 0.98 and abs(p.x) < 0.26)],
    "glow_hue": (400, 400)}
BATCH["brega"] = {**_STD,
    "joints": _hum((0.70, 0.82, 0.98, 1.15, 1.48, 1.55, 1.82), (0.38, 1.40),
                   ((0.45, 1.10), (0.30, -0.25, 0.97), (0.22, -0.32, 0.95)), ((-0.55, 1.05), (-0.52, 0.75), (-0.52, 0.62)),
                   (0.17, 0.62), ((0.22, 0.35), (-0.22, 0.35)), ((0.22, 0.08), (-0.22, 0.08)), ((0.25, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("lowerarm_l", lambda p: p.y < -0.3 and p.x > -0.05 and 0.45 < p.z < 1.35),   # the ship's-wheel shield
              ("hand_r", lambda p: p.x < -0.35 and p.y < -0.15 and p.z < 0.8),              # the mace
              ("pelvis", lambda p: p.y > 0.35 and 0.7 < p.z < 0.95)],                       # the sword at his back
    "glow_hue": (400, 400)}
BATCH["lazlo"] = {**_STD,
    "joints": _hum((1.00, 1.10, 1.22, 1.35, (-0.05, 1.55), (-0.10, 1.62), (-0.12, 1.85)), (0.24, 1.48),
                   ((0.33, 1.18), (0.36, 0.92), (0.36, 0.84)), ((-0.33, 1.18), (-0.36, 0.0, 0.95), (-0.37, -0.02, 0.86)),
                   (0.11, 0.95), ((0.13, 0.50), (-0.13, 0.50)), ((0.15, 0.10), (-0.15, 0.10)), ((0.22, -0.18, 0.02), (-0.20, -0.18, 0.02))),
    "rigid": [("hand_r", _near_poly([(-0.36, 0.0, 0.92), (-0.42, -0.13, 0.60), (-0.56, -0.39, 0.30), (-0.63, -0.52, 0.18)], 0.045)), ("hand_r", lambda p: p.x < -0.42 and 0.8 < p.z < 1.0)],
    "blend": [("pelvis", 0.6, lambda p: 0.4 < p.z < 0.95 and (abs(p.x) > 0.21 or p.y > 0.12))],
    "glow_hue": (400, 400)}
# The joints Lazlo was rigged with on 2026-11-28 (c1cf740): i3d_unpose.py needs them to undo that T-pose step.
PREV_JOINTS = {"lazlo": BATCH["lazlo"]["joints"], "nettle": BATCH["nettle"]["joints"]}
# Re-rig 2026-12-03 (owner must-fix: "arms tear into slivers in his attack"): the 11-27 rig's joints assumed his body on
# x 0, but it stood 10 cm to his left (i3d_prep centred the box with the tail curling out to his right, L065): the right
# arm joints sat inside his chest, the left ones beside his arm, so bone heat tore both arms into strips at the T-pose.
# i3d_unpose.py rebuilt the generated-pose mesh from the shipped GLB (--dx -0.09; z auto +0.185); these joints are read
# off its cross-sections (artgen/sources/nettle). Blades fused into the fists: rigid by line; tail picked by its fur
# texels (nettle_tail.npy) and kept rigid on the pelvis as shipped; pack and bedroll rigid on the chest.
_NT_TAIL = []
def _nt_tail(p):
    if not _NT_TAIL:
        import os, numpy as np
        from mathutils import kdtree
        pts = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artgen", "sources", "nettle", "nettle_tail.npy"))
        kd = kdtree.KDTree(len(pts))
        for i, q in enumerate(pts): kd.insert(q.tolist(), i)
        kd.balance(); _NT_TAIL.append(kd)
    # (not the raised right boot's toe, which shares the tail's brown-orange texels in front of the shin)
    return _NT_TAIL[0].find(p)[2] < 0.025 and p.z < 0.97 and not (p.x > -0.42 and p.y < -0.15 and p.z < 0.5)
BATCH["nettle"] = {**_STD, "min_island": 60, "fan_fill": True, "fill_max": 1.2, "tail_tent": True,
    # loose pieces of the fists and blade grips (bone heat gave the left grip to the thigh, so it stayed at the hip)
    "rigid_comps": [("hand_l", lambda c: c.x > 0.28 and 0.68 < c.z < 0.98), ("hand_r", lambda c: c.x < -0.28 and 0.62 < c.z < 0.98)],
    # trunk joints laid so each spine/neck/head bone leans like the clip library's (spine_03 13 deg back, neck 17 deg
    # forward): with an upright neck the shared clips pitched his head down into his chest (RigExtras re-expresses each
    # bone's rotation about its own rest, so a rest far from the library's bends the chain differently)
    "joints": {"pelvis": (0.0, -0.06, 0.95), "spine_01": (0.0, -0.06, 1.05), "spine_02": (0.0, -0.072, 1.17), "spine_03": (0.0, -0.075, 1.28),
               "neck": (0.0, -0.043, 1.42), "head": (0.0, -0.067, 1.50), "head_top": (0.0, -0.077, 1.82),
               "shoulder_l": (0.18, -0.03, 1.38), "elbow_l": (0.29, 0.00, 1.08), "wrist_l": (0.34, 0.00, 0.88), "handend_l": (0.37, 0.02, 0.77),
               "shoulder_r": (-0.18, -0.03, 1.38), "elbow_r": (-0.29, -0.01, 1.08), "wrist_r": (-0.34, -0.12, 0.90), "handend_r": (-0.37, -0.25, 0.79),
               "hip_l": (0.10, -0.03, 0.88), "hip_r": (-0.10, -0.03, 0.88), "knee_l": (0.15, 0.02, 0.48), "knee_r": (-0.19, 0.02, 0.50),
               "ankle_l": (0.21, 0.04, 0.10), "ankle_r": (-0.23, -0.08, 0.22), "toe_l": (0.26, -0.17, 0.02), "toe_r": (-0.25, -0.22, 0.13)},
    "rigid": [("hand_r", _near_line((-0.37, -0.22, 0.80), (-0.24, -0.70, 1.09), 0.045)),     # right blade, tip up and forward
              ("hand_l", _near_line((0.37, -0.02, 0.75), (0.49, -0.46, 0.66), 0.045)),       # left blade, held out low
              ("nearest_tail", _nt_tail), ("nearest_tail", lambda p: p.x < -0.42 and p.z < 0.60),   # tail tip tufts the fur colours miss (the right fist hangs from 0.62)
              # the head above the neck ruff moves as one piece (bone heat failed on most of this mesh, and nearest-bone
              # filling gave the cheek fur to the neck and clavicles, which stretched it into a sheet in Sword_Attack)
              ("Head", lambda p: p.z > 1.50 and abs(p.x) < 0.27 and (p.y < 0.08 or p.z > 1.56) and not (abs(p.x) > 0.19 and p.z < 1.58)),
              ("spine_03", lambda p: p.y > 0.10 and 0.93 < p.z < 1.56 and not (1.36 < p.z and abs(p.x) < 0.19 and p.y < 0.13)),                             # the pack
              ("spine_03", lambda p: 1.38 < p.z < 1.58 and abs(p.x) > 0.19 and p.y > -0.12)],   # the bedroll on top (not the ears)
    # the collar between the ruff and the shoulders: chest share ramps from all at the ruff to none at the shoulder joint,
    # so a raised arm stretches it over 8 cm instead of tearing it at the ruff's edge
    # the white ruff under the chin (bone heat gave it to the clavicles): chest at its foot, graded to the head at the jaw,
    # so the neck bends over 14 cm instead of tearing between a rigid ruff and the rigid head
    "blend": [("spine_03", lambda p: max(0.0, min(1.0, (0.19 - abs(p.x)) / 0.08)), lambda p: 1.30 < p.z <= 1.34 and 0.11 <= abs(p.x) < 0.19 and p.y < 0.10),
              ("spine_03", 1.0, lambda p: 1.34 < p.z <= 1.50 and abs(p.x) < 0.19 and p.y < 0.13),
              ("Head", lambda p: max(0.0, min(1.0, (p.z - 1.36) / 0.14)), lambda p: 1.36 < p.z <= 1.50 and abs(p.x) < 0.19 and p.y < 0.13)],
    # the tail's centreline (k-means of its fur vertices): down behind him from the pelvis, round his right side, tip
    # curling forward; its bones become the physics standard's Tail chain (physics_rig.py, L039)
    "tail": [(0.0, 0.12, 0.88), (-0.07, 0.30, 0.70), (-0.22, 0.33, 0.54), (-0.40, 0.25, 0.38), (-0.55, 0.10, 0.36),
             (-0.61, -0.05, 0.45), (-0.67, -0.15, 0.45)],
    "glow_hue": (400, 400)}
# Re-rig 2026-11-30 (L065 follow-up): the shipped rig's landmarks missed his body (i3d_prep centred the box with the
# rapier, so the body sat 15 cm to his left of x 0 and 8 cm back) and put the arm joints beside the sleeves, so the arms
# never left the generated pose. i3d_unpose.py rebuilt the generated-pose mesh from the shipped GLB (recentred:
# x -0.15, z +0.077); these joints are measured on that mesh's cross-sections (each sleeve is its own tube below 1.25 m).
BATCH["lazlo"] = {**_STD, "fan_fill": True, "fill_max": 3.0, "min_island": 120,
    "joints": {"pelvis": (0, 0.0, 0.98), "spine_01": (0, 0.0, 1.08), "spine_02": (0, 0.0, 1.20), "spine_03": (0, 0.0, 1.33),
               "neck": (0, 0.03, 1.52), "head": (0, 0.02, 1.58), "head_top": (0, 0.0, 1.85),
               "shoulder_l": (0.22, 0.10, 1.42), "elbow_l": (0.33, 0.11, 1.18), "wrist_l": (0.37, 0.09, 0.96), "handend_l": (0.36, 0.04, 0.85),
               "shoulder_r": (-0.22, 0.09, 1.42), "elbow_r": (-0.34, 0.08, 1.18), "wrist_r": (-0.39, 0.06, 0.96), "handend_r": (-0.44, 0.05, 0.86),
               "hip_l": (0.11, 0.0, 0.93), "hip_r": (-0.11, 0.0, 0.93), "knee_l": (0.17, 0.0, 0.50), "knee_r": (-0.19, 0.0, 0.50),
               "ankle_l": (0.24, 0.08, 0.10), "ankle_r": (-0.21, 0.08, 0.10), "toe_l": (0.36, -0.15, 0.02), "toe_r": (-0.29, -0.15, 0.02)},
    # the rapier: fist, shell guard and blade (their own pieces beside the coat below the cuff)
    "rigid": [("hand_r", lambda p: (p.x < -0.38 and 0.80 < p.z < 0.95) or (p.x < -0.42 and 0.62 < p.z <= 0.80)),
              ("hand_r", _near_line((-0.50, -0.12, 0.70), (-0.77, -0.60, 0.18), 0.06))],
    # the coat skirt shares its weight with the pelvis so it doesn't split with the legs; not the hands beside it
    "blend": [("pelvis", 0.6, lambda p: 0.4 < p.z < 0.88 and (abs(p.x) > 0.16 or p.y > 0.1) and abs(p.x) < 0.30)],
    "glow_hue": (400, 400)}
BATCH["wenna"] = {**_STD,
    "joints": _hum((0.85, 0.95, 1.10, 1.25, (-0.05, 1.48), (-0.12, 1.55), (-0.15, 1.82)), (0.33, 1.38),
                   ((0.45, 1.05), (0.50, 0.72), (0.50, 0.62)), ((-0.45, 1.05), (-0.45, -0.12, 0.90), (-0.45, -0.20, 0.85)),
                   (0.15, 0.75), ((0.18, 0.40), (-0.18, 0.40)), ((0.25, 0.10), (-0.20, 0.10)), ((0.30, -0.18, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.25 and p.y < -0.12 and 0.75 < p.z < 1.3),   # the coral club
              ("spine_02", lambda p: p.y > 0.18 and p.z > 0.45)],                       # the shell
    "glow_hue": (400, 400)}
BATCH["neve"] = {**_STD, "arm_reach": 0.12,
    "joints": _hum((1.00, 1.10, 1.22, 1.35, 1.58, 1.63, 1.85), (0.18, 1.48),
                   ((0.22, 0.0, 1.20), (0.18, -0.20, 1.22), (0.12, -0.25, 1.25)), ((-0.26, 0.0, 1.22), (-0.05, -0.20, 1.24), (0.03, -0.25, 1.25)),
                   (0.09, 0.95), ((0.10, 0.50), (-0.10, 0.50)), ((0.10, 0.10), (-0.10, 0.10)), ((0.12, -0.15, 0.02), (-0.12, -0.15, 0.02))),
    "rigid": [("hand_r", lambda p: p.y < -0.2 and 1.18 < p.z < 1.6 and -0.15 < p.x < 0.35),   # the conch
              ("spine_03", lambda p: p.y > 0.1 and 1.0 < p.z < 1.55)],                         # the hair down her back
    "blend": [("pelvis", 0.6, lambda p: p.z < 1.02 and (abs(p.x) > 0.15 or abs(p.y) > 0.1))],
    "glow_hue": (400, 400)}
BATCH["maelis"] = {**_STD,   # regenerated (2026-11-28): a slim trident upright beside him
    "joints": _hum((0.95, 1.05, 1.17, 1.30, 1.45, 1.52, 1.75), (0.26, 1.35),
                   ((0.32, 1.10), (0.40, 1.04), (0.45, 1.03)), ((-0.40, 1.05), (-0.42, 0.82), (-0.42, 0.72)),
                   (0.10, 0.90), ((0.13, 0.48), (-0.13, 0.48)), ((0.12, 0.10), (-0.18, 0.10)), ((0.10, -0.18, 0.02), (-0.22, -0.18, 0.02))),
    "rigid": [("hand_l", _near_line((0.40, 0.05, 0.0), (0.40, 0.05, 1.5), 0.05)), ("hand_l", lambda p: p.x > 0.22 and p.z > 1.45 and p.y > -0.1)],
    "glow_hue": (400, 400)}
BATCH["morvoren"] = {**_STD,
    "joints": _hum((0.98, 1.08, 1.20, 1.32, 1.52, 1.58, 1.80), (0.16, 1.42),
                   ((0.20, 1.12), (0.18, 0.90), (0.18, 0.82)), ((-0.24, 1.22), (-0.33, -0.30, 1.15), (-0.36, -0.36, 1.15)),
                   (0.08, 0.92), ((0.10, 0.50), (-0.10, 0.50)), ((0.08, 0.08), (-0.08, 0.08)), ((0.10, -0.15, 0.02), (-0.10, -0.15, 0.02))),
    "rigid": [("hand_r", _near_poly([(-0.32, -0.26, 0.0), (-0.32, -0.29, 0.9), (-0.40, -0.42, 1.4), (-0.42, -0.44, 1.88)], 0.055)), ("hand_r", _near((-0.42, -0.44, 1.72), 0.16))],
    "blend": [("pelvis", 0.75, lambda p: p.z < 0.95)],   # the floor-length gown
    "glow_hue": (160, 200)}
BATCH["caspian"] = {**_STD,
    "joints": _hum((0.88, 0.98, 1.10, 1.22, 1.38, 1.45, 1.75), (0.28, 1.25),
                   ((0.40, 1.0), (0.38, 0.78), (0.40, 0.66)), ((-0.40, 1.0), (-0.42, 0.78), (-0.42, 0.66)),
                   (0.12, 0.82), ((0.15, 0.45), (-0.15, 0.45)), ((0.17, 0.10), (-0.17, 0.10)), ((0.20, -0.20, 0.02), (-0.20, -0.20, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.3 and p.z < 0.85 and p.y < 0.15), ("hand_r", _near_line((-0.42, -0.75, 0.5), (-0.42, 0.0, 0.7), 0.08)),
              ("pelvis", lambda p: p.y > 0.2 and 0.35 < p.z < 0.85)],   # the air hose
    "glow_hue": (400, 400)}
BATCH["augustin"] = {**_STD,
    "joints": _hum((0.88, 0.98, 1.12, 1.26, 1.50, 1.58, 1.85), (0.35, 1.35),
                   ((0.48, 1.05), (0.48, 0.82), (0.50, 0.72)), ((-0.48, 1.05), (-0.52, 0.85), (-0.55, 0.75)),
                   (0.13, 0.80), ((0.20, 0.45), (-0.20, 0.45)), ((0.20, 0.10), (-0.20, 0.10)), ((0.25, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.38 and 0.5 < p.z < 0.95 and p.y < 0.1),           # the mace
              ("pelvis", lambda p: p.y > 0.35 and 0.75 < p.z < 1.25),                    # the tail tuft
              ("spine_02", lambda p: p.y > 0.15 and 0.65 < p.z < 1.4), ("pelvis", lambda p: p.y > 0.15 and p.z <= 0.65)],   # the cape
    "glow_hue": (400, 400)}
# separate-accessory pilot (SKELETON_LIBRARY.md 7.3, 2026-11-28): the body generated WITHOUT mace and cape
# (artgen/prompts/base_body.txt); the mace and cape are their own meshes, attached by accessory_attach.py
# SHIPPED as SB_Hero_augustin_HD (2026-11-28): this body + accessory_attach.py mace:hand_r cape:back:chain --hem 0.85 --flare 0.3;
# the "augustin" entry below is the old fused-shell build, kept for reference only
BATCH["augustin_acc"] = {**_STD,
    "joints": _hum((0.98, 1.08, 1.20, 1.32, 1.44, 1.52, 1.84), (0.27, 1.35),
                   ((0.39, 0.03, 1.10), (0.40, -0.05, 0.80), (0.37, -0.08, 0.68)), ((-0.40, 0.03, 1.10), (-0.39, -0.05, 0.80), (-0.34, -0.08, 0.66)),
                   (0.12, 0.90), ((0.20, 0.525), (-0.20, 0.525)), ((0.22, 0.15), (-0.22, 0.15)), ((0.25, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("pelvis", lambda p: p.y > 0.08 and p.z < 1.0 and (p.y > 0.13 or p.x < -0.27))],   # the tail
    "blend": [("pelvis", 0.5, lambda p: abs(p.x) < 0.11 and p.y < -0.05 and 0.4 < p.z < 0.95)],   # the tabard front
    # the generated pose had the arms against the sides: the tear leaves armpit and shoulder loops up to 2.2 m long,
    # over the default 0.6 m cap limit, and holes_fill can't close two of them: they showed as holes under the arms
    # (pilot review 2026-11-29). Cap loops up to 3 m, fan the rest, flat texel (i3d_rig.py fan_fill)
    "fill_max": 3.0, "fan_fill": True,
    "glow_hue": (400, 400)}
BATCH["benedict"] = {**_STD,
    "joints": _hum((0.70, 0.80, 0.95, 1.10, 1.28, 1.32, 1.48), (0.35, 1.20),
                   ((0.48, 1.0), (0.52, 0.80), (0.52, 0.70)), ((-0.48, 0.0, 1.0), (-0.42, -0.25, 0.92), (-0.45, -0.38, 0.92)),
                   (0.17, 0.62), ((0.20, 0.33), (-0.20, 0.33)), ((0.22, 0.08), (-0.22, 0.08)), ((0.25, -0.20, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_r", _near_line((-0.47, -0.38, 0.0), (-0.47, -0.38, 1.55), 0.05)), ("hand_r", _near((-0.48, -0.38, 1.65), 0.24)),
              ("lowerarm_l", lambda p: p.x > 0.35 and 0.35 < p.z < 1.35)],   # the sundial shield
    "glow_hue": (400, 400)}
BATCH["poppy"] = {**_STD,   # third mesh (2026-11-28): background-removed input, legs apart, the sunflower at arm's length
    "joints": _hum((0.82, 0.90, 1.00, 1.10, 1.25, 1.30, 1.62), (0.15, 1.20),
                   ((0.28, 1.18), (0.38, 1.27), (0.41, 1.30)), ((-0.30, 1.05), (-0.55, 0.92), (-0.62, 0.90)),
                   (0.07, 0.77), ((0.15, 0.40), (-0.22, 0.40)), ((0.27, 0.07), (-0.38, 0.07)), ((0.30, -0.12, 0.02), (-0.40, -0.12, 0.02))),
    "rigid": [("hand_l", lambda p: p.x > 0.33 and p.z > 0.8), ("Head", lambda p: p.z > 1.32 and abs(p.x) < 0.42)],
    "blend": [("pelvis", 0.5, lambda p: 0.68 < p.z < 0.98)],
    "glow_hue": (400, 400)}
BATCH["jasper"] = {**_STD,
    "joints": _hum((0.95, 1.05, 1.17, 1.30, 1.48, 1.55, 1.72), (0.22, 1.40),
                   ((0.38, 1.15), (0.42, 1.30), (0.45, 1.38)), ((-0.38, 1.15), (-0.42, 1.30), (-0.45, 1.38)),
                   (0.10, 0.88), ((0.14, 0.48), (-0.14, 0.48)), ((0.14, 0.10), (-0.14, 0.10)), ((0.18, -0.20, 0.02), (-0.18, -0.20, 0.02))),
    "rigid": [("hand_l", lambda p: p.x > 0.38 and p.z > 1.33), ("hand_r", lambda p: p.x < -0.38 and p.z > 1.33),   # the cards
              ("Head", lambda p: p.z > 1.6)],                                                                     # the hat
    "blend": [("pelvis", 0.6, lambda p: p.z < 0.95 and (abs(p.x) > 0.17 or p.y > 0.1))],
    "glow_hue": (400, 400)}
BATCH["perpetua"] = {**_STD,
    "joints": _hum((1.00, 1.10, 1.22, 1.35, 1.55, 1.62, 1.85), (0.15, 1.48),
                   ((0.25, 1.22), (0.28, 0.98), (0.28, 0.90)), ((-0.30, 1.22), (-0.38, 1.02), (-0.40, 0.98)),
                   (0.08, 0.93), ((0.09, 0.50), (-0.09, 0.50)), ((0.08, 0.08), (-0.08, 0.08)), ((0.10, -0.15, 0.02), (-0.10, -0.15, 0.02))),
    "rigid": [("hand_r", lambda p: p.x < -0.38 and p.z < 1.15 and p.y < -0.2),          # the umbrella
              ("pelvis", lambda p: p.y > 0.18 and 0.25 < p.z < 1.0 and abs(p.x) < 0.15)],   # the tail
    "blend": [("pelvis", 0.75, lambda p: p.z < 0.98)],   # the floor-length gown
    "glow_hue": (400, 400)}
BATCH["lune"] = {**_STD,
    "joints": _hum((0.92, 1.02, 1.14, 1.26, 1.42, 1.48, 1.75), (0.20, 1.36),
                   ((0.28, 1.05), (0.30, 0.88), (0.30, 0.80)), ((-0.27, 1.15), (-0.32, -0.25, 1.24), (-0.34, -0.30, 1.26)),
                   (0.08, 0.88), ((0.10, 0.48), (-0.10, 0.48)), ((0.15, 0.08), (-0.12, 0.08)), ((0.22, -0.15, 0.02), (-0.15, -0.18, 0.02))),
    "rigid": [("hand_r", _near_line((-0.34, -0.28, 0.0), (-0.36, -0.30, 1.60), 0.05)), ("hand_r", _near((-0.38, -0.30, 1.72), 0.14)),
              # the feathered cloak-wings hang from the shoulders: chest and hips
              ("spine_02", lambda p: (abs(p.x) > 0.36 or p.y > 0.15) and 0.7 < p.z < 1.35), ("pelvis", lambda p: (abs(p.x) > 0.36 or p.y > 0.15) and p.z <= 0.7)],
    "blend": [("pelvis", 0.6, lambda p: p.z < 0.88)],
    "glow_hue": (400, 400)}
BATCH["rook"] = {**_STD,
    "joints": _hum((0.95, 1.05, 1.18, 1.32, 1.58, 1.65, 1.85), (0.26, 1.45),
                   ((0.30, 1.15), (0.36, -0.15, 1.10), (0.40, -0.22, 1.12)), ((-0.30, 1.10), (-0.28, 0.95), (-0.27, 0.88)),
                   (0.11, 0.88), ((0.15, 0.45), (-0.15, 0.45)), ((0.18, 0.10), (-0.15, 0.10)), ((0.22, -0.20, 0.02), (-0.22, -0.20, 0.02))),
    "rigid": [("hand_l", _near_poly([(0.92, -0.35, 1.45), (0.38, -0.25, 1.12), (-1.0, -0.05, 0.50)], 0.05)), ("hand_l", _near((0.85, -0.35, 1.38), 0.16)),
              ("hand_l", lambda p: p.x < -0.6 and p.z < 0.75)],
    "blend": [("pelvis", 0.5, lambda p: p.z < 0.9 and (abs(p.x) > 0.2 or p.y > 0.1))],
    "glow_hue": (400, 400)}
BATCH["nell"] = {**_STD,   # regenerated (2026-11-28): the scythe upright beside her, neat hat brim, short cloak
    "joints": _hum((0.85, 0.95, 1.07, 1.20, 1.33, 1.38, 1.55), (0.20, 1.28),
                   ((0.24, 0.0, 1.02), (0.29, -0.18, 1.10), (0.30, -0.25, 1.12)), ((-0.28, 0.95), (-0.30, 0.75), (-0.28, 0.66)),
                   (0.11, 0.78), ((0.17, 0.42), (-0.15, 0.42)), ((0.18, 0.10), (-0.18, 0.10)), ((0.20, -0.15, 0.02), (-0.25, -0.15, 0.02))),
    "rigid": [("hand_l", _near_line((0.36, -0.23, 0.0), (0.30, -0.23, 1.82), 0.05)), ("hand_l", lambda p: p.z > 1.57),
              ("Head", lambda p: p.z > 1.40)],
    "glow_hue": (400, 400)}
BATCH["aveline"] = {**_STD,
    "joints": _hum((1.00, 1.08, 1.20, 1.32, 1.50, 1.56, 1.78), (0.15, 1.40),
                   ((0.25, 1.20), (0.30, -0.20, 1.25), (0.30, -0.28, 1.27)), ((-0.22, 1.15), (-0.15, -0.20, 1.0), (-0.12, -0.25, 0.98)),
                   (0.08, 0.93), ((0.09, 0.50), (-0.09, 0.50)), ((0.08, 0.08), (-0.08, 0.08)), ((0.10, -0.15, 0.02), (-0.10, -0.15, 0.02))),
    "rigid": [("hand_l", lambda p: p.y < -0.2 and 0.45 < p.z < 1.32 and -0.2 < p.x < 0.5),            # the hoop
              ("spine_03", lambda p: (p.y > 0.22 and 0.3 < p.z < 1.0) or (p.y > 0.1 and p.z >= 1.0 and abs(p.x) > 0.12)),   # the wings
              ("spine_03", lambda p: abs(p.x) > 0.45 and p.z > 0.3)],
    "blend": [("pelvis", 0.75, lambda p: p.z < 0.95)],
    "glow_hue": (400, 400)}
PREV_JOINTS["aveline"] = BATCH["aveline"]["joints"]
# Re-rig 2026-11-30: the shipped rig had her right arm on the hair blowing to her right and nothing on her real arms,
# which hold the hoop upright in front of her (left hand at its top right, right hand on its left rim), so the arms never
# left the generated pose inside the gown. i3d_unpose.py rebuilt the generated-pose mesh (x -0.04, z -0.12; elbow depths
# from the shipped bone lengths); joints measured on that mesh with the wings, hoop and hair hidden.
BATCH["aveline"] = {**_STD, "fan_fill": True, "fill_max": 3.0, "min_island": 60,
    "joints": {"pelvis": (-0.02, 0.0, 0.95), "spine_01": (-0.02, 0.0, 1.03), "spine_02": (-0.02, 0.0, 1.13), "spine_03": (-0.01, 0.0, 1.24),
               "neck": (0.0, 0.02, 1.37), "head": (0.0, 0.02, 1.43), "head_top": (0.01, 0.02, 1.62),
               "shoulder_l": (0.14, 0.0, 1.32), "elbow_l": (0.23, 0.04, 1.10), "wrist_l": (0.24, -0.12, 1.18), "handend_l": (0.25, -0.18, 1.22),
               "shoulder_r": (-0.12, 0.0, 1.32), "elbow_r": (-0.19, 0.03, 1.10), "wrist_r": (-0.18, -0.10, 1.03), "handend_r": (-0.17, -0.16, 1.01),
               **_legs((0.08, 0.93), (0.07, 0.50), (-0.11, 0.50), (0.06, 0.08), (-0.10, 0.08), (0.08, -0.03, 0.02), (-0.12, -0.03, 0.02))},
    # the hoop is its own piece in front of the gown (a box would also take the gown front): rigid in the left hand
    "rigid_comps": [("hand_l", lambda c: c.y < -0.1 and 0.7 < c.z < 1.1 and abs(c.x) < 0.3)],
    "rigid": [("spine_03", lambda p: (p.y > 0.34 and 0.3 < p.z < 1.0) or (p.y > 0.22 and p.z >= 1.0 and abs(p.x + 0.04) > 0.12)),   # the wings
              ("spine_03", lambda p: abs(p.x + 0.04) > 0.45 and p.z > 0.3),
              # the hair blowing out to her right, beyond the right arm: heat gave it to the right thigh and upper arm
              ("spine_03", lambda p: p.x < -0.27 and p.z > 0.95 and p.y > -0.08)],
    "blend": [("pelvis", 0.75, lambda p: p.z < 0.95)],
    "glow_hue": (400, 400)}
# Remodel 2026-11-30 (owner pick D: braid down her back, hoop hanging at her left side, wings behind): a new TRELLIS
# mesh from fal nano-banana concept D (Gemini credit was depleted), cleaned by i3d_prep and fixed by
# i3d_aveline_fix.py (sources in artgen/sources/aveline; hoop disc removed, wing texels painted on both sides from the concept, braid flare removed,
# braid tip and gown back repainted). Body centred at x 0 (the wings balance the hoop in the box); joints read from
# cross-sections with the wings and hoop hidden, then the mesh moved 0.12 m back (torso centre y 0.0; legs inside the gown, close together).
_AV_C0, _AV_N = (0.306, -0.115, 0.672), (-0.728, 0.685, 0.005)
def _av_hoop(p):
    from mathutils import Vector
    d = p - Vector(_AV_C0); n = Vector(_AV_N); h = d.dot(n)
    return abs(h) < 0.09 and (d - n * h).length < 0.34 and p.z < 0.97 and p.x > 0.12
def _av_wings(p):
    return (p.y > 0.15 and p.z > 1.02 and abs(p.x) > 0.15) or (p.y > 0.18 and p.z > 1.15 and abs(p.x) > 0.08)
_AV_BRAID = []
def _av_braid(p):
    """The braid hanging down her back: near the vertices i3d_aveline_fix.py found by their gold texels (a box would
    also take the gown's train, which curves out behind her at the same depth)."""
    if not _AV_BRAID:
        import os, numpy as np
        from mathutils import kdtree
        pts = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artgen", "sources", "aveline", "aveline_braid.npy"))
        kd = kdtree.KDTree(len(pts))
        for i, q in enumerate(pts): kd.insert(q.tolist(), i)
        kd.balance(); _AV_BRAID.append(kd)
    # within 4 cm: also the faces TRELLIS bridged between the strands and her back, and the back under the braid, so
    # they share its grading instead of shearing against it
    return _AV_BRAID[0].find(p)[2] < 0.04 and p.y > 0.08 and not _av_wings(p)
BATCH["aveline"] = {**_STD, "fan_fill": True, "fill_max": 3.0, "min_island": 60,
    "joints": {"pelvis": (-0.01, 0.01, 0.95), "spine_01": (-0.01, 0.00, 1.03), "spine_02": (-0.01, -0.01, 1.13),
               "spine_03": (0.0, 0.00, 1.24), "neck": (0.0, 0.02, 1.36), "head": (-0.01, 0.00, 1.42), "head_top": (-0.01, -0.01, 1.60),
               "shoulder_l": (0.14, 0.02, 1.31), "elbow_l": (0.22, 0.05, 1.08), "wrist_l": (0.29, -0.07, 0.94), "handend_l": (0.39, -0.05, 0.91),
               "shoulder_r": (-0.15, 0.02, 1.31), "elbow_r": (-0.25, 0.02, 1.04), "wrist_r": (-0.42, 0.00, 0.89), "handend_r": (-0.51, -0.01, 0.85),
               **_legs((0.08, 0.90), (0.07, 0.00, 0.50), (-0.05, -0.05, 0.52), (0.07, -0.03, 0.09), (-0.03, -0.12, 0.09),
                       (0.07, -0.16, 0.02), (-0.03, -0.26, 0.02)),
               "hip_l": (0.08, 0.02, 0.90), "hip_r": (-0.08, 0.02, 0.90)},
    "rigid": [("hand_l", _av_hoop), ("spine_03", _av_wings)],
    # the gown (not the hands, which hang at 0.85-0.9 m beside it); its train trailing behind her almost all on the pelvis;
    # the braid lies on the gown's back: chest at the top, graded to the pelvis at the bottom (rigid on spine_03 it swung
    # out from her back when the chest leaned and tore the faces TRELLIS bridged between braid and gown)
    # (shares ramp in: a hard edge at the waist or across the train opened a shear line in Jog)
    "blend": [("pelvis", lambda p: 0.75 * min(1.0, (1.0 - p.z) / 0.12), lambda p: p.z < 1.0 and not (abs(p.x) > 0.24 and p.z > 0.75)),
              ("pelvis", lambda p: 0.8 * min(1.0, (p.y - 0.12) / 0.18), lambda p: p.z < 0.6 and p.y > 0.12),
              ("pelvis", 1.0, _av_braid), ("spine_03", lambda p: min(1.0, max(0.0, (p.z - 0.8) / 0.35)), _av_braid)],
    "glow_hue": (400, 400)}
BATCH["astrid"] = {**_STD,
    "joints": _hum((0.92, 1.02, 1.15, 1.28, 1.47, 1.53, 1.75), (0.20, 1.40),
                   ((0.32, 1.12), (0.38, -0.10, 1.12), (0.42, -0.15, 1.12)), ((-0.30, 1.12), (-0.33, 0.95), (-0.34, 0.86)),
                   (0.10, 0.88), ((0.18, 0.48), (-0.18, 0.48)), ((0.22, 0.10), (-0.22, 0.10)), ((0.27, -0.18, 0.02), (-0.25, -0.20, 0.02))),
    "rigid": [("hand_l", _near_line((0.33, 0.0, 0.05), (0.54, -0.27, 1.82), 0.05)), ("hand_l", _near((0.52, -0.26, 1.65), 0.11)),
              ("spine_03", lambda p: p.y > 0.12 and p.z > 0.15 and abs(p.x) > 0.15), ("spine_03", lambda p: abs(p.x) > 0.45)],   # the glider wings
    "glow_hue": (400, 400)}


def _digitigrade(entry, **legs):
    """Opt-in digitigrade legs (i3d_legs.py): the true knee, the hock, the ball of the foot and the toe tip per
    side, each (x, y, z) in the mesh's own pose. The hock doubles as the "ankle" the generic code reads."""
    j = dict(entry["joints"])
    for s in ("l", "r"):
        for k in ("knee", "hock", "ball", "toe"): j[f"{k}_{s}"] = legs[f"{k}_{s}"]
        j["ankle_" + s] = legs["hock_" + s]
    return {**entry, "joints": j, "legs": "digitigrade"}


# Animal-folk whose meshes stand on digitigrade legs (owner report 2026-11-28: their knees bent like a human's):
# the hare's long hind feet and the goat's hocked legs over hoof boots. Landmarks read off side views of each leg.
BATCH["tansy"] = _digitigrade(BATCH["tansy"],
    knee_l=(0.17, 0.15, 0.52), hock_l=(0.22, 0.28, 0.22), ball_l=(0.25, 0.16, 0.05), toe_l=(0.28, 0.07, 0.03),
    knee_r=(-0.11, 0.22, 0.48), hock_r=(-0.12, 0.305, 0.21), ball_r=(-0.19, 0.14, 0.05), toe_r=(-0.22, 0.03, 0.03))
BATCH["corran"] = _digitigrade(BATCH["corran"],
    knee_l=(0.20, 0.20, 0.55), hock_l=(0.20, 0.335, 0.22), ball_l=(0.22, 0.20, 0.05), toe_l=(0.24, 0.11, 0.015),
    knee_r=(-0.12, 0.09, 0.52), hock_r=(-0.13, 0.13, 0.21), ball_r=(-0.15, -0.10, 0.05), toe_r=(-0.17, -0.24, 0.015))
# The joints Corran was rigged with (2026-11-28): i3d_unpose.py needs them to undo that T-pose step (step 132).
PREV_JOINTS["corran"] = BATCH["corran"]["joints"]
# Re-rig 2026-12-01 (step 132, R09): i3d_prep centred the box with the staff beside him, so the body sat 11 cm to his
# left of the landmark mid-line (rig_audit thigh L/R 7.16), the left hand tore off at the T-pose and stayed at his hip
# on thigh_l, and three staff pieces stayed where the staff stood in the generated pose, on Head, clavicle_r and
# thigh_r, so the shaft and head floated apart from the hand. i3d_unpose.py rebuilt the generated pose (x -0.109,
# z +0.128; legs left in their own shape); these joints are measured on that mesh's cross-sections. The staff (shaft
# line, head box, fist) is one rigid part on hand_r.
BATCH["corran"] = _digitigrade({**_STD, "fan_fill": True, "fill_max": 3.0, "min_island": 60,
    "joints": {"pelvis": (0, 0.95), "spine_01": (0, 1.05), "spine_02": (0, 1.18), "spine_03": (0, 1.30),
               "neck": (0, 1.45), "head": (0, 1.55), "head_top": (0, 1.72),
               "shoulder_l": (0.19, 1.39), "elbow_l": (0.28, 0.15, 1.02), "wrist_l": (0.35, 0.04, 0.79), "handend_l": (0.36, 0.02, 0.63),
               "shoulder_r": (-0.20, 1.39), "elbow_r": (-0.24, -0.13, 1.15), "wrist_r": (-0.33, -0.31, 1.25), "handend_r": (-0.40, -0.41, 1.30),
               **_legs((0.10, 0.88), (0.12, 0.0, 0.52), (-0.16, -0.03, 0.52), (0.12, 0.08, 0.22), (-0.24, 0.02, 0.21),
                       (0.17, -0.15, 0.015), (-0.23, -0.30, 0.015))},
    "rigid": [("hand_r", _near_poly([(-0.37, -0.24, 0.0), (-0.39, -0.29, 0.3), (-0.39, -0.32, 0.6), (-0.40, -0.41, 0.85),
                                     (-0.40, -0.40, 1.45)], 0.055)),
              ("hand_r", lambda p: p.x < -0.31 and p.y < -0.22 and p.z > 1.40),          # the staff head and its streamers
              ("hand_r", lambda p: p.x < -0.45 and p.z > 1.36),
              ("hand_r", lambda p: p.x < -0.33 and p.y < -0.18 and p.z < 0.6)],                # shaft splinters by the right hoof
    "blend": [("pelvis", 0.6, lambda p: 0.55 < p.z < 0.95 and abs(p.x) < 0.25)],
    "glow_hue": (400, 400)},
    knee_l=(0.12, 0.0, 0.52), hock_l=(0.12, 0.08, 0.22), ball_l=(0.14, 0.02, 0.05), toe_l=(0.17, -0.15, 0.015),
    knee_r=(-0.16, -0.03, 0.52), hock_r=(-0.24, 0.02, 0.21), ball_r=(-0.24, -0.08, 0.05), toe_r=(-0.23, -0.30, 0.015))

# NEW hero Ashmira Emberseed (Mythical, Flame; owner pick concept D, 2026-12-02): parts build (SKELETON_LIBRARY 7.3):
# this body has no cape, tail or prop; cape (chain), tail (chain) and pomegranate / seed-blade (hand_r) are attached by
# accessory_attach.py. Horns are rigid on the head; the hair down the back rides the head and upper chest.
BATCH["ashmira"] = {**_STD,   # body regenerated at mesh_simplify 0.9 / 25 steps (10.8k tris; 0.95 gave 5.4k and a faceted face)
    "joints": _hum((1.07, 1.14, 1.22, 1.34, 1.51, 1.56, 1.82), (0.13, 1.41),
                   ((0.225, 1.16), (0.26, 0.94), (0.27, 0.83)), ((-0.23, 1.16), (-0.27, 0.94), (-0.275, 0.83)),
                   (0.08, 1.00), ((0.125, 0.635), (-0.12, 0.635)), ((0.12, 0.125), (-0.12, 0.125)), ((0.13, -0.12, 0.02), (-0.13, -0.12, 0.02))),
    "rigid": [("Head", lambda p: p.z > 1.62 and abs(p.x) > 0.09)],   # the ram horns
    "blend": [("spine_03", 0.5, lambda p: p.y > 0.04 and 1.36 < p.z < 1.50)],   # hair ends on the upper back
    "fill_max": 3.0, "fan_fill": True,
    "glow_hue": (400, 400)}
# ---- Remodels 2026-12-03 (owner picks from their portraits: Brega B, Holt B, Barley A, Odo A), separate-parts builds:
# base body from fal nano-banana (portrait as reference) -> TRELLIS at simplify 0.9 / 25 steps (L131); accessories are
# their own TRELLIS meshes attached by accessory_attach.py (sources in artgen/sources/<id>). Joints read off the
# cleaned bodies' cross-sections.
_LIB_TILT = (("spine_01", 5.8), ("spine_02", 1.3), ("spine_03", -13.0), ("neck", 16.8), ("head", 1.7))
def _libspine(h, y0, x=0.0, pelvis=0.0):
    """Trunk joints at heights h = (pelvis, spine_01, spine_02, spine_03, neck, head, head_top) laid so each bone leans
    like the clip library's skeleton (ubc_anims.glb; tilt toward the front = -y). A rest far from the library's bends
    the shared clips differently through RigExtras' per-bone re-expression: an upright neck pitched Nettle's head into
    his chest (2026-12-03). pelvis = the pelvis bone's own lean: the library's is 16.4; 0 (the old default, kept for the
    heroes already built on it) sinks the lying clips through the floor (L065; Ashmira's Death01, 2026-12-10)."""
    import math
    names = ("pelvis", "spine_01", "spine_02", "spine_03", "neck", "head", "head_top")
    J = {"pelvis": (x, y0 + (h[1] - h[0]) * math.tan(math.radians(pelvis)), h[0]), "spine_01": (x, y0, h[1])}
    y = y0
    for (bone, tilt), nxt, z0, z1 in zip(_LIB_TILT, names[2:], h[1:], h[2:]):
        y -= (z1 - z0) * math.tan(math.radians(tilt)); J[nxt] = (x, y, z1)
    return J
def _limbs(sh, el, wr, he, hip, kn, an, toe):
    """Mirrored limb joints (left side given, +x): each (x, z) or (x, y, z)."""
    m = lambda p: (-p[0],) + tuple(p[1:])
    J = {}
    for k, p in (("shoulder", sh), ("elbow", el), ("wrist", wr), ("handend", he), ("hip", hip), ("knee", kn), ("ankle", an), ("toe", toe)):
        J[k + "_l"] = p; J[k + "_r"] = m(p)
    return J
BATCH["brega"] = {**_STD, "max_tris": 11000, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.85, 0.97, 1.10, 1.24, 1.45, 1.55, 1.85), 0.03),
               **_limbs((0.29, 1.36), (0.42, 0.06, 1.05), (0.46, -0.07, 0.88), (0.47, -0.06, 0.75),
                        (0.13, 0.80), (0.24, 0.45), (0.27, 0.13), (0.33, -0.25, 0.03))},
    "rigid": [("Head", lambda p: p.z > 1.56 and abs(p.x) < 0.2)],   # the bucket helm and the beard inside it
    "glow_hue": (400, 400)}
BATCH["holt"] = {**_STD, "max_tris": 9800, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.92, 1.03, 1.16, 1.30, 1.52, 1.60, 1.85), -0.02),
               **_limbs((0.30, 1.45), (0.48, 1.08), (0.52, 0.82), (0.57, 0.68),
                        (0.14, 0.86), (0.20, 0.47), (0.27, 0.14), (0.33, -0.22, 0.03))},
    "rigid": [("Head", lambda p: p.z > 1.66 and abs(p.x) < 0.3),   # the pot helmet
              # the claws hang beside the thighs in the generated pose: bone heat gave their tips to the legs
              ("hand_l", lambda p: p.x > 0.44 and 0.56 < p.z < 0.86), ("hand_r", lambda p: p.x < -0.44 and 0.56 < p.z < 0.86)],
    # (2026-12-04) the body is generated without his fur mantle (holt_body2.glb): the mantle is a separate rigid item
    "glow_hue": (400, 400)}
BATCH["barley"] = {**_STD, "max_tris": 9200, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.90, 1.00, 1.12, 1.27, 1.52, 1.60, 1.85), 0.0),
               **_limbs((0.24, 1.45), (0.40, 1.12), (0.42, 0.90), (0.42, 0.79),
                        (0.11, 0.84), (0.18, 0.45), (0.21, 0.12), (0.26, -0.20, 0.03))},
    "glow_hue": (400, 400)}
BATCH["odo"] = {**_STD, "max_tris": 9200, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.66, 0.80, 0.97, 1.15, 1.40, 1.48, 1.85), 0.04),
               **_limbs((0.30, 1.32), (0.48, 1.05), (0.50, 0.80), (0.48, 0.67),
                        (0.17, 0.58), (0.27, 0.32), (0.29, 0.12), (0.34, -0.20, 0.03))},
    # the fingers hang beside the thighs in the generated pose: bone heat gave their tips to the legs
    "rigid": [("hand_l", lambda p: p.x > 0.44 and 0.5 < p.z < 0.88), ("hand_r", lambda p: p.x < -0.44 and 0.5 < p.z < 0.88),
              # the wrist wraps just above (bone heat gave them to the thighs: they came loose in Death01, run 47257375069)
              ("lowerarm_l", lambda p: p.x > 0.44 and 0.88 <= p.z < 0.98), ("lowerarm_r", lambda p: p.x < -0.44 and 0.88 <= p.z < 0.98),
              # the frog hood's capelet over the shoulders rides the chest (on the upper arms it stretched into a flat panel in
              # Punch_Cross); the shoulder tops under it go with it
              ("spine_03", lambda p: 1.30 < p.z < 1.48 and abs(p.x) > 0.24)],
    "glow_hue": (400, 400)}
LANDMARKS.update(BATCH)
# ---- Remodel wave 1 (2026-12-04, owner picks: Hask B, Pell A, Ysolde A, Wren A, Kettle A, Mira A; REMODEL_PROGRAMME.md),
# separate-parts builds like the 12-03 remodels. Joints read off i3d_xsec.py cross-sections of the cleaned bodies (front = -y).
BATCH["hask"] = {**_STD, "max_tris": 10500, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.86, 0.98, 1.10, 1.24, 1.50, 1.60, 1.85), 0.0),
               **_limbs((0.28, 1.38), (0.40, 1.04), (0.41, 0.88), (0.41, 0.74),
                        (0.13, 0.82), (0.19, 0.46), (0.23, 0.12), (0.28, -0.16, 0.03))},
    "rigid": [("Head", lambda p: p.z > 1.58 and abs(p.x) < 0.2),   # the great helm with the face inside it
              # the gauntlets rest on the hip plates in the generated pose (one surface there): bone heat stretched the
              # plates up with the arm in Sword_Attack / Hit_Kneel / Interact, so the hands and wrists go 100% to their bones
              ("hand_l", lambda p: p.x > 0.33 and 0.70 < p.z < 0.90), ("hand_r", lambda p: p.x < -0.33 and 0.70 < p.z < 0.90),
              ("lowerarm_l", lambda p: p.x > 0.31 and 0.90 <= p.z < 1.00), ("lowerarm_r", lambda p: p.x < -0.31 and 0.90 <= p.z < 1.00)],
    "glow_hue": (400, 400)}
BATCH["pell"] = {**_STD, "max_tris": 9500, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.70, 0.82, 0.98, 1.16, 1.44, 1.52, 1.85), 0.0),
               **_limbs((0.17, 1.40), (0.30, 1.08), (0.38, 0.86), (0.42, 0.72),
                        (0.11, 0.66), (0.15, 0.36), (0.18, 0.12), (0.23, -0.23, 0.03))},
    "rigid": [("Head", lambda p: p.z > 1.66)],   # the candle crown
    "glow_hue": (25, 55), "glow_sv": (110, 215)}   # the candle flames
# Ysolde's TRELLIS body faced +Y: i3d_prep turns it 180 degrees (I3D_TURN, build_remodels_w1.sh; L048); joints read after the turn
BATCH["ysolde"] = {**_STD, "max_tris": 11000, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.92, 1.02, 1.14, 1.28, 1.54, 1.60, 1.85), -0.03),
               **_limbs((0.17, 1.40), (0.29, 1.10), (0.355, 0.94), (0.35, 0.82),
                        (0.11, 0.86), (0.19, 0.46), (0.25, 0.08, 0.12), (0.30, -0.10, 0.03))},
    # bone heat gave the jaw, chin and the ends of her bob to the clavicles (74% of 1.45-1.62 m): the face stayed with the
    # shoulders and her head read tipped back in every idle. Head and hair above the chin go 100% to Head
    "rigid": [("Head", lambda p: p.z > 1.58 and abs(p.x) < 0.2),
              # the two skirt tails behind her are loose sheets (separate pieces at y +0.2): bone heat put them on the hands and
              # they flew round her as dark shards; they ride the pelvis
              ("pelvis", lambda p: 0.36 < p.z < 0.60 and abs(p.x) < 0.12 and p.y > 0.12),
              # the skirt's side edges (0.56-0.80 m) were nearest the hand bones: bone heat gave them to the hands and they rode
              # the fists as floating shards (309 and 150 vertices); the skirt sides go to the pelvis
              ("pelvis", lambda p: 0.56 < p.z < 0.80 and 0.18 < abs(p.x) < 0.32)],
    # her bodice front and back were 43% on the clavicles: the idles roll the shoulders back and pulled the chest with them
    # (an arched back). The chest goes 70% to spine_03, graded in from the waist; the jaw and bob ends below the rigid head
    # are graded onto Head (hard edges at 1.18 and 1.55 m stretched into bands in Sword_Attack, 1558 cm2)
    "blend": [("spine_03", (lambda p: 0.7 * min(1.0, max(0.0, (p.z - 1.08) / 0.16))), lambda p: 1.08 < p.z < 1.44 and abs(p.x) < 0.14),
              ("Head", (lambda p: min(1.0, max(0.0, (p.z - 1.48) / 0.10))), lambda p: 1.48 < p.z <= 1.58 and abs(p.x) < 0.2)],
    "glow_hue": (400, 400)}
BATCH["wren"] = {**_STD, "max_tris": 9000, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.94, 1.04, 1.16, 1.30, 1.50, 1.58, 1.85), 0.0),
               **_limbs((0.19, 1.40), (0.33, 1.10), (0.43, 0.90), (0.46, 0.79),
                        (0.11, 0.88), (0.17, 0.48), (0.23, 0.12), (0.28, -0.22, 0.03))},
    # the habit hangs from the hips to mid-calf: half its weight on the pelvis so it does not split with the legs
    "blend": [("pelvis", 0.6, lambda p: 0.26 < p.z < 0.88 and abs(p.x) < 0.33)],
    # the hem underside joins the boot tops (one surface): it stretched into a sheet from the hem to the forward boot in
    # Jog_Fwd_Loop, so the downward faces there are dropped and the habit hangs free of the boots
    # the face and veil front on the clavicles the same way (65%): the face goes 100% to Head; the hood falling over the
    # shoulders stays with them
    "rigid": [("Head", lambda p: (p.z > 1.62) or (p.z > 1.50 and abs(p.x) < 0.11 and p.y < -0.02))],
    "trim_faces": [lambda c, n: 0.18 < c.z < 0.32 and n.z < -0.4],
    "glow_hue": (400, 400)}
BATCH["kettle"] = {**_STD, "max_tris": 9200, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.94, 1.04, 1.16, 1.30, 1.46, 1.53, 1.85), 0.03),
               **_limbs((0.18, 1.40), (0.25, 1.12), (0.29, 0.90), (0.31, 0.76),
                        (0.12, 0.86), (0.17, 0.48), (0.19, 0.12), (0.24, -0.16, 0.03))},
    "rigid": [("Head", lambda p: p.z > 1.62 and abs(p.x) < 0.25)],   # the top hat (tilted to his left)
    # the coat tails front and back share weight with the pelvis (the legs stay on the legs)
    # the long coat is one surface from the hips to the knees, bridging both thighs: a share on the pelvis graded from 0.75 at
    # the hips to 0 at the hem (constant shares tore 2600 cm2 in Jog / Hit_Kneel / Death01; graded: 169)
    "blend": [("pelvis", (lambda p: 0.75 * min(1.0, max(0.0, (p.z - 0.46) / 0.30))), lambda p: 0.46 < p.z < 0.90 and abs(p.x) < 0.33)],
    "trim_faces": [lambda c, n: 0.40 < c.z < 0.56 and n.z < -0.4],   # the coat hem underside joined to the trousers
    "glow_hue": (400, 400)}
BATCH["mira"] = {**_STD, "max_tris": 9000, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.92, 1.02, 1.14, 1.28, 1.52, 1.58, 1.85), -0.03),
               **_limbs((0.17, 1.40), (0.31, 1.12), (0.37, 0.94), (0.38, 0.81),
                        (0.11, 0.86), (0.20, 0.46), (0.24, 0.12), (0.30, -0.24, 0.03))},
    # the coat skirt the same way as Kettle's (graded 0.6 -> 0 toward the hem; front/back panels alone tore 1300 cm2 at the knee)
    "blend": [("pelvis", (lambda p: 0.6 * min(1.0, max(0.0, (p.z - 0.44) / 0.30))), lambda p: 0.44 < p.z < 0.88 and abs(p.x) < 0.36)],
    "trim_faces": [lambda c, n: 0.42 < c.z < 0.54 and n.z < -0.4],   # the coat hem underside joined to the trousers
    "glow_hue": (400, 400)}
LANDMARKS.update(BATCH)
# ---- Remodel wave R1 (repairs, 2026-12-04, owner picks: Wenna A, Fennick A, Lune B, Marrow A, Astrid B, Caspian A).
# Their 11-28 portrait re-rigs tore in stage 14's real build (run 47431487172, owner pulled #80 / #82): the shell, rocket
# pack, feather mantle, pillar, wings and trident were fused into the body. Now separate parts (accessory_attach), and these
# entries replace the 11-28 ones above. Joints read off front grids and i3d_xsec.py cross-sections (front = -y).
# max_tris: body + parts land inside the rarity band (MODEL_STANDARD 5a: Rare 12-15k, Epic 15-19k triangles).
_grade = lambda z0, z1, s=1.0: (lambda p: s * min(1.0, max(0.0, (p.z - z0) / (z1 - z0))))
# Wenna's first R1 body had her arms pressed to her sides (one surface from 0.6 to 1.0 m: the flanks tore 7700 cm2 in
# Sword_Attack); her body was generated again in an A-pose with the arms clear (wenna_body_prompt.txt)
# Wenna v3: signed distance past her wrist plane (normal = elbow -> wrist), side 1 = left (+x), -1 = right
def _wristd(p, side, el=(0.63, -0.06, 1.29), wr=(0.72, -0.12, 1.17)):
    d = (wr[0] - el[0], wr[1] - el[1], wr[2] - el[2]); n = (d[0] ** 2 + d[1] ** 2 + d[2] ** 2) ** 0.5
    if p.x * side < 0.45 or p.z < 0.9: return -1.0   # the arm only (the outer thigh is past the plane too)
    return ((p.x * side - wr[0]) * d[0] + (p.y - wr[1]) * d[1] + (p.z - wr[2]) * d[2]) / n
BATCH["wenna"] = {**_STD, "max_tris": 13200, "arm_reach": None, "fill_max": 3.0, "fan_fill": True, "cap_split_arms": True, "min_island": 40, "min_island_hands": True,
    # body v4 (r1b, 2026-12-05): a strict T-pose with closed fists in line with the forearms, through the P0 solidify step
    # (p0_part.mjs) before rigging. v2 (open hands, hanging thumbs) flapped at the elbows (L242); v3 (A-pose, arms reaching
    # forward, fists fused to the forearms) tore at the wrists in Sword_Attack and Jog (L244, three reviews). Her own carapace
    # is part of the body. Joints from i3d_xsec: arms level at z 1.33, fists x 0.93-1.11.
    "joints": {**_libspine((0.60, 0.74, 0.92, 1.12, 1.48, 1.58, 1.85), 0.05),
               **_limbs((0.42, -0.04, 1.36), (0.68, -0.05, 1.34), (0.92, -0.06, 1.32), (1.08, -0.06, 1.30),
                        (0.20, 0.56), (0.34, 0.30), (0.40, 0.10), (0.45, -0.20, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.94), ("hand_r", lambda p: p.x < -0.94), ("Head", lambda p: p.z > 1.62 and abs(p.x) < 0.36)],
    "blend": [("Head", _grade(1.52, 1.62), lambda p: 1.52 < p.z <= 1.62 and abs(p.x) < 0.25),
              ("hand_l", (lambda p: min(1.0, max(0.0, (p.x - 0.88) / 0.06))), lambda p: 0.88 < p.x <= 0.94),
              ("hand_r", (lambda p: min(1.0, max(0.0, (-p.x - 0.88) / 0.06))), lambda p: -0.94 <= p.x < -0.88)],
    "glow_hue": (400, 400)}
BATCH["fennick"] = {**_STD, "max_tris": 10600, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.68, 0.78, 0.92, 1.08, 1.38, 1.45, 1.85), 0.05),
               **_limbs((0.17, 1.36), (0.32, 1.10), (0.40, 0.92), (0.43, 0.82),
                        (0.10, 0.66), (0.15, 0.34), (0.17, 0.10), (0.22, -0.15, 0.02)),
               # his right hand is held out palm up, forward of the hip
               "elbow_r": (-0.30, 0.0, 1.10), "wrist_r": (-0.40, -0.18, 1.00), "handend_r": (-0.46, -0.24, 0.99)},
    "rigid": [("Head", lambda p: p.z > 1.50 and abs(p.x) < 0.30)],   # big head, ears, goggles
    "blend": [("Head", _grade(1.42, 1.50), lambda p: 1.42 < p.z <= 1.50 and abs(p.x) < 0.20)],
    "glow_hue": (400, 400)}
# Lune's knee-length robe, fused into the body, tore into strips on cape chains in the real build (47477243567, L018):
# her body was generated again in a T-pose with the robe cut at the hips into a tunic over trousers, and the robe skirt is
# its own procedural cloth ring on skirt chains (accessory_attach --skirt, the gown-wave method)
BATCH["lune"] = {**_STD, "max_tris": 13600, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.92, 1.02, 1.14, 1.28, 1.52, 1.60, 1.85), 0.0),
               **_limbs((0.20, 1.47), (0.48, 1.45), (0.75, 1.44), (0.85, 1.43),
                        (0.10, 0.82), (0.14, 0.44), (0.17, 0.10), (0.25, -0.18, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.74), ("hand_r", lambda p: p.x < -0.74), ("Head", lambda p: p.z > 1.60)],
    "blend": [("Head", _grade(1.52, 1.60), lambda p: 1.52 < p.z <= 1.60 and abs(p.x) < 0.18),
              # the tunic hem (0.86-1.0 m) graded onto the pelvis so it does not split over the thighs
              ("pelvis", _grade(0.86, 1.00, 0.6), lambda p: 0.86 < p.z < 1.02 and abs(p.x) < 0.25)],
    "glow_hue": (400, 400)}
# --- gown wave G1 (2026-12-05): T-pose bodies through P0 with the skirt cut at the hips; the skirt is a cloth ring on skirt chains
# (accessory_attach --skirt, as Lune). P0 rules: no tearing, arm_reach None, hands rigid past the wrist with a short grade.
BATCH["liora"] = {**_STD, "max_tris": 12500, "arm_reach": None, "tear": 99.0, "fill_holes": False, "split_limbs": False, "fists": (0.755, 1.385),
    "joints": {**_libspine((0.98, 1.08, 1.20, 1.32, 1.52, 1.60, 1.85), 0.0),
               **_limbs((0.17, 1.42), (0.42, 1.40), (0.68, 1.39), (0.80, 1.38),
                        (0.09, 0.92), (0.11, 0.50), (0.12, 0.08), (0.13, -0.15, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.70), ("hand_r", lambda p: p.x < -0.70), ("Head", lambda p: p.z > 1.60)],
    "blend": [("Head", _grade(1.52, 1.60), lambda p: 1.52 < p.z <= 1.60 and abs(p.x) < 0.16),
              ("hand_l", (lambda p: min(1.0, max(0.0, (p.x - 0.64) / 0.06))), lambda p: 0.64 < p.x <= 0.70),
              ("hand_r", (lambda p: min(1.0, max(0.0, (-p.x - 0.64) / 0.06))), lambda p: -0.70 <= p.x < -0.64),
              # the short tunic hem (0.86-1.0 m) graded onto the pelvis so it does not split over the thighs
              ("pelvis", _grade(0.86, 1.00, 0.6), lambda p: 0.86 < p.z < 1.02 and abs(p.x) < 0.22)],
    "glow_hue": (400, 400)}
def _ramp(z0, z1):
    """Share that rises from 0 at height z0 to 1 at z1 (z0 above z1: rises downward)."""
    return lambda p: min(1.0, max(0.0, (p.z - z0) / (z1 - z0)))
def _ss(t): t = min(1.0, max(0.0, t)); return t * t * (3 - 2 * t)
def _elbow(p): return math.sqrt(((abs(p.x) - 0.452) * 0.86) ** 2 + (p.y - 0.042) ** 2 + (p.z - 1.442) ** 2) < 0.058   # Aurelia: the cloth ball in her elbows
def _athigh(p):   # Aurelia: inside her tassets; toward the hip the thigh is narrower and nearer the middle, the tassets close in
    t = _ss((p.z - 0.86) / 0.08); return ((abs(p.x) - 0.126 + 0.024 * t) / (0.104 - 0.004 * t)) ** 2 + ((p.y - 0.005) / 0.110) ** 2 < 1.0
BATCH["aurelia"] = {**_STD, "max_tris": 13600, "arm_reach": None, "tear": 99.0, "fill_holes": False, "split_limbs": False, "keep_detail": (lambda p: p.z > 1.30 and (abs(p.x) > 0.66 or _elbow(p))),
    # joints in the middle of the mesh (cross-sections, 2026-12-11); the pelvis leans as the library's (16.4 degrees)
    "joints": {**_libspine((1.00, 1.11, 1.22, 1.34, 1.55, 1.63, 1.85), 0.0, pelvis=16.4),
               **_limbs((0.18, 0.02, 1.475), (0.44, 0.045, 1.445), (0.70, 0.015, 1.44), (0.85, 0.015, 1.445),
                        (0.115, 0.01, 0.97), (0.165, 0.03, 0.49), (0.205, 0.04, 0.10), (0.25, -0.13, 0.05))},
    "rigid": [("hand_l", lambda p: p.x > 0.725), ("hand_r", lambda p: p.x < -0.725), ("Head", lambda p: p.z > 1.64 and abs(p.x) < 0.112)],
    # the breastplate is its own closed shell: bone heat cannot see the spine from it and gave it to the arms, head and thighs
    "blend": [(n_, f_, lambda p: 0.98 < p.z < 1.53 and abs(p.x) < (0.34 if p.z < 1.20 else 0.16 if p.z < 1.36 else 0.12)) for n_, f_ in
              (("spine_02", lambda p: 1.0), ("spine_03", _ramp(1.22, 1.36)), ("spine_01", _ramp(1.29, 1.18)), ("pelvis", _ramp(1.20, 1.12)))] + [
              # the thighs are tubes inside the tassets (their cross-section is an ellipse): each turns with its leg up to the hip
              ("thigh_l", (lambda p: 1.0), lambda p: 0.57 < p.z < 0.98 and p.x > 0.0 and _athigh(p)), ("thigh_r", (lambda p: 1.0), lambda p: 0.57 < p.z < 0.98 and p.x < 0.0 and _athigh(p)),
              ("pelvis", _ramp(0.86, 1.00), lambda p: 0.86 < p.z < 0.98 and _athigh(p)),
              # tassets: plates hung from the belt; half with the leg below the first lame (a lunge drove the thigh through them)
              ("thigh_l", (lambda p: 1.0), lambda p: 0.80 < p.z < 1.13 and p.x >= 0.06 and p.x < 0.34 and not _athigh(p)), ("thigh_r", (lambda p: 1.0), lambda p: 0.80 < p.z < 1.13 and p.x <= -0.06 and p.x > -0.34 and not _athigh(p)),
              ("pelvis", (lambda p: 1.0 - (0.45) * (1.0 - _ss((p.z - 0.83) / 0.30))), lambda p: 0.80 < p.z < 1.13 and 0.06 <= abs(p.x) < 0.34 and not _athigh(p)),
              ("pelvis", (lambda p: 1.0), lambda p: 0.80 < p.z < 1.13 and ((abs(p.x) < 0.06 and not _athigh(p)) or (p.y < -0.085 and abs(p.x) < 0.095 and p.z > 0.89) or (p.y > 0.095 and abs(p.x) < 0.10 + 0.13 * (1.13 - p.z) and p.z > 0.97))),
              # shoulder plates: the round cup half with the arm, the tall guard beside the neck on collarbone and chest
              *[(n_, (lambda p, w_=w_: w_), (lambda p, q_=q_: 0.175 < q_ * p.x < 0.36 and p.z > 1.43 and math.hypot(p.y - 0.025, p.z - 1.465) > 0.074)) for q_, d_ in ((1, "l"), (-1, "r")) for n_, w_ in (("upperarm_" + d_, 1.0), ("clavicle_" + d_, 0.45))],
              *[(n_, (lambda p, w_=w_: w_), (lambda p, q_=q_: 0.112 < q_ * p.x <= 0.175 and p.z > 1.51)) for q_, d_ in ((1, "l"), (-1, "r")) for n_, w_ in (("clavicle_" + d_, 1.0), ("spine_03", 0.5))],
              # armpit: arm and collarbone give way to the chest over 8 cm instead of at one edge
              *[(n_, (lambda p, w_=w_: w_), (lambda p, q_=q_: 0.12 < q_ * p.x < 0.215 and 1.34 < p.z <= 1.54 and math.hypot(p.y - 0.025, p.z - 1.465) < 0.088)) for q_, d_ in ((1, "l"), (-1, "r")) for n_, w_ in (("upperarm_" + d_, 1.0), ("clavicle_" + d_, 0.35))],
              ("spine_03", (lambda p: 1.0 - _ss((abs(p.x) - 0.12) / 0.085)), lambda p: 0.12 < abs(p.x) < 0.215 and 1.34 < p.z <= 1.54 and math.hypot(p.y - 0.025, p.z - 1.465) < 0.088),
              # throat: chest, neck, head over 12 cm
              ("spine_03", (lambda p: 1.0), lambda p: 1.50 < p.z <= 1.64 and abs(p.x) < 0.112), ("neck_01", _ramp(1.50, 1.56), lambda p: 1.50 < p.z <= 1.64 and abs(p.x) < 0.112),
              ("Head", _ramp(1.56, 1.64), lambda p: 1.56 < p.z <= 1.64 and abs(p.x) < 0.112),
              ("hand_l", (lambda p: min(1.0, max(0.0, (p.x - 0.67) / 0.055))), lambda p: 0.64 < p.x <= 0.725),
              ("hand_r", (lambda p: min(1.0, max(0.0, (-p.x - 0.67) / 0.055))), lambda p: -0.725 <= p.x < -0.64),
              # elbow ball: half with the upper arm, half with the forearm, so it stays in the joint
              *[(n_, (lambda p, w_=w_: w_), (lambda p, q_=q_: q_ * p.x > 0 and _elbow(p))) for q_, d_ in ((1, "l"), (-1, "r")) for n_, w_ in (("upperarm_" + d_, 1.0), ("lowerarm_" + d_, 0.5))]],
    "smooth": [(lambda p: 0.80 < p.z < 1.18 and not _athigh(p), 6, 0.04), (lambda p: 0.80 < p.z < 1.05 and _athigh(p), 4, 0.02), (lambda p: 0.36 < p.z < 0.62, 6, 0.03), (lambda p: 0.12 < abs(p.x) < 0.40 and p.z > 1.30, 8, 0.045)],
    "glow_hue": (400, 400)}
BATCH["imogen"] = {**_STD, "max_tris": 12500, "arm_reach": None, "tear": 99.0, "fill_holes": False, "split_limbs": False, "keep_detail": (lambda p: 1.57 < p.z < 1.80 and abs(p.x) < 0.095 and p.y < 0.02), "fists": (0.74, 1.375),
    "joints": {**_libspine((1.00, 1.10, 1.22, 1.34, 1.56, 1.64, 1.85), 0.0),
               **_limbs((0.17, 1.50), (0.42, 1.44), (0.66, 1.39), (0.80, 1.36),
                        (0.09, 0.95), (0.20, 0.52), (0.30, 0.10), (0.32, -0.15, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.68), ("hand_r", lambda p: p.x < -0.68), ("Head", lambda p: p.z > 1.64)],
    "blend": [("Head", _grade(1.56, 1.64), lambda p: 1.56 < p.z <= 1.64 and abs(p.x) < 0.16),
              ("hand_l", (lambda p: min(1.0, max(0.0, (p.x - 0.62) / 0.06))), lambda p: 0.62 < p.x <= 0.68),
              ("hand_r", (lambda p: min(1.0, max(0.0, (-p.x - 0.62) / 0.06))), lambda p: -0.68 <= p.x < -0.62),
              ("pelvis", _grade(0.95, 1.05, 0.6), lambda p: 0.95 < p.z < 1.07 and abs(p.x) < 0.22)],
    "glow_hue": (400, 400)}
BATCH["lyra"] = {**_STD, "max_tris": 12500, "arm_reach": None, "tear": 99.0, "fill_holes": False, "split_limbs": False,
    "joints": {**_libspine((0.97, 1.07, 1.19, 1.31, 1.55, 1.62, 1.85), 0.0),
               **_limbs((0.18, 1.46), (0.44, 1.44), (0.70, 1.43), (0.82, 1.42),
                        (0.09, 0.90), (0.13, 0.48), (0.16, 0.08), (0.18, -0.15, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.72), ("hand_r", lambda p: p.x < -0.72), ("Head", lambda p: p.z > 1.62)],
    "blend": [("Head", _grade(1.55, 1.62), lambda p: 1.55 < p.z <= 1.62 and abs(p.x) < 0.16),
              ("hand_l", (lambda p: min(1.0, max(0.0, (p.x - 0.66) / 0.06))), lambda p: 0.66 < p.x <= 0.72),
              ("hand_r", (lambda p: min(1.0, max(0.0, (-p.x - 0.66) / 0.06))), lambda p: -0.72 <= p.x < -0.66),
              ("pelvis", _grade(0.84, 1, 0.6), lambda p: 0.84 < p.z < 1.02 and abs(p.x) < 0.24)],
    "glow_hue": (400, 400)}
BATCH["marrow"] = {**_STD, "max_tris": 15000, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.80, 0.92, 1.06, 1.22, 1.56, 1.66, 1.85), 0.0),
               **_limbs((0.30, 1.47), (0.58, 1.38), (0.84, 1.27), (0.93, 1.24),
                        (0.13, 0.74), (0.19, 0.40), (0.22, 0.08), (0.30, -0.18, 0.02))},
    "rigid": [("hand_l", lambda p: p.x > 0.82), ("hand_r", lambda p: p.x < -0.82), ("Head", lambda p: p.z > 1.72 and abs(p.x) < 0.14),
              # the thumbs are their own islands in front of the wrists (x 0.70-0.81): bone heat gave them to the forearms
              # and they floated off the fists; they ride the hands
              ("hand_l", lambda p: 0.68 < p.x <= 0.82 and p.y < -0.11 and 1.22 < p.z < 1.38),
              ("hand_r", lambda p: -0.82 <= p.x < -0.68 and p.y < -0.11 and 1.22 < p.z < 1.38)],
    # the loincloth (0.48-0.95 m) front and back: a pelvis share graded to 0 at the hem, as Kettle's coat (L235)
    "blend": [("pelvis", _grade(0.48, 0.92, 0.6), lambda p: 0.48 < p.z < 0.95 and abs(p.x) < 0.25),
              ("Head", _grade(1.62, 1.72), lambda p: 1.62 < p.z <= 1.72 and abs(p.x) < 0.14)],
    "glow_hue": (8, 45)}
BATCH["astrid"] = {**_STD, "max_tris": 11300, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.94, 1.04, 1.16, 1.30, 1.53, 1.60, 1.85), 0.0),
               **_limbs((0.18, 1.45), (0.28, 1.14), (0.33, 0.96), (0.34, 0.86),
                        (0.10, 0.90), (0.14, 0.48), (0.19, 0.10), (0.26, -0.18, 0.02)),
               # her right arm hangs straight down against the thigh holster (x -0.20..-0.27), not mirrored from the left
               "elbow_r": (-0.21, 1.14), "wrist_r": (-0.235, 0.97), "handend_r": (-0.24, 0.86)},
    # hands rigid: the right one lies on the holster (one surface from 0.82 to 0.98 m), so it is picked by distance
    "rigid": [("hand_l", lambda p: p.x > 0.27 and 0.80 < p.z < 0.98), ("hand_r", _near((-0.235, -0.07, 0.90), 0.065)),
              ("Head", lambda p: p.z > 1.62 and abs(p.x) < 0.2)],
    "blend": [("Head", _grade(1.52, 1.62), lambda p: 1.52 < p.z <= 1.62 and abs(p.x) < 0.15)],
    "glow_hue": (400, 400)}
BATCH["caspian"] = {**_STD, "max_tris": 14300, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.62, 0.74, 0.90, 1.06, 1.26, 1.34, 1.85), 0.0),
               **_limbs((0.30, 1.18), (0.40, 0.95), (0.42, 0.78), (0.42, 0.66),
                        (0.12, 0.62), (0.20, 0.38), (0.22, 0.12), (0.28, -0.18, 0.02))},
    # the brass helmet with its corals is one rigid piece on Head (the 11-28 rig let the corals tear)
    "rigid": [("Head", lambda p: p.z > 1.32 and abs(p.x) < 0.34)],
    # the neck ring under the helmet stretched in head turns (Spell_Simple, Jog): graded onto Head over the corselet top
    "blend": [("Head", _grade(1.12, 1.32, 0.8), lambda p: 1.12 < p.z <= 1.32 and abs(p.x) < 0.26)],
    "glow_hue": (400, 400)}
LANDMARKS.update(BATCH)
