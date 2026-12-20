// Body colliders and physics chains as a base standard of every library rig (owner decision 2026-11-28: "Add
// colliders as a base standard for all models moving forward and game physics to everything").
// Bone-name based, like the rest of the library, so it maps onto any library skeleton and merges with the shared
// physics API (feat/physics-standard, docs/sigilbound/art/PHYSICS.md) by bone names: a collider is a capsule from a
// bone to its tip bone (or a sphere on one bone), a chain is a list of bones simulated by Core/SpringSolver with
// the body colliders as obstacles, and rigid items are bound 100% to one bone (blenderforge/prop_rigid.py).
// Sizes are fractions of the bone's own length times the profile's girth, so they follow each hero's build.
// Plain C#: the tests read the same tables; Client/BodyPhysics.cs builds them at runtime.
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public sealed class ColliderSpec
    {
        public string Name, Bone, Tip;   // capsule Bone -> Tip; Tip null = sphere on Bone
        public float Radius;             // fraction of the Bone -> Tip length (sphere: of the Bone -> parent length)
        public ColliderSpec(string name, string bone, string tip, float radius) { Name = name; Bone = bone; Tip = tip; Radius = radius; }
    }

    public enum ChainKind { Hair, Cape, Skirt, Sash, Tail, Ears, Chain, Pouch, Banner, SoftWings }

    // Collider groups a spring chain kind collides with (feat/physics-standard, Core/Rig/RigChains.cs).
    [System.Flags]
    public enum BodyGroup { None = 0, Head = 1, Neck = 2, Torso = 4, Hips = 8, Arms = 16, Forearms = 32, Thighs = 64, Calves = 128, Extra = 256, Ground = 512, All = 1023 }

    public sealed class ChainSpec
    {
        public ChainKind Kind;
        public string[] Bones;           // root first; a leaf's tip is TipLength along its bone (model metres)
        public float Stiffness = 1.2f, Drag = 0.4f, Gravity = 0f, Radius = 0.03f, TipLength = 0.25f;
    }

    public enum RigidKind { Weapon, Shield, Headgear }

    public sealed class RigidSpec
    {
        public RigidKind Kind; public string Bone;
        // Aim: the hero's own moves aim this weapon by turning the hand; on the library path the hand takes the raw clip's
        // turn after the muscle pose (Core.WeaponHands, lesson L439). Off for heroes approved on the muscle-only aim.
        public bool Aim;
        public RigidSpec(RigidKind kind, string bone, bool aim = false) { Kind = kind; Bone = bone; Aim = aim; }
    }

    // A named attachment point on a bone (weapons, shields, back gear, headgear): offset in model metres along the model axes
    // (glTFast space: X mirrored from glTF), plus the grip pose a held item asks of that hand.
    public sealed class SocketSpec
    {
        public string Name, Bone; public float X, Y, Z;
        public SocketSpec(string name, string bone, float x = 0, float y = 0, float z = 0) { Name = name; Bone = bone; X = x; Y = y; Z = z; }
    }
    public enum GripPose { Fist, OneHandSword, TwoHandHaft, Staff, Bow, OpenCast }

    public static class RigPhysics
    {
        // Standard sockets on every library rig (sockets plan, SKELETON_LIBRARY.md 3.2).
        public static readonly SocketSpec[] StandardSockets =
        {
            new SocketSpec("hand_r", "hand_r"), new SocketSpec("hand_l", "hand_l"),
            new SocketSpec("back", "spine_03", 0, 0.05f, -0.16f), new SocketSpec("hip_l", "pelvis", -0.17f, 0, 0), new SocketSpec("hip_r", "pelvis", 0.17f, 0, 0),
            new SocketSpec("shield_arm", "lowerarm_l", 0, 0.12f, 0), new SocketSpec("head_top", "Head", 0, 0.2f, 0),
        };

        // The standard body set: head, neck, chest, spine, hips, upper and lower arms, thighs, calves.
        public static List<ColliderSpec> BodySet(SkeletonKind k)
        {
            var o = new List<ColliderSpec>
            {
                new ColliderSpec("head", "Head", null, 1.1f),
                new ColliderSpec("neck", "neck_01", "Head", 0.45f),
                new ColliderSpec("chest", "spine_03", "neck_01", 0.8f),
                new ColliderSpec("spine", "spine_01", "spine_03", 0.6f),
                new ColliderSpec("hips", "pelvis", "spine_01", 1.3f),
            };
            foreach (var s in new[] { "l", "r" })
            {
                o.Add(new ColliderSpec("upperarm_" + s, "upperarm_" + s, "lowerarm_" + s, 0.2f));
                o.Add(new ColliderSpec("lowerarm_" + s, "lowerarm_" + s, "hand_" + s, 0.17f));
                o.Add(new ColliderSpec("thigh_" + s, "thigh_" + s, "calf_" + s, 0.22f));
                // a digitigrade calf ends at the hock (the metatarsal), a plantigrade one at the ankle
                o.Add(new ColliderSpec("calf_" + s, "calf_" + s, k == SkeletonKind.BipedDigitigrade ? "meta_" + s : "foot_" + s, 0.17f));
            }
            return o;
        }

        // Girth per skeleton (times the hero's own GaitAmount-independent Girth): a brute is broad.
        // Ground clamp (RigProfile.GroundClamp): which body colliders may not go below the floor (the trunk, head and arms;
        // not the legs, whose knees and feet are meant to touch it) and how far the hips are lifted for the lowest of them.
        public static bool ClampsGround(string colliderName) => (Group(colliderName) & (BodyGroup.Head | BodyGroup.Neck | BodyGroup.Torso | BodyGroup.Hips | BodyGroup.Arms | BodyGroup.Forearms)) != 0;
        public static bool ClampsTrunk(string colliderName) => (Group(colliderName) & (BodyGroup.Head | BodyGroup.Neck | BodyGroup.Torso | BodyGroup.Hips)) != 0;
        // RigProfile.ClampLying: the lift grows with how far the trunk itself is under (three times as fast, up to the full lift), so a
        // kneel with a low arm lifts nothing and a fall has no jump in it. faceUp: 1 lying on the back, 0 face down (ClampFaceUp).
        public static float LyingLift(float lowestBottom, float lowestTrunk, float faceUp = 1f) => System.Math.Min(GroundLift(lowestBottom), 3f * GroundLift(lowestTrunk)) * System.Math.Max(0f, System.Math.Min(1f, faceUp));
        public static float GroundLift(float lowestBottom) => lowestBottom < 0f && lowestBottom > -2f ? -lowestBottom : 0f;
        // Foot plant (RigProfile.FootDrop): the lift that puts the lower sole on the floor; never down (a stride or a jump keeps
        // its air), at most 40 cm (a lying body is the trunk clamp's job), and the larger of this and the trunk lift is used
        public static float FootLift(float lowestSole) => lowestSole < 0f && lowestSole > -0.4f ? -lowestSole : 0f;

        public static float SkeletonGirth(SkeletonKind k) => k == SkeletonKind.Brute ? 1.45f : 1f;

        // The library's own size of a body collider: fraction x bone length x girth, never the measured data. The per-move
        // check (ShotsMode.MoveChecks, SBMOVE intersect) measures motion with it, so its numbers and the 8 cm limit do not
        // move when the cloth colliders are re-measured or padded (run 233: measured sizes added 2.7-5.9 cm, motion unchanged).
        public static float StandardRadius(ColliderSpec c, float len, float girth) => c.Radius * len * girth;

        // --- feat/physics-standard additions (compatible: library rigs without measured data behave as before) ---
        // Measured radii (metres, model space) per hero and collider name, from blenderforge/physics_classify.py
        // (generated BodyColliderData.cs). When a hero has a line, BodyPhysics uses it instead of fraction x length x
        // girth, so the colliders follow that hero's own mesh girth (a lean elf, a broad dwarf in plate).
        public static float Radius(string heroId, ColliderSpec c, float len, float girth)
        {
            float fallback = StandardRadius(c, len, girth);
            if (heroId != null && BodyColliderData.ById.TryGetValue(heroId, out var r))
            {
                int i = BodyColliderData.Names.IndexOf(c.Name);
                if (i >= 0 && i < r.Length && r[i] > 0) return r[i];
            }
            return fallback;
        }

        // Bone length a collider's radius fraction is taken of (BodyPhysics' rule: Bone -> Tip, a sphere Bone -> parent).
        public static float RefLength(ColliderSpec c, System.Func<string, SVec?> pos, string parentOfBone)
        {
            var a = pos(c.Bone); var b = pos(c.Tip ?? parentOfBone);
            return a.HasValue && b.HasValue ? (a.Value - b.Value).Length : 0.1f;
        }

        // Which group a body collider belongs to (spring chains collide with groups, Core/Rig/RigChains.cs).
        public static BodyGroup Group(string colliderName)
        {
            if (colliderName == null) return BodyGroup.None;
            if (colliderName == "head") return BodyGroup.Head;
            if (colliderName == "neck") return BodyGroup.Neck;
            if (colliderName == "chest" || colliderName == "spine") return BodyGroup.Torso;
            if (colliderName == "hips") return BodyGroup.Hips;
            if (colliderName.StartsWith("upperarm")) return BodyGroup.Arms;
            if (colliderName.StartsWith("lowerarm")) return BodyGroup.Forearms;
            if (colliderName.StartsWith("thigh")) return BodyGroup.Thighs;
            if (colliderName.StartsWith("calf")) return BodyGroup.Calves;
            return BodyGroup.Extra;
        }

        public static readonly string[] ChainKindsThatMove = { "hair/braids", "capes", "skirts", "sashes", "tails", "ears", "chains", "pouches", "banners", "soft wings" };
    }
}
