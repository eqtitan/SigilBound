// Hero action sets by rarity (Core/Kit/HeroActions.cs; owner rule 2026-12-05: the higher the rarity, the more unique the
// actions; standard docs/sigilbound/standards/ACTION_SETS.md in PR #168, not merged yet). Checks what each rarity's set must hold, that every clip
// it names is in the clip file, that the game plays it (AnimStyle.Hd, form 2 included), and the timing tables.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class HeroActionTests
{
    public static void Run(Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (var kv in HeroActions.Table)
        {
            var h = GameData.Heroes.FirstOrDefault(x => x.Id == kv.Key);
            if (h == null) { bad.Add(kv.Key + " is not a hero"); continue; }
            var s = kv.Value; string ult = HeroUlts.ClipFor(h.Id);
            if (s.ModelFix) continue;   // a model fix is judged by its own rule below, not by the tier
            bool ownUlt = ult != null && ult.StartsWith("Sig_");
            bool ownAttack = s.Strike != null || s.Cast != null;
            switch (h.Rarity)
            {
                case Rarity.Mythical:
                    if (!ownAttack || !ownUlt || s.Win == null || s.Flourish == null) bad.Add(h.Id + ": a Mythical set needs its own attack, ultimate, victory and flourish");
                    if (h.HasForms && (s.Form2 == null || s.Transform == null || h.FormUlt == null || !h.FormUlt.StartsWith("Sig_"))) bad.Add(h.Id + ": a two-form Mythical needs a form 2 set, a transformation and its own form 2 ultimate");
                    break;
                case Rarity.Legendary:
                    if (!ownAttack || !ownUlt || s.Win == null || s.Flourish == null) bad.Add(h.Id + ": a Legendary set needs its own attack, ultimate, victory and flourish");
                    if (Looks.IsCaster(h.Id) ? s.Cast == null : s.Strike == null) bad.Add(h.Id + ": a melee Legendary strikes with its own clip (Strike), a caster casts (Cast; her Strike, when she has one, is her counter-attack)");
                    break;
                case Rarity.Epic:
                    if (!ownAttack || !ownUlt) bad.Add(h.Id + ": an Epic set needs its own attack and ultimate");
                    break;
            }
        }
        check(bad.Count == 0, $"action sets: each rarity's set holds what the standard asks ({HeroActions.Table.Count} heroes)" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));

        // the game plays them: AnimStyle.Hd lays the set over the shared clips, form 2 over form 1
        bad.Clear();
        foreach (var kv in HeroActions.Table)
        {
            var s = kv.Value; var st = AnimStyle.Hd(kv.Key);
            if (s.Strike != null && !st.Strike.SequenceEqual(s.Strike)) bad.Add(kv.Key + " strike");
            if (s.Cast != null && st.Cast != s.Cast) bad.Add(kv.Key + " cast");
            if (s.Support != null && st.Support != s.Support) bad.Add(kv.Key + " support");
            if (s.Win != null && st.Win != s.Win) bad.Add(kv.Key + " victory");
            if (s.Flourish != null && st.Flourish != s.Flourish) bad.Add(kv.Key + " flourish");
            if (s.Defeat != null && st.Defeat != s.Defeat) bad.Add(kv.Key + " defeat");
            if (s.Form2 != null)
            {
                var f2 = AnimStyle.Hd(kv.Key, 2);
                if (s.Form2.Idle != null && f2.Idle != s.Form2.Idle) bad.Add(kv.Key + " form 2 idle");
                if (s.Form2.Strike != null && !f2.Strike.SequenceEqual(s.Form2.Strike)) bad.Add(kv.Key + " form 2 strike");
                if (s.Form2.Cast != null && f2.Cast != s.Form2.Cast) bad.Add(kv.Key + " form 2 cast");
                if (s.Win != null && f2.Win != s.Win) bad.Add(kv.Key + " form 2 keeps form 1's victory");
            }
        }
        check(bad.Count == 0, "action sets: AnimStyle.Hd plays each hero's own clips (form 2 for a two-form hero)" + (bad.Count > 0 ? " - " + string.Join(", ", bad) : ""));
        var common = GameData.Heroes.Where(h => h.Rarity == Rarity.Common).ToList();
        check(common.All(h => (!HeroActions.Table.ContainsKey(h.Id) || HeroActions.Table[h.Id].ModelFix) && !(HeroUlts.ClipFor(h.Id) ?? "").StartsWith("Sig_")),
            $"action sets: Common heroes keep the shared sets, except model fixes ({common.Count} heroes)");
        check(HeroActions.Table.Values.Where(s => s.ModelFix).All(s => s.Win == null && s.Flourish == null && s.Form2 == null && s.Cast == null && s.Support == null),
            "action sets: a model fix holds only the clips the model needs (idle, ready, strike, moves, hits), never a tier's extras");

        // names and tables: every Sig_ clip is listed in HdClips and lives in the clip file; strikes measured, ultimates timed
        var all = HeroActions.AllClips().ToList();
        check(all.All(c => c.StartsWith("Sig_")) && all.All(AnimStyle.HdClips.Contains), $"action sets: every hero clip is named Sig_<hero>_<move> and listed in AnimStyle.HdClips ({all.Count} clips)");
        var strikes = HeroActions.Table.Values.SelectMany(s => (s.Strike ?? new string[0]).Concat(s.Form2?.Strike ?? new string[0])).ToList();
        var unmeasured = strikes.Where(c => !Impact.ClipImpact.ContainsKey(c)).ToList();
        check(unmeasured.Count == 0, $"action sets: every hero strike has a measured contact (Impact.ClipImpact) - {strikes.Count} strikes" + (unmeasured.Count > 0 ? " - missing " + string.Join(", ", unmeasured) : ""));
        var ults = HeroUlts.Table.Values.Concat(GameData.Heroes.Where(h => h.FormUlt != null).Select(h => h.FormUlt)).Where(c => c.StartsWith("Sig_")).Distinct().ToList();
        check(ults.All(HeroUlts.Impact.ContainsKey), $"action sets: every hero ultimate has its impact time (HeroUlts.Impact) - {ults.Count} ultimates");
        check(HeroUlts.SupportUlts.All(HeroUlts.Impact.ContainsKey) && HeroUlts.SupportUlts.All(c => !HeroUlts.Travels.Contains(c)),
            "action sets: support ultimates have an impact time and play in place");
        var lengths = AnimStandardTests.ClipLengths();
        if (lengths == null) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "action sets: ubc_anims.glb not found here" + (ci ? "" : " (skipped)")); }
        else
        {
            var missing = all.Where(c => !lengths.ContainsKey(c)).ToList();
            check(missing.Count == 0, $"action sets: every hero clip is in ubc_anims.glb (make_hero_clips.py)" + (missing.Count > 0 ? " - missing " + string.Join(", ", missing) : ""));
            // a transformation is the 0.8 s showpiece the forms design asks for (ASHMIRA_FORMS.md)
            var tr = HeroActions.Table.Values.Where(s => s.Transform != null && lengths.ContainsKey(s.Transform)).Select(s => (s.Transform, lengths[s.Transform])).ToList();
            check(tr.All(t => t.Item2 >= 0.7 && t.Item2 <= 0.9), "action sets: a transformation clip runs 0.7-0.9 s" + string.Concat(tr.Select(t => $" {t.Item1} {t.Item2:0.00}s")));
        }
        // the client wires them: the form change swaps the set and plays the transformation, support ultimates play their
        // own clip, the hero page plays the flourish
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "action sets: client sources not found here (skipped)"); return; }
        string cv = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "CharacterView.cs"));
        string app = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "App.cs"));
        check(cv.Contains("AnimStyle.Hd(Unit.Template.Id, Unit.Form)") && cv.Contains("?.Transform") && cv.Contains("HeroUlts.SupportUlts.Contains(own)")
              && cv.Contains("public void FlourishTick()") && app.Contains("v.FlourishTick();"),
            "action sets: the client swaps form sets, plays the transformation, plays own support ultimates and hero-page flourishes");
        check(HeroActions.FormOf("ashmira", "Sig_Ashmira_SeedBlade") == 2 && HeroActions.FormOf("ashmira", "Sig_Ashmira_Pyre") == 2 && HeroActions.FormOf("ashmira", "Sig_Ashmira_Ignite") == 2
              && HeroActions.FormOf("ashmira", "Sig_Ashmira_SeedToss") == 1 && HeroActions.FormOf("seraphine", "Ult_Blessing") == 1,
            "action sets: a clip knows which form's props it is seen with (form 2 set, form 2 ultimate, transformation)");
        // the move gate (SBMOVE) checks a hero's own clips on that hero only, every shared clip on every library body
        string shots = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        check(shots.Contains("clip.StartsWith(\"Sig_\", System.StringComparison.Ordinal) && !own.Contains(clip)) continue;"),
            "action sets: the SBMOVE tour checks a hero's own Sig_ clips on their owner only (shared clips on every body)");
        // the clip tour frames overhead poses (run 47574009519 cut the head and raised arms off at 0.45H / 1.7H)
        check(shots.Contains("var look = new Vector3(0, H * 0.62f, 0);") && shots.Contains("float dist = H * 2.2f, el = 33f"),
            "action sets: the clip tour camera keeps the head and a raised hand in frame");
    }
}
