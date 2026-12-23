# Proofs: check offline first, then batch the real builds

Owner decisions 2026-12-05: proof-only builds, a Unity import cache, the laptop as a proof runner, and daily batched
proofs. About 19 agents need real-build proofs (L004), and a full build took a median of **86.6 minutes** (49 runs,
2026-12-01 to 12-05). This page says how a proof is asked for, built and read. Owner: the lead; the
Release Captain runs the batches.

## What a proof run is
`Actions > Sigilbound Unity > Run workflow`, **task `proof`** (or `gh workflow run sigilbound-unity.yml --ref <branch>
-f task=proof -f clip_heroes=a,b`):

| Job | build-apk | proof |
|---|---|---|
| checks (tests, compile checks, shader check) | yes | yes |
| android (APK) | yes | **skipped** |
| linux-build: the Linux player every tour runs on; the tour jobs start when it is ready | yes | yes |
| linux-preview: smoke tour | the whole tour | **the short proof tour** (below), or the whole tour with `full_tour` or `scenes` |
| display-matrix: every fixed screen at 13 display shapes (layout gate), beside the smoke tour | yes | yes |
| layout-tours: battle layout tour (gate) and phone tour (pop-up gate), beside the smoke tour | yes | yes |
| motion-tour: the motion half of the whole tour (beat, pilot, moves, capes, puzzle, forms, clip check, maps, LOD, faces, low tier), beside linux-preview's screens half | yes | only with `full_tour` or `scenes` |
| linux-preview: night lighting and perf tours | yes (dispatches) | **skipped** |
| windows, publish-android, release-check, unity-preview publish | yes / main only | **skipped** |

- **The short proof tour** (`ShotsMode.ProofTour`): Home, one hero page, one battle with its budget line, the proof's
  heroes on the Home line-up with their pose check, then the clip check of those heroes (hero page, every clip frame, tear
  lines). About 2 minutes instead of 27 to 33. It has no gallery, story stops, lairs, skies, Titan, or beat, pilot, cape,
  puzzle, form, maps, LOD, face and low-tier passes: set `full_tour` when your change touches those (UI screens, VFX,
  animation timing, the Titan), and remember a stage candidate always runs everything.
- The shots and logs are three artifacts of the run: `sigilbound-unity-smoke` (smoke tour, your clip heroes),
  `sigilbound-unity-matrix` (display shapes) and `sigilbound-unity-layout` (battle layout, phone). A whole tour
  (`full_tour`, `build-apk`, main) has a fourth, `sigilbound-unity-motion`: its clip check, tear lines, beat, cape and
  move checks are there, not in `sigilbound-unity-smoke` (L235). Since build-team (2026-12-13) the matrix runs as four
  `display-matrix-part` jobs and the motion half as two `motion-tour-part` jobs side by side; `display-matrix` and
  `motion-tour` merge their shots back into the same two artifacts. In `sigilbound-unity-motion` the clip check, capes,
  maps, LOD and faces are at the top as before, and the beat tour, pilot tour and move checks are in `beat-pilot-moves/`.
  An artifact whose name ends in `-retry` (or `-part-N`) means an upload stalled and was tried again (or a merge failed):
  the shots are the same. Nothing is published for players (the Linux build alone goes on the `unity-proof` prerelease,
  so cloud sessions can run it; owner 2026-12-23), nothing is
  tagged, and a proof on main never counts as a build for the auto-revert (`proof-run` job; `isBuildDispatch`).
- **Time:** about **33 minutes** instead of 87 (run 47510670206: 32.5; your hero shots are ready after about 12, the display
  matrix is the rest). Before the short tour and the parallel jobs a proof took 57.8 (run 47499433458); the jobs it skips
  have medians of android 13.4, windows 5.7, night 4.8 and perf 3.4 minutes (L220). One Unity licence activation instead of three, so fewer seat flakes (L153).
- `clip_heroes`: comma-separated hero ids. The first 6 are shot, all of them are tear-checked, and the first 6 get
  review videos (below).
- `capture_scene`: named review videos of scenes (below), e.g. `day;arena:stage=04-6,tier=Low,size=2000x923,gif=960`.
- `runner`: `auto` (default) uses the owner's laptop when it is online and idle, else GitHub's runners
  (`tools/runner/README.md`); `hosted` and `laptop` force one.
