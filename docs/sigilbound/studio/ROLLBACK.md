# Rollback runbook

Owner decisions 2026-12-04 (`DECISIONS.md`): keep the last good APK one tap away, revert a broken main build
automatically, and let non-art stages merge by themselves after every gate. This page says what happens on its own,
what to do by hand, and when to stop. Owner: technical-director (CI); the Studio Director runs it.

## The pieces
| What | Where | Does |
|---|---|---|
| `build-NNN` tags | `release-check` job, `sigilbound-unity.yml` | tags the commit of every main run that published the APK **and** the Windows zip. The newest tag is the last good build. |
| `unity-previous` release | `publish-android` job | before a new APK replaces the one on `unity-latest`, that one is copied to `unity-previous` (`Sigilbound-Unity-previous.apk` + its versioned name). Both links are in the `unity-latest` notes. The in-app updater reads only `unity-latest`. |
| Auto-revert | `sigilbound-rollback.yml` -> `tools/release/auto-revert.mjs` (decisions: `rollback-core.mjs`) | after every Unity run, every 30 minutes and by hand: looks at the newest main build and acts (below). |
| Licence / Maven retry | `tools/ci/unity-build-why.sh` in android, linux-preview, windows | one in-job retry of the Unity build when it stopped before the build script (licence seat flake) or hit Maven's 429. |
| Stage labels | `sigilbound-pr-labels.yml` -> `tools/release/stage-labels.mjs` | `stage:art` / `stage:balance` / `stage:store` / `stage:auto-ok` on every PR (owner merge rule). |

Links (fixed): newest `https://github.com/eqtitan/SigilBound/releases/download/unity-latest/Sigilbound-Unity.apk`,
previous `https://github.com/eqtitan/SigilBound/releases/download/unity-previous/Sigilbound-Unity-previous.apk`.

## What the auto-revert does
Only the **newest** main build decides. For it:
1. **Running or queued**: wait.
2. **Green**: nothing; an open `auto-revert` issue is closed with "main is green again".
3. **Failed with a known flake** (Unity "assigned no seat" / "did not grant a Personal seat", Maven 429, a smoke tour
   that only hung, a tour its time limit or the watchdog cut off with no other error in that job: `Tour incomplete`, L460): re-run the failed jobs once and say so in the issue. The same flake twice: stop.
4. **Failed for real**: take every first-parent commit after the newest `build-NNN` tag that touches the build paths
   (`unity/`, `public/game/models/`, `public/game/version.js`, the Unity workflow). Make **one** commit on the failing
   commit that puts every file those commits changed back to the tagged build (files a kept docs commit also changed
   keep main's version). Push it to `auto-revert/run-<id>`, open a PR labelled `auto-revert`, run the `checks-only`
   task on it, comment on each undone PR, and open or update the `auto-revert` issue (it @-mentions the owner, or the
   repo variable `ROLLBACK_NOTIFY`).
5. **Auto-revert PR open**: the newest finished main build passed -> close the PR and the issue, nothing is undone (L463);
   it conflicts with main -> label it `auto-revert-stuck`, stop. Otherwise: no checks run yet -> dispatch `checks-only`; running -> wait; green -> merge it
   (`--match-head-commit`) and dispatch the main build (task `build-apk`); red -> label it `auto-revert-stuck`, stop.

Guards: never revert a revert (a failing revert merge, or a revert among the commits, stops); never past the newest
`build-NNN` (no tag and no `unity-latest` notes to read: stop); one at a time (an open auto-revert PR blocks anything
new; the workflow's runs queue); at most 10 commits; a run where only `release-check` failed is not reverted; each
failure is acted on once (marker comments in the issue).

**Back-to-back merges.** Merging a stage within minutes leaves the first PR's build running while the stage's last commit
waits (the middle runs show "cancelled"). If that first build fails, nothing happens while the newer build is queued or
running: it holds everything the first one had and decides. If the first build passes it publishes and is tagged; the
stage's last build is then judged against that tag.

**Why the workflow dispatches builds itself.** Pushes, PRs and merges made with the workflow's own token start no workflow
runs (GitHub rule), so the auto-revert PR would get no checks and its merge no main build. Dispatches are the exception,
so it dispatches `checks-only` on the PR and `build-apk` on main. The 30-minute schedule moves a stalled revert along
if a `workflow_run` event never arrives (L155).

## Going back on a phone (testers, owner)
The normal way back is the auto-revert: its main build has a higher build number, so the game offers it as an update.
`unity-previous` is for "this build is broken on my phone and I can't wait":
1. In the game: Settings > Save code > Copy (keep it somewhere).
2. Uninstall Sigilbound (Android will not install an older build over a newer one).
3. Install `Sigilbound-Unity-previous.apk` from the previous link above.
4. Settings > Save code: paste. Skip the update offer until the fix is out.

## By hand
- **See what it would do** (writes nothing): Actions > Sigilbound auto-revert > Run workflow (dry_run on), or locally
  `node tools/release/auto-revert.mjs --dry-run`. Replay a past failure: `--as-of-run <run id> --good <sha>`.
- **Stop it for a while**: Actions > Sigilbound auto-revert > ... > Disable workflow (the owner or lead). Open
  auto-revert PRs stay until closed.
- **Revert by hand** (it stopped, or the owner wants a different cut): on a branch from main,
  `git checkout <build-NNN tag> -- <files>` for the bad PR's files (or `git revert -m 1 <merge sha>`), open a PR, normal
  gates. Never push to main or force-push.
- **Make a build the "good" one** (rare, owner OK): `git tag build-<n> <sha> && git push origin build-<n>`.

## When the auto-revert stops
The issue says why. Usual cases and what to do:
- *the failing commit is a revert*: the revert did not fix main, so the cause is older or outside the code (runner, Unity
  servers). Read the failed job log; compare with the tagged build's run (L045: reproduce with the exact binary first).
- *same flake twice*: Unity licence or Maven trouble. Check the Unity account's seats (id.unity.com), wait, re-run.
- *no commit touches the build* / *only release-check failed*: infrastructure; re-run the run.
- *too many commits*, *not an ancestor*, or the revert PR's checks failed (`auto-revert-stuck`): the lead picks the
  PRs to undo by hand (above) with the owner's OK.

## Re-landing reverted work
The undone PR's branch still has the work. Fix it there (the failed run's logs and smoke artifact say what broke), open a
new PR, and put it in the next stage. Never re-open the auto-revert PR or revert the revert by hand: a fresh PR runs
every gate again.

## Proof (2026-12-04, before merge)
`node --test tools/release/*.test.mjs` (14 decision cases incl. back-to-back, revert-of-revert, flakes; 3 label cases) and
read-only dry runs against real history (`side-session-notes/.../rollback-dryruns/`): build 587 failing while 590
ran -> "newer main build 590 decides"; build 577 (7 merges after build 570) -> one revert commit whose build paths are
byte-identical to 570; build 591 -> reverts 3 of 4 merges (the fourth touched no build path); now -> "wait: build 715
is in progress".
