# Weapons inventory (groundwork for gear-system's weapons group)

Generated 2026-12-14 by hero-props (read-only scan; no model changes). For every hero: the held or worn weapon from its design
(`docs/sigilbound/concepts/concepts.json` + `new_heroes.json`: `weapon`, `kit`, `outfit.acc`), sorted into the gear types below by
keyword; its **source** (kit heroes: the `kit_props.classify` result from `unity/Tools~/blenderforge/kit_items_expected.json`, or
`kit_acc` for worn/back items; others: part of the image-to-3D mesh, GEAR_AUDIT.md Build column, L359); and its **current rig**,
measured on the shipped GLB (`unity/Tools~/models/heroes_hd`): mesh pieces weighted mostly to `hand_r`/`hand_l` and at least
25 cm long, rigid = every vertex >= 95% on one bone; spring = an `sb_` chain rooted on a hand or forearm; GEAR_AUDIT's
"On chains" when it names the item. "Worn" rows come from the kit/accessory lists (sheaths, quivers, back banners).

Caveats: keyword sorting, so check a row against the portrait before acting on it; i3d heroes whose weapon is fused into the body
("no separate hand piece") need a part split before any rig work (L018/L047); kit weapons are always rigid on `hand_r` by build.

## Summary

| Type | Heroes | Kit | Image-to-3D | Rigid in hand | On a spring chain |
|---|---|---|---|---|---|
| whip | 2 | 2 | 0 | 1 | 0 |
| flail / chain | 9 | 8 | 1 | 6 | 0 |
| bow | 5 | 5 | 0 | 5 | 0 |
| staff / spear | 44 | 31 | 13 | 36 | 0 |
| thrown / boomerang | 7 | 5 | 2 | 6 | 0 |
| banner / pennant | 2 | 2 | 0 | 1 | 0 |
| sheathed / back-worn | 18 | 17 | 1 | 17 | 0 |

## whip (2 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| briar | Rare | kit | thorn-vine whip | held | kit_props `whip` {"thorn":true} | right hand rigid, 0.81 m |
| ysolde | Rare | kit | burning chain-whip | held | kit_props `whip` {"burn":true,"chain":true} | no separate hand piece (fused into the body mesh, or none) |

## Flail rule (owner, 2026-12-14)

From the owner's reference sheet (laptop review `flail_how_to_hold_owner_ref.jpg`, after Ilsabet held hers wrong). Every
flail, ball-and-chain, censer, chain-whip or anchor-on-a-chain obeys all of these, in every clip:

1. **Grip near the pommel**, hand wrapped round the haft's end, not its middle.
2. **Haft held out from the body**, never across or into the torso.
3. **The chain hangs from a swivel at the haft's tip** (no haft: from the fist).
4. **The chain is no longer than the haft**, so the head cannot hit the wielder's hand.
5. **Slack when idle**: the chain hangs down under gravity; it is taut only while swinging or striking. A chain held stiff
   and level in an idle pose is wrong. A rigid chain on the hand bone cannot obey this: it needs a spring chain or a pose
   per clip.
6. **Swings away from the torso** on an elliptical path; never toward the wielder, no "helicopter" spin over the head.

Audit 2026-12-14 (offline `gear_sim.mjs` renders of the shipped GLBs, idle plus the strike, against the portraits; Ilsabet
is with regen-a):

| Hero | Verdict | Why |
|---|---|---|
| bastian | FAIL | shackle chain rigid on the hand: in idle it sticks straight out sideways with the ball floating in mid-air (rule 5); portrait: the ball hangs from the fist |
| ansel | FAIL | censer chain rigid, held out level behind him in idle (rule 5); portrait: the censer hangs on its chain |
| dorian | FAIL | anchor chain rigid, held out level in idle (rule 5); portrait: chain coiled in the hand, anchor hanging low |
| ysolde | FAIL | chain-whip held as a stiff straight rod in idle (rule 5) |
| ambrose | FAIL | key ring on a haft: the chain curls back from the tip and the keys float at hand height (rules 3, 5); portrait: a ring of keys hanging from the hand, no haft |
| vex | n/a | an orb held in the hand (no chain shows), not a flail |
| malachar | n/a | the chains are on his tower shield, not a flail |
| pike | n/a | a harpoon (spear rule); note: the portrait shows a chain and a hook, not a long harpoon |

