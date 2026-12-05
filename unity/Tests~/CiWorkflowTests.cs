// The Unity workflow's release rules (review 2026-11-30, PLAN steps 128-130; L024, L076, L079, L080), read from the
// workflow and tour sources so a later edit can't quietly bring back:
// - per-job concurrency groups that cancel a main run job by job (build 275: no APK, its Windows zip still published),
// - a Windows publish that doesn't wait for the same run's APK (unity-latest mixed builds 271 and 275),
// - a main run that ends green with no APK,
// - a Library cache keyed by every asset (12.6 GB of a 10 GB limit),
// - a proof run (task=proof) that builds an APK, publishes, or looks like a build to the auto-revert (2026-12-05),
// - a smoke tour whose game tier floats with Auto while its budget line names Unity's quality level.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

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
        var build = new[] { "android", "linux-preview", "windows" };
        check(build.All(j => Job(j).Length > 0 && !Job(j).Contains("concurrency:")),
            "ci workflow: android, linux-preview and windows have no job-level concurrency group (no job-by-job cancelling)");
        string win = Job("windows");
        check(Regex.IsMatch(win, @"Publish to the unity-latest release[\s\S]*needs\.publish-android\.result == 'success'"),
            "ci workflow: the Windows zip is published only when the same run's APK was (unity-latest never mixes builds)");
        string rc = Job("release-check");
        check(rc.Contains("always()") && rc.Contains("refs/heads/main") && rc.Contains("needs.publish-android.result") && rc.Contains("exit 1"),
            "ci workflow: release-check fails a main run that published no APK (L024)");
        string pa = Job("publish-android");
        int up = pa.IndexOf("retry gh release upload unity-latest Sigilbound-Unity.apk", StringComparison.Ordinal), del = pa.IndexOf("delete-asset unity-latest", StringComparison.Ordinal);
        check(up > 0 && del > up, "ci workflow: publish-android uploads the new APK before removing the old versioned copy");
        check(!y.Contains("hashFiles('unity/Assets/**')") && build.All(j => Job(j).Contains("actions/cache/save@") && Job(j).Contains("refs/heads/main")),
            "ci workflow: the Unity Library cache is not keyed by every asset and is saved from main only");
        check(Job("checks").Contains("timeout-minutes:") && Job("secrets").Contains("timeout-minutes:") && Job("checks").Contains("dotnet run -c Release --project unity/Tests~"),
            "ci workflow: checks and secrets have timeouts; the tests run in Release (L001, L041)");
        check(Job("checks").Contains("name: sigilbound-prepared-models") && build.All(j => Job(j).Contains("name: sigilbound-prepared-models") && !Job(j).Contains("node prepare-models.mjs")),
            "ci workflow: models are prepared once (checks) and every build ships those exact bytes");
        check(Job("android").Contains("WARN=180000000") && Job("android").Contains("LIMIT=190000000"), "ci workflow: the APK step errors over 190 MB and warns over 180 MB (L080)");
        check(Job("linux-preview").Contains("-sbShotsPhone -sbMobileScale"), "ci workflow: the smoke tour has a phone pass at the phone UI scale (L083)");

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
        string claude = Path.Combine(repo, "CLAUDE.md");
        check(!File.Exists(claude) || File.ReadAllText(claude).Contains("balance-paths.txt"), "ci workflow: CLAUDE.md's sim rule points at the CI sims job");

        // Rollback (owner decisions 2026-12-04, docs/sigilbound/studio/ROLLBACK.md; L153, L154).
        int prev = pa.IndexOf("gh release download unity-latest", StringComparison.Ordinal);
        check(prev > 0 && prev < up && pa.Contains("Sigilbound-Unity-previous.apk") && pa.Contains("unity-previous/Sigilbound-Unity-previous.apk"),
            "ci workflow: publish-android keeps the APK testers had as unity-previous before replacing it, and the notes link both");
        check(rc.Contains("refs/tags/$TAG") && rc.Contains("TAG: build-${{ github.run_number }}"),
            "ci workflow: release-check tags a fully published run build-NNN (the auto-revert's lower bound)");
        check(build.All(j => Regex.Matches(Job(j), "run: bash tools/ci/unity-build-why.sh").Count == 1 && Regex.Matches(Job(j), "game-ci/unity-builder@").Count == 2),
            "ci workflow: android, linux-preview and windows retry their Unity build once on the licence seat flake or a Maven 429 (L153)");
        check(Job("checks").Contains("inputs.task == 'checks-only'") && !Job("secrets").Contains("checks-only") && Job("checks").Contains("node --test tools/release/"),
            "ci workflow: the checks-only task runs the checks with no Unity build; checks runs the release logic tests");
        // Proof-only task (owner decision 2026-12-05): checks + linux-preview, nothing else, nothing published.
        check(Regex.IsMatch(y, @"options: \[[^\]]*""proof""") && Job("checks").Contains("inputs.task == 'proof'") && Job("secrets").Contains("inputs.task == 'proof'"),
            "ci workflow: the proof task runs checks and the secrets check");
        check(Regex.IsMatch(Job("android"), @"\n    if: [^\n]*inputs\.task != 'proof'") && Regex.IsMatch(win, @"\n    if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(pa, @"\n    if: [^\n]*inputs\.task != 'proof'") && Regex.IsMatch(rc, @"\n    if: [^\n]*\(github\.event_name == 'push' \|\| inputs\.task == 'build-apk'\)")
            && !Job("android-store").Contains("'proof'"),
            "ci workflow: a proof skips android, windows, publish-android and release-check");
        string lp = Job("linux-preview");
        check(Regex.IsMatch(lp, @"Publish to the unity-preview release[\s\S]{0,300}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"Night lighting comparison[\s\S]{0,600}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"Perf tour[\s\S]{0,800}if: [^\n]*inputs\.task != 'proof'")
            && Regex.IsMatch(lp, @"name: Smoke tour[\s\S]*CLIP_HEROES: [^\n]*inputs\.clip_heroes") && Regex.IsMatch(y, @"\n      clip_heroes:\n"),
            "ci workflow: a proof publishes nothing, skips the night and perf tours, and keeps clip_heroes");
        // A ' inside ${VAR:-default} opens a quote in bash: proof-run's first version failed on "What's" (run 47499433458).
        check(!Regex.IsMatch(y, @"\$\{[A-Za-z_]+:-[^}\n]*'[^}\n]*\}"), "ci workflow: no apostrophe inside a ${VAR:-default} in a run block (bash reads it as a quote)");
        check(Job("proof-run").Contains("inputs.task == 'proof'") && !Job("proof-run").Contains("needs:"),
            "ci workflow: a proof run is marked by the proof-run job from its start (the auto-revert skips it)");
        string rollbackCore = File.ReadAllText(Path.Combine(repo, "tools", "release", "rollback-core.mjs"));
        string ar = File.ReadAllText(Path.Combine(repo, "tools", "release", "auto-revert.mjs"));
        check(rollbackCore.Contains("export const isBuildDispatch") && rollbackCore.Contains("ran(\"proof-run\")") && ar.Contains("isBuildDispatch("),
            "ci workflow: the auto-revert never counts a proof dispatch on main as a build");
        // The short proof tour: only a proof dispatch that did not ask for the whole tour; never a push, build-apk or candidate run.
        string lpShort = Job("linux-preview");
        check(lpShort.Contains("PROOF_SHORT: ${{ github.event_name == 'workflow_dispatch' && inputs.task == 'proof' && !inputs.full_tour && !inputs.scenes && 'yes' || '' }}")
            && Regex.Matches(y, @"EXTRA\+=\(-sbShotsProof\)").Count == 1 && lpShort.Contains("if [ -n \"$PROOF_SHORT\" ]; then EXTRA+=(-sbShotsProof)") && Regex.IsMatch(y, @"\n      full_tour:\n"),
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
