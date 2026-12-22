---
name: character-td
description: The character TD's living playbook for Sigilbound hero models - review checklist, failure-mode catalogue with detectors, tool guide (what each blenderforge patch tool is for), what worked and what was rejected, and the owner's preferences. Load FIRST at the start of any hero model / rig / clipping / face / accessory / material task; APPEND what you learned at the end.
---

# Character TD playbook (load first, append last)

Role: `.claude/agents/character-td.md`. Brain: `docs/sigilbound/brain/` (L004, L008, L010, L018, L019, L022-L043).
**Rule:** read this file before touching a hero, and search `log.md` for the hero's name. Before you report, add one or two
dated lines to `log.md`. Change the sections below only for something the next hero will need too.

**Standard (2026-12-01):** `docs/sigilbound/art/MODEL_STANDARD.md` (AAA practice) is the bar for every hero; run `node unity/Tools~/models/model_audit.mjs` before and after a change.

## 1. Review checklist (every hero, every change)
1. Prepare: work on your own branch; `cd unity/Tools~/models && node prepare-models.mjs` before tests (L001).
2. Sweep **every 2nd frame of every clip the hero plays** (idle/ready, strikes, walk/run as aliased, cast, support,
   ult, hit, big hit, death, defeat, victory, fidgets, block) - the list comes from `AnimStyle.Hd` + `HdOverrides`.
   Views: battle camera both sides (el 33, az +-70), menu 3/4 (az 20, el 8), face close-up, and a
   **head TOP + SIDE check** (az 90 and el 85) for headgear and hair.
3. Look at the sheets yourself. Numbers only find candidates (L008). One worse frame = not fixed.
4. Compare before/after on the same frames; sheets in `$S/ctd/<hero>/before_after.jpg` + `summary*.json`. The owner's
   sheet is a 5 s main-vs-branch video per hero, not a still grid (2026-12-18; `tools/release/sheet-video.mjs side`, PROOFS.md "Review videos").
5. Verdict per hero: SHIP / SHIP WITH NOTE (name the frame) / REVERT.
6. Prove visual fixes in a real build (CI smoke gallery; workflow_dispatch on your branch, wait - L004, L005).
   Previews must feed the game's material inputs (mask defaults included - L023).
7. Gates: last test line "All checks passed.", CompileCheck 0 errors, APK < 190 MB; brain lessons updated.

