# Cape system: why capes did not act like capes, and the system fixes (2026-12-13)

Branch `claude/cape-system` (on `claude/gear-solver`). Owner asked for the root cause of the cape faults seen in real builds,
across all heroes. Lessons: L307, L308, L309. Proof sheets and numbers: side-session notes `cape-system/`.

## 1. What a cape needs, and what the solver did

| A real cape | The solver before (Core/SpringSolver.cs, UniVRM-style) | Fault it gives |
|---|---|---|
| Hangs by gravity; shape comes from what it lies on | Each joint is pulled to its **bind-pose direction relative to the spine**, and the swing limit (MaxAngle 12-24) is measured around that same direction | **Sails, boards, fins**: when the back pitches (roll dive, face-down slump) the "rest" points up or out, and the limit holds the cloth there |
| One sheet: neighbouring strands cannot part or swap sides | Every chain is simulated alone; nothing ties sb_20 to sb_21 | **Strips, needles, walls, fins**: one strand falls between the legs, two are pushed apart round a leg, the skin between them stretches |
| The whole cloth meets the legs | Only each bone's **tip point** is tested against the capsules; bones are 25-30 cm (3 per floor-length cape) | **Cloth through the legs** between two joints that both test clear |
| Same motion at any frame rate | A frame runs up to 4 fixed steps, **all on the frame's one pose**: the body teleports a whole frame at the first step | **Different cloth at 12, 20 and 60 fps**; CI shoots at ~12 fps, phones run 30-60 |

Every per-hero patch so far (MaxAngle, Drag, upright-only gravity, LieGravity, wide colliders) worked around one of these four.
Upright-only gravity, for example, switched gravity off in kneels because hanging capes draped into the legs - which is the
point-collision and free-strand problem - and that is what then stood capes up as sails in the roll.

## 2. Evidence (offline, the game's own solver maths; `cape_measure.mjs`)

Measured every frame of the build's gear order (run, strike, roll) and the clip tour, per clip:
`stand` = share of cloth joints pointing up with nothing under them (sail/fin); `seg` = deepest bone inside a body collider (cm);
`gap` = widest opening between neighbouring strands over their rest spacing (cm); `cross` = strand pairs that swapped sides.

Before (old solver and stepping, shipped settings) -> after (cape system), worst frame per clip:

| hero | clip | stand | seg cm | gap cm | cross |
|---|---|---|---|---|---|
| vorgrim | gear Roll | 1.00 -> 0.00 | 0.9 -> 0.1 | 15.1 -> 7.4 | 0 -> 0 |
| vorgrim | Death01 | 0 -> 0 | 0 -> 0 | 28.8 -> 13.8 | 0 -> 0 |
| vorgrim | Defeat_Slump | 0 -> 0 | 3.4 -> 1.4 | 21.1 -> 14.7 | 0 -> 0 |
| leofric | gear Roll | 0.67 -> 0.00 | 5.5 -> 4.9 | 7.8 -> 12.2 | 1 -> 1 |
| leofric | Spear_Thrust | 0 -> 0 | 2.0 -> 1.7 | 15.7 -> 3.9 | 0 -> 0 |
| leofric | Defeat_Slump | 0.56 -> 0.00 | 0.7 -> 1.0 | 14.1 -> 4.6 | 8 -> 0 |
| clemence | gear Roll | 0.53 -> 0.00 | 9.6 -> 4.2 | 37.5 -> 26.4 | 1 -> 4 |
| clemence | Sword_Attack | 0 -> 0 | 4.9 -> 1.5 | 5.3 -> 5.1 | 0 -> 0 |
| clemence | Death01 | 0 -> 0 | 9.3 -> 1.7 | 32.8 -> 13.4 | 6 -> 1 |
| clemence | Defeat_Slump | 0 -> 0 | 4.6 -> 5.7 | 13.5 -> 10.2 | 4 -> 0 |
| stormbearer | gear Roll | 0.67 -> 0.00 | 7.0 -> 6.7 | 6.8 -> 13.2 | 0 -> 0 |
| stormbearer | Defeat_Slump | 0.67 -> 0.00 | 0.6 -> 1.2 | 14.3 -> 6.5 | 7 -> 0 |
| talvo (tail) | Sword_Attack | - | 8.4 -> 0.4 | - | - |
| talvo (tail) | Jog | - | 5.3 -> 0 | - | - |

(Clemence rows at her final Sheet 0.5. Full table: notes `cape-system/table.md`.) In the roll, 53-100% of every caped hero's
cloth joints stood up unsupported and 67-100% sat on the swing limit: the limit, not gravity or the body, decided the shape.

Frame rate: the same animation simulated as the game does at 20 and 12 fps put cape tips 5-13 cm (rms) and up to 73 cm away
from 60 fps. With frame blending Talvo's tail at 20 fps is 2.5 cm rms from 60 fps (was 11.1; max 84 -> 15 cm).

