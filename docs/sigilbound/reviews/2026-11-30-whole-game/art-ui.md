# Sigilbound art / UI / UX review - main 3e4a408 (smoke run 46481287559)

Reviewer: art-director agent. Review only: no repo file changed, nothing run in Tests~ or prepare-models.
Evidence folder: `<scratchpad>/smoke-46481287559`
(referred to by file name below). Crops and contact sheets I made: `.../scratchpad/sheets/` (crop-66-odo.png, crop-67.png, crop-71.png, gal-*.png, sky-*.png, titan-*.png, capes.png, puzzle2.png).

I looked at every PNG screen: 01-20 one at a time, gallery 21-60 as 2x2 sheets, 61-102 (arena, story, lair, sky, creature, Titan) as sheets plus full-size for 66, 67, 68, 69, 83, 84, 88 and 101. I also looked at the cape idle frames and the puzzle frames (975-984). I did not go through the ~1,100 clip-*/pilot-* frames one by one: those belong to the character TD's pass.

Docs read: brain MAP.md; lessons L011, L017, L025, L028, L055-L062, L068-L070, L074, L075; ART_DIRECTION.md (checklist and hero table).
`docs/sigilbound/brain/battle-layout-review.md` **does not exist** on main. L068 gives its evidence as "laptop_review/layouts/ (not committed)" plus a claude.ai artifact, and nothing in the repo mentions "layout B". I reviewed layout B from BattleLayout.cs (Spacing 2.8, RowGap 6.6, RowBend 0.6, Three-quarter yaw 15 / pitch 38 / Tz 1) and from the shots.

