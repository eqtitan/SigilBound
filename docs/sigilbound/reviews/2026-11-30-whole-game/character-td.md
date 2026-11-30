# Character TD review - heroes, creatures, Titan on main 3e4a408

Reviewer: character TD (review only; no repo file edited, nothing committed, no prepare-models, no dotnet run).
Evidence: smoke run 46481287559 (perf/textures-lod = main), folder
`<scratchpad>/smoke-46481287559`
(file names below are relative to it). The contact sheets I built and looked at are in
`<scratchpad>/ctdrev/`
(`p-<legacy|library>-<hero>.jpg` = every pilot frame, `c-<lazlo|aveline>-<front|back>.jpg` = every clip-check frame,
`s-capes.jpg`, `s-titan.jpg`, `s-creature.jpg`, `g1-g3.jpg` = all 40 galleries, `z-*.jpg` / `*_zoom.png` = close-ups).
Offline measurements: node scripts in the same folder (`glbstat.mjs`, `flat.mjs`, `weld.mjs`, `lodprop.mjs`, `w34.mjs`,
`wsort.mjs`), all read-only on `unity/Tools~/models/heroes_hd` and `unity/Assets/StreamingAssets/Models/heroes_hd`.

What I looked at, frame by frame: all 792 pilot frames (6 heroes x legacy + library x 11 states x 6), all 288 clip-check
frames (Lazlo, Aveline, 12 clips x 6 times x front/back + detail screens), the 78 cape-tour frames, the 7 Titan shots,
the 3 creature shots, all 40 gallery shots, battle-start/mid. Gallery and battle shots only show the idle / a single
moment, so for the other ~150 heroes I have no per-clip verdict (see H3).

---

## Critical

### C1. Aveline (re-rigged 2026-11-30, shipped as SHIP) is broken in the real build
- **Cast (Spell_Simple_Shoot), every frame, front view:** the torso, head and hair fold forward off the gown, and the
  gown's bodice is an empty open shell beside them. `1167..1172-clip-aveline-front-Spell_Simple_Shoot-0..5.jpg`
  (zoom: `ctdrev/z-ave.jpg`, `z-ave2.jpg`). From behind the same frames look upright (`1245-...back-Spell_Simple_Shoot-0`), so a
  back-only or bind-pose check misses it. She is a Support and casts often.
- **Death01 k2-5:** the gown lies on its own, the upper body and hair shards lie apart from it (`1205..1208-...front-Death01-*`);
  from behind only the gown is visible (`1283..1286-...back-Death01-*`).
- **Wings:** from behind (the camera side for ally heroes in battle) the wing backs are flat untextured white sheets with black
  rims in every clip (`c-aveline-back.jpg`, e.g. `1221-...back-Idle_Loop-0`, `1245-...Spell_Simple_Shoot-0`). In Run k1-4,
  Sword_Attack k2-3 and Hit_Kneel k1-3 they flip out as big white blades round her (`1164-...front-Sword_Attack-3`,
  `1192-...front-Hit_Kneel-1`, `1234..1237-...back-Run-*`). Defeat_Slump k4-5: only white wing curves and gown (`1213`, `1214`, `1291`, `1292`).
- rig_audit still FLAGs her: thigh L/R 0.01, head x 0.28 m (output below).
- **Proposed fix:** do not count her as approved. (1) Waist: the bodice above the waist must follow spine_01/02, not the
  pelvis/gown blend; re-weight the gown top band in i3d_refit (reweightBox on the bodice, keepWeights on the skirt) and judge
  Spell_Simple_Shoot from the FRONT. If that fails, use a per-hero cast override (Spell_Simple_Enter or the Ult_Blessing
  hold, both of which keep her upright in `c-aveline-front.jpg`). (2) Wings: split wings + blown hair as a separate rigid
  part, and either give the backs the front texture (mirror the UVs onto the back faces) or cull them. (3) Re-sweep both sides of
  every clip in the real build before calling it SHIP again.

---

## High

