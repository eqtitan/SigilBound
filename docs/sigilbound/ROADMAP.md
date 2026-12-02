# Sigilbound roadmap

Owned by the **Studio Director** (`.claude/agents/studio-director.md`; the pmo role retired 2026-12-02). Status of the project, what's next,
what's blocked, and decisions made. Update it whenever work lands or plans change.

_Last updated: 2026-11-30 (main `3e4a408`, plus branch `claude/vigilant-panini-d6809e`: the whole-game review `d3cbcbf` and Phase 1 work in progress)._

**How we know (sources for this page):** `git log` on main `3e4a408`, `gh run view 46492975130` (build 278: every job
green), `gh release view unity-latest` (build 278 assets), the whole-game review
`docs/sigilbound/reviews/2026-11-30-whole-game-review.md` and its specialist files (`reviews/2026-11-30-whole-game/`),
`PLAN.md` steps 94-149, `unity/Assets/Resources/Changelog.txt`, `store/READINESS.md` and `qa/PHONE_CHECK.md`.
"Not verified" means nobody has looked at it in a real build yet.

## Where things stand

> **Real-device check (2026-11-22):** the web/Capacitor app v0.15.0 ran very smoothly on the owner's Galaxy S26+.
> **The Unity build has never been measured on a real phone.** The phone check (step 117) exists; nobody has run it yet.

