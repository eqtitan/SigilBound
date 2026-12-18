using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Loudness and true peak of the combat and effects sounds (AUDIO_STANDARD section 2; the 2026-12-04 combat pass, owner:
// "pots and pans"). Decoding Vorbis here would need a codec, so Tools~/audio/sfx_audit.py measures every shipped .ogg
// (BS.1770-4, sfx_measure.py) into Tools~/audio/sfx-loudness.csv with each file's sha256: a file changed without a
// re-measure fails here, as does a row that is out of its bus row. Music and ambience are measured but not gated here.
static class SfxLoudnessTests
{
    // category -> (target loudest-400 ms LUFS as played, tolerance, true-peak ceiling dBTP)
    static readonly Dictionary<string, (double target, double tol, double tp)> Row = new Dictionary<string, (double, double, double)>
    {
        ["hit"] = (-13, 2, -1), ["armour"] = (-13, 2, -1), ["crit"] = (-13, 2, -1), ["swing"] = (-13, 2, -1), ["cast"] = (-13, 2, -1),
        ["status"] = (-13, 2, -1), ["death"] = (-13, 2, -1), ["sting"] = (-11, 2, -1), ["ult"] = (-11, 2, -1), ["ui"] = (-20, 2, -6),
    };

    public static void Run(Action<bool, string> check)
    {
        string dir = AppContext.BaseDirectory, unity = null;
        for (int i = 0; i < 8 && dir != null && unity == null; i++, dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "Tools~", "audio", "sfx-loudness.csv"))) unity = dir;
        if (unity == null) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "sfx loudness: Tools~/audio/sfx-loudness.csv not found" + (ci ? "" : " (skipped)")); return; }
        var audio = Path.Combine(unity, "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(unity, "Tools~", "audio", "sfx-loudness.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',');
        int Col(string n) => Array.IndexOf(head, n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(c => c[Col("file")]);
        double D(string[] r, string k) => double.Parse(r[Col(k)], CultureInfo.InvariantCulture);

        // 1. the table is current: one row per shipped .ogg, same bytes
        var files = Directory.GetFiles(audio, "*.ogg").Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToList();
        var stale = new List<string>();
        using (var sha = SHA256.Create())
            foreach (var f in files)
            {
                if (!rows.TryGetValue(f, out var r)) { stale.Add(f + " (no row)"); continue; }
                var b = File.ReadAllBytes(Path.Combine(audio, f));
                var h = string.Concat(sha.ComputeHash(b).Select(x => x.ToString("x2")));
                if (h != r[Col("sha256")]) stale.Add(f + " (changed)");
            }
        stale.AddRange(rows.Keys.Where(k => !files.Contains(k)).Select(k => k + " (row, no file)"));
        check(stale.Count == 0, $"sfx loudness: the measurement table covers all {files.Count} shipped sounds as they are (re-run Tools~/audio/sfx_audit.py)"
            + (stale.Count > 0 ? " — " + string.Join(", ", stale.Take(6)) : ""));

        // 2. every combat and effects file inside its bus row: loudness, true peak, no clipped samples
        var gated = rows.Values.Where(r => Row.ContainsKey(r[Col("category")])).ToList();
        var loud = gated.Where(r => { var g = Row[r[Col("category")]]; return Math.Abs(D(r, "loud") - g.target) > g.tol; }).Select(r => $"{r[0]} {D(r, "loud"):0.0}").ToList();
        check(loud.Count == 0, $"sfx loudness: {gated.Count} combat and effects sounds sit in their AUDIO_STANDARD row (battle -13, stings and ultimates -11, UI -20 LUFS, +-2)"
            + (loud.Count > 0 ? " — " + string.Join(", ", loud.Take(6)) : ""));
        var hot = gated.Where(r => D(r, "tp") > Row[r[Col("category")]].tp || D(r, "clip") > 0).Select(r => $"{r[0]} {D(r, "tp"):0.0} dBTP").ToList();
        check(hot.Count == 0, "sfx loudness: no combat or effects sound over -1 dBTP (UI -6) and none with clipped samples (was 63 of 207 files)"
            + (hot.Count > 0 ? " — " + string.Join(", ", hot.Take(6)) : ""));

        // 3. variants of one sound within 2 LU; heavier weapons never quieter than light ones
        var sets = gated.GroupBy(r => r[Col("set")]).Where(g => g.Count() > 1).ToList();
        var wide = sets.Where(g => g.Max(r => D(r, "loud")) - g.Min(r => D(r, "loud")) > 2).Select(g => g.Key).ToList();
        check(wide.Count == 0, $"sfx loudness: every variant set within 2 LU ({sets.Count} sets)" + (wide.Count > 0 ? " — " + string.Join(", ", wide) : ""));
        double Mean(string set) { var s = gated.Where(r => r[Col("set")] == set).ToList(); return s.Count == 0 ? double.NaN : s.Average(r => D(r, "loud")); }
        var order = new[] { ("sfx_hit_heavy", "sfx_hit_blade"), ("sfx_hit_blade", "sfx_hit_daggers"), ("sfx_hit_shield", "sfx_hit_daggers"), ("sfx_hit_unarmed", "sfx_hit_daggers"),
                            ("sfx_swing_heavy", "sfx_swing_blade"), ("sfx_swing_heavy", "sfx_swing_daggers") };
        var upside = order.Where(o => !(Mean(o.Item1) >= Mean(o.Item2) - 0.2)).Select(o => $"{o.Item1} {Mean(o.Item1):0.0} < {o.Item2} {Mean(o.Item2):0.0}").ToList();
        check(upside.Count == 0, "sfx loudness: heavy weapons land at least as loud as blades and daggers (the audit found a hammer 5.5 LU under a dagger)"
            + (upside.Count > 0 ? " — " + string.Join(", ", upside) : ""));

        // 4. the pots and pans: the metal layers that play on every hit stop ringing and stay out of the clang band
        var metal = gated.Where(r => r[Col("set")] == "sfx_armour_plate" || r[Col("set")] == "sfx_armour_mail" || r[Col("set")] == "sfx_crit").ToList();
        var ring = metal.Where(r => D(r, "ring_ms") > 250).Select(r => $"{r[0]} {D(r, "ring_ms"):0} ms").ToList();
        check(metal.Count >= 13 && ring.Count == 0, $"sfx loudness: plate, mail and crit layers stop ringing within 250 ms in the 2-5 kHz band ({metal.Count} files; plate rang 340-430 ms, the crit 385-710 ms)"
            + (ring.Count > 0 ? " — " + string.Join(", ", ring.Take(6)) : ""));
        var clang = metal.Where(r => r[Col("set")] != "sfx_armour_mail" && D(r, "harsh_db") > -15).Select(r => $"{r[0]} {D(r, "harsh_db"):0.0} dB").ToList();
        check(clang.Count == 0, "sfx loudness: plate armour and the crit accent keep 2-5 kHz at least 15 dB under the whole sound" + (clang.Count > 0 ? " — " + string.Join(", ", clang.Take(6)) : ""));

        // 5. mono where it is fine (the short one-shots the code pans), and every element has an ultimate signature
        var mono = new[] { "hit", "armour", "crit", "swing" };
        var stereo = gated.Where(r => mono.Contains(r[Col("category")]) && r[Col("ch")] != "1").Select(r => r[0]).ToList();
        check(stereo.Count == 0, "sfx loudness: hits, armour, crits and swings ship mono (the game pans them; half the size)" + (stereo.Count > 0 ? " — " + string.Join(", ", stereo.Take(6)) : ""));
        var els = Sigilbound.Core.GameData.Elements.Concat(Sigilbound.Core.GameData.Heroes.Select(h => h.Element)).Distinct().Select(e => e.ToString()).Select(   // in-battle elements (Sin once a Sin ships)
            e => "sfx_ult_" + e.ToLowerInvariant() + ".ogg").ToList();
        var noUlt = els.Where(e => !rows.TryGetValue(e, out var r) || r[Col("category")] != "ult").ToList();
        check(noUlt.Count == 0, $"sfx loudness: an ultimate signature for each of the {els.Count} elements" + (noUlt.Count > 0 ? " — missing: " + string.Join(", ", noUlt) : ""));

        // 6. the mix in code: bus rules, per-beat limits, ducking under ultimates (Client/Sound.cs, BattleController.cs)
        var client = Path.Combine(unity, "Assets", "Sigilbound", "Client");
        var snd = File.ReadAllText(Path.Combine(client, "Sound.cs"));
        var buses = Regex.Match(snd, "enum Bus \\{([^}]*)\\}").Groups[1].Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        var rules = Regex.Matches(snd, "new BusRule\\(([^)]*)\\),\\s*// (\\w+)").Cast<Match>()
            .Select(m => (bus: m.Groups[2].Value, a: m.Groups[1].Value.Split(',').Select(s => s.Trim().TrimEnd('f')).ToArray())).ToList();
        bool order2 = rules.Count == buses.Count && rules.Select(r => r.bus).SequenceEqual(buses);
        int Arg(string bus, int i) => int.Parse(rules.First(r => r.bus == bus).a[i], CultureInfo.InvariantCulture);
        float ArgF(string bus, int i) => float.Parse(rules.First(r => r.bus == bus).a[i], CultureInfo.InvariantCulture);
        check(order2 && Arg("Armour", 2) <= 2 && Arg("Crit", 2) <= 1 && Arg("Hit", 2) <= 3 && rules.All(r => int.Parse(r.a[1]) >= 1),
            $"sfx mix: a rule for each of the {buses.Count} buses, in order; one beat starts at most 3 weapon hits, 2 armour answers and 1 crit accent");
        check(order2 && Arg("Crit", 3) > Arg("Swing", 3) && Arg("Death", 3) > Arg("Hit", 3) && Arg("Ult", 3) == rules.Max(r => int.Parse(r.a[3])),
            "sfx mix: priorities keep crits, deaths and ultimates from being stolen by swings and hits (ultimates highest)");
        check(order2 && new[] { "Swing", "Hit", "Armour", "Status" }.All(b => ArgF(b, 4) >= 0.05f && ArgF(b, 5) > 0f),
            "sfx mix: swings, hits, armour and statuses get pitch jitter of at least 5 % and a volume jitter");
        // the before/after renderer mixes with the same layer gains the game uses (so its clipping numbers stand for the game)
        var render = Path.Combine(unity, "Tools~", "audio", "sfx_render.py");
        if (File.Exists(render))
        {
            string Nums(string s) => Regex.Replace(s, "[^0-9.,]", "").Replace(",", " ").Trim();
            var py = File.ReadAllText(render);
            var cs = Nums(Regex.Match(snd, "HitLayer = \\{([^}]*)\\}, ArmourLayer = \\{([^}]*)\\}").Value.Replace("HitLayer", "").Replace("ArmourLayer", "").Replace("f", ""))
                + " " + Nums(Regex.Match(snd, "CritLayer = ([0-9.]+)f, UltVolume = ([0-9.]+)f").Value.Replace("CritLayer", "").Replace("UltVolume", ""));
            var pyv = Nums(Regex.Match(py, "HIT_W, HIT_A, HIT_C = ([^\\n#]*)").Groups[1].Value) + " " + Nums(Regex.Match(py, "ULT_VOL = ([0-9.]+)").Groups[1].Value);
            check(cs.Split(' ', StringSplitOptions.RemoveEmptyEntries).SequenceEqual(pyv.Split(' ', StringSplitOptions.RemoveEmptyEntries)),
                $"sfx mix: the listening-clip renderer uses the game's hit, armour, crit and ultimate gains ({cs} / {pyv})");
        }
        var bc = File.ReadAllText(Path.Combine(client, "BattleController.cs"));
        check(snd.Contains("public void Ult(Element el") && snd.Contains("Duck(") && bc.Contains("Sound.I?.Duck(SceneAudioRules.DuckUltDb")
              && File.ReadAllText(Path.Combine(client, "Sound.Scene.cs")).Contains("UpdateDuck();")
              && order2 && ArgF("Swing", 6) < 1f && ArgF("Ult", 6) == 1f && Regex.IsMatch(bc, "skillIdx == 2\\) Sound\\.I\\?\\.Ult\\(u\\.El"),
            "sfx mix: a hero's ultimate plays its element's signature and ducks the music, ambience and other effects under it");
    }
}