### H1. Corran (pilot hero, library rig in game) - staff in pieces, rig still flagged
- Library pass (what the game plays: `RigProfiles.Migrated`): the staff shaft and its head float apart and away from the hand in every
  clip; idle holds the staff head beside his knee (`631..636-pilot-library-corran-idle-*`), attack k2-3 throws pieces round
  him (`651`, `652`), heavyhit k1-3 drags the head through the floor (`674..676`). Legacy pass also tears the tunic and legs
  (`235-pilot-legacy-corran-idle-0`, zoom `ctdrev/z-corran.jpg`).
- `node rig_audit.mjs`: `corran thigh L/R 7.16 upperarm 9.65 forearm 1.86 FLAG` (both legs mostly on one thigh).
- Known since the L065 roster pass (re-fit reverted at the owner review); still unfixed on main.
- **Fix:** re-rig from the generated pose (i3d_unpose.py, L071 recipe) with body-centred landmarks; staff as one rigid
  component on hand_r (`rigid_comps`), turned with i3d_refit "turn" so it stands in the idle grip. Matched before/after in the build.

### H2. Every image-to-3D hero (39, incl. Odo and the Titan) is a flat-shaded triangle soup: the "blocky Odo" cause
- `flat.mjs`: 100% of triangles have all three vertex normals equal to the face normal on odo, lazlo, aveline, brega, gloam,
  corran, titan, vessa, wystan (augustin 99%); kit heroes 8-24% (hask, ysolde, pell).
- Odo: 47,453 vertices for 8,393 points (5.65 per point); welded by position + UV only 11,210 (`weld.mjs`; lazlo 50,417 -> 13,063,
  corran 28,543 -> 7,815).
- **What it does on screen:** every facet is lit on its own, and the element rim (1 - N.V per face) turns individual facets on and off
  along the silhouette. You get a stair-stepped, speckled outline: green specks on Odo (`67-battle-mid.png`, zoom
  `ctdrev/odo_battle_zoom.png`), blue on Brega (`29-gallery-9.png`, zoom `ctdrev/g9.png`), seams and spikes on the Titan
  close-up (`97-titan-1.png`, zoom `ctdrev/titan1_zoom.png`). Odo shows it most: he is the biggest and roundest figure, nearest the
  camera, and seen from behind (moss mantle) in battle.
- **Not the cause:** LOD1 (Odo has none: `index_lod1.txt`; the soup is why, L074). Not the KTX2 path either: albedo
  1024 px ETC1S q160 with full mips, transcoded to ETC2_RGB, 177 KB vs the 110 KB JPEG (`player.log`:
  `SBPERF hd odo|l1|lo ... KTX2 maps 1024px ETC2_RGB / - / 4px RGBA32`). There is no normal map (no i3d hero has one,
  `index_ktx.txt` has 23 "a" + 17 "am"), and the mask is the neutral 4x4. The texture is a TRELLIS chart atlas
  (`Tools~/models/heroes_hd/SB_Hero_odo_HD_albedo.jpg`), fine at this size.
- **Fix (one change, four gains):** in prepare-models (or compress-hd) weld i3d vertices by position + UV and recompute
  smooth normals with a crease angle (~60 deg; keep hard edges on props). Results: smooth shading and a clean rim; ~4x fewer
  vertices (smaller APK, cheaper skinning on Low); meshopt can then make a LOD1 for the 39 "full mesh only" heroes; the GLB
  shrinks. Risk: anything that addresses vertices by index (face_lock masks, i3d_refit selections, BodyColliderData
  measured on vertices) has to run after the weld or be re-run. Prove it in a real build on Odo, Brega and the Titan first.

### H3. The smoke evidence is taken on the Low tier, and the logs say "Ultra"
- `HeroModels.HdKey` adds "|lo" only on `Quality.Tier == 0`. In `player.log` the first loads are `ysolde|l1` (Medium); from
  line ~137 on every gallery and battle hero is `<id>|l1|lo` (e.g. `odo|l1|lo` at line 2352, just before `67-battle-mid`). Auto
  stepped down on the slow headless runner.
