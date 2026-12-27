// The home town (docs/sigilbound/art/TOWN.md): which building stands for which menu, where it stands, and the camera that
// looks down on it. unity/Tools~/scenery/make_town.py reads the Places table below, so the baked town and the taps on it
// can't drift apart (TownTests compares them). Metres; +Z is away from the camera; a building's front faces -Z.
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

        // Read by make_town.py: keep one place per line, plain numbers.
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

        // The camera: high and steep with a long lens, so the town reads like a table model and nothing near looks huge.
        public const float Pitch = 47f, Fov = 26f;
        // What must stay on screen, whatever its shape: every place's foot, sides and roof (the gate's towers may touch the bar).
        public static List<V3> MustSee()
        {
            var l = new List<V3>();
            foreach (var p in Places)
            {
                l.Add(new V3(p.X - p.HalfW, 0, p.Z - p.Foot)); l.Add(new V3(p.X + p.HalfW, 0, p.Z - p.Foot));
                l.Add(new V3(p.X, p.Top * 0.8, p.Z));
            }
            return l;
        }

        // The team stands on the sigil in the middle of the square, a little larger than life so they read from up here.
        public const float HeroScale = 1.6f, SquareX = 0.8f, SquareZ = -3.0f;
        public static (float x, float z) HeroSpot(int i, int count)
        {
            float mid = (count - 1) / 2f;
            return (SquareX + (i - mid) * 1.9f, SquareZ - (i % 2) * 0.9f + 0.2f);
        }

        // Which clothes the town wears: Krampus walks all December.
        public static string Season(DateTime now) => now.Month == 12 ? "krampus" : "";
    }
}
