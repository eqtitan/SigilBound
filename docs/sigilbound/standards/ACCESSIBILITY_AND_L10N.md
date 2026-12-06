# Accessibility and localization readiness (audit and standard, 2026-12-05)

Owner: the accessibility and localization session. This extends `UI_STANDARD.md` section 5 ("Accessibility") and section 2
("Localisation-ready"). Part 1 audits the game as built (main 7b8c148f, build 848, stage 15) against that standard,
using the smoke artifact of run 47474305681 at all 13 display shapes. Part 2 sets up localization: the plumbing that
shipped with this doc, and what is left. Part 3 lists the fixes as options for the owner. Nothing visible changed with
this doc. Every visible fix waits for the owner's OK (sent through the lead) with a before/after.

Measured with: CIEDE2000 after a Machado 2009 simulation (the same maths as `Tests~/AccessibilityTests.cs`), WCAG
contrast, `Accessibility.ApproxWidth`, the smoke tour's SBFIT lines, and the new `Tests~/L10nTests.cs`.

---

## Part 1 - Accessibility audit

### What already meets the bar (keep it)

| Area | What the game does | Where |
|---|---|---|
| Colour-blind palettes | Settings > Accessibility > Colour palette: Default, Red-green, Blue-yellow. Element, rarity, gear and good/bad colours. Worst element pair at least 20 apart (CIEDE2000) under the target simulation | `Core/Accessibility.cs`, AccessibilityTests |
| Element named, not only coloured | Hero list rows write the element ("Shadow", "Tide"). Menu chips use `Ui.ElementBadge` (painted medallion or glyph). Rarity has a letter (C/R/E/L/M) | `Ui.ElementBadge`, `Ui.RarityLetter` |
| Text contrast | Every text colour is lifted to 4.5:1 on the dark panel (`Ui.Readable`, Core `TextColour`). Dim text measures 6.9:1 on cards and gold 10.3:1 | `Ui.Readable` |
| Text size | Small / Default / Large / Extra large (90-130%). Shrink-to-fit, then an ellipsis, never an overflow (TextFit) | `Accessibility.TextSize`, `TextFit` |
| Reduce motion | No camera shake, still cinematic shots, no breathing tilt. Screen shake is folded in | `Access.ReduceMotion`, `EffectiveShake` |
| Flashes | On / Reduced / Off for full-screen flashes, lightning re-strikes and bright bursts | `Accessibility.FlashScale`, `BurstCap`, `BoltFlicks` |
| Tap targets | `Ui.HitRect` grows every button to 48 dp (56 dp with Larger tap targets). The battle status row's tap area is a full Tap tall | `Ui.Tap`, `HitRect` |
| Hold to confirm | Release and risky Rank Ups need a hold of 0.6 / 1 / 1.8 s | `Accessibility.Hold` |
| Sound has a visual | Ultimates show the skill-name banner; boss lairs have the camera reveal and the crown plate; the Titan's roar comes with dust, a body pulse and a shake; victory comes with the results panel | BattleController |

### Findings (ranked by player impact)

