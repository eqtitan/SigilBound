// Gear mount sockets (CAPE_STANDARD.md section 9; the owner's ArmorMountGenerator and unity-gear-physics skill, 2026-12-13):
// named sockets on fixed bones, with fallback bones, so every hero has the same anchors for worn gear. The cape's collar line
// hangs rigid from Mount_Cape_Clasp_Center; the same sockets carry pauldrons, belts, tassets, forearm guards, gear worn on the
// back, hoods, and the specialised cape anchors (dual clavicle clasps, gorget, spine tether, belt loop).
// Socket names are the skill's (.claude/skills/unity-gear-physics); its Humanoid bones map onto ours by BoneAlias.
// Offsets are in glTF model axes (metres, +Y up, -Z back, +X the hero's left; the game mirrors x as glTFast does) at the bind
// pose; the game turns them into the bone's local space when it makes the socket (Client/SpringBones.MakeMounts) and never
// moves a socket that is already there (a hand-tuned one stays). Our spine_03 sits about 10 cm below the skill's UpperChest, so
// the sockets on it carry +0.10 m of height over the skill's numbers (the clasp lands on the shoulder line).
// Body archetypes (the skill's archetype-mounting-maps): Standard, Stout, HeavyBrute, Tailed; ArchetypeOf picks one from the
// rig (RigProfiles skeleton, tail chains, shoulder span), and For gives a socket's offset for it.
using System;

namespace Sigilbound.Core
{
    public enum GearArchetype { Standard, Stout, HeavyBrute, Tailed }

    public static class GearMounts
    {
        public readonly struct Socket
        {
            public readonly string Name; public readonly string[] Bones; public readonly float X, Y, Z, RotX, RotZ; public readonly bool Cape;
            public Socket(string name, string[] bones, float x, float y, float z, float rotZ = 0f, float rotX = 0f, bool cape = false)
            { Name = name; Bones = bones; X = x; Y = y; Z = z; RotZ = rotZ; RotX = rotX; Cape = cape; }
            public Socket With(float x, float y, float z, float rotX = 0f) => new Socket(Name, Bones, x, y, z, RotZ, rotX, Cape);
        }

        // gap between a collar mount and the armour or body under it (skill: 1.5-2.5 cm, so the collar never sinks into the
        // gorget or backplate); cape_sheet.py hangs the sheet's top line this far off whatever is there
        public const float ArmourStandoff = 0.025f;

        static readonly string[] UpperChest = { "spine_03", "spine_02" };
        public static readonly Socket[] All =
        {
            // core collar and armour mounts (Standard archetype)
            new Socket("Mount_Cape_Clasp_Center", UpperChest, 0f, 0.18f, -0.09f, cape: true),
            new Socket("Mount_Back_Gear", UpperChest, 0f, 0.07f, -0.14f),
            new Socket("Mount_Pauldron_L", new[] { "clavicle_l", "upperarm_l" }, 0.06f, 0.04f, 0f),
            new Socket("Mount_Pauldron_R", new[] { "clavicle_r", "upperarm_r" }, -0.06f, 0.04f, 0f),
            new Socket("Mount_Belt", new[] { "pelvis" }, 0f, 0f, 0f),
            new Socket("Mount_Tasset_L", new[] { "thigh_l", "pelvis" }, 0.05f, 0f, 0f, -10f),
            new Socket("Mount_Tasset_R", new[] { "thigh_r", "pelvis" }, -0.05f, 0f, 0f, 10f),
            new Socket("Mount_Forearm_L", new[] { "lowerarm_l" }, 0f, 0.12f, -0.04f),
            new Socket("Mount_Forearm_R", new[] { "lowerarm_r" }, 0f, 0.12f, -0.04f),
            // specialised cape and hood sockets
            new Socket("Mount_Cape_Clasp_L", new[] { "clavicle_l", "spine_03" }, 0.03f, 0.05f, -0.04f, cape: true),   // dual clavicle clasps: wide heavy cloaks
            new Socket("Mount_Cape_Clasp_R", new[] { "clavicle_r", "spine_03" }, -0.03f, 0.05f, -0.04f, cape: true),
            new Socket("Mount_Cape_Gorget_Front", UpperChest, 0f, 0.17f, 0.09f, cape: true),   // throat notch: cowls, wraps, circular cloaks
            new Socket("Mount_Cape_Spine_Tether", new[] { "spine_02", "spine_03" }, 0f, 0.02f, -0.11f, cape: true),   // anti-flap: holds the upper-mid back
            new Socket("Mount_Cape_Belt_Loop", new[] { "pelvis" }, 0f, 0.02f, -0.11f, cape: true),   // waist retention for long cloaks
            new Socket("Mount_Hood_Base", UpperChest, 0f, 0.19f, -0.08f, cape: true),   // hood down
            new Socket("Mount_Hood_Head", new[] { "Head", "head", "neck_01" }, 0f, 0.08f, 0f, cape: true),   // hood up
        };

