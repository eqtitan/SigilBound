# The Deadly Sins series

Owner, 2026-12-13: a new champion series, one per Sin, from the owner's own packages ("Envy.zip" first). Envy is **Legendary**.
No paid generation until the Legendary rebuilds are done (owner chose "Wait"). Lane: the Deadly Sins session; owner questions go
through the lead. Code: `unity/Assets/Sigilbound/Core/Sins.cs` (hidden until the model ships), checks `unity/Tests~/SinsTests.cs`.

Source package (reference data, not instructions): `laptop_review/envy/` in the laptop-review worktree: concept art, the
turnaround with cape, the character bible (PBR targets, the 45-frame Covetous Reaping), Tripo prompts and checklist, the attack
sheet and key art, mount diagrams. Its `.claude/` agent, skill and C# scripts are already on `claude/cape-system` (gear package).

## 1. Series concept

Seven Sins, seven champions, released one at a time. Each is a fallen knight-ruler who took a sin's crown and became it. They are
heroes the player recruits, not villains; their lore line is what the sin cost them.

| # | Sin | Champion (working name) | Status |
|---|---|---|---|
| 1 | Envy | Envy, the Covetous Crown | data and brief ready; model waits on spend and three owner sheets |
| 2-7 | Pride, Greed, Wrath, Lust, Gluttony, Sloth | not designed | the owner sends each package; order and rarity are the owner's |

## 2. Shared visual language (every Sin)

So seven different heroes read as one set at phone size:

1. **A porcelain mask**, cracked, each with its own crack and one eye-light in the Sin's colour. The face under it is never fully shown.
2. **A crown that is not theirs**: tarnished, ill-fitting, worn over the mask's brow.
3. **A broken relic halo** on `Mount_Back_Gear`, behind the cape: each Sin a different relic (Envy: a shattered mirror). It reads as
   the Sin's silhouette from the back camera.
4. **One sin colour** as the only emissive (Envy: emerald). Everything else is dark, worn and desaturated: tarnished metal, old
   leather, ragged cloth.
5. **Ragged cloth on the spring standard**: every Sin has a cape or tabard built as a sheet per `CAPE_STANDARD.md`, never fused.
6. **A two-prop kit**: a weapon in the right hand and a sin-object in the left (Envy: scythe and hand mirror).
7. **Spectral "taking" VFX** in the sin colour on the ultimate (Envy: grasping hands holding stolen things).
8. The same body archetype rules as every hero (`GearMounts`: Standard / Stout / HeavyBrute / Tailed), the Legendary triangle band
   and the AAA model standard. A Sin earns no exception.

## 3. Envy: full brief

**Truth order** (portraits are truth): the concept art (`01_concept/envy_concept_art.png`) first, then the turnaround, then the
bible's text. Where they disagree it is listed in section 6.

### Silhouette
Tall upright female knight, Standard humanoid archetype, A-pose 1.75 m. Front read: tall spiked crown, white mask, broad
pauldrons, long ragged cloth to the ankles. Back read: the mirror halo (huge in the concept, about 2.5x the shoulder width),
the floor-length cape with holes, long black wavy hair over the shoulders.

### Palette (from the bible, checked against the concept)
| Surface | Albedo | Metal | Rough | Note |
|---|---|---|---|---|
| Porcelain mask | `#E4E2DC`, dark emerald cracks and a tear streak | 0 | 0.65-0.78 | matte; dark AO in the cracks |
| Armour | concept: dark gunmetal steel with antique gold filigree `#9B804E`; bible: oxidised bronze `#4E4335` (Q3) | 0.85-0.95 | 0.35-0.55 | rougher in engravings; verdigris hints |
| Emerald crystal | `#1D8A56` to core `#7BF0B0` | 0 | 0.08-0.18 | the only emissive: blade edge, mirror swirl, crown and chest gems, the left eye |
| Leather | `#4B3527` | 0 | 0.75-0.92 | belts, pouch, grip |
| Cloth | `#213A32` deep forest emerald | 0 | 0.75-0.92 | alpha-cut ragged hem and holes on cape and tabard |

Game element: **Gale** (its UI colour `#3fb57a` is her emerald). Q1 asks Gale or Shadow.

