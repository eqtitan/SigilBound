# Rarity triangle bands: audit (2026-12-03)

Owner decision 2026-12-03: per-rarity LOD0 bands instead of one 12-25k band for everyone (MODEL_STANDARD 5a). This is
the **audit first**: no model changed. Measured on main at `67603590` after `node prepare-models.mjs`, by
`unity/Tools~/models/poly_budget.mjs` (shipped meshes: the SBL1 LOD headers; maps: the shipped albedo KTX2). Full data:
[`POLY_BUDGET_AUDIT.csv`](POLY_BUDGET_AUDIT.csv). Re-run: `cd unity/Tools~/models && node prepare-models.mjs && node poly_budget.mjs --md`.

| Rarity | LOD0 band | Maps |
|---|--:|---|
| Common | 8-12k | 1024 |
| Rare | 12-15k | 1024 |
| Epic | 15-19k | 2048 |
| Legendary | 19-24k | 2048 |
| Mythical | 24-30k | 2048 + emissive mask |
| Bosses / Titan | up to 40k | 2048 |

## Summary

**151 of 160 heroes are outside their band** (131 over, 20 under; Ashmira is the one approved exception). Today rarity
does not show in the geometry at all: the average LOD0 is 21.6k for Common, 22.9k for Rare, 22.7k for Epic and 20.9k
for Legendary. 113 of the 131 "over" heroes are kit heroes built at the old 25,000 cap.

| Rarity | Heroes | In band | Over (decimate) | Under (regenerate) | Exception | Avg LOD0 | Mesh MB if fixed | Maps at band size | Map MB if moved to band |
|---|--:|--:|--:|--:|--:|--:|--:|---|--:|
| Mythical | 1 | 0 | 0 | 0 | 1 (ashmira 22.7k) | 22.7k | 0 | 0 of 1 (1536) | +0.3 |
| Legendary | 29 | 1 (gloam) | 18 | 10 | 0 | 20.9k | +1.0 | 1 of 29 | +23.4 |
| Epic | 45 | 3 | 36 | 6 | 0 | 22.7k | -4.0 | 0 of 45 | +38.2 |
| Rare | 50 | 0 | 47 | 3 | 0 | 22.9k | -8.2 | 50 of 50 | 0 |
| Common | 34 | 3 | 30 | 1 | 0 | 21.6k | -6.5 | 34 of 34 | 0 |
| Titan | 1 | 1 | 0 | 0 | 0 | 15.9k | 0 | 0 of 1 | +0.6 |
| **All** | **160** | **8** | **131** | **20** | **1** | | **-17.8** | | **+62.5** |

How far out (over: above the band top; under: below the floor):

- Legendary over: all 18 at 25.0k, **4% over** (a trim to 24k). Legendary under: 6 by 5-25%, 1 by 25-50%, 3 by more
  than half (aurex 11.9k, obrecht 8.9k, kharra 8.4k, nyssa 7.5k... see table).
- Epic over: 36 by 25-50% (25k to 19k = keep 76%). Epic under: caspian 14.5k (3%), astrid, marrow, saskia, talvo,
  maelis 7.5k.
- Rare over: 40 by more than half (25k to 15k = keep 60%), 6 by 5-25%, 1 within 5%. Rare under: jasper, neve, corran (5-25%).
- Common over: 26 by more than half (25k to 12k = keep 48%), 2 by 25-50%, 2 within 5% (brannoc, rook 12.4k).
  Common under: tansy 5.9k.

LOD1 and LOD2: LOD1 is 42-49% of LOD0 everywhere (the 50% target is met within the section 9 range of 40-55%); LOD2
is 20-25% on the 45 heroes that have one, and the 114 kit heroes still draw LOD1 as their lowest level (L116, PLAN 155).

## APK effect (182.5 of 190 MB; MB as the `apk budget` line counts them)