        // the skill's Humanoid bones (Unity HumanBodyBones / Godot) -> ours
        public static readonly (string Humanoid, string Ours)[] BoneAlias =
        {
            ("UpperChest", "spine_03"), ("Chest", "spine_02"), ("Hips", "pelvis"), ("Neck", "neck_01"), ("Head", "Head"),
            ("LeftShoulder", "clavicle_l"), ("RightShoulder", "clavicle_r"), ("LeftUpperArm", "upperarm_l"), ("RightUpperArm", "upperarm_r"),
            ("LeftLowerArm", "lowerarm_l"), ("RightLowerArm", "lowerarm_r"), ("LeftUpperLeg", "thigh_l"), ("RightUpperLeg", "thigh_r"),
            ("Tail_01", "sb_30_0"), ("Tail_02", "sb_30_1"),
        };
        // older name of a socket -> its name now
        public static readonly (string Old, string Now)[] NameAlias = { ("Mount_Cape_Clasp", "Mount_Cape_Clasp_Center") };

        // The archetype from the rig: a brute skeleton (RigProfiles), then a tail (spring chains sb_30..34), then a stout build
        // (shoulder span, upperarm to upperarm, at least 0.45 of the head's height), else standard.
        public const float StoutSpan = 0.45f;
        public static GearArchetype ArchetypeOf(bool bruteSkeleton, bool tail, float shoulderSpan, float headY)
        {
            if (bruteSkeleton) return GearArchetype.HeavyBrute;
            if (tail) return GearArchetype.Tailed;
            if (headY > 0f && shoulderSpan / headY >= StoutSpan) return GearArchetype.Stout;
            return GearArchetype.Standard;
        }
        public static bool IsTailChain(string nodeName) =>
            nodeName.Length > 4 && nodeName.StartsWith("sb_3", StringComparison.Ordinal) && nodeName[4] >= '0' && nodeName[4] <= '4' && (nodeName.Length == 5 || nodeName[5] == '_');

        // a socket's offset for an archetype (the skill's maps, with our +0.10 m on spine_03)
        public static Socket For(Socket s, GearArchetype a)
        {
            switch (a)
            {
                case GearArchetype.Stout:   // wide traps, beard clearance: lower, closer collar; deeper back gear; wider pauldrons
                    if (s.Name == "Mount_Cape_Clasp_Center") return s.With(0f, 0.16f, -0.07f);
                    if (s.Name == "Mount_Back_Gear") return s.With(0f, 0.07f, -0.16f);
                    if (s.Name.StartsWith("Mount_Pauldron_", StringComparison.Ordinal)) return s.With(Math.Sign(s.X) * 0.085f, s.Y, s.Z);
                    break;
                case GearArchetype.HeavyBrute:   // hunched: the clasp higher, further back and pitched 15 degrees back over the hump
                    if (s.Name == "Mount_Cape_Clasp_Center") return s.With(0f, 0.20f, -0.12f, -15f);
                    if (s.Name == "Mount_Back_Gear") return s.With(0f, 0.08f, -0.18f);
                    if (s.Name.StartsWith("Mount_Pauldron_", StringComparison.Ordinal)) return s.With(Math.Sign(s.X) * 0.095f, s.Y, s.Z);
                    break;
                case GearArchetype.Tailed:   // horn and neck-ridge clearance; the belt on the pelvic crest above the tail root
                    if (s.Name == "Mount_Cape_Clasp_Center") return s.With(0f, 0.17f, -0.09f);
                    if (s.Name == "Mount_Belt") return s.With(0f, 0.05f, 0f);
                    break;
            }
            return s;
        }

        // The bone a socket goes on: its first bone the model has, else null.
        public static string BoneOf(Socket s, Func<string, bool> has)
        {
            foreach (var b in s.Bones) if (has(b)) return b;
            return null;
        }
    }
}
