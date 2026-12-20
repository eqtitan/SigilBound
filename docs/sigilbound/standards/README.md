# Sigilbound standards (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01: "Update standards to match or exceed AAA studio standards. Apply standards to Sigilbound."
Every change to the game meets the standard for its area; the area's sessions and tools enforce it.

| Area | Standard | Measured by |
|---|---|---|
| Hero models | `docs/sigilbound/art/MODEL_STANDARD.md` (rules 1-8 and the AAA+ targets in section 9) | `unity/Tools~/models/model_audit.mjs`, front-and-back clip sweep |
| Animation and combat feel | `ANIMATION_STANDARD.md` | SBMOVE / SBPOSE lines, clip and timing tests, before/after GIFs |
| UI, UX and accessibility | `UI_STANDARD.md` (layout mechanics in `docs/sigilbound/art/UI_LAYOUT.md`; the painted look in `UI_STYLE_GUIDE.md`) | UxRules tests at the display matrix, smoke phone passes |
| Accessibility audit and localization readiness | `ACCESSIBILITY_AND_L10N.md` (audit 2026-12-05, string table `Core/Loc.cs`, owner options O1-O7) | AccessibilityTests, L10nTests (pseudo-language, German-length and literal ratchets), SBFIT lines |
| Performance, QA and release | `PERF_QA_STANDARD.md`, numbers and gates in `PERF_BUDGETS.md` | phone check, SBPERF / SBBUDGET (SBOVER gate), CI gates, in-house gate |
| Audio | `AUDIO_STANDARD.md` (baseline `audits/AUDIO_AUDIT.md`; mixer `docs/sigilbound/audio/MIXER.md`, the remaining work `docs/sigilbound/audio/AUDIO_PLAN.md`) | SoundTests (coverage), SfxLoudnessTests / SceneAudioTests / SummonAudioTests (measured tables in `unity/Tools~/audio/`), phone-speaker clips, `audits/loudness.py` or ffmpeg `ebur128` per bus (LUFS, dBTP), impact-event timing, the owner's ear in the phone check |
| Found / AI-generated static meshes (FBX into `Assets/`) | `unity/Tools~/meshclean/README.md` (the standard, rules 1-9) | `clean_mesh.py` report (non-manifold counts, tris before/after, flagged exit code 3), `selftest.py`, `CleanedMeshPostprocessor` import rules |
| Economy | `ECONOMY_STANDARD.md` (baseline `audits/ECONOMY_AUDIT.md`) | `docs/sigilbound/design/retention-econ.mjs` (pace, power step per session), `-- campaign`, `-- roles`, `-- titandmg` per change type |
| Save data | `SAVE_STANDARD.md` (baseline `audits/SAVE_AUDIT.md`) | SaveFixtureTests over every real-build fixture, SaveSafetyTests, ReleaseTests web save |
| Store and compliance | `STORE_STANDARD.md` (baseline `audits/STORE_AUDIT.md`) | `docs/sigilbound/store/READINESS.md` per release candidate, StoreBuildTests, CreditsTests, `bundletool dump manifest` on the AAB |

Rules every area shares:
- **Look at the real thing.** Judge in the real build, every frame or screen that changed (L004, L008).
- **Measure what can be measured** and gate on it; keep a written allowlist that only shrinks while an area is brought up.
- **Matched before/after** for every change; no visible gain means no change.
- **Never claim a fix** a tester can still see (L010).
- **Score a gate before changing it.** A new check or threshold for the hero gates is run on the labelled real cases
  (`node tools/release/gate-eval.mjs`, `tools/release/gate-eval/README.md`) three times and kept only if it catches more
  with no more false alarms, or the reverse (L217).
