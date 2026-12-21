// Per-hero ultimate signatures (audio plan item 4, 2026-12-05): every Legendary and each of the Mythical's forms has its own
// sfx_ult_<id> (Tools~/audio/make_hero_ults.py), checked from the committed measurement table (size and SHA-256 per row;
// Tests~ cannot decode Ogg): the stings row, true peak, clang band, no weaker on a phone speaker than its element's, and
// distinct (a spectro-temporal distance in dB) from its element's signature and from every other hero's. Plus the wiring.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class HeroUltAudioTests
{
    static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "unity", "Tools~", "audio", "hero-ult-measurements.csv"))) return d.FullName;
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        var root = Root();
        check(root != null, "hero ults: unity/Tools~/audio/hero-ult-measurements.csv exists");
        if (root == null) return;
        var audio = Path.Combine(root, "unity", "Assets", "Resources", "Audio");
        var lines = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "hero-ult-measurements.csv")).Where(l => l.Trim().Length > 0).ToList();
        var head = lines[0].Split(',').ToList();
        int C(string n) => head.IndexOf(n);
        var rows = lines.Skip(1).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        double V(string[] r, string n) => double.Parse(r[C(n)], NumberStyles.Float, CultureInfo.InvariantCulture);

        // coverage: every Legendary and Mythical hero (and Ashmira's second form) has its own signature; nobody else does
        var top = GameData.Heroes.Where(h => h.Rarity >= Rarity.Legendary).ToList();
        var want = top.Select(h => h.Id).Concat(top.Where(h => h.HasForms).Select(h => h.Id + "_queen")).OrderBy(x => x).ToList();
        var have = UltAudio.Heroes.OrderBy(x => x).ToList();
        check(want.SequenceEqual(have), $"hero ults: the {want.Count} Legendary and Mythical signatures (forms included) are exactly UltAudio.Heroes"
            + (want.SequenceEqual(have) ? "" : " - missing: " + string.Join(", ", want.Except(have)) + "; extra: " + string.Join(", ", have.Except(want))));
        var files = UltAudio.Heroes.Select(h => "sfx_ult_" + h + ".ogg").ToList();
        var missing = files.Where(f => !File.Exists(Path.Combine(audio, f)) || !rows.ContainsKey(f)).ToList();
        check(missing.Count == 0, "hero ults: every signature file exists and is measured" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        if (missing.Count > 0) return;
        using var sha = SHA256.Create();
        var stale = files.Where(f =>
        {
            var b = File.ReadAllBytes(Path.Combine(audio, f));
            return rows[f][C("bytes")] != b.Length.ToString() || rows[f][C("sha256")] != BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }).ToList();
        check(stale.Count == 0, "hero ults: the measurements match the files (re-run make_hero_ults.py table after editing one)" + (stale.Count > 0 ? " - stale: " + string.Join(", ", stale) : ""));

        // the stings row as #119's element signatures, no clang, and no weaker on a phone than the element's (1 dB at most)
        var bad = new List<string>();
        foreach (var f in files)
        {
            var r = rows[f];
            if (Math.Abs(V(r, "loud400") + 11) > 1) bad.Add($"{f} {V(r, "loud400"):0.0} LUFS");
            if (V(r, "tp_dbtp") > -1) bad.Add($"{f} {V(r, "tp_dbtp"):0.0} dBTP");
            if (V(r, "clang_db") > -9) bad.Add($"{f} clang {V(r, "clang_db"):0.0}");
            if (V(r, "phone_loud400") < V(r, "element_phone_loud400") - 1) bad.Add($"{f} {V(r, "element_phone_loud400") - V(r, "phone_loud400"):0.0} dB weaker on a phone than its element");
        }
        check(bad.Count == 0, "hero ults: loudest 400 ms -11 +-1, <= -1 dBTP, clang under -9 dB, on a phone within 1 dB of the element's" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        // uniqueness: at least 5 dB from its element's signature and from the nearest other hero (different elements are ~9 apart)
        var same = files.Where(f => V(rows[f], "from_element_db") < 5 || V(rows[f], "nearest_db") < 5)
            .Select(f => $"{f} element {V(rows[f], "from_element_db"):0.0}, {rows[f][C("nearest")]} {V(rows[f], "nearest_db"):0.0}").ToList();
        check(same.Count == 0, "hero ults: every signature is its own (>= 5 dB from its element's and from every other hero's)" + (same.Count > 0 ? " - " + string.Join("; ", same) : ""));
        var wrongEl = files.Where(f => { var id = f.Substring(8, f.Length - 12).Replace("_queen", ""); var h = GameData.Heroes.First(x => x.Id == id); return rows[f][C("element")] != h.Element.ToString().ToLowerInvariant(); }).ToList();
        check(wrongEl.Count == 0, "hero ults: each signature is built on its hero's element" + (wrongEl.Count > 0 ? " - " + string.Join(", ", wrongEl) : ""));
        double apk = files.Sum(f => V(rows[f], "dur_s") * V(rows[f], "ch") * (32 + 64 * 0.5) * 1000 / 8 * 0.5636);   // perf's fitted model (#136)
        check(apk <= 900_000, $"hero ults: about {apk / 1e6:0.00} MB in the APK (allowance 0.9 MB of the 4 MB audio plan)");

        // ---- wiring ----
        Func<string, string> Src = f => File.ReadAllText(Path.Combine(root, "unity", "Assets", "Sigilbound", "Client", f));
        var sound = Src("Sound.cs");
        check(sound.Contains("static Sound() { foreach (var id in UltAudio.Heroes) Files[\"ult_\" + id] = \"sfx_ult_\" + id;")
              && sound.Contains("string name = UltAudio.Key(heroId, form2) ?? \"ult_\" + el.ToString().ToLowerInvariant();"),
            "hero ults: Sound maps every signature and Ult plays the hero's own before the element's");
        check(Src("BattleController.cs").Contains("Sound.I?.Ult(u.El, upan, u.Template?.Id, u.Template != null && u.Template.IsForm2, view != null ? view.UltContactIn(melee, support) : 0f)"),
            "hero ults: a hero's ultimate passes its id, form and the time to its blow to Sound.Ult");
        // the bloom lands on the blow: the signature waits when the clip's impact (after the run-in) comes after 0.45 s
        var cv = Src("CharacterView.cs");
        check(cv.Contains("public float UltContactIn(bool melee, bool support)") && cv.Contains("string uc = ult ? UltClip(support) : null;")
              && Regex.IsMatch(cv, @"UltContactIn[\s\S]{0,500}HeroUlts\.Impact\.TryGetValue\(uc, out var imp\)[\s\S]{0,300}\(float\)imp \* m\.Length\(uc\) / Mathf\.Max\(0\.1f, \(float\)Impact\.SpeedOf\(uc\)\)")
              && sound.Contains("float wait = UltAudio.Wait(contactIn);") && sound.Contains("IEnumerator UltLater(float wait, string name, float length, float pan)"),
            "hero ults: the blow's time comes from the same clip, impact frame and speed the action plays, and Sound.Ult waits for it");
        // swings land with the swing: the whoosh waits for the strike clip's contact (Core/StrikeAudio, CharacterView.StrikeContactIn)
        check(cv.Contains("public float StrikeContactIn(int skill)") && Regex.IsMatch(cv, @"StrikeContactIn[\s\S]{0,400}Impact\.ImpactFor\(clip, Impact\.FamilyOf\(Unit\.Template\.Id\)\) \* len / Mathf\.Max\(0\.1f, \(float\)Impact\.SpeedOf\(clip\)\)")
              && sound.Contains("float wait = StrikeAudio.Wait(f, contactIn);") && Src("BattleController.cs").Contains("Sound.I?.Swing(Impact.FamilyOf(u.Template.Id), 0.6f, upan, ci);"),
            "hero ults: a swing's whoosh waits for the strike clip's measured contact (shared clips and heroes' own)");
        check(StrikeAudio.Wait(WeaponFamily.Blade, 0.6f) > 0.49f && StrikeAudio.Wait(WeaponFamily.Blade, 0.6f) < 0.51f && StrikeAudio.Wait(WeaponFamily.Bow, 0.6f) == 0f
              && StrikeAudio.Wait(WeaponFamily.Caster, 0.6f) == 0f && StrikeAudio.Wait(WeaponFamily.Polearm, 0.1f) == 0f && StrikeAudio.Wait(WeaponFamily.Heavy, 9f) == StrikeAudio.MaxWait,
            "hero ults: whoosh lead per family (blade 0.10 s), bows and casters at once, never negative, capped at 1 s");
        // Ashmira's transformation: her own sound with the form burst, blooming on Sig_Ashmira_Ignite's burst; not the buff chime
        var tr = Path.Combine(audio, "sfx_transform_ashmira.ogg");
        var sfxRows = File.ReadAllLines(Path.Combine(root, "unity", "Tools~", "audio", "sfx-loudness.csv")).Select(l => l.Split(',')).ToDictionary(r => r[0], r => r);
        bool trOk = File.Exists(tr) && sfxRows.TryGetValue("sfx_transform_ashmira.ogg", out var trRow) && trRow[2] == "ult";
        check(trOk && UltAudio.TransformKey("ashmira", 2) == "transform_ashmira" && UltAudio.TransformKey("ashmira", 1) == null && UltAudio.TransformKey("seraphine", 2) == null
              && sound.Contains("foreach (var id in UltAudio.Transforms) Files[\"transform_\" + id] = \"sfx_transform_\" + id;")
              && sound.Contains("if (fx == FxType.Form) return;") && cv.Contains("Sound.I?.Transform(Unit.Template.Id, Unit.Form, Sound.PanOf(transform.position));"),
            "hero ults: Ashmira's transformation plays her own sound (ultimates' row, gated by SfxLoudnessTests) with the form burst, into form 2 only");
        check(UltAudio.Wait(0.3f) == 0f && UltAudio.Wait(0.45f) == 0f && Math.Abs(UltAudio.Wait(0.77f) - 0.32f) < 1e-4 && UltAudio.Wait(5f) == UltAudio.MaxWait,
            "hero ults: no wait for an early blow, the gap for a late one (Starfall 0.77 s -> 0.32 s), never more than 1.2 s");
        check(UltAudio.Key("seraphine", false) == "ult_seraphine" && UltAudio.Key("ashmira", true) == "ult_ashmira_queen" && UltAudio.Key("ashmira", false) == "ult_ashmira"
              && UltAudio.Key("seraphine", true) == "ult_seraphine" && GameData.Heroes.Where(h => h.Rarity < Rarity.Legendary).All(h => UltAudio.Key(h.Id, false) == null) && UltAudio.Key(null, false) == null,
            "hero ults: UltAudio.Key picks the form's signature, falls back for a hero without forms, and leaves the lower rarities on their element's");
    }
}
