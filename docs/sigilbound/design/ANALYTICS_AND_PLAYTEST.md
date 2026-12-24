# Analytics, crash reporting and the playtest loop

_Owner: playtest-analytics lane. Written 2026-12-05. Status: **built with no account needed and switched off**.
Design picked by the lane with store-launch (section 9). **Owner GO 2026-12-05** on the service (Cloudflare Worker + D1,
after v1) and the consent wording (option A exactly, two equal buttons). The Play Store build collects nothing in v1._

## 1. Goal and where we are

- **Goal:** know where players get stuck, what crashes and on which phones, without collecting anything personal.
  Build a weekly loop with the live testers that turns their reports into decisions.
- **Today:** no telemetry. The tester APK has Settings > Send feedback (text copied to the clipboard) and the phone
  check (fps, memory, battery, heat). PRIVACY.md says "No advertising, no analytics or tracking SDKs".
- **This branch adds (all on the phone, nothing sent):**
  1. Telemetry hooks for every event in section 3, behind a compile-time switch `TelemetryConfig.Upload = false`.
  2. A **play log** for testers (Settings > Help > Play log, tester builds only, off by default): events go to
     `telemetry.jsonl` on the phone, so a tester can attach it to a report.
  3. **Feedback with a screenshot:** Send feedback closes Settings, takes a picture of the screen behind it, and saves
     note + kind + picture + report in `feedback/<time>/`. It copies the text, and on Android **Share** opens the
     system share sheet with the text and the picture.
  4. The **consent question** and Settings > Privacy, built but never shown while `Upload` is false.
  5. `dotnet run --project unity/Tests~ -- playtest DIR` writes the **weekly summary** from a folder of reports and play logs.
- **Pillars:** neutral on all five. It strengthens how fast we find the faults behind pillars 1-3 (readability,
  hand-made heroes, fights you can feel) and pillar 4's pacing (the stage funnel). No player-facing change while the play log is off.

## 2. How shipped games do it (research, adopt / adapt / reject)

| Practice | Seen in | Our call |
|---|---|---|
| Event funnel (stage start / win / quit) as the core retention signal | most mobile RPGs and auto-battlers; Unity, GameAnalytics and Firebase docs | **Adopt**: the stage funnel is section 3's backbone |
| Crash grouping by stack fingerprint | Crashlytics, Unity Cloud Diagnostics, Sentry | **Adopt**: `CrashHash`, normalised top 6 frames, FNV-1a |
| In-game "report a bug" with an automatic screenshot | many early-access and live-service games | **Adopt**: Settings > Send feedback |
| Pre-ticked consent or "Accept" bigger than "Decline" | common, and criticised by EU regulators | **Reject**: equal buttons, nothing pre-chosen |
| Advertising ID for analytics | default in some ad-supported SDKs | **Reject**: random install id made only on a yes |
| Play Console Android vitals (crashes, ANRs, slow frames) | every Play app, no SDK | **Adopt** as the free baseline for store builds. It also catches native crashes our hook can't see |

## 3. Events (closed list: `Core/Telemetry.cs` TelemetryEvents)

Every event carries `e` (name), `t` (unix seconds), `s` (session number on this install) and `n` (sequence number).
A field value is a small integer or a short token from `[a-z0-9_.-]` (at most 32 characters, no run of more than 8 digits).
The validator rejects anything else, so a hook can't leak a name, a chat line or an error message by mistake.

