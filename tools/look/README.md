# The fast look: your change in the real game, in about a minute

    node tools/look/look.mjs home heroes battle:03-2 --out /tmp/look

It takes a released Linux player, compiles this branch's `Core` and `Client` into a throwaway copy of it (about 10 s, reused while
no source changes) and runs it without a screen. Pictures come out at the owner's phone shape, camera hole included. Nothing in
your branch or in a build changes. First run: 1 to 2 minutes more for the download.

Needs `dotnet` 8, `xvfb`, `unzip`, `ffmpeg` and `gh`; it names the install line for whatever is missing.

## Stops
Any page by its `ScreenId` name (`home campaign heroes summon trials dungeon titan events market quests hunt orchard calendar
renown modes achievements`), and:

| Stop | Shows |
|---|---|
| `hero:vex` `equip:vex` `codex` `rankup` `release` | the hero pages |
| `map:3` `map:hard` `prep:03-2` `prep-arena` `prep-dungeon[:forge]` `arena` | a chapter's stages, the map in Hard, team setup, the arena |
| `battle:03-2` `hard:03-2` `dungeonfight[:forge]` `titanfight` | a fight, 4 seconds in |
| `victory[:03-2]` `defeat[:08-6]` | the real end of a real fight; also `:next` (a first clear), `:hard`, `:dungeon`, `:stats` (the table behind Stats), `defeat:titan` (a Titan run always ends this way) |
| `settings` `whatsnew` `news` `summoned:Mystic[,10]` `tutorial:1` | the rest |

Add `@0.3,1,2.5` for stills at those game seconds, or `~3` for a 3 second film: `"victory@0.5,1.5,4"`, `"battle:12-2~5"`.
With `victory` and `defeat`, second 0 is when the results open.
Every stop starts from the same made-up save, so the order never changes a picture.

## Options
- `--shape owner` (default) `flipped` `16x9` `21x9` `tablet` `desktop`; `--full` for every pixel (default is two thirds).
- `--save mid` (default) `new` `late`; `--team ulfgar,vex`; `--tier High|Medium|Low`; `--endTier Medium` (the quality changes as
  the fight ends, as Auto does; several with commas); `--settle SECONDS`.
- `--clock night` (`noon` default, `golden`, `dusk`, `21:50`): the hour the sky is lit for. The player's game follows their real sun,
  so look at `night` too. `--chapter 15`: how far the save is, which picks the scene behind the menus.
- `--jobs 2` splits the stops over two players. Films and fights are slow: 20 to 80 s each. `--timeout` is per player (600 s).
- `--src DIR` looks at another checkout (a `git worktree` of main gives you the "before").
- `--player preview` (main's last build, default), `proof` (the last proof run of any branch) or a folder with `--playerCommit SHA`.
- `--models` takes models and clips from your checkout: run `prepare-models.mjs` there first.

## Read the output
- `cut=N` lists text that did not fit its box. `FAILED` or `EXCEPTIONS` means exit code 1.
- "NOT shown, they need a real build": shaders, sounds, `.bytes` and models (without `--models`) that differ from the player's.
  Changed pictures and text files are shown.
- "no test insets": the branch is older than 2026-12-27, so the camera hole and touch sizes are missing.

## What it can't tell you
Speed, heat, sound, touch, and how a phone's own graphics chip draws it: this is a software renderer. It is for iterating. A look
that ships is still proven in a real build (L004).
