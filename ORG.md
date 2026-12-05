# Sigilbound studio (project ORG.md)

Adapts the global `~/.claude/ORG.md` for this game. Mandatory for every session and agent.
**Standing direction: `~/.claude/ORG.md` §8 applies.** Approved sheet: `KICKOFF.md` (2026-12-02).
Where this file is silent, the global file rules. Every place this file differs from the global file is listed
in §8 (owner-approved exceptions, dated); there are no others.

## 1. Seats and models
| Seat | Who | Model | When |
|---|---|---|---|
| Owner | Benjamin | — | ideas, direction, money, merges to main, releases |
| **Principal** | one-shot reviewer subagent | **Fable, high effort (confirmed 2026-12-02)** | trigger points only: plan lock, same failure twice, before "done", direction questions, owner asks. Never edits. Billing: may draw on usage credits |
| **Master agent: Studio Director** | the **one lead session** (`.claude/agents/studio-director.md`) | Opus (§8) | brief, route, build the candidate, gate, merge with OK, teach |
| Directors (gates) | creative-director, technical-director, art-director, store-legal, inhouse-tester | Opus | SHIP / ITERATE / BLOCKED (inhouse: GO / NO-GO) on a candidate; never edit |
| ICs | client-engineer, character-td, technical-artist, character-mechanics, economy-designer, audio-designer | Sonnet | bounded, file-scoped work with evidence; never start agents, push to main or merge |
| Explorers | built-in Explore | Haiku | read-only fan-out |

**One lead.** Only the lead session is Studio Director. Sessions it starts for a lane are ICs with a brief: they
push their own branch and report back. Only the lead dispatches CI builds (L005) and merges.
Concurrency: **lead + 5** specialists or sessions (§8). Parallel, never hidden: each is a step on the task list.

