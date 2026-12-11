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
            ["gloam:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.19f, CalfR = 0.16f },
            // Azura (route (b) rebuild, regen worker A): star cape on sb_20..24 (accessory_attach back:chain) and a procedural
            // skirt on Skirt-kind chains sb_0..7 (--skirt, closed two-layer ring, 20-degree front slit); skirt numbers are Lune's
            // (aaa/remodel-r1b real build 47500916441), slim thighs and calves to her leggings
            ["azura:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.12f },
            ["azura:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.015f, FloorBand = 0.05f, ThighR = 0.085f, CalfR = 0.08f },   // her slim leggings: the first build had sb_7_1 1.3 cm inside a 0.10 thigh at rest (PhysicsTests); Inflate 0.015: at 0.03 sb_3_1 sat 0.5 cm inside the hips on the library trunk
            ["seraphine:skirt"] = new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 28f, Inflate = 0.02f, FloorBand = 0.05f, ThighR = 0.055f, CalfR = 0.05f },   // floor-length gown, full ring on 8 x 4 chains (regen-a 2026-12-05): a little stiffer than azura:skirt for the longer cloth; thigh and calf radii her measured girth (0.053, 0.040: at 0.09 the joint sb_3_1 sat 3.2 cm inside thigh_r at rest); Inflate 0.02: at 0.03 sb_3_1 sat 0.5 cm inside the hips at rest
            ["kaelith:skirt"] = new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 28f, Inflate = 0.02f, FloorBand = 0.05f, ThighR = 0.050f, CalfR = 0.065f },   // floor-length gown, full ring on 8 x 3 chains (regen-a 2026-12-05): as seraphine:skirt; calf radius her measured collider (0.063), thigh 4 mm under her measured 0.054 (at 0.056 the joint sb_0_1 sat 0.5 cm inside thigh_r at rest)
            ["ilsabet:skirt"] = new SpringRig { Stiffness = 5.0f, Drag = 0.65f, Gravity = 0.3f, JointRadius = 0.025f, MaxAngle = 14f, Inflate = 0.015f, FloorBand = 0.05f, ThighR = 0.087f, CalfR = 0.11f },   // red hip cloth, a front and a back panel on 3 x 4 chains each (regen-a 2026-12-11): stiff and damped with a 14-degree limit, or it flew up and crumpled in MeteorRing's spin; legs at 0.087 / 0.11 (her thigh measures 0.076; at 0.095 sb_2_1 started 0.7 cm inside it) keep the back panel out of the rear leg when she walks
            ["ilsabet:chain"] = new SpringRig { Stiffness = 0.3f, Drag = 0.3f, Gravity = 0.5f, JointRadius = 0.07f, MaxAngle = 60f },   // comet flail: chain and 16 cm ball on 4 bones under the right hand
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
