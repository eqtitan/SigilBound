# Cape standard (gear system, 2026-12-13; spring cape chosen 2026-12-14)

Every hero cape, cloak, long coat tail and fan-wing panel follows this. Why each rule exists: `docs/sigilbound/art/CAPE_SYSTEM.md`
and lessons L307-L311. Owner mockup: the "Cape physics mockup" artifact (Leofric, Clemence, Ysabeau; shipped vs standard).
Status: owner review 1 (2026-12-13) asked for the cape to hang from the shoulders (section 3, now in the mockup). The owner's cape spec (Godot 4, parts 1-2, 2026-12-13) is mapped onto our settings in sections 2-5 (section 4a: item by item, with where we differ and why). Physics proven offline; real-build proof pending (builds 49185849750, 49188156996). Nothing rolls out before the owner's GO. **Decision 2026-12-14:** the owner chose the spring cape for every hero; Unity Cloth is rejected for now (section 10). Leofric's sheet cape is the first to ship; the rest follow the section 7 rollout after Dec 18.

Part of the gear standards set, in this order: **capes**, **weapons** (whips, bows, flails, staffs and spears, thrown weapons, banners,
sheathed weapons), then helmets, halos, horns, hair, tails, wings and fans, belts and sashes, pouches, scarves, jewellery, shoulder trims.

## 1. Class

A cape is **cloth on a spring chain**: Verlet chains `sb_20..29` (ChainKind.Cape), simulated by `Core/SpringSolver.cs`, mirrored in
`Tools~/models/gear_sim.mjs`. Not a rigid prop, not baked animation.

## 2. Chains (rigging, `physics_rig.py`)

| Cape length (anchor to hem) | Bones per strand | Strands across |
|---|---|---|
| to hip (< 40 cm) | 2-3 | 3-5 |
| to knee (40-80 cm) | 3-4 | 5-7 |
| floor length (> 80 cm) | ceil(length / 0.2 m), at least 4 | 5-7 |

- No bone longer than **20 cm**; the last joint sits **at the hem**.
- Strands **6-9 cm apart** at the root, all on the cloth they drive (L305), rest shape **hanging**, not flared behind the legs.
- At most 10 cape chains, 36 joints in all.
- The cape is its **own skinned mesh** (or its own island), skinned **only to its cape chains** below the collar row (section 3).
- **No scale on the skeleton**: every skeleton and chain node has scale 1; a hero's size is a scale on the holder above the model
  (HeroModel), never on a bone. A scaled bone stretches the chain lengths the solver keeps. Scan 2026-12-13: 0 scaled nodes on all 23
  caped heroes.
- Owner reference: 3-5 chains x 4-6 bones. We use **more strands** (5-7, 6-9 cm apart) because one strand per leg let a thigh pass
  between strands and the cloth between them tore into strips (L255, L305); bones per strand match (4-6 at 20 cm on a knee-to-floor
  cape). **Gap today:** the 20 kit capes have 5-6 strands of **3 bones of about 28 cm** (Kaija, Ottavia 4). Three long bones bend
  at two points only, so a soft hem kinks the sheet below the first joint; `cape_drape.py --bones 5` (the default) re-chains each strand to 5 equal bones (about 18 cm) with new joints and re-weighted cloth; the mockup shows it, shipped GLBs take it in the rollout (7).

## 3. Anchoring, rest shape and weights (owner 2026-12-13: "The top of the cape looks like its stuck to the back of the model instead of flowing")

**Pinned only at the shoulders.** A cape is held only along the shoulder and collar line. Everything below hangs from it.

