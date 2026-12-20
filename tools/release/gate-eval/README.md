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
Put the before and after table in the PR.

## Standing rule for trims (owner, 2026-12-05; L361)
**Every trimmed hero gets a by-eye back-and-head review in a real build before its trim ships.** Same tour on the
untrimmed and the trimmed build, back view, head and upper back at full size, judged by a reviewer who did not make the
trim. This stands until a scored check beats it here: no gate in use, and no candidate scored so far, sees trim damage
(tables below). A passing gate is not a reason to skip the review.

## The see-through check on trimmed models, 2026-12-05 (36 trim cases: 7 FAIL, 29 PASS; scored before the six Epics were added)
`solid_check.mjs` from the hero-solids branch (0627e2c3, not merged) was run on the prepared models themselves, untrimmed
and trimmed, 12 views each (front, back, four quarters, two battle views, sides, top, under). It reports the share of
the hero's picture where you look through the surface. Timed three times:
13 to 17 s for 29 heroes at 192 px. The first three rules were fixed before the scores were read; the back-view rule and
the threshold sweep came after, so they flatter the check.

| rule, on the 36 trim cases | catches | false alarms | unseen catches | unseen false alarms |
|---|---|---|---|---|
| its own gate on the trimmed model (worst view 0.3% or more) | 7 of 7 | 25 of 29 | 4 of 4 | 15 of 17 |
| worst view rises 0.10 points or more after the trim | 1 of 7 | 4 of 29 | 0 of 4 | 1 of 17 |
| any view rises 0.10 points or more | 3 of 7 | 10 of 29 | 2 of 4 | 4 of 17 |
| a back view rises 0.10 points or more | 3 of 7 | 5 of 29 | 2 of 4 | 1 of 17 |

At 512 px the last three rows read 0 of 7, 1 of 7 and 1 of 7. No threshold from 0.05 to 0.20 does better: the best
catches 6 of 7 with 18 of 29 false alarms.

What this says, plainly:
- **The 0.3% gate cannot be used on these heroes at all.** 25 of 29 clean models are over it untrimmed (Aurelia 5.9%,
  Ilsabet 4.3%, Ivo 3.3%), so it flags nearly everything, damaged or not.
- **The rise after a trim does not separate damaged from clean.** Wynn (hair visibly damaged) rises 0.02 points; Elowen
  and Hettie (clean) rise 0.2. Corvan and Dulcie rise 0.05. The rise also changes with picture size (Grimsby +0.29 at
  192 px, +0.04 at 512 px), so much of it is sampling noise.
- **Why:** the check counts places where a back face shows. Trim damage on a hair cap or a tunic back is mostly a
  dented, faceted or thinned shell that still faces the camera, so the count does not move.
