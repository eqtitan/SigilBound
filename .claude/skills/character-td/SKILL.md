---
name: character-td
description: The character TD's living playbook for Sigilbound hero models - review checklist, failure-mode catalogue with detectors, tool guide (what each blenderforge patch tool is for), what worked and what was rejected, and the owner's preferences. Load FIRST at the start of any hero model / rig / clipping / face / accessory / material task; APPEND what you learned at the end.
---

# Character TD playbook (load first, append last)

Role: `.claude/agents/character-td.md`. Brain: `docs/sigilbound/brain/` (L004, L008, L010, L018, L019, L022-L043).
**Rule:** read this file before touching a hero; before you report, add what you learned (new failure mode, a tool
result, an owner preference) to the sections below with the date and branch. Keep entries one or two lines.

**Standard (2026-12-01):** `docs/sigilbound/art/MODEL_STANDARD.md` (AAA practice) is the bar for every hero; run `node unity/Tools~/models/model_audit.mjs` before and after a change.

## 1. Review checklist (every hero, every change)
1. Prepare: work on your own branch; `cd unity/Tools~/models && node prepare-models.mjs` before tests (L001).
2. Sweep **every 2nd frame of every clip the hero plays** (idle/ready, strikes, walk/run as aliased, cast, support,
   ult, hit, big hit, death, defeat, victory, fidgets, block) - the list comes from `AnimStyle.Hd` + `HdOverrides`.
   Views: battle camera both sides (el 33, az +-70), menu 3/4 (az 20, el 8), face close-up, and a
   **head TOP + SIDE check** (az 90 and el 85) for headgear and hair.
3. Look at the sheets yourself. Numbers only find candidates (L008). One worse frame = not fixed.
4. Compare before/after on the same frames; sheets in `$S/ctd/<hero>/before_after.jpg` + `summary*.json`.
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
| Tail glued to a leg / pelvis | domcol.py dominant-bone colours | bone heat | needs rig-time tail landmarks (spring chains on these tore) |