## flail / chain (9 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| ilsabet | Legendary | kit | meteor hammer (chain weapon) | held | kit_props `flail` {"haft":false,"kind":"ball","molten":true,"spikes":false} | right hand rigid, 0.25 m |
| vex | Legendary | i3d | chained orb (dark glass orb on a silver chain) | worn | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| ambrose | Epic | kit | key ring (flail) | held | kit_props `flail` {"haft":true,"kind":"keys"} | right hand rigid, 0.55 m |
| bastian | Epic | kit | shackle ball and chain | held | kit_props `flail` {"haft":false,"kind":"shackle"} | right hand rigid, 0.3 m |
| malachar | Epic | kit | broken-door tower shield with chains | held | kit_props `fist` {"ember":true} | right hand rigid, 0.31 m |
| ansel | Rare | kit | chained censer | held | kit_props `flail` {"haft":false,"kind":"censer"} | no separate hand piece (fused into the body mesh, or none) |
| dorian | Rare | kit | rope-wrapped anchor flail | held | kit_props `flail` {"haft":false,"kind":"anchor"} | right hand rigid, 0.44 m |
| pike | Rare | kit | chain harpoon | held | kit_props `spear` {"head":"harpoon","rope":true} | right hand rigid, 2.02 m |
| ysolde | Rare | kit | burning chain-whip | held | kit_props `whip` {"burn":true,"chain":true} | no separate hand piece (fused into the body mesh, or none) |

## bow (5 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| elowen | Epic | kit | crystal great bow | held | kit_props `bow` {"crystal":true,"half":0.8,"mat":"glow"} | left hand rigid, 1.62 m |
| rhosyn | Rare | kit | sling | held | kit_props `sling` {} | right hand rigid, 0.35 m |
| sienna | Rare | kit | firethorn crossbow | held | kit_props `crossbow` {"ember":true,"thorn":true} | left hand rigid, 0.69 m |
| tamsin | Rare | kit | reed-weave longbow | held | kit_props `bow` {"half":0.8,"reed":true} | left hand rigid, 1.62 m |
| wynn | Rare | kit | short recurve bow with perched falcon | held | kit_props `bow` {"half":0.45,"recurve":0.06} | left hand rigid, 0.92 m |

