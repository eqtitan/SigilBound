# Hero production pipeline (gated review)

Owner, 2026-12-05: "start with 3d model solids, review, pass/fail, change, review pass/fail, push to next phase."
Bar: "We aim for production ready heros" (2026-12-04): fix every visible fault, even one that needs new parts. Never ship
and fix later. This doc is the loop every hero goes through. `hero_pipeline_status.csv` (next to this file) records
where each hero stands. `Tests~/HeroPipelineTests.cs` checks that it lists every hero model exactly once and that no hero
has skipped a gate.

## Who decides what (owner rules, 2026-12-05)
- **Agents run every phase gate themselves.** "All agents can work amongst themselves to be more efficient." A reviewer
  FAIL loops back to the builder without involving the owner, and hero agents coordinate directly with each other.
- **The owner gives ONE GO / NO-GO per batch, at the end.** "I just want to approve the final steps before it gets added
  to the build." The owner sees the final real-build before/after of the batch, after every phase has a reviewer PASS.
  A reviewer PASS is a recommendation; only the owner's GO lets the batch join a release build. A NO-GO comes back with
  the owner's notes, and the heroes go back to the phase the notes point at.
- **The lead session is the owner's monitoring point.** Send every item ready for the owner's final review to the lead:
  the final real-build before/after, what it is, the branch and head, and the reviewer's PASS. The owner answers there.
  Nothing else goes to the owner.
- **Reviewers run on Fable** (`model: "fable"` when spawning the reviewer subagent), in every hero agent's reviews.

## The loop (every phase)

```
build/fix -> stills + ANIMATED mockups -> INDEPENDENT review -> PASS -> next phase ... -> P6 PASS -> OWNER GO -> release build
     ^                                          |                                                      |
     |                                          FAIL (owner not involved)                              NO-GO (owner's notes)
     +------------------------------------------+------------------------------------------------------+
     a tear, see-through or floating piece seen in motion, in ANY phase: FAIL, routed back to P1 Solids
```

1. **Builder** (the agent changing the hero) makes the change on its own branch and renders the phase's sheet and its
   animated mockups.
2. **Reviewer** is never the builder. Spawn a fresh `art-director` (P1, P2, P4) or `character-td` (P3, P5, P6)
   subagent on Fable with only the phase checklist below, the sheet and mockup paths and the hero name. It judges the
   renders only, not the builder's notes or numbers. It returns `PASS` or `FAIL`, with every reason tied to a named
   frame (sheet, row, view, or GIF and frame).
3. **Animated mockups are part of every review** (owner: "Mock up animations as part of the review. This should also
   help you find tears or see through models"). Each action the hero plays (idle, attacks, skill, ultimate, hit, death,
   victory) is shown in motion from the hero-page and battle cameras, front and back. Offline: a GIF or frame strip per
   action (`beat_gif.mjs`, `solid_sheet.mjs` motion rows). From P5 on: the real build's clip tour
   (`clip_heroes=<id>`). The reviewer judges motion, not just stills.
4. **FAIL** goes back to the builder: fix, re-render the same frames, and spawn a NEW reviewer (no memory of the last
   verdict, so it cannot be talked round). Three FAILs on one hero in one phase = stop and take it to the lead
   (remodel candidate).
5. **Motion faults go back to solids.** A tear, a see-through area or a floating piece seen in motion is a FAIL routed
   to P1 Solids (the solids agent), whatever phase found it. The hero's `phase` returns to P1, and the `sent_back`
   cell records it: `P5->P1 <date>: <clip, frame, what>`.
6. **PASS** moves the hero's `phase` on. Write the verdict cell as `PASS <date> <sheet path>` or
   `FAIL <date>: <reason>`. The test rejects a hero standing at Pn without a PASS in every earlier phase.
7. **Owner final step.** When every hero of a batch has PASS in P1-P6, the batch goes to the lead (phase `OWNER`). The
   `owner` cell takes `GO <date>` or `NO-GO <date>: <notes>`. `DONE` needs the GO.
8. A hero that changes again (any GLB edit) goes back to the earliest phase the change touches.

Numbers only find candidates (L008). The reviewer's eye on the frames decides; a metric under the line with one
visibly wrong frame is a FAIL.

## Phases and fixed checklists