> **Builds right now:** testers have **build 278** (main `3e4a408`, run 46492975130), for both the APK and Windows.
> The APK is **183.2 MB** (183,248,085 bytes). Every job in that run finished green: checks, android, linux-preview
> smoke tour, publish-android and windows. It is the first Android build with Lazlo and Aveline (PR #16) and the lighter
> textures and models (PR #17). The in-house tester has **not** run on it yet (step 125). The whole-game review found
> that **Aveline comes apart** in this build (R01, step 131), although What's New says she is fixed.

> **Whole-game review (2026-11-30):** 46 findings on main `3e4a408`, with a phased plan as PLAN steps 125-149.
> The owner approved Phase 1 (steps 125-130: release trust and evidence) and step 131 (Aveline).

| Area | Status | Notes and how we know |
|---|---|---|
| Unity Android app (tester APK, `unity-latest`) | 🟡 Build 278 live; in-house gate not run | 183.2 MB, 6.8 MB under the 190 MB gate (release asset size). The offline size check under-counts by about 7 MB (R02, step 127). APK and Windows are from the same run this time; a main run can still publish no APK (R03, step 128). |
| Gameplay (Unity) | ✅ Feature-complete for a first test | 159 heroes, campaign Acts I-II with Hard, Titan, Trials, arena, gear, Auto Climb, Hell's Puzzle (tester gift). Tests: "All checks passed." on `3e4a408` (review baseline). |
| Balance | 🟡 Healthy, one exploit | Review probes: role spread 6.8 points, all 158 balanced heroes in 40-60%, Act II Light/Shadow mid team 86.3%. 15-6 eased to mid 52% / strong 77% at 200 runs (step 150). The Titan ignores every control effect; Hell's Puzzle opens twice on it (step 150). |
| Hero models | 🟡 Usable; visible defects | Aveline torn (R01, step 131); Corran's staff in pieces (R09, step 132); the 39 image-to-3D heroes are flat-shaded, which is why Odo looks blocky (R10, step 133). Shipped since 11-28: faces pass, headgear fix, capes that move, Maelis and Obrecht, Lazlo, Augustin. |
| Character system rebuild | ✅ Library and physics standard merged | Skeleton library (PR #3) and colliders on every hero (PR #5). Vessa still has no body colliders (R41, step 135). |
| Campaign scenes and sky | ✅ Merged; 🟡 owner look pending | Real sun and moon (PR #13). Noon reads as sunset and night stages are near-black (R27, step 140). |
| UI/UX | 🟡 Merged; text problems in the real build | Battle layout B (PR #12). Numbers still cover name plates (R06, step 137); text is clipped on about 8 screens (R15, step 138). |
| Build and release pipeline | 🟡 Works, fragile | Build 278 green. Actions cache over its 10 GB limit (R13), job-by-job cancellation on main (R03); steps 128-129. Smoke frames are shot at Low on a desktop UI scale (R05, step 130). |
| Google Play release | ⛔ Waiting on the owner | Code ready (store AAB task, updater left out). Needs the developer account, upload key, privacy contact (see "Waiting on the owner"). Package `com.sigilbound.game`, store build only (step 123). |
| iOS | ⏸ Parked | Needs an Apple Developer account ($99/year). |
| Friends & chat | ⛔ Built, not live | D1 database missing. Hidden in the store build for v1 (owner decision 2026-11-28); tester builds keep it. |
| Web game (`public/game/`) | ⏸ Maintenance only | v0.22.0 (shared version.js). New work goes into Unity. The Unity tester line is v0.22.0 from 2026-12-01 (owner decision D1); 1.0-beta is kept for the Play Store closed test. |
| Hero card art | ✅ Done | 150 painted portraits (step 92); 3D busts as fallback. |

### Shipped since the last update (merged to main, 2026-11-28 to 2026-11-30)

Earlier work is in PLAN steps 1-124. Every row below is in build 278. "Review" means the whole-game review looked at
the smoke frames of run 46481287559 (same content as main).

| What | PR / commit | Seen in a real build? |
|---|---|---|
| Faces pass and headgear fix | PR #2 `947f862` (step 121) | Build 278; owner approval per hero pending |
| Battle freeze fix (attack model swap) | PR #1 `5e6d070` | Build 278 |
| UI regressions from run 207; Play Store configuration | step 122 `706fac2`, step 123 `c500092` | Build 278; first AAB never built |
| Old Capacitor test app retired | `526357f` | n/a (publish step disabled) |
| Skeleton library | PR #3 `fe790d6` | Build 278 |
| Titan damage check pinned to a clock | PR #4 `a3adb7d` | Tests only |
| Physics standard: body colliders for every hero, capes that move | PR #5 `f5c2b0e` | Build 278 |
| Smoke-tour hang watchdog | PR #6 `1feea5b` | CI (no hang caught since, L045) |
| Laptop review (editor) | PR #7 `6992858` | Docs only |
| Editor fake-null fix | PR #8 `0cd4b5f` | Editor Play mode; FakeNullTests |
| LOD1 figures no longer lie flat | PR #9 `6f980f6` | Build 278 (smoke ran at Low, 396 LOD1 loads in Player.log) |
| Gloam Barrowgate | PR #10 `b8412df` | Review: the tabard reads "Sam Kirch" (R40, step 140) |
| Hell's Puzzle (tester gift relic) | PR #11 `cf97141` | Build 278 |
| Battle layout B | PR #12 `d5b7f89` | Review: fewer plate collisions, but numbers still cover plates (R06) |
| Real sun and moon | PR #13 `b9a6928` | Review: noon reads as sunset (R27) |
| Augustin from parts | PR #14 `7a0e9f6` | Build 278; his cape whips flat (R22) |
| Maelis and Obrecht re-fit, ground clamp | PR #15 `c8fa135` | Build 278 |
| Lazlo and Aveline re-rig | PR #16 `496c9c5` | Review: Aveline torn (R01) |
| GPU-compressed hero textures, LOD1 meshes | PR #17 `3e4a408` (step 124) | Build 278, APK 183.2 MB |

### In progress

| What | Who | State (how we know) |
|---|---|---|
| Review Phase 1, steps 125-130 (gate build 278, What's New repair, APK gate, main always publishes, CI hygiene, honest smoke evidence) | Lead with pmo and inhouse-tester | Branch `claude/vigilant-panini-d6809e`, not pushed or merged. Docs, Changelog, size-check and workflow edits under way. |
| Step 131: Aveline (fix forward, or revert as the owner's fallback) | Character TD | Running on its own branch (owner approved 2026-11-30). |
| Six remote branches with unmerged commits (`art-round2`, `unity-landscape`, `feat/new-heroes-6`, `feat/titan-model`, `fix/model-clipping`, `fix/model-clipping-pc`) | Lead, after the owner's OK | Keep or drop (R46). About 80 other branches are fully merged. |

### Blocked

| What | Blocked on | Since |
|---|---|---|
| Play Store closed test | Owner: developer account, upload key, privacy contact | 2026-11-28 (READINESS) |
| Real performance numbers (memory, heat, frame time); steps 58 and 81 | Owner/testers: run the phone check on a real phone | 2026-11-27 |
| Owner checks of steps 95-124 and today's merges (see each step's "Owner check") | Owner: look at build 278 (decision list below) | 2026-11-30 |
| Long weapons out of the head (`0f3ed27`, on main) | Engineering: check in build 278 that Tallow, Saoirse, Hobb and Hask strike clear of the head | 2026-11-30 |
| Friends & chat | Owner: D1 database ID + the v1 decision | 2026-11-22 |
| iOS / TestFlight | Owner: Apple Developer account | 2026-11-22 |

## Review findings (2026-11-27): what's done and what's left

Six reviews (art, UX, QA, performance, code, mechanics) of build 169 (`3430f88`, v0.21.1). Full plan with P2/P3 items:
scratchpad `reviews/PMO_PLAN.md` (outside the repo). Status below is from PLAN.md and the in-house reports.

**P0 (all four done)**
1. ✅ Failed save no longer overwrites the real save; backup and corrupt copy (step 100).
2. ✅ Hero model memory: reference-counted cache, frees beyond 8 (step 101). GPU-compressed textures followed in step 124 (PR #17).
3. ✅ APK size: 195 → 165 MB, CI budget 190 MB (step 102). Now 183.2 MB at build 278, after step 124. Play Asset Delivery is an open owner decision.
4. ✅ Store build compiles without the updater (step 103). **Not verified on an actual AAB** (never built).

**P1**
- ✅ Balance patch as one change: Light/Shadow ×0.92, role speed shift, chapter-10 factor, gentler Act II, Titan tiers 15k/40k/80k/140k/220k, 38 heroes retuned (step 99; Act II pool freeze 111; 13-6 ease 116).
- ✅ Combat bugs: counter-Break, Stun→Break chain, AI kill estimate, healing on results, dodge only on absorbed hits (step 99, `MechanicsTests`).
- ✅ Readability: enrage counter, Broken icon and banner (step 99). **Owner check pending** (no screenshots of the Broken look yet).
- ✅ Quit rule: Titan and arena tries count at the start (step 105).
- ✅ Screens and controls: 48 dp taps, Continue Campaign visible, safe areas, switches, colour-blind cues (steps 106, 111, 119).
- ✅ Heat: 60 fps default, 30 in auto-replay (step 104). **Not measured on a phone.**
- ✅ Art identity: portrait is canon; 28+ heroes remodelled from portraits; Vex/Aurex redesigned and crosses replaced by sigil medallions (`release/models-1`, `feat/portrait-canon`).
- ✅ Process: APK publishes only after the smoke tour (`ci/gate-publish`); combat rules have tests (step 99); pose guard SBBOUNDS (L016).
- ✅ Hartwin trim: **dropped** (owner 2026-12-01): he already tests at 42–57%, inside the band.

**P2 (done)** P2-1/P2-2 (124), P2-3/4/20/21 (110), P2-9/10 (120), P2-14/15 (116), P2-15/16/18/19/23/24 (109), P2-17 (115), P2-26 (117).
**Left from the review:** Light/Shadow counter hint on the prep screen, Hit_Big × Pace, defeat reasons (step 99 "Not in this patch"); Play Asset Delivery (owner decision); every owner device check listed in steps 99–124.

## Waiting on the owner

Each item is something only you can do. Most urgent first.

1. **Start the Google Play developer account now** (longest wait).
   - Go to play.google.com/console, sign up as a personal developer, pay US$25, complete the identity check (takes days).
   - New personal accounts must run a **closed test with at least 12 testers for 14 days in a row** before going public.
     Line up 12+ people with Android phones and Google accounts (a Google Group is easiest).
   - Once the account works: Testing > Closed testing > Create track, add the group, share the opt-in link.
2. **Make the upload key and add four GitHub secrets**, then run the first store build.
   - On your computer: `keytool -genkeypair -v -keystore sigilbound-upload.keystore -alias upload -keyalg RSA -keysize 2048 -validity 10000`.
     Back up the file and both passwords somewhere safe (never in the repo or chat).
   - GitHub repo > Settings > Secrets and variables > Actions > New repository secret, four times:
     `ANDROID_UPLOAD_KEYSTORE_BASE64` (output of `base64 -w0 sigilbound-upload.keystore`), `ANDROID_UPLOAD_KEYSTORE_PASS`,
     `ANDROID_UPLOAD_KEY_ALIAS` (`upload`), `ANDROID_UPLOAD_KEY_PASS`.
   - Actions > Sigilbound Unity > Run workflow > task **build-store-aab** on `main`. Download the `sigilbound-store-aab` artifact.
     The first run may need an engineering fix.
   - On the first upload, accept **Play App Signing**.
3. ✅ **Package name** decided 2026-11-28: `com.sigilbound.game` for the store build; the tester app keeps `com.sigilbound.unity`
   (`feat/store-config`). The old Capacitor test app used the same id: uninstall it before installing from Play.
4. **Privacy policy:** send the contact email for the policy and pick where it's hosted. *Recommended: the GitHub page of
   `docs/sigilbound/store/PRIVACY.md` for now* (the `sigilbound.pages.dev/privacy` address is 404). Then paste the URL in
   Play Console > App content > Privacy policy.
5. ✅ **Friends and chat in v1** decided 2026-11-28: hidden in the store build (`feat/store-config`); turn them on in an update once
   the server is live and someone reads reports weekly.
6. **Run the phone check on a real phone** (about 30 minutes, `docs/sigilbound/qa/PHONE_CHECK.md`) on build 278:
   Settings > Graphics quality > Auto > Run phone check, paste the report; again at Low; play 20 minutes; a third check while warm.
   This gives the first real memory, heat and frame-time numbers, and unlocks steps 58 and 81.
7. **Look at build 278 and say yes or no:** the new battle line-up and camera (layout B); Lazlo, Maelis and Obrecht
   (Aveline is being fixed in step 131); the real sun and the sky at noon; Hell's Puzzle; Gloam; hero colours and detail on
   Low and High after the texture change (step 124); the Phase H outfit rebuild (step 95); Vessa's renders (step 96).
8. **Open decisions (not yet made):**
   - **Play Asset Delivery.** The APK is 183.2 MB against a 190 MB gate. Start moving heroes into on-demand downloads now, or later?
   - **Battle text size:** a floor of 12-13 units (wider plates)?
   - **Real sun at noon:** decided 2026-12-01: night battle lighting first, then stage moods kept with a day/night reward bonus (step 151).
   - **Odo:** step 133's smooth shading is in (PR #25); whether he still needs an art-pipeline rebuild is open.
   - **Location in the store build:** the sky uses your rough location, kept on the phone. Is that fine with the store's
     "no data collected" answer, or should the real sun be off in the store build?
   - **Old web app id:** the retired web app still builds under the store's app id. OK to rename it so the two can never clash?
9. **Older items, still open:** the Cloudflare D1 database ID (only if Friends goes on; the Friends code is already on main,
   `502c781`, and only needs the ID pasted into `wrangler.toml`); the paid UAL clip tier (start free); screen-shake setting;
   animation tests T1–T12 (step 69); Apple account (only for iPhone).
10. **Later:** a Discord server for testers and players (not needed for the closed test).

## Next up (priority order)

1. **Review Phase 1, steps 125-130** (approved). Testers need a build they can trust and notes that tell the truth: the in-house GO / NO-GO on build 278, What's New fixed, a size check that counts what ships, and CI that can't silently skip a build. *Lead, pmo, inhouse-tester, engineering.*
2. **Step 131: Aveline** (approved). She is torn apart in the build testers have now, and What's New says she is fixed. *Character TD.*
3. **Step 141: Titan Pull exploit.** A small code fix that protects the Titan reward; recommended by the review, needs the owner's OK. *Engineering (character-mechanics).*
4. **Steps 137-138: numbers off plates, and text that fits.** Every battle and about eight screens show it, worst on phones. *Art-director with engineering.*
5. **Step 142: skill text tells the truth.** The text shows heals about 1.6x and shields about 1.3x smaller than they really are. Cheap and player-facing. *Engineering.*
6. **Steps 132-133: Corran, and the image-to-3D weld** (fixes blocky Odo and 38 others in one tool change). *Character TD.*
7. **Play Asset Delivery,** once the owner decides. Only 6.8 MB of room is left under the gate, so the next big model batch will hit it. *Engineering.*
8. **The rest of the review plan,** steps 134-136, 139-140 and 143-149. *Per step owner in PLAN.md.*

## Backlog
- Arena against friends' teams using the friends server.
- Hero voice lines (the Hell's Puzzle whisper is still a stand-in, R45).
- On-demand hero downloads (Play Asset Delivery, to cut the install to ~60 MB).
- iOS / TestFlight once there's an Apple account.

### From the laptop review (2026-11-29, Unity editor at 2400x1080)
Severity: S1 unusable, S2 broken, S3 visible defect, S4 polish. Status as of 2026-11-30 (pmo review M5): **fixed** (commit),
**to verify** (a fix is in build 278 but nobody has judged it, L004), or **open**.
- **S1 perf/textures-lod:** every figure on a LOD1 mesh lies flat. **Fixed** `0086755` (PR #9); build 278's smoke tour ran at Low with LOD1 loaded.
- **S3 feat/augustin-parts:** Augustin's tail hangs out below the cape hem. **To verify:** `5f2990c` (PR #14) says the tail is fixed. *Character TD.*
- **S3 feat/gloam:** the hero page dedication line is cut in half by the Level panel. **Open** (step 138). S4: Gloam renders almost black in battle. **Open** (step 140). *Art-director.*
- **S3 feat/real-sun:** a camera tilted 50°+ up shows a flat dark sky facet. **Open.** S4: noon reads as dusk. **Open** (R27, step 140). *Art-director.*
- **S3 feat/hells-puzzle:** the big "Hell's Puzzle" number over the boss's name plate, and the repeated pop-up title. **Open** (step 137). The two `GetComponent ?? AddComponent` sites: **fixed** `1112f24` (PR #8). *Engineering.*
- **S3 main:** enemy name plates and badges overlap. **To verify:** layout B (PR #12, L068); the review still sees numbers over plates (R06, step 137). Floating numbers on the top turn bar: **open** (step 137). The Titan cinematic camera clips into the Titan: **to verify** (PR #12 moved the shoulder view; the worm's-eye view still cuts heroes, R11, step 139). The Titan's marker disc floating in Faultline Leap: **open.** Ulfgar's and Aelira's back cloth: **open.** *Character TD and art-director.*
- **S4 main:** Kaija, Clemence and Ottavia white capes: **open.** Aurelia's cape gold, not blue: **kept gold** (owner 2026-12-01; the brief follows the model). Campaign map side bands: **open** (step 140). The hero page's last skill line cut off: **open** (step 138). *Art-director.*
- **"Not reproduced in the editor"** ("Team 1 · empt", Home "Daily Quests" header): the review **did** see these in the real build (R15). **Open** (step 138).
- **Passed:** feat/physics-standard capes (all 7 heroes, capes on the floor after death), the Hell's Puzzle flow, Gloam's credits, tabard and skills, and the fix/main-smoke-hang code review. Editor Play mode needed the fake-null fix, now in (PR #8, L066).

## Release checklist (each tester build)
- [ ] Version/changelog: a dated "## date | title" entry in `unity/Assets/Resources/Changelog.txt` with new:/fix:/change:/balance: lines (L013).
- [ ] CI green: checks, android, linux-preview smoke tour (SBBOUNDS pose lines all ok), publish-android, windows.
- [ ] In-house tester report on the exact build (`docs/sigilbound/qa/inhouse-<date>-<sha>.md`), GO or GO WITH NOTES.
- [ ] Visual changes judged from real smoke frames, not previews (L004).
- [ ] Install over the previous APK on a real phone and confirm progress is kept.
- [ ] Phone check report from a real phone at Auto and Low (`docs/sigilbound/qa/PHONE_CHECK.md`).
- [ ] For a store build: walk `docs/sigilbound/store/READINESS.md`.

**Build 278 walk (2026-11-30):** CI green, verified (`gh run view 46492975130`: every job success). Visual changes judged
from real frames: partly, by the whole-game review (run 46481287559), which found Aveline torn. Changelog: entries exist,
but the PR #17 entry was buried and layout B had none (being fixed in step 126). **Not checked:** in-house report (step 125),
install over the previous APK, phone check. So build 278 is **not** called ready yet.

## Decisions log
Newest first.
- **2026-12-01:** **Aurelia** keeps her gold cape (the brief is updated to the model); the **Hartwin trim** is dropped (he tests at 42–57%).
- **2026-12-01:** **Titan and finale:** Hell's Puzzle opens twice against the Titan (price once); the Titan ignores Slow, so every control effect misses it and the puzzle is the one exception; 15-6 eased to about 52% for a mid team (step 150). Night battle lighting comes before any real-sun change; the time-of-day bonus will be rewards, not combat power (step 151).
- **2026-12-01:** **D1 version:** the tester line goes to **0.22.0** (`tools/sigilbound-version.cjs minor`); a 1.0-beta line is kept for the Play Store closed test.
- **2026-11-30:** Owner approved review Phase 1 (steps 125-130) and Aveline (131).
- **2026-11-30:** Of the PR #15 re-fits, keep only Obrecht's; Marrow, Saskia, Corran and Benedict go back to their earlier models (`bf46974`).
- **2026-11-30:** **Editor fake-null fix:** every `GetComponent ?? AddComponent` site uses `TryGetComponent`, and FakeNullTests forbids `??` and `?.` on Unity objects (PR #8, L066).
- **2026-11-29:** Owner picked **battle layout B**: straighter rows 2.8 m apart, a gentler Three-quarter view, the Titan shoulder view kept clear of the Titan (`2965a16`, L068).
- **2026-11-29:** **Hell's Puzzle** is a tester-only gift relic: tester builds grant it once per save, and the store build never grants it (PR #11).
- **2026-11-29:** **Gloam** is dedicated to the memory of Sam Kieth, on his hero page and in Settings > Credits (PR #10). It is a dedication, not a licence; the art-director checks the design is original (step 140).
- **2026-11-29:** **Real sun** from the player's time and rough (coarse) location, kept on the device; precise location is removed from the build (PR #13, L057). Store-build use is an open owner decision.
- **2026-11-28:** **Project brain** (`docs/sigilbound/brain/`): every session reads the lessons before work and adds lessons when done; BrainTests check the format.
- **2026-11-28:** **In-house tester on demand**: an agent that tours each build at three screen sizes and writes a GO / NO-GO report before the live testers rely on it; APKs publish only after the smoke tour passes (`ci/gate-publish`).
- **2026-11-28:** **Character system rebuild** (L022): a skeleton library (biped, digitigrade biped, brute, multi-leg, add-on chains) with Unity Humanoid retargeting and per-hero profiles, CC0 and own clips only (no Mixamo), switched on per hero with fallback. Pilot: Titan, Ysolde, Augustin, Corran, Nyssa.
- **2026-11-28:** **Rig features** in the rebuild: sockets, grips and two-hand IK; accessories as separate meshes; twist bones and facial basics; life layers and partial ragdoll; CI checks per move.
- **2026-11-28:** **Colliders and physics standard for every hero**, remediated in batches; cloth, hair and braids simulate against body colliders.
- **2026-11-28:** **Faces pass on hold** until floating headgear is fixed; the **weapon-through-head fix waits** for the rebuild's grips and IK.
- **2026-11-28:** **Remodels:** Lazlo option A, Neve option B (full braid with physics), Holt option A.
- **2026-11-28:** **Titan option C** (hunched basalt colossus) with its own moves: Bedrock Hammer, Faultline Leap, Heartfire Torrent, same damage (step 114).
- **2026-11-28:** **Character TD role**: every frame of every clip judged visually; ship only if no frame got worse (L008).
- **2026-11-28:** Roster tools (bulk release, rank-up fodder, Rank up all) and Auto Climb approved and built (steps 107, 112); animal-folk get digitigrade legs (step 113).
- **2026-11-28:** All campaign scenes built procedurally around the battle cameras; image-to-3D landmarks within a $5 default budget (`art/CAMPAIGN_SCENES_PLAN.md`).
- **2026-11-28:** Agents push their own branches only; the lead merges after owner approval and green gates (L014).
- **2026-11-28:** **Old Capacitor test app retired** (`android-latest`, id `com.sigilbound.game`) so the id belongs to the Play Store build; its publish step is disabled (owner, `526357f`).
- **2026-11-27:** **Portrait is canon** for the ~30 heroes whose model differed; models remodelled from portraits. Vex and Aurex regenerated; real-world crosses replaced by sigil medallions.
- **2026-11-27:** **60 fps by default**, the screen's 90/120 Hz as an opt-in, 30 in auto-replay (replaces the 2026-11-25 "Auto" recommendation; step 104).
- **2026-11-27:** **Quit rule:** leaving a Titan or arena fight doesn't give a free retry; the try counts at the start (step 105).
- **2026-11-27:** **Balance patch as one change:** Light/Shadow ×0.92, role speed shift (Attack +8, Defense −2, HP −4, Support 0), smaller chapter-10 jump, gentler Act II, Titan tiers 15k/40k/80k/140k/220k (step 99). Hartwin trim approved (not yet done).
- **2026-11-27:** **Play Asset Delivery** for the store build: yes, when the APK nears 185 MB (READINESS plan). The APK is now 183.2 MB, so when to start is an open owner decision.
- **2026-11-25:** The owner asked the pmo to set up a character mechanics agent: research common mechanics, build the battle animations, match the device's refresh rate, and send animation tests to the owner. Done: `.claude/agents/character-mechanics.md`, `MECHANICS.md`, PLAN phase G (steps 64–69). Rules: time-based animation, CC0 clips only, UAL first.
- **2026-11-22:** Focus is the Android app. Fully free to play, with no shop or paid currency.
- **2026-11-22:** Unity port resumed in parallel (app id `com.sigilbound.unity`, release `unity-latest`); it is now where new work goes.
- **2026-11-22:** Every asset must be CC0 or owned, with provenance in `models/CREDITS.md`.
- **2026-11-22:** Hero card art from the owner's AI-generated images or commissions (done: 150 painted portraits).
