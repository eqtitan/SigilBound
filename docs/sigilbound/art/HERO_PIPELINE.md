# Hero production pipeline (gated review)

Owner, 2026-12-05: "start with 3d model solids, review, pass/fail, change, review pass/fail, push to next phase."
Bar: "We aim for production ready heros" (2026-12-04): fix every visible fault, even one that needs new parts. Never ship
and fix later. This doc is the loop every hero goes through. `hero_pipeline_status.csv` (next to this file) records
where each hero stands. `Tests~/HeroPipelineTests.cs` checks that it lists every hero model exactly once and that no hero
has skipped a gate.

## The loop (every phase)

```
build/fix  ->  renders (fixed views, before/after)  ->  INDEPENDENT review  ->  PASS -> next phase
                                                                           \->  FAIL -> fix -> renders -> review ...
```

1. **Builder** (the agent changing the hero) makes the change on its own branch and renders the phase's sheet.
2. **Reviewer** is never the builder. Spawn a fresh `art-director` (P1, P2, P4, P6 prep) or `character-td` (P3, P5)
   subagent with only the phase checklist below, the sheet paths and the hero name. It judges the renders only, not the
   builder's notes or numbers. It returns `PASS` or `FAIL`, with every reason tied to a named frame (sheet, row, view).
3. **FAIL** goes back to the builder: fix, re-render the same frames, and spawn a NEW reviewer (no memory of the last
   verdict, so it cannot be talked round). Three FAILs on one hero = stop and take it to the lead (remodel candidate).
4. **PASS** moves the hero's `phase` on. Write the verdict cell as `PASS <date> <sheet path>` or
   `FAIL <date>: <reason>`. The test rejects a hero standing at Pn without a PASS in every earlier phase.
5. A hero that changes again (any GLB edit) goes back to the earliest phase the change touches.

Numbers only find candidates (L008). The reviewer's eye on the frames decides; a metric under the line with one
visibly wrong frame is a FAIL.

## Phases and fixed checklists

### P1 Solids: nothing see-through from any angle
Tools (`unity/Tools~/models`, node, no Blender):
- `solid_check.mjs [HERO|all] [--sheet out.png] [--edges] [--pose Clip:u]` renders the hero the way the game does. The
  hero shader culls back faces (L035), so a pixel is see-through when the culled render is empty there, or lands more
  than 2 cm behind the true surface. That is an open back, a cut-away skull or a hem seen from below. Views: front,
  back, both 3/4 fronts and backs, both battle sides (el 33, az ±70), both sides, top (skull, hats) and under
  (under-arms, hems). The score is the worst view's share of the silhouette. Triage: red ≥ 3 %, amber 1.5-3 %
  (look), green < 1.5 %.
- `solid_fill.mjs HERO` closes the open loops of the shipped GLB:
  1. Each loop is first cut into runs by moving part (each leg, each arm, the core), and every run is closed on
     itself, so no surface ever joins two parts that move apart (no webbing: the first Odo pass FAILED on that).
  2. Long slits within a part are split by same-bone bridges.
  3. The resulting pieces get ring patches, faired with the bi-Laplacian so they follow the body.
  4. Weights come from the piece of loop each patch closes, and colour from the median texel of the skin around it.
  5. Outline guard: a patch triangle whose centre or edge midpoints land outside the original body outline (holes
     through the body count as inside) in any of eight poses and twelve views is left out. A patch may fill a hole,
     never the space between limbs (second Odo review: knee crook, crotch, armpit).
  6. A last pass renders the hero from 48 directions in six poses. Every face seen from its back (a single-layer cape
     or hood, a folded patch) gets a reverse copy, so a cape's inside shows the cape.
  It keeps the old vertex order, so face_lock, face_rig and the chains still fit. Afterwards run
  `bake-maps.mjs HERO --force`, then tear_check.
- `solid_sheet.mjs HERO BEFORE.glb AFTER.glb OUT.png` builds the review sheet: before/after pairs of the idle from all
  twelve views, plus a run, a strike, Hit_Kneel and Death01 from six views. In AFTER cells, new silhouette (background
  in BEFORE) is tinted CYAN. Cyan inside the body outline, where BEFORE showed magenta or the background straight
  through the body, is a closed hole. Cyan between two separate parts (legs, arm and torso, cape and leg) is webbing.

Reviewer checklist (each item names its frame):
1. No magenta (see-through) area bigger than a fingertip in any AFTER cell: front, back, 3/4, battle L/R, sides,
   top, under.
2. Back of the body, the skull under hair/hats, under the arms, inside hems and cape edges are closed in every AFTER row,
   motion rows included.
3. New patches read as the material around them (cloth as cloth, skin as skin). No grey/white slabs, no texture stripes.
4. No webbing: no sheet joining an arm to the torso, the legs together, or a cape to a leg in any row. Check every cyan
   area: it may only fill where BEFORE showed a hole through the body.
5. Silhouette unchanged apart from the closed areas: no bulges, spikes, or a patch standing proud of the body.
6. Nothing in an AFTER cell is worse than its BEFORE cell.
Also required: `node tear_check.mjs HERO` is within its line, or the line is re-set after the reviewer looked at the
frames (L122, L137). The model stays under the 25k LOD0 triangle budget (MODEL_STANDARD).

