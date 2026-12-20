# Sigilbound - instructions for every Claude session and agent

**Studio (mandatory):** run all non-trivial work through `ORG.md`, which adapts the global `~/.claude/ORG.md`
(approved sheet: `KICKOFF.md`). The one **lead** session takes the **Studio Director** role (`.claude/agents/studio-director.md`): brief, route to
departments, gate the stage candidate, ship in stages, end each finished task with a why-note. Lane sessions are ICs.

## The project brain (read first, write last)
`docs/sigilbound/brain/` is the shared memory of mistakes and solutions.
1. **Before starting:** read `docs/sigilbound/brain/MAP.md`, then every lesson in `LESSONS.md` linked from the
   systems you will touch. Follow their Prevention rules. If your plan repeats a known mistake, stop and say so.
2. **When finishing or blocked:** add or update lessons (format in `brain/README.md`) for anything that broke,
   fooled a check, cost time or surprised you; link them (Related, Systems, Evidence) and update MAP.md.
   Mention the lesson ids you added in your final report.

## Standing rules (each comes from a lesson)
- Every change meets the AAA standard for its area: `docs/sigilbound/standards/README.md` (models, animation, UI, performance/QA; owner decision 2026-12-01).
- Before tests: `cd unity/Tools~/models && node prepare-models.mjs`. Push only when the LAST line of
  `cd unity/Tests~ && dotnet run -c Release` is "All checks passed." and CompileCheck has 0 errors (L001). (A push
  without a passing full run on that commit or its parent is warned by hook.)
- Agents push their own branch only; the lead merges to main after owner approval (L014) (enforced by hook: no push to
  main, no force push; from the laptop-review worktree no commit of unity/Packages/manifest.json or ProjectVersion.txt, L092). No merge and no build
  dispatch until CI `checks` is green on that exact commit. Inside a Claude session long .NET runs are cut off by the
  sandbox, so CI `checks` is the gate there; the owner can run `tools/run-gates.ps1` locally.
- Merges go in stages (`.claude/skills/release-train/SKILL.md`): a few PRs per stage, one APK per stage, and `docs/sigilbound/STAGES.md` says which build has what. Name work by what it fixes, never by an old build number.
- Visual changes are proven in a real build (workflow_dispatch + smoke artifact), not only offline previews (L004).
  Dispatch once and wait - the CI queue keeps one pending run (L005).
- ChatGPT Codex also contributes (`AGENTS.md`, `docs/sigilbound/studio/CODEX_WORKFLOW.md`): its art arrives in
  `unity/Tools~/artgen/intake/<id>/` (checked by `tools/intake/check-intake.mjs`); Claude integrates it on its own branch and
  proves it in a build. Authoring formats (.fbx .blend .psd .tga ...) go through Git LFS; game formats stay plain git (L418).
- Found or AI-generated meshes enter `Assets/` only through `unity/Tools~/meshclean` (raw_assets -> clean_mesh.py ->
  `unity/Assets/Models/Cleaned/`), with zero unflagged non-manifold geometry; standard in its README and AGENTS.md (L424).
- Credit generated assets in `public/game/models/CREDITS.md` (prepare-models copies it) (L007).
- Hero motion work follows `.claude/agents/character-td.md`: load `.claude/skills/character-td/SKILL.md` first and append to it last; every frame, visual verdict (L008).
- Every hero gets the physics standard (body colliders + classified spring chains) as part of rigging (L039).
- Balance sims run in CI: the `sims` job runs `-- campaign 200`, `-- roles` and `-- titandmg` on every PR touching a `+` path of
  `unity/Tests~/fixtures/balance-paths.txt` (combat, roster, enemy pools, speed, curves, economy) and fails outside the SimGate bands;
  read its before/after table in the job summary. Classify new Core files there (L006, L020, L090, L168).
- Changelog lines start with new:/fix:/change:/balance:; check PLAN step numbers after merges (L013).
- Never put keys, tokens or personal data in the repo or the brain (enforced by hook: staged diffs are scanned at commit).
- Give every subagent an output contract: summary shape, length cap, paths not file contents.
- The hooks live in `tools/hooks/guard.mjs` (wired in `.claude/settings.json`, tested by `tools/hooks/guard.test.mjs`). A block names
  its rule and lesson; don't work around one, fix the cause or ask the lead (L224). For now they run warn-only (`--warn`, owner
  2026-12-05): a would-be block prints "WOULD BE BLOCKED" and is logged to `tools/hooks/warnings.log`; treat it as a block anyway.
  Enforcing is one flag away: drop `--warn` from the hook command.
