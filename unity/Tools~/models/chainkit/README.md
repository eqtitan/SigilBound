# Chain-weapon kit

Tools for heroes who carry a weapon on a chain or rope: Ilsabet's flail, Bastian's shackle ball, Ansel's censer,
Dorian's anchor, Ysolde's chain whip, and Ambrose's hook and belt keys. A new body only needs re-keying; the rules,
the clip set and the checks are already here. Lessons: L354 (chains on spring bones), L377 (grip), L378 (cameras); its own lesson is written when this branch meets main (main is past L378).

| File | What it does |
|---|---|
| `weapons.json` | the game cameras; per weapon **kind** the hands, the grip, what is measured, the exemptions, the rest and swing rules, the overlap limit and the length cap; per **hero** the kind, the hand and the spring group |
| `lib.mjs` | the shared code: the spec, vertex sets from the skin (the weapon's measured part; body parts head, torso, hips, armHold, armFree, legs), and a replay of each clip from the idle (L378) |
| `sweep.mjs` | screen check from every game camera: how long the weapon is drawn over the body, per clip. Exits 1 on a held pose drawn over the body, or a swing over the limit |
| `clearance.mjs` | 3D check: the closest approach to each body part (cm), the lowest point above the floor, and the hand-to-end reach |
| `../../blenderforge/chain_set.py` | the clip-set template: 16 clips from a hero table and the kind's choreography. It runs inside make_hero_clips.py only when `CHAIN_SETS` names the hero |

## Re-keying a new body

1. **Rig the weapon on spring bones.** A hand-held chain is group `sb_64_*`, a belt chain `sb_65_*`. Use `blenderforge/flail_chain.py` for links (L354).
   - A haft weapon also needs its grip re-seated: `flail_grip.py` (L377).
   - Check that the hand and kind in `weapons.json` and in `CHAIN` in `chain_set.py` match the card.
2. **Build the hero's clips.** From `unity/Tools~/blenderforge`:
   ```
   CHAIN_SETS=ansel blender --background --python make_hero_clips.py -- ../models/ubc_anims.glb OUT.glb
   node ../models/merge_clips.mjs ../models/ubc_anims.glb OUT.glb ../models/ubc_anims.glb prefix=Sig_Ansel_
   ```
3. **Measure them.** From `unity/Tools~/models`, with `C` = the hero's clips (`Sig_Ansel_Idle,Sig_Ansel_Walk,...`):
   ```
   CLIPS=$C node chainkit/sweep.mjs ansel
   CLIPS=$C node chainkit/clearance.mjs ansel
   ```
   - Add `--glb` to measure a body that is not in heroes_hd yet.
   - Add `HAND=l|r` to try a body that still holds the weapon in the other hand.
4. **Re-key until both pass.** Change the hero's GUARD and RUN poses first (one change cleared Bastian's idle), then the kind's MOVES keys.
   - Held poses must be clear (0 s over the body).
   - Swings may be over the body for at most 0.2 s.
   - The hero page cameras judge the idle only.
5. **Wire up the game data** (a game-data change; owner sheet rules apply):
   - Add the hero's row to `Core/Kit/HeroActions.cs`.
   - Add an `Impact.cs` row per strike, from `node clip_contacts.mjs ubc_anims.glb CLIP`, with an anticipation of 0.12–0.40 s (L378 log).
   - Add the hero's line to `clipcheck.txt`.
   - Add the clips to `CREDITS.md`.
   - If the weapon rests on the floor in Death/Defeat and should stay put, FloorGrip is opt-in (SpringTests 6i): run `node gear_sim.mjs HERO --carry --clips <Death,Defeat>` with grip 0 and with the value, compare `slide_cm` in metrics.json and the frames, and add the hero to 6i with both numbers (L473).
6. **Real build and video sheet.** Dispatch with `full_tour` on and `clip_heroes=<hero>` (a proof without full_tour skips the motion tour, so ClipLookPass shoots nothing; cape-system, run 50362454666). ClipLookPass (claude/leofric-spring-cape 2d63a77d) adds real battle-camera frames. Owner sheets are short videos, main next to the branch, with the card in the corner (decisions/sheets-as-video).

## Notes

- The old scratch sweep (`il/screengap2.mjs`) counted each 1/60 s step as 1/30 s, so every duration it reported was double. Ilsabet's numbers in the L378 log are therefore conservative. `sweep.mjs` counts 1/60 s.
- Keys at the belt (`beltkeys`) are checked in 3D only: a key ring may lie on the thigh, but it must not go through it.
- **Template proof** (2026-12-18), Bastian's current body, chain in the right hand (`HAND=r`), measured with the merged chain rig:
  - The template built all 16 clips.
  - First carry: 51 camera/clip pairs failed; the ball sat over his legs.
  - One GUARD change (fist back behind the hip at arm's length) cleared the idle on all 8 cameras, and Strike stayed under 0.2 s.
  - Hit still failed from the gallery's back camera (0.28 s over the legs as it ends).
  - None of these clips ship: his card-match body moves the chain to his left fist.
