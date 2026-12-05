# Battle light, dark heroes, Sigil Forge, fire bowls: before/after (PR #111, build 47457179711)

Build: run 47457179711 on 76aa5b78 (branch aaa/battle-lighting, includes the 5fa75cea fixes). The run passed. "Before"
and "after" come from the same build: the lighting tour switches `BattleLight.Before` (the old light, with no edge light
and no lift). Screen: the owner's S26+ size (2000x923), phone UI. This replaces the sheets of build 47433832882.

## What the 5fa75cea fixes changed in this build
- The tour's Sigil Forge pairs are now real Forge battles (flagstones, ruins, fire bowls), not the Home screen (L165).
- The Titan arena has its two fire bowls, standing on ruined pillars behind the heroes (`SBTAP titan bowls=2`, both
  flare on tap).
- The stronger flare is in. In these CI frames it shows as a brighter glow over the coals at Home and in the Forge,
  and as a spark burst over the Titan's bowls. The CI renderer runs at about 5 fps, so the "peak" frame lands late in
  the 0.9 s flare; judge its strength on a phone.

## Sheets
1. `1-battle-light.jpg`: stage I-2 at noon, High and Low. Warmer, brighter key, a lighter floor, real shadows.
2. `2-dark-heroes.jpg`: Ulfgar / Morwenna / Vex at dusk, indoors (the Hollow Deep) and at night (High and Low), with
   each hero's mean screen brightness (0-1).
3. `3-forge.jpg`: the Sigil Forge on High and Low, old light and new. The floor patch's hard straight edge is still
   here; it is fixed in PR #118 (biome floors).
4. `4-fire-bowls.jpg`: Home, Forge and Titan bowls at rest and tapped. `zoom-bowls.jpg`: Home and Forge bowls close up.

## Hero brightness (SBLIGHT luma: Ulfgar / Morwenna / Vex, before -> after)
| light | High | Low |
|---|---|---|
| day | .26/.21/.20 -> .35/.29/.30 | .39/.34/.33 -> .48/.46/.44 |
| dusk | .12/.12/.12 -> .20/.20/.19 | .26/.25/.25 -> .36/.34/.35 |
| indoors | .20/.20/.16 -> .26/.31/.35 | .41/.39/.31 -> .51/.51/.47 |
| Sigil Forge | .26/.20/.19 -> .34/.32/.30 | .37/.33/.32 -> .46/.45/.43 |
| night | .28/.20/.14 -> .32/.32/.23 | .31/.28/.28 -> .37/.36/.35 |

Every pair is clean this time (no skill flash over the heroes), and every dark hero is brighter after, on every light
and tier: +15% to +120% (Vex indoors on High).

## Frame cost (SBLIGHTFRAME, the CI software renderer: not a phone)
After is 14-17% slower in the battle pairs (day High 164 -> 190 ms, night High 232 -> 267 ms; Low 54 -> 64 ms). The
Forge pair is about level (201 -> 208 ms High, 73 -> 72 ms Low). The same caveats as before: CI renders on the CPU,
and "after" is always the second battle. A phone check (the owner's S26 on a busy battle, 60 fps held) is still needed
before merging; the first lever is the battle shadow distance.
