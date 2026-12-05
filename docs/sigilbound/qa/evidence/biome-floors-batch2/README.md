# Biome floors, batch 2 (stacked on PR #118): offline previews

**These are offline previews, not game screenshots (L004).** They come from `dotnet run -c Release -- floors DIR detail`,
which draws the shipped floor code (Core/FloorPaint) top-down over the 14 m patch, with the ground roughly lit. The
owner's before/after needs a real build of this branch.

The agents chose the batch under the owner's final-say rule (2026-12-05). These are the plain campaign arenas a player
meets earliest or that read flattest:

| Arena (chapter) | Floor | What it shows |
|---|---|---|
| Thornwick Road (1, dusk forest) | Road | A packed-earth road across the lane with two wagon ruts (chapter 1's story: "follow the wagon tracks"), sky-grey puddles in the ruts, a grassy hump between them, fallen leaves and twigs on the verges. |
| Wraithmoor Barrows (13) | Barrow | Trodden turf worn to earth in places, sunken lichened grave slabs with soft soil seams, a rime of frost in the hollows, dead grass. |
| Bellspire Ruins (5, gold ruins) | Paving | Running-bond sandstone flags, some split, some missing, grass in the joints, moss, and a broken gold-stone inlay circle round the middle of the lane (worn through in long stretches, so it reads as a ruin, not a drawn ring). |
| The Glass Desert (6) | Glass | Rippled sand with fused glass sheets: the sand seen through a pale green-blue, crazed, a soft sheen, a darker fused rim. Shards past the floor. |

Each also gets arena life (Core/ArenaLife) from the existing props kit: no new meshes, textures or APK size.
- Thornwick: mossy logs, stumps, bushes, rocks, a dead tree, ferns and flowers, butterflies and a hawk.
- Wraithmoor: standing stones, cairns, a mound, a dead tree, heather, hawks.
- Bellspire: rubble, broken columns, a wall stub, debris, flowers, butterflies.
- Glass Desert: crystals, rocks, a dead tree, dry grass, two lizards and a hawk.

Lane contrast: the first sandstone and sand tones landed at L* 52-60 against the heroes' mid-tone of L* 62 (SceneGenTests needs 12 or
more apart), so both are a weathered, sun-dulled tone. Lesson L172.

- `offline-floors.jpg`: the four floors with ground detail on.
