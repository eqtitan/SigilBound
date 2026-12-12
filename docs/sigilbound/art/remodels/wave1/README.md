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

After the pick: base body without accessories + one image per accessory (helms, hat, shields, weapons, the candle
crown, the lantern; Ysolde's chains and Kettle's coat tails are built in code), TRELLIS, rig, physics, maps, face rig,
every clip frame by frame, before/after sheets for the owner, then a real build.

## Spend

| Date | What | Calls | Cost |
|---|---|--:|--:|
| 2026-12-04 | wave 1 concepts, 2 per hero, nano-banana edit with the portrait | 12 images | 48 c |
| | **Total** | | **48 c** |
