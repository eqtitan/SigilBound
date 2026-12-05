// Rarity triangle bands (owner decision 2026-12-03, MODEL_STANDARD section 5a; audit docs/sigilbound/art/POLY_BUDGET_AUDIT.md).
// Every high-detail hero's shipped LOD0 (the SBL1 LOD1 header's full index count, written by prepare-models) must sit in
// its rarity's band from Tools~/models/rarity_bands.json, the same file poly_budget.mjs reads, unless the hero is on the
// file's exception list. "mode": "warn" prints WARN lines and passes (until the fix batches land); "fail" fails the check.
// Always enforced: the bands file itself is sane (ascending, every rarity has one, exceptions name real heroes).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Sigilbound.Core;

static class PolyBandTests
{
    static bool OnCi => Environment.GetEnvironmentVariable("CI") == "true";

    public static void Run(Action<bool, string> check)
    {
        string root = FindUp();
        string bandsFile = root == null ? null : Path.Combine(root, "Tools~", "models", "rarity_bands.json");
        if (bandsFile == null || !File.Exists(bandsFile)) { check(false, "poly bands: Tools~/models/rarity_bands.json missing"); return; }
        using var doc = JsonDocument.Parse(File.ReadAllText(bandsFile));
        var j = doc.RootElement;
        string mode = j.GetProperty("mode").GetString();
        var bands = new Dictionary<string, (int min, int max, int tex)>();
        foreach (var b in j.GetProperty("bands").EnumerateObject())
            bands[b.Name] = (b.Value.GetProperty("min").GetInt32(), b.Value.GetProperty("max").GetInt32(), b.Value.GetProperty("texture").GetInt32());
        var exceptions = j.GetProperty("exceptions").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetProperty("why").GetString());
        // Over their band until a remodel (owner 2026-12-04, L168): shipped at "tris" (a partial trim, or whole); known, not "outside".
        var remodel = j.TryGetProperty("overUntilRemodel", out var ou)
            ? ou.EnumerateObject().ToDictionary(p => p.Name, p => (tris: p.Value.TryGetProperty("tris", out var t) ? t.GetInt32() : 0, why: p.Value.TryGetProperty("why", out var w) ? w.GetString() : null))
            : new Dictionary<string, (int tris, string why)>();

        // ---- the bands file ----
        var rarities = GameData.Rarities.Select(r => r.ToString()).ToList();
        var missing = rarities.Where(r => !bands.ContainsKey(r)).ToList();
        bool ascending = true;
        for (int i = 0; i < rarities.Count; i++)
        {
            if (!bands.TryGetValue(rarities[i], out var b)) continue;
            if (b.min >= b.max) ascending = false;
            if (i > 0 && bands.TryGetValue(rarities[i - 1], out var p) && (b.min < p.max || b.tex < p.tex)) ascending = false;
        }
        var heroIds = new HashSet<string>(GameData.Heroes.Select(h => h.Id));
        var badExc = exceptions.Where(e => !heroIds.Contains(e.Key) || string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key).ToList();
        badExc.AddRange(remodel.Where(e => !heroIds.Contains(e.Key) || e.Value.tris <= 0 || string.IsNullOrWhiteSpace(e.Value.why) || exceptions.ContainsKey(e.Key)).Select(e => e.Key + " (overUntilRemodel)"));
        check(missing.Count == 0 && ascending && badExc.Count == 0 && (mode == "warn" || mode == "fail") && bands.ContainsKey("Titan"),
            $"poly bands: rarity_bands.json gives every rarity a band ({string.Join(", ", rarities.Select(r => bands.TryGetValue(r, out var b) ? $"{r} {b.min / 1000}-{b.max / 1000}k" : r + " ?"))}, Titan up to {(bands.TryGetValue("Titan", out var t) ? t.max / 1000 : 0)}k), "
            + $"bands and textures rise with rarity, exceptions name real heroes with a reason, mode {mode}"
            + (missing.Count > 0 ? " — no band: " + string.Join(", ", missing) : "") + (badExc.Count > 0 ? " — bad exceptions: " + string.Join(", ", badExc) : ""));