| Event | Fields | When |
|---|---|---|
| `session_start` | build, store (0/1), tier, ram_gb, api, first, day (whole days since install, for D1/D7/D30 cohorts) | app start; a return after 30+ minutes away |
| `session_end` | secs, battles | quit, or a long absence (time spent in the background doesn't count) |
| `stage_start` | mode, stage, power, team | battle begins (all modes) |
| `stage_win` / `stage_lose` | mode, stage, secs | battle result (game-time clock, L146/L150) |
| `stage_quit` | mode, stage, secs | Retreat. Logged once, never also as a loss |
| `summon` | shard, count, common, rare, epic, legendary, mythical, banner (`standard` or a rate-up event id) | each pull |
| `feature_first_use` | feature (closed list of 20; Friends and chat only in tester builds) | first time a screen or system is used on this install |
| `error` | kind (exception type), hash, where (Class.Method), screen, repeat | exception, error or assert log line; at most 3 per hash per session; **never the message** |
| `perf_tier` | tier, from, reason (auto / thermal / manual) | the graphics tier changes |
| `feedback_saved` | screen, shot | a feedback report is saved |
| `liveops_open` / `liveops_start` | id (the event's stable id, e.g. `hunt-1-zephyrine`) | the event screen is opened / its first battle starts |
| `liveops_claim` | id, reward (e.g. `hunt_hero`, `rift_chest`) | an event reward is claimed |
| `liveops_end` | id, result (cleared / partial / expired), depth (best Boss Rush depth), season_tier | the event closes for this player |

Limits: 400 events per session. The play log keeps the last 3000 lines and nothing older than 14 days. Turning it off deletes it.
Feature-first-use state and consent live in device prefs, not in the save, so a save code moved to another phone carries no analytics state.

**Crash hash.** Unity's managed stack (IL2CPP keeps method names) is cut to 6 frames. Line numbers, IL offsets, module ids,
file paths (which can contain a user name), generic arguments and compiler names like `<Turn>d__57` are stripped, then
hashed with the exception type (FNV-1a, 8 hex characters). The same bug gets the same hash on every phone and build.
Feedback reports print the same hash under each exception line, so reports and play logs group together.
**Not covered:** native crashes (signals) and ANRs. In store builds those come free from Play Console Android vitals.
In tester builds, use the phone check and logcat.

## 4. Privacy rules (enforced by `Tests~/TelemetryTests.cs`)

- No network code in the telemetry, feedback or consent files (a test scans for UnityWebRequest, HttpClient, sockets, URLs).
- No device or advertising ids (a test scans for deviceUniqueIdentifier, AdvertisingId, ANDROID_ID, IMEI).
- No free text in events. The only free text anywhere is the tester's own note in a feedback report, which stays on the
  phone until the tester shares it.
- The Play Store build (`SB_STORE`) has no play log switch and never reads it (StoreBuildTests' `#if` reader).
- With upload on later: data is sent only after a yes to the current consent wording (`PolicyVersion`). No (or a later
  withdrawal) deletes the install id. "Reset my analytics ID" makes a new one.

## 5. Consent and opt-in UX

- **When:** through the pop-up queue (`Popup.Consent`, just before the sky question): on Home, never on the first
  launch, never in battle, one pop-up at a time. The player sees the game before we ask anything.
- **Buttons:** "No thanks" and "Share" are the **same size and kind**. Nothing is pre-chosen, and closing the dialog
  any other way is not a yes.
- **Detail:** a "What is shared" link lists all six data groups in plain words.
- **Change later:** Settings > Privacy, "Share anonymous play data" Off/On, plus "Reset my analytics ID".
- **Mockups:** [mockups/consent.html](mockups/consent.html) (wording options A and B, the details view, Settings >
  Privacy, the feedback dialog). The in-game screens are also shot by every screenshot tour (`feedback`, `consent`,
  `consent-details`, L139).

Wording **option A (built in, `ConsentText`)**, neutral:
> **Help improve Sigilbound?** Share anonymous play data: which stages you start, win or leave, summons by rarity,
> crashes, and how smoothly the game runs on your phone. Never your name, contacts, location, messages or advertising
> ID. Not sold, no ads. You can change this any time in Settings > Privacy. [No thanks] [Share]

Wording **option B**, shorter and warmer:
> **Can the game report crashes and stuck stages?** It helps a solo developer fix what breaks on your phone. Anonymous;
> nothing personal; turn it off any time in Settings. [No thanks] [Share]

Option B is friendlier but says less about what is shared. Option A is the safer default for the Play data-safety
reviewer and EU players.

## 6. Services compared (decision for the owner, section 9)

All three need an account, a project and a key or endpoint. **These are owner actions** (section 8). Nothing here was
created. Prices were checked on 2026-12-05 from the vendors' pages; confirm them before you sign up.

| | **A. Self-hosted: Cloudflare Worker + D1** (recommended) | **B. Unity Gaming Services Analytics + Cloud Diagnostics** | **C. Firebase (Crashlytics + Google Analytics)** |
|---|---|---|---|
| What it is | ~80-line Worker that takes a batched JSON upload once per session and stores rows in a D1 database; a small SQL page for the weekly summary | Unity's own analytics SDK (`com.unity.services.analytics`) and crash/exception reporting, dashboards included | Google's crash reporter and analytics, dashboards included |
| Cost at our scale | **$0**: free plan has 100k D1 rows written/day, 5M read/day, 500 MB per DB. At ~30 events per session that's ~3,000 sessions/day. Paid plan $5/month if we outgrow it | **$0** up to 50,000 MAU per organisation, then about $0.0036 per MAU (50k-150k tier). Cloud Diagnostics basic crash and exception reports cost nothing | **$0** (Spark plan) for Crashlytics and Analytics |
| Fits our code | Exactly: the events and validator are ours. Add one `ITelemetrySink` that uploads | Needs a mapping layer to UGS custom events and their schema in the dashboard; consent calls `StartDataCollection` / `StopDataCollection` | Needs the Firebase Unity SDK, EDM4U and Play services resolver. Heavy for a 182 MB APK near the 200 MB limit |
| Personal data | None beyond what we send. IP addresses reach Cloudflare but aren't stored (the Worker drops them) | UGS installation id and device info; IP-based coarse country | App instance id; the advertising id unless turned off; IP-based country |
| Crash grouping | Our `CrashHash` (managed only) + Play vitals for native | Full: native and managed, symbolication, grouping | Full: native and managed, symbolication, grouping |
| Lock-in / work | We own it. ~1 day of work after the owner makes the Worker and D1 | Low work, Unity-only dashboards | Medium work, Google account ties |
| Already have | **Yes**: the Friends backend already runs on Cloudflare (`sigilbound.pages.dev`) | Unity account exists (licence); UGS project not linked | No |

**Recommendation: A**, with Play Console vitals as the native-crash baseline. It costs nothing, adds no SDK and no APK
size, keeps the data-safety answer as small as possible, and fits the account the owner already runs. Choose **B** if
you'd rather have ready-made dashboards and native crash symbolication in tester builds than own the data.
Considered and left out: GameAnalytics (free, but another SDK and dashboard account) and Sentry (5k errors/month free,
another SDK).

## 7. Google Play data safety (for the store-launch session)

- **Today (Upload false, play log hidden in store builds):** nothing leaves the device, so the answer stays **"No data
  collected"**. On-device logs and files the user shares themselves through the share sheet are not "collection" by the
  app. Store-launch item 6 also asks to prove Unity's built-in services are off. The manifest has no
  `com.unity.modules.unityanalytics` or services packages, and ProjectSettings is generated by `ProjectSetup.cs`.
  Explicitly setting `PlayerSettings.enableCrashReportAPI = false` and the CrashReporting / Analytics / Performance
  Reporting settings to off there is recommended (store-launch / client-engineer, needs a real-Unity compile check).
- **If option A is switched on:** declare **App activity > App interactions** and **App info and performance > Crash
  logs, Diagnostics, Other app performance data**. Collected, not shared. Purpose: Analytics. Optional (the user can
  choose). Encrypted in transit: yes (HTTPS). Deletion: on request, plus 90-day automatic expiry. The random install id
  is probably **Device or other IDs**; declare it to be safe.
- **If B or C:** the same, plus whatever the vendor's own disclosure lists (Unity publishes one for Analytics and for
  Cloud Diagnostics; Firebase for Crashlytics/GA). They mark crash logs and diagnostics as collected. Firebase also
  needs the advertising-id answer unless it is turned off.
- **PRIVACY.md** must change before any upload ships: replace "no analytics or tracking SDKs" with the section 3 list,
  the retention period, the opt-in, and how to delete.

## 8. Owner actions (not done; only the owner can do these)

### 8.1 After v1 ships: the Cloudflare sign-up checklist (owner GO 2026-12-05; do not start before v1)
1. In the existing Cloudflare account (the one that runs `sigilbound.pages.dev`): Workers & Pages > D1 > create a
   database, for example `sigilbound-telemetry`.
2. Create a Worker (for example `sigilbound-telemetry`) and bind the D1 database to it. Give it a route such as `/t`
   on the existing domain, or its `workers.dev` address.
3. If the Worker checks an ingest key: make a random key in the Cloudflare dashboard (Worker secret) and the same value
   as a GitHub Actions secret (for example `SB_TELEMETRY_KEY`). Never paste it into the repo, a chat or the brain.
4. Tell the lead it's done (the database name, the Worker address and the secret's name, never its value).
5. Engineering then writes the Worker code and schema (in the repo, no secrets), the upload sink, the PRIVACY.md and
   Data safety update (store-launch, same PR), and flips `TelemetryConfig.Upload`. Tester builds first, the store build only after the form is updated.

The general list:

1. **Pick a service** (section 9). For A: in the existing Cloudflare account, create a D1 database and a Worker route
   (for example `/t` on the existing domain). For B: link a UGS project in the Unity dashboard. For C: create a Firebase project.
2. **Keys stay out of the repo.** An ingest key, if any, goes in a GitHub Actions secret and is written into the build
   at CI time. Never in code or the brain.
3. **Approve the consent wording** (A or B) and the retention period (suggested 90 days of raw events, then daily totals).
4. **Update PRIVACY.md and host it**, then answer the Play data-safety form (section 7). This goes to the store-launch session.
5. After 1-4, engineering flips `TelemetryConfig.Upload`, adds the upload sink and its tests, bumps `PolicyVersion` if
   the wording changed, and ships it in its own stage.

## 9. The picked design (lane + store-launch, 2026-12-05; owner GO 2026-12-05)

The owner rule of 2026-12-05 asked the lanes to agree among themselves and send one summary for a final GO.

1. **v1 Play Store build: zero collection.** No SDK, no upload, no play log. The Data safety answer stays "No data
   collected or shared". Crashes and ANRs for store players come from Play Console Android vitals, which needs no SDK
   and no form change. Store-launch turns Unity's own analytics, crash and performance reporting off in ProjectSetup.
2. **Tester builds now:** the on-device play log (off by default) and feedback with a screenshot. Nothing is sent by the game.
3. **After v1 (needs the owner's sign-up and GO):** **option A**, first-party Cloudflare Worker + D1, opt-in with
   **consent wording A**, **90 days** of raw events then daily totals. It goes to tester builds first, then the store
   build only together with the PRIVACY.md and Data safety update in section 7.
4. **Owner GO given 2026-12-05** on the service (A) and the consent wording (A, exactly as in section 5, two equal
   buttons). The owner-only steps wait until after v1 (section 8.1).

Alternatives kept on file: B Unity Gaming Services, C Firebase, consent wording B, retention 30 days or 12 months.

## 10. The playtest loop

### 10.1 In-game feedback (built)
Settings > Help > **Send feedback**:
1. Settings closes, and the screen behind it is captured (scaled to 1280 wide, JPEG 75, about 100-250 KB).
2. The dialog: a note (the picture beside it), **What kind?** (Bug, Looks wrong, Balance, Idea, Slow / hot, Other),
   and ticks for the screenshot, the last errors, the last phone check and the play log (when it's on).
3. **Save & copy** (all platforms), or **Save** and **Share** (Android). Share opens the system share sheet with the text and the
   picture, handed over from the game's own cache by a small read-only provider (`SigilboundShareProvider`, not exported, no permission), so it never lands in the phone's Pictures folder or gallery; every Android version from 7 shares the picture. The tester picks the app.
4. Kept in `<app data>/feedback/<yyyyMMdd-HHmmss>/report.txt` (+ `shot.jpg`, `playlog.jsonl`). The newest 20 are kept.
   Settings shows how many are saved.
`report.txt` starts with fixed header lines (Category, Screen, Build, Screenshot, then device lines), and the free note
comes last under `Note:`, so the summary tool reads reports back reliably.

**Quick feedback (tester builds only):** hold three fingers still on the screen for 0.6 s, or press F1 on a PC, and the same
window opens on a picture taken at that moment. A fight waits while it is open. The report's `State:` line says the screen
and the battle. No picture is taken of the Friends screens or while a message from Friends is showing (names, codes, chat).

**Admin menu, once called Developer tools (the owner only, decision tester-tools-262):** the cheats and the `-sbDev` launch flags are in tester builds but
locked. Hold a finger on the version line at the bottom of Settings for two seconds and enter the code; it unlocks that
device until "Lock the admin menu" is pressed there. Unlocked, an ADMIN button shows on every screen. It follows the admin menu
of the owner's game Hexbound: switches (can't be hurt, one-hit kills, skills always ready, battle speed), gifts, "go to" any
stage, "win this fight", and "put back my save": one copy of the save is kept just before the first cheat. Once a cheat was used, every report from that session starts its
`State:` line with `CHEATS USED this session (...)`: leave those out of balance summaries. The code is only in
`%USERPROFILE%\.sigilbound\dev-tools-code.txt` on the owner's computer; the repo has a salted slow hash
(`Core/DevToolsCode.cs`). A new code: `node tools/dev-code/make-code.mjs --replace`, then a new build. The Play Store build has none of this.

### 10.2 Daily build checklist (the Release Captain ships one daily at noon ET)
Add this block to `docs/sigilbound/qa/TESTER_CHECKLIST.md` with each daily build (the captain fills in the brackets):

```
## Today's build [BUILD] ([DATE]): 10 minutes
What changed: [one line per change, from STAGES.md]
- [ ] Update, open the game, check Settings shows build [BUILD].
- [ ] Try each "What changed" line above. Anything wrong? Settings > Send feedback, kind = Bug or Looks wrong.
- [ ] Play 3 campaign battles at your current stage. Did one feel unfair? Send feedback, kind = Balance.
- [ ] Phone warm or a battle stuttering? Run Settings > Phone check once and attach it.
- [ ] (Optional) Turn on Settings > Play log and leave it on this week; attach it to your Friday report.
- [ ] Nothing wrong? Send one "all good" report (kind = Other), so we know the build was played.
```

### 10.3 Weekly playtest summary (Fridays)
1. Testers share their reports (Share or paste) and, if they want, their play log, in the tester channel.
2. Save them into one folder per tester, for example `playtests/2026-W49/<tester>/`. **Keep it outside the repo**: it
   holds testers' notes and device details.
3. Run `dotnet run --project unity/Tests~ -c Release -- playtest playtests/2026-W49 2026-W49 > summary.md`.
4. The summary has: 1 at a glance (builds, reports, testers, median session), 2 reports by kind (first line of each note),
   3 errors by stack hash, 4 the campaign stage funnel (starts, wins, losses, quits per stage), 5 summons by rarity,
   6 features nobody opened, 7 **decisions and actions** (the owner fills in: fix now, fix this stage, park with a
   reason, ask testers next week).
5. The lead files the "fix now" items as briefs. Repeated error hashes and stages with a high quit rate become in-house
   tester focus items for the next stage gate.

## 11. Files

- `unity/Assets/Sigilbound/Core/Telemetry.cs`: config, event list, validator, sessions, crash hash, first use, log retention, consent text.
- `unity/Assets/Sigilbound/Core/Playtest.cs`: feedback store rules and the weekly summary.
- `unity/Assets/Sigilbound/Client/TelemetryHooks.cs`: Unity glue, play log file, prefs, error hook.
- `unity/Assets/Sigilbound/Client/Feedback.cs`: screenshot, saved reports, share sheet.
- `unity/Assets/Sigilbound/Client/ConsentScreen.cs`: the consent dialog. `SettingsScreen.cs`: feedback dialog, Play log, Privacy.
- Hooks in `App.cs` (session, pause, quit, first use, tier poll), `BattleController.cs` (start, win/lose, quit), `Screens.cs` (summon).
- `unity/Tests~/TelemetryTests.cs` (49 checks); `-- playtest` subcommand in `Program.cs`.
- Mockups: `docs/sigilbound/design/mockups/consent.html`.
