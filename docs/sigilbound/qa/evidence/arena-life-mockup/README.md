# Arena life mockup: more floor detail, props, plants and wildlife (PR #118, for the owner to steer)

**These are offline Blender renders, not game screenshots.** The owner's verdict on the batch-1 floor sheet was "Needs
more: more detail, more props, procedural plants and wildlife". These sheets show the proposal before any of it goes
into a build.

How they're made:
- The scene is each stage's real generated layout (Tools~/scenery/scene_preview.py: shipped meshes, painted ground,
  stage light and fog), seen from the game's battle camera.
- Grey-blue pillars stand in for the heroes.
- The floors are painted by the game's own code (Core/FloorPaint via `Tests~ -- floortex`).
- The new meshes are procedural, built and baked like the shipped kit (Tools~/scenery/arena_life.py).
- Driver: Tools~/scenery/mockup.py.
- Exposure is raised a little in both columns alike, so the dark biomes can be judged.

## Sheets
1. `1-arena-mockup.jpg`, one row per floored biome: **now** | **proposed** | **proposed, close up**. The close-up is
   from just outside the lane edge, at about the height of the battle camera's lower views.
2. `2-floor-detail.jpg`: each floor from above, now and with the new ground detail.

## What the proposal adds, per biome
| Biome | Floor detail | Props (framing the lane) | Plants | Wildlife |
|---|---|---|---|---|
| Saltreach Harbor | rain puddles on the setts, kelp strands, shells, pebbles | barrels, rope coils, iron bollards, a net heap, crates, pier posts | sea grass, sea-thrift flowers | gulls over the sides, crabs at the floor's edge |
| Black Fens | twigs, moss tufts, small pools, surface roots | mossy fallen logs, stumps, lily pads, reeds, a dead tree | ferns, glowing fungi, cattails | frogs at the edge, fireflies |
| Ember Groves | charred sticks, fine cracks, burnt leaves, ash drifts, embers | charred logs and stumps, ember-veined rocks | scorched grass with an ember tip | ember salamanders, drifting embers |
| Storm Coast | wrack (kelp), shells, sand ripples, wet hollows | driftwood, kelp heaps, wreck ribs, boulders | marram / sea grass | gulls, crabs |
| Stormcrown Heights | hairline cracks, grit, moss cushions, pine needles, snow patches | cairns, snow-capped boulders, pines, a fallen log | heather, alpine flowers | butterflies, a hawk overhead |
| Sigil Forge | cracks in the slabs, rubble chips, ash dust, ember specks | rubble heaps, a broken column, ember rocks | dry grass, a little scorched grass | drifting embers, salamanders |

Placement rules:
- Nothing grows or stands on the lane.
- Plants form a dense fringe right at the floor's edge, which frames the lane and hides where the floor ends, then thin
  out with distance.
- Props stand in small vignettes at the back and sides; the camera side stays open so nothing covers a hero.
- Birds fly over the sides and back, never over the heroes or their bars. Ground creatures keep to the edge.

## Cost plan (game version, after the owner picks)
- **APK:** about +115 KB of mesh data for 16 props and 6 plants (6,550 triangles in all before the rope coil and net
  were cut), and no new textures. APK headroom is 7.4 MB.
- **Floors:** the detail is painted once per arena into the existing floor texture, so it costs nothing per frame. Paint
  time rises, but the ground now paints on all CPU cores; the build's SBPERF lines will show the new cost.
- **Plants:**
  - The mockup draws about 230 clumps. The game will cap them by quality tier (High about 160, Medium 100, Low 40) and
    use lighter plant meshes (60-80 triangles), drawn with GPU instancing: one draw call per plant kind.
  - Wind sway is a vertex-shader offset by height, with no extra cost on the CPU.
  - Target: plant triangles under 12k on High, measured in the build's SBBUDGET lines.
- **Wildlife:** under 12 tiny meshes per arena on simple flight or walk loops, plus the existing mote particles. None
  on Low.
- **60 fps:** checked on the owner's S26 with a busy battle before merging. The first levers are plant count and the
  shadow distance.

## Not shown
- **Animation:** wind sway and creature motion are not in stills.
- **The Titan's crater:** it is volcanic, so no plants. Its proposal is basalt boulders and steam vents, to follow if
  the owner wants it.
- **The game's own lighting:** the battle light, floor lift and hero fill are only approximated here.

The new floor detail is in Core/FloorPaint but switched off (`FloorPaint.Detail = false`) until the owner picks, so no
build changes the look before then.
