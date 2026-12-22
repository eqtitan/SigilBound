# Sigilbound - guide for every coding agent (ChatGPT Codex, Claude, others)

Codex reads this file; Claude reads `CLAUDE.md`, which points here. Both follow it. The full workflow, with the reasons,
is `docs/sigilbound/studio/CODEX_WORKFLOW.md`. Where this file and `CLAUDE.md` differ, `CLAUDE.md` wins for Claude
sessions and the owner decides for everyone.

## What this repo is
- A mobile hero-collector RPG. The shipping game is the **Unity 6 project in `unity/`** (editor `6000.0.58f1`,
  `unity/ProjectSettings/ProjectVersion.txt`, URP, Android). `public/game/` is the older web version; `godot/`, `game3d/`
  and `mobile/` are older experiments. Don't start new work there.
- The Unity project is **built from code**: no scenes, prefabs, materials or `.meta` files are committed. Editor scripts
  (`unity/Assets/Sigilbound/Editor/ProjectSetup.cs`, `BuildScript.cs`) create them at build time. Don't commit
  editor-generated files (`Library/`, `.meta`, `ProjectSettings/*.asset`, `Packages/packages-lock.json`) (lesson L092).
- Models are **glTF binary (`.glb`)** loaded at runtime with glTFast, not FBX imported by the editor. The pipeline in
  `unity/Tools~/models/prepare-models.mjs` turns committed GLBs into the shipped files.
- Code: `unity/Assets/Sigilbound/Core` (engine-free rules, tested with plain .NET), `Client` (Unity presentation,
  IMGUI screens), `Editor` (build scripts). Tests: `unity/Tests~` (.NET 8 console app, no Unity needed).

## Who does what
| Agent | Owns | Hands off |
|---|---|---|
| **Codex** | new C# features and fixes in `Core`/`Client` with tests; tools and scripts; models, textures and animations delivered to the **intake folder** | a draft PR from a `codex/<topic>` branch |
| **Claude** | Unity integration: moving intake drops into the pipeline, rigging and the physics standard, materials, clips, build proofs on a real APK, release train | reviews Codex PRs, fixes integration issues on its own `claude/<topic>` branch |
| **Owner** | direction, approvals, merges to `main`, releases | - |

Two agents never edit the same files in parallel. Before starting, look at open PRs; if one touches your files, wait or
build on its branch and say so in your PR.

## Branches and pull requests
- Work on your own branch: `codex/<topic>` or `claude/<topic>`, topic in kebab-case and named by what it fixes or adds
  (`codex/hero-kael-model`, `codex/arena-retry-button`), never by a build number.
- **Never push to `main`, never force-push a shared branch, never merge.** The owner merges after review, in stages
  (`docs/sigilbound/STAGES.md`).
- Open PRs as **drafts**. Keep one topic per PR. Art and code for the same feature can be two PRs; say how they connect.
- PR description: what changed, why, how you checked it, anything unfinished. Art PRs add a preview render.
- CI must be green on your last commit: `Sigilbound Unity / checks` (tests, compile check, balance sims when combat or
  economy files change) and `Sigilbound art intake` for intake drops.

Every `codex/` PR is labelled `owner-hold` automatically and waits for the owner. Codex tasks come as briefs in
`docs/sigilbound/studio/codex-briefs/`; owner decisions that bind Codex are in `CODEX_WORKFLOW.md` section 8 (no Mixamo,
author maps at 2K, separate-parts heroes, fal TRELLIS + Blender only).

## Before you push code
```
cd unity/Tools~/models && npm ci && node prepare-models.mjs
cd ../../Tests~ && dotnet run -c Release
```
The last line must be `All checks passed.` (lesson L001). If your sandbox can't finish the run, say so in the PR; CI is
then the gate. New `Core` files must be classified in `unity/Tests~/fixtures/balance-paths.txt`.

