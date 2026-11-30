# Sigilbound content and QA review (main 3e4a408, 2026-11-30)

Review pass only: nothing in the repo was edited, committed or run (`dotnet run` and `prepare-models` were left to the lead).
Evidence: the smoke artifact of run 46481287559 (scratchpad `smoke-46481287559/`, called SMOKE below), the lead's
`tests-*.txt` in this folder, and the source at 3e4a408. Screens are at 1280x720 (the only size the smoke tour shoots).

**Headline:** the build is clean in the logs (0 exceptions, `DONE 1298`), the suite passes, and the balance probes are in
range. The real problems are in content and docs. The newest changelog fix (Aveline) still looks broken in the real
frames. One merged What's New entry will never be shown to most players. The tester checklist and the PLAN/ROADMAP are
a dozen merges behind. Text gets clipped on about eight screens, even at desktop size.

No critical findings (no crash, no data loss, no blocked progress).

---

## HIGH

### H1. Aveline still looks torn apart in the real build, though the newest changelog entry says she's fixed
- Evidence: SMOKE `1170-clip-aveline-front-Spell_Simple_Shoot-3.jpg`: the bust is cut off from the skirt at the waist,
  with grey flat slabs and gaps in between, and loose arm pieces. `1208-clip-aveline-front-Death01-5.jpg`: the body lies
  in pieces, and the hair and gold ornaments are scattered as shards. `1248-clip-aveline-back-Spell_Simple_Shoot-3.jpg`:
  the wings are flat untextured white panels that shatter at the roots. `1143-...Idle_Loop-0.jpg`: the hair reads as
  loose gold claws even at rest.
- Changelog `unity/Assets/Resources/Changelog.txt:8`: "Aveline Skyloom's arms move again and her hoop stays in her hand".
- Every automated check passes on these frames. `shots.log` has `SBBOUNDS aveline ... ok`, and the SBPOSE lines for
  `Spell_Simple_Shoot` 0-5 give head 0.88 and top 1.12-1.13, all normal. The pose and bounds checks can't see a torn
  mesh (L016 again).
- Lazlo is better but not clean. `1004-...lazlo-front-Sword_Attack-0.jpg` and `1007-...-3.jpg` still show small loose
  shards at both wrists, and the changelog says "no shards float around him".
- Proposed fix: a character TD gives a per-frame verdict on all 13 Aveline clips before testers are told she's fixed
  (`.claude/agents/character-td.md`, L008). Until then, soften the changelog line. Longer term, add a tear metric to the
  smoke tour: the share of skinned triangles whose longest edge is more than 3x its bind length. It would fail on frames
  like these.

### H2. The "Lighter on your phone" What's New entry will never be shown to most players, and layout B has no entry at all
- Evidence: PR #17 (3e4a408) added `## 2026-11-28 | Lighter on your phone` at `Changelog.txt:42`, below four newer
  entries (diff 496c9c5..3e4a408). `Core/Changelog.cs:64-68` (`Unseen`) shows only the entries above the last one the
  player saw. Anyone who has already seen "Battle freeze fix" or anything newer skips it, and that is every tester on a
  build from 11-28 on.
- `ChangelogTests.cs:24` ("newest entry first") still passes, because it compares dates with `>=` and 11-28 equals 11-28.
- PR #12 (battle layout B: new ring layout, the Three-quarter camera at yaw 15 / pitch 38, the Titan shoulder view moved
  out of the Titan, Hero view dropped from the Titan cycle) changed `BattleLayout.cs` and `SceneGen.cs` and added no
  changelog line. Testers will notice the new battle camera.
- Proposed fix: re-date the entry 2026-11-30 and move it to the top, and add a "Battles: new camera and spacing" entry.
  Add a merge-checklist rule (L013): a branch's new entry goes on top with the merge date. A test could compare the
  entry keys against the last released `Changelog.txt` (for example a copy kept in `Tests~/fixtures`): new keys must all
  sit above the old top entry.

