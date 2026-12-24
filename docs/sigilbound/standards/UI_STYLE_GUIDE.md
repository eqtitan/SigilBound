# Sigilbound UI style guide (the painted look)

Extends `UI_STANDARD.md` (the bar: every display, readable text, touch, battle readability, accessibility) and
`docs/sigilbound/art/UI_LAYOUT.md` (layout mechanics). This file says **what every menu and screen looks like**, so all
of them read as one hand-painted game. Floors for text size, contrast and colour-blind modes are owned by
`ACCESSIBILITY_AND_L10N.md` (access-l10n lane); this guide never sets a value below them.

Owner of this file: the UI art director. Code lives in `Client/Ui.cs` (components), `Client/Skin.cs` (painted 9-slices),
`Client/Palette.cs` (tokens), `Core/UiLayout.cs` (content rects, testable), `Resources/Skin/` (art, borders in `skin.txt`).

**The one rule behind all the others (L017):** a look is fixed in the shared component, never in one screen. A screen
that needs something new adds it to `Ui.cs` with a name, and every screen gets it.

## 1. Palette tokens (`Client/Palette.cs`)

Chrome is a neutral dark slate; warmth comes only from gold trim, painted frames and the art. Never invent a hex in a
screen; add a token here first.

| Token | Hex | Use |
|---|---|---|
| `Bg` | #0e1013 | screen backing behind panels |
| `Panel` / `Panel2` | #181b20 / #21252b | panel fill / raised fill (hero and preset cards) |
| `Card` / `CardAlt` | #1a1d22 / #16191d | list rows; alternate or claimed rows |
| `Well` / `WellFocus` | #0b0d10 / #101318 | text fields, segmented bars, map frames, empty slots |
| `Line` | #4a3d2e | hairlines and drawn-panel borders (fallback only) |
| `Text` | #f1e9da | body and titles on dark |
| `Dim` | #b0a48f | secondary lines (rewards, hints); never for the only copy of a fact |
| `Gold` / `GoldDark` | #f2c45c / #b3802a | screen titles, highlights, "selected", amounts you get |
| `Trim` / `TrimHi` / `TrimLo` / `Bronze` | #b88a3e / #ffe2a0 / #6b4b1c / #5c4a30 | drawn rims, studs, plain-card edges |
| `Good` / `Bad` | per colour mode | gains / losses, the red count badge (`Accessibility.GoodBadHex`) |
| `Element(e)` | per colour mode | Flame #e8553a, Gale #3fb57a, Tide #3a8ee8, Light #e8c23a, Shadow #9a5ae8 (default mode) |
| `Rarity(r)` | per colour mode | Common #9aa3ad, Rare #4aa3ff, Epic #b46cff, Legendary #ffb02e, Mythical #ff3b5c (default mode) |

Feature accents are allowed only as a **rim or a title colour on the shared frame**, never as a new panel family:
the Ember Orchard's ember red (`OrchardEmber`), the summon shard tints, a chapter's scene tint (`ChapterCard`).

## 2. Type scale

Two faces only:
- **Display: Cinzel (bundled, `Resources/Fonts/Cinzel-*.ttf`).** Screen titles, ribbon banners, modal titles, button
  labels, big numbers on result screens. Caps-friendly; never for paragraphs.
- **Body: SigilBody (bundled, `Resources/Fonts/SigilBody-*.ttf`; `unity/Tools~/fonts/make-body-font.py` builds it from Proza
  Libre at Arial's line width, with the game's symbols merged in).** Everything you read in a sentence: descriptions, reward
  lines, stats, list rows. Text a player typed in a script it lacks falls back to the system face (`Ui.PlainText`, `Ui.Field`).

| Role | Face | Size (units, at Default text size) | Colour |
|---|---|---|---|
| Ribbon banner (tab roots) | Cinzel Bold | 19-20 | #f3dfa6 on the ribbon |
| Screen header title (sub-screens) | Cinzel Bold | 18, fits down to 13 | `Gold` on the dark pill |
| Modal / panel title | Cinzel Bold | 18-22 | `Gold` |
| Card title, row title | sans Bold | 15-16 | `Text` (`Dim` when locked) |
| Button label | Cinzel Bold (sans when Cinzel lacks a glyph) | 15, shrinks to fit, one line for one word | per button kind |
| Body | sans | 13 | `Text` |
| Secondary line | sans | 12 | `Dim` |
| Smallest anything | per `ACCESSIBILITY_AND_L10N.md` | 12 (11 only where that file allows) | |

