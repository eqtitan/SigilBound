// Arena life: the small creatures of each land (first built for six lands in #118; now all seventeen). Birds that peck at the
// lane's edge and scatter when a blow lands near them, gulls and hawks that glide low over the field with their shadow under
// them, butterflies, crabs, frogs, lizards. Plain rules, so Tests~/ArenaLifeTests checks them for every stage:
//   - at most PerfBudgets.CreatureCap creatures (Low has none), all of them drawn as one mesh in one draw (Client/ArenaLifeView);
//   - on screen in the default battle view at every aspect it can be, never on the lane, in the water or under a placed piece;
//   - the same stage always gets the same creatures.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public enum CritterKind { Songbird, Crow, Gull, Hawk, Bat, Butterfly, Moth, Dragonfly, Crab, Frog, Lizard, Salamander }
    // How a creature lives: on the ground and up when startled, gliding round, fluttering about, or crawling.
    public enum CritterWay { Perch, Glide, Flutter, Crawl }

    public struct CritterSpot { public CritterKind Kind; public CritterWay Way; public float X, Y, Z, Range, Phase; }

    public static class ArenaLife
    {
        // Per land, most telling first: Medium shows the first two, High four, Ultra six. Glide: true = overhead, else its own way.
        static readonly Dictionary<string, (CritterKind kind, bool glide)[]> Lands = new Dictionary<string, (CritterKind, bool)[]>
        {
            ["dusk forest"] = new[] { (CritterKind.Songbird, false), (CritterKind.Songbird, false), (CritterKind.Crow, true), (CritterKind.Songbird, false), (CritterKind.Butterfly, false), (CritterKind.Butterfly, false) },
            ["teal shore"] = new[] { (CritterKind.Gull, true), (CritterKind.Crab, false), (CritterKind.Gull, false), (CritterKind.Crab, false), (CritterKind.Gull, true), (CritterKind.Crab, false) },
            ["red badlands"] = new[] { (CritterKind.Lizard, false), (CritterKind.Hawk, true), (CritterKind.Lizard, false), (CritterKind.Crow, false), (CritterKind.Crow, false), (CritterKind.Lizard, false) },
            ["green marsh"] = new[] { (CritterKind.Frog, false), (CritterKind.Dragonfly, false), (CritterKind.Frog, false), (CritterKind.Dragonfly, false), (CritterKind.Songbird, false), (CritterKind.Frog, false) },
            ["gold ruins"] = new[] { (CritterKind.Songbird, false), (CritterKind.Songbird, false), (CritterKind.Butterfly, false), (CritterKind.Lizard, false), (CritterKind.Hawk, true), (CritterKind.Songbird, false) },
            ["blossom forest"] = new[] { (CritterKind.Butterfly, false), (CritterKind.Songbird, false), (CritterKind.Butterfly, false), (CritterKind.Songbird, false), (CritterKind.Butterfly, false), (CritterKind.Songbird, false) },
            ["moonlit shore"] = new[] { (CritterKind.Crab, false), (CritterKind.Gull, true), (CritterKind.Crab, false), (CritterKind.Moth, false), (CritterKind.Crab, false), (CritterKind.Gull, false) },
            ["amethyst badlands"] = new[] { (CritterKind.Bat, true), (CritterKind.Lizard, false), (CritterKind.Moth, false), (CritterKind.Bat, true), (CritterKind.Lizard, false), (CritterKind.Moth, false) },
            ["glow marsh"] = new[] { (CritterKind.Moth, false), (CritterKind.Frog, false), (CritterKind.Moth, false), (CritterKind.Frog, false), (CritterKind.Moth, false), (CritterKind.Moth, false) },
            ["burning ruins"] = new[] { (CritterKind.Salamander, false), (CritterKind.Crow, true), (CritterKind.Salamander, false), (CritterKind.Crow, false), (CritterKind.Crow, false), (CritterKind.Salamander, false) },
            ["saltreach harbor"] = new[] { (CritterKind.Gull, false), (CritterKind.Gull, true), (CritterKind.Gull, false), (CritterKind.Crab, false), (CritterKind.Gull, true), (CritterKind.Crab, false) },
            ["black fens"] = new[] { (CritterKind.Frog, false), (CritterKind.Crow, false), (CritterKind.Moth, false), (CritterKind.Frog, false), (CritterKind.Crow, false), (CritterKind.Moth, false) },
            ["wraithmoor barrows"] = new[] { (CritterKind.Crow, false), (CritterKind.Crow, false), (CritterKind.Crow, true), (CritterKind.Crow, false), (CritterKind.Bat, true), (CritterKind.Crow, false) },
            ["ember groves"] = new[] { (CritterKind.Salamander, false), (CritterKind.Crow, false), (CritterKind.Salamander, false), (CritterKind.Crow, true), (CritterKind.Salamander, false), (CritterKind.Crow, false) },
            ["storm coast"] = new[] { (CritterKind.Gull, true), (CritterKind.Crab, false), (CritterKind.Gull, true), (CritterKind.Gull, false), (CritterKind.Crab, false), (CritterKind.Crab, false) },
            ["glass desert"] = new[] { (CritterKind.Lizard, false), (CritterKind.Hawk, true), (CritterKind.Lizard, false), (CritterKind.Lizard, false), (CritterKind.Moth, false), (CritterKind.Lizard, false) },
            ["stormcrown crag"] = new[] { (CritterKind.Crow, false), (CritterKind.Hawk, true), (CritterKind.Crow, false), (CritterKind.Butterfly, false), (CritterKind.Crow, false), (CritterKind.Butterfly, false) },
        };
        public static bool Has(Biome b) => b != null && Lands.ContainsKey(b.Name);

        public static CritterWay WayOf(CritterKind k, bool glide = false) => glide ? CritterWay.Glide
            : k == CritterKind.Butterfly || k == CritterKind.Moth || k == CritterKind.Dragonfly ? CritterWay.Flutter
            : k == CritterKind.Songbird || k == CritterKind.Crow || k == CritterKind.Gull || k == CritterKind.Hawk || k == CritterKind.Bat ? CritterWay.Perch : CritterWay.Crawl;

        // After dark the day's singers and butterflies are asleep: bats and moths take their places.
        public static CritterKind AtNight(CritterKind k) => k == CritterKind.Songbird || k == CritterKind.Butterfly || k == CritterKind.Dragonfly ? CritterKind.Moth : k == CritterKind.Hawk ? CritterKind.Bat : k;

        public const double GlideLo = 2.6, GlideHi = 3.8;   // metres over the ground: under the camera, over the heroes' heads
        const double Edge = 0.86;                           // of the screen's half: in the picture, not cut by its side

        public static List<CritterSpot> Critters(SceneLayout L)
        {
            var l = new List<CritterSpot>();
            if (L == null || L.Titan || L.Biome == null || !Lands.TryGetValue(L.Biome.Name, out var land)) return l;
            int cap = Math.Min(land.Length, PerfBudgets.CreatureCap[Math.Max(0, Math.Min(3, L.Tier))]);
            bool night = L.Light != null && L.Light.Night;
            var views = new List<CamView>(); foreach (var a in SceneCameras.Aspects) views.Add(BattleLayout.View(BattleLayout.DefaultCamera, a, false));
            for (int i = 0; i < cap; i++)
            {
                // its own stream per place in the list: a higher setting only adds creatures, the first ones stay where they were
                var rng = new Rng(L.Seed * 40503u + 91u + (uint)i * 7919u);
                for (int k = 0; k < 5; k++) rng.Next();
                var (kind, glide) = land[i]; if (night) kind = AtNight(kind);
                var way = WayOf(kind, glide && WayOf(kind) == CritterWay.Perch);
                if (kind == CritterKind.Bat) way = CritterWay.Glide;
                for (int tries = 0; tries < 160; tries++)
                {
                    double x, z, y, range, reach;
                    if (way == CritterWay.Glide)
                    {
                        // a ring over the far half and the sides of the field; its shadow crosses the ground
                        x = rng.Range(-6, 6); z = rng.Range(6.5, 9.5); range = rng.Range(2.6, 4.2); reach = 0;
                        y = L.Height((float)x, (float)z) + rng.Range(GlideLo, GlideHi);
                    }
                    else
                    {
                        x = rng.Range(-11, 11); z = rng.Range(-3, 10.5);
                        range = way == CritterWay.Flutter ? 0.8 : way == CritterWay.Perch ? 0.35 : 0.5; reach = range + 0.15;
                        if (!Free(L, x, z, reach)) continue;
                        y = L.Height((float)x, (float)z) + (way == CritterWay.Flutter ? rng.Range(0.5, 1.2) : 0);
                    }
                    // near the end of its patience a phone held upright (the narrow view) may miss it
                    int need = tries < 110 ? 3 : 2, seen = 0;
                    foreach (var v in views) if (OnScreen(v, SceneCameras.Aspects[views.IndexOf(v)], new V3(x, y, z))) seen++;
                    if (seen < need) continue;
                    bool close = false;
                    foreach (var o in l) if (o.Way != CritterWay.Glide && way != CritterWay.Glide && (o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z) < 0.64) close = true;
                    if (close) continue;
                    l.Add(new CritterSpot { Kind = kind, Way = way, X = (float)x, Y = (float)y, Z = (float)z, Range = (float)range, Phase = (float)rng.Range(0, 100) });
                    break;
                }
            }
            return l;
        }

        public static bool OnScreen(CamView v, double aspect, V3 p)
        {
            var q = BattleLayout.ProjectTo(v.Eye, v.Target, v.Fov, aspect, p);
            return q != null && Math.Abs(q.Value.x) < Edge && q.Value.y > -0.8 && q.Value.y < 0.8;   // clear of the command bar and the turn order
        }

        // Clear of the lane, the water, the world's edge and every placed piece's foot.
        public static bool Free(SceneLayout L, double x, double z, double r)
        {
            if (SceneCameras.InLane(x, z, r)) return false;
            if (L.WaterZ > 0 && z + r > L.WaterZ - 0.4) return false;
            foreach (var p in L.Items)
            {
                if (p.Layer == Layer.Tuft) continue;
                double d2 = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z), rr = p.R + r;
                if (d2 < rr * rr) return false;
            }
            return true;
        }

        // A startled bird (seconds since the blow): up and away on a curve, gone, then back to its place.
        public const double StartleReach = 9.0, FlyOff = 2.2, StayAway = 9.0, FlyBack = 2.6;
        // 0 on the ground, 1 gone. rising: on the way out (else coming back).
        public static double Away(double since, out bool rising)
        {
            rising = since < FlyOff + StayAway;
            if (since < 0) return 0;
            if (since < FlyOff) return since / FlyOff;
            if (since < FlyOff + StayAway) return 1;
            double back = (since - FlyOff - StayAway) / FlyBack;
            return back >= 1 ? 0 : 1 - back;
        }

        // The clouds' shadows drifting over the ground (SigilScenery _SBCloud): how much of the light they take, by the stage's light.
        public static double CloudShade(SceneLight l, bool titan, bool still) => titan || still || l == null ? 0 : l.Night ? 0.2 : 0.36;
    }
}
