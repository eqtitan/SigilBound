// PLAN step 149 (Core/PerfPolicy.cs, Client/PerfLog.cs): the heavy unsplittable work at transitions waits for a quiet
// moment, figures build one per frame, the menus' arena is kept through a battle, sound loads async, every heavy step logs
// an SBPERF line, and the CI perf tour compares the old and new behaviour in one build.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class PerfPolicyTests
{
    public static void Run(Action<bool, string> check)
    {
        // Unload gate. Asked at 10 s, last unload long ago, screen changed at 10 s, last load at 10 s.
        bool U(bool spread, float now, float asked = 10, float last = -100, float screen = 10, float load = 10, bool battle = false)
            => PerfPolicy.UnloadNow(spread, now, asked, last, screen, load, battle);
        check(!U(true, 100, asked: -1) && !U(false, 100, asked: -1), "perf: no unload without a request");
        check(!U(true, 10.5f) && !U(true, 11.4f) && U(true, 11.6f), "perf: an unload waits 1.5 s of quiet after its request");
        check(!U(true, 30, screen: 29.5f) && !U(true, 30, load: 29.5f), "perf: a screen change or a model load in the last 1.5 s holds it back");
        check(!U(true, 30, battle: true), "perf: never while a battle is being fought");
        check(!U(true, 30, last: 20) && U(true, 30, last: 14), "perf: at most one unload every 15 s");
        check(U(false, 10, last: 6.9f) && !U(false, 10, last: 7.5f) && U(false, 10, battle: true, screen: 10, load: 10),
              "perf: the old behaviour (spread off) unloads at once, throttled to 3 s, battle or not");

        // glTF imports (team screen preloads, phone check build 2128): one at a time, paced per frame.
        check(PerfPolicy.GltfMayStart(true, false, 5, -100) && !PerfPolicy.GltfMayStart(true, true, 5, 1) && PerfPolicy.GltfMayStart(true, true, 11.5f, 1),
              "perf: one glTF import at a time; a stuck one stops holding the queue after 10 s");
        check(PerfPolicy.GltfMayStart(false, true, 5, 4.9f), "perf: spread off (the old behaviour) starts every import at once");
        check(!PerfPolicy.GltfDefer(true, false, 0) && !PerfPolicy.GltfDefer(true, false, 4.9) && PerfPolicy.GltfDefer(true, false, 5.0) && PerfPolicy.GltfDefer(true, true, 0),
              "perf: a paced import waits when the frame's heavy slot is taken or its 5 ms budget is used");
        check(!PerfPolicy.GltfDefer(false, true, 100), "perf: spread off never paces an import");

        // Hitches: frames over twice the median.
        var steady = Enumerable.Repeat(33.3f, 100).ToArray();
        check(PerfPolicy.Hitches(steady) == (0, 0f), "perf: a steady 30 fps has no hitches");
        var withSpikes = steady.Concat(new[] { 100f, 133f }).ToArray();
        var (n, ex) = PerfPolicy.Hitches(withSpikes);
        check(n == 2 && Math.Abs(ex - (100f + 133f - 4 * 33.3f)) < 0.01f, $"perf: two spikes over twice the median, excess {ex:0.0} ms");
        var slow = Enumerable.Repeat(120f, 50).Concat(new[] { 300f }).ToArray(); // the CI runner: every frame over 50 ms
        check(PerfPolicy.Hitches(slow).count == 1, "perf: on a slow device only the real stall counts, not every frame over 50 ms");
        check(PerfPolicy.Median(new float[] { 1, 3, 2, 4 }) == 2.5f && PerfPolicy.Median(new float[0]) == 0 && PerfPolicy.Hitches(new float[0]) == (0, 0f), "perf: median and empty input");

        // Client wiring (source guards).
        string root = AppContext.BaseDirectory;
        for (int k = 0; k < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); k++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "perf: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string hm = Src("HeroModels.cs"), arena = Src("Arena.cs"), sound = Src("Sound.cs"), shots = Src("ShotsMode.cs"), app = Src("App.cs"), run = Src("PhoneCheckRun.cs");
        int buildHd = hm.IndexOf("static IEnumerator BuildHd(", StringComparison.Ordinal);
        string bh = buildHd < 0 ? "" : hm.Substring(buildHd, Math.Min(9000, hm.Length - buildHd));
        int slot1 = bh.IndexOf("if (PerfLog.Spread) { yield return HeavySlot();", StringComparison.Ordinal), inst = bh.IndexOf("InstantiateMainSceneAsync(holder)", StringComparison.Ordinal),
            slot2 = bh.IndexOf("if (PerfLog.Spread) yield return HeavySlot();", StringComparison.Ordinal);
        check(slot1 > 0 && inst > slot1 && slot2 > inst, "perf: a figure's instantiate and its set-up each wait for a frame's heavy slot");
        check(bh.Contains("SBPERF fig {cacheKey}: instantiate") && bh.Contains("new TimedContext("), "perf: each figure logs its instantiate (main-thread, async included) and set-up time");
        int loadHd = hm.IndexOf("static IEnumerator LoadHd(", StringComparison.Ordinal);
        string lh = loadHd < 0 ? "" : hm.Substring(loadHd, Math.Min(8000, hm.Length - loadHd));
        int gate = lh.IndexOf("PerfPolicy.GltfMayStart(", StringComparison.Ordinal), gslot = lh.IndexOf("yield return HeavySlot();", Math.Max(0, gate), StringComparison.Ordinal),
            gload = lh.IndexOf("gltf.LoadGltfBinary(", StringComparison.Ordinal), grel = lh.IndexOf("_gltfBusy = false", StringComparison.Ordinal);
        check(gate > 0 && gslot > gate && gload > gslot && grel > gload && lh.Contains("new LoadPacer(") && lh.Contains("SBPERF gltf {cacheKey}"),
              "perf: a high-detail glTF import waits its turn and a heavy slot, is paced by LoadPacer, frees the gate and logs its main-thread time");
        check(hm.Contains("PerfPolicy.GltfDefer(PerfLog.Spread, _heavyFrame == Time.frameCount, TimedContext.PacedMs())") && hm.Contains("if (pacer != null) pacer.Loading = false;"),
              "perf: the pacer waits on the heavy slot and the frame's glTF budget only while loading (instantiate keeps glTFast's agent)");
        check(hm.Contains("PerfPolicy.UnloadNow(")&& hm.Contains("SBPERF unload") && hm.Contains("void Update() => TickUnload()") && !hm.Contains("_lastUnload = Time.unscaledTime; Resources.UnloadUnusedAssets(); }"),
              "perf: Resources.UnloadUnusedAssets waits for the quiet-moment gate and logs its time");
        check(app.Contains("PerfLog.BattleRunning = ") && app.Contains("PerfLog.ScreenChanged()"), "perf: App tells the gate when a battle runs and when the screen changes");
        check(arena.Contains("_menuScenery") && arena.Contains("MenuKeepSeconds") && arena.Contains("SBPERF arena"), "perf: the menus' arena is kept through a battle, and every arena build logs its time");
        // L101: a battle arena that repaints destroys the kept menu arena's materials; showing it again drew a magenta ground and sky.
        string scen = Src("Scenery.cs");
        check(arena.Contains("_menuPaint == Scenery.PaintVersion") && arena.Contains("_menuPaint = Scenery.PaintVersion") && scen.Contains("PaintVersion++; foreach (var m in _terrain.Values)")
              && scen.Contains("if (_paint.Count > 0) PaintVersion++;"), "perf: the kept menu arena is shown again only if no build in between destroyed its paint or terrain");
        // Scenery (source loaded here): mushroom caps on the 0.9 theme glow bloomed to flat cream discs (VFX report, Sunken Cathedral).
        check(scen.Contains("_cap = Materials.Glow(mote * 0.55f, mote, 0.3f);") && scen.Contains("name.StartsWith(\"mushrooms\") ? _cap : _glow")
              && scen.Contains("pc.Mesh.StartsWith(\"mushrooms\")) return _cap;") && !scen.Contains("Palette.Hex(th.MoteColor), 0.9f)"),
              "scenery: mushroom caps get a lit, softly glowing cap material on every placement path (not the bloom-white theme glow)");
        // L422: scenery paint (53-95 ms on the SM-X700, build 2128) runs each painter's rows on all cores; Spread off is serial,
        // and the SBPERF arena line carries a checksum so the perf tour's before/after passes prove the bytes match.
        string sp = Src("SceneryPaint.cs");
        check(sp.Contains("if (PerfLog.Spread && n >= 16 && System.Environment.ProcessorCount > 1) System.Threading.Tasks.Parallel.For(0, n, row);")
              && sp.Contains("else for (int i = 0; i < n; i++) row(i);")
              && System.Text.RegularExpressions.Regex.Matches(sp, @"Each\((h|w|n), (x|y) =>").Count == 5
              && System.Text.RegularExpressions.Regex.Matches(sp, @"Fold\(p[xag]\)").Count >= 7
              && scen.Contains("SceneryPaint.Sum = 0;") && scen.Contains("$\" sum {paintSum:x8}\""),
              "perf: scenery paint runs its rows on all cores (serial with Spread off) and logs a texel checksum per paint");
        StandInChecks(check, Src);
        check(sound.Contains("Resources.LoadAsync<AudioClip>") && sound.Contains("longest step"), "perf: effect clips warm up async, one file at a time");
        check(run.Contains("_checkPerf + \"; \" + line"), "perf: a phone check spike keeps every SBPERF step of its frame");
        check(shots.Contains("-sbShotsPerf") && shots.Contains("(\"before\", false), (\"after\", true)") && shots.Contains("EvictAllIdle()"),
              "perf: the perf tour runs the phone check before and after in one build, models evicted between passes");
        string wf = File.ReadAllText(Path.Combine(root, "..", ".github", "workflows", "sigilbound-unity.yml"));
        check(wf.Contains("-sbShotsPerf") && wf.Contains("^SBCHECK"), "perf: CI runs the perf tour and prints its reports");
    }

    // L427: block stand-ins in battle. All views of a cold stage are made at once (t = 0) and their imports run one at a time
    // (L419). Each unit is stepped frame by frame through the client's own rules (PerfPolicy.StandInDue with the clock held
    // while its import is queued, PerfPolicy.IntroHoldDone) and must show its model before its stand-in.
    static void StandInChecks(Action<bool, string> check, Func<string, string> Src)
    {
        const double dt = 1 / 30.0;
        // Import times from main build 2165 on the CI runner: smoke median 0.65 s, p90 0.93, max 1.5; video capture median 1.4, max 3.0.
        var cases = new (string name, double[] secs)[]
        {
            ("eight imports at 1.0 s", Enumerable.Repeat(1.0, 8).ToArray()),
            ("eight imports at the capture's 1.4 s", Enumerable.Repeat(1.4, 8).ToArray()),
            ("ten mixed imports up to 3.0 s", new[] { 0.65, 0.93, 1.5, 3.0, 1.4, 0.65, 2.2, 1.4, 0.93, 3.0 }),
        };
        foreach (var (name, secs) in cases)
        {
            var q = PerfPolicy.QueueTimes(secs);
            int standIns = 0, oldStandIns = 0; double firstTurn = -1, game = 0;
            for (int u = 0; u < q.Length; u++)
            {
                double own = 0, total = 0; bool shown = false;
                while (total < q[u].end)
                {
                    if (PerfPolicy.StandInDue(own, total, false)) { shown = true; break; }
                    total += dt; if (total > q[u].start) own += dt;   // queued until its import starts
                }
                if (shown) standIns++;
                if (q[u].end > PerfPolicy.StandInSeconds) oldStandIns++;   // the old clock: 5 s from the view
            }
            for (double t = 0; firstTurn < 0 && t < 60; t += dt, game += dt)
                if (PerfPolicy.IntroHoldDone(game, t, q.Any(x => x.end > t))) firstTurn = t;
            double allIn = q.Max(x => x.end);
            check(standIns == 0, $"stand-ins: {name}: no unit shows its block stand-in (old clock: {oldStandIns} would)");
            check(firstTurn >= Math.Min(allIn, PerfPolicy.IntroHoldSeconds) - dt && firstTurn <= Math.Max(PerfPolicy.IntroMinSeconds, Math.Min(allIn, PerfPolicy.IntroHoldSeconds)) + 2 * dt,
                  $"stand-ins: {name}: the first turn waits for the models, at most {PerfPolicy.IntroHoldSeconds} s (at {firstTurn:0.00} s, all in at {allIn:0.00} s)");
        }
        // The test means something: the old clock showed blocks on a cold stage at the capture's import time.
        check(PerfPolicy.QueueTimes(Enumerable.Repeat(1.4, 8).ToArray()).Count(x => x.end > PerfPolicy.StandInSeconds) >= 4,
              "stand-ins: with the old 5 s-from-view clock, a cold eight-unit stage at 1.4 s per import showed blocks");
        // A queue that never moves still shows the stand-in (the cap), and a failed or very slow own load still does.
        check(PerfPolicy.StandInDue(0, PerfPolicy.StandInCapSeconds, false) && PerfPolicy.StandInDue(5.0, 5.0, false) && !PerfPolicy.StandInDue(4.9, 19.9, false)
              && !PerfPolicy.StandInDue(7.9, 7.9, true) && PerfPolicy.StandInDue(8.0, 8.0, true), "stand-ins: own load over 5 s (8 s Titan) or 20 s in all shows the stand-in");
        check(!PerfPolicy.IntroHoldDone(0.4, 0.4, false) && PerfPolicy.IntroHoldDone(0.5, 0.5, false) && !PerfPolicy.IntroHoldDone(2, 3.9, true) && PerfPolicy.IntroHoldDone(0.5, 4.0, true)
              && PerfPolicy.IntroHoldDone(0.5, 6.0, true), "stand-ins: the opening beat is still 0.5 s with models in, and a lair or Titan intro uses up the 4 s hold");
        string cv = Src("CharacterView.cs"), hm = Src("HeroModels.cs"), bc = Src("BattleController.cs"), bars = Src("BattleController.Bars.cs");
        // Each IMGUI box is a material switch of its own, whatever its texture (L288): the bars' boxes go through one mesh.
        check(bars.Contains("BoxBatch.Flush();") && !bars.Contains("Ui.Bar(") && Src("BoxBatch.cs").Contains("Graphics.DrawMeshNow("), "battle bars: every bar's boxes are drawn as one mesh (BoxBatch), not one IMGUI draw each");
        int q0 = hm.IndexOf("Queue(id, +1);", StringComparison.Ordinal), gate = hm.IndexOf("PerfPolicy.GltfMayStart(", Math.Max(0, q0), StringComparison.Ordinal),
            q1 = hm.IndexOf("finally { Queue(id, -1); }", Math.Max(0, gate), StringComparison.Ordinal);
        check(q0 > 0 && gate > q0 && q1 > gate && hm.Contains("public static bool ImportQueued(Unit unit)"),
              "stand-ins: an import waiting its turn is marked queued for its model id until it starts (or its job ends)");
        check(cv.Contains("if (this != null && !finished() && !_onMenu) { ShowStandIn(true);"), "stand-ins: a menu keeps the portrait card while a hero or the Titan loads slowly, never the block figure");
        check(cv.Contains("!PerfPolicy.StandInDue(own, total, titan)") && cv.Contains("if (!HeroModels.ImportQueued(Unit)) own += dt;") && !cv.Contains("Time.realtimeSinceStartup < giveUp"),
              "stand-ins: a view's stand-in clock holds while its import is queued");
        check(cv.Contains("SBMODEL stand-in shown in battle:") && bars.Contains("_views[u].InBattle = true;") && bc.Contains("SBPERF standins: {CharacterView.BattleStandIns} shown in battle")
              && bc.Contains("LogStandIns();"), "stand-ins: every stand-in shown in battle is logged and each battle logs its count (SBPERF standins)");
        check(bc.Contains("yield return HoldForModels();") && !bc.Contains("FadeBossOut);   // MUSIC: the boss theme takes over from the lair reveal (or at once if it was skipped)\r\n            yield return new WaitForSeconds(0.5f);")
              && bc.Contains("SBPERF battle hold: first turn at"), "stand-ins: the first turn waits for models still loading (SBPERF battle hold)");
    }
}
