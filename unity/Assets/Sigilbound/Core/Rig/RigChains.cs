// Spring chains baked into a hero's GLB (feat/physics-standard, docs/sigilbound/art/PHYSICS.md) on top of the library's
// physics standard (Core/Rig/RigPhysics.cs): the legacy roster's capes, skirts, tails and hair are nodes sb_<k>_<i>
// added by blenderforge/physics_rig.py (the pilot's spring_rig.py for skirts), simulated by Client/SpringBones.cs
// against the hero's body colliders (Client/BodyPhysics.cs). The chain number k says the kind, so the data needs no
// other field. Each kind has its own collider groups, motion defaults and the shared budgets.
// Collider groups per chain after UniVRM's VRMSpringBone collider groups (MIT, VRM Consortium).
namespace Sigilbound.Core
{
    public static class ChainKinds
    {
        // Budgets (tests check them): spring joints per hero, and simulated joints in one battle at once (beyond it a
        // hero's chains run kinematic, like Low quality). 10 heroes x 48 = 480 joints ~ 0.2 ms per frame on CI.
        public const int MaxJointsPerHero = 48;
        public const int BattleBudget = 480;
        // Hell's Puzzle's hang chain (Client/HellsPuzzle.cs): nodes sb_66_0..3 made at runtime on the holder's hip_r, a
        // chain kind with its own settings (SpringRigs.HellsPuzzle) in a group of its own. No hero GLB uses sb_66.
        public const int PuzzleChain = 66;
        // Owner decision 2026-11-29: the puzzle's 3 hang joints (sb_66_1..3) don't count toward MaxJointsPerHero, so a
        // hero already at the limit can still hold it. They still count toward BattleBudget (they cost solver time).
        public const int PuzzleJoints = 3;
        public static bool CountsTowardHeroLimit(int chain) => chain != PuzzleChain;

        // 0-19 skirt/robe panels/coat tails, 20-29 cape, 30-34 tail, 35-39 soft wing, 40-49 hair, 50-54 ears,
        // 55-59 sash/belt flap/tassel, 60-63 pouch, 64-66 chain, 67-69 banner, 70-79 soft wing again (a rib fan needs more than
        // five chains: Ysabeau's wings are 4 ribs each, sb_35..38 and sb_70..73, L367).
        public static ChainKind Of(int k) =>
            k < 20 ? ChainKind.Skirt : k < 30 ? ChainKind.Cape : k < 35 ? ChainKind.Tail : k < 40 ? ChainKind.SoftWings :
            k < 50 ? ChainKind.Hair : k < 55 ? ChainKind.Ears : k < 60 ? ChainKind.Sash : k < 64 ? ChainKind.Pouch : k < 67 ? ChainKind.Chain :
            k >= 70 && k < 80 ? ChainKind.SoftWings : ChainKind.Banner;

        public static int First(ChainKind c) => c switch
        {
            ChainKind.Skirt => 0, ChainKind.Cape => 20, ChainKind.Tail => 30, ChainKind.SoftWings => 35, ChainKind.Hair => 40,
            ChainKind.Ears => 50, ChainKind.Sash => 55, ChainKind.Pouch => 60, ChainKind.Chain => 64, _ => 67,
        };

        // Which body colliders a chain of this kind collides with (a skirt never meets the arms; hair never the calves).
        public static BodyGroup Mask(ChainKind c) => c switch
        {
            ChainKind.Skirt => BodyGroup.Hips | BodyGroup.Thighs | BodyGroup.Calves | BodyGroup.Ground,
            // ground plus FloorBand (L043): without the ground a hero lying on its back pushed the cape 0.5 m through the
            // floor (hidden in every Death01 frame); the ground alone squeezed it between back and floor (L039), so joints
            // on the floor lie flat on it and skip the body colliders (SpringSolver).
            ChainKind.Cape => BodyGroup.Torso | BodyGroup.Hips | BodyGroup.Thighs | BodyGroup.Calves | BodyGroup.Extra | BodyGroup.Ground,
            ChainKind.Tail => BodyGroup.Hips | BodyGroup.Thighs | BodyGroup.Calves | BodyGroup.Ground,
            // soft wings collide with the floor too (owner 2026-12-01): rigid or unbounded wings sank under it when a winged hero
            // lay down (Ysabeau in Death01); with SpringRig.FloorBand the joints on the floor lie flat on it, as capes do (L043)
            ChainKind.SoftWings => BodyGroup.Torso | BodyGroup.Arms | BodyGroup.Head | BodyGroup.Ground,
            ChainKind.Hair => BodyGroup.Head | BodyGroup.Neck | BodyGroup.Torso | BodyGroup.Arms | BodyGroup.Ground,
            ChainKind.Ears => BodyGroup.Head,
            ChainKind.Banner => BodyGroup.Torso | BodyGroup.Hips,
            _ => BodyGroup.Hips | BodyGroup.Thighs | BodyGroup.Ground,   // sash, pouch, chain
        };

        // Default motion per kind (UniVRM terms; a hero's SpringRigs entry overrides). Inertia: the share of the hero's world
        // motion the cloth keeps (GEAR_PHYSICS.md 5): long free cloth and hair trail most, wings and ears least.
        public static SpringRig Defaults(ChainKind c) => c switch
        {
            ChainKind.Cape => new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, Inertia = 0.8f },
            ChainKind.Tail => new SpringRig { Stiffness = 2.0f, Drag = 0.35f, Gravity = 0f, JointRadius = 0.04f, Inertia = 0.6f },
            ChainKind.SoftWings => new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, Inertia = 0.4f },
            ChainKind.Hair => new SpringRig { Stiffness = 2.5f, Drag = 0.5f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 35f, Inertia = 0.8f },
            ChainKind.Ears => new SpringRig { Stiffness = 4.0f, Drag = 0.6f, Gravity = 0f, JointRadius = 0.015f, MaxAngle = 25f, Inertia = 0.3f },
            ChainKind.Skirt => new SpringRig { Inertia = 0.5f },
            _ => new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 0.2f, JointRadius = 0.02f, MaxAngle = 40f, Inertia = 0.8f },
        };

        public static string Name(ChainKind c) => c.ToString().ToLowerInvariant();

        // The ground (holder y = 0, where the feet stand) as one huge sphere, so the solver needs no new shape: a tail or
        // hem stays above the floor when the hero kneels. Centre straight below the holder's origin.
        public const float GroundR = 1000f;
        public static SCapsule Ground(float x = 0f, float z = 0f) => new SCapsule { A = new SVec(x, -GroundR, z), B = new SVec(x, -GroundR, z), R = GroundR };
    }
}
