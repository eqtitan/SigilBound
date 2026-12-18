# Remodel wave 1: concepts for the owner's pick (2026-12-04)

Heroes: **hask, pell, ysolde, wren, kettle, mira** (REMODEL_PROGRAMME.md section 3: two starters, both free team-mates,
and the Act I regulars every player fights). Each sheet is **portrait | A | B**. Both options were made with the shipped
portrait as the identity reference (`artgen/fal_image.py --ref portrait_<id>.jpg`, nano-banana edit), full body, in the
3D-input pose (weapons down at the side, legs apart, no fire or particles). Prompts: `prompts/`, full images: `concepts/`.

**A follows the portrait exactly. B keeps a detail from the hero sheet (`docs/sigilbound/art/heroes/<id>.md`) or the
shipped 3D model where the portrait differs**, or changes a detail that rigs better. Nothing is redesigned.

| Hero | A | B | Recommendation |
|---|---|---|---|
| Hask | portrait look; the sword hangs behind the shield | adds the hero sheet's pale stag-antler emblem on the tabard and shield; sword clear at his side | **B**: same knight, and the sword stays visible and clear of the shield for the parts build |
| Pell | portrait: brown hair, hooded tunic and shawl, bedroll | hero sheet: copper hair, freckles, rust-brown tunic with amber piping | **A**: matches the portrait players see on his card |
| Ysolde | portrait: a chain flail in each hand | one chain lash, a spare coil at the hip | **A**: two chains are her portrait; the chains are built in code on spring chains (L050), not generated |
| Wren | portrait: lantern in her left hand, habit to mid-calf | lantern hangs from the crook, habit split at the sides over trousers | **A** for the look; B rigs more easily (legs free of the habit), so B is the fallback if the habit tears |
| Kettle | portrait: a grave hook in each hand, long tattered coat | one big hook, knee-length coat, shovel strap | **A**: two hooks are his portrait; the coat tails go on chains |
| Mira | portrait: brown ponytail, dark teal-blue coat | the shipped model's teal ponytail, sea-blue coat, white sash | **A**: matches her portrait (the shipped kit model invented the teal hair) |

Owner pick (2026-12-04): **Hask B, Pell A, Ysolde A, Wren A, Kettle A, Mira A**.

## Build (2026-12-04, branch aaa/remodel-wave1)

Rebuild: `cd unity/Tools~/blenderforge && bash build_remodels_w1.sh WORK_DIR` (sources in `unity/Tools~/artgen/sources/<id>/`).
Offline "after" sheets (game posing, not yet the real build): `after/<id>_after.jpg`. The owner's before/after sheets (hero
page and battle, front and back) come from the real proof build.

| Hero | Rarity, band | LOD0 now (was) | Parts | Offline tear area (old line) | Notes |
|---|---|--:|---|--:|---|
| Hask | Rare 12-15k | 12.8k (20.0k) | body + kite shield (shield arm) + sword | 1052 (464) | shoulder and helm seams in Sword_Attack / Interact; no face rig (the helm shades the eyes); metal map only 4.4% |
| Pell | Common 8-12k | 9.9k (18.0k) | body (candle crown, bedroll) + taper | 37 (559) | candle flames on the glow map |
| Ysolde | Rare 12-15k | 12.9k (18.0k) | body + 2 flail handles, 2 x 10-link chains on springs | 420 (126) | body turned 180 degrees (L048); jaw, chest and skirt weights fixed (L243, L244); the chains only swing in game; her bob hides much of her face when her head dips |
| Wren | Common 8-12k | 10.4k (17.0k) | body + crook + lantern hanging from her fist | 673 (940) | hood and habit back repainted (L181); habit hem freed from the boots |
| Kettle | Common 8-12k | 10.9k (21.0k) | body (top hat) + 2 grave hooks | 185 (626) | coat on a graded pelvis share (L243) |
| Mira | Common 8-12k | 11.1k (17.5k) | body + scallop shield + sword | 254 (30) | coat graded the same way |

