// The balance sims gate (CI job "sims"; PERF_QA_STANDARD section 5; L006, L020, L090). The job runs `-- campaign 200`,
// `-- roles` and `-- titandmg` on the change and on its base commit, then `-- simgate HEAD_DIR [BASE_DIR] [--summary FILE]`
// reads the three outputs (campaign.txt, roles.txt, titan.txt), checks the bands below, prints a before/after table
// (appended to FILE, the job summary) and exits 1 when this change leaves a band. The base never fails the gate: it is
// main's numbers, shown for comparison.
//
// The bands are the ones the in-house gate and the owner already use:
// - campaign: the strong lineup wins 50%+ of every stage; the mid lineup wins 25%+ of every stage but the finale
//   (in-house reports since 2026-11-28: "non-finale stages where the mid team wins under 25%", "no strong-team stage under 50%");
// - roles: every role wins 44-56% against the others (in-house band "no role outside 44-56%");
// - Titan, maxed team without Hell's Puzzle: 30-60% reach the 125k tier and 5-25% reach 180k (owner decision 2026-12-01,
//   READINESS item 18: 43% / 13% the day the tiers came down). SimGateTests ties these thresholds to GameData.TitanTiers.
// A stage that moves SwingWarn points or more for either lineup is listed as a warning (L020: a 28-point ripple from an
// unrelated pool change), not a failure, because a deliberate retune moves stages too.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class SimGate
{
    public const double StrongMin = 50, MidMin = 25, RoleMin = 44, RoleMax = 56, SwingWarn = 15;
    public static readonly (long dmg, double min, double max)[] TitanBands = { (125_000, 30, 60), (180_000, 5, 25) };

    public sealed class Stage { public string Label; public double Mid, Strong; }
    public sealed class Results
    {
        public List<Stage> Stages = new List<Stage>();
        public Dictionary<string, double> Roles = new Dictionary<string, double>();
        public double RoleSpread = double.NaN;
        public Dictionary<long, double> TitanReach = new Dictionary<long, double>();
        public double TitanMedian = double.NaN;
        public List<string> Groups = new List<string>();
        public bool HasCampaign => Stages.Count > 0;
        public bool HasRoles => Roles.Count > 0;
        public bool HasTitan => TitanReach.Count > 0;
    }

    static double D(string s) => double.Parse(s.Replace(",", ""), CultureInfo.InvariantCulture);

    public static Results Parse(string campaign, string roles, string titan)
    {
        var r = new Results();
        foreach (var line in (campaign ?? "").Split('\n'))
        {
            var m = Regex.Match(line, @"^STAGE (\S+)\s+\S+\s+mul [\d.]+:\s+(\d+(?:\.\d+)?)%\s+(\d+(?:\.\d+)?)%");
            if (m.Success) r.Stages.Add(new Stage { Label = m.Groups[1].Value, Mid = D(m.Groups[2].Value), Strong = D(m.Groups[3].Value) });
            else if (line.StartsWith("GROUP ")) r.Groups.Add(line.Substring(6).Trim());
        }
        var rl = Regex.Match(roles ?? "", @"ROLES vs other roles:(.*?)spread ([\d.]+) pts");
        if (rl.Success)
        {
            foreach (Match m in Regex.Matches(rl.Groups[1].Value, @"([A-Za-z]+) ([\d.]+)")) r.Roles[m.Groups[1].Value] = D(m.Groups[2].Value);
            r.RoleSpread = D(rl.Groups[2].Value);
        }
        var tl = (titan ?? "").Split('\n').FirstOrDefault(l => l.StartsWith("TITAN maxed team median"));
        if (tl != null)
        {
            var md = Regex.Match(tl, @"median ([\d,]+)"); if (md.Success) r.TitanMedian = D(md.Groups[1].Value);
            foreach (Match m in Regex.Matches(tl, @">=(\d+)k (\d+)%")) r.TitanReach[long.Parse(m.Groups[1].Value) * 1000] = D(m.Groups[2].Value);
        }
        return r;
    }

    public static Results Load(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        string Read(string f) { var p = Path.Combine(dir, f); return File.Exists(p) ? File.ReadAllText(p).Replace("\r\n", "\n") : ""; }
        return Parse(Read("campaign.txt"), Read("roles.txt"), Read("titan.txt"));
    }

    public sealed class Row { public string Check, Band, Base, Head; public bool Ok; }

    // The band checks of one result set. Missing probe output is a failure (a sim that crashed or changed its format).
    public static List<Row> Evaluate(Results h, Results b)
    {
        var rows = new List<Row>();
        string Pct(double v) => double.IsNaN(v) ? "-" : v.ToString("0.#", CultureInfo.InvariantCulture) + "%";
        Stage Worst(Results r, Func<Stage, double> f, bool skipFinale)
        {
            if (r == null || !r.HasCampaign) return null;
            var s = skipFinale ? r.Stages.Take(r.Stages.Count - 1) : r.Stages;
            return s.OrderBy(f).FirstOrDefault();
        }
        string W(Stage s, Func<Stage, double> f) => s == null ? "-" : $"{Pct(f(s))} ({s.Label})";

        var hs = Worst(h, s => s.Strong, false); var bs = Worst(b, s => s.Strong, false);
        rows.Add(new Row { Check = "Campaign 200: strong lineup, worst stage", Band = $">= {StrongMin}%", Base = W(bs, s => s.Strong), Head = h.HasCampaign ? W(hs, s => s.Strong) : "no output", Ok = hs != null && hs.Strong >= StrongMin });
        var hm = Worst(h, s => s.Mid, true); var bm = Worst(b, s => s.Mid, true);
        rows.Add(new Row { Check = "Campaign 200: mid lineup, worst stage but the finale", Band = $">= {MidMin}%", Base = W(bm, s => s.Mid), Head = h.HasCampaign ? W(hm, s => s.Mid) : "no output", Ok = hm != null && hm.Mid >= MidMin });
        var fh = h.HasCampaign ? h.Stages.Last() : null; var fb = b != null && b.HasCampaign ? b.Stages.Last() : null;
        rows.Add(new Row { Check = "Campaign 200: finale, mid / strong", Band = "info", Base = fb == null ? "-" : $"{Pct(fb.Mid)} / {Pct(fb.Strong)} ({fb.Label})", Head = fh == null ? "-" : $"{Pct(fh.Mid)} / {Pct(fh.Strong)} ({fh.Label})", Ok = true });

        string RolesText(Results r) => r == null || !r.HasRoles ? "-" : string.Join(", ", r.Roles.Select(kv => $"{kv.Key} {kv.Value:0.0}"));
        rows.Add(new Row { Check = "Roles: each role against the others", Band = $"{RoleMin}-{RoleMax}%", Base = RolesText(b), Head = h.HasRoles ? RolesText(h) : "no output",
            Ok = h.HasRoles && h.Roles.Values.All(v => v >= RoleMin && v <= RoleMax) });
        rows.Add(new Row { Check = "Roles: spread", Band = "info", Base = b == null || double.IsNaN(b.RoleSpread) ? "-" : $"{b.RoleSpread:0.0} pts", Head = double.IsNaN(h.RoleSpread) ? "-" : $"{h.RoleSpread:0.0} pts", Ok = true });

        foreach (var (dmg, min, max) in TitanBands)
        {
            bool has = h.TitanReach.TryGetValue(dmg, out var v); double bv = b != null && b.TitanReach.TryGetValue(dmg, out var x) ? x : double.NaN;
            rows.Add(new Row { Check = $"Titan, maxed team, no puzzle: reach the {dmg / 1000}k tier", Band = $"{min}-{max}%", Base = Pct(bv), Head = has ? Pct(v) : (h.HasTitan ? "tier missing (update SimGate.TitanBands)" : "no output"),
                Ok = has && v >= min && v <= max });
        }
        rows.Add(new Row { Check = "Titan, maxed team: median damage", Band = "info", Base = b == null || double.IsNaN(b.TitanMedian) ? "-" : b.TitanMedian.ToString("N0", CultureInfo.InvariantCulture), Head = double.IsNaN(h.TitanMedian) ? "-" : h.TitanMedian.ToString("N0", CultureInfo.InvariantCulture), Ok = true });
        return rows;
    }

    // Stages whose numbers changed against the base: (label, base mid, base strong, head mid, head strong).
    public static List<(string label, double bm, double bs, double hm, double hs)> Moves(Results h, Results b)
    {
        var list = new List<(string, double, double, double, double)>();
        if (b == null || !b.HasCampaign || !h.HasCampaign) return list;
        var bb = b.Stages.ToDictionary(s => s.Label);
        foreach (var s in h.Stages)
            if (bb.TryGetValue(s.Label, out var o) && (o.Mid != s.Mid || o.Strong != s.Strong)) list.Add((s.Label, o.Mid, o.Strong, s.Mid, s.Strong));
        return list;
    }

    public static int Run(string headDir, string baseDir, string summary)
    {
        var h = Load(headDir) ?? new Results(); var b = Load(baseDir);
        if (b != null && !b.HasCampaign && !b.HasRoles && !b.HasTitan) b = null;
        var rows = Evaluate(h, b); var moves = Moves(h, b);
        var md = new StringBuilder();
        md.AppendLine("### Balance sims (campaign 200, roles, titandmg)");
        md.AppendLine(b == null ? "No base results (base unknown or its sims failed): bands checked on this change only." : "Base = the commit this change goes onto (main's numbers). Only this change's column can fail the job.");
        md.AppendLine();
        md.AppendLine("| Check | Band | Base | This change | Result |"); md.AppendLine("|---|---|---|---|---|");
        foreach (var r in rows) md.AppendLine($"| {r.Check} | {r.Band} | {r.Base} | {r.Head} | {(r.Band == "info" ? "" : r.Ok ? "pass" : "**FAIL**")} |");
        md.AppendLine();
        if (b != null)
        {
            if (moves.Count == 0) md.AppendLine("No campaign stage moved against the base.");
            else
            {
                md.AppendLine($"{moves.Count} campaign stage(s) moved against the base (mid / strong; a move of {SwingWarn}+ points is flagged, L020):");
                md.AppendLine(); md.AppendLine("| Stage | Base | This change | |"); md.AppendLine("|---|---|---|---|");
                foreach (var m in moves.OrderByDescending(m => Math.Max(Math.Abs(m.hm - m.bm), Math.Abs(m.hs - m.bs))).Take(40))
                    md.AppendLine($"| {m.label} | {m.bm:0}% / {m.bs:0}% | {m.hm:0}% / {m.hs:0}% | {(Math.Max(Math.Abs(m.hm - m.bm), Math.Abs(m.hs - m.bs)) >= SwingWarn ? "**swing**" : "")} |");
            }
            md.AppendLine();
        }
        if (h.Groups.Count > 0) { md.AppendLine("<details><summary>Campaign groups (this change)</summary>"); md.AppendLine(); foreach (var g in h.Groups) md.AppendLine($"- {g}"); md.AppendLine(); md.AppendLine("</details>"); }
        if (!string.IsNullOrEmpty(summary)) File.AppendAllText(summary, md.ToString());
        Console.WriteLine(md.ToString());

        foreach (var r in rows.Where(r => !r.Ok)) Console.WriteLine($"::error title=Balance sims::{r.Check}: {r.Head}, band {r.Band}");
        foreach (var m in moves.Where(m => Math.Max(Math.Abs(m.hm - m.bm), Math.Abs(m.hs - m.bs)) >= SwingWarn))
            Console.WriteLine($"::warning title=Balance swing::stage {m.label} moved {m.bm:0}/{m.bs:0}% -> {m.hm:0}/{m.hs:0}% (mid/strong). Intended? (L020)");
        bool ok = rows.All(r => r.Ok);
        Console.WriteLine(ok ? "Sim gate passed." : $"Sim gate FAILED: {rows.Count(r => !r.Ok)} band(s) left.");
        return ok ? 0 : 1;
    }
}

