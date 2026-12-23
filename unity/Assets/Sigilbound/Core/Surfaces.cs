// Which close-up surfaces each biome's ground and props wear (docs/sigilbound/art/SCENERY.md section 9). The painted ground
// and the props' colour ramp stay the colour of everything; these textures (Resources/Surfaces, authored at 2K by
// Tools~/scenery/surfaces.py) add what the paint cannot hold: relief, cracks, stones, bark, blades. Plain data, tested
// outside Unity; Client/SurfaceKit.cs loads and applies it, Client/Shaders/SigilScenery.shader draws it.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // One biome's ground: Base lies everywhere, Worn on the road and the trodden ring (the painted ground's alpha says where).
    public sealed class SurfaceSet
    {
        public string Base, Worn;                 // Resources/Surfaces names
        public float BaseTile = 3.2f, WornTile = 2.8f;   // metres one tile covers
        public float Relief = 1f;                 // how strongly the normals bend the light
        public float Wet;                         // 0 dry .. 1 standing water in the hollows
        public float Meadow;                      // grass clumps on the open ground: 0 none .. 1 lush
        public float MeadowHeight = 0.40f;        // metres
        public bool Blossom;                      // the canopies carry blossom twigs instead of leaves
    }

    public static class Surfaces
    {
        // Props pick their surface by material row (SceneryKit rows): the ramp's alpha carries the class / 4.
        public const int None = 0, Rock = 1, Stone = 2, Bark = 3, Wood = 4;
        public static readonly string[] PropTextures = { "rock", "stone", "bark", "wood" };
        // Metres one tile covers on props, by class (index 0 unused).
        public static readonly float[] PropTile = { 1f, 1.7f, 1.5f, 0.9f, 1.3f };
        public const string LeafAtlas = "leaves";

        // SceneryKit's 16 material rows: Bark, LeafA-C, Rock, Moss, Wood, Stone, Cloth, Metal, Cap, Stem, Reed, Earth, Trim, Coal.
        static readonly int[] RowClass = { Bark, None, None, None, Rock, Rock, Wood, Stone, None, None, None, None, None, Rock, None, Rock };
        public static int ClassOf(int row) => row >= 0 && row < RowClass.Length ? RowClass[row] : None;
        public static float ClassAlpha(int row) => ClassOf(row) / 4f;
        public static bool IsLeaf(int row) => row >= 1 && row <= 3;

        static readonly Dictionary<string, SurfaceSet> Table = new Dictionary<string, SurfaceSet>
        {
            ["dusk forest"] = new SurfaceSet { Base = "turf", Worn = "litter", Meadow = 0.85f },
            ["teal shore"] = new SurfaceSet { Base = "sand", Worn = "sand", BaseTile = 4.2f, WornTile = 3.1f, Meadow = 0.18f, MeadowHeight = 0.42f },
            ["red badlands"] = new SurfaceSet { Base = "cracked", Worn = "soil", BaseTile = 4.4f, Meadow = 0.12f, MeadowHeight = 0.28f, Relief = 1.15f },
            ["green marsh"] = new SurfaceSet { Base = "turf", Worn = "mud", WornTile = 4.2f, Wet = 0.75f, Meadow = 1f, MeadowHeight = 0.44f },
            ["gold ruins"] = new SurfaceSet { Base = "turf", Worn = "soil", Meadow = 0.7f },
            ["blossom forest"] = new SurfaceSet { Base = "turf", Worn = "soil", Meadow = 0.8f, MeadowHeight = 0.28f, Blossom = true },
            ["moonlit shore"] = new SurfaceSet { Base = "sand", Worn = "sand", BaseTile = 4.2f, WornTile = 3.1f, Meadow = 0.15f, MeadowHeight = 0.42f },
            ["amethyst badlands"] = new SurfaceSet { Base = "cracked", Worn = "soil", BaseTile = 4.4f, Relief = 1.15f, Meadow = 0.08f },
            ["glow marsh"] = new SurfaceSet { Base = "turf", Worn = "mud", WornTile = 4.2f, Wet = 0.85f, Meadow = 0.9f, MeadowHeight = 0.42f },
            ["burning ruins"] = new SurfaceSet { Base = "soil", Worn = "stone", WornTile = 2.4f },
            ["saltreach harbor"] = new SurfaceSet { Base = "soil", Worn = "mud", WornTile = 4.2f, Wet = 0.45f, Meadow = 0.2f },
            ["black fens"] = new SurfaceSet { Base = "litter", Worn = "mud", WornTile = 4.2f, Wet = 0.9f, Meadow = 0.8f, MeadowHeight = 0.46f },
            ["wraithmoor barrows"] = new SurfaceSet { Base = "turf", Worn = "soil", Wet = 0.25f, Meadow = 1f, MeadowHeight = 0.4f },
            ["ember groves"] = new SurfaceSet { Base = "litter", Worn = "soil", Meadow = 0.2f, MeadowHeight = 0.26f },
            ["storm coast"] = new SurfaceSet { Base = "rock", Worn = "soil", BaseTile = 5f, Wet = 0.8f, Meadow = 0.3f },
            ["glass desert"] = new SurfaceSet { Base = "sand", Worn = "cracked", BaseTile = 4.8f, WornTile = 4f, Meadow = 0.05f, MeadowHeight = 0.26f },
            ["stormcrown crag"] = new SurfaceSet { Base = "rock", Worn = "soil", BaseTile = 5f, Wet = 0.4f, Meadow = 0.35f, MeadowHeight = 0.26f },
            ["titan caldera"] = new SurfaceSet { Base = "rock", Worn = "cracked", BaseTile = 6f, WornTile = 5f, Relief = 1.2f },
        };
        public static bool Has(string biome) => Table.ContainsKey(biome);
        public static SurfaceSet Of(Biome b) => Table.TryGetValue(b.Name, out var s) ? s : Table["gold ruins"];

        // Low phones keep the plain painted look: no extra texture reads, no cut-out leaves (Quality tier 0).
        public static bool On(int tier) => tier > 0;

        // ---- the meadow: grass clumps on the open ground outside the fight, one merged mesh in the ground's own colour ----
        public struct Clump { public float X, Z, Size, Yaw, Tone; }
        public static readonly int[] MeadowMax = { 0, 700, 1400, 1800 };
        public const int ClumpTris = 4;                                    // two crossed cards
        public const double MeadowIn = 1.46, MeadowFar = 19;              // from just past the arena floor's ragged edge (ring units) to metres out
        public static List<Clump> Meadow(Biome b, int tier, uint seed, float waterZ, IReadOnlyList<(float x, float z)> path)
        {
            var l = new List<Clump>(); var s = Of(b);
            tier = Math.Max(0, Math.Min(3, tier));
            int n = (int)(MeadowMax[tier] * s.Meadow);
            if (n <= 0) return l;
            var rng = new Rng(seed * 2246822519u + 311u);
            for (int guard = 0; l.Count < n && guard < n * 12; guard++)
            {
                double r = 6.0 + Math.Pow(rng.Next(), 0.8) * (MeadowFar - 6.0), a = rng.Range(0, Math.PI * 2);
                double x = Math.Sin(a) * r, z = ArenaFloor.Cz + Math.Cos(a) * r;
                double ring = ArenaFloor.Ring(x, z), lush = SceneGen.Noise(x * 0.33 + 7, z * 0.33 + 3, seed + 19);
                double lone = rng.Next(), size = rng.Range(0.7, 1.25), yaw = rng.Range(0, 360), tone = rng.Range(0.85, 1.15);
                if (ring < MeadowIn + (lone - 0.5) * 0.12) continue;       // the fight stays clear
                if (waterZ > 0 && z > waterZ - 2.2) continue;
                if (lush < 0.42 && lone > 0.12) continue;                 // it grows in drifts with bare ground between them
                if (path != null && PathGap(path, x, z) < 1.35 + lush) continue;
                l.Add(new Clump { X = (float)x, Z = (float)z, Size = (float)(size * s.MeadowHeight * (0.75 + 0.5 * lush)), Yaw = (float)yaw, Tone = (float)tone });
            }
            return l;
        }
        static double PathGap(IReadOnlyList<(float x, float z)> path, double x, double z)
        {
            double best = 1e9;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                double ax = path[i].x, az = path[i].z, dx = path[i + 1].x - ax, dz = path[i + 1].z - az, d2 = dx * dx + dz * dz;
                double t = d2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / d2));
                best = Math.Min(best, Math.Sqrt((x - ax - t * dx) * (x - ax - t * dx) + (z - az - t * dz) * (z - az - t * dz)));
            }
            return best;
        }
    }
}
