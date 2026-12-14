# Cape standard (gear system, 2026-12-13): DRAFT, waiting on the owner's GO

Every hero cape, cloak, long coat tail and fan-wing panel follows this. Why each rule exists: `docs/sigilbound/art/CAPE_SYSTEM.md`
and lessons L307-L311. Owner mockup: the "Cape physics mockup" artifact (Leofric, Clemence, Ysabeau; shipped vs standard).
Status: proven offline; real-build proof pending (builds 49185849750, 49188156996). Nothing rolls out before the owner's GO.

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

## 3. Anchoring and weights

- Roots on the upper back / shoulder band (spine_03 or clavicles), one anchor bone per sheet.
- Cloth vertices weighted only to the cape chain and its anchor; **no** weight on legs, tail or hands. Blend only in the anchor band.
- The cape is its own mesh or cleanly separable; never fused into the body or tail root (L304).
- A floor-length cape that hangs behind both legs gets a **slit or two panels**; one panel never spans both legs below the knee (L255).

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

Per-hero values may change only Drag (0.45-0.65), Inertia (0.6-0.9), Sheet (0.5-1) and the collider sizes, and each change needs
a measured reason in a comment. MaxAngle stays at the kind default.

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

## 7. Rollout (after GO)

Batches of 4-6 heroes, Legendaries first. Per batch: SpringRigs opt-ins, 6k list and fixture, `cape_measure` before/after table,
a before/after sheet and one real build. gear-physics runs per-hero tours on request; hero-solids re-cuts any cape that breaks
section 3 before it can pass.
