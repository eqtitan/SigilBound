# The project brain

Sigilbound's shared memory: every mistake we made, what really caused it, how we fixed it, and how we stop it
coming back - linked to each other and to the systems they touch.

**Before you start work:** the short rules for an area load from `.claude/rules/`. Then search, don't read everything:
`node tools/release/lessons-find.mjs cape through legs`. If a lesson says "always do X", do X. If you are about to do
something a lesson warns about, stop and say so. (`LESSONS.md` is over 900 KB; until 2026-12-22 the rule was to read every
lesson linked from `MAP.md`, about 80,000 tokens for hero models alone, so in practice nobody could.)

**When you finish:** add or update a lesson in `LESSONS.md` only for something that fooled a check, cost real time or will
happen again. Search first and update an existing one when it fits. One lesson is one mistake, under 2,000 characters.
- Link it: `Related:` other lesson ids, `Systems:` names from MAP.md, `Evidence:` commits, reports, files.
- Add it to the system rows in `MAP.md` (and the graph if it connects two systems); the tests check this.
- If everybody working in that area needs it, also put one line in the area's rule file and drop a weaker one.

Keep entries short and factual. Never put keys, tokens, emails or other secrets here.

**Entry format** (the tests check it - `unity/Tests~` BrainTests):

```
## L042 - Short title
- Status: solved | open | decision
- Systems: hero-models, ci
- Symptom: what we saw
- Cause: the real root cause (not the first guess)
- Fix: what fixed it (commit / file)
- Prevention: the test, guard, rule or checklist item that stops a repeat
- Related: L002, L016
- Evidence: commit abc1234, docs/sigilbound/qa/inhouse-....md
```
