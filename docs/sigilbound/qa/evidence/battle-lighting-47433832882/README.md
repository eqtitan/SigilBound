# Battle light, dark heroes, Sigil Forge repaint, fire bowls: before/after (PR #111, build 47433832882)

Build: run 47433832882 on 5b5b8270 (branch aaa/battle-lighting). Smoke passed, the lighting comparison passed, and the
APK estimate is 182.5 MB, the same as before. The Display matrix failed on `numbersOnBars=1` at 2520x1080 and 2048x1536.
That is stage 12's number-placement flake, which the bugs-gaps session is fixing. This branch does not touch number
placement.
"Before" and "after" come from the same build: the tour switches `BattleLight.Before` (the old light, with no edge light
and no lift). The camera and heroes are the same in each pair; enemies and effects differ by the moment the shot was taken.
Screen: the owner's S26+ size (2000x923), phone UI.

## Sheets
1. `1-battle-light.jpg`: stage I-2 at noon on High and Low. The key light is warmer and brighter, the floor is lighter,
   and heroes cast real shadows. On High the far enemies now have shadows too. Low keeps no shadows, to protect 60 fps.
2. `2-dark-heroes.jpg`: Ulfgar, Morwenna and Vex by day, at dusk, indoors (the Hollow Deep) and at night, on High.
   The numbers are each hero's mean screen brightness (0-1) in the middle of its box.
3. `3-forge.jpg`: the Sigil Forge boss floor (Warlord Hask) on stage 12 against this build, plus the Blender lineup of
   the ruins props (blockout cubes, then carved columns, walls and arch).
4. `4-fire-bowls.jpg`: the Home fire bowls at rest and mid-flare, and the two Sigil Forge bowls in battle (zoomed).

## Hero brightness (SBLIGHT luma: Ulfgar / Morwenna / Vex, before -> after)
| light | High | Low |
|---|---|---|
| day | .26/.19/.19 -> .35/.32/.30 | .39/.34/.33 -> .48/.46/.44 |
| dusk | .12/.09/.10 -> .20/.19/.19 | .26/.25/.25 -> .36/.34/.33 |
| indoors | .30/.31/.47 -> .27/.32/.36 * | .36/.33/.30 -> .42/.50/.52 |
| night | .27/.25/.17 -> .24/.21/.20 * | .31/.28/.28 -> .37/.36/.35 |

\* In these High "before" frames, a skill flash and a crit number sit over the heroes and inflate their brightness. The
Low pairs are clean, and every hero there is brighter after: +20% to +75%. At dusk all three heroes nearly double on High.

## Verdicts
- **Battle light:** pass. The light is warm and bright, the floor is lighter and the shadows read (key/ambient contrast
  went from 2.78 to 3.83). No magenta and no shader errors in the log.
- **Dark heroes:** pass for day, dusk and indoors. At night they look the same or slightly better: the owner-approved
  night edge glow does the work there, and the lift adds a little on Low.
- **Sigil Forge:** the floor is fixed. The flat orange mud is now dark flagstones with glowing ember seams, the
  blockout cubes are carved ruins, and fire bowls stand at the floor's corners. Still weak (for the art director's
  arena review): the flagstone patch ends in a hard straight edge on the orange ground, and the ground beyond it is
  still the old flat orange.
- **Fire bowls:** Home and Forge bowls are placed in clear ground, away from units and panels. The flare in this build
  was too faint (the flame grew a little and a faint patch of light appeared). It is fixed on the branch: a brighter,
  wider light, a 4x flame burst and bigger sparks that are now set playing. The Titan arena got no bowls
  (`SBTAP titan bowls=0`) because its camera shows no floor. On the branch they now stand on ruined pillars behind the
  heroes. Both fixes need the next build.
- **Tour miss:** the lighting tour's own Forge case shot the Home screen, because a fresh save had not unlocked the
  Forge (lesson L165). The Forge evidence above comes from the layout tour's boss floor in the same build. The tour
  is fixed on the branch.

## Frame cost (SBLIGHTFRAME, the CI software renderer: not a phone)
After is 15-18% slower than before in every pair. For example, day High went from 168 to 194 ms and day Low from 56 to
66 ms. The Forge pair, which was two Home frames, did not change, so the extra cost comes with the battle light. Caveats:
- CI renders on the CPU, where each extra pixel-shader step costs far more than on a phone GPU.
- The "after" frame is always the second battle in a row.

The likely sources are the longer shadow distance on High and the edge-light and lift steps in the hero shaders. Before
merging, it needs a phone check: the owner's S26 on a busy battle, 60 fps held. If it misses, the first lever is the
battle shadow distance.
