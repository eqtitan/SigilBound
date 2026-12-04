# Work map (lanes)

Lanes own files; two lanes never touch the same file. Shared files (Changelog, PLAN, brain, ShotsMode clip
lists, STAGES.md) are edited by the Studio Director only, or merged by its rules (release-train skill).

| Lane | Owner | Owns | Now |
|---|---|---|---|
| A Release train | Studio Director | merges, `docs/sigilbound/STAGES.md`, stage board | stage 4 building (494); stages 5-10 approved |
| B Model quality | character-td (+ tear-detector session) | `unity/Tools~/models/heroes_hd/`, rig tools, model tours | PR #71 tear detector; stage 9 tool sweep after |
| C Retention | economy-designer + client-engineer | `docs/sigilbound/design/RETENTION*`, quest/login/market code, their UI | PR #75 (R1) finishing -> stage 10 |
| D Store readiness | store-legal (advisory) + Studio Director | `docs/sigilbound/store/`, credits files | #74 merged; next: Play policy + privacy check |
| E Studio setup | Studio Director | `ORG.md`, `KICKOFF.md`, `docs/sigilbound/studio/`, `.claude/agents/` | this PR |

Contracts fixed before fan-out: lesson ids reserved per stage; What's New newest-merged on top; ShotsMode
lists resolved by the merging PR; save format changes only with a migration test (full rigor).

Backlog lanes (not started): F **Balance sims in CI** (technical-director + client-engineer): a CI task that runs
`-- campaign 200`, `-- roles` and `-- titandmg` when Core balance files change (CLAUDE.md's sim rule runs nowhere
today; principal review 2026-12-02). G **Missing standards** (one page + baseline audit each): audio
(audio-designer), economy (economy-designer), save data (technical-director), store (store-legal).
