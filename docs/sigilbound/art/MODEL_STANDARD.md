# Hero model standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01: every hero model is built and checked to this standard, and existing heroes are brought up to it
from the rarest to the most common (Legendary, Epic, Rare, Common), except heroes that an open PR is already changing
(those follow once that PR lands). It applies to both build routes: kit heroes (`blenderforge/ubc.py`) and image-to-3D
heroes (art pipeline: concept, TRELLIS, `i3d_prep`, `i3d_rig`).

"Solid" here means what a AAA studio means by it: **every piece is clean, closed and properly attached to the skeleton**.
It does not mean one fused mesh. Studios keep wings, capes, weapons and hair as their own pieces, give each its own bones,
and hide every join so no gap shows from any angle.

The checks marked **[audit]** are measured by `unity/Tools~/models/model_audit.mjs` for every hero. Everything else is
checked by eye in the clip sweep (rule 8), because a metric can pass while a frame looks wrong (L008).

## 1. Source mesh

- **Image-to-3D output is a blockout, not the final mesh.** (PLAN step 159, `BASE_BODY_PLAN.md`: base-body weights were tried on Benedict and made a hard-surface golem worse; centring the joints helped (L166). Approach paused for an owner rethink.) Before rigging: delete loose specks and filled discs, close
  holes on the visible body, and repaint any texels the generator left blank (backs of wings, the inside of sleeves).
- **Shading:** smooth normals with hard edges only where the form has a real edge. Image-to-3D heroes are welded and
  smoothed at build time (step 133, `weld-hd.mjs`). **[audit: soup share after the weld]**
- **Closed surfaces on every body** (kit and image-to-3D alike, owner 2026-12-01): no visible holes. Open edges are allowed only where a piece tucks inside another; a cape or skirt sheet gets a thickness or a closed hem. **[audit: open-edge share of the main body]**
- **No floating pieces:** a separate piece must touch or overlap the body (gap under 1 cm), or be a held prop or a socketed accessory (rule 3). **[audit: separate pieces and their gap to the body]**
- **Concept rules** (`art-pipeline/SKILL.md`, L009): arms and props clear of the body, hair close to the head, wings
  behind, legs apart, every part solid and attached, no particles, mist or translucent parts. A part the generator would
  have to invent (a hidden side) is redrawn in the concept, not guessed by the mesh.

## 2. Skeleton and skin

- **Landmarks on the body, not its bounding box** (L065, L071). Pelvis rest matches the clip library (`restLike`).
  **[audit: `rig_audit.mjs` flags]**
- **Weights:** at most 4 bones per vertex, smooth falloff, no leg weight above the hips on a gown, no arm weight on the trunk.
- **The face** follows the head (face lock, L033). **[audit: face lock present for image-to-3D heroes]**

## 3. Separate pieces get their own bones and a hidden join

| Piece | How it is built |
|---|---|
| **Held props** (weapons, staffs, hoops, shields) | one rigid piece on its hand bone (`prop_rigid`, `rigid_comps`), turned to the idle grip (`turn`); never blended across fingers. **[audit: props 100% on one hand bone]** |
| **Wings** | their own piece on a back socket, two or three bones per wing parented to the upper spine, a small spring with an angle limit, and the head and shoulder colliders so they can never cross the face. The root tucks behind hair, a harness or the garment. |
| **Capes, long hair, braids, tails, loose cloth** | spring chains of the physics standard (L039, `physics_rig.py`): measured colliders, angle limits, floor band. Only cloth that hangs free gets chains (L018, L040). |
| **Head gear, jewellery, armour plates** | seated on their socket bone (L034); overlap the surface they sit on; never weighted to the neck. |

A join is **hidden by overlap** (the piece tucks under hair, a collar or a plate), not by welding two surfaces together.

## 4. Textures and materials