| # | Finding | Evidence | Severity |
|---|---|---|---|
| A1 | **In battle, a unit's element is shown only by the colour of its level badge.** With the Default palette, Tide and Shadow are 3.7 apart under deuteranopia, which reads as the same colour. Around 5% of men will not find the palette setting, so the default has to work. Advantage tags (WEAK / RESIST) only appear after a hit | `BattleController.Bars.cs` badge `Palette.Element(u.El)`; shots `matrix/*/16-matrix-battle-10-6-mid.png`, `phone-portrait/16-phone-battle-mid.png` | High |
| A2 | **Buff vs debuff on status icons is told apart only by the frame colour** (gold vs red). That is 13.5 apart under deuteranopia with the Default palette, but **8.2 with the Red-green palette**: the palette changes the debuff red to orange, while the gold stays fixed and is close to that orange | `BattleController.Bars.cs:372`; `GoodBadHex[1]` vs `Palette.Gold` | High (made worse by the setting meant to help) |
| A3 | **Battle status icons are 11 units (about 11 dp, about 2 mm on a phone)**, the level badge is 14 and the HP bar is 7. Text size scales the numbers but not the icons. On the owner's 19.5:9 phone the icons are about 20 px tall | `Core/BattleLine.cs:239` (IconS 11, BadgeS 14) | Medium |
| A4 | Ally vs enemy HP colours are 7.7 apart under deuteranopia with the Default palette (green vs red). Position, the red enemy outline and the turn ring carry it too, so it is readable, just not by the bar alone | `GoodBadHex[0]` | Low-medium |
| A5 | The text floors don't agree: UI_STANDARD 2 says 12, TextFit and `Ui.MinText` use 11, and `Accessibility.MinReadable` is 10. Battle labels are drawn at 10-11 ("▲ WEAK" at 10, level at 11) | `TextFit.MinText`, `Accessibility.MinReadable`, Bars.cs:353 | Medium (standard drift) |
| A6 | Even in English, 15-17 labels per display shape are cut with an ellipsis (heroes list names and lines, achievement lines, the home achievements line, names on battle frames). German will make this worse (part 2) | SBFIT lines, every `matrix/*/shots.log` | Medium |
| A7 | The top-bar currency chips are 37 units wide: each is grown to a 48 dp hit area, so neighbouring hit areas overlap and the 8 dp gap rule is missed. Shard chips are told apart by colour; the shard shapes in PR #109 fix the colour-only part | `HitRect`; `01-matrix-home.png` | Low |
| A8 | There is no visual difference between an **ultimate** and a normal skill in battle: the element sting (PR #119) is the only ultimate-specific cue once Flash effects is Off. The skill banner looks the same for both | `_banner = sk.Name` | Low |
| A9 | The game has no haptics, so the standard's "haptics on/off" has nothing to switch. There are no spoken lines, so there is nothing to subtitle yet. Reduce motion starts off; Unity has no API for the phone's own setting, but an Android plugin could read `ANIMATOR_DURATION_SCALE` | `Access.Load` comment | Info |

**Display shapes:** all 13 shapes were read: phone 16:9, 19.5:9, 20:9 and 21:9 in both orientations, S26 landscape,
tablet 4:3 in both, and desktop 16:9 and 21:9. A1 to A3 show at every shape. They are worst in portrait, where the bars
are compact (`phone-portrait/16-phone-battle-mid.png`: the badges for flame red and gale green are the only element cue).

---

## Part 2 - Localization readiness

### Shipped with this doc (code plumbing, nothing visible)

- **`Core/Loc.cs`**, a string table:
  - `Loc.T(key, english)`. The English stays at the call site, so code stays readable, and English is the fallback when
    a key is missing; a key never shows on screen.
  - `Loc.F` takes named placeholders (`{n}`, `{name}`), never positional ones.
  - `Loc.P(key, n, one, other)` picks the CLDR plural category: one/other for en and de; one/few/many for ru, uk and pl;
    zero/one/two/few/many/other for ar; other only for ja, ko and zh. Tables give `key.one`, `key.few` and so on.
  - `Loc.Num` and `Loc.Date` use the language's culture. English stays exactly "125,000"; German gives "125.000".
    Risk: the Android player often has only the invariant culture (see `SkySun.Region`), so German may still print
    "125,000" on a phone. When the first table ships, take the separators from Android's `java.util.Locale`, or keep a
    small table of separators per language, and check it on a device.
  - `Loc.Rtl` is true for ar, he, fa and ur (for mirroring layouts later).
  - Tables are flat JSON in `Resources/Strings/<lang>.json`.
- **The pseudo-language `qps`** (development only, `-sbLocale=qps` on the command line):
  - Every drawn string is accented with Latin-1 look-alikes, so Cinzel keeps drawing headings, and padded to at least
    1.30x English width (measured narrowest: 1.37x).
  - `{placeholders}`, `<color>` tags and digits are kept.
  - Text that went through the table shows `[like this]`; text still hard-coded shows `«like this»`. One screenshot
    shows both how much expansion breaks and what is left to extract.
- **`Client/Lang.cs`** keeps every player in English: there is no language setting, the phone's language is not read,
  and a language without a table falls back to English. `Ui.Text`, `TextOnArt`, `FitText` and `Button` call
  `Loc.Show`, which returns the same string unless the language is the pseudo-language.
- **`Tests~/L10nTests.cs`** (in the suite; `-- l10n` runs only these; `-- strings` prints the inventory as TSV):
  - English is unchanged.
  - Plurals, tables, culture numbers and right-to-left work.
  - Pseudo text holds placeholders and tags.
  - The client is wired.
  - Two ratchets that may only go down: **German-length key labels cut: 1** (ratchet 1), and **literals written straight
    into Ui/Toast calls: 328** (ratchet 360).

### Hard-coded strings (inventory)

| Where | Count (approx.) | Notes |
|---|---|---|
| Client screens, literals straight in Ui/Toast calls | 328 | Screens 64, Friends 44, Settings 39, Extras 27, Release 23, Trials 22, Battle 21, Rank Up 19, Prep 19, others. `-- strings` lists file, line and text |
| Client strings built by concatenation (`"Hold to release " + n`) | about 150 more | Word order is baked in. These must become `Loc.F` templates, not concatenation |
| Core game data (`GameData.cs`: hero names, titles, skill names, item and stage names) | about 560 | Hero names stay untranslated by convention; skill, stage and item names need keys |
| `SkillText.cs` (generated skill descriptions) | 35 templates | Already template-like. Convert to `Loc.F` with named values, and pluralise "turn/turns" |
| `StoryScenes.cs`, `Tips.cs`, `Extras.cs`, `Trials.cs` | about 140 | Long-form text. Translate as whole paragraphs, keyed per line |
| `Resources/Changelog.txt` (What's new) | 535 lines | Keep English-only. Store listings get their own translated copy |
| Text baked into images | none found in the skin; the painted ribbons hold no letters | Keep it that way (UI_STANDARD 2) |

### Text expansion risk (German +30%)

- **Offline (L10nTests, Default text size, 19 key labels):**
  - 1 would be cut: the home achievements line "0/17 claimed · rewards for milestones", which is already cut in English
    at landscape shapes.
  - 2 would shrink to fit (they stay readable).
  - The other 16 fit.
- **Real build, English today:** 15-17 SBFIT cuts per shape (build 848).
- **Real build, pseudo-language (run 47503687463, all 13 shapes, 2026-12-05):** 64 one-line cuts per shape in
  portrait and 95-105 in landscape, counting text with letters only. Bare numbers were false hits in that run; the
  pseudo-language now leaves numbers, rarity letters and "Lv" alone. An independent reviewer read the frames.

| Area | What breaks at German length | Shapes | Owner |
|---|---|---|---|
| Bottom nav labels | overlap each other in portrait; long ones drop to the sans face (FitText had no last step) | every portrait | text fit: this session (fix in #137) |
| Home buttons (Login · Claim, Quests, Achievements) | labels wrap out of or run past their buttons (Button had no last step) | portrait, 4:3 portrait | text fit: this session (fix in #137) |
| Heroes list rows | name, info line, "In team #N" and (portrait) power cut | 13/13 | screen layout: UI art director |
| Achievement rows | most "Title · description" lines cut | 13/13 | UI art director |
| Home cards | achievements line, last quest reward line cut | landscape | UI art director |
| Campaign map stop labels | 10 of 10 cut (place names: may stay untranslated) | landscape | UI art director |
| Orchard header, Ashmira page | header lines cut; Train and awaken buttons wrap past their frames | 13/13 | UI art director (buttons: #137 fix) |
| Trials | "N left" chips cut; footer text grows past its box | 13/13 | UI art director |
| Battle HUD | bars, numbers and banner fit. The pill and banner measured the untranslated text (fixed: they measure what they draw); floating words were missing from the pseudo-language (fixed) | - | this session |

  What the tour cannot see:
  - It logs one-line cuts only. Overflow in wrapped text, buttons and FitText was found by reading the frames.
  - Code that measures a string itself (19 sites outside Ui) measures the English text. Translate the text first and
    measure it after (`Loc.T`, then `CalcSize`).
  - portrait `10-matrix-campaign-ch10` repeats `09` (the tour did not open chapter 10 in portrait).
- **Rule for new UI:** leave 30% spare width on one-line labels (UI_STANDARD 2). Never place a label beside an unmeasured
  neighbour (UI_LAYOUT rules 4-5). Build sentences from templates, never from fragments.

### Fonts and glyph coverage

| Face | Use | Coverage today | Gap |
|---|---|---|---|
| Cinzel Regular/Bold (OFL, bundled) | headings, buttons | Latin-1 complete (FR DE ES IT PT NL) | No Latin Ext-A (only 4 of 128: PL CZ TR RO HU), no Cyrillic, Greek, Vietnamese or CJK. `Ui.SerifCanDraw` already falls back to the body font for the whole string, so nothing renders blank, but those headings lose their face |
| LegacyRuntime.ttf (Unity built-in) | body text | Latin, Greek and Cyrillic, plus OS fallback on Android | The fallback depends on the device. Not proven for CJK or Arabic shaping (IMGUI has no Arabic shaping or bidi) |

Recommendation:
- **Noto Sans** (OFL) for body text, with the language's Noto family loaded per language (Noto Sans JP/KR/SC, Noto Naskh
  Arabic) as a download pack, not in the base APK (PERF_QA APK budget).
- **Cinzel** stays the Latin display face.
- For headings in Latin Ext-A and Cyrillic, use **Marcellus** or **Philosopher** (OFL, classical caps, covers Cyrillic),
  or Noto Serif Display.
- Arabic and Hebrew need shaping and bidi (TextMeshPro or a shaping library), so right-to-left is a later project.

### Order of work to be translation-ready

1. (Done) Loc, pseudo-language, tests, inventory.
2. Move the client literals into `Loc.T` / `Loc.F`, screen by screen. Lower the 360 ratchet with each PR. Start with
   battle HUD, results and nav, the strings every session sees.
3. Replace concatenated sentences with templates (`Loc.F`) and counts with `Loc.P`.
4. Key the Core data names (skills, stages, items); keep hero names.
5. Shoot the smoke matrix once with `-sbLocale=qps`; fix rows that cut (wrap or shorten); lower the German ratchet.
6. Add a Settings > Language row and phone-language detection, only when the first real table ships.
7. Fonts: Noto Sans body with per-language packs; a Cyrillic-capable display face.
8. Right-to-left (Arabic): shaping and mirroring. A later project.

---

## Part 3 - Fixes as options for the owner (each needs a before/after and the owner's OK)

| Option | What changes on screen | Fixes | Effort |
|---|---|---|---|
| **O1. Element glyph on the battle level badge** (done: PR #137, owner GO 2026-12-05) | The element's small glyph (`Icons.ForElement`) in the badge's top corner, or the badge's shape set by element (flame triangle, tide drop, gale diamond, light circle, shadow crescent), with the level number kept | A1 (and helps A8) | Small (Bars.cs). BattleLineTests keep the bar box |
| **O2. Debuff icons get a shape, not just a colour** (done: PR #137, owner GO 2026-12-05) | Debuff frames get a notched or downward corner (or a small ▼ pip); buffs keep the gold square. In the Red-green palette, the buff frame colour moves away from orange (gold to a cool white-gold) | A2 | Small |
| **O3. Larger battle bars option** | Settings > Accessibility > "Larger battle bars": status icons 11 to 15, badge 14 to 18, HP 7 to 9. Off by default, so the approved battle layout is unchanged; on, the bar gets about 30% taller and the layout gate checks it at all shapes | A3 | Medium (BattleLine constants become a scale, plus a gate pass) |
| **O4. One text floor: 12** | `TextFit.MinText` and `Ui.MinText` go to 12, and `MinReadable` to 11 for Small. Battle "WEAK/RESIST" goes from 10 to 12. Some cut lists may grow, and the SBFIT counts are re-baselined | A5 | Small code, medium review |
| **O5. Ally HP bar keeps green, enemy bar gets a darker, striped red** | Enemy HP bars get a thin diagonal hatch, so ally and enemy differ by texture as well as colour | A4 | Small |
| **O6. Ultimate marker** (done: PR #137) | Ultimate skill banners get the element glyph and a brighter frame | A8 | Small |
| **O7. Wrap the long list rows** | Hero list line and achievement lines wrap to two lines instead of cutting, ahead of translation | A6 and the German risk | Medium (row heights at all shapes) |

Plumbing that can ship as non-art without the owner's sheet: more `Loc.T` extraction (invisible in English), the
pseudo-language matrix tour as a CI option, and a Reduce-motion default read from Android's animator duration scale.
That last one changes behaviour only for players who already turned animations off on their phone, so it still gets a
one-line OK.
