# Game template: the way we work, without the game

Everything here is what earned its place on Sigilbound, with Sigilbound taken out. It works for any engine.

## Start a new game
```
node tools/game-template/new-game.mjs ../my-next-game --name "My Next Game" --engine "Unity 6"
```
Then make a repository from that folder, open Claude in it and say: **"Read START.md and kick this off."** Claude asks a
handful of questions, fills in the blanks and proposes the first playable slice.

## What you get
| File | Why |
|---|---|
| `START.md` | the kickoff questions; deleted when answered |
| `CLAUDE.md`, `AGENTS.md`, `ORG.md` | one page each: rules, rules for other AI tools, who does what and what needs you |
| `.claude/agents/` | two helpers: `reviewer` (fresh eyes) and `tester` (goes through a build) |
| `.claude/rules/` | short rules per area that load by themselves; already hold the lessons any game needs |
| `docs/` | standards, decisions, builds and lessons, each one file |
| `tools/`, `.github/` | lesson search, a guard against pushes to main and leaked keys, checks on every pull request |

## What Sigilbound taught us
1. **One lead, few helpers.** Twelve roles were set up. In the commits and lessons only the character specialist
   left a steady trail; the tester wrote nine reports; most of the others were never mentioned.
2. **Rules must be short enough to be read.** "Read every lesson first" grew to 80,000 tokens for one area, more than
   anyone can use. Search them, and promote the few that matter into a rule file.
3. **A rule that matters is a script,** not a sentence.
4. **Small and finished beats big and waiting.** One hero per pull request, shown in a real-build video, merged the same day.
   Dozens of older, overlapping art requests were still open weeks later.
5. **Only the real build counts.** Previews lied again and again.
6. **Prove one before making fifty.** One hero, one arena, one fight at final quality, then the rest.

7. **Many sessions at once run out of usage together,** and leave half-finished work behind. Run two or three, and finish.

## Worth copying by hand when it fits
From this repository, for a Unity game with 3D characters: `unity/Tools~/meshclean` (mesh cleanup),
`unity/Tools~/blenderforge` with the `character-td` agent and skill (rigging, cloth, tear checks), the `art-pipeline`
skill, `tools/release/` (merge labels, automatic rollback, review videos) and the `release-train` skill. They still have
Sigilbound's paths in them, so bring one over when the new game needs it, not before.

`files/` holds the template: `dot-` becomes `.`, `.tmpl` is dropped, `{{GAME}}`, `{{ENGINE}}` and `{{DATE}}` are filled in.
The lesson search is copied from `tools/release/`, so there is one source for it.