- Every visible texel painted: both sides of thin pieces (wings, capes), no blank generator fill. **[audit: share of near-white texels on separate pieces]**
- Metal and glow come from the mask maps, never by default (L023). KTX2 maps at the shipped sizes (L075).
- **Hair covers the whole scalp** (owner 2026-12-04, "where hair should be on every model"): hair meets a natural
  hairline (forehead, temples, round the top of the ear, behind the ear, down to the nape) with volume. No bare skull
  shows above or behind the ears, at the sides or at the back unless the design says bald, shaved, hooded, hatted or
  helmed. A painted band on the scalp is not hair: the hair mass comes down to the line (hair_cap.mjs + hair_cap.json for
  kit heroes; the hairline paint is limited to the scalp). **[audit: `blenderforge/scalp_check.py` - bare share of the
  skull zone in the side and back views, flag over 20% (the owner-approved look, Morwenna v6 and hair batch A, reads
  11-18%; the round-the-ear zones are reported, not flagged); look at its sheet before acting (L008)]**

## 5. Level of detail and budgets

- LOD1 at 30-60% of the triangles for every hero but the Titan (L074, `index_lod1.txt`). **[audit: LOD1 present]**
- Triangle and joint budgets per hero: the rarity bands below (5a) and `ChainKinds` (48 spring joints).

### 5a. Rarity triangle bands (owner decision 2026-12-03)

A rarer hero earns more geometry and texture, so rarity reads on screen. LOD0 is the shipped mesh (after the weld);
LOD1 about 50% of LOD0, LOD2 about 20% (the 5 / section 9 ranges still apply).

| Rarity | LOD0 triangles | LOD1 (~50%) | LOD2 (~20%) | Maps |
|---|--:|--:|--:|---|
| Common | 8,000-12,000 | 4-6k | 1.6-2.4k | 1024 |
| Rare | 12,000-15,000 | 6-7.5k | 2.4-3k | 1024 |
| Epic | 15,000-19,000 | 7.5-9.5k | 3-3.8k | 2048 * |
| Legendary | 19,000-24,000 | 9.5-12k | 3.8-4.8k | 2048 * |
| Mythical | 24,000-30,000 | 12-15k | 4.8-6k | 2048 * + emissive mask |
| Bosses / Titan | up to 40,000 | - | - | 2048 * |

- The bands and the approved exceptions live in `unity/Tools~/models/rarity_bands.json`; nothing else holds the numbers.
  Exceptions: **ashmira** (Mythical, 22.7k, owner-approved with the band brief).
- **[audit]** `node poly_budget.mjs` (after prepare-models) writes the table (`docs/sigilbound/art/POLY_BUDGET_AUDIT.csv`);
  prepare-models prints one "Rarity bands" line; `Tests~/PolyBandTests.cs` fails a hero outside its band once
  `rarity_bands.json` says `"mode": "fail"` (it says `"warn"` until the fix batches in `POLY_BUDGET_AUDIT.md` land).
- Over the band: list the hero in `rarity_bands.json` "decimate"; prepare-models trims the shipped copy (`band-decimate.mjs`:
  meshoptimizer, seams kept, face-rig vertices locked, every kept vertex exact) to the band's top x 0.98, then the sign-off
  sweep (rule 8) in a real build (dispatch input `clip_heroes`). A trimmed kit hero may lose its LOD2 (L273).
  Under the band: regenerate or rebuild from the source; never subdivide to reach a number (no visible gain, L065).
- \* Maps: every hero but Gloam ships 1024 today, from 1024 sources. 2048 for Epic and up adds about 62 MB to the APK
  (182.5 of 190 MB). Owner 2026-12-03: Mythical ships 2048 now; Epic, Legendary and the Titan stay 1024 until Play
  Asset Delivery is settled, so for them the map column is a **target, not enforced** (`POLY_BUDGET_AUDIT.md`, "Textures").

## 6. Animation fit

- Every battle clip plays without tearing (stretched faces), props stay in the hand, and nothing passes through the head,
  the other leg or the floor (`GroundClamp`, L046). Per-clip fixes use `RigProfile.MoveOffsets` (L049) or clip overrides
  before any weight hack.

