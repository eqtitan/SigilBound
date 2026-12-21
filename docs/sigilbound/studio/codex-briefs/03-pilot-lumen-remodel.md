# Codex brief 03: remodel pilot, Lumen Varro (one hero, separate parts)

Drafted by Claude 2026-12-20. Queued after briefs 01 and 02 merge. Owner decision: after code and tools, Codex makes one
hero as a pilot, judged before any more Codex art (CODEX_WORKFLOW.md section 8).

**Why Lumen.** Rare knight from remodel wave 2 (`docs/sigilbound/art/REMODEL_PROGRAMME.md` section 5): a kit hero at
17.0k triangles against the Rare band of 12-15k, with the faults the programme exists to fix (a floating piece, two
props blended into the body, in-game tear area 616). He is representative (armour, pauldrons, a held sword) but low risk:
no cape, gown, long hair, wings or tail, so no cloth chains and none of the open gown or cape problems. He is not in any
open PR or remodel branch. 19 campaign enemy slots, so a good result shows.

**Where to run it.** Phase A and B call fal.ai and produce images and `.glb` files: run them with the **Codex CLI on the
owner's PC** (Codex cloud has trouble opening PRs with binary files), with `FAL_KEY` set (Codex secret or local `.env`)
and `git lfs install` done. Spend: about $0.40 for the hero; log every paid call in
`docs/sigilbound/art/remodels/pilot-lumen/SPEND.md`. Stop and report if it passes $1.50.

Two phases, two PRs. **Phase A stops for the owner's pick; don't start phase B without it.**

---

## Phase A (paste this part first)

Read `AGENTS.md`, `docs/sigilbound/studio/CODEX_WORKFLOW.md`, `docs/sigilbound/art/ART_BIBLE.md` sections 1-6 and 11,
and `.claude/skills/art-pipeline/SKILL.md` sections 1 and 1b. Work on branch `codex/pilot-lumen-concepts`, draft PR to
`main`, never push `main`.

Make **two full-body concept options** for Lumen Varro that stay faithful to his shipped portrait
(`unity/Assets/Resources/Portraits/portrait_lumen.jpg`: same face, colours, breastplate, gold pauldrons, glowing sword).
Write the prompt to `docs/sigilbound/art/remodels/pilot-lumen/concept_prompt.txt`, following the art pipeline's concept
rules: front view, neutral A-pose, legs apart with a clear gap, sword held down at his side (never on the shoulder, L009),
plain light background, no glow, flames or particles in the image (glow is VFX). Then:
```
python3 unity/Tools~/artgen/fal_image.py docs/sigilbound/art/remodels/pilot-lumen/concept_prompt.txt \
  docs/sigilbound/art/remodels/pilot-lumen/lumen_a --ref unity/Assets/Resources/Portraits/portrait_lumen.jpg
```
(and `lumen_b` with a second prompt variant, e.g. a different pauldron and sword silhouette). Make a side-by-side sheet
with `unity/Tools~/artgen/sheet.py` (portrait, A, B) as `docs/sigilbound/art/remodels/pilot-lumen/concepts_sheet.png`.
PR description: the sheet, the two prompts, the spend. **Then stop.** The owner picks A or B on the PR.

## Phase B (paste after the owner's pick)

Branch `codex/pilot-lumen-parts`, draft PR. From the picked concept, following the art pipeline section 1b:
1. Base body without accessories: `unity/Tools~/artgen/prompts/base_body.txt` with the pick as `--ref`; two variants, keep
   the one with a clear leg gap.
2. One image per accessory with `prompts/accessory.txt`: the sword, each pauldron (or the pair), and the breastplate only
   if it stands off the body. Laid flat, plain background.
3. Cut out each image (`cutout.py`; check every cut-out over magenta, L098), then 3D with
   `fal_trellis.py <cut.png> <out.glb> --simplify 0.9 --steps 25` for the body (about 10k triangles, L131) and `--tris`
   small for the items. Look at each raw mesh from the back; regenerate if the back is a flat card.
4. Deliver to the intake folder: `unity/Tools~/artgen/intake/hero_lumen/` with `manifest.json` (type `hero`, rarity
   `rare`, licence `project-original`, tool `fal-ai/nano-banana + fal-ai/trellis`, `concept` = the picked sheet),
   `hero_lumen_body.glb`, `hero_lumen_sword.glb`, `hero_lumen_pauldron_l.glb` / `_r.glb`, their 2048 maps if TRELLIS
   gives loose ones, `preview.png` (a turntable or front and back render), and the cut-out images under `source/`.
   Total triangles inside 12-15k. `node tools/intake/check-intake.mjs` must pass.

Don't rig, weight, attach or touch `unity/Tools~/models`, `heroes_hd` or StreamingAssets: Claude does steps 5-12 of the
remodel table (rig on the library skeleton, sockets, physics standard, maps and face rig, the every-frame sweep, the
before/after sheets for the owner and the real build).

---

**Claude's side (not for Codex).** On the phase B PR: open a `claude/integrate-lumen` branch on top, run the remodel
table steps 5-12, post the before/after sheets to the owner, and judge the pilot in a short note in
`docs/sigilbound/studio/CODEX_WORKFLOW.md` section 9 (what Codex's drop needed, time and spend against the wave 1 heroes),
so the owner can decide whether Codex takes more heroes.
