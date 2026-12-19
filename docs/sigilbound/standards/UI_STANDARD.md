# UI, UX and accessibility standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01: one dynamic layout standard that works equally well on every native display, raised to AAA level.
The screen-fix session's layout doc (`docs/sigilbound/art/UI_LAYOUT.md`, step 138) holds the layout mechanics; this file sets
the bar it must meet. Rules marked **[test]** are enforced by UxRules / `unity/Tests~` at every shape of the display matrix,
and shot by the smoke tour's phone pass.

## 1. Every display

- **Landscape only:** phones and tablets are locked to landscape, either way round (owner, 2026-12-18, decisions/landscape-only).
- **Display matrix:** phone landscape at 16:9, 19.5:9, 20:9 and 21:9 (including 2000x923 and 2340x1080), tablet 4:3 landscape,
  and desktop 16:9 and 21:9. No screen is "done" until it passes on every shape. **[test]**
- **Safe areas:** nothing interactive or readable under a notch, punch-hole, rounded corner or gesture bar.
- **Scale from the short side**; layouts reflow (they don't just shrink) between narrow (4:3) and wide (21:9) landscape.

## 2. Readable text

- **Minimum sizes:** body text 12 units (about 12 sp on a phone), battle numbers and labels 12, headings 16 or more. **[test]**
- **Fit:** text shrinks to its floor, then ellipsizes; it never clips, overlaps or runs outside its frame. **[test]**
- **Contrast:** text at least 4.5:1 against its background (3:1 for large text), checked on the busiest backdrop it sits on. **[test]**
- **Localisation-ready:** every label leaves room for 30% longer text; no text baked into images.

## 3. Touch and input

- **Touch targets** at least 48 dp (about 9 mm) with 8 dp between them; the primary action sits in thumb reach (the lower right in landscape). **[test]**
- Every button gives feedback on press (state change within 100 ms); no hover-only information on touch devices.
- Back always works and never loses progress; destructive actions (release, sell, reset) confirm.

## 4. Battle readability

- The owner-approved battle layout (mockup round 6, 2026-12-03; UI_LAYOUT.md 6): one diagonal row per team seen from the
  allies' flank, a camera fitted to 94% of the width, a small HUD (Pause, round and timer, Auto and speed) and nothing else
  in the middle of the screen.
- One slim bar per unit just above its head (level badge, health over the turn meter, up to three status icons, shield
  chip, intent icon; a boss's crown plate and BOSS badge). **No bar on a body, no bar on a bar, nobody at the screen's
  edges (feet included), heroes at least 18% of the height on landscape phones (15% other landscape), checked at every display shape in the real build.** **[test: BattleLineTests at every shape; the
  battle layout tour's SBLAYOUT lines in every real build, where a BROKEN line fails the smoke gate]**
- Damage numbers and words rise from the hit unit with an outline, stay with it and never sit on a bar for their whole
  rise; heals at 65%; identical words in one instant merge; WEAK / RESIST as tags; every effect word has its value.
  **[test: no orphan numbers, no number on a bar: BattleLineTests and SBLAYOUT]**
- Whose turn it is (the soft ring under the unit; no turn strip), what the enemy intends (the intent icon on its bar) and
  what a skill will do are all readable in under a second.

## 5. Accessibility

- **Colour-blind safe:** element, rarity and buff/debuff never rely on colour alone (shape, icon or text too); checked with
  deuteranopia, protanopia and tritanopia simulation.
- **Settings:** text size (100-130%), Reduce Motion (no shake, no flashes faster than 3 per second), screen-shake level, battle
  speed, colour-blind mode, subtitles for spoken lines, haptics on/off.
- **No information by sound alone**; every sound cue has a visual one.

## 6. Sign-off

- Each screen change ships with before/after shots at the owner's phone shape and the matrix, and the [test] lines green.