- **Meshes:** decimating the 131 over heroes to their band top saves about **19.9 MB**; regenerating the 20 under
  heroes to their floor adds about **2.1 MB**: net **-17.8 MB** (estimate: each hero's .glbz mesh share plus its LOD files,
  scaled by the triangle ratio; clips don't change).
- **Textures:** every hero but Gloam ships 1024 maps today, and the **sources are 1024 too** (157 of 160 albedo
  sources), so 2048 is not a resize: it needs new 2048 bakes. Moving Epic and up to 2048 adds about **62.5 MB**
  (Legendary 23.4, Epic 38.2, Mythical 0.3, Titan 0.6; KTX2 bytes scale with the pixels). Common and Rare are already
  at their 1024 band size, so there is nothing to save there.
- **Together:** all bands met = 182.5 - 17.8 + 62.5 = **about 227 MB**, 37 MB over the 190 MB limit. Meshes alone fit
  (about 165 MB). Meshes plus 2048 for Mythical and Legendary only: about 188.6 MB (1.4 MB left, too tight to count on).
  Epic at 2048 needs Play Asset Delivery (ROADMAP) or a smaller map set (for example a 2048 albedo with 1024 normal and mask).

### Textures: owner decision (2026-12-03)

**Mythical now, the rest later.** The meshes are fixed first (they pay for themselves). Mythical gets 2048 maps now
(+0.3 MB; Ashmira ships 1536 today). Legendary and Epic 2048 are decided once Play Asset Delivery is settled. Until then
the map column for Epic, Legendary and the Titan is a **target, not enforced**, and PolyBandTests does not check maps.

## Enforcement (this PR)

1. **MODEL_STANDARD 5a**: the band table; `unity/Tools~/models/rarity_bands.json` holds the numbers and the exception
   list (only place they live). Section 9's triangle row now points at the bands.
2. **Tests~ `PolyBandTests`**: always checks the bands file is sane (every rarity has a band, bands and maps rise with
   rarity, exceptions name real heroes with a reason). Measures every shipped hero's LOD0 against its band: in
   `"mode": "warn"` (now) it prints one WARN line and passes; flip to `"fail"` when the batches below land.
3. **prepare-models**: one report line, e.g. `Rarity bands (warn mode): 7 heroes in band, 131 over (decimate),
   20 under (regenerate), exceptions: ashmira 22.7k`.
4. **poly_budget.mjs**: the full table and CSV (this file).

## Fix batches (proposed order)

Each batch is one PR through the release train, with the turnaround sign-off (rule 8) on a sample of each kind; skip any
hero an open PR is remodelling (must-fix session). Decimation uses meshoptimizer with seams kept, exactly as LOD1 is
built today (it already reaches 42% on every hero, so 48-96% targets are safe); LOD1/LOD2 are then rebuilt from the
new LOD0 by prepare-models. Risk to watch: kit heroes' tiny UV islands (L116) may stop the LOD1 at more than 55% of a
12k Common, so check the LOD1 line after each batch.

| Batch | Heroes | Work | Why this order | APK |
|---|---|---|---|--:|
| B1 | 18 Legendary at 25.0k, 3 within 5% (rook, brannoc, perpetua) | trim 4% | lowest risk, no visible change; proves the decimate step end to end | -0.5 |
| B2 | 46 Rare over | decimate to 15k | biggest saving | -8.2 |
| B3 | 28 Common over | decimate to 12k | second saving; the deepest cut (48%), so watch faces and hands | -6.5 |
| B4 | 36 Epic over | decimate to 19k | smallest saving per hero | -4.0 |
| B5 | 10 Legendary + 6 Epic + 3 Rare + 1 Common under | regenerate via the art pipeline at the band floor, rarest first | needs generation and rigging; slow | +2.1 |
| Flip | - | `rarity_bands.json` mode to `fail` | after B5, or after B4 with the under heroes listed as exceptions | - |

**How a batch is applied:** add the heroes to `"decimate"` in `rarity_bands.json`. prepare-models trims each one's
shipped copy after the weld (`band-decimate.mjs`, to the band top x 0.98; face-rig vertices locked), so the committed
GLBs never change and taking a hero off the list restores it. `ModelPackTests` proves every shipped vertex is one of the
source's. Dispatch the build with `clip_heroes` set to the batch (worst first) so the clip tour shoots and tear-checks them.

**Owner decision 2026-12-05 (card trim-decision, L149): no trims below Legendary.** On #103 only 12 Legendaries stay trimmed (aldric azura leofric morwenna nocturne ondessa pyrrhus seraphine stormbearer ulfgar wick zephyrine, about 6%, each seen clean front and back in game); Vaelith, Solenne and every non-Legendary hero ship whole, in rarity_bands.json "overUntilRemodel" at their whole counts, until the remodels bring them into band. APK estimate about 182.2 MB. The batch notes below are the history of how that was found.

**Status:** B1 in PR #93 (branch `aaa/bands-b1-trim`). First real build (run 47256606130): 17 of 21 passed the tear gate;
aelira, clemence, ilsabet and kaelith failed against lines the game had never measured (L145; `tear_compare.mjs`). Re-run:
run 47271299069 on c6fee8ea: the 17 with the hardened trim (open borders, small/thin pieces and spring cloth locked;
holes exactly unchanged) all passed; the four untrimmed read the same as trimmed (aelira 646, kaelith 735, clemence 599,
ilsabet 345: 1.4-5.7x their offline lines), so the gap was the measure, not the trim. The owner accepted their real-build lines
after a frame review (2026-12-04; Kaelith skirt and Clemence cape queued as must-fix); they stay untrimmed (no later batch took them). Morwenna draws LOD1 on Low, like the other kit heroes (L144).
Each batch build: `node tear_compare.mjs SMOKE_DIR --record RUN` after prepare-models; PolyBandTests needs a passing
trimmed in-game record (`docs/sigilbound/art/tear_game.txt`) for every hero on the trim list.

**B2 (Rares), branch `aaa/bands-b2-rares`, stacked on #93:** 8 of the 42 eligible Rares are trimmed to 14.7k (agathe,
benedict, corvan, ember, juno, lazlo, nerys, quill); offline every tear measure is level or lower and LOD1/LOD2 keep their
ratios. Brega, holt, wenna and fennick are skipped (must-fix list and #82). The owner's decision for the other 34 (2026-12-04):
**trim as far as safe, regenerate later.** 31 are trimmed partway, 25k -> 17-22k (the lowest count where LOD1 stays at or under
58% and no offline tear measure gets worse); orla, velka and rhea stay whole. All 34 are listed in rarity_bands.json
"overUntilRemodel" with the count they ship at, and are regenerated at the band later. Why each one stopped where it did (L146):
- 26 can't reach 15k under the hardened trim's locks (seams, open borders, small pieces, spring cloth): amber, briar, dorian,
  dunstan, edric, emeric, gorrum, grimsby, hale, hask, ivo, kestrel, linnet, marisol, nyx, pike, rhosyn, saoirse, sienna, silas,
  sorrel, tamsin, tobias, vesper, wynn, ysolde (they stop at 15.2-18.1k);
- 5 reach it but their LOD1 can't get under 60% of the trimmed mesh (snap-merged seams): ansel, corwin, lumen, mabon, mungo;
- 3 trim but read worse offline: orla (area 935 -> 1358) and velka (1695 -> 2346), both also losing their LOD2, and rhea (float 24 -> 72).
All 39 trimmed Rares had offline-only tear lines (L145), so two builds: an untrimmed measuring build on #93 with the 39 in
clip_heroes (run 47358146078; its numbers are now their tear_baseline lines, 9 owner-accepted without frames), then the trimmed
batch build on #98 (run 47375456699). Trimmed vs untrimmed: 34 level or better; juno, grimsby, ivo and wynn rise in sunk only
(within their lines, run noise, kept); linnet's still rose 231 -> 314, so linnet ships whole and joins overUntilRemodel.
38 Rares ship trimmed. Sheet: docs/sigilbound/art/rollout/bands-b2/.

**B3 (Commons), branch `aaa/bands-b3-commons`, stacked on #98; owner 2026-12-04: trim as far as safe, regenerate later:** 26 Commons are trimmed (barley and
odo are being remodelled in #96/#99, brannoc and rook were in B1, nettle is in band). None reaches the band (11.76k): 22 stop
under the hardened locks at 12.3-18.5k and the 4 that reach it (clover, hettie, isla, pernille) keep LOD1 at 59-63%. So all 26 are
partial trims the B2 way (lowest count with LOD1 at or under 58% and no offline tear measure worse than untrimmed), listed in
"overUntilRemodel": clover, hettie, isla, pernille 13k; greta, tilly 15.0k; dulcie, morag, sprig 15k; wren 17k; mira 17.5k;
pell, tallow 18k; abel, hobb 19k; drift, merrit, perrin 20k; bram, dace, hollis, jory, kettle, loam, ronan 21k; cole 22k.
Offline: ok for all 26. Same two builds as B2: untrimmed measuring build on #98 with the 26 in clip_heroes (run 47394524887;
its numbers are now their tear_baseline lines; abel, bram and sprig read over their old offline lines and were owner-accepted,
sprig after frames), then the trimmed build on this branch (run 47411113349, smoke passed). Trimmed vs untrimmed: no still,
loose or area rise; clover, pernille, hobb and merrit rise in sunk only (within their lines, run noise; clover's and pernille's
worst-sunk frame, the lying Defeat_Slump pose, looks the same), so all 26 Commons ship trimmed. Sheet: docs/sigilbound/art/rollout/bands-b3/.

