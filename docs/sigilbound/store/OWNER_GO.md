# Google Play launch: owner GO sheet

_One page for the owner's single GO / NO-GO (owner rule 2026-12-05: agents prepare everything, the owner approves the
final steps once). Prepared by the store launch producer on branch `claude/store-launch-b7554f`. Details behind each
line: `LAUNCH_PLAN.md`, `LISTING.md`, `READINESS.md`, `PLAY_SPECS.md`._

## Part 1: decisions (GO or NO-GO on each)

| # | What you approve | Recommendation |
|---|---|---|
| 1 | **Store text**: short description "Summon 150+ heroes, master five elements and topple the colossal Titan." and the full description in LISTING.md | GO |
| 2 | **Content rating answers**: fantasy violence, **mild suggestive themes (Ashmira's costume)**, no gambling, no user interaction, no purchases. Expected **PEGI 12 / ESRB Teen** (it was PEGI 7 before Ashmira) | GO (the other way is changing Ashmira's costume) |
| 3 | **Data safety: "No data collected or shared"**, target audience 13+, no ads, no login needed | GO, on one condition: no telemetry, crash SDK or remote file goes into the store build without changing this first (agreed with the playtest-analytics and live-ops lanes) |
| 4 | **Privacy policy URL**: the public GitHub page of PRIVACY.md (works today, and the game's new Settings > Privacy policy button opens it) | GO for testing; a nicer site later is optional |
| 5 | **Code on this branch**: Unity's own analytics and crash reporting switched off; Settings > Privacy policy button; the version line shows "Sigilbound" in the store build; the retired web app's id changed to `com.sigilbound.web` so it can never clash with the store id | GO (tests pass; it goes into the next stage build) |
| 6 | **Feature graphic**: replace the flat sigil with key art from the game (the Titan facing three approved heroes) | GO to make it; you see the result before upload |
| 7 | **Icon**: keep the current sigil icon for testing; redo it from game art before production | GO |
| 8 | **Screenshots and trailer**: 8 phone + 4/4 tablet shots and a 30 s trailer from a store-frames tour, real game only, approved heroes only (shot list and trailer plan in LISTING.md) | GO to capture; you see the final set before upload |
| 9 | **Version line** for the store: keep 0.x through testing, call the production release 1.0 | GO |
| 10 | **Play Asset Delivery**: the store bundle now puts the hero models in an install-time pack (one install for players, base about 50 MB; Play's base limit is 500 MB), with a CI size gate; checked on a phone with the first bundle | GO |

## Part 2: what only you can do (Play Console, legal, payments)

The click-by-click version, one step per line with what to paste: `PLAY_WALKTHROUGH.md`.

Claude never signs in, pays, accepts terms, holds keys or presses release buttons. In order:

1. **Create a personal Google Play developer account** (play.google.com/console): pay the US$25 fee (this sets up
   the payments profile; nothing else about payments is needed while the game sells nothing), complete **identity
   verification**, verify email and phone, and do the Android-device check with the Play Console app. Takes days.
2. **Make the upload key** on your own computer (command in PLAY_CONSOLE.md), back it up offline in two places, and
   add the **4 GitHub secrets**. Never paste the key or passwords into a chat.
3. **Choose the public support email** for the listing and the privacy policy.
4. **Legal declarations in Play Console**: accept the developer terms; declare **trader or non-trader** (EU Digital
   Services Act; a free game with no sales is usually non-trader, your call).
5. **Create the app** (Sigilbound, Game, Free) and accept **Play App Signing** on the first upload.
6. **Fill and submit the forms** with the answers we prepared: Data safety, content rating (IARC), target audience,
   ads, app access, news/government/financial/health declarations.
7. **Upload to internal testing** (the AAB the Release Captain builds), add a few testers, install from the opt-in link.
8. **Run the closed test**: at least **12 testers opted in for 14 days in a row** (recruit 15-20). Then **Apply for
   production**.
9. **Upload the trailer** to your YouTube channel (public or unlisted, ads off) and approve the final listing art.
10. **Production**: start a staged rollout (10-20%), watch crashes for 2-3 days, then 100%.
11. **Register the tester APK** (`com.sigilbound.unity`) for Android developer verification in the same account.
12. Before the closed test: run **Settings > Run phone check** on the S26+ (about 30 minutes).

**Earliest launch:** about 3 weeks after step 1 is verified (internal test, the 14-day closed test, Google's review).