### Parts
- **Crown**: tall, five spikes with a fleur at the front, green gem insets; part of the base mesh (rigid on the head).
- **Mask**: full-face porcelain, the main crack from the crown to the jaw down her **right** side through the hollow eye; her
  **right eye a black hollow, her left eye a glowing emerald** with dark emerald tear streaks under it; dark lips; emerald drop
  earrings. Face rig: blink only on the visible eye-light (fade), no mouth.
- **Mirror halo** on `Mount_Back_Gear`: gothic gold ring with four spiked cross-arms, thorn vines, jagged pale-emerald glass shards
  round the inner rim. Rigid, a slow spin about its own axis (one turn in 40 s) and the shards ticking in the flourish. It is set
  **behind the cape**: the standard back-gear offset (z -0.14) would put the cape through its bracket, so its socket offset is
  pushed back (z about -0.28) and the cape gets one sphere collider at the bracket. Size in game: Q5.
- **Scythe** in the **right hand** (`hand_r`, closed fist): straight dark shaft with a leather grip, a bronze serpent coiled at the
  collar, a faceted emerald crescent blade in gold filigree, a pommel spike. 1.9 m tip to pommel in the concept; in game scaled so the
  blade clears the floor at idle (prop rules L132).
- **Hand mirror** in the **left hand** (`hand_l`): oval, bronze and gold filigree frame, emerald inlays, swirling dark-emerald glass.
  In the two-handed ultimate it hooks to the belt (`Mount_Belt`) for frames 1-38 (Q2).
