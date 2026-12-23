# The laptop as a proof runner

Owner decision 2026-12-05. The owner's Windows laptop runs the **linux-build** and **linux-preview** jobs of **proof** dispatches
(`task=proof`, docs/sigilbound/studio/PROOFS.md). Everything else stays on GitHub's runners: checks, every push, PR and
`build-apk` run, android, windows, publish-android, release-check and the auto-revert.

## How it works
- The runner lives in its own WSL 2 distro, `SigilboundRunner` (Ubuntu 24.04), as the user `ghrunner`. Windows drives
  are not mounted and Windows programs can't be started from it, so a job can't see or change the laptop's files.
- Its labels are `self-hosted, Linux, X64, sigilbound-proof`. Only the `pick-runner` job hands those labels to
  linux-build and linux-preview, and only when a run is a proof dispatch (`tools/runner/pick-runner.sh`).
- The build runs exactly as on GitHub's runners: game-ci's `unityci/editor:ubuntu-6000.0.58f1` image in Docker inside
  the distro, the same smoke tour under xvfb + Mesa software GL. The Unity editor installed on Windows (and its editor
  fake-null problem) is not used.
- Unity licence: the same repository secrets (`UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_LICENSE`) that GitHub's runners use.
  GitHub hands them to the job; game-ci activates in the container and returns the seat when the job ends. Nothing is
  stored on the laptop or in the repo.
- Unity Library: the laptop keeps its own Library between runs in `~/sigilbound-library/linux` inside the distro
  (`tools/ci/unity-library-cache.sh laptop-in/laptop-out`), so it doesn't download 1 GB from GitHub's cache each time.
  If Unity crashed, the Library is dropped and the next run imports from scratch.
- Fallback: with the `RUNNER_STATUS_TOKEN` secret, `runner: auto` (the default) uses the laptop only when the runner is
  online and idle, and GitHub's runners otherwise (off, asleep, on battery, busy). Without the secret, `auto` always
  uses GitHub's runners; `runner: laptop` forces the laptop, and the job waits until it's online.

## What the owner does (once, about 20 minutes)
1. **Protect the public repo.** GitHub > eqtitan/SigilBound > Settings > Actions > General > "Approval for running
   fork pull request workflows from contributors" > choose **"Require approval for all external contributors"** > Save.
   This repo is public. A stranger's pull request could otherwise edit the workflow to run on the laptop.
2. **Get a registration token.** Settings > Actions > Runners > **New self-hosted runner** > choose **Linux**. In the
   "Configure" box, copy the long value after `--token` (it is valid for one hour). Don't run GitHub's commands.
3. **Run the setup** in your own PowerShell window (not a Claude session), from the SigilBound folder:
   ```powershell
   pwsh -File tools\runner\setup-laptop-runner.ps1
   ```
   Paste the token when it asks. If it says WSL is missing, run `wsl --install --no-distribution` in an administrator
   PowerShell, restart, and run the setup again. If creating the distro fails, run `wsl --update` (administrator) first.
   It takes about 10 minutes (Ubuntu, Docker and the runner) and needs about 30 GB of disk later (the Unity image and
   the Library).
4. **Check it.** In a minute, Settings > Actions > Runners shows **laptop-proof** as **Idle**.
5. **Let proofs find it automatically (recommended).** github.com > your picture > Settings > Developer settings >
   Personal access tokens > **Fine-grained tokens** > Generate new token: name "Sigilbound runner status", expiry
   1 year, Resource owner eqtitan, **Only select repositories: SigilBound**, Repository permissions: **Administration:
   Read-only** (nothing else). Copy it. Then eqtitan/SigilBound > Settings > Secrets and variables > Actions > New
   repository secret: name `RUNNER_STATUS_TOKEN`, paste, Add secret. It can only read the runner list.

## Every day
- Nothing to do. The runner starts when you log on, on mains power only, hidden.
- `pwsh -File tools\runner\setup-laptop-runner.ps1 -Status` shows whether it's running; `-Stop` stops it until the next
  logon; `-Uninstall` removes the start-up task (then remove `laptop-proof` on GitHub's Runners page; `-RemoveDistro`
  also deletes the distro).
- A proof on the laptop uses its CPU for about an hour (the smoke tour renders in software). Close the lid or unplug to
  hand proofs back to GitHub's runners. A job that is running when the laptop sleeps fails, and the agent dispatches again.

## Limits
- One proof at a time on the laptop. A second proof goes to GitHub's runners (with the token), so the laptop adds
  capacity; it doesn't make a single run much faster.
- Both runners use the same Unity account. A proof on the laptop still takes one licence activation, like on GitHub.
- The smoke tour's time limits were set on GitHub's 4-core runners. A slower or busy laptop may hit them; then use
  `runner: hosted`.