### H3. The testers' checklist describes an old build; about 17 merges since the last in-house report
- The last in-house report is `docs/sigilbound/qa/inhouse-2026-11-28-8610b2b.md` (run 207). Main has since merged
  PRs #1-#17: skeleton library, physics standard and capes, Gloam, Hell's Puzzle, real sun, Augustin parts, layout B,
  the Maelis/Obrecht/Lazlo/Aveline re-rigs and KTX2/LOD1. None of it has had the in-house gate.
- `docs/sigilbound/qa/TESTER_CHECKLIST.md` section 1 is still headed "NEW in this build: screens and buttons" (build ~190
  content).
- Items the checklist doesn't cover: Gloam (new hero, dedication); the 16 moving capes; hats and faces; the new battle
  camera and plates (layout B); Low/Medium lighter models (LOD1) and KTX2 colours; the Maelis, Obrecht, Benedict, Marrow,
  Saskia, Lazlo and Aveline fixes; the Titan camera no longer inside the Titan.
- Proposed fix: run the full in-house gate on the next main build. Rewrite section 1 as "New since build N". Add the
  following items:
  - Capes swing and don't cut through legs (Wick, Kaija, Aurelia...).
  - Hats sit on heads.
  - Gloam's hero page and dedication.
  - Battle camera: are names and health bars readable, does any hero hide another?
  - Low graphics: heroes keep their colours.
  - Maelis, Obrecht, Lazlo, Aveline: watch them attack and fall.

---

## MEDIUM

### M1. The Enrage round pill is clipped at both ends (a checklist item: "Is it readable?")
- Evidence: SMOKE `68-combat-ui.png` reads "ound 12 · Enrage x3  +30% dmg  -30% hea".
- `Client/BattleController.cs:882-883`: the detail text is drawn at 11 pt into a fixed `w = 262`, and its width is never
  measured. Large and Extra large text sizes (Accessibility) make it worse.
- Proposed fix: size the pill from the measured text (shrink-to-fit with `Ui.OneLinePx`, or `GUIStyle.CalcSize`), or
  drop the "+30% dmg -30% heal" detail to a second line. Add a UxRulesTests rule for it.

### M2. Clipped or overlapping text on about eight screens, even at 1280x720 (so it isn't a phone-density issue, L025)
| Screen (SMOKE) | What | Code |
|---|---|---|
| `18-prep.png`, `15-prep-arena.png` | "Team 1 · empt" on all three preset cards. ROADMAP says "not reproduced in the editor"; it does show in the real build | `Client/PrepScreens.cs:258` (12 pt bold in a card at least 90 wide; UxRulesTests.cs:264 checks width only) |
| `06-heroes.png` | "Ysolde Emberlash Lv" sits under "In team #1", so the level is hidden | hero list row |
| `13-dungeon.png` | "(a loss doesn't use a run)" wraps out of its 20-unit line into the next row | `Client/TrialsScreens.cs:71` |
| `12-titan.png` | "Hits all enemies for 80% ATK · 50% Slow (2t)" is drawn on top of "that slows them." | Titan move list |
| `09-achievements.png` | row text starts on the frame's left ornament ("0/10" over the border); "1 Skill T", "Clear the whole campa" cut | achievement rows (same pattern as L028: text at fixed offsets from the outer rect) |
| `03-home.png` | "0/17 claimed · rewards for mileston" | `Client/ExtrasScreens.cs:158` (`r.width - 120`) |
| `08-trials.png` | "KHARVOK THE ASHEN TITAN" title cut | Trials card |
| `16-campaign-stages.png` | "Gear 45%" runs into the coin icon | stage rows |
- Proposed fix: one-line labels go through the shared shrink-to-fit (`Ui.OneLinePx`), and multi-line blurbs get their
  height from the measured text. UxRulesTests only checks rectangle sizes. Add a text-fit rule that uses font metrics
  (Cinzel and the sans at 11-13 pt) for these strings at 640, 1067, 1422 units wide and in portrait.