- Still a full build: everything that touches the APK or Windows (the APK size, Android-only code, store builds) needs
  `build-apk`. The stage candidate (release train step 3) is always a `build-apk` run.

## Review videos (owner decision 2026-12-18)
A review sheet is a short video from real builds, not a grid of frozen poses. linux-preview's **Review videos** step runs
on every dispatch (proof or build-apk, with or without `full_tour`) that sets `clip_heroes` or `capture_scene`, after the
smoke tour, and puts its files in the same `sigilbound-unity-smoke` artifact:

| File (in `sigilbound-unity-smoke`) | What |
|---|---|
| `video/<hero>_battle.mp4` / `.gif` | 5 s from the battle camera with its UI: the hero alone as the team (level 30, 5 stars) in the seeded stage 3-2 fight at New York noon (ClipLookPass's setup), from 0.3 s in, with a staged opening (`StageOpening`): the first foe acts first (a hit taken), then the hero's ult, then its basic strike when the 5 s allow (the foes are slowed to a third of the hero's speed). `SBVIDEO-COVER` says how many strikes, ultimates and hits it held and when each landed (`at=[hit@0.9s,ult@2.4s,...]`; `PARTIAL` = one is missing; expect hit>=1 ult>=1, the strike may fall past the window on a long ult). |
| `video/<hero>_turntable.mp4` / `.gif` | 5 s: the hero alone in its idle, the camera once round from the clip check's front, on the day look battle's arena (stage 3-2, New York noon, the battle light: `TurntableBackdrop`, logged as `backdrop=day-look`), so colours read as in a day battle. |
| `video/scene_<name>.mp4` / `.gif` | each `capture_scene` item |
| `video/heroes-shots.log`, `captures-shots.log`, `*-player.log`, `encode.log` | the runs' logs (SBVIDEO lines) and the encoder's sizes |

- **How it is recorded:** `-sbShotsVideo` (`ShotsMode.Video.cs`) at 1280x720 (a capture's `size=`), a fixed 30 fps of game
  time (`Time.captureFramerate`) with one screen capture per frame, so playback is true speed however slow software GL is
  (L042). Same seed and same moment in every build, so main and a branch are frame-matched.
- **How it is encoded:** `node tools/release/sheet-video.mjs encode` with the runner's ffmpeg (installed by the step if
  missing): MP4 H.264, yuv420p, faststart; GIF two-pass palette at 480 px (or the item's `gif=`) and 15 fps, made again at a
  lower fps or width when over 5 MB (the log says so). Raw frames are deleted, never uploaded.
- **Sound (battle clips and battle captures; L409):** nothing is recorded live (the runner has no sound card, and the
  mixer runs in wall time while the video steps fixed game time). Every effect the clip plays goes through `Sound.Play` or
  `Sound.PlayCue`, which report it to `Sound.CueLog` (set only while a video records; null in play) with the variant file,
  final volume, pitch and pan. It is written to `video-frames/<clip>/cues.txt`, timed from the clip's frame 0 (frame N =
  N/30 s; a cue that began during the lead has a negative time and starts part-way). The encoder mixes each cue's file
  from `unity/Assets/Resources/Audio/<file>.ogg` offline: one input per cue (at most 64, the rest logged as dropped) with
  `asetrate` for pitch, `volume`, a pan balance and `adelay`, then `amix normalize=0`, a limiter at -1 dBFS, padded and
  trimmed to the clip, muxed as AAC 128k. `encode.log` says how many cues each clip mixed. Hell's Puzzle's cue plays on a
  source of its own that its show seeks (and could Pause/UnPause) without passing `PlayCue`: `CueWatch` follows that source
  every frame on the game clock (`Core/VideoCaptures.cs` `CueFollow`) and writes a Pause as the row's stop time and an
  UnPause or a forward seek as a new row from its place in the file (cues.txt's optional 6th and 7th columns, `offset`
  and `until`; `SBVIDEO-CUESRC` lines in the shots log). At 1x with the close-up the show seeks nothing, so the cue is one
  row and its hum plays under the hold. Not in the mix: music, ambience beds and scene loops, the ultimate duck. The
  turntable is silent; GIFs are always silent. Each clip is encoded at its own length (frames / 30: 3 s for a staged
  skill, 5.5 s for the puzzle); `side` makes the sheet as long as the shorter clip (`--seconds` to choose).
- **Captures** (`capture_scene`, the `Captures` registry in `ShotsMode.Video.cs`): items split by `;`, each `id` or
  `id:key=value,...`. Now: `day` (stage 3-2), `forge` (Sigil Forge floor 1), `arena:stage=CC-S` (a campaign stop from 1 s
  in, `reveal=1` for the lair reveal), and (battle-scenes spec, all at the High tier, 1280x720, with sound):
  - `fx:skill=<name>`: the staged skill of `fx-skill-<name>-staged` (`ShotsMode.StagedSkills`: same hero, element, stage
    and spot on the team; turns held so only the cast plays), 3.0 s from 0.5 s before the cast through its ground peak
    (logged) and about 1.5 s more, with the cues the battle plays for that cast. Names in priority order: `eruption`,
    `thousand-winds`, `maelstrom` (12-6), `starless-rain` (15-3), `crack-the-sigil`, `rake` (12-3), `ascend` (05-6);
    also `stormrend`, `dawnbreak`, `crack-the-sigil-gale`, `fresh-from-the-oven`. Log: `SBVIDEO-FX ... cast= at= peak=`.
  - `titan:beat=crit` / `titan:beat=bolt`: the Titan practice fight staged as titan-1..6 (arrival intro, settled, turns
    held), 3.0 s centred on a team hero's staged crit (the "CRIT" number pop, the stagger, weapon x plate) or on the
    storm bolt (with the storm lair's thunder cue; the bolt has none of its own). The bolt forks left of centre but lands at
    the bottom edge (the Titan camera shows little floor), and it is drawn for 0.22 s, about 4 frames at 30 fps, so the 15 fps
    GIF may show it once: judge the bolt from the MP4. Log: `SBVIDEO-TITAN`.
  - `puzzle` (`holder=ysolde`, `stage=02-6` by default): Hell's Puzzle at 1x from the frame after the show starts
    through the whole 5.0 s cinematic plus 0.5 s; the waves before the boss run at 3x unrecorded. Log: `SBVIDEO-PUZZLE
    ... showAtFrame0= closeup=yes cueRows=`.
  Keys for all: `seconds`, `lead`, `seed`, `tier` (Low|Medium|High|Ultra), `gif`, `name` (the file is `scene_<name>`, so
  a main and a branch run pair up; else `scene_<id>_<skill|beat|stage>`), and `size=WxH` (the first item's size sets the
  screen for all items). The team is the clip heroes, else the starters. A new sheet item is one more registry entry.
  - `page` (`hero=ysabeau`, `visits=8`, `lift=old`): the hero page opened afresh `visits` times from Home, each with the full
    body and the 2x close-up shot. One `SBWING` line a visit gives every wing rib's angle range, its biggest step in a frame
    and how often the body pushed it; `DOWN` = a rib below `WingDown`. The clip is the first such visit, else the last.
    `lift=old` puts the menu lift back on one wing (L507), so one build shows the cause beside the fix (`page:lift=old,name=page-old;page`). The close-ups land beside the MP4s.
  Example: `capture_scene=puzzle;fx:skill=eruption;titan:beat=crit;titan:beat=bolt`.
- **The owner's sheet:** download `sigilbound-unity-smoke` from a main run (or a proof of main) and from the branch's proof, then
  ```
  node tools/release/sheet-video.mjs side --main main/video/vex_battle.mp4 --branch branch/video/vex_battle.mp4 \
    --sha-main 014f76f --sha-branch abc1234 --timecode
  ```
  One 5 s MP4 and one GIF: the two clips side by side labelled main and branch, the hero's card
  (`unity/Assets/Resources/Portraits/portrait_<hero>.jpg`, or `--card`) in the corner, a strip with both commits and the
  time code, and the branch's sound (`--audio main|both|none`; both = main left, branch right). `--help` lists the options. Compare only videos from this step on both runs (L351).
- **Time:** measured on proof run 50386323860 (leofric and ilsabet, with the staged fight, the day turntable and sound):
  capture 131 s and encode 24 s for two heroes, about 68 s a hero after an 18 s player start. The cap is 7 heroes
  (`VideoHeroMax`), about 8 minutes, under the 10-minute budget (L405, L406).

## The agent's steps
1. **Offline first, on the commit you will push.** For hero work:
   ```
   node tools/release/proof.mjs check HERO [HERO ...]
   ```
   It runs `unity/Tools~/models/tear_check.mjs` (the smoke tour's SBTEAR rules against `docs/sigilbound/art/tear_baseline.txt`)
   and renders each hero's worst frames with the flags coloured (`tear_view.mjs`). **Look at the renders** (L008, L122). A
   failed check means a real build would fail or show the same fault: fix it first. Use your area's own offline previews
   too (the `tools/*-preview.mjs` pages, the character-td renders, BattleLineTests for layout).
2. **Push** your branch (L030: only pushed work counts).
3. **Ask:**
   ```
   node tools/release/proof.mjs request --heroes vex,azura --note "Vex's new facets, Azura's gown in Hit_Kneel" --by <your session name>
   node tools/release/proof.mjs request --no-heroes "battle HUD spacing" --note "look at the matrix shots"
   ```
   It refuses when the branch head is not on origin or the offline check did not pass on that exact commit.
4. **Wait for the batch** (cadence below). `node tools/release/proof.mjs status --branch <your branch>` shows the run
   and its result. Read your heroes' shots in the run's `sigilbound-unity-smoke` artifact (the clip tour's shots and the
   `SBTEAR-HERO` lines in `shots.log`) and the gates. A batch that failed on someone else's change: look at your own heroes' shots anyway and
   tell the captain whether yours are clean; the captain re-runs the suspect on its own.
5. **Urgent only** (the owner is waiting on it, or a batch can't take it): dispatch one proof yourself on your branch,
   once, and wait (L005). Don't dispatch `build-apk` for a proof.

The queue lives in the main checkout's `.git/sigilbound-proofs/` (shared by every worktree on the laptop, never
committed). `list` shows it, `drop <id>` takes a request back.

## The Release Captain's steps (cadence agreed with the captain)
- **Four batches a day, Eastern:** 08:00, 10:45 (a proof takes about 33 minutes, so it ends well before the noon cut-off),
  15:00 and 19:00, plus one whenever 6 heroes are waiting. The noon train runs `proof.mjs status` first, so the 10:45
  batch counts for that day.
- **Candidates and main builds come first (L005).** `batch` refuses to dispatch while a stage candidate (`stage/*`
  build-apk) or a main build is queued or running on GitHub's runners. `--runner laptop` goes ahead: the laptop takes
  proofs, GitHub's runners keep candidates and main builds.
  ```
  node tools/release/proof.mjs batch --dry-run      # see what goes in
  node tools/release/proof.mjs batch                # repeat while requests wait: each batch is its own run, in parallel
  node tools/release/proof.mjs status               # marks finished batches done / failed, prints a report each
  node tools/release/proof.mjs cleanup              # deletes finished proof/batch-* branches older than 7 days
  ```
- A batch is `proof/batch-<UTC date>-<time>`: origin/main plus each request's exact commit merged in, oldest first, at
  most 6 heroes (all shot) and 4 branches. A conflict only in docs, `*.md` or `Changelog.cs` keeps main's side; any
  other conflict leaves that request waiting with a note to rebase on main.
- Send each finished batch's report to the agents in it (or the lead when an agent's session is gone).
- A batch proves the combination, not each branch alone. A branch still needs its own green `checks` on its own commit
  and the stage candidate build before it merges (release train). A proof batch is never a stage candidate.

## Why
- Most of the 87 minutes was never the APK: linux-preview took 64 (the smoke tour 28 and the display matrix 19 render in
  software GL). The proof task drops the 27 minutes of jobs a proof doesn't read; batching turns several agents' runs into
  one; the laptop adds a second machine for proofs. The display matrix and the battle layout and phone tours now run in their own jobs beside the
  smoke tour (L221, L223), and a proof's smoke tour is the short one. Next lever (not done): split the display matrix's
  13 shapes over two or three runners (it is 18 of a proof's 33 minutes).
- Offline checks catch most model faults in seconds (tear_check caught 11 of 11 known-bad models, L122). A real build is
  for what offline can't show: the real shader, lighting, springs, the ground clamp and the layout on real screens (L004).
