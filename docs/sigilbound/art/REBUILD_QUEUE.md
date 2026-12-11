# Rebuild queue: the whole roster against its portrait cards

Checked 2026-12-11 by the hero-solids lane. One row per hero with reasons: `roster_check.csv` (same folder). Update both when a hero changes state.

How it was judged: each shipped model beside its card, standing; every hero not obviously a different person was then checked again larger and in an attack pose, because several looked fine standing and came apart when they moved (Kharra). Offline pictures, no game lighting. "In progress" means a new model or an approved new body exists on the branch named in the table.

| Rarity | Match | Small fix | In progress | Rebuild | Cost of rebuilds |
|---|---|---|---|---|---|
| Mythical | 1 | 0 | 0 | 0 | $0.00 |
| Legendary | 1 | 7 | 5 | 16 | $5.44 |
| Epic | 0 | 3 | 11 | 31 | $10.54 |
| Rare | 1 | 2 | 8 | 39 | $13.26 |
| Common | 2 | 2 | 5 | 25 | $8.50 |
| **Total** | **5** | **14** | **29** | **111** | **$37.74** |

Cost: $0.34 a hero, the average of the 12 finished rebuilds in the HERO_PIPELINE.md log (Maelis 0.26, Seraphine, Solenne and Stormbearer 0.28, Kaelith, Silas and Pike 0.30, Juno 0.36, Zephyrine 0.38, Azura and Wynn 0.40, Nettle 0.58). Expect $0.28 when the first body is good.

**Budget (owner, 2026-12-11, through the lead): "Legendaries, $14".** $14 in total, for the 16 Legendary rebuilds plus Kettle, Wenna, Holt and Lune. Every lane stops and the lead is told at $12. Epic, Rare and Common wait for a new answer. A hero on this list is not patched for looks.

