// Small corrections to the shared death clip (2026-12-11). Death01 was made for a bare body with empty hands: Odo's club went
// up to 18 cm into him as he fell, and Morwenna's crown, which stands behind her head, ended on its edge 18 cm into the floor.
// A listed bone turns by a set angle over a part of the clip, on top of what the clip gives it. Client/FallPoseRig.cs moves the
// bone; Tools~/models/tear_check.mjs reads this table and poses the same, so every offline check sees it.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // Axis: the bone's own space as the GLB has it (glTF, not Unity). In From..Full the turn grows, in Back..Gone it goes away
    // again (share of the clip; 2 = it stays).
    public sealed class FallTurn
    {
        public readonly string Hero, Bone; public readonly float X, Y, Z, Degrees, From, Full, Back, Gone;
        public FallTurn(string hero, string bone, float x, float y, float z, float degrees, float from, float full, float back, float gone)
        { Hero = hero; Bone = bone; X = x; Y = y; Z = z; Degrees = degrees; From = from; Full = full; Back = back; Gone = gone; }

        public float Weight(float u) => FallPose.Smooth(From, Full, u) * (1f - FallPose.Smooth(Back, Gone, u));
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
        };

        public static bool InScope(string clip) => clip != null && clip.StartsWith("Death", StringComparison.Ordinal);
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
