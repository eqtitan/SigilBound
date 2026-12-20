# Working with ChatGPT Codex: the shared workflow

Set up 2026-12-20 at the owner's request: "Codex can contribute character models, textures, animations and code while
Claude handles Unity integration." The short rules every agent reads are in `/AGENTS.md`; this page has the full flow and
the reasons. Checked by `tools/intake/check-intake.mjs` (CI: `.github/workflows/sigilbound-intake.yml`).

## 1. Where things are (state on 2026-12-20)
- Repo `eqtitan/sigilbound`, default branch `main`. The Unity project is `unity/` (Unity `6000.0.58f1`, URP, Android).
- The project is **code-built**: no `.unity` scenes, prefabs, materials or `.meta` files are committed, and
  `ProjectSettings/` holds only `ProjectVersion.txt`. Editor scripts generate the rest at build time. So Unity's YAML
  Smart Merge has nothing to merge today; see section 6 if that ever changes.
- Models are `.glb` loaded at runtime (glTFast). Sources: `unity/Tools~/artgen/sources/<hero>/`, HD heroes
  `unity/Tools~/models/heroes_hd/`; `prepare-models.mjs` compresses them into `unity/Assets/StreamingAssets/Models/`.
- Binary game files (about 260 `.glb`, 1,800 `.png`/`.jpg`, 290 `.ogg`) are plain git; the history is about 870 MB.
  Git LFS is used only for authoring formats that the repo had none of (section 4).
- CI: `Sigilbound Unity` (tests, compile check, balance sims, APK builds on `main`), stage labels, and the new art intake check.

## 2. Roles
| | Codex | Claude | Owner |
|---|---|---|---|
| C# gameplay / UI code | writes it with tests (`Core` first, `Client` for presentation) | reviews, integrates, proves on device | approves |
| Tools and scripts | writes them | reviews | - |
| Models, textures | makes them, delivers to intake | rigs, physics standard, materials, LOD, credits, build proof | art approval |
| Animations | makes clips, delivers to intake | retargets, impact events, clip tests, GIF proof | approval |
| Builds, release train, merges | - | candidate builds, stages, gates | merges `main` |

## 3. The flow
```
Codex task ──> codex/<topic> branch ──> draft PR ──> CI (checks + intake) ──> Claude review
                                                                              │
         art drop: Claude opens claude/integrate-<id> on top, moves the drop  │
         into the pipeline, rigs, credits, proves in a real build ────────────┘
                                                                              ▼
                                                          owner approval ──> stage merge (STAGES.md)
```
1. **Pick work.** The owner (or Claude, on request) writes a task in the project. One topic per Codex task.
2. **Codex works on `codex/<topic>`** and opens a draft PR. Code PRs run the .NET tests; art PRs drop into intake.
3. **CI**: `checks` must be green on the last commit; intake drops must pass `Sigilbound art intake`. Intake drops are
   labelled `stage:art`, so they always wait for the owner.
4. **Claude reviews** the PR. Code: correctness, tests, standards. Art: opens it in the pipeline (`model_audit.mjs`,
   turntable, battle clips) and replies with what to change, or integrates it.
5. **Integration (art)** happens on a Claude branch based on the Codex branch, in one PR: the drop moves from intake into
   the pipeline folders, gets rigged (UBC skeleton, physics standard L039), credited (both CREDITS copies, L007), and is
   proven in a real build (workflow_dispatch smoke artifact, L004). The intake folder is emptied in the same PR.
6. **Merge**: the owner approves; the lead merges in a stage (`.claude/skills/release-train/SKILL.md`).

Rule for both agents: never push `main`, never force-push a shared branch, never merge. Don't edit files another open PR
is changing; build on that branch instead and say so.

### Where Codex should run
- **C# and text** work fits Codex cloud tasks (connected to this repo through the ChatGPT GitHub connector).
- **Binary art** (`.glb`, `.png`, LFS files): Codex cloud has had trouble opening PRs that contain binary files, and its
  containers may not have Git LFS. Use the **Codex CLI or IDE extension on the owner's PC** for art drops (real git,
  `git lfs install` done once), or let Codex write the generator script (e.g. a Blender `bpy` script) in a cloud PR and run
  it locally.
