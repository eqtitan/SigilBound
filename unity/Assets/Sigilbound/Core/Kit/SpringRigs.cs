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
        // floor at rest (L235). 0 = FloorBand as before (per joint, by its own height). > 0 WITHOUT FloorBand: while the
        // hero lies the chain eases back to its animated rest and holds it (wings, L237).
        public float LieHeight = 0f;
        // Upright-only gravity (stiff capes, GEAR_PHYSICS.md 2): > 0 = Gravity is scaled by how upright the hero stands, read from
        // the first chain root's height in holder space: none at or below GravityFrom (kneel, lunge, slump, lying), all of it at or
        // above GravityFull (standing, running), smoothstep between, eased over about 0.12 s. Full gravity in a kneel draped capes
        // into the legs, and wide leg colliders to stop that tented them (L238). 0 = gravity always (as before).
        public float GravityFrom = 0f, GravityFull = 0f;
        // > 0 (with GravityFrom/GravityFull): a fifth of Gravity comes back once the chain root is at or below this height (the hero lies), and
        // fades to none over the next GravityLieFade metres, so a lying hero's cape settles onto his back instead of standing off
        // it as a board. Pick it between the highest lying root (add the ground clamp's lift, up to ~20 cm) and the lowest kneel.
        public float GravityLie = 0f;
        // 0-1: the share of the clip's own turning (the yaw of the chain's bone) that the cloth follows at once. For heroes who spin in
        // a strike: at 0 a cape cannot keep up with 30-50 degrees a step and the body cuts through it. Lower = more trail.
        public float SpinCarry = 0f;
        // Full gravity slid the outer strands off both sides of the legs and the sheet between them cut through the thighs; a fifth
        // lays it over the back and legs (Stormbearer and Ulfgar, Defeat_Slump, 2026-12-10).
        public const float GravityLieFade = 0.15f, GravityLieShare = 0.2f;
        // 0-1: how much a joint that touches the floor holds its place there (friction). 0 = a frictionless floor, as before; a heavy
        // end (a flail's ball) never came to rest on it and crept around the hand of a lying hero (Bastian, 2026-12-11).
        public float FloorGrip = 0f;
        // A gown that goes all the way round holds the legs: both > 0 = every joint stays further out from the body than any leg at
        // its height, in its own chain's direction round the hips (leg radii in metres, knees and boots included). Colliders push a
        // joint to the nearest side, so a leg that slipped between two chains in a walk stayed outside the gown for good (Seraphine,
        // Kaelith). For chains in a full ring only (Skirt kind); 0 = off.
        public float HoldThighR = 0f, HoldCalfR = 0f;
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
            // Ashmira (parts build): cape on sb_20..24 (accessory_attach.py); no tail (2026-12-05: her portrait shows none, three real-build tail rounds failed)
            // CalfR: her calf came through the hem in Hit_Chest (4.9 cm, run 48713050888); cape_sim.mjs: 0 at 0.14, and the swing limit changes nothing
            ["ashmira:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.12f, CalfR = 0.14f },
            // Silas's cloak (card_parts.py, 2026-12-11) on sb_20..24: Ashmira's numbers
            ["silas:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.034f, FloorBand = 0.05f, HipR = 0.12f, CalfR = 0.14f },
            // Aurex's two ribbons on sb_20 and sb_21: light cloth that trails
            ["aurex:cape"] = new SpringRig { Stiffness = 1.3f, Drag = 0.5f, Gravity = 0.05f, JointRadius = 0.02f, MaxAngle = 30f, Inflate = 0.03f, FloorBand = 0.05f },
            // Maelis (route b regeneration, 2026-12-05, build_maelis.sh): scale skirt on Skirt-kind chains sb_0..7 (--skirt, two-layer
            // ring closed all round, hem at 0.58 m; no tail)
            ["maelis:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.09f },
            // Aelira (regen-b, 2026-12-11): a closed calf-length gown on 12 chains that holds the legs (HoldThighR, the gear-gowns solver); 12 cm calves: at 8 a knee showed
            ["aelira:skirt"] = new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 50f, Inflate = 0.01f, HoldThighR = 0.105f, HoldCalfR = 0.12f, Inertia = 0.5f },
            // Gloam's tabard panels (front and back, cape kind, FloorBand): his knee pads and wrapped boots stand well out of the
            // measured thigh/calf girth, and a heavy stride swings the knee further than a cape's 12-degree limit lets the panel follow
            // Aveline's wings (MODEL_STANDARD rule 3, owner 2026-12-01): three wing pieces on soft-wing chains sb_35..37 from
            // spine_03 (physics_rig.py "wing"). The soft-wing kind collides with the head, torso and arms; a 20-degree swing
            // limit keeps a torso twist (Run, Sword_Attack) from carrying a wing across her face.
            ["aveline:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f },
            ["gloam:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.19f, CalfR = 0.16f },
            // Ysabeau's 2 m fan wings (one piece, a soft-wing chain per side from spine_03, physics_rig.py "wing" box + split_x):
            // a 20-degree swing limit keeps a torso twist from carrying a wing over her head, FloorBand lays them on the floor when she lies
            ["ysabeau:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.05f },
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
