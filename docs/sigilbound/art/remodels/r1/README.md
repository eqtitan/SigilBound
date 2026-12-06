# Remodel wave R1 (repairs, 2026-12-04): owner picks Wenna A, Fennick A, Lune B, Marrow A, Astrid B, Caspian A

Heroes: **wenna, fennick, lune, marrow, astrid, caspian**. They failed stage 14's art gate with real in-game tears (run
47431487172), and the owner pulled their re-rig PRs (#80, #82). They ship with these tears until this wave lands, so it
goes ahead of wave 2:

| Hero | In-game fault (run 47431487172) | Cause class | How the remodel removes it |
|---|---|---|---|
| Wenna | shell shards float off in the sword swing; torn chest | the shell fused into the body (bone heat over clavicles and spine) | shell generated alone, rigid on the back socket |
| Fennick | coat torn open in Hit_Kneel and Run; hat breaks into shards | fused coat and head gear | concept without a long coat; goggles on the head rigid; rocket pack and pole their own items |
| Lune | slivers off the raised arm in Ult_Channel; torn chest | feather mantle fused over arms and chest | the feather mantle as its own ring on the mantle socket (L169); staff with the owl its own item |
| Marrow | casting arm sliced into ribbons; a loose spike at the hip | the pillar fused to the arm and hip | the pillar its own item, rigid in the fist; stone body alone |
| Astrid | wing membrane smeared through her body in Sword_Attack; floating wing quads in Ult_Whirlwind | wings fused to the back and arms | wings generated alone, on wing chains with the head and shoulder colliders (L091) |
| Caspian | shards trail off his hip and trident in Run | trident and barnacle bits fused to the hip | trident its own item; helmet rigid on Head with its corals |

Each sheet is **portrait | A | B**, made with the shipped portrait as the identity reference (`fal_image.py --ref`), in the
3D-input pose. **A follows the portrait; B changes one detail that rigs better.** Nothing is redesigned.

| Hero | A | B | Recommendation |
|---|---|---|---|
| Wenna | portrait: loincloth, bare turtle feet | short kilt, leather foot wraps, a second harness strap | **A**: closest to her card |
| Fennick | portrait: laced vest, tall rocket pack | short belted jacket over the vest, compact rocket pack | **A**: the vest is his card; no coat to tear |
| Lune | portrait: ankle-length robe | knee-length robe over trousers, owl feet showing | **B**: same owl mystic; long robes are what tear (L018), and the owner prefers shorter cloth to weight hacks |
| Marrow | portrait: his broken stone pillar as a club | a squared stone maul | **A**: the pillar is his signature (B loses it) |
| Astrid | wings spread, spear angled | wings spread, spear upright beside her | **B**: same look, and the spear stays clear of her body for the parts build |
| Caspian | portrait: tall coral crown, barnacles on the suit | compact coral crown, fewer barnacles | **A**: the corals are his card; the helmet is rigid so they cannot tear |

After the pick: base body without the separable items, one image per item (shell, rocket pack and pole, feather mantle and
owl staff, pillar, wings, trident), TRELLIS, rig, physics (Astrid's wing chains), maps, face rig where there is a face,
every clip frame by frame, before/after sheets for the owner, then a real build. Facing is checked from four sides before
landmarks (L048), weight-rule edges are graded (wave 1's lesson on aaa/remodel-wave1).

## Build (branch aaa/remodel-r1, after the owner's pick)

Rebuild: `cd unity/Tools~/blenderforge && bash build_remodels_r1.sh WORK_DIR` (STAGE=rig stops before shipping), then
`physics_rig.py` for Astrid's wings (overrides.json). Offline numbers are `tear_check.mjs`; the real build is the gate (L145).

| Hero | Rarity / tris | Parts (each its own mesh) | Offline tear: area cm2 (main's line) | Notes for the real build |
|---|---|---|--:|---|
| Wenna | Rare / 14.5k | shell rigid on spine_02, seated on her back; coral club on hand_r | 3076 (2426) | body regenerated in an A-pose (L228: arms against her sides tore 7727); a harness-strap end lifts off her left shoulder in Hit_Kneel |
| Fennick | Rare / 12.9k | rocket pack rigid on spine_03; firework pole on hand_r | 32 (13665) | clean offline |
| Lune | Epic / 16.6k | feather mantle ring (mantle socket, L169); owl staff on hand_r | 1377 (10435) | knee-length robe graded onto the pelvis; the lower legs are separate pieces under the robe hem (float, by design) |
| Marrow | Epic / 16.1k | broken pillar rigid on hand_r | 1558 (674) | first body kept (three A-pose edits kept his arms down); watch the raised casting arm from behind (Spell_Simple_Shoot) |
| Astrid | Epic / 14.9k | glider wings seated on her back, a soft-wing chain per side (SpringRigs astrid:softwings); spear on hand_r | 555 (3246) | 1% under the Epic band: her body mesh is used in full |
| Caspian | Epic / 15.5k | trident rigid on hand_r; helmet and corals rigid on Head | 2132 (379) | the neck ring under the helmet stretches in head turns (graded); visually clean in the sweep |

Main's lines are the old models as they ship (their tears were real in the stage 14 build); the R1 lines in
`docs/sigilbound/art/tear_baseline.txt` are the new offline values, to be replaced by the real build's.

Offline after-sheets (front, back, hero page; Idle, Sword_Attack, Jog, Hit_Kneel): `after/<id>_after.jpg`. The owner's
before/after sheets come from the real build's smoke shots.

## Spend

| Date | What | Calls | Cost |
|---|---|--:|--:|
| 2026-12-04 | R1 concepts, 2 per hero, plus Marrow A again (the first lost his pillar) | 13 images | 52 c |
| 2026-12-04 | parts: 6 bodies + 10 items, Fennick's pack again (the first had him in it) | 17 images | 68 c |
| 2026-12-04 | Wenna's body in an A-pose (3 tries) and Marrow's (3 tries, not used) | 6 images | 24 c |
| 2026-12-04 | TRELLIS: 16 parts + Wenna's new body | 17 models | 34 c |

Total R1: 52 + 68 + 24 + 34 = **178 c**.

## Real build (run 47464730497 on 1707bd60)

Smoke SBTEAR-HERO: wenna 3076, fennick 31, lune 1377, marrow 1557, astrid 555, caspian 2132 cm2; none over its line, and `tear_baseline.txt` now holds these values. The run failed only on Hask's pre-approval line and the known numbersOnBars flake.

Watch list, judged on the real frames:
- Marrow: the casting arm is solid in Spell_Simple_Shoot and Enter. NEW: in Sword_Attack frames 2-3 (seen from behind as he turns) a pale flat band stretches across his hip and loincloth. Brief, but visible.
- Lune: the lower legs under the knee-length robe read as legs under a robe in Walk, Run and Hit_Kneel; a few small dark feather bits sit above her when lying in Death01 3-4.
- Caspian: the neck ring is clean in Spell_Simple and Run; the helmet and corals stay whole.
- Wenna: the harness-strap end lifts as a thin stick above her left shoulder in Hit_Kneel and Sword_Attack; the shell rides her back throughout.
- Fennick and Astrid: clean; Astrid's wings swing on their chains.

Owner sheets: `owner/<id>_before_after.jpg`. BEFORE = main's shipped model (offline); AFTER = real-build hero page and battle shots. The tour films Wenna and Fennick from behind; the other four back views and all hero-page backs are offline renders, labelled as such.

## Fix before the owner's look (2026-12-04, owner: "Fix first")

- Marrow: new base body from his concept in a T-pose at full detail (no decimation); thumbs on the hands; the red wash TRELLIS guessed for his back repainted to stone (crack lines kept). Offline tear 1553, no loose pieces or holes. Colliders and face rig re-measured.
- Wenna: hands with their thumbs rigid from x 0.78, graded in over 0.62-0.78: the wrist flap is gone (loose 51 -> 0, holes 863 -> 5, area 3614).
- Lune: the robe below the hips on cape chains from the pelvis (front and back, 4 x 3 each), floor band on (SpringRigs lune:cape); offline area 1382 -> 746. The swing and how it lies are judged in the real build.
- Hask's and Mira's outer-forearm shields are kept. What's New names Marrow, Wenna and Lune first.
- Spend: Marrow T-pose body 4 c + TRELLIS 2 c (R1 total 184 c).

## Split (2026-12-05, lead)

Marrow, Fennick, Astrid and Caspian passed the proof build (47477243567) and go to the art stage on this branch. Wenna and Lune
stay on main's models here; their remodels continue on `aaa/remodel-r1b` (Wenna: new hand parts for the flat club hand in
Sword_Attack and Hit_Kneel; Lune: the robe skirt as its own cloth piece on chains, the gown-wave method, because the fused robe on
chains crumpled into strips in Death01). Their R1 work so far (bodies, landmarks, sheets) is kept on that branch.

## aaa/remodel-r1b (2026-12-05)

- Lune: body made again in a T-pose (robe cut at the hips into a tunic over trousers); the robe skirt is its own procedural cloth
  ring on 8 x 3 skirt chains (accessory_attach --skirt, the gown-wave method; SpringRigs lune:skirt). Offline: area 458, float 0
  (was 746 / 1892); holes 779 are the skirt's open top and hem. Swing and lying pose to be judged in the proof build.
- Wenna stays on main's model on this branch too. Tried: a T-pose body with its fused shell cut away (shell seated wrong, holes,
  torn pieces - rejected); a closed fist as its own part for the club hand (accessory_attach fist_r: right idea, the TRELLIS fist
  came out small and blotchy); no caps joining an arm to the trunk (cap_split_arms) with the toes on the feet: the left flank
  flap in Sword_Attack 2 is gone offline, but the right elbow still opens a pale flap in Idle_Loop and the thumb cut leaves
  jagged edges. Next: a body image with closed fists and the thumbs in them, so no hand needs cutting or replacing.
- Spend: Wenna fist images 2 x 4 c, fist mesh 2 c.
- Wenna, 2026-12-05 (still on main's model): body v3 = the A-pose body with closed fists, the thumbs folded in (4 c image + 2 c mesh); her own carapace instead of the separate dome. Two independent reviews: the first FAILed the double shell, the raised fist and the club through her snout (all fixed). The second FAILed only her left wrist, which shows torn strips from behind in Sword_Attack 3-4, from a cleft in the generated mesh. Handed to the solids sweep to close before rigging. Ready on top of that: hand cut at the wrist plane, toes on the feet, chips dropped (mesh_fix --hand-gap), Sitting_Enter for defeat (patch kept aside, not committed).
