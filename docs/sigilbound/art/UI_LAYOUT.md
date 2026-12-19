# Sigilbound UI layout standard

The bar this must meet is `docs/sigilbound/standards/UI_STANDARD.md` (AAA practice, owner 2026-12-01); this file holds the
layout mechanics that meet it.

One dynamic standard for every native display (owner, 2026-12-01: "We need a standard that is dynamic and works
equally well on all native displays"). Written for PLAN step 138 after the owner's Galaxy S26+ screenshots of build 299
(2000x923 landscape) showed labels on top of each other, text cut at both ends and a see-through HUD pill.

Every rule below has a check in `unity/Tests~/LayoutStandardTests.cs` that runs at every shape of the matrix (rule 1),
and the smoke tour shoots the fixed screens at the same shapes (`ShotsMode -sbShotsMatrix=<shape>`, CI step "Display
matrix"). A new screen follows these rules; a layout fix goes into the shared helper that owns the rule, never into one
screen (L017).

## 1. The display matrix

`Core/DisplayShapes.Matrix` is the list of shapes every screen must work on:

| Shape | Pixels | UI scale |
|---|---|---|
| phone 16:9 | 1920x1080 | phone |
| phone 19.5:9 | 2340x1080 | phone |
| the owner's Galaxy S26+ (19.5:9) | 2000x923 | phone |
| phone 20:9 | 2400x1080 | phone |
| phone 21:9 | 2520x1080 | phone |
| tablet 4:3 | 2048x1536 | phone |
| desktop 16:9 | 1920x1080 | desktop |
| desktop 21:9 | 2560x1080 | desktop |

All shapes are landscape: phones and tablets are locked to landscape (owner, 2026-12-18, decisions/landscape-only), so the five portrait shapes were
retired from the matrix, the phone tour and the checks. The portrait layouts below are kept only as the fallback for a PC
window dragged taller than it is wide; nothing checks them any more. The CI matrix step lists the same shapes (a test keeps the two in step). Add a shape to both when a new class of device
matters.

## 2. Scale from the short side

- Landscape lays out `RefH` units tall: 480 on phones and tablets, 600 on desktops (`DisplayShapes.RefH`). A window taller than
  wide (PC only) lays out a 390-unit column scaled to the width. `Ui.Scale` is `DisplayShapes.ScaleOf`, the only place this is worked out.
- So text and buttons are the same size in units on every shape; a wider screen only gets more room along its long side.
- Never lay out in pixels or in fractions of the long side. Physical sizes (tap targets) use `Ui.Dp` (48 dp, 56 with
  Larger tap targets).
- Off-device measurements must use the phone scale too (`-sbMobileScale`, `Ui.ForceMobileScale`): the desktop scale
  understates the phone HUD by 25% (L083).

## 3. Safe areas and anchors

- Content stays inside `Ui.Safe` (camera hole, rounded corners); full-width bars may paint edge to edge but keep their
  contents in `Ui.SafeContent`.
- Anchor to edges and centres, not to fixed offsets from a corner: the battle HUD's Pause and round pill to the safe top
  left, Auto and speed to the top right, the skill banner to the centre, the skill buttons to the bottom right.
- Wide aspects (19.5:9 and up): the extra width goes to the sides of centred content and to the battle view; menus keep
  their 390-unit column centred (Home and the battle use the full width). Tall PC windows: the extra height goes to
  scrolling lists, never to stretched art.
- Paintings keep their aspect (cover, or letterbox when cropping would cut a landmark: `MapLayout.ImageRect`); anything
  placed on a painting is placed on the drawn image, not the frame.
- Headers stay put: a list scrolls under its header or banner, never with it (the Daily Quests banner scrolled off on
  the S26+). A scroll view's top edge has a rule or fade so a row cut by the edge reads as "more above".
- Content inside a painted frame goes in the frame's content rect (`UiLayout.FrameInner` for small cards,
  `UiLayout.FrameContent` / `Ui.CardContent` for big cards), never on the gilded band (the Daily Quests "Done" buttons
  sat on it).

## 4. Text: minimum size, shrink, then ellipsize

- Nothing is drawn under 11 points (`Ui.MinText`), at any text setting.
- A line that does not fit its box first shrinks, down to 3/4 of its Default size and never under 11
  (`TextFit.Floor`), then is cut with an ellipsis at that size (`TextFit.Fit`). It never runs past its box.
- This is the default: `Ui.Text`, `Ui.TextOnArt` and `Ui.PlainText` all fit one-line text through `Ui.FitLine` (Core
  `TextFit`). Rich-text colour tags are kept and closed when a line is cut.
- Wrapped boxes shrink to the same floor to fit their height. A sentence that may not fit one line (footers, blurbs)
  is drawn wrapped in a box tall enough for two lines (the Trials footer was cut at both ends).
- Never cut a word that carries meaning when a layout change would keep it: move secondary facts to the second line
  (the hero list's level moved next to the rarity so a long name no longer hides it).
- The smoke tour logs every line the rule had to cut (`SBFIT <shot> cut=<n> <texts>`); read it with the frames.

## 5. Text with neighbours

- A title and its tag on one line (a count, "In team #2", "2 left") use `UiLayout.TitleAndTag`: the tag keeps the width
  it measures (up to 45% of the row), a 10-unit gap, the title the rest. They never share pixels.
- Columns of chips (the stage list's enemies) get their width from what they must show (`UiLayout.EnemyMinW`), and the
  least important item (the gear chance) gives way first.
- Measure text with the real font (`Ui.Label(...).CalcSize`) in the client and with `Accessibility.ApproxWidth` in tests.

## 6. Labels that know their obstacles

- A label's box is its whole footprint. Icons that hang outside the box land on the next label ("M1wenna", Azura's "40").
- Battle units wear the owner-approved **slim bar** (battle layout mockup round 6, approved 2026-12-03; `Core/UnitBar`,
  `Client/BattleController.Bars.cs`): one bar about 200x20 px just above the head, 10 px clear of it: the element-coloured
  level badge, the health bar (green ally, red enemy, a shield as a pale band on its end) over a thin turn-meter strip and
  the break meter; above it a row of up to three status icons (buffs first, "+N" after), the shield chip with its value at
  the row's right end and, on a foe, its intent icon (tap for the details). A boss's bar is 1.35x wide with a gold crown
  plate carrying its name and a BOSS badge; the Titan's is 1.6x wide, above its head. No names by default (a tap on a
  bar, or Settings > Battle > Show names, puts the name in the icon row). On a manual turn a target's bar carries
  ▲ WEAK / ▼ RESIST in its icon row.
- **A bar never sits on a body or on another bar.** Bars are placed highest first; each takes the cheapest free spot
  (10 units sideways, 8 up, up costs 1.6x) clear of every other unit's body and every placed bar, with 3 units round
  each bar and 6 round a boss's or the Titan's (`UnitBar.Resolve`). The Titan's body behind the team is not an obstacle
  for the heroes' bars. The rules (`Core/LayoutRules`) are measured between units standing at their spots.
- **Nobody at any screen edge, feet included** (stage 12 gate, B9). The battle camera fits the line-up, whole bodies and
  0.68 of each unit's width either side, to 94% of the width (`BattleLine.View`) and backs off while a real model still
  touches any edge. Heroes stand at least 18% of the height on landscape phones, 15% on other landscape shapes (`LayoutReport.MinHeroFor`; its 8% portrait rule only covers a tall PC window); the real build checks it at every matrix shape. In Titan fights the shipped worm view crops the team at the waist by design, so there only the sides and top count. Portrait bars are 0.68 as wide (`UnitBar.CompactK`) and a portrait boss shows its BOSS badge without the crown plate. Bars keep 2 units clear of every other body (`UnitBar.BodyGap`).
- No turn strip: the soft ring under the unit whose turn it is is the only turn cue (no rune disc, no element discs).
- Floating numbers rise from the hit unit itself (its upper body, under its bar) with a dark outline; they stay with
  their unit (`NumberLayout.Orphan`: within 2 of their heights sideways, a few rows up or down) and never sit on a bar
  for their whole rise (`NumberLayout.PlaceBattle`; a number with no room to rise fades in place). Heals are 65% of a
  damage number; WEAK / RESIST is a tag beside the number; identical status words in one instant are one line over the
  group; shields show on the bars, not as floating text. Combat text says what changed and by how much: every effect
  word carries its value ("Turn Meter -30%", "Pulled: Turn Meter -20%", "2 debuffs cleansed").
- A tall PC window (portrait, no longer a checked shape) looks straight across the lane from behind the allies, each row in two staggered ranks (`BattleLine.PortraitSlots`; allies at the bottom, foes at the top) with a wider
  lens; the same bar and number rules hold, figures are smaller (the row runs across the narrow side).
- Map labels take the first free spot round their medallion, clear of every medallion, label, the title ribbon and the
  counter, inside the map (`MapLayout.Labels`); medallions are sized from the painting's height (`MapLayout.MedalSize`).
- Check layouts by measured boxes (`SBLAYOUT`, `SBPLATES`, the rule tests) and by looking at the frames; metrics alone
  have missed a plate on its own unit's head (L068). The battle rules run offline (`Tests~/BattleLineTests`, every shape)
  and in every real build (the battle layout tour at 2000x923 in the smoke gate: a BROKEN `SBLAYOUT` line fails it).

## 7. Touch

- Every tappable thing is at least `Ui.Tap` (48 dp) on its short side; small visible icons get a 48 dp invisible hit box.
- A label that is also a target (a map label, a stage row) is its own hit box; hit boxes never grow to cover a neighbour.

## 8. Text over the 3D scene

- HUD text over the battle sits on a backing at least `Ui.HudBacking` (90%) opaque: a bright sky disc, torch or skill
  flash behind a 60% pill washed "Round 1" out.
- Full-screen flashes fade out and cannot chain (`SkillFx.CritFlash`: peak 0.1, faded, at most one per 0.6 s); the old
  flash held full strength and restarted on every crit, which washed 11-1 out in green.
- Menu text over art uses `Ui.TextOnArt` (a dark pill sized to the fitted text).

## How to check a layout change

1. `cd unity/Tools~/models && node prepare-models.mjs`, then `cd unity/Tests~ && dotnet run -c Release`: the
   "Layout standard" section runs every rule at every shape.
2. One real build (workflow_dispatch on the branch, once: L005), then open the `sigilbound-unity-matrix` artifact's `matrix/<shape>/` (its own job since L221) and
   look at every frame, with its `shots.log` (`SBMATRIX`, `SBFIT`, `SBPLATES`, `SBFLASH`); battles also in
   the `sigilbound-unity-layout` artifact's `layout/` (`SBLAYOUT`; its own job, with the phone tour, since L223).
3. Compare the owner's shape (`phone-s26-land`, 2000x923) with the owner's screenshot when one exists.