## 3. The fixes (system, not per hero)

1. **Frame blending** (`SpringSolver.Interpolate`, on for everyone): step k of n in a frame sees anchors and colliders blended
   (k+1)/n from the last stepped frame. One step a frame (60 fps) is bit-identical to before. This changes every chained hero at
   low frame rates toward what a 60 fps phone already showed.
2. **Hang** (`SpringRig.Hang`, opt-in): a joint whose rest direction is less than 15 degrees below level is turned down toward
   that cone, keeping its heading; the swing limit follows. Standing and running poses are untouched (bit for bit). 30 and 50
   degrees parted the strands (gap 18-50 cm); straight-down hanging lost the cape's width.
3. **Sheet** (`SpringRig.Sheet`, opt-in): neighbouring strands of one sheet (same anchor, roots within 25 cm) may open to 1.15x
   their rest spacing and must keep 0.3x of it across (no swapping); position-based, then bones re-aimed and re-collided.
   Full strength pulled Clemence's floor-length cape 13 cm into her body face down: she uses 0.5.
4. **Segments** (`SpringRig.Segments`, opt-in): the whole bone is collided with the capsules (closest points, rotated about its
   head); contact in its first quarter falls back to the tip test.
4b. **Under** (`SpringRig.Under`, opt-in): while the cape roots face the floor under a low body (the hero on his back), every joint
   takes the floor rule at once, so the whole cape lies on the floor under the legs. Before, the rule went joint by joint and strands
   caught on a thigh stood up as fins between the legs (real build 49176798256; Leofric, Clemence, Kaija, Ottavia). It decides the end
   state from the pose, not from the path the cloth fell by, which is where the game and the preview differ (L311).
5. **Chain length standard** (`physics_rig.py chain_bones`): new cape rigs get ceil(length / 0.2 m) bones per chain (min 3,
   within 36 joints), instead of a fixed 3. Shipped GLBs are not rebuilt.
6. **Preview = game**: `gear_sim.mjs` mirrors all of the above and now calls the solver once per frame with the frame time, as
   `SpringBones.LateUpdate` does (it used to run one update per step, so it never hit the game's 4-step cap: at 12 fps it ran 5
   steps where the game runs 4). `SpringTests 6k` replays Clemence's and Vorgrim's capes at 20 fps from `spring_cape.json` and the
   game solver must match the preview (worst gap 6e-6).

Proof heroes (`SpringRigs.cs`): Clemence, Leofric, Stormbearer, Vorgrim capes (Hang 1, Sheet 1 / Clemence 0.5, Segments 1, Under 1);
Talvo's tail (Segments); Kaija and Ottavia capes and Ysabeau's fan wings (Under only). Other heroes stay on their settings until a real build confirms (6k lists who has them).

## 4. Fresh reviewer (offline, tour cameras, every clip front and back)

Capes BETTER on Leofric, Clemence, Stormbearer; Vorgrim MIXED-better: the roll sail is gone on all four, Leofric's and
Stormbearer's slump flap is gone. Still present after: Vorgrim's cape lies on the floor as a flat square slab mid-roll (and a thin
hooked strip); Leofric and Stormbearer show a flat sheet out to the side in GearRoll 2-3 (there before too); Clemence humps over
her back face down (unchanged). Talvo's tail looked worse (stands up as a hook mid-roll, crosses his lap after it): that look is
frame blending, i.e. what 60 fps already showed - the old frames were a 12 fps artefact (L308). It is a tail tuning fault for
gear-physics, not new motion. Talvo's coat (gear-talvo-coat GLB): same to slightly better.

## 5. Cloth-panel cutting standard (for hero-solids and the art pipeline)

- A cape or skirt is its **own mesh** (or cleanly separable), never fused into the body or the tail root (L304, L305).
- **One panel must not span both legs** below the knee in a lunge: floor-length capes behind both legs need a slit or two panels
  (L255); a skirt is a ring of panels.
- **Strands every 6-9 cm** across the panel (5-7 for a cape), **bones no longer than 20 cm** (chain_bones), the last joint at the hem.
- **Joints on the cloth they drive** (L305), rest shape hanging, not flared out behind the legs.
- No vertex of the cloth weighted to legs, tail or hands; blend only near the anchor band.

## 6. Open

- Real-build proof (L004): needs one dispatch of `claude/cape-system` with clip_heroes = clemence, leofric, stormbearer, vorgrim,
  talvo; compare gear-<hero>-roll and the clip tour slump/death frames before/after. CI shoots at ~12 fps: judge with that in mind.
- `SpringTests 6j` now measures each tail from its own root (owner, L310); Vorgrim passes (root 63 cm, nothing above it).
- Rolling the opt-ins out to the other 20+ chained heroes, after the real-build verdict.
- `MaxSteps` 4 still drops time below 15 fps (CI emulator ~12 fps runs 80% speed): left as is (cost), noted.