## What the shots are (read this first: it changes how much they prove)
- **Every PNG is 1280x720 landscape** (105 of 105; workflow `.github/workflows/sigilbound-unity.yml:387-388` runs xvfb at `-screen-width 1280 -screen-height 720`). The run has no portrait frame and no phone-aspect (19.5:9 / 20:9) frame.
- **The run uses desktop UI scale.** `Ui.cs:21` sets `RefH => Application.isMobilePlatform ? 480f : 600f`. The CI player and the editor are not mobile, so every shot uses 600 units of height. A phone uses 480, so all HUD and menu elements are **25% larger relative to the screen** on a phone than in any shot or editor measurement.
- **The run is at the auto-guessed Medium tier, while the log says "tier=Ultra".** `ShotsMode.cs:1002` prints `QualitySettings.names[GetQualityLevel()]` (Unity's level name), not the game's `Quality.I.TierName`. `Quality.cs:80-86 GuessTier` returns 1 (Medium) for a 4-core / 16 GB runner. The hero meshes confirm it. In battle-mid the allies draw `Face_LOD1` meshes (Pell's full mesh is named "Face", and HdKey only adds "|l1" for allies at Tier <= 1, `HeroModels.cs:684-689`), and no full "Face" mesh appears in any SBBUDGET line. So the battle shots use renderScale 0.75, MSAA 2x, 1 shadow cascade, 16 m shadows and LOD1 heroes. That is roughly what a 4-7 GB phone gets, which makes them useful, but they are not Ultra. The cape section forces High and logs it correctly.

---

## HIGH

### H1. Floating combat text covers enemy name plates and HP bars (known; worse than "Regen")
- Evidence:
  - 67-battle-mid: "Regen" sits on "Hollow Kettle" and "Hollow Velka".
  - 66-battle-start: "61" covers Kettle's plate.
  - 68-combat-ui: "Enrage x3" covers Odo's plate.
  - 76-story-light-6: "2,267 WEAK!" and "1,430 RESIST" cover the enemy plates and bodies.
  - 980-983 puzzle frames: "729" and "Hell's Puzzle" cover Warlord Morwenna's plate for the whole ult.
  - 78-lair-reveal-1-battle: "SPD Up" and "Turn Meter +" are stacked over three enemy plates.
- Code:
  - `Vfx.cs:154`: `top = Screen.height * 0.12f` is the only reserved band.
  - `Core NumberLayout.Place` (called at `Vfx.cs:155`) avoids other numbers but not the unit tags (`BattleController._tags` / `_placed`, `BattleController.cs:1452-1480`).
  - Anchors sit at the head tag (`NumberAnchor`), so the numbers start on the plates.
- Fix:
  - Pass the placed tag rects (and the turn bar / round pill bottom) into `NumberLayout.Place` as obstacles, and move numbers sideways or below the plate when they would cover one.
  - Anchor damage at the body centre, not the head tag.
  - Route buff and debuff words ("Regen", "SPD Up", "Turn Meter +") to a small icon pop on the plate's status row instead of big floating text.
  - Add a rule test that no number box intersects a tag rect at 16:9 and 20:9 (mobile scale).

### H2. Phones get a 25% bigger HUD than any test, so layout B's "0 plate collisions" doesn't carry over
- Evidence: arithmetic from the code.
  - `Ui.cs:21` gives RefH 480 on a phone and 600 on desktop.
  - `BattleController.cs:1455`: `minY = top + 192 + dy` puts the plate floor at 192/600 = 32% of the screen in the shots but 192/480 = **40%** on a phone.
  - Every far-row plate whose head projects above that line is pinned to `minY - 30` (`:1479`, after at most 8 upward nudges). This is the mechanism behind L068's 8 collisions.
  - The camera fit (`BattleLayout.FitDistance`, NDC |y| <= 0.84) does not know about RefH.
  - L068's "0 collisions (was 8)" was measured in the editor, which is not a mobile platform, so it ran at RefH 600.
- Text size (in units; dp worked out for a 360x800-dp phone):
  - Landscape: 1 unit = 360/480 = 0.75 dp. The 11-unit text used for every plate name, level badge, turn-bar name, enrage pill and skill caption (18 call sites in `BattleController.cs`, for example `:1486`, `:1445`, `:886`) renders at about **8.3 dp**.
  - Portrait: 1 unit = 360/390 = 0.92 dp, so 11 units is about 10.2 dp.
  - Both are under the usual 12 sp floor. The 12-unit menu body text is 9 dp in landscape.
- Tap targets are fine: `Ui.Tap` is 48 dp (`Ui.cs:50`). The battle ghost tap rects are 90x60 units (67x45 dp landscape). The status-icon hit box was widened to Tap (`:1499`).
- Fix:
  - Make minY follow the real HUD bottom (turn bar + banner rect) instead of a constant.
  - Measure plate collisions and number overlap with a forced mobile scale. Add a ShotsMode or UxRulesTests switch that makes `RefH` 480 even off-device, and re-run L068's four-fight metric with it.
  - Raise the battle text floor to 12-13 units in landscape. Ui.TextGrow exists for the plate width; the font needs the same.

### H3. The smoke gate cannot see phone-size problems (portrait, phone scale, true tier)
- Evidence: the "What the shots are" section above. There are no portrait frames anywhere in the run.
- Code: `.github/workflows/sigilbound-unity.yml:387-388` (1280x720 only), `ShotsMode.cs:1002` (wrong tier label), `Ui.cs:21` (desktop RefH).
- Fix:
  - Add a second tour pass at a phone aspect: xvfb 720x1600 portrait and 1600x720 landscape, with the mobile RefH forced.
  - Log `Quality.I.TierName`, and pin the tier per tour step (High for the art review, Medium as "typical phone").
  - Keep the 1280x720 pass for continuity.
  - This is the L025 / L027 problem again at a larger scale.

### H4. Odo reads blocky and noisy in every battle, and he is the starter nearest the camera
- Evidence:
  - crop-66-odo.png and crop-67.png (from 66 and 67): stair-stepped silhouette, a broken dotted green rim, and a smeared back texture.
  - 101-titan-5 and 102-titan-6: Odo's back fills the bottom-right corner, pixelated.
  - 21-gallery-1 and 03-home: from the front at menu distance he looks fine.
- Cause, as far as I can tell from the files:
  - Odo is an image-to-3D triangle soup (mesh "geometry_0", 15,825 tris, no LOD1; L074 says soups don't simplify).
  - He has **no normal map** and a 1024 px albedo: `Tools~/models/heroes_hd/SB_Hero_odo_HD.glb` with albedo only, 110 KB JPEG, KTX2 177 KB, GLBZ 521 KB.
  - The back of an image-to-3D texture is invented, and the Three-quarter view shows allies from behind.
  - Medium tier renders at 0.75 scale, so his edges alias. Flat-shaded soup normals make the facets visible.
  - 40 of 159 HD heroes ship without a normal map (odo, brannoc, nettle, maelis, poppy, benedict, lazlo, aveline, ...). Every soup hero has the same risk, Odo just stands closest.
- Fix:
  - Rebuild Odo through the art pipeline from his portrait, front and back views (owner decision: one generation), or move him to a kit build. As a stopgap, weld the soup and recompute smooth normals before shipping (prepare-models step), and bake a normal map.
  - The starting team's front-right slot is the most-seen spot in the game. Prefer a clean model there.
  - Size note: Odo is 521 KB GLBZ + 177 KB KTX2, within budget. A rebuild should stay under 700 KB.

### H5. Titan "Worm's-eye" view: heroes cut by the frame, and Pell's tag unreadable on the Titan's glow
- Evidence:
  - 98/99/101/102-titan-*: Ysolde is cut at the left edge, Odo's mantle fills and leaves the bottom-right corner, and every hero is cut at the hips.
  - In 101-titan-5, "Pell" (white, 11 units) sits on the Titan's bright cyan chest glow and can't be read.
  - The "Auto battle" label sits on Odo.
  - The ART_DIRECTION checklist line "full team visible, nothing clips the screen edge, HUD tags don't cover faces" fails here.
- Code:
  - `BattleLayout.cs:302-321 WormView` and `:324-333 WormHeadsIn` only require chest/head/tag points of 4 nominal slots inside |x| <= 0.95. Wide heroes (Odo, 1.24 wide) and bodies below the chest are not checked.
  - `BattleController.cs:1486` draws plate names with no backing.
- Fix:
  - Give every plate name a dark rounded backing (the `Ui.TextOnArt` treatment, `Ui.cs:159-168`) or a 1-unit outline. Unbacked white text fails on bright sky, glow and the Glass Wastes beige (73).
  - In the worm view, check each ally's real screen bounds (not a nominal slot), widen hfov until the end heroes' shoulders are in, and drop the allies' tags to a strip under the Titan instead of over its body.

---

## MEDIUM

### M1. Enrage pill text clipped at both ends
- Evidence: 68-combat-ui reads "ound 12 · Enrage x3 +30% dmg -30% hea".
- Code: `BattleController.cs:882-886`: fixed `w = 262` with 11-unit centred text. Larger text sizes make it worse.
- Fix: size the pill with `CalcSize`, or use two lines ("Enrage x3" / "+30% dmg · -30% heal"). Drop "Round N" from the detailed variant.

### M2. Menu text overflows or truncates without an ellipsis (the L017 / L028 class, new instances)
Each line gives the screenshot, what is wrong, and the code.
- 06-heroes: "Ysolde Emberlash Lv 1" loses "Lv" under "In team #1". The 12-unit right-aligned tag in a 74-unit box overflows left. `Screens.cs:410-412`.
- 15-prep-arena / 18-prep: preset cards read "Team 1 · empt". `PrepScreens.cs:258`: one clipped 12-unit line in the card frame.
- 08-trials: the footer is clipped on both sides ("resets daily. Every reward ... there is not"). `TrialsScreens.cs:43`: centred `TextOnArt`, no wrap, wider than the 390 column.
- 08-trials: the Titan card title "Kharvok the Ashen Titan" is cut by "3 left".
- 13-dungeon: the second line of "Reward ... (a loss doesn't use a run)" is cut in half. `TrialsScreens.cs:71`: wrap on, but the rect is 20 high.
- 12-titan: the Faultline Leap lore ("...that slows them.") overlaps the "Hits all enemies for 80% ATK" line. `Screens.cs:654-655`: the lore gets a fixed 36 units, but 3 lines of 11-unit text need about 42.
- 09-achievements: names and progress start on the copper frame edge, and lines are cut ("Skill T", "Clear the whole campa"). `ExtrasScreens.cs:136-139`: fixed offsets from the outer rect (r.x + 12, r.y + 4 / 25 / 33). This is the exact pattern L028's Prevention rule forbids; it should lay out inside `UiLayout.FrameInner`.
- 03-home: the Achievements subtitle is cut ("rewards for mileston").
- 16-campaign-stages: enemy names cut to "Au...", "Ta...", "Va...", and "Gear 45%" runs under the coin icon. `PrepScreens.cs:177` (`L.Gear`).

Fix:
- Make `Ui.Text` with `wrap=false` shrink-then-ellipsize by default (the `Ui.OneLinePx` route), and size multi-line boxes from `CalcHeight`.
- Extend UxRulesTests from "label room for the Team button" to every static string on these screens, at Default and Large text.

### M3. Hero screen: the hint is hidden and the hero is small
- Evidence: 10-hero. "Drag to spin · tap to attack" is drawn under the Level card's painted top edge, the hero is about 200 px tall with his feet on the panel, and the screen shows no portrait or card art.
- Code: `Screens.cs:436-437` (`y += 230`, hint at `y - 20`; the next card's frame ornaments rise above its rect).
- Fix: put the hint inside the 230-unit stage area (top), give the stage more height in landscape, and show the 384x512 portrait (it exists for all 158 heroes) beside the 3D figure.

### M4. A hard-edged light-grey quad appears beside the front-right hero in every battle
- Evidence: 66, 67, 68, 71, 81-89, around x 835-880, y 500-640 at 1280x720. It is a vertical light patch with straight edges outside the ring, right of Odo (see crop-66-odo.png).
- Not explained from code. My best guess is the edge of the main-light shadow map's coverage at Medium (1 cascade, 16 m shadow distance, `Quality.cs:118-120`), where the far side is unshadowed and lighter. It could also be a proxy mesh casting a shadow.
- Fix: re-shoot one battle at High and at Low. If it moves or vanishes, tune cascade split and shadow distance for the Three-quarter view (layout B's steeper camera puts the near corner farther away).

### M5. Real sun: a noon sky reads as sunset
- Evidence: 84-sky-ny-1200-up and 90-sky-sydney-1200-up show salmon-lit clouds and a salmon horizon under a navy zenith with a white noon disc. 83-sky-ny-1200 looks hazy and dusky.
- Code:
  - `SolarClock.cs` `SkyColors.Of` (about 318-337) returns the stage's authored palette unchanged for elevation >= 25. Thornwick Road's authored mood is evening.
  - `SceneryPaint.cs:114` lights the clouds with `L(horizon, sun, 0.6)`, the stage's warm sun colour.
- Fix: under the real sky, ease the day key toward a neutral daylight horizon and zenith (keep about 30% of the stage tint), and take the cloud lit colour from the band's SkyLook sun colour. Keep the authored palette for stages that are night or storm by design.

### M6. Night and storm stages are near-black, and heroes read as silhouettes
- Evidence: 74-story-crown-6, 91-sky-lair-ny-1200, 85/87-sky-ny-1730/2200. The Stormcrown landmark is invisible in 74.
- Code: `SolarClock.cs` SkyLook Night: hero fill 0.30 and ambient 4B4D69 (SBSKY lines). L060 is still open on exactly this question.
- Fix: raise the night front fill to about 0.45 and add an element-coloured rim on heroes at night (it also helps the "element colour in the rim" readability rule).

### M7. The chapter landmark sits directly behind the enemy row
- Evidence: 71 (mill), 75 (bell tower), 76 (lighthouse), 73 (spires). Enemy plates, the pink Hollow outlines and floating numbers all land on the busiest art in the frame.
- Code: `SceneGen.FrameLandmark` and the background band (L070).
- Fix: frame the landmark off-axis (left or right third), or push it higher above the plate band.

### M8. The Hollow enemy outline breaks into dotted pixels
- Evidence: crop-67.png. The pink outline of Kettle and Velka is a broken dot pattern at 0.75 render scale.
- Fix: a wider, smoother fresnel rim (or an inverted-hull outline at a fixed screen width) so it survives Medium and Low. Check the outline in a High frame too.

### M9. Sameness and brief drift across the roster
- Evidence:
  - The same plank "door" shield on Hask (23), Malachar and Rowan (34-gallery-14), Gideon (43-gallery-23) and others.
  - capes.png: Clemence, Ottavia and Aurelia share one body, a beret, a pale cape, black trousers and a sword or round shield. Only the tint differs.
  - Aurelia no longer matches ART_DIRECTION ("winged helm, white tabard, blue cape, tower shield"). Her model has a gold beret, a gold cape and a round shield (961-cape-aurelia-idle, 24-gallery-4).
  - Several Gale/Moon heroes are dark-on-dark against the brown ground (Nyx 23, Hask, Kaito); their element disc is the only colour cue.
- Fix:
  - Give each shared-base hero one unique silhouette piece (headgear or prop), per checklist line 2.
  - Replace the plank shield with 3-4 shield shapes keyed to role.
  - Update the ART_DIRECTION hero table, or fix Aurelia's build to match it (owner call).

### M10. First impression: the starter choice has no faces
- Evidence: 01-intro. Three text-only cards over the painted castle, and the gold frame ornaments of neighbouring cards collide at the seams.
- Code: `Screens.cs:31` onward.
- Fix: add the existing portraits (`Portraits.Thumb`) to each card and give the cards about 8 units more vertical gap.

### M11. List screens float over the live 3D home scene
- Evidence: 06, 08, 09, 15. Heroes and the ring peek between and through the cards. In 15 Odo shows through the element-wheel panel.
- Fix: dim or blur the 3D backdrop behind list screens (or hide the lineup), and make those panels opaque.

---

## LOW
- **L1. Hover box over a 3D unit.**
  - Evidence: 70, 71, 81-89, a translucent rounded box behind the centre enemy.
  - Cause: the mouse sits at the screen centre in xvfb, and `Ui.cs:221-226 PressOverlay` paints a hover highlight on Ghost buttons (`Ui.cs:726`), including the enemy tap rects (`BattleController.cs:1246`). On Windows desktop players see the same floating box.
  - Fix: no hover on Ghost tap areas over the 3D view. ShotsMode should park the cursor off-screen.
- **L2. Wrong nav tab on arena prep.** Arena prep opened from Trials highlights the Battle tab (15). `App.cs:582` (`Screen == Prep` maps to Modes).
- **L3. Act I map framing.** The Act I map shows black side bars inside its frame (05, 16); Act II fills edge to edge (17).
- **L4. Stage row vs prep disagree.**
  - The stage row lists only the last wave (16, 1-1: Gorrum, Morwenna); prep shows two waves (18).
  - Velka shows a Tide icon in row 1-2 but a Flame icon in 1-1's wave 1 and in battle (66 "Hollow Velka" with a flame).
  - If enemies take the chapter element, the stage row should show it too.
- **L5. Name colour meaning differs.** Arena rival names are coloured by rarity (14); everywhere else, name colour means element.
- **L6. Modes screen.** Campaign and Titan cards share the same gold, and the Titan title shrinks to a tiny font (04).
- **L7. "Dusk" at dawn.** SBSKY logs band "Dusk" at 07:00. `SolarClock.cs:29,110` has no Dawn mood. This is naming only, but it misleads anyone reading tour logs.
- **L8. Look-up night frames.** 86/88 show a flat ground slab with an aliased edge meeting the sky, and a hard lavender ridge band. Only visible in Cinematic or look-up views.
- **L9. Release button style.** On 10-hero, Release (destructive) has the same plate weight as Lock. Use the Danger kind or move it off the hero's main row (`Screens.cs:433`).
- **L10. Settings scroll affordance.** Settings rows are cut mid-button with no scroll indicator (19).
- **L11. Stale docs.**
  - ART_DIRECTION.md still describes the web pipeline (Playwright at 390x844, `game3d/three3d.mjs`).
  - Its checklist has no Unity, CI-tour or phone-scale step, and the hero table has drifted (see M9).
  - battle-layout-review.md is referenced but not in the repo.
- **L12. Cape frames blocked.** The cape tour frames (895-961) are blocked by foreground heroes: Odo's frog hood covers the right third of every frame. QA tooling, not the game.

## Hero card art / missing art
- Portraits: all 158 roster heroes have `Resources/Portraits/portrait_<id>.jpg` (384x512). The comparison against the 158 gallery ids found none missing.
- Full card illustrations: none in the Unity game (`Resources/Heroes/` only holds a README about prefabs). Portraits appear only as 22-48 unit thumbs (lists, turn bar, results).
- Opportunities: show them large on the hero screen, the intro chooser and the summon reveal (the summon reveal isn't in the tour, so I couldn't check it).
- I did not check web `ART_FILES` against the Unity portraits.

## Things that worked
- Results screens (69, 72): clear, readable, consistent.
- Campaign maps (05, 17): handsome, and they match the UI skin.
- The real-sun disc is round, with the halo drawn (L059 fixed).
- The dome and arc band is gone (L062 fixed).
- In 84, the edge glow and disc are under the HUD.
- The turn-order bar is legible at 1280x720.
- The element discs under the heroes make teams readable at a glance.
- The Titan intro (96) is dramatic and well lit.

## Owner decisions needed
1. Regenerate or rebuild Odo (and decide whether image-to-3D soups may stand in the starter team's front slot). This uses art-pipeline credits.
2. Aurelia: keep the current gold-beret model and update the brief, or rebuild her to the brief.
3. Real-sun day palette: should a stage authored at evening turn into daylight at real noon (M5)? This is a design choice.
4. Raising the battle text floor (H2) makes plates wider and costs layout room. The owner should approve the size.

## Brain lesson candidates (not written: review-only task)
- **New:** "The smoke tour's `tier=Ultra` is Unity's quality level, not the game tier. CI auto-guesses Medium (LOD1 heroes, 0.75 render scale)." Systems ci, qa, hero-models. Evidence: `ShotsMode.cs:1002`, `Quality.cs:80-86`, SBBUDGET `hero:Face_LOD1` for allies. Prevention: log `Quality.I.TierName`; pin the tier per tour step.
- **New:** "Editor and CI lay the UI out at desktop scale (RefH 600). Phones use 480, so HUD collisions measured off-device understate phones by 25%." Systems ui, qa, scenes. Evidence: `Ui.cs:21`, `BattleController.cs:1455`, L068's editor measurement. Prevention: force the mobile RefH in layout metrics and tours. Related: L025, L068.
- **New:** "Ghost tap areas draw a desktop hover box; the xvfb cursor parked at the centre puts it over the middle enemy in every battle shot." Systems ui, qa. Evidence: `Ui.cs:221-226, 726`; shots 70, 71, 81-89.
- **Update L068:** add "re-measure at mobile scale (RefH 480) and on a phone before closing". Floating numbers vs plates is still open (H1). Note that the review page and laptop_review evidence are not in the repo.
- **Update L028:** the same fixed-offset text pattern is still live in Achievements (`ExtrasScreens.cs:136-139`), and clipped one-liners are on Trials, Dungeon, Heroes and Prep presets (M2). The UxRulesTests rule covers only the cards and the Team button.
- **Update L060 (open):** the real-build night frames (74, 85, 87, 91) still read near-black. Also, M5: day keeps the stage's dusk palette.
