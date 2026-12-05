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
        check(Job("layout-tours").Contains("-sbShotsPhone -sbMobileScale"), "ci workflow: every build has a phone pass at the phone UI scale (L083)");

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
        check(Regex.IsMatch(y, @"\n  pull_request:\n(    #[^\n]*\n)*    paths: \[[^\]\n]*""tools/\*\*""[^\]\n]*""docs/sigilbound/brain/\*\*""[^\]\n]*""\.gitattributes""\]"),
            "ci workflow: a PR that touches only tools/, the brain or the merge rules still gets a checks run");
        // The display matrix runs as its own job beside the smoke tour (L164), and still holds the publish.
        string dm = Job("display-matrix");
        check(dm.Contains("-sbShotsMatrix=\"$name\"") && !lp.Contains("-sbShotsMatrix") && Regex.IsMatch(dm, @"\n    needs: \[checks, secrets, android\]\n") && !Regex.IsMatch(dm, @"\n    needs: [^\n]*linux-preview"),
            "ci workflow: the display matrix is its own job that starts with linux-preview, not after it");
        check(lp.IndexOf("name: sigilbound-linux-preview", StringComparison.Ordinal) is int handOver && handOver > 0 && handOver < lp.IndexOf("name: Smoke tour", StringComparison.Ordinal)
            && dm.Contains("name: sigilbound-linux-preview") && dm.Contains("select(.name == \"linux-preview\") | .status") && dm.Contains("actions: read"),
            "ci workflow: linux-preview hands its build over before the smoke tour; display-matrix waits for it and stops if linux-preview ended without one");
        check(Regex.IsMatch(pa, @"\n    needs: \[[^\]\n]*display-matrix") && Regex.IsMatch(pa, @"\n    if: [^\n]*needs\.display-matrix\.outputs\.layout == 'passed'")
            && Regex.IsMatch(win, @"\n    needs: \[[^\]\n]*display-matrix") && win.Contains("needs.display-matrix.outputs.layout == 'passed'") && !y.Contains("linux-preview.outputs.layout"),
            "ci workflow: publish-android and the Windows publish wait for the display matrix's layout gate");
        check(dm.Contains("'^SBLAYOUT .* inProgress=True .*BROKEN'") && dm.Contains("'^SBOVER '") && dm.Contains("name: sigilbound-unity-matrix") && !dm.Contains("game-ci/unity-builder"),
            "ci workflow: the display matrix fails on a broken battle layout or a shot over budget, uploads its own artifact and uses no Unity licence");
        // A ' inside ${VAR:-default} opens a quote in bash: proof-run's first version failed on "What's" (run 47499433458).
        check(!Regex.IsMatch(y, @"\$\{[A-Za-z_]+:-[^}\n]*'[^}\n]*\}"), "ci workflow: no apostrophe inside a ${VAR:-default} in a run block (bash reads it as a quote)");
        check(Job("proof-run").Contains("inputs.task == 'proof'") && !Job("proof-run").Contains("needs:"),
            "ci workflow: a proof run is marked by the proof-run job from its start (the auto-revert skips it)");
        string core = File.ReadAllText(Path.Combine(repo, "tools", "release", "rollback-core.mjs"));
        string ar = File.ReadAllText(Path.Combine(repo, "tools", "release", "auto-revert.mjs"));
        check(core.Contains("export const isBuildDispatch") && core.Contains("ran(\"proof-run\")") && ar.Contains("isBuildDispatch("),
            "ci workflow: the auto-revert never counts a proof dispatch on main as a build");
        // The battle layout tour and the phone tour are their own job beside the smoke tour, and the battle layout still gates the publish.
        string lt = Job("layout-tours");
        check(lt.Contains("-sbShotsLayout -sbMobileScale") && lt.Contains("unity-smoke-check.sh \"$LOUT\" layout") && !lp.Contains("-sbShotsLayout") && !lp.Contains("-sbShotsPhone")
            && Regex.IsMatch(lt, @"\n    needs: \[checks, secrets, android\]\n") && lt.Contains("select(.name == \"linux-preview\") | .status") && Regex.IsMatch(lt, @"\n    runs-on: ubuntu-latest\n"),
            "ci workflow: the battle layout and phone tours run in their own job that starts with linux-preview and waits for its build");
        check(Regex.IsMatch(pa, @"\n    needs: \[[^\]\n]*layout-tours") && Regex.IsMatch(pa, @"\n    if: [^\n]*needs\.layout-tours\.outputs\.battle == 'passed'")
            && Regex.IsMatch(win, @"\n    needs: \[[^\]\n]*layout-tours") && Regex.IsMatch(win, @"Publish to the unity-latest release[\s\S]*needs\.layout-tours\.outputs\.battle == 'passed'"),
            "ci workflow: nothing is published unless the battle layout tour of the same run passed");
        check(lt.Contains("grep -rH '^SBOVER ' \"$PWD/unity-smoke\" --include=shots.log") && lt.Contains("battle: ${{ steps.budget.outputs.ok == 'yes' && steps.phone.outputs.popups == 'ok' && steps.layout.outputs.battle || 'not passed' }}"),
            "ci workflow: a layout or phone shot over its performance budget (SBOVER) fails layout-tours and holds the publish");
        check(lt.Contains("grep -q '^SBPOPUP .*BROKEN' \"$OUT/shots.log\"") && lt.Contains("echo \"popups=broken\" >> \"$GITHUB_OUTPUT\"; exit 1") && !lp.Contains("SBPOPUP"),
            "ci workflow: a broken pop-up in the phone tour (SBPOPUP) fails layout-tours, where the phone tour now runs, and holds the publish");
        // The short proof tour: only a proof dispatch that did not ask for the whole tour; never a push, build-apk or candidate run.
        check(lp.Contains("PROOF_SHORT: ${{ github.event_name == 'workflow_dispatch' && inputs.task == 'proof' && !inputs.full_tour && !inputs.scenes && 'yes' || '' }}")
            && Regex.Matches(y, @"EXTRA\+=\(-sbShotsProof\)").Count == 1 && lp.Contains("if [ -n \"$PROOF_SHORT\" ]; then EXTRA+=(-sbShotsProof)") && Regex.IsMatch(y, @"\n      full_tour:\n"),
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
