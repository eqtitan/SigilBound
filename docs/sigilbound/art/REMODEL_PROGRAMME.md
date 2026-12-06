# Hero remodel programme (art director, 2026-12-04)

**Goal (owner):** heroes that amaze players with their quality and detail. The rarity-band audit (PRs #89, #93, #98,
#102, #103) trimmed what it safely could and left **78 heroes "over band until remodel"** (`rarity_bands.json`
`overUntilRemodel`) and **20 heroes under their band** (to regenerate). Ashmira is the approved exception, so the
programme covers **98 heroes**. Many of them also carry the old faults: fused image-to-3D shells, floating pieces,
open holes, faceted faces and torn cloth (MODEL_AUDIT.md, tear_game.txt).

Every remodel uses the **separate-parts pipeline** (SKELETON_LIBRARY 7.3, art-pipeline skill 1b) and is built **inside
its rarity band** (MODEL_STANDARD 5a) with the **full physics standard** (L039). Nothing is redesigned: each hero stays
faithful to its portrait and identity (ART_DIRECTION 1.5). The owner picks every concept and approves every
before/after sheet.

## 1. How each hero is remodelled

**Production-ready heroes (owner, 2026-12-04):** "We aim for production ready heros." Every visible fault found in the offline sweep or the real build is fixed before the owner's sheet, including faults that need new parts (a new base body, a regenerated item, cloth on chains). Never offer ship-then-fix or a follow-up wave for a fault already seen.

| Step | What | Tool | Gate |
|---|---|---|---|
| 1 | Two concept options, full body, **the shipped portrait as the identity reference** (face, colours, outfit, weapon) | `artgen/fal_image.py --ref portrait_<id>.jpg` (nano-banana edit) or `gemini_image.py` | **owner pick** |
| 2 | Base body without accessories (2 variants, pick the one with a clear leg gap) | `prompts/base_body.txt` | art director |
| 3 | One image per accessory: helm/hat, weapon, shield, cape (laid flat, from behind) | `prompts/accessory.txt` | cut-out checked over magenta (L098) |
| 4 | 3D: body at `--simplify 0.9 --steps 25` (about 10k tris, L131); items small with `--tris` | `cutout.py`, `fal_trellis.py` | raw mesh looked at from the BACK (L098) |
| 5 | Rig on the library skeleton: landmarks on the body, not the box (L065, L071) | `i3d_prep.py`, landmarks, `i3d_rig.py`, `rig_audit.mjs` | thigh L/R near 1, mid-line within 8 cm |
| 6 | Attach parts: props rigid on their socket, capes `:chain` (cape kind, chains from 20), tails code-built (L133); **shields on the OUTER forearm** (owner rule 2026-12-04: the back of the arm, away from the body, face out, top toward the elbow; never the inner forearm or floating in the hand): socket `shield`, not the legacy `shield_arm` (L239) | `accessory_attach.py` | printed scale near 1 (L132) |
| 7 | Physics standard: body colliders from measured girth, chains classified, `SpringRigs` entry | `BodyColliderData`, `RigProfiles`, `SpringRigs` | PhysicsTests |
| 8 | Maps and face: normal + AO bake, mask (metal only on metal, L023), face rig (blink, jaw, smile/frown) | `bake-maps.mjs`, `hd_materials.py`, `face-rig.mjs --check` | face check sheet |
| 9 | Every clip the hero plays, every 2nd frame, battle camera both sides + menu + head top/side | character-td sweep | one bad frame = not done (L008) |
| 10 | Before/after sheets: hero page and battle, front and back | `mkba.py` | **owner approval** |
| 11 | Real build: dispatch with `clip_heroes` = the wave, smoke gallery + SBTEAR lines, record in `tear_game.txt` | CI (ask the lead) | tear gate, L004/L145 |
| 12 | Gates: `prepare-models`, tests "All checks passed.", CompileCheck 0, APK < 190 MB; take the hero out of `overUntilRemodel` (an under-band hero leaves "under" by its new count; there is no list) and re-measure its `tear_baseline.txt` line, which holds untrimmed real-build values | Tests~, PolyBandTests | lead merges |

