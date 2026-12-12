# Gear physics standard: what heroes wear moves like it weighs something

Owner, 2026-12-05: "someone to make sure the items our heros wear act on physics". This page is the standard for every
worn item that should swing: capes, cloaks, robe and gown skirts, coat tails, tabards, long hair, braids, ponytails,
tassels, sashes, scarves, belts and pouches, sheaths, plumes and crests, earrings and pendants, banners, chains, tails,
soft wings and long ears. It extends the physics standard (`PHYSICS.md`, L039): one body collider set per hero, spring
chains in the GLB (`sb_<k>_<i>`, the chain number is the kind), simulated by `Core/SpringSolver.cs` /
`Client/SpringBones.cs`. The roster audit against it is `GEAR_AUDIT.md`.

AAA practice this follows (adopt / adapt, never copy): the secondary-motion layer of shipped character games is a
cheap per-bone spring chain with capsule colliders, a swing limit, world-space inertia so cloth trails the character's
travel, a floor plane, and a cost cap per quality tier (Unity's UniVRM SpringBone, Unreal's AnimDynamics / RigidBody
node, the "jiggle bone" chains of most mobile hero collectors). Full cloth simulation is not used on phones.

## 1. Rule zero: separate parts first

A chain can only swing what is free to move.
- **Kit heroes** build cloth, hair, wings and tails as their own pieces, so they can go straight on chains.
- **Image-to-3D heroes** are one fused shell. A cape, robe, braid or tail fused to the body tears or stretches on a chain
  (L018, L047, L040). Free the part first: rig-time landmarks (a tail with its own `tail_*` bones), a box-picked panel with
  `layer` / `rebind` / `cut` (`physics_rig.py` "boxes", L047), a code-built part (`accessory_attach.py`, tails L133,
  capes L063), or a remodel with the part separate. A part that cannot be freed stays rigid and goes on the remodel list
  in `GEAR_AUDIT.md`: no chains on a fused part, ever.
- **Rigid, never physics:** weapons, shields, staffs, crowns, helmets, hats, halos, held props, stiff collars, armour
  plates, shells, crests that are carved or metal (`RigidSpec`; `prop_rigid.py`). A rigid crest or plume is not a defect.

## 2. Item classes and spring settings

Settings are the kind defaults in `Core/Rig/RigChains.cs` (`ChainKinds.Defaults`); a hero overrides them in
`Core/Kit/SpringRigs.cs` as `["id:kind"]`. Stiffness and gravity are UniVRM's units (per second, per step); drag is the
velocity lost per 1/60 s step. Wind is not in the runtime yet (section 5.6).

| Class (items) | Kind, chain no. | Chains x bones | Stiffness | Drag | Gravity | Joint r | Swing limit | Floor | Inertia |
|---|---|---|---|---|---|---|---|---|---|
| Cape, cloak, long mantle, tabard panel | Cape 20-29 | 5-7 x 3 (4 for a wide stance, L039) | 2.2 | 0.55 | 0 by default; 1 upright-only for the gear-C capes (gravity everywhere drapes a cape into bent legs, wide leg colliders tent it: L238) | 2.5 cm | 12 deg (16 for leofric, pyrrhus, stormbearer, wick) | FloorBand 5 cm | 0.8 |
| Robe / gown skirt, coat tails, kilt | Skirt 0-19 | ring of 8-12 x 3 | 1.5 | 0.45 | 0 | 3 cm | - | ground | 0.5 |
| Long hair, braid, ponytail, long plume | Hair 40-49 | 1-5 x 2-3 | 2.5 | 0.5 | 0.1 | 2 cm | 35 deg | ground | 0.8 |
| Tail (short) | Tail 30-34 | 1 x 4-7 | 2.0 | 0.35 | 0 | 4 cm | - | ground | 0.6 |
| Tail resting on the floor (long dragon / cat tail) | Tail 30-34 | 1 x 6 | 3.0 | 0.45 | 0 | 4 cm | 30 deg | FloorBand for a tail that lies FLAT on the floor (Talvo). A tail that curls up off the floor adds `LieHeight` (Vorgrim 10 cm, Perpetua 15 cm): plain ground while the root is above it, the floor rule for the whole chain once the hero lies (L235) | 0.5 |
| Soft wings (membrane, feather, petal) | SoftWings 35-39 | 1 per wing x 3; ribs ride the wing (L126) | 3.0 | 0.5 | 0 | 3 cm | 20 deg | lying: hold the animated pose (LieHeight without FloorBand, L237); FloorBand only for fans proven in a real-build top view | 0.4 |
| Long ears | Ears 50-54 | 1 per ear x 2 | 4.0 | 0.6 | 0 | 1.5 cm | 25 deg | - | 0.3 |
| Sash end, tassel, scarf end, ribbon, belt flap | Sash 55-59 | 1 x 2 | 1.5 | 0.5 | 0.2 | 2 cm | 40 deg | ground | 0.8 |
| Pouch, satchel, lantern, bell, charm, sheath tip | Pouch 60-63 | 1 x 1-2 | 1.5 | 0.5 | 0.2 | the item's own radius | 40 deg | ground | 0.8 |
| Hanging chain, pendant, earring, key ring | Chain 64-66 | 1 x 2-3 | 1.5 | 0.5 | 0.2 | 2 cm (heavy pendant: its radius) | 40 deg | ground | 0.8 |
| Banner, pennant on the back | Banner 67-69 | 2-3 x 3 | 1.5 | 0.5 | 0.2 | 2 cm | 40 deg | - | 0.8 |

