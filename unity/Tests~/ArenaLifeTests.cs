// Arena life (Core/ArenaLife; owner, #118 "Build + Titan crater"): frame props, instanced plants and small creatures in every
// floored arena, and the Titan crater's boulders and steam vents, inside the budget the owner was shown (no new textures,
// under 12k plant triangles on High, caps per tier, nothing on the lane or over the heroes and their bars).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class ArenaLifeTests
{
    public static void Run(Action<bool, string> check)
    {
        // every floored arena (a patch floor) has a life spec, and every mesh it names is in the kit
        var floored = Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Where(b => b.Floor != FloorKind.None && !FloorPaint.Wide(b.Floor)).ToList();
        var missing = floored.Where(b => ArenaLife.Of(b) == null).Select(b => b.Name).ToList();
        check(missing.Count == 0, $"arena life: every floored arena has props, plants and creatures ({floored.Count} biomes{(missing.Count > 0 ? "; missing " + string.Join(", ", missing) : "")})");
        var noMesh = ArenaLife.AllMeshes().Distinct().Where(m => !SceneMeshes.Has(m)).ToList();
        check(noMesh.Count == 0, $"arena life: every prop and plant mesh is in the kit{(noMesh.Count > 0 ? " (missing " + string.Join(", ", noMesh) + ")" : "")}");
        check(ArenaLife.Of(Biomes.Of(0, true)) == null && ArenaLife.Of(Biomes.ByIndex(5)) == null, "arena life: only the floored arenas (the Titan has its own crater pieces)");

        // every stage of every floored chapter, Low and High (+ Ultra once): the rules hold
        var bad = new List<string>(); double minShare = 1; int minProps = int.MaxValue, minPlants = int.MaxValue, maxTris = 0, maxPlants = 0; string thin = "";
        for (int c = 0; c < GameData.Chapters.Length; c++)
        {
            var b = Biomes.Of(c);
            if (ArenaLife.Of(b) == null) continue;
            for (int s = 0; s < GameData.StagesPerChapter; s++)
                foreach (int tier in s == 1 ? new[] { 0, 2, 3 } : new[] { 0, 2 })
                {
                    var L = SceneGen.Generate(c, s, false, tier);
                    string id = $"{c + 1}-{s + 1} t{tier}";
                    int props = L.Items.Count(p => p.Layer == Layer.Life);
                    int pool = ArenaLife.Of(b).Props.Sum(p => p.count);
                    if (tier == 2) { if (props / (double)pool < minShare) { minShare = props / (double)pool; minProps = props; thin = id; } minPlants = Math.Min(minPlants, L.Plants.Count); }
                    maxTris = Math.Max(maxTris, L.PlantTris); maxPlants = Math.Max(maxPlants, L.Plants.Count);
                    if (L.Plants.Count > ArenaLife.PlantCap[tier] || L.PlantTris > ArenaLife.PlantTris[tier]) bad.Add($"{id} plants {L.Plants.Count}/{L.PlantTris} tris over the tier's cap");
                    foreach (var p in L.Plants)
                    {
                        if (SceneCameras.InLane(p.X, p.Z, 0)) { bad.Add($"{id} a plant on the lane at {p.X:0.0},{p.Z:0.0}"); break; }
                        if (L.WaterZ > 0 && p.Z > L.WaterZ - 0.6) { bad.Add($"{id} a plant in the water"); break; }
                    }
                    if (tier == 0 && L.Critters.Count > 0) bad.Add($"{id} creatures on Low");
                    foreach (var k in L.Critters)
                    {
                        bool bird = k.Kind == CritterKind.Gull || k.Kind == CritterKind.Hawk;
                        if (bird && (Math.Abs(k.X) - k.Range < 5.5 || k.Z < 5)) bad.Add($"{id} a bird's circle reaches over the heroes ({k.X:0.0},{k.Z:0.0} r{k.Range:0.0})");
                        if (!bird && SceneCameras.InLane(k.X, k.Z, k.Range)) bad.Add($"{id} a {k.Kind} wanders onto the lane");
                    }
                    foreach (var p in L.Items.Where(p => p.Layer == Layer.Life))
                        if (SceneRules.Check(L, p) == Reject.Lane) bad.Add($"{id} a life prop on the lane ({p.Mesh})");
                }
        }
        check(bad.Count == 0, $"arena life: plants off the lane and the water, within each tier's cap and triangle budget, no creatures on Low, birds over the sides and back only{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(6)) : "")}");
        check(minShare >= 0.6, $"arena life: every floored stage gets most of its frame props through the camera checks (fewest on High: {minProps}, {minShare:P0} of its pool, {thin})");
        check(minPlants >= 65 && maxTris <= 12000 && maxPlants <= 150, $"arena life: a full plant fringe on High (fewest {minPlants} clumps, 65+ after the clearings round ground creatures), under 12k plant triangles at most ({maxTris}), at most 150 clumps");

        // the Titan's crater: boulders and steam vents inside the walls, off the lane
        bool craterOk = true;
        foreach (var (deg, r, s, mesh) in ArenaLife.CalderaBoulders)
        {
            var (x, z) = ArenaLife.CalderaAt(deg, r);
            if (!SceneMeshes.Has(mesh) || SceneCameras.InLane(x, z, SceneMeshes.Box(mesh).R * s) || r + SceneMeshes.Box(mesh).R * s > FloorPaint.WallFoot((float)x, (float)z) + 1.2) craterOk = false;
        }
        foreach (var (deg, r) in ArenaLife.CalderaVents)
        {
            var (x, z) = ArenaLife.CalderaAt(deg, r);
            if (SceneCameras.InLane(x, z, 1.0) || r > FloorPaint.WallFoot((float)x, (float)z) - 2) craterOk = false;
        }
        check(craterOk && ArenaLife.CalderaBoulders.Length >= 6 && ArenaLife.CalderaVents.Length >= 4, $"Titan crater: {ArenaLife.CalderaBoulders.Length} basalt boulders at the walls' foot and {ArenaLife.CalderaVents.Length} steam vents in the hot band, inside the walls and off the lane");

        check(Enum.GetValues(typeof(CritterKind)).Cast<CritterKind>().All(k => ArenaLife.SizeOf(k) >= 1.8f), "arena life: creatures are drawn at least 1.8x life size, so they read from the battle camera on a phone (reviewer: at life size none could be found)");
        check(FloorPaint.Detail, "arena life: the floors' ground detail is on (the owner chose Build on the mockup)");

        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root != null)
        {
            string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", f));
            var view = Src("Client/ArenaLifeView.cs"); var sc = Src("Client/Scenery.cs"); var urp = Src("Editor/UrpSetup.cs"); var shots = Src("Client/ShotsMode.cs");
            check(view.Contains("Graphics.RenderMeshInstanced") && view.Contains("enableInstancing = true") && urp.Contains("SceneryInstanced") && urp.Contains("enableInstancing = true"),
                  "arena life: plants draw with GPU instancing, and a Resources template keeps the instancing variants in the build");
            check(view.Contains("4, 6, 5, 4, 7, 6"), "arena life: the creatures' wings are two-sided with their own vertices per side (shared ones averaged the normals to zero: black birds)");
            check(view.Contains("supportsInstancing") && view.Contains("SceneryMoves"), "arena life: devices without instancing get plain swaying renderers, kept out of the static batch");
            check(sc.Contains("ArenaLifeView.Build(root, layout") && sc.Contains("Steam(parent") && sc.Contains("ArenaLife.CalderaBoulders"), "arena life: built with the scenery; the crater's boulders and steam with the caldera");
            check(sc.Contains("FloorUpgrade.Start(") && sc.Contains("() => SceneryPaint.GroundPixels(") && sc.Contains("Task.Run(p)") && sc.Contains("ArenaFloorQuickPx"), "floors: the sharp 512 px floor patch paints on worker threads behind a quick 128 px one (no main-thread hitch; the chapter-1 menu backdrop cost 1.1 s)");
            check(sc.Contains("static Mesh ArenaPatchMesh(SceneLayout layout)") && sc.Contains("Terrain's two triangles per cell"), "floors: the sharp floor patch is draped over the terrain mesh (a flat patch was cut off where the relief rose past the lane: a straight-edged pit)");
            check(shots.Contains("LifeClip()") && shots.Contains("captureFramerate") && shots.Contains("SBLIFE"), "arena life: the tour shoots every floored arena and a motion clip at a fixed clock");
        }
    }
}
