# Gate eval: scoring the hero gates on real cases

Owner decision 2026-12-05 (autonomy ladder, "show it and climb"): a gate is trusted by its score on real cases, not by
its description. `cases.json` holds labelled real cases; `node tools/release/gate-eval.mjs` runs every check over them
and reports catches, false alarms and run time.

## The rule
Every change to a gate threshold or a new check is scored here **three times** (the tool times three runs itself; run
it three times when a check has any randomness) and kept **only if the score improves**:
- **better**: more catches with no more false alarms, or fewer false alarms with no fewer catches. Keep it.
- **trade**: better on the cases, but at least twice the run time and a second or more slower. Report it; a person decides.
- **same / worse / mixed**: do not ship it as a gate. A mixed result (more catches and more false alarms) needs more cases.
Put the before and after table in the PR, and this block (the label workflow reads it):

```
gate-eval before: catches 4/7, false alarms 6/16
gate-eval after: catches 4/7, false alarms 2/16
gate-eval verdict: better (3 runs)
```

**Owner decision 2026-12-05: a scored gate change is not art.** The gates' code sits under `Core/Rig`, which the stage
labels count as art by its folder. A PR that changes a gate file (`GATE_FILES` in `tools/release/stage-labels.mjs`:
`Core/Rig/TearCheck.cs`) is labelled `stage:auto-ok` for that file only when its description carries the block, the block
shows "better" by the rule above, and its "after" line equals what `gate-eval.mjs` measures on the PR's own copy
("gates today"). Without that it stays `stage:art` and waits for the owner. The "before" line is the author's claim:
measure it on main. Anything else the PR changes is labelled as usual.

## Score on 2026-12-05 (24 cases: 7 FAIL, 17 PASS)
| | judged | catches | false alarms | time |
|---|---|---|---|---|
| gates before 2026-12-05 (tear line with sunk +10) | 23 | 4 of 7 (57%) | 6 of 16 (38%) | under 1 ms |
| tear-line (CI gate today, sunk +25) | 18 | 1 of 4 | 1 of 14 | under 1 ms |
| see-through at 0.3% (P1 gate today) | 5 | 3 of 3 | 1 of 2 | under 1 ms |
| **gates today** | 23 | **4 of 7 (57%)** | **2 of 16 (13%)** | under 1 ms |
| candidate set | 24 | 7 of 7 | 1 of 17 | about 0.3 s |

What the gates today miss: Quill's and Corvan's marks and Dulcie's apron (the triangle trims). What they stop by
mistake: Ivo's lunge (a reviewer passed it) and Agathe at the 0.3% see-through line.

**First change made by the rule (2026-12-05): the tear line's `sunk` margin went from +10 to +25.** Scored three times:
same 4 catches, false alarms 6 to 2. At +10 the gate stopped Pernille, Clover and Juno (sunk rose 11 to 18 after their
trim, nothing to see) and Quill between two builds of the same model (sunk 10 to 26). Dropping `sunk` altogether scores
the same on this set, but the set has no hero that newly lies under the floor (L046, L125: those read 60 to 100), and
+25 still stops that. When such a case turns up, add it.

The candidate set is **not adopted by this file**. Its two image checks had their thresholds set on these same crops, so
its score here is the best case. It has to hold on cases it has not seen (the second round of trim builds) before any
of it becomes a gate.

## What a case is
One real event with a verdict from a reviewer (or two builds of the same model, which must pass):
- `label`: `FAIL` (a real fault a reviewer confirmed) or `PASS`; `source` says who judged it and on what; `confidence`.
- `before` / `after`: the tear measures (`SBTEAR-HERO` line of a real build, or the accepted line in `tear_baseline.txt`).
- `solid`: the P1 Solids numbers where they exist (`solid_check.mjs`, on the hero-solids branch).
- `frames`: a 240 px crop of the same body area before and after, for image checks (the JPEGs live in
  `docs/sigilbound/qa/evidence/gate-eval/`).
- `shipped: true`: a model with a fault and no before/after (the tear line records it as it ships, so the tear check
  cannot judge it); `imageOnly: true`: a second crop of a hero that already has a case.

## Adding a case
Add one whenever a reviewer finds a fault a gate passed, or passes a hero a gate stopped. Copy the numbers from the
build's `shots.log`, cut the crops from the build's frames (same frame name on both sides, same centre and size), name
the reviewer and the run in `source`. **Never change a label to suit a check, and never drop a case a check fails.**

## Limits
- The measurements are recorded, not re-measured: the tool scores the gates' decisions. Re-running `tear_check.mjs` and
  `solid_check.mjs` on the models themselves is the next step, and would give a real run time for those checks.
- 24 cases is a small set: one case moves a rate by 6 to 25 points. Treat a one-case gain as weak evidence.
- Only five cases have see-through numbers.
