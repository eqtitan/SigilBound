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
        // Over their band until a remodel (owner 2026-12-04, L283): shipped at "tris" (a partial trim, or whole); known, not "outside".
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

        // ---- band-trimmed heroes need a passing in-game tear measure (tear_game.txt, tear_compare.mjs; L282) ----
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

        // ---- no cape takes its hero over the limit (L464) ----
        // On the trim list the limit is the trim target: prepare-models never trims spring cloth, so every triangle a cape adds over
        // it is cut from the body (Ulfgar's helm, Leofric's and Pyrrhus's shoulder studs). Off the list nothing is cut, so the limit is
        // the rarity band's top (Stormbearer shipped at 29768 of 24000 with only a warning). Heroes over it today are named with their
        // count in "capeOverAccepted" or "overUntilRemodel" and may not grow. Every caped hero is judged, whatever "mode" says.
        var accepted = j.TryGetProperty("capeOverAccepted", out var ca) ? ca.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32()) : new Dictionary<string, int>();
        var rarityOf = GameData.Heroes.ToDictionary(h => h.Id, h => h.Rarity.ToString());
        var capeOver = new List<string>(); var known = new List<string>(); int capesSeen = 0;
        string srcDir = Path.Combine(root, "Tools~", "models", "heroes_hd");
        foreach (var glb in Directory.Exists(srcDir) ? Directory.GetFiles(srcDir, "SB_Hero_*_HD.glb").OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0])
        {
            string id = Path.GetFileName(glb); id = id.Substring(8, id.Length - 8 - "_HD.glb".Length);
            if (!rarityOf.TryGetValue(id, out var rr) || !bands.TryGetValue(rr, out var bd)) continue;
            var (_, tri, share) = CalmEdgeTests.Read(File.ReadAllBytes(glb));
            int cape = 0; for (int k = 0; k + 2 < tri.Length; k += 3) if (share[tri[k]] + share[tri[k + 1]] + share[tri[k + 2]] > 1.5f) cape++;
            if (cape == 0) continue;
            capesSeen++;
            bool trims = trimList.Contains(id);
            int limit = !trims ? bd.max
                : ou.ValueKind == JsonValueKind.Object && ou.TryGetProperty(id, out var o1) && o1.TryGetProperty("target", out var o2) ? o2.GetInt32()
                : (int)(bd.max * (j.TryGetProperty("trim", out var tr) ? tr.GetDouble() : 0.98));
            int acc = Math.Max(accepted.TryGetValue(id, out var ac) ? ac : 0, remodel.TryGetValue(id, out var rm0) ? rm0.tris : 0);
            if (CapeOverLimit(tri.Length / 3, cape, limit, acc)) capeOver.Add($"{id} {tri.Length / 3} triangles ({cape} cape), {rr} {(trims ? "trim target" : "limit")} {limit}" + (acc > 0 ? $", accepted {acc}" : ""));
            else if (tri.Length / 3 > limit) known.Add(id);
        }
        // the cape tools used to leave the mesh they replaced in the file, and face shapes shorter than the mesh (L464)
        var unused = new List<string>();
        foreach (var glb in Directory.Exists(srcDir) ? Directory.GetFiles(srcDir, "SB_Hero_*_HD.glb").OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0])
        {
            var (dead, shortShapes) = Leftovers(File.ReadAllBytes(glb));
            bool knownShort = glb.EndsWith("SB_Hero_morwenna_HD.glb", StringComparison.Ordinal) && shortShapes == 4;   // Morwenna: known, fix with her next model change
            if (dead > 20000 || shortShapes > 0 && !knownShort) unused.Add($"{Path.GetFileName(glb)}: {dead / 1000} KB unused, {shortShapes} face shapes that do not cover the mesh");
        }
        check(unused.Count == 0, "poly bands: no hero file carries mesh data nothing uses, and every face shape covers its mesh" + (unused.Count > 0 ? ": " + string.Join("; ", unused) + " (glb_io.drop_unused)" : ""));
        check(CapeOverLimit(31941, 8064, 23520, 0) && CapeOverLimit(29768, 7000, 24000, 0) && CapeOverLimit(25001, 1876, 23520, 25000) && !CapeOverLimit(25000, 1876, 23520, 25000)
              && !CapeOverLimit(23520, 616, 23520, 0) && !CapeOverLimit(25000, 0, 23520, 0), "poly bands: the cape rule catches Leofric's old cape (trimmed), Stormbearer's (over the limit, whole) and a grown accepted hero, and passes accepted, in-limit and capeless heroes");
        check(capeOver.Count == 0, $"poly bands: no cape takes its hero over the limit ({capesSeen} caped heroes; over it at a recorded count: {(known.Count > 0 ? string.Join(", ", known) : "none")})"
            + (capeOver.Count > 0 ? " — make the cape lighter (blenderforge/cape_lighten.py): " + string.Join("; ", capeOver) : ""));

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

    /// <summary>True when a caped hero is over its limit and not covered by an accepted count.</summary>
    // Bytes in bufferViews nothing refers to, and morph target accessors whose count is not the mesh's vertex count.
    static (long dead, int shortShapes) Leftovers(byte[] b)
    {
        using var d = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 20, BitConverter.ToInt32(b, 12))); var r = d.RootElement; var acc = r.GetProperty("accessors");
        var used = new HashSet<int>(); int bad = 0;
        foreach (var m in r.GetProperty("meshes").EnumerateArray())
            foreach (var p in m.GetProperty("primitives").EnumerateArray())
            {
                foreach (var a in p.GetProperty("attributes").EnumerateObject()) used.Add(a.Value.GetInt32());
                if (p.TryGetProperty("indices", out var ix)) used.Add(ix.GetInt32());
                int n = acc[p.GetProperty("attributes").GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32();
                if (p.TryGetProperty("targets", out var ts))
                    foreach (var t in ts.EnumerateArray()) foreach (var a in t.EnumerateObject()) { int i = a.Value.GetInt32(); used.Add(i); if (acc[i].GetProperty("count").GetInt32() != n) bad++; }
            }
        if (r.TryGetProperty("skins", out var sk)) foreach (var s in sk.EnumerateArray()) if (s.TryGetProperty("inverseBindMatrices", out var ib)) used.Add(ib.GetInt32());
        if (r.TryGetProperty("animations", out var an)) foreach (var a in an.EnumerateArray()) foreach (var s in a.GetProperty("samplers").EnumerateArray()) { used.Add(s.GetProperty("input").GetInt32()); used.Add(s.GetProperty("output").GetInt32()); }
        var views = new HashSet<int>();
        foreach (int i in used)
        {
            if (acc[i].TryGetProperty("bufferView", out var v)) views.Add(v.GetInt32());
            if (acc[i].TryGetProperty("sparse", out var sp)) { views.Add(sp.GetProperty("indices").GetProperty("bufferView").GetInt32()); views.Add(sp.GetProperty("values").GetProperty("bufferView").GetInt32()); }
        }
        if (r.TryGetProperty("images", out var im)) foreach (var x in im.EnumerateArray()) if (x.TryGetProperty("bufferView", out var v)) views.Add(v.GetInt32());
        long dead = 0; int k = 0; foreach (var bv in r.GetProperty("bufferViews").EnumerateArray()) if (!views.Contains(k++)) dead += bv.GetProperty("byteLength").GetInt64();
        return (dead, bad);
    }

    static bool CapeOverLimit(int tris, int capeTris, int limit, int accepted) => capeTris > 0 && tris > limit && tris > accepted;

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