### M3. Battle plates still collide with floating text, and the Titan fight puts a hero between the camera and the Titan
- `66-battle-start.png`: the green "61" sits on top of the "Hollow Kettle" plate.
- `67-battle-mid.png`: two "Regen" labels cover both enemy names.
- `68-combat-ui.png`: "Enrage x3" covers Odo's plate.
- `95-creature-battle.png`: Vessa's plate sits among the enemy status icons.
- `99-titan-3.png` and `102-titan-6.png`: Pell stands right in front of the camera, his plate is drawn on the Titan's
  chest, and Odo's plate covers Pell's. `97-titan-1.png`: the intro camera is still inside the Titan's arm.
- L068 is still open. Layout B fixed the plate-vs-plate collisions in campaign fights, but floating numbers still use
  only the top 12% of the screen (`Vfx.Number`), and the Titan view keeps a hero on the camera line.
- Proposed fix: give floating numbers and status words a lane above each plate (or push them off plates using
  `BattleController._tags`). Keep the Titan view's hero slots off the camera-to-Titan line. Measure plate rectangles in
  the smoke tour as L068 suggests.

### M4. PLAN and ROADMAP are about 10 merges behind (L013)
- `docs/sigilbound/PLAN.md` ends at step 124 (perf/textures-lod). Skeleton library, physics standard, Gloam, Hell's
  Puzzle, real sun, Augustin parts, layout B, smoke-hang reporter, editor fake-null and the Maelis/Lazlo/Aveline re-rigs
  have no step: `grep -ci` finds 0 matches each for gloam, real-sun, "Hell's Puzzle", skeleton-library and
  physics-standard.
- `docs/sigilbound/ROADMAP.md:6` reads "Last updated: 2026-11-28, about 07:00 UTC (main d911552)". "Next up #1" is still
  "Get build 209/210 to the testers", and "In progress" lists branches that have since merged (skeleton library,
  textures-lod, headgear).
- The ROADMAP laptop-review list (lines 162-172) has items this build confirms:
  - The Titan camera inside the Titan: `97-titan-1.png`.
  - The campaign map's dark side bands: `05-campaign.png`, `16-campaign-stages.png`.
  - "Team 1 · empt": `18-prep.png`.
- Proposed fix: have the project-tracking agent add steps 125+ for each merged PR and refresh ROADMAP, marking the
  laptop-review items seen in run 46481287559.

### M5. Credits gaps (L007), and nothing in the app shows the licences
- The high-detail heroes are built on **Quaternius Universal Base Characters + Modular Character Outfits (Fantasy)**
  (`docs/sigilbound/concepts/CONCEPTS.md`, `art/ROUTES.md`). `public/game/models/CREDITS.md` names neither pack; it only
  mentions "the UBC skeleton" (line 54). The ~120 kit heroes in `heroes_hd/` have no credit line.
- `CREDITS.md:45` says "All 46 clips" for `ubc_anims.glb`, but `AnimStyle.HdClips` lists 59. The 13 project-made clips
  (`Defeat_Slump`, `Spear_Thrust`, `Hit_Kneel` and 10 `Ult_*`, from blenderforge `make_clips.py`) aren't described.
  Neither are the Titan's 11 own clips (`Titan_Idle`...`Titan_Collapse`, `titan_moves.py`) or Vessa's 11
  (`creature.py`); I read their GLB clip lists directly.
- The 150 painted portraits (PLAN step 92: "the owner's 17 Google AI batch sheets") and the painted UI skin and
  backgrounds (`unity/Assets/Resources/Skin/*.png`, `bg_*.jpg`) have no credit or tool entry. The 3D generated assets
  do have one.
- The Cinzel font ships (`unity/Assets/Sigilbound/Resources/Fonts/`, with `OFL.txt`) but isn't credited. The
  `com.unity.cloud.gltfast` package isn't credited either; KTX for Unity is.
- In the app, Settings > Credits shows only the dedications (`Client/SettingsScreen.cs:341`). The Apache-2.0 notices for
  KTX and Basis exist only inside StreamingAssets. Store review usually wants open-source notices that players can reach.
