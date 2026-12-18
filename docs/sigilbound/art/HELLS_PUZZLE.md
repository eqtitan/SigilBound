# Hell's Puzzle (design A "Ember Dodecahedron"): 3D accessory, unfold clip, VFX/SFX spec

Owner-approved design A, 2026-11-29: a fist-sized twelve-sided ball of blackened iron with sliding carved-bone plates,
ember seams, a half-lidded eye keyhole on top and a short hanging chain. Activation is 5 phases over about 1.5 s:
4 thick rune-chains whip out, bind the target and crush it in a red flash, then the box snaps shut and goes dark. No
hooks, no gore. Whispered line: "Open me... and owe me."

Status: **in the game (feat/hells-puzzle, 2026-11-29), owner decisions 8.1-8.5 taken (section 8).** A relic given once
to every save in the tester build; any hero can hold it. Rules: `Core/Relics.cs`, `Core/Battle.cs` (`PuzzleOpens`),
MECHANICS.md 14. In game: `Client/HellsPuzzle.cs` (pendant, chain, material), `Client/BattleController.Puzzle.cs`
(cinematic), `Client/ShotsMode.cs` (`PuzzleTour`). Not yet seen in a real build (L004): see section 10.
Concept and beat grid: scratchpad `hells_puzzle/` (phases_A.jpg, phases_timing.md, research.md). Previews: scratchpad
`hells_puzzle/3d/` (see 7).

Originality rules (kept): not a cube, no gold lattice, no film references, no hooks, no gore. The glyphs are our own
(section 2): not letters, not runes of a real alphabet, not religious, astrological or alchemical symbols.

## 1. The asset

`unity/Tools~/models/accessories/hells_puzzle/SB_Acc_hells_puzzle.glb` plus `_albedo.jpg` and `_glow.png` beside it.
prepare-models ships these three to `StreamingAssets/Models/accessories/` (the GLB without its embedded images, packed
and gzipped: 53 KB + 111 KB + 3 KB), loaded like the hero models:

| | |
|---|---|
| Size | **21 cm across** (circumradius 10.5 cm; owner decision 8.1, 2026-11-29; it was 15 cm, about 10 px in battle). `hp_build.py` RC = 0.105; every detail and the slide distance scale with it. |
| Mesh | one skinned mesh, 1,700 tris (budget 3-5k: chunky forms need no more), flat shaded |
| Material | one: 1024 albedo atlas + emissive mask (embedded); also loaded by `accessory_attach.py` into a hero atlas slot |
| Bones (16) | `hp_root` (the top of the bail ring = the hanging point) > `hp_body` (frame, bail) > `hp_plate_00..11` > `hp_lid` (on plate 00); `hp_glow` (no geometry: its scale is the emissive multiplier) |
| Clip | `HellsPuzzle_Unfold`, 1.5 s, sampled at 60 fps (91 keys per moving channel) |

Plate order: 00 the top face (eye keyhole), 01-05 the upper ring (01 = front-top), 06-10 the lower ring, 11 the bottom.
Each plate bone sits at the plate's bottom centre, its Y axis on the face normal (the slide) and its X axis along the
plate's horizontal (the tilt). Each plate carries a hexagonal rod that reaches into the core: hidden while shut, it
shows as the plate slides out (the "plates on rods" of the concept).

**Hanging:** the box hangs from a vertex of its top face (the bail), so its centre is straight below `hp_root` and the
eye face is tilted 37 degrees off vertical toward the front (-Y in Blender, a hero's front): it reads from above (battle
camera 33 degrees) and from the front (menu).

**Route: procedural rebuild.** fal TRELLIS (one model, 2 c) gave one fused shell with about 20 irregular cells instead
of 12 pentagon plates, and invented the hidden back glyphs; no plate could be separated, so the frame, pockets, 12 plates,
rods, lid and bail are modelled in Blender (`blenderforge/hells_puzzle/hp_build.py`: regular dodecahedron, bevelled
iron frame, inset pockets whose walls are the ember seams and whose floor is the glowing core, bevelled plate prisms)
and textured from the concept: bone and iron colour/grain projected from the cleaned 3D input
(`bone_source.png`), our glyphs painted per plate (`hp_tex.py`). Compare sheet: `hells_puzzle_trellis_vs_rebuild.jpg`.
The TRELLIS GLB stays in the scratchpad (not shipped).

## 2. Glyphs (ours)

