# How we work on Sigilbound

One page, stands on its own: nothing outside this repo is needed (the owner's global `~/.claude/ORG.md` does not add
rules here). Rewritten 2026-12-22 from a 12-role studio to one lead and three helpers; why is in
`docs/sigilbound/studio/DECISIONS.md`.

## 1. Who
| Who | Does |
|---|---|
| **Owner** | Ideas, taste, money. Picks concepts, approves looks, says yes to merges and releases. |
| **Lead** (the session you are talking to) | Plans, builds, proves and ships one thing at a time. Writes the code itself. |
| **reviewer** (helper, read-only) | Looks at the finished candidate with fresh eyes: look, player, code, store. |
| **character-td** (helper) | Hero models in motion: rigs, cloth, tearing, faces. |
| **inhouse-tester** (helper) | Goes through a build before testers get it: GO or NO-GO. |
| **ChatGPT Codex** | Code, tools and art drops from a written brief, on its own branch (`AGENTS.md`). |

Knowledge about an area lives in its standard and its rule file, not in a job title. If a helper is missing, write a
better brief. Add a fourth one only after the same brief has been needed three times.

## 2. How a task flows
1. **One thing.** Restate the owner's words, which pillar it strengthens, and what "done" looks like on the phone.
2. **Look first.** Find the real cause or the real gap in a real build. For a large new system, see how 2-4 shipped games
   solve it. Never copy.
3. **Taste early.** If it changes the look, get the owner's pick on a concept or mock-up before building.
4. **Build** on one branch, one topic, one hero or one screen, so it can ship alone.
5. **Prove.** Green CI `checks` on that exact commit, and for anything visible one real build with frames or video (L004).
6. **Fresh eyes.** `reviewer` once on the finished candidate. Fix, then show the owner.
7. **Ship.** The owner's yes, merge, check the build published, update `docs/sigilbound/STAGES.md`.
8. **Learn.** One lesson if something fooled us. End the report with two plain lines on what a big studio does here and why.

**Finish before starting.** When more than five pull requests wait for the owner, the next job is to combine, finish or
propose closing old ones, unless the owner asked for something specific.

**Clean up after yourself.** Test builds run from the pull request's own branch. When it merges or closes, its branch goes too.

If the same fix fails twice, stop, get a fresh `reviewer` read on the approach, and change the approach.

## 3. Pillars
**Capstone:** heroes you collect that look and fight like they were made by hand. Benchmark: RAID-class realism, side by
side on the owner's Galaxy S26+, compared and never copied.
Every player-facing change strengthens one pillar and weakens none, or it is a direction change for the owner.

| # | Pillar | Proof (pass) | Failure signal |
|---|---|---|---|
| 1 | **Readable at a glance** | every hero reads at 70 px in battle and as a 60 px card; smoke phone passes at every display shape | a tester can't tell who is who or what an effect does |
| 2 | **Every hero feels hand-made** | with names hidden, each hero is recognisable by silhouette and signature move; the tear detector flags 0 frames | clipping, torn skin, floating parts, a hero mistaken for another |
| 3 | **Fights you can feel** | the hit, hit-stop and sound start within one frame of the contact frame | a hit a beat late; an effect without a cause |
| 4 | **Generous progression** | the economy sim shows a free player a power step every session | a session with no step forward; a paywall on power |
| 5 | **Original world** | a logo-cropped screenshot is recognisably Sigilbound | anything a player could call a copy |

Non-goals: pay-to-win; real-time PvP; copying another game's content; desktop-first UI.

## 4. Working in parallel
Two sessions never edit the same files. Check open pull requests first and build on that branch if one overlaps. Only one
session (the "Release Captain") merges and dispatches builds at a time (L005). A helper gets the goal, what is ruled out, the files, what done
means and the shape of the answer.

**Usage is a budget.** Sessions have stopped halfway on usage limits, the release train included. So: one lead and at most
two other sessions at once, each on something the owner is waiting for. End a session when its pull request is merged or
parked. Start a helper when its answer will change what we do, not by habit. Release when something is ready, not by the
clock, and keep enough usage back to finish a release once it starts.

**Sessions started before 2026-12-22** keep working on their own branch as briefed. After they bring main in: removed
roles are covered by `reviewer`, and the hero log goes in `.claude/skills/character-td/log.md`.

## 5. Where things are written
| Question | File |
|---|---|
| What are the rules? | `CLAUDE.md`, then the rule file for the area (`.claude/rules/`, loads by itself) |
| How good is good enough? | `docs/sigilbound/standards/README.md` |
| Have we hit this before? | `node tools/release/lessons-find.mjs <words>` |
| Which build has what, what is next? | `docs/sigilbound/STAGES.md` |
| What did the owner decide? | `docs/sigilbound/studio/DECISIONS.md` |
| How do builds, proofs and rollback run? | `docs/sigilbound/studio/PROOFS.md`, `ROLLBACK.md`, the `release-train` skill |

`docs/sigilbound/PLAN.md` and `ROADMAP.md` are history. Status is the open pull requests, not a status file.

## 6. What needs the owner
**Decide and log:** anything inside the agreed direction that can be undone.

**Ask every time, one decision per question, your pick first:** art direction and concepts, a changed look, balance,
store and privacy, money, accounts, releases, a new pillar or non-goal, deleting anything the task didn't make.

**Merges (owner, 2026-12-04):**
- Every pull request carries `stage:art`, `stage:balance`, `stage:store` or `stage:auto-ok`, set from its files by
  `tools/release/stage-labels.mjs`.
- `stage:auto-ok` without `owner-hold` merges without asking once CI `checks` is green on each step, the candidate build
  passed its smoke and layout gates, and `reviewer` (look) says SHIP and `inhouse-tester` says GO on that build.
- Everything else waits for the owner's yes. Every `codex/` pull request waits too.
- No merge and no build dispatch until `checks` is green on that exact commit. A failed main build is reverted
  automatically (`docs/sigilbound/studio/ROLLBACK.md`).

**Long runs**, announced with a time limit: CI build and tour 2 h, balance sims 30 min, bakes and sweeps 1 h.

## 7. Open questions for the owner
- How the game makes money. Until decided: free to play, nothing paid designed in.
- A second language. Until decided: English only.
