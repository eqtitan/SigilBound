// The arena floor under the fight (battle-scenes review A1/A2; Client/Scenery: submesh 1 of the field "Ground" + FloorClutter, SceneryPaint.Floor):
// a sharp painted patch over the worn ring (worn earth, footprints, small stones, cracks, damp edges by water; the Sigil
// Forge's flagstones ending in a ragged border of broken stones and rubble), whose outline is ragged, never a straight line,
// and one merged clutter mesh (tufts, pebbles, leaves, rubble chips) inside the fighting ring. Low phones: a softer floor
// (256 px) and no clutter. Unity-free so Tests~ checks the outline, the flat ground under it, the clutter and the costs.
// The field's relief (SceneGen.TerrainHeight) is flat under the whole floor and one terrain cell around it, so the coarse
// field mesh never cuts through the 4 mm patch (the forge's stair steps and square notch, review A1).
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class ArenaFloor
    {
        // The ring the ground paint wears (SceneryPaint.Ground's worn ellipse): centre z 0.6, radii 5.4 x 5.0 m. The outline
        // and the clutter are given in "ring units" of this ellipse (1 = the trodden rim).
        public const double Cz = 0.6, Ax = 5.4, Az = 5.0;
        // The outline's mean ring radius and its raggedness. The forge's is wider: its stones reach 1.35 and their rubble 1.5.
        public const double EdgeMean = 1.42, ForgeEdgeMean = 1.64, Rag = 0.06;
        public const float Lift = 0.004f;                                 // the patch above the flat field (m)

        // Per game tier (Low, Medium, High, Ultra): texture size, outline segments, clutter pieces.
        public static readonly int[] Px = { 256, 512, 512, 512 };
        public static readonly int[] Segments = { 48, 96, 96, 96 };
        public static readonly int[] ClutterCount = { 0, 360, 520, 520 };
        public const int Rings = 3;                                       // the fan's rings (centre fan + 2 strips)
        public const int TuftTris = 8, PebbleTris = 5, LeafTris = 2, ChipTris = 4;
        public const float MaxClutterHeight = 0.14f;                      // under Arena's 0.15 m "flat decal" line: never hidden as an occluder

        // The budget the review set (footnote 1): +2 draws (+1 on Low), +3-6k triangles, about 1.4 MB of runtime texture.
        public const int MaxDraws = 2, MaxDrawsLow = 1, MaxTris = 6000;
        public const long MaxTextureBytes = 1_400_000;
        // night arenas (L452): the trodden middle lifted this much (0.07 by day) and the broad mottling this many times stronger,
        // so the floor frames the fight on a dark field without turning into a lit disc
        public const double NightTrodden = 0.16, NightContrast = 1.7;

        static double Sq(double v) => v * v;
        static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }

        public static double Ring(double x, double z) => Math.Sqrt(Sq(x / Ax) + Sq((z - Cz) / Az));
        public static double Angle(double x, double z) => Math.Atan2((z - Cz) / Az, x / Ax);
        public static (double x, double z) At(double angle, double ring) => (Math.Cos(angle) * Ax * ring, Cz + Math.Sin(angle) * Az * ring);

        // The outline at this angle, in ring units: noise read around a circle, so it closes without a seam.
        public static double Edge(double angle, uint seed, bool forge)
        {
            double cx = Math.Cos(angle), cz = Math.Sin(angle);
            double n = SceneGen.Noise(cx * 2.3 + 17, cz * 2.3 + 17, seed + 71) * 0.65 + SceneGen.Noise(cx * 6.1 + 5, cz * 6.1 + 5, seed + 73) * 0.35;
            return (forge ? ForgeEdgeMean : EdgeMean) + (n - 0.5) * 2 * Rag;
        }
        public static double MaxEdge(bool forge) => (forge ? ForgeEdgeMean : EdgeMean) + Rag;
        public static double MinEdge(bool forge) => (forge ? ForgeEdgeMean : EdgeMean) - Rag;
        // The painted texture's half-extent around the world origin (Unity Plane convention, as SceneryPaint.Ground).
        public static double Half(bool forge) => Math.Max(Ax, Az + Cz) * MaxEdge(forge) + 0.15;
        public static long TextureBytes(int tier) { long n = Px[T(tier)]; return n * n * 4 * 4 / 3; }   // RGBA32 with mips
        public static int FloorTris(int tier) => Segments[T(tier)] * (1 + 2 * (Rings - 1));
        public static int Draws(int tier) => ClutterCount[T(tier)] > 0 ? 2 : 1;
        // the floor and clutter are submeshes of the field renderer (L432, L439); where there is clutter (Medium and up) one more:
        // the field's shadow-only twin, which SBBUDGET counts (isVisible holds for shadow casters), or the forge's rubble renderer
        public static int Renderers(int tier, bool forge = false) => Draws(tier) - 1;
        static int T(int tier) => Math.Max(0, Math.Min(3, tier));

        // The field mesh is a grid (SceneGen.TerrainGrid cells over 90 m): a floor point's cell has corners up to one cell
        // diagonal away, so the ground is flat out to the floor's widest outline plus that diagonal, then rises smoothly.
        public static double FlatPad(int tier) => 90.0 / SceneGen.TerrainGrid[T(tier)] * 1.415 + 0.25;
        public static double FlatMask(double x, double z, int tier, bool forge)
        {
            double m = MaxEdge(forge), p = FlatPad(tier);
            double e = Math.Sqrt(Sq(x / (Ax * m + p)) + Sq((z - Cz) / (Az * m + p)));
            return Smooth(1.0, 1.45, e);
        }

        // ---- clutter: tufts, pebbles, leaves and rubble chips inside the fighting ring, one merged mesh ----
        public enum Kind { Tuft, Pebble, Leaf, Chip }
        public struct Bit { public Kind K; public float X, Z, Size, Yaw; public int Variant; }

        // How tall a piece stands above the floor (m): a tuft its size, pebbles and chips under half their width, leaves lie flat.
        public static float Height(Bit b) => b.K == Kind.Tuft ? b.Size : b.K == Kind.Leaf ? 0.012f : b.Size * 0.42f;
        public static int Tris(Kind k) => k == Kind.Tuft ? TuftTris : k == Kind.Pebble ? PebbleTris : k == Kind.Leaf ? LeafTris : ChipTris;
        public static int ClutterTris(List<Bit> bits) { int t = 0; foreach (var b in bits) t += Tris(b.K); return t; }

        // The kinds a biome strews (weights tuft, pebble, leaf, chip).
        public static (double tuft, double pebble, double leaf, double chip) Mix(Biome b)
        {
            if (b.Forge) return (0, 0.3, 0, 0.7);
            if (b.Leaves != null && !b.GlowLeaves) return (0.34, 0.3, 0.36, 0);
            if (b.Leaves != null) return (0.3, 0.4, 0.3, 0);
            if (b.Reeds || b.HasWater) return (0.5, 0.5, 0, 0);
            return (0.22, 0.78, 0, 0);
        }

        public static List<Bit> Clutter(Biome b, int tier, uint seed, float waterZ)
        {
            var bits = new List<Bit>();
            int n = ClutterCount[T(tier)];
            if (n <= 0) return bits;
            var rng = new Rng(seed * 2654435761u + 977u);
            var (wt, wp, wl, _) = Mix(b);
            double tot = 1;
            int guard = 0;
            while (bits.Count < n && guard++ < n * 8)
            {
                // a cluster of 1-3 near a spot; denser toward the rim of the fight, fewer where the heroes stand
                double r = Math.Sqrt(rng.Next()) * (b.Forge ? 1.48 : 1.3), a = rng.Range(0, Math.PI * 2);
                if (rng.Next() > 0.35 + 0.65 * Smooth(0.35, 1.0, r)) continue;
                double pick = rng.Range(0, tot);
                Kind k = pick < wt ? Kind.Tuft : pick < wt + wp ? Kind.Pebble : pick < wt + wp + wl ? Kind.Leaf : Kind.Chip;
                if (k == Kind.Tuft && r < 0.8) k = Kind.Pebble;                 // the trodden middle has no grass
                if (k == Kind.Chip && r < 1.0 && rng.Next() < 0.7) r = 1.0 + rng.Range(0, 0.45);   // rubble gathers at the broken border
                // arena review round 4 (proof 50575882779): on the forge, chips 1-3 m out in the red field read as pepper. There
                // they lie only along the broken border (ring 1.08-1.34, where the stones end), and pebbles stay on the stones.
                if (b.Forge) r = k == Kind.Chip ? 1.2 + rng.Range(0, 0.16) : Math.Min(r, 1.0);   // round 5: chips off the whole stones (they sat on them as dirt)
                var (cx, cz) = At(a, r);
                int cluster = 1 + (int)rng.Range(0, k == Kind.Leaf ? 1.99 : 2.99);
                for (int i = 0; i < cluster && bits.Count < n; i++)
                {
                    double x = cx + rng.Range(-0.18, 0.18), z = cz + rng.Range(-0.18, 0.18);
                    if (Ring(x, z) > MinEdge(b.Forge) - 0.1) continue;             // inside the patch, clear of its outline
                    if (waterZ > 0 && z > waterZ - 1.5) continue;
                    float size = k switch
                    {
                        Kind.Tuft => (float)rng.Range(0.06, 0.13),
                        Kind.Pebble => (float)rng.Range(0.025, 0.075),
                        Kind.Leaf => (float)rng.Range(0.05, 0.09),
                        _ => (float)rng.Range(b.Forge ? 0.08 : 0.05, b.Forge ? 0.17 : 0.15),
                    };
                    bits.Add(new Bit { K = k, X = (float)x, Z = (float)z, Size = size, Yaw = (float)rng.Range(0, 360), Variant = (int)rng.Range(0, 2.99) });
                }
            }
            return bits;
        }

        // The most triangles the floor and its clutter can add at a tier (the patch plus every clutter piece at its largest).
        public static int MaxAddedTris(int tier) => FloorTris(tier) + ClutterCount[T(tier)] * TuftTris;
    }
}