### P0 Solidify: generation -> solid, before anything else
Owner, 2026-12-05: "make the image-to-3d straight to solids before anything", and **"Regenerate as solids"**: an
existing hero that fails the solid or seam check is REBUILT through P0, worst first, not patched in place. Patching 160
models in place is what creates seams (owner: "Why do models have seams if they are being redone in our new
process?"). The rebuild keeps the hero's identity: same character, silhouette, palette and weapon, matching the
portrait. The two-sided shader (`Resources/TwoSided.txt`) stays available only as a fallback for intentionally thin
cloth on a rebuilt model.

For a raw TRELLIS part (no skin yet) the entry is `node unity/Tools~/models/p0_part.mjs IN.glb [OUT.glb] --hero ID`
(regen worker A); it prints `P0 <part> PASS|FAIL see=<%> open=<cm> tris=<n>`. `p0_batch.mjs` runs a hero list.
The step is `node unity/Tools~/models/solidify.mjs HERO [IN.glb] [OUT_DIR]` (driver) with
`unity/Tools~/blenderforge/i3d_solidify.py` (headless Blender 4.2). It runs right after the TRELLIS output is rigged
to the skeleton, and equally on an existing hero's shipped GLB:
0. **Fast path for a fresh TRELLIS part (route b, the default):** a freshly generated body is usually already solid
   (0 % see-through, under 1 cm of open edge). `p0_part.mjs` then KEEPS the generator's own mesh and texture and only
   welds and decimates it to the band (`blenderforge/p0_decimate.py`); `--remesh` forces the full step below. The full
   voxel remesh and re-bake are for route (a) and for raw parts that fail the gate. Why: on a clean body the remesh
   only costs quality. It baked the trousers behind Wynn's tunic flap onto the flap as dark shards, and remeshed
   bodies rig worse (Wynn: tear area 2,360 remeshed, 77 on his own mesh; Odo: the strap band in Death01 and the black
   flank triangles were gone on his own mesh).
0. **One build script per regenerated hero.** `unity/Tools~/blenderforge/build_odo.sh` is the template: sources in,
   reviewed model out, every step in one file (p0_part fast path, i3d_prep, i3d_rig with the hero's BATCH entry,
   accessory_attach, piece_tilt, texture tones, foot_weights, compress-hd, then solid_check and tear_check). Copy it to
   `build_<id>.sh`, keep it working end to end, and commit it with the hero's sources, so any round can be re-run and
   the next hero starts from a working recipe.
0. **Rig notes for a P0 body** (found on Odo, Wenna and Fabian):
   - `i3d_rig.py` tears stretched faces at its T-pose step by default, which reopens the skin: rig with
     `"tear": 99.0, "split_limbs": False, "fill_holes": False`.
   - `"arm_reach": None`: the default 0.14 strips the weights of thick arms onto the clavicle, and the armpits then
     stretch into sheets in motion (Odo: 7-24 % see-through with it, 0-0.2 % without).
   - Take the two `i3d_rig.py` fixes from aaa/remodel-r1b (albedo from the body's own material; `I3D_TURN=180`).
   - A held weapon must be its own part (art-pipeline skill 1b): a club generated in the hand fuses to the leg it
     hangs beside, and then either stretches or cuts the leg open.
   - Coats, robes and skirts below the hip are their own part (art-pipeline skill 1b, L018): generate the body in
     trousers and the coat skirt apart, and hang the skirt on a short spring chain. Fused into a P0 body, the fill closes
     the skirt's underside onto the legs, and that shell folds inside out when a thigh swings back (regen-a's Fabian:
     5-8 % see-through from behind in Jog and Death01, whatever the weights). `TwoSided.txt` is the fallback only when
     a separate skirt is not possible.
   - Builder's own motion strip first (`motion_strip.mjs`): no reviewer round while the builder can still see a fault
     in it (regen-a, after two round-1 batches failed on faults visible in the strips).
   - A bowstring, a quiver or any thin strap-on item is its own part or is left out of the body image: TRELLIS made
     Wynn's string a rigid rod and his quiver a grey slab.
   - Every `blend` share ramps to zero over about 8 cm at the edges of its box (`_ramp` in
     i3d_landmarks_portrait.py). A box with hard sides leaves a step in the weights, and the skin on one side stands
     proud of the other as a wedge (Odo's shoulders, fifth review; L099 says the same for gowns).
   - A back-carried prop needs measured clearance from the swinging forearm at rest (several centimetres): zero
     clearance in the idle guarantees a clip in the walk (Odo's club, three reviews running).
   - Box rules have a limit: `blend` and `rigid` tests are boxes in the generated pose, and a box wide enough for the
     flank also holds the inner upper arm (Odo: arms stretched into strips in Death01). When a fault sits where two
     parts lie close together, stop adding boxes: it needs per-vertex weight work on that spot (character-td), or a
     cleaner mesh (fast path).
   - A stiff outer shell (a wide jacket, a coat body, a breastplate with skirts) is its own part too, over a body in a
     fitted shirt: fused to a short-armed body its back and sides take arm weights and fold when an arm crosses the
     body (Fabian v4: 12-22 % in Sword_Attack from a clean A-pose, where Wynn's fitted tunic gave 0.05 %).
   - Pose for generation: a symmetric A-pose. Both arms hang down and about 30 degrees out, hands open and clear of
     the hips, feet apart; no gesture, no held prop. NOT a strict T-pose for robes and wide sleeves (Fabian tore six
     times worse from one), and not an asymmetric pose either: with one arm forward and one low, hand-picked joints
     put the arm weights on the sides of the trunk, and the flanks fold (Fabian v3: 10-14 % in Sword_Attack and
     Death01, against Wynn's 0.05 % from an A-pose).
   - UV overlap on the remesh path: its new layout can put small triangles on texels another triangle already uses
     (Kettle's body: 0.4 % of covered texels used twice; hair paint baked over the face as black shards). The solid
     gate does not see it. Until the seam check counts doubly covered texels, look at the face after any `--remesh`
     run; `i3d_face_project.py` (aaa/brega-body, aaa/kettle-portrait) repaints a head from the generation image and
     can give the face its own UV block. The fast path keeps the generator's UVs and does not have this fault.
   - Chain capes: `accessory_attach.py --planar ITEM=IMAGE` (regen-b, Ashmira) maps the rebuilt cloth sheet straight
     onto the painted cape image, so the cape has no atlas islands and no seams, and its fold gaps are closed.
   - Check the face after P0 and before rigging: TRELLIS can ruin the face of a dark, hatted character, and a
     ruined face is still solid, so the gate passes it (remodel session, Kettle).
1. **Close:** `solid_fill.mjs` patches the real holes (never across parts that move apart). An interior fill then
   marks every voxel that the surface encloses (rays in at least 23 of 26 directions meet it within 60 cm) as solid,
   so a slit gets a solid floor and no inner wall is left; the space between two limbs stays empty. Every sheet gets a
   thin thickness, and a voxel remesh (about 7 mm at hero size) turns the lot into one watertight skin. Loose chips are
   dropped. Single-layer capes and hems come out with real thickness.
2. **Decimate** to the top of the hero's rarity band (Common 12k, Rare 15k, Epic 19k, Legendary 24k, Mythical 30k).
3. **Clean UVs:** a new layout with padded islands.
4. **Re-bake, seamless:** every map (albedo, glow, metal) is re-baked texel by texel from the source surface. Texels
   the source never painted properly (the inside of a cape, closed holes, generator grey) take a colour inpainted from
   the painted surface round them. Islands are dilated 12 px into the padding, so no seam shows at an island edge.
5. **Weights** are carried over from the nearest source surface and smoothed over the new mesh (six passes), so new
   fill surface does not stretch between two bones; the skeleton, bind matrices and clips are untouched.
   Afterwards: `bake-maps.mjs HERO --force` (AO, normal), `face-rig.mjs HERO` (morphs are rebuilt), physics chains
   re-checked.
6. **Parts:** cape, hair, weapon and shield that must move on their own are generated or split as their own pieces
   BEFORE this step (art-pipeline skill 1b, L018); each piece is solidified on its own.
7. **Gate:** `solid_check.mjs` under 0.3 % see-through in every view, tear check within line, triangle count in band,
   and the seam criterion below, with `node seam_check.mjs OUT.glb --before IN.glb` as its automatic part (patch seams,
   cracks, generator grey on new faces; exit 1 when over; bake lines are look-only). A FAIL retries with a finer voxel or stronger closing, then goes to an independent
   review. Only a PASS may go on.

Rebuild route for an existing hero, cheapest first: (a) P0 on its own shipped mesh (no new generation; identity kept
exactly); (b) if the reviewer still fails it (shape wrong, parts fused that must move, face lost): regenerate from its
concept or portrait through the art pipeline (Gemini or fal image, TRELLIS, rig), then P0. Route (b) spends generation
credit and is coordinated with the remodel agents so no hero is rebuilt twice.

**Portrait match (P0, P1 and P4 gates; owner rule 2026-12-05):** every hero's 3D model must match its portrait card
(`unity/Assets/Resources/Portraits/portrait_<id>.jpg`): hair, headwear, colours, props and build. The reviewer is given
the portrait and compares the model to it. A mismatch is a fault, rebuilt through the regeneration queue (route a
cannot fix it, since the hero's own mesh carries the mismatch: route b). Known mismatches: fabian, wynn, pike, azura,
silas; kettle and mira are checked on their incoming remodels by the remodel session.

**Generation budget (route b):** the lead relayed the owner's approval of up to 10 US dollars in total for the rebuild
list, retries and separate parts included. Every report carries the running spend; stop and tell the lead before 8
dollars. The owner confirmed it in the solids session on 2026-12-05. Spend log (US dollars, running total):
- 2026-12-05 odo (hero-solids): two concept images (0.08) and one TRELLIS body (0.02). Total 0.10.
- 2026-12-05 ashmira close-up textures (regen-b): eight images (0.31). Total 0.41.
- 2026-12-05 fabian (regen-a): five images (0.20) and three TRELLIS (0.06). Total 0.67.
- 2026-12-05 kettle portrait match (remodel-programme, after the approval): three images (0.12) and five TRELLIS (0.10).
  Total 0.89.
- 2026-12-05 odo, club-free body and the club as its own part (hero-solids): two images (0.08) and two TRELLIS
  (0.04). Total 1.01.
- 2026-12-05 lune portrait match, staff and owl (remodel-programme): two images (0.08) and two TRELLIS (0.04).
  Total 1.13.
- 2026-12-05 fabian v2 (regen-a): two images and one TRELLIS (0.10). Total 1.23.
- 2026-12-05 wynn (regen-a): four images (two body, bow, falcon) and three TRELLIS (0.22). Total 1.45.
- 2026-12-05 ashmira cape back, collar and cape inside (regen-b): three image edits (0.12). Total 1.57.
- 2026-12-05 odo body v3 (hero-solids): two images (one edit that came back unchanged, one text-only; 0.08) and one
  TRELLIS (0.02). Total 1.67. (A Gemini call asking for two images at once failed; if it was billed, add 0.08.)
- 2026-12-05 fabian v3, wynn seed re-roll, azura (regen-a): fabian 0.06, wynn 0.02, azura four images and three
  TRELLIS 0.22. Total 1.97.
- 2026-12-05 wynn v2 (regen-a): 0.16. Total 2.13.
- 2026-12-05 pike (regen-b): two concept images (0.08) and one TRELLIS body (0.02). Total 2.23.
- 2026-12-05 fabian v4 (regen-a): two images and one TRELLIS (0.06). Total 2.29.
- 2026-12-05 azura v2 (regen-a): three images and one TRELLIS (0.14). Total 2.43.
- 2026-12-05 brega body (lucan-ulfgar session): one image and one TRELLIS (0.06). Total 2.49.
- 2026-12-05 ashmira cape as its own part (regen-b): one image and one TRELLIS (0.06). Total 2.55.
- 2026-12-05 azura face paint (regen-a): one Gemini edit (0.04); regen-a also corrected its own tally by 0.04. Odo arm repaint cost nothing (skin_tone.mjs, in texture space). Total 2.63.
- 2026-12-05 maelis body and trident (regen-b): two images and two TRELLIS (0.12). Total 2.75.
- 2026-12-05 maelis face close-up (regen-b): two Gemini edits (0.08). Total 2.83.
- 2026-12-05 maelis pauldron part (regen-b): one image and one TRELLIS (0.06); the part failed four reviews and is not shipped - his pauldrons are procedural (`accessory_attach.py --pauldrons SWATCH`, free). Total 2.89.
- 2026-12-05 hero-remodel-b: five gown skirt swatches (0.20); Wenna club image and TRELLIS (0.06). Total 3.15.
- 2026-12-05 pike v2 body and body edit and weapon (regen-b): three images and two TRELLIS (0.16). Total 3.31.
- 2026-12-05 pike v2 face close-up (regen-b): one Gemini edit (0.04); three other calls returned no image and are counted as unbilled. Total 3.35.
- 2026-12-05 juno body (hero-solids): one image (0.04) and two TRELLIS (0.04; the first came back at 5.4k triangles because I left out `--simplify 0.9 --steps 25`, L131 again). Skirt swatch made from her concept, free. Total 3.43.
- 2026-12-05 nettle regeneration (must-fix, character TD): five images (0.20) and four TRELLIS (0.08). Total 3.71.
- 2026-12-05 juno round 3 (hero-solids): a second body mesh with a new seed to test the temple streak (0.02, not used) and one face close-up edit (0.04). Total 3.77.
- 2026-12-05 seraphine round 1 (regen-a): four image edits (0.16), one halo concept (0.04), two TRELLIS (0.04). Total 4.01.
- 2026-12-05 juno round 4 (hero-solids): a side close-up edit that came back as the front view (0.04, unusable) and its retry (0.04, superseded); then a new body without the temple strand (one image 0.04, one TRELLIS 0.02) and two face close-up edits for it (0.08). Juno total 0.36. Total 4.23.
- 2026-12-05 seraphine face edit (regen-a): one Gemini edit (0.04). Total 4.27.
- 2026-12-05 nettle rebuild after review (must-fix): four images (0.16) and two TRELLIS (0.04). Total 4.47.
- 2026-12-05 kaelith concepts and TRELLIS (regen-a): 0.26. Total 4.73.
- 2026-12-05 silas body and coat edit and shield and key (regen-b): four images and three TRELLIS (0.22). Total 4.95.
- 2026-12-11 morwenna (hero-solids): four images (0.16) and two TRELLIS (0.04; the first without `--simplify 0.9`, 4.8k triangles, L131 a third time). Crown, orb and skirt free. Running total: REBUILD_QUEUE.md ledger.
- 2026-12-05 silas face close-ups (regen-b): two Gemini edits (0.08); Silas total 0.30, at the cap. Total 5.03.
- 2026-12-05 nettle third body (must-fix): two images (0.08) and one TRELLIS (0.02); Nettle total 0.58. Total 5.13.
- 2026-12-05 odo scowl (hero-solids): one face close-up edit (0.04). Total 5.17.
- 2026-12-05 kaelith face edit (regen-a): one Gemini edit (0.04); Kaelith total 0.30, at the cap. Total 5.21.
- 2026-12-05 hero-remodel-b: Aurelia sword two TRELLIS (0.04); Kettle fist one image and two TRELLIS (0.08). Total 5.33.
- 2026-12-05 hero-remodel-b: Aurelia skirt swatch image (0.04). Total 5.37.
- 2026-12-05 stormbearer route b (hero-solids): body, shield and spear images and TRELLIS (0.18); a second body without hanging tassets (0.06); one face close-up edit (0.04); cape sheet and swatch made in code (free). Stormbearer total 0.28. Total 5.65.
- 2026-12-05 zephyrine route b (regen-b): four Gemini images (0.16) and three TRELLIS (0.06; one re-run after a cut-out mistake); a refused TRELLIS call unbilled. Total 5.87.
- 2026-12-05 zephyrine round 2 (regen-b): concept edit without the side locks (0.04), new TRELLIS body (0.02), new face repaint (0.04); Zephyrine total 0.32, 0.02 over the cap, no more calls. Total 5.97.
- 2026-12-05 hero-remodel-b: Wenna new club, one image and two TRELLIS (0.08; one came back flat). Total 6.05.
- 2026-12-05 zephyrine round 3 (regen-b, lead approved): slim scimitar, one image and one TRELLIS (0.06); Zephyrine total 0.38. Total 6.11.
- 2026-12-06 aurex route (b) (regen-b): body and sword concepts plus the front face repaint, three images (0.12), TRELLIS body and sword (0.04). Total 6.27.
- 2026-12-06 aurelia route (b) (hero-remodel-b, lead approved 0.12-0.15): body v2 and open-face helm v2, two images and two TRELLIS (0.12). Total 6.39.
- 2026-12-07 lead: Bramble concept, one Gemini image, side test (0.04). Total 6.43.
- 2026-12-11 solenne (hero-solids, lead approved, cap 0.38): body image and one edit, hammer and shield images (0.16), TRELLIS body x2, hammer, shield (0.08), one face close-up edit (0.04). Solenne total 0.28. Total 6.71.
- Held props aim along the fist line (action-sets, 2026-12-05): accessory_attach points a hand item straight forward out of the fist at bind, but the clips aim along each hand's index_01 - pinky_01 line, about 16 degrees outward; a rebuilt hero's weapon then tips toward his face in his own clips (Stormbearer: 22 % face cover in one strike). Use `--aim ITEM=OUT,0` (Stormbearer 15.8) and measure the angle before review.
- Face repair on a P0 body (hero-remodel-b, Kettle): `blenderforge/i3d_face_project.py` (latest copy on aaa/kettle-portrait 32199e59) paints the face straight from the generation image; `--reuv` gives the face its own UV block (fixes UV overlap), `--soften` relaxes a faceted face, `--zmax`/`--soften-zmax` stop at a brim, `--dehue`/`--depale` repaint junk bands and pale texels. Relax BEFORE painting, never after, or the paint smears; seam-split copies of a vertex must move as one point, or the face cracks open. Kettle settings are in that commit message trail; Kettle passed its offline review on round 3.
- Back props and painted skin (Odo, after his seventh review): a back prop is placed by measurement - `node Tools~/models/prop_clearance.mjs HERO --min 3` prints the smallest distance from the prop to arms, head and legs in every clip-check clip and fails under 3 cm. Marks the generator painted on bare skin (dots, pale tops) go out in texture space with `node Tools~/models/skin_tone.mjs GLB IN.jpg OUT.jpg --bones ...` before any paid repaint. Into the game: copy GLB and albedo, compress-textures.py, bake-maps --force, face-rig landmarks, the hero own line in BodyColliderData.cs (run physics_classify --all, keep that line only), tear line with --prepared --write-baseline, credits, changelog, off the two-sided list.
- For the record, spent by the remodel session earlier the same day, before this approval and not counted in it: G1
  gown wave 1.36, Wenna 0.26.

**What route (a) can and cannot do (first three reviews, 2026-12-05):** P0 on a hero's own mesh makes it watertight,
in band and less stretched, and it keeps the face and props. It cannot invent paint for surfaces the generator never
made: large unseen areas come out blurred or blotchy and fail checklist item 3. It also cannot separate parts the
source fused, or add what the model lacks against its portrait or canon. A hero whose unseen share is large (about a
third of the texels or more from inpaint) goes straight to route (b).

**Seam criterion (P0, P1 and P4 gates):** no visible texture or geometry seam at the hero-page close-up or in battle:
no UV island edge showing, no line where a patch meets the original, no colour jump, no normal-map break, no
centre-back head seam. The reviewer judges it on the renders.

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
  twelve views, plus a run, a strike, Hit_Kneel and Death01 from six views. For a regenerated hero add `--no-tint` (its
  shape differs from the old model everywhere, and the tint hides the new model). In AFTER cells, new silhouette (background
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
7. No seam: no island edge, patch line, colour jump or shading break anywhere on the body (seam criterion, P0).
8. The hero is still the same character: silhouette, palette, face and weapon match BEFORE.
9. Portrait match: hair, headwear, colours, props and build match the hero's portrait card (portrait rule, P0).
Also required: `node tear_check.mjs HERO` is within its line, or the line is re-set after the reviewer looked at the
frames (L122, L137). The model stays under the 25k LOD0 triangle budget (MODEL_STANDARD).

### P2 Parts and attachments
- A held shaft sits in a CLOSED hand: `fist_wrap.mjs` after accessory_attach, `fist_wrap.mjs FILE --check`, then look from below (L247).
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
Checklist: albedo clean, with no baked lighting fighting the game light. No seam (seam criterion, P0), judged at the
hero-page close-up. No generator-grey texels on any face a camera
can see (L236). Metal reads as metal (mask maps). Hair fades at its edges (fine fade). Dark heroes read under the game
light by day and night (L104, NIGHT_LIGHTING.md). AO and normal maps are baked on the final mesh.

### P5 Actions
Owner: "Make part of the review process the action sequences of each hero, common can share most action sequences, as
the rarity goes up the more unique and dynamic the actions should be."
The standard and the per-hero action-set table are `docs/sigilbound/ACTION_SETS.md`, written and owned by the
animation session (character-mechanics lane). In short: Common shares a base action set; Rare adds signature touches;
Epic has unique attacks and ultimates; Legendary is fully unique and dynamic, with VFX-timed moves; Mythical gets
form-specific showpieces.
Checklist: the hero's action set matches its rarity tier in ACTION_SETS.md. Every action (idle, attacks, skill,
ultimate, hit, death, victory) is reviewed as an animated mockup from the hero-page and battle cameras, front and back.
The motion reads cleanly: weight, timing, no popping, no limb through the body or a prop. Any tear, see-through or
floating piece in motion: FAIL, routed back to P1.

### P6 Real-build proof
Checklist: the lead dispatches `gh workflow run sigilbound-unity.yml -f task=build-apk -f clip_heroes=<ids>` on the
batch's branch. The smoke tour frames and clip tour (both sides) show the P1-P5 fixes. The SBTEAR-HERO lines are within
the line. The reviewer compares the real frames to the offline sheets (L004), and the batch's final before/after sheet
is built from the real frames. Agents never dispatch or merge (L014).

### Owner final GO / NO-GO
One before/after sheet per batch, from the real build, goes to the lead with the branch, head and the reviewers' PASS
list. The owner's GO lets the lead merge the batch in the next stage (release train). A hero at DONE has PASS in P1-P6
and the owner's GO.

## Regeneration queue (one list, so no hero is rebuilt twice)
The `holder` column of `hero_pipeline_status.csv` is the single source of who holds which hero. Each session edits
only its own rows. As of 2026-12-05:
- **hero-solids** (this pipeline's owner): the P0 tools and the proof heroes odo, kharra and saskia; dunstan after
  aaa/brega-shield merges.
- **regen-a**: perpetua, benedict, obrecht, lazlo, vorgrim, corran, morvoren, nyssa, wystan (odd places of the
  worst-first list), and the portrait mismatches fabian, wynn, azura.
- **regen-b**: rook, hartwin, nell, wendel, brannoc, neve, aurex, gloam, jasper (even places), and the portrait
  mismatches pike, silas.
- **remodel-programme**: wenna, lune, the G1 gowns (aurelia, hilde, imogen, liora, lyra), the Titan, and any of its own
  shipped remodels that fail the check (nettle, holt, barley, hask, pell, ysolde, wren, kettle, mira).
- **Hands off until they merge:** marrow, fennick, astrid, caspian (aaa/remodel-r1), brega, dunstan (aaa/brega-shield),
  vex (#112), maelis (animation session, until her stance has the owner's GO).
- **Portrait mismatches waiting for a spending decision (2026-12-10), by rarity:** morwenna (Legendary), then ilsabet,
  dorian, bastian. About 0.28-0.38 dollars each.
- **must-fix-models** keeps hair and headwear on its hair-batch heroes; bodies follow this queue.

- **Whole roster against the cards (2026-12-11):** `docs/sigilbound/art/roster_check.csv` - the queue is `REBUILD_QUEUE.md`, 159 heroes judged,
  counts and costs there. Picture sheets: `models/roster_sheet.py`.

## Batches
Work goes worst first, in batches of about six heroes (one independent review per hero and phase, one final sheet and
one owner GO / NO-GO per batch). Heroes another session holds (the `holder` column) are left alone until that session
says they are free. A hero being replaced is checked on its incoming model, not main's.

P1 PASS means solid AND inside the hero's rarity triangle band (Common 8-12k, Rare 12-15k, Epic 15-19k,
Legendary 19-24k, Mythical 24-30k): decimate in the same pass, then re-run solid_check and the tear check.

| Batch | Heroes | Branch | Sheet |
|---|---|---|---|
| P1-S0 | odo | claude/hero-solids-1c4b62 | docs/sigilbound/art/p1/odo_p1_before_after.jpg (third pass, FAIL) |
| P0-R0 | odo, kharra, saskia (route a: P0 on the hero's own mesh) | claude/hero-solids-1c4b62, scratch only | 2026-12-05: all three FAILED their independent Fable review (sheets with motion strips). Numbers passed: see-through 13-18 % -> under 0.1 % in the idle, in band, Odo's tear area 12.4k -> 3.1k. Reviewers' faults: sheets between an arm and the body or between the thighs (fill rule tightened after the review, not re-reviewed), blotchy or blurred repaint on surfaces the source never had (Odo's arms and shoulder, Kharra's cape inside), a grey slab carried over on Kharra, loose shards on Saskia, about 1 % specks left in some motion frames. Kharra's model also has no crown or beard, against canon. |
| P0-R1 | odo (route b: regenerated from art) | claude/hero-solids-1c4b62, sources in unity/Tools~/artgen/sources/odo | body generated without the club, club as its own part on hand_r. Body P0 PASS (see 0, open 0, 9,600 triangles), club P0 PASS (1,500). Rigged with the club: 11,100 triangles (Common band), no open edges, see-through at most 0.17 % in the idle, run, punch, kneel and death, tear area 1.2k (old line 12.4k). Independent Fable review 2026-12-05: FAIL. Passed: solid from every angle, portrait match of the body (hood, mantle, strap, wraps, build), no webbing. Failed: the club is far smaller than the portrait's log and passes through the mantle, hood and belly in the idle, Jog and both punches; belly skin crumples into shards in Hit_Kneel and Defeat_Slump and the torso twists thin in Jog; the trailing shin stretches to a spike in the kneel. Second review (club slung over the shoulder, belly blended to the spine): FAIL. Fixed and confirmed: belly, webbing, solid body, club clear of the body in every clip. Still failing: right shoulder, pec and strap break into shards in Hit_Kneel, Defeat_Slump and Jog; black polygons and a small hole at the right flank and armpit; feet are thin wedges that read as spikes; the hood lip hides his eyes at the battle camera; the club's sawn end is a lime-green disc that reads as a gem from the front and battle-right. Body v3 (hood off the brow, round feet, flat strap; club end toned to dull olive): P0 PASS; rigged with the club 11,100 triangles, 0 % see-through in nine checked poses, tear area 0.6k. Third review: FAIL. Now passing: solid in every pose (0 %), face and eyes visible, shoulders and strap whole in the run, kneel and slump, belly, portrait match of the body. Still failing: the club head swings into the hood in Punch_Cross, Hit_Chest and Death01 and its sawn end still reads as a green disc; the strap stretches to the wrist in Death01; the feet turn to pointed wedges in profile in the slump and kneel; a few black triangles and a pale line on the left flank. Fourth review (club low on the back on spine_02, wood end, strap and feet rules): FAIL on three small faults; the club, face, shoulders, chest strap and belly pass. Left: the strap's lower end follows the right arm in Death01; the trailing foot is a pointed blade in the kneel and slump; small black triangles on the left flank. Two further box-rule tries made the arms stretch and were reverted: these three spots need weight painting. Fifth review (fast-path body, per-vertex foot weights): FAIL, narrow. Now also passing: feet in every game camera, strap, flanks, wrist wraps, club in every clip. Left: a pale wedge at the front of each shoulder under the mantle edge that stands proud of the arm (hero-page cameras), and the mantle hem at the right armpit pulled into teeth in Death01 (battle-left). The reviewer asks for the shoulder to be confirmed in a lit, smoothed view. Sixth review (soft-edged rules): FAIL on the pecs riding on the arms and the club through the left wrist in the walk. Seventh review (chest rule, club 1.02 m; the reviewer rendered every clip and measured club overlap at 24 times per clip): FAIL. Solid (worst 0.09 %), no webbing, feet, belly, flanks and silhouette pass. Left: the club's low end still passes through the left forearm in the walk (about 6 cm; it sits 0.3 cm from the arm at rest) and its head meets the right upper arm in the run and the hood in Hit_Chest; a painted dot on each upper arm reads as a second pair of nipples and the tops of the arms are painted chest-pale (texture, not weights); shards at the left armpit in Death01; the strap smears in the run. With the lead for a decision on the club carry and the texture marks. NOT in heroes_hd or a build. |
| P1-S1 | perpetua nettle kharra rook | (filled offline, not committed) | superseded: these go through P0 |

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

Lead's decisions (2026-12-05): no duplicated geometry for single-layer cloth. Those heroes go in
`Resources/TwoSided.txt` and the shader draws both faces (branch art/hero-two-sided, cb1e547f). Geometry patches are
only for real holes (open backs, skulls). Decimate to the rarity band in the same pass. That removes the LOD1 blocker;
the grey texels remain P4 work.

## Sweep (2026-12-05, before any P1 fix)
`node solid_check.mjs all` on main 7b8c148f. 38 heroes are red (≥ 3 %), almost all of them image-to-3D: the generator
never made the surfaces it could not see (L087). Worst first: perpetua 26, nettle 17.7, wenna 17.6, odo 17.2,
marrow 16.9, kharra 16.8, caspian 15.4, lune 15.0, rook 14.8, benedict 14.2, maelis 13.9, holt 13.5, barley 12.9,
saskia 12.9, hartwin 12.8, obrecht 11.2, nell 11.2, fennick 10.4, brega 9.2, lazlo 9.0, wendel 9.0, vorgrim 8.1,
vex 7.9, brannoc 6.9, corran 6.8, neve 6.7, rhosyn 6.4, morvoren 6.4, aurex 6.2, thessaly 6.1, astrid 5.6, faelan 5.0,
aurelia 4.9, ilsabet 4.7, nyssa 4.5, gloam 4.4, wystan 4.2, jasper 4.0. Kit heroes mostly score 1.5-2 % from brims
and sleeve or boot openings seen from below; they are checked by eye (amber).
