// Scene audio (owner feedback 2026-12-04: harsh audio; ambience, music, crossfades): loudness, true peak, loop seams,
// clicks and brightness of every amb_/music_ file, from the committed measurement table that Tools~/audio/scene_audio.py
// writes (BS.1770-4 LUFS, 4x true peak, seam and click detectors; the Ogg files cannot be decoded here). Each row carries
// the file's size and SHA-256, so a sound re-encoded without a fresh measurement fails. Plus the rules in
// Core/SceneAudioRules: a bed per biome, night and Home variants, equal-power fades, the duck and the size budget.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class SceneAudioTests
{
    static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "scene-measurements.csv"))) return d.FullName;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var root = Root();
        check(root != null, "scene audio: unity/Tools~/audio/scene-measurements.csv exists");
        if (root == null) return;
        var audio = Path.Combine(root, "unity", "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "scene-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList();
        int C(string n) => head.IndexOf(n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        double V(string[] r, string n) => double.TryParse(r[C(n)], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

        // every scene file has a fresh row (size and hash match the file on disk)
        var files = Directory.GetFiles(audio, "*.ogg").Select(Path.GetFileName).Where(f => f.StartsWith("amb_") || f.StartsWith("music_")).OrderBy(f => f).ToList();
        var missing = files.Where(f => !rows.ContainsKey(f)).ToList();
        check(missing.Count == 0, $"scene audio: every amb_/music_ file ({files.Count}) is measured" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        using var sha = SHA256.Create();
        var stale = files.Where(f => rows.ContainsKey(f)).Where(f =>
        {
            var b = File.ReadAllBytes(Path.Combine(audio, f));
            return rows[f][C("bytes")] != b.Length.ToString() || rows[f][C("sha256")] != BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }).ToList();
        check(stale.Count == 0, "scene audio: the measurements match the files (re-run scene_audio.py table after editing a sound)" + (stale.Count > 0 ? " - stale: " + string.Join(", ", stale) : ""));

        var bad = new List<string>();
        foreach (var f in files.Where(rows.ContainsKey))
        {
            var r = rows[f]; bool mono = V(r, "ch") == 1;
            double lufs = V(r, "lufs") + (mono ? 3.01 : 0);   // a mono file plays from both speakers: +3 dB as heard
            double tp = V(r, "tp_dbtp");
            bool music = f.StartsWith("music_"), sting = f == "music_victory.ogg", point = f.StartsWith("amb_pt_");
            if (sting) { if (Math.Abs(V(r, "loud400") + (mono ? 3.01 : 0) + 11) > 2 || tp > -1) bad.Add($"{f} sting {V(r, "loud400"):0.0}/{tp:0.0}"); }
            else if (music) { if (Math.Abs(lufs + 16) > 1 || tp > -1) bad.Add($"{f} {lufs:0.0} LUFS/{tp:0.0} dBTP"); }
            else if (Math.Abs(lufs + 24) > 2 || tp > -3) bad.Add($"{f} {lufs:0.0} LUFS/{tp:0.0} dBTP");
            if (V(r, "clipped_runs") > 0) bad.Add($"{f} clipped");
        }
        check(bad.Count == 0, "scene audio: music -16 LUFS +-1 and <= -1 dBTP, beds and positional loops -24 +-2 and <= -3 dBTP, the sting's loudest 400 ms -11 +-2, nothing clipped (AUDIO_STANDARD 2)" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));

        // loops meet themselves: no step at the wrap, no change of texture (at most 2.5x the file's own window-to-window change; act 2 was 3.4x until its loop point was re-arranged, L271)
        var seams = files.Where(rows.ContainsKey).Where(f => f != "music_victory.ogg").Where(f =>
            V(rows[f], "seam_jump") > 4 || V(rows[f], "seam_spec") > 2.5).ToList();
        check(seams.Count == 0, "scene audio: every loop is seamless (wrap step <= 4x the sample-to-sample RMS; texture change <= 2.5x)" + (seams.Count > 0 ? " - " + string.Join(", ", seams) : ""));
        // music without mechanical ticks (music_titan had 243 in 70 s); beds keep their crackles (fire, embers)
        var ticks = files.Where(f => f.StartsWith("music_") && rows.ContainsKey(f)).Where(f => V(rows[f], "clicks") / Math.Max(1, V(rows[f], "dur_s")) * 60 > 15).ToList();
        check(ticks.Count == 0, "scene audio: no music ticks more than 15 times a minute" + (ticks.Count > 0 ? " - " + string.Join(", ", ticks) : ""));
        // brightness (the owner's "harsh"): presence 2.5-6 kHz over the body; insect and bird beds are bright by nature
        var bright = files.Where(rows.ContainsKey).Where(f => V(rows[f], "presence_db") > (f.StartsWith("music_") ? -12.5 : 13)).ToList();
        check(bright.Count == 0, "scene audio: presence <= -12.5 dB on music, <= +13 dB on beds (meadow was +19.9)" + (bright.Count > 0 ? " - " + string.Join(", ", bright) : ""));
        // The size in the APK (190 MB gate). Unity re-encodes every clip at its import quality (AudioImportRules), so the
        // shipped size follows duration, not the source bytes (L269): beds Vorbis 0.35 at 24 kHz ~56 kbps stereo / 32 mono,
        // music 0.45 ~112 kbps stereo at 44.1 kHz / 48 mono at 32 kHz. The 2026-12-04 main set (8 beds, then at 32 kHz) came to about 6.7 MB.
        double Kbps(string f) { var r = rows[f]; bool mono = V(r, "ch") == 1; return f.StartsWith("amb_") ? (mono ? 32 : 56) : (mono ? 48 : 112); }
        double apk = files.Where(rows.ContainsKey).Sum(f => V(rows[f], "dur_s") * Kbps(f) * 1000 / 8);
        check(apk <= 9_000_000, $"scene audio: amb_/music_ about {apk / 1e6:0.0} MB in the APK at the import qualities (budget 9 MB)");

        // ---- rules ----
        var src = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", "Sound.cs"));
        var bedTable = Regex.Match(src, "Beds = new Dictionary<string, string>\\s*\\{([^}]*)\\}").Groups[1].Value;
        var keys = Regex.Matches(bedTable, "\\[\"([A-Za-z_]+)\"\\] = \"amb_([A-Za-z_]+)\"").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => "amb_" + m.Groups[2].Value + ".ogg");
        var used = SceneAudioRules.ThemeBeds.Concat(SceneAudioRules.NightOf.Values).Concat(new[] { "caldera", "home_day", "home_dusk", "home_night" }).Distinct().ToList();
        var noFile = used.Where(b => !keys.ContainsKey(b) || !files.Contains(keys[b])).ToList();
        check(SceneAudioRules.ThemeBeds.Length == Biomes.Count && noFile.Count == 0, $"scene audio: all {Biomes.Count} biomes, the Titan, night and Home name beds that ship" + (noFile.Count > 0 ? " - " + string.Join(", ", noFile) : ""));
        var reused = new[] { 2, 4, 7, 10, 12, 15, 16 }.Where(i => new[] { "wind", "meadow", "shore", "storm" }.Contains(SceneAudioRules.ThemeBeds[i])).ToList();
        check(reused.Count == 0, "scene audio: badlands, ruins, crystal badlands, harbor, barrows, glass desert and the crag have beds of their own");
        check(SceneAudioRules.BedFor(0, false, true) == "forest_night" && SceneAudioRules.BedFor(0, false, false) == "forest" && SceneAudioRules.BedFor(3, true, true) == "caldera",
            "scene audio: night stops play the night bed; the Titan always the caldera");
        check(SceneAudioRules.HomeBed(Mood.Night, 12) == "home_night" && SceneAudioRules.HomeBed(Mood.Dusk, 12) == "home_dusk" && SceneAudioRules.HomeBed(Mood.Day, 23) == "home_day"
              && SceneAudioRules.HomeBed(null, 10) == "home_day" && SceneAudioRules.HomeBed(null, 18) == "home_dusk" && SceneAudioRules.HomeBed(null, 2) == "home_night",
            "scene audio: Home follows the real sky (or the device hour): day camp, dusk, firelit night");
        var cues = Regex.Matches(src, "\\[\"([A-Za-z_]+)\"\\] = \"sfx_").Cast<Match>().Select(m => m.Groups[1].Value).ToHashSet();
        check(SceneAudioRules.ScatterOf.Values.All(s => cues.Contains(s.Cue)), "scene audio: every scatter cue is a sound the game ships");
        bool equalPower = Enumerable.Range(0, 11).All(i => Math.Abs(Math.Pow(SceneAudioRules.FadeIn(i / 10f), 2) + Math.Pow(SceneAudioRules.FadeOut(i / 10f), 2) - 1) < 1e-4);
        check(equalPower, "scene audio: crossfades are equal-power (no dip in the middle)");
        check(SceneAudioRules.CombatDuckDb(0) == 0 && SceneAudioRules.CombatDuckDb(3) < 0 && SceneAudioRules.CombatDuckDb(8) <= SceneAudioRules.CombatDuckDb(3)
              && SceneAudioRules.DuckUltDb < SceneAudioRules.DuckBusyDb && SceneAudioRules.DuckAttackDbPerSec > SceneAudioRules.DuckReleaseDbPerSec,
            "scene audio: the duck deepens with combat voices, deeper for an ultimate, fast in and slow out");
        var scene = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", "Sound.Scene.cs"));
        var bc = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", "BattleController.cs"));
        check(bc.Contains("Sound.I?.Duck(SceneAudioRules.DuckUltDb") && scene.Contains("R.FadeIn(") && scene.Contains("R.FadeOut(") && scene.Contains("_stingUntil"),
            "scene audio: ultimates duck the music; music and beds fade equal-power and the menu theme waits for the victory sting");
        var kit = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", "SceneryKit.cs"));
        var scen = File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", "Scenery.cs"));
        check(kit.Contains("Sound.RegisterPoint(") && scen.Contains("Sound.RegisterWater(") && files.Contains("amb_pt_fire.ogg") && files.Contains("amb_pt_water.ogg"),
            "scene audio: fire props and the shoreline sound where they stand");
        // Build 47479345512: a fading voice read a destroyed prop's Transform in LateUpdate (smoke tour exceptions). Every
        // read of a point goes through the destroyed-object check, props unregister on destroy, scene unloads clear all.
        var where = Regex.Match(scene, "static Vector3 Where\\(Point p, Vector3 ear\\)\\s*\\{([^}]*)\\}").Groups[1].Value;
        var points = Regex.Match(scene, "void Points\\(float amb\\)\\s*\\{(.*?)\\n        \\}", RegexOptions.Singleline).Groups[1].Value;
        check(where.TrimStart().StartsWith("if (Gone(p))") && points.Contains("_points.RemoveAll(Gone)") && Regex.Matches(points, "Gone\\(v\\.P\\)").Count >= 2
              && scene.Contains("OnDestroy() => Unregister(transform)") && scene.Contains("sceneUnloaded += _ => ClearPoints()")
              && scene.Contains("static bool Gone(Point p) => p == null || p.T == null"),
            "scene audio: positional points never read a destroyed prop (null-checked before every read, unregistered on destroy, cleared on scene unload)");
    }
}