**B4 (Epics), branch `aaa/bands-b4-epics`, stacked on #102; owner 2026-12-04: trim as far as safe, regenerate later:** 33 of the 36 over-band Epics are trimmed
(augustin, bastian and ysabeau are being remade in #97). 15 reach the band at 18.6k: aurelia, auren, fabian, gideon, hilde,
ignis, imogen, kaija, lyra, oriel, ottavia, sable, selene, thessaly, tindra. 18 stop partway the B2/B3 way (lowest count with
LOD1 at or under 58% and no offline tear measure worse than untrimmed) and are listed in "overUntilRemodel": brann, elowen,
kasimir, oswin, rowan, wendel 20k; ambrose, calder, cinder, hendrick, thrain 21k; kaito, malachar 22k (LOD1); faelan 21k
(offline float); umbra 21k, lucan, ysra 22k, liora 23k (offline area). Offline: ok for all 33. Same two builds as B2 and B3:
an untrimmed measuring build on #102 with the 33 in clip_heroes (run 47427918136; its numbers are now their tear_baseline lines,
11 owner-accepted, aurelia, hilde and imogen after frames), then the trimmed build on this branch (run 47445789329).
Trimmed vs untrimmed: no still or loose rise; kasimir, rowan, thrain and kaito rise in sunk only (within their lines, run noise);
lyra's worst Run frame rose 1126 -> 1385 (her other Run frames fell, 1184 -> 1047 and 1172 -> 946; within the game's margin,
frames look the same), so all 33 Epics ship trimmed. The stiff long gowns (aurelia, hilde, imogen in the lunge; liora and lyra
lying down, both builds) are remodel items. Sheet: docs/sigilbound/art/rollout/bands-b4/.

