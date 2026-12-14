# Cape standard (gear system, 2026-12-13): DRAFT, waiting on the owner's GO

Every hero cape, cloak, long coat tail and fan-wing panel follows this. Why each rule exists: `docs/sigilbound/art/CAPE_SYSTEM.md`
and lessons L307-L311. Owner mockup: the "Cape physics mockup" artifact (Leofric, Clemence, Ysabeau; shipped vs standard).
Status: owner review 1 (2026-12-13) asked for the cape to hang from the shoulders (section 3, now in the mockup). Physics proven offline; real-build proof pending (builds 49185849750, 49188156996). Nothing rolls out before the owner's GO.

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

## 3. Anchoring, rest shape and weights (owner 2026-12-13: "The top of the cape looks like its stuck to the back of the model instead of flowing")

**Pinned only at the shoulders.** A cape is held only along the shoulder and collar line. Everything below hangs from it.

| Rule | Standard |
|---|---|
| Pin | Only the collar and yoke row (above the chain roots) is rigid, on clavicles / spine_03 (half on neck_01 at the very collar). |
| Free rows | From the first row under the collar down to the hem: chain bones only. No weight on spine, pelvis, thighs or neck. |
| Rest shape | A straight fall from the shoulder line's furthest-back point, tilted out 14-22 degrees from vertical, just enough to clear everything below. It never follows the body's contour. |
| Stand-off | The inner face sits at least 3 cm off the shoulder blades and at least 5 cm off the small of the back and the seat, in the bind pose. In idle and run there is air between the cape and the small of the back. |
| Cross-section | Smooth: the side edges wrap forward (0.10-0.16 m at the edge, as the kit cape) and soft vertical folds deepen to the hem (about 1.2 cm). No lobes over the seat or the shoulder blades. |
| Shading | Normals come from the final drape shape, never from the shrink-wrapped one (old normals keep drawing the lobes). |
| Thickness | The sheet moves as one smooth field (no sharp per-vertex moves), so its two faces never cross: crossing faces show as rectangular marks. |
| Chains | Chain joints lie in the cloth they drive, after the drape. |

How it is made:
- **Kit capes** (`ubc.py make_cape`, its own island): `unity/Tools~/blenderforge/cape_drape.py SRC DST` re-hangs a shipped GLB in place. It applies the rest shape, stand-off, cross-section and normals above, moves the chain joints with the cloth and rebuilds their inverse binds, and takes the free rows off the body. Vertex count, UVs and chains stay. Pass `--report` for the numbers.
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

Kit capes take `cape_drape.py` and then the section 4 settings. Re-check each with the side view (air off the small of the back) and the back view (no lobes over the seat).

Batches of 4-6 heroes, Legendaries first. Per batch: SpringRigs opt-ins, 6k list and fixture, `cape_measure` before/after table,
a before/after sheet and one real build. gear-physics runs per-hero tours on request; hero-solids re-cuts any cape that breaks
section 3 before it can pass.

## 8. Which heroes need what (2026-12-13 scan of every GLB with a cape chain)

- **Re-hang in place with `cape_drape.py`** (kit capes, own island, 20): aldric, aurelia, bastian, clemence, dorian, dunstan, hilde,
  ilsabet, imogen, kaija, leofric, lucan, nocturne, ottavia, pyrrhus, sprig, stormbearer, tallow, ulfgar, wick.
  Vorgrim's separate black cape (own island) also takes it; hero-solids is rebuilding him in full, so his cape follows that rebuild.
- **Re-cut as their own layer first (hero-solids):** ashmira and augustin. Their "cape" island is 37-41% of the whole mesh, so it is fused with the body.
- **Not a cape:** gloam's sb_2x chains hang from the pelvis on the body island. Classify him again (a flap or skirt), not under this standard.
- **Still to scan:** image-to-3D heroes whose portrait shows a cape but whose GLB has no cape chain. Run `physics_classify.py` over the 40
  image-to-3D heroes (placeholder_audit section 3) during the rollout. Each one found joins the re-cut list.
