# Physics standard: body colliders and spring chains for every hero

Owner, 2026-11-28: "Add colliders as a base standard for all models moving forward and game physics to everything;
start remediation of the existing models." This page is the standard. Lessons: L018 (where spring cloth fails),
L039 (this standard and its tuning), L040 (classifier limits on fused image-to-3D meshes).

## 1. What every hero has

**The library's body collider set** (feat/skeleton-library: `Core/Rig/RigPhysics.BodySet`, `Client/BodyPhysics.cs` -
one standard, bone-name based). Library rigs get it from their profile; every legacy hero gets it at load too
(`HeroModels.BuildHd`: `BodyPhysics.Init(holder, RigProfiles.Legacy(id))` - a plain biped profile, no chains).
Shapes: head (sphere on `Head`), neck, chest (`spine_03`->`neck_01`), spine (`spine_01`->`spine_03`), hips
(`pelvis`->`spine_01`), upper/lower arms, thighs, calves - capsules on the bones (triggers on a kinematic body, so
hits and effects can query them too).

**Sizes from each hero's own girth (extension, this branch).** The library sizes a collider as fraction x bone length
x profile girth. `blenderforge/physics_classify.py --all` measures every shipped hero (30th percentile of the
distance from the bone of the vertices that bone dominates, middle of the segment, so a robe or pauldron sits outside
it; hips 15th, since gowns are pelvis-weighted), clamped to 0.5-1.8x the library size, into the generated
`Core/Rig/BodyColliderData.cs`; `RigPhysics.Radius(heroId, spec, len, girth)` returns the measured radius when the hero
has a line, else the library's own size (so nothing changes for a rig without data). Creature rigs (Vessa) are skipped.

**Extensions to the library API (compatible; say so when merging):** `RigPhysics.Radius`, `RigPhysics.RefLength`,
`RigPhysics.Group` + `BodyGroup` (collider groups), `RigProfiles.Legacy(id)`, `Core/Rig/RigChains.cs` (`ChainKinds`),
`SpringRig.MaxAngle` / `Mask` / `ThighR`... overrides, `BodyColliderData`. `RigLibraryTests`' legacy-block marker now
ends at the `BodyPhysics` line.

## 2. Spring chains (what swings)

Library rigs list chains by bone name (`ChainSpec`, simulated by `BodyPhysics`). Legacy heroes carry them in the GLB:
nodes `sb_<k>_<i>` (last node = the tip), added in place to the shipped file (run **last**, after `compress-hd.mjs`,
which prunes empty leaf nodes), simulated by `Client/SpringBones.cs` against the same `BodyPhysics` bodies.
The chain number gives the library's `ChainKind` (`ChainKinds.Of`, `Core/Rig/RigChains.cs`):

| k | Kind | Collides with | Defaults (stiffness, drag, gravity, joint r, swing limit) |
|---|---|---|---|
| 0-19 | Skirt (robe panel, coat tail) | hips, thighs, calves, ground | 1.5, 0.45, 0, 3 cm, - |
| 20-29 | Cape | torso, hips, thighs, calves +4.5 cm, ground with FloorBand 5 cm (lies flat on the floor, L043) | 2.2, 0.55, 0, 2.5 cm, 12 deg |
| 30-34 | Tail | hips, thighs, calves, ground | 2.0, 0.35, 0, 4 cm, - |
| 35-39 | SoftWings | torso, arms, head | 3.0, 0.5, 0, 3 cm, - |
| 40-49 | Hair | head, neck, torso, upper arms, ground | 2.5, 0.5, 0.1, 2 cm, 35 deg |
| 50-54 | Ears | head | 4.0, 0.6, 0, 1.5 cm, 25 deg |
| 55-59 / 60-63 / 64-66 | Sash / Pouch / Chain | hips, thighs, ground | 1.5, 0.5, 0.2, 2 cm, 40 deg |
| 67-69 | Banner | torso, hips | same |

