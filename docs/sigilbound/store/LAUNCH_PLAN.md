# Sigilbound on Google Play: launch plan

_Written 2026-12-05 by the store launch producer against `main` 7b8c148f (v0.22.0). Rules:
`docs/sigilbound/store/PLAY_SPECS.md` (with the store standard `standards/STORE_STANDARD.md`, PR #78). Evidence for each item: `READINESS.md` (item numbers below).
Listing copy and shot list: `LISTING.md`; trailer storyboard: `TRAILER.md`. The owner's step-by-step console walkthrough: `PLAY_WALKTHROUGH.md`._

**Status key:** ✅ done · 🔧 to do (engineering or art, Claude sessions can do it) · 👤 owner action (only the
owner can do it: accounts, money, identity, keys, forms, terms, release buttons).
Claude never enters credentials, accepts terms, submits Play Console forms or holds the signing key.

## Blockers, in the order they hold up launch

1. 👤 **No Play developer account yet.** Everything in Play Console waits on it, and identity checks take days.
2. 👤 **No upload key or secrets** (`ANDROID_UPLOAD_*` are not in the repo's secrets, checked 12-05). No AAB has ever
   been built, so the store build itself is unproven (READINESS 4).
3. 👤 **The 14-day closed test** with at least 12 opted-in testers is mandatory for a new personal account before
   production. It can only start after 1 and 2, so it sets the earliest launch date: about **3 weeks after the
   account is verified**.
4. 🔧 **Size: 182.6 MB APK** (CI 12-05) (Play's base limit is 500 MB; 200 MB only triggers a mobile-data notice at install). Play Asset Delivery is now built (A9) and
   gated in CI, but unproven until the first AAB is installed on a phone (READINESS 12).
5. 👤 **Privacy policy has no contact email**, and its final URL isn't chosen. The game already links the public GitHub
   page (READINESS 7); pages.dev still 404s.
6. 🔧 **Data safety depends on other lanes**: playtest-analytics (any telemetry or crash SDK) and live-ops (a remote
   event kill-switch file) would each change the "no data collected" answer and PRIVACY.md. Agreed with them first.
   Unity's own services are now off in code (READINESS 19).
7. 🔧👤 **No store-quality screenshots.** Today's smoke tour shows the tester nav with Friends, a fresh save and
   software GL; a store-frames tour is needed, then the owner's approval (READINESS 14).

## Checklist

### A. The app bundle
| | Item | Status | Notes |
|---|---|---|---|
| A1 | AAB build path (`build-store-aab`, `BuildScript.AndroidStore`, `SB_STORE`) | ✅ code | Never run (no secrets). First run may need a fix. |
| A2 | Upload key made and kept safe; 4 GitHub secrets added | 👤 | `PLAY_CONSOLE.md` "Store build". Back the keystore and passwords up offline, two places. Never in the repo, never in a chat. |
| A3 | First `build-store-aab` run | 🔧 after A2 | The lead or Release Captain dispatches it (one dispatch, wait, L005). |
| A4 | Play App Signing accepted on first upload | 👤 | Google keeps the app key; a lost upload key can be reset. |
| A5 | Target API 36, ARM64 only, 16 KB pages | ✅ | READINESS 1-3. Re-check 16 KB if a native plugin is added. |
| A6 | Package `com.sigilbound.game` (store) / `com.sigilbound.unity` (testers) | ✅ | READINESS 5. |
| A7 | `mobile/` (retired Capacitor app) no longer builds `com.sigilbound.game` | ✅ 12-05 | Re-id'd to `com.sigilbound.web` on this branch; L031 solved. |
| A8 | Updater out of the store build | ✅ code | READINESS 6. Prove on the first AAB (A10). |
| A9 | Play Asset Delivery: hero models in an install-time pack; base module gate < 150 MB | ✅ code 12-05 (store-launch session), **verify on the first AAB** | `BuildScript.AndroidStore` sets `splitApplicationBinary` (StreamingAssets into Unity's install-time `UnityStreamingAssetsPack`; perf-devices measured the base at ~53 MB without `heroes_hd`); the store CI job fails if the base module is over 150 MB or no large pack exists. Chosen over a custom `heroes_hd.androidpack` because Unity reads install-time packs through `streamingAssetsPath` with no game change, while `AndroidAssetPacks.GetAssetPackPath` only serves fast-follow/on-demand packs. Device test: `bundletool build-apks --connected-device`, every hero loads, no stand-ins. Next (owner GO 12-05, decisions/hd-delivery): big hero maps move to an **`hd` fast-follow pack**, a custom `hd.androidpack` with a build.gradle setting deliveryType fast-follow, taken out of StreamingAssets. The order is the loader (#205), then the 2048 maps, then Play fast-follow, built by perf-devices. The game falls back to base maps until the pack lands. The store size step then lists `hd` in its `later` set. Every changed hero texture still needs art review and owner GO. |
| A10 | `bundletool dump manifest` on the first AAB: only INTERNET, ACCESS_NETWORK_STATE, ACCESS_COARSE_LOCATION (+ AndroidX receiver); one `<provider>` `com.sigilbound.feedback.SigilboundShareProvider` (authority `<package>.sbshare`, exported=false, grantUriPermissions=true; feedback Share, PR #197); no updater provider, no REQUEST_INSTALL_PACKAGES, no FINE location, no storage permission | 🔧 after A3 | READINESS 6, 11; closes L057. |
| A11 | Unity Analytics and crash reporting off in `ProjectSetup.Apply`, tested | ✅ 12-05 code | READINESS 19. Compiles against the real Unity 6000.0.58f1 assemblies; StoreBuildTests guards it. Prove on the first install: no calls to Unity hosts. |
| A12 | Version name for the store line | 👤 decision | Today v0.22.0. Suggest a "1.0" line for production, or keep 0.x through closed testing. |

### B. Policy and declarations (Play Console > App content)
| | Item | Status | Notes |
|---|---|---|---|
| B1 | Privacy policy: contact email chosen | 👤 | Replace `[developer contact email]` in PRIVACY.md. A support address: it is public. |
| B2 | Privacy policy hosted at a public URL | 👤 choose, 🔧 do | Quickest: the repo is public, so `https://github.com/eqtitan/SigilBound/blob/main/docs/sigilbound/store/PRIVACY.md` works today. Cleaner: GitHub Pages or a fixed `sigilbound.pages.dev/privacy.html`. |
| B3 | In-game "Privacy policy" link in Settings | ✅ 12-05 code | Settings > Credits, beside Licences; opens `GameData.PrivacyPolicyUrl` (the GitHub page today; change it there if B2 picks another URL). The version line now shows the installed name ("Sigilbound" in the store build). |
| B4 | Data safety form: "No data collected or shared" | 👤 submits | Answers: READINESS 8, LISTING.md. Valid only after A11. |
| B5 | Content rating (IARC) | 👤 submits | Answers in LISTING.md. **Now expect PEGI 12 / ESRB Teen** (Ashmira's costume: mild suggestive themes). |
| B6 | Target audience 13+; app not designed for children | 👤 submits | Families policy then doesn't apply. Don't tick under-13 ages. |
| B7 | Ads: No · App access: all features without login · Government / news / financial / health: none | 👤 submits | READINESS 15. |
| B8 | Account deletion | ✅ n/a for v1 | No accounts in the store build. Needed (in-app + web page) the day Friends ships. |
| B9 | Gacha odds disclosure | ✅ | Odds and pity on the summon screen before every summon (READINESS 22). No paid randomised items. |
| B10 | Loot boxes / gambling | ✅ | No real money anywhere; IARC "simulated gambling" no, mention randomised rewards if asked. |
| B11 | Kids | ✅ | 13+, no chat, no data collected. |
| B12 | EU trader / non-trader declaration | 👤 | READINESS 21. |
| B13 | Android developer verification covers the sideloaded tester APK | 👤 | Register `com.sigilbound.unity` in the verified account (READINESS 20). |
| B14 | Ads and IAP status | ✅ none | If ever added: PLAY_SPECS section 4 first (Play Billing, payments profile, new forms). |

### C. Store listing (Play Console > Main store listing)
| | Item | Status | Notes |
|---|---|---|---|
| C1 | Name, short and full description, category, tags | ✅ draft, 👤 approve | LISTING.md (refreshed 12-05: 150+ heroes, Ember Orchard, Mythical, best times, accessibility). |
| C2 | Icon 512x512 | ✅ meets spec; 🔧 AAA redo proposed | LISTING.md "Icon". Owner decides whether to redo before production. |
| C3 | Feature graphic 1024x500 | 🔧 layout + generator done 12-05 (`tools/feature-graphic.py`, mockup in shared notes); final frame after the art stage, 👤 approve | LISTING.md brief. |
| C4 | Store-frames tour (SB_STORE nav, seeded late-game save, real GPU, 1920x1080 and 1920x1200) | ✅ code 12-05 | `tools/store-shots.ps1` + `Client/ShotsMode.Store.cs` + `BuildScript.WindowsStoreLook`. Run on the laptop; the art review picks frames, approved heroes only. |
| C5 | 8 phone screenshots 1920x1080 | 🔧 after C4, 👤 approve | Shot list in LISTING.md; approved heroes only. |
| C6 | 4 + 4 tablet screenshots (7" and 10") 1920x1200 | 🔧 after C4, 👤 approve | |
| C7 | 30 s trailer | 🔧 storyboard + clip capture done 12-05 (`TRAILER.md`, `tools/store-shots.ps1 -Trailer`); final cut after the art stage, 👤 upload to YouTube and approve | Optional for internal and closed testing; wanted for production. |
| C8 | Old 11-27 screenshots in `screenshots/` | 🔧 | Replace with C5; they show the old Titan. |

### D. Quality before each track
| | Item | Status | Notes |
|---|---|---|---|
| D1 | CI `checks` green, in-house gate GO on the exact build | 🔧 each upload | PLAY_SPECS section 6. |
| D2 | Phone check on the S26+ (Auto and Low) | 👤 ~30 min | Still never run; the only real memory, heat and frame-rate numbers. Before the closed test. |
| D3 | Pre-launch report (runs on each closed-test upload): crashes and ANRs triaged | 🔧 | |
| D4 | Titan tiers re-probed without Hell's Puzzle after roster changes | 🔧 | READINESS 18 (`-- titandmg`). |
| D5 | Old Capacitor app testers told to uninstall; `android-latest` release notes point to the Unity tester link | 👤 | READINESS 5. |

## Release plan

### Phase 0: owner setup (start now; days of waiting are in here)
1. 👤 Create a **personal** Play developer account at play.google.com/console, pay the US$25 fee, complete
   **identity verification**, verify the contact email and phone, and the Android-device check (Play Console app on
   your phone). A **payments profile** is created with the fee; a merchant profile is only needed if the game ever
   sells something.
2. 👤 Make the **upload key** on your own computer, back it up offline, add the 4 GitHub secrets (A2).
3. 👤 Choose the public **support email** and the **privacy policy URL** (B1, B2).
4. 👤 Decide: version line (A12), trader status (B12), icon/feature-graphic redo (C2, C3).
5. 🔧 Meanwhile, in parallel: PAD (A9), Unity services off (A11), privacy link (B3), `mobile/` re-id (A7),
   store-frames tour (C4).

### Phase 1: internal testing (up to 100 testers, no review wait)
1. 🔧 Release Captain dispatches `build-store-aab` on a green main commit; download `sigilbound-store-aab`.
2. 🔧 `bundletool`: manifest check (A10), base module size, install on a phone with `build-apks --connected-device`.
3. 👤 Play Console: Create app (Sigilbound, Game, Free), accept the declarations; Testing > Internal testing >
   Create release; accept **Play App Signing**; upload the AAB; release notes from "What's new"; roll out.
4. 👤 Fill App content (B4-B7, B12) and the main store listing (C1-C3, screenshots once approved). These are needed
   before the closed test anyway.
5. 👤 Add yourself and a few testers by email; install from the opt-in link; play 1-2 days. 🔧 Triage anything found.

### Phase 2: closed testing (the 14-day gate)
1. 👤 Testing > Closed testing > Create track; upload the same or a newer AAB (with PAD).
2. 👤 Add **at least 12 testers** (a Google Group is easiest; recruit more than 12 so drop-outs don't reset the
   count) and share the opt-in link. They must stay opted in for **14 days in a row**.
3. 🔧 Read the **pre-launch report** on each upload (D3); ship fixes as new closed-test uploads (higher version code).
4. 👤 After 14 days: Dashboard > **Apply for production** and answer Google's questions about the test (what
   testers did, what you changed). Google's review of the application can take about a week.

### Phase 3: production
1. 🔧 In-house gate GO on the release candidate; trailer and final screenshots approved (C5-C7).
2. 👤 Production > Create release; **staged rollout** (start at 10-20%, watch Android vitals for crashes and ANRs for
   2-3 days, then 50%, then 100%). Choose countries (all, or start with a few).
3. 👤 Submit for review (first review can take up to a week). Press "Publish" when approved, unless managed
   publishing is on.
4. 🔧 After launch: each update goes through internal → (optional closed) → production; the changelog's
   non-tester entries become the release notes.

## Owner-only actions (one list)
- Create and verify the Play developer account; pay the fee; the Android-device check.
- Make, back up and keep the upload key; add the 4 GitHub secrets. Accept Play App Signing.
- Choose the public support email and the privacy policy URL.
- Accept all Play terms and declarations; fill and submit Data safety, content rating, target audience, ads, app
  access, trader status.
- Approve the listing copy, icon, feature graphic, screenshots and trailer; upload the trailer to YouTube.
- Recruit and manage the 12+ closed testers; apply for production; press every rollout and publish button.
- Register the tester APK's package for Android developer verification.
- Run the S26+ phone check.

## Asks for the lead
1. A **store-frames tour** (C4): ShotsMode with `SB_STORE` UI, a seeded late-game save, 1920x1080 and 2560x1600,
   run on a real GPU (Windows build on the laptop), hints hidden. Shots per LISTING.md.
2. PAD (A9), A7, A11 and B3 are done on this branch; the first `build-store-aab` run plus a phone install proves A9 and A10.
3. Ask the owner to start **Phase 0** now; the 14-day test is the critical path.
