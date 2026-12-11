// Hero production pipeline (docs/sigilbound/art/HERO_PIPELINE.md): the status table
// docs/sigilbound/art/hero_pipeline_status.csv lists every hero model exactly once, each row is well formed, and the gate
// holds: a hero stands at phase Pn only with an independent reviewer's PASS in every earlier phase, at OWNER only with
// PASS in P1-P6, and at DONE only with the owner's GO as well (owner 2026-12-05: agents run every phase gate; "I just
// want to approve the final steps before it gets added to the build"). A sent_back cell names the route (Pn->P1).
// The P1 tools the doc names (solid_check / solid_fill / solid_sheet) must exist.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class HeroPipelineTests
{
    public const string Header = "hero,kind,phase,p1,p2,p3,p4,p5,p6,owner,sent_back,see_before,see_now,holder,notes";
    static readonly string[] Phases = { "P1", "P2", "P3", "P4", "P5", "P6", "OWNER", "DONE" };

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
            if (c.Length != 15) { bad.Add("row has " + c.Length + " cells, not 15: " + l); continue; }
            var id = c[0].Trim();
            seen[id] = seen.TryGetValue(id, out var n) ? n + 1 : 1;
            if (c[1] != "i3d" && c[1] != "kit") bad.Add(id + ": kind must be i3d or kit");
            int ph = Array.IndexOf(Phases, c[2].Trim());
            if (ph < 0) { bad.Add(id + ": phase " + c[2] + " is not P1..P6, OWNER or DONE"); continue; }
            for (int k = 0; k < ph && k < 6; k++)
                if (!c[3 + k].Trim().StartsWith("PASS")) bad.Add(id + ": at " + c[2] + " without a PASS in P" + (k + 1) + " (\"" + c[3 + k] + "\")");
            string own = c[9].Trim(), back = c[10].Trim();
            if (own != "-" && !own.StartsWith("GO") && !own.StartsWith("NO-GO")) bad.Add(id + ": owner cell must be -, GO ... or NO-GO ...");
            if (own.StartsWith("GO") && ph < 6) bad.Add(id + ": owner GO before every phase passed (the owner rules on the final step only)");
            if (ph == 7 && !own.StartsWith("GO")) bad.Add(id + ": DONE without the owner's GO");
            if (back != "-" && !Regex.IsMatch(back, "^P[2-6]->P[1-5] ")) bad.Add(id + ": sent_back must read like \"P5->P1 <date>: <what>\"");
            foreach (var k in new[] { 11, 12 })
                if (!float.TryParse(c[k], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)) bad.Add(id + ": " + (k == 11 ? "see_before" : "see_now") + " is not a number");
        }
        var ms = models.ToHashSet();
        foreach (var kv in seen) { if (kv.Value > 1) bad.Add(kv.Key + " listed " + kv.Value + " times"); if (!ms.Contains(kv.Key)) bad.Add(kv.Key + " has no hero model"); }
        foreach (var m in ms) if (!seen.ContainsKey(m)) bad.Add(m + " missing from the table");
        return bad;
    }

    static string Row(string id, string phase, string six, string owner = "-", string back = "-") => "\n" + id + ",i3d," + phase + "," + six + "," + owner + "," + back + ",1,1,,";

    public static void Run(Action<bool, string> check)
    {
        // the rule on small tables
        const string none = "-,-,-,-,-,-", six = "PASS,PASS,PASS,PASS,PASS,PASS";
        var good = Header + Row("a", "P2", "PASS 2026-12-05,-,-,-,-,-") + Row("b", "P1", "FAIL 2026-12-05: back open,-,-,-,-,-", "-", "P5->P1 2026-12-05: tear in Jog") + "\n";
        check(Problems(good, new[] { "a", "b" }).Count == 0, "pipeline: a well-formed table passes (" + string.Join("; ", Problems(good, new[] { "a", "b" })) + ")");
        check(Problems(good, new[] { "a", "b", "c" }).Any(p => p.StartsWith("c missing")), "pipeline: a hero model missing from the table fails");
        check(Problems(good + Row("a", "P1", none).TrimStart('\n') + "\n", new[] { "a", "b" }).Any(p => p.Contains("listed 2 times")), "pipeline: a hero listed twice fails");
        check(Problems(Header + Row("a", "P3", "PASS,FAIL x,-,-,-,-"), new[] { "a" }).Any(p => p.Contains("without a PASS in P2")), "pipeline: a hero past a phase it failed fails the gate");
        check(Problems(Header + Row("a", "DONE", six), new[] { "a" }).Any(p => p.Contains("DONE without the owner's GO")), "pipeline: six reviewer PASSes are not DONE without the owner's GO");
        check(Problems(Header + Row("a", "DONE", six, "NO-GO back still pale"), new[] { "a" }).Any(p => p.Contains("DONE without the owner's GO")), "pipeline: an owner NO-GO is not DONE");
        check(Problems(Header + Row("a", "DONE", six, "GO 2026-12-06"), new[] { "a" }).Count == 0, "pipeline: PASS in P1-P6 plus the owner's GO is DONE");
        check(Problems(Header + Row("a", "OWNER", six), new[] { "a" }).Count == 0, "pipeline: a batch waits at OWNER with six PASSes");
        check(Problems(Header + Row("a", "P3", "PASS,PASS,-,-,-,-", "GO"), new[] { "a" }).Any(p => p.Contains("owner GO before every phase passed")), "pipeline: the owner rules on the final step only");
        check(Problems(Header + Row("a", "P1", none, "-", "sent back"), new[] { "a" }).Any(p => p.Contains("sent_back must read")), "pipeline: a sent_back cell names its route");

        // a reverse copy (solid_fill's two-sided faces) is the same surface for the tear measure: measured once (L236)
        {
            var quad = new float[] { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0 };
            var tris = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            var tm = Sigilbound.Core.TearCheck.Prepare(quad, quad, tris, 1f);
            check(!tm.Skip[0] && !tm.Skip[1] && tm.Skip[2] && tm.Skip[3], "pipeline: tear measure counts a reverse-copied face once");
        }

        string root = FindUnity();
        if (root == null) { check(false, "pipeline: unity folder not found"); return; }
        var repo = Path.GetDirectoryName(root);
        var docPath = Path.Combine(repo, "docs", "sigilbound", "art", "HERO_PIPELINE.md");
        var csvPath = Path.Combine(repo, "docs", "sigilbound", "art", "hero_pipeline_status.csv");
        check(File.Exists(docPath), "pipeline: docs/sigilbound/art/HERO_PIPELINE.md exists");
        if (File.Exists(docPath))
        {
            var doc = File.ReadAllText(docPath);
            foreach (var must in new[] { "### P0 Solidify", "### P1 Solids", "### P5 Actions", "### P6 Real-build proof", "Owner final GO / NO-GO", "Reviewers run on Fable", "routed back to P1", "ACTION_SETS.md" })
                check(doc.Contains(must), "pipeline: HERO_PIPELINE.md keeps \"" + must + "\"");
        }
        check(File.Exists(csvPath), "pipeline: docs/sigilbound/art/hero_pipeline_status.csv exists");
        foreach (var tool in new[] { "solid_check.mjs", "solid_fill.mjs", "solid_sheet.mjs" })
            check(File.Exists(Path.Combine(root, "Tools~", "models", tool)), "pipeline: P1 tool Tools~/models/" + tool + " exists");
        if (!File.Exists(csvPath)) return;
        var models = Directory.GetFiles(Path.Combine(root, "Tools~", "models", "heroes_hd"), "SB_Hero_*_HD.glb")
            .Select(f => Path.GetFileNameWithoutExtension(f).Substring(8).Replace("_HD", "")).Where(id => id != "titan").ToList();
        // L262: a vertex with a zero normal is a NaN pixel in the game, and bloom spreads it over the whole screen (run 48789698700)
        var dark = models.Select(id => (id, n: ZeroNormals(File.ReadAllBytes(Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_" + id + "_HD.glb"))))).Where(x => x.n != 0).ToList();
        check(dark.Count == 0, "pipeline: every vertex of every hero model has a normal" + (dark.Count > 0 ? " - " + string.Join(", ", dark.Select(x => x.id + " " + (x.n < 0 ? "unread" : x.n + " without"))) : ""));
        // Core/Rig/FallPose.cs: each bone it turns is in that hero's model (Morwenna's crown bone is added by own_bone.py: a rebuild without
        // that step would leave the crown in the floor again), and a turn starts at nothing and ends whole
        foreach (var t in Sigilbound.Core.FallPose.Turns)
        {
            var glb = Path.Combine(root, "Tools~", "models", "heroes_hd", "SB_Hero_" + t.Hero + "_HD.glb");
            check(File.Exists(glb) && System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(glb)).Contains("\"name\":\"" + t.Bone + "\""), "fall pose: " + t.Hero + " has the bone " + t.Bone);
            var still = Sigilbound.Core.FallPose.Rotation(t, 0f); var full = Sigilbound.Core.FallPose.Rotation(t, 1f);
            check(Math.Abs(still.W - 1f) < 1e-5f && Math.Abs(2 * Math.Acos(full.W) * 180 / Math.PI - t.Degrees) < 0.1 && t.Weight(t.From - 0.01f) == 0f && t.Weight(t.Full) == 1f && (t.Gone > 1f || t.Weight(t.Gone) == 0f), "fall pose: " + t.Hero + "'s " + t.Bone + " turns " + t.Degrees + " degrees and no more");
        }
        check(Sigilbound.Core.FallPose.InScope("Death01") && !Sigilbound.Core.FallPose.InScope("Defeat_Slump"), "fall pose: death clips only");
        var problems = Problems(File.ReadAllText(csvPath), models);
        check(problems.Count == 0, "pipeline: hero_pipeline_status.csv lists every hero model exactly once and keeps the gate" + (problems.Count > 0 ? " - " + string.Join("; ", problems.Take(8)) : ""));
    }

    /// <summary>Vertices of a GLB whose normal is (near) zero or not a number; -1 when a normal cannot be read.</summary>
    static int ZeroNormals(byte[] b)
    {
        int len = BitConverter.ToInt32(b, 12), bin = 20 + len + 8, bad = 0;
        using var doc = System.Text.Json.JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 20, len));
        var j = doc.RootElement; int Num(System.Text.Json.JsonElement e, string k, int d) => e.TryGetProperty(k, out var v) ? v.GetInt32() : d;
        foreach (var mesh in j.GetProperty("meshes").EnumerateArray())
            foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
            {
                if (!prim.GetProperty("attributes").TryGetProperty("NORMAL", out var ni)) return -1;
                var a = j.GetProperty("accessors")[ni.GetInt32()]; int type = Num(a, "componentType", 0), size = type == 5126 ? 4 : type == 5122 ? 2 : type == 5120 ? 1 : 0;
                if (size == 0 || !a.TryGetProperty("bufferView", out var vi)) return -1;
                var view = j.GetProperty("bufferViews")[vi.GetInt32()]; if (view.TryGetProperty("extensions", out _)) return -1;
                int at = bin + Num(view, "byteOffset", 0) + Num(a, "byteOffset", 0), step = Num(view, "byteStride", size * 3);
                for (int i = 0, n = Num(a, "count", 0); i < n; i++, at += step)
                {
                    double sum = 0;
                    for (int k = 0; k < 3; k++) { double x = size == 4 ? BitConverter.ToSingle(b, at + k * 4) : size == 2 ? BitConverter.ToInt16(b, at + k * 2) / 32767.0 : (sbyte)b[at + k] / 127.0; sum += x * x; }
                    if (!(sum > 0.25)) bad++;
                }
            }
        return bad;
    }

    static string FindUnity()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Assets", "Sigilbound"))) d = d.Parent;
        return d?.FullName;
    }
}
