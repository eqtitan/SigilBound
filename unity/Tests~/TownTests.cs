// The home town (Core/Town.cs, docs/sigilbound/art/TOWN.md): every menu it stands for has a building, the pictures are
// whole and small enough, and the seasons change by date. How the lettering fits needs the game's fonts, so the tours check
// that at every display shape (the SBTOWN line, App.TownLine).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    // Width and height from a JPEG's frame header; (0, 0) when it isn't a whole JPEG.
    static (int w, int h) Jpeg(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8 || d[^2] != 0xFF || d[^1] != 0xD9) return (0, 0);
        for (int i = 2; i + 9 < d.Length && d[i] == 0xFF; i += 2 + (d[i + 2] << 8 | d[i + 3]))
            if (d[i + 1] >= 0xC0 && d[i + 1] <= 0xC2) return (d[i + 7] << 8 | d[i + 8], d[i + 5] << 8 | d[i + 6]);
        return (0, 0);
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

        // On every shape of screen each building's door is in the picture, below the top bar and above the bottom edge.
        var off = new List<string>();
        foreach (double shape in new[] { 21 / 9.0, 19.5 / 9, 16 / 9.0, 4 / 3.0 })
            foreach (var p in Town.Places) { var (x, y) = Town.OnScreen(p.X, 0, p.Z - p.Foot, (float)shape); if (x < 0.03f || x > 0.97f || y < 0.12f || y > 0.97f) off.Add($"{p.Id} at {shape:0.00} ({x:0.00}, {y:0.00})"); }
        check(off.Count == 0, "Town: every building is on screen from 4:3 to 21:9" + (off.Count == 0 ? "" : " BROKEN " + string.Join(" | ", off)));

        // The town fills the screen: the outermost names stand near the sides of a window, the gate and the lowest name near the ends of a phone.
        float At(string id, float shape, bool across) { var p = Town.Find(id); var (x, y) = Town.OnScreen(p.X, 0, p.Z - p.Foot, shape); return across ? x : y; }
        check(At("news", 5 / 3f, true) < 0.10f && At("trials", 5 / 3f, true) > 0.88f && At("quests", 19.5f / 9, false) > 0.80f, $"Town: no unused space round it (news {At("news", 5 / 3f, true):0.00}, trials {At("trials", 5 / 3f, true):0.00} across a window; quests {At("quests", 19.5f / 9, false):0.00} down a phone)");

        // Room between the buildings (owner, 2026-12-27: "very cramped"): on a phone no two places' fronts share a spot, side by side or one over the other.
        var tight = new List<string>();
        foreach (var a in Town.Places) foreach (var b in Town.Places)
        {
            if (string.CompareOrdinal(a.Id, b.Id) >= 0) continue;
            var (ax, ay) = Town.OnScreen(a.X, 0, a.Z - a.Foot, 19.5f / 9); var (bx, by) = Town.OnScreen(b.X, 0, b.Z - b.Foot, 19.5f / 9);
            if (Math.Abs(ax - bx) < 0.11f && Math.Abs(ay - by) < 0.19f) tight.Add($"{a.Id} by {b.Id} ({Math.Abs(ax - bx):0.00}, {Math.Abs(ay - by):0.00})");
        }
        check(tight.Count == 0, "Town: there is room between the buildings" + (tight.Count == 0 ? "" : " BROKEN " + string.Join(" | ", tight)));

        // Every place stands on ground of its own (owner, 2026-12-28: "contrasting lines between the different areas"): a building
        // moved without its terrace would stand in the street.
        var ground = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(Root, "../Tools~/scenery/town_areas.py")), @"""(\w+)"": \((-?[\d.]+), (-?[\d.]+), ([\d.]+), ([\d.]+),")
            .ToDictionary(m => m.Groups[1].Value, m => Enumerable.Range(2, 4).Select(i => float.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        var adrift = Town.Places.Where(p => !ground.TryGetValue(p.Id, out var g) || Math.Abs(p.X - g[0]) > g[2] * 0.5f || Math.Abs(p.Z - g[1]) > g[3] * 0.7f).Select(p => p.Id).ToList();
        check(adrift.Count == 0, "Town: every building stands on its own terrace" + (adrift.Count == 0 ? "" : " BROKEN " + string.Join(", ", adrift)));

        // The trail of light starts by the team and ends at the building's door.
        var lost = Town.Places.Where(p => { var t = Town.TrailTo(p); var (ax, az) = Town.Along(t, 0); var (bx, bz) = Town.Along(t, 1); return Math.Abs(ax - Town.SquareX) > 4 || Math.Abs(az - Town.SquareZ) > 4 || Math.Abs(bx - p.X) > p.HalfW + 1 || Math.Abs(bz - (p.Z - p.Foot)) > 1.5; }).Select(p => p.Id).ToList();
        check(lost.Count == 0, "Town: the trail of light runs from the team to the door" + (lost.Count == 0 ? "" : " BROKEN " + string.Join(", ", lost)));

        // Whatever waits to be collected has a chest at its place (owner, 2026-12-31: "completed quest how can the user see that?"):
        // on the place's own terrace.
        var g0 = new Game(null, 5);
        var held = Waiting.For(g0).Select(w => w.Place).Concat(new[] { "quests", "achievements", "calendar", "trials" }).Distinct().ToList();
        var chestless = held.Where(id => { var c = Town.Chest(id); var p = Town.Find(id); return c == (0f, 0f, 0f) || p == null || !ground.TryGetValue(id, out var g) || Math.Pow((c.x - g[0]) / g[2], 2) + Math.Pow((c.z - g[1]) / g[3], 2) > 1; }).ToList();
        check(chestless.Count == 0, "Town: a chest stands at every place that holds a reward" + (chestless.Count == 0 ? "" : " BROKEN " + string.Join(", ", chestless)));
        var daily = GameData.DailyQuests.Where(q => q.Id != "all").ToList();   // "all" fills up as the others are collected
        foreach (var q in daily) g0.BumpQuest(q.Id, q.Goal);
        var ready = Waiting.For(g0).Where(w => w.Quest).Select(w => w.Id).ToList();
        var unseen = daily.Where(q => !ready.Contains("day:" + q.Id)).Select(q => q.Id).ToList();
        check(unseen.Count == 0 && ready.Distinct().Count() == ready.Count, $"Town: every finished quest waits in the list once ({ready.Count})" + (unseen.Count == 0 ? "" : " BROKEN " + string.Join(", ", unseen)));

        // The arena behind the town leaves nothing on the heroes: a night stop's element glow made them pale and glassy at Home
        // (owner's phone, 2026-12-27). Whatever NightLights turns on for heroes, the town sets for itself and hands back.
        string view = File.ReadAllText(Path.Combine(Root, "Sigilbound/Client/TownView.cs"));
        var left = new[] { ("NightRimId", "0f", "_nightRimWas"), ("EnvNightId", "1f", "_envNightWas"), ("EdgeId", "0f", "_edgeWas") }
            .Where(g => !view.Contains($"SetGlobalFloat({g.Item1}, {g.Item2})") || !view.Contains($"SetGlobalFloat({g.Item1}, {g.Item3})")).Select(g => g.Item1).ToList();
        check(left.Count == 0, "Town: the arena's night light is off the heroes and comes back after" + (left.Count == 0 ? "" : " BROKEN " + string.Join(", ", left)));

        // Both versions ship whole: the picture, what moves in it, and the shared effects.
        string dir = Path.Combine(Root, "Resources/Town/");
        foreach (var tag in new[] { "", "_krampus" })
        {
            var missing = new[] { $"town{tag}.bytes", $"spots{tag}.txt", "fx.bytes" }.Where(f => !File.Exists(dir + f)).ToList();
            check(missing.Count == 0, $"Town{tag}: its files ship" + (missing.Count == 0 ? "" : " BROKEN " + string.Join(", ", missing)));
            if (missing.Count > 0) continue;
            var (w, h) = Jpeg(File.ReadAllBytes(dir + $"town{tag}.bytes"));
            // tall enough for a 4:3 tablet at the widest lens it uses
            check(w >= 2600 && w <= 2900 && Town.TanWide * h / w >= Town.Wide(4 / 3f) / (4 / 3f), $"Town{tag}: the picture is whole, sharp enough and covers a 4:3 screen ({w} x {h})");
            var spots = File.ReadAllLines(dir + $"spots{tag}.txt").Where(l => l.Length > 0).Select(l => l.Split(' ')).ToList();
            var bad = spots.Where(l => !((l[0] == "flame" || l[0] == "coldflame" || l[0] == "lamp" || l[0] == "lava") && l.Length == 5 || l[0] == "swirl" && l.Length == 6) || l.Skip(1).Any(v => !float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))).ToList();
            check(bad.Count == 0 && spots.Count(l => l[0] == "swirl") == 1 && spots.Count(l => l[0] == "lava") == 1 && spots.Count(l => l[0].EndsWith("flame")) >= 6, $"Town{tag}: its fires, lamps, portal and lava are listed ({spots.Count})" + (bad.Count == 0 ? "" : " BROKEN " + string.Join(" ", bad[0])));
        }
        long total = Directory.GetFiles(dir).Where(f => !f.EndsWith(".meta")).Sum(f => new FileInfo(f).Length);
        check(total < 5_000_000, $"Town: both versions together under 5 MB ({total / 1e6:0.0} MB)");
    }
}
