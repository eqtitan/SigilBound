# Wenna remodel: state after four independent reviews (2026-12-05, art-pipeline session)

Wenna ships main's model. Nothing of the new model is in heroes_hd on aaa/remodel-r1b. All sources, rig rules and tools are committed there.

## Bodies tried (unity/Tools~/artgen/sources/wenna/)
| Body | Pose | Result |
|---|---|---|
| v2 | A-pose, open hands | pale flaps at elbows, thumbs flap (lesson L242) |
| v3 | arms reaching forward, closed fists | wrists tear in Sword_Attack and Jog; three reviews FAIL (L244) |
| v4 | strict T-pose, closed fists, P0-solidified (p0/wenna_body_v4.glb) | arms whole, holes 0; review 4 FAIL on new faults below |

## Review 4 faults on v4 (sheets: scratchpad review_wenna4, may be gone; rebuild with build_remodels_r1.sh wenna)
1. Club against her own body: buried in the carapace in Punch_Enter 2-6 (back), in the neck or shell rim in Jog 2,5,6 and Hit_Head 2, on the beak in Spell_Simple_Enter 1-3 and Spell_Simple_Shoot 5-6, touching the head in Sword_Idle.
2. Arms under the shell rim: a black hollow on the left upper arm in Jog 1,5,6 (back); black wedges where arm meets shell in Sword_Attack 3-4 (back).
3. Sword_Attack 2 (front): the raised right arm reads as a thin stalk behind the shell with a squashed fist.
4. Colours differ from main's model (teal shell, olive skin) but match the card.

## What this means
The remaining faults are her body shape against the shared humanoid clips: a wide carapace and short thick arms. Options, all inside existing rules:
- Per-hero clip overrides (HeroAnim.HdOverrides: Idle, Strike, Run, BigHit, and the new Defeat field in scratchpad wenna_defeat_override.patch) to avoid the clips where the club meets the shell.
- A shorter club (--size wenna_club) or a grip further from the body.
- A smaller, flatter carapace in the body image, with the rim clear of the shoulders, then P0 and the v4 rig entry again.
- Shell rim rigid on spine_03 so the arms slide under it without a hollow.

## Working pieces to keep
- BATCH["wenna"] v4 entry in i3d_landmarks_portrait.py ("arm_reach": None matters: her thick arms were cut as torso).
- i3d_rig.py: body texture picked from the body's material (P0 bodies came out pink before), cap_split_arms, min_island_hands, fan_fore, weld, SB_TEARDUMP.
- accessory_attach.py: fist_r/fist_l sockets, --bone on hand items, closed skirt shell.
- mesh_fix.py --hand-gap. p0_part.mjs runs from claude/regen-a-5be3d7 (worktree, not merged into r1b).
- Face landmarks for the v4 head: eyes [[-0.085,1.759],[0.085,1.759]], eye [0.03,0.025], mouth [0,1.675], mouthW 0.25, chin 1.60.

## From the must-fix session (2026-12-05, real build 47511125108 of the old re-rig, which failed)
- Her club: the prop-rotation recipe held it rigid and correctly turned in her right hand (rot = D^T X about the grip). Tools
  i3d_proprot.py and hand_idle_rot.mjs are on PR #82's branch at 7f86c18a. Worth trying against the v4 body's club-through-shell
  faults before changing clips: turn the club per clip rather than shorten it.
- Faults the remake must not repeat: dark shards from the front in every pose (skirt strands and shell lining tearing off),
  pieces above her head in Sword_Attack 2-3, a ribbon from her arm in Interact, spikes over the shoulder in Punch_Enter.
- Nobody else touches Wenna or Lune now; PR #167 is only Holt's ground clamp.