Hanging accessories (a pendant on `hip_l/r`, `accessory_attach.py ...:hang`) use the Chain kind (64-66): only the
chain joints collide, so a heavy pendant needs the holder's `SpringRigs["<id>:chain"]` JointRadius raised to its own
radius (Hell's Puzzle: ~0.07 m, docs/sigilbound/art/HELLS_PUZZLE.md 4).
Per-hero settings override the defaults in `Core/Kit/SpringRigs.cs` (`["id:kind"]`, then `["id"]`). Each kind runs
its own solver (`Core/SpringSolver.cs`, after UniVRM's VRMSpringBone, MIT, credited in `Models/CREDITS.md`).
The swing limit (`SpringRig.MaxAngle`, per joint from its animated rest direction) stops a clip whose root teleports
(a dash ult) from whipping a cape round the body.

**Lying on the floor (`SpringRig.FloorBand`, capes, L043).** A cape's animated rest flares out behind the back, so when a
hero lies on its back (Death01) it points about 0.5 m into the floor: with no ground the whole cape sat under the arena
floor in every lying frame (run 221), and a plain ground collider made it curl up off the floor or get squeezed (L039).
Now a cape joint whose head is within FloorBand of the floor and whose rest direction points into it (or whose parent
already lies flat) aims along the floor at joint-radius height, with the heading the animation alone gives it (not the
simulated parents', which swung and tore the sheet), and meets only the floor, not the limbs lying on it. Result: the
cape lies on the floor under and around the body; every other clip of the six caped heroes is unchanged to 0.0 cm
(77 clips, every frame), a hero lying face down keeps the cape on its back. The previews must draw the floor to judge
this: the old sweeps had none, so a cape under the floor still showed (scratchpad `capes_death/tools/floorview.py`).

**Rigid, never physics:** weapons, shields, staffs, crowns, helmets, hats, halos (`RigidSpec` in the library). The
classifier lists them as RIGID; `blenderforge/prop_rigid.py` binds props 100% to their bone. Head-gear seating is
fix/ctd-headgear's job.

## 3. Build-time pipeline (every new hero, part of rigging)

1. Rig the hero as usual (`i3d_rig.py` / `ubc.py` + `compress-hd.mjs`).
2. `python3 unity/Tools~/blenderforge/physics_classify.py heroes_hd/SB_Hero_<id>_HD.glb` - prints the measured radii
   and the classified parts (kind, vertex count, bounds, a no-physics severity = depth of the part inside the body
   over key battle frames). Then regenerate the data for everyone:
   `python3 physics_classify.py --all ../models/heroes_hd OUT.json --colliders-cs ../../Assets/Sigilbound/Core/Physics/BodyColliderData.cs`
   on GLBs WITHOUT chains: on a chained GLB the cape vertices leave the pelvis sample and the hips shrink by 2-8 cm (L039).
3. Decide which kinds swing: add `"<id>": {"chains": ["cape"]}` to `unity/Tools~/models/physics/overrides.json`
   (per kind optional `K` chains across, `J` bones, `anchor`, `top`; capes default to 5-7 chains x 3 bones).
4. `python3 physics_rig.py SRC.glb DST.glb <id>` into a scratch folder (never straight over the shipped file).
5. Frame sweep before/after (character-td rules, every 2nd frame of every clip, battle camera both sides, menu,
   face) with the preview mirror of this runtime (scratchpad `physics/tools/physim.py` + `sweep.py --spring`).
   Verdict SHIP / SHIP WITH NOTE / REVERT; any frame worse = REVERT. Only then copy DST over the shipped GLB.
6. Gates (prepare-models, Tests~ "All checks passed", CompileCheck, APK) and a real build (L004).

Classifier limits (L040): kit heroes (separate cloth islands) classify cleanly; fused image-to-3D meshes give noisy
parts (armour as skirt, robes as tails) - treat their proposals as hints and check the colour view
(scratchpad `physics/tools/partview.py`). Skirts and gowns on chains still follow L018.

## 4. Budget and quality

- At most `ChainKinds.MaxJointsPerHero` = 48 spring joints per hero (physics_rig refuses more; tests check every
  shipped hero), `ChainKinds.BattleBudget` = 480 simulated joints per battle: heroes enabled after the budget is
  full run kinematic. Measured (PhysicsTests): a 48-joint hero with 17 colliders ~21-23 us per frame on a CI-class
  machine (optimised .NET 8), a full battle at budget ~0.2 ms; the solver allocates nothing per step.
- Cost budgets are machine-relative (L041): PhysicsTests times the solver against a fixed scalar reference workload
  in the same process (JIT warm-up, 9 interleaved batches, median) and checks reference units. `RefUs` = 12.5 us is
  the reference's cost on the reference machine (CI class, ubuntu-latest 4 vCPU), so the budgets keep their meaning:
  12 units = 150 us per hero, 120 units = 1.5 ms per battle (measured: ~1.6-1.8 units per hero). The numbers did not
  change. Zero allocations per step is asserted exactly, and the test fails if the core is built unoptimised:
  Tests~ sets `Optimize=true` because CI runs `dotnet run` in Debug, where the solver's struct math is ~9x slower
  (CI run 46143425817: 229.7 us per hero, 2.30 ms per battle) - a cost no player build has.
- Low quality: kinematic (no swing, no history, cloth still pushed out of the body and above the ground).
- Batch 1 capes: 15-20 joints per hero.

## 5. Tests (`unity/Tests~/PhysicsTests.cs`, `SpringTests.cs`)

Body set built for every shipped humanoid hero (no missing bones, radii inside the bands of their bone lengths,
measured data line), chains well formed and in budget, every chain joint at rest outside its kind's colliders,
determinism, ground, cost budget, Low-quality behaviour, and the preview/game solver parity fixture.

**Real frames (smoke tour, `ShotsMode.CapeTour`, every commit):** kaija, wick, nocturne, aurelia (batch 1) and clemence,
ottavia (batch 2, the two notes) alone on the arena, close up from the battle camera's 33 degrees, side on, playing live
at High quality after a 1 s warm-up: idle, run x3 and one from behind, attack x3 (kaija Ult_Uppercut, clemence
Ult_DashStrike round her f18 note plus a back frame there, ottavia Spear_Thrust round her f26 note, the others their first
strike), hit, Death01 x3 and the lying pose again from 70 degrees up (`death-2-top`: from 33 degrees a cape flat under
the body and a missing cape look alike, L043). Frame time is capped at the solver's catch-up (L042). JPEGs
`NNN-cape-<hero>-<state>.jpg` (79), one `SBCAPE <hero> <state> joints=<n> active=<bool> steps=<n> clip=.. t=..
low=<lowest simulated cape node above the floor, m> bounds=<renderer y range> drawn=<bool> offscreenUpdate=<bool>` line
each; the smoke check fails on active=false or low < -0.05. `-sbShotsNoCapes` skips it.

## 6. Remediation log

Worst-first by the classifier's severity; skipped: Neve (other TD), Lazlo and Holt (being remodelled), the skeleton
pilot heroes (Titan, Ysolde, Augustin, Corran, Nyssa). Proof per hero: scratchpad `physics/<hero>/` (before/after
sweeps, review sheets, `before_after.jpg`, `motion.gif`), summary `physics/summary.json`.

| Batch | Heroes | Result |
|---|---|---|
| 1 | kit capes, worst cape severity first: wick, nocturne, imogen, sprig, aurelia, tallow, dunstan, kaija, hilde, bastian | 10 SHIP: owner approved for the in-game check (2026-11-28) and chose to keep the natural Death01 cape lag (no pinning); real build pending the CI queue. Legs no longer split the capes in the run, idles, kneels and lying poses (cape depth inside the body over every swept frame down 70-100% per hero). Accepted: in Death01 the cape trails below the falling body for a few frames; kaija needs 5 chains x 4 bones. 15-20 spring joints per hero. |

| 2 | next kit capes + kit "long hair": clemence, ottavia, ilsabet, aldric, dorian, lucan, pell, corvan, aelira, ignis, kaelith, drift, kaito, sable | 6 SHIP (ilsabet, aldric, dorian, lucan; clemence and ottavia with notes), 8 REVERT. Shipped: free back capes, same defaults as batch 1 (ottavia 5 x 4 bones). Reverted: gown backs and joined panels (aelira, corvan, pell; L018), a short shoulder cape (ignis), and all four "hair" heroes - none has long hair on a separate piece: hood (kaelith), veil (sable), scarf ends and headband tails (drift, kaito). Reasons per hero in overrides.json. |
| merge of main | all 16 capes rebuilt on main's head gear (fix/ctd-headgear-2) | GLBs conflicted, so the merge took main's GLBs (new head gear) and ran `physics_rig.py` with overrides.json again: every build succeeded with the same chain counts (bastian's GLB was unchanged on main, so it keeps the branch file, which a rebuild reproduces exactly). Chains match the shipped build to 0.0 cm on bastian, ilsabet, imogen, kaija and sprig; on the others main's rebuild moved a few cape and pelvis vertices, so chain roots moved by up to 4 cm (ottavia). Run within 2.3 cm (ottavia 4.7), Death01 up to 18 cm (hilde), still lying flat on the floor (lowest simulated node in the preview mirror, every 2nd frame: within -5 cm except hilde -15 cm (was -16), ilsabet -10 and kaija -9 (unchanged)). Note: aldric Ult_Whirlwind has a thigh through the cape in 2 swept frames that the old build did not have. Every-frame check on the branch (mirror solver, 30 fps): the thigh plate pokes through a hand-sized patch at the cape's lower middle in f17-18 and f33-34 only (deepest 3.8 cm, 32 vertices), once per spin, clear in every other frame (scratchpad `aldric/`). Scratchpad `capes_rebase/` (chaindiff, chainqual, cmp/, sweep). |

| new hero | gloam (Gloam Barrowgate, fused TRELLIS body) | tabard front and back panels on cape-kind chains (4 x 3 bones each, FloorBand), key ring on a chain-kind chain (1 x 2), Wisp's wing lobes as soft wings in his RigProfile; 26 GLB spring joints. The panels are chosen by box (overrides.json "boxes": outer layer only, leg weights rebound to the pelvis, seams to the legs cut) because the classifier only gives hints on a fused mesh (L040, L047); "gloam:cape" widens the thigh/calf capsules to his knee pads and boots and lifts the swing limit to 35 degrees. New runtime: RigProfile.GroundClamp (his back and plates no longer sink through the floor when he lies down, L046). Verdict SHIP WITH NOTE (frames in scratchpad brute/3d/). |

Tuning history (batch 1, so the next batch starts from the right defaults - L039): the skirt pilot's settings made
capes sag into the legs when a hero lay face down (gravity), get squeezed by the floor under a lying hero (ground
collider) and whip round the body in a dash (no swing limit); bare capsules were thinner than trousers and boots
(inflate 4.5 cm); 3 bones let a knee through the hem in a wide stance on one hero (4 bones there); 4 bones everywhere
folded the hem in Hit_Kneel (so 3 stays the default).
