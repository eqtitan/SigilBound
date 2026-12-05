// Hero production pipeline (docs/sigilbound/art/HERO_PIPELINE.md): the status table
// docs/sigilbound/art/hero_pipeline_status.csv lists every hero model exactly once, each row is well formed, and the gate
// holds: a hero stands at phase Pn only with a PASS in every earlier phase (only an independent PASS moves a hero on).
// The P1 tools the doc names (solid_check / solid_fill / solid_sheet) must exist.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class HeroPipelineTests
{
    public const string Header = "hero,kind,phase,p1,p2,p3,p4,p5,p6,see_before,see_now,holder,notes";
    static readonly string[] Phases = { "P1", "P2", "P3", "P4", "P5", "P6", "DONE" };

    // problems of one table against the hero models; empty = good
    public static List<string> Problems(string csv, IEnumerable<string> models)
    {
        var bad = new List<string>();
        var lines = csv.Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0 || lines[0].Trim() != Header) { bad.Add("header is not \"" + Header + "\""); return bad; }
        var seen = new Dictionary<string, int>();
        foreach (var l in lines.Skip(1))
        {
            var c = l.Split(',');
            if (c.Length != 13) { bad.Add("row has " + c.Length + " cells, not 13: " + l); continue; }
            var id = c[0].Trim();
            seen[id] = seen.TryGetValue(id, out var n) ? n + 1 : 1;
            if (c[1] != "i3d" && c[1] != "kit") bad.Add(id + ": kind must be i3d or kit");
            int ph = Array.IndexOf(Phases, c[2].Trim());
            if (ph < 0) { bad.Add(id + ": phase " + c[2] + " is not P1..P6 or DONE"); continue; }
            for (int k = 0; k < ph && k < 6; k++)
                if (!c[3 + k].Trim().StartsWith("PASS")) bad.Add(id + ": at " + c[2] + " without a PASS in P" + (k + 1) + " (\"" + c[3 + k] + "\")");
            foreach (var k in new[] { 9, 10 })
                if (!float.TryParse(c[k], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)) bad.Add(id + ": " + (k == 9 ? "see_before" : "see_now") + " is not a number");
        }
        var ms = models.ToHashSet();
        foreach (var kv in seen) { if (kv.Value > 1) bad.Add(kv.Key + " listed " + kv.Value + " times"); if (!ms.Contains(kv.Key)) bad.Add(kv.Key + " has no hero model"); }
        foreach (var m in ms) if (!seen.ContainsKey(m)) bad.Add(m + " missing from the table");
        return bad;
    }

    public static void Run(Action<bool, string> check)
    {
        // the rule on a small table
        var good = Header + "\na,i3d,P2,PASS 2026-12-05,-,-,-,-,-,17.5,0.1,,\nb,kit,P1,FAIL 2026-12-05: back open,-,-,-,-,-,4,4,,\n";
        check(Problems(good, new[] { "a", "b" }).Count == 0, "pipeline: a well-formed table passes (" + string.Join("; ", Problems(good, new[] { "a", "b" })) + ")");
        check(Problems(good, new[] { "a", "b", "c" }).Any(p => p.StartsWith("c missing")), "pipeline: a hero model missing from the table fails");
        check(Problems(good + "a,i3d,P1,-,-,-,-,-,-,1,1,,\n", new[] { "a", "b" }).Any(p => p.Contains("listed 2 times")), "pipeline: a hero listed twice fails");
        check(Problems(Header + "\na,i3d,P3,PASS,FAIL x,-,-,-,-,1,1,,\n", new[] { "a" }).Any(p => p.Contains("without a PASS in P2")), "pipeline: a hero past a phase it failed fails the gate");

        // a reverse copy (solid_fill's two-sided faces) is the same surface for the tear measure: measured once (L165)
        {
            var quad = new float[] { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0 };
            var tris = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            var tm = Sigilbound.Core.TearCheck.Prepare(quad, quad, tris, 1f);
            check(!tm.Skip[0] && !tm.Skip[1] && tm.Skip[2] && tm.Skip[3], "pipeline: tear measure counts a reverse-copied face once");
            check(tm.Holes < 1e-3f, "pipeline: a two-sided sheet has no open edges for the tear measure (got " + tm.Holes + ")");
        }
        string root = FindUnity();
        if (root == null) { check(false, "pipeline: unity folder not found"); return; }
        var repo = Path.GetDirectoryName(root);
        var csvPath = Path.Combine(repo, "docs", "sigilbound", "art", "hero_pipeline_status.csv");
        check(File.Exists(Path.Combine(repo, "docs", "sigilbound", "art", "HERO_PIPELINE.md")), "pipeline: docs/sigilbound/art/HERO_PIPELINE.md exists");
        check(File.Exists(csvPath), "pipeline: docs/sigilbound/art/hero_pipeline_status.csv exists");
        foreach (var tool in new[] { "solid_check.mjs", "solid_fill.mjs", "solid_sheet.mjs" })
            check(File.Exists(Path.Combine(root, "Tools~", "models", tool)), "pipeline: P1 tool Tools~/models/" + tool + " exists");
        if (!File.Exists(csvPath)) return;
        var models = Directory.GetFiles(Path.Combine(root, "Tools~", "models", "heroes_hd"), "SB_Hero_*_HD.glb")
            .Select(f => Path.GetFileNameWithoutExtension(f).Substring(8).Replace("_HD", "")).Where(id => id != "titan").ToList();
        var problems = Problems(File.ReadAllText(csvPath), models);
        check(problems.Count == 0, "pipeline: hero_pipeline_status.csv lists every hero model exactly once and keeps the gate" + (problems.Count > 0 ? " - " + string.Join("; ", problems.Take(8)) : ""));
    }

    static string FindUnity()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Assets", "Sigilbound"))) d = d.Parent;
        return d?.FullName;
    }
}