Starting points, not laws: every hero is judged on its frames (section 7). Earrings, small charms and short scarf ends are
optional: they cost joints for motion nobody sees at battle distance, so they come last and only on High/Ultra (section 6).

**Lying face down (`LieGravity`, 2026-12-11).** A tail has no gravity, so it keeps the angle its base has in the clip. When the hero falls on
their face that angle points up and the tail stood in the air (Talvo 98 cm, Vorgrim 73 cm). `LieGravity` pulls it down only while the tail's
base points up: nothing at or below level, all of it from 20 degrees, in Low quality too. `talvo:tail` and `vorgrim:tail` have it at 3. It also
acts for about 0.4 s of the dodge (`Roll`), where the tail now hangs over the body (accepted by the lead 2026-12-11; clear of the body in the
preview). A test names Roll and Defeat_Slump as the only clips of theirs it may change, and the gear pass shoots both (`roll-*`, `defeat-*`). Check any new long tail in Defeat_Slump, from the front.

**A cloak skinned to the tail (`weight_smooth` `detach`, 2026-12-11).** Bone heat had tied Vorgrim's cloak to his tail bones (tail_01 up
to the shoulders, tail_06 on the back): in the dodge (`Roll`) the clip turns the tail root about 25 degrees against the pelvis and the
spring moves the tip, and the cloak tore into flat boards and loose pieces (real build 48857615682, roll-1..3). `weight_smooth.json`
vorgrim moves every weight on `sb_30_*` off the vertices more than 0.1 m from the tail's centre line (fading in over 0.2 m) to the
spine bone nearest in height, then smooths them 30 times without bringing a tail bone back. Offline, the cloak's torn area falls in
every clip (Roll peak 7281 to 1767 cm2, Death01 12191 to 4346, Defeat_Slump 1986 to 1301, Sword_Attack 3478 to 2488). Check any
chained hero's cloth for weights on the chain: a spring bone should move only its own part.

**Cross-limb weights, faded: tried and reverted (2026-12-11).** `limbs: "arms"` (arm and leg cross weights faded out), `also`
(the cloak at the tail root off the chain), `only` (tail segments blended) and `rigid: "noarm"` (hip pieces off the hand) all scored
better offline, but the real build 48892641799 showed new pale spikes and shards on Vorgrim (run-back, defeat-end-front and -back, on the
floor in death-1) and the roll's planks unchanged. Vorgrim's weights are back to the `detach` alone (78e011a1). The ops stay in
weight_smooth.mjs; add one change at a time, each proven in a real build (L244). Change 1 (after shading was ruled out by
build 48904204386): `also: ["spine", "clavicle"]` alone, for the roll-1/2 planks at the tail root.

Open, small: when Talvo lies on his back (Death01), a spike near his tail tip looks like a loose chip, because its base is just under the
floor. It is the tail's height on the floor and its mesh, not `LieGravity`; barely visible at battle distance (review of run 48812711914).

## 3. Colliders

**Body set (every hero):** head sphere, neck, chest, spine, hips, upper/lower arms, thighs, calves - capsules sized from
the hero's own girth (`BodyColliderData.cs`, measured by `physics_classify.py --all` on GLBs **without** chains, L039).

**Which kind meets which collider** (`ChainKinds.Mask`): capes torso, hips, legs, ground; skirts hips and legs; hair
head, neck, torso, upper arms; tails hips and legs; wings head, torso, upper arms; ears head; small hanging gear hips and
thighs; banners torso and hips. A chain never collides with the forearms or hands (they would knock cloth through the
body on every swing).