**A sheet, not a garment** (owner, mockup review 2026-12-13: "fitted look around back instead of cape acting as a sheet"). Re-hanging a kit cape (cape_drape.py) keeps its fitted cut: it wraps round the ribs, is shaped round the pauldrons and is the same width from collar to hem. `unity/Tools~/blenderforge/cape_sheet.py SRC DST` replaces it with a new cloth sheet:
- a straight top line between the shoulder points (upperarm joints) at the height of the `Mount_Cape_Clasp_Center` socket (section 9), behind the pauldrons, the 2.5 cm armour standoff off whatever is there; it touches the body only along that line, and that collar strip is rigid on the socket's bone;
- flat across the back (no wrap); the edges hang straight down past the arms;
- a flared cut: `--flare 0.6`, so the hem is 60% wider than the shoulders;
- folds that start small at the collar and deepen to `--fold-depth` 5 cm at the hem, about `--folds` 4.5 across, a little uneven in spacing and depth. These are the folds the owner chose ("previous wrinkles looked much better", 2026-12-13); the gathered-fold variant of e990eb00 was reverted. A narrow cape (under 0.35 m across the shoulders, e.g. Clemence) takes `--strands 5 --folds 3 --fold-depth 0.035`: with 7 strands and deep folds it split into separate strips (blind review 6);
- thin cloth: two faces 3 mm apart with open edges, and a soft, slightly uneven hem (about 3 cm, no notches);
- its own chains, `--strands` 7 x `--bones` 5 (about 20 cm each). The strip above the roots is 100% on spine_03; below that, each point is shared between its two nearest strands and bones. The old cape's chains are renamed `old_sb_..`, so the spring rig ignores them;
- one patch of the old cape's own cloth for its colour.
Values on the sheet are the 5-bone ones in section 4 (1.4 -> 0.5).