`blenderforge/hells_puzzle/glyphs.py`, sheet `models/accessories/hells_puzzle/glyphs.png`. Eleven glyphs from circles,
arcs, dots, small triangles and one short spiral, matching A's circles/triangles/dots style: ember_ladder, split_ring,
orbit, twin_chevron, chain_rings, tri_ring_tri, coil, ring_bar, step_arcs, dot_kite, tri_chain (one per plate; plate 00
has the eye). Rejected while designing because they read as something real: a circle with a centred dot (astrological
sun), an eye in a triangle (religious), a crescent, up/down triangles on their own (alchemical fire/water), overlapping
triangles (a hexagram), a V (a letter), two rings under an arc (a face).
The Gemini input drifted to eye-in-triangle and crescent motifs despite the prompt, so its glyphs were painted over with
these before TRELLIS (`repaint.py`; L050).

## 3. Unfold clip (`hp_anim.py`, keys on the accessory's own bones)

Times are the design grid (s). In game each grid second lasts `PuzzleCloseup.Stretch` = 5.0 / 2.15 (about 2.33) seconds at
1x (owner decisions hells-puzzle-3s then hells-puzzle-5s, 2026-12-18: the whole cinematic about 2.15 s -> 5.0 s, spread evenly; the clip plays at
speed 1 / Stretch, the cue is rendered on the stretched grid); everything scales with battle speed. The chain crush is
locked to grid 1.00 (2.33 s at 1x, the holder's empowered hit contact frame).

| Phase | Grid (s) | At 1x since 2026-12-18 (s) | Bones |
|---|---|---|---|
| Dormant | 0.00-0.15 | 0.00-0.35 | all shut; `hp_glow` 0.10; lid shut (half-lidded look: a sliver of iris shows); `hp_body` shiver 2 deg at 0.08-0.16 |
| 1 Awakening | 0.15-0.35 | 0.35-0.81 | `hp_glow` 0.10 -> 1.0 (ease-in); lid snaps open 0 -> 80 deg in 0.20-0.25 (3 frames); plate 01 (front-top) slides out 20% (0.20-0.30) |
| 2 First opening | 0.35-0.55 | 0.81-1.28 | upper ring 01-05 slide out 3.75 cm (back-out ease, 0.12 s each) and tilt 35 deg, stagger 0.03 s round the ring |
| 3 Full bloom | 0.55-0.80 | 1.28-1.86 | lower ring 06-10, bottom 11, top 00 slide out and tilt 55 deg (stagger 0.02 s); upper ring 35 -> 55 deg (0.55-0.70); `hp_glow` 1.0 -> 1.6 peak at 0.75, held to 0.80 |
| (hold, close-up only) | 0.80 held | +0.93 | the clip held at 0.80 (`PuzzleCloseup.Back`), the close-up on the box for its first 0.58 s, then one eased 0.35 s move to the battle view that lands as the chains launch, aimed at the box the whole way (`PuzzleCloseup.HoldWeight`, `Between`; run 50359918007 showed a 0.93 s ease panning over empty ground from 4b on); the open plates **breathe**: drawn in and out once, while the close-up is on the box (2.44-3.02 s, deepest at 2.73 s), toward shut by 25% of their open pose (slide and tilt together, eased cosine, `PuzzleCloseup.Breath`), the glow x 0.15 when drawn in, in step (x0.5 moved the box's lit pixels only 0.696 -> 0.691 through bloom in proof 50379591421; the `hp_glow` bone keeps the clip's value, the material takes bone x gain, logged as `glow=`) (review of proof 50370669626: 6%, x0.75 and two breaths, the second inside the move, did not read); layered at runtime in `HellsPuzzle.Breathe` on the held pose (the baked clip is unchanged); starts and ends on the held pose, done before the camera moves (owner decision hells-puzzle-5s-hold, 2026-12-18) |
| (release) | 0.80-1.05 | 1.86-2.44 | held open while the chains fly and bind (VFX, 4); `hp_glow` 1.6 -> 1.2 by 1.00 |
| 4 Snap shut | 1.05-1.12 | 2.44-2.60 | all 12 slam back in one ripple (top first, bottom last, 0.03 s each, ease-in); `hp_glow` -> 0.5; recoil wobble on `hp_body` 1.11-1.22 (3 deg, damped) |
| (price) | 1.15-1.30 | 2.67-3.02 | `hp_glow` 0.5 -> 1.0 as the red wisp from the holder enters the seams |
| 5 Spent | 1.30-1.50 | 3.02-3.49 | lid shuts 1.30-1.40; `hp_glow` 1.0 -> 0.15; stays dull for the rest of the battle |

**Emissive parameter:** `hp_glow`'s local scale (uniform) = the multiplier of the glow mask (seams, core, iris), colour
ember red `#FF4A1C`. glTF cannot animate material values without KHR_animation_pointer, which glTFast does not map
reliably, so the clip drives a bone and the game copies `hp_glow.localScale.x` into the material each frame (one line).
Previews use strength 3.2 x hp_glow.

## 4. On the hip (accessory_attach.py hang mode)

`bpyenv/bin/python blenderforge/accessory_attach.py -- HERO_HD.glb OUT_DIR <id> SB_Acc_hells_puzzle.glb:hip_r:hang [--links 3]`

- **Socket** `hip_r` (pelvis, `RigPhysics.StandardSockets`), the anchor pushed 1.5 cm outside the hip surface.
- **Spring chain:** 3 links (`--links`, 2-3) = nodes `sb_64_0..3`, chain kind **Chain** (64-66, `Core/Rig/RigChains.cs`:
  stiffness 1.5, drag 0.5, gravity 0.2, joint radius 2 cm, swing limit 40 deg, collides with hips, thighs and ground).
  4 joints of the 48 a hero may have. Iron oval links (2.4 cm pitch, every second turned 90 deg) bound 100% to their node.
- **The box** hangs on the chain tip (`hp_root` parented to `sb_64_3`), turned 45 deg so the eye faces outward-forward,
  keeping its own 16 bones and weights; its clip plays on those names (the hero GLB carries no clips).
- **21 cm re-fit (2026-11-29):** the tool still swings the chain to its 60 deg cap and reports the box touching (Kaija 106
  sampled vertices, Fennick 422), as expected for a box this big on a kinematic chain; in game the spring chain's 10 cm
  joints meet the thigh colliders (below). Preview: scratchpad `hells_puzzle/3d/hip_fit_21cm_kaija.jpg` (battle camera
  dormant and bloom, and a close-up): the bloom now reads as the box, not a spark.
- **In game (Client/HellsPuzzle.cs):** not merged into the hero (L052). At runtime the pendant hangs from nodes
  `sb_66_0..3` (ChainKinds.PuzzleChain, a chain-kind group of its own) under the pelvis, beside the right thigh's top,
  pushed out by the thigh collider's radius + 1.5 cm, with `SpringRigs.HellsPuzzle` (chain motion, JointRadius **0.10**:
  the spec's 0.07 for the 15 cm box scaled by 1.4) so the whole pendant rests outside the thigh. The holder's SpringBones
  simulates it with its other chains (3 joints more; a hero at the 48-joint budget goes to 51 while holding it). Owner
  decision 2026-11-29 (follow-up): these 3 joints are exempt from the 48-joint per-hero limit
  (`ChainKinds.CountsTowardHeroLimit`, `SpringBones.HeroLimitJoints`) but still count toward the battle budget.
- **Clearance (15 cm notes):** a 15 cm box beside a hip overlaps the thigh at rest, so the tool swings the chain out sideways in 3 deg
  steps until no box vertex is inside the hip/leg surface (nearer the leg bone axis than the surface) or within 1 cm of
  it. Kaija: 60 deg (cleared); Fennick: 60 deg cap with his flared coat still touching (warned). In game the chain's
  joints, not the box, meet the colliders: give the holder `SpringRigs["<id>:chain"]` with `JointRadius` ~0.07 (the
  box's radius) so the whole pendant rests outside the thigh instead of only its links.
- **Test fits (previews only, not committed):** Kaija (kit hero, already has cape chains `sb_20..`) and Fennick
  (image-to-3D). The tool lays out only the albedo and glow atlases; a hero's `_normal`/`_mat` maps would no longer line
  up with the re-laid body UVs (L052), so a shipped fit needs those re-laid too.

## 5. VFX and SFX spec (for implementation after owner review)

### 5.1 Chains (4)
- **Count and source:** 4 chains from the core, leaving through the gaps between the open plates at 0.80: upper-front-left,
  upper-front-right, lower-front-left, lower-front-right (box space, so they fan toward the target whichever way the holder
  faces).
- **Path:** each a quadratic arc from the box (holder's `hip_r`) to its wrap point on the target, apex 0.6 m above the
  straight line, lateral spread +/-0.35 m at the apex (the four never cross before the target). Travel 0.80 -> 0.90 (whip:
  head accelerates, ease-in, the links trail with a 0.04 s lag per 10 links).
- **Wrap 0.90-1.00:** each chain coils 1.25 turns round the target's torso, at 45/55/65/75% of the target's height,
  radius from collider radius + 0.15 m down to + 0.02 m (cinch). Titan: same 4 chains round the arm/torso socket nearest
  the camera.
- **Look:** thick oval links 0.14 m long, 0.035 m bar (hero scale), dark iron with ember edges; blunt ring ends, no hooks.
  About 1 link per 0.11 m of path (instanced, not skinned).
- **Emissive glyph decal:** every 2nd link carries one glyph from section 2 (not the eye) as an emissive decal, ember
  `#FF4A1C`, intensity 2.0 in flight, 4.0 pulsing at 8 Hz while wrapped; plain links 0.6. One shared 256x256 mask
  atlas of the 11 glyphs, picked per link in order.
- **End 1.05-1.15:** the chains shatter into glyph sparks (40 per chain, the glyph shapes as particle sprites, ember to
  dark red, 0.4 s life, slight upward drift). Nothing is left on the target.

### 5.2 Red flash (1.00)
- On the target: additive rim colour `#FF2A14`, 0 -> 3.0 at 1.00, back to 0 by 1.18 (ease-out).
- A red burst sphere 1.2x the target's bounds, alpha 0.6 -> 0 in 0.18 s.
- Screen: red vignette 4% for 0.12 s; camera shake `Vfx.Shake(0.18f)` (Titan 0.22).
- The target plays Hit_Big (Titan: Titan_HitBig) at 1.00.

### 5.3 Damage number (1.00)
Large red number of the real damage (about 15% of a boss's max HP, about 5% of the Titan's; section 6), from the normal
floating-number path (`Vfx.Number`) at 1.6x the crit size, colour `#FF3322` with a dark outline, small "Hell's Puzzle"
caption under it, rising 0.6 s. One number (the four chains are one hit).

### 5.4 The holder's price (1.15)
- Red wisp ribbon from the holder's chest into the box seams 1.15-1.30 (the clip's glow rises with it).
- The holder flinches: plays its Hit clip (Hit_Chest on the UBC set) at 1.15, with its own red "-30%" number
  (the HP actually lost) at 1.15. Owner decision 8.2: 30% of current or of max HP.

### 5.5 Sound
Grid times; the cue is rendered stretched (`make_puzzle.py` STRETCH = 5.0 / 2.15, each event at grid x 2.326; the short
hits keep their own length and pitch, the slow layers and the whisper lengthen) and **on the show clock of the close-up at
1x** (owner decision hells-puzzle-5s-hold, 2026-12-18): cue time = show time, 5.55 s long after the silent tail is trimmed.
Two sections only fit the pictures with the close-up at 1x:
- **push-in, 0-0.58 s (into the dormant 0.23 s after it):** a low ember crackle (sparse filtered pops, rising 7 -> 20 a
  second) and a faint swell (pink noise 180-2400 Hz) rising into the first tick, gone by the first opening. It filled the
  0.81 s of silence from the push-in's start to the tick; up from 0.04 s on a gentle fade (about -31 dB peak by 0.10 s; bed loudest 400 ms -29.6 LUFS).
- **hold, 2.44-3.37 s (0.93 s):** a low hum where the cue used to pause: the core hum's last pitch (80 Hz) held with a
  slow-beating second voice, saturated so its weight is in harmonics a phone plays (L276), louder when the plates are open
  and about 4 dB softer as they draw in (one breath in step with the plates over the hold's first 0.58 s, steady open under the
  camera's move), a soft inhale on the draw and a few ember pops; its own bus and short reverb, silent at both edges (loudest
  400 ms -20.2 LUFS, -25.8 through the phone model). The cue: loudest 400 ms -12.28 LUFS, true peak -1.23 dBTP. Listening:
  `puzzle_sound_BEFORE_5s_ingame.mp3` is 10ea6b48's cue as a player heard it (silent push-in, the 0.93 s pause in place).

`BattleController.PuzzleShow` starts the cue with the push-in when the close-up plays at 1x and lets it hum through the
hold (no pause any more; a tap that cuts the hold short seeks it on to the whoosh). Otherwise (no close-up, 2x/3x, a tap
in the push-in) it starts the cue at its unfold (0.58 s, a 0.05 s fade-in) and `PuzzleCueSync` seeks over the hold section
when the cue gets there, so it plays as the cue without the two sections did. Levelled so its loudest 400 ms stays at
about -12.3 LUFS (sting -11 +-2), true peak -1.23 dBTP (ceiling -2.0, was -1.8: the longer encode reached -1.13), pinned
in PuzzleCloseupTests. Listening renders: `puzzle_sound_AFTER_5s_hold.mp3`, `puzzle_hold_only.mp3` (side-session notes,
battle-scenes).

| Time (s) | Sound |
|---|---|
| 0.10 | dry iron tick (the shiver) |
| 0.15-0.70 | whisper, first half: "Open me..." |
| 0.20 | lid snap (small metal latch) |
| (push-in) | ember crackle and a faint swell into the tick (close-up at 1x) |
| 0.35-0.80 | bone-on-iron slides, a rising ripple (12 short grinds, pitch up) and a core hum swelling to 0.75 |
| (hold) | a low 80 Hz hum breathing once with the plates and the glow (close-up at 1x) |
| 0.80 | chain whip whoosh (x4, slightly detuned) |
| 0.90-1.00 | chain rattle tightening |
| 1.00 | crush: low impact + bass drop + red-flash sizzle |
| 1.05 | glyph shatter tinkle |
| 1.12 | hard metallic clack (snap shut) |
| 1.10-1.60 | whisper, second half: "...and owe me." (ends just after spent) |
| 1.15-1.30 | wisp suck-in |
| 1.30-1.50 | cooling hiss |

Whisper: one dry voice, close-miked, low-passed at 6 kHz, short dark reverb, panned to the holder, 6 dB under the SFX;
the line is split so "owe me" lands on the price. Optional subtitle in the battle log.

## 6. Next steps (done 2026-11-29 unless noted; kept for the record)

Item mechanic, with the approved numbers:
- once per battle; unique; one per account;
- the empowered hit deals about **15% of a boss's max HP** (about **5% of the Titan's**);
- the holder loses **30% HP** (8.2: of CURRENT HP, never fatal);
- the box starts 1.00 grid (2.33 s at 1x on the clip's clock; with the close-up's 0.93 s hold, 3.26 s) before the holder's contact frame so the crush lands on it.

Integration work:
1. The puzzle as its own renderer and material on the holder (8.4), glow colour ember, `_GlowColor` x `hp_glow`.
2. Play `HellsPuzzle_Unfold` on the `hp_*` bones (legacy Animation on the hero instance, or a second clip set) and
   the chain VFX/SFX above.
3. `SpringRigs["<id>:chain"]` JointRadius ~0.07 for the holder; a real build (smoke tour frames) to judge the swing.
4. Pick the holder(s) (8.3); re-lay `_normal`/`_mat` atlases if the item is merged into the hero atlas (L052).
5. Credits are in place (models CREDITS, both copies).

## 7. Previews (scratchpad `hells_puzzle/3d/`)

- `hells_puzzle_phases_strip.jpg` (dormant for reference + the 5 phases), `hells_puzzle_unfold.gif` (1x, 30 fps) and
  `hells_puzzle_unfold_halfspeed.gif`.
- `hip_fit_battle_kaija.jpg`, `hip_fit_battle_fennick.jpg` (battle camera 33 deg: idle, bloom, walk, sword attack, and
  the true battle size: FOV 42 at 12.4 m, a 360x480 crop of a 1920x1080 frame), `hip_fit_menu_*.jpg` (menu camera 8 deg).
- `hells_puzzle_trellis_vs_rebuild.jpg`, `hells_puzzle_3d_input.png`, `glyph_sheet.png`.
Offline Blender renders (Cycles); the chain is kinematic there. The swing is only real in game (L004).

## 8. Owner decisions (taken 2026-11-29)

Answers: 8.1 21 cm; 8.2 30% of CURRENT HP, never fatal; 8.3 a giveaway for beta testers (every tester-build save, once;
any hero can equip it); 8.4 its own renderer and material on the holder; 8.5 glyphs approved. Mechanic: once per battle,
+15% of a boss's max HP (5% of the Titan's), unique (one per account, never duplicated, sold or released).
Follow-up decisions (2026-11-29, after the merge with main):
- the puzzle's 3 hang joints are exempt from the 48-joint per-hero limit (they still count toward the battle budget);
- its changelog entry is tester-only (`## ... | Hell's Puzzle | tester`): the store build (SB_STORE) leaves it out of What's New;
- a tester save moved into the store build keeps the puzzle (load, save, battle rule and relic slot compile with SB_STORE;
  only the grant is tester-only);
