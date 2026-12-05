# Remodel wave R1 (repairs): concepts for the owner's pick (2026-12-04)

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

## Spend

| Date | What | Calls | Cost |
|---|---|--:|--:|
| 2026-12-04 | R1 concepts, 2 per hero, plus Marrow A again (the first lost his pillar) | 13 images | 52 c |