- Codex sandboxes need **.NET 8 SDK and Node 22** to run the tests (`AGENTS.md`, "Before you push code"). If a run is
  cut off, CI is the gate.

## 4. Asset intake spec
Folder: `unity/Tools~/artgen/intake/<asset_id>/` (`Tools~` is invisible to the Unity editor, so nothing half-finished
is imported). One asset per folder:

| File | Rule |
|---|---|
| `manifest.json` | from `TEMPLATE.manifest.json`; `id` = folder name; `type` one of hero, enemy, prop, weapon, environment, animation, texture, vfx, ui; `author`, `tool`, `licence` required |
| `<id>.glb` (+ `<id>_<part>.glb`) | glTF 2.0 binary; metres, Y up, faces +Z, feet on the origin; transforms applied; humanoids on the UBC skeleton names; no cameras or lights |
| `<id>_BaseColor.png` | 2048 x 2048, sRGB, no baked lighting |
| `<id>_Normal.png` | 2048 x 2048, OpenGL convention (green +Y), PNG only |
| `<id>_ORM.png` | 2048 x 2048, R occlusion, G roughness, B metallic (glTF channel order) |
| `<id>_Emissive.png`, `_Opacity`, `_Height`, `_Mask` | optional, same size rules |
| `preview.png` | optional render for review, any size |
| `source/` | optional authoring files, Git LFS |

Rules: names lower snake_case starting with the folder id; textures powers of two, **never above 2048**; under 2048 for
BaseColor/Normal/ORM gives a warning (the target is 2K); no sub-folders except `source/`; no file over 50 MB outside LFS.

**Why 2K:** sources are authored at 2048 so the pipeline can ship each hero at its rarity's map size
(`MODEL_STANDARD.md` 5a: Common and Rare 1024, Mythical 2048 today, Epic and up 2048 once Play Asset Delivery is
settled). Downscaling a 2K source is free; upscaling a 1K one is not.

**Budgets:** LOD0 triangles by rarity (5a): Common 8-12k, Rare 12-15k, Epic 15-19k, Legendary 19-24k, Mythical 24-30k,
bosses up to 40k. Max 4 bone weights per vertex. Claude makes LOD1/LOD2.

**Animations:** `type: animation`, the clips listed in `clips`, baked at 30 fps or more on the target skeleton, root
motion off unless asked, one action per clip. Timing (anticipation 0.12-0.40 s, impact frame, blends) per
`ANIMATION_STANDARD.md`; Claude adds the impact events and maps clips to the game's states (`MECHANICS.md`).

**Licences:** `project-original`, `owner-supplied`, `CC0-1.0`, `CC-BY-4.0` (with `source_urls`), `MIT`. Anything else
needs the owner first (store-legal gate). AI-generated assets name the tool and model in `tool`.

### Git LFS (`.gitattributes`)
LFS-tracked: `fbx blend psd psb tga exr tif tiff hdr wav aif aiff flac mp4 mov spp sbs sbsar ma mb max ztl zpr obj abc usd usdz kra xcf`.
Not LFS: `.glb .gltf .png .jpg .ogg`. The build reads those, CI checkouts fetch no LFS, and moving the existing ones
would mean rewriting 870 MB of history and every open branch. Revisit only if the repo nears GitHub's size limits.
`check-intake.mjs` fails CI if any LFS-type file anywhere in the repo is committed as a plain blob.

## 5. Code contributions
- Game rules go in `unity/Assets/Sigilbound/Core` (no `UnityEngine`), with tests in `unity/Tests~` registered in
  `Program.cs`; presentation in `Client`. New Core files are classified in `unity/Tests~/fixtures/balance-paths.txt`.
- Follow the area standard (`docs/sigilbound/standards/`), the UI style guide for screens, and the changelog prefixes.
- Combat, roster, economy or curve changes trigger the balance sims in CI; read the before/after table in the job summary.

