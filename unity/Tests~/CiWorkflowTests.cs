// The Unity workflow's release rules (review 2026-11-30, PLAN steps 128-130; L024, L076, L079, L080), read from the
// workflow and tour sources so a later edit can't quietly bring back:
// - per-job concurrency groups that cancel a main run job by job (build 275: no APK, its Windows zip still published),
// - a Windows publish that doesn't wait for the same run's APK (unity-latest mixed builds 271 and 275),
// - a main run that ends green with no APK,
// - a Library cache that grows without bound (12.6 GB of a 10 GB limit) or whose save key drifts from its restore key (L219),
// - a proof run (task=proof) that builds an APK, publishes, uses the laptop for a release job, or looks like a build to the
//   auto-revert (owner decision 2026-12-05),
// - a smoke tour whose game tier floats with Auto while its budget line names Unity's quality level.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class CiWorkflowTests
{
    public static void Run(Action<bool, string> check)
    {
        string dir = AppContext.BaseDirectory, repo = null;
        for (int i = 0; i < 9 && dir != null && repo == null; i++, dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, ".github", "workflows", "sigilbound-unity.yml"))) repo = dir;
        if (repo == null) { check(true, "ci workflow: .github not here (skipped)"); return; }
        string y = File.ReadAllText(Path.Combine(repo, ".github", "workflows", "sigilbound-unity.yml")).Replace("\r\n", "\n");
        string Job(string name)
        {
            int a = y.IndexOf("\n  " + name + ":\n", StringComparison.Ordinal);
            if (a < 0) return "";
            var m = Regex.Match(y.Substring(a + 1), @"\n  [a-z][a-z-]*:\n");
            return m.Success ? y.Substring(a + 1, m.Index + 1) : y.Substring(a + 1);
        }

        // One group per ref for the whole run, before the jobs; none of the Unity build jobs has a group of its own.
        int jobsAt = y.IndexOf("\njobs:\n", StringComparison.Ordinal), conc = y.IndexOf("\nconcurrency:\n", StringComparison.Ordinal);
        check(conc > 0 && conc < jobsAt && y.Substring(conc, 200).Contains("${{ github.ref }}") && y.Substring(conc, 200).Contains("cancel-in-progress: false"),
            "ci workflow: one concurrency group per ref for the whole run (a branch dispatch never bumps a main run; L079)");
        var build = new[] { "android", "linux-build", "windows" };
        check(build.Append("linux-preview").All(j => Job(j).Length > 0 && !Job(j).Contains("concurrency:")),
            "ci workflow: android, linux-build, linux-preview and windows have no job-level concurrency group (no job-by-job cancelling)");
        string win = Job("windows");
        check(Regex.IsMatch(win, @"Publish to the unity-latest release[\s\S]*needs\.publish-android\.result == 'success'"),
            "ci workflow: the Windows zip is published only when the same run's APK was (unity-latest never mixes builds)");
        string rc = Job("release-check");
        check(rc.Contains("always()") && rc.Contains("refs/heads/main") && rc.Contains("needs.publish-android.result") && rc.Contains("exit 1"),
            "ci workflow: release-check fails a main run that published no APK (L024)");
        string pa = Job("publish-android");
        int up = pa.IndexOf("retry gh release upload unity-latest Sigilbound-Unity.apk", StringComparison.Ordinal), del = pa.IndexOf("delete-asset unity-latest", StringComparison.Ordinal);
        check(up > 0 && del > up, "ci workflow: publish-android uploads the new APK before removing the old versioned copy");
        // Library cache (L079, L219): one key per platform computed before Unity runs (a hashFiles() key at save time drifted
        // and never matched the next restore), saved from main only after a successful build, older entries pruned so
        // per-commit keys can't fill the 10 GB limit (12.6 GB once), a restored Library emptied before a retry if Unity died on it.
        check(!y.Contains("hashFiles('unity/Assets/**')") && build.All(j => Job(j).Contains("actions/cache/save@") && Job(j).Contains("refs/heads/main")),
            "ci workflow: the Unity Library cache is saved from main only");
        string[] plat = { "android", "linux", "windows" };
        check(build.Select((j, i) => (job: Job(j), p: plat[i])).All(t =>
                t.job.Contains($"unity-library-cache.sh key {t.p}") && t.job.Contains($"unity-library-cache.sh prune {t.p}")
                && Regex.Matches(t.job, @"key: \$\{\{ steps\.libkey\.outputs\.key \}\}").Count == 2
                && !Regex.IsMatch(t.job, @"key: unity-library-[a-z]+-\$\{\{ hashFiles")
                && Regex.IsMatch(t.job, @"Save the Unity Library cache[^\n]*\n[\s\S]{0,600}if: [^\n]*outcome == 'success' \|\| steps\.[a-z]+2\.outcome == 'success'")
                && t.job.Contains("unity-library-cache.sh mark")),
            "ci workflow: each Library cache key is computed before the build, saved only after a successful build, then older entries are pruned");
        string cacheSh = File.ReadAllText(Path.Combine(repo, "tools", "ci", "unity-library-cache.sh"));
        string whySh = File.ReadAllText(Path.Combine(repo, "tools", "ci", "unity-build-why.sh"));
        check(cacheSh.Contains("git ls-tree -r HEAD -- unity/Assets") && cacheSh.Contains("--ref refs/heads/main") && whySh.Contains(".sb-restored") && whySh.Contains("-newer"),
            "ci workflow: the cache key hashes the tracked asset tree, pruning touches main's caches only, a retry empties a Library Unity died on");

        // Balance sims (L006, L020, L090): the trigger list classifies every Core entry, names only real paths, and the
        // job runs the three probes and SimGate inside 30 minutes.
        string listPath = Path.Combine(repo, "unity", "Tests~", "fixtures", "balance-paths.txt");
        var entries = File.Exists(listPath) ? File.ReadAllLines(listPath).Where(l => l.StartsWith("+ ") || l.StartsWith("- ")).Select(l => (on: l[0] == '+', path: l.Substring(2).Trim())).ToList() : new List<(bool on, string path)>();
        string coreDir = Path.Combine(repo, "unity", "Assets", "Sigilbound", "Core");
        var core = Directory.GetFiles(coreDir).Where(f => !f.EndsWith(".meta")).Select(f => "unity/Assets/Sigilbound/Core/" + Path.GetFileName(f))
            .Concat(Directory.GetDirectories(coreDir).Select(d => "unity/Assets/Sigilbound/Core/" + Path.GetFileName(d) + "/")).ToList();
        var unlisted = core.Where(c => entries.Count(e => e.path == c) != 1).ToList();
        check(entries.Count > 0 && unlisted.Count == 0,
            "ci workflow: balance-paths.txt classifies every Core file and folder exactly once (+ runs the sims, - never moves them)" + (unlisted.Count > 0 ? " - unlisted or doubled: " + string.Join(", ", unlisted) : ""));
        var missing = entries.Where(e => e.path.EndsWith("/") ? !Directory.Exists(Path.Combine(repo, e.path)) : !File.Exists(Path.Combine(repo, e.path))).Select(e => e.path).ToList();
        check(missing.Count == 0, "ci workflow: every balance-paths.txt entry exists" + (missing.Count > 0 ? " - missing: " + string.Join(", ", missing) : ""));
        var mustRun = new[] { "Core/Battle.cs", "Core/GameData.cs", "Core/Game.cs", "Core/Trials.cs", "Tests~/CombatStats.cs", "Tests~/SimGate.cs", "Tests~/fixtures/balance-paths.txt" };
        check(mustRun.All(m => entries.Any(e => e.on && e.path.EndsWith(m))), "ci workflow: combat, roster, curve and economy code and the sims themselves trigger the sims job");
        string scope = Job("sims-scope"), sims = Job("sims");
        var tm = Regex.Match(sims, @"timeout-minutes: (\d+)");
        check(scope.Contains("unity/Tests~/fixtures/balance-paths.txt") && scope.Contains("run=true") && scope.Contains("run=false")
            && sims.Contains("needs: sims-scope") && sims.Contains("needs.sims-scope.outputs.run == 'true'") && tm.Success && int.Parse(tm.Groups[1].Value) <= 30
            && sims.Contains("-- campaign 200") && sims.Contains("-- roles") && sims.Contains("-- titandmg") && sims.Contains("-- simgate") && sims.Contains("GITHUB_STEP_SUMMARY"),
            "ci workflow: sims-scope reads balance-paths.txt; sims runs campaign 200, roles, titandmg and SimGate in 30 minutes or less");
        string probes = File.ReadAllText(Path.Combine(repo, "unity", "Tests~", "CombatStats.cs"));
        check(Regex.Matches(probes, @"PinTitanDay\(g, k\);").Count == 2, "ci workflow: the titandmg probe pins each fight's clock (the Titan's element is the weekday's; L038, L168)");
        // A pipe into tee keeps the left side's failure only under pipefail: GitHub's default bash -e has none, so a failing test run
        // went green (main build 2370, L480). Each run line piping into tee needs shell: bash on its step or set -o pipefail on the line.
        {
            var lines = y.Split('\n'); var bad = new List<string>(); int teeLines = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!Regex.IsMatch(lines[i], @"\|\s*tee\b") || lines[i].TrimStart().StartsWith("#")) continue;
                teeLines++; int st = i; while (st > 0 && !Regex.IsMatch(lines[st], @"^\s*- (name|uses|run):")) st--;
                bool shellBash = false; for (int k = st; k < i; k++) if (Regex.IsMatch(lines[k], @"^\s*shell:\s*bash\s*$")) shellBash = true;
                if (!shellBash && !lines[i].Contains("set -o pipefail")) bad.Add($"line {i + 1}");
            }
            check(teeLines >= 2 && bad.Count == 0, $"ci workflow: every pipe into tee keeps the left side's failure (shell: bash or set -o pipefail; {teeLines} found, without: {(bad.Count == 0 ? "none" : string.Join(", ", bad))})");
        }
        // The rule moved from CLAUDE.md to the Core rule file, which loads when a Core file is opened (PR 314).
        string coreRule = Path.Combine(repo, ".claude", "rules", "core.md"), simRule = File.Exists(coreRule) ? File.ReadAllText(coreRule) : "";
        check(simRule.Contains("balance-paths.txt") && simRule.Contains("CI `sims` table"), "ci workflow: the Core rule file's sim rule points at the CI sims job");

        // Proof-only task (owner decision 2026-12-05, docs/sigilbound/studio/PROOFS.md): checks, linux-build and the tours, nothing else.
        check(Regex.IsMatch(y, @"options: \[[^\]]*""proof""") && Job("checks").Contains("inputs.task == 'proof'") && Job("secrets").Contains("inputs.task == 'proof'"),
            "ci workflow: the proof task runs checks and the secrets check");
        check(Regex.IsMatch(Job("android"), @"\n    if: [^\n]*inputs\.task != 'proof'") && Regex.IsMatch(win, @"\n    if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(pa, @"\n    if: [^\n]*inputs\.task != 'proof'") && Regex.IsMatch(rc, @"\n    if: [^\n]*\(github\.event_name == 'push' \|\| inputs\.task == 'build-apk'\)")
            && !Job("android-store").Contains("'proof'"),
            "ci workflow: a proof skips android, windows, publish-android and release-check");
        string lp = Job("linux-preview"), lb = Job("linux-build");
        check(Regex.IsMatch(lp, @"Publish to the unity-preview release[\s\S]{0,300}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"Night lighting comparison[\s\S]{0,600}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"Perf tour[\s\S]{0,800}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"name: Smoke tour[\s\S]*CLIP_HEROES: [^\n]*inputs\.clip_heroes") && Regex.IsMatch(y, @"\n      clip_heroes:\n"),
            "ci workflow: a proof publishes nothing, skips the night and perf tours, and keeps clip_heroes");
        // Review videos (owner decision 2026-12-18, L405): clip_heroes or capture_scene run the video pass after the smoke tour,
        // at 1280x720, encoded by sheet-video.mjs into the smoke artifact's video/ folder, raw frames deleted. What they show gates nothing; a cut-off run or a missing clip fails the job (L460).
        var vid = Regex.Match(lp, @"\n      - name: Review videos[\s\S]*?(?=\n      - name: )").Value;
        check(Regex.IsMatch(y, @"\n      capture_scene:\n        description: [^\n]+\n        type: string\n")
            && Regex.IsMatch(vid, @"\n        if: [^\n]*github\.event_name == 'workflow_dispatch'[^\n]*\(inputs\.clip_heroes != '' \|\| inputs\.capture_scene != ''\)")
            && Regex.IsMatch(vid, @"CAPTURE_SCENE: \$\{\{ inputs\.capture_scene \}\}") && vid.Contains("[[ \"$CAPTURE_SCENE\" =~ ^$ITEM(\\;$ITEM)*$ ]]")
            && vid.Contains("-sbShotsVideo") && vid.Contains("\"-sbCapture=$CAPTURE_SCENE\"") && vid.Contains("video heroes 1280 720 \"-sbClipHeroes=$CLIP_HEROES\"")
            && vid.Contains("SIZE=\"${SIZE:-1280x720}\"") && vid.Contains("-screen 0 ${w}x${h}x24") && vid.Contains("-screen-width \"$w\" -screen-height \"$h\"")
            && Regex.IsMatch(vid, @"node tools/release/sheet-video\.mjs encode ""\$OUT/video-frames"" unity-smoke/video") && Regex.IsMatch(vid, @"\n          rm -rf ""\$OUT""\n")
            && !vid.Contains("GITHUB_OUTPUT") && !vid.Contains("continue-on-error: false")
            && lp.IndexOf("name: Review videos", StringComparison.Ordinal) > lp.IndexOf("name: Smoke tour", StringComparison.Ordinal)
            && lp.IndexOf("name: Review videos", StringComparison.Ordinal) < lp.IndexOf("name: Upload the smoke shots and logs", StringComparison.Ordinal),
            "ci workflow: clip_heroes or capture_scene record the review videos after the smoke tour (1280x720, -sbShotsVideo), encoded to the smoke artifact's video/ and no raw frames kept");
        string vShots = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.cs")).Replace("\r\n", "\n");
        string vSrc = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.Video.cs")).Replace("\r\n", "\n");
        check(vShots.Contains("if (VideoArg()) { yield return VideoTour(); yield break; }") && vSrc.Contains("Time.captureFramerate = TrailerFps;")
            && vSrc.Contains("yield return Clip(name, seconds, null, VideoRoot);") && vSrc.Contains("const string VideoRoot = \"video-frames\";")
            && Regex.IsMatch(vSrc, @"\[""day""\] = [^\n]*LookSpec\(""day""\)") && Regex.IsMatch(vSrc, @"\[""forge""\] = [^\n]*LookSpec\(""forge""\)") && vSrc.Contains("[\"arena\"] = ")
            && vSrc.Contains("SBVIDEO-COVER") && vSrc.Contains("VideoSeconds = 5") && vShots.Contains("var added = LookTeam(G, ids);"),
            "review videos: -sbShotsVideo records each clip at a fixed 30 fps of game time into video-frames/, ClipLookPass's battle setup is shared, the day and forge scenes exist, and SBVIDEO-COVER logs what each battle clip held (L157)");
        // Phase 2 (decisions/video-sheets-followups, L406): the hero battle clip stages its opening (a foe first, then the hero's
        // ult, then its strike: the ult came third and fell after the 5 s window) and starts 0.3 s in; the turntable stands on the day look arena under the battle light, not Home.
        int so = vSrc.IndexOf("static string StageOpening(", StringComparison.Ordinal), tb = vSrc.IndexOf("Vector3 TurntableBackdrop()", StringComparison.Ordinal);
        string soBody = so < 0 ? "" : vSrc.Substring(so, Math.Min(900, vSrc.Length - so)), tbBody = tb < 0 ? "" : vSrc.Substring(tb, Math.Min(500, vSrc.Length - tb));
        check(soBody.Contains("foes[0].Tm = Sigilbound.Core.Battle.TmFull + 200;") && soBody.Contains("hero.Tm = Sigilbound.Core.Battle.TmFull + 100;")
            && soBody.Contains("hero.Cds[i] = i == 2 ? 0 : 3;") && soBody.Contains("f.Spd = Math.Min(f.Spd, hero.Spd / 3);")
            && vSrc.Contains("[\"staged\"] = \"1\"") && vSrc.Contains("public const float HeroLead = 0.3f;")
            && Regex.IsMatch(vSrc, @"Battle\.Begin\(spec\);\n[^\n]*\n\s*if \(Arg\(args, ""staged"", ""0""\) == ""1""\) ShotLog\([^\n]*StageOpening\(Battle\.Engine\)")
            && tbBody.Contains("Arena.Build(") && tbBody.Contains("Arena.BrightenBattle(false);") && vSrc.Contains("var centre = TurntableBackdrop();") && vSrc.Contains("backdrop=day-look"),
            "review videos: the hero battle clip stages a foe first, then the hero's ult and its strike, from 0.3 s in; the turntable stands on the day look arena under the battle light");
        // Phase 3 (L409): sound by an offline mix. Every effect goes through Sound.Play or PlayCue, which report it to Sound.CueLog
        // (null in play); the battle clip logs from before its Begin and writes cues.txt; Clip marks frame 0.
        string snd = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "Sound.cs")).Replace("\r\n", "\n");
        string trl = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.Trailer.cs")).Replace("\r\n", "\n");
        check(Regex.Matches(snd, @"CueLog\?\.Invoke\(").Count == 2 && snd.Contains("public static System.Action<string, float, float, float> CueLog;")
            && Regex.IsMatch(snd, @"src\.PlayOneShot\(set\[i\], gain\);\n\s*CueLog\?\.Invoke\(set\[i\]\.name, gain \* src\.volume, src\.pitch, src\.panStereo\);")
            && Regex.IsMatch(vSrc, @"StartCues\(\);\n\s*try\n\s*\{\n\s*Battle\.Begin\(spec\);") && vSrc.Contains("WriteCues(name, seconds);") && vSrc.Contains("\"cues.txt\"")
            && vSrc.Contains("Sound.CueLog = null; _cues = null;") && trl.Contains("if (i == 0) _cueFrame0 = Time.frameCount;"),
            "review videos: every effect a battle clip plays is logged through Sound.CueLog (null in play) into cues.txt, timed from the clip's frame 0, for the offline mix");
        // Phase 4 (video-sheets-4, battle-scenes spec): named captures fx:skill=<name> (the staged skill shot's cast, 3.0 s from
        // 0.5 s before it, turns held, with its cues), titan:beat=crit|bolt (3.0 s centred on the beat) and puzzle (Ysolde, 2-6,
        // the whole 5.0 s show at 1x plus 0.5 s); Hell's Puzzle's own cue source is followed (seeks, Pause/UnPause) into the
        // sheet as offset/until columns; the encoder trims each clip to its own length.
        {
            var parsed = VideoCaptures.Parse("puzzle;fx:skill=eruption,name=eruption-main;titan:beat=crit;titan:beat=bolt;arena:stage=04-6");
            var names = parsed.Select(c => VideoCaptures.Name(c.id, c.args)).ToList();
            check(parsed.Count == 5 && parsed[1].id == "fx" && parsed[1].args["skill"] == "eruption" && parsed[2].args["beat"] == "crit"
                && string.Join(" ", names) == "scene_puzzle scene_eruption-main scene_titan_crit scene_titan_bolt scene_arena_04-6",
                "review videos: capture items parse (id:key=value,... split by ;) and name their clips scene_<id>_<skill|beat|stage> or scene_<name>, so main and branch pairs match: " + string.Join(" ", names));
            string bars = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "BattleController.Bars.cs")).Replace("\r\n", "\n");
            var sceneList = Regex.Match(vShots, @"StagedSkillScenes = \{ ([^}]*) \}").Groups[1].Value;
            var switchTags = Regex.Matches(vShots, @"\n\s*""(scene-[0-9H-]+)"" => new \(string, int, string, Element\?\)\[\]").Select(m => m.Groups[1].Value).ToList();
            check(Regex.IsMatch(vSrc, @"\[""fx""\] = [^\n]*VideoSkill") && Regex.IsMatch(vSrc, @"\[""titan""\] = [^\n]*VideoTitan") && Regex.IsMatch(vSrc, @"\[""puzzle""\] = [^\n]*VideoPuzzle")
                && vSrc.Contains("SkillSeconds = 3f, SkillPre = 0.5f, TitanSeconds = 3f, PuzzleAfter = 0.5f") && vSrc.Contains("Battle.StageSkill(hero, idx, el, true)")
                && vSrc.Contains("(float)PuzzleCloseup.Total(1) + after") && vSrc.Contains("Arg(a, \"holder\", \"ysolde\")") && vSrc.Contains("Arg(a, \"stage\", \"02-6\")")
                && vSrc.Contains("Battle.StageTitanCrit(hero)") && vSrc.Contains("ArenaReactor.Live.StageStrike(boltAt);") && vSrc.Contains("Battle.HoldTurns = true;")
                && bars.Contains("public bool StageSkill(string heroId, int idx, Element? el = null, bool sound = false)") && bars.Contains("public string StageTitanCrit(string heroId)")
                && Regex.IsMatch(bars, @"if \(sound\)\n\s*\{\n\s*_banner = sk\.Name;") && vSrc.Contains("boltFrames={boltFrames}") && vSrc.Contains("Battle.ClearStageBanner();") && !vSrc.Contains("new Vector3(0.16f, 0.5f, 0)")
                && switchTags.Count >= 5 && switchTags.All(t => sceneList.Contains($"\"{t}\"")),
                "review videos: fx:skill= replays the fx-skill-*-staged cast with its cues (every StagedSkills scene is in StagedSkillScenes), titan:beat= stages a crit or a bolt mid-clip (the bolt near the middle, its drawn frames counted), a staged cast shows its own banner, puzzle records Ysolde's full show at 1x" + (switchTags.All(t => sceneList.Contains($"\"{t}\"")) ? "" : "; StagedSkillScenes misses " + string.Join(",", switchTags.Where(t => !sceneList.Contains($"\"{t}\"")))));
            // CueFollow on a made-up run: the mixer at 3x game speed (0.1 s of audio per 1/30 s frame), PlayCue on frame 100.
            // The puzzle's 1x show: no event at all (the hum plays out in the file); a Pause at frame 130 stops at 1.00 s of
            // game clock (not the 3.0 s the wall-clock source reached) and UnPause at frame 160 resumes from there; a seek ahead
            // (the hold skipped) is applied from its target, a seek to where the game clock already is is not.
            var cf = new CueFollow(30); cf.Start(100, 0, 0, 1);
            var evs = new List<string>();
            void Look(int f, bool playing, double t, double dsp) { var e = cf.Step(f, playing, t, dsp, 1, 4.04); if (e.HasValue) evs.Add($"{e.Value.kind}@{f}:{e.Value.at:0.00}{(e.Value.applied ? "" : "x")}"); }
            for (int f = 101; f <= 130; f++) Look(f, f < 130, Math.Min(3.0, (f - 100) * 0.1), (f - 100) * 0.1);
            bool quietThenPause = evs.Count == 1 && evs[0] == "pause@130:1.00" && cf.Paused;
            for (int f = 131; f <= 160; f++) Look(f, f >= 160, 3.0, (f - 100) * 0.1);
            bool unpaused = evs.Count == 2 && evs[1] == "unpause@160:1.00" && cf.Open && Math.Abs(cf.GameClock(190) - 2.0) < 1e-6;
            Look(161, true, 3.5, 6.1);                     // 0.4 s past its own wall-clock play and ahead of the game clock (1.03): applied
            bool seekAhead = evs.Count == 3 && evs[2] == "seek@161:3.50" && Math.Abs(cf.GameClock(161) - 3.5) < 1e-6;
            Look(171, true, 3.9, 6.2);                     // a jump to about where the game clock already is (3.83): ignored
            bool seekBack = evs.Count == 4 && evs[3].EndsWith("x") && Math.Abs(cf.GameClock(171) - (3.5 + 10 / 30.0)) < 1e-6;
            var quiet = new CueFollow(30); quiet.Start(0, 0, 0, 1); int n1x = 0;
            for (int f = 1; f < 200; f++) { double w = Math.Min(4.04, f * 0.1); if (quiet.Step(f, w < 4.04, w >= 4.04 ? 0 : w, f * 0.1, 1, 4.04).HasValue) n1x++; }
            check(quietThenPause && unpaused && seekAhead && seekBack && n1x == 0 && !quiet.Open,
                "review videos: CueFollow keeps Hell's Puzzle's cue on the game clock: the 1x show is one row (its hum plays out), a Pause stops at the game clock, UnPause resumes there, only forward seeks start a new row: " + string.Join(" ", evs) + $" 1x events={n1x}");
            check(snd.Contains("public AudioSource CueSource => _cue;") && vSrc.Contains("IEnumerator CueWatch(int run)") && vSrc.Contains("StartCoroutine(CueWatch(_cueRun));")
                && vSrc.Contains("_cueFollow.Step(Time.frameCount, src.isPlaying, src.time, AudioSettings.dspTime, src.pitch, src.clip.length)") && vSrc.Contains("SBVIDEO-CUESRC {kind}")
                && vSrc.Contains("offset_s until_s") && trl.Contains("MarkOffscreen(); var tex = ScreenCapture.CaptureScreenshotAsTexture();"),
                "review videos: Hell's Puzzle's own cue source is followed every frame (Pause, UnPause, forward seeks on the game clock) into cues.txt's offset/until columns, so its hum is under the close-up (L409); every recorded frame is marked off screen (L412)");
        }
        // A ' inside ${VAR:-default} opens a quote in bash: proof-run's first version failed on "What's" (run 47499433458).
        check(!Regex.IsMatch(y, @"\$\{[A-Za-z_]+:-[^}\n]*'[^}\n]*\}"), "ci workflow: no apostrophe inside a ${VAR:-default} in a run block (bash reads it as a quote)");
        check(Job("proof-run").Contains("inputs.task == 'proof'") && !Job("proof-run").Contains("needs:"),
            "ci workflow: a proof run is marked by the proof-run job from its start (the auto-revert skips it)");
        string rollbackCore = File.ReadAllText(Path.Combine(repo, "tools", "release", "rollback-core.mjs"));
        string ar = File.ReadAllText(Path.Combine(repo, "tools", "release", "auto-revert.mjs"));
        check(rollbackCore.Contains("export const isBuildDispatch") && rollbackCore.Contains("ran(\"proof-run\")") && ar.Contains("isBuildDispatch("),
            "ci workflow: the auto-revert never counts a proof dispatch on main as a build");

        // Laptop runner (tools/runner/README.md): only linux-build and linux-preview may leave GitHub's runners, and only for a proof.
        var jobNames = Regex.Matches(y.Substring(jobsAt), @"\n  ([a-z][a-z-]*):\n").Select(m => m.Groups[1].Value).ToList();
        check(jobNames.Count > 8 && jobNames.Where(j => j != "linux-preview" && j != "linux-build").All(j => Regex.IsMatch(Job(j), @"\n    runs-on: ubuntu-latest\n")),
            "ci workflow: every job but linux-build and linux-preview runs on ubuntu-latest (release and publish never use the laptop)");
        check(new[] { lb, lp }.All(j => j.Contains("runs-on: ${{ fromJSON(needs.pick-runner.outputs.labels || '\"ubuntu-latest\"') }}")) && Job("pick-runner").Contains("inputs.task == 'proof' && 'yes'"),
            "ci workflow: linux-build's and linux-preview's runner comes from pick-runner and defaults to ubuntu-latest");
        string pick = File.ReadAllText(Path.Combine(repo, "tools", "runner", "pick-runner.sh"));
        check(Regex.IsMatch(pick, @"\[ ""\$\{PROOF:-\}"" = yes \] \|\| hosted") && pick.Contains("sigilbound-proof") && pick.Contains("'online false'"),
            "ci workflow: pick-runner gives the laptop only to proofs, and in auto only when it is online and idle");
        check(Regex.IsMatch(lb, @"Free disk space[^\n]*\n\s+if: runner\.environment == 'github-hosted'")
            && Regex.IsMatch(lb, @"Restore the Unity Library cache\n[\s\S]{0,500}if: runner\.environment == 'github-hosted'")
            && lb.Contains("laptop-in linux") && lb.Contains("laptop-out linux") && !lp.Contains("free-disk-space"),
            "ci workflow: on the laptop, linux-build never frees disk space and keeps its own Library instead of actions/cache");
        check(Job("checks").Contains("timeout-minutes:") && Job("secrets").Contains("timeout-minutes:") && Job("checks").Contains("dotnet run -c Release --project unity/Tests~"),
            "ci workflow: checks and secrets have timeouts; the tests run in Release (L001, L041)");
        check(Job("checks").Contains("name: sigilbound-prepared-models") && build.All(j => Job(j).Contains("pattern: sigilbound-prepared-models*") && !Job(j).Contains("node prepare-models.mjs")),
            "ci workflow: models are prepared once (checks) and every build ships those exact bytes");
        check(Job("android").Contains("WARN=210000000") && Job("android").Contains("LIMIT=220000000"), "ci workflow: the APK step errors over 220 MB and warns over 210 MB (owner ceiling 2026-12-05, L080)");
        check(Job("layout-tours").Contains("-sbShotsPhone -sbMobileScale"), "ci workflow: every build has a phone pass at the phone UI scale (L083)");

        // Rollback (owner decisions 2026-12-04, docs/sigilbound/studio/ROLLBACK.md; L153, L154).
        int prev = pa.IndexOf("gh release download unity-latest", StringComparison.Ordinal);
        check(prev > 0 && prev < up && pa.Contains("Sigilbound-Unity-previous.apk") && pa.Contains("unity-previous/Sigilbound-Unity-previous.apk"),
            "ci workflow: publish-android keeps the APK testers had as unity-previous before replacing it, and the notes link both");
        check(rc.Contains("refs/tags/$TAG") && rc.Contains("TAG: build-${{ github.run_number }}"),
            "ci workflow: release-check tags a fully published run build-NNN (the auto-revert's lower bound)");
        check(build.All(j => Regex.Matches(Job(j), "run: bash tools/ci/unity-build-why.sh").Count == 1 && Regex.Matches(Job(j), "game-ci/unity-builder@").Count == 2),
            "ci workflow: android, linux-build and windows retry their Unity build once on the licence seat flake or a Maven 429 (L153)");
        check(Job("checks").Contains("inputs.task == 'checks-only'") && !Job("secrets").Contains("checks-only") && Job("checks").Contains("node --test tools/release/"),
            "ci workflow: the checks-only task runs the checks with no Unity build; checks runs the release logic tests");
        check(Regex.IsMatch(y, @"\n  pull_request:\n(    #[^\n]*\n)*    paths: \[[^\]\n]*""tools/\*\*""[^\]\n]*""docs/sigilbound/brain/\*\*""[^\]\n]*""\.gitattributes""\]"),
            "ci workflow: a PR that touches only tools/, the brain or the merge rules still gets a checks run");
        // The display matrix runs as its own job beside the smoke tour (L221), and still holds the publish.
        // Since build-team (2026-12-13) the shapes run in four display-matrix-part jobs side by side; display-matrix merges their
        // shots and holds the publish (outputs.layout), so its name and output stay what publish-android and proof-core read.
        string dm = Job("display-matrix-part"), dmGate = Job("display-matrix");
        check(dm.Contains("-sbShotsMatrix=\"$name\"") && !lp.Contains("-sbShotsMatrix") && Regex.IsMatch(dm, @"\n    needs: \[checks, secrets, android, linux-build\]\n") && !Regex.IsMatch(dm, @"\n    needs: [^\n]*linux-preview"),
            "ci workflow: the display matrix is its own job that starts with linux-preview, not after it");
        // The Linux player is built by a job of its own (2026-12-22): the tour jobs used to start beside the build and poll for it,
        // 13 to 50 machine-minutes a run, and in a busy queue they held the machines that build was waiting for. They now start
        // when linux-build has succeeded; without a build they are skipped, their outputs are empty and nothing is published.
        var tourJobs = new[] { "linux-preview", "display-matrix-part", "layout-tours", "motion-tour-part" };
        check(lb.Contains("name: sigilbound-linux-preview\n") && !lb.Contains("-sbShots") && !lb.Contains("xvfb")
            && tourJobs.All(j => Regex.IsMatch(Job(j), @"\n    needs: \[[^\]\n]*\blinux-build\]\n") && Regex.IsMatch(Job(j), @"\n    if: \$\{\{ !cancelled\(\) && [^\n]*needs\.linux-build\.result == 'success'")
                && Job(j).Contains("pattern: sigilbound-linux-preview*") && Job(j).Contains("actions: read") && !Job(j).Contains("game-ci/unity-builder")),
            "ci workflow: linux-build builds the Linux player and nothing else; every tour job starts only after it succeeded, and downloads that player");
        var pollers = jobNames.Where(j => Job(j).Contains("actions/runs/$GITHUB_RUN_ID") || Regex.IsMatch(Job(j), @"name: Wait for ")).ToList();
        check(pollers.Count == 0, "ci workflow: no job holds a machine while it waits for another job of its run; use needs (L221)" + (pollers.Count > 0 ? " - waiting: " + string.Join(", ", pollers) : ""));
        check(Regex.IsMatch(pa, @"\n    needs: \[[^\]\n]*display-matrix") && Regex.IsMatch(pa, @"\n    if: [^\n]*needs\.display-matrix\.outputs\.layout == 'passed'")
            && Regex.IsMatch(win, @"\n    needs: \[[^\]\n]*display-matrix") && win.Contains("needs.display-matrix.outputs.layout == 'passed'") && !y.Contains("linux-preview.outputs.layout"),
            "ci workflow: publish-android and the Windows publish wait for the display matrix's layout gate");
        check(dm.Contains("'^SBLAYOUT .* inProgress=True .*BROKEN'") && dm.Contains("'^SBOVER '") && dm.Contains("name: sigilbound-unity-matrix-part-${{ matrix.part }}") && !dm.Contains("game-ci/unity-builder")
            && dmGate.Contains("needs: [display-matrix-part]") && dmGate.Contains("name: sigilbound-unity-matrix\n") && dmGate.Contains("PARTS: ${{ needs.display-matrix-part.result }}")
            && dmGate.Contains("layout: ${{ steps.verdict.outputs.layout }}") && dmGate.Contains("echo \"layout=passed\"") && !dmGate.Contains("game-ci/unity-builder"),
            "ci workflow: the display matrix fails on a broken battle layout or a shot over budget, uploads its own artifact and uses no Unity licence");
        // L460: build 2295 went out with the tablet's last shot never taken: a slow runner hit the 360 s limit and the step only warned.
        int perShape = int.Parse(Regex.Match(dm, @"unity-run-watched\.sh (\d+) ").Groups[1].Value), jobMin = int.Parse(Regex.Match(dm, @"\n    timeout-minutes: (\d+)").Groups[1].Value);
        int mostShapes = Regex.Matches(dm, @"\n            shapes: ([^\n]+)").Max(m => m.Groups[1].Value.Split(' ').Length);
        check(perShape >= 480 && jobMin >= 70 + mostShapes * (perShape / 60 + 3) + 20,
            $"ci workflow: a matrix shape has {perShape} s (at least 480) and the job's {jobMin} minutes leave an hour to spare over {mostShapes} shapes at the limit and two uploads");
        check(dm.Contains("if ! node tools/ci/tour-check.mjs matrix \"$name\" \"$OUT\"; then INCOMPLETE=1;") && Regex.IsMatch(dm, @"if \[ ""\$INCOMPLETE"" = 1 \]; then echo ""layout=incomplete"" >> ""\$GITHUB_OUTPUT""; exit 1; fi")
            && !dm.Contains("grep -q '^DONE '") && !dm.Contains("did not reach DONE") && Job("checks").Contains("tools/ci/*.test.mjs"),
            "ci workflow: a matrix shape with a missing shot fails the job by name, and its layout checks run whether or not the tour finished");
        // The same rule for the phone, night, perf and video tours (2026-12-21): cut off = the job fails and names what is missing. Limits are
        // at least twice the slowest time measured on green builds (phone 161 s, night 756 s, perf 206 s, videos 191 s).
        string Step(string job, string name) => Regex.Match(Job(job) + "\n      - name: end", @"\n      - name: " + name + @"[\s\S]*?(?=\n      - name: )").Value;
        string sPhone = Step("layout-tours", "Phone tour"), sNight = Step("linux-preview", "Night lighting"), sPerf = Step("linux-preview", "Perf tour"), sVideo = Step("linux-preview", "Review videos");
        int Limit(string step) => int.Parse(Regex.Match(step, @"unity-run-watched\.sh (\d+) ").Groups[1].Value);
        check(sPhone.Contains("if ! node tools/ci/tour-check.mjs phone \"$name\" \"$OUT\"; then INCOMPLETE=1;") && sPhone.Contains("if [ \"$INCOMPLETE\" = 1 ]; then echo \"popups=incomplete\" >> \"$GITHUB_OUTPUT\"; exit 1; fi")
            && Regex.IsMatch(sNight, @"node tools/ci/tour-check\.mjs night 2000x923 ""\$OUT"" \|\| \{[^\n]*exit 1; \}") && Regex.IsMatch(sPerf, @"node tools/ci/tour-check\.mjs perf 960x540 ""\$OUT"" \|\| \{[^\n]*exit 1; \}")
            && sVideo.TrimEnd().EndsWith("node tools/ci/tour-check.mjs video \"$CLIP_HEROES\" \"$CAPTURE_SCENE\" unity-smoke/video"),
            "ci workflow: a phone, night, perf or video tour that was cut off fails its job and names what is missing (L460)");
        check(Limit(sPhone) >= 2 * 161 && Limit(sNight) >= 2 * 756 && Limit(sPerf) >= 2 * 206 && Limit(sVideo) >= 2 * 191
            && int.Parse(Regex.Match(sVideo, @"timeout-minutes: (\d+)").Groups[1].Value) * 60 > 2 * Limit(sVideo),
            $"ci workflow: tour limits leave a slow runner twice the time measured (phone {Limit(sPhone)} s, night {Limit(sNight)} s, perf {Limit(sPerf)} s, videos {Limit(sVideo)} s a run)");
        check(File.ReadAllText(Path.Combine(repo, "tools", "release", "rollback-core.mjs")).Contains("kind: \"tour-cut-off\""),
            "ci workflow: the auto-revert re-runs a main build whose only failure is a cut-off tour, and never reverts it (L460)");
        // The battle layout tour and the phone tour are their own job beside the smoke tour, and the battle layout still gates the publish.
        string lt = Job("layout-tours"), lpNow = Job("linux-preview");
        check(lt.Contains("-sbShotsLayout -sbMobileScale") && lt.Contains("unity-smoke-check.sh \"$LOUT\" layout") && !lpNow.Contains("-sbShotsLayout") && !lpNow.Contains("-sbShotsPhone")
            && Regex.IsMatch(lt, @"\n    needs: \[checks, secrets, android, linux-build\]\n") && Regex.IsMatch(lt, @"\n    runs-on: ubuntu-latest\n"),
            "ci workflow: the battle layout and phone tours run in their own job that starts with linux-preview, after linux-build");
        check(Regex.IsMatch(pa, @"\n    needs: \[[^\]\n]*layout-tours") && Regex.IsMatch(pa, @"\n    if: [^\n]*needs\.layout-tours\.outputs\.battle == 'passed'")
            && Regex.IsMatch(win, @"\n    needs: \[[^\]\n]*layout-tours") && Regex.IsMatch(win, @"Publish to the unity-latest release[\s\S]*needs\.layout-tours\.outputs\.battle == 'passed'"),
            "ci workflow: nothing is published unless the battle layout tour of the same run passed");
        check(lt.Contains("grep -rH '^SBOVER ' \"$PWD/unity-smoke\" --include=shots.log") && lt.Contains("battle: ${{ steps.budget.outputs.ok == 'yes' && steps.phone.outputs.popups == 'ok' && steps.layout.outputs.battle || 'not passed' }}"),
            "ci workflow: a layout or phone shot over its performance budget (SBOVER) fails layout-tours and holds the publish");
        check(lt.Contains("grep -q '^SBPOPUP .*BROKEN' \"$OUT/shots.log\"") && lt.Contains("echo \"popups=broken\" >> \"$GITHUB_OUTPUT\"; exit 1") && !lpNow.Contains("SBPOPUP") && lt.Contains("\"${LOC[@]}\""),
            "ci workflow: a broken pop-up in the phone tour (SBPOPUP) fails layout-tours, where the phone tour now runs with the tour locale, and holds the publish");
        // The short proof tour: only a proof dispatch that did not ask for the whole tour; never a push, build-apk or candidate run.
        check(lpNow.Contains("PROOF_SHORT: ${{ github.event_name == 'workflow_dispatch' && inputs.task == 'proof' && !inputs.full_tour && !inputs.scenes && 'yes' || '' }}")
            && Regex.Matches(y, @"EXTRA\+=\(-sbShotsProof\)").Count == 1 && lpNow.Contains("if [ -n \"$PROOF_SHORT\" ]; then EXTRA+=(-sbShotsProof)") && Regex.IsMatch(y, @"\n      full_tour:\n"),
            "ci workflow: the short proof tour runs only in a proof dispatch without full_tour or scenes");
        string shotsSrc = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.cs")).Replace("\r\n", "\n");
        int pt = shotsSrc.IndexOf("IEnumerator ProofTour()", StringComparison.Ordinal), ptEnd = pt < 0 ? -1 : shotsSrc.IndexOf("\n        }\n", pt, StringComparison.Ordinal);
        string ptBody = pt < 0 || ptEnd < 0 ? "" : shotsSrc.Substring(pt, ptEnd - pt);
        check(ptBody.Contains("ShotLog(\"proof tour on\")") && ptBody.Contains("Shot(\"home\")") && ptBody.Contains("Shot(\"hero\")") && ptBody.Contains("LogBudget(\"battle-mid\")")
            && ptBody.Contains("LogBounds()") && ptBody.Contains("yield return ClipCheckTour();") && ptBody.Contains("ShotLog($\"DONE {_shotCount}\")")
            && shotsSrc.IndexOf("PinTier(TierArg(\"High\"), \"main tour\")", StringComparison.Ordinal) < shotsSrc.IndexOf("if (ProofArg())", StringComparison.Ordinal),
            "ci workflow: the proof tour pins the tier and shoots Home, a hero page, a battle with its budget line, the proof heroes' poses and their clip check");
        string gate = File.ReadAllText(Path.Combine(repo, "tools", "unity-smoke-check.sh"));
        check(gate.Contains("grep -q '^proof tour on' \"$SHOTS\"") && gate.Contains("[ \"$proof\" = 1 ] && wants=\"battle\"") && gate.Contains("^SBPROOF heroes=0:"),
            "ci workflow: the smoke gate asks a proof tour for its own lines only (no Titan), and still for the battle budget, poses and tear lines");
        // The smoke tour's time limit (L234): room for GitHub's slowest runners, the step's own timeout above the player's
        // limit, and a warning from 80% of the limit so growth shows before a tour is cut off.
        string smokeStep = Job("linux-preview"); int ss = smokeStep.IndexOf("name: Smoke tour", StringComparison.Ordinal);
        smokeStep = ss < 0 ? "" : smokeStep.Substring(ss, Math.Min(6000, smokeStep.Length - ss));
        var lim = Regex.Match(smokeStep, @"EXTRA=\(\); LIMIT=(\d+)\n[^\n]*LIMIT=(\d+);"); var stepMin = Regex.Match(smokeStep, @"timeout-minutes: (\d+)");
        int limMain = lim.Success ? int.Parse(lim.Groups[1].Value) : 0, limScenes = lim.Success ? int.Parse(lim.Groups[2].Value) : 0, stepLimit = stepMin.Success ? int.Parse(stepMin.Groups[1].Value) : 0;
        check(limMain >= 3300 && limScenes >= limMain + 600 && stepLimit * 60 >= limScenes + 600 && stepLimit <= 90
            && smokeStep.Contains("if [ \"$TOOK\" -gt $(( LIMIT * 8 / 10 )) ]; then echo \"::warning"),
            $"ci workflow: the smoke tour may take {limMain} s ({limScenes} s with scenes) inside a {stepLimit}-minute step, and warns from 80% of its limit (L234)");
        // The whole tour runs as two halves side by side (L235): linux-preview shoots the screens half, the motion-tour job
        // the motion half; a short proof tour needs no motion job; nothing is published unless both halves passed.
        // Since build-team the motion half runs as two motion-tour-part jobs (-sbMotionPart=1|2); motion-tour merges and gates.
        string mt = Job("motion-tour-part"), mtGate = Job("motion-tour"), lpHalf = Job("linux-preview");
        check(lpHalf.Contains("else EXTRA+=(-sbShotsHalf=screens);") && mt.Contains("EXTRA=(-sbShotsHalf=motion)") && Regex.Matches(y, @"EXTRA=\(-sbShotsHalf=motion\)").Count == 1
            && Regex.IsMatch(mt, @"\n    needs: \[checks, secrets, android, linux-build\]\n") && Regex.IsMatch(mt, @"\n    runs-on: ubuntu-latest\n")
            && Regex.IsMatch(mt, @"\n    if: [^\n]*inputs\.task == 'proof' && !inputs\.full_tour && !inputs\.scenes\)") && mt.Contains("bash tools/unity-smoke-check.sh \"$OUT\"")
            && mt.Contains("-sbClipHeroes=$CLIP_HEROES") && mt.Contains("LIMIT * 8 / 10") && mt.Contains("EXTRA+=(\"-sbMotionPart=$PART\")")
            && mtGate.Contains("needs: [motion-tour-part]") && mtGate.Contains("name: sigilbound-unity-motion\n") && mtGate.Contains("motion: ${{ steps.verdict.outputs.motion }}") && mtGate.Contains("echo \"motion=passed\""),
            "ci workflow: the motion half of the tour is its own job beside linux-preview's screens half, with the clip heroes, and is skipped for a short proof tour");
        check(Regex.IsMatch(pa, @"\n    needs: \[[^\]\n]*motion-tour") && Regex.IsMatch(pa, @"\n    if: [^\n]*needs\.motion-tour\.outputs\.motion == 'passed'")
            && Regex.IsMatch(win, @"\n    needs: \[[^\]\n]*motion-tour") && Regex.IsMatch(win, @"Publish to the unity-latest release[\s\S]*needs\.motion-tour\.outputs\.motion == 'passed'"),
            "ci workflow: nothing is published unless the motion half of the same run passed");
        var parts = Regex.Matches(dm, @"\n            shapes: ([^\n]+)").Select(m => m.Groups[1].Value.Split(' ')).ToList();
        var shapesAll = parts.SelectMany(x => x).ToList();
        check(parts.Count >= 2 && shapesAll.Count == Sigilbound.Core.DisplayShapes.Matrix.Length && shapesAll.Distinct().Count() == shapesAll.Count
            && Regex.IsMatch(mt, @"\n          - part: 1\n") && Regex.IsMatch(mt, @"\n          - part: 2\n") && mt.Contains("fail-fast: false") && dm.Contains("fail-fast: false"),
            $"ci workflow: the display matrix runs in {parts.Count} parts with every shape in exactly one, and the motion half in two parts; one part failing never cancels the others");
        // Upload stalls (run 49157996787): a short stall timeout for the run, a time limit and a second try on every upload, and
        // the Linux build hand-over tried three times under its own names, which every tour job accepts.
        int upl = Regex.Matches(y, @"uses: actions/upload-artifact@").Count, uplTimed = Regex.Matches(y, @"timeout-minutes: \d+\n        uses: actions/upload-artifact@").Count;
        check(y.Contains("\nenv:\n  ACTIONS_ARTIFACT_UPLOAD_TIMEOUT_MS: \"120000\"\n") && upl > 0 && uplTimed == upl
            && lb.Contains("name: sigilbound-linux-preview-retry\n") && lb.Contains("name: sigilbound-linux-preview-retry2\n") && lp.Contains("name: sigilbound-unity-smoke-retry\n")
            && Regex.Matches(y, @"pattern: sigilbound-linux-preview\*").Count == 4 && Job("publish-android").Contains("pattern: sigilbound-unity-android*")
            && Job("android").Contains("name: sigilbound-unity-android-retry\n") && Job("layout-tours").Contains("name: sigilbound-unity-layout-retry\n"),
            $"ci workflow: every upload ({upl}) has a time limit and the run a 2-minute stall timeout; stalled uploads get another try under a name the downloads also take");
        // L362: a listed Linux build that does not download (twice on 2026-12-14) gets two more tries and a clear error, in every tour job.
        check(Regex.Matches(y, "SBFETCH linux try=\\$t").Count == 4
            && Regex.Matches(y, "::error::Linux build listed but not downloadable after 3 tries").Count == 4,
            "ci workflow: every tour job checks that the Linux build arrived, tries the download three times 30 s apart and fails with a clear error (L362)");
        string shotsHalf = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.cs")).Replace("\r\n", "\n");
        int mo = shotsHalf.IndexOf("IEnumerator MotionTour()", StringComparison.Ordinal), moEnd = mo < 0 ? -1 : shotsHalf.IndexOf("\n        }\n", mo, StringComparison.Ordinal);
        string moBody = mo < 0 || moEnd < 0 ? "" : shotsHalf.Substring(mo, moEnd - mo);
        check(new[] { "BeatTour()", "PilotTour()", "MoveChecks()", "CapeTour()", "PuzzleTour()", "FormTour()", "ClipCheckTour()", "MapsTour()", "LodTour()", "FaceTour()", "LowTierPass()" }.All(p => moBody.Contains("yield return " + p))
            && shotsHalf.Contains("if (half != \"motion\") yield return ScreensTour();") && shotsHalf.Contains("if (half != \"screens\") yield return MotionTour();")
            && shotsHalf.Contains("ShotLog($\"SBHALF {half ?? \"whole\"}\")"),
            "ci workflow: the tour's two halves cover every pass between them, and without -sbShotsHalf the tour still runs both");
        string gateHalf = File.ReadAllText(Path.Combine(repo, "tools", "unity-smoke-check.sh"));
        check(gateHalf.Contains("[ \"$half\" = motion ] && wants=\"\"") && new[] { "SBBEAT-START:", "SBMOVE-TOTAL:", "capes tour on:", "clip check tour on:" }.All(gateHalf.Contains)
            && gateHalf.Contains("1:capes*|1:clip*|2:SBBEAT*|2:SBMOVE*") && moBody.Contains("ShotLog($\"SBMOTIONPART {part}\")") && moBody.Contains("if (part == 1) yield break;"),
            "ci workflow: the smoke gate asks the motion half for each of its passes (beat, moves, capes, clip check), so a pass that did not run fails");
        string rb = Path.Combine(repo, ".github", "workflows", "sigilbound-rollback.yml");
        string rby = File.Exists(rb) ? File.ReadAllText(rb).Replace("\r\n", "\n") : "";
        check(rby.Contains("workflows: [\"Sigilbound Unity\"]") && rby.Contains("schedule:") && rby.Contains("cancel-in-progress: false") && rby.Contains("tools/release/auto-revert.mjs"),
            "ci workflow: the auto-revert runs after every Unity run and on a schedule, one at a time");

        // The tour pins the game tier, and its budget line names the game tier (L076).
        string shots = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        int start = shots.IndexOf("IEnumerator RunShots(", StringComparison.Ordinal);
        check(start > 0 && shots.IndexOf("PinTier(TierArg(\"High\"), \"main tour\")", start, StringComparison.Ordinal) > start
            && shots.Contains("SBBUDGET {name} tier={(Quality.I != null ? Quality.I.TierName"),
            "ci workflow: the smoke tour pins the game tier and SBBUDGET logs the game tier, not Unity's level name (L076)");
        // Screenshot mode keeps NoSave on for the whole run; a tour that ends with NoSave = false runs every later tour with saving on (L121).
        check(!shots.Contains("NoSave = false"), "ci workflow: tours put NoSave back to the value they found, never switch it off (L121)");
        string smoke = File.ReadAllText(Path.Combine(repo, "tools", "unity-smoke-check.sh"));
        check(smoke.Contains("pinned \\(main tour"), "ci workflow: the smoke check fails a tour that did not pin its tier");
        string ui = File.ReadAllText(Path.Combine(repo, "unity", "Assets", "Sigilbound", "Client", "Ui.cs"));
        check(ui.Contains("static float RefH => DisplayShapes.RefH(MobileScale);") && ui.Contains("!held && !NoHover"),
            "ci workflow: the tour can force the phone UI scale and turns desktop hover off");
    }
}
