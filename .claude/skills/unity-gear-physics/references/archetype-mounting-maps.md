> **Sigilbound:** the owner's generic Unity reference, kept as written. Our numbers (bones, +0.10 m on spine_03, glTF axes) are in `Core/Rig/GearMounts.cs` and CAPE_STANDARD section 9, which win where they differ.

# Unity Archetype Mounting Maps & Collider Shells

Adjust default `ArmorMountGenerator` offsets and `Cloth` collider shells to match the character's skeletal proportions:

## 1. Standard Humanoid (Human / Elf)
- **Posture:** Upright spine, balanced shoulder width.
- **`Mount_Cape_Clasp` (`UpperChest`):** `(0.0, +0.08, -0.09)`
- **`Mount_Back_Gear` (`UpperChest`):** `(0.0, +0.02, -0.14)`
- **Collider Shells:** Standard `CapsuleCollider` on `UpperChest`, `Hips`, `LeftUpperLeg`, `RightUpperLeg` + `SphereCollider` on `LeftShoulder` / `RightShoulder`.

## 2. Stout / Dwarf Archetype (Broad Heavy Humanoid)
- **Posture:** Stocky, wide trapezius/shoulders, low-slung waist, heavy beard/hair clearance.
- **`Mount_Cape_Clasp` (`UpperChest`):** `(0.0, +0.06, -0.07)` — wider collar span across upper traps to avoid neck/beard clipping.
- **`Mount_Back_Gear` (`UpperChest`):** `(0.0, +0.02, -0.16)` — deeper `-Z` offset for thick torso/pack clearance.
- **Collider Shells:** Widen `UpperChest` and `Hips` capsule radii (`+20–30%`); flare `Pauldron` sphere colliders outward so the cape drapes *outside* heavy shoulder plates.

## 3. Heavy Brute / Orc Archetype (Hunched Large Humanoid)
- **Posture:** Forward-pitched spine hump, massive elevated pauldrons, spiked armor.
- **`Mount_Cape_Clasp` (`UpperChest`):** `(0.0, +0.10, -0.12)`, local pitch angled `~15°` backward to clear the upper trapezius hump.
- **`Mount_Back_Gear` (`UpperChest`):** `(0.0, +0.03, -0.18)`
- **Collider Shells:** Add a tilted dorsal `CapsuleCollider` over the upper spine hump and oversized `SphereCollider` / `CapsuleCollider` shells enclosing spiked pauldrons so cloth never snags on spikes.

## 4. Tailed Beastfolk / Draconic Archetype (Digitigrade + Tail)
- **Posture:** Forward-leaning digitigrade legs, horns/spines on neck, articulated tail at pelvis.
- **`Mount_Cape_Clasp` (`UpperChest`):** `(0.0, +0.07, -0.09)` (ensure horn/neck-ridge clearance).
- **`Mount_Belt` (`Hips`):** Positioned on high pelvic crest *above* the tail root articulation.
- **Tail Clearance Rule (`Tail_01`):**
  - Always attach a `CapsuleCollider` (or `SphereCollider` chain) to `Tail_01` / `Tail_02` and register it in `Cloth.capsuleColliders` so the cape deflects over the tail base instead of slicing through it.
  - Pair with a **split-hem** or **mid-calf elevated hem** cape mesh for clean tail articulation.