## 6. Merge settings
- `.gitattributes` already unions the append-only files (tests list, changelog, notes, playbook; L164).
- **Unity YAML Smart Merge** is not needed while nothing YAML is committed. If scenes or prefabs are ever committed, add
  `*.unity *.prefab *.asset *.mat *.anim *.controller merge=unityyamlmerge` to `.gitattributes`, commit `.meta` files from
  then on, and each person configures the driver locally (`git config merge.unityyamlmerge.driver
  '"<Unity>/Editor/Data/Tools/UnityYAMLMerge" merge -p %O %B %A %A'`). Don't do it piecemeal: half-committed metas
  break GUID references.

## 7. What the owner enables (once)
1. ChatGPT → Codex → connect GitHub and give the ChatGPT Codex Connector access to `eqtitan/sigilbound`.
2. A Codex environment for the repo with .NET 8 and Node 22 (setup: `cd unity/Tools~/models && npm ci`), and the fal and
   Gemini keys as that environment's **secrets** (`FAL_KEY`, `GEMINI_API_KEY`), never in the repo (owner 2026-12-20).
3. Codex CLI or IDE extension on the PC for art drops; `git lfs install` once on that PC.
4. Branch protection on `main` (done 2026-12-20, section 8 item 10; GitHub → Settings → Rules → Rulesets): require a
   pull request before merging (0 approvals, the owner is the author of every PR), block force pushes and deletion, and
   include administrators. **Don't** make `checks` a required status yet: the Unity workflow only runs on some paths, so a
   docs-only PR would wait forever; the release train already reads `checks` before every merge. A Claude session can't
   set this: the GitHub proxy refuses repo-settings writes.
5. Watch Git LFS usage under GitHub Settings → Billing; the free allowance is small and CI does not fetch LFS.

## 8. Owner decisions (2026-12-20)
The owner answered the ten setup questions; each took the suggested default.
1. **Order of work:** Codex starts with code and tools; then one hero as a remodel pilot, judged before any more art.
2. **3D source:** fal TRELLIS (image-to-3D, as the art pipeline does now) plus Blender `bpy` scripts. No other paid generator.
3. **Keys:** the fal and Gemini keys live in Codex's environment secrets, never in the repo or the brain.
4. **Textures:** author every map at 2048; the shipped size per rarity and Play Asset Delivery are decided later.
5. **Hero bodies:** the separate-parts pipeline (REMODEL_PROGRAMME.md, SKELETON_LIBRARY 7.3). The paused base-body plan
   (BASE_BODY_PLAN.md) stays paused.
6. **Animation:** heroes use the shared clip libraries; Epic, Legendary and Mythical heroes also get one signature
   ultimate clip each. **No Mixamo** (its licence forbids sharing the raw files; our repo and credits need that).
7. **Art approval:** the owner picks every concept and approves every before/after sheet for Codex art too.
8. **Hold:** every PR from a `codex/` branch gets the `owner-hold` label from the PR workflow
   (`tools/release/stage-labels.mjs` `holdFor`), so it never merges in an auto stage. Only the owner removes it.
9. **Briefs:** Claude drafts each Codex task as a ready-to-paste brief in `docs/sigilbound/studio/codex-briefs/`; the owner
   pastes it into Codex.
10. **Branch protection** on `main`: done 2026-12-20 by the owner as the ruleset `protect-main` (active, default branch, no
    bypass list): pull request required (0 approvals), deletion and force pushes blocked, no required status checks.
    PRs still merge through the API (release train, auto-revert), so neither needed changing.

## 9. Codex briefs
| Brief | Task | State |
|---|---|---|
| 01 | `codex-briefs/01-intake-glb-budgets.md`: triangle, joint, weight and extension checks for art drops | ready to paste |
| 02 | `codex-briefs/02-combat-edge-rules.md`: PLAN step 144 (R19, R33) with tests and sims | after 01 merges |
| 03 | `codex-briefs/03-pilot-lumen-remodel.md`: one-hero pilot, Lumen Varro (Rare knight, wave 2), chosen by Claude (owner: "you tell us"); phase A concepts stop for the owner's pick | after 01 and 02 |

