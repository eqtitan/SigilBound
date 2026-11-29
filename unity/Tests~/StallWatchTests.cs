// Screenshot-tour hang reporter (Core/StallWatch.cs, L045). Main build 229 stopped right after its first rendered frame
// and logged nothing for 25 minutes; the smoke step only said "no DONE line". These checks replay that timeline on a
// fake clock and check the wiring: ShotsMode feeds the watch, CI stops a stalled player early with native stacks.
using System;
using System.IO;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class StallWatchTests
{
    public static void Run(Action<bool, string> check)
    {
        // Build 229's timeline: tour start, a few frames, "RenderGraph is now enabled.", then no frame ever again.
        var w = new StallWatch(0);
        w.Step("start 1280x720 -> unity-smoke", 0);
        for (int f = 1; f <= 40; f++) w.Frame(f, f * 0.05);
        w.Log("SBMODEL read ubc_anims.glbz: 929664 -> 3532940 bytes");
        w.Log("RenderGraph is now enabled.");
        string first = null; double firstAt = -1; int reports = 0;
        for (double t = 5; t <= 1500; t += 5) { var l = w.Check(t); if (l == null) continue; reports++; if (first == null) { first = l; firstAt = t; } }
        check(first != null && firstAt <= 2 + w.FrameStallSec + 5, $"stall watch: a main thread that stops is reported within about a minute ({firstAt:0} s)");
        check(first != null && first.StartsWith("SBSTALL frames:") && first.Contains("after frame 40") && first.Contains("last tour line: start 1280x720") && first.Contains("last log line: RenderGraph is now enabled."),
            "stall watch: the report names the last frame, the last tour line and the last log line");
        check(reports >= 20 && reports <= 26, $"stall watch: a long stall is re-reported about once a minute, not every check ({reports} reports in 25 min)");

        // Long realtime waits in the tour (gallery 25 s, battle 150 s) are not stalls while frames run.
        var busy = new StallWatch(0); busy.Step("battle-mid", 0); bool quiet = true; int frame = 0;
        for (double t = 0; t < 280; t += 0.5) { busy.Frame(++frame, t); if (((int)(t * 2)) % 10 == 0 && busy.Check(t) != null) quiet = false; }
        check(quiet, "stall watch: no report while frames advance, even through a 280 s wait between tour lines");

        // Frames run but the tour never moves on (a coroutine waiting on a model or a battle that never ends).
        string tour = null;
        for (double t = 280; t < 400 && tour == null; t += 0.5) { busy.Frame(++frame, t); tour = busy.Check(t); }
        check(tour != null && tour.StartsWith("SBSTALL tour:") && tour.Contains("last tour line: battle-mid"), "stall watch: a tour that stops moving while frames run is reported as a tour stall");

        // A hitch that recovers stops the reports; a later stall is reported afresh.
        var h = new StallWatch(0); h.Frame(1, 0);
        bool hitch = h.Check(70) != null; h.Frame(2, 71); h.Step("saved 01-intro.png", 71);
        bool after = h.Check(100) != null; bool again = h.Check(140) != null;
        check(hitch && !after && again, "stall watch: reports stop once frames resume and start again on a new stall");
        check(h.LastFrame == 2, "stall watch: the last frame seen is kept");

        // CI reads the frame-stall seconds from shots.log (tools/unity-run-watched.sh): the pattern must match the message.
        var m = Regex.Match(first ?? "", "^SBSTALL frames: no new frame for ([0-9]+)");
        check(m.Success && int.Parse(m.Groups[1].Value) >= 60, "stall watch: the CI runner's SBSTALL pattern matches the watchdog's line");

        // ---------- wiring ----------
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "stall watch: client sources not found here (wiring checks skipped)"); return; }
        string shots = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        int wd = shots.IndexOf("StartWatchdog(dir);", StringComparison.Ordinal), rs = shots.IndexOf("StartCoroutine(RunShots(dir));", StringComparison.Ordinal);
        check(wd > 0 && rs > wd, "stall watch: ShotsMode starts the watchdog before the tour");
        check(shots.Contains("_watch?.Step(line, Now);") && shots.Contains("Watch?.Frame(Time.frameCount, Now)") && shots.Contains("IsBackground = true"),
            "stall watch: tour lines and frames feed the watch; the checker runs on a background thread");
        string repo = Path.GetDirectoryName(root);
        string runner = Path.Combine(repo, "tools", "unity-run-watched.sh"), wf = Path.Combine(repo, ".github", "workflows", "sigilbound-unity.yml"), smoke = Path.Combine(repo, "tools", "unity-smoke-check.sh");
        if (!File.Exists(runner) || !File.Exists(wf)) { check(true, "stall watch: tools/ or the workflow not here (CI wiring checks skipped)"); return; }
        string r = File.ReadAllText(runner), y = File.ReadAllText(wf), s = File.ReadAllText(smoke);
        check(r.Contains("'^SBSTALL frames: no new frame for [0-9]+'") && r.Contains("thread apply all bt") && r.Contains("stacks.txt"),
            "stall watch: the runner stops a stalled player early and saves its native stacks");
        check(y.Contains("tools/unity-run-watched.sh \"$LIMIT\" \"$OUT\"") && Regex.IsMatch(y, @"libasound2t64 gdb\b"), "stall watch: the CI smoke tour runs under the watched runner with gdb installed");
        check(s.Contains("^SBSTALL "), "stall watch: the smoke check prints the watchdog's lines");
    }
}
