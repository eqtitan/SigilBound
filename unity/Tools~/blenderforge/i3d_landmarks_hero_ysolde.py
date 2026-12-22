"""Ysolde's rig landmarks for the TRELLIS-2 rebuild (regen-a chain heroes, 2026-12-18). Loaded by i3d_rig.py after the older
tables, so this entry replaces BATCH["ysolde"] in i3d_landmarks_portrait.py (the wave-1 body that faced +Y).

This mesh faces -Y as generated: no I3D_TURN. Joints read off cross-sections of the 160k bake source in i3d_prep's frame
(1.85 m, feet at z 0; the 11.5k p0 body has too few vertices for i3d_xsec). Her stance is wide (ankles at x +-0.37) and the
right side of the body sits about 2 cm further out than the left, so the arms and legs are given per side, not mirrored.
Hips are pinned in y: a ray from the front at hip height meets the pointed front flap of the skirt first (L048)."""
from i3d_landmarks_portrait import _STD, _libspine, _near_line


def _ramp(z, z0, z1):
    return min(1.0, max(0.0, (z - z0) / (z1 - z0)))


# the thighs (hip to knee, 9 cm round the bone line): what lies further out between belt and hem is skirt panel
_THIGH_L = _near_line((0.10, 0.0, 0.86), (0.255, 0.02, 0.46), 0.09)
_THIGH_R = _near_line((-0.10, 0.0, 0.86), (-0.285, 0.02, 0.46), 0.09)


def _skirt(p):
    return 0.58 < p.z < 0.84 and abs(p.x) < 0.30 and not _THIGH_L(p) and not _THIGH_R(p)


LANDMARKS = {"ysolde": {**_STD, "max_tris": 11500, "fill_max": 3.0, "fan_fill": True,
    "joints": {**_libspine((0.90, 1.00, 1.12, 1.26, 1.48, 1.56, 1.85), -0.01),
               "shoulder_l": (0.17, 1.39), "shoulder_r": (-0.18, 1.39),
               "elbow_l": (0.275, 1.12), "elbow_r": (-0.29, 1.12),
               "wrist_l": (0.355, 0.93), "wrist_r": (-0.375, 0.93),
               "handend_l": (0.40, -0.04, 0.80), "handend_r": (-0.415, -0.02, 0.80),
               "hip_l": (0.10, 0.0, 0.86), "hip_r": (-0.10, 0.0, 0.86),
               "knee_l": (0.255, 0.46), "knee_r": (-0.285, 0.46),
               "ankle_l": (0.355, 0.05, 0.12), "ankle_r": (-0.38, 0.05, 0.12),
               "toe_l": (0.40, -0.15, 0.03), "toe_r": (-0.415, -0.15, 0.03)},
    # head and hair above the chin ride the Head; the jaw and the bob's lower ends are graded onto it from the neck
    # (wave 1: bone heat left the jaw on the clavicles and the head read tipped back in every idle)
    "rigid": [("Head", lambda p: p.z > 1.58 and abs(p.x) < 0.2)],
    "blend": [("Head", (lambda p: _ramp(p.z, 1.48, 1.58)), lambda p: 1.48 < p.z <= 1.58 and abs(p.x) < 0.2),
              # the bodice: 70% on spine_03 graded in from the waist, so the idles' shoulder roll does not arch her chest
              # graded out across the flanks (|x| 0.11 -> 0.19): a hard |x| < 0.14 edge tore the waist sides in Sword_Attack's lunge
              ("spine_03", (lambda p: 0.7 * _ramp(p.z, 1.08, 1.24) * (1 - _ramp(abs(p.x), 0.11, 0.19))), lambda p: 1.08 < p.z < 1.44 and abs(p.x) < 0.19),
              # the skirt panels (front point, sides, back tails) hang from the belt over both thighs: a pelvis share graded
              # from 0.8 at the belt to 0.3 at the hem so a stride does not split them; the hand zone (|x| > 0.30) stays out (L099);
              # the panels are told from the thighs by distance from the thigh bone lines
              ("pelvis", (lambda p: 0.3 + 0.5 * _ramp(p.z, 0.62, 0.84)), _skirt)],
    "glow_hue": (400, 400)}}
