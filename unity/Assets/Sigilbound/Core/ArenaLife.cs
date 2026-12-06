// Arena life (owner, #118: "Build + Titan crater" on the arena-life mockup, docs/sigilbound/qa/evidence/arena-life-mockup):
// every floored arena gets frame props in small vignettes at the back and sides, low plants in a dense fringe round the floor
// that thins outward, and a few small creatures. Props go through SceneGen like any placement (every camera checked); plants
// and creatures are placed here by plain rules, so Tests~ checks them:
//   - nothing on the lane, nothing under a placed piece, nothing in the water;
//   - plants: a cap and a triangle budget per quality tier (High: 150 clumps, 12k triangles), drawn instanced with a wind
//     sway (Client/ArenaLifeView);
//   - creatures: none on Low; birds over the sides and back (never over the heroes or their bars), ground creatures at the
//     floor's edge, insects over the fringe. The biome's motes (fireflies, embers) already drift in every arena.
// The meshes are the procedural arena-life kit (Tools~/scenery/arena_life.py, in Resources/Scenery/props.bytes).
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public enum CritterKind { Gull, Hawk, Butterfly, Crab, Frog, Salamander }

    public sealed class LifeSpec
    {
        public (string mesh, int count)[] Props;
        public (string mesh, int weight)[] Plants;
        public (CritterKind kind, int count)[] Critters;
    }

    public struct PlantSpot { public string Mesh; public float X, Y, Z, Scale, Yaw; }
    public struct CritterSpot { public CritterKind Kind; public float X, Y, Z, Range, Phase; }

    public static class ArenaLife
    {
        public static readonly int[] PlantCap = { 40, 100, 150, 150 };
        public static readonly int[] PlantTris = { 4000, 8000, 12000, 12000 };
        public static readonly int[] CritterCap = { 0, 6, 10, 12 };
        // Drawn larger than life so they read from the battle camera on a phone (reviewer, build 47508590953).
        public static float SizeOf(CritterKind k) => k == CritterKind.Butterfly ? 2.5f : k == CritterKind.Gull || k == CritterKind.Hawk ? 1.8f : 2.5f;   // ground creatures 2.5x: at 2x they could not be found, at 3x a crab by the camera read as mushrooms

        static readonly Dictionary<string, LifeSpec> Specs = new Dictionary<string, LifeSpec>
        {
            ["saltreach harbor"] = new LifeSpec
            {
                Props = new[] { ("barrel", 3), ("rope_coil", 2), ("bollard", 2), ("net_heap", 1), ("crate", 2), ("post0", 1), ("post1", 1) },
                Plants = new[] { ("sea_grass", 3), ("flowers", 1), ("tuft0", 1) },
                Critters = new[] { (CritterKind.Gull, 4), (CritterKind.Crab, 3) },
            },
            ["black fens"] = new LifeSpec
            {
                Props = new[] { ("log_moss", 2), ("stump", 2), ("lily_pads", 3), ("dead0", 1), ("reeds0", 2), ("reeds1", 1) },
                Plants = new[] { ("fern", 4), ("fungi", 1), ("reeds1", 1), ("tuft1", 1) },
                Critters = new[] { (CritterKind.Frog, 3), (CritterKind.Butterfly, 2) },
            },
            ["ember groves"] = new LifeSpec
            {
                Props = new[] { ("log_charred", 3), ("rock2", 2), ("rock3", 2), ("dead1", 1) },   // no ember_rock or charred stumps: placeholder blobs and glowing white discs (reviewers)   // no ember_rock: it read as a cheap placeholder (reviewer)
                Plants = new[] { ("ash_grass", 3), ("tuft2", 2) },
                Critters = new[] { (CritterKind.Salamander, 3), (CritterKind.Hawk, 1) },
            },
            ["storm coast"] = new LifeSpec
            {
                Props = new[] { ("driftwood", 2), ("kelp_heap", 3), ("rock1", 2), ("rock3", 1) },   // no lone wreck ribs: one read as a stray black arc (reviewer)
                Plants = new[] { ("sea_grass", 4), ("tuft0", 1) },
                Critters = new[] { (CritterKind.Gull, 5), (CritterKind.Crab, 2) },
            },
            ["stormcrown crag"] = new LifeSpec
            {
                Props = new[] { ("cairn", 2), ("snow_boulder", 3), ("pine0", 1), ("pine1", 1), ("log_moss", 1) },
                Plants = new[] { ("heather", 3), ("flowers", 2), ("tuft1", 1) },
                Critters = new[] { (CritterKind.Hawk, 2), (CritterKind.Butterfly, 4) },
            },
            // batch 2 floors: Thornwick Road, Wraithmoor Barrows, Bellspire Ruins, the Glass Desert (props-kit meshes only)
            ["dusk forest"] = new LifeSpec
            {
                Props = new[] { ("log_moss", 2), ("stump", 2), ("bush0", 2), ("rock1", 2), ("dead0", 1) },
                Plants = new[] { ("fern", 3), ("flowers", 1), ("tuft0", 2) },
                Critters = new[] { (CritterKind.Butterfly, 3), (CritterKind.Hawk, 1) },
            },
            ["wraithmoor barrows"] = new LifeSpec
            {
                Props = new[] { ("stone0", 2), ("stone1", 1), ("cairn", 2), ("dead1", 1), ("rock2", 2), ("mound", 1) },
                Plants = new[] { ("heather", 3), ("tuft1", 2) },
                Critters = new[] { (CritterKind.Hawk, 2) },
            },
            ["gold ruins"] = new LifeSpec
            {
                Props = new[] { ("rubble", 2), ("column1", 1), ("column2", 1), ("debris0", 1), ("debris1", 1), ("wall0", 1), ("bush0", 1) },
                Plants = new[] { ("flowers", 2), ("fern", 1), ("tuft0", 2) },
                Critters = new[] { (CritterKind.Butterfly, 4), (CritterKind.Hawk, 1) },
            },
            ["glass desert"] = new LifeSpec
            {
                Props = new[] { ("rock3", 3), ("rock0", 2), ("dead0", 1), ("debris1", 1) },   // no crystal props: their glow part rendered pure black (reviewer); the biome's own scatter crystals stay
                Plants = new[] { ("tuft2", 3), ("ash_grass", 1) },
                Critters = new[] { (CritterKind.Butterfly, 3), (CritterKind.Hawk, 1) },   // no salamanders on the sand: they read as bead chains (reviewer)
            },
            // batch 3 floors: the Drowned Mill, Ashgrave Pass, Saltmarsh Reaches, Hollow Deep, the Sunken Cathedral
            ["teal shore"] = new LifeSpec
            {
                Props = new[] { ("driftwood", 2), ("kelp_heap", 2), ("rock1", 2), ("post0", 1), ("rope_coil", 1) },
                Plants = new[] { ("sea_grass", 4), ("tuft0", 1) },
                Critters = new[] { (CritterKind.Gull, 3), (CritterKind.Crab, 3) },
            },
            ["red badlands"] = new LifeSpec
            {
                Props = new[] { ("rock0", 2), ("rock3", 2), ("dead0", 1), ("debris0", 1) },
                Plants = new[] { ("tuft2", 3), ("ash_grass", 1) },
                Critters = new[] { (CritterKind.Hawk, 2), (CritterKind.Salamander, 1) },
            },
            ["green marsh"] = new LifeSpec
            {
                Props = new[] { ("log_moss", 2), ("stump", 1), ("lily_pads", 2), ("reeds0", 2), ("reeds1", 1) },
                Plants = new[] { ("fern", 2), ("tuft1", 2), ("flowers", 1) },   // reeds1 (360 tris) only as a prop: as a plant it ate the budget
                Critters = new[] { (CritterKind.Frog, 3), (CritterKind.Butterfly, 2) },
            },
            ["amethyst badlands"] = new LifeSpec
            {
                Props = new[] { ("rock2", 3), ("rock0", 2), ("debris1", 1), ("debris0", 1) },   // no crystal props (their glow part rendered black); the biome scatter has crystals
                Plants = new[] { ("heather", 2), ("tuft1", 2) },
                Critters = new[] { (CritterKind.Butterfly, 3), (CritterKind.Hawk, 1) },
            },
            ["glow marsh"] = new LifeSpec
            {
                Props = new[] { ("column0", 1), ("column2", 1), ("rubble", 3), ("log_moss", 1) },   // no lily pads: they read as paper plates on the dry flags (reviewer)
                Plants = new[] { ("fern", 3), ("tuft1", 2) },   // no fungi plants: their glowing caps drew as flat cream discs here (reviewer); the biome scatter has its own mushrooms
                Critters = new[] { (CritterKind.Frog, 2), (CritterKind.Butterfly, 3) },
            },
            ["burning ruins"] = new LifeSpec
            {
                Props = new[] { ("rubble", 3), ("column1", 1), ("rock2", 2), ("debris0", 1), ("debris1", 1) },
                Plants = new[] { ("tuft2", 3), ("ash_grass", 1) },
                Critters = new[] { (CritterKind.Salamander, 2), (CritterKind.Hawk, 1) },
            },
        };

        // The arena-life spec of a biome: only the floored ones with a patch (the Titan's basalt has its own boulders and
        // vents, Client/Scenery.Caldera).
        public static LifeSpec Of(Biome b) => b == null || b.Floor == FloorKind.None || FloorPaint.Wide(b.Floor) ? null : Specs.TryGetValue(b.Name, out var s) ? s : null;
        public static IEnumerable<string> AllMeshes()
        {
            foreach (var s in Specs.Values) { foreach (var p in s.Props) yield return p.mesh; foreach (var p in s.Plants) yield return p.mesh; }
        }

        // Where on the floor's ellipse (the one FloorPaint fades by: 5.4 x 5.0 m round z 0.6): 1 = the floor's edge.
        public static double Ell(double x, double z) => Math.Sqrt((x / 5.4) * (x / 5.4) + ((z - 0.6) / 5.0) * ((z - 0.6) / 5.0));
        public static (double x, double z) At(double deg, double e) { double t = deg * Math.PI / 180; return (Math.Cos(t) * 5.4 * e, 0.6 + Math.Sin(t) * 5.0 * e); }

        // The vignettes: angle round the ellipse (90 = straight behind the enemies) and distance; the camera side (about
        // 220-320 degrees) stays open. The first five get three pieces, the last two get two.
        public static readonly (double deg, double e)[] Anchors = { (150, 1.5), (100, 1.45), (35, 1.5), (195, 1.4), (-15, 1.42), (70, 1.75), (125, 1.8) };

        // Free of the lane, the water, the world's edge and every placed piece's foot.
        public static bool Free(SceneLayout L, double x, double z, double r)
        {
            if (SceneCameras.InLane(x, z, r) || Ell(x, z) < 1.0) return false;
            if (L.WaterZ > 0 && z > L.WaterZ - 0.6) return false;
            if (Math.Abs(x) > 26 || z > 27 || z < -9) return false;
            foreach (var p in L.Items)
            {
                if (p.Layer == Layer.Tuft) continue;
                double d2 = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z), rr = p.R * 0.8 + r;
                if (d2 < rr * rr) return false;
            }
            return true;
        }

        // Plants: a dense fringe of clumps hugging the floor's edge (it frames the lane and hides where the floor ends), then
        // the wider field thinning out; smaller on the camera side; capped and budgeted per tier.
        public static void Plants(SceneLayout L, LifeSpec spec)
        {
            L.Plants.Clear(); L.PlantTris = 0;
            if (spec == null) return;
            var rng = new Rng(L.Seed * 2654435761u + 17u);
            var names = new List<string>();
            foreach (var (m, w) in spec.Plants) if (SceneMeshes.Has(m)) for (int i = 0; i < w; i++) names.Add(m);
            if (names.Count == 0) return;
            int cap = PlantCap[L.Tier], budget = PlantTris[L.Tier];
            bool Plant(double x, double z, double s)
            {
                if (L.Plants.Count >= cap) return false;
                var m = names[(int)rng.Range(0, names.Count - 0.001)];
                int t = SceneMeshes.Box(m).Tris;
                if (L.PlantTris + t > budget) return false;
                if (!Free(L, x, z, 0.12)) return true;
                if (z < -3.5) s *= 0.75;
                L.Plants.Add(new PlantSpot { Mesh = m, X = (float)x, Z = (float)z, Y = L.Height((float)x, (float)z), Scale = (float)s, Yaw = (float)rng.Range(0, 360) });
                L.PlantTris += t;
                return true;
            }
            int clusters = (int)Math.Round(46 * Math.Min(1.0, cap / 150.0) + 6);
            for (int c = 0; c < clusters; c++)
            {
                var (cx, cz) = At(rng.Range(0, 360), rng.Range(1.04, 1.4));
                int k = 3 + (int)rng.Range(0, 3.99);
                for (int j = 0; j < k; j++) if (!Plant(cx + Gauss(rng) * 0.35, cz + Gauss(rng) * 0.3, rng.Range(1.1, 1.6))) return;
            }
            for (int c = 0; c < 140; c++)
            {
                var (x, z) = At(rng.Range(0, 360), 1.35 + Math.Pow(rng.Next(), 1.6) * 2.2);
                if (!Plant(x, z, rng.Range(1.0, 1.5))) return;
            }
        }

        // Creatures: birds circling over the sides and back, insects over the fringe, ground creatures at the floor's edge
        // (never the camera side's front, never on the lane).
        public static void Critters(SceneLayout L, LifeSpec spec)
        {
            L.Critters.Clear();
            if (spec == null || CritterCap[L.Tier] == 0) return;
            var rng = new Rng(L.Seed * 40503u + 91u);
            foreach (var (kind, count) in spec.Critters)
                for (int i = 0; i < count && L.Critters.Count < CritterCap[L.Tier]; i++)
                    for (int tries = 0; tries < 40; tries++)
                    {
                        double x, z, y, range;
                        if (kind == CritterKind.Gull || kind == CritterKind.Hawk)
                        {
                            x = rng.Pick(-1, 1) * rng.Range(7.0, 11); z = rng.Range(5.5, 10); y = rng.Range(2.8, 4.0); range = rng.Range(1.6, 2.6);   // low and near enough to be in frame
                            if (Math.Abs(x) - range < 5.5) continue;   // the circle stays over the side, clear of the heroes' bars
                        }
                        else if (kind == CritterKind.Butterfly)
                        {
                            (x, z) = At(rng.Range(0, 360), rng.Range(1.2, 2.2)); range = 0.6;
                            if (!Free(L, x, z, 0.8)) continue;
                            y = L.Height((float)x, (float)z) + rng.Range(0.4, 1.1);
                        }
                        else
                        {
                            double cornerDeg = rng.Pick(rng.Range(150, 162), rng.Range(18, 30));   // further out: at 140-158 a crab touched a hero's bar   // the back corners only: at the front corners a crab by the camera read as orange mushrooms cut by the screen edge
                            (x, z) = At(cornerDeg, rng.Range(1.15, 1.3)); range = 0.6;   // the floor's corners: not in the enemy line (bars) nor cut by the screen's sides (reviewer)   // just past the lane; the plants round it are cleared below (in the fringe they were hidden)
                            if (!Free(L, x, z, range)) continue;
                            y = L.Height((float)x, (float)z);
                        }
                        L.Critters.Add(new CritterSpot { Kind = kind, X = (float)x, Y = (float)y, Z = (float)z, Range = (float)range, Phase = (float)rng.Range(0, 100) });
                        break;
                    }
            // a clearing round each ground creature, so the plant fringe does not hide it
            foreach (var k in L.Critters)
            {
                if (k.Kind == CritterKind.Gull || k.Kind == CritterKind.Hawk || k.Kind == CritterKind.Butterfly) continue;
                double rr = k.Range + 0.2;
                L.Plants.RemoveAll(p => (p.X - k.X) * (p.X - k.X) + (p.Z - k.Z) * (p.Z - k.Z) < rr * rr);
            }
            L.PlantTris = 0; foreach (var p in L.Plants) L.PlantTris += SceneMeshes.Box(p.Mesh).Tris;
        }

        // The Titan's crater (owner, #118 "Build + Titan crater"): basalt boulders along the inner foot of the walls and steam
        // vents in the hot band (angle round FloorPaint's crater centre, distance from it, scale, mesh). Off the lane and the
        // camera's side, inside the walls.
        public static readonly (double deg, double r, float scale, string mesh)[] CalderaBoulders =
        {
            (12, 13.0, 1.7f, "rock3"), (32, 14.2, 2.1f, "rock0"), (58, 14.6, 1.5f, "rock1"), (122, 14.6, 1.8f, "rock2"),
            (148, 14.0, 2.2f, "rock1"), (168, 13.0, 1.6f, "rock2"), (80, 15.2, 1.3f, "rock0"), (100, 15.3, 1.4f, "rock3"),
        };
        public static readonly (double deg, double r)[] CalderaVents = { (22, 11.5), (66, 13.2), (114, 13.0), (158, 11.4), (90, 12.0) };
        public static (double x, double z) CalderaAt(double deg, double r) { double t = deg * Math.PI / 180; return (Math.Cos(t) * r, FloorPaint.CalderaZ + Math.Sin(t) * r); }

        static double Gauss(Rng r) { double u = Math.Max(1e-9, r.Next()), v = r.Next(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }
    }
}