## 2. Failure modes and how to detect them
| Failure | Detect | Usual cause | Fix |
|---|---|---|---|
| Cloth split by the legs (robes, coats, gowns) | stretch metric (faces > 1.7x rest edge), Jog/Sword_Attack/Hit_Kneel frames | cloth skinned to the nearest thigh | spring coat + leg re-skin only if the cloth hangs free (L018); else clip override or remodel |
| Legs through a kit gown | front view, Jog/Hit_Kneel | kit leg-following skirt weights | clip override: Run=Walk_Formal_Loop, BigHit=Hit_Head |
| Blocky, speckled shading/outline on an i3d hero | `node Tools~/models/weld-hd.mjs GLB` (flat share, vertices -> welded) | flat-shaded triangle soup from TRELLIS (L081) | already welded at build time by prepare-models (weld-hd.mjs, L085); do not weld the committed GLB |
| Prop stretching / bending with the arm or legs | audit.py stretch99 of hand/forearm pieces | blended weights (fingers, upper arm, bone heat to legs) | prop_rigid.py |
| Prop lying on the floor / pointing at the next hero | gallery shot; the prop's PCA axis vs forearm | i3d prop held mid-haft, pointing forward | prop_turn.py |
| Weapon through the head | headhit.py (prop verts inside a head sphere per frame) | Punch_Cross / Punch_Enter with long props | HdOverrides Strike=Sword_Attack, NoBlock |
| Shield through helmet/arm | shieldmetric | shield centred on the forearm | shield_slide.py (cap 20 cm) + prop_rigid |
| Floating head gear | head FRONT/SIDE/BACK/TOP close-ups WITH back-face culling + labelled cross-sections (ubc.py SB_HEADDUMP, ctd2/tools/xsec.py, hgrow.py); real build gallery | single-sheet hat crowns culled (L035); hats sized by a bbox-centred ellipse; rings fitted to one hair height / high on the dome; full hair under hats | kit: REBUILD with kit_head.py seating (compress_hair, seat/seat_zone, crown_height, _crown_out, clear_hover HALO_GAP) + post.sh re-patches; i3d: sockets (L034) |
| Gear/hair shown inside a closed piece | opensheets.py on the head dump | lathe sheet faces point inward | orient outward or solidify (L035) |
| Face warp / face slides on the head | face drift vs Head bone; face close-up frames | i3d faces weighted to neck/clavicles; Head-lock on a neck-weighted head slides (L033) | face_lock.py (tight mask; "avg" mode for i3d) |
| Lower layer showing through (shirt under armour) | detect.py inner-face metric | layered kit pieces | usually leave (tiny at battle distance) |
| Dark, metallic, sparkling hero | game render / maskproof | no _glow and no _mat map -> default white mask (L023) | neutral mask in HeroModels (shipped on fix/ctd-roster-3) |
| Metal reads as cloth | close-ups of blades/rims | mask metal 0 everywhere | hd_materials.py _mat maps + shader metal reflection |
| Specks floating off i3d meshes | component scan (comps.py), gallery close-up | TRELLIS islands | mesh_fix.py islands (check each: some pieces are intentional) - but first rule out L023 |
| Wire loops / white dashes on plates, plate see-through from outside | facing share (face normals vs bone axis), solid_check see% | one-sided kit plates built inside-out: player sees insides and bare zero-width rims (L326) | sheet_solidify.py --flip + THICK, then re-bake AO from the flipped-only mesh |
| Holes from behind | rimsim.py (back faces) | inside-out patches, thin shells | winding fix tried, rejected (exposes unpainted insides); open |
| Mirrored mesh (prop in the wrong hand) | front grid of the prep render | generator mirrored the image | flip x and recentre before rigging (rend.py "mirror", "shift") |
| Body under the floor when lying (brute, deep back) | lowest trunk collider per frame; floor drawn in the sweep | clips place hips for a reference-girth body | RigProfile.GroundClamp (L046) |
| Cloth panel spikes to boots / legs (fused mesh) | stretch.py, domview.py | panel box took boot/leg skin; seams joined to legs | physics_rig boxes layer/rebind/cut (L047) |
| Guard hand / forearm through a low, forward head (hunched library hero) | SBMOVE lowerarm/head; head close-ups front/top/side with claws tinted (scratchpad gloam_punch/tools/viz.py, meshpen.py) | shared clip keeps the guard fist beside a reference head | RigProfile.MoveOffsets on that clip (one-axis muscle, eased; L049), not a clip swap |
| Shards/spikes around head and one arm, a limb missing, legs moving together (i3d) | `node unity/Tools~/models/rig_audit.mjs` (thigh L/R ratio, head/leg mid-line vs pelvis); bind-pose render coloured by dominant bone | landmarks off the body: i3d_prep bbox-centred a mesh with a prop beside it (L065); tear step then drops the stretched limb | `i3d_refit.mjs` (move joints, mirror the lost limb, re-weight); or re-rig from the source with body-centred landmarks |
| Arms stuck in the generated pose inside a coat / gown, held prop floating beside the hero (i3d) | bind render coloured by bone: arm bones own hair or nothing; cross-sections (each sleeve its own tube?) | landmarks beside the sleeves / on blown hair; arm_reach cut the real arm; a "blend" box took the hands | re-rig: `i3d_unpose.py` (rebuild the generated pose from the shipped GLB) -> landmarks off cross-sections -> `i3d_rig.py` (min_island, rigid_comps) -> i3d_refit restLike pelvis (L071, L072) |
| Gown/train flap or seam that spikes in Jog/Sword_Attack (fused gown, i3d) | dominant-bone counts after the rig (a leg bone owning thousands of gown verts); >3x edge-stretch share per clip vs the shipped GLB, faces tagged red | a blend box that misses the flared hem, or a fixed share with a hard edge (waist, train) | callable `blend` shares that ramp in (i3d_rig.py), exclude the hand zone from the gown box (L099) |
| Braid/long hair rigid on the chest swings out and tears the faces bridging it to the back | stretch tags between the strands; side view in Idle | rigid spine_03 on a long hanging braid; a box also took the train | select the braid by texel colour (KD set) + 4 cm behind it, grade spine_03 -> pelvis (L099) |
| Thin pale strip or sliver rising from the back in a smoke frame (wings, capes, fans) | pose that frame in the editor and orbit (side, top); colour by dominant bone; list the GLB's sb_ nodes (SBPHYS `chains` does not count sb_ chains) | a flat soft-wing or fan seen edge-on - usually NOT a defect | none if it is a whole part rooted where it should be; check before asking the owner for a fix (L100) |
| Any model change (torn skin, fragments flying off, a still pole, holes, a body under the floor) | `node unity/Tools~/models/tear_check.mjs HERO` vs its line in docs/sigilbound/art/tear_baseline.txt; smoke tour SBTEAR-HERO; `tear_view.mjs HERO out.png clip:k` colours the flags | (see the rows above) | LOOK at the flagged frames first (L122); lower the hero's line after a fix |
| Tail glued to a leg / pelvis | domcol.py dominant-bone colours | bone heat | parts builds: code-built tail on its own sb_30 chain (accessory_attach.py --tail, L133); fused shells: rig-time tail landmarks |
| Prop as long as the hero / lying sideways | accessory_attach scale print far from ~1 | TRELLIS laid the prop along Y | accessory_attach stands the long axis up (L132) |
| Faceted face, blink moves 0 verts | face-rig --check; body tris after i3d_prep ~5k | TRELLIS mesh_simplify 0.95 | regenerate the body with fal_trellis.py --simplify 0.9 --steps 25 (L131) |
| Head bowed into the chest / face hidden in shared clips (i3d) | trunk bone tilts vs ubc_anims.glb (dirs.mjs: spine_01 5.8, spine_02 1.3, spine_03 -13, neck 16.8, head 1.7 deg) | trunk joints from ray depths: an upright or kinked neck rest bends the re-expressed clips differently | lay trunk joints with `_libspine()` (i3d_landmarks_portrait.py), L180 |
| Back or one side of an i3d body a different colour from the front | textured renders of the prepped body front/back/sides before rigging | TRELLIS guesses what the image hides (pale or black) | `i3d_repaint_pale.py` boxes + reference region (--dark, --green, --ref-all), L181 |
| A piece far from the body part it belongs to (spare weapon, studs, fingertips) | pieces.mjs/piecepose.mjs: piece centre vs its dominant bone in a few clips | rigid rule or bone heat put it on another bone | piece_seat `rigid` / `adopt`, rig-time rigid rules bounded in height, L183 |