## staff / spear (44 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| azura | Legendary | kit | star-tipped spear | held | kit_props `spear` {"head":"star","smat":"glow"} | right hand rigid, 2.02 m |
| leofric | Legendary | kit | boarding spear | held | kit_props `spear` {"head":"leaf","len":1.5} | right hand rigid, 1.52 m |
| morvoren | Legendary | i3d | standing-stone staff | held | image-to-3D mesh | right hand rigid, 0.82 m |
| ondessa | Legendary | kit | bog-oak staff | held | kit_props `staff` {"head":"lily"} | right hand rigid, 1.87 m |
| wick | Legendary | kit | lamplighter's pole | held | kit_props `staff` {"head":"pole_lamp","smat":"darkwood"} | right hand rigid, 1.87 m |
| astrid | Epic | i3d | slim sky-spear | held | image-to-3D mesh | right hand rigid, 1.91 m |
| calder | Epic | kit | lighthouse-lens staff | held | kit_props `staff` {"head":"lens"} | right hand rigid, 1.87 m |
| crusk | Epic | i3d | custom:short bronze trident | worn | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| faelan | Epic | kit | gale glaive | held | kit_props `glaive` {"curl":0.0,"kind":"glaive"} | right hand rigid, 1.92 m |
| gideon | Epic | kit | brazier pavise and flaming halberd | held | kit_props `glaive` {"kind":"halberd"} | right hand rigid, 1.92 m |
| ignis | Epic | kit | fire-tome staff | held | kit_props `staff` {"head":"tome"} | right hand rigid, 1.87 m |
| kasimir | Epic | kit | branding iron (polearm) | held | kit_props `fork` {"kind":"brand"} | right hand rigid, 1.87 m |
| liora | Epic | kit | harp-trident | held | kit_props `trident` {"strings":true} | right hand rigid, 1.92 m |
| lune | Epic | i3d | perch staff | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| maelis | Epic | i3d | coral trident | held | image-to-3D mesh | left hand rigid, 1.86 m |
| oriel | Epic | kit | gold-bound staff | held | kit_props `staff` {"head":"disc","smat":"darkwood"} | right hand rigid, 1.87 m |
| oswin | Epic | kit | sun-disc spear | held | kit_props `spear` {"head":"leaf","ring":true} | right hand rigid, 2.02 m |
| ottavia | Epic | kit | halberd | held | kit_props `glaive` {"bmat":"gold","kind":"halberd","sunrise":true} | right hand rigid, 1.92 m |
| saskia | Epic | i3d | bronze billhook | held | image-to-3D mesh | right hand rigid, 0.66 m |
| wystan | Epic | i3d | driftwood wind chime staff | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| agathe | Rare | kit | walking staff | held | kit_props `staff` {"gold":true,"head":"plain","len":1.4} | right hand rigid, 1.42 m |
| corran | Rare | i3d | quarterstaff | held | image-to-3D mesh | right hand rigid, 0.25 m; left hand BLENDED (1 piece(s) not rigid), 0.41 m |
| corvan | Rare | kit | driftwood staff with spinning water globe | held | kit_props `staff` {"gnarl":0.012,"head":"fork"} | right hand rigid, 1.87 m |
| ember | Rare | kit | iron candlestick staff | held | kit_props `staff` {"head":"candle"} | right hand rigid, 1.87 m |
| fennick | Rare | i3d | rocket-tipped fuse staff | held | image-to-3D mesh | right hand rigid, 1.42 m |
| grimsby | Rare | kit | bone-chime staff | held | kit_props `staff` {"chimes":true,"gnarl":0.04,"head":"crook"} | right hand rigid, 1.87 m |
| kestrel | Rare | kit | conical cavalry lance | held | kit_props `spear` {"head":"lance","lance":true} | right hand rigid, 2.26 m |
| marisol | Rare | kit | wave-curl glaive | held | kit_props `glaive` {"curl":0.06,"kind":"glaive"} | right hand rigid, 1.92 m |
| orla | Rare | kit | brew-pole with hanging copper kettle | held | kit_props `staff` {"head":"pole_kettle"} | right hand rigid, 1.87 m |
| pike | Rare | kit | chain harpoon | held | kit_props `spear` {"head":"harpoon","rope":true} | right hand rigid, 2.02 m |
| quill | Rare | kit | giant quill-pen staff | held | kit_props `staff` {"head":"quill"} | right hand rigid, 1.86 m |
| saoirse | Rare | kit | custom:tattered wraith banner on a tall back pole | worn | kit_acc route | no separate hand piece (fused into the body mesh, or none) |
| velka | Rare | kit | ice-crystal staff | held | kit_props `staff` {"head":"crystal","smat":"metal"} | right hand rigid, 1.87 m |
| brannoc | Common | i3d | crossbar boar spear | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| dace | Common | kit | oven-door shield (left) and brush pole used as a cudgel (right) | held | kit_props `club` {"kind":"brush"} | right hand rigid, 1.32 m |
| hettie | Common | kit | pitchfork | held | kit_props `fork` {"kind":"pitchfork"} | right hand rigid, 1.87 m |
| isla | Common | kit | marsh-light bell on a reed pole | held | kit_props `staff` {"head":"pole_bell"} | right hand rigid, 1.85 m |
| jory | Common | kit | harpoon | held | kit_props `spear` {"head":"harpoon","len":2.2,"rope":true} | right hand rigid, 2.22 m |
| kettle | Common | kit | grave-hook: long pole with barbed iron hook | worn | kit_acc route | right hand rigid, 1.92 m |
| loam | Common | kit | plough-share shield and pitchfork | held | kit_props `fork` {"kind":"pitchfork"} | right hand rigid, 1.87 m |
| nell | Common | i3d | long reed scythe | held | image-to-3D mesh | right hand BLENDED (1 piece(s) not rigid), 0.49 m |
| poppy | Common | i3d | sunflower staff | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| rook | Common | i3d | trap-pole | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| wren | Common | kit | shepherd's crook and prayer lantern | held | kit_props `staff` {"head":"crook","hook":1.5,"len":1.5,"r":0.028,"walnut":true} + off-hand `focus` | right hand rigid, 1.56 m; left hand rigid, 0.29 m |

