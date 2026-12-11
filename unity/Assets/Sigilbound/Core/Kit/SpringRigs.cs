// Spring-bone settings per hero (character TD pilot 2026-11-28; physics standard, docs/sigilbound/art/PHYSICS.md).
// The chains themselves live in the hero's GLB (nodes sb_<chain>_<bone>, the last node of a chain is its tip; the
// chain number says its kind, Core/Rig/RigChains.cs ChainKinds). Client/SpringBones.cs simulates them with
// Core/SpringSolver.cs against the hero's body colliders (Client/BodyPhysics.cs, Core/Rig/RigPhysics.cs). Lookup order:
// ["id:kind"] (e.g. "dorian:cape"), then ["id"], then the kind's defaults (ChainKinds.Defaults). The preview tool
// reads these numbers from this file, so keep the one-line `["key"] = new SpringRig { ... }` form.
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public sealed class SpringRig
    {
        public float Stiffness = 1.5f;   // pull back to the rest direction (UniVRM stiffnessForce, per second)
        public float Drag = 0.45f;       // velocity kept per step = 1 - Drag
        public float Gravity = 0f;       // downward pull (m/s per step scale, UniVRM gravityPower)
        public float JointRadius = 0.03f;// cloth thickness at each chain joint (m, model space)
        public float MaxAngle = 0f;      // swing limit from the animated rest direction (degrees), 0 = none
        // Collider overrides (0 = the body collider set's own radius / the kind's own collider groups):
        public float ThighR = 0f;        // thigh capsule radius (m)
        public float CalfR = 0f;         // calf capsule radius (m)
        public float FootR = 0f;         // extra capsule foot -> ball (toes under a hem), 0 = none
        public float HipR = 0f;          // extra sphere at the pelvis joint (m), 0 = none
        public float Inflate = 0f;       // added to every body collider's radius for this chain (m): cloth over armour and boots
        public int Mask = 0;             // BodyGroup bits this chain kind collides with, 0 = ChainKinds.Mask(kind)
        public float FloorBand = 0f;     // > 0: a joint whose head is within this of the floor and points into it lies flat on the floor (m)
    }

    public static class SpringRigs
    {
        public static readonly Dictionary<string, SpringRig> ById = new Dictionary<string, SpringRig>
        {
            // pilot (2026-11-28): thigh and calf capsules only, at the pilot's radii
            ["jasper"] = new SpringRig { Stiffness = 1.5f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.03f, ThighR = 0.09f, CalfR = 0.07f, Mask = 192 },
            // Augustin's separate-parts cape (blenderforge/accessory_attach.py, 5 chains x 4 from spine_03, cape kind sb_20..24):
            // the cape kind's settings (ground + FloorBand, L043; colliders from BodyColliderData) plus a hip sphere that keeps
            // the cloth over his tail and seat
            ["augustin:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.15f },
            // Ashmira (parts build): cape on sb_20..24 (accessory_attach.py), a procedural tail on its own Tail-kind chain sb_30
            ["ashmira:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.12f },
            ["ashmira:tail"] = new SpringRig { Stiffness = 3.2f, Drag = 0.4f, Gravity = 0f, JointRadius = 0.025f },   // run 47026289855: at 1.8 / gravity 0.05 the tail sagged onto the floor in idle (back view); stiffer keeps its curve
            // Juno (regenerated from her card, 2026-12-05): a built robe skirt on Skirt-kind chains sb_0..7 (accessory_attach --skirt,
            // two-layer ring, 50-degree front opening as on her card) over slim leggings and knee boots; Azura's skirt numbers with
            // the skirt is wider toward the hem (second real build 47591744519: her calf showed through the back standing and a leg
            // came through in the casts), so the legs push it with near-real radii (0.10 / 0.09; 2.0 cm clear at rest)
            ["juno:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f },
            // Morwenna (rebuilt from her card, 2026-12-11): a feather skirt built like Juno's, 40-degree front opening over black leggings
            ["morwenna:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 30f, Inflate = 0.01f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f },
            // Solenne (regenerated from her card, 2026-12-11): a two-panel skirt (slit front and back) that mostly follows each
            // thigh (accessory_attach --skirt-thigh 0.75), so the springs only add sway: a tight limit and Juno's leg radii.
            // Her cape hangs outside the skirt, so its leg spheres are the skirt's own depth, not the leg's.
            ["solenne:skirt"] = new SpringRig { Stiffness = 2.6f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 20f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f },
            ["solenne:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0.4f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.18f, ThighR = 0.15f },
            // Gloam's tabard panels (front and back, cape kind, FloorBand): his knee pads and wrapped boots stand well out of the
            // measured thigh/calf girth, and a heavy stride swings the knee further than a cape's 12-degree limit lets the panel follow
            // Aveline's wings (MODEL_STANDARD rule 3, owner 2026-12-01): three wing pieces on soft-wing chains sb_35..37 from
            // spine_03 (physics_rig.py "wing"). The soft-wing kind collides with the head, torso and arms; a 20-degree swing
            // limit keeps a torso twist (Run, Sword_Attack) from carrying a wing across her face.
            ["aveline:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f },
            // Clemence's floor-length cape (2026-12-04): the cape default (12 degrees from the animated rest, no gravity) kept
            // it pointing where her back pointed, so in the Sword_Attack lunge and the run it jutted out behind her as a flat
            // stiff sheet over her leg (run 47271299069). Gravity with a softer pull and a wider limit lets it hang: in a
            // solver replay (Core SpringSolver, 5 x 0.25 m chain, back pitched 70 degrees) the tip hangs 68 degrees below
            // horizontal instead of 30.
            ["clemence:cape"] = new SpringRig { Stiffness = 1.6f, Drag = 0.55f, Gravity = 0.8f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f },
            ["gloam:cape"] =new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.19f, CalfR = 0.16f },
            // Ysabeau's 2 m fan wings (one piece, a soft-wing chain per side from spine_03, physics_rig.py "wing" box + split_x):
            // a 20-degree swing limit keeps a torso twist from carrying a wing over her head, FloorBand lays them on the floor when she lies
            // FloorBand 0.25 (was 0.05; owner must-fix 2026-12-02 "her wing props up when she lies down"): lying on her back the
            // wing roots sit ~15 cm up on her shoulder blades, above a 5 cm band, so the floor pushed the wings up into a prop
            // instead of laying them flat. Her wing joints stay 0.7 m or more above the floor in every standing and kneeling clip (lowest: Sword_Attack 0.72 m).
            ["ysabeau:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f },
        };

        // Hell's Puzzle's 3-link hang chain (ChainKinds.PuzzleChain, any holder): the chain kind's motion, but each joint
        // as wide as the 21 cm box (circumradius 10.5 cm, owner decision 2026-11-29), so the whole pendant rests outside
        // the thigh instead of only its links (HELLS_PUZZLE.md 4 suggested 0.07 for the 15 cm box: scaled by 1.4).
        public static readonly SpringRig HellsPuzzle = new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 0.2f, JointRadius = 0.10f, MaxAngle = 40f };

        // Settings for one chain kind of one hero.
        public static SpringRig Of(string heroId, ChainKind kind)
        {
            if (heroId != null && ById.TryGetValue(heroId + ":" + ChainKinds.Name(kind), out var k)) return k;
            if (heroId != null && ById.TryGetValue(heroId, out var r)) return r;
            return ChainKinds.Defaults(kind);
        }

        public static SpringRig Of(string heroId) => Of(heroId, ChainKind.Skirt);

        // True when the hero has any entry (tests: every entry belongs to a spring-rigged hero).
        public static bool Has(string heroId)
        {
            foreach (var key in ById.Keys) if (key == heroId || key.StartsWith(heroId + ":")) return true;
            return false;
        }

        public static string HeroOf(string key) { int i = key.IndexOf(':'); return i < 0 ? key : key.Substring(0, i); }
    }
}
