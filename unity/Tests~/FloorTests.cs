// Per-biome battle floors (Core/FloorPaint; owner decision 2026-12-04): every floor biome has its colours, the floor covers
// the fighting area, nothing of it reaches the sharp patch's edge (no hard straight edge), stones drop out whole toward the
// edge, the Ember Groves' ash is not red, the Black Fens' mud is not black, and the lit lane keeps its least value at dusk
// and night. `dotnet run -c Release -- floors DIR` renders each floor's 14 m patch from this very code (PPM, top-down).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class FloorTests
{
    const float AG = 0.46f * 0.9f;   // Client/Scenery: the ground's albedo scale for the floor colours
    static FloorRgb D(string hex) => hex == null ? default : FloorRgb.Hex(hex) * AG;

    public static void Run(Action<bool, string> check)
    {
        var floors = Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Where(b => b.Floor != FloorKind.None).ToList();
        check(floors.Count >= 6 && floors.All(b => b.FloorA != null && b.FloorB != null && (b.Floor == FloorKind.Forge || b.FloorC != null)),
              $"battle floors: {floors.Count} biomes have a floor, each with its colours ({string.Join(", ", floors.Select(b => b.Name + ":" + b.Floor))})");
        string[] batch1 = { "black fens", "storm coast", "saltreach harbor", "stormcrown crag", "ember groves", "burning ruins" };
        check(batch1.All(n => floors.Any(b => b.Name == n)), "battle floors: batch 1 (Black Fens, Storm Coast, Saltreach Harbor, Stormcrown, Ember Groves, the Forge) all have one");
        string[] batch2 = { "dusk forest", "wraithmoor barrows", "gold ruins", "glass desert" };
        string[] batch3 = { "teal shore", "red badlands", "green marsh", "amethyst badlands", "glow marsh" };
        check(batch3.All(n => floors.Any(b => b.Name == n)), "battle floors: batch 3 (the Drowned Mill, Ashgrave Pass, Saltmarsh Reaches, Hollow Deep, the Sunken Cathedral) all have one");
        check(batch2.All(n => floors.Any(b => b.Name == n)), "battle floors: batch 2 (Thornwick Road, Wraithmoor Barrows, Bellspire Ruins, the Glass Desert) all have one");

        // covers the fighting area: no fade inside the ring where the units stand (ellipse 0.7 of the lane)
        bool covered = true;
        for (float x = -3.8f; x <= 3.8f; x += 0.1f) for (float z = -2.9f; z <= 4.1f; z += 0.1f)
                if ((x / 5.4f) * (x / 5.4f) + ((z - 0.6f) / 5f) * ((z - 0.6f) / 5f) < 0.49f && FloorPaint.Fade(x, z) > 0.001f) covered = false;
        check(covered, "battle floors: the floor covers the whole fighting area (no fade where the units stand)");

        // no hard edge: in the outer band of the 14 m patch every floor is exactly the ground beneath
        var ground = new FloorRgb(0.2f, 0.18f, 0.15f);
        var edges = new List<string>();
        foreach (var b in floors)
        {
            float worst = 0;
            for (float t = -FloorPaint.Half; t <= FloorPaint.Half; t += 0.02f)
                foreach (var (x, z) in new[] { (t, 6.92f), (t, -6.92f), (6.92f, t), (-6.92f, t), (t, 7f), (7f, t) })
                {
                    var c = FloorPaint.Texel(b.Floor, x, z, ground, D(b.FloorA), D(b.FloorB), D(b.FloorC));
                    worst = Math.Max(worst, Math.Abs(c.R - ground.R) + Math.Abs(c.G - ground.G) + Math.Abs(c.B - ground.B));
                }
            if (worst > 0.004f) edges.Add($"{b.Name} {worst:0.000}");
        }
        check(edges.Count == 0, "battle floors: nothing of any floor reaches the patch edge (no hard straight edge)" + (edges.Count > 0 ? ": " + string.Join(", ", edges) : ""));

        // a ragged, stone-shaped border: in the fade band, stone kinds show some stones and some soil
        var flat = new List<string>();
        FloorPaint.Detail = false;   // the floor's own stones (the ground detail litters the soil on purpose)
        foreach (var b in floors.Where(b => !FloorPaint.Coverage(b.Floor) && !FloorPaint.Wide(b.Floor)))
        {
            int stone = 0, soil = 0;
            for (float x = -6.2f; x <= 6.2f; x += 0.05f)
                for (float z = -5.6f; z <= 6.2f; z += 0.05f)
                {
                    float f = FloorPaint.Fade(x, z); if (f < 0.35f || f > 0.75f) continue;
                    var c = FloorPaint.Texel(b.Floor, x, z, ground, D(b.FloorA), D(b.FloorB), D(b.FloorC));
                    if (Math.Abs(c.R - ground.R) + Math.Abs(c.G - ground.G) + Math.Abs(c.B - ground.B) < 1e-4f) soil++; else stone++;
                }
            double share = stone / (double)Math.Max(1, stone + soil);
            if (share < 0.15 || share > 0.85) flat.Add($"{b.Name} {share:0.00}");
        }
        FloorPaint.Detail = true;
        check(flat.Count == 0, "battle floors: stone floors end in single stones on soil, not a line" + (flat.Count > 0 ? ": " + string.Join(", ", flat) : ""));

        // the reviewed faults: ash grey not red (red heroes on red ground), fens mud mid-tone not black, crag light
        double Sat(string hex) { var c = FloorRgb.Hex(hex); float mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B)); return mx <= 0 ? 0 : (mx - mn) / mx; }
        var ember = Biomes.ByIndex(Enumerable.Range(0, Biomes.Count).First(i => Biomes.ByIndex(i).Name == "ember groves"));
        var fens = Biomes.ByIndex(Enumerable.Range(0, Biomes.Count).First(i => Biomes.ByIndex(i).Name == "black fens"));
        var crag = Biomes.ByIndex(Enumerable.Range(0, Biomes.Count).First(i => Biomes.ByIndex(i).Name == "stormcrown crag"));
        check(Sat(ember.FloorA) < 0.12 && FloorRgb.Hex(ember.FloorA).Luma > FloorRgb.Hex(ember.Grass).Luma * 2, $"battle floors: the Ember Groves stand on light grey ash (saturation {Sat(ember.FloorA):0.00}), not the maroon ground");
        check(FloorRgb.Hex(fens.FloorA).Luma > 0.4 && FloorRgb.Hex(fens.FloorA).Luma > FloorRgb.Hex(fens.Worn).Luma * 2, $"battle floors: the Black Fens' mud is a mid-tone ({FloorRgb.Hex(fens.FloorA).Luma:0.00}), not near-black ({FloorRgb.Hex(fens.Worn).Luma:0.00})");
        check(FloorRgb.Hex(crag.FloorA).Luma > 0.6, "battle floors: Stormcrown's crag stone is light, so dark heroes stand on something light");

        // Saltreach Harbor's crate and pier posts are finished props now, not blockout (92 and 55 triangles before)
        check(SceneMeshes.Box("crate").Tris >= 500 && SceneMeshes.Box("crate").Tris <= 1000 && SceneMeshes.Box("post0").Tris >= 400 && SceneMeshes.Box("post1").Tris <= 700,
              $"harbor props: a boarded, braced crate ({SceneMeshes.Box("crate").Tris} tris) and banded, roped pier posts ({SceneMeshes.Box("post0").Tris} tris)");

        // the Titan arena (owner, build 715 review): a volcanic floor over the whole field, live seams in it, the crater
        // closed behind the camera, no lava-pool discs under the heroes; the heal effect has no ground disc
        var tb = Biomes.Of(0, true);
        int seams = 0, all = 0;
        for (float x = -40; x <= 40; x += 0.25f) for (float z = -40; z <= 40; z += 0.25f)
            {
                var c = FloorPaint.Texel(tb.Floor, x, z, ground, D(tb.FloorA), D(tb.FloorB), D(tb.FloorC)); all++;
                if (c.R > 0.5f && c.R > c.B * 2.5f) seams++;
            }
        double glowing = seams / (double)all;
        check(tb.Floor == FloorKind.Basalt && FloorPaint.Wide(tb.Floor) && glowing > 0.004 && glowing < 0.08, $"Titan arena: basalt over the whole field with live lava seams ({glowing:P1} of it glowing)");
        // under the crater walls the seams run hot in a ragged band (the old glowing foot strip read as a ring, build 47464036142)
        int nearHot = 0, near = 0, midHot = 0, mid = 0;
        for (int i = 0; i < 720; i++)
        {
            float a = i * 0.5f, ar = a * (float)Math.PI / 180, foot = FloorPaint.WallFoot((float)Math.Cos(ar) * 10, FloorPaint.CalderaZ + (float)Math.Sin(ar) * 10);
            if (foot > 40) continue;
            for (float dr = 0; dr < 1.6f; dr += 0.1f)
            {
                float rr = foot - 1.6f + dr, x = (float)Math.Cos(ar) * rr, z = FloorPaint.CalderaZ + (float)Math.Sin(ar) * rr;
                var c = FloorPaint.Texel(tb.Floor, x, z, ground, D(tb.FloorA), D(tb.FloorB), D(tb.FloorC)); near++;
                if (c.R > 0.5f && c.R > c.B * 2.5f) nearHot++;
                float rm = foot * 0.5f; x = (float)Math.Cos(ar) * rm; z = FloorPaint.CalderaZ + (float)Math.Sin(ar) * rm;
                c = FloorPaint.Texel(tb.Floor, x, z, ground, D(tb.FloorA), D(tb.FloorB), D(tb.FloorC)); mid++;
                if (c.R > 0.5f && c.R > c.B * 2.5f) midHot++;
            }
        }
        double nearShare = nearHot / (double)Math.Max(1, near), midShare = midHot / (double)Math.Max(1, mid);
        check(nearShare > midShare * 1.5 && nearShare < 0.35, $"Titan arena: the seams glow more under the crater walls ({nearShare:P1}) than mid-floor ({midShare:P1}), as broken seams, not a solid line");
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root != null)
        {
            string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
            string Body(string s, string head) { int a = s.IndexOf(head); if (a < 0) return ""; int b = s.IndexOf("\n        }", a); return s.Substring(a, b - a); }
            var sc = Src("Scenery.cs"); var fx = Src("SkillFx.cs");
            check(sc.Contains("\"CalderaBack\"") && !sc.Contains("\"LavaVein\"") && sc.Contains("FloorPaint.Wide(th.Floor) ? WideFloorPx"), "Titan arena: the crater closes behind the camera, no flat lava strips, the field is painted sharp");
            check(!Body(fx, "public void LavaPool(").Contains("GroundFx") && !Body(fx, "public void Heal(").Contains("GroundFx"), "Titan breath and heals: no flat discs on the ground (flames, glow and sparkles instead)");
            bool flatIn(string head) { var b = Body(fx, head); int i = 0; while ((i = b.IndexOf("GroundFx(", i)) >= 0) { int e = b.IndexOf(";", i); var call = b.Substring(i, e - i); if (!call.Contains("true")) return true; i = e; } return false; }
            check(!flatIn("public void Buff(") && !flatIn("public void Shield("), "buffs and shields (which often come with a team heal): no flat disc on the ground, only glows that face the camera");
            check(!sc.Contains("\"LavaFoot") && sc.Contains("CalderaFoot = FloorPaint.CalderaFoot"), "Titan arena: no glowing ring along the crater's foot; the walls stand where the floor's hot seams expect them");
        }

        // Home follows the real clock (owner, build 715 review): a warm camp at night, a small one at dusk, none by day; the fire
        // sits low on the screen under the team's feet, the torches past the widest lineup, the moon behind the team
        check(HomeCampRules.Of(new SceneLight { Mood = Mood.Night, Night = true }) == HomeCampRules.Kind.Night && HomeCampRules.Of(new SceneLight { Mood = Mood.Dusk }) == HomeCampRules.Kind.Dusk
              && HomeCampRules.Of(new SceneLight { Mood = Mood.Day }) == HomeCampRules.Kind.None && HomeCampRules.FireIntensity(HomeCampRules.Kind.Night) > HomeCampRules.FireIntensity(HomeCampRules.Kind.Dusk),
              "Home camp: night is the warm camp, dusk a smaller one, day none");
        double gap = HomeCampRules.FrontRowZ - HomeCampRules.Fire[2];
        check(HomeCampRules.Fire[0] == 0 && gap > 0.6 && gap < 1.2 && HomeCampRules.TorchX > HomeLayout.LineupHalfW && HomeCampRules.MoonYaw == 180f && HomeCampRules.CampEdgeGlow < 1.25f /* NightLights.EdgeShipped */,
              $"Home camp: the fire just in front of the front row ({gap:0.0} m), torches past the lineup, the moon behind the team, a subtler element glow than battles");
        if (root != null)
        {
            string Src2(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
            var ar = Src2("Arena.cs");
            check(ar.Contains("HomeCamp.Build(_scenery.transform, li, tier)") && ar.Contains("(home ? \"|home\" : \"\")") && Src2("App.cs").Contains("home: true") && Src2("BattleController.cs").Contains("home: true"),
                  "Home camp: built for Home only (battles in the same chapter never get it), kept with the menu arena");
            var tc = Src2("App.TeamCamera.cs");
            check(tc.Contains("HomeCamp.FireAt") && tc.Contains($"0.{(int)Math.Round(HomeCampRules.FrontRowZ * 100)}f + (i % 2)")
                  && ar.IndexOf("NightLights.Build(_scenery.transform") < ar.LastIndexOf("CampLight(camp)") && ar.Contains("keptCamp"),
                  "Home camp: the team camera frames the fire with the team (build 47464036142 left it under the nav bar), the camp light comes after the night lights, a kept arena brings its fire back");
        }

        // the least floor value at dusk and night, on every campaign stage
        var dim = new List<string>();
        double minDark = 116 * Math.Pow(FloorPaint.MinLitDark, 1.0 / 3) - 16 - 0.5;
        for (int c = 0; c < GameData.Chapters.Length; c++)
            for (int s = 0; s < 6; s++)
            {
                var li = SceneGen.LightOf(c, s, false, false);
                if (!(li.Night || li.Mood == Mood.Dusk)) continue;
                var (g, _) = SceneGen.LaneValues(c, s, false);
                if (g < minDark && li.LaneLift < FloorPaint.LiftMax - 1e-3) dim.Add($"{c + 1}-{s + 1} L*{g:0}");
            }
        check(dim.Count == 0, $"battle floors: at dusk and night the lit lane floor is at least L* {minDark + 0.5:0}" + (dim.Count > 0 ? ": " + string.Join(", ", dim.Take(8)) : ""));

        // paint cost: one 512 px patch per kind (the phone pays this once per arena; SBPERF logs it in a build)
        var sw = Stopwatch.StartNew(); double worstMs = 0; string worstKind = "";
        foreach (var b in floors)
        {
            sw.Restart(); FloorRgb a = D(b.FloorA), bb = D(b.FloorB), cc = D(b.FloorC); float sum = 0;
            for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++) sum += FloorPaint.Texel(b.Floor, -(x / 511f * 2 - 1) * 7, -(y / 511f * 2 - 1) * 7, ground, a, bb, cc).R;
            double ms = sw.Elapsed.TotalMilliseconds; if (ms > worstMs) { worstMs = ms; worstKind = b.Floor.ToString(); }
        }
        check(worstMs < 1500, $"battle floors: the slowest floor ({worstKind}) paints its 512 px patch in {worstMs:0} ms here");
    }

    // Top-down previews of each floor's 14 m patch over a plain painted ground (the biome's worn colour with noise).