### P2 Parts and attachments
Checklist: separate parts where they move apart (weapon, shield, cape, hair, headwear). Shields sit on the outer
forearm, centred, flat and facing out. Headwear and hair move together with the head (top + side views, L034). Nothing
floats (model_audit gap ≤ 1 cm measured by ray, L097/L123), and no neutral_bone leftovers. Props are rigid on their bone
(L105).

### P3 Rig and deformation
Checklist: offline `tear_check.mjs` within line, and its flagged frames looked at (`tear_view.mjs`). The physics
standard applies: body colliders plus classified spring chains (L039). Every clip the hero plays is swept frame by frame
from the battle camera both sides, the menu 3/4 and from behind (character-td skill, section 1). No limb through the
body, no torn skin, no floor sinking (L046/L125).

### P4 Materials and readability
Checklist: albedo clean, with no baked lighting fighting the game light. Metal reads as metal (mask maps). Hair fades
at its edges (fine fade). Dark heroes read under the game light by day and night (L104, NIGHT_LIGHTING.md). AO and
normal maps are baked on the final mesh.

### P5 Real-build proof
Checklist: the lead dispatches `gh workflow run sigilbound-unity.yml -f task=build-apk -f clip_heroes=<ids>` on the
hero's branch. The smoke tour frames (clip tour, both sides) show the P1-P4 fixes. The SBTEAR-HERO lines are within
the line. The reviewer compares the real frames to the offline sheet (L004). Agents never dispatch or merge (L014).

### P6 Owner before/after sheet
The owner sees one before/after sheet per batch: the P1 sheet rows plus the real-build frames. Owner approval = PASS,
and the lead merges in the next stage (release train). A hero at DONE has PASS in P1-P6.

## Batches
Work goes worst first, in batches of about six heroes (one branch and one review per hero, one sheet per batch). The
batch list, with each batch's branch, head and sheet, goes to the lead before the lead dispatches builds. Heroes another
session holds (the `holder` column) are left alone until that session says they are free.

| Batch | Heroes | Branch | Sheet |
|---|---|---|---|
| P1-S0 | odo | claude/hero-solids-1c4b62 | docs/sigilbound/art/p1/odo_p1_before_after.jpg (third pass, FAIL) |
| P1-S1 | perpetua nettle marrow kharra caspian rook | (filled offline, not committed) | waits on the two blockers below |

### Odo's three reviews (2026-12-05) and the open blockers
Each pass was judged by a fresh art-director reviewer against the checklist above:
1. FAIL: patches joined parts (thigh to cape, arm to torso, the crotch in Hit_Kneel) and grew the silhouette. Fixed
   with per-part runs (step 1 of solid_fill).
2. FAIL: webs left in the knee crook and armpit, where a whole leg or arm was one part; colours taken from the wrong
   material. Fixed with per-segment runs, colour from the patch's own skin rings, and the outline guard.
3. FAIL: shape almost clean (magenta under 20 px per cell, cyan down from about 1,300 px to under 600 px per row).
   Faces the generator never saw are painted pale grey in its texture (under the hood flaps), and they show once the
   holes are closed. 1-2 px rims are left in the arm gaps.
Under the three-FAIL rule, Odo went to the lead. His committed GLB stays as main's until the lead decides. Two
blockers stand before any P1 hero can land:
- **Generator grey texels:** faces made visible by the fix (reverse copies and nearby patches) need their texels
  repainted, or their UVs moved to a matching texel. This is P4 work that P1 exposes.
- **LOD1 lost:** reverse copies give meshoptimizer locked borders everywhere, so prepare-models can't cut Odo by a
  fifth and ships him with no LOD1 or LOD2 (HeroTextureLodTests fails). The LOD builder needs to simplify the
  reverse copies along with the faces they mirror, or the single-layer parts need a real second layer instead.

## Sweep (2026-12-05, before any P1 fix)
`node solid_check.mjs all` on main 7b8c148f. 38 heroes are red (≥ 3 %), almost all of them image-to-3D: the generator
never made the surfaces it could not see (L087). Worst first: perpetua 26, nettle 17.7, wenna 17.6, odo 17.2,
marrow 16.9, kharra 16.8, caspian 15.4, lune 15.0, rook 14.8, benedict 14.2, maelis 13.9, holt 13.5, barley 12.9,
saskia 12.9, hartwin 12.8, obrecht 11.2, nell 11.2, fennick 10.4, brega 9.2, lazlo 9.0, wendel 9.0, vorgrim 8.1,
vex 7.9, brannoc 6.9, corran 6.8, neve 6.7, rhosyn 6.4, morvoren 6.4, aurex 6.2, thessaly 6.1, astrid 5.6, faelan 5.0,
aurelia 4.9, ilsabet 4.7, nyssa 4.5, gloam 4.4, wystan 4.2, jasper 4.0. Kit heroes mostly score 1.5-2 % from brims
and sleeve or boot openings seen from below; they are checked by eye (amber).
