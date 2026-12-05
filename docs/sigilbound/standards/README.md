# Sigilbound standards (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01: "Update standards to match or exceed AAA studio standards. Apply standards to Sigilbound."
Every change to the game meets the standard for its area; the area's sessions and tools enforce it.

| Area | Standard | Measured by |
|---|---|---|
| Hero models | `docs/sigilbound/art/MODEL_STANDARD.md` (rules 1-8 and the AAA+ targets in section 9) | `unity/Tools~/models/model_audit.mjs`, front-and-back clip sweep |
| Animation and combat feel | `ANIMATION_STANDARD.md` | SBMOVE / SBPOSE lines, clip and timing tests, before/after GIFs |
| UI, UX and accessibility | `UI_STANDARD.md` (layout mechanics in `docs/sigilbound/art/UI_LAYOUT.md`) | UxRules tests at the display matrix, smoke phone passes |
| Performance, QA and release | `PERF_QA_STANDARD.md` | phone check, SBPERF / SBBUDGET, CI gates, in-house gate |
| Audio | `AUDIO_STANDARD.md` (mixer details in `docs/sigilbound/audio/MIXER.md`, the remaining work in `docs/sigilbound/audio/AUDIO_PLAN.md`) | BS.1770 tables in `unity/Tools~/audio/`, SfxLoudnessTests / SceneAudioTests / SummonAudioTests, phone-speaker clips, the owner's ear |

Rules every area shares:
- **Look at the real thing.** Judge in the real build, every frame or screen that changed (L004, L008).
- **Measure what can be measured** and gate on it; keep a written allowlist that only shrinks while an area is brought up.
- **Matched before/after** for every change; no visible gain means no change.
- **Never claim a fix** a tester can still see (L010).
