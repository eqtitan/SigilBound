// The moving paintings on the mode cards: when they move, that each has the files and the shader pass it needs, and that the
// shader ships in the build (Core/LivingArtRules.cs, Client/LivingArt.cs, Shaders/SigilLivingArt.shader).
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class LivingArtTests
{
    static string Unity()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            foreach (var c in new[] { d.FullName, Path.Combine(d.FullName, "unity") })
                if (File.Exists(Path.Combine(c, "Assets", "Sigilbound", "Editor", "UrpSetup.cs"))) return c;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var all = LivingArtRules.Scenes;
        check(all.All(s => LivingArtRules.Life(0, false, s) == ArtLife.Still && LivingArtRules.Life(3, false, s) == ArtLife.Still), "living art: Reduce motion keeps every painting still, on every quality");
        check(all.All(s => LivingArtRules.Life(1, true, s) == ArtLife.Full && LivingArtRules.Life(3, true, s) == ArtLife.Full), "living art: every painting moves from Medium up");
        check(all.All(s => LivingArtRules.Life(0, true, s) == (s == LivingArtRules.Portrait ? ArtLife.Still : ArtLife.Calm)), "living art: Low only moves the lights, and keeps a portrait still");
        check(LivingArtRules.Life(3, true, "bg_title") == ArtLife.Still && LivingArtRules.Life(3, true, null) == ArtLife.Still, "living art: a picture without a scene stays still");

        int at60 = 0, at30 = 0; float last = -10;
        for (int i = 0; i < 120; i++) if (LivingArtRules.Due(i / 60f, last)) { last = i / 60f; at60++; }
        last = -10; for (int i = 0; i < 60; i++) if (LivingArtRules.Due(i / 30f, last)) { last = i / 30f; at30++; }
        check(at60 == 60 && at30 == 60, $"living art: redrawn 30 times a second whether the menus run at 60 or 30 ({at60 / 2}, {at30 / 2})");
        var big = LivingArtRules.Size(1400, 1300, 1024, 950); var phone = LivingArtRules.Size(300, 745, 412, 1024);
        check(big.w <= 1024 * 1.25f + 1 && Math.Abs(big.w / (float)big.h - 1400f / 1300) < 0.01f && phone == (300, 745), $"living art: a card's texture is its own size on a phone and stops near the painting's on a tablet ({phone}, {big})");

        string u = Unity(); if (u == null) { check(true, "living art: assets not found here (skipped)"); return; }
        string skin = Path.Combine(u, "Assets", "Resources", "Skin");
        var missing = all.Where(s => s != LivingArtRules.Portrait).SelectMany(s => new[] { s + ".jpg", s + "_live.png" }.Concat(LivingArtRules.HasSky(s) ? new[] { s + "_sky.jpg" } : new string[0]))
            .Where(f => !File.Exists(Path.Combine(skin, f))).ToList();
        check(missing.Count == 0, "living art: every painting has its mask, and its sky where something passes behind" + string.Join(", ", missing));
        var bad = all.Where(s => s != LivingArtRules.Portrait).Where(s => { var b = File.ReadAllBytes(Path.Combine(skin, s + "_live.png")); return b[18] != 1 || b[22] != 1 || b[25] != 6; }).ToList();
        check(bad.Count == 0, "living art: the masks are 256x256 with four channels" + string.Join(", ", bad));

        string sh = File.ReadAllText(Path.Combine(u, "Assets", "Sigilbound", "Client", "Shaders", "SigilLivingArt.shader"));
        var passes = Regex.Matches(sh, @"Pass \{ Name ""(\w+)""").Select(m => m.Groups[1].Value).ToList();
        check(string.Join(",", passes) == "Campaign,Hard,Dungeons,Arena,Titan,Portrait,Calm" && passes.Count == LivingArtRules.CalmPass + 1
            && all.Select((s, i) => s.Replace("mode_", "").Equals(passes[i], StringComparison.OrdinalIgnoreCase)).All(x => x), "living art: the shader's passes are in the rules' order");
        check(File.ReadAllText(Path.Combine(u, "Assets", "Sigilbound", "Editor", "UrpSetup.cs")).Contains("\"Sigilbound/LivingArt\""), "living art: the shader is Always Included in the build");
        // Flash effects: every strike of lightning is scaled by the setting.
        string hard = sh.Substring(sh.IndexOf("float3 Hard(")); hard = hard.Substring(0, hard.IndexOf("float3 Dungeons("));
        check(Regex.Matches(hard, @"Strike\(").Count == 3 && hard.Contains("(Strike(s) + 0.7 * Strike(s - 0.30)) * _Flash") && hard.Contains("Strike(fs) * _Flash"), "living art: Settings > Flash effects dims all the lightning");
    }
}