## thrown / boomerang (7 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| tindra | Epic | kit | custom:dart pouch | worn | kit_acc route | right hand rigid, 0.94 m |
| emeric | Rare | kit | javelins | held | kit_props `javelin` {} | right hand rigid, 1.52 m |
| jasper | Rare | i3d | throwing cards | held | image-to-3D mesh | no separate hand piece (fused into the body mesh, or none) |
| nerys | Rare | kit | ice-ring chakram with water-mirror film | held | kit_props `chakram` {"film":true,"ice":true} | right hand rigid, 0.67 m |
| tamsin | Rare | kit | reed quiver with fletched darts | worn | kit_acc route | left hand rigid, 1.62 m |
| greta | Common | kit | weighted throwing net | held | kit_props `net` {} | right hand rigid, 0.51 m |
| tansy | Common | i3d | boomerang | held | image-to-3D mesh | right hand rigid, 1.01 m |

## banner / pennant (2 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| stormbearer | Legendary | kit | pinwheel shield and lightning-rod standard | held | kit_props `staff` {"head":"standard"} | right hand rigid, 1.87 m |
| saoirse | Rare | kit | tattered pale wraith banner rising from her back | worn | kit_acc route | no separate hand piece (fused into the body mesh, or none) |
| saoirse | Rare | kit | custom:tattered wraith banner on a tall back pole | worn | kit_acc route | no separate hand piece (fused into the body mesh, or none) |

## sheathed / back-worn (18 heroes)

| Hero | Rarity | Build | Item (design text) | Held/worn | Source | Current rig |
|---|---|---|---|---|---|---|
| elowen | Epic | kit | white quiver of light bolts | worn | kit_acc route | left hand rigid, 1.62 m |
| elowen | Epic | kit | custom:white quiver of light bolts | worn | kit_acc route | left hand rigid, 1.62 m |
| faelan | Epic | kit | custom:great war horn slung on the back | worn | kit_acc route | right hand rigid, 1.92 m |
| imogen | Epic | kit | custom:war drum slung at the hip, skin glowing | worn | kit_acc route | right hand rigid, 0.44 m |
| wendel | Epic | kit | custom:skep hive on his back, circled by glowing green bees | worn | kit_acc route | right hand rigid, 0.39 m |
| wendel | Epic | kit | custom:woven straw skep hive on his back | worn | kit_acc route | right hand rigid, 0.39 m |
| ysabeau | Epic | kit | custom:folding glider frame on her back that opens into a wing twice her width | worn | kit_acc route | right hand rigid, 0.72 m |
| agathe | Rare | kit | custom:golden reliquary shrine on her back with little doors that shine | worn | kit_acc route | right hand rigid, 1.42 m |
| dorian | Rare | kit | brass spyglass slung on the back | worn | kit_acc route | right hand rigid, 0.44 m |
| ember | Rare | kit | tall lit candle on his back, wax dripping onto shoulders | worn | kit_acc route | right hand rigid, 1.87 m |
| emeric | Rare | kit | custom:fan of five gilded javelins on his back | worn | kit_acc route | right hand rigid, 1.52 m |
| emeric | Rare | kit | custom:back quiver fanning five gilded javelins | worn | kit_acc route | right hand rigid, 1.52 m |
| mabon | Rare | kit | custom:large hourglass strapped to his back, full of lilac sand | worn | kit_acc route | no separate hand piece (fused into the body mesh, or none) |
| sienna | Rare | kit | bolt quiver at the hip | worn | kit_acc route | left hand rigid, 0.69 m |
| tamsin | Rare | kit | reed quiver with fletched darts | worn | kit_acc route | left hand rigid, 1.62 m |
| wenna | Rare | i3d | custom:huge sea-turtle carapace on her back, curving over the shoulders | worn | image-to-3D mesh | right hand rigid, 1.19 m |
| abel | Common | kit | custom:carved millstone slung on his back by a leather strap | worn | kit_acc route | right hand rigid, 1.22 m |
| bram | Common | kit | ship's anchor (1.3 m) slung on the right shoulder by its ring | worn | kit_acc route | right hand rigid, 0.92 m |
| dace | Common | kit | custom:round chimney brush on a jointed pole, worn on his back | worn | kit_acc route | right hand rigid, 1.32 m |
| merrit | Common | kit | his master's oversized kite shield strapped on his back | worn | kit_acc route | right hand rigid, 0.65 m |
| morag | Common | kit | custom:big wicker basket on her back spilling glowing kelp | worn | kit_acc route | right hand rigid, 1.87 m |