// The floors as RGBA float textures for the Blender mockup (Tools~/scenery/mockup.py): each floored biome without and
    // with the ground detail (FloorPaint.Detail), 14 m at 512 px (the Titan's basalt: 60 m at 1024 px). Alpha comes from
    // painting over black and over white: the floor is linear in the ground under it, so a = 1 - (white - black).
    public static void Textures(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach (var b in Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Append(Biomes.Of(0, true)).Where(b => b.Floor != FloorKind.None))
            foreach (bool detail in new[] { false, true })
            {
                bool wide = FloorPaint.Wide(b.Floor);
                int n = wide ? 1024 : 512; float half = wide ? 30f : FloorPaint.Half;
                FloorPaint.Detail = detail;
                var buf = new float[n * n * 4];
                FloorRgb a = D(b.FloorA), bb = D(b.FloorB), cc = D(b.FloorC), black = new FloorRgb(0, 0, 0), white = new FloorRgb(1, 1, 1);
                System.Threading.Tasks.Parallel.For(0, n, y =>
                {
                    for (int x = 0; x < n; x++)
                    {
                        float wx = (x + 0.5f) / n * 2 * half - half, wz = (y + 0.5f) / n * 2 * half - half;
                        var ob = FloorPaint.Texel(b.Floor, wx, wz, black, a, bb, cc); var ow = FloorPaint.Texel(b.Floor, wx, wz, white, a, bb, cc);
                        float al = wide ? 1 : Math.Clamp(1 - ((ow.R - ob.R) + (ow.G - ob.G) + (ow.B - ob.B)) / 3, 0, 1);
                        int i = (y * n + x) * 4;
                        buf[i] = al > 1e-3f ? ob.R / al : 0; buf[i + 1] = al > 1e-3f ? ob.G / al : 0; buf[i + 2] = al > 1e-3f ? ob.B / al : 0; buf[i + 3] = al;
                    }
                });
                var bytes = new byte[8 + buf.Length * 4];
                BitConverter.GetBytes(n).CopyTo(bytes, 0); BitConverter.GetBytes(half).CopyTo(bytes, 4);
                Buffer.BlockCopy(buf, 0, bytes, 8, buf.Length * 4);
                string path = Path.Combine(dir, b.Name.Replace(' ', '-') + (detail ? "-detail" : "-now") + ".bin");
                File.WriteAllBytes(path, bytes); Console.WriteLine(path);
            }
        FloorPaint.Detail = false;
    }


    public static void Render(string dir)
    {
        Directory.CreateDirectory(dir);
        const int N = 512;
        foreach (var b in Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Append(Biomes.Of(0, true)).Where(b => b.Floor != FloorKind.None))
        {
            var px = new byte[N * N * 3];
            FloorRgb g1 = D(b.Grass) * (1 / 0.9f), worn = D(b.Worn), a = D(b.FloorA), bb = D(b.FloorB), cc = D(b.FloorC);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float half = FloorPaint.Wide(b.Floor) ? 26f : FloorPaint.Half;   // a wide floor: out to the crater walls
                    float wx = (x / (N - 1f) * 2 - 1) * half, wz = -(y / (N - 1f) * 2 - 1) * half + (FloorPaint.Wide(b.Floor) ? FloorPaint.CalderaZ : 0);
                    float e = MathF.Sqrt((wx / 5.4f) * (wx / 5.4f) + ((wz - 0.6f) / 5f) * ((wz - 0.6f) / 5f));
                    var ground = FloorRgb.Lerp(g1, worn, FloorPaint.Smooth(1.42f, 1.0f, e) * 0.92f) * (0.9f + 0.2f * FloorPaint.Fbm(wx * 1.6f, wz * 1.6f, 53, 3));
                    var c = FloorPaint.Texel(b.Floor, wx, wz, ground, a, bb, cc) * 2.2f;   // roughly the lit battle (key x floor lift)
                    int i = (y * N + x) * 3;
                    px[i] = (byte)(Math.Clamp(c.R, 0, 1) * 255); px[i + 1] = (byte)(Math.Clamp(c.G, 0, 1) * 255); px[i + 2] = (byte)(Math.Clamp(c.B, 0, 1) * 255);
                }
            var path = Path.Combine(dir, b.Name.Replace(' ', '-') + ".ppm");
            using var f = File.Create(path);
            var head = System.Text.Encoding.ASCII.GetBytes($"P6\n{N} {N}\n255\n");
            f.Write(head, 0, head.Length); f.Write(px, 0, px.Length);
            Console.WriteLine(path);
        }
    }
}
