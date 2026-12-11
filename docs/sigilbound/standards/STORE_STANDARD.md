# Store and compliance standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01 ("match or exceed AAA studio standards"); written 2026-12-02 per the principal review. Release
managers at shipping studios treat store policy, licences and listing claims as a gate as hard as a crash. The per-release
checklist is `docs/sigilbound/store/READINESS.md`; console steps are `PLAY_CONSOLE.md`, the listing text `LISTING.md`, the
policy `PRIVACY.md`. **[gate]** marks a rule that blocks a store release (or a merge, where it says so); "(proposed)" marks a
rule that would change game behaviour or add a CI gate. Baseline: `audits/STORE_AUDIT.md`.

## 1. Play policy

- **Data safety matches behaviour.** The Data safety answers, PRIVACY.md and what the store build's code actually does
  agree, line by line. Any feature that reads, stores or sends data (network call, permission, SDK, clipboard, file) updates
  all three in the same PR. `Tests~/StoreBuildTests.cs` proves the store variant compiles no Friends, chat or server calls;
  CI compiles the `SB_STORE` variant on every push. **[gate: merge]**
- **No SDK we haven't read.** No analytics, ads, crash or billing SDK enters the store build without an owner decision and a
  Data safety update.
- **Permissions:** the store manifest asks only for what a shipped feature uses, each runtime permission is asked in context
  with a reason and works when refused, and no restricted permission (install packages, fine or background location, SMS,
  call log, all files) is present. Verified on the built AAB with `bundletool dump manifest`, not only from code. **[gate]**
- **Target API** within Play's yearly window (API 36 since 31 Aug 2026), pinned in `BuildScript.TargetSdk`, 64-bit only and
  16 KB page aligned (proposed: a Tests~ check on `TargetSdk` and the deadline date). **[gate]**
- **Age rating inputs:** the IARC answers in READINESS item 10 are re-checked whenever violence, fear, user interaction,
  location sharing, randomised rewards or purchases change; target audience stays 13+ unless the owner opts into Families.
- No self-updater, no sideload prompt, no account requirement in the store build (READINESS items 6, 9, 15). **[gate]**

## 2. Credits and licences

- Every shipped file (models, clips, textures, audio, fonts, code) has a credit row with source, author, licence and where
  it was checked; the in-game Licences page shows each credit and the full text of each licence used (CC0, MIT, Apache 2.0,
  OFL). `Tests~/CreditsTests.cs`; L007. **[gate: merge]**
- Only licences that allow commercial store distribution without per-copy terms; anything else (CC-BY-NC, "free for
  personal use", unknown) is refused at intake. Generated assets name the tool and its terms.
- Nothing imitates another game's characters, names, art or sound (pillar 5).

## 3. Listing truth

- Every claim on the listing (name, short and full description, screenshots, feature graphic, tags, "no ads / no
  purchases", counts such as heroes and chapters) is true of the build being uploaded, checked against the game the day of
  upload (L010). **[gate]**
- Screenshots are captured from the uploaded build, at a real phone shape, with no mock-ups or features the build lacks.
- What's New tells the truth: only changes in this build, nothing a tester can still see as broken (PERF_QA 6, L010).

## 4. Release checklist

- A store release ships only when every READINESS.md item is DONE or explicitly accepted by the owner, with its evidence
  re-checked against **this** build (not the build it was first reviewed on), plus the PERF_QA section 6 release rules. **[gate]**
- READINESS.md is re-dated and re-run for each release candidate; a stale "reviewed against build N" is itself a blocker.