## 3. Tools (unity/Tools~/blenderforge unless noted; all patch the shipped GLB in place unless noted)
- `Tools~/models/weld-hd.mjs` (node, build time; NOT a patch tool) - prepare-models welds image-to-3D soups and gives them smooth normals (60 deg crease) on the shipped copy only. The committed GLB stays a soup, so face_lock, i3d_refit and every other vertex-index tool keep working on it as before; judge shading only from a prepared or real build (L085).
- `Tools~/models/bake-maps.mjs ID` (node, step 154; NOT a GLB patch: writes `_ao.jpg` and, if missing, a derived `_normal.jpg` next to it) - AO from the mesh, normal from the albedo; how to apply: MODEL_STANDARD section 11. Re-run `--force` after any mesh/UV change. The hero shader builds the tangent frame from UV derivatives (L116): before step 154 every normal map was drawn in a constant frame.
- `Tools~/models/bake-maps.mjs ID` (node, step 154; NOT a GLB patch: writes `_ao.jpg` and, if missing, a derived `_normal.jpg` next to it) - AO from the mesh, normal from the albedo; how to apply: MODEL_STANDARD section 11. Re-run `--force` after any mesh/UV change. The hero shader builds the tangent frame from UV derivatives (L093): before step 154 every normal map was drawn in a constant frame.
- `Tools~/models/face-rig.mjs ID` (node, step 154; patches the shipped GLB: adds Blink/JawOpen/Smile/Frown morph targets from `face_rig.json` landmarks; `--sheet` gridded head view, `--check` renders each shape). How to apply: MODEL_STANDARD section 11. Run it after every other mesh tool.
- `glb_io.py` - read/skin/pose shipped GLBs (numpy), write accessors (incl. normalized), save.
- `prop_swap.py HERO [--src DIR] [--out DIR] [--dry]` (blender -b; kit heroes only, GEAR_AUDIT Build "kit", L359) - replaces a kit hero's held/back item in the shipped GLB with what the current kit rules build (SWAPS table: bones to strip, slots to build), packs the new UV islands one by one into the atlas's free texels, bakes its maps (albedo at metallic 0, L360) and `Tools~/models/prop_tex.mjs` copies only the prop texels into the shipped maps. Then bake-maps --force --normal keep, tear_check, model_audit. Rules first: `kit_rules_check.py` (L358).
- `prop_rigid.py SRC DST` - bind hand/shield-forearm pieces 100% to their bone.
- `prop_turn.py SRC DST BONE [GRIP]` - turn a long prop to run along the forearm.
- `mesh_fix.py SRC DST [--orient] [--no-islands]` - remove small loose pieces; winding fix is opt-in (rejected).
- `hd_materials.py DIR [ids]` - `_mat.png` metal/smoothness for steel/gold prop texels + kit helms/crowns (hair-coloured skipped) + `index_mat.txt`.
- `spring_rig.py SRC DST HERO` - pilot skirt ring + leg re-skin (Jasper). New chains: `physics_classify.py` + `physics_rig.py` (run LAST: compress-hd prunes tips; after a kit rebuild re-run `physics_rig.py` on the rebuilt GLB, L039).
- `armour_gold.py HERO.glb ALB_IN ALB_OUT --target R,G,B --piece BONE:MIN:MAX[:SCALE] ... [--skip-bones RX] [--metal 150] [--smooth 140] [--mat IN OUT]` - bring dark armour paint to the portrait's gold by shading ratio, and mark it metal (L327).
- `cloth_tone.py HERO.glb ALB_IN ALB_OUT --piece BONE:MIN:MAX [--v] [--s] [--h] [--chroma-blur 12]` - shift a cloth piece's colour (separate a cape from same-colour armour), colour smoothed so specks don't show (L327).
- `smooth_normals.py SRC DST --piece BONE:MIN:MAX [--iter 2] [--crease 50]` - crease-guarded normal smoothing of a piece (jagged metal highlights on lumpy armour, L327).
- `sheet_solidify.py SRC DST BONES_REGEX THICK [MIN_FACES] [--flip]` - turn one-sided sheet pieces outward and give them a rolled edge (keeps joints/weights/UVs); re-bake AO after (L326).
- `shield_slide.py SRC DST MAX`, `face_lock.py face_lock.json SRC DST [ids]` (faces branch), `hg_seat.py SRC DST HERO` (headgear, superseded by the kit rebuild).
- Kit rebuild of a hero (headgear pass 2): `ubc.py` (SB_HEADDUMP=DIR dumps labelled head triangles, SB_HEADONLY=1 stops after the head pass, 2-5 s) then
  scratchpad `ctd2/post.sh OUT STAGE ids` = compress-hd + compress-textures + the in-place patches the shipped kit GLBs carry
  (prop_rigid for dunstan gorrum hask hobb ivo merrit oriel oswin sable tallow, shield_slide 0.20 hask, face_lock for face_lock.json ids, hd_materials).
  A fresh build reproduces the shipped base exactly (checked Dunstan, Quill); always re-run those patches or they are lost.
