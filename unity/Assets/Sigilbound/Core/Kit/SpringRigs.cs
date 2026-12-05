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
        // World inertia (docs/sigilbound/art/GEAR_PHYSICS.md 5): the share of the hero's own world motion (run-in, knockback,
        // turns, the hero page spin) that the simulated cloth keeps from its last world place. 0 = cloth follows the hero
        // rigidly (the solver only sees the clip); 1 = full world-space cloth. SpringSolver.Carry applies it.
        public float Inertia = 0f;
        // > 0 (with FloorBand): the floor rule applies only while the chain root is below this height (m, the hero is lying),
        // and then to every joint of the chain; above it the chain meets the plain ground. For parts that curl up off the
        // floor at rest (L180). 0 = FloorBand as before (per joint, by its own height). > 0 WITHOUT FloorBand: while the
        // hero lies the chain eases back to its animated rest and holds it (wings, L182).
        public float LieHeight = 0f;
    }

    public static class SpringRigs
    {
        public static readonly Dictionary<string, SpringRig> ById = new Dictionary<string, SpringRig>
        {
            // pilot (2026-11-28): thigh and calf capsules only, at the pilot's radii
            ["jasper"] = new SpringRig { Stiffness = 1.5f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.03f, ThighR = 0.09f, CalfR = 0.07f, Mask = 192, Inertia = 0.5f },
            // Augustin's separate-parts cape (blenderforge/accessory_attach.py, 5 chains x 4 from spine_03, cape kind sb_20..24):
            // the cape kind's settings (ground + FloorBand, L043; colliders from BodyColliderData) plus a hip sphere that keeps
            // the cloth over his tail and seat
            ["augustin:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.15f, Inertia = 0.8f },
            // Ashmira (parts build): cape on sb_20..24 (accessory_attach.py), a procedural tail on its own Tail-kind chain sb_30
            ["ashmira:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.12f, Inertia = 0.8f },
            ["ashmira:tail"] = new SpringRig { Stiffness = 3.2f, Drag = 0.4f, Gravity = 0f, JointRadius = 0.025f, Inertia = 0.6f },   // run 47026289855: at 1.8 / gravity 0.05 the tail sagged onto the floor in idle (back view); stiffer keeps its curve
            // Gloam's tabard panels (front and back, cape kind, FloorBand): his knee pads and wrapped boots stand well out of the
            // measured thigh/calf girth, and a heavy stride swings the knee further than a cape's 12-degree limit lets the panel follow
            // Aveline's wings (MODEL_STANDARD rule 3, owner 2026-12-01): three wing pieces on soft-wing chains sb_35..37 from
            // spine_03 (physics_rig.py "wing"). The soft-wing kind collides with the head, torso and arms; a 20-degree swing
            // limit keeps a torso twist (Run, Sword_Attack) from carrying a wing across her face.
            ["aveline:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, Inertia = 0.4f },
            ["gloam:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.19f, CalfR = 0.16f, Inertia = 0.5f },
            // Ysabeau's 2 m fan wings (one piece, a soft-wing chain per side from spine_03, physics_rig.py "wing" box + split_x):
            // a 20-degree swing limit keeps a torso twist from carrying a wing over her head, FloorBand lays them on the floor when she lies
            ["ysabeau:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.05f, Inertia = 0.4f },
            // Talvo's long dragon tail (the rig's tail_01..06 as Tail chain sb_30): the tail rests along the floor, so
            // the plain ground pushed its joints up into a bunch; FloorBand lays them flat on the floor as capes (L043), a 30-degree
            // swing limit and a stiffer pull keep a heavy tail from whipping, the thighs and calves push it off the legs
            ["talvo:tail"] = new SpringRig { Stiffness = 3.0f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = 0.05f, Inertia = 0.5f },
            // Kaelith's two ragged wings (separate kit pieces, ribs riding them; physics_rig wing "ribs"): 20-degree swing limit.
            // LieHeight with no FloorBand: once the wing roots are under 50 cm (she lies; kneeling keeps them at 89 cm) the wings
            // ease back to their animated pose and hold it, as before they had chains (two real builds failed on laying them flat, L182)
            ["kaelith:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, LieHeight = 0.5f, Inertia = 0.4f },
            // Capes that ran on the cape kind's defaults (gravity 0): they kept the spine's lean and stood out stiff in the idle
            // instead of hanging. Gravity 1 and a 16-degree swing limit let them hang; wide thigh / calf / foot colliders keep the
            // hanging cloth out of bent legs. Chosen by a sweep of 13 settings x 18 heroes over every clip they play (cape cloth
            // inside the leg colliders): Gravity 2 with 12 cm calves (the first try) put every cape 3-8 cm into the legs in
            // Hit_Kneel and Defeat_Slump, and Ottavia's thigh through her cape in Spear_Thrust (real build 47547009207).
            ["wick:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["nocturne:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["imogen:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["sprig:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["aurelia:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["tallow:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["dunstan:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["kaija:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["hilde:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["bastian:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["clemence:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["ottavia:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["ilsabet:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["aldric:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["dorian:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["leofric:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["pyrrhus:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            ["stormbearer:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.05f, FloorBand = 0.05f, ThighR = 0.22f, CalfR = 0.24f, FootR = 0.15f, Inertia = 0.8f },
            // Vorgrim's tail curls up off the floor at rest (L180): plain ground while he stands, the floor rule for the whole
            // chain once its root is under 10 cm (he lies; standing, crouching and kneeling keep the root at 17 cm or more)
            ["vorgrim:tail"] = new SpringRig { Stiffness = 4.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = 0.05f, LieHeight = 0.1f, Inertia = 0.5f },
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
