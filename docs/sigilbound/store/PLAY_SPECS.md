# Google Play specs and launch rules

The Play-specific numbers and rules behind the launch (bundle, listing asset sizes, tracks), written 2026-12-05 by the
store launch producer as a companion to the store standard `docs/sigilbound/standards/STORE_STANDARD.md` (PR #78; where
the two differ, the standard wins and this file is updated). The
live status of each rule is in `docs/sigilbound/store/READINESS.md`, the launch checklist in
`docs/sigilbound/store/LAUNCH_PLAN.md`. Play's own rules change every year: re-check the dated items against Play
Console's policy pages before each submission.

## 1. The bundle
1. **AAB only**, built by the `build-store-aab` workflow task (job `android-store`, `BuildScript.AndroidStore`,
   define `SB_STORE`). Never upload a hand-built or tester bundle.
2. **Signed with the private upload key** from repository secrets; Play App Signing holds the app key. The committed
   test keystore must never sign a store upload (the build refuses it).
3. **Target API** within Play's yearly rule (today 36, `BuildScript.TargetSdk`). **64-bit only** (ARM64, IL2CPP).
   **16 KB page alignment** for every `.so` (re-check when a native plugin is added).
4. **Base module under 500 MB** compressed download (Play's limit, support answer 9859372, checked 2026-12-05; each asset
   pack 1.5 GB, at most 100 packs). Our own gate is far stricter: the base module stays under **150 MB**. Separately,
   when the install download (base plus install-time packs) passes **200 MB**, Play shows players on mobile data a
   non-blocking notice; CI warns at **190 MB** so big content moves to the fast-follow `hd` pack first.
5. **Version code** rises with every upload (CI build number); **version name** is the player-facing version.
6. **Manifest proof** for every first upload of a new permission set: `bundletool dump manifest` shows only
   `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_COARSE_LOCATION` and AndroidX's own receiver permission. No
   `REQUEST_INSTALL_PACKAGES`, no `ACCESS_FINE_LOCATION`. The only `<provider>` is the feedback share provider
   (`com.sigilbound.feedback.SigilboundShareProvider`, `exported=false`, PR #197).

## 2. What the store build may contain
1. No self-updater, no downloads of code from outside Play (`SB_STORE` leaves `Updater.cs` and its Java out).
2. No Friends, chat or server calls until the Friends launch checklist (READINESS item 9) is done.
3. No SDK that collects data (ads, analytics, crash reporting, attribution) unless the Data safety form, the privacy
   policy and the owner's OK change first. That includes Unity's own engine services: they stay off.
4. Randomised rewards (summons) show their **odds and pity before the player spends** anything, on the summon screen.
   If summons ever become purchasable with real money, they need the loot-box rules first (section 4).
5. "What's new" entries marked `| tester` never show in the store build.

## 3. Declarations stay true
1. **Data safety, content rating (IARC), target audience, ads, app access** answers in READINESS match the build
   being uploaded. Any change to what the store build collects, shows or sells updates the answers **before**
   the upload, never after.
2. **Privacy policy** is public, reachable without login, names a contact, and describes the store build exactly
   (`docs/sigilbound/store/PRIVACY.md`). The game links to it from Settings.
3. **Account deletion:** required as soon as players can create an account (Friends). Then both in-app and a web
   page that works without the app.

## 4. Monetisation (not in v1)
If ads or in-app purchases are ever added: Google Play Billing for digital goods, odds shown before any paid
random reward, no paid random rewards for under-18 audiences where local law forbids it, the "Contains ads" /
"In-app purchases" flags, a payments profile, new Data safety answers, and an updated content rating. Owner decision.

## 5. The listing
1. **Only approved content.** Every hero, monster, place and screen shown in store art has passed its owner sheet;
   no unapproved remodel, no placeholder, no debug text.
2. **Real game, store build.** Screenshots and trailer are captured from the store variant (five-tab nav, no Friends)
   on a real GPU, never software GL, and never edited to show things the game doesn't do.
3. **Sizes:** icon 512x512 32-bit PNG under 1 MB, full-bleed (Play masks the corners); feature graphic 1024x500
   JPEG or 24-bit PNG, no alpha, key content away from the edges; phone screenshots **1920x1080 landscape**
   (8, at least 4 at 1080p or more for game promotion), aspect no more than 2:1; tablet screenshots 7-inch and
   10-inch at **1920x1200** or larger (16:10); trailer on YouTube, public or unlisted, no ads, not age-restricted, landscape.
4. **Words:** short description up to 80 characters, full description up to 4000; no ranking claims ("#1", "best"),
   no price or promotion words in the title, no emoji spam, no other games' names, every claim true of the build.
5. The owner approves the final screenshot set, feature graphic, icon and trailer before upload.

## 6. Release
Internal testing → closed testing (a new personal account needs **12 opted-in testers for 14 days in a row**) →
production with a staged rollout. Each upload passes the in-house gate (inhouse-tester GO) and Play's pre-launch
report has no crash or ANR we haven't triaged. Only the owner submits forms, accepts terms and presses release.