| Rule | Standard |
|---|---|
| Pin | Only the collar and yoke row (above the chain roots) is rigid: 100% on the upper chest and shoulders (spine_03, clavicles; half on neck_01 at the very collar). The owner's "rigid collar". |
| Free rows | From the first row under the collar down to the hem: chain bones only. No weight on spine, pelvis, thighs or neck. |
| Rest shape | One plane that starts at the collar itself and leans out from vertical just enough to clear everything below: at least 7 degrees (the owner's 5-10), more only where the hero's own waist and seat need it (Leofric 9, Clemence 18; at most 25). No step or hump under the collar (review 3: a plane started behind the collar read as a backpack). It never follows the body's contour. |
| Stand-off | In the bind pose the inner face rests on the shoulder blades (1.5 cm, the cloth's thickness) and the air gap opens below them: at least 3 cm off the seat, more at the small of the back (Clemence 8 cm at half length). In motion the colliders hold it 7 cm off the torso, hips and thighs (section 5). |
| Cross-section | Smooth: the side edges wrap forward (0.10-0.16 m at the edge, as the kit cape) and soft vertical folds deepen to the hem (about 1.2 cm). No lobes over the seat or the shoulder blades. |
| Shading | Normals come from the final drape shape, never from the shrink-wrapped one (old normals keep drawing the lobes). |
| Thickness | The sheet moves as one smooth field (no sharp per-vertex moves), so its two faces never cross: crossing faces show as rectangular marks. |
| Chains | Chain joints lie in the cloth they drive, after the drape. |

How it is made:
- **Kit capes** (`ubc.py make_cape`, its own island): `unity/Tools~/blenderforge/cape_drape.py SRC DST` re-hangs a shipped GLB in place. It applies the rest shape, stand-off, cross-section and normals above, moves the chain joints with the cloth and rebuilds their inverse binds, and takes the free rows off the body. Vertex count, UVs and chains stay.
- **Fused capes** (image-to-3D, the cape is part of the body mesh) cannot be re-hung in place. They are re-cut or rebuilt as their own layer by hero-solids first (section 8).
- Cutting: the cape is its own mesh or cleanly separable, never fused into the body or tail root (L304). A floor-length cape that hangs behind both legs gets a **slit or two panels**; one panel never spans both legs below the knee (L255). Strands are 6-9 cm apart at the root, with the joints on the cloth they drive (L305).

## 4. Physics settings (`Core/Kit/SpringRigs.cs`)

Kind defaults (ChainKinds.Defaults): Stiffness 2.2, Drag 0.55, Gravity 0, JointRadius 0.025, MaxAngle 12, Inflate 0.045,
FloorBand 0.05, Inertia 0.8. The standard turns on, for every cape:

| Setting | Standard value | What it does |
|---|---|---|
| Interpolate (frame blending) | on (everyone) | same cloth at 12, 30 and 60 fps |
| Hang | 1 | rest directions near level turn down: no sail in rolls and dives |
| Sheet | 1 (0.5 for floor-length capes that hug the body face down) | strands stay one sheet: no strips, fins or swapped sides |
| Segments | 1 | whole bones meet the leg capsules: no cloth through thighs |
| Under | 1 | on its back the whole cape lies flat under the body: no fins between the legs |

Plus the **cloth gradient** (owner's spec part 2, item 4): firm under the collar, loose at the hem, in a straight line down each chain.

| Setting | Collar (first joint) | Hem (last joint) | Owner's spec (collar / hem) |
|---|---|---|---|
| Stiffness / StiffnessTip | 1.4 (2.4 on a 3-bone cape) | 0.5 (0.8) | 0.6-0.8 / 0.15-0.3 |
| Drag / DragTip | 0.4 | 0.55 | 0.3-0.5 / 0.4-0.6 |
| Gravity | 1 | 1 | 1.0 |

Same solver maths as the owner's (Verlet spring bones, VRM style: stiffness and gravity per second, drag = velocity lost per step), so
the values compare directly. Drag and gravity are the owner's. **Stiffness is 2x the owner's on a 5-bone cape (3x on the old
3-bone ones), at their 3:1 ratio**: at the owner's values gravity wins and the cape drops straight onto the legs in the idle, which
loses the air off the back the owner asked for (offline side views 2026-12-13). The 3-bone values stay on shipped capes until each is
re-chained; the two change together.

Material presets (owner item 8; per hero, no code change): **wool** (default) as above; **silk** Stiffness 1.0 -> 0.35, Drag 0.35 -> 0.5,
Gravity 0.7; **heavy wool / leather** Stiffness 1.8 -> 0.8, Drag 0.5 -> 0.6, Gravity 1.2 (5-bone values). Silk and leather are proposals, not yet
proven on a hero.

Per-hero values may change only the material preset, Inertia (0.6-0.9), Sheet (0.5-1) and the collider sizes, and each change needs
a measured reason in a comment. MaxAngle stays at the kind default.

### 4a. The owner's cape spec, item by item

| Owner's item | Ours | Same or why different |
|---|---|---|
| Spring bones on bone chains, no soft-body / cloth sim on characters | SpringSolver chains | Same. Soft body only for static world props (banners, flags). |
| Cape is its own skinned mesh on its own chains, 3-5 chains x 4-6 bones | section 2 | More strands (6-9 cm apart) so legs never pass between them; kit capes still at 3 bones (gap, re-chain in rollout). |
| No scale on the skeleton; global scale on a parent | section 2 | Same: hero size is the holder's scale; 0 scaled bones today. |
| Simulator directly under the skeleton | SpringBones on the hero model, simulated in the holder's space | Same idea: the cloth is solved in the hero's own space, so the battle camera and arena moves never reach it. |
| Capsules on chest, hips, both thighs | Torso, Hips, Thighs, Calves, Extra, Ground (section 5) | Ours adds calves and the floor, for long capes in kneels and on the ground. |
| Rigid collar: top row 100% on upper chest and shoulders | section 3, Pin | Same. |
| Stiffness / drag / gravity gradient | section 4, StiffnessTip / DragTip | Same shape; stiffness 3x (above). |
| Collision radius 0.05-0.08 (top), 0.08-0.12 (hem) | JointRadius 0.025 + Inflate 0.045 = 7 cm, whole length | Ours tests whole bones against the legs (Segments), not only joints, so the hem does not need a bigger ball to stay out of the thighs. |
| Reference space for dashes, rolls, teleports (or clamp and reset) | Holder space + Inertia 0.8 + CarryLimit (a move over 0.5 m or a turn over 60 deg in one frame is a teleport: no carry) + Reset after a 0.25 s gap | Same. |
| Sprint billow: gravity + wind - velocity x drag scale | Inertia 0.8: the cloth keeps 80% of its world place each frame and the springs pull it back | Same effect (a trail that grows with speed). No wind in battle. Mockup Run plays the hero running forward at 6 m/s. |
| Fast-turn guard: rest pose 5-10 deg back from the spine | section 3 rest shape (7-25 deg) + SpinCarry for heroes who spin in a strike | Same; more lean only where the body needs it. |
| Stiffness, drag, gravity, wind exposed per cape; silk / wool / leather presets | SpringRigs per hero + presets above | Same, without wind. |

### 4b. The owner's Godot cape package (2026-12-13): what we adopted

The package is Godot (SpringBoneSimulator3D plus a controller script). These are the same ideas in our SpringRigs.

| Package item | Unity / Sigilbound equivalent | Status |
|---|---|---|
| Horizontal blend 15-25% between adjacent chains | `cape_sheet.py` weights: each point is shared linearly between its two nearest strands (up to 50/50 midway) and its two nearest bones | adopted (more blend than the package's floor; with 7 strands on a narrow cape it still split into strips, so narrow capes take 5) |
| `max_horizontal_pull` 1.4-1.8 ("sticks straight out like a board during dashes") | `SpringRig.MaxPull` (m/s): the most holder travel that `SpringSolver.Carry` passes into the cloth; turns are carried in full | adopted: in C#, the preview and SpringTests 6d2. Cape value 3 m/s, so a 12 m/s run-in trails like a 3 m/s run. Off on shipped capes until the owner's GO |
| End / tip bone on each chain | the last node of each strand (`sb_2k_N`) is a tip, not a skin joint; the hem is simulated up to it | already so |
| Teleport reset | `SpringSolver.CarryLimit` (over 0.5 m or 60 degrees in a frame is not carried) and `ResetDt` (a long frame restarts the chain) | already so |
| Hem flutter and gusts (in battle, flutter only) | `SpringRig.Flutter`: a vertical sine at `FlutterHz` 7.5, Flutter x (0.2 + 0.05 x holder speed) of gravity, times the square of the joint's place down its chain, with a phase per chain and down the chain; no world wind | adopted: in C#, the preview and SpringTests 6d3. Cape value 0.6; off on shipped capes |
| Material presets (gradient top -> hem) | per-hero SpringRigs, 5-bone values = 2x the package's stiffness (our pull per bone scales 1/L), same drag and gravity: **silk** 0.9 -> 0.24, D 0.30, G 0.75, MaxPull 4; **linen** 1.3 -> 0.44, D 0.42, G 1.0, MaxPull 3 (Clemence); **heavy wool** 1.56 -> 0.7, D 0.55, G 1.25, MaxPull 2.5 (Leofric); **leather** 1.7 -> 1.0, D 0.62, G 1.4, MaxPull 2; **tattered** 1.0 -> 0.2, D 0.25, G 0.85, MaxPull 4 | proposals; the mockup uses 1.4 -> 0.5, D 0.4 -> 0.55, G 1, MaxPull 3, Flutter 0.6 for both |
| Tuning order: rubber-banding -> drag before stiffness; back clipping -> upper radius and the chest / hip capsules | the same: `Drag`/`DragTip` first; `JointRadius`, `Inflate` and `HipR` for the back | adopted as the tuning order |

## 5. Colliders and the floor

- Mask: Torso, Hips, Thighs, Calves, Extra, Ground (ChainKinds.Mask).
- Leg capsules match the leg mesh (not inflated beyond 1.5x) so whole-bone tests do not push the cloth off the body.
- Floor: joints within JointRadius + FloorBand of the floor with a downward rest lie flat on it and stop meeting the body; with
  Under, all of them do while the hero is on his back (roots facing the floor, cos below -0.5, anchor under 35 cm).

## 6. Checks (what enforces this)

| Check | Where | Pass |
|---|---|---|
| Game solver = preview | SpringTests 6k (`spring_cape.json`) | worst quaternion gap < 1e-4 over >= 60 frames per cape hero |
| Opt-ins only on listed heroes | SpringTests 6k | Hang, Sheet, Segments, Under only on the heroes 6k lists |
| Under lays a lying cape flat | SpringTests 6k | highest joint lower with Under, < 3 cm; standing unchanged |
| Tails and capes do not arch face down | SpringTests 6j | measured from the chain root (L310) |
| Per-clip cloth metrics | `cape_measure.mjs` (vs `--legacy`) | stand 0 in every clip; seg, gap and cross no worse than before in any clip. Targets, not yet met by all proof heroes (roll seg 4-7 cm, Clemence roll gap 26 cm): seg < 2 cm, gap < 15 cm, cross 0 |
| Frame-rate match | `cape_measure.mjs --fps 20` vs 60 | target: tip rms within 3 cm of 60 fps (Talvo tail 2.5 cm measured) |
| Real build | workflow_dispatch + smoke frames (L004) | gear roll, slump and death frames: no sail, fin, strip or leg clip |

## 7. Rollout (after Dec 18, the pace rule; plan written 2026-12-14, offline only)

The spring sheet cape (`cape_sheet.py`, section 3), proven on Leofric, goes to every caped hero in batches.

**Step 0 (before tuning any cape): make the offline sim reproduce the game's lying pose (L321).**
- The problem: in real build 49351232358 (claude/leofric-cape 391c3919) Leofric's cape stands up beside him as a stiff panel when he dies on his back (motion tour `gear-leofric-death-1`, `-death-2`, `-death-2-top`). gear_sim and cape_measure show it lying flat in the same clip, with stand 0.
- The task: find what the game does that the sim doesn't (the gear tour's clip order and travel, the ground clamp, the lying stepping), until `gear_sim` renders that frame as the build does. Only then tune.
- The check: a blind reviewer compares the sim frame and the build frame side by side.

**Then Leofric** (the owner chose "Fix all 3, then ship", 2026-12-14; deferred to the rollout by the lead the same day).
- Branch claude/leofric-cape (from main) holds the narrow port of the cape solver plus his cape. It is not merged; Ysabeau's wing branch needs its solver.
- His settings there: `Stiffness 2.4, StiffnessTip 0.8, Inflate 0.09, MaxPull 3, MaxAngle 24, GravityLie 0.55, Flutter 0`, plus Hang, Sheet, Segments and Under.
- Colour passes (AO patch 175, slate albedo 56,84,104). Still to fix, after step 0: the hem in the thrusts (a thin twisted strip) and the panel beside him when he dies.

**Per hero:**
1. Cut the sheet with `cape_sheet.py` (Blender; needs a numpy-capable Python): folds as at 6f091d85, flare 0.6, collar line at Mount_Cape_Clasp_Center, standoff 2.5 cm.
2. Start from Leofric's settings. Then run `node cape_legs.mjs <hero>` (SB_GLB for the scratch GLB) BEFORE any mockup or sheet is shown (L319). Pass = no worse than the hero's line. Prefer stiffness and Inflate over raising a line.
3. `cape_measure.mjs` before/after table, then a blind review of the kneel, face-down, run and idle frames.
4. SpringTests 6k: add the hero to the opt-in list and the `spring_cape.json` fixture.

**Per batch** (4-6 heroes): one real build with the batch in clip_heroes (a-z ids only, L318), a before/after sheet, then the owner's GO.

**Batches** (Legendaries first within each; the largest leg debts on the 2026-12-14 cape_legs check get the most attention):
- **A, big debts (the new sheet should clear most of it):** clemence (n 13945, 7.9 cm; her Ult_DashStrike leg-through is a must-fix), ottavia (12208, 6.4 cm), ilsabet (9577), kaija (8038; her GLB is hero-solids' to touch, so ask first), imogen (6539), hilde (5812).
- **B, middling:** sprig (2735), aurelia (2676), aldric (494), tallow (327), dunstan (217), dorian (131).
- **C, near clean:** nocturne (85, but 7.6 cm in Ult_DashStrike), pyrrhus, stormbearer, wick, bastian, lucan, ulfgar.
- **After hero-solids' work:** vorgrim (Tailed rule: tail colliders and a split hem; his rebuild first); ashmira and augustin (re-cut as their own layer first, section 8).
- **Not capes:** gloam (re-classify).
- **Still to scan:** the image-to-3D heroes whose portrait shows a cape (section 8).

After each batch, lower each hero's line in `cape_legs_baseline.txt` to the new numbers, so the gains are locked in.

**Flail chains, in the same after-Dec-18 rollout (lead, 2026-12-14; offline planning only now).**
Hero-props' audit against the owner's flail sheet failed five heroes for one reason: the kit flail is one rigid piece on hand_r, so the chain never hangs slack.
- **The rule:** WEAPONS_INVENTORY.md "Flail rule" (claude/hero-props-fix 3b5d19da).
- **Evidence:** side-session notes `flail_audit_a.jpg`, `flail_audit_b.jpg`, `flail_audit_ambrose_zoom.jpg`.

The heroes and the faults:

| Hero | Item | Fault | Plan |
|---|---|---|---|
| bastian | shackle and ball | chain sticks out sideways in idle, the ball floats | chain from the fist; with his batch C cape |
| ansel | censer | held out level behind him in idle | chain from the haft tip |
| dorian | anchor chain | held out level in idle | chain from the fist, anchor hanging low; with his batch B cape |
| ysolde | chain-whip | a stiff straight rod in idle | chain from the fist, whip-length limit |
| ambrose | key ring | keys float at hand height, curl back from the tip | the portrait has no haft: hero-props changes the prop to haft-less (kit_props is theirs), then the ring hangs from the fist |

- **The fix:** a spring chain from the haft's tip swivel, or from the fist where there is no haft. Its length is no longer than the haft. It hangs slack under gravity when idle, is taut only in strikes, and swings away from the torso.
- **Template:** reuse the chain setup from Ilsabet's re-seat (regen-a), the first worked example. Don't design a second one.
  - Body colliders as for capes (torso, hips, thighs), so the head swings clear of the body.
  - A floor clamp for the down clips.
- **Per hero:**
  1. An offline `gear_sim.mjs` idle and strike check against the portrait.
  2. A blind review.
  3. Batch with the capes into the same real build and owner before/after.

## 8. Which heroes need what (2026-12-13 scan of every GLB with a cape chain)

- **Re-hang in place with `cape_drape.py`** (kit capes, own island, 20): aldric, aurelia, bastian, clemence, dorian, dunstan, hilde,
  ilsabet, imogen, kaija, leofric, lucan, nocturne, ottavia, pyrrhus, sprig, stormbearer, tallow, ulfgar, wick.
  Vorgrim's separate black cape (own island) also takes it; hero-solids is rebuilding him in full, so his cape follows that rebuild.
- **Re-cut as their own layer first (hero-solids):** ashmira and augustin. Their "cape" island is 37-41% of the whole mesh, so it is fused with the body.
- **Not a cape:** gloam's sb_2x chains hang from the pelvis on the body island. Classify him again (a flap or skirt), not under this standard.
- **Still to scan:** image-to-3D heroes whose portrait shows a cape but whose GLB has no cape chain. Run `physics_classify.py` over the 40
  image-to-3D heroes (placeholder_audit section 3) during the rollout. Each one found joins the re-cut list.

## 9. Gear mount sockets (owner's ArmorMountGenerator and unity-gear-physics skill, 2026-12-13)

Every hero gets the same named sockets, so worn gear has one consistent anchor. The table is `Core/Rig/GearMounts.cs`; the socket names are the skill's (`.claude/skills/unity-gear-physics`), so the skill and our code match. The game makes each socket once, under its bone (the first of its bones the model has), in `Client/SpringBones.MakeMounts`, with the offsets of the hero's body archetype. A socket that is already there is never moved, so a hand-tuned one stays. Offsets are in glTF model axes at the bind pose (m; +Y up, -Z back, +X the hero's left); the game mirrors x, as glTFast does.

| Socket | Bone (fallback) | Offset (x, y, z), Standard | Turn | Carries |
|---|---|---|---|---|
| Mount_Cape_Clasp_Center | spine_03 (spine_02) | 0, 0.18, -0.09 | | the cape's collar line, rigid (cape_sheet.py hangs the top line at its height) |
| Mount_Back_Gear | spine_03 (spine_02) | 0, 0.07, -0.14 | | weapons and shields worn on the back, quivers |
| Mount_Pauldron_L / _R | clavicle (upperarm) | +-0.06, 0.04, 0 | | pauldrons |
| Mount_Belt | pelvis | 0, 0, 0 | | belts, pouches, sheathed weapons |
| Mount_Tasset_L / _R | thigh (pelvis, for a hero with no legs: Vessa) | +-0.05, 0, 0 | -+10 deg about z | tassets |
| Mount_Forearm_L / _R | lowerarm | 0, 0.12, -0.04 | | bracers, forearm guards |
| Mount_Cape_Clasp_L / _R | clavicle (spine_03) | +-0.03, 0.05, -0.04 | | dual clavicle clasps: wide, heavy cloaks and mantles (blend the middle of the collar to spine_03 so raised arms do not tear it) |
| Mount_Cape_Gorget_Front | spine_03 (spine_02) | 0, 0.17, 0.09 | | the throat notch: cowls, wraps, circular cloaks |
| Mount_Cape_Spine_Tether | spine_02 (spine_03) | 0, 0.02, -0.11 | | anti-flap: holds the upper-mid back so a cape cannot flip over the head in a dash |
| Mount_Cape_Belt_Loop | pelvis | 0, 0.02, -0.11 | | waist retention for long cloaks and surcoats |
| Mount_Hood_Base / Mount_Hood_Head | spine_03 / Head (neck_01) | 0, 0.19, -0.08 / 0, 0.08, 0 | | hood down / hood up (swap meshes, do not simulate the change) |

**Names and bones.** The skill names Humanoid bones; ours are: UpperChest = spine_03, Chest = spine_02, Hips = pelvis, Neck = neck_01, Head = Head, Shoulder = clavicle, UpperArm = upperarm, LowerArm = lowerarm, UpperLeg = thigh, Tail_01/02 = the tail chain sb_30_0/1 (`GearMounts.BoneAlias`). The old name Mount_Cape_Clasp is now Mount_Cape_Clasp_Center (`GearMounts.NameAlias`). Our spine_03 sits about 10 cm below the skill's UpperChest, so the sockets on it carry +0.10 m of height over the skill's numbers: the clasp lands on the shoulder line.

**Armour standoff.** Collar mounts sit 2.5 cm (`GearMounts.ArmourStandoff`) off the armour or body under them, so a collar never sinks into a gorget or backplate; cape_sheet.py hangs the top line that far off whatever is there.

**Rigid collar, dynamic cutoff.** The collar strip is 100% on the clasp's bone. Simulation starts 5-10 cm below the collar rim: on the springs, the strand roots sit 6 cm down (cape_sheet `t_root`) and the stiffness gradient (StiffnessTip) is the ramp; on Unity Cloth (an experiment, below) it is a max-distance ramp of 0 at the collar, 0.05 m, 0.15 m, then 0.35 m or more at the hem. The spine tether is a 3-6 cm limit on the upper-mid back (on springs: the strand roots' MaxAngle or a back capsule); the belt loop holds a waist band within 4 cm. Neither is in use yet: they are there for the first cape that needs them.

**Back gear on the floor.** A hero whose back gear (on Mount_Back_Gear) would sink through the floor when lying down gets a floor clamp. It is a capsule along the item's back face, about 6 cm in radius, on the socket's bone (spine_03), added as clamp points to the GroundClamp hip lift, so a lying body lifts until the item rests on the floor. Measure the capsule on the item's back face, not as a sphere at the socket: a deep item like Mabon's hourglass reaches 0.56 m behind the spine. Code: RigProfiles.LegacyBackGear (BackGearFloor) and BodyPhysics clamp points back_gear_a/back_gear_b. Heroes now: mabon, merrit (hero-props, claude/hero-props-fix 4b4d4027, PR #234).

**Body archetypes** (`GearMounts.ArchetypeOf`, from the rig: a brute skeleton in RigProfiles, then tail chains sb_30..34, then a stout build where the shoulder span is at least 0.45 of the head's height; `GearMounts.For` gives the offsets):

| Archetype | Changes from Standard | Colliders | Heroes now (SpringTests 8c) |
|---|---|---|---|
| Standard | none | the physics standard's body set | the other 151 |
| Stout | clasp 0, 0.16, -0.07; back gear z -0.16; pauldrons x +-0.085 | torso and hip capsules 20-30% wider; the cape drapes outside the shoulder plates | benedict, crusk, holt, obrecht |
| HeavyBrute | clasp 0, 0.20, -0.12, pitched 15 degrees back over the hump; back gear 0, 0.08, -0.18; pauldrons x +-0.095 | a tilted capsule over the upper-spine hump; shells round spiked pauldrons | gloam, titan |
| Tailed | clasp 0, 0.17, -0.09 (horns, neck ridge); belt 0, 0.05, 0 on the pelvic crest above the tail root | tail capsules on the tail chain (SpringRig.TailR) so the cape rides over the tail base | ashmira, talvo, vorgrim |

**The Tailed rule:** a tailed hero's cape gets tail colliders AND a split hem (or a hem raised to mid-calf) so the tail moves freely. Vorgrim's slit cape (hero-solids) is this rule.

**Unity Cloth** was tried and rejected (section 10). Every cape is a spring cape.

Checks: SpringTests 8b (every one of the 16 sockets resolves on all 160 humanoid heroes) and 8c (the archetype list; vorgrim Tailed, ysabeau's wings not a tail, leofric Standard).

## 10. Decision: spring cape, not Unity Cloth (owner, 2026-12-14)

The owner compared Leofric's spring sheet cape with Unity's built-in Cloth (Heavy Wool preset) in the same build and the same clips: CI run 49302209923, test branch claude/cape-cloth-test eee535e8, clip-tour ids `leofric` and `leofriccloth`. Side-by-side: side-session notes `gear-system/leofric-spring-vs-cloth.png` and `.md`. The owner chose **Spring cape**.

- **What Cloth showed.** A torn, speckled mess on his back in every standing clip, and no cape at all once he was down.
  - Extra frame time: +2.66 ms for one hero (108.53 vs 105.87 ms, CI machine with 4 cores and software graphics, not a phone).
  - 2,170 cloth points.
  - Settle speed: 3,000-6,000 cm/s standing, against under 50 for a calm cape. A 364,864 cm/s spike on landing, then 29 cm/s after 3 s lying.
- **Why it probably failed (not proven).** A quick setup: the full-detail double-sided cape, front and back sharing its points, and a 1.2 m swing limit.
- **If Cloth is ever tried again:**
  - a coarse, one-sided proxy sheet of about 250 points that drives the visible cape;
  - a short swing limit;
  - the cost measured on a phone, not CI;
  - the `com.unity.modules.cloth` manifest module (L318).
- **The test branch** claude/cape-cloth-test is parked, never merged: its ClothCape.cs, the Cloth module in manifest.json and the `<hero>cloth` clip-tour ids stay off main. Its one useful change, Leofric's stiffer settings and 9 cm Inflate (L319), is on claude/cape-system.