- Proposed fix: add sections for UBC + Modular Outfits (CC0), the project-made clips, the portraits and UI art (tool,
  the owner's prompts, project art), Cinzel (OFL 1.1) and glTFast. Add a "Licences" button in Settings > Credits that
  shows CREDITS.md. A test could require every `heroes_hd` source family and every `Resources/Skin` file to fall under a
  CREDITS section.

### M6. Some changelog claims can't be checked in the real build
- The 2026-11-30 "Maelis in one piece" entry (Maelis, Obrecht, Benedict, Marrow, Saskia: whole arms, no sinking through
  the floor) has no clip-tour frames; the clip check covers only lazlo and aveline (`shots.log` "clipcheck").
- The gallery shots (`21-60-gallery-*.png`) show four heroes at about 60 px tall: too small to judge arms or floor contact.
- Proposed fix: have the clip-check tour cover every hero named in the newest changelog entry, read from Changelog.txt.
  Until then, list these as "not verified".

### M7. No old real-device save among the save fixtures
- `SaveSafetyTests` is thorough: backups, corrupt copies, unknown heroes kept, campaign past the last stage kept, unknown
  root keys preserved through `sourceJson` (`SaveCodec.cs:240`).
- But `Tests~/fixtures/` holds only `save-web-roster.json` (a web save). No save from a shipped Unity build (190, 207,
  271) is loaded and re-saved in the tests. Roster presets, puzzle relics, the arena quit rule and the Auto Climb state
  are only covered by synthetic saves.
- Proposed fix: capture a real tester save (Settings > Save code) from a recent build into fixtures, and test
  load -> save -> load round trips with equal output.

---

## LOW

- **L1. The hero page "Drag to spin · tap to attack" hint is hidden under the Level panel**
  (`10-hero.png`, `985-clip-lazlo-detail.png`, `1142-clip-aveline-detail.png`). `Client/Screens.cs:437` draws it at
  `y - 20`, just where the panel frame starts. Move it above the figure, or into the panel.
- **L2. Arena prep shows two unlabeled powers:** "Easy · Lv 1 · Power ~2,490 · 5 fights left · Power 3,112"
  (`15-prep-arena.png`). Label them "Rival ~2,490" and "Your team 3,112".
- **L3. The Titan's move text says "Hits all enemies"** (`12-titan.png`). That's written from the Titan's side. The
  player reads it as their own enemies; "Hits your whole team" is clearer.
- **L4. Hell's Puzzle's whisper is still a code-made stand-in** (`Client/BattleController.Puzzle.cs:17`,
  `Client/Sound.cs:42`). It belongs in the "Hero voice lines" backlog.
- **L5. High-detail heroes have no real victory clip.** Win plays `Sword_Attack` at 0.5x speed and holds, or
  `Interact` / `Idle_Talking_Loop` (`Core/Kit/HeroAnim.cs:94-98`). The "paid UAL clip tier" decision is still open
  (ROADMAP:140).
- **L6. Clip coverage tests are narrow.**
  - `RigLibraryTests.cs:157-170` ("every clip the battle plays") runs only for the 6 `RigProfiles.Table` heroes. It
    uses `HdAliases` instead of `HdAliasesFor(id)` and doesn't check `Fidget`.
  - No test asserts that `AnimStyle.Hd(id)` for every roster hero uses only `HdClips`. It is true today because the
    names are written by hand.
  - ChangelogTests.cs:57-64 and :129 cover ults and the GLB contents. CreatureTests covers Vessa fully.
  - Proposed fix: one loop over `GameData.Heroes` that checks Idle, Ready, Strike, Hit, BigHit, Death, Fidget, Win,
    Defeat, Block, the override Run and the ult against `HdClips`.
- **L7. Client visual classes have no tests at all:** `TitanBody`, `HollowLook`, `KitAssembler`, `BodyShaper`,
  `CharacterLook`, `PostFx`, `LowPoly`, `HandGrip`, `PostureLayer`, `FxTextures`, `KitLive`. Core coverage is good:
  only `HeroArt.*` and `KitShapes` have no test reference.
- **L8. The version string has been v0.21.1 since 2026-11-23** (`docs/sigilbound/CHANGELOG.md:16`, `19-settings.png`),
  after a week of features. Feedback reports can only tell builds apart by build number. Bump the minor version (Gloam,
  real sun).
- **L9. The SBMOVE "BAD limb through body" lines are all accepted ones.** The 7 clips in `shots.log` (Titan_Slam,
  Titan_Land, Punch_Cross for the Titan; TwinFlurry for Ysolde and Nyssa; Pistol_Aim_Down for Ysolde; Pistol_Aim_Up for
  Gloam) are all in `docs/sigilbound/art/move_baseline.txt`. Titan_Slam and Titan_Land are clips the Titan really plays,
  so keep checking them by eye.
- **L10. Images with no art for 40 heroes, by design.** 40 heroes ship without LOD1, and 23 without a mask or normal map
  (`heroes_hd/`: 159 GLBs, 119 LOD1, 136 masks, 119 normal maps). That is the L074 decision for the image-to-3D meshes,
  not a gap. Recorded here so nobody files it again.

## Clean / checked, nothing found
- **Logs:**
  - `shots.log` ends `DONE 1298`.
  - `player.log` has 0 `Exception`, NullReference, MissingReference or IndexOutOfRange lines, no SBSTALL and no
    `SBBOUNDS ... BAD`.
  - The only error lines are ALSA/FMOD (no audio device on CI, expected), plus the known
    `SBMODEL read heroes/index.txt: MISSING` (normal per L045).
- **Real models:** every gallery row says "4/4 real models". `skinned=` is above 0 in every battle, story and Titan
  SBBUDGET line (Titan 4, battles 5-7).
- **Capes** (`SBCAPE`): the lowest node is at +0.007 m or above.
- **Sky:** SBSKY reports the shader found for all 6 times of day.
- **Puzzle:** the SBPUZZLE beats are all present.
- **Animation coverage:** every clip name the battle code asks for exists, in the shared library (59), the Titan GLB (11)
  or Vessa's GLB (11), directly or through the alias and fallback tables (`HeroAnim.cs`, `ArtSpec.cs:83-97`).
- **Unfinished code:** no TODO/FIXME in `unity/Assets/Sigilbound` (the brief's `unity/Assets/Scripts` doesn't exist). The
  only placeholder is the puzzle whisper (L4).
- **Tests and balance (lead's runs):**
  - `tests-suite.txt` ends "All checks passed.".
  - Campaign 60: Act II Light/Shadow mid team 86.3%, strong team 95.6%. 15-6 finale: mid 35%, strong 73% (finale by
    design).
  - Roles: spread 6.8 points, Support highest at 54.1, under the 56 limit.
  - Combat: median 59 turns, 0 battles hit the turn cap.
  - Titan: 13% of teams reach 220k.
- **Audio credits:** grouped by source family in `Resources/Audio/CREDITS.md`; every file falls under a group.
- **Hell's Puzzle carry-over:** a tester save keeps the puzzle in the store build, as designed
  (`art/HELLS_PUZZLE.md:199`).

## Surprises worth a brain lesson
1. **A backdated changelog entry from a long-lived branch lands below entries players have already seen, so it is never
   shown** (H2). The ordering test passes because the dates tie. Systems: docs, tests. Prevention: new entries go on
   top with the merge date, plus a test against the last released changelog.
2. **Pose and bounds checks pass a visibly torn hero** (H1: Aveline SBPOSE and SBBOUNDS normal while the mesh splits at
   the waist). This extends L016. Prevention: a per-frame visual verdict for every re-rig the changelog announces, and a
   triangle-stretch metric in the smoke tour.
3. **"Not reproduced in the editor" was wrong.** "Team 1 · empt" shows in the real build at 1280x720 (`18-prep.png`).
   The editor at 2400x1080 runs at another dpi and layout scale. This extends L004 and L025: judge text fit from real
   build frames, at more than one size.
4. **Fixed-width HUD pills don't measure their text.** The Enrage pill (M1) passed UxRulesTests, which checks rectangle
   sizes, not glyph widths. Same family as L028.
