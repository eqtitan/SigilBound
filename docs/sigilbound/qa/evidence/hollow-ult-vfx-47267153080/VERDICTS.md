# PR #91 final visual verdicts: build 47267153080 (aaa/hollow-ult-vfx 881fe6cc)

Re-run after the fixes from build 47252136329 (see `../hollow-ult-vfx-47252136329/VERDICTS.md`). Smoke: SUCCESS, including the SBULT gate.
Smoke tour at 1280x720, High tier, the pre-#87 battle camera.

Files:
- `sheet-<hero>.jpg`: before (top) and after (bottom), each at start, contact (+3 frames), late (+36) and gone (+66). "not reached" means the recording ended first.
- `azura-zoom.jpg`, `hollow-eyes.jpg`, `hollow-death-fade.jpg`: close-ups.
- `sheet-titan.jpg` (tour pair) and `titan-molten-tour.jpg` (main tour).

Caveat on the pairs: the "before" pass of each hero still played the idle loop in place of its ultimate clip, even after the warm-ups. Its contact therefore comes earlier, so for Vex, Morwenna, Ignis and Azura the before and after contact stills are not the same moment. The "after" timing is the real game. This is a fault in the capture tool, not in the effects (brain L144).

## SBULT gate (after look)
| Hero | Act | Contact | Bursts | First burst |
|---|---|---|---|---|
| Lumen | 9 | 33 | 3 | 33 |
| Vex | 9 | 53 | 2 | 53 |
| Ulfgar | 49 | 91 | 2 | 91 |
| Morwenna | 9 | 50 | 1 | 50 |
| Ignis | 9 | 50 | 2 | 50 |
| Azura | 9 | 28 | 1 | 28 |
| Seraphine (support, no contact beat) | 9 | - | 1 | 38 |

## Per ultimate
| Ultimate (hero, element) | Before | After | Verdict |
|---|---|---|---|
| Dawnbreak (Lumen, Light) | gold area flood, white flash | gold burst and column on both targets at contact | PASS |
| Crown of Ruin (Vex, Shadow) | one big pink-white blob over both | a violet burst and column on each target at contact | PASS |
| Avalanche (Ulfgar, Gale) | faint white sparks | clear green burst and column on both targets | PASS |
| Drown in Dark (Morwenna, Shadow) | white-violet blob, black smoke left on the floor | violet impact and column, no black ink | PASS |
| Firestorm Rite (Ignis, Flame) | gold-orange ground flood | orange bursts on both targets | PASS |
| Abyssal Spear (Azura, Tide) | thin white spike | a blue glow round the target with a pale core (`azura-zoom.jpg`); was icy white in build 47252136329 | PASS (fixed) |
| Requiem (Seraphine, Light, support) | nothing | a white-gold flash on her with "Turn Meter +35%", then her gold sigil ring | PASS (fixed; was FAIL) |

## Per element
- Light: PASS (gold; Seraphine's support burst is softer, as intended).
- Shadow: PASS (violet on both; no grey and no black ink).
- Gale: PASS (green).
- Flame: PASS (orange).
- Tide: PASS (blue). It is still the palest element because its core colour is near white, but it no longer reads white.

## Hollows
- Outline: PASS. One crimson line round each figure. In the "before" look, inner piece lines cut across the body (`hollow-eyes.jpg`).
- Body: PASS. A dark violet that still shows each hero's design.
- Eyes: IMPROVED, STILL WEAK. A small red dot is visible on a Hollow facing the camera. At 1280x720 it is not yet a sure read on every figure, and a figure turned away shows none (`hollow-eyes.jpg`). Next step if the owner wants more: a brighter, larger eye with a small bloom, checked at #87's 2000x923 camera.
- Death fade: PASS. The Hollow Azura kills is in its death pose at +36 frames. At +66 it is gone, with a few violet embers. In the "before" look the body still lies there (`hollow-death-fade.jpg`).
- No stray debris: PASS. Nothing is left on the ground at "gone" in the after look.

## Titan
- Look: PASS (`titan-molten-tour.jpg`, main tour). The seams are white-hot at the core with orange-red edges and a soft glow.
- Tour pair: NOT MATCHED. At the same game frame, the two shots had different camera framing (the Titan's camera move does not follow the fixed capture rate), so `sheet-titan.jpg` shows the head in "before" and only the sky in "after". The before/after comparison is from build 47252136329's captures.

## Not covered here
- The Low tier and a phone. This tour runs on High at 1280x720. The stencil outline on Low (render scale 0.6) still needs a look on a phone build.
- #87's battle camera. This build is the PR branch alone.
