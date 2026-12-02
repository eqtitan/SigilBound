# Sigilbound kickoff (adapted, existing game)

Approved by the owner on 2026-12-02 ("Go"; principal: Fable high). This is the record of the approved
confirmation sheet. Later approved changes go at the bottom with a date.

Standing direction: `~/.claude/ORG.md` §8 applies. Project rules: `ORG.md`.

```
CONFIRMATION SHEET — Sigilbound (adapted kickoff, existing game)          draft 1 — APPROVED 2026-12-02

1. THE PROJECT
   Pitch (owner's words): "Create a Master Agent to help setup this as a AAA indie game developer along
     with what ever agents it needs to complete the tasks set by us. review current build out, I bring
     the ideas and your bring them to life and teach along the way, use AAA standards across all
     aspects of the build."
   Type: mobile game (Android hero-collector auto-battler)   Goal: sell — Google Play (pricing model open)
   Benchmark: RAID-class realism, side by side on the owner's Galaxy S26+ (compared, never copied)
   Done for now: the studio is installed and running stages 5-10 under the master agent, with
     why-notes per task and the first weekly lesson digest
   Not in this round: new game features, engine change, monetisation decision

2. HOW IT WILL BE BUILT
   Stack: Unity 6000.0.58f1 URP + C#, Node/Blender tools, GitHub Actions CI (unchanged: it ships)
   Master agent: "Studio Director" — the main session takes this role (.claude/agents/studio-director.md
     + ORG.md, loaded by CLAUDE.md). It turns the owner's idea into a brief, routes work to departments,
     runs gates and the release train, merges only with the owner's OK, and writes the why-notes.
   Art pipeline: art-pipeline skill (concept -> image-to-3D -> rig), art-director gate, character-td
     per-frame review
   Visual mood: the existing warm dark-fantasy ACES grade + element palette (kept as settings)
   Build, run, verify: prepare-models -> Tests~ (CI checks job, or tools/run-gates.ps1 from the owner's
     terminal) -> CompileCheck -> real build + smoke tour
   Test machine: Galaxy S26+ (High); Mid/Low tiers per PERF_QA_STANDARD
   Protected: main (merges only with OK), the release channel, the owner's Google/Play accounts, the keystore

3. PILLARS                                           Non-goals
   1. Readable at a glance                           - pay-to-win or paywalled power
   2. Every hero feels hand-made                     - real-time PvP
   3. Fights you can feel                            - copying another game's content
   4. Generous progression                           - desktop-first UI
   5. Original world

4. THE TEAM  (* = new)
   Principal: Fable, high effort (CONFIRMED). Trigger points only. Billing: may draw on usage credits.
   *Studio Director (Opus, main session) · *Creative Director (Opus, read-only, pillar gate)
   *Technical Director (Opus, read-only, architecture/save gate) · *Economy Designer (Sonnet)
   *Audio Director (Sonnet, audio gate) · *Store & Legal (Opus, read-only, legal gate)
   Kept and re-tiered: art-director (Opus, art gate), inhouse-tester (Opus, QA gate), character-td,
   technical-artist, unity-specialist, unity-shader-specialist, unity-ui-specialist, character-mechanics,
   performance-analyst, qa-tester, pmo (Sonnet).
   Running at once: master agent + 5.   Not hired yet: Live-ops (store launch), Localisation (2nd language)

5. LANES — A release train (stages 5-10) · B tear detector -> tool sweep · C retention R1
   · D store gates · E studio setup

6. PROCESS
   Rigor: standard; full for save data, economy, art pipeline, release.  Autonomy: guided.
   Gates: plan (Principal) · art · QA (inhouse GO) · legal · done (Principal)
   Needs the owner's OK every time: merges to main, release/store, pushes to main, spending, accounts, deleting
   Git: branches + PRs, gate-checked, merged in stages.  Usage ceiling: none (no unattended runs).
   Long runs: CI builds + smoke tour <= 2 h · balance sims <= 30 min · bakes/tool sweeps <= 1 h
   Teaching: why-note per task + weekly digest (docs/sigilbound/learn/)

7. FIRST SLICE — the studio setup PR; proof: a fresh Studio Director session plans stage 5 through
   departments and ends with a why-note.
```

## Kickoff answers (2026-12-02)
| Question | Answer |
|---|---|
| Benchmark | RAID-class realism |
| Teaching | why-note per task + weekly digest |
| Rigor | standard, full for save, economy, art pipeline, release |
| Autonomy | guided |
| Concurrency | master agent + 5 |
| Long runs | CI builds + sims + bakes |
| Principal | Fable high |

## Approved changes
- 2026-12-02 principal review (ITERATE) -> owner approved 4 changes: (1) client-engineer replaces
  unity-specialist and unity-ui-specialist; pmo retired; qa-tester, unity-shader-specialist, performance-analyst back to
  templates. (2) Audio becomes audio-designer, an IC with measured checks; the owner's ear is a phone-check item.
  (3) Stages are built and gated as a candidate on a stage branch before merging; CI checks on the exact commit is the
  merge gate. (4) Sharper pillar proofs (ORG.md §3) and a capstone. Also: one lead session; dated exceptions in ORG.md §8;
  why-notes saved to docs/sigilbound/learn/notes.md; each new director writes its area standard first.
