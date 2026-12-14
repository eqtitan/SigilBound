> **Sigilbound:** the owner's generic Unity reference, kept as written. Our numbers (bones, +0.10 m on spine_03, glTF axes) are in `Core/Rig/GearMounts.cs` and CAPE_STANDARD section 9, which win where they differ.

# Cape Collar & Specialized Mounting Points (Unity Engine)

## 1. Rigid vs. Dynamic Simulation Boundary
- **Rigid Collar Zone:** 100% bone-skinned to `UpperChest` / `LeftShoulder` / `RightShoulder`; `Max Distance = 0` in `Cloth` vertex constraints. Never allow simulated vertices inside the neck ring.
- **Dynamic Cloth Zone:** Starts below the C7/scapula line with a smooth `Max Distance` ramp (`0.0 -> 0.05 -> 0.15 -> 0.35+`).
- **Armor Standoff Buffer:** Offset collar mounts `0.025m` (`2.5 cm`) outside the armor surface to prevent Z-fighting and mesh intersection.

## 2. Primary Collar Attachment Styles

| Mount Socket | Target Bone | Best For | Mechanics & Rigging Notes |
| :--- | :--- | :--- | :--- |
| **`Mount_Cape_Clasp_Center`** | `UpperChest` (C7 base of neck) | Heroic capes, single-clasp cloaks, narrow tabards | Single-point pivot allows natural left/right pendulum swing during turns. |
| **`Mount_Cape_Clasp_L` / `_R`** | `LeftShoulder` / `RightShoulder` | Broad heavy cloaks, fur mantles, knightly capes | Anchors across both clavicles; blend center-upper weights smoothly to `UpperChest` so raising arms doesn't tear the fabric. |
| **`Mount_Cape_Gorget_Front`** | `UpperChest` (sternal throat notch) | Full cowls, travel wraps, circular cloaks | Rigid collar ring encircles the neck base; stays centered regardless of head look rotation. |
| **`Mount_Clasp_Brooch_L` / `_R`** | `UpperChest` (anterior clavicle) | Decorative fibulae, chains, twin chest clasps | Purely rigid (`0%` sim); cosmetic anchor points on the upper chest plate. |

## 3. Specialized Secondary Cape Anchors

### A. Anti-Flap Spine Tether (`Mount_Cape_Spine_Tether`)
- **Bone:** `Chest` (mid-back between shoulder blades).
- **Purpose:** Prevents capes from flipping vertically over the player's head and blocking the camera during dashes, jumps, or updrafts.
- **Implementation:** Restrict `Max Distance` (`0.03m–0.06m`) on the upper-mid back vertices near `Chest` or place a dorsal backplate `CapsuleCollider` just behind the spine.

### B. Hood Dual-Socket System (`Mount_Hood_Base` vs. `Mount_Hood_Head`)
- **Hood Down (`Mount_Hood_Base` on `UpperChest`):** Weight 100% to `UpperChest` (with optional light cloth simulation only on the folded outer rim).
- **Hood Up (`Mount_Hood_Head` on `Head`):** Weight 100% to `Head` around the crown/brow, blending smoothly down the neck to `UpperChest`. Swap meshes or blendshapes on toggle rather than simulating the transition.

### C. Belt Retention Loop (`Mount_Cape_Belt_Loop`)
- **Bone:** `Hips` (center-back waist).
- **Purpose:** Holds split-capes, rear surcoats, or long battle cloaks close to the waist so they don't spin 360° in tight melee combat.
- **Implementation:** Pin or tightly constrain (`Max Distance <= 0.04m`) a waist-level vertex band to `Hips`.