- the Titan bonus stays +11,000 (5% of the 220k top tier); bosses stay at 15% of max HP; the price stays 30% of current HP;
- the whisper stays the placeholder: the words only as a subtitle, no voice (the cue keeps its wordless breath).
RelicTests and ChangelogTests check the first three.

The questions as asked:

1. **Size.** 15 cm reads well up close, but at true battle size the box is about 10 px (the bloom shows as a red spark).
   The hip mock-up was thigh-sized; 20-22 cm would read better in battle but is no longer "fist-sized".
2. **Holder's 30%:** of current HP (can never kill) or max HP (can; then is the item blocked below 30%?).
3. **Who holds it** (no hero assigned yet) and how it is obtained.
4. **Material** (lead): the hero material has one glow colour (the hero's element) on one mask, so an ember glow that
   ramps and dims on its own cannot live in the hero atlas; recommend the puzzle as a separate renderer on the holder.
5. Glyph set (section 2).

## 9. Reproduce

```
cd unity/Tools~/artgen
python3 gemini_image.py gemini-2.5-flash-image prompts/hells_puzzle_closed.txt out/hp 1
python3 ../blenderforge/hells_puzzle/repaint.py out/hp_1.png out/hp_clean.png    # our glyphs over the drift
python3 cutout.py out/hp_clean.png out/hp_cut.png
python3 fal_trellis.py out/hp_cut.png out/hp_trellis.glb                          # reference only (fused)
cd ../blenderforge/hells_puzzle
python3 hp_tex.py ../../models/accessories/hells_puzzle/bone_source.png /tmp/hp_albedo.jpg /tmp/hp_glow.png
bpyenv/bin/python hp_build.py -- ../../models/accessories/hells_puzzle /tmp/hp_albedo.jpg /tmp/hp_glow.png
bpyenv/bin/python hp_render.py -- SB_Acc_hells_puzzle.glb out/p "0.05,0.30,0.52,0.78,1.10,1.50" 512
bpyenv/bin/python ../accessory_attach.py -- HERO_HD.glb OUT <id> SB_Acc_hells_puzzle.glb:hip_r:hang
bpyenv/bin/python hp_fit.py -- OUT/SB_Hero_<id>_HD.glb OUT/SB_Hero_<id>_HD SB_Acc_hells_puzzle.glb ubc_anims.glb out/fit "Idle_Loop,0.3,0.78,-70,33,close"
```

Spend for this step: 2 Gemini images (8 c) + 1 TRELLIS model (2 c) = **10 US cents** (concepts before: 104 c).

## 10. In game (2026-11-29)

- **Integration:** a relic slot of its own on the hero screen (under Gear), not a fifth gear slot: gear is a bag of
  web-format items with sets, auto-equip, selling and scores, none of which applies; the puzzle is a save flag plus the
  holder's uid (optional `relics` save key, written only once owned). See `Core/Relics.cs`.
- **Giveaway:** `App.CheckPopups` grants it once to a started save in tester builds (`#if !SB_STORE`, StoreBuildTests);
  a "Thank you for testing: Hell's Puzzle" pop-up through the pop-up queue (after a save problem, before What's New).
- **Material:** the hero shader with the puzzle's albedo and a glow mask; `_GlowColor` = ember #FF4A1C x 3.2 x
  `hp_glow.localScale.x`, set every frame. The clip is sampled at 0 (glow 0.10) when hung; after opening it stays at its
  end (glow 0.15: dim for the rest of the battle).
- **Cinematic:** `BattleController.PuzzleShow` before the holder's attack, on the beat grid of section 3 (scaled by
  battle speed). Chains: 4 instanced oval links per 0.11 m (Low quality: per 0.22 m, no sparks), every second link ember
  and pulsing at 8 Hz while wrapped; the glyph decals and glyph-shaped sparks are simplified to glowing links and ember
  bursts for now. Red flash sphere and the crit screen flash (Flash effects setting), shake 0.18 / 0.22 (Screen shake
  setting), the big red number (1.6x a crit) captioned "Hell's Puzzle", the holder's red "-30%" with the HP lost under it.
  Reduce motion: no whip, coil or shake; the chains appear in place.
- **Timing (owner decisions hells-puzzle-3s then hells-puzzle-5s, 2026-12-18):** the whole show (push-in, unfold, hold) is
  5.0 s at 1x, 2.5 s at 2x, 1.67 s at 3x (was 0.25 + 1.50 + 0.40 = 2.15 s at 1x). Every grid time below lasts
  `PuzzleCloseup.Stretch` (5.0 / 2.15) as long: push-in 0.58 s, unfold to the chains 1.86 s, hold 0.93 s, crush 2.33 s
  after the unfold starts on the clip's clock (3.26 s with the hold; 3.84 s into the show), spent at 3.02 s on the clip's clock, the clip's end at 3.49 s. Tap to skip (0.15 s guard, 0.12 s ease back) is not stretched. The tour logs each beat's show time
  (`SBPUZZLE beat <b> ... at=<s>`). Tests: PuzzleCloseupTests (5.0 / 2.5 / 1.67 s, even spread, wiring).
- **Close-up (owner request after CI run 46238013232, where the bloom was a few pixels):** `Core/PuzzleCloseup.cs`. A 0.25-grid
  (0.58 s at 1x) push-in on the holder's hip and the dormant box, the unfold's 0.00-0.80 (awakening, opening, bloom) in the close-up
  (FOV 34, box about 18% of the frame height, the torso in view), then a 0.40-grid (0.93 s) hold with the box open (the clip
  held, its plates (25%) and glow (x0.15) breathing once while the close-up is on it, the cue humming its hold section at 1x) with the close-up on the box for 0.58 s, then one eased 0.35 s move back that keeps the box in frame (eye on a straight line, aim on the box until the end), landing as the chains launch; the move (and the push-in) arcs over the other units' heads (`PuzzleCloseup.PlanMove`: the lowest of 0-3 m arcs keeping every other body over 1.6 m from the eye in view, sampled every 0.02 s), or cuts when none clears (log `SBPUZZLE cam move in|out arc= cut= nearest=`; proof 50379591421 swept past a teammate's face), so the chains, the crush and the "-30%" play in the battle view. 1.51 s
  added at 1x, scaled by battle speed (0.76 s at 2x, 0.50 s at 3x). The eye stands front-outward of the holder (the box's
  side), a little above it; 9 angles x 2 distances are tried and the first whose 0.22 m camera sphere and sight lines
  clear every unit's BodyPhysics capsules (a rough capsule for a stand-in) wins; none clear = no close-up. Skipped with
  Reduce motion, in auto-replay/Auto Climb once seen this session (the lair reveal's replay rule; there is no 3x rule for
  cinematics), and when no box hangs; a tap eases it back in 0.12 s and cuts the rest of the pre-roll or hold. The HUD
  steps aside ("Tap to skip"); the subtitle stays. Log: `SBPUZZLE cam=closeup eye=.. look=.. box=..` or
  `SBPUZZLE cam=battle reason=..`. Tests: PuzzleCloseupTests.
- **Sound:** `sfx_hells_puzzle.ogg`, one code-made cue on the section 5.5 timeline (`Tools~/audio/make_puzzle.py`). The
  whisper is a **placeholder**: breath noise through moving vowel formants, no words; the line shows as a subtitle in the
  battle banner ("Open me..." then "...and owe me."). No voice asset or TTS was used. The cue plays at 1x pitch at any
  battle speed (at 2x/3x it runs past the visuals). It runs on the close-up's show clock with a push-in bed and a hold hum,
  skipped by seeking when those parts of the show are not there (5.5).
- **Tour:** `ShotsMode.PuzzleTour` (skip with `-sbShotsNoPuzzle`): a pilot hero holds it, Home frame, then a 2-6 boss
  fight on auto; every beat freezes the battle for one frame (puzzle-<n>-<beat>.jpg) and logs `SBPUZZLE` lines; dormant,
  awakening, opening and bloom are shot from the close-up (`SBPUZZLE beat <b> cam=closeup w=1.00` and
  `SBPUZZLE cam=closeup beat=<b>`), the chains onward from the battle view.
- **Needs a real build:** the hang and swing against the thigh, glTFast's clip binding on the pendant, the material's
  look, the cinematic's timing and the chains' readability at battle size, the sound mix.