- Low (`Quality.Apply`, `Client/Quality.cs:112-133`) means renderScale 0.6, MSAA off, no shadows, two-bone skinning, no
  normal maps, and LOD1 for every kit hero. That is the pixelation in every battle/gallery shot: trees and UI-free 3D edges are
  stair-stepped too, while the UI is sharp.
- `SBBUDGET ... tier=Ultra` (`ShotsMode.cs:1002`) prints Unity's QualitySettings name, not the game's tier, so it hides this.
  L073 says the SBBOUNDS gallery guard runs "at Ultra (full mesh)"; on this run it ran on Low + LOD1.
- Exceptions: the cape tour forces High (`capes ... tier=High`), and the clip-check tour's Lazlo/Aveline loads had no "|l1"
  (Tier >= 2, `player.log` 5369, 5553).
- **Fix:** pin the tier per tour (gallery and battle at High, plus one explicit Low pass for the Low-tier look), log
  `Quality.I.TierName` in SBBUDGET/SBPERF, and keep in mind that owner verdicts from CI battle shots judge the Low tier.

---

## Medium

### M1. Low tier two-bone skinning drops real weight on image-to-3D heroes
- `w34.mjs`: share of vertices whose 3rd+4th weights exceed 0.2 is wystan 38.6%, rook 35.4%, obrecht 21.8%, vex 21.7%, lazlo 20.4%,
  kharra 17.9%, jasper 17.3%, nell 17.0%, maelis 16.5%, benedict 15.9%. Mean: i3d 12.0%, kit 3.7%.
- Weights are sorted descending (`wsort.mjs`, 0 of 159 unsorted), so Low keeps the two biggest. But i3d_refit's
  inverse-distance smoothing spreads weight over four bones, so cutting to two changes elbows, waists and shoulders.
- **Fix:** sweep the i3d heroes on Low. If they tear, ship 2-influence weights for them (renormalised offline), or keep
  FourBones on Low for i3d heroes (the cost is small at ~10 on screen).

### M2. LOD1 eats thin props (Low, Medium and every Hollow enemy)
- `lodprop.mjs`, triangles more than 15 cm from the hand joint, full -> LOD1: ivo hand_r 414->105 (25%), wynn hand_l 244->62
  (25%), abel 338->88 (26%), pell 126->34 (27%), hettie 30%, edric/hobb/kasimir/perrin/wendel 31%, nocturne 32%, grimsby 33%
  (roster mean 57%).
- Ysolde's whip is 20 separate 64-triangle chain links (`lodprop.mjs` components) cut to 32-46 each.
- On screen: Pell's spear and Ysolde's whip read as dotted lines (`66-battle-start.png`, `ctdrev/pell_battle_zoom.png`,
  `124-pilot-legacy-ysolde-attack-3.jpg`), made worse by H3's render scale.
- **Fix:** in `makeLod` (prepare-models.mjs:82) lock the vertices of rigid-prop pieces (dominant hand/forearm bone beyond the wrist),
  or skip simplifying triangles whose three vertices are prop-dominant; meshoptimizer supports locked vertices.
  HeroTextureLodTests could check prop-triangle retention.

### M3. Ysolde's whip is a rigid spear of beads
- Rigid on hand_r (`RigProfiles.cs:156`); her strike is Spear_Thrust (`SBPOSE library ysolde attack clip=Spear_Thrust`).
- In attack k2-4 it sticks straight out sideways (`520..522-pilot-library-ysolde-attack-*`); in run k0 and k4 it hangs
  straight down into the floor (`115`, `119`, `511`, `515`); in death k0-1 it points off sideways.
- **Fix:** it is the textbook spring-chain case (L039: chains for what swings). Run a 5-6 bone chain on the links with
  FloorBand / ground collision, and give her a lash clip or a muscle offset instead of Spear_Thrust.

