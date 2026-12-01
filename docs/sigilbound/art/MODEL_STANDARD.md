# Hero model standard (AAA practice, adapted to Sigilbound)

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

- **Image-to-3D output is a blockout, not the final mesh.** Before rigging: delete loose specks and filled discs, close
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

## 5. Level of detail and budgets

- LOD1 at 30-60% of the triangles for every hero but the Titan (L074, `index_lod1.txt`). **[audit: LOD1 present]**
- Triangle and joint budgets per hero: as `HeroTextureLodTests` and `ChainKinds` enforce (48 spring joints).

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

## 9. Order of work

The audit (`node unity/Tools~/models/model_audit.mjs`) lists every hero with its failures, Legendary first, then Epic,
Rare and Common, and within a rarity the most failures first. Fixes go in batches of a few heroes per PR, each with its own
sweep and real build. Heroes changed by an open PR are skipped until it lands (the audit takes a skip list).