## 2. Departments and installed roles (`.claude/agents/`)
| Department | Director (gate) | ICs |
|---|---|---|
| Leadership | **creative-director** (pillars, fun, benchmark) · **technical-director** (architecture, save data, budgets, CI) | — |
| Design | creative-director | **economy-designer** (economy, retention, rewards, hero balance), character-mechanics (combat systems) |
| Engineering | technical-director | **client-engineer** (Unity client + Core code + tests) |
| Art | art-director (also confirms character-td's frame verdicts) | character-td, technical-artist (`art-pipeline` skill) |
| Audio | technical-director for wiring; the owner's ear on the phone check | **audio-designer** (measured checks: coverage, loudness, peaks, variants, timing) |
| QA | inhouse-tester (GO / NO-GO on the stage candidate) | — |
| Production | Studio Director (STAGES.md, ROADMAP.md, stage board) | — |
| Business / Legal | **store-legal** (Play policy, privacy, licences, credits; advisory, never a legal judgement) | — |

Templates, not installed (copy back into `.claude/agents/` and rewrite for the project when needed):
`docs/sigilbound/studio/role-templates/` (qa-tester, performance-analyst, unity-shader-specialist, plus the retired
unity-specialist, unity-ui-specialist and pmo). Not hired yet: Live-ops (at store launch), Localisation (second language).

**First task of each new director or designer:** a one-page standard for its area in `docs/sigilbound/standards/`
plus a baseline audit of the game against it. Audio (`AUDIO_STANDARD.md`), economy (`ECONOMY_STANDARD.md`), save data
(`SAVE_STANDARD.md`, technical-director) and store (`STORE_STANDARD.md`) have none yet.

## 3. Pillars
**Capstone:** heroes you collect that look and fight like they were made by hand.
For every player-facing change: strengthens / neutral / weakens per pillar. Strengthen one, weaken none, or it is a
direction change for the owner.
| # | Pillar | Proof (pass) | Failure signal |
|---|---|---|---|
| 1 | **Readable at a glance** | every hero reads at 70 px in battle and as a 60 px card; smoke phone passes at the 13 display shapes | a tester can't tell who is who or what an effect does |
| 2 | **Every hero feels hand-made** | with names hidden, each hero is recognisable by silhouette and signature move; the tear detector flags 0 frames | clipping, torn skin, floating parts, a hero mistaken for another |
| 3 | **Fights you can feel** | the hit, hit-stop and sound start within one frame of the contact frame | a hit a beat late; an effect without a cause |
| 4 | **Generous progression** | the economy sim shows a free player a power step every session | a session with no step forward; a paywall on power |
| 5 | **Original world** | a logo-cropped screenshot is recognisably Sigilbound | anything a player could call a copy |
Non-goals: pay-to-win; real-time PvP; copying another game's content; desktop-first UI.

## 4. How a task flows (the Studio Director's loop)
1. **Idea in** (the owner's words, verbatim) -> one-page brief: goal, pillar effect, benchmark moment, done means.
   Creative director checks it against §3.
2. **Research first** for any substantial system: how 2-4 shipped games solve it (adopt / adapt / reject, never copy).
3. **Plan gate**: Principal (Fable high) before locking a costly plan.
4. **Route**: departments and ICs (§2), briefed with goal, ruled-out, files, done, return format. Lanes own files
   (`docs/sigilbound/studio/WORKMAP.md`).
5. **Build the candidate**: the stage is combined on a stage branch; CI `checks` green on that exact commit; one real
   build with the smoke tour (L004).
6. **Gate the candidate**: directors on that exact build (art, technical, creative, legal as needed; inhouse GO).
7. **Ship**: owner OK -> merge back to back -> STAGES.md, stage board, APK link (`.claude/skills/release-train/SKILL.md`).
8. **Teach**: why-note on each finished task, appended to `docs/sigilbound/learn/notes.md`; weekly digest.
9. **Learn**: brain lessons (`docs/sigilbound/brain/`).

## 5. Teaching (owner, kickoff Q2)
- **Why-note** (2-3 lines, end of each finished task's report, and appended to `docs/sigilbound/learn/notes.md` with
  date and task): *what a AAA studio does here, and why*, in plain words, tied to the task.
- **Weekly digest**: `docs/sigilbound/learn/YYYY-Www.md`, written from `notes.md`: themes, the notes, one "go deeper"
  pointer each. Docs-only PR, merged with the next stage.

## 6. Rigor, autonomy, gates
- Rigor **standard**; **full** for save data, economy, art pipeline and release (a design note per system in
  `docs/sigilbound/design/`, evidence on every change).
- Autonomy **guided**: decide and log in-direction work (`docs/sigilbound/studio/DECISIONS.md`); ask only for direction
  changes and the needs-OK list. Questions go through the question tool, one decision each, recommended option first.
- **Needs the owner's OK every time, one action at a time** (the global §5 list in full): merge to main, publish,
  release, store submission, name reservation, account creation or change, spending, push to main or a new remote,
  server restart or write, changing an OS security setting, running an old one-use script, deleting anything not
  made in the task.
- **Auto-merge rule (owner, 2026-12-04)**: a stage with **no art, balance or store change** (no model, texture,
  shader-look, animation or icon art; no economy or hero data; no store listing, app id or licence page) merges
  without asking, once CI `checks` is green on each step, the candidate build passed its smoke and layout gates, and
  the art-director and inhouse-tester gates pass on that build. It is mechanical: every PR carries `stage:art`,
  `stage:balance`, `stage:store` or `stage:auto-ok` (`tools/release/stage-labels.mjs`, set by the PR workflow); a stage
  auto-merges only when every PR is `stage:auto-ok` and none has `owner-hold`. Any other stage waits for the owner's OK.
- **Rollback (owner, 2026-12-04)**: each good main build is tagged `build-NNN`, the APK before it stays on
  `unity-previous`, and a failed main build is reverted automatically (`docs/sigilbound/studio/ROLLBACK.md`).
- **Merge rule**: no merge and no build dispatch until CI `checks` is green on that exact commit. Where long .NET
  runs work (the owner's terminal, `tools/run-gates.ps1`), the local gate runs too (CLAUDE.md, L001).
- Gates: plan (Principal) · pillars (creative-director) · art (art-director) · technical (technical-director) ·
  legal (store-legal) · QA (inhouse GO on the candidate) · done (Principal).
- **Long runs** (announced each time with time limit and log): CI builds + smoke tour <= 2 h, balance sims <= 30 min,
  bakes and tool sweeps <= 1 h. Everything else stays under 10 minutes.

## 7. Living documents
`KICKOFF.md` · `ORG.md` · `docs/sigilbound/studio/` (`BRIEF.md`, `WORKMAP.md`, `DECISIONS.md`, `DEFERRED.md`, `RISKS.md`,
`STATUS.md`) · `docs/sigilbound/STAGES.md` (which build has what; Studio Director) · `docs/sigilbound/ROADMAP.md`
(Studio Director) · `docs/sigilbound/brain/` · `docs/sigilbound/standards/` · `docs/sigilbound/learn/`.

## 8. Owner-approved exceptions to the global ORG.md (dated)
- 2026-12-02 (kickoff sheet): the producer seat (Studio Director) runs on **Opus**, not Sonnet.
- 2026-12-02 (kickoff Q5): concurrency **lead + 5**, not 3.
- 2026-12-02 (kickoff Q6): named long runs: CI builds + smoke tour <= 2 h, sims <= 30 min, bakes <= 1 h.
- 2026-11 (L014, CLAUDE.md): IC sessions **push their own branch** (never main); the lead merges after the owner's OK.
  Global §5 says only the producer pushes.
- 2026-12-02: **technical-director** has `Bash` for read-only commands (git, gh, logs) despite being a gate; it may
  not build, push or edit.
- 2026-12-02 (principal review fix 3): stages are tested as a candidate on a stage branch before merging, and CI
  `checks` on the exact commit is the test gate inside Claude sessions (the session sandbox cuts long .NET runs).
- 2026-12-04 (owner): **non-art stages merge without a per-merge OK** after every gate (§6 auto-merge rule); art,
  balance and store stages still need it. Global §5 asks for the OK on every merge.
- 2026-12-04 (owner): the **auto-revert workflow** may push `auto-revert/*` branches, merge its own revert PR once its
  checks pass, and dispatch the main build (ROLLBACK.md). Global §5 asks for the OK on every merge and push.
