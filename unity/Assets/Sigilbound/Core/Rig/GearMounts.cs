// Gear mount sockets (CAPE_STANDARD.md section 9; the owner's ArmorMountGenerator, 2026-12-13): named sockets on fixed bones,
// with fallback bones, so every hero has the same anchors for worn gear: the cape hangs from Mount_Cape_Clasp (rigid on its
// bone, the collar line anchored there), and the same sockets carry pauldrons, belts, tassets, forearm guards and gear worn on
// the back. Offsets are in glTF model axes (metres, +Y up, -Z back, +X the hero's left; the game mirrors x as glTFast does) at the bind pose; the game turns them
// into the bone's local space when it makes the socket (Client/SpringBones.Init), and never moves a socket that is already there
// (a hand-tuned one stays). The owner's Godot bones map onto ours: UpperChest = spine_03 (ours sits about 10 cm lower, so the
// clasp's height offset is 0.18, not 0.08: it lands at the shoulder line), Shoulder = clavicle, UpperLeg = thigh (pelvis for a hero
// with no legs: Vessa), LowerArm = lowerarm.
namespace Sigilbound.Core
{
    public static class GearMounts
    {
        public readonly struct Socket
        {
            public readonly string Name; public readonly string[] Bones; public readonly float X, Y, Z, RotZ;
            public Socket(string name, string[] bones, float x, float y, float z, float rotZ = 0f) { Name = name; Bones = bones; X = x; Y = y; Z = z; RotZ = rotZ; }
        }

        public static readonly Socket[] All =
        {
            new Socket("Mount_Cape_Clasp", new[] { "spine_03", "spine_02" }, 0f, 0.18f, -0.09f),
            new Socket("Mount_Back_Gear", new[] { "spine_03", "spine_02" }, 0f, 0.07f, -0.14f),
            new Socket("Mount_Pauldron_L", new[] { "clavicle_l", "upperarm_l" }, 0.06f, 0.04f, 0f),
            new Socket("Mount_Pauldron_R", new[] { "clavicle_r", "upperarm_r" }, -0.06f, 0.04f, 0f),
            new Socket("Mount_Belt", new[] { "pelvis" }, 0f, 0f, 0f),
            new Socket("Mount_Tasset_L", new[] { "thigh_l", "pelvis" }, 0.05f, 0f, 0f, -10f),
            new Socket("Mount_Tasset_R", new[] { "thigh_r", "pelvis" }, -0.05f, 0f, 0f, 10f),
            new Socket("Mount_Forearm_L", new[] { "lowerarm_l" }, 0f, 0.12f, -0.04f),
            new Socket("Mount_Forearm_R", new[] { "lowerarm_r" }, 0f, 0.12f, -0.04f),
        };

        // The bone a socket goes on: its first bone the model has, else null.
        public static string BoneOf(Socket s, System.Func<string, bool> has)
        {
            foreach (var b in s.Bones) if (has(b)) return b;
            return null;
        }
    }
}