## Delivering art (models, textures, animations)
Put each asset in its own folder under **`unity/Tools~/artgen/intake/<asset_id>/`** with a `manifest.json`
(copy `TEMPLATE.manifest.json`). Short version of the rules (full spec in `CODEX_WORKFLOW.md`, checked by
`tools/intake/check-intake.mjs`):
- Folder and file names: lower snake_case, type prefix: `hero_`, `enemy_`, `prop_`, `weapon_`, `env_`, `anim_`, `tex_`, `vfx_`, `ui_`.
- Game format: **`.glb`** (glTF 2.0 binary), metres, Y up, facing +Z. Humanoids use the UBC skeleton bone names.
- **PBR textures at 2048 x 2048** (powers of two, never larger): `<id>_BaseColor.png` (sRGB), `<id>_Normal.png`
  (OpenGL, PNG only), `<id>_ORM.png` (R occlusion, G roughness, B metallic), optional `_Emissive`. The pipeline picks
  the shipped size per rarity; author at 2K.
- Triangle budgets by rarity: `docs/sigilbound/art/MODEL_STANDARD.md` section 5a (Common 8-12k up to Mythical 24-30k).
- Animations: one clip per action on the target skeleton, 30 fps or more, clip names `<action>` in lower snake_case
  (`idle`, `attack`, `skill`, `ult`, `hit`, `death`, `victory`) listed in the manifest. Claude maps them onto the game's
  clip set (`docs/sigilbound/MECHANICS.md`); timing rules in `docs/sigilbound/standards/ANIMATION_STANDARD.md`.
- Authoring files (`.blend`, `.fbx`, `.psd`, `.tga`, `.spp`, ...) go in the asset's `source/` folder and are stored
  with **Git LFS** (`git lfs install` once). CI fails a PR that commits one without LFS.
- Licence is required: `project-original` for work you made, `CC0-1.0` or `CC-BY-4.0` (with `source_urls`) for found
  assets. No other licence and no ripped or trademarked material without the owner's OK.
- Don't edit `unity/Assets/StreamingAssets/Models` or the hero pipeline files directly; Claude integrates the drop.

## Cleaning found or AI-generated meshes (Blender 4.2 LTS)
Every newly downloaded or AI-generated 3D model that is meant to be an FBX in Unity's `Assets/` goes into
**`unity/Tools~/meshclean/raw_assets/`** first and is processed by **`unity/Tools~/meshclean/clean_mesh.py`** (one
file) or `batch_clean.ps1` / `batch_clean.py` (the folder) before it enters `unity/Assets/Models/Cleaned/`. Never copy
such a model into `Assets/` by hand. Every exported `.fbx` has applied transforms (imports at scale 1, rotation 0),
outward-facing normals, cleared custom split normals, Smooth by Angle applied, embedded textures, `_LOD0/_LOD1/_LOD2`
variants when `--generate-lods` is used, and **zero unflagged non-manifold errors**: the run's report lists anything
still open and marks the file *flagged*; a flagged file is fixed, remeshed, or accepted on purpose with the reason in
the PR. `CleanedMeshPostprocessor` (Unity editor) extracts textures and materials, sets up the LODGroup and colliders.
Cleaned files stay local (git-ignored) until the game first uses one; that PR turns on LFS in the CI build
checkout (README). Full standard and setup: `unity/Tools~/meshclean/README.md`. Hero models keep their own `.glb` path (intake above); the
tool can clean an intake mesh with `--format glb`, and the hero pipeline still integrates it.

## Always
- Every change meets the standard for its area: `docs/sigilbound/standards/README.md`.
- Credit every new asset in `public/game/models/CREDITS.md` (Claude does this on integration if the manifest is complete).
- Changelog lines in `unity/Assets/Resources/Changelog.txt` start with `new:`, `fix:`, `change:` or `balance:`.
- Read the rule file for the area you touch in `.claude/rules/` (short; its header lists the folders it covers), and search
  past mistakes: `node tools/release/lessons-find.mjs <words>`. Add a lesson (format in `docs/sigilbound/brain/README.md`)
  only when something fooled a check, cost real time or will happen again.
- **Never commit keys, tokens, passwords or personal data.** API keys live in GitHub secrets or the owner's local `.env`.
