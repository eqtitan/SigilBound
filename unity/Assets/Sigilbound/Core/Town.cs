// The home town (docs/sigilbound/art/TOWN.md): which building stands for which menu, where it stands, and the camera that
// looks down on it. unity/Tools~/scenery/town_layout.py reads the Places table below, so the picture and the taps on it can't
// drift apart: render the picture again after moving a place. Metres; +Z is away from the camera; a building's front faces -Z.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public sealed class TownPlace
    {
        public string Id;
        public float X, Z, Yaw, Scale;
        public float Foot;    // metres in front of (X, Z) where the name plate hangs
        public float HalfW;   // half the width a tap may land on, metres
        public float Top;     // how high the building stands, metres
    }

    public static class Town
    {
        static TownPlace P(string id, float x, float z, float yaw, float scale, float foot, float halfW, float top) =>
            new TownPlace { Id = id, X = x, Z = z, Yaw = yaw, Scale = scale, Foot = foot, HalfW = halfW, Top = top };

        // Read by town_layout.py: keep one place per line, plain numbers.
        public static readonly TownPlace[] Places =
        {
            P("battle", 0.6f, 11.8f, 0f, 1.0f, 1.9f, 3.4f, 9.0f),
            P("summon", -11.0f, 6.2f, 10f, 0.98f, 4.2f, 3.6f, 5.6f),
            P("heroes", 11.4f, 8.6f, -8f, 0.98f, 3.4f, 3.9f, 6.6f),
            P("trials", 18.6f, 1.8f, -14f, 0.84f, 2.7f, 2.0f, 9.6f),
            P("news", -19.0f, 0.4f, 20f, 0.98f, 2.5f, 1.7f, 5.4f),
            P("market", -10.4f, -2.6f, 8f, 1.0f, 2.7f, 3.4f, 3.2f),
            P("achievements", 0.4f, 3.6f, 0f, 0.86f, 2.0f, 1.6f, 4.9f),
            P("calendar", 7.0f, 3.9f, -12f, 1.0f, 1.9f, 1.5f, 3.6f),
            P("titan", 10.2f, -1.7f, -8f, 1.0f, 2.5f, 2.6f, 4.9f),
            P("quests", -4.2f, -4.8f, 10f, 1.1f, 1.1f, 1.7f, 3.2f),
            P("help", -16.6f, -5.4f, 8f, 1.1f, 1.0f, 1.1f, 3.1f),
        };
        public static TownPlace Find(string id) => Array.Find(Places, p => p.Id == id);

        // The camera that took the town's picture (town_render.py uses the same numbers) and that looks at it in the game. It
        // never moves; a screen's shape only opens or closes the lens, so every building lies where the picture has it.
        public const float Pitch = 41f, EyeX = -0.2f, EyeY = 33.459f, EyeZ = -33.890f;
        public const float TanWide = 0.500207f;   // half the picture's width, a metre from the lens
        // The lens, degrees from top to bottom: the town is always as wide as the screen.
        public static float Fov(float aspect) => (float)(2 * Math.Atan(TanWide / Math.Max(0.5f, aspect)) * 180 / Math.PI);
        // Where a point of the town lies on a screen of this shape: 0..1 from the left and from the top.
        public static (float x, float y) OnScreen(float x, float y, float z, float aspect)
        {
            double a = Pitch * Math.PI / 180, dx = x - EyeX, dy = y - EyeY, dz = z - EyeZ, w = -dy * Math.Sin(a) + dz * Math.Cos(a), u = dy * Math.Cos(a) + dz * Math.Sin(a);
            return ((float)(0.5 + dx / w / TanWide / 2), (float)(0.5 - u / w / (TanWide / aspect) / 2));
        }

        // The trail of light from the team to a place: a curve over the stones, leaving the square on the place's side.
        public static (float x, float z)[] TrailTo(TownPlace p)
        {
            float ex = p.X, ez = p.Z - p.Foot - 0.4f; bool up = ez > SquareZ + 2; float side = Math.Sign(ex - SquareX);
            if (up && Math.Abs(ex - SquareX) < 4) { float bow = 3.4f; return new[] { (SquareX + 1.6f, SquareZ + 1.6f), (SquareX + bow, SquareZ + 4f), (SquareX + bow, ez - 2.5f), (ex + 0.6f, ez) }; }   // round the statue
            return up ? new[] { (SquareX + side * 2.4f, SquareZ + 1.4f), (SquareX + side * 5f, SquareZ + 2.6f), (ex - side * 3f, ez - 1.6f), (ex, ez) }
                      : new[] { (SquareX + side * 2.2f, SquareZ - 3.2f), (SquareX + side * 4.2f, SquareZ - 5.0f), (ex - side * 3f, ez - 2.4f), (ex - side * 0.6f, ez + 0.3f) };
        }
        public static (float x, float z) Along((float x, float z)[] c, float t)
        {
            float s = 1 - t, a = s * s * s, b = 3 * s * s * t, d = 3 * s * t * t, e = t * t * t;
            return (a * c[0].x + b * c[1].x + d * c[2].x + e * c[3].x, a * c[0].z + b * c[1].z + d * c[2].z + e * c[3].z);
        }

        // The team stands on the sigil in the middle of the square, a little larger than life so they read from up here.
        public const float HeroScale = 1.6f, SquareX = 0.8f, SquareZ = -3.0f;
        public static (float x, float z) HeroSpot(int i, int count)
        {
            float mid = (count - 1) / 2f;
            return (SquareX + 0.35f + (i - mid) * 1.85f, SquareZ - 1.5f - (i % 2) * 0.8f);
        }

        // Which clothes the town wears: Krampus walks all December.
        public static string Season(DateTime now) => now.Month == 12 ? "krampus" : "";
    }
}
