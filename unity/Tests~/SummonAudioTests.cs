// Summon reveal audio (audio plan item 1, 2026-12-05): the five sfx_reveal_<rarity> fanfares from Tools~/audio/make_summon.py,
// checked from the committed measurement table (Tests~ cannot decode Ogg; each row carries the file's size and SHA-256, so a
// re-encoded sound without a fresh row fails), plus the wiring: Core/RevealAudio, Sound.Files, Sound.Reveal and the two
// call sites, and the owner-clip renderer's duck numbers equal to the game's.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class SummonAudioTests
{
    static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "summon-measurements.csv"))) return d.FullName;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var root = Root();
        check(root != null, "summon audio: unity/Tools~/audio/summon-measurements.csv exists");
        if (root == null) return;
        var audio = Path.Combine(root, "unity", "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "summon-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList();
        int C(string n) => head.IndexOf(n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        double V(string[] r, string n) => double.Parse(r[C(n)], NumberStyles.Float, CultureInfo.InvariantCulture);

        // one key and one file per rarity, every one measured and fresh
        int nRar = Enum.GetValues(typeof(Rarity)).Length;
        check(RevealAudio.Keys.Length == nRar && RevealAudio.DuckDb.Length == nRar && RevealAudio.HoldS.Length == nRar,
            $"summon audio: RevealAudio has a reveal, a duck and a hold for each of the {nRar} rarities");
        var files = RevealAudio.Keys.Select(k => "sfx_" + k + ".ogg").ToList();
        var missing = files.Where(f => !File.Exists(Path.Combine(audio, f)) || !rows.ContainsKey(f)).ToList();
        check(missing.Count == 0, "summon audio: every reveal file exists and is measured" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        if (missing.Count > 0) return;
        using var sha = SHA256.Create();
        var stale = files.Where(f =>
        {
            var b = File.ReadAllBytes(Path.Combine(audio, f));
            return rows[f][C("bytes")] != b.Length.ToString() || rows[f][C("sha256")] != BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }).ToList();
        check(stale.Count == 0, "summon audio: the measurements match the files (re-run make_summon.py table after editing a reveal)" + (stale.Count > 0 ? " - stale: " + string.Join(", ", stale) : ""));

        // levels: each on its target (+-0.5) inside the stings row (-11 +-2 LUFS loudest 400 ms as played; Common may sit
        // just under it as the smallest reveal), true peak decoded <= -1 dBTP, the clang band (2-5 kHz) under -9 dB of the file
        var bad = new List<string>();
        foreach (var f in files)
        {
            var r = rows[f]; double loud = V(r, "loud400"), tgt = V(r, "target");
            if (Math.Abs(loud - tgt) > 0.5) bad.Add($"{f} {loud:0.0} vs target {tgt:0.0}");
            if (loud > -9 || loud < -14) bad.Add($"{f} {loud:0.0} outside -14..-9");
            if (V(r, "tp_dbtp") > -1) bad.Add($"{f} {V(r, "tp_dbtp"):0.0} dBTP");
            if (V(r, "clang_db") > -9) bad.Add($"{f} clang {V(r, "clang_db"):0.0} dB");
        }
        check(bad.Count == 0, "summon audio: reveals on their targets, <= -1 dBTP, clang band under -9 dB" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));

        // the ladder: each rarity louder and longer than the one below, on full range and (within 0.5 dB) on a phone speaker
        var ladder = new List<string>();
        for (int i = 1; i < files.Count; i++)
        {
            var a = rows[files[i - 1]]; var b = rows[files[i]];
            if (V(b, "loud400") <= V(a, "loud400")) ladder.Add($"{files[i]} not louder than {files[i - 1]}");
            if (V(b, "dur_s") <= V(a, "dur_s")) ladder.Add($"{files[i]} not longer than {files[i - 1]}");
            if (V(b, "phone_loud400") < V(a, "phone_loud400") - 0.5) ladder.Add($"{files[i]} quieter on a phone than {files[i - 1]} ({V(b, "phone_loud400"):0.0} vs {V(a, "phone_loud400"):0.0})");
        }
        check(ladder.Count == 0, "summon audio: each rarity's reveal is bigger than the last (louder, longer; phone speaker within 0.5 dB)" + (ladder.Count > 0 ? " - " + string.Join("; ", ladder) : ""));
        double apk = files.Sum(f => V(rows[f], "dur_s") * V(rows[f], "ch") * 64_000 / 8);   // Vorbis 0.5 ~ 64 kbps a channel
        check(apk <= 300_000, $"summon audio: the reveals are about {apk / 1000:0} KB in the APK (allowance 300 KB, AUDIO_PLAN section 8)");

        // ---- the stone breaking open (Tools~/audio/make_opening.py), from its own table ----
        var ol = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "opening-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        head = ol[0].Split(',').ToList(); var open = ol.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        var of = RevealAudio.OpenKeys.Concat(new[] { RevealAudio.Burst, RevealAudio.BurstBig }).Select(k => "sfx_" + k + ".ogg").ToList(); var ob = new List<string>();
        foreach (var f in of)
        {
            var path = Path.Combine(audio, f); if (!File.Exists(path) || !open.TryGetValue(f, out var r)) { ob.Add(f + " missing or not measured"); continue; }
            if (r[C("sha256")] != BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant()) ob.Add(f + " stale (re-run make_opening.py table)");
            if (Math.Abs(V(r, "loud400") - V(r, "target")) > 0.5 || V(r, "tp_dbtp") > -1 || V(r, "clang_db") > -9) ob.Add($"{f} {V(r, "loud400"):0.0} LUFS, {V(r, "tp_dbtp"):0.0} dBTP, clang {V(r, "clang_db"):0.0} dB");
        }
        check(ob.Count == 0, "summon audio: the opening's sounds exist, are measured, on target, <= -1 dBTP, clang band under -9 dB" + (ob.Count > 0 ? " - " + string.Join("; ", ob) : ""));
        if (ob.Count == 0)
        {
            var ups = RevealAudio.OpenKeys.Select(k => open["sfx_" + k + ".ogg"]).ToList();
            check(ups.Select((r, i) => Math.Abs(V(r, "dur_s") - StoneOpening.BurstAt(i)) < 0.03).All(x => x), "summon audio: each build-up lasts exactly to the burst (make_opening.py has Core/StoneOpening's seconds)");
            check(ups.Zip(ups.Skip(1), (a, b) => V(b, "phone_loud400") > V(a, "phone_loud400") - 0.5).All(x => x), "summon audio: the build-ups grow on a phone speaker too (within 0.5 dB, L276)");
            check(ups.All(r => V(r, "hush_db") < -35), "summon audio: the held breath before the burst is silent");
            check(ups.Zip(ups.Skip(1), (a, b) => V(b, "loud400") > V(a, "loud400")).All(x => x) && V(open["sfx_open_burst.ogg"], "loud400") > V(ups[1], "loud400") && V(open["sfx_open_burst_big.ogg"], "loud400") > V(ups[4], "loud400"), "summon audio: the build-ups grow with rarity and the burst is louder than what led to it");
            double okb = of.Sum(f => V(open[f], "dur_s") * V(open[f], "ch") * 64_000 / 8); check(okb <= 300_000, $"summon audio: the opening is about {okb / 1000:0} KB in the APK (allowance 300 KB)");
        }

        // ---- wiring ----
        var client = Path.Combine(root, "unity", "Assets", "Sigilbound", "Client");
        var sound = File.ReadAllText(Path.Combine(client, "Sound.cs"));
        var keysMapped = RevealAudio.Keys.All(k => sound.Contains($"[\"{k}\"] = \"sfx_{k}\""));
        check(keysMapped, "summon audio: Sound.Files maps every reveal key to its sfx_reveal_ file");
        check(RevealAudio.OpenKeys.Concat(new[] { RevealAudio.Burst, RevealAudio.BurstBig }).All(k => sound.Contains($"[\"{k}\"] = \"sfx_{k}\"")) && sound.Contains("name.StartsWith(\"open_\")) return Bus.Sting"), "summon audio: Sound.Files maps the opening's sounds, on a bus the tap can't steal from");
        var scene = File.ReadAllText(Path.Combine(client, "Sound.Scene.cs"));
        check(Regex.IsMatch(scene, @"public void Reveal\(Rarity r\)[\s\S]{0,200}Play\(RevealAudio\.Key\(r\), 1, 1, 0\)[\s\S]{0,120}Duck\(RevealAudio\.Duck\(r\), RevealAudio\.Hold\(r\)\)"),
            "summon audio: Sound.Reveal plays the rarity's reveal without jitter and holds the music duck");
        var screens = File.ReadAllText(Path.Combine(client, "Screens.cs"));
        var summon = Regex.Match(screens, @"void DoSummon\([\s\S]*?Vfx\.I\.Burst").Value;
        check(summon.Contains("Sound.I?.Reveal(best)") && !summon.Contains("Play(\"cast\"") && !summon.Contains("Play(best"),
            "summon audio: a summon plays one reveal by the best rarity (not the old cast + fanfare stack)");
        var orchard = File.ReadAllText(Path.Combine(client, "OrchardScreen.cs"));
        check(Regex.IsMatch(orchard, @"void AwakenMythical\(\)[\s\S]{0,300}Sound\.I\?\.Reveal\(Rarity\.Mythical\)"),
            "summon audio: awakening the Mythical plays the Mythical reveal");

        // the owner's clips were rendered with the game's duck (summon_clips.py DUCK/HOLD == RevealAudio)
        var py = File.ReadAllText(Path.Combine(root, "unity", "Tools~", "audio", "summon_clips.py"));
        Dictionary<string, double> Dict(string name)
        {
            var body = Regex.Match(py, name + @" = \{([^}]*)\}").Groups[1].Value;
            return Regex.Matches(body, "\"(\\w+)\": (-?[0-9.]+)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
        }
        var duck = Dict("DUCK"); var hold = Dict("HOLD");
        var names = new[] { "common", "rare", "epic", "legendary", "mythical" };
        bool same = names.Length == nRar && names.Select((n, i) => duck.TryGetValue(n, out var d) && hold.TryGetValue(n, out var h)
            && Math.Abs(d - RevealAudio.DuckDb[i]) < 1e-6 && Math.Abs(h - RevealAudio.HoldS[i]) < 1e-6).All(x => x);
        check(same, "summon audio: the clip renderer's duck and hold equal Core/RevealAudio's");
    }
}
