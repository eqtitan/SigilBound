# Store and compliance baseline audit (2026-12-02, main 13c0329b)

Against `../STORE_STANDARD.md`. Sources: `docs/sigilbound/store/READINESS.md` (reviewed 2026-11-28 against build 188,
updated through 2026-12-01), `LISTING.md`, `PRIVACY.md`, `Tests~/StoreBuildTests.cs`, `Tests~/CreditsTests.cs`,
`Editor/BuildScript.cs`, `Editor/ProjectSetup.cs`, `Editor/AndroidLocationPermission.cs`, the Tests~ suite run on 13c0329b (2026-12-02, "All checks passed.").

## 1. READINESS.md status (18 items)

| Status | Items |
|---|---|
| **DONE** (7) | 1 target API 36, 2 64-bit, 3 16 KB pages, 5 package name `com.sigilbound.game`, 12 size (165 MB, 35 MB headroom), 16 sideload vs store, 18 Titan tiers 125k / 180k |
| **DONE in code, not verified on an AAB** (3) | 6 updater left out, 9 Friends and chat hidden, 11 store manifest permissions |
| **NEEDS OWNER** (7) | 4 upload key and the four GitHub secrets, then the first `build-store-aab` run; 7 privacy policy contact email and hosting (`sigilbound.pages.dev/privacy` is 404); 8 Data safety form; 10 IARC form; 13 closed test, 12 testers for 14 days; 15 app access / ads / declarations; 17 phone check reports from the S26+ |
| **NEEDS ENGINEERING** (1, plus part of 7) | 14 recapture all 8 screenshots (they show the old Titan); 7's in-game privacy link |

The store bundle has **never been built**: every AAB-level check (permissions, updater gone, size of the base module, PAD)
waits on item 4.

## 2. Against the standard

| Rule | Status |
|---|---|
| Data safety matches behaviour | **Pass in code, doc stale.** StoreBuildTests proves no Friends UI, chat or `functions/api/sb` calls in the store variant. Real-sun approximate location (`SkySun.cs`, `AndroidLocationPermission.cs`) is now on main, but READINESS items 8 and 11 still describe it as branch `feat/real-sun`; PRIVACY.md already covers it. |
| No unread SDK | Pass: no analytics, ads, crash or billing SDK (READINESS 8; grep). |
| Permissions | **Not verified on an AAB.** Expected: `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_COARSE_LOCATION` (fine location removed by the build hook), AndroidX's receiver permission; `REQUEST_INSTALL_PACKAGES` only in the tester APK. |
| Target API, 64-bit, 16 KB | Pass on build 188/193 manifests; `TargetSdk = 36` pinned. No test guards the value. |
| Age rating inputs | Answers ready (PEGI 7 / ESRB E10+ / IARC 7+, audience 13+); form not filed. Randomised rewards are shard-only, odds shown in the Summon screen. |
| Credits and licences | **Pass.** CreditsTests covers every shipped file (over 300), the Licences page and the full CC0 / MIT / Apache 2.0 / OFL texts. Audio credits pin each source to a commit. |
| Listing truth | **Two gaps.** (a) "Summon 150 heroes" / "150 unique heroes": the Tests~ suite on 13c0329b reports **158** heroes; the claim is low, not false, but should match ("over 150" or the real count). (b) The 8 screenshots predate the Titan and 27 hero remodels. "15 chapters" (15 in `GameData.Chapters`), "no ads, no purchases" and "plays offline" are true. |
| Release checklist current | **Stale:** READINESS.md is dated against build 188 (v0.21.1); main has moved on (0.22.x fixtures, real sun, Titan retune). |

## 3. Follow-ups (concrete)

1. Owner: create the upload key and the four secrets, then run `build-store-aab` once (unblocks every AAB check).
2. After the first AAB: `bundletool dump manifest` (permissions, no updater, COARSE not FINE) and `bundletool get-size total`.
3. Update READINESS items 8 and 11 for real sun on main, and re-date the whole review against the release candidate.
4. Fix the hero count on the listing (LISTING.md short and full description) to the shipped number.
5. Recapture the 8 screenshots from the next tour build or the phone (item 14), owner approves.
6. Owner: privacy contact email and URL, then the in-game Settings > Privacy policy link (engineering, S).
7. Proposed: a Tests~ check that `BuildScript.TargetSdk` meets the current Play deadline, and one that the listing's numeric
   claims (heroes, chapters, elements) match `GameData`.
