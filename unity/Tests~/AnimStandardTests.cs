// The [test] rules of docs/sigilbound/standards/ANIMATION_STANDARD.md section 1 (gap report
// docs/sigilbound/reviews/2026-12-01-animation-gap.md):
//   - every attacking clip's impact event is its real contact frame (forward kinematics over ubc_anims.glb, the same
//     measure as unity/Tools~/models/clip_contacts.mjs) and lies inside the anticipation window
//     (strikes 0.12-0.40 s, signature ultimates 0.30-0.80 s, owner ruling 2026-12-01);
//   - hit-stop on every damaging contact is 0.04-0.14 s at 1x, scaled speed^-0.55 in real time;
//   - the hit cues fire on the contact frame with the holds over them (source order in BattleController; the real build
//     measures it in frames through the beat tour's SBBEAT lines, gated by tools/unity-smoke-check.sh).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.Json;
using Sigilbound.Core;

static class AnimStandardTests
{
    const double Frame = 1.0 / 60.0;
    // Clips whose contact the hand measure finds (a strike or a melee ultimate). Casts and flurries (Ult_Channel,
    // Ult_Blessing, Ult_Twirl, Ult_Volley, Ult_TwinFlurry) are judged frame by frame; their window is still checked.
    static readonly string[] Measured = { "Sword_Attack", "Punch_Jab", "Punch_Cross", "Spear_Thrust",
        "Ult_LeapSlam", "Ult_Overhead", "Ult_DashStrike", "Ult_Uppercut", "Ult_GroundPound", "Ult_Whirlwind",
        // heroes' own strikes and melee ultimates (HeroActions, blenderforge/make_hero_clips.py)
        "Sig_Ashmira_SeedBlade", "Sig_Ashmira_RisingCut", "Sig_Ashmira_Pyre",
        "Sig_Ilsabet_CometLash", "Sig_Ilsabet_Starfall", "Sig_Ilsabet_Backswing",
        "Sig_Zephyrine_WindEdge", "Sig_Zephyrine_TwinCut", "Sig_Zephyrine_ThousandWinds", "Sig_Stormbearer_GaleBash", "Sig_Stormbearer_StormThrust", "Sig_Kaelith_DuskReach", "Sig_Kettle_HookSlash", "Sig_Gloam_BarrowRake", "Sig_Gloam_RisingClaw", "Sig_Gloam_LanternFlare",
        "Sig_Ulfgar_WallBash", "Sig_Ulfgar_AxeHew", "Sig_Ulfgar_Avalanche", "Sig_Azura_StarThrust", "Sig_Azura_AbyssalSpear", "Sig_Vaelith_PyreBrand", "Sig_Vaelith_Ashwake", "Sig_Vaelith_LastPyre", "Sig_Solenne_SunHammer",
        "Sig_Nocturne_NightEdge", "Sig_Nocturne_Reap", "Sig_Nocturne_HuntersEnd",
        "Sig_Pyrrhus_SunderBash", "Sig_Pyrrhus_AnvilFall", "Sig_Pyrrhus_SunderQuake", "Sig_Leofric_TideThrust", "Sig_Leofric_FlukeSlam", "Sig_Leofric_Breach", "Sig_Aldric_TwinStrike", "Sig_Aldric_SecondCut", "Sig_Aldric_EclipseWall",
        "Sig_Obrecht_PokerSlam", "Sig_Obrecht_RakeOut", "Sig_Nyssa_DuskSlash", "Sig_Nyssa_WingCut", "Sig_Nyssa_DeathmothStrike", "Sig_Aveline_ShuttleStrike" };

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nAnimation standard (beats and hit-stop):");
        HitStop(check);
        StopCap(check);
        TravelFeel(check);
        Windows(check);
        Contacts(check);
        Sync(check);
    }

    static void HitStop(Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (WeaponFamily f in Enum.GetValues(typeof(WeaponFamily)))
            foreach (bool crit in new[] { false, true }) foreach (bool kill in new[] { false, true }) foreach (bool ult in new[] { false, true })
                    {
                        double s = Impact.HitStop(f, crit, kill, ult, 1);
                        if (s < 0.04 - 1e-9 || s > 0.14 + 1e-9) bad.Add($"{f}{(crit ? " crit" : "")}{(kill ? " kill" : "")}{(ult ? " ult" : "")} {s:0.000}");
                    }
        check(bad.Count == 0, "hit-stop: every contact holds 0.04-0.14 s at 1x (every family, crit, kill, ultimate)" + (bad.Count > 0 ? " - " + string.Join(", ", bad.Take(5)) : ""));
        check(Math.Abs(Impact.HitStop(WeaponFamily.Heavy, true, false, false, 1) - 0.14) < 1e-9 && Math.Abs(Impact.HitStop(WeaponFamily.Blade, false, false, true, 1) - 0.14) < 1e-9,
            "hit-stop: crits on heavy weapons and ultimates sit at the top (0.14 s)");
        double r3 = Impact.HitStop(WeaponFamily.Blade, false, false, false, 3) / 3, r2 = Impact.HitStop(WeaponFamily.Blade, false, false, false, 2) / 2;
        check(Math.Abs(r3 - 0.07 * Math.Pow(3, -0.55)) < 1e-9 && Math.Abs(r2 - 0.07 * Math.Pow(2, -0.55)) < 1e-9 && Math.Abs(Impact.MultiStop(3) / 3 - 0.04 * Math.Pow(3, -0.55)) < 1e-9,
            "hit-stop: real time scales speed^-0.55 at 2x and 3x, multi-hit stops too");
    }

    // The per-action cap (MECHANICS.md 4.1: 0.25 s at 1x) is enforced, not only declared (motion audit 2026-12-04: a 4-hit
    // flurry with a crit kill held 0.26 s, a 5-hit one 0.30 s, a counter added its own stop on top).
    static void StopCap(Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (double spd in new[] { 1.0, 2.0, 3.0 })
            for (int hits = 1; hits <= 6; hits++)
                foreach (bool counter in new[] { false, true })
                {
                    var b = new Impact.StopBudget(spd); double held = 0;
                    for (int k = 0; k < hits; k++)
                    {
                        double want = k < hits - 1 ? Impact.MultiStop(spd) : Impact.HitStop(WeaponFamily.Daggers, true, true, false, spd);
                        double g = b.Grant(want, false); held += g;
                        held += Math.Max(0, b.Grant(want, true) - g) ;   // the attacker's hold on the same frame overlaps (adds nothing)
                    }
                    if (counter) held += b.Grant(Impact.HitStop(WeaponFamily.Heavy, true, false, false, spd), false);
                    if (held > Impact.ActionStopCap(spd) + 1e-9 || Math.Abs(b.Used - Math.Min(held, b.Cap)) > 1e-9) bad.Add($"{spd}x {hits} hits{(counter ? " + counter" : "")}: {held:0.000}");
                }
        check(bad.Count == 0, $"hit-stop: one action never holds more than its cap ({Impact.MaxHitStop:0.00} s at 1x, scaled like every stop), multi-hits and counters included" + (bad.Count > 0 ? " - " + string.Join(", ", bad.Take(4)) : ""));
        var area = new Impact.StopBudget(1);
        double g0 = area.Grant(0.14, false), g1 = area.Grant(0.14, true), g2 = area.Grant(0.14, true);
        check(Math.Abs(g0 - 0.14) < 1e-9 && Math.Abs(g1 - 0.14) < 1e-9 && Math.Abs(g2 - 0.14) < 1e-9 && Math.Abs(area.Used - 0.14) < 1e-9,
            "hit-stop: an area blow's targets hold together on one frame and cost the budget once");
        var spent = new Impact.StopBudget(1); spent.Grant(0.14, false); spent.Grant(0.14, false);
        check(Math.Abs(spent.Left) < 1e-9 && spent.Grant(0.05, false) == 0 && Math.Abs(spent.Used - 0.25) < 1e-9, "hit-stop: a spent budget grants no more holds (0.14 + 0.11, then 0)");
    }

    // Melee travel (Core.Travel, motion audit 2026-12-04): feet planted on the run-in and the backpedal at the lane's distances,
    // a smooth speed profile, eased turns. The ground speeds are re-measured from the clip file when it is here.
    static void TravelFeel(Action<bool, string> check)
    {
        var bad = new List<string>();
        for (double d = 1.5; d <= 6.51; d += 0.25)
        {
            double t = Travel.Time(d), tb = Travel.BackTime(d);
            if (t < Travel.MinTime - 1e-9 || t > Travel.MaxTime + 1e-9) bad.Add($"time {d:0.00} m {t:0.000}");
            double slideIn = Travel.Slide("Jog_Fwd_Loop", d, t, 1), slideBack = Travel.Slide("Jog_Fwd_Loop", d, tb, 1);
            if (slideIn > 0.6 || slideBack > 0.6) bad.Add($"{d:0.00} m slides {slideIn:0.00}/{slideBack:0.00} m/s");
        }
        check(bad.Count == 0, $"travel: on the jog the feet stay planted (under 0.6 m/s of slide, was 7-35 m/s) at 1.5-6.5 m, {Travel.MinTime:0.00}-{Travel.MaxTime:0.00} s" + (bad.Count > 0 ? " - " + string.Join(", ", bad.Take(4)) : ""));
        bad.Clear();
        foreach (var kv in Travel.HeroGround)
        {
            if (AnimStyle.HdAliasesFor(kv.Key)["Run"] != kv.Value.clip) bad.Add($"{kv.Key} does not run on {kv.Value.clip}");
            for (double d = 1.5; d <= 6.51; d += 0.25)
                if (Travel.Slide(kv.Value.clip, d, Travel.Time(d), 1, kv.Key) > 0.6 || Travel.Slide(kv.Value.clip, d, Travel.BackTime(d), 1, kv.Key) > 0.6) bad.Add($"{kv.Key} slides at {d:0.00} m");
        }
        check(bad.Count == 0 && Travel.HeroGround.ContainsKey("vorgrim"), "travel: a hero with their own run row keeps the feet planted too (Vorgrim's run holds the greatsword clear of his head)" + (bad.Count > 0 ? " - " + string.Join(", ", bad.Take(4)) : ""));
        double prev = 0, vmax = 0; bool mono = true;
        for (int k = 1; k <= 600; k++) { double p = Travel.Progress(k / 600.0); if (p < prev - 1e-12) mono = false; vmax = Math.Max(vmax, (p - prev) * 600); prev = p; }
        check(mono && Math.Abs(Travel.Progress(0)) < 1e-12 && Math.Abs(Travel.Progress(1) - 1) < 1e-9 && vmax <= Travel.Peak + 1e-3 && Math.Abs(Travel.Progress(0.5) - 0.5) < 1e-9,
            $"travel: steady-speed profile from 0 to 1, peak {Travel.Peak:0.00}x the average (the old ease-in-out peaked at 2x)");
        check(Travel.TurnIn >= 0.08 && Travel.TurnIn <= 0.2 && Travel.TurnHome >= 0.1 && Travel.TurnHome <= 0.25, "travel: turns ease over 0.08-0.25 s, never one frame");
        var glb = Glb.Load();
        if (glb == null) return;
        bad.Clear();
        foreach (var kv in Travel.GroundSpeed.Concat(Travel.HeroGround.Values.Select(h => new KeyValuePair<string, double>(h.clip, h.speed))))
        {
            if (!glb.Has(kv.Key)) { bad.Add(kv.Key + " missing"); continue; }
            double g = (RigProfiles.ClipSources.Any(c => c.Set == "gloam" && kv.Key.StartsWith(c.Prefix)) ? Glb.LoadGloam() : glb).GroundSpeed(kv.Key);   // the file the hero really plays
            if (Math.Abs(g - kv.Value) > 0.15 * kv.Value) bad.Add($"{kv.Key} table {kv.Value:0.0} measured {g:0.00}");
        }
        check(bad.Count == 0, "travel: every locomotion clip's ground speed matches the clip file within 15% (planted ball joints)" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
    }

    // Every clip a hero strikes with has a measured impact (no family guess), and every attacking clip lands inside its window.
    static void Windows(Action<bool, string> check)
    {
        var lengths = ClipLengths();
        if (lengths == null) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "anticipation: ubc_anims.glb not found here" + (ci ? "" : " (skipped)")); return; }
        // melee strikes (ranged families release a projectile: their release frames are the caster beat, a later PR)
        var ranged = new[] { WeaponFamily.Bow, WeaponFamily.Caster, WeaponFamily.Support };
        var strikes = GameData.Heroes.Where(h => !ranged.Contains(Impact.FamilyOf(h.Id))).SelectMany(h => AnimStyle.Hd(h.Id).Strike).Distinct().ToList();
        // a cast-style strike (no swing) lands on its release instead (Impact.ClipRelease); Contacts proves it has no swing
        var unmeasured = strikes.Where(c => !Impact.ClipImpact.ContainsKey(c) && !Impact.ClipRelease.ContainsKey(c)).ToList();
        check(unmeasured.Count == 0, $"impact: all {strikes.Count} strike clips melee heroes play have a measured contact (Impact.ClipImpact) or a cast release (Impact.ClipRelease)" + (unmeasured.Count > 0 ? " - missing " + string.Join(", ", unmeasured) : ""));
        var bad = new List<string>();
        foreach (var c in strikes.Where(lengths.ContainsKey))
        {
            double t = Impact.ImpactFor(c, WeaponFamily.Blade) * lengths[c] / Impact.SpeedOf(c);
            if (t < Impact.AnticipationMin || t > Impact.AnticipationMax) bad.Add($"{c} {t:0.000}s");
        }
        check(bad.Count == 0, $"anticipation: every strike lands {Impact.AnticipationMin:0.00}-{Impact.AnticipationMax:0.00} s into its clip" + (bad.Count > 0 ? " - " + string.Join(", ", bad) : ""));
        bad.Clear();
        foreach (var kv in HeroUlts.Impact)
        {
            if (!lengths.TryGetValue(kv.Key, out var len)) { bad.Add(kv.Key + " missing"); continue; }
            double t = kv.Value * len / Impact.SpeedOf(kv.Key);
            if (t < Impact.UltAnticipationMin || t > Impact.UltAnticipationMax) bad.Add($"{kv.Key} {t:0.000}s");
        }
        check(bad.Count == 0, $"anticipation: every signature ultimate lands {Impact.UltAnticipationMin:0.00}-{Impact.UltAnticipationMax:0.00} s into its clip (owner ruling 2026-12-01)" + (bad.Count > 0 ? " - " + string.Join(", ", bad) : ""));
        // recovery: the clip goes on at least 0.20 s after the contact (follow-through before the run home)
        bad.Clear();
        foreach (var c in strikes.Where(lengths.ContainsKey).Concat(HeroUlts.Impact.Keys.Where(lengths.ContainsKey)))
        {
            double rest = (1 - Impact.ImpactFor(c, WeaponFamily.Blade)) * lengths[c] / Impact.SpeedOf(c);
            if (rest < 0.20) bad.Add($"{c} {rest:0.000}s");
        }
        check(bad.Count == 0, "recovery: every attacking clip follows through at least 0.20 s after its contact" + (bad.Count > 0 ? " - " + string.Join(", ", bad) : ""));
    }

    static void Contacts(Action<bool, string> check)
    {
        var glb = Glb.Load();
        if (glb == null) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "contact frames: ubc_anims.glb not found here" + (ci ? "" : " (skipped)")); return; }
        var bad = new List<string>(); var seen = new List<string>();
        foreach (var clip in Measured)
        {
            if (!glb.Has(clip)) { bad.Add(clip + " not in the clip file"); continue; }
            var (len, contact, _) = glb.Contact(clip);
            double table = Impact.ClipImpact.TryGetValue(clip, out var v) ? v : HeroUlts.Impact.TryGetValue(clip, out var u) ? u : double.NaN;
            double off = (table - contact) * len;   // seconds, at play speed 1
            seen.Add($"{clip} {contact:0.000}");
            if (double.IsNaN(table) || Math.Abs(off) > Frame + 1e-6) bad.Add($"{clip} table {table:0.000} measured {contact:0.000} ({off * 60:+0.0;-0.0} frames)");
        }
        check(bad.Count == 0, $"impact: every measured strike and melee ultimate lands within one frame (60 fps) of the clip's real contact ({Measured.Length} clips)"
            + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        // A cast release only stands in for a contact on a clip with no swing: a hand faster than 2 m/s is a blow to measure
        // (Sword_Attack peaks at 22 m/s, Spell_Simple_Shoot at 0.7 m/s).
        bad.Clear();
        foreach (var kv in Impact.ClipRelease)
        {
            if (Impact.ClipImpact.ContainsKey(kv.Key) || !glb.Has(kv.Key)) { bad.Add(kv.Key + " measured or missing"); continue; }
            var (_, _, peak) = glb.Contact(kv.Key);
            if (peak > 2.0) bad.Add($"{kv.Key} hand peak {peak:0.0} m/s");
        }
        check(bad.Count == 0, $"impact: cast-style strikes ({string.Join(", ", Impact.ClipRelease.Keys)}) have no swing, so they land on the cast release"
            + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
    }

    // The contact fires every cue on one frame (source order; the beat tour measures it in a real build).
    static void Sync(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "contact sync: client sources not found here (skipped)"); return; }
        string bc = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "BattleController.cs"));
        int show = bc.IndexOf("IEnumerator ShowEvents(", StringComparison.Ordinal);
        int dmg = bc.IndexOf("case EvType.Damage:", show, StringComparison.Ordinal);
        int hold = bc.IndexOf("StartCoroutine(v.HitStop(holdNow))", dmg, StringComparison.Ordinal);
        int sound = bc.IndexOf("Sound.I?.Hit(", dmg, StringComparison.Ordinal);
        int react = bc.IndexOf("v.Hit(big)", dmg, StringComparison.Ordinal);   // big: Impact.HeavyHit / TitanStagger (review E5)
        int num = bc.IndexOf("Vfx.I.Number(NumberAnchor(e.Unit, v), (e.Crit", dmg, StringComparison.Ordinal);
        int firstYield = bc.IndexOf("yield return", dmg, StringComparison.Ordinal);
        check(show > 0 && hold > dmg && hold < sound && sound < react && react < num && num < firstYield,
            "contact sync: holds start, then sound, reaction and number fire on the contact frame, before ShowEvents yields");
        int act = bc.IndexOf("IEnumerator DoAct(", StringComparison.Ordinal);
        string doAct = act > 0 && show > act ? bc.Substring(act, show - act) : "";
        check(doAct.Length > 0 && !doAct.Contains("yield return new WaitForSeconds(stop)") && doAct.Contains("ShowEvents(events, color, multi, stop, selfHold ? view : null, u)"),
            "contact sync: DoAct no longer waits out hit-stop before showing the hit (cues were 3-13 frames late)");
        check(doAct.Contains("u.Titan ? WeaponFamily.Heavy") && doAct.Contains("ShowEvents(events, showColor, multi, stop, null, u)"),
            "hit-stop: the Titan's blows hold their targets too");
        check(bc.Contains("float until = v.Counter(") && bc.Contains("counterHit ? (float)Impact.HitStop("),
            "hit-stop: a counter's blow lands at its clip's contact frame, with its own stop");
        check(doAct.Contains("_stopBudget = new Impact.StopBudget(") && bc.Contains("holdNow = GrantStop(holdNow);") && bc.Contains("GrantStop((float)Impact.MultiHitStop)"),
            "hit-stop: every hold in an action is granted from its budget (contacts, multi-hits, counters)");
        check(doAct.Contains("HeroUlts.Impact.ContainsKey(view.Hero.Current)"),
            "hit-stop: an ultimate played in place with a contact frame holds the attacker too (not only melee strikes)");
        string sm = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        check(sm.Contains("BeatSegment(\"beats-basics\"") && sm.Contains("BeatSegment(\"beats-titan\"") && sm.Contains("\"solenne\"") && sm.Contains("FxType.Counter") && bc.Contains("clip=counter"),
            "beat tour: basic strikes with counters (Solenne's team) and the Titan's blows are recorded as well as the ultimates");
        string cv = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "CharacterView.cs"));
        check(cv.Contains("Impact.ImpactFor(strike,") && cv.Contains("m.SnapNormalized(imp)") && cv.Contains("while (Holding) yield return null;"),
            "impact: melee strikes wait for the playing clip's contact, snap to it, and the knock-back waits for the stop to end");
        // Load height (L377): the stand-in's bob must not stay under the real model; the real proof is the tour's SBHEIGHT lines.
        int lm = cv.IndexOf("IEnumerator LoadModel()", StringComparison.Ordinal), zero = lm < 0 ? -1 : cv.IndexOf("Model.localPosition = Vector3.zero;", lm, StringComparison.Ordinal),
            set = lm < 0 ? -1 : cv.IndexOf("_model = built;", lm, StringComparison.Ordinal);
        check(zero > 0 && set > zero, "load height: the stand-in's bob is taken off Model before the real hero takes over");
        string smk = File.ReadAllText(Path.Combine(root, "..", "tools", "unity-smoke-check.sh"));
        check(Regex.Matches(sm, @"yield return LoadHeights\(\);").Count == 2 && sm.Contains("\"SBHEIGHT {0} load={1}") && smk.Contains("grep '^SBHEIGHT '"),
            "load height: full and proof tours load the same heroes several times, and the smoke check fails on a difference over 2 mm");
    }

    // ---- the clip file: lengths and forward kinematics of the weapon hands ----
    internal static Dictionary<string, double> ClipLengths() => Glb.Load()?.Lengths();

    sealed class Glb
    {
        JsonElement _j; byte[] _bin; readonly Dictionary<string, int> _anim = new Dictionary<string, int>();
        int[] _parent; Dictionary<string, int> _node = new Dictionary<string, int>();
        static Glb _cache;

        static Glb _gloam;
        // Gloam's moves are keyed and baked on his own skeleton (clip set "gloam"); the copies in ubc_anims.glb are the fallback on longer legs.
        public static Glb LoadGloam() => _gloam ??= LoadFile("gloam_anims.glb");
        public static Glb Load() => _cache ??= LoadFile("ubc_anims.glb");
        static Glb LoadFile(string file)
        {
            string dir = AppContext.BaseDirectory, path = null;
            for (int i = 0; i < 8 && dir != null && path == null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "Tools~", "models", file);
                if (File.Exists(p)) path = p;
            }
            if (path == null) return null;
            var b = File.ReadAllBytes(path);
            int jl = BitConverter.ToInt32(b, 12);
            var g = new Glb { _j = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(b, 20, jl)).RootElement };
            int binLen = BitConverter.ToInt32(b, 20 + jl);
            g._bin = new byte[binLen]; Array.Copy(b, 20 + jl + 8, g._bin, 0, binLen);
            int k = 0; foreach (var a in g._j.GetProperty("animations").EnumerateArray()) g._anim[a.GetProperty("name").GetString()] = k++;
            var nodes = g._j.GetProperty("nodes"); g._parent = Enumerable.Repeat(-1, nodes.GetArrayLength()).ToArray();
            for (int n = 0; n < nodes.GetArrayLength(); n++)
            {
                var nd = nodes[n];
                if (nd.TryGetProperty("name", out var nm)) g._node[nm.GetString()] = n;
                if (nd.TryGetProperty("children", out var ch)) foreach (var c in ch.EnumerateArray()) g._parent[c.GetInt32()] = n;
            }
            return g;
        }

        public bool Has(string clip) => _anim.ContainsKey(clip);

        public Dictionary<string, double> Lengths()
        {
            var d = new Dictionary<string, double>();
            foreach (var kv in _anim)
            {
                double len = 0;
                foreach (var s in _j.GetProperty("animations")[kv.Value].GetProperty("samplers").EnumerateArray())
                {
                    var acc = _j.GetProperty("accessors")[s.GetProperty("input").GetInt32()];
                    if (acc.TryGetProperty("max", out var mx)) len = Math.Max(len, mx[0].GetDouble());
                }
                d[kv.Key] = len;
            }
            return d;
        }

        float[][] Acc(int i)
        {
            var a = _j.GetProperty("accessors")[i]; var bv = _j.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            int n = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC3" => 3, _ => 4 };
            int off = (bv.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
            int stride = bv.TryGetProperty("byteStride", out var st) ? st.GetInt32() : n * 4, count = a.GetProperty("count").GetInt32();
            var r = new float[count][];
            for (int k = 0; k < count; k++) { r[k] = new float[n]; for (int c = 0; c < n; c++) r[k][c] = BitConverter.ToSingle(_bin, off + k * stride + c * 4); }
            return r;
        }

        sealed class Ch { public float[] T; public float[][] V; public bool Rot; }

        static double[] Sample(Ch ch, double t)
        {
            var ts = ch.T; var vs = ch.V; int n = ts.Length;
            if (t <= ts[0]) return vs[0].Select(x => (double)x).ToArray();
            if (t >= ts[n - 1]) return vs[n - 1].Select(x => (double)x).ToArray();
            int k = 0; while (ts[k + 1] < t) k++;
            double f = (t - ts[k]) / (ts[k + 1] - ts[k]);
            var a = vs[k].Select(x => (double)x).ToArray(); var b = vs[k + 1].Select(x => (double)x).ToArray();
            if (ch.Rot && a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0) b = b.Select(x => -x).ToArray();
            var r = a.Select((x, i) => x + (b[i] - x) * f).ToArray();
            if (ch.Rot) { double l = Math.Sqrt(r.Sum(x => x * x)); r = r.Select(x => x / l).ToArray(); }
            return r;
        }
        static double[] QMul(double[] a, double[] b) => new[] {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
            a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2] };
        static double[] QRot(double[] q, double[] v)
        {
            double x = q[0], y = q[1], z = q[2], w = q[3];
            double tx = 2 * (y * v[2] - z * v[1]), ty = 2 * (z * v[0] - x * v[2]), tz = 2 * (x * v[1] - y * v[0]);
            return new[] { v[0] + w * tx + (y * tz - z * ty), v[1] + w * ty + (z * tx - x * tz), v[2] + w * tz + (x * ty - y * tx) };
        }

        // Ground speed of a locomotion clip (m/s at play speed 1): the median horizontal speed of each ball joint over the frames
        // it is planted (within 1.2 cm of its lowest point), averaged over both feet - the speed the body must move for the feet
        // to stick (Core.Travel.GroundSpeed).
        public double GroundSpeed(string clip)
        {
            var a = _j.GetProperty("animations")[_anim[clip]];
            var chans = new Dictionary<int, Dictionary<string, Ch>>(); double len = 0;
            var samplers = a.GetProperty("samplers");
            foreach (var c in a.GetProperty("channels").EnumerateArray())
            {
                var sm = samplers[c.GetProperty("sampler").GetInt32()];
                var ts = Acc(sm.GetProperty("input").GetInt32()).Select(x => x[0]).ToArray();
                var path = c.GetProperty("target").GetProperty("path").GetString();
                int node = c.GetProperty("target").GetProperty("node").GetInt32();
                if (!chans.TryGetValue(node, out var d)) chans[node] = d = new Dictionary<string, Ch>();
                d[path] = new Ch { T = ts, V = Acc(sm.GetProperty("output").GetInt32()), Rot = path == "rotation" };
                len = Math.Max(len, ts[ts.Length - 1]);
            }
            var nodes = _j.GetProperty("nodes");
            (double[] p, double[] q) World(int ni, double t)
            {
                var nd = nodes[ni]; chans.TryGetValue(ni, out var ch);
                double[] T = ch != null && ch.TryGetValue("translation", out var tc) ? Sample(tc, t) : nd.TryGetProperty("translation", out var tr) ? tr.EnumerateArray().Select(x => x.GetDouble()).ToArray() : new double[3];
                double[] R = ch != null && ch.TryGetValue("rotation", out var rc) ? Sample(rc, t) : nd.TryGetProperty("rotation", out var ro) ? ro.EnumerateArray().Select(x => x.GetDouble()).ToArray() : new double[] { 0, 0, 0, 1 };
                if (_parent[ni] < 0) return (T, R);
                var P = World(_parent[ni], t); var o = QRot(P.q, T);
                return (new[] { P.p[0] + o[0], P.p[1] + o[1], P.p[2] + o[2] }, QMul(P.q, R));
            }
            int N = (int)Math.Round(len * 60); var speeds = new List<double>();
            foreach (var foot in new[] { "ball_l", "ball_r" })
            {
                if (!_node.TryGetValue(foot, out var fi)) continue;
                var P = Enumerable.Range(0, N + 1).Select(k => World(fi, k / 60.0).p).ToArray();
                double minY = P.Min(p => p[1]); var v = new List<double>();
                for (int k = 1; k <= N; k++) if (P[k][1] < minY + 0.012) v.Add(Math.Sqrt(Math.Pow(P[k][0] - P[k - 1][0], 2) + Math.Pow(P[k][2] - P[k - 1][2], 2)) * 60);
                if (v.Count > 0) { v.Sort(); speeds.Add(v[v.Count / 2]); }
            }
            return speeds.Count > 0 ? speeds.Average() : 0;
        }

        // The weapon hand's contact: of the two hands, the one with the fastest frame; contact = the extension (horizontal
        // distance from the pelvis) that follows that fastest frame. Returns (length s, normalized contact, peak hand m/s).
        public (double len, double contact, double peak) Contact(string clip)
        {
            var a = _j.GetProperty("animations")[_anim[clip]];
            var chans = new Dictionary<int, Dictionary<string, Ch>>(); double len = 0;
            var samplers = a.GetProperty("samplers");
            foreach (var c in a.GetProperty("channels").EnumerateArray())
            {
                var s = samplers[c.GetProperty("sampler").GetInt32()];
                var ts = Acc(s.GetProperty("input").GetInt32()).Select(x => x[0]).ToArray();
                var path = c.GetProperty("target").GetProperty("path").GetString();
                int node = c.GetProperty("target").GetProperty("node").GetInt32();
                if (!chans.TryGetValue(node, out var d)) chans[node] = d = new Dictionary<string, Ch>();
                d[path] = new Ch { T = ts, V = Acc(s.GetProperty("output").GetInt32()), Rot = path == "rotation" };
                len = Math.Max(len, ts[ts.Length - 1]);
            }
            var nodes = _j.GetProperty("nodes");
            (double[] p, double[] q) World(int ni, double t)
            {
                var nd = nodes[ni]; chans.TryGetValue(ni, out var ch);
                double[] T = ch != null && ch.TryGetValue("translation", out var tc) ? Sample(tc, t) : nd.TryGetProperty("translation", out var tr) ? tr.EnumerateArray().Select(x => x.GetDouble()).ToArray() : new double[3];
                double[] R = ch != null && ch.TryGetValue("rotation", out var rc) ? Sample(rc, t) : nd.TryGetProperty("rotation", out var ro) ? ro.EnumerateArray().Select(x => x.GetDouble()).ToArray() : new double[] { 0, 0, 0, 1 };
                if (_parent[ni] < 0) return (T, R);
                var P = World(_parent[ni], t); var o = QRot(P.q, T);
                return (new[] { P.p[0] + o[0], P.p[1] + o[1], P.p[2] + o[2] }, QMul(P.q, R));
            }
            int pelvis = _node.TryGetValue("pelvis", out var pv) ? pv : _node.TryGetValue("hips", out var hv) ? hv : _node["Hips"];
            int N = (int)Math.Round(len * 60); double bestV = -1; int bestHand = -1, bestPeak = 1; double[][] bestReach = null;
            foreach (var hand in new[] { "hand_r", "hand_l" })
            {
                if (!_node.TryGetValue(hand, out var hi)) continue;
                var pos = new double[N + 1][]; var reach = new double[N + 1];
                for (int k = 0; k <= N; k++)
                {
                    var p = World(hi, k / 60.0).p; var pr = World(pelvis, k / 60.0).p;
                    pos[k] = p; reach[k] = Math.Sqrt((p[0] - pr[0]) * (p[0] - pr[0]) + (p[2] - pr[2]) * (p[2] - pr[2]));
                }
                for (int k = 1; k <= N; k++)
                {
                    double v = Math.Sqrt(Enumerable.Range(0, 3).Sum(i => (pos[k][i] - pos[k - 1][i]) * (pos[k][i] - pos[k - 1][i]))) * 60;
                    if (v > bestV) { bestV = v; bestHand = hi; bestPeak = k; bestReach = new[] { reach }; }
                }
            }
            var rch = bestReach[0]; int ck = bestPeak;
            while (ck < N && rch[ck + 1] >= rch[ck]) ck++;
            return (len, ck / 60.0 / len, bestV);
        }
    }
}
