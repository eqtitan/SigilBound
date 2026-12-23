// PLAN step 136: the tear detector (Core/Rig/TearCheck.cs) on small built meshes, the accepted-line rule, the clip tour's
// heroes from the What's New list, and the wiring (smoke tour SBTEAR lines, smoke check, baseline files).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class TearCheckTests
{
    // a closed cube (8 corners, 12 triangles) at c with half size s
    static void Cube(List<float> p, List<int> t, float cx, float cy, float cz, float s)
    {
        int b = p.Count / 3;
        for (int i = 0; i < 8; i++) { p.Add(cx + ((i & 1) != 0 ? s : -s)); p.Add(cy + ((i & 2) != 0 ? s : -s)); p.Add(cz + ((i & 4) != 0 ? s : -s)); }
        int[] f = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
        foreach (var i in f) t.Add(b + i);
    }

    static float[] Moved(float[] p, int from, int to, float dx, float dy, float dz)
    {
        var q = (float[])p.Clone();
        for (int v = from; v < to; v++) { q[v * 3] += dx; q[v * 3 + 1] += dy; q[v * 3 + 2] += dz; }
        return q;
    }

    public static void Run(Action<bool, string> check)
    {
        // body: a big cube (8 + 8 = two cubes glued by a shared corner would merge; keep them apart) plus a small piece touching it
        var p = new List<float>(); var t = new List<int>();
        Cube(p, t, 0, 1, 0, 0.3f);          // body, vertices 0-7 (welded "main": ties go to the first)
        Cube(p, t, 0, 1, 0, 0.29f);         // inner lining: same piece count, inside the body (touching within 3 cm)
        Cube(p, t, 0.312f, 1.312f, 0.312f, 0.02f);   // a small piece on the body's corner (corners 1.7 cm apart), vertices 16-23
        Cube(p, t, 2f, 1, 0, 0.02f);        // a piece already apart in the bind pose (halo-like), vertices 24-31
        var bind = p.ToArray(); var tris = t.ToArray();
        var m = TearCheck.Prepare(bind, bind, tris, 1f);
        check(m.Size.Length == 4 && m.Welded == 32, $"tear: four pieces, 32 welded corners (got {m.Size.Length}, {m.Welded})");
        check(m.Float == 8, $"tear: a piece apart in the bind pose counts as float (got {m.Float})");
        check(m.Holes == 0, $"tear: closed cubes have no open edges (got {m.Holes:0.0} cm)");

        var f0 = TearCheck.Measure(m, bind, 0f);
        check(f0.Area == 0 && f0.Loose == 0 && f0.Still == 0 && f0.Sunk == 0 && Math.Abs(f0.Scale - 1f) < 1e-4f, "tear: the bind pose measures clean");

        // the small piece flies 30 cm off the body: loose
        var f1 = TearCheck.Measure(m, Moved(bind, 16, 24, 0.3f, 0, 0), 0f);
        check(f1.Loose == 8, $"tear: a piece that leaves the body is loose (got {f1.Loose})");
        check(TearCheck.Measure(m, Moved(bind, 16, 24, 0.02f, 0, 0), 0f).Loose == 0, "tear: a piece 3 cm off the body is not loose (6 cm gap)");

        // one corner of the small piece pulled 20 cm: its triangles stretch past 3x
        var f2 = TearCheck.Measure(m, Moved(bind, 16, 17, -0.2f, 0, 0), 0f);
        check(f2.Area > 50 && f2.Share > 0, $"tear: a corner pulled 20 cm tears the triangles around it (area {f2.Area:0} cm2)");

        // the same pull on spring-chain cloth is left to the cape tour (SBCAPE)
        var spring = new bool[bind.Length / 3]; for (int v = 16; v < 24; v++) spring[v] = true;
        var msp = TearCheck.Prepare(bind, bind, tris, 1f, 0f, spring);
        check(TearCheck.Measure(msp, Moved(bind, 16, 17, -0.2f, 0, 0), 0f).Area == 0, "tear: stretched spring-chain cloth is not counted (the cape tour judges it)");
        // pieces the game moves on purpose (PropDrop accessories): left out of loose and sunk only in lying frames, counted otherwise,
        // and an unmasked piece of the same shape always counts
        var movedMask = new bool[bind.Length / 3]; for (int v = 16; v < 24; v++) movedMask[v] = true;
        var mmv = TearCheck.Prepare(bind, bind, tris, 1f, 0f, null, movedMask);
        var flown = Moved(bind, 16, 24, 0.3f, 0, 0);
        check(TearCheck.Measure(mmv, flown, 0f, lying: true).Loose == 0, "tear: a masked piece moved on purpose is not loose in a lying frame");
        check(TearCheck.Measure(mmv, flown, 0f, lying: false).Loose == 8, "tear: the same masked piece is loose in any other frame");
        check(TearCheck.Measure(m, flown, 0f, lying: true).Loose == 8, "tear: an unmasked piece that leaves the body is loose even in a lying frame");
        var sunkPiece = Moved(bind, 16, 24, 0, -2f, 0);
        check(TearCheck.Measure(mmv, sunkPiece, 0f, lying: true).Sunk == 0 && TearCheck.Measure(m, sunkPiece, 0f, lying: true).Sunk > 0, "tear: a masked piece below the floor is not sunk in a lying frame; unmasked it is");
        // static measures use the mesh's own shape: a world copy built wider (x2) keeps the same holes and float
        var wide = bind.Select((x, i) => i % 3 == 1 ? x : x * 2f).ToArray();
        var mw = TearCheck.Prepare(bind, wide, tris, 1f, 1f);
        check(mw.Float == m.Float && mw.Holes == m.Holes, "tear: float and holes come from the mesh space, not the scaled world copy");

        // everything moves 1 m but the floating piece: still
        var f3 = TearCheck.Measure(m, Moved(bind, 0, 24, 0, 0, 1f), 0f);
        check(f3.Still == 8 && f3.Loose == 0, $"tear: a piece that stays put while the body moves is still (got {f3.Still}, loose {f3.Loose})");

        // the body under the floor
        var f4 = TearCheck.Measure(m, Moved(bind, 0, 32, 0, -1.5f, 0), 0f);
        check(f4.Sunk > 90, $"tear: a mesh under the floor is sunk (got {f4.Sunk:0}%)");

        // a uniform scale (game world vs mesh space) changes nothing
        var big = bind.Select(x => x * 2f).ToArray();
        var f5 = TearCheck.Measure(m, big, -10f);
        check(f5.Area == 0 && f5.Loose == 0 && Math.Abs(f5.Scale - 2f) < 1e-3f, "tear: a uniform scale is taken out by the frame's median edge scale");

        // an open quad: holes = its perimeter in cm (unit 1)
        var q = new float[] { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0 };
        var mq = TearCheck.Prepare(q, q, new[] { 0, 1, 2, 0, 2, 3 }, 1f);
        check(Math.Abs(mq.Holes - 400f) < 0.5f, $"tear: an open quad's holes are its 4 m perimeter (got {mq.Holes:0} cm)");
        // UV-seam copies weld: the same quad with its corners duplicated per triangle still has one piece and the same rim
        var qs = new float[] { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 0, 0, 1, 1, 0, 0, 1, 0 };
        var ms = TearCheck.Prepare(qs, qs, new[] { 0, 1, 2, 3, 4, 5 }, 1f);
        check(ms.Size.Length == 1 && Math.Abs(ms.Holes - 400f) < 0.5f, "tear: seam-split corners weld by position (one piece, same rim)");

        // the accepted-line rule (R42: the number is stored, growth fails)
        var acc = new TearAccepted { Area = 1000, Loose = 0, Still = 0, Sunk = 30, Float = 100, Holes = 500 };
        check(TearCheck.Over(1300, 8, 8, 55, 108, 570, acc).Count == 0, "tear: within the margins is not over (area x1.25+50, verts +8, sunk +25, holes x1.1+20)");
        var why = TearCheck.Over(1400, 9, 9, 56, 109, 571, acc);
        check(why.Count == 6, "tear: past each margin is over: " + string.Join("; ", why));
        // Sunk: build-to-build noise on one model reaches 16 points (gate eval, L218); a hero newly under the floor reads 60-100.
        check(TearCheck.SunkPlus == 25f && TearCheck.Over(0, 0, 0, 26, 0, 0, new TearAccepted { Sunk = 10 }).Count == 0 && TearCheck.Over(0, 0, 0, 70, 0, 0, new TearAccepted { Sunk = 15 }).Count == 1,
            "tear: sunk noise between builds (10 -> 26) passes; a hero that newly lies under the floor (15 -> 70) fails");
        check(TearCheck.Over(0, 0, 0, 99, 0, 0, null, judgeSunk: false).Count == 0 && TearCheck.Over(51, 0, 0, 0, 0, 0, null).Count == 1, "tear: no line = zeros; sunk can be left unjudged (ground clamp)");
        var pb = TearCheck.ParseBaseline("# c\ncorran area=9920 loose=0 still=0 sunk=31 float=0 holes=1041  # why\n\nabel area=613 still=56\n");
        check(pb.Count == 2 && pb["corran"].Area == 9920 && pb["corran"].Holes == 1041 && pb["abel"].Still == 56, "tear: the baseline format parses");

        // the clip tour's heroes come from the newest What's New entries
        var heroes = new[] { new HeroDef { Id = "corran", Name = "Corran Hollowhorn" }, new HeroDef { Id = "stormbearer", Name = "Gale Stormbearer" }, new HeroDef { Id = "wren", Name = "Sister Wren" }, new HeroDef { Id = "vex", Name = "Vex Hollowking" } };
        var log = Changelog.Parse("## 2026-12-02 | Stormbearer's cape\nfix: Gale Stormbearer's cape and Corran's staff.\n## 2026-12-02 | Night\nchange: Sister Wren glows; hollow logs.\n## 2026-11-29 | Older\nfix: Vex Hollowking.\n");
        // a proof plays up to each shot (lesson L342): true speed, forward only, and the last pose is the shot's own
        var way = ClipTour.Approach(0.24f, 0.4f, 1.5f, 30);
        check(way.Count == 8 && way[7] == 0.4f && way[0] > 0.24f && way.Zip(way.Skip(1), (a, b) => b > a).All(x => x), "cliptour: 0.24 s of clip at 30 fps is 8 rising poses ending on the shot");
        check(ClipTour.Approach(0.4f, 0.4f, 1f, 30).SequenceEqual(new[] { 0.4f }) && ClipTour.Approach(0f, 0.5f, 0f, 30).SequenceEqual(new[] { 0.5f }), "cliptour: no way to go or a clip without length is one pose");
        var newest = ClipTour.Newest(log);
        check(newest.Count == 2, "cliptour: the newest entries are those within a day of the top date (an entry 3 days older is left out)");
        var stage = Changelog.Parse("## 2026-12-02 | Numbers\nfix: numbers.\n## 2026-12-01 | Wings\nfix: Gale Stormbearer's wings.\n## 2026-11-30 | Old\nfix: Corran.\n");
        check(ClipTour.HeroesNamed(ClipTour.Newest(stage), heroes).SequenceEqual(new[] { "stormbearer" }), "cliptour: a stage's merges from the day before are toured too, not only the top date (L128)");
        var named = ClipTour.HeroesNamed(newest, heroes);
        check(named.SequenceEqual(new[] { "stormbearer", "corran", "wren" }), "cliptour: heroes named in order of mention, by full name or an alias (got " + string.Join(",", named) + ")");
        check(!ClipTour.HeroesNamed(Changelog.Parse("## d | x\nfix: Hollow and Sister and the wren.\n"), heroes).Any(), "cliptour: shared or title words and lower-case words name no hero");
        // Full names or the alias list (stage 12 follow-up): a word two names share no longer hides a hero named in full, and a
        // place or element word that is also in one hero's name tours nobody.
        var fire = new[] { new HeroDef { Id = "ember", Name = "Ember Tallow" }, new HeroDef { Id = "tallow", Name = "Tallow Firth" }, new HeroDef { Id = "warden", Name = "Orchard Warden" },
                           new HeroDef { Id = "stormbearer", Name = "Gale Stormbearer" }, new HeroDef { Id = "corran", Name = "Corran Hollowhorn" } };
        var both = ClipTour.HeroesNamed(Changelog.Parse("## d | Candles\nfix: Ember Tallow's wax and Tallow Firth's torch.\n"), fire);
        check(both.SequenceEqual(new[] { "ember", "tallow" }), "cliptour: two heroes who share a word are both toured when named in full (got " + string.Join(",", both) + ")");
        var places = ClipTour.HeroesNamed(Changelog.Parse("## d | Orchard\nnew: the Ember Orchard's best times; Gale heroes hit harder; Tallow candles.\n"), fire);
        check(places.Count == 0, "cliptour: 'Ember Orchard', 'Gale' and a shared 'Tallow' tour nobody (got " + string.Join(",", places) + ")");
        check(ClipTour.HeroesNamed(Changelog.Parse("## d | x\nfix: Corran's staff.\n"), fire).SequenceEqual(new[] { "corran" }), "cliptour: an alias names its one hero");
        var badAlias = ClipTour.Aliases.Where(w => GameData.Heroes.Count(h => h.Name.Split(' ', '-', ',').Contains(w)) != 1).ToList();
        check(badAlias.Count == 0, "cliptour: every alias is a word of exactly one hero's name: " + string.Join(" ", badAlias));

        string dir = AppContext.BaseDirectory, root = null;
        for (int i = 0; i < 8 && dir != null && root == null; i++, dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "Assets", "Resources", "Changelog.txt"))) root = dir;
        check(root != null, "cliptour: unity folder found");
        if (root == null) return;
        // The real file: the parser finds heroes in it, and the newest window is a proper subset of the file. Whether the
        // newest entries name a hero depends on what merged last (a feedback-only entry on top names none, and the tour
        // then has nobody to clip-check), so that is printed, not required (L201).
        var all = Changelog.Parse(File.ReadAllText(Path.Combine(root, "Assets", "Resources", "Changelog.txt")));
        var newestReal = ClipTour.Newest(all);
        var everNamed = ClipTour.HeroesNamed(all, GameData.Heroes);
        var real = ClipTour.HeroesNamed(newestReal, GameData.Heroes);
        check(everNamed.Count > 0 && newestReal.Count > 0 && newestReal.Count < all.Count,
              $"cliptour: the real What's New file names heroes ({everNamed.Count}) and the newest window has {newestReal.Count} entries; heroes toured now: {(real.Count > 0 ? string.Join(" ", real) : "none (newest entries name no hero)")}");

        // wiring: the tour reads the changelog (no hand-kept list), measures every frame, the smoke check judges it
        string repo = Path.GetDirectoryName(root);
        var shots = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        var smoke = File.ReadAllText(Path.Combine(repo, "tools", "unity-smoke-check.sh"));
        check(shots.Contains("ClipTour.Newest") && shots.Contains("ClipTour.HeroesNamed") && !shots.Contains("ClipCheckHeroes = {"), "cliptour: ShotsMode takes the clip-check heroes from the changelog, not a hand-kept list");
        check(shots.Contains("SBTEAR ") && shots.Contains("SBTEAR-HERO ") && shots.Contains("TearProbe.Of"), "tear: the clip-check tour logs SBTEAR per frame and SBTEAR-HERO per hero");
        check(smoke.Contains("SBTEAR-HERO") && smoke.Contains("tear_baseline.txt"), "tear: unity-smoke-check.sh judges SBTEAR-HERO against tear_baseline.txt");
        var basePath = Path.Combine(repo, "docs", "sigilbound", "art", "tear_baseline.txt");
        check(File.Exists(basePath), "tear: docs/sigilbound/art/tear_baseline.txt exists");
        if (File.Exists(basePath))
        {
            var bl = TearCheck.ParseBaseline(File.ReadAllText(basePath));
            var models = Directory.GetFiles(Path.Combine(root, "Tools~", "models", "heroes_hd"), "SB_Hero_*_HD.glb").Select(f => Path.GetFileNameWithoutExtension(f).Substring(8).Replace("_HD", "")).ToList();
            var missing = models.Where(id => !bl.ContainsKey(id)).ToList();
            check(missing.Count == 0, "tear: every hero model has an accepted line" + (missing.Count > 0 ? " - missing: " + string.Join(" ", missing) + " (node unity/Tools~/models/tear_check.mjs --write-baseline ID)" : ""));
        }
        // R42: move_baseline.txt stores the accepted cm and the smoke check compares it
        var mb = File.ReadAllLines(Path.Combine(repo, "docs", "sigilbound", "art", "move_baseline.txt")).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToList();
        check(mb.Count > 0 && mb.All(l => l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length == 3 && float.TryParse(l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _)),
            "move: every move_baseline.txt line is \"<hero> <clip> <accepted cm>\" (R42)");
        check(smoke.Contains("accepted cm") , "move: unity-smoke-check.sh compares SBMOVE against the accepted cm");
    }
}
