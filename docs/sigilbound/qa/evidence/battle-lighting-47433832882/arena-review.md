# Battle arena review - build 47433832882

Read-only review of every battle arena in the smoke artifact of CI run 47433832882, against the stages D/F bar
(owner direction "heroes that amaze players"): a bright warm key light, a lighter floor, real shadows; a floor with
material detail and no hard patch edges; finished props; heroes that read against the ground; the AAA standard
(`docs/sigilbound/standards/README.md`).

Reference for "fixed": the Sigil Forge (`layout/09-boss.png`). It has flagstones with ember seams and carved ruins.
Its known weakness is that the floor patch ends in a hard straight edge on flat orange ground.

How the shots were picked: chapter names come from `shots.log` (lines `story <chapter> stage N`, `arena <chapter>`)
and `SBLAYOUT`/`SBLIGHT` lines. The biome comes from `GameData.ThemeOf` and `Biomes.cs`. Story-stage moods come from
`Core/StoryScenes.cs`. Shots 66-70 are the arena previews (three showcase figures, no HUD). Shots 75-83 and 100 are
desktop 1280x720. `night/` and `layout/` are phone 2000x923 (16-phone-battle-mid is portrait). Menus and result
screens were skipped (`85-lair-reveal-2-battle.png` is a defeat panel, so it was not judged).

## Verdicts