| Lane | Heroes, in order | Cap each |
|---|---|---|
| hero-solids | morwenna, obrecht, vorgrim, hartwin | $0.38 |
| hero-remodel-b | kettle, wenna (both $0.24 together, approved before), then aldric, leofric, pyrrhus, clemence | $0.38 |
| regen-a | ilsabet, nocturne, vaelith, wick | $0.38 |
| regen-b | aelira, ondessa, morvoren | $0.38 |
| must-fix-models | holt, lune ($0.16 each, approved before; after the owner's yes in that session), then kharra | $0.38 |

One hero per lane first. The second starts only when the first has passed the card check with a fresh reviewer, the raw-mesh armpit check and the body-only pose gate. Arms clear of the ribs up into the armpit; closed fists where a weapon is held; a bad concept picture is rejected before any 3D is paid for. At the cap: stop and ask.

### Ledger (kept by hero-solids; every lane logs a call before its next one)

| Date | Lane | Hero | Spent | Running total |
|---|---|---|---|---|
| to 2026-12-11 | all | HERO_PIPELINE.md log | $6.71 | $6.71 |
| 2026-12-11 | regen-b | aelira (5 pictures, 3 models) | $0.26 | $6.97 |
| 2026-12-11 | hero-solids | morwenna (4 pictures, 2 models) | $0.20 | $7.17 |
| 2026-12-11 | regen-b | aelira (2 more pictures; her total $0.34) | $0.08 | $7.25 |
| 2026-12-11 | regen-a | ilsabet (2 pictures, 3 models; list prices) | $0.14 | $7.39 |
| 2026-12-11 | hero-remodel-b | kettle (1 picture, 1 model) | $0.06 | $7.45 |
| 2026-12-11 | must-fix | holt (3 pictures, 1 model; list prices) | $0.14 | $7.59 |
| 2026-12-11 | regen-a | ilsabet (1 face paint; her total $0.18; list price) | $0.04 | $7.63 |
| 2026-12-11 | hero-solids | obrecht (1 picture, 2 models, the first from an empty cut-out; list prices) | $0.08 | $7.71 |

Approved before this budget and not yet spent: $0.34 (kettle and wenna 0.18, lune 0.16).

## Rebuild, by rarity

- **Legendary (16).** Shared old body, a different person from the card: aelira, aldric, clemence, ilsabet, leofric, morwenna, nocturne, ondessa, pyrrhus, vaelith, wick.
  - hartwin: breaks up in the attack; gaps in the plate
  - kharra: both arms in shards even standing; no boulder shoulder; head smooth
  - morvoren: staff in two pieces; hair and back in shards
  - obrecht: generated model but a different golem: no furnace belly or chimney
  - vorgrim: generated model but the dragon head became a red helmet; see-through legs
- **Epic (31).** Shared old body, a different person from the card: ambrose, auren, bastian, brann, calder, cinder, elowen, faelan, gideon, hendrick, ignis, kaija, kasimir, lucan, malachar, oriel, oswin, ottavia, sable, selene, thessaly, thrain, tindra, wendel, ysabeau, ysra.
  - kaito: near; kit body
  - rowan: near; kit body
  - saskia: generated model in shards
  - talvo: head far too small; arm stretches like rubber; sword and tail in pieces
  - umbra: near; kit body
- **Rare (39).** Shared old body, a different person from the card: agathe, amber, ansel, briar, corvan, corwin, dorian, dunstan, edric, ember, emeric, gorrum, grimsby, hale, ivo, kestrel, linnet, lumen, mabon, marisol, mungo, nerys, nyx, orla, quill, rhea, rhosyn, saoirse, sienna, sorrel, tamsin, tobias, velka, vesper.
  - benedict: right arm and mace in shards
  - corran: arm detached; staff not in his hand; skirt see-through
  - lazlo: arm and back open in the attack
  - neve: card has a fish tail; model has legs; feet see-through
  - perpetua: plain black dress in shards; parasol missing
- **Common (25).** Shared old body, a different person from the card: abel, bram, clover, cole, dace, drift, dulcie, greta, hettie, hobb, hollis, isla, jory, loam, merrit, morag, pernille, perrin, ronan, sprig, tallow, tilly.
  - brannoc: boot and cloak in shards; card face missing
  - nell: scythe and body in shards
  - poppy: face reads as a skull; legs stretch

## In progress

- aurex (Legendary): claude/regen-b-aurex-wip
- azura (Legendary): claude/regen-a-5be3d7
- kaelith (Legendary): claude/regen-a-5be3d7
- seraphine (Legendary): claude/regen-a-5be3d7
- zephyrine (Legendary): claude/regen-b-zephyrine-wip
- astrid (Epic): aaa/lune-r1b-fix (good offline)
- aurelia (Epic): aaa/g1-gowns
- caspian (Epic): aaa/lune-r1b-fix (good offline)
- fabian (Epic): sources only
- hilde (Epic): aaa/remodel-g1
- imogen (Epic): aaa/g1-gowns
- liora (Epic): aaa/g1-gowns
- lune (Epic): must-fix-models: after Holt (cap 0.16)
- lyra (Epic): aaa/remodel-g1
- maelis (Epic): art/maelis-stance (good offline)
- marrow (Epic): aaa/lune-r1b-fix (good offline)
- fennick (Rare): aaa/lune-r1b-fix (good offline)
- hask (Rare): aaa/lune-r1b-fix
- holt (Rare): must-fix-models: new body approved by the lead (cap 0.16)
- pike (Rare): claude/regen-b-silas-trunk (sources only)
- silas (Rare): claude/regen-b-silas-trunk
- wenna (Rare): aaa/wenna-remodel
- wynn (Rare): claude/regen-a-5be3d7
- ysolde (Rare): aaa/lune-r1b-fix
- kettle (Common): aaa/kettle-portrait
- mira (Common): aaa/kettle-portrait
- nettle (Common): art/holt-nettle-arms (good offline)
- pell (Common): aaa/lune-r1b-fix
- wren (Common): aaa/lune-r1b-fix

## Small fix (free)

- aveline (Legendary): weaving hoop missing; small holes behind the wings
- gloam (Legendary): see-through gaps at shoulders and hem
- nyssa (Legendary): card is purple; model is grey; arms see-through in the attack
- stormbearer (Legendary): repaired offline 2026-12-11 (shield worn, left fist, cape collar, hip plate); waiting for a real build
- ulfgar (Legendary): judged on his approved A2 body (#116, not merged yet); see-through inside the shoulder plates and at the knees; armour darker than the card
- vessa (Legendary): small see-through spots where the body joins the spider
- vex (Legendary): robe back see-through; white band on the crown
- augustin (Epic): card is a golden lion in gold and crimson; model is silver; second lion head missing
- crusk (Epic): card is dark teal with a crab claw; model is orange
- wystan (Epic): small see-through spots on the back; staff missing
- jasper (Rare): playing cards missing; back see-through in the attack
- juno (Rare): left palm smeared; legs through the skirt; slit edge torn
- rook (Common): see-through at back and one foot
- tansy (Common): left arm see-through; boomerangs missing

## Match

- ashmira (Mythical)
- solenne (Legendary): rebuilt 2026-12-11; waiting for a real build
- brega (Rare)
- barley (Common)
- odo (Common): waiting for his owner sheet
