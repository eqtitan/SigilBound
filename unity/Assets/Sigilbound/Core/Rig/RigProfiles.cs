// The skeleton library's data side (docs/sigilbound/art/SKELETON_LIBRARY.md): which standard skeleton each migrated
// hero is built on, how it moves (gait style as muscle-space offsets and tempo), its joint limits (muscle ranges) and
// the add-on chains (wings, tails, ears, hair, cloth) that hang off the standard bones.
// A hero with a profile here plays the shared clips as Unity Humanoid (muscle-space) clips on a runtime avatar
// (Client/HumanoidRig.cs). Every other hero keeps the legacy path (one rig, clips by bone name, RigExtras /
// DigitigradeLegs) until its batch migrates: Migrated(id) is the per-hero flag.
// Plain C#: the tests read the same table.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public enum SkeletonKind { Biped, BipedDigitigrade, Brute, MultiLeg }
    public enum GaitStyle { Neutral, Heavy, Light, Prowling, Regal }
    public enum AddonKind { Tail, Wings, Ears, Hair, Cloth }

    // A clamp on one Unity muscle (HumanTrait.MuscleName spelling), in normalized muscle units (-1..1).
    public readonly struct MuscleRange
    {
        public readonly string Muscle; public readonly float Min, Max;
        public MuscleRange(string muscle, float min, float max) { Muscle = muscle; Min = min; Max = max; }
    }

    // A chain of extra bones attached to a standard bone. Wings and ears flutter (procedural), tails, hair and cloth
    // swing (Core/SpringSolver via spring nodes sb_*); the library never maps them to human bones.
    public sealed class AddonChain
    {
        public AddonKind Kind; public string[] Bones; public float Amplitude = 12f, Frequency = 1.6f;
    }

    public sealed class GaitSpec
    {
        public GaitStyle Style;
        public float Tempo = 1f;        // locomotion clip speed (walk, run)
        public float IdleTempo = 1f;    // idle and ready loops
        public float ActionWeight = 0.35f; // how much of the posture stays on during strikes, casts and hits
        public readonly Dictionary<string, float> Offsets = new Dictionary<string, float>(); // muscle -> added value
    }

    // A per-hero adjustment of one shared clip in muscle space (RigProfile.MoveOffsets): Value is added to Muscle while
    // Clip plays, scaled by that clip's mix weight and eased in and out over the clip's own time, so the clip's first and
    // last frames (the stance it shares with the clips around it) stay as authored. For a body the shared clip doesn't fit
    // (Gloam's low, forward head and his guard hand), without a second clip or a per-hero override (the library retires those).
    public sealed class MoveOffset
    {
        public string Clip, Muscle; public float Value;
        public float InFrom = 0.05f, InTo = 0.25f, OutFrom = 0.70f, OutTo = 0.95f;   // normalized clip time
        static float Smooth(float x) { x = x < 0f ? 0f : x > 1f ? 1f : x; return x * x * (3f - 2f * x); }
        public float Envelope(float u) => Smooth((u - InFrom) / Math.Max(1e-4f, InTo - InFrom)) * (1f - Smooth((u - OutFrom) / Math.Max(1e-4f, OutTo - OutFrom)));
    }

    public sealed class RigProfile
    {
        public string Id;
        public SkeletonKind Skeleton = SkeletonKind.Biped;
        public GaitStyle Gait = GaitStyle.Neutral;
        public string[] ClipSets = { "biped" };            // searched in order for a clip name
        public readonly List<MuscleRange> Limits = new List<MuscleRange>();
        public readonly List<AddonChain> Addons = new List<AddonChain>();
        public readonly Dictionary<string, string> Bones = new Dictionary<string, string>(); // human bone -> node (overrides the mapper)
        public float GaitAmount = 1f;                       // scales the gait's offsets for this hero
        public float HockFold = 0f;                         // digitigrade: metatarsal fold per degree of knee bend
        // Physics standard (Core/Rig/RigPhysics.cs): body colliders from the skeleton, chains for what should move,
        // rigid binding for weapons, shields and headgear.
        public float Girth = 1f;                            // collider girth on top of the skeleton's (RigPhysics.SkeletonGirth)
        public bool ClampLying, ClampFaceUp;               // ClampLying: the clamp only lifts a body whose trunk is down (a kneel's low arm does not); ClampFaceUp: and only face up
        public bool GroundClamp;                            // lift the hips so the trunk never sinks through the floor (BodyPhysics; brutes)
        // Foot plant (with GroundClamp): the drop from the ankle (foot_*) and the ball joint (ball_*) to the sole, measured on the
        // hero's rest mesh; the hips are also lifted so the lower sole sits on the floor instead of under it (0 = off)
        public float FootDrop, BallDrop;
        public readonly List<ChainSpec> Chains = new List<ChainSpec>();
        public readonly List<RigidSpec> Rigid = new List<RigidSpec>();
        public readonly List<MoveOffset> MoveOffsets = new List<MoveOffset>();   // per-clip muscle adjustments (HumanoidRig's posture job)
        public List<ColliderSpec> Colliders => RigPhysics.BodySet(Skeleton);
    }

    public static class RigProfiles
    {
        // Runtime switch for the before/after tour (ShotsMode): true plays every hero on the legacy path.
        public static bool ForceLegacy;

        // Human bones a complete library biped maps (Unity humanoid; fingers optional per profile).
        public static readonly string[] BipedBones =
        {
            "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes", "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes",
        };
        public static readonly string[] FingerBones = new[] { "Left", "Right" }
            .SelectMany(s => new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.SelectMany(f => new[] { "Proximal", "Intermediate", "Distal" }.Select(p => s + f + p))).ToArray();

        // Natural ranges every library skeleton starts from (on top of Unity's own muscle limits).
        static IEnumerable<MuscleRange> BaseLimits(SkeletonKind k)
        {
            yield return new MuscleRange("Neck Turn Left-Right", -0.8f, 0.8f);
            yield return new MuscleRange("Head Turn Left-Right", -0.8f, 0.8f);
            switch (k)
            {
                case SkeletonKind.Brute:
                    // a stone colossus: a stiff trunk, short legs that can't split, a thick neck
                    yield return new MuscleRange("Spine Twist Left-Right", -0.55f, 0.55f);
                    yield return new MuscleRange("Chest Twist Left-Right", -0.55f, 0.55f);
                    yield return new MuscleRange("UpperChest Twist Left-Right", -0.55f, 0.55f);
                    yield return new MuscleRange("Left Upper Leg In-Out", -0.6f, 0.6f);
                    yield return new MuscleRange("Right Upper Leg In-Out", -0.6f, 0.6f);
                    yield return new MuscleRange("Neck Nod Down-Up", -0.6f, 0.6f);
                    break;
                case SkeletonKind.BipedDigitigrade:
                    // the hock does the work the human ankle does: less ankle roll
                    yield return new MuscleRange("Left Foot Twist In-Out", -0.5f, 0.5f);
                    yield return new MuscleRange("Right Foot Twist In-Out", -0.5f, 0.5f);
                    break;
            }
        }

        public static GaitSpec Gait(GaitStyle s)
        {
            var g = new GaitSpec { Style = s };
            void O(string m, float v) { g.Offsets[m] = v; }
            void Both(string m, float v) { O("Left " + m, v); O("Right " + m, v); }
            switch (s)
            {
                case GaitStyle.Heavy:       // weight carried low and forward, arms held off the body, slow tread
                    g.Tempo = 0.82f; g.IdleTempo = 0.78f; g.ActionWeight = 0.5f;
                    O("Spine Front-Back", 0.14f); O("Chest Front-Back", 0.08f);
                    Both("Arm Down-Up", 0.10f); Both("Shoulder Down-Up", -0.10f);
                    Both("Lower Leg Stretch", -0.10f); Both("Upper Leg Front-Back", 0.05f); Both("Upper Leg In-Out", 0.10f);
                    break;
                case GaitStyle.Light:       // springy and upright, quick feet
                    g.Tempo = 1.08f; g.IdleTempo = 1.06f;
                    O("UpperChest Front-Back", -0.05f); Both("Lower Leg Stretch", -0.04f); Both("Arm Down-Up", -0.03f);
                    break;
                case GaitStyle.Prowling:    // low and coiled, head level
                    g.Tempo = 0.95f; g.IdleTempo = 0.9f;
                    O("Spine Front-Back", 0.16f); O("Neck Nod Down-Up", -0.10f);
                    Both("Lower Leg Stretch", -0.22f); Both("Upper Leg Front-Back", 0.10f); Both("Foot Up-Down", 0.10f);
                    break;
                case GaitStyle.Regal:       // chest up, shoulders back and down, measured steps
                    g.Tempo = 0.9f; g.IdleTempo = 0.88f;
                    O("Spine Front-Back", -0.06f); O("Chest Front-Back", -0.06f); O("Neck Nod Down-Up", 0.05f);
                    Both("Shoulder Down-Up", -0.08f); Both("Shoulder Front-Back", -0.06f);
                    break;
            }
            return g;
        }

        static RigProfile P(string id, SkeletonKind k, GaitStyle gait, Action<RigProfile> more = null)
        {
            var p = new RigProfile { Id = id, Skeleton = k, Gait = gait };
            p.Limits.AddRange(BaseLimits(k));
            more?.Invoke(p);
            return p;
        }

        // The pilot (owner decision 2026-11-28): a human, a lion beast-folk, a goat with animal legs, a moth with
        // wings, and the Titan (brute). Every other hero joins in batches (SKELETON_LIBRARY.md, migration plan).
        public static readonly Dictionary<string, RigProfile> Table = new Dictionary<string, RigProfile>
        {
            // remodel wave 1 (2026-12-04, parts build): a chain flail in each fist, each chain on its own Chain-kind spring (sb_64, sb_65)
            ["ysolde"] = P("ysolde", SkeletonKind.Biped, GaitStyle.Light, p => { p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r")); p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_l")); }),
            ["augustin"] = P("augustin", SkeletonKind.Biped, GaitStyle.Regal, p => { p.GaitAmount = 1.2f; p.Girth = 1.15f; p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r")); }),
            // new hero built on the library (parts build, 2026-12-02): pomegranate / seed-blade on the form swap bones acc_form1/2 under hand_r
            ["ashmira"] = P("ashmira", SkeletonKind.Biped, GaitStyle.Regal, p => { p.GaitAmount = 1.1f; p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r")); }),
            ["corran"] = P("corran", SkeletonKind.BipedDigitigrade, GaitStyle.Light, p => { p.HockFold = 0.6f; p.GaitAmount = 0.8f; p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r")); }),
            ["nyssa"] = P("nyssa", SkeletonKind.Biped, GaitStyle.Light, p =>
            {
                p.Addons.Add(new AddonChain { Kind = AddonKind.Wings, Bones = new[] { "wing_l", "wing_r" }, Amplitude = 14f, Frequency = 1.4f });
                // soft wings: each wing bone lags and swings on top of its flutter, kept off the body by the colliders
                p.Chains.Add(new ChainSpec { Kind = ChainKind.SoftWings, Bones = new[] { "wing_l" }, Stiffness = 0.9f, Drag = 0.3f, Gravity = 0.05f, Radius = 0.05f, TipLength = 0.35f });
                p.Chains.Add(new ChainSpec { Kind = ChainKind.SoftWings, Bones = new[] { "wing_r" }, Stiffness = 0.9f, Drag = 0.3f, Gravity = 0.05f, Radius = 0.05f, TipLength = 0.35f });
            }),
            // Gloam Barrowgate (2026-11-29): a hunched brute on the library brute (long arms, short legs), heavy and slow;
            // his hunch is in the rest pose (the spine and neck lean forward to the mesh's own head). Obsidian claws are one
            // rigid piece with each hand (claw-hand sockets); Wisp's wing lobes flutter and swing as soft wings; the tabard
            // panels and the key ring are sb_ chains in the GLB (SpringBones). His back and plates sit far behind the spine,
            // so the ground clamp keeps them on the floor when he lies down.
            // His cross: his head sits low and forward between the shoulders, so the shared Punch_Cross's guard hand (left)
            // swept its forearm and claws through the visor (SBMOVE 8.5 cm lowerarm_l/head, run 46224656475). The guard
            // forearm is extended about 36 degrees through the strike (80 degrees per unit), so it passes lower and in front
            // of the visor and the claws leave the chest plates; the jab-cross pair and the guard stance are unchanged.
            ["gloam"] = P("gloam", SkeletonKind.Brute, GaitStyle.Heavy, p =>
            {
                p.GaitAmount = 1.0f; p.Girth = 1.0f; p.GroundClamp = true;
                p.MoveOffsets.Add(new MoveOffset { Clip = "Punch_Cross", Muscle = "Left Forearm Stretch", Value = 0.45f });
                p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_l")); p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r"));
                p.Addons.Add(new AddonChain { Kind = AddonKind.Wings, Bones = new[] { "wisp_wing_l", "wisp_wing_r" }, Amplitude = 18f, Frequency = 2.2f });
                p.Chains.Add(new ChainSpec { Kind = ChainKind.SoftWings, Bones = new[] { "wisp_wing_l" }, Stiffness = 0.9f, Drag = 0.3f, Gravity = 0.02f, Radius = 0.02f, TipLength = 0.12f });
                p.Chains.Add(new ChainSpec { Kind = ChainKind.SoftWings, Bones = new[] { "wisp_wing_r" }, Stiffness = 0.9f, Drag = 0.3f, Gravity = 0.02f, Radius = 0.02f, TipLength = 0.12f });
            }),
            ["titan"] = P("titan", SkeletonKind.Brute, GaitStyle.Heavy, p =>
            {
                p.ClipSets = new[] { "titan", "biped" }; p.GaitAmount = 0.8f; p.Girth = 1.1f;
                // the rock fists and the crystal ridges are stone: rigid on their bones (blenderforge/titan_moves.py)
                p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_l")); p.Rigid.Add(new RigidSpec(RigidKind.Weapon, "hand_r")); p.Rigid.Add(new RigidSpec(RigidKind.Headgear, "spine_03"));
            }),
        };

        public static RigProfile Of(string id) => id != null && Table.TryGetValue(id, out var p) ? p : null;
        public static bool Migrated(string id) => !ForceLegacy && Of(id) != null;

        // The physics standard on the legacy path (feat/physics-standard): a hero without a library rig (or whose
        // humanoid setup failed) still gets the body collider set - a plain biped profile (the Titan's brute girth kept),
        // no chains (its spring chains are sb_* nodes in its GLB, Client/SpringBones.cs).
        public static RigProfile Legacy(string id)
        {
            var t = Of(id);
            var p = new RigProfile { Id = id, Skeleton = t != null && t.Skeleton == SkeletonKind.Brute ? SkeletonKind.Brute : SkeletonKind.Biped, Gait = GaitStyle.Neutral };
            if (t != null) { p.Girth = t.Girth; p.GroundClamp = t.GroundClamp; }
            if (LegacyGroundClamp.Contains(id)) p.GroundClamp = true;
            else if (SunkWhenLying.Contains(id)) { p.GroundClamp = true; p.ClampLying = true; p.ClampFaceUp = BackBulk.Contains(id); }
            if (LegacyFootPlant.TryGetValue(id, out var fp)) { p.GroundClamp = true; p.FootDrop = fp.Foot; p.BallDrop = fp.Ball; }
            return p;
        }

        // Legacy-rig heroes whose lying clips sank them through the floor (L046, L065; 2026-11-30): Maelis's shell
        // pauldrons and back fins, the short-legged golems Obrecht and Benedict (the clips drop their hips too far), bulky
        // Marrow and Saskia's spiked skirt. Maelis and Obrecht also had their pelvis rests matched to the reference.
        // Aurex (2026-12-01, step 152): his whole body went under the floor in Death01 although his pelvis rest matches the reference.
        // lazlo: re-rigged from his generated-pose mesh (2026-11-30); aveline: remodelled from concept D (2026-11-30, gown on the
        // pelvis, rigid wings, braid down her back). A long coat and a gown lie below the floor in Death01 / Defeat_Slump without it.
        // wystan, crusk (AAA rollout, Epic, 2026-12-01): Wystan sank to his feet through the floor in Death01; Crusk lay out of sight under it.
        // Feet planted on the floor (owner, 2026-12-05: "brega ... needs feet anchors to ground"). Brega's rest mesh stands 3.8 cm
        // under the floor and the shared clips, made for longer legs, push the toes 20-35 cm through it in the kneels and lunges:
        // the hips are lifted so the lower sole (ankle or ball joint minus its drop to the sole, measured on the rest mesh with
        // tear_check's skinning) sits on the floor. Drops in metres: ankle 0.106 + 0.038, ball 0.054 + 0.038, less 1 cm so the
        // soles touch rather than hover.
        public static readonly Dictionary<string, (float Foot, float Ball)> LegacyFootPlant = new Dictionary<string, (float Foot, float Ball)>
        {
            ["brega"] = (0.134f, 0.082f),
        };
        // odo (owner must-fix 2026-12-02, "Odo sinks in Death01"): his round belly and short legs put most of him under the
        // floor when the shared clip lays him down (offline 85-88% of the mesh below it, old model and the 12-03 remodel alike).
        // kaelith, aelira, seraphine (2026-12-04): kit gowns. Lying in Death01 the stiff bell and the body sank 15-22% of the mesh
        // under the floor and the rim left above it read as a panel stretched to a point past the feet (run 47271299069); the
        // clamp lifts the body onto its colliders (offline 4-10%). Gown chains were tried again and let the legs out (L018).
        // holt (from #82, 2026-12-05): Holt (shipped model) lay under the floor in Death01.
        //
        // SunkWhenLying (2026-12-11): the clamp was switched on hero by hero as someone noticed, so shipped heroes still went under:
        // in the game Lune died with nothing left to see. Tools~/models/sunk_check.mjs measures the whole roster with the clamp as
        // the game applies it; these had 30% or more of their mesh under the floor when lying (Lune 98, Fennick 96, Wenna 94, Nell
        // 93 ... Kharra 33). Augustin, Nyssa and Corran also read high offline, but they play through a library rig the tool does
        // not model: measure them in a build first. Their clamp waits for the trunk itself to go down: counting a low arm in a kneel would have lifted
        // Wenna and Fennick 0.3-0.5 m off their feet. BackBulk: the round colliders take what they carry on their backs for a
        // belly, so face down the clamp would leave them hovering 0.3 m; they do not sink that way up.
        // Pell, Hask, Mira (2026-12-11): their shipped models sink 10-18%, but their remodels 86, 60 and 51%. Ysolde is not here: she
        // plays through a library rig (Table), which this list does not reach, and lies on the floor in a build (run 48819063030).
        public static readonly HashSet<string> SunkWhenLying = new HashSet<string> { "lune", "fennick", "wenna", "nell", "hartwin", "nettle", "astrid", "poppy", "vex", "rook", "perpetua", "caspian", "brannoc", "tansy", "morvoren", "talvo", "brega", "vorgrim", "barley", "jasper", "kharra", "pell", "hask", "mira" };
        public static readonly HashSet<string> BackBulk = new HashSet<string> { "rook", "wenna" };
        public static readonly HashSet<string> LegacyGroundClamp = new HashSet<string> { "maelis", "obrecht", "benedict", "marrow", "saskia", "lazlo", "aveline", "aurex", "wystan", "crusk", "odo", "kaelith", "aelira", "seraphine", "holt" };

        // Clip sets the editor bakes: set name -> source file under unity/Tools~/models (the reference rigs' clips).
        public static readonly (string Set, string Source, string Prefix)[] ClipSources =
        {
            ("biped", "ubc_anims.glb", null),
            ("titan", "heroes_hd/SB_Hero_titan_HD.glb", "Titan_"),
        };
        // Unity muscle name (HumanTrait.MuscleName) -> a Humanoid clip's curve name: finger muscles are spelled
        // "LeftHand.Index.1 Stretched" in clips, every other muscle as its name.
        public static string CurveName(string muscle)
        {
            var m = System.Text.RegularExpressions.Regex.Match(muscle ?? "", @"^(Left|Right) (Thumb|Index|Middle|Ring|Little) (.+)$");
            return m.Success ? $"{m.Groups[1].Value}Hand.{m.Groups[2].Value}.{m.Groups[3].Value}" : muscle;
        }

        // Unity's body muscles (HumanTrait.MuscleName, before the fingers), for checking the tables offline.
        public static readonly string[] BodyMuscles = new[]
        {
            "Spine Front-Back", "Spine Left-Right", "Spine Twist Left-Right", "Chest Front-Back", "Chest Left-Right", "Chest Twist Left-Right",
            "UpperChest Front-Back", "UpperChest Left-Right", "UpperChest Twist Left-Right", "Neck Nod Down-Up", "Neck Tilt Left-Right", "Neck Turn Left-Right",
            "Head Nod Down-Up", "Head Tilt Left-Right", "Head Turn Left-Right", "Left Eye Down-Up", "Left Eye In-Out", "Right Eye Down-Up", "Right Eye In-Out",
            "Jaw Close", "Jaw Left-Right",
        }.Concat(new[] { "Left", "Right" }.SelectMany(sd => new[] { "Upper Leg Front-Back", "Upper Leg In-Out", "Upper Leg Twist In-Out", "Lower Leg Stretch", "Lower Leg Twist In-Out", "Foot Up-Down", "Foot Twist In-Out", "Toes Up-Down" }.Select(x => sd + " " + x)))
         .Concat(new[] { "Left", "Right" }.SelectMany(sd => new[] { "Shoulder Down-Up", "Shoulder Front-Back", "Arm Down-Up", "Arm Front-Back", "Arm Twist In-Out", "Forearm Stretch", "Forearm Twist In-Out", "Hand Down-Up", "Hand In-Out" }.Select(x => sd + " " + x)))
         .ToArray();

        public const string ResourcesDir = "HumanoidClips"; // Resources/HumanoidClips/<set>/<clip>.anim
        public const float BakeFps = 30f;
    }
}