## 7. Physics

- Body colliders for every hero, sized from measured girth (`BodyColliderData`, L039). Chains only where rule 3 says.

## 8. Sign-off (turnaround QA)

- Every clip the hero plays, at six moments, from the battle camera's front **and** back, plus the hero screen and a head
  close-up, in the real game (editor at High, then the real build at High and Low, L004). Matched before/after for any
  change; no visible gain means no change (L065). One worse frame means not done (L008).
- Verdict per hero: SHIP / SHIP WITH NOTE (name the frame) / REVERT, recorded in the character-td playbook log.

## 9. AAA+ targets (owner 2026-12-01: "match or exceed AAA studio standards")

The rules above are the floor. These targets bring every hero to what a AAA mobile hero-collector ships, and past it where
our tools allow. A hero is **AAA+ done** only when all of them hold, or the PR names the exception and the owner accepts it.

| Area | Target |
|---|---|
| **Topology** | Retopologised or welded to a clean, mostly-quad flow on the body; edge loops at the elbows, knees, shoulders, hips and jaw so joints bend without collapsing; no long thin triangles on the silhouette; no internal faces except tucked joins. |
| **Triangle budget** | LOD0 in the hero's rarity band (5a: Common 8-12k up to Mythical 24-30k; bosses and the Titan up to 40,000); LOD1 40-55% of LOD0; LOD2 15-25% for crowded battles (step 134 adds LOD2). **[audit: poly_budget.mjs, PolyBandTests]** |
| **UVs and texel density** | No stretched or overlapping islands on visible surfaces (mirrored halves allowed); 4-8 px edge padding; consistent texel density across a hero (face and hands may be 1.5x). |
| **Maps** | Albedo with no baked lighting, a tangent-space **normal map** baked from a high-detail source (or derived), and a packed mask (metal, smoothness, AO, emissive). Every hero, both build routes. |
| **Materials** | Painted-character shader with the mask driving metal and gloss (L023); emissive only on glowing parts; no white or blank texels anywhere visible (rule 4). |
| **Skin** | At most 4 influences, normalised, no weight below 1% left; no cross-side or cross-limb weights; deformation checked at 90 degrees on elbows, knees and the spine. |
| **Face** | A face rig on every hero: blink, jaw open, and a smile/frown pair (blend shapes or face bones), driven by idle, hit, victory and death; eyes look at the target in battle. |
| **Secondary motion** | Every loose part (hair longer than the chin, capes, skirts that hang free, tails, ears, wings, sashes, pouches, chains) on limited spring chains with colliders; nothing loose stays rigid. |
| **Silhouette** | Reads at battle distance on a phone: a distinct shape per hero at 64 px tall, props and headgear part of the silhouette (art direction). |
| **Naming and data** | Bones, meshes and maps follow the UBC skeleton names and `SB_Hero_<id>_HD` files; credits in CREDITS.md (L007); every model change logged in the character-td playbook. |
| **Automation** | `model_audit.mjs` runs in CI as a gate once the rollout lands (a test that fails on any new failing hero, with a written allowlist that only shrinks). |

## 10. Order of work

The audit (`node unity/Tools~/models/model_audit.mjs`) lists every hero with its failures, Legendary first, then Epic,
Rare and Common, and within a rarity the most failures first. Fixes go in batches of a few heroes per PR, each with its own
sweep and real build. Heroes changed by an open PR are skipped until it lands (the audit takes a skip list).

## 11. Applying the AAA+ tools (PLAN step 154)

Each tool runs on one hero at a time, from `unity/Tools~/models`; `node model_audit.mjs` lists what a hero still lacks as
"AAA+ todo". Commit what the tool writes, re-run prepare-models, then do the rule 8 sweep and the real build as usual.

### Maps: normal map and AO (tool 1, `bake-maps.mjs`)

