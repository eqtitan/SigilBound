// The campaign map's per-pass cost (L370): the labels are laid out once per set of inputs (Core MapLayout.LabelCache), a
// reused layout is exactly what a fresh one would be, every input lays them out again, a reuse allocates (almost) nothing,
// and the real build's SBMAPCOST line fails the matrix job (SBOVER) when the map is slow to open or slow per pass.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class MapCostTests
{
    static bool Same(MapLayout.Placed[] a, MapLayout.Placed[] b) =>
        a.Length == b.Length && a.Zip(b, (x, y) => x.Clear == y.Clear && x.TwoLines == y.TwoLines
            && x.Label.X.Equals(y.Label.X) && x.Label.Y.Equals(y.Label.Y) && x.Label.W.Equals(y.Label.W) && x.Label.H.Equals(y.Label.H)).All(t => t);

    // The placer's labels before it was made faster (main 0ec438bb): one FNV-1a hash over the per-case hashes (each the bits of
    // every label's box, Clear and TwoLines) of 384 cases: every landscape shape, both acts, with and without the Orchard card,
    // label widths x1, 1.1, 1.2 and 1.25 (the player's font runs about 1.2), map tops 52, 56 and 61. Made by the old code.
    // It also depends on DisplayShapes.Matrix, GameData.Chapters, Accessibility.ApproxWidth and MapLayout.Campaign: after a
    // deliberate change there (a new shape, a renamed chapter, a layout change), regenerate it by running this sweep on the
    // previous commit and pasting the printed hash, and say so in the PR (a placer change must never move it).
    // 2026-12-27: regenerated for the map that fills its frame (Campaign changed; Labels, Settle and Repair did not).
    const ulong BeforeHash = 0x7611a68bbb84ae2fUL;
    const int BeforeCases = 384;

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nCampaign map cost (L370):");
        {
            // Same labels as before, faster: the open's cost was the first layout (Labels: up to 12 tries, each a Repair grid search),
            // 0.4-0.9 s on CI. The faster placer works out each label's candidates once per call; its output must not change at all.
            ulong all = 1469598103934665603UL; int n = 0; double worst = 0; string worstCase = "";
            foreach (var s in DisplayShapes.Matrix.Where(x => x.Landscape)) foreach (bool act2 in new[] { false, true }) foreach (bool orchard in new[] { true, false })
            foreach (float wide in new[] { 1f, 1.1f, 1.2f, 1.25f }) foreach (float top in new[] { 52f, 56f, 61f })
            {
                bool own = s.UnitsW < 700;
                var area = new Box(0, top, s.UnitsW, s.UnitsH - top - 64);
                var pts = act2 ? MapLayout.Act2Painted : MapLayout.Act1Painted;
                var names = act2 ? GameData.Chapters.Skip(GameData.ClassicChapters).ToArray() : GameData.Chapters.Take(GameData.ClassicChapters).ToArray();
                var lay = MapLayout.Campaign(area, own, false, orchard, act2, pts, top - 8);
                var img = lay.Img; float medal = MapLayout.MedalSize(img.H);
                var centres = pts.Select(p => (img.X + p.x * img.W, img.Y + p.y * img.H)).ToList();
                var keep = MapLayout.CampaignKeepOut(lay, orchard && !own);
                float pad = own ? MapLayout.LabelPadShort : MapLayout.LabelPad;
                var w = names.Select(nm => (float)Accessibility.ApproxWidth(nm, 11, false) * wide + pad).ToList();
                var w2 = names.Select(nm => { var (x, y) = MapLayout.Split(nm); return y == null ? 0f : (float)Math.Max(Accessibility.ApproxWidth(x, 11, false), Accessibility.ApproxWidth(y, 11, false)) * wide + pad; }).ToList();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var p0 = MapLayout.Labels(centres, medal, w, keep, lay.LabelBounds, outward: own, widths2: w2);
                if (own) MapLayout.Settle(p0, centres, medal, keep, lay.LabelBounds);
                double ms = sw.Elapsed.TotalMilliseconds;
                if (ms > worst) { worst = ms; worstCase = $"{s.Name} act{(act2 ? 2 : 1)} orchard={orchard} wide={wide} top={top}"; }
                ulong h = 1469598103934665603UL;
                void Mix(int v) { for (int b = 0; b < 4; b++) { h ^= (byte)(v >> (8 * b)); h *= 1099511628211UL; } }
                foreach (var q in p0) { Mix(BitConverter.SingleToInt32Bits(q.Label.X)); Mix(BitConverter.SingleToInt32Bits(q.Label.Y)); Mix(BitConverter.SingleToInt32Bits(q.Label.W)); Mix(BitConverter.SingleToInt32Bits(q.Label.H)); Mix(q.Clear ? 1 : 0); Mix(q.TwoLines ? 1 : 0); }
                for (int b = 0; b < 8; b++) { all ^= (byte)(h >> (8 * b)); all *= 1099511628211UL; }
                n++;
            }
            check(n == BeforeCases && all == BeforeHash, $"map cost: the faster placer puts every label exactly where the old one did ({n} cases, hash {all:x16}, want {BeforeHash:x16})");
            // Under Mono (the player) the worst of these took 5.5 s before (tablet Act I), 0.15 s after; .NET runs about 4x faster.
            check(worst < 150, $"map cost: the slowest first layout of the sweep takes {worst:0} ms here (under 150 on a shared runner, JIT included; over 1,000 before the placer memo: {worstCase})");
        }
        var act1 = GameData.Chapters.Take(GameData.ClassicChapters).ToArray();
        var act2n = GameData.Chapters.Skip(GameData.ClassicChapters).ToArray();
        int cases = 0, mismatch = 0, notMissed = 0, notHit = 0; string first = null;
        long worstAlloc = 0;
        var cache = new MapLayout.LabelCache();
        foreach (var s in DisplayShapes.Matrix.Where(x => x.Landscape))
            foreach (bool act2 in new[] { false, true })
            foreach (bool orchard in new[] { false, true })
            {
                const float top = 56;
                bool own = s.UnitsW < 700;
                var area = new Box(0, top, s.UnitsW, s.UnitsH - top - 64);
                var pts = act2 ? MapLayout.Act2Painted : MapLayout.Act1Painted;
                var names = act2 ? act2n : act1;
                var lay = MapLayout.Campaign(area, own, false, orchard, act2, pts, top - 8);
                var img = lay.Img; float medal = MapLayout.MedalSize(img.H);
                var centres = pts.Select(p => (img.X + p.x * img.W, img.Y + p.y * img.H)).ToList();
                var keep = MapLayout.CampaignKeepOut(lay, orchard && !own);   // as the game: on the tablet the card is in the switch row
                float pad = own ? MapLayout.LabelPadShort : MapLayout.LabelPad;
                var w = names.Select(n => (float)Accessibility.ApproxWidth(n, 11, false) * 1.2f + pad).ToList();
                var w2 = names.Select(n => { var (a, b) = MapLayout.Split(n); return b == null ? 0f : (float)Math.Max(Accessibility.ApproxWidth(a, 11, false), Accessibility.ApproxWidth(b, 11, false)) * 1.2f + pad; }).ToList();
                var fresh = MapLayout.Labels(centres, medal, w, keep, lay.LabelBounds, outward: own, widths2: w2);
                if (own) MapLayout.Settle(fresh, centres, medal, keep, lay.LabelBounds);
                cache.Clear();   // two cases can share every input (the card is not an obstacle on the tablet): a hit would be right
                int m0 = cache.Misses, h0 = cache.Hits;
                var got = cache.Get(centres, medal, w, keep, lay.LabelBounds, own, w2, settle: own);
                if (cache.Misses != m0 + 1) notMissed++;
                long a0 = GC.GetAllocatedBytesForCurrentThread();
                var again = cache.Get(centres, medal, w, keep, lay.LabelBounds, own, w2, settle: own);
                worstAlloc = Math.Max(worstAlloc, GC.GetAllocatedBytesForCurrentThread() - a0);
                if (cache.Hits != h0 + 1 || !ReferenceEquals(got, again)) notHit++;
                cases++;
                if (!Same(fresh, got)) { mismatch++; first ??= $"{s.Name} act{(act2 ? 2 : 1)} orchard={orchard}"; }
            }
        check(cases >= 28 && mismatch == 0, $"map cost: the cached labels are exactly a fresh layout's at every landscape shape, both acts, with and without the Orchard card ({cases} cases{(first != null ? "; first different: " + first : "")})");
        check(notMissed == 0 && notHit == 0 && worstAlloc < 1024, $"map cost: new inputs lay the labels out, the same inputs reuse them, and a reuse allocates {worstAlloc} bytes (under 1 KB; a layout allocates 0.5-4.4 MB)");

        // Every input lays them out again: the screen's size (bounds), a medallion (the painting's place), a label width (font,
        // language), a two-line width, an obstacle (the Orchard card, the counter), the tablet's outward rule and Settle.
        {
            var s = DisplayShapes.Matrix.First(x => x.Landscape && x.Mobile);
            var area = new Box(0, 56, s.UnitsW, s.UnitsH - 120);
            var pts = MapLayout.Act1Painted;
            var lay = MapLayout.Campaign(area, false, false, true, false, pts, 48);
            var img = lay.Img; float medal = MapLayout.MedalSize(img.H);
            var centres = pts.Select(p => (img.X + p.x * img.W, img.Y + p.y * img.H)).ToList();
            var keep = MapLayout.CampaignKeepOut(lay, true);
            var w = act1.Select(n => (float)Accessibility.ApproxWidth(n, 11, false) * 1.2f + MapLayout.LabelPad).ToList();
            var w2 = act1.Select(n => 0f).ToList();
            var b = lay.LabelBounds;
            var c = new MapLayout.LabelCache();
            int misses = 0; var missed = new List<string>();
            void Try(string what, Action<MapLayout.LabelCache> get) { int m = c.Misses; get(c); if (c.Misses == m + 1) misses++; else missed.Add(what); }
            Try("first", k => k.Get(centres, medal, w, keep, b, false, w2, false));
            Try("bounds", k => k.Get(centres, medal, w, keep, new Box(b.X, b.Y, b.W, b.H - 1), false, w2, false));
            var c2 = centres.ToList(); c2[3] = (c2[3].Item1 + 0.5f, c2[3].Item2);
            Try("centre", k => k.Get(c2, medal, w, keep, b, false, w2, false));
            Try("medal", k => k.Get(c2, medal + 1, w, keep, b, false, w2, false));
            var wb = w.ToList(); wb[0] += 1;
            Try("width", k => k.Get(c2, medal + 1, wb, keep, b, false, w2, false));
            var w2b = w2.ToList(); w2b[5] = 40;
            Try("two-line width", k => k.Get(c2, medal + 1, wb, keep, b, false, w2b, false));
            Try("no two-line widths", k => k.Get(c2, medal + 1, wb, keep, b, false, null, false));
            var kb = keep.Take(keep.Count - 1).ToList();
            Try("obstacle", k => k.Get(c2, medal + 1, wb, kb, b, false, null, false));
            Try("outward", k => k.Get(c2, medal + 1, wb, kb, b, true, null, false));
            Try("settle", k => k.Get(c2, medal + 1, wb, kb, b, true, null, true));
            int h = c.Hits; c.Get(c2, medal + 1, wb, kb, b, true, null, true);
            c.Clear(); int m2 = c.Misses; c.Get(c2, medal + 1, wb, kb, b, true, null, true);
            check(missed.Count == 0 && c.Hits == h + 1 && c.Misses == m2 + 1, $"map cost: the screen size, a medallion, its size, a label width, a two-line width, an obstacle, the outward rule and Settle each lay the labels out again; Clear forgets them{(missed.Count > 0 ? "; reused on: " + string.Join(", ", missed) : "")}");
        }

        // The real build's line: per-pass cost as it was (builds 1800-1873) fails, the cached map passes, an unmeasured map fails.
        var oldLine = PerfBudgets.MapCostLine("campaign-act1", "Medium", 30f, 24f, 30);
        var okLine = PerfBudgets.MapCostLine("campaign-act1", "Medium", 60f, 0.8f, 30);
        var none = PerfBudgets.MapCostLine("campaign-act1", "Medium", -1f, -1f, 0);
        var slowOpen = PerfBudgets.MapCostLine("campaign-act2", "Medium", 900f, 0.8f, 30);
        check(PerfBudgets.Check(oldLine).Count == 1 && PerfBudgets.Check(okLine).Count == 0 && PerfBudgets.Check(none).Count == 1 && PerfBudgets.Check(slowOpen).Count == 1
              && PerfBudgets.MapPassMs < 14 && PerfBudgets.MapOpenMs <= 400,
            $"map cost: SBMAPCOST fails a map laid out on every pass (pass {PerfBudgets.MapPassMs} ms, under the old 14-28), a slow open (over {PerfBudgets.MapOpenMs} ms) and an unmeasured map");

        // The client wires it: WorldMap uses the cache (no layout per pass) and times its Layout pass; the matrix tour logs both acts.
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "map cost: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string map = Src("WorldMap.cs"), shots = Src("ShotsMode.cs");
        check(!map.Contains("MapLayout.Labels(") && !map.Contains("MapLayout.Settle(") && map.Contains("_mapLabels.Get(") && map.Contains("EventType.Layout")
              && shots.Contains("yield return MapCost(\"campaign-act1\");") && shots.Contains("yield return MapCost(\"campaign-act2\");") && shots.Contains("BudgetLog(PerfBudgets.MapCostLine("),
            "map cost: WorldMap lays its labels out through the cache and times its Layout pass; the matrix tour logs SBMAPCOST for both acts through BudgetLog (SBOVER)");
    }
}