**Fitting them to the outfit:**
- Cloth over armour or boots: `Inflate` (capes 4.5 cm) - bare capsules are thinner than trousers.
- Knee pads, big boots: `ThighR` / `CalfR` for that hero (Gloam 19 / 16 cm).
- A tail or seat under a cape: `HipR` sphere on the pelvis (Augustin 15 cm).
- Toes under a hem: `FootR` capsule foot -> ball.
- **Cape cloth in the legs is gated.** `node unity/Tools~/models/cape_legs.mjs --check` (checks job) plays every clip each
  listed hero plays with the game's solver and fails the build when cape cloth goes further into the thigh / calf colliders than
  the hero's line in `cape_legs_baseline.txt` (written from the shipped settings). The number is necessary, not sufficient:
  recipe W read 0 and failed review, because the wide colliders that kept the cloth out tented the cape (L238).
- **Ground / floor band:** anything that reaches within 30 cm of the floor in any clip collides with the ground. Items
  that lie on the floor when the hero lies down or rests (capes, wings, floor-resting tails) use `FloorBand` so they lie
  flat instead of being squeezed (L043). Judge lying frames with the floor drawn.

## 4. Budgets per quality tier

| Tier (Settings) | Spring simulation | Per hero | Per battle | Measured |
|---|---|---|---|---|
| Ultra / High | full: inertia, swing, collisions, floor | 48 joints (`ChainKinds.MaxJointsPerHero`) | 480 joints (`BattleBudget`); heroes enabled past it run kinematic | ~21-23 us per 48-joint hero, ~0.2 ms per full battle on a CI core (PhysicsTests); a phone core ~4x |
| Medium | full | 48 | 480 | as High |
| Low | kinematic: cloth pushed out of the body and above the ground, no swing, no history, no inertia | - | - | about the dynamic cost or less (PhysicsTests checks) |

Rules: a new chain must fit the hero's 48 joints with the rest of its chains. Order of priority when a hero is near the cap:
cape / wings / tail / long hair first, then skirt ring, then small hanging gear. The perf session owns the device numbers
(`docs/sigilbound/standards/PERF_QA_STANDARD.md`); any change to the budgets goes through it.

## 5. Gear in the game's moments