- **Verdict: not adopted for trims** (worse than or mixed against today's gates on every rule). It may still be right
  for what it was built for, open hems on new models; that is not scored here.

## The cape-in-legs check (gear physics), 2026-12-05
`unity/Tools~/models/cape_legs.mjs --check` on claude/gear-capes (df3823e2, not merged here): plays every standing clip of
the 18 caped heroes with the game's spring solver and fails when cape cloth goes further into a thigh or calf collider
than the hero's accepted line (more than 10 extra vertex-frames, or 1 cm deeper). Scored on the cape settings a reviewer
judged, reproduced here with SB_RIG_SET. Run time 51 to 58 s for all 18; three runs on the shipped settings gave
identical output.

| reviewed setting (labels from gear physics' reviewers) | reviewer, cloth in the legs | check |
|---|---|---|
| try 1 (Gravity 2, wider hips/calves), Ottavia, real build 47547009207 | FAIL: thigh through the cape in Spear_Thrust | **flags** (4,720 against a line of 1,945) |
| recipe W (wide leg colliders), all 18, every clip opened | better on all 18 (FAIL on a tent, another fault) | passes all 18 |
| shipped settings, Wick, real build 47519730666 | PASS | passes |

- **Catches 1 of 1, false alarms 0 of 19.** One confirmed fault is very weak evidence of catching; the 19 clean cases
  are better evidence that it stays quiet.
- Try 1 also flags the other 17 heroes (every one over its line, kneel and slump). Those were never put in front of a
  reviewer on those settings, so they are not counted either way.
- **What it is:** a no-worse-than-today line. Today's lines accept cloth 3 to 8.5 cm inside the legs in hit poses on
  most caped heroes; a pass does not mean the capes are clear of the legs.
- **What it cannot see:** a tent (recipe W read 0 and failed review), lying clips (measured, not judged: a body lying
  on its cape always overlaps), and an outfit wider than the body collider (a knee pad or big boot). A lower number is
  not better by itself, so it can stop a regression but cannot choose settings.
- **Verdict:** a regression stop, not a scored gate; its PR stays stage:art.

**Second version, 2026-12-05 (claude/gear-skin-gate 74aa3e68, on top of #195).** "Inside" is now measured against each hero's
real leg skin (a bind-pose radius profile per thigh and calf; inside = more than 1 cm under it) instead of the thinner body
collider, and a tent number is added (the cape's spread over shoulder width, worst clip; over = line + 0.25). Lines re-written
from the shipped settings. Scored on the same reviewed settings; a case is a FAIL for any cape fault the reviewer named.

| reviewed setting | reviewer | old check | new check |
|---|---|---|---|
| try 1, Ottavia (real build) | FAIL: thigh through the cape | flags | flags (legs 37,476 against 14,503; tent 2.30 against 1.91) |
| recipe W, all 18 | FAIL on all 18: cape splayed into a tent (10 clear, 8 mild) | passes all 18 | **flags all 18** on the tent (2.40 to 3.16 against lines of 1.49 to 1.91) |
| shipped, Wick (real build) | PASS | passes | passes |

- **Catches 19 of 19 (old check 1 of 19), false alarms 0 of 1.** By the rule that is "better". The false-alarm side rests on a
  single reviewed clean case, so it says little about false alarms; three more shipped heroes (Kaija, Ottavia, Clemence) were
  reported "the same as shipped", which is a comparison, not a clean verdict, so they are not counted.
- Three runs on the shipped settings gave identical output; run time 69 to 78 s for 18 heroes (165 s on try 1).
- New limits: the skin profile is the median radius of the vertices each leg bone drives, so trousers or a skirt over the leg
  count as skin (cloth resting on them reads as outside) and a thin bare leg under a loose robe reads stricter. Lying clips are
  still not judged. It is still a no-worse-than-today line: the shipped lines accept a lot of cloth inside the legs (Ottavia
  14,503 vertex-frames, Ilsabet 11,342).
- Head f64ee183 stops judging each clip's first 10 steps (the preview cuts where the game crossfades); lines re-written,
  catches and false alarms unchanged per gear physics.
- **The shipped capes, judged by eye** (independent reviewer, offline preview, the worst frames the measure picked). These
  test the measure, not the gate: every shipped hero passes the gate by construction, because its line is its own number.
  - Cloth visibly through a leg: Clemence (Ult_DashStrike), Ottavia (Spear_Thrust, Ult_DashStrike), Aurelia (1-2 px sliver),
    Leofric (small hem notch). These ship as accepted faults inside their lines.
  - Clean: Kaija, Imogen, Hilde, Sprig, Dorian, Tallow, Dunstan, and every lying frame. Can't judge: Nocturne, Ilsabet, Aldric.
  - **The count does not predict what shows:** Kaija (8,038), Imogen (6,539) and Hilde (5,812) read high and look clean;
    Leofric reads 2 and shows a notch. The number ranks frames to look at and stops regressions; a high line is not a defect
    by itself, and a low one is not a clean bill.
  - Real build 47563134242, judged by eye: Wick, Stormbearer and Aldric are NOT CLEAN standing (a stiff fan of cape away
    from the body, not cloth in the legs), clean kneeling; slump clean in the real build. A stiff fan is a fault class the
    count does not measure (the tent number catches only wide splays). Gear-C's upright-only gravity cleared all three
    (run 47573480805, reviewer PASS).

## The "visible piece changed" check, 2026-12-05 (bands session's numbers, this set's labels)
From the trim team's root-cause work: render the untrimmed and the trimmed model with the same framing, and count 3x3
blocks where a different piece of the model is now in front AND the brightness changed by more than 35. It looks for a
layer underneath poking through, which is what the trim damage turned out to be. Flag rule (theirs, fixed before this
scoring): worst view of 10 blocks or more. The numbers are from their sweep of every hero at the old trims (shared notes,
trim-sheets/rootcause); they were not re-run here, so there is no run time yet, and it is not in the tool.

| cases | catches | false alarms |
|---|---|---|
| every trim case with a number (8 damaged, 21 clean heroes) | 7 of 8 | 9 of 21 |
| unseen cases only (reviewed from behind; 8 controls count as clean) | 5 of 6 | 4 of 21 |
| gates today, same unseen cases | 0 of 6 | 0 of 21 |

- **Catches:** Quill at 14.7k (64), Corvan (150), Grimsby (197), Ivo (81), Wynn (122), Rowan (82), Kaito (11, only just; with the layer lock Rowan drops to 3 and Kaito to 0).
  **Misses** Merrit (0: his damage shows in poses the sweep does not render). Dulcie has no number.
- **False alarms** on the unseen cases: Kasimir (365), Pernille (128), Juno (109: her veil holes are in both builds),
  Clover (34). On first-round cases: Hettie (441), Nerys (106), Agathe (84), Aurelia (49), Lyra (41). Several of those
  first-round heroes were only seen from the front, so some of these may be damage the eye missed, not false alarms.
- **Verdict by the rule: mixed** (more catches and more false alarms), so it is **not a gate**. It is the first check
  that sees this damage at all, and it names the frame to look at, so it is used as a **finder**: every hero it flags
  gets the by-eye back review first. The by-eye rule above stays the verdict.
- Kasimir (365) was re-reviewed at 3x and is clean in game. Offline it is one blob where a thin emblem piece sits a
  hair above his tabard and its edge shifts with the trim; it does not show in the real build. Filters the trim team
  tried to drop him (newly visible piece was hidden within 4 or 8 px) also drop Rowan and Kaito, so the plain check stays.
- **Later sets, same rule (worst view of 10 blocks or more):** Epics set 2: Rowan 82 and Kaito 11 flagged (both damaged),
  Thrain, Ottavia, Selene 0 (clean), Kasimir 365 (clean: false alarm). The last six Legendaries: Solenne 130 flagged (damaged,
  a 3x6 px sleeve fleck), Ondessa, Pyrrhus, Stormbearer, Ulfgar, Wick 0 (all clean). On these 12 heroes: 3 of 3 catches,
  1 of 9 false alarms. Still a finder; the by-eye review clears heroes.
- Next: run it in the tool on the game's own frames (more poses), and re-shoot the first-round flags after their lock re-trim.

## Score on 2026-12-05, fifth count (63 cases: 16 FAIL, 47 PASS)
33 cases were added from the second round of trim builds (21, then 6 Epics: Rowan and Kaito damaged, four clean,
then 6 Legendaries: Vaelith with a 2-pixel dot on her hair cap, five clean, then 6 Rares re-trimmed with the
layer lock: Wynn and Pike with new forearm patches, four clean),
after every threshold here was set, all with one fixed crop
rule (back view, head and upper back). They are the unseen test, and the tool prints them on their own.

| all 63 cases | judged | catches | false alarms | time |
|---|---|---|---|---|
| gates before 2026-12-05 (tear line with sunk +10) | 62 | 6 of 16 | 10 of 46 | under 1 ms |
| **gates today** (tear line with sunk +25, see-through 0.3%) | 62 | **4 of 16 (25%)** | **2 of 46 (4%)** | under 1 ms |
| candidate set | 63 | 9 of 16 | 2 of 47 | about 1 s |

| the 39 unseen cases | catches | false alarms |
|---|---|---|
| gates before 2026-12-05 | 2 of 9 | 4 of 30 |
| **gates today** | **0 of 9** | 0 of 30 |
| candidate set | 2 of 9 (Ivo; Pike with the lock, on a holes rise of exactly 10, which is noise) | 1 of 30 (Quill after his fix, on the holes rise) |

What this says, plainly:
- **The gates in use see none of the new trim damage** (Grimsby's back, Ivo's and Wynn's hair, Merrit's head band, Rowan's shoulder, Kaito's elbow).
  The last two are skin showing through a sleeve, found by eye on the Epics sheet; no check here flags either. Their
  tear numbers and hole counts are the same trimmed and untrimmed.
- **The candidate image checks do not hold on unseen cases:** 2 of 9 at the fixed crop (one by chance), so "mixed" against today's gates.
  Not adopted. (Run over whole frames at half size the dark-marks check did point at Grimsby and Ivo, which is how those
  two were found; at this crop it misses Grimsby. It is sensitive to scale and blind on dark cloth and on gold, orange
  and brown.) The next version must be scored on cases it has not seen: the Epics and Legendaries sets.
- **The sunk margin change is "mixed" on the larger set, not "better".** On the first 24 cases it kept every catch and
  dropped four false alarms. On the first 45 the old +10 margin also flagged Grimsby and Wynn (sunk up 16 and 12 points) and
  nine clean cases, among them Corvan and Abel as the same untrimmed model in two builds (up 18 and 13). So those two
  flags are sunk moving between builds, landing by chance on damaged heroes whose damage is in the hair and on the back.
  By the rule a mixed result is a person's decision; it is recorded here and in the test as it is.

## First count, 2026-12-05 (24 cases: 7 FAIL, 17 PASS)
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

## How the last trim faults were found (2026-12-05)
Kaito's elbow and Vaelith's 2-pixel dot were missed by the sheet maker's by-eye pass and found by the independent
reviewer. For Vaelith the reviewer lined up the two builds' frames with a program (each pixel compared against a 5x5
neighbourhood in the other build, so a few pixels of offset do not count), listed the spots that stay in place from
frame to frame, and looked at each by eye, over every frame of every clip. That aligned comparison is the next
candidate to score here, on the game's own frames; until it is scored it is a way to aim the by-eye review, not a gate.

## Adding a case
Add one whenever a reviewer finds a fault a gate passed, or passes a hero a gate stopped. Copy the numbers from the
build's `shots.log`, cut the crops from the build's frames (same frame name on both sides, same centre and size), name
the reviewer and the run in `source`. **Never change a label to suit a check, and never drop a case a check fails.**

## Limits
- The measurements are recorded, not re-measured: the tool scores the gates' decisions. Re-running `tear_check.mjs` and
  `solid_check.mjs` on the models themselves is the next step, and would give a real run time for those checks.
- 63 cases is a small set: one case moves a rate by 3 to 25 points. Treat a one-case gain as weak evidence.
- The first 24 cases' crops were aimed at the known damage, which flatters an image check. Round 2 uses one fixed crop
  for every hero; new cases should too.
- Only five cases carry see-through numbers in `cases.json`; the trim scoring above was run on the models directly and
  is recorded in this file, not in the tool.