Near misses (caspian 14.5k Epic, 3% under) could go on the exception list instead of a regeneration: owner's call per hero.

## Per hero
| Hero | Rarity | LOD0 | LOD1 | LOD2 | Band | Status | Albedo px (band) |
|---|---|--:|--:|--:|---|---|---|
| titan | Titan | 15.9k | - (-) | - (draws LOD1) | 0.0k-40.0k | in band | 1024 (2048) |
| ashmira | Mythical | 22.7k | 10.7k (47%) | - (draws LOD1) | 24.0k-30.0k | exception | 1536 (2048) |
| aelira | Legendary | 25.0k | 10.5k (42%) | 6.1k (24%) | 19.0k-24.0k | over | 1024 (2048) |
| aldric | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| azura | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| clemence | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| ilsabet | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| kaelith | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| vaelith | Legendary | 25.0k | 11.1k (45%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| zephyrine | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| leofric | Legendary | 25.0k | 10.7k (43%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| morwenna | Legendary | 25.0k | 10.5k (42%) | 6.2k (25%) | 19.0k-24.0k | over | 1024 (2048) |
| nocturne | Legendary | 25.0k | 10.6k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| pyrrhus | Legendary | 25.0k | 10.9k (44%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| seraphine | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| solenne | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| ulfgar | Legendary | 25.0k | 11.0k (44%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| wick | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| ondessa | Legendary | 25.0k | 10.5k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| stormbearer | Legendary | 25.0k | 10.6k (42%) | - (draws LOD1) | 19.0k-24.0k | over | 1024 (2048) |
| gloam | Legendary | 20.2k | 8.5k (42%) | 4.0k (20%) | 19.0k-24.0k | in band | 2048 |
| vessa | Legendary | 17.4k | 7.3k (42%) | 3.5k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| morvoren | Legendary | 17.3k | 7.3k (42%) | 3.5k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| vorgrim | Legendary | 17.0k | 7.1k (42%) | 3.4k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| hartwin | Legendary | 16.4k | 6.9k (42%) | 3.4k (21%) | 19.0k-24.0k | under | 1024 (2048) |
| aveline | Legendary | 15.2k | 6.4k (42%) | 3.0k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| vex | Legendary | 15.0k | 6.3k (42%) | 3.0k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| aurex | Legendary | 11.9k | 5.0k (42%) | 2.5k (21%) | 19.0k-24.0k | under | 1024 (2048) |
| obrecht | Legendary | 8.9k | 3.7k (42%) | 1.8k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| kharra | Legendary | 8.4k | 3.5k (42%) | 1.7k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| nyssa | Legendary | 7.5k | 3.2k (42%) | 1.5k (20%) | 19.0k-24.0k | under | 1024 (2048) |
| cinder | Epic | 25.0k | 12.2k (49%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| elowen | Epic | 25.0k | 11.6k (46%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| faelan | Epic | 25.0k | 10.8k (43%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| ignis | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| imogen | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| kaija | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| kasimir | Epic | 25.0k | 11.2k (45%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| liora | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| lucan | Epic | 25.0k | 11.0k (44%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| lyra | Epic | 25.0k | 10.5k (42%) | 6.2k (25%) | 15.0k-19.0k | over | 1024 (2048) |
| oriel | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| oswin | Epic | 25.0k | 10.9k (44%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| rowan | Epic | 25.0k | 11.4k (46%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| selene | Epic | 25.0k | 10.5k (42%) | 6.2k (25%) | 15.0k-19.0k | over | 1024 (2048) |
| thrain | Epic | 25.0k | 11.8k (47%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| umbra | Epic | 25.0k | 10.5k (42%) | 6.2k (25%) | 15.0k-19.0k | over | 1024 (2048) |
| ysabeau | Epic | 25.0k | 10.7k (43%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| ysra | Epic | 25.0k | 11.0k (44%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| ambrose | Epic | 25.0k | 12.2k (49%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| aurelia | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| auren | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| bastian | Epic | 25.0k | 11.9k (48%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| fabian | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| gideon | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| hendrick | Epic | 25.0k | 11.8k (47%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| hilde | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| kaito | Epic | 25.0k | 12.6k (50%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| malachar | Epic | 25.0k | 12.3k (49%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| ottavia | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| sable | Epic | 25.0k | 10.5k (42%) | 6.1k (24%) | 15.0k-19.0k | over | 1024 (2048) |
| thessaly | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| tindra | Epic | 25.0k | 10.5k (42%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| wendel | Epic | 25.0k | 11.2k (45%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| calder | Epic | 25.0k | 12.1k (48%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| brann | Epic | 24.8k | 11.6k (47%) | - (draws LOD1) | 15.0k-19.0k | over | 1024 (2048) |
| augustin | Epic | 24.6k | 12.3k (50%) | - (draws LOD1) | 15.0k-19.0k | over | 1536 (2048) |
| wystan | Epic | 18.0k | 7.5k (42%) | 3.6k (20%) | 15.0k-19.0k | in band | 1024 (2048) |
| lune | Epic | 16.9k | 7.1k (42%) | 3.4k (20%) | 15.0k-19.0k | in band | 1024 (2048) |
| crusk | Epic | 15.1k | 6.3k (42%) | 3.0k (20%) | 15.0k-19.0k | in band | 1024 (2048) |
| caspian | Epic | 14.5k | 6.1k (42%) | 3.2k (22%) | 15.0k-19.0k | under | 1024 (2048) |
| astrid | Epic | 14.0k | 5.9k (42%) | 2.8k (20%) | 15.0k-19.0k | under | 1024 (2048) |
| marrow | Epic | 13.6k | 5.7k (42%) | 2.7k (20%) | 15.0k-19.0k | under | 1024 (2048) |
| saskia | Epic | 11.3k | 4.8k (42%) | 2.3k (20%) | 15.0k-19.0k | under | 1024 (2048) |
| talvo | Epic | 11.0k | 4.6k (42%) | 2.2k (20%) | 15.0k-19.0k | under | 1024 (2048) |
| maelis | Epic | 7.5k | 3.1k (42%) | 1.5k (20%) | 15.0k-19.0k | under | 1024 (2048) |
| dunstan | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| edric | Rare | 25.0k | 12.0k (48%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| gorrum | Rare | 25.0k | 11.0k (44%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| hale | Rare | 25.0k | 12.2k (49%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| hask | Rare | 25.0k | 11.2k (45%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| ivo | Rare | 25.0k | 11.8k (47%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| lumen | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| nyx | Rare | 25.0k | 11.0k (44%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| orla | Rare | 25.0k | 10.5k (42%) | 5.9k (24%) | 12.0k-15.0k | over | 1024 |
| pike | Rare | 25.0k | 11.8k (47%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| rhea | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| rhosyn | Rare | 25.0k | 11.3k (45%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| saoirse | Rare | 25.0k | 10.7k (43%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| sienna | Rare | 25.0k | 11.0k (44%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| silas | Rare | 25.0k | 11.4k (46%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| sorrel | Rare | 25.0k | 12.0k (48%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| tamsin | Rare | 25.0k | 11.6k (46%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| velka | Rare | 25.0k | 10.5k (42%) | 5.9k (24%) | 12.0k-15.0k | over | 1024 |
| vesper | Rare | 25.0k | 12.3k (49%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| wynn | Rare | 25.0k | 11.9k (48%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| ysolde | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| agathe | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| amber | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| ansel | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| corvan | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| corwin | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| dorian | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| emeric | Rare | 25.0k | 12.4k (50%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| juno | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| linnet | Rare | 25.0k | 11.0k (44%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| mabon | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| marisol | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| tobias | Rare | 25.0k | 12.2k (49%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| briar | Rare | 25.0k | 12.2k (49%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| ember | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| grimsby | Rare | 25.0k | 10.5k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| kestrel | Rare | 25.0k | 10.6k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| quill | Rare | 24.1k | 10.1k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| mungo | Rare | 23.6k | 11.5k (49%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| nerys | Rare | 22.8k | 9.6k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| brega | Rare | 17.3k | 7.3k (42%) | - (draws LOD1) | 12.0k-15.0k | over | 1024 |
| fennick | Rare | 17.1k | 7.2k (42%) | 3.4k (20%) | 12.0k-15.0k | over | 1024 |
| holt | Rare | 17.1k | 7.2k (42%) | 3.4k (20%) | 12.0k-15.0k | over | 1024 |
| wenna | Rare | 17.1k | 7.2k (42%) | 3.4k (20%) | 12.0k-15.0k | over | 1024 |
| benedict | Rare | 17.1k | 7.2k (42%) | 3.4k (20%) | 12.0k-15.0k | over | 1024 |
| lazlo | Rare | 16.8k | 7.1k (42%) | 3.4k (20%) | 12.0k-15.0k | over | 1024 |
| perpetua | Rare | 15.4k | 6.5k (42%) | 3.1k (20%) | 12.0k-15.0k | over | 1024 |
| jasper | Rare | 11.3k | 4.7k (42%) | 2.3k (20%) | 12.0k-15.0k | under | 1024 |
| neve | Rare | 9.9k | 4.1k (42%) | 2.0k (20%) | 12.0k-15.0k | under | 1024 |
| corran | Rare | 9.4k | 3.9k (42%) | 1.9k (20%) | 12.0k-15.0k | under | 1024 |
| bram | Common | 25.0k | 11.7k (47%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| cole | Common | 25.0k | 12.7k (51%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| hollis | Common | 25.0k | 11.8k (47%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| kettle | Common | 25.0k | 11.9k (48%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| merrit | Common | 25.0k | 11.5k (46%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| mira | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| pell | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| perrin | Common | 25.0k | 11.2k (45%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| ronan | Common | 25.0k | 12.1k (49%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| sprig | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| tallow | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| dace | Common | 25.0k | 12.1k (49%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| greta | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| hobb | Common | 25.0k | 11.0k (44%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| jory | Common | 25.0k | 12.2k (49%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| loam | Common | 25.0k | 11.9k (48%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| tilly | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| wren | Common | 25.0k | 10.5k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| dulcie | Common | 24.8k | 10.4k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| drift | Common | 24.4k | 11.5k (47%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| abel | Common | 24.3k | 11.1k (45%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| morag | Common | 24.2k | 10.2k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| isla | Common | 23.3k | 9.8k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| hettie | Common | 23.2k | 9.8k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| pernille | Common | 22.8k | 9.6k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| clover | Common | 22.0k | 9.2k (42%) | - (draws LOD1) | 8.0k-12.0k | over | 1024 |
| barley | Common | 16.9k | 7.1k (42%) | 3.4k (20%) | 8.0k-12.0k | over | 1024 |
| odo | Common | 15.8k | 6.6k (42%) | 3.2k (20%) | 8.0k-12.0k | over | 1024 |
| brannoc | Common | 12.4k | 5.2k (42%) | 2.5k (20%) | 8.0k-12.0k | over | 1024 |
| rook | Common | 12.4k | 5.2k (42%) | 2.5k (20%) | 8.0k-12.0k | over | 1024 |
| nettle | Common | 11.4k | 4.8k (42%) | 2.3k (20%) | 8.0k-12.0k | in band | 1024 |
| poppy | Common | 10.8k | 4.5k (42%) | 2.4k (22%) | 8.0k-12.0k | in band | 1024 |
| nell | Common | 9.2k | 3.8k (42%) | 1.8k (20%) | 8.0k-12.0k | in band | 1024 |
| tansy | Common | 5.9k | 2.5k (42%) | 1.2k (20%) | 8.0k-12.0k | under | 1024 |