1. **Run-in, knockback, turns (world inertia, new in gear batch 1).** The chains are simulated in the hero holder's space,
   so the holder's own motion never reached the cloth: a running hero's cape hung like a board (preview: 6-7 cm of swing in
   a run on every caped hero). `SpringRig.Inertia` (0-1) carries that share of the holder's motion since the last frame
   into the simulated tails (`SpringSolver.Carry`, called by `SpringBones` with the holder's world move and turn). The cloth
   then trails the run-in, flicks on a knockback and swings out on a turn. A jump the holder did not travel (over 0.5 m or
   60 degrees in one frame: spawn, teleport, snap) is ignored (`CarryLimit`). Low quality ignores it (kinematic).
2. **Hits.** The hit clip plus the knockback push (0.08 s out, 0.3 s back, `CharacterView.HitRoutine`) now reach the cloth
   through inertia. No extra impulse: a hit-flick bigger than the body's own motion reads as fake.
3. **Deaths.** Everything that reaches the floor lies on it (FloorBand / ground); capes trail a falling body for a few
   frames (owner accepted 2026-11-28, natural lag); nothing stands stiffly out of a lying body; wings fold flat.
4. **Victory pose.** The Interact beat (`CharacterView.Win`) is a normal clip: the gear settles within ~0.5 s and swings
   with the cheer. Gear must not cover the face in the victory frames (check front view).
5. **Hero page turntable.** The hero page spin (`App.UpdateHeroViewer`: drag rotates the hero) now swings capes, hair and
   tails out with the turn through inertia, then they settle. The detail page shows High quality.
6. **Idle wind (planned, not built).** A slow, deterministic breeze (a holder-space force with a gust curve) so capes and
   banners breathe in long idles. Needs a runtime field and a parity fixture; proposed for gear batch 3 with the owner's OK.

## 6. Cost and quality checks that must stay green

`Tests~/SpringTests.cs` and `PhysicsTests.cs`: preview/game solver parity, determinism, collider clearance, Low = kinematic,
per-hero and battle budgets, no allocations per step, world inertia (off at 0, trails a run, ignores teleports and snapped
turns, deterministic, on by default for capes, hair and tails), every chained hero has settings and well-formed chains.

## 7. How a gear change is proven (the review flow)

1. **Build:** classify (`physics_classify.py`), look at the part, free it if fused (section 1), enable the kind in
   `Tools~/models/physics/overrides.json`, `physics_rig.py SRC DST HERO` into a scratch folder, settings in `SpringRigs.cs`.
2. **Animated mockups:** `node unity/Tools~/models/gear_sim.mjs HERO --glb DST --carry --views back,battle_l,front,side_l`
   (and once without `--glb` for BEFORE). It runs the game's solver line for line on the GLB's chains, with the same
   settings and radii, and writes 30 fps GIFs of idle, run, strike, hit, death and victory from each camera, contact
   sheets and per-clip numbers (swing = is it moving; inside = joint inside a collider; low = lowest node). Before/after
   side-by-side GIFs and sheets go in the shared notes folder, not the repo.
3. **Independent reviewer** (fresh `character-td` subagent, `HERO_PIPELINE.md` P3): judges only the frames; PASS / FAIL with
   frame references. FAIL -> fix -> a NEW reviewer. Tears and see-through go to the solids agent.
4. **Real build** (P5): the lead or Release Captain dispatches with `clip_heroes=<ids>`; the cape tour (`ShotsMode.CapeTour`,
   SBCAPE lines) and clip tour must show the same motion (L004).
   Spring diagnosis (gear heroes, frames roll-2, roll-3, death-2, death-2-top, defeat-end-front/back): each of these frames
   also gets one `SBSPRING` line per chain (bend = largest joint angle from its rest bend, off = largest bone angle from the
   clip's own pose, stretch, joints pushed by the body / floor / held at the swing limit, steps and dt, gravity factor) and a
   `-nospring` twin shot of the same instant with the chains frozen at the clip's pose (`SpringBones.Frozen`). A fault that
   leaves in the twin is the springs (limits, stiffness, substeps, settling on death); one that stays is weights or mesh.
   Offline checks use the tour's cameras (side -90/33, tour_f -55/33, tour_b 125/33, glTF x mirrored) and hide what is under the
   floor (L245, L246): rendered from other views or without a solid floor, Vorgrim's faults looked "game only" for four builds.
   Count stretch against the rest pose as well as the idle (a strip already long standing never shows against the idle), and
   check seam gaps (corners sharing a rest position that part) before shipping any per-piece weight rule (L247).
   Run `tear_check.mjs --prepared` on a reweighted GLB before pushing (the real build's gate, rest-relative). A reviewer's brief
   lists every sheet to open (all gear-<hero>-* and clip-<hero>-front/back-* files, Roll included via ClipTour.ShotOnly) and asks
   which it did not open (L248).
5. **Owner** gets the PASS sheet via the lead for GO / NO-GO; only then the lead merges.

## 8. Batches

| Batch | Heroes | Change | Status |
|---|---|---|---|
| gear-1 | kaelith | ragged wings on 2 soft-wing chains, ribs riding them (physics_rig wing `ribs`) | reviewer PASS 2026-12-05; owner pending |
| gear-1 | talvo | rig tail_01..06 -> Tail chain sb_30, FloorBand (tail lies flat) | reviewer PASS 2026-12-05; owner pending |
| gear-1 | vorgrim | rig tail_01..06 -> Tail chain sb_30 | REVERT after two reviewer FAILs: his tail curls up off the floor; with FloorBand it flipped curled/flat in idle, with the plain ground the curl stood up out of his lying body in Death01. Next: a FloorBand with hysteresis (or a lying rest) in the solver, then retry |
| gear-1 | every chained hero (26) | world inertia (section 5.1), kind defaults + per-hero entries | reviewer PASS on wick and ysabeau 2026-12-05; owner pending |
| gear-2 (branch claude/gear-physics-2, stacked on gear-1) | vorgrim | tail on a Tail chain with the new lying mode (`SpringRig.LieHeight`): plain ground while he stands, the floor rule for the whole chain once he lies | reviewer PASS 2026-12-05; real build and owner pending |
| gear-2 | perpetua | fused cat tail picked by box and ordered along its surface (physics_rig `mode: tube`), Tail chain with LieHeight | reviewer PASS 2026-12-05; real build and owner pending |
| gear-2 | saoirse | back banner on a Banner chain | not shipped: barely visible at battle size and the box took pole pieces; needs the cloth split from the pole |
| gear-1+2 combined | kaelith | real build 47501235035: reviewer FAIL on her lying frames (a wing piece upright over her body in Death01 and Defeat_Slump; no tear at the wing roots). Fix: `LieHeight` 50 cm on her wings, so both whole wings lie on the floor once she is down | fixed offline; needs the combined build (branch claude/gear-physics-2) and a new reviewer on its frames |
| gear-A (branch claude/gear-physics-A: what passed the real build) | talvo, vorgrim, world inertia for every chained hero | real build 47519730666, reviewer (Opus) PASS: Talvo, Vorgrim (note: the lying curl rises about a body-thickness at the hip), Wick (cape trails in the run). Ysabeau's run frames pass; her lying fan wing standing up is on main already and is not changed by this batch | owner GO / NO-GO |
| held | kaelith, perpetua | Kaelith: lying wings vanished under the floor in the game (offline they lie on top; needs an editor check, L237). Perpetua: body sinks when lying, so the tail on the floor could not be judged | back to gear-2 |
| gear-B (branch claude/gear-capes, stacked on gear-A) | the 18 capes on the kind defaults | NOT SHIPPED, capes stay on the shipped settings. Try 1 (Gravity 2, 12 cm calves, the Ulfgar/Lucan values): hangs in the idle, but real build 47547009207 put Ottavia's thigh through her cape and every cape 3-8 cm inside the legs in Hit_Kneel / Defeat_Slump. Try 2, recipe W (Gravity 1, MaxAngle 16, ThighR 0.22, CalfR 0.24, FootR 0.15): 0 cloth in the legs, but an independent reviewer failed all 18: the wide colliders push the cape into a tent when the hero kneels, lies or stands with the legs together | open: a hanging cape needs more than 3 bones x 6 chains and capsule legs (denser chains, or gravity only while standing upright). What stays: the cape-in-legs gate |
| gear-B | kaelith | wings on soft-wing chains, holding their shipped pose when she lies (real build 47563134242 on the old body) | moved to the hero regeneration session: it rebuilds her body and carries the wing chains; the owner sheet comes from that build |
| gear-C (branch claude/gear-capes-upright, stacked on #195) | aldric bastian dorian tallow leofric nocturne pyrrhus stormbearer wick | stiff capes, try 3: upright-only gravity (`SpringRig.GravityFrom` 0.98 m / `GravityFull` 1.08 m of chain-root height: Gravity 1 while standing or running, none in kneels, lunges, slumps, lying), shipped colliders. cape_legs: cloth in the legs and tent no worse than shipped in any clip for these nine; idle hangs ~20 cm closer. The eight long white kit capes (aurelia clemence hilde ilsabet imogen kaija ottavia sprig) got more cloth in the legs in standing clips and stay on shipped | offline reviewer PASS all 9 (every clip type, gravity fade in/out checked, 2026-12-05); real build and owner pending |
| open (in shipped and gear-C alike) | caped heroes | (1) slumped body (Defeat_Slump end): the cape stands up off the back as a flap. Gravity back on below a lying height (tried, 2026-12-05) drapes Wick's cape flat over his back but rests cloth into his calves (cape_legs 74 -> 261) and does nothing for Aldric (12-degree swing limit holds the flap). (2) Sword_Attack lunge: the cape stands out sideways as a shelf - the spin's lag held by the swing limit; no setting changed it | needs chains with more bones (4-5 per chain, physics_rig rebuild of each cape) or a lying rest for capes; new work |

## 9. Model notes for capes the physics cannot fix

The cape-in-legs gate (`cape_legs.mjs`, skin measure) showed that some long capes sit inside the legs in the
shipped build. Spring settings alone cannot fix this: padding the legs enough to keep the cloth out turns the
cape into a bell, and turns it into a dome when the hero slumps. The real fix is in the model. Lead decision, 2026-12-05:

| Hero | Where the leg shows | Status | Fix for the next model pass |
|---|---|---|---|
| Ottavia | Spear_Thrust, Ult_DashStrike (thigh through the back of the cape) | model fix needed. The middle setting (7x4 chains, 1.5 cm leg padding) FAILED review 2026-12-05: the leg still shows in thrust and dash frame 5, and it adds a raised hem shelf in Defeat_Slump. Stays on the shipped settings | split or slit the cape at the back of each leg (her remodel) |
| Clemence | Ult dash (leg through the cape) | must-fix (model) | shorter cape, or split at the leg in her dash |
| Aurelia | close-up only, a few frames | accepted for now | note for her next pass: shorter or split cape at the leg |
| Leofric | close-up only, a few frames | accepted for now | note for his next pass: shorter or split cape at the leg |

A split cape means two or more cloth panels, each on its own chains, with the gap behind the legs, so each leg
can move forward without pushing through cloth. Rig each panel with `physics_rig.py` after the split (rule zero).

Clip tour (L292): with `-sbClipHeroes` each clip is played through from a settled idle with the battle's own fade and speed and shot in flight, plus one `Snap` case (a big hit cuts the strike, then death); the tear line keeps its frozen frames. Verify spring fixes offline with `gear_sim.playTour` (same stepping: 20 fps, 3 steps a frame), and render the same frames with springs off to tell physics from animation.