## 3. Tools (unity/Tools~/blenderforge unless noted; all patch the shipped GLB in place unless noted)
- `Tools~/models/weld-hd.mjs` (node, build time; NOT a patch tool) - prepare-models welds image-to-3D soups and gives them smooth normals (60 deg crease) on the shipped copy only. The committed GLB stays a soup, so face_lock, i3d_refit and every other vertex-index tool keep working on it as before; judge shading only from a prepared or real build (L085).
- `Tools~/models/bake-maps.mjs ID` (node, step 154; NOT a GLB patch: writes `_ao.jpg` and, if missing, a derived `_normal.jpg` next to it) - AO from the mesh, normal from the albedo; how to apply: MODEL_STANDARD section 11. Re-run `--force` after any mesh/UV change. The hero shader builds the tangent frame from UV derivatives (L093): before step 154 every normal map was drawn in a constant frame.
- `glb_io.py` - read/skin/pose shipped GLBs (numpy), write accessors (incl. normalized), save.
- `prop_rigid.py SRC DST` - bind hand/shield-forearm pieces 100% to their bone.
- `prop_turn.py SRC DST BONE [GRIP]` - turn a long prop to run along the forearm.
- `mesh_fix.py SRC DST [--orient] [--no-islands]` - remove small loose pieces; winding fix is opt-in (rejected).
- `hd_materials.py DIR [ids]` - `_mat.png` metal/smoothness for steel/gold prop texels + kit helms/crowns (hair-coloured skipped) + `index_mat.txt`.
- `spring_rig.py SRC DST HERO` - pilot skirt ring + leg re-skin (Jasper). New chains: `physics_classify.py` + `physics_rig.py` (run LAST: compress-hd prunes tips; after a kit rebuild re-run `physics_rig.py` on the rebuilt GLB, L039).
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
- `blenderforge/i3d_unpose.py` (Blender for the landmark module): undoes i3d_rig's T-pose step on a shipped i3d GLB with the landmarks it was rigged with (`PREV_JOINTS`), recentres (--dx/--dz), writes a clean .blend for `i3d_rig.py`. 2D elbow depths come from the bind bone lengths (L072). i3d_rig options added: `min_island` (drop loose torn pieces unless on a hand/forearm or rigid), `rigid_comps` (whole loose piece by its centre).
- i3d_refit (2026-12-01, step 132): `rigidWeighted` (a prop fused into the body shell = its 100%-weighted vertices, not a component) and `turn.grip` (only the prop turns, about where its shaft passes through the fist; the fist stays - an 80 deg turn about the wrist bends the fist off the arm). Grip "up" without the editor: the hand's world rotation in the idle vs its T-pose from `ubc_anims.glb` (i3d bones keep UBC directions/rolls; matched Maelis's editor value within ~7 deg). Digitigrade heroes unpose with legs left as shipped. Blender 4.2 on the laptop (`C:\Program Files\Blender Foundation\Blender 4.2`) runs i3d_unpose/i3d_rig with a PIL stand-in on PYTHONPATH (`--python-use-system-env`) and the committed albedo copied into the out dir first (L106: action names changed).
- Laptop editor: on 2026-12-01 it stopped at "No valid Unity Editor license found" (owner sign-in needed); launching it on a worktree writes ~680 untracked .meta/ProjectSettings files - `git checkout ProjectSettings/ProjectVersion.txt && git clean -fd` in unity/ before committing (L105, L092).
- Cloud session recipe (2026-11-30): `apt-get install blender dotnet-sdk-8.0 python3-numpy python3-pil` (Blender 4.0.2 runs i3d_rig/i3d_unpose headless; numpy for Blender comes from python3-numpy). Review renders: scratchpad `ctd/tools/` (raster.c z-buffer, ctdlib.py, ba.py = matched before/after per clip at the clip tour's six times, battle camera az 55 el 33, xsec.py labelled cross-sections, armmap.py).
- No Python on the owner's laptop: node ports of glb_io (scratchpad `glb.mjs`), a z-buffer renderer with albedo sampling (JPG -> raw via PowerShell System.Drawing) and physics_classify.measure (`girth.mjs`, matches within 1 mm) were enough to diagnose and verify.
- Art: `.claude/skills/art-pipeline` (Gemini options -> owner pick -> cutout -> fal TRELLIS -> i3d_prep/i3d_rig).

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
- A visual verdict beats any metric; "good in some frames, horrible in others" = not done (L008).
- Faces are not approved while head gear floats (2026-11-28); present faces and headgear together.
- Game physics (spring chains + colliders) is a standard for all heroes; show it in action (GIFs from the battle camera).
- Wants weapons' full move sets kept (NoBlock/Sword_Attack-only rejected; wait for the skeleton rebuild).
- Remodel picks: Lazlo A, Neve B with the FULL braid on a spring chain, Holt A; "make those look real" before fal.
- Prefers remodels with shorter cloth over weight hacks on long robes; options sheet first, fal only after the pick.
- Rebuilds must not change anything but what was asked: an outfit that changes colour or gains a skirt in a headgear pass is a regression (legacy_look.json).
- Changelog must not claim a fix the tester can still see (L010).
- Favour fixes that carry over to the skeleton-library rebuild (mesh/material clean-up) over weight tweaks.

- Art: the proxy key only works on Gemini's OpenAI-compatible images/generations (text-to-image); image-conditioned edits are not available, so a "make it real" pass is a re-generation from a precise description of the pick - compare side by side and stop for the owner if it drifts. gemini-3-pro-image-preview gives the high-detail realistic look (n=1 per call).

## 6. Log (append: date, branch, one line)
- 2026-11-28 fix/ctd-pilot: spring bones, Jasper coat, Hask shield, gown clip overrides.
- 2026-11-28 fix/ctd-roster-1/2: rigid props, islands, metal maps + reflection, Wystan/Vorgrim remodels.
- 2026-11-28 fix/ctd-headgear: ring fit shipped for Quill/Vaelith/Ondessa/Pell; lowering hats/helms and tight rings rejected (rings sink out of sight); L034.
- 2026-11-28 fix/ctd-roster-3: L010 root cause = missing mask (L023); Obrecht pick turned; Nell idle; NoBlock weapons.
- 2026-11-28 fix/ctd-headgear-2: 61 kit heroes REBUILT with seated head gear (L034, L035); a rebuild drifts the body where later global builder changes landed (light-plate tint, coat-skirt triggers) - diff the body below AND at the neck vs shipped (ctd2/tools/drift.py, NECKPX=30) and pin the old look in blenderforge/legacy_look.json (27 heroes); i3d head gear: no neck-weighted islands, Aurex/Nettle/Lazlo fused gear needs sockets; realistic re-renders: Lazlo faithful (fal mesh + first rig WIP: torn left wrist in Sword_Attack, rapier breaks - not shipped), Neve/Holt drifted -> owner.
- 2026-11-28 feat/physics-standard: physics standard on the library API (measured girth, chain kinds by number, swing limit, inflate); batch 1 = ten kit capes (summary in scratchpad physics/summary.json); L039, L040.
- 2026-11-28 feat/physics-standard batch 2: 6 capes SHIP (clemence, ottavia, ilsabet, aldric, dorian, lucan), 8 REVERT (gown backs, joined panel, shoulder cape, and all four "hair" heroes - no real long hair).
- 2026-11-28 feat/physics-standard merge of main: the 16 capes rebuilt with physics_rig.py on main's rebuilt head gear (the tool reproduces the shipped chains byte for byte from the old base, so re-run it rather than merge GLBs); 5 heroes identical to 0.0 cm, the others' chain roots moved up to 4 cm with main's cape and pelvis vertices (run within 2.3 cm, Death01 up to 18 cm); aldric Ult_Whirlwind has a thigh through the cape in 2 frames (new).
- 2026-11-29 feat/gloam: new original hero Gloam Barrowgate (brute, TRELLIS body + Wisp, built key ring, baked embroidery): ground clamp for brutes (L046), fused-tabard chains need layer/rebind/cut (L047), i3d facing differs per model and the UBC root bone is turned (L048); jog front view shows a knee pad over the tabard corner, claws dip under the floor in Hit_Kneel.
- 2026-11-29 feat/gloam: cross fixed with a per-clip muscle offset (RigProfile.MoveOffsets: Punch_Cross + Left Forearm Stretch 0.45, eased), SBMOVE offline 9.4 -> 0.0 cm, claws out of the plates; Sword_Attack swap rejected (1.5 s spinning sword swing); guard stance still rests the claw tips on the shoulder plates (shared with Punch_Enter/Jab, out of scope) (L049).
- 2026-11-30 claude/quizzical-shirley-2ff78c: Maelis "torn into shards" = landmarks 13.5 cm off his body (bbox-centred with the trident; L065): both legs on thigh_r, head on clavicle_r, left arm and knee torn off at the T-pose. Re-fitted in node (i3d_refit.mjs), left arm mirrored from the right; smoke tour ClipCheckTour shoots his detail screen + every clip both sides. Roster audit flags 13 more i3d heroes to look at (aveline, benedict, perpetua, obrecht, poppy, saskia, corran, lazlo, marrow, tansy, rook, brega, talvo); some are gowns/props.
- 2026-11-30 same branch: trident turned upright via i3d_refit "turn" (up = the hand bind-space direction that is world-up in Sword_Idle, read in the editor from bindposes vs bone matrices; Unity mesh space = glTF with x negated). Lying clips sank because the pelvis rest was 27.6 deg off ubc_anims.glb (RigExtras rotates position keys by D): "restLike" + LegacyGroundClamp. Editor recipe: script eval HeroModel.Pose(clip,t) with Time.timeScale 0 and App._shotNoUi = true, then capture game_view; PlayModeWindow.SetCustomRenderingResolution for 1080x2400. In-game look at the 13 flagged heroes: broken aveline (hair/wing shards), benedict (mace off the hand, head on clavicle_r), lazlo (rapier floats, chest holes), marrow (arm on clavicle_r, shards), obrecht (hands on the thighs), corran (staff pieces float), saskia (left-side shards); minor perpetua, rook, brega; fine poppy, talvo, tansy.
- 2026-11-30 same branch, roster pass: i3d_refit ops pieces (sel.verts/near/comps, pivot elbow|wrist, translate, rigid), repose (arm never raised; worked poorly, unused), assign, reweightBox, moveRigid, keepWeights (gowns, tails, digitigrade meta bones keep their weights), restLike pelvis. Shipped only obrecht (+ LegacyGroundClamp). Marrow, saskia, corran, benedict re-fits REVERTED at the owner's review: the matched before/after in the editor (cap5.sh: same clip time, camera, hero facing it) showed no visible gain or a worse strike - my bind renders had oversold them. Not fixed: lazlo, aveline (arms still in the generated pose inside coat/gown: re-rig). Left on obrecht: small rock fragments near his hands in strikes. Lesson: torn hands/props show as "far from their bone" (vertex colour by distance to dominant bone segment) and sit at the landmark wrist of the generated pose.
- 2026-11-30 claude/awesome-cori-lmlwgx: Lazlo and Aveline RE-RIGGED without a source mesh or paid generation: the shipped GLBs still held the generated pose (arms never moved), so `i3d_unpose.py` rebuilt it (L071). Lazlo: body 15 cm off x 0 (bbox with the rapier), arm landmarks beside the sleeves; new landmarks from cross-sections, rapier rigid by box + blade line, coat skirt blend kept off the hands. Aveline: old "right arm" was her blown hair; hoop back in her hands in front of the gown once the elbow depth came from bone lengths (L072); hoop rigid_comps on hand_l, wings + blown hair rigid on spine_03, face lock re-measured. Both: restLike pelvis (16.4 deg), ground clamp, colliders re-measured, no chains (fused coat/gown, L018/L040). Matched before/after of every clip: SHIP both (Lazlo clearly better everywhere; Aveline better, wings still flip wide in Jog/Sword_Attack as before, hair shards from the generator remain). rig_audit flags Aveline only on honest exceptions (gown legs, wings in its head band). physics_classify's chest girth counts rigid hair on spine_03 (0.176 vs 0.113 body-only): kept the body-only value.
- 2026-11-30 claude/beautiful-thompson-pzmc41 (step 131): Aveline REMODELLED (owner pick D of four: braid, hoop at her left side, wings behind). Gemini credit was out -> fal nano-banana (artgen/fal_image.py) with the portrait as reference; cutout_soft.py (translucent wings, open hoop); TRELLIS; i3d_aveline_fix.py (hoop disc out, wings painted both sides from the concept, braid flare out, recentred 12 cm); body-centred landmarks, hoop rigid hand_l, wings rigid spine_03, braid graded spine_03->pelvis, gown/train ramped pelvis blends; restLike pelvis 9.2 deg; face lock re-measured; no chains (fused gown, L040). Offline sweep of 13 clips x front/back/+-70 with before/after and the >3x stretch share (docs/sigilbound/art/remodels/aveline/). Verdict SHIP WITH NOTE: Defeat_Slump end and lying Death01 fan the gown up behind her (rigid-on-pelvis gown, the shipped model too); Run streams the train; Idle_Talking puts the hoop rim across her right forearm. Headless EEVEE works with libEGL + EGL_PLATFORM=surfaceless (setup script on the environment). L098, L099.
- 2026-12-01 claude/step-133-weld: i3d "blocky" shading fixed at build time (weld-hd.mjs, L085): 40 soups welded (Odo 47,453 -> 11,586 vertices), smooth normals with a 60 deg crease, LOD1 now for every hero but the Titan, APK -6.6 MB. Real build 46545008011: Odo/Brega/Titan smoother at High, shard spikes stay hard, no tears or texture loss; Odo on Low now draws LOD1. Not fixed by it: the speckled rim on Low (render scale 0.6, no MSAA) and Aveline's torn torso (L077), both unchanged.
- 2026-12-01 tool/hero-normal-mask (step 154 tool 1): AO + derived normal maps for abel, odo, maelis; GLBs carry no tangents, so kit normal maps were drawn in a constant frame until the derivative frame (L093); AO in the UASTC mask cost 8x, ships as 256 px ETC1S (L094); i3d slivers with atlas-wide UVs must be left out of UV bakes.
- 2026-12-01 fix/legendary-models-1: model standard rollout, Legendary batch 1. Review path on the laptop: own editor on the worktree + the game ClipCheckTour driven by script eval (ClipCheckHeroes elements set by reflection; App.NoSave + Arena.Build for the fixed CI sky), every clip front+back at High in 2 min per hero; Blender 4.2 is installed (its bundled python.exe runs blenderforge tools with numpy). Audit kit flags were mostly generator/metric (L097); Stormbearer pole on neutral_bone dropped (piece_fix.mjs) SHIP; Leofric/Pyrrhus/Stormbearer capes never had chains: physics_rig cape (6x3, as Aldric) SHIP; CapeTour driven the same way (CapeHeroes elements by reflection); Vaelith feather-wing springs no visible gain in frozen frames, REVERT.
- 2026-12-01 fix/legendary-models-3: Ondessa neutral_bone pole dropped, Vex torn claw (L065 tear, rigid on the pelvis at the hip) dropped (piece_fix dropNear), Ulfgar cape chains: SHIP. Obrecht fist pieces made rigid: frames identical, shards are other torn pieces: REVERT. Zephyrine chest sash 1.7-2.7 cm off but invisible on her dark outfit at battle distance.
- 2026-12-01 fix/legendary-models-4: piece_fix dropSmall (loose pieces under N soup vertices not on a hand/forearm) cleared the chips drifting off Morvoren (SHIP) and some on Kharra (SHIP WITH NOTE: bits still attached to the body island in Run/Death01). Clemence helmet spike seated 1.5 cm: no visible gain, REVERT. Tiny pieces (1 cm beads, belt insides, under-floor gems) left.
- 2026-12-01 docs/brain-edge-on-wings: Aveline's "wing strips" in PR #22's smoke frames were her wing fans edge-on (editor orbit of Sword_Attack, Ult_Blessing); "0 chains" was SBPHYS not counting sb_ chains. No change, merged. Orbit before calling a sliver torn (L100).
- 2026-12-01 fix/legendary-models-5: no change for nocturne (shoulder studs: vertex-gap reading), seraphine (halo bells), solenne, vessa (spider creature: the biped thigh ratio does not apply), and the eye check of kaelith, morwenna, vorgrim, wick. Solenne: knees and boots through the kit gown in Sword_Attack (her strike; Run already overridden): a strike override changes her move set, so it is for the owner.
- 2026-12-01 fix/solenne-strike: a full-gown kit hero with a heavy weapon (default strike Sword_Attack) lunges both legs through the skirt. Every UAL strike with a stance step (Punch_Cross, Punch_Jab, Ult_Overhead, Ult_GroundPound) still shows a knee or boot; only the planted cast clip (Spell_Simple_Shoot) stays inside. Test candidates fast in the editor: set `AnimStyle.HdOverrides[id].Strike` by script eval, then run the clip-check tour for that hero (about 17 s a run).
- 2026-12-01 claude/step-132-corran-staff: Corran re-rigged from the generated pose (L105): staff, fist and splinters one rigid part on hand_r, turned 80.5 deg about the grip so it stands in Sword_Idle; left hand back on the arm; rig_audit clean. Real build 46563266136 vs main 46549868956, every pilot clip matched: staff whole and in hand in all 11 (was head by the knee, shards, head through the floor). SHIP WITH NOTE: from behind, a flat skin facet over his left shoulder blade (his left arm is fused into the back: L107, a tighter-reach re-rig in run 46568944354 made a thin arm and back holes - rejected); Hit_Kneel k1-3 the lower shaft goes under the floor (the staff stands in the hand as in the idle).