Per hero budget at band: Common 8-12k, Rare 12-15k, Epic 15-19k, Legendary 19-24k (body about 60-70%, items the rest).
Maps stay 1024 for Common and Rare; Epic and Legendary are generated at 2048 sources but ship at 1024 until Play Asset
Delivery is decided (POLY_BUDGET_AUDIT texture decision).

Build on the remodel tools of `aaa/remodels-4` (Holt, Odo, Barley): `i3d_repaint_pale.py` for the hidden side TRELLIS guesses pale or black (L199), the `mantle` socket for collars and pauldrons that stand off the body (L184), and its `build_remodels_1203.sh` as the per-hero build script pattern.

Pipeline traps that apply to every hero: weapons held down at the side, never on a shoulder (L009); legs apart; no
flames, mist or particles in the concept (fire is VFX, not mesh); items whose parts must move (chains, lanterns on
hinges) are built procedurally (L050); a fused prop is turned about the grip (L105); Blender 5.2 action names (L106).

## 2. Ranking: who goes first

Two scores, multiplied:

- **Visibility (how often players see the hero):** ownership by rarity (Common and Rare are owned by nearly every
  player: Worn shards roll 70% Common / 27% Rare), **+5 for the three starters** (ysolde, hask, corvan) and the two heroes
  every new player gets (pell, odo), plus **campaign enemy slots** counted from `Game.StageWaves` (a port of the seeded
  picks: Act I's 60 stages draw only from the classic 24 heroes, about 16-21 slots each; Act II's 30 stages spread over
  all 160, about 1 each), plus boss appearances.
- **Quality debt:** how far outside its band, image-to-3D fused shell (+2), floating pieces, blended props, open holes,
  missing face lock, thigh imbalance (MODEL_AUDIT.md, 2026-12-01), and the in-game tear area (tear_game.txt).

**Wave order:** the classic 24 heroes on the list first (starters and the enemies of the whole first act), then the
under-band Legendaries (the showcase heroes on banners), then everyone else by score. Corvan and Odo are in band already
and not on the list. Heroes an open PR or another session is changing are skipped until it lands (asked of the lead
before each wave).

## 3. Waves

Who owns what (lead, 2026-12-04): heroes in `overUntilRemodel` belong to this programme (a remodel replaces the trim). The 20 under-band regenerations (poly-audit batch 5) belong to this programme too (agreed with poly-audit 2026-12-04; it keeps the trims). **Parked** heroes are taken by another session and rejoin the ranking when that work lands: stage 14 / must-fix-models (vex; marrow, astrid and caspian moved to wave R1) and poly-audit batch 4 (the Epics being trimmed now). Hero-shading and anim-polish work on every hero, so new models pick up their shader and motion.

