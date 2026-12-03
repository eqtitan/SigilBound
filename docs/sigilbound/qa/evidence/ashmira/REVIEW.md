# Ashmira Emberseed: real-build review (art director, character-td standard)

Build: workflow_dispatch run 47026289855 on aaa/new-hero-ashmira cefad33b (art + systems), smoke artifact.

## Verdict: SHIP WITH NOTES

- **Every clip, front and back** (clip tour, 13 clips x 6 frames x 2 views; sheets `clips_0..2.jpg`): no tears or floating
  pieces, the horns stay on the head, the hands are clean, and the cape swings with physics (Run, Hit_Head) and lies over her
  in Death01. The tear detector in game: area 279, loose 0, float 0, sunk 16, holes 63, inside her accepted line (267/27/63).
- **Forms**: the bone log shows `SBFORM form=2 acc_form1=0.00 acc_form2=1.00`, then `form=1 acc_form1=1.00 acc_form2=0.00`,
  so the pomegranate and seed-blade swap both ways. The recorded fight (`form_switch_beats.jpg`, frames 690-945): "Ripen ·
  Ember Queen!" fires, she dashes in for Heart of the Pyre (Ult_Overhead) and comes back.
- **Note 1, fixed on this branch (needs the next build to confirm)**: the tail sagged onto the floor between her feet in the
  idle back views (stiffness 1.8, gravity 0.05). `SpringRigs["ashmira:tail"]` is now stiffness 3.2, gravity 0, so it keeps its
  curve.
- **Note 2, for the systems or VFX side**: the form 2 glow (horns, tail tip, cape hem) isn't built, so the Ember Queen reads
  only by the blade. In the 640x360 night beat frames she is small and hard to pick out. Form 2 needs its glow before the
  owner's phone check.
- **Note 3, for the systems side (FormTour)**: her three teammates lie on the ground for the whole recorded fight, and the
  enemies are Hollow Aurex, Dorian and Barley. Check the tour's team setup; the fight looks like 1 vs 3.

Captures: `hero_screen.png` (hero page: Mythical, Flame, Support, 6 stars, level 60), `battle_ember_queen.png`, `clips_*.jpg`,
`form_switch_beats.jpg`. The full set is in the run's `sigilbound-unity-smoke` artifact (`*-clip-ashmira-*`, `beats-ashmira/`).

## Verification build: run 47038660394 on 320843f1 (tail fix + systems fixes 563dc191, ed9c4dd0)
- **Team (note 3): fixed.** The FormTour fight is Ashmira, Aurelia, Vaelith and Maelis, all fighting (`battle_ember_queen_2.png`).
  Ripen comes on round 1, she plays Ult_Overhead as the Ember Queen twice, and switches back at frame 1144. SBFORM confirms both swaps.
- **Tail (note 1): better.** `tail_before_after.jpg` (rows 1 and 3 are the first build, rows 2 and 4 this one, back Idle and Walk):
  it no longer whips out sideways and drops. It hangs behind the legs with its spade near the floor, which is the length the
  concept gives it. Accepted.
- **Form 2 glow (note 2): built, but not readable.** The horn flames sit on the crest (moved from the inner curl after I measured
  the GLB), but at battle distance in the night arena they don't show in any capture (`ember_queen_crops_2.jpg`). She reads
  as the Ember Queen only by the blade.
  Follow-up (owner's call): bigger and brighter flames, plus an emissive horn and hem mask in her atlas that the form system
  switches on. The mask is art work; switching it is systems work.
- Tear check unchanged: area 279, sunk 16, loose and float 0.

**Verdict: SHIP WITH NOTE.** The model, rig, physics and forms are right in game. The Ember Queen's glow needs to read at
battle distance before the owner's phone check.

## Glow build: run 47109900932 on 71e74d69 (art glow mask baa2582a + systems 2e6dcc55, 4520a4ea)
- **Form 2 now reads at battle distance at night.** `glow_before_after.jpg`: on the left, the Ember Queen in the last build, a dark
  figure; next to it this build, with a bright Flame rim round her whole body, burning horns (the art mask times
  _GlowColor = QueenEmit x 3), and flames and embers. The four beat crops after it (frames 60-700) show her as a clear orange figure
  through the whole form-2 stretch.
- **Form 1 stays calm**: on the hero page (`hero_screen_3.png`) her horns are plain gold (_GlowColor at element x 0.25).
- Unchanged: the swap bones both ways (SBFORM), the team fights, the tail hangs behind her, and the tear check passes (area 279, sunk 8,
  loose and float 0).

**Verdict: SHIP.** The model, rig, physics, both forms and the form-2 glow are right in the real build. Ready for the owner's phone check
in the stage.