### M4. Nyssa's wings vanish under the floor when she lies down
- Death01 k3-5, both passes (`748..750-pilot-library-nyssa-death-*`, `352..354` legacy, zoom `ctdrev/z-nyssa.jpg`).
- It is L043 again for SoftWings: the cape kind has FloorBand, the wing kind does not.
- **Fix:** ground collision + FloorBand for ChainKind.SoftWings (and Gloam's Wisp), plus a PhysicsTests fixture for wings
  on the back.

### M5. Gloam's guard claw still covers his visor in the strike he actually plays
- His attack is Punch_Jab (SBPOSE). In k1-4 the left claw lies across the hood and visor (`782..785-pilot-library-gloam-attack-*`,
  zoom `ctdrev/z-gloam.jpg` left).
- The MoveOffset only covers Punch_Cross (`RigProfiles.cs:178`).
- **Fix:** add the same Left Forearm Stretch offset (or a Left Arm Front-Back one) on Punch_Jab and Punch_Enter. Check with
  SBMOVE + meshpen as in L049.

### M6. Lazlo's head disappears face-down
- Defeat_Slump k4-5: coat and rapier hilt visible, no shark head out of the collar, from either side (`1050`, `1051`,
  `1128`, `1129`; zoom `ctdrev/z-lazlo.jpg`). The head is most likely under the floor.
- Also: Hit_Kneel k1-3 opens dark gaps in the coat between the legs (`1107..1109-...back-Hit_Kneel-*`).
- **Fix:** check whether GroundClamp's lift (head collider included per L046) applies face-down on the legacy path. Draw the floor in
  the face-down sweep.

### M7. rig_audit on main flags 13 heroes, one of them new; some broken arms are never flagged
- Output (`node unity/Tools~/models/rig_audit.mjs`): FLAG aveline, benedict, brega, corran, marrow, obrecht, perpetua, poppy, rook,
  saskia, talvo, tansy, **vex (thigh L/R 10.22, new since the 2026-11-30 list; not in its review)**.
- Arm ratios are never flagged (by design: held props), but these extremes are not props: wenna forearm 1941 / upperarm 25.9,
  tansy upperarm 961, marrow upperarm 1006, hartwin upperarm 101, nettle forearm 41.9, holt forearm 0.02, kharra 0.05,
  astrid 0.07.
- **Fix:** look at vex, wenna, hartwin and nettle in the game (both sides, every clip: the ClipCheckTour list). Have rig_audit flag
  any arm ratio > 20 or < 0.05.

### M8. Augustin's cape: flat 90-degree whip in his strike, streaming in the gallery idle
- Sword_Attack k2-3: the cape swings out flat sideways at shoulder height and hides most of him (`585`, `586`; zoom
  `ctdrev/z-aug.jpg`).
- Gallery (Low = kinematic chains): the cape streams horizontally at head height behind him (`55-gallery-35.png`, zoom
  `ctdrev/g35.png`). Ysabeau's green cape does the same (`50-gallery-30.png`, `ctdrev/g30.png`).
- Pilot frames are posed (`HeroModel.Pose`), so check live play before blaming the solver.
- **Fix:** check the kinematic (Low) rest of the cape chains (it should hang from the animated rest, not the flare), and
  MaxAngle against the Sword_Attack spin.

---

## Low

- **L1. Vessa (the only creature) has no physics standard.** She is the one hero in `heroes_hd/index.txt` with no
  `BodyColliderData` entry (158/159), and `CreatureRig.cs` adds no colliders. L039 says every hero. Her pounce and death read fine in
  `93..95-creature-*.png`. Fix: a spider collider set (body + leg capsules) or record a documented exemption.
- **L2. Gloam's tabard reads "SK / Sam Kirch 1963 - 20.."** (`387-pilot-legacy-gloam-attack-2.jpg`, zoom `ctdrev/z-gloam.jpg`).
  Confirm it is an intended dedication and not generator drift to a real name (L050).
- **L3. move_baseline.txt accepts a clip by name, not by size.** All 7 SBMOVE BADs are baselined. Titan_Slam/Titan_Land show
  `intersect=9.5/9.3 cm` (baseline value) but `colliders=15.4/15.2 cm`, and nyssa Ult_TwinFlurry `colliders=11.0` against
  an 8.3 note. Store the accepted cm so growth fails.
- **L4. Blown-out whites on Low:** Juno's shield (`31-gallery-11.png`, `ctdrev/g11.png`), Seraphine's gown (`26-gallery-6.png`).
  Check their glow/mat masks at High before acting (H3).
- **L5. The pilot log line "physics 13 colliders, 0 chain joints"** for Augustin, whose GLB has 25 sb_ chain nodes. It counts
  profile chains only and reads like a missing cape.
- **L6. Cape tour framing:** Odo's frog hood fills Clemence's attack-1/2 (`941`, `942-cape-clemence-attack-*`), and Ottavia and
  Kaija are partly covered too. Shoot capes alone.
- **L7. Titan:** leap apex leaves him a speck in the sky with the disc under him (`100-titan-4.png`), which reads oddly from the
  battle camera. The pilot shadow disc is tiny for his size. His close shoulder camera shows H2's facets most.
- **L8. Odo's art doc** (`docs/sigilbound/art/heroes/odo.md`: bald, black beard) no longer matches the model (frog hood, `21-gallery-1.png`).

## Per-hero verdicts (only the heroes I saw in every pilot/clip frame)
| hero | verdict | worst frames |
|---|---|---|
| aveline | REVERT or fix before approval (C1) | Spell_Simple_Shoot front k0-5; Death01 k2-5; wings in Run/Sword_Attack/Hit_Kneel |
| corran | not shippable as is (H1) | library idle k0-5 (staff), attack k2-3, heavyhit k1-3 |
| lazlo | SHIP WITH NOTE | Defeat_Slump k4-5 head missing; Hit_Kneel k1-3 coat gaps |
| nyssa | SHIP WITH NOTE | Death01 k3-5 wings under floor |
| gloam | SHIP WITH NOTE | Punch_Jab k1-4 claw over visor |
| ysolde | SHIP WITH NOTE | whip: attack k2-4, run k0/k4 |
| augustin | SHIP WITH NOTE | Sword_Attack k2-3 cape flat; gallery-35 |
| titan | SHIP | (H2 facets in close-up only) |

## Brain lesson candidates
1. **The smoke tour reviews the Low tier, and SBBUDGET says "Ultra".** Auto drops the headless runner to Low within the
   first gallery shots: render scale 0.6, no MSAA, two-bone skin, LOD1. The budget line prints Unity's quality name. L073's
   claim that SBBOUNDS covers gallery heroes at full mesh is false on this run. Systems: ci, qa, hero-models (H3).
2. **Image-to-3D heroes are flat-shaded soups, and the rim shader turns that into a speckled, blocky outline.** The same root
   cause blocks LOD1 (L074) and costs 4x vertices. A weld + smooth-normal pass fixes all of it. Systems: hero-models,
   build-pipeline, art-pipeline (H2).
3. **A re-rig judged by matched before/after still shipped a torso torn off the gown.** The tear shows only from the front in
   the cast. ClipCheckTour shot it, so the rule is: look at both sides of every ClipCheckTour frame before calling a SHIP.
   Systems: character-td (C1; extends L071/L008).
4. **LOD1's 1% error removes thin props** (25-40% of a spear's triangles kept). Lock prop vertices. Systems: build-pipeline (M2).
5. **The FloorBand fix (L043) covered capes only.** Soft wings sink the same way. Systems: rig-runtime (M4).
6. **move_baseline accepts by clip name,** so a 60% growth in collider overlap would pass. Systems: tests, ci (L3).

## Commands run (read-only)
- `node unity/Tools~/models/rig_audit.mjs` (output in M7).
- Scratchpad node scripts on the GLBs and SBL1 files (numbers above).
- PowerShell System.Drawing contact sheets and crops of the smoke images.
