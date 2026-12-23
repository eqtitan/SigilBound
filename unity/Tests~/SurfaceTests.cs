// The battlefield surfaces and foliage (Core/Surfaces, Core/Foliage; docs/sigilbound/art/SCENERY.md section 9): every biome has
// a set, every texture it names ships at the right size, the leaf cards keep the kit's boxes and triangle budgets, and the
// client wires them up. `Dump` writes one stage for Tools~/scenery/surface_preview.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class SurfaceTests
{
    static string Unity()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir)) if (Directory.Exists(Path.Combine(dir, "Assets", "Resources", "Scenery"))) return dir;
        return null;
    }

    // The kit's packs as Client/SceneryKit.Parse reads them (submesh 0; the glowing parts are not foliage).
    public static Dictionary<string, PropArrays> Pack(string path)
    {
        var d = new Dictionary<string, PropArrays>(); using var br = new BinaryReader(File.OpenRead(path));
        br.ReadChars(4); int count = br.ReadInt32();
        for (int m = 0; m < count; m++)
        {
            string name = new string(br.ReadChars(br.ReadByte())); int vc = br.ReadInt32(), subs = br.ReadByte(); var ic = Enumerable.Range(0, subs).Select(_ => br.ReadInt32()).ToArray();
            var lo = new[] { br.ReadSingle(), br.ReadSingle(), br.ReadSingle() }; var sz = new[] { br.ReadSingle(), br.ReadSingle(), br.ReadSingle() };
            var a = new PropArrays { Pos = new float[vc * 3], Nrm = new float[vc * 3], Shade = new float[vc], Row = new byte[vc] };
            for (int i = 0; i < vc; i++)
            {
                for (int k = 0; k < 3; k++) a.Pos[i * 3 + k] = lo[k] + (br.ReadInt16() + 32768) / 65535f * sz[k];
                for (int k = 0; k < 3; k++) a.Nrm[i * 3 + k] = br.ReadSByte() / 127f;
                a.Shade[i] = br.ReadByte() / 255f; a.Row[i] = br.ReadByte();
            }
            for (int s = 0; s < subs; s++) { var idx = new int[ic[s]]; for (int i = 0; i < idx.Length; i++) idx[i] = br.ReadUInt16(); if (s == 0) a.Idx = idx; }
            d[name] = a;
        }
        return d;
    }

    static (float[] lo, float[] hi) Box(PropArrays m)
    {
        var lo = new[] { 1e9f, 1e9f, 1e9f }; var hi = new[] { -1e9f, -1e9f, -1e9f };
        for (int i = 0; i < m.Pos.Length; i++) { lo[i % 3] = Math.Min(lo[i % 3], m.Pos[i]); hi[i % 3] = Math.Max(hi[i % 3], m.Pos[i]); }
        return (lo, hi);
    }

    public static void Run(Action<bool, string> check)
    {
        string Few(IEnumerable<string> l) => !l.Any() ? "" : " - " + string.Join("; ", l.Take(5));
        var biomes = Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Append(Biomes.Titan).ToList();
        check(biomes.All(b => Surfaces.Has(b.Name)), "surfaces: every biome has its own ground set" + Few(biomes.Where(b => !Surfaces.Has(b.Name)).Select(b => b.Name)));
        check(!Surfaces.On(0) && Surfaces.On(1) && Surfaces.MeadowMax[0] == 0, "surfaces: Low keeps the plain painted look (no surface reads, no leaf cards, no meadow)");
        string u = Unity(); if (u == null) { check(true, "surfaces: assets not found here (skipped)"); return; }

        // An always-included shader brings its fallback with every variant (URP Lit: 589,824, a build that never ends; L537).
        string setup = File.ReadAllText(Path.Combine(u, "Assets", "Sigilbound", "Editor", "UrpSetup.cs"));
        string list = System.Text.RegularExpressions.Regex.Match(setup, @"RuntimeShaders = \{([^}]*)\}").Groups[1].Value;
        var always = Directory.GetFiles(Path.Combine(u, "Assets", "Sigilbound", "Client", "Shaders"), "*.shader").Select(File.ReadAllText)
            .Select(t => (name: System.Text.RegularExpressions.Regex.Match(t, @"^\s*Shader ""([^""]+)""", System.Text.RegularExpressions.RegexOptions.Multiline).Groups[1].Value, text: t))
            .Where(x => list.Contains("\"" + x.name + "\"")).ToList();
        var falls = always.Where(x => !System.Text.RegularExpressions.Regex.IsMatch(x.text, @"^\s*FallBack Off\s*$", System.Text.RegularExpressions.RegexOptions.Multiline)).Select(x => x.name).ToList();
        check(always.Count >= 4 && falls.Count == 0, $"surfaces: the {always.Count} always-included project shaders fall back to nothing" + Few(falls));

        // The props' read is never inside a branch on the paint's class: at a class border the read came back as not-a-number and
        // every boss lair went white (L538). The compiler moves derivatives back into such a branch, so the branch itself is banned.
        string scenery = always.First(x => x.name == "Sigilbound/Scenery").text; string frag = scenery.Substring(scenery.IndexOf("half4 Frag("));
        check(frag.Contains("Prop(i.posT.xyz") && !System.Text.RegularExpressions.Regex.IsMatch(frag, @"if\s*\(\s*(k\b|paint\.a|on\b)"), "surfaces: the props' surface read is not inside a branch on the paint's class");

        var names = biomes.SelectMany(b => new[] { Surfaces.Of(b).Base, Surfaces.Of(b).Worn }).Concat(Surfaces.PropTextures).Append(Surfaces.LeafAtlas).Distinct().OrderBy(n => n).ToList();
        string sdir = Path.Combine(u, "Assets", "Resources", "Surfaces"); var bad = new List<string>();
        foreach (var n in names)
        {
            var f = Path.Combine(sdir, n + ".png"); if (!File.Exists(f)) { bad.Add(n + " missing"); continue; }
            var h = new byte[26]; using (var s = File.OpenRead(f)) s.Read(h, 0, 26);
            int W(int o) => h[o] << 24 | h[o + 1] << 16 | h[o + 2] << 8 | h[o + 3];
            if (W(16) != 1024 || W(20) != 1024 || h[25] != 6) bad.Add($"{n} {W(16)}x{W(20)} type {h[25]}");
        }
        if (Directory.Exists(sdir)) bad.AddRange(Directory.GetFiles(sdir, "*.png").Select(Path.GetFileNameWithoutExtension).Where(n => !names.Contains(n)).Select(n => n + " ships but nothing uses it"));
        check(bad.Count == 0, $"surfaces: the {names.Count} textures ship at 1024 x 1024 with four channels, and each one is used" + Few(bad));

        // the leaf cards: no more triangles than the kit's mesh, inside its box (a little over: leaves are not lumps), clean arrays
        var over = new List<string>(); var box = new List<string>(); var broken = new List<string>(); int leafy = 0; double worst = 0;
        foreach (var pack in new[] { "props", "story_act1", "story_act2" })
            foreach (var kv in Pack(Path.Combine(u, "Assets", "Resources", "Scenery", pack + ".bytes")))
            {
                var o = Foliage.Leafy(kv.Key, kv.Value); if (o == null) continue; leafy++;
                if (o.Tris > kv.Value.Tris) over.Add($"{kv.Key} {o.Tris} > {kv.Value.Tris}");
                var (a, b) = Box(kv.Value); var (c, d) = Box(o);
                for (int k = 0; k < 3; k++) { double g = Math.Max(a[k] - c[k], d[k] - b[k]); worst = Math.Max(worst, g); if (g > Math.Max(0.5, 0.1 * (b[k] - a[k])) || k == 1 && a[k] - c[k] > 0.3) box.Add($"{kv.Key} axis {k} +{g:0.00} m"); }
                if (o.Idx.Any(i => i < 0 || i >= o.Vertices) || o.Pos.Concat(o.Nrm).Concat(o.Card).Any(f => float.IsNaN(f) || float.IsInfinity(f)) || o.Vertices > 65000) broken.Add(kv.Key);
                var again = Foliage.Leafy(kv.Key, kv.Value); if (!again.Pos.SequenceEqual(o.Pos)) broken.Add(kv.Key + " differs from run to run");
            }
        check(leafy >= 12 && over.Count == 0, $"foliage: {leafy} props get leaf cards with no more triangles than their lumps had" + Few(over));
        check(box.Count == 0, $"foliage: the cards stay in the prop's box, so the scene generator's sight lines hold (worst {worst:0.00} m)" + Few(box));
        check(broken.Count == 0, "foliage: valid, repeatable meshes" + Few(broken));
        string quality = File.ReadAllText(Path.Combine(u, "Assets", "Sigilbound", "Client", "Quality.cs"));
        check(quality.Contains("QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;"), "surfaces: a texture's own anisotropic level counts on every quality level (never forced, L540)");
        // the battle camera hides props by their box: a leafy tree keeps the kit mesh's box, or trees vanish from the fight
        string kit = File.ReadAllText(Path.Combine(u, "Assets", "Sigilbound", "Client", "SceneryKit.cs")); int at = kit.IndexOf("public static Mesh Leafy("); string make = kit.Substring(at, kit.IndexOf("return _leafy[name] = mesh;") - at);
        check(make.Contains("mesh.bounds = src.bounds;") && !make.Contains("RecalculateBounds"), "foliage: a leafy prop keeps the kit mesh's box, so the battle camera hides no more trees than before");

        // the meadow: only outside the fight and off the road, inside its triangle allowance
        var mead = new List<string>(); int most = 0;
        for (int c = 0; c < GameData.Chapters.Length; c++) for (int s = 0; s < GameData.StagesPerChapter; s++) for (int tier = 0; tier < 4; tier++)
        {
            var L = SceneGen.Generate(c, s, false, tier); var m = Surfaces.Meadow(L.Biome, tier, L.Seed, L.WaterZ, L.Path); most = Math.Max(most, m.Count);
            if (m.Count > Surfaces.MeadowMax[tier]) mead.Add($"{c + 1}-{s + 1} {m.Count}");
            foreach (var k in m) if (ArenaFloor.Ring(k.X, k.Z) < 1.38 || k.Size > 0.85 || L.WaterZ > 0 && k.Z > L.WaterZ - 2) { mead.Add($"{c + 1}-{s + 1} at {k.X:0.0},{k.Z:0.0}"); break; }
        }
        check(mead.Count == 0 && most > 500 && Surfaces.MeadowMax[3] * Surfaces.ClumpTris <= 7200, $"meadow: grass grows outside the fighting ring, off the road and the water (most {most} clumps, {most * Surfaces.ClumpTris} triangles)" + Few(mead));
    }

    static string Colours(Biome b)
    {
        string A(string[] a) => a == null ? "null" : "[" + string.Join(",", a.Select(x => $"\"{x}\"")) + "]";
        string S(string v) => v == null ? "null" : $"\"{v}\"";
        return $"\"grass\":{S(b.Grass)},\"grass2\":{S(b.Grass2)},\"wornc\":{S(b.Worn)},\"hill\":{S(b.Hill)},\"rock\":{S(b.Rock)},\"bark\":{S(b.Bark)},\"tuft\":{S(b.Tuft)},\"cloth\":{S(b.Cloth)},\"sil\":{S(b.Sil)},\"water\":{S(b.Water)},\"mote\":{S(b.MoteColor)},\"leaves\":{A(b.Leaves)},\"strata\":{A(b.Strata)},\"top\":{S(b.SkyTop)},\"bot\":{S(b.SkyBottom)},\"style\":{S(b.Style)},\"flag\":{(b.Ruins ? "true" : "false")},\"glowLeaves\":{(b.GlowLeaves ? "true" : "false")}";
    }

    // One stage for the preview: scene.json (layout, light, surfaces) and meshes.bin (every mesh used, leaf cards built).
    public static void Dump(string dir, int c, int s, int tier)
    {
        Directory.CreateDirectory(dir); string u = Unity(); var ci = CultureInfo.InvariantCulture;
        SceneGenTests.Dump(Path.Combine(dir, "layouts.json"), tier);
        var L = SceneGen.Generate(c, s, false, tier); var set = Surfaces.Of(L.Biome); var meshes = new Dictionary<string, PropArrays>();
        foreach (var pack in new[] { "props", "story_act1", "story_act2" })
            foreach (var kv in Pack(Path.Combine(u, "Assets", "Resources", "Scenery", pack + ".bytes"))) if (!meshes.ContainsKey(kv.Key)) meshes[kv.Key] = (Surfaces.On(tier) ? Foliage.Leafy(kv.Key, kv.Value) : null) ?? kv.Value;
        meshes["@meadow"] = Foliage.MeadowMesh(Surfaces.Meadow(L.Biome, tier, L.Seed, L.WaterZ, L.Path), (x, z) => (float)L.Height(x, z));
        using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "meshes.bin"))))
        {
            bw.Write(meshes.Count);
            foreach (var kv in meshes)
            {
                var m = kv.Value; var n = Encoding.ASCII.GetBytes(kv.Key); bw.Write(n.Length); bw.Write(n); bw.Write(m.Vertices); bw.Write(m.Idx.Length);
                for (int i = 0; i < m.Vertices; i++)
                {
                    for (int k = 0; k < 3; k++) bw.Write(m.Pos[i * 3 + k]); for (int k = 0; k < 3; k++) bw.Write(m.Nrm[i * 3 + k]);
                    bw.Write(m.Shade[i]); bw.Write((float)m.Row[i]); for (int k = 0; k < 4; k++) bw.Write(m.Card != null ? m.Card[i * 4 + k] : 0f);
                }
                foreach (int i in m.Idx) bw.Write(i);
            }
        }
        string F(double v) => v.ToString("0.###", ci);
        File.WriteAllText(Path.Combine(dir, "surfaces.json"), $"{{\"base\":\"{set.Base}\",\"worn\":\"{set.Worn}\",\"baseTile\":{F(set.BaseTile)},\"wornTile\":{F(set.WornTile)},\"relief\":{F(set.Relief)},\"wet\":{F(set.Wet)},\"blossom\":{(set.Blossom ? "true" : "false")},\"classes\":[{string.Join(",", Enumerable.Range(0, 16).Select(Surfaces.ClassOf))}],\"propTile\":[{string.Join(",", Surfaces.PropTile.Select(v => F(v)))}],{Colours(L.Biome)}}}");
        File.WriteAllText(Path.Combine(dir, "stage.txt"), $"{c} {s}");
        Console.WriteLine($"wrote {dir}: {c + 1}-{s + 1} {L.Biome.Name}, meadow {meshes["@meadow"].Tris} tris");
    }
}