- Runtime: `Core/SpringSolver.cs`, `Client/SpringBones.cs`, `Core/Kit/SpringRigs.cs`, `AnimStyle.HdOverrides`, `HeroModels.MaskFromGlow`, shader "metal reflection" block.
- Headgear review (scratchpad `ctd2/tools/`): `xsec.py`/`xsec_lib.py` (labelled sections), `hgrow.py` (renders+sections), `combo.py` (owner faces+headgear sheet: battle cam + framed close-ups + motion),
  `hgsweep.py` (head close-up every 2nd frame before/after), `gearbody.py` (per-frame rigid-head vs body contacts, before/after), `headrigid.py`, `opensheets.py`, `i3dscan.py`/`topbones2.py` (i3d head gear weights), `hgclip.py`.
- Review scripts (scratchpad `ctd/tools/`, not in the repo): `ctdlib.py` + `raster.so` (fast z-buffer renders,
  `render_lit` = game light model incl. mask/metal), `sweep.py` (every frame contact sheets), `cmp.py`/`cmpall.sh`/`stats.sh`
  (before/after + stretch), `mkba.py` (owner before/after sheets), `springsim.py` (preview solver = C#),
  `audit.py` (prop/headgear stretch, glow, holes, metal), `headview.py` (head front/side/top), `hgsil.py` (headgear gap),
  `headhit.py`, `comps.py`, `domcol.py`, `maskproof.py`, `rimsim.py`. The older `$S/clip/` (glbio, detect, clipset) is the pre-pilot set.
- `unity/Tools~/models/i3d_refit.mjs HERO IN OUT` (node, no Blender): per-hero FITS table - joints to measured body positions (rotations kept, rest_fit re-expresses clips), IBMs rewritten, islands < 150 dropped, a lost limb mirrored from the other side, inverse-distance weights with side masks + smoothing, rigid props kept; then `node compress-hd.mjs DIR`. `rig_audit.mjs [DIR]` flags missed landmarks roster-wide.
- `blenderforge/i3d_soft.py SRC DST HERO` (python, patches weights only; step 159 section 11, L478): designed trunk weights (chest, back, mantle -> spine chain by height, ramp to the arms) and optional coat weights, smooth ramps, hand/forearm vertices kept. Recentre the trunk first (`i3d_refit.mjs recentre:HERO`).
- `blenderforge/visible_tear.py HERO OLD NEW [--sheet OUT.jpg]` (python + cc, read only): share of the hero's on-screen pixels on >3x stretched faces, every clip x 8 times x 6 cameras, per clip/camera, plus the most improved/worsened views to LOOK at (L478). Use it, not the all-triangle share, to compare weight changes.
- `blenderforge/i3d_unpose.py` (Blender for the landmark module): undoes i3d_rig's T-pose step on a shipped i3d GLB with the landmarks it was rigged with (`PREV_JOINTS`), recentres (--dx/--dz), writes a clean .blend for `i3d_rig.py`. 2D elbow depths come from the bind bone lengths (L072). i3d_rig options added: `min_island` (drop loose torn pieces unless on a hand/forearm or rigid), `rigid_comps` (whole loose piece by its centre).
- i3d_refit (2026-12-01, step 132): `rigidWeighted` (a prop fused into the body shell = its 100%-weighted vertices, not a component) and `turn.grip` (only the prop turns, about where its shaft passes through the fist; the fist stays - an 80 deg turn about the wrist bends the fist off the arm). Grip "up" without the editor: the hand's world rotation in the idle vs its T-pose from `ubc_anims.glb` (i3d bones keep UBC directions/rolls; matched Maelis's editor value within ~7 deg). Digitigrade heroes unpose with legs left as shipped. Blender 4.2 on the laptop (`C:\Program Files\Blender Foundation\Blender 4.2`) runs i3d_unpose/i3d_rig with a PIL stand-in on PYTHONPATH (`--python-use-system-env`) and the committed albedo copied into the out dir first (L106: action names changed).
- Laptop editor: on 2026-12-01 it stopped at "No valid Unity Editor license found" (owner sign-in needed); launching it on a worktree writes ~680 untracked .meta/ProjectSettings files - `git checkout ProjectSettings/ProjectVersion.txt && git clean -fd` in unity/ before committing (L105, L092).
- Cloud session recipe (2026-11-30): `apt-get install blender dotnet-sdk-8.0 python3-numpy python3-pil` (Blender 4.0.2 runs i3d_rig/i3d_unpose headless; numpy for Blender comes from python3-numpy). Review renders: scratchpad `ctd/tools/` (raster.c z-buffer, ctdlib.py, ba.py = matched before/after per clip at the clip tour's six times, battle camera az 55 el 33, xsec.py labelled cross-sections, armmap.py).
- No Python on the owner's laptop: node ports of glb_io (scratchpad `glb.mjs`), a z-buffer renderer with albedo sampling (JPG -> raw via PowerShell System.Drawing) and physics_classify.measure (`girth.mjs`, matches within 1 mm) were enough to diagnose and verify.
- `Tools~/models/tear_check.mjs [HERO|FILE.glb ...|all]` (node, read only; PLAN step 136): poses a GLB like the game's legacy rig (path-bound channels, RigExtras rest fix, digitigrade leg clips) at the clip tour's six frames of its clip-check clips (`clipcheck.txt` = `dotnet run -- clipcheck`) and prints stretched area, loose, still, sunk, float, holes against tear_baseline.txt (exit 1 when over); `--write-baseline` after an accepted fix; `tear_view.mjs` renders the flags. A before/after on any GLB: `--write-baseline --baseline tmp.txt OLD.glb`, then `--baseline tmp.txt NEW.glb`. No springs, no ground clamp.
- Art: `.claude/skills/art-pipeline` (Gemini options -> owner pick -> cutout -> fal TRELLIS -> i3d_prep/i3d_rig).
- Remodel wave 1 tools (2026-12-04, aaa/remodel-wave1): `models/hero_sheet.mjs` (textured, back-face-culled frame sheets posed exactly like tear_check; views front/back/menu/menuback/side/top; kit heroes' second material renders wrong, so use real-build shots for kit "before"), `blenderforge/i3d_xsec.py` (cross-section spans per height to read landmarks as numbers), `accessory_attach.py` `:lash` (procedural chain on Chain-kind springs) and `--along` (hanging hand item), `i3d_prep.py` I3D_TURN, `build_remodels_w1.sh` (whole wave rebuild).

- `Tools~/models/decimate-hd.mjs HERO TRIS` (2026-12-03): trims a committed hero into its rarity band (meshopt, weights/UVs/morphs kept, nothing else touched); then tear_check, bake-maps --force, prepare-models + the LOD1 check. Image-to-3D soups don't collapse (L184).
- `blenderforge/i3d_repaint_pale.py` (2026-12-03): repaint TRELLIS's guessed hidden sides on the clean blend before i3d_rig (L181). `piece_seat.mjs` gained a `bone` selection filter and an `adopt` op. `i3d_rig.py` opt-in `tail_tent` (tent weights along i3d tail bones, for a fused tail that becomes a Tail spring chain).

## 4. What worked / what was rejected
- Worked: spring coat on Jasper; clip overrides for gowned kit heroes; prop_rigid; shield slide capped; neutral mask;
  remodels with shorter cloth (Wystan tunic, Vorgrim half-cloak); metal reflection limited to steel/gold props.
- Worked (headgear 2): rebuilding kit gear with hair compressed under covers + conform-to-hair seating; outward hat crowns; crowns placed where hair is near-vertical.
- Rejected: per-height conform of crowns high on the dome (band slid down the slope and sank at the back) - taper capped at 6 mm.
- Rejected: spring chains on kit gowns (holes, legs out), on cloth carrying arm/hand weights (Wystan old, Vorgrim cape),
  on Lazlo/Neve/Holt/Perpetua; tail chains on pelvis/leg-weighted tails; rigid head gear by height ramp on i3d heads
  (stretched more); double-sided / winding fix for i3d holes; uncapped shield slide (held by the top edge);
  whole-head lock (manes turned with the head, L019); head gear in metal maps by height (gold hair turned metal).

## 4b. Physics standard (feat/physics-standard; docs/sigilbound/art/PHYSICS.md, L039, L040)
- Every hero has the library's body collider set (BodyPhysics; legacy heroes via RigProfiles.Legacy), sized from
  measured girth (`physics_classify.py --all` -> Core/Rig/BodyColliderData.cs). Regenerate after any model change.
- New/changed hero: `physics_classify.py GLB` (parts + severity), colour view `physics/tools/partview.py`, enable kinds
  in `Tools~/models/physics/overrides.json`, `physics_rig.py SRC DST HERO` to a scratch dir, sweep with
  `physics/tools/sweep.py --spring` (physim = the runtime: per-kind solvers, inflated colliders, swing limit),
  `metrics.py` (inside/stretch candidates) -> `mksheets.py` (worst_after.jpg to LOOK at, before_after.jpg for the owner),
  `review.py` (every clip, 6 phases, L/R/back pairs), `gif.py` (run + hit). Copy DST over the shipped GLB only on SHIP.
- Capes (kit, own island) work: gravity 0, colliders +4.5 cm, ground with FloorBand 5 cm (lies flat when the hero lies on its back, L043), MaxAngle 12 deg,
  5-7 chains x 4 bones (3 bones let a knee poke through the hem). Expect the cape to trail below a falling body in Death01.
- Classifier: reliable on kit heroes; on fused image-to-3D meshes treat parts as hints (L040, L018).
- Before rigging, look at the part view: ship only a cape that is a free sheet from the shoulders. Gown backs, panels joined to a tabard and short shoulder capes tore or creased (batch 2). "Hair" that is a hood, veil, scarf end or headband tail crumples or flips up: no chains.
- Simulate in the model holder's space at fixed 1/60 s (deterministic, matches previews); Low = kinematic + collisions.
- Two collision passes per joint; joint radius ~3-4 cm; thigh 9-13 cm, calf 7-11 cm capsules for robes; feet capsule for gowns.
- Cloth that hugs the legs or sits on layered meshes tears from the waist when put on chains; only free-hanging cloth worked (Jasper).
- Chains added after export: compress-hd prunes empty leaf nodes, so add tips last (SpringTests catches it).
- Tails/capes need rig-time landmarks; bone-heat weights on arms/legs make chains tear at the boundary.
- Fused image-to-3D cloth panels (Gloam's tabard, 2026-11-29, L047): pick the panel by box in overrides.json ("boxes"), keep only
  the outer layer ("layer"), move its leg weights to the anchor ("rebind") and cut its seams to the legs ("cut") before judging;
  check `domview.py` (dominant-bone colours) and `stretch.py` (faces > 3x rest) in scratchpad brute/3dwork/tools. Knee pads and
  boots need a hero SpringRigs ThighR/CalfR (physics_rig's rest push-out honours it) and MaxAngle above 12 for a heavy stride.
- Brutes and deep backs sink through the floor in lying clips: RigProfile.GroundClamp (L046). Draw the floor in every sweep.

## 5. Owner preferences (learned)
- Production-ready heroes (owner 2026-12-04: "We aim for production ready heros"): fix EVERY visible fault before the owner's sheet, including ones that need new parts (a new base body, a regenerated item, cloth on chains); never offer ship-then-fix or a follow-up wave for a fault you have seen.
- Shields (owner rule 2026-12-04, every remodel): strapped to the OUTER forearm (the back of the arm, away from the body), face out, top toward the elbow; never on the inner forearm, never floating in the hand. accessory_attach socket `shield` (L247); `shield_arm` is legacy.
- A visual verdict beats any metric; "good in some frames, horrible in others" = not done (L008).
- Faces are not approved while head gear floats (2026-11-28); present faces and headgear together.
- Game physics (spring chains + colliders) is a standard for all heroes; show it in action (GIFs from the battle camera).
- Wants weapons' full move sets kept (NoBlock/Sword_Attack-only rejected; wait for the skeleton rebuild).
- Remodel picks: Lazlo A, Neve B with the FULL braid on a spring chain, Holt A; "make those look real" before fal.
- Prefers remodels with shorter cloth over weight hacks on long robes; options sheet first, fal only after the pick.
- Rebuilds must not change anything but what was asked: an outfit that changes colour or gains a skirt in a headgear pass is a regression (legacy_look.json).
- Changelog must not claim a fix the tester can still see (L010).
- Hair moved down: what sits on or above the head (halos, crowns, circlets, antlers, hats) moves down with it by the hair's own drop, as one rigid assembly, so it keeps its place relative to the hair; lift it back only where it would cut into the skull or horns (owner 2026-12-04, batch B review). piece_fix hairDown ride.
- Favour fixes that carry over to the skeleton-library rebuild (mesh/material clean-up) over weight tweaks.

- Art: the proxy key only works on Gemini's OpenAI-compatible images/generations (text-to-image); image-conditioned edits are not available, so a "make it real" pass is a re-generation from a precise description of the pick - compare side by side and stop for the owner if it drifts. gemini-3-pro-image-preview gives the high-detail realistic look (n=1 per call).

## 6. Log
The dated log is in `log.md` beside this file. It is long: search it for the hero or problem, don't read it whole.
- 2026-12-18 hero-solids-bastian (card match, free): bastian_card.py turns the kit shirt into a bare torso (straps X + ring, stone right arm, rag at the waist), adds a hood (cowl + back bag, closed solids skinned from the nearest surface) and an iron cuff, mirrors the flail to hand_l then flail_chain.py --anchor hand_l (sb_64, 24 spring joints). Garment shells keep collar/placket geometry: paint regions per face, flatten raised boxes, and close-up the neck at 0/40/-40 deg before sweeping (L489). Runtime: AnimStyle.HdLeftWeapon + a second HandGrip (left) and a tighter FistCurl for the empty right fist.
- 2026-12-18 bastian pass 2: the draped hood (make_hood) is one closed sheet on the cape/shoulders; fit it to points sampled over faces (low-poly capes have 80 cm faces) and cap the drop per row, else its edge falls down the cape (tear area x2). Card colours: sample the card's lit chest (median of skin pixels) against a lit offline render's chest, not albedo against albedo (L489).
- 2026-12-18 claude/bastian-clips (Bastian flail, left fist): his own 16 clips from chain_set.py (side carry, dir from grip_frame); shackle is a hanging weapon (screenHeld false); FloorGrip proved by gear_sim slide_cm with the hand still (L490).
- 2026-12-19 claude/bastian-clips: a "game differs from preview" report needs the same frames measured in both (SBGEAR heights, bake log vs gear_sim nodes) before any runtime fix: Ysolde's limp whip was her own poses seen from the battle camera (L491).
- 2026-12-19 claude/hero-solids-bastian-face (L493): a grey line down a kit face = the old-palette gutter round the two 30 x 45 texel face halves; dark wedges under the eyes = kit shading triangles on 1-3 texel islands. Fill the gutter, and point tiny pieces' UVs at the skin under them (bastian_face.py) rather than repainting them.
- 2026-12-19 claude/hero-solids-bastian-face (L494): a kit fringe hides a hollow head only from below - count see-through pixels from the battle camera too; fill with a hair-coloured backstop inside the head (bastian_hair.py). Do not re-use a face's small shading pieces: they cover real gaps (nose bridge, mouth corners).
- 2026-12-20 claude/bastian-clips: a weapon standing off the hand in a tour shot came from a five-hero tour on real time (chains at 4 steps a frame, a third of body speed), not a reset or a pose: read SBPOSE gear=steps/dt first (L492); measure a simulated hanging weapon per clip (ysmetric) and judge from the real camera, and prove a preview-vs-game gap with numbers before a runtime fix (L491, L482).
- 2026-12-20 claude/bastian-clips: preview a chain hero's Walk/Run both with --carry and in place from gear_sim's new `tour` view: the tour shoots locomotion in place, where a whip held at the hip hung across the legs though the carried preview trailed it clear.
- 2026-12-20 claude/bastian-clips: the clip tour frames each shot on the whole skeleton, chains included (FitFrame, SBFIT; L470): a frame a review could not see is a tour fault to fix before sheets. A chain strike's wind-up keeps the fist below the shoulder or the chain falls over the face (L495).
- 2026-12-20 claude/bastian-clips: skeleton-library heroes played the shared jog/walk, never their own Walk/Run (HeroModels used HdAliases, now HdAliasesFor; L455): when a re-key changes nothing in the build, check which clip really played. Head close-ups frame the head's bones (L471).
- 2026-12-21 claude/regen-a-chain-heroes round 5: put the head beside its portrait at the same size BEFORE listing faults; proportions first (move vertices, bastian_brute.py), then paint by position on the head (bastian_paint.py); no texture room = atlas_grow.py; a mark on a seam needs one piece (face_chart.py), not a shader; mouth landmark = where the lips meet in the mesh, "lips": true for modelled lips (L501). From the real build: a thin face streak = shadow_view --texel 0.002 with a high sun, and reproduce it on the OLD model first; a patch must match colour, occlusion, bumps and normals of the skin at its rim: lid_even.py after face_lids.py. A SoftShadeOf row also needs soft_fade.py on the model, or the lift ends in an edge (L502).
- 2026-12-21 same branch, final pass: a pale patch on dark cloth or hair is a wrong surface direction until `shadow_view.mjs --mode facing` beside `--mode flat` says otherwise (L484); overlapping pieces at a joint need one surface, weights and paint (bastian_arms.py, L503); check `--mode albedo` before calling a dark shape a shadow.
