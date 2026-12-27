// The home town (Core/Town.cs, docs/sigilbound/art/TOWN.md): every menu it stands for has a building, the baked files are
// whole and small enough, and the seasons change by date. Where the signs land on screen needs the game's camera, so the
// tours check that at every display shape (the SBTOWN line, App.TownLine).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class TownTests
{
    static readonly string Root = Assets();
    static readonly string[] Ids = { "battle", "summon", "heroes", "trials", "news", "market", "achievements", "calendar", "titan", "quests", "help" };

    static string Assets()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "Assets/Sigilbound"))) return Path.Combine(d.FullName, "Assets");
        return "Assets";
    }

    static (int verts, int[] tris, string error) Pack(string file)
    {
        using var br = new BinaryReader(new MemoryStream(File.ReadAllBytes(file)));
        if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "SBT1") return (0, null, "bad header");
        int n = br.ReadInt32(), subs = br.ReadInt32(); if (subs != 3) return (n, null, subs + " parts, not 3");
        var len = new int[subs]; for (int i = 0; i < subs; i++) len[i] = br.ReadInt32();
        br.BaseStream.Position += 24;   // the box the positions are packed into
        long left = br.BaseStream.Length - br.BaseStream.Position - 4L * len.Sum();
        if (n <= 0 || left <= 0 || left % n != 0) return (n, null, "cut short");
        br.BaseStream.Position += left;
        for (int s = 0; s < subs; s++) for (int i = 0; i < len[s]; i++) { int v = br.ReadInt32(); if (v < 0 || v >= n) return (n, null, "an index leaves the mesh"); }
        return (n, len.Select(l => l / 3).ToArray(), null);
    }

    public static void Run(Action<bool, string> check)
    {
        check(Town.Places.Select(p => p.Id).OrderBy(x => x).SequenceEqual(Ids.OrderBy(x => x)), "Town: one building for each menu (" + string.Join(", ", Town.Places.Select(p => p.Id)) + ")");
        string signs = File.ReadAllText(Path.Combine(Root, "Sigilbound/Client/App.Town.cs"));
        var unsigned = Ids.Where(id => !signs.Contains("case \"" + id + "\":")).ToList();
        check(unsigned.Count == 0, "Town: every building has a sign and a page" + (unsigned.Count == 0 ? "" : " BROKEN " + string.Join(", ", unsigned)));

        // Two buildings standing in each other, or on the team's square.
        var close = new List<string>();
        for (int i = 0; i < Town.Places.Length; i++)
            for (int k = i + 1; k < Town.Places.Length; k++)
            {
                TownPlace a = Town.Places[i], b = Town.Places[k];
                if (Math.Abs(a.X - b.X) < a.HalfW + b.HalfW && Math.Abs(a.Z - b.Z) < 2.4f) close.Add(a.Id + " in " + b.Id);
            }
        for (int count = 1; count <= 4; count++)
            for (int i = 0; i < count; i++)
            {
                var (x, z) = Town.HeroSpot(i, count);
                foreach (var p in Town.Places) if (Math.Abs(p.X - x) < p.HalfW + 0.5f && Math.Abs(p.Z - z) < 1.2f) close.Add($"hero {i} of {count} in {p.Id}");
            }
        check(close.Count == 0, "Town: buildings and the team stand clear of each other" + (close.Count == 0 ? "" : " BROKEN " + string.Join(" | ", close.Distinct())));

        check(Town.Season(new DateTime(2026, 12, 1)) == "krampus" && Town.Season(new DateTime(2026, 12, 31, 23, 59, 0)) == "krampus"
            && Town.Season(new DateTime(2027, 1, 1)) == "" && Town.Season(new DateTime(2026, 11, 30, 23, 59, 0)) == "", "Town: Krampus comes on 1 December and leaves on 1 January");

        // Both versions ship whole, and stay within what a phone draws and downloads.
        long total = 0;
        foreach (var tag in new[] { "", "_krampus" })
        {
            string dir = Path.Combine(Root, "Resources/Town/");
            var missing = new[] { $"town{tag}.bytes", $"ramp{tag}.png", $"glow{tag}.png", $"ground{tag}.jpg" }.Where(f => !File.Exists(dir + f)).ToList();
            check(missing.Count == 0, $"Town{tag}: its four files ship" + (missing.Count == 0 ? "" : " BROKEN " + string.Join(", ", missing)));
            if (missing.Count > 0) continue;
            var (verts, tris, error) = Pack(dir + $"town{tag}.bytes");
            check(error == null && tris.Sum() <= 52000, $"Town{tag}: the baked mesh is whole and at most 52,000 triangles ({(error ?? tris.Sum() + " triangles, " + verts + " points")})");
        }
        foreach (var f in Directory.GetFiles(Path.Combine(Root, "Resources/Town")).Where(f => !f.EndsWith(".meta"))) total += new FileInfo(f).Length;
        check(total < 5_000_000, $"Town: both versions together under 5 MB ({total / 1e6:0.0} MB)");
    }
}
