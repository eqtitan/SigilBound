// The UI sound family (audio plan item 2, 2026-12-05): the sfx_ui_* files from Tools~/audio/make_ui.py, checked from the
// committed measurement table (size and SHA-256 per row; Tests~ cannot decode Ogg), plus the wiring in Core/UiAudio,
// Sound.Files, Ui.Button / BackButton and the claim, train, upgrade and rank-up call sites.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class UiAudioTests
{
    static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "ui-measurements.csv"))) return d.FullName;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var root = Root();
        check(root != null, "ui audio: unity/Tools~/audio/ui-measurements.csv exists");
        if (root == null) return;
        var audio = Path.Combine(root, "unity", "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "ui-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList();
        int C(string n) => head.IndexOf(n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        double V(string[] r, string n) => double.Parse(r[C(n)], NumberStyles.Float, CultureInfo.InvariantCulture);
        double Loud(string key) => V(rows["sfx_" + key + ".ogg"], "loud400");

        // every key has a file and a fresh row (ui_tap with its two variants)
        var files = UiAudio.All.Select(k => "sfx_" + k + ".ogg").Concat(new[] { "sfx_ui_tap_2.ogg", "sfx_ui_tap_3.ogg" }).ToList();
        var missing = files.Where(f => !File.Exists(Path.Combine(audio, f)) || !rows.ContainsKey(f)).ToList();
        check(missing.Count == 0, $"ui audio: all {files.Count} UI files exist and are measured" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        if (missing.Count > 0) return;
        using var sha = SHA256.Create();
        var stale = files.Where(f =>
        {
            var b = File.ReadAllBytes(Path.Combine(audio, f));
            return rows[f][C("bytes")] != b.Length.ToString() || rows[f][C("sha256")] != BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }).ToList();
        check(stale.Count == 0, "ui audio: the measurements match the files (re-run make_ui.py table after editing a UI sound)" + (stale.Count > 0 ? " - stale: " + string.Join(", ", stale) : ""));

        // levels (AUDIO_STANDARD UI row): on target +-0.5, taps and ticks inside -20 +-2, nothing louder than -15 (the summon
        // reveals start at -13), true peak <= -6 dBTP, the clang band under -9 dB, and audible on a phone (within 3 dB)
        var bad = new List<string>();
        foreach (var f in files)
        {
            var r = rows[f]; double loud = V(r, "loud400");
            if (Math.Abs(loud - V(r, "target")) > 0.5) bad.Add($"{f} {loud:0.0} vs {V(r, "target"):0.0}");
            if (loud > -15) bad.Add($"{f} {loud:0.0} louder than -15");
            if (V(r, "tp_dbtp") > -6) bad.Add($"{f} {V(r, "tp_dbtp"):0.0} dBTP");
            if (V(r, "clang_db") > -9) bad.Add($"{f} clang {V(r, "clang_db"):0.0}");
            if (V(r, "phone_loud400") < loud - 3) bad.Add($"{f} {loud - V(r, "phone_loud400"):0.0} dB quieter on a phone");
            if (V(r, "dur_s") > 1.5) bad.Add($"{f} {V(r, "dur_s"):0.00} s long");
        }
        foreach (var k in new[] { UiAudio.Tap, UiAudio.Back, UiAudio.ToggleOn, UiAudio.ToggleOff, UiAudio.Deny })
            if (Math.Abs(Loud(k) + 20) > 2) bad.Add($"{k} {Loud(k):0.0} outside -20 +-2");
        check(bad.Count == 0, "ui audio: UI sounds on target, taps -20 +-2, none over -15, <= -6 dBTP, no clang, audible on a phone, <= 1.5 s" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        // sized by importance: small < medium < large reward, level up < rank up, day claim < day 7, taps under all of them
        bool ladder = Loud(UiAudio.RewardS) < Loud(UiAudio.RewardM) && Loud(UiAudio.RewardM) < Loud(UiAudio.RewardL)
            && Loud(UiAudio.LevelUp) < Loud(UiAudio.RankUp) && Loud(UiAudio.Calendar) < Loud(UiAudio.CalendarBig)
            && new[] { UiAudio.RewardS, UiAudio.LevelUp, UiAudio.Calendar }.All(k => Loud(k) > Loud(UiAudio.Tap));
        check(ladder, "ui audio: rewards, level-ups and claims get bigger with what they give, and all sit over the tap");
        check(UiAudio.Login(6, 7) == UiAudio.CalendarBig && UiAudio.Login(13, 7) == UiAudio.CalendarBig && UiAudio.Login(0, 7) == UiAudio.Calendar && UiAudio.Login(5, 7) == UiAudio.Calendar,
            "ui audio: the login claim's last day of the week plays the bigger sound");
        double apk = files.Sum(f => V(rows[f], "dur_s") * V(rows[f], "ch") * 64_000 / 8);
        check(apk <= 150_000, $"ui audio: the UI set is about {apk / 1000:0} KB in the APK (allowance 150 KB, AUDIO_PLAN section 8)");

        // ---- wiring ----
        var client = Path.Combine(root, "unity", "Assets", "Sigilbound", "Client");
        string Src(string f) => File.ReadAllText(Path.Combine(client, f));
        var sound = Src("Sound.cs");
        check(UiAudio.All.All(k => sound.Contains($"[\"{k}\"] = \"sfx_{k}\"")), "ui audio: Sound.Files maps every UI key to its sfx_ui_ file");
        var ui = Src("Ui.cs");
        check(ui.Contains("_tapKey ?? (k == Kind.Chip ? UiAudio.ToggleOn : k == Kind.ChipOn ? UiAudio.ToggleOff : UiAudio.Tap)")
              && Regex.IsMatch(ui, @"_tapKey = UiAudio\.Back;[^
]*\s*bool hit = Button\(r, """", Kind\.Secondary\);\s*_tapKey = null;")
              && Regex.IsMatch(ui, @"EventType\.MouseUp && hitR\.Contains\(Event\.current\.mousePosition\) && !covered && GUI\.enabled && !Scroller\.WasDragging\)\s*Sound\.I\?\.Play\(UiAudio\.Deny"),
            "ui audio: buttons tap, chips tick on and off, Back falls, a disabled button answers with the soft deny (not while covered or dragging)");
        var screens = Src("Screens.cs");
        check(screens.Contains("string snd = UiAudio.Login(G.S.loginDay, LoginRewards.Length); var rw = G.ClaimLogin(); Save(); Sound.I?.Play(snd);"),
            "ui audio: the login claim plays the calendar sound, chosen before the day is counted");
        check(Regex.Matches(screens, @"int lv0 = h\.level; G\.Train\(h, (false|true)\); Save\(\); if \(h\.level > lv0\) \{ Sound\.I\?\.Play\(UiAudio\.LevelUp\); Toast\(\$""\{Hero\(h\.id\)\.ShortName\} reached level \{h\.level\}\.""\); \}").Count == 2,
            "ui audio: training a hero to a new level plays the level-up run and says so in a toast (both Train buttons; no information by sound alone)");
        check(screens.Contains("G.ClaimQuest(q.Id); if (rw != null) { Save(); Sound.I?.Play(UiAudio.RewardS);")
              && Src("ExtrasScreens.cs").Contains("Sound.I?.Play(UiAudio.RewardM)")
              && Src("TrialsScreens.cs").Contains("Sound.I?.Play(UiAudio.RewardL)")
              && Src("RankUpPanel.cs").Contains("Sound.I?.Play(UiAudio.RankUp)"),
            "ui audio: quests, achievements and the arena week pay out small, medium and large; rank-ups play the rank-up chord");
        var claims = new[] { "Screens.cs", "ExtrasScreens.cs", "TrialsScreens.cs" }.Sum(f => Regex.Matches(Src(f), @"Claim\w*\([^)]*\);[^\n]{0,60}Play\(""coin""\)").Count);
        check(claims == 0, "ui audio: no claim plays the battle coin any more");
    }
}
