// Arena life sounds (#118's creatures and the crows over Thornwick Road and Wraithmoor; 2026-12-05): the sfx_life_* files from
// Tools~/audio/make_life.py, checked from the committed measurement table (size and SHA-256 per row; Tests~ cannot decode
// Ogg), and the wiring: Core/CritterAudio, ArenaLifeView.Callers, Sound.Scene's caller and the crow scatter.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class LifeAudioTests
{
    static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "life-measurements.csv"))) return d.FullName;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var root = Root();
        check(root != null, "life audio: unity/Tools~/audio/life-measurements.csv exists");
        if (root == null) return;
        var audio = Path.Combine(root, "unity", "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "life-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList();
        int C(string n) => head.IndexOf(n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        double V(string[] r, string n) => double.Parse(r[C(n)], NumberStyles.Float, CultureInfo.InvariantCulture);

        // every creature kind with a voice has its file; butterflies stay silent; the crow scatter's file too
        var cues = Enum.GetValues(typeof(CritterKind)).Cast<CritterKind>().Select(CritterAudio.Of).Where(v => v != null).Select(v => v.Value.Cue).ToList();
        check(cues.Count == Enum.GetValues(typeof(CritterKind)).Length - 1 && CritterAudio.Of(CritterKind.Butterfly) == null,
            $"life audio: every creature but the butterfly has a voice ({cues.Count})");
        var want = cues.Concat(new[] { "life_crow" }).Select(c => "sfx_" + c + ".ogg").ToList();
        var missing = want.Where(f => !File.Exists(Path.Combine(audio, f)) || !rows.ContainsKey(f)).ToList();
        check(missing.Count == 0, "life audio: every voice's file exists and is measured" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        using var sha = SHA256.Create();
        var files = rows.Keys.ToList();
        var stale = files.Where(f => !File.Exists(Path.Combine(audio, f)) || rows[f][C("bytes")] != new FileInfo(Path.Combine(audio, f)).Length.ToString()
            || rows[f][C("sha256")] != BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(Path.Combine(audio, f)))).Replace("-", "").ToLowerInvariant()).ToList();
        check(stale.Count == 0, "life audio: the measurements match the files (re-run make_life.py table after editing one)" + (stale.Count > 0 ? " - stale: " + string.Join(", ", stale) : ""));

        // quiet enough to sit inside the bed (-24 LUFS), on target, no clang, audible on a phone
        var bad = new List<string>();
        foreach (var f in files)
        {
            var r = rows[f]; double loud = V(r, "loud400");
            if (Math.Abs(loud - V(r, "target")) > 0.5) bad.Add($"{f} {loud:0.0} vs {V(r, "target"):0.0}");
            if (loud > -23 || loud < -32) bad.Add($"{f} {loud:0.0} outside -32..-23");
            if (V(r, "tp_dbtp") > -6) bad.Add($"{f} {V(r, "tp_dbtp"):0.0} dBTP");
            if (V(r, "clang_db") > -9) bad.Add($"{f} clang {V(r, "clang_db"):0.0}");
            if (V(r, "phone_loud400") < loud - 3) bad.Add($"{f} {loud - V(r, "phone_loud400"):0.0} dB weaker on a phone");
        }
        check(bad.Count == 0, "life audio: calls -32..-23 LUFS on target, <= -6 dBTP, no clang, audible on a phone" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        check(SceneAudioRules.ScatterOf.TryGetValue("forest", out var fo) && fo.Cue == "life_crow" && SceneAudioRules.ScatterOf.TryGetValue("moor", out var mo) && mo.Cue == "life_crow",
            "life audio: crows call far off over the forest (Thornwick Road) and the moor (Wraithmoor Barrows)");

        // ---- wiring ----
        string Src(string f) => File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", f));
        var sound = Src("Sound.cs");
        check(want.All(f => { var k = f.Substring(4, f.Length - 8); return sound.Contains($"[\"{k}\"] = \"sfx_{k}\""); }), "life audio: Sound.Files maps every life cue");
        var life = Src("ArenaLifeView.cs");
        check(life.Contains("Callers.Add((c.Kind, cr.T));") && life.Contains("void OnDestroy() { Callers.Clear(); }"),
            "life audio: the arena life lists its creatures for Sound and clears them when it goes");
        var scene = Src("Sound.Scene.cs");
        check(scene.Contains("Critters(amb);") && scene.Contains("if (pick.T == null || !pick.T.gameObject.activeInHierarchy) return;") && scene.Contains("_critter.panStereo = PanOf(pick.T.position);"),
            "life audio: Sound.Scene calls creatures from where they are, and never reads a creature that is gone (L169)");
    }
}