```
node bake-maps.mjs <id>            # AO from the mesh; a normal map from the albedo only if the hero has none
node bake-maps.mjs <id> --force    # re-bake the AO after the mesh or UVs changed (it belongs to that mesh)
```

- Writes `SB_Hero_<id>_HD_ao.jpg` (256 px) and, for heroes without a Blender bake (image-to-3D), `SB_Hero_<id>_HD_normal.jpg`
  (512 px). Kit heroes keep their baked normal map. prepare-models encodes both to KTX2; the AO is its own map, not the mask's
  G channel, because inside the UASTC mask it cost 8x (L094). Low draws neither.
- Run it LAST in a hero's batch, after every mesh, UV or re-rig change, and re-run with `--force` after any later one.
- Look at the result in the real build at High (hero screen and battle camera): derived normal maps follow painted detail, so a
  hero whose albedo has painted-on light and shade can read embossed; lower `--strength` (default 12) or `--normal keep`.
- Cost per hero: AO about 19 KB; a derived normal map 36-55 KB. The whole roster adds about 4.7 MB to the APK.
### LOD2 (tool 3, prepare-models)

- Nothing to run per hero: prepare-models builds a LOD2 (about 21% of the triangles; kept vertices of the shipped mesh like
  LOD1, `SB_Hero_<id>_HD_LOD2.sbl`, `index_lod2.txt`) for every hero it can, about 19 KB each. `Core.HdLodRule` uses it on
  Low when 9 or more figures share the field, and for Hollow enemies on Low (and on Medium when crowded); never on High or
  for the Titan. A hero without one draws its LOD1.
- After a hero's mesh changes, re-run prepare-models and check `model_audit.mjs`: "LOD2" means the simplifier could not get
  under 25% (look at the mesh: tiny UV islands or many loose pieces), "LOD2 (kit UVs)" is every kit hero until the kit
  builder makes larger UV islands (L116; owner 2026-12-01: kit heroes keep LOD1 as their lowest level until PLAN step 155).
- Look at the hero in the real build at Low in a crowded battle (smoke `lod-*-low-crowded-*` shots): the silhouette and the
  colours must hold at battle distance.

Rolled out 2026-12-01 (owner accepted the +4.7 MB): every hero has its maps except the Titan and the heroes open PRs were
changing then, who get them from their own session after their mesh lands (`node bake-maps.mjs <id> --force`):
agathe augustin aveline barley benedict brannoc calder clover corran dace dulcie grimsby hobb hollis isla kestrel kharra leofric mira morag morvoren nettle odo ondessa perpetua perrin poppy pyrrhus ronan rook saskia stormbearer tallow tansy tilly ulfgar vex 
### Face rig (tool 2, `face-rig.mjs`)

```
node face-rig.mjs <id> --sheet head.png      # front head close-up with a 1 cm grid: read the landmarks off it
node face-rig.mjs <id> --check check.png     # adds Blink, JawOpen, Smile, Frown to the GLB and renders each one
```

- Add the hero to `face_rig.json`: both eye centres, one eye's radii, the centre of the lips' line, mouth width and the chin
  (model metres, read off the sheet; kit heroes on the standard kit head share Abel's and Ivo's values: check them). An
  image-to-3D hero that does not face +Z gets `yaw` (try `--sheet --yaw 90/180/270`). A closed helmet or a non-human head
  gets `{ "none": "why" }`: the audit then reports it as an exception, not a gap.
- Look at the check sheet: the eyes must close to a line, the jaw drop without folding the neck, the corners move. Then the
  real build: the smoke `face-*` shots (head per shape, menu view of Pain, Cheer, Dead) at High and Low.
- Run it LAST, after every other mesh change (a re-rig or re-export drops the targets). Face locks are untouched: the morphs
  apply before skinning. The game drives them by itself (`Client/FaceRig.cs`: blinks every 3-6 s, pain on hits, cheer on
  victory, eyes shut on death); a hero without the shapes is skipped.
- Limit: painted mouths have no inside, so JawOpen stretches the lips (it reads as a jaw drop at battle distance).
