// Small corrections to the shared death clip (2026-12-11) and the defeat slump (2026-12-11, real build 48842626843). Death01 was made for a bare body with empty hands: Odo's club went
// up to 18 cm into him as he fell, and Morwenna's crown, which stands behind her head, ended on its edge 18 cm into the floor.
// A listed bone turns by a set angle over a part of the clip, on top of what the clip gives it. Client/FallPoseRig.cs moves the
// bone; Tools~/models/tear_check.mjs reads this table and poses the same, so every offline check sees it.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // Axis: the bone's own space as the GLB has it (glTF, not Unity). In From..Full the turn grows, in Back..Gone it goes away
    // again (share of the clip; 2 = it stays). Clip: the clips the turn belongs to, by the start of their name ("Death" = every
    // death clip). Turns on one bone multiply, so a second turn can add to the first later in the clip.
    public sealed class FallTurn
    {
        public readonly string Hero, Bone, Clip; public readonly float X, Y, Z, Degrees, From, Full, Back, Gone;
        public FallTurn(string hero, string bone, float x, float y, float z, float degrees, float from, float full, float back, float gone, string clip = "Death")
        { Hero = hero; Bone = bone; X = x; Y = y; Z = z; Degrees = degrees; From = from; Full = full; Back = back; Gone = gone; Clip = clip; }

        public float Weight(float u) => FallPose.Smooth(From, Full, u) * (1f - FallPose.Smooth(Back, Gone, u));
        public bool Covers(string clip) => clip != null && clip.StartsWith(Clip, StringComparison.Ordinal);
    }

    public static class FallPose
    {
        public static readonly FallTurn[] Turns =
        {
            // shoulder, elbow and wrist each give a little, so the club swings down his side instead of through his belly and hood
            // (at least 2 cm clear on every frame; it was 13 to 18 cm inside him for the first third of the fall)
            new FallTurn("odo", "upperarm_r", -0.85f, 0.4623f, 0.2526f, 8.5f, 0f, 0f, 0.36f, 0.50f),
            new FallTurn("odo", "lowerarm_r", -0.7594f, 0.2998f, -0.5774f, 12.9f, 0f, 0f, 0.36f, 0.50f),
            new FallTurn("odo", "hand_r", -0.8796f, 0.4567f, -0.1334f, 16.2f, 0f, 0f, 0.36f, 0.50f),
            // the crown tips off her head and lies flat on the floor (its own bone and these numbers: blenderforge/own_bone.py)
            new FallTurn("morwenna", "crown", -0.9742f, -0.1f, 0.2022f, 80.2f, 0.40f, 0.52f, 2f, 2f),
            // Defeat_Slump (arena losses): the clip kneels with the right hand low, then lays the body on its stomach with that arm
            // straight down at the side, so a long prop stood 0.3 m into the floor in the kneel and 1 to 1.3 m once he lay down
            // (club and poker gone in real build 48842626843). The wrist lifts the prop in the kneel, then turns it forward
            // along the floor with the tip resting on it (the hips are lifted by the ground clamp, RigProfiles.GroundPad).
            new FallTurn("odo", "hand_r", 0.99f, 0.05f, -0.1f, 22f, 0.12f, 0.22f, 2f, 2f, "Defeat_Slump"),
            new FallTurn("odo", "hand_r", 0.99f, 0.05f, -0.1f, 56f, 0.52f, 0.66f, 2f, 2f, "Defeat_Slump"),
            new FallTurn("obrecht", "hand_r", 0.995f, 0.05f, 0f, 34f, 0.12f, 0.22f, 2f, 2f, "Defeat_Slump"),
            new FallTurn("obrecht", "hand_r", 0.995f, 0.05f, 0f, 63f, 0.52f, 0.66f, 2f, 2f, "Defeat_Slump"),
        };

        public static bool InScope(string clip) => clip != null && clip.StartsWith("Death", StringComparison.Ordinal);
        public static bool InScope(string hero, string clip) { foreach (var t in Of(hero)) if (t.Covers(clip)) return true; return false; }
        public static float Smooth(float a, float b, float x) { if (b <= a) return x >= a ? 1f : 0f; float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return t * t * (3f - 2f * t); }
        public static IEnumerable<FallTurn> Of(string hero) { foreach (var t in Turns) if (t.Hero == hero) yield return t; }

        // The turn at this weight as a rotation in Unity's space: the glTF importer mirrors x, so a rotation keeps x and w and loses the sign of y and z.
        public static SQuat Rotation(FallTurn t, float weight)
        {
            double a = t.Degrees * weight * Math.PI / 360.0, l = Math.Sqrt(t.X * t.X + t.Y * t.Y + t.Z * t.Z), s = Math.Sin(a) / l;
            return new SQuat((float)(t.X * s), (float)(-t.Y * s), (float)(-t.Z * s), (float)Math.Cos(a));
        }
    }
}