Text never sits on a painted border: it goes inside `Ui.CardInner` / `Ui.CardContent` / `UiLayout.FrameInner`.
One-line text shrinks, then ellipsizes (`Ui.FitLine`, L111). Text over the 3D scene always has a backing
(`Ui.TextOnArt`'s pill or a panel).

Both faces are bundled, so shots match phones. A new symbol in game text must be added to the body font first (the font test
in `MenuLayoutTests` lists the ones it holds).

## 3. Components (use these; nothing else draws chrome)

| Component | Call | Looks like | Rules |
|---|---|---|---|
| Primary button | `Ui.Button(r, label, Kind.Primary)` | gold painted plate + centre ornament, dark label | one per screen or modal, last (right) in a row |
| Secondary button | `Kind.Secondary` | dark painted plate, cream label | everything else that is an action |
| Danger | `Kind.Danger` | red painted plate | destructive or stop only, always confirmed |
| Chip / selected chip | `Kind.Chip` / `Kind.ChipOn` | small plate; ChipOn adds the gold rim, wash, underline and check | filters and toggles; ChipOn is the only "selected" look |
| Hero card | `App.HeroCard` | portrait filling a `Ui.Row` frame, rarity rim and letter, element, stars, name, level and power on a dark foot; a dark silhouette when undiscovered | Heroes and Codex grids (`MenuLayout.Cards`) |
| Picture card | `App.DrawModeCard` | a painting (`Ui.Picture`) inside the frame, dark head for the title, medallion and status at the foot (`Ui.Shade`) | Battle modes and Trials |
| Ghost | `Kind.Ghost` | invisible | tap area over drawn content |
| Tabs | `Ui.Segmented` | well bar with a gold selected segment | 2-4 tabs, equal widths |
| Big panel | `Ui.Card(r)` / `Ui.Panel(r)` | painted `card` / `panel` frame, darker centre | content inside `Ui.CardContent(r)` |
| List row / feature card | `Ui.Row(r, fill, border)` | the painted `card_small` frame at `UiLayout.CardFrameK`, the row's tint inside the gold, a meaningful border colour as a soft inner rim (60%) | the one list-row look: chapters, groves, Orchard cards, summon shards, codex tiles. Content inside `Ui.CardInner(r)` (about 9 units in) |
| Plain panel | `Ui.Panel(r, fill, border)` | drawn rounded box | toasts, wells, button bars and panels whose content sits within 9 units of the edge |
| Small card | `Ui.SmallCard` / `Ui.CardFrame` | `card_small` frame over a dark fill; rarity rim, selected mark | hero, preset and gear cards |
| Locked card | `Ui.LockedCard` | the same `card_small` frame, dimmed; lock icon; the reason in words; progress bar | never faded with GUI.color; readable disabled text |
| Sub-screen header | `Ui.ScreenHeader` | Back button + Cinzel gold title on a dark pill | every sub-screen (UxRules rule 2) |
| Tab-root title | `Ui.Banner` | the painted ribbon | Home, Battle, Heroes, Summon, Trials roots |
| Text over 3D | `Ui.TextOnArt` | text on a dark rounded pill | anything over the scene |
| In-team mark | `Ui.TeamChip(r, "#2")` | well chip, gold rim, check and the slot number | rows with no room for "In team #N"; the same check and gold as the selected look |
| Count badge | `Ui.Badge` | red disc, white number | only for "something to collect" |
| Neutral dot | `Ui.NeutralDot` | small neutral dot | "something waiting", nothing to claim |
| Progress bar | `Ui.Bar` | rounded track + fill | always an empty track visible |

**Painted 9-slice rules (Skin.cs).** A plate, its ornament and its label are drawn from the same rect, and nothing may
move one without the others. Edge snapping moves an edge by half a pixel at most, and never round-trips through
`GUIUtility` screen conversions (stage 13: plates sat 20 units above their labels on every scrolling screen; L178).
The SBFRAME line in the matrix tour fails the smoke gate when a frame drifts more than 1 px from its rect.

## 4. Spacing and layout

- 8-unit rhythm: 8 between frames (UI_STANDARD), 14-16 screen padding (`Pad`), 12-14 inside a frame's content rect.
- Touch targets at least `Ui.Tap` (48 dp); smaller plates get a larger hit rect (`Ui.HitRect`).
- Lists scroll inside `Scroller`; the header and the screen's primary action stay in view (L141).
- Landscape pages use the whole width: rects come from `Core/MenuLayout.cs` (tested at every shape), and `App.MenuBackdrop`
  puts a dimmed painting behind them. Cards that stand side by side in panes use the slim frame (`App.Column` sets
  `Ui.SlimCards`), because the big gold frame paints 21 units outside its rect.
- An overlay drawn inside a screen sets `Ui.Cover` (L149).

## 5. Icons

- One family: **painted medallions** in `Resources/Skin/icons/` (warm rim light, dark outline, readable at 16 units).
  Code-drawn `Icons.Draw` glyphs are for UI symbols only (back, lock, check, next, star).
- Sizes: 16 (inline with text), 22 (row lead), 32-44 (cards, nav), 60+ (feature tiles).
- Never a font glyph for a symbol (rule 10: phone fonts lacked them).
- Meaning never by colour alone: element, rarity and buff/debuff pair colour with shape, letter or icon
  (access-l10n O1/O2 for battle).

## 6. Motion

- Press feedback within 100 ms (the plate darkens or swaps to `_pressed`); hover only on plates.
- UI moves ease out, 120 ms (small: chips, toggles), 200 ms (panels, toasts), 300 ms (screen-size reveals). Nothing
  bounces more than once.
- Celebrations (summon, awakening, milestone) may run longer but are skippable by a tap.
- The timings and curves are `Core/UiMotion.cs`, the drawing `Client/Motion.cs`. Slides and pops are applied on Repaint only,
  so a tap during one lands where the button ends up. Film them with `-sbShotsVideo -sbCapture="menus:show=pages;menus:show=summon"`.
- Reduce Motion: no slides, scale pops or shakes; fades only. No full-screen flash faster than 3 per second (L110).

## 7. Rarity treatment

| Rarity | Colour (default) | Letter | Frame | Extra |
|---|---|---|---|---|
| Common | #9aa3ad | C | bronze `card_small` | none |
| Rare | #4aa3ff | R | rarity rim | none |
| Epic | #b46cff | E | rarity rim | none |
| Legendary | #ffb02e | L | rarity rim | gold sheen on reveal |
| Mythical | #ff3b5c | M | rarity rim + ember accents | aura and fanfare on reveal (stage 11) |

Always the letter tab (`Ui.RarityTab`) and stars alongside the colour. Rarity colour is a rim or a name colour, never
a whole panel fill.

## 8. Empty and locked states

- An empty list shows one line saying why and one action ("No heroes in this team yet" + "Auto-equip whole team").
- A locked thing says how to unlock it in words and, when known, shows progress (`Ui.LockedCard`).
- "Coming soon" uses the locked card, never a blank panel.

## 9. Screens that break the guide (audit of stage 13 smoke run 47488163576, all 13 shapes), worst first

| # | Where | What breaks | Status |
|---|---|---|---|
| 1 | Every scrolling screen: Titan, dungeons, hero page, Renown, Heroes filters, team setup, achievements, settings | painted plates and frames about 20 units above their labels on phones; panels over the header | fixed on stage/13 (28a6ae18, L178); confirm SBFRAME clean in the next build |
| 2 | Campaign and Hard chapters, Orchard groves and cards, summon shard panels, codex tiles, dungeon floors and Trials locked cards | flat slate or tinted boxes next to painted frames: two card families | **batch 1** (`Ui.Row`, `Ui.LockedCard`); Friends panels and toasts stay plain on purpose |
| 3 | Every sub-screen header (Achievements, Quests, Titan, Dungeons, Arena, Orchard, hero page, Renown, Calendar) | title in the sans face while banners, modals and buttons use Cinzel (the code comment promised serif) | **batch 1** (`Ui.ScreenHeader`) |
| 4 | Campaign stage sheet, phone landscape | an empty black panel beside the stage sheet | batch 2 (check with bugs-gaps first) |
| 5 | Battle | element by badge colour only; 11-unit status icons | access-l10n lane (PR #137, O3) |
| 6 | Text everywhere | three text floors (12, 11, 10) | access-l10n lane (O4) |
| 7 | Results | six buttons in one row, two of them toggles drawn as buttons | batch 2 (toggles as chips) |
| 8 | Orchard | its own red panel family | batch 1 brings it into the shared frame with an ember fill; the accent stays |
| 9 | Tours | summon, arena, settings and results are shot at 1280x720 only, not in the phone tour or the matrix (L139) | batch 2 (tour lists) |
| 11 | Hero list rows, achievement rows, Home achievements line | name, info line and "In team #N" cut at every shape even in English; achievement "Title · description" cut (access-l10n A6, O7) | **batch 2**: team as a compact "#N" chip, rarity word dropped before cutting (the letter tab shows it), achievement description on its own line, Home line shortens |
| 10 | Typography in shots | CI sans in italics, so shots don't match phones | fixed: SigilBody is bundled (about 140 KB for both weights) |

There is no shop screen (the game has nothing to buy); shop styling is out of scope until one exists.

## 10. Sign-off

Each batch: matched before/after from one real build at the owner's phone shape (2000x923) and the matrix, the
independent `reviewer`'s SHIP, the layout gates green (SBLAYOUT, SBFIT, SBTOPBAR, SBFRAME), then the owner's
GO / NO-GO through the lead.
