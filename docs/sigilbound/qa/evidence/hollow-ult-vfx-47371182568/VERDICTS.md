# PR #91 verdicts: build 47371182568 (aaa/hollow-ult-vfx 21e66ff7), the glowing-eyes build

Follows `../hollow-ult-vfx-47267153080/VERDICTS.md`, where the eyes were "improved, still weak" and the tour's Titan pair
did not match. This build adds the owner's choice "bigger glowing eyes first" (each eye is a hot red core with a soft red
halo, pulled toward the camera, faded only for a head turned away) and shoots the tour's Titan pair 20 frames after the
fight's first turn. Smoke: SUCCESS. Smoke tour at 1280x720, High tier (one Low-tier battle), the pre-#87 battle camera.

Files:
- `hollow-eyes-ults.jpg`: the two Hollows at the start of six ultimate fights, before (left) and after (right).
- `hollow-eyes-vex.jpg`: the same for the Crown of Ruin fight, zoomed 3x.
- `hollow-eyes-tour.jpg`: main tour, zoomed 3x: the Low-tier battle (top) and story stage 2-6 at 3x speed on High (bottom).
- `hollow-death-fade.jpg`: the Hollow Azura kills, at contact, +36 and +66 frames.
- `sheet-titan.jpg`: the tour's Titan pair, before and after.

## SBULT gate: PASS
"ok: 7 ultimates, each burst within one frame of its contact (SBULT)". Same numbers as build 47267153080:

| Hero | Act | Contact | Bursts | First burst |
|---|---|---|---|---|
| Lumen | 9 | 33 | 3 | 33 |
| Vex | 9 | 53 | 2 | 53 |
| Ulfgar | 49 | 91 | 2 | 91 |
| Morwenna | 9 | 50 | 1 | 50 |
| Ignis | 9 | 50 | 2 | 50 |
| Azura | 9 | 28 | 1 | 28 |
| Seraphine (support, no contact beat) | 9 | - | 1 | 38 |

The per-ultimate and per-element verdicts from build 47267153080 stand (all PASS); the effects code did not change.

## Hollow eyes: PASS (facing and three-quarter), weaker in profile
- Ultimates tour: all 14 Hollows (two in each of the 7 fights) show a clear red glow on the face, on the one facing the
  camera and on the one turned three-quarter. In the "before" look none shows an eye (`hollow-eyes-ults.jpg`,
  `hollow-eyes-vex.jpg`). The glow stays red; it does not wash out to pink or white.
- Low tier (no bloom): the facing Hollow's eyes read as a red glow; the one in profile shows a faint pink spot at the side
  of the head (`hollow-eyes-tour.jpg`, top).
- Story stage 2-6, High, 3x speed, ~90 px figures mid-attack and turned side-on: the eyes are faint. This is the profile
  fade working as designed (full from three-quarter to the front, 0.87 in profile, gone facing away), on smaller figures.
- Death: the dying Hollow keeps its eyes in the death pose (+36) and they go out with the body; at +66 nothing is left
  (`hollow-death-fade.jpg`).
- Phone landscape (old camera): the name plates sit over the Hollows' heads, so the eyes are hidden there. #87's battle
  camera and plate layout change this; not judged here.

## Titan tour pair: PASS (matched)
Both looks shot 20 frames after the first turn (log: "SBULT titan before turn=51 shot=72", "after turn=44 shot=65"): the
same camera framing and pose. Before: flat yellow-orange seams. After: white-hot seams with orange edges and a soft glow
(`sheet-titan.jpg`).

## Not covered here
- #87's battle camera (2000x923 phone framing). This build is the PR branch alone; `aaa/hollow-ult-vfx-x87b` (PR #91 merged
  with #87) has not been built.
- A real phone and the Low tier's stencil outline at render scale 0.6.
