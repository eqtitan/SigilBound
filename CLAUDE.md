# Sigilbound - instructions for every Claude session

Mobile hero-collector RPG. The game is the Unity 6 project in `unity/` (URP, Android, built from code: no scenes or
prefabs committed). `public/game/`, `godot/`, `game3d/` and `mobile/` are older versions; don't start work there.

**How we work, the pillars and what needs the owner: `ORG.md`** (one page, read it first). You are the lead unless your
brief says otherwise: do the work yourself, and use the three helpers in `.claude/agents/` only for what they are for.

## Before you change something
- The rule file for the area loads by itself from `.claude/rules/` when you open its files. Follow it.
- Search past mistakes for what you are about to do: `node tools/release/lessons-find.mjs cape through legs` (prints the
  few best matches; `--show L250` for one in full; `--system ui --open` for what is still unsolved). Don't read
  `LESSONS.md` or `MAP.md` whole, they are far too long. If your plan repeats a known mistake, stop and say so.
- Meet the standard for the area: `docs/sigilbound/standards/README.md`.

## Always
- Before tests: `cd unity/Tools~/models && node prepare-models.mjs`. Push only when the LAST line of
  `cd unity/Tests~ && dotnet run -c Release` is "All checks passed." and CompileCheck has 0 errors (L001). Where the
  sandbox can't finish that run, say so, and CI `checks` on the exact commit is the gate; the owner can run
  `tools/run-gates.ps1`.
- Agents push their own branch only; the lead merges to main after owner approval (L014) (enforced by hook: no push to
  main, no force push; from the laptop-review worktree no commit of unity/Packages/manifest.json or ProjectVersion.txt, L092).
- Visual changes are proven in a real build, not only offline previews (L004). Dispatch once and wait (L005).
- One topic per pull request, named by what it fixes, never by a build number. Releases go through the `release-train` skill.
- Look before and after every visual step: `node tools/look/look.mjs home battle:03-2` (about a minute; `polish-look` skill).
- Hero work: load the `character-td` skill first; every frame, visual verdict (L008).
- Concept art and new models: the `art-pipeline` skill. Found or AI-generated FBX meshes enter `Assets/` only through
  `unity/Tools~/meshclean` (L424). Authoring formats (.fbx .blend .psd .tga ...) go through Git LFS (L418).
- Codex delivers art to `unity/Tools~/artgen/intake/<id>/`; Claude integrates it on its own branch (`AGENTS.md`).
- Credit generated assets in `public/game/models/CREDITS.md` (prepare-models copies it) (L007).
- Changelog lines start with new:/fix:/change:/balance: (L013).
- Never put keys, tokens or personal data in the repo or the brain (enforced by hook: staged diffs are scanned at commit).
- Give every subagent an output contract: summary shape, length cap, paths not file contents.
- The hooks live in `tools/hooks/guard.mjs`. They run warn-only for now (`--warn`, owner 2026-12-05): treat "WOULD BE
  BLOCKED" as a block. Don't work around one; fix the cause or ask (L224).

## When you finish
If a pull request needs the owner, add a `## Waiting on owner` heading to its description, with one line per decision and
your pick first. Remove a line once it is answered. The owner's daily check reads that heading.

Add a lesson only if something fooled a check, cost real time or will happen again (format: `docs/sigilbound/brain/README.md`).
First search for one to update. If it is a rule everybody in that area needs, put one line in the area's rule file and
drop a weaker line: a rule file stays under 30 lines. Report what you saw, what you guessed and what nobody checked.
