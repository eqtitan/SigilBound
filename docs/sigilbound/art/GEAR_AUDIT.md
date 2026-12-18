# Gear physics audit: every hero, worst first

Against `GEAR_PHYSICS.md` (the gear standard), main 7b8c148f, 2026-12-05. Method:
1. **Chain inventory** of every shipped GLB (`sb_<k>_<i>` nodes by kind) plus the skeleton library chains in `RigProfiles`.
2. **Part classifier** (`physics_classify.py`, every hero): dangling parts and a body-fight score (how deep the part sits
   inside the body colliders over key battle frames without physics; "Body-fight" column, higher = worse).
3. **Roster grid** (`gear_sim.mjs` still renders of each hero's idle from behind, the side and back 3/4): what each hero
   actually wears. The web designs list items many 3D models do not have, so the eye overrides the design text.
4. **Live sweep of the 26 chained heroes** (`gear_sim.mjs`: the game's solver over idle, run, strike, hit, death and
   victory): capes stay out of the body in every standing clip (0 cm inside) and lie on the floor in Death01; Gloam's knee
   pad meets his tabard in Jog (6.8 cm, his known note). Every cape moved only 6-7 cm in the run: the hero's own travel never
   reached the cloth. Fixed by world inertia (GEAR_PHYSICS 5.1).
Real-build proof: the cape tour (SBCAPE) covers the older capes on every commit; gear batch 1 needs one dispatch with
`clip_heroes=kaelith,talvo,wick,ysabeau` (the lead or the Release Captain).

**Score /10**: 10 = everything worn that should swing does, on chains that pass the sweep. Minus 1.6 per weighted rigid
item (wings, tails, capes 3; gowns, long hair, banners 2; coats 1.5; veils, fur 1; small gear 0.5) and up to 1.5 for the
body-fight. A low score on a fused (i3d) hero usually means "separate the part first", not "add chains" (L018).

## Summary
- 26 heroes have GLB spring chains (21 capes, Aveline's and Ysabeau's wings, Jasper's coat, Gloam's tabard, Ashmira's
  cape and tail); Nyssa's wings and Gloam's Wisp run on skeleton library chains. The rest have none.
- Biggest rigid items: **wings** (Kaelith, Aurex, Vaelith, Tilly, Poppy, Astrid), **tails** (Vorgrim, Talvo, Perpetua, Briar,
  Augustin, Jasper, Nettle; Talvo's and Vorgrim's have tail bones that only sway on a timer, with no collisions), **fused capes
  and cloaks** (Vorgrim, Hartwin, Vex, Saskia, Brannoc, Wystan, Lune), **full kit gowns** (about 20) and **long hair**
  (Morvoren, Juno, Aveline's braid, Neve).
- About 100 heroes (most Commons and Rares) wear short clothes; their only swingable gear is a belt pouch, sheath tip or scarf
  end (score 9+). Optional, last.
- Gowns are the hard class: chains on kit gowns failed before (L018: holes, legs out). They need a gown solution (a skirt
  ring with leg colliders on a separate skirt piece, or a remodel), researched before any gown batch.

## Batches (worst first among heroes nobody else holds)
- **gear-1 (branch claude/gear-physics-20c9e8):** Kaelith wings and Talvo tail (reviewer PASS), Vorgrim tail (REVERT after two
  FAILs, see GEAR_PHYSICS 8), world inertia for every chained hero (reviewer PASS on Wick and Ysabeau). Sheets and GIFs:
  shared notes `gear-physics/batch1/`.
- **gear-2 (proposed):** a FloorBand with hysteresis in the solver, then Vorgrim's curled tail; a "fused wing" mode in
  physics_rig (box, arm weights left out, root blend) for Poppy and Aurex; Perpetua's cat tail (fused, no tail bones:
  code-built tail L133 or a remodel part); Augustin's lion tail (parts build).
- **gear-3 (proposed):** gown research + a pilot on one kit gown; idle wind (GEAR_PHYSICS 5.6).
- **Held by other sessions (ask before touching):** the hair sessions (52 heroes incl. Tilly, Briar, Vaelith, Orla, Liora,
  Selene, Lyra, Ember), the remodel programme (Lune, Astrid, Nettle, Wren, Fennick, Brega, Holt, Odo and others),
  hero-remodel-b (Lucan, Ulfgar, Morwenna), rig/wystan-soft (Wystan, Benedict, Brega), aaa/azura-gown (Azura),
  aaa/vex-azura-facets (Vex), art/maelis-stance (Maelis), hero-solids (Odo, then the P1 sweep).
- **Remodel list (fused gear that chains cannot free):** Vorgrim's cape, Hartwin's cape and tabard, Wystan's robe, Morvoren's
  hair and gown, Brannoc's mantle, Rook's feather coat, Saskia's ragged cape, Neve's fin locks and shawl, Nell's coat.

## Every hero (state on main, before gear batch 1)
| # | Hero | Rarity | Build | Score /10 | Worn items seen (roster grid) | Rigid, should swing | On chains | Chains (kind x joints) | Body-fight | Fix route | Held by |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | vorgrim | Legendary | i3d | 0 | big cape to the floor (fused), long curled tail (rig tail bones swayed on a timer by RigExtras: no collisions); gear-1 puts the tail on a Tail chain | tail, cape/cloak | - | - | 191.6 | code-built tail on sb_30 (L133) or remodel part; separate the cape first (L018/L047), then cape chains | free |
| 2 | wystan | Epic | i3d | 0.1 | feathered robe and cloak (fused) | cape/cloak, gown/robe, fur/feather mass | - | - | 17.8 | separate the cape first (L018/L047), then cape chains; gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); secondary jiggle only after remodel | rig/wystan-soft |
| 3 | vex | Legendary | i3d | 0.5 | long gown with a high collar cape (fused) | cape/cloak, gown/robe | - | - | 106.1 | separate the cape first (L018/L047), then cape chains; gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | aaa/vex-azura-facets |
| 4 | perpetua | Rare | i3d | 1.3 | long gown, long curled cat tail (fused) | tail, gown/robe | - | - | 39.5 | code-built tail on sb_30 (L133) or remodel part; gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 5 | ignis | Epic | kit | 1.4 | full robe and shoulder mantle | cape/cloak, gown/robe | - | - | 34.1 | cape chains (physics_rig cape); gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 6 | juno | Rare | kit | 1.6 | full robe, long hair under a veil | gown/robe, long hair, veil/shawl | - | - | 25.5 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); hair chains on a separate lock; sash chains only if a free edge exists (L040) | free |
| 7 | hartwin | Legendary | i3d | 1.7 | tabard and cape panels (fused) | cape/cloak, coat/tabard | - | - | 65.6 | separate the cape first (L018/L047), then cape chains; separate panels first (L047) | free |
| 8 | kaelith | Legendary | kit | 1.7 | large ragged wings (rigid; gear-1 puts them on soft-wing chains), full gown (kit) | wings, gown/robe | - | - | 20 | soft-wing chains (physics_rig wing); gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 9 | poppy | Common | i3d | 2 | petal wings (rigid), petal skirt | wings, gown/robe | - | - | 0.9 | soft-wing chains by box (physics_rig wing; L126); gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 10 | morvoren | Legendary | i3d | 2.1 | long gown, hair to the waist (fused) | gown/robe, long hair | - | - | 140.8 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); separate the lock first, then hair chains | free |
| 11 | lune | Epic | i3d | 2.5 | feathered cloak (fused) | cape/cloak, fur/feather mass | - | - | 66.9 | separate the cape first (L018/L047), then cape chains; secondary jiggle only after remodel | remodel |
| 12 | talvo | Epic | i3d | 2.5 | long dragon tail (rig tail bones swayed on a timer by RigExtras: no collisions), coat (fused); gear-1 puts the tail on a Tail chain | tail, coat/tabard | - | - | 15.1 | code-built tail on sb_30 (L133) or remodel part; separate panels first (L047) | free |
| 13 | aveline | Legendary | i3d | 3 | wings on chains; braid and gown rigid | gown/robe, long hair | wings | wingx3 | 34.3 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); separate the lock first, then hair chains | free |
| 14 | brannoc | Common | i3d | 3.6 | fur mantle (fused) | cape/cloak, fur/feather mass | - | - | 0.5 | separate the cape first (L018/L047), then cape chains; secondary jiggle only after remodel | free |
| 15 | nettle | Common | i3d | 4.7 | big fox tail (fused) | tail | - | - | 32.8 | code-built tail on sb_30 (L133) or remodel part | remodel |
| 16 | neve | Rare | i3d | 4.8 | fin locks and shawl (fused) | long hair, veil/shawl | - | - | 21.9 | separate the lock first, then hair chains; sash chains only if a free edge exists (L040) | free |
| 17 | aurex | Legendary | i3d | 5 | big feathered wings of light (rigid) | wings | - | - | 13.9 | soft-wing chains by box (physics_rig wing; L126) | free |
| 18 | velka | Rare | kit | 5 | full gown and frost veil | gown/robe, veil/shawl | - | - | 10.5 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); sash chains only if a free edge exists (L040) | free |
| 19 | sable | Epic | kit | 5.1 | full gown, veil | gown/robe, veil/shawl | - | - | 8.2 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2); sash chains only if a free edge exists (L040) | free |
| 20 | astrid | Epic | i3d | 5.1 | bat wings (rigid) | wings | - | - | 5.1 | soft-wing chains by box (physics_rig wing; L126) | remodel |
| 21 | vaelith | Legendary | kit | 5.2 | big feather wings (rigid) | wings | - | - | 1.1 | soft-wing chains (physics_rig wing) | must-fix (hair) |
| 22 | augustin | Epic | i3d | 5.2 | cape on chains; lion tail rigid | tail | cape | capex5 | 0 | code-built tail on sb_30 (L133) or remodel part | free |
| 23 | tilly | Common | kit | 5.2 | butterfly wings (rigid, kit) | wings | - | - | 0 | soft-wing chains (physics_rig wing) | must-fix (hair) |
| 24 | jasper | Rare | i3d | 5.2 | long coat on skirt chains, big tail rigid | tail | coat | skirtx9 | 0 | code-built tail on sb_30 (L133) or remodel part | free |
| 25 | briar | Rare | kit | 5.2 | long thin tail to the floor (kit) | tail | - | - | 0 | tail chain on its own island (sb_30) | must-fix (hair) |
| 26 | corvan | Rare | kit | 6.1 | long robe skirt | gown/robe | - | - | 44.3 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 27 | auren | Epic | kit | 6.2 | full robe, feather fan held | gown/robe | - | - | 38.2 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 28 | wren | Common | kit | 6.4 | full hooded robe | gown/robe | - | - | 24.9 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | remodel |
| 29 | umbra | Epic | kit | 6.4 | layered full robe | gown/robe | - | - | 22.8 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 30 | selene | Epic | kit | 6.6 | full gown | gown/robe | - | - | 14.5 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 31 | lyra | Epic | kit | 6.6 | full gown | gown/robe | - | - | 14.1 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 32 | ember | Rare | kit | 6.6 | full gown | gown/robe | - | - | 12.6 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 33 | morwenna | Legendary | kit | 6.6 | full gown | gown/robe | - | - | 12.4 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair)+hero-remodel-b |
| 34 | oriel | Epic | kit | 6.6 | full gown, halo | gown/robe | - | - | 12 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 35 | liora | Epic | kit | 6.6 | full gown (kit) | gown/robe | - | - | 10.7 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 36 | aelira | Legendary | kit | 6.6 | full gown | gown/robe | - | - | 10.3 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 37 | orla | Rare | kit | 6.6 | full gown (kit) | gown/robe | - | - | 10.2 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 38 | solenne | Legendary | kit | 6.7 | full gown | gown/robe | - | - | 7.6 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 39 | azura | Legendary | kit | 6.7 | full gown (kit) | gown/robe | - | - | 7.2 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | aaa/azura-gown |
| 40 | seraphine | Legendary | kit | 6.7 | full gown | gown/robe | - | - | 7 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | must-fix (hair) |
| 41 | saoirse | Rare | kit | 6.8 | banner pole on the back | banner | - | - | 0 | banner chain | free |
| 42 | corran | Rare | i3d | 6.8 | kilt and staff (fused) | gown/robe | - | - | 0 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | free |
| 43 | odo | Common | i3d | 6.8 | ragged robe skirt (fused) | gown/robe | - | - | 0 | gown standard: skirt-ring + leg colliders or a separate skirt part (L018; research, GEAR_PHYSICS 3.2) | remodel+hero-solids |
| 44 | rhea | Rare | kit | 7.1 | tabard | coat/tabard | - | - | 29.5 | panel chains (cape kind by box) | must-fix (hair) |
| 45 | lumen | Rare | kit | 7.2 | white tabard front and back (kit) | coat/tabard | - | - | 25.4 | panel chains (cape kind by box) | must-fix (hair) |
| 46 | pell | Common | kit | 7.2 | short tabard | coat/tabard | - | - | 25.4 | panel chains (cape kind by box) | remodel |
| 47 | lazlo | Rare | i3d | 7.6 | long coat | coat/tabard | - | - | 0.3 | separate panels first (L047) | free |
| 48 | rook | Common | i3d | 7.6 | feather coat (fused) | coat/tabard | - | - | 0.1 | separate panels first (L047) | free |
| 49 | nell | Common | i3d | 7.6 | wide hat, long coat (fused) | coat/tabard | - | - | 0 | separate panels first (L047) | free |
| 50 | holt | Rare | i3d | 8.3 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 52.1 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 51 | saskia | Epic | i3d | 8.4 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 50.4 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 52 | barley | Common | i3d | 8.4 | wool fleece mass (fused) | fur/feather mass | - | - | 0 | secondary jiggle only after remodel | remodel |
| 53 | tansy | Common | i3d | 8.6 | short cotton tail, hare ears | small gear (belt pouch, sheath, scarf end) | - | - | 33.4 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 54 | kasimir | Epic | kit | 8.7 | nothing long | small gear (belt pouch, sheath, scarf end) | - | - | 32.7 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 55 | benedict | Rare | i3d | 9.2 | nothing long (bulky armour) | small gear (belt pouch, sheath, scarf end) | - | - | 1.1 | pouch/sash chains in the hip budget (optional, Low tier off) | rig/wystan-soft |
| 56 | tindra | Epic | kit | 9.2 | nothing long (the design lists a cloak the model does not have) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 57 | clover | Common | kit | 9.2 | kite on a string (prop) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 58 | faelan | Epic | kit | 9.2 | nothing long | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 59 | maelis | Epic | i3d | 9.2 | fin crest on the back (rigid by design) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | art/maelis-stance |
| 60 | marrow | Epic | i3d | 9.2 | nothing long | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 61 | rowan | Epic | kit | 9.2 | nothing long | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 62 | tamsin | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 63 | amber | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 64 | gideon | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 65 | isla | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 66 | ivo | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 67 | kaito | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 68 | kestrel | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 69 | ondessa | Legendary | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 70 | ulfgar | Legendary | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | capex6 | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair)+hero-remodel-b |
| 71 | wendel | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 72 | zephyrine | Legendary | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 73 | caspian | Epic | i3d | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 74 | fabian | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 75 | greta | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 76 | grimsby | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 77 | hendrick | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 78 | ilsabet | Legendary | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | capex5 | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 79 | kettle | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 80 | kharra | Legendary | i3d | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 81 | linnet | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 82 | marisol | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 83 | tobias | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 84 | ysolde | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 85 | ansel | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 86 | elowen | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 87 | agathe | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 88 | aldric | Legendary | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | capex6 | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 89 | edric | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 90 | jory | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 91 | mira | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 92 | nerys | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 93 | perrin | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 94 | quill | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 95 | thessaly | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 96 | abel | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 97 | ambrose | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 98 | cinder | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 99 | crusk | Epic | i3d | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 100 | drift | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 101 | dulcie | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 102 | fennick | Rare | i3d | 9.2 | huge leaf pack (prop) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 103 | hettie | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 104 | hobb | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 105 | hollis | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 106 | mabon | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 107 | malachar | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 108 | merrit | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 109 | morag | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 110 | nyx | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 111 | oswin | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 112 | pike | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 113 | rhosyn | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 114 | silas | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 115 | wynn | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 116 | ysra | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 117 | emeric | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 118 | mungo | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 119 | sienna | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 120 | bram | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 121 | brann | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 122 | brega | Rare | i3d | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 123 | calder | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 124 | cole | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 125 | corwin | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 126 | dace | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 127 | gorrum | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 128 | hale | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 129 | hask | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 130 | loam | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 131 | obrecht | Legendary | i3d | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 132 | pernille | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | must-fix (hair) |
| 133 | ronan | Common | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 134 | sorrel | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 135 | thrain | Epic | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 136 | titan | ? | ? | 9.2 | boss (not a gear hero) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 137 | vesper | Rare | kit | 9.2 | short clothes, small belt gear | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 138 | vessa | Legendary | i3d | 9.2 | spider legs (creature rig) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | free |
| 139 | wenna | Rare | i3d | 9.2 | shell (rigid by design) | small gear (belt pouch, sheath, scarf end) | - | - | 0 | pouch/sash chains in the hip budget (optional, Low tier off) | remodel |
| 140 | nyssa | Legendary | i3d | 9.9 | large moth wings on the skeleton library soft-wing chains + flutter (RigProfiles), not GLB chains | - | wings | - | 8.8 | - | free |
| 141 | leofric | Legendary | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | free |
| 142 | aurelia | Epic | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | must-fix (hair) |
| 143 | clemence | Legendary | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | must-fix (hair) |
| 144 | hilde | Epic | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | must-fix (hair) |
| 145 | bastian | Epic | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | must-fix (hair) |
| 146 | dorian | Rare | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | free |
| 147 | dunstan | Rare | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | remodel |
| 148 | lucan | Epic | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | hero-remodel-b |
| 149 | ottavia | Epic | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | must-fix (hair) |
| 150 | ysabeau | Epic | kit | 10 | fan wings on chains | - | wings | wingx2 | 0 | - | must-fix (hair) |
| 151 | ashmira | ? | i3d | 10 | cape and tail on chains | - | tail, cape | capex5 tailx1 | 0 | - | free |
| 152 | gloam | Legendary | i3d | 10 | tabard panels on chains; Wisp wings on library chains | - | tabard panels | capex8 chainx1 | 0 | - | free |
| 153 | imogen | Epic | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | must-fix (hair) |
| 154 | kaija | Epic | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | free |
| 155 | nocturne | Legendary | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | must-fix (hair) |
| 156 | pyrrhus | Legendary | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | free |
| 157 | sprig | Common | kit | 10 | cape on chains | - | cape | capex5 | 0 | - | free |
| 158 | stormbearer | Legendary | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | free |
| 159 | tallow | Common | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | free |
| 160 | wick | Legendary | kit | 10 | cape on chains | - | cape | capex6 | 0 | - | must-fix (hair) |
