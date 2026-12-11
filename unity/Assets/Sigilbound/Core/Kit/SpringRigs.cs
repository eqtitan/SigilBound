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
        // floor at rest (L236). 0 = FloorBand as before (per joint, by its own height). > 0 WITHOUT FloorBand: while the
        // hero lies the chain eases back to its animated rest and holds it (wings, L238).
        public float LieHeight = 0f;
        // Upright-only gravity (stiff capes, GEAR_PHYSICS.md 2): > 0 = Gravity is scaled by how upright the hero stands, read from
        // the first chain root's height in holder space: none at or below GravityFrom (kneel, lunge, slump, lying), all of it at or
        // above GravityFull (standing, running), smoothstep between, eased over about 0.12 s. Full gravity in a kneel draped capes
        // into the legs, and wide leg colliders to stop that tented them (L239). 0 = gravity always (as before).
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
            // Juno (regenerated from her card, 2026-12-05): a built robe skirt on Skirt-kind chains sb_0..7 (accessory_attach --skirt,
            // two-layer ring, 50-degree front opening as on her card) over slim leggings and knee boots; Azura's skirt numbers with
            // the skirt is wider toward the hem (second real build 47591744519: her calf showed through the back standing and a leg
            // came through in the casts), so the legs push it with near-real radii (0.10 / 0.09; 2.0 cm clear at rest)
            ["juno:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f, Inertia = 0.5f },
            // Solenne (regenerated from her card, 2026-12-11): a two-panel skirt (slit front and back) that mostly follows each
            // thigh (accessory_attach --skirt-thigh 0.75), so the springs only add sway: a tight limit and Juno's leg radii.
            // Her cape hangs outside the skirt, so its leg spheres are the skirt's own depth, not the leg's.
            ["solenne:skirt"] = new SpringRig { Stiffness = 2.6f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 20f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f, Inertia = 0.5f },
            ["solenne:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.22f, ThighR = 0.18f, GravityFrom = 0.95f, GravityFull = 1.10f, GravityLie = 0.65f, SpinCarry = 0.7f, Inertia = 0.4f },
            // Gloam's tabard panels (front and back, cape kind, FloorBand): his knee pads and wrapped boots stand well out of the
            // measured thigh/calf girth, and a heavy stride swings the knee further than a cape's 12-degree limit lets the panel follow
            // Aveline's wings (MODEL_STANDARD rule 3, owner 2026-12-01): three wing pieces on soft-wing chains sb_35..37 from
            // spine_03 (physics_rig.py "wing"). The soft-wing kind collides with the head, torso and arms; a 20-degree swing
            // limit keeps a torso twist (Run, Sword_Attack) from carrying a wing across her face.
            ["aveline:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, Inertia = 0.4f },
            // Ulfgar's cape over full plate (owner 2026-12-04: "why is his cape passing into his back armor?"): the back plate stands
            // ~2.3 cm proud of his measured chest girth: the mesh sits 2 cm off it (blenderforge/cape_clear.py) and the chains keep
            // 0.5 cm more off every body collider than the cape kind (0.065 put sb_22_1 inside the spine collider at rest)
            // Cape standard review (owner 2026-12-05: "ulfgar needs cape looked at and updated standards applied"): on 3 segments of 29 cm it
            // swung as one rigid slab (real build 47595173700), and no setting bends cloth between joints. Rebuilt on 6 x 6 chains with the top
            // band held on the spine (chain_strip.py + physics_rig.py). Gravity while he stands and in the LeapSlam's crouch (root 0.96 m), off
            // in the kneel (0.86 m), a fifth back while he lies; the full legs keep the greaves from coming through the hem.
            ["ulfgar:cape"] = new SpringRig { Stiffness = 1.6f, Drag = 0.65f, Gravity = 2f, JointRadius = 0.025f, MaxAngle = 45f, Inflate = 0.05f, FloorBand = 0.05f, HipR = 0.17f, ThighR = 0.19f, CalfR = 0.19f, FootR = 0.15f, GravityFrom = 0.8f, GravityFull = 0.95f, GravityLie = 0.5f, Inertia = 0.8f },
            // Clemence's floor-length cape (2026-12-04): the cape default (12 degrees from the animated rest, no gravity) kept
            // it pointing where her back pointed, so in the Sword_Attack lunge and the run it jutted out behind her as a flat
            // stiff sheet over her leg (run 47271299069). Gravity with a softer pull and a wider limit lets it hang: in a
            // solver replay (Core SpringSolver, 5 x 0.25 m chain, back pitched 70 degrees) the tip hangs 68 degrees below
            // horizontal instead of 30.
            ["clemence:cape"] = new SpringRig { Stiffness = 1.6f, Drag = 0.55f, Gravity = 0.8f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, Inertia = 0.8f },
            ["gloam:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.19f, CalfR = 0.16f, Inertia = 0.5f },
            // Ysabeau's 2 m fan wings (one piece, a soft-wing chain per side from spine_03, physics_rig.py "wing" box + split_x):
            // a 20-degree swing limit keeps a torso twist from carrying a wing over her head, FloorBand lays them on the floor when she lies
            // FloorBand 0.25 (was 0.05; owner must-fix 2026-12-02 "her wing props up when she lies down"): lying on her back the
            // wing roots sit ~15 cm up on her shoulder blades, above a 5 cm band, so the floor pushed the wings up into a prop
            // instead of laying them flat. Her wing joints stay 0.7 m or more above the floor in every standing and kneeling clip (lowest: Sword_Attack 0.72 m).
            ["ysabeau:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f, Inertia = 0.4f },
            // Talvo's long dragon tail (the rig's tail_01..06 as Tail chain sb_30): the tail rests along the floor, so
            // the plain ground pushed its joints up into a bunch; FloorBand lays them flat on the floor as capes (L043), a 30-degree
            // swing limit and a stiffer pull keep a heavy tail from whipping, the thighs and calves push it off the legs
            ["talvo:tail"] = new SpringRig { Stiffness = 3.0f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = 0.05f, Inertia = 0.5f },
            // Stiff capes (GEAR_PHYSICS.md 2): with gravity 0 a cape keeps the spine's lean and stands out like a board in the idle.
            // Upright-only gravity lets it hang while the hero stands and switches off in kneels, lunges, slumps and lying, where
            // gravity draped capes into the legs; the shipped colliders stay (wide ones tented the cape, L239). Picked per hero by
            // cape_legs.mjs (cloth in the legs and tent no worse than the shipped settings in any clip): these nine pass; the eight
            // long white kit capes (aurelia clemence hilde ilsabet imogen kaija ottavia sprig) got more cloth in the legs, so stay off.
            ["aldric:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["bastian:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["dorian:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["tallow:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["leofric:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["nocturne:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["pyrrhus:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            // Stormbearer's rebuilt cape: 6 x 6 chains in the cloth (chain_strip.py + physics_rig.py), root 1.19-1.23 m standing and
            // 0.93 m or more in the kneel. Short segments bend, so the swing limit can be wide (30 degrees) without the sheet turning
            // with him as a plank; the full hips, thighs and calves keep the rear leg of GaleBash and StormThrust behind the cloth.
            // Mask 1020: the cape kind's bodies plus arms and forearms, so an elbow does not poke through the cape's edge.
            ["stormbearer:cape"] = new SpringRig { Stiffness = 2.4f, Drag = 0.65f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.045f, FloorBand = 0.05f, Mask = 1020, HipR = 0.18f, ThighR = 0.2f, CalfR = 0.213f, FootR = 0.18f, GravityFrom = 0.95f, GravityFull = 1.10f, GravityLie = 0.65f, SpinCarry = 0.7f, Inertia = 0.8f },   // calf 0.213: at 0.22 the new leg joints (hero-solids 6e99e636) put sb_23_6 0.8 cm inside the calf at rest
            ["wick:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            // Vorgrim's tail curls up off the floor at rest (L236): plain ground while he stands, the floor rule for the whole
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