        // ---- band-trimmed heroes need a passing in-game tear measure (tear_game.txt, tear_compare.mjs; L167) ----
        // Offline tear lines miss what only moves in the game (capes, lying frames), so a hero ships trimmed only after a
        // real build measured it trimmed within its accepted line.
        var trimList = j.TryGetProperty("decimate", out var dl) ? dl.EnumerateArray().Select(e => e.GetString()).ToList() : new List<string>();
        var recFile = Path.Combine(root, "..", "docs", "sigilbound", "art", "tear_game.txt");
        var rec = File.Exists(recFile) ? File.ReadAllLines(recFile).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToDictionary(l => l.Split(' ')[0], l => l) : new Dictionary<string, string>();
        var unproven = trimList.Where(id => !rec.TryGetValue(id, out var l) || !l.Contains("verdict=ok") || !l.Contains("trimmed=yes")).ToList();
        string trimMsg = $"poly bands: {trimList.Count - unproven.Count} of {trimList.Count} band-trimmed heroes have a passing in-game tear measure taken trimmed (docs/sigilbound/art/tear_game.txt)"
            + (unproven.Count > 0 ? " — not yet: " + string.Join(", ", unproven.Take(8)) + (unproven.Count > 8 ? ", ..." : "") : "");
        if (mode == "warn") { if (unproven.Count > 0) Console.WriteLine("WARN " + trimMsg + " (dispatch the batch build with clip_heroes, then tear_compare.mjs --record)"); check(true, "poly bands (warn mode): trimmed heroes' in-game tear record read"); }
        else check(unproven.Count == 0, trimMsg);

        // ---- the shipped heroes ----
        string hd = Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd");
        if (!File.Exists(Path.Combine(hd, "index.txt")))
        {
            check(!OnCi, "poly bands: StreamingAssets/Models/heroes_hd not prepared" + (OnCi ? " (run prepare-models.mjs before the tests on CI)" : " here (skipped)"));
            return;
        }
        var byId = GameData.Heroes.ToDictionary(h => h.Id);
        var outside = new List<string>(); var excused = new List<string>(); var waiting = new List<string>(); int inBand = 0, measured = 0;
        var per = new Dictionary<string, int[]>(); // rarity -> in, over, under
        foreach (var id in File.ReadAllLines(Path.Combine(hd, "index.txt")).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            string rar = id == "titan" ? "Titan" : byId.TryGetValue(id, out var h) ? h.Rarity.ToString() : null;
            string lf = Path.Combine(hd, $"SB_Hero_{id}_HD_LOD1.sbl");
            if (rar == null || !bands.TryGetValue(rar, out var band) || !File.Exists(lf)) continue; // the Titan has no LOD1 (full mesh only)
            var d = Gunzip(File.ReadAllBytes(lf));
            int tris = BitConverter.ToInt32(d, 12) / 3;
            measured++;
            if (!per.ContainsKey(rar)) per[rar] = new int[3];
            if (tris >= band.min && tris <= band.max) { inBand++; per[rar][0]++; continue; }
            per[rar][tris > band.max ? 1 : 2]++;
            string line = $"{id} {rar} {tris / 1000.0:0.0}k ({(tris > band.max ? "over" : "under")} {band.min / 1000}-{band.max / 1000}k)";
            if (exceptions.ContainsKey(id)) excused.Add(line);
            // over until remodel: known while it ships at (or under) its recorded count; a mesh that grew is outside
            else if (remodel.TryGetValue(id, out var rm) && tris > band.max && tris <= rm.tris * 1.01) waiting.Add(id);
            else outside.Add(line + (remodel.TryGetValue(id, out var rm2) ? $" (overUntilRemodel says {rm2.tris / 1000.0:0.0}k)" : ""));
        }
        string summary = string.Join("; ", rarities.Where(per.ContainsKey).Select(r => $"{r} {per[r][0]} in/{per[r][1]} over/{per[r][2]} under"));
        string msg = $"poly bands: {inBand} of {measured} heroes' LOD0 in their rarity band ({summary}); {excused.Count} approved exception(s)"
            + (excused.Count > 0 ? " [" + string.Join(", ", excused) + "]" : "")
            + $"; {waiting.Count} over until remodel"
            + (outside.Count > 0 ? $"; {outside.Count} outside — " + string.Join(", ", outside.Take(6)) + (outside.Count > 6 ? ", ..." : "") : "");
        if (mode == "warn")
        {
            if (outside.Count > 0) Console.WriteLine($"WARN {msg} (warn mode until the fix batches land: POLY_BUDGET_AUDIT.md)");
            check(measured > 0, $"poly bands (warn mode): measured {measured} heroes, {outside.Count} outside their band");
        }
        else check(measured > 0 && outside.Count == 0, msg);
    }

    static string FindUp()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tools~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }

    static byte[] Gunzip(byte[] b)
    {
        using var i = new GZipStream(new MemoryStream(b), CompressionMode.Decompress);
        using var o = new MemoryStream(); i.CopyTo(o); return o.ToArray();
    }
}
