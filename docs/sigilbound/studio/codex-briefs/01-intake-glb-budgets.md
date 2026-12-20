# Codex brief 01: budget checks for art drops (triangles, joints, weights)

Paste everything below the line into a new Codex task on `eqtitan/sigilbound` (cloud task is fine: text files only).
Drafted by Claude 2026-12-20 (owner decision: code and tools first, CODEX_WORKFLOW.md section 8).

---

Read `AGENTS.md` first and follow it. Work on branch `codex/intake-glb-budgets` and open a **draft** PR to `main`.
Never push to `main`.

**Goal.** Art drops in `unity/Tools~/artgen/intake/<id>/` are checked by `tools/intake/check-intake.mjs`, but today it only
checks the GLB header. Make it also check each `.glb` against the hero budgets, so a drop that is too heavy or rigged wrong
fails CI before anyone spends time integrating it.

**What to build** (in `tools/intake/check-intake.mjs`, no new npm dependencies, Node 22, ES modules):
1. A function `glbStats(buffer)` that reads the GLB's JSON chunk (and only what it needs from the BIN chunk) and returns:
   `triangles` (sum over mesh primitives with mode 4 or no mode: index count / 3, or POSITION count / 3 without indices;
   count each mesh once per node that uses it), `meshes`, `skins`, `joints` (largest `skins[].joints` length),
   `maxInfluences` (4 if any primitive has `JOINTS_0`/`WEIGHTS_0`, 8 if any has `JOINTS_1`/`WEIGHTS_1`, 0 if none),
   `animations` (names), `hasCameras`, `hasLights` (`KHR_lights_punctual`), `extensionsRequired`, and `embeddedImages`
   with each image's width and height when it is a PNG or JPEG inside the BIN chunk (reuse `imageSize`).
2. In `checkAsset`: read the full bytes of root-level `.glb` files (not only the header) and apply:
   - manifest gains an optional `"rarity"`: one of the `bands` keys of `unity/Tools~/models/rarity_bands.json` in lower case (common, rare, epic,
     legendary, mythical, titan for bosses). For `hero` and `enemy` drops it is required. Read the bands from that file
     (`min`, `max`); don't copy the numbers. Above the
     band top = error; below the band bottom = warning. Sum the triangles of all root `.glb` files of the asset.
   - more than 4 influences per vertex = error (MODEL_STANDARD.md section 2).
   - a `hero` or `enemy` without a skin = error; an `animation` drop whose GLB has none of the manifest's `clips` = error.
   - cameras or lights in the GLB = error. `extensionsRequired` outside `KHR_mesh_quantization`, `KHR_texture_transform`,
     `KHR_materials_emissive_strength` = error (glTFast on Android must load it; meshopt and Draco are added by our own
     pipeline, not by drops).
   - embedded textures follow the same rules as loose ones (power of two, at most 2048).
   - manifest `triangles` and `texture_size`, when given, must match what was measured (within 2% for triangles), so the
     manifest never lies.
3. Update `unity/Tools~/artgen/intake/TEMPLATE.manifest.json` and `README.md`, and section 4 of
   `docs/sigilbound/studio/CODEX_WORKFLOW.md`, with the new `rarity` field and checks.

**Tests** in `tools/intake/check-intake.test.mjs` (run `node --test tools/intake/check-intake.test.mjs`; a file, not the
folder, lesson L162). Build small GLBs in memory in the test (JSON chunk + BIN chunk); no binary fixtures committed. Cover
every rule above, both passing and failing, plus one real file: `unity/Tools~/models/ubc_anims.glb` must parse without
throwing and report animations. Also run `node --test tools/release/*.test.mjs` and `node tools/intake/check-intake.mjs`.

**Done when:** all of the above pass, the PR description lists each rule with its source (MODEL_STANDARD section, file),
and the CI jobs `intake`, `label` and `checks` are green. Add a brain lesson only if something surprised you (format in
`docs/sigilbound/brain/README.md`; use the next free id and add it to MAP.md rows `art-pipeline` and `ci`).

**Out of scope:** changing `rarity_bands.json`, the hero pipeline (`unity/Tools~/models/*.mjs`), any art, and any C#.
Your PR will carry the `owner-hold` label; that is expected.