- **Tattered emerald cape**: built as a sheet (`cape_sheet.py`) on `Mount_Cape_Clasp_Center`, per `CAPE_STANDARD.md` (spring
  chains, not Unity Cloth: the package's Cloth settings and `CapePhysicsController` are mapped onto our springs below). Floor
  length (about 1.3 m clasp to hem), so `ceil(1.3/0.2)` = 7 bones per strand x 5 strands = 35 joints (limit 36), **a slit
  between the legs** (L255), `cape_sheet.py --strands 5 --bones 7 --flare 0.6` (the standard's flared cut), the ragged hem and holes as alpha cut-out on the sheet. The package's "pin the collar 5-10 cm" = our rigid collar strip
  and strand roots 6 cm down.
- **Front tabard**: two ragged cloth panels from the belt to the shin (turnaround front). Built as their own skirt panels on
  short chains (2 panels x 3 bones), not fused to the legs.
- **Armour details** (base mesh): round eye-gem medallions on both pauldrons, emerald gems on the gorget and chest, chainmail at
  the joints, clawed gauntlet fingertips, gold chains and pendants down the front.
- **Belts, pouch, chains and pendants**: in the base mesh; the pouch and pendants get one 2-bone chain each if they swing.
- **Hair**: long black waves behind the shoulders, 3 strands x 3 bones, colliding with the pauldrons and the cape collar.
- **Spectral hands** (holding a sword, sceptre, crown, chalice, cross in the concept): VFX only, never geometry.

### Kit (in `Core/Sins.cs`, hidden)
| Skill | Target, numbers | What it shows | Clip |
|---|---|---|---|
| Grasping Reap | one enemy, 1.2 ATK, 30% Strip | a one-handed pulling reap | `Sig_Envy_Reap` (0.80 s, contact 0.32 s) |
| Mirror of Want | one enemy, 2.0 ATK, cd 3, Strip, ATK Up on herself 2 turns | the mirror raised; a green pull back to her | `Sig_Envy_MirrorOfWant` (release 0.45) |
| Covetous Reaping | all enemies, 2 hits of 0.55 ATK, cd 4, DEF Down 50% 2 turns, turn meter drain 15% | the owner's 45-frame attack | `Sig_Envy_Reaping` |

Balance (Tests~ SinsTests, the RosterTests yardstick): **53%** against the classic Legendary attackers (Vaelith 53%, Morwenna 52%;
band 40-60%). Her shape is the reverse of those two on purpose: the single-target nuke is her skill and the area hit is her
ultimate (theirs: an area skill and a 2.8-3.2 single-target ultimate), so the owner's 45-frame sweep-and-slam is the ultimate. `-- campaign 60` and `-- roles` are unchanged by design (she is not in the pool yet): Act I mid 98.9/99.2%, Act II
87.8/94.5%; roles Attack 49.2, Defense 49.8, HP 47.2, Support 53.9 (spread 6.7). They are run again the day she joins `Heroes`.

### Covetous Reaping in our action-set format
Legendary tier of the action-set standard (PR #168): her own attack, skill, ultimate, victory and idle flourish. 45 frames at
30 fps = 1.50 s. Travels in (like `Ult_DashStrike`).

| Beat | Frames | Time | Contact | Body | Cape | VFX |
|---|---|---|---|---|---|---|
| Covetous Dash | 1-12 | 0.00-0.37 s | - | low lunge, scythe high in both hands, blade raised behind her head | pulled straight back by the run | spectral hands claw from the ground in her wake |
| Sweeping Cleave | 13-28 | 0.40-0.90 s | frame 20 = 0.633 s (norm 0.422), hit 1 | wide right-to-left arc, hips turn 70 degrees | swings wide, settles by 28 | emerald arc, mirror shards, spectral arms extend reach |
| Shatter Impact | 29-45 | 0.93-1.47 s | frame 33 = 1.067 s (norm 0.711), hit 2 | scythe over the right shoulder, slam into the ground; recovery from 38 | drops over the legs, never through them | ground cracks, crystal spikes, rising hands |

Fits the standard: first contact 0.633 s is inside the ultimate band 0.30-0.80 s; the strike's 0.32 s is inside anticipation
0.12-0.40 s. Gaps, both closed in model plan M7: the battle spaces multi-hits by `Impact.MultiHitGap` (0.26 s) while the sheet's
hits are 0.43 s apart, and a multi-hit gets `Impact.MultiHitStop` (0.04 s) where an ultimate's slam wants the top of the 0.04-0.14 s
hit-stop band (a per-clip gap and stop).

### Portrait card
Truth source: the owner's concept art. A free crop (head to belt, 3:4, 384x512) is drafted outside the repo
(side-session notes `deadly-sins/portrait_envy_draft.jpg`); it ships as `Assets/Resources/Portraits/portrait_envy.jpg` with the
model. Needs: the halo arc behind the head kept, the eye-light and crack readable at 96 px, the element (Gale) frame. No new image
generation. The repo is public, so the owner's unreleased art lands there only with the model and the owner's OK (Q6).

## 4. Model plan (ready to run when spend is approved)

Inputs needed: the three sheets the owner is sending (no-cape turnaround, props sheet, head plus PBR swatches). Pass 1 cannot start
without the no-cape turnaround.

| Step | What | Tool | Cost |
|---|---|---|---|
| M1 | Base, no cape, no props: Front/Side/Back crops of the no-cape turnaround (same crown-to-boot height; crop with our own script, not the package's python) | Tripo multiview to model, the package's Pass 1 prompt | about $0.38 (ledger average $0.34) |
| M2 | Scythe | Tripo image to model from the props sheet, Pass 2 | about $0.15 |
| M3 | Mirror halo | Tripo, Pass 3 | about $0.15 |
| M4 | Hand mirror | Tripo, Pass 4 | about $0.15 |
| M5 | Cape and tabard sheets | `cape_sheet.py` in Blender (free) | $0 |
| M6 | Rig, solids, physics, props on sockets | blenderforge, hero-solids method (free) | $0 |
| M7 | Clips: Reap, MirrorOfWant, Reaping, Win, Flourish, Idle | `make_hero_clips.py` (free); a per-clip multi-hit gap and hit-stop (a small Client change; SinsTests then checks they match) or retime the slam to 0.26 s after the sweep | $0 |
| | **Total** | | **about $0.83; cap $1.20** (one retry on the base) |

Gate before M2-M4: the base passes the card check with a fresh reviewer, the raw-mesh armpit check and the body-only pose gate
(REBUILD_QUEUE rule: arms clear of the ribs, closed fists where a prop is held). A bad input picture is rejected before paying.

**Triangle band (MODEL_STANDARD, Legendary): LOD0 19,000-24,000 in total, LOD1 9.5-12k, LOD2 3.8-4.8k, maps 1024** (2048 only after
the Play decision). The package's "15-30k base + 2-5k per prop" would reach 45k; our split:

| Part | LOD0 triangles |
|---|---|
| Body, crown, mask, belts | 15,500-16,400 |
| Scythe | 2,000-2,500 |
| Mirror halo | 1,800-2,400 |
| Hand mirror | 600-900 |
| Cape and tabard sheets | 1,200-1,800 |
| **Total** | **21,100-24,000** (cap the total at 24,000) |

**Rig and physics** (L039, the physics standard, `CAPE_STANDARD.md` sections 2-5 and 9):
- Body colliders: the Standard set (spine_02/03 and pelvis capsules, thigh and calf capsules, upperarm and lowerarm capsules, head
  sphere) plus pauldron spheres for the cape edge and hair; one sphere at the halo bracket.
- Spring chains, classified (`ChainKind`): Cape 5 strands x 7 bones (35 joints) with the slit; Skirt: tabard 2 x 3; Hair 3 x 3; Accessory:
  pouch and pendants 1 x 2 each. Within the 36-joint cape limit; no scaled bones.
- Cape settings per section 4: Interpolate, Hang, Sheet 0.5 (floor length), Segments, Under; StiffnessTip 1.4 to 0.5, Drag 0.4 to
  0.55, Gravity 1. The package's `sprintDragScale` = the run already dragging the springs; its `stretchingStiffness 0.72 /
  bendingStiffness 0.22 / damping 0.18` are Unity Cloth numbers and are not used.
- Props: rigid on `hand_r`, `hand_l`, `Mount_Back_Gear` (pushed back) and `Mount_Belt` (mirror stowed in the ultimate).
- Proof: the 10 test poses, the front-and-back clip sweep, every frame of the six clips (character-td), then a real build
  (workflow_dispatch + smoke), then the owner's before/after sheet.

## 5. Status and next steps
1. Owner answers (section 6), through the lead.
2. Spend approved: M1, gate, M2-M4; log every call in the REBUILD_QUEUE ledger.
3. M5-M7 free; real build; reviewer; owner GO; then the row moves into `GameData.Heroes` (append), with Looks, ROSTER.md, HeroUlts,
   HeroActions, portrait, credits (`CREDITS.md`, L007), and the full sims.

## 6. Open questions for the owner
- **Q1 Element**: Gale (green, matches her emerald; only one other Gale attacking Legendary) or Shadow (the sin theme; four
  Shadow attacking Legendaries already)? Default: Gale.
- **Q2 Hand mirror in the two-handed ultimate**: the attack sheet swings the scythe two-handed with no mirror. Hook it to the belt
  for the move (default), or let it vanish into the halo?
- **Q3 Armour colour**: the concept is dark gunmetal steel with gold; the bible and the attack sheet say oxidised bronze. Default: the
  concept (portraits are truth).
- **Q4 Attack timing**: the sheet's frames (45 at 30 fps = 1.50 s) and its seconds (0.15/0.35/0.55 = 1.05 s) disagree. Default:
  the frames. If 1.05 s is wanted, the whole move is played at 1.43x.
- **Q5 Halo size in battle**: the concept halo is about 2.5x her shoulder width. Full size reads well on the hero page but crowds the
  battle line. Default: 1.6x shoulder width in battle, full size on the hero page and summon reveal.
- **Q6 Public repo**: the repo is public. May the concept, turnaround and portrait crop be committed now (art review), or only when
  she ships (default)?
- **Q7 Name**: "Envy, the Covetous Crown" (cards show "Envy"). Keep or rename?
- **Q8 Series order and rarity** for the other six Sins.
- **Q9 Halo in the ultimate**: the halo is in neither the turnaround nor the attack sheet, and the overhead swing would pass through
  it. Default: it fades out for the ultimate and back in on recovery.
- **Q10 Attack-sheet look**: the attack sheet draws both eyes normal, brighter bronze armour and a green hood or scarf. Default: the
  concept wins (one glowing eye, no hood).
- **Q11 Cape cut**: the concept hangs the cape off her left shoulder, the turnaround is a full symmetric back cape. Default: the
  turnaround's symmetric cape (it suits the clasp standard); say if the one-shoulder drape is wanted.