## Other weapons (86 heroes: blades, blunt, focus items, shields, none)

Not in the gear types above; rigid hand props where separate. aelira (great conch horn), aldric (silver longsword), amber (molten glass dome shield and blowpipe), ashmira, augustin (bare fists (Brawler)), aurelia (sunburst kite shield and arming sword), auren (great feather fan), aurex (greatsword of light), aveline (weaving shuttle (focus)), barley (sheep shears), benedict (bronze mace), brann (ember-fist gauntlets), brega (mill-wheel shield and lock-crank club), caspian (barnacle royal sceptre-mace), cinder (cracked slab greatsword), clemence (short gold sword), clover (kite on a string), cole (twin woodsman's hatchets), corwin (blackthorn rapier), drift (skate-blade sword), dulcie (bread peel (two-handed wooden paddle)), dunstan (oak-tree heater shield and militia horn), edric (flour-sack mallet), fabian (floating orrery (focus)), gloam, gorrum (slag-crusted giant maul), hale (runed sun-forged mace), hartwin (marble sun hammer), hask (notched tower shield and arming sword), hendrick (boarding axe), hilde (short broad sword), hobb (square milestone shield and short club), hollis (broad gravedigger's spade), holt (iron ladle mace), ivo (bronze bell maul), juno (twin fire ribbons), kaelith (eclipse sceptre), kaija (ice saw), kaito (storm-blue katana), kharra (colossal stone fist), lazlo (swordfish-bill rapier), linnet (panpipes), lucan (rose-window shield and flanged mace), lumen (longsword held high), lyra (constellation harp), marrow (broken stone pillar club), mira (scallop-shell buckler and short boat-hoo), morwenna (abyss orb), mungo (brine barrel), nettle (twin hooked knives), neve (conch horn), nocturne (crescent-moon greatsword), nyssa (twin curved daggers), nyx (twin crescent daggers), obrecht (fire-iron poker), odo (mud-caked knobbly club), pell (long taper-candle wand), pernille (marionette), perpetua (umbrella (shield and blade)), perrin (oar-blade shield and harbour cudgel), pyrrhus (volcanic round shield and war hammer), rhea (mirror tower shield and short sword), ronan (giant oak tankard), rowan (woven living-branch shield), sable (glass hand-mirror), selene (crescent-moon hoop with orbiting moon), seraphine (large hand-bell), silas (eclipse half-moon shield and gate-key ma), solenne (sun-headed hammer), sorrel (crystal pickaxe), sprig (sprouting twig wand with bird nest), tallow (lit watch torch and forearm buckler), talvo (flaming cutlass), thessaly (ship-prow shield and cutlass), thrain (glowing smith's hammer), tilly (moth-shaped candle), titan, tobias (lute), ulfgar (lightning-boss round shield and war axe), umbra (three orbiting void orbs), vaelith (burning flamberge), vesper (poison sickle), vessa, vorgrim (lava-veined greatsword), ysra (bladed petal war-fan), zephyrine (twin wind sabres)

## Portrait mismatches (notes, not blockers)

Items that differ from the hero's portrait card but are not faults; fix when the hero is next remodelled or its kit
rules are touched. Found in the owner review of PR #234 (2026-12-14, real builds 49213728663 and 49321390492).

| Hero | Item | Model | Portrait |
|---|---|---|---|
| merrit | held sword | full-length blade (stock kit `sword`) | a short sword |
| saoirse | back banner | a tall banner on her back (kit_acc, from her design text) | no banner shows |
| pike | held weapon | a long harpoon (kit `spear`, harpoon head) | a chain and a hook |
