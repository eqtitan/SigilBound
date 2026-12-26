// The arenas' small creatures and drifting cloud shadows (Core/ArenaLife): every stage and every setting.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class ArenaLifeTests
{
    public static void Run(Action<bool, string> check)
    {
        var missing = Enumerable.Range(0, Biomes.Count).Select(Biomes.ByIndex).Where(b => !ArenaLife.Has(b)).Select(b => b.Name).ToList();
        check(missing.Count == 0, $"arena life: every one of the {Biomes.Count} lands has its creatures" + Few(missing));

        var bad = new List<string>(); var empty = new List<string>(); int stages = 0, total = 0;
        for (int ch = 1; ch <= GameData.Chapters.Length; ch++)
            for (int st = 0; st < GameData.StagesPerChapter; st++)
                foreach (bool hard in new[] { false, true })
                {
                    List<CritterSpot> before = null; stages++;
                    for (int tier = 0; tier < 4; tier++)
                    {
                        var L = SceneGen.Generate(ch, st, hard, tier); var c = ArenaLife.Critters(L); string at = $"{ch}-{st + 1}{(hard ? "H" : "")} t{tier}";
                        if (tier == 0 && c.Count > 0) bad.Add(at + " creatures on Low");
                        if (c.Count > PerfBudgets.CreatureCap[tier]) bad.Add(at + $" {c.Count} creatures");
                        if (tier == 2) { total += c.Count; if (c.Count < 2) empty.Add($"{at}: {c.Count}"); }
                        foreach (var s in c)
                        {
                            if (s.Way == CritterWay.Glide) { double up = s.Y - L.Height(s.X, s.Z); if (up < ArenaLife.GlideLo - 0.01 || up > ArenaLife.GlideHi + 0.01) bad.Add(at + $" {s.Kind} flies at {up:0.0} m"); continue; }
                            if (SceneCameras.InLane(s.X, s.Z, s.Range)) bad.Add(at + $" {s.Kind} on the lane");
                            if (L.WaterZ > 0 && s.Z > L.WaterZ) bad.Add(at + $" {s.Kind} in the water");
                            if (L.Items.Any(p => p.Layer != Layer.Tuft && (p.X - s.X) * (p.X - s.X) + (p.Z - s.Z) * (p.Z - s.Z) < p.R * p.R)) bad.Add(at + $" {s.Kind} inside a piece");
                        }
                        if (c.Any(s => !ArenaLife.OnScreen(BattleLayout.View(BattleLayout.DefaultCamera, 16.0 / 9.0, false), 16.0 / 9.0, new V3(s.X, s.Y, s.Z)))) bad.Add(at + " off screen at 16:9");
                        before = c;
                    }
                    var again = ArenaLife.Critters(SceneGen.Generate(ch, st, hard, 3));
                    if (!again.SequenceEqual(before)) bad.Add($"{ch}-{st + 1} not the same twice");
                }
        check(bad.Count == 0, $"arena life: {stages} stages, on screen, off the lane, out of the water and the props, within the caps, none on Low" + Few(bad));
        check(empty.Count <= stages / 50, $"arena life: a stage on High has {total / (double)stages:0.0} creatures on average; {empty.Count} have fewer than two" + Few(empty));

        check(ArenaLife.Away(-1, out _) == 0 && ArenaLife.Away(0, out _) == 0 && ArenaLife.Away(5, out _) == 1 && ArenaLife.Away(1000, out _) == 0 && ArenaLife.Away(1, out bool up1) > 0 && up1 && ArenaLife.Away(ArenaLife.FlyOff + ArenaLife.StayAway + 1, out bool up2) > 0 && !up2,
            "arena life: a startled bird flies off, stays away and comes back");
        var day = new SceneLight(); var night = new SceneLight { Night = true };
        check(ArenaLife.CloudShade(day, false, false) <= 0.35 && ArenaLife.CloudShade(night, false, false) < ArenaLife.CloudShade(day, false, false) && ArenaLife.CloudShade(day, true, false) == 0 && ArenaLife.CloudShade(day, false, true) == 0,
            "clouds: a soft shade by day, fainter at night, none on the Titan, none with Reduce motion");
        check(ArenaLife.AtNight(CritterKind.Songbird) == CritterKind.Moth && ArenaLife.AtNight(CritterKind.Crow) == CritterKind.Crow, "arena life: at night moths and bats take over from songbirds, butterflies and hawks");
    }
    static string Few(List<string> l) => l.Count == 0 ? "" : $" - {l.Count}: " + string.Join("; ", l.Take(6));
}