| Wave | Heroes |
|--:|---|
| 1 | hask, wren, pell, kettle, mira, ysolde |
| R1 (repairs) | wenna, fennick, lune, marrow, astrid, caspian: failed stage 14 art gate with real in-game tears and their re-rig PRs (#80, #82) were pulled (owner, 2026-12-04); they ship torn until this lands, so R1 goes before wave 2. Concepts: `remodels/r1/`. Owner picks (2026-12-04): Wenna A, Fennick A, Lune B, Marrow A, Astrid B, Caspian A; built on aaa/remodel-r1 (separate parts, build table in `remodels/r1/README.md`), real-build proof pending |
| 2 | tamsin, maelis, gorrum, lumen, velka, nyx |
| 3 | obrecht, aurex, nyssa, kharra, morvoren, hartwin |
| 4 | vessa, aveline, vorgrim, hollis, ronan, bram |
| 5 | cole, merrit, perrin, jory, linnet, abel |
| 6 | dace, tansy, silas, loam, rhea, sorrel |
| 7 | pike, tallow, hobb, tobias, edric, vesper |
| 8 | ivo, grimsby, dorian, kestrel, briar, emeric |
| 9 | mungo, drift, dulcie, wynn, hale, morag |
| 10 | neve, tilly, corran, orla, sienna, rhosyn |
| 11 | saoirse, dunstan, jasper, amber, talvo, marisol |
| 12 | saskia, greta, ansel, clover, mabon, isla |
| 13 | sprig, hettie, pernille, corwin |
| G1 (gowns) | aurelia, hilde, imogen, liora, lyra: owner-approved addition (2026-12-04; Liora and Lyra added the same day: their gowns stay a stiff raised block when they lie in Defeat_Slump, seen in both batch 4 builds). Their long gowns swing out as one stiff, stretched panel in Sword_Attack and bunch at the hips in Death01. Each is remodelled with the gown as its **own cloth piece** (generated alone, laid flat; base body in leggings or a short underskirt) on spring chains with the floor clamp (FloorBand, L043), per the separate-parts rule (SKELETON_LIBRARY 7.3). **Starts after poly-audit's batch 4 (#103) lands**, since all three are in it; slotted as the next wave once that merges. |
| T1 (Titan) | kharvok (the Ashen Titan, boss): owner-approved addition (2026-12-04). Up close in the Titan cinematic its crack lines are jagged and pixelated, the shoulder spikes are flat chunky polygons and the outline is stair-stepped. Concepts for the owner's pick first, keeping its identity (dark rock body, molten cracks, horns); rebuilt up to the 40k boss band with emissive crack maps that work with the effects session's molten crack shader. **Scheduled after R1.** |
| parked | kaito (poly-audit batch 4), thrain (poly-audit batch 4), vex (stage 14 / must-fix), faelan (poly-audit batch 4), hendrick (poly-audit batch 4), lucan (poly-audit batch 4), ysra (poly-audit batch 4), kasimir (poly-audit batch 4), liora (poly-audit batch 4), elowen (poly-audit batch 4), oswin (poly-audit batch 4), cinder (poly-audit batch 4), calder (poly-audit batch 4), rowan (poly-audit batch 4), wendel (poly-audit batch 4), brann (poly-audit batch 4), malachar (poly-audit batch 4), umbra (poly-audit batch 4), ambrose (poly-audit batch 4) |

Wave 1 is the two starters and both free team-mates, plus the Act I regulars every player fights (15-21 enemy slots each), all kit heroes 40-75% over band. Wave 2 is the rest of the Act I regulars on the list (Maelis is an image-to-3D shell at half his band). Waves 3-4 open with the nine Legendary image-to-3D shells far under band (the showcase heroes on banners). After that, heroes go by score, starting with the Commons with the worst in-game tears (700-1060) and floating pieces.

The order after wave 2 is a proposal: it is re-ranked after each wave with the latest audit and tear numbers and the parked list.

## 4. Cost

| Item | Count per hero | Unit | Per hero |
|---|--:|--:|--:|
| Concept options (portrait as reference) | 2 | 4 c | 8 c |
| Base body | 2 | 4 c | 8 c |
| Accessory images (helm, weapon, shield/cape) | 2-3 | 4 c | 8-12 c |
| TRELLIS models (body + items) | 3-4 | 2 c | 6-8 c |
| **Planned** | | | **30-36 c** |
| Retries allowance (+50%: drifted concepts, bad cut-outs, a second body) | | | 15-18 c |
| **With retries** | | | **about 45-55 c** |

- **One wave of 6:** about **$1.80-2.20 planned, up to $3.30** with retries.
- **Whole programme (98 heroes, 76 free now and 22 parked):** about **$30-35 planned, up to $54** with retries.
- CI time: one measuring build per wave (plus one re-run when a gate fails). Paid image and model calls are logged per
  wave in `docs/sigilbound/art/remodels/<wave>/SPEND.md`.

## 5. Full ranking

Visibility and quality debt are the scores of section 2. "Enemy slots" counts every appearance in the 90 campaign stages.

| Wave | Hero | Rarity | Build today | List | LOD0 now | Band | Enemy slots | In-game tear area | Audit (2026-12-01) | Visibility | Quality debt |
|---|---|---|---|---|--:|---|--:|--:|---|--:|--:|
| 1 | hask (Hask the Unbowed) | Rare | kit | over until remodel | 20.0k | 12-15k | 21 (boss 2) | 518 | blended props 1, holes 13.0% | 12 | 3.6 |
| 1 | wren (Sister Wren) | Common | kit | over until remodel | 17.0k | 8-12k | 16 | 970 | floating pieces 6, holes 17.3% | 5.7 | 6.1 |
| 1 | pell (Pell Cinderbrook) | Common | kit | over until remodel | 18.0k | 8-12k | 21 | 441 | ok | 11 | 2.7 |
| 1 | kettle (Kettle Gravejaw) | Common | kit | over until remodel | 21.0k | 8-12k | 15 | 516 | floating pieces 2, holes 5.2% | 5.5 | 5.1 |
| 1 | mira (Mira Saltwhistle) | Common | kit | over until remodel | 17.5k | 8-12k | 16 | 74 | floating pieces 3, holes 20.9% | 5.7 | 4.7 |
| 1 | ysolde (Ysolde Emberlash) | Rare | kit | over until remodel | 18.0k | 12-15k | 20 | 133 | floating pieces 1, holes 10.3% | 11 | 2.3 |
| 2 | tamsin (Tamsin Reedvane) | Rare | kit | over until remodel | 20.0k | 12-15k | 20 | 99 | floating pieces 2, holes 17.7% | 6 | 3.8 |
| 2 | maelis (Maelis Deepcurrent) | Epic | image-to-3D shell | under, regenerate | 7.5k | 15-19k | 15 | - | floating pieces 1 | 4.5 | 4.9 |
| 2 | gorrum (Gorrum Slagheart) | Rare | kit | over until remodel | 19.0k | 12-15k | 18 | 602 | blended props 1, holes 13.7% | 6 | 3.5 |
| 2 | lumen (Lumen Varro) | Rare | kit | over until remodel | 17.0k | 12-15k | 19 (boss 1) | 616 | floating pieces 1, blended props 2 | 6.5 | 2.6 |
| 2 | velka (Velka Driftmourn) | Rare | kit | over until remodel | 25.0k | 12-15k | 20 | - | ok | 6 | 2.7 |
| 2 | nyx (Nyx Hollowstep) | Rare | kit | over until remodel | 19.0k | 12-15k | 13 | 127 | floating pieces 1, holes 14.9% | 5.2 | 2.9 |
| 3 | obrecht (Obrecht) | Legendary | image-to-3D shell | under, regenerate | 8.9k | 19-24k | 1 | - | blended props 5, holes 3.7% | 2.7 | 6 |
| 3 | aurex (Aurex Lightsworn) | Legendary | image-to-3D shell | under, regenerate | 11.9k | 19-24k | 1 | - | floating pieces 3, holes 4.5% | 2.7 | 5.4 |
| 3 | nyssa (Nyssa Duskwing) | Legendary | image-to-3D shell | under, regenerate | 7.5k | 19-24k | 0 | - | blended props 1, no face lock | 2.5 | 5.8 |
| 3 | kharra (Kharra Titanborn) | Legendary | image-to-3D shell | under, regenerate | 8.4k | 19-24k | 1 | - | floating pieces 1 | 2.7 | 5.2 |
| 3 | morvoren (Morvoren) | Legendary | image-to-3D shell | under, regenerate | 17.3k | 19-24k | 0 | - | floating pieces 3 | 2.5 | 3.7 |
| 3 | hartwin (Hartwin Sunhorn) | Legendary | image-to-3D shell | under, regenerate | 16.4k | 19-24k | 0 | - | floating pieces 1, no face lock | 2.5 | 3.6 |
| 4 | vessa (Vessa Silkmourne) | Legendary | image-to-3D shell | under, regenerate | 17.4k | 19-24k | 0 | - | thigh L/R 99.00 | 2.5 | 3.4 |
| 4 | aveline (Aveline Skyloom) | Legendary | image-to-3D shell | under, regenerate | 15.2k | 19-24k | 0 | - | (open PR) | 2.5 | 3 |
| 4 | vorgrim (Vorgrim Ashscale) | Legendary | image-to-3D shell | under, regenerate | 17.0k | 19-24k | 0 | - |  | 2.5 | 2.5 |
| 4 | hollis (Hollis Shade) | Common | kit | over until remodel | 21.0k | 8-12k | 1 | 1059 | floating pieces 4, holes 5.4% | 3.2 | 6.5 |
| 4 | ronan (Ronan Stoutbarrow) | Common | kit | over until remodel | 21.0k | 8-12k | 1 | 905 | floating pieces 3, holes 3.6% | 3.2 | 6 |
| 4 | bram (Bram Wetherby) | Common | kit | over until remodel | 21.0k | 8-12k | 2 | 747 | floating pieces 2, holes 5.8% | 3.3 | 5.5 |
| 5 | cole (Cole Ashworth) | Common | kit | over until remodel | 22.0k | 8-12k | 2 | 698 | floating pieces 2, holes 5.8% | 3.3 | 5.4 |
| 5 | merrit (Merrit Vellum) | Common | kit | over until remodel | 20.0k | 8-12k | 1 | 255 | floating pieces 4, blended props 1, holes 10.0% | 3.2 | 5.7 |
| 5 | perrin (Perrin Gullsby) | Common | kit | over until remodel | 20.0k | 8-12k | 1 | 364 | floating pieces 8, holes 10.0% | 3.2 | 5.6 |
| 5 | jory (Jory Saltline) | Common | kit | over until remodel | 21.0k | 8-12k | 2 | 584 | floating pieces 2, holes 5.7% | 3.3 | 5.2 |
| 5 | linnet (Linnet Reedpipe) | Rare | kit | over until remodel | 25.0k | 12-15k | 1 | 169 | floating pieces 3, holes 14.9% | 3.2 | 5.4 |
| 5 | abel (Abel Millstone) | Common | kit | over until remodel | 19.0k | 8-12k | 2 | 810 | floating pieces 1, holes 7.0% | 3.3 | 4.7 |
| 6 | dace (Dace Sootworth) | Common | kit | over until remodel | 21.0k | 8-12k | 0 | 537 | floating pieces 2, holes 5.2% | 3 | 5.1 |
| 6 | tansy (Tansy Burrfoot) | Common | image-to-3D shell | under, regenerate | 5.9k | 8-12k | 3 (boss 1) | - | no face lock | 4 | 3.8 |
| 6 | silas (Silas Penumbra) | Rare | kit | over until remodel | 20.0k | 12-15k | 3 | 338 | floating pieces 2, blended props 2, holes 12.0% | 3.5 | 4.3 |
| 6 | loam (Loam Bracken) | Common | kit | over until remodel | 21.0k | 8-12k | 0 | 767 | holes 7.0% | 3 | 4.9 |
| 6 | rhea (Rhea Lumen-Kin) | Rare | kit | over until remodel | 25.0k | 12-15k | 0 | - | floating pieces 2, holes 14.7% | 3 | 4.7 |
| 6 | sorrel (Sorrel Duskmere) | Rare | kit | over until remodel | 21.0k | 12-15k | 1 | 808 | floating pieces 2, holes 5.8% | 3.2 | 4.2 |
| 7 | pike (Pike Saltgrave) | Rare | kit | over until remodel | 21.0k | 12-15k | 1 | 322 | floating pieces 8, holes 7.0% | 3.2 | 4.2 |
| 7 | tallow (Tallow Firth) | Common | kit | over until remodel | 18.0k | 8-12k | 2 | 530 | floating pieces 2, blended props 1 | 3.3 | 4 |
| 7 | hobb (Hobb Lanternjaw) | Common | kit | over until remodel | 19.0k | 8-12k | 0 | 335 | floating pieces 1, blended props 1, holes 9.5% | 3 | 4.4 |
| 7 | tobias (Tobias Reed) | Rare | kit | over until remodel | 22.0k | 12-15k | 0 | 341 | floating pieces 4, holes 5.1% | 3 | 4.4 |
| 7 | edric (Edric Millsail) | Rare | kit | over until remodel | 21.0k | 12-15k | 3 (boss 1) | 764 | floating pieces 1 | 4 | 3.3 |
| 7 | vesper (Vesper Gloam) | Rare | kit | over until remodel | 22.0k | 12-15k | 2 | 114 | floating pieces 1, holes 17.3% | 3.3 | 3.9 |
| 8 | ivo (Ivo Brightmantle) | Rare | kit | over until remodel | 21.0k | 12-15k | 2 | 642 | floating pieces 2, blended props 1 | 3.3 | 3.8 |
| 8 | grimsby (Grimsby Boneweaver) | Rare | kit | over until remodel | 19.0k | 12-15k | 2 | 380 | floating pieces 14, holes 4.6% | 3.3 | 3.6 |
| 8 | dorian (Dorian Lowe) | Rare | kit | over until remodel | 18.0k | 12-15k | 2 | 362 | floating pieces 2, holes 16.0% | 3.3 | 3.5 |
| 8 | kestrel (Kestrel Vane) | Rare | kit | over until remodel | 19.0k | 12-15k | 2 (boss 1) | 109 | floating pieces 2, holes 11.9% | 3.8 | 3 |
| 8 | briar (Briar Wildroot) | Rare | kit | over until remodel | 22.0k | 12-15k | 0 | 111 | floating pieces 1, holes 17.3% | 3 | 3.9 |
| 8 | emeric (Emeric Larkspur) | Rare | kit | over until remodel | 22.0k | 12-15k | 2 | 311 | holes 12.5% | 3.3 | 3.4 |
| 9 | mungo (Mungo Barrelhand) | Rare | kit | over until remodel | 20.0k | 12-15k | 3 | 871 | floating pieces 1 | 3.5 | 3.2 |
| 9 | drift (Drift Coldfoot) | Common | kit | over until remodel | 20.0k | 8-12k | 1 | 281 | holes 4.2% | 3.2 | 3.5 |
| 9 | dulcie (Dulcie Oventhorne) | Common | kit | over until remodel | 15.0k | 8-12k | 1 | 1429 | floating pieces 1, holes 5.8% | 3.2 | 3.4 |
| 9 | wynn (Wynn Brightfeather) | Rare | kit | over until remodel | 21.0k | 12-15k | 2 | 281 | holes 13.5% | 3.3 | 3.2 |
| 9 | hale (Hale Sunforge) | Rare | kit | over until remodel | 22.0k | 12-15k | 2 | 538 | floating pieces 1 | 3.3 | 3.2 |
| 9 | morag (Morag Kelpwright) | Common | kit | over until remodel | 15.0k | 8-12k | 2 | 85 | floating pieces 7, holes 5.8% | 3.3 | 3.1 |
| 10 | neve (Neve Conchcaller) | Rare | image-to-3D shell | under, regenerate | 9.9k | 12-15k | 0 | - | floating pieces 1 | 3 | 3.3 |
| 10 | tilly (Tilly Mothwing) | Common | kit | over until remodel | 15.0k | 8-12k | 1 | 67 | floating pieces 5, holes 5.8% | 3.2 | 3.1 |
| 10 | corran (Corran Highstep) | Rare | image-to-3D shell | under, regenerate | 9.4k | 12-15k | 1 | - | (open PR) | 3.2 | 3.1 |
| 10 | orla (Orla Greywater) | Rare | kit | over until remodel | 25.0k | 12-15k | 1 | - | floating pieces 1 | 3.2 | 3.1 |
| 10 | sienna (Sienna Firethorn) | Rare | kit | over until remodel | 19.0k | 12-15k | 1 | 118 | floating pieces 1, holes 15.7% | 3.2 | 3 |
| 10 | rhosyn (Rhosyn Slingcoal) | Rare | kit | over until remodel | 20.0k | 12-15k | 0 | 148 | floating pieces 1, holes 12.3% | 3 | 3 |
| 11 | saoirse (Saoirse Wraithmoor) | Rare | kit | over until remodel | 19.0k | 12-15k | 2 | 120 | floating pieces 1, holes 11.5% | 3.3 | 2.6 |
| 11 | dunstan (Dunstan Oaken) | Rare | kit | over until remodel | 21.0k | 12-15k | 0 | 450 | blended props 1 | 3 | 2.7 |
| 11 | jasper (Jasper Blackcard) | Rare | image-to-3D shell | under, regenerate | 11.3k | 12-15k | 2 | - |  | 3.3 | 2.3 |
| 11 | amber (Amber Glasswright) | Rare | kit | over until remodel | 18.0k | 12-15k | 1 | 105 | holes 16.7% | 3.2 | 2.4 |
| 11 | talvo (Talvo Brassfang) | Epic | image-to-3D shell | under, regenerate | 11.0k | 15-19k | 0 | - | floating pieces 1 | 2 | 3.7 |
| 11 | marisol (Marisol Wavecrest) | Rare | kit | over until remodel | 18.0k | 12-15k | 4 (boss 1) | 113 | floating pieces 1, holes 4.4% | 4.2 | 1.8 |
| 12 | saskia (Saskia Emberbark) | Epic | image-to-3D shell | under, regenerate | 11.3k | 15-19k | 0 | - | (open PR) | 2 | 3.2 |
| 12 | greta (Greta Brineknot) | Common | kit | over until remodel | 15.0k | 8-12k | 0 | 61 | holes 5.8% | 3 | 1.6 |
| 12 | ansel (Brother Ansel Smokewright) | Rare | kit | over until remodel | 17.0k | 12-15k | 1 | 297 | floating pieces 1 | 3.2 | 1.4 |
| 12 | clover (Clover Kitewright) | Common | kit | over until remodel | 13.0k | 8-12k | 1 | 67 | floating pieces 1, holes 6.1% | 3.2 | 1.4 |
| 12 | mabon (Mabon Sandglass) | Rare | kit | over until remodel | 17.0k | 12-15k | 0 | 288 | floating pieces 1 | 3 | 1.4 |
| 12 | isla (Isla Fenlight) | Common | kit | over until remodel | 13.0k | 8-12k | 0 | 71 | floating pieces 1, holes 6.1% | 3 | 1.4 |
| 13 | sprig (Sprig Mosslight) | Common | kit | over until remodel | 15.0k | 8-12k | 3 | 69 | ok | 3.5 | 1.1 |
| 13 | hettie (Hettie Sunfield) | Common | kit | over until remodel | 13.0k | 8-12k | 1 | 73 | holes 6.1% | 3.2 | 1 |
| 13 | pernille (Pernille Strings) | Common | kit | over until remodel | 13.0k | 8-12k | 2 | 68 | holes 5.8% | 3.3 | 0.9 |
| 13 | corwin (Corwin Blackthorn) | Rare | kit | over until remodel | 17.0k | 12-15k | 2 | 180 | ok | 3.3 | 0.8 |
| parked | kaito (Kaito Stormrend) | Epic | kit | over until remodel | 22.0k | 15-19k | 19 | - | holes 12.9% | 5 | 1.7 |
| parked | thrain (Thrain Ashforge) | Epic | kit | over until remodel | 21.0k | 15-19k | 18 (boss 1) | - | holes 4.0% | 5.5 | 0.8 |
| parked | vex (Vex Hollowking) | Legendary | image-to-3D shell | under, regenerate | 15.0k | 19-24k | 1 | - | floating pieces 1, thigh L/R 10.29 | 2.7 | 4.4 |
| parked | faelan (Faelan Galeheart) | Epic | kit | over until remodel | 21.0k | 15-19k | 1 | - | floating pieces 4, holes 13.9% | 2.2 | 3.1 |
| parked | hendrick (Captain Hendrick Prowe) | Epic | kit | over until remodel | 21.0k | 15-19k | 2 | - | blended props 2, holes 20.0% | 2.3 | 2.5 |
| parked | lucan (Lucan Brightshield) | Epic | kit | over until remodel | 22.0k | 15-19k | 0 | - | blended props 2, holes 19.1% | 2 | 2.7 |
| parked | ysra (Ysra Nightbloom) | Epic | kit | over until remodel | 22.0k | 15-19k | 1 | - | floating pieces 1, holes 17.3% | 2.2 | 2.5 |
| parked | kasimir (Kasimir Brand) | Epic | kit | over until remodel | 20.0k | 15-19k | 2 | - | blended props 2, holes 21.3% | 2.3 | 2.3 |
| parked | liora (Liora Tidesinger) | Epic | kit | over until remodel | 23.0k | 15-19k | 1 | - | floating pieces 5 | 2.2 | 2.3 |
| parked | elowen (Elowen Brightwater) | Epic | kit | over until remodel | 20.0k | 15-19k | 3 | - | floating pieces 1, holes 15.7% | 2.5 | 1.9 |
| parked | oswin (Oswin Dawnspear) | Epic | kit | over until remodel | 20.0k | 15-19k | 0 | - | floating pieces 2, blended props 1, holes 12.3% | 2 | 2.3 |
| parked | cinder (Cinder Vale) | Epic | kit | over until remodel | 21.0k | 15-19k | 0 | - | floating pieces 3, holes 7.2% | 2 | 2.2 |
| parked | calder (Calder Stormglass) | Epic | kit | over until remodel | 21.0k | 15-19k | 0 | - | floating pieces 3, holes 5.4% | 2 | 2.1 |
| parked | rowan (Rowan Thornheart) | Epic | kit | over until remodel | 20.0k | 15-19k | 2 | - | holes 17.8% | 2.3 | 1.7 |
| parked | wendel (Wendel Hivewarden) | Epic | kit | over until remodel | 20.0k | 15-19k | 2 | - | floating pieces 5 | 2.3 | 1.7 |
| parked | brann (Brann Emberfist) | Epic | kit | over until remodel | 20.0k | 15-19k | 2 | - | floating pieces 1, holes 12.5% | 2.3 | 1.7 |
| parked | malachar (Malachar Gloomhand) | Epic | kit | over until remodel | 22.0k | 15-19k | 2 | - | holes 3.6% | 2.3 | 0.9 |
| parked | umbra (Umbra Veilkin) | Epic | kit | over until remodel | 21.0k | 15-19k | 0 | - | ok | 2 | 0.4 |
| parked | ambrose (Ambrose Keywarden) | Epic | kit | over until remodel | 21.0k | 15-19k | 0 | - | ok | 2 | 0.4 |

Re-run: the ranking script lives with the wave notes (`docs/sigilbound/art/remodels/rank.mjs`); it reads `GameData.cs`,
`rarity_bands.json`, `POLY_BUDGET_AUDIT.csv`, `MODEL_AUDIT.md` and `tear_game.txt`.

## 6. Status

| Wave | Concepts | Owner pick | 3D + rig | Before/after approved | Real build | Merged |
|--:|---|---|---|---|---|---|
| 1 | done (12 images, 48 c) | Hask B, Pell A, Ysolde A, Wren A, Kettle A, Mira A | built, offline sweep done (aaa/remodel-wave1; $1.66 total) | waiting on the real build | to dispatch | - |