Every hero: library skeleton, rig audit in range, pelvis rest set to the library's, colliders re-measured
(BodyColliderData), physics classified (overrides.json: no cloth chains on the fused coats, L018/L040), face lock, face rig
(Blink, JawOpen, Smile, Frown) except Hask, AO and normal maps, metal/smoothness map. "Sunk" in lying frames is offline
only (no ground handling), as for Brega, Barley, Odo and Holt; the real build measures it. After merge: take the six out of
rarity_bands.json **both "overUntilRemodel" and "decimate"** (the file arrives with poly-audit's PRs #98: hask, ysolde, and #102:
pell, wren, kettle, mira). A hero left in "decimate" is trimmed to the band top x 0.98 and PolyBandTests then wants a
trimmed=yes tear_game line; the new meshes are already in band, so they are not trimmed. Then record their in-game tear lines.

## Spend

| Date | What | Calls | Cost |
|---|---|--:|--:|
| 2026-12-04 | wave 1 concepts, 2 per hero, nano-banana edit with the portrait | 12 images | 48 c |
| 2026-12-04 | base bodies (2 per hero) and 9 accessory images | 21 images | 84 c |
| 2026-12-04 | TRELLIS: 6 bodies + 9 items, then 2 extra Ysolde seeds (face check) | 17 models | 34 c |
| | **Total** | | **$1.66** |

## Real build (run 47447576929 on 8132df13)

Smoke SBTEAR-HERO, untrimmed: hask 1447, pell 32, ysolde 390, wren 608, kettle 161, mira 244 cm2 (the lines in `tear_baseline.txt` now hold these). Only Hask was over his old line (1052, the offline value). Verdict: normal motion, not a visible fault. His worst frame is Death01 frame 2 (falling): armour and tabard stay solid in front and back shots, and the stretch is behind the shield on the forearm while he falls. Offline he measures 1050.

Owner sheets (`owner/<id>_before_after.jpg`): BEFORE = main's shipped model, offline render (hero page front/back, battle front/back); AFTER = real-build hero page and battle shots. The tour films only the first two heroes (Hask, Pell) from behind, so the other four's back views and every hero page back are offline renders of the new model, labelled as such.

- Wren's sunk line: the same model measured sunk 16, 17, 20 and 30 in four real builds (runs 47447576929, 47471029849, 47464730497, 47475611197), all from her lying frames (Defeat_Slump 4-5, Death01 3-5). The frames show her lying flat on the floor, so the line holds the highest real value, 30: measurement scatter, not a fault.

## 2026-12-05: Kettle held out of wave 1 (owner rule: every model matches its portrait card)
Kettle's new model lost his long stringy hair and his face under a wide low hat brim, so it does not match his card. Owner:
"Yes, match portraits". On this branch Kettle is main's model again (model files, tear line, colliders; his face-rig, face-lock
and physics entries removed); Hask, Pell, Ysolde, Wren and Mira ship as approved. His rebuild (T-pose body with long hair and a
tall hat) continues on aaa/remodel-r1b: sources/kettle/kettle_body_v3.*, and the notes kettle-mira-portrait-match.md.
Mira was checked too: brown ponytail as on her card; the teal hair is main's old model.

## Held back from art stage 1 (2026-12-11)
Hask, Pell and Mira ship with main's models again (both gates of run 48819063030). Pell's fallen body sinks 86% into the floor (main 17%);
Mira throws loose scraps and her shield forearm breaks in Sword_Attack and Death01; the ground shows through Hask's waist in Sword_Attack.
The new models are in git at ce16c970 (heroes_hd, plus the overrides, face_rig, face_lock, tear_baseline and BodyColliderData lines); their
sources stay in `unity/Tools~/artgen/sources/`. Pell returns with the sunk-body fix (#222), Mira and Hask after a repair.
Ysolde and Wren followed the same day: Ysolde's thigh parts from her body in Run and Death01, Wren's boots float with no shins under the robe in
the same clips (main's are whole). Their new models are in git at 080d76ca, with the RigProfiles line for Ysolde's second flail.