// Offline proof of the gate (runs in the full suite): main-like numbers pass, each kind of bad change fails, and the
// Titan bands sit on the real tier thresholds.
static class SimGateTests
{
    const string Camp = "STAGE 1-1   Flame  mul 1.000: 100%  100%\nSTAGE 13-6  Light  mul 0.880:  64%   80%\nSTAGE 15-6  Shadow mul 0.835:  52%   77%\nGROUP Act I triangle       stages 36: mid 99.0%  strong 100.0%  mid under 50%: 0\n";
    const string Roles = "ROLES vs other roles: Attack 48.5  Defense 50.1  Hp 47.3  Support 54.1  spread 6.8 pts\n";
    const string Titan = "TITAN avg damage 48,796 over 360 fights\nTITAN maxed team median 115,961 p90 188,379; tier reach: >=15k 100%  >=40k 100%  >=80k 81%  >=125k 43%  >=180k 13%\n";

    public static void Run(Action<bool, string> check)
    {
        var good = SimGate.Parse(Camp, Roles, Titan);
        check(good.Stages.Count == 3 && good.Stages[2].Label == "15-6" && good.Stages[2].Mid == 52 && good.Roles["Support"] == 54.1 && good.RoleSpread == 6.8
            && good.TitanReach[125_000] == 43 && good.TitanReach[180_000] == 13 && good.TitanMedian == 115_961,
            "sim gate: parses the campaign, roles and titandmg output formats");
        check(SimGate.Evaluate(good, good).All(r => r.Ok) && SimGate.Moves(good, good).Count == 0, "sim gate: main's numbers pass and show no moved stage");

        bool Fails(string c, string r, string t) => SimGate.Evaluate(SimGate.Parse(c, r, t), good).Any(x => !x.Ok);
        check(Fails(Camp.Replace("100%  100%", " 10%   40%"), Roles, Titan), "sim gate: a stage the strong lineup wins under 50% fails");
        check(Fails(Camp.Replace(" 64%   80%", " 20%   80%"), Roles, Titan), "sim gate: a non-finale stage the mid lineup wins under 25% fails");
        check(!Fails(Camp.Replace(" 52%   77%", " 10%   77%"), Roles, Titan), "sim gate: the finale is held to the strong band only");
        check(Fails(Camp, Roles.Replace("Support 54.1", "Support 58.0"), Titan) && Fails(Camp, Roles.Replace("Hp 47.3", "Hp 41.0"), Titan), "sim gate: a role outside 44-56% fails");
        check(Fails(Camp, Roles, Titan.Replace(">=125k 43%", ">=125k 70%")) && Fails(Camp, Roles, Titan.Replace(">=180k 13%", ">=180k 2%")), "sim gate: Titan tier reach outside its band fails");
        check(Fails("", Roles, Titan) && Fails(Camp, "", Titan) && Fails(Camp, Roles, ""), "sim gate: missing probe output fails");
        check(Fails(Camp, Roles, Titan.Replace(">=180k", ">=200k")), "sim gate: a changed tier list fails until the bands are updated");
        var moved = SimGate.Parse(Camp.Replace(" 64%   80%", " 40%   60%"), Roles, Titan);
        check(SimGate.Moves(moved, good).Count == 1 && SimGate.Moves(moved, good)[0].label == "13-6", "sim gate: lists the stages that moved against the base");

        var tiers = Sigilbound.Core.GameData.TitanTiers.Select(t => (long)t.Dmg).ToArray();
        check(SimGate.TitanBands.Select(b => b.dmg).SequenceEqual(tiers.Skip(tiers.Length - 2)),
            $"sim gate: the Titan bands sit on the top two tiers ({string.Join("/", tiers.Skip(tiers.Length - 2))})");
    }
}
