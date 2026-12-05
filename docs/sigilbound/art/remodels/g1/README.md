# Remodel wave G1 (gowns): aurelia, hilde, imogen, liora, lyra

Started 2026-12-05 (REMODEL_PROGRAMME.md, G1). Their long gowns swing out as one stiff panel in Sword_Attack and stay a
raised block when they lie down. Each is rebuilt as separate parts, with the skirt as its own cloth piece on skirt chains
(accessory_attach --skirt, the method proved on Lune) and props as their own meshes.

Owner rule 2026-12-05: agents settle concepts and options with an independent reviewer; the owner sees only the final
real-build before/after. Image-to-3D output goes through hero-solids' SOLIDIFY step and gate before rigging.

## Concepts (fal nano-banana, the portrait as reference): `options_1.jpg`, `options_2.jpg`
A = ankle-length skirt, B = knee or calf length over leggings or boots.

| Hero | Pick | Why |
|---|---|---|
| Aurelia | B | faithful; boots and greaves show under the calf-length gown |
| Hilde | B | faithful; knee-length travelling skirt over trousers |
| Imogen | B | faithful; knee-length flame skirt over leggings |
| Liora | A | B's scaled leggings turn the gowned siren into another character |
| Lyra | B | faithful; calf-length star gown |

Independent reviewer (art-director): agreed with all five picks. Its notes: shields, harps, the drum and the trident must be
separate parts (they hide an arm in the concepts); Liora and Lyra's concept poses (harp across the body, three-quarter turn,
open mouth, pooled hem) are not 3D input.

## Base bodies: `bodies_tpose.jpg` (sources in unity/Tools~/artgen/sources/<id>/)
Front-facing T-pose, nothing held, mouth closed, the skirt removed or cut at the hips, helm, shield, bedroll, drum and cape off.

## Next
1. Part images: Aurelia helm, kite shield, sword; Hilde shield, sword, bedroll; Imogen drum, two sticks; Liora harp, trident;
   Lyra harp, cape; one fabric swatch per skirt.
2. TRELLIS, then hero-solids' SOLIDIFY and gate, then rig, attach, physics, face rig; every clip reviewed.
3. Shields on the "shield" socket (outer forearm, face out).

## Spend
| Date | What | Count | Cost |
|---|---|---|---|
| 2026-12-05 | concepts, two per hero | 10 images | 40 c |
| 2026-12-05 | T-pose base bodies | 5 images | 20 c |
| 2026-12-05 | part images (helm, shields, swords, bedroll, drum, stick, harps, trident): `parts.jpg` | 11 images | 44 c |