| Ch | Arena / biome | Shot judged | Verdict | What is weak |
|---|---|---|---|---|
| 1 | Thornwick Road / dusk forest, Day | `night/02-light-day-high-after.png` (also `72-battle-mid.png`, `phone-portrait/16-phone-battle-mid.png`) | weak | Light: good warm key, god rays, real shadows. Floor: flat brown mud with a few grass tufts and no material detail. Heroes: orange and brown heroes (Ysolde, Pell) sink into the brown ground. Props: fine. |
| 1 | Thornwick Road / dusk forest, Dusk | `night/04-light-dusk-high-after.png` | fail | Floor is near-black brown, so dark heroes (Ulfgar, Morwenna, Vex) are dark on dark. Shadows are barely visible. The key light only reaches the top-right corner. |
| 2 | The Drowned Mill / teal shore | `75-story-mill-1.png`, `76-story-mill-6.png` | weak | Floor: flat grey-teal with no sand or texture. The shoreline is a ruler-straight line with a white foam band. Light: cool and flat, with soft, weak shadows. Props: the mill set piece is low-detail and blocky. Heroes read well (orange on grey). |
| 3 | Ashgrave Pass / red badlands | `layout/05-battle-wide.png` (biome inferred from the mesa props and red floor; the log does not name the chapter) | weak | Light: good warm key and clear shadows. Floor: one flat red colour with no strata, cracks or grit. Props: mesas and rocks are fine. Heroes read. |
| 4 | Saltmarsh Reaches / green marsh | none | not judged | No battle shot of this chapter in the artifact. |
| 5 | Bellspire Ruins / gold ruins | `80-story-bell-6.png`, `83-lair-reveal-1-battle.png` | weak (closest to pass) | Light: bright warm key with real shadows. Props: walls, columns and the bell tower look finished. Floor: flat mustard ground with no flagstones, even though the biome is "ruins". Heroes read. |
| 6 | The Glass Wastes / glass desert | `78-story-glass-6.png` | weak | Brightest arena, and heroes read well. Floor: flat tan sand with no ripples or glints. Props: the singing spires are plain white shards with no shading detail. |
| 7 | Stormcrown Heights / stormcrown crag (stage 6, Night) | `79-story-crown-6.png` | fail | Floor: flat navy. There is no warm key; only small round pools under the fire bowls. Dark-outfit heroes are lost, and the Hollow outline carries the enemies. |
| 8 | Hollow Deep / amethyst badlands | `night/06-light-deep-high-after.png` | weak | Floor: flat purple. Purple heroes (Morwenna, Vex) merge into the purple ground. Light: cool, not warm. Props: crystals are shaded and acceptable. |
| 9 | Sunken Cathedral / glow marsh | none | not judged | No battle shot of this chapter in the artifact. |
| 10 | The Last Pyre / burning ruins (Night) | `night/10-light-night-high-after.png` | weak | Floor: the forge flagstones and ember seams work, but the patch has a hard edge onto flat dark-red ground. Light: overall dark. Props: the background dais steps are blocky. Heroes read because of the edge glow. |
| D | Sigil Forge dungeon / burning ruins (Day), reference | `layout/09-boss.png` | pass, one known fault | Floor detail, ember seams, ruins and fire bowls are all good. The flagstone patch is a raised square with a hard straight edge on flat orange ground. |
| 11 | Saltreach Harbor / saltreach harbor | `66-arena-11.png`, `81-story-light-6.png` (stage 6, Night) | fail | Floor: flat dark brown or purple. Water: a straight strip with a ruler-straight white foam line. Props: the crate and posts read as blockout. Light: hard round pools under the fire bowls. Heroes are dark. |
| 12 | The Black Fens / black fens | `67-arena-12.png` | fail | Almost black-green everywhere, with no floor detail. Heroes are murky green-on-green. The mushrooms are the only bright thing. |
| 13 | Wraithmoor Barrows / wraithmoor barrows | `68-arena-13.png`, `100-creature-battle.png` (king's barrow, Night) | fail | Floor: flat slate blue-grey. Light: cold, with no warm key. The purple spider blends into the floor. Props: stones and dead trees are fine. |
| 14 | The Ember Groves / ember groves | `69-arena-14.png` | fail | Floor: flat maroon. Props: the glowing canopies are big untextured orange blobs. Light: dark and red-on-red, so red and purple heroes blend. |
| 15 | The Storm Coast / storm coast | `70-arena-15.png`, `77-story-storm-6.png` (stage 6, Night) | fail | Navy-black, flat floor, straight shoreline. Heroes barely separate from the ground, and the floating damage numbers are the brightest thing on screen. |
| T | Titan / titan caldera | `layout/11-titan.png` | weak | The Titan reads strongly. Heroes are back-lit, near-black silhouettes against the red sky. The floor is not visible. The lightning is a thin grey zigzag line that looks unfinished. |

Pattern: every arena except the Forge has a **single flat floor colour** (one albedo, no texture). The eight
fails are all **dark moods**: the Act 2 previews and the story finales (stage 6 is Night in Stormcrown, Storm
Coast, Saltreach, Wraithmoor, Hollow Deep, Sunken Cathedral and The Last Pyre). On those, the new warm key does not
show, and dark heroes go dark on dark (L104).

## Weakest arenas, ranked, with the single most valuable fix

1. **The Black Fens** (`67`): raise the floor value to a lit wet-mud and moss ground (mid-grey-green, not near-black) under a warm key. Right now nothing reads.
2. **The Storm Coast** (`70`, `77`): a lighter wet-rock or shingle floor material with a warm fire-bowl key aimed at the hero lane. Navy on navy is unreadable.
3. **Saltreach Harbor** (`66`, `81`): put a plank-and-cobble quay floor under the fight and replace the crate/post blockouts with finished harbor props.
4. **Stormcrown Heights** (`79`): a light grey crag-stone floor with snow or lichen breakup, so dark heroes stand on something light.
5. **The Ember Groves** (`69`): an ash-and-charcoal floor (light grey with ember cracks, like the Forge seams) to separate red heroes from red ground. Shading on the canopies comes second.
6. **Wraithmoor Barrows** (`68`, `100`): a warm key (lantern or fire) over a turf-and-stone floor. The cold flat slate is the main problem.
7. **Thornwick Road at dusk** (`night/04`): lift the floor value in dusk mood (dirt-path texture with lighter worn ruts in the lane).
8. **Hollow Deep** (`night/06`): change the floor away from purple (grey cave rock with crystal glints) so purple heroes separate.
9. **Titan** (`layout/11`): a warm front fill on the heroes (they face away from the key), and replace the line lightning with a proper bolt effect.
10. **The Last Pyre** (`night/10`): feather the flagstone patch into scattered stones and ash, with no hard edge. This is the same fix the Forge needs.
11. **The Drowned Mill** (`75`, `76`): a sand/shingle floor material, and break the straight shoreline.
12. Floor-only cases (light and props already meet the bar): **Thornwick Road day**, **Ashgrave Pass**, **The Glass Wastes**, **Bellspire Ruins** each need a detailed floor material (path dirt, cracked red earth, rippled sand, flagstones) in place of the flat colour.

The highest-value single change across the game: generalise the Forge floor into a per-biome detailed ground
material (tinted texture with breakup) that fades softly into the surrounding terrain instead of ending in a hard
edge. Pair it with a minimum floor brightness for Night and Dusk moods. Together these would lift almost every row
above.

## Not covered

- Saltmarsh Reaches and Sunken Cathedral have no battle shot in this artifact.
- The Act 2 arenas were judged from the arena previews (66-70), not mid-battle shots. Only Storm Coast, Saltreach and Wraithmoor also have a story battle shot.
- The story shots are desktop 1280x720, not phone size. Readability at phone size was checked only on `night/`, `layout/` and `phone-portrait/16`.
