// Import quality per sound (owner decision audio-quality, 2026-12-05): Core/AudioQuality, applied by the editor's
// AudioImportRules. Checks the decision's classes, that the import rule uses it, and the saving by perf's fitted size model.
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using Sigilbound.Core;

static class AudioQualityTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "sfx-loudness.csv"))) { root = d.FullName; break; }
        check(root != null, "audio quality: the measurement table is found");
        if (root == null) return;

        // the owner's classes: 0.35 for long sounds, 0.5 for the most-heard short ones, 0.45 for the Home theme
        bool classes = AudioQuality.For("music_battle.ogg") == 0.35f && AudioQuality.For("music_titan.ogg") == 0.35f && AudioQuality.For("music_menu.ogg") == 0.45f
            && AudioQuality.For("amb_forest.ogg") == 0.35f && AudioQuality.For("sfx_titan_roar.ogg") == 0.35f && AudioQuality.For("sfx_lair_bell.ogg") == 0.35f
            && AudioQuality.For("sfx_ult_seraphine.ogg") == 0.35f && AudioQuality.For("sfx_transform_ashmira.ogg") == 0.35f
            && AudioQuality.For("sfx_hit_blade_2.ogg") == 0.5f && AudioQuality.For("sfx_armour_plate.ogg") == 0.5f && AudioQuality.For("sfx_crit.ogg") == 0.5f
            && AudioQuality.For("sfx_swing_heavy.ogg") == 0.5f && AudioQuality.For("sfx_cast_flame.ogg") == 0.5f && AudioQuality.For("sfx_stun.ogg") == 0.5f
            && AudioQuality.For("sfx_kill.ogg") == 0.5f && AudioQuality.For("sfx_arrow.ogg") == 0.5f && AudioQuality.For("sfx_ui_tap_3.ogg") == 0.5f
            && AudioQuality.For("sfx_reveal_mythical.ogg") == 0.5f && AudioQuality.For("coin.ogg") == 0.5f && AudioQuality.For("hurt.ogg") == 0.5f
            && AudioQuality.For("big_kill.ogg") == 0.5f && AudioQuality.For("sfx_summon_legendary.ogg") == 0.5f && AudioQuality.For("sfx_summon_rare.ogg") == 0.5f;
        check(classes, "audio quality: music, ambience, set-pieces and ultimates at 0.35; hits, armour, crits, swings, casts, statuses, deaths, arrows, UI, the big kill, reveals and summon fanfares at 0.5; the Home theme at 0.45");
        var rules = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Editor", "Audio", "AudioImportRules.cs"));
        check(rules.Contains("s.quality = Sigilbound.Core.AudioQuality.For(file);") && rules.Contains("GetVersion() => 7"),
            "audio quality: AudioImportRules imports with Core/AudioQuality (and re-imports: version 7)");

        // the saving, by perf's fitted model (#136: seconds x channels x (32 + 64 q) kbps / 8 x 0.5636), against the old rule
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "sfx-loudness.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList(); int cf = head.IndexOf("file"), cs = head.IndexOf("sec"), cc = head.IndexOf("ch");
        double Old(string f) => f.StartsWith("amb_") ? 0.35 : f.StartsWith("music_") ? 0.45 : 0.5;
        double Kb(double sec, int ch, double q) => sec * ch * (32 + 64 * q) / 8 * 0.5636;
        double before = 0, after = 0;
        foreach (var r in lines.Skip(1).Select(l => l.Split(',')))
        {
            double sec = double.Parse(r[cs], CultureInfo.InvariantCulture); int ch = int.Parse(r[cc]);
            before += Kb(sec, ch, Old(r[cf])); after += Kb(sec, ch, AudioQuality.For(r[cf]));
        }
        check(before - after >= 600 && before - after <= 900, $"audio quality: saves about {(before - after) / 1024:0.00} MB in the APK by the fitted model (decision: about 0.70)");
    }
}
