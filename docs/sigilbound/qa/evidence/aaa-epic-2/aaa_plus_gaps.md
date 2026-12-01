# AAA+ gaps, Epic tier (MODEL_STANDARD section 9, PR #34)

Measured 2026-12-01 on the committed GLBs (node, glb reader) and `physics_classify.py` hints. Every Epic is at the LOD0 cap (25,000 tris, the compressor's budget) except the image-to-3D heroes; every hero has LOD1. **No hero has LOD2 (step 134) or a face rig**: both need the shared tooling the Legendary session is proposing. "Weights <1%" counts influences under 1% (section 9 skin rule): every hero has them, so they are best pruned once at build time in prepare-models (shared tooling) rather than per hero. Max influences is 4 everywhere (passes).

| Hero | LOD0 tris | Normal map | Mask map | Springs now | Weights <1% | Loose parts to look at (secondary motion) |
|---|---|---|---|---|---|---|
| oswin | 25000 | yes | yes | none | 1545 | classifier: ear(84) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| augustin | 24569 | NO | NO | 5 chains | 5998 | none found |
| brann | 24784 | yes | NO | none | 2214 | none found |
| calder | 25000 | yes | yes | none | 2495 | none found |
| cinder | 25000 | yes | NO | none | 2365 | scarf end (86 verts) could swing |
| elowen | 25000 | yes | yes | none | 2207 | classifier: flap(74) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| faelan | 25000 | yes | NO | none | 2282 | classifier: flap(54) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| gideon | 24999 | yes | NO | none | 2012 | none found |
| hendrick | 24999 | yes | yes | none | 2063 | none found |
| kasimir | 25000 | yes | NO | none | 2784 | tabard/skirt panel (850 verts) - check it hangs free (L018) |
| lucan | 25000 | yes | yes | 6 chains | 2269 | none found |
| lune | 16908 | NO | NO | none | 4539 | cloak tears into shards; re-rig first (L071) |
| marrow | 13622 | NO | yes | none | 2034 | torn shards; re-rig first (L071) |
| thessaly | 24999 | yes | NO | none | 1939 | classifier: flap(89) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| tindra | 24999 | yes | NO | none | 2413 | none found |
| ysabeau | 25000 | yes | NO | none | 2227 | **2 m fan wings rigid** (classifier misses them: 109 verts); sink in Death01 |
| ysra | 25000 | yes | NO | none | 2197 | hair (258 verts) |
| astrid | 14038 | NO | NO | none | 2927 | **wings rigid**; spear in pieces (rule 3) |
| bastian | 24999 | yes | NO | 6 chains | 2897 | none found |
| caspian | 14510 | NO | NO | none | 1737 | tail hint; weapon and back pieces torn (rule 3) |
| fabian | 24999 | yes | NO | none | 2530 | classifier: ear(219), flap(222) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| hilde | 24999 | yes | yes | 5 chains | 2165 | none found |
| kaija | 25000 | yes | yes | 5 chains | 2570 | none found |
| kaito | 24999 | yes | NO | listed, 0 chains | 2058 | hair (272 verts; batch 2 of the physics standard found kaito's "hair" was a headband tail) |
| liora | 25000 | yes | yes | none | 2034 | gown back (kit gown, L018) |
| maelis | 7471 (low) | NO | yes | none | 0 | skirt/fin hints on a fused body (L040) |
| malachar | 24999 | yes | NO | none | 1451 | none found |
| oriel | 25000 | yes | yes | none | 1985 | gown back (kit gowns rejected for chains, L018) |
| ottavia | 24999 | yes | NO | 5 chains | 1430 | none found |
| rowan | 25000 | yes | NO | none | 2693 | classifier: ear(104) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| sable | 24999 | yes | yes | listed, 0 chains | 2104 | gown back (rejected for chains, L040: sable's hair was a hood) |
| talvo | 11006 (low) | NO | NO | none | 1851 | tail (i3d, RigExtras sway only) |
| thrain | 25000 | yes | NO | none | 2085 | none found |
| wendel | 24999 | yes | yes | none | 2520 | classifier: flap(75), flap(120) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| ambrose | 24999 | yes | NO | none | 763 | classifier: flap(120) (small: flaps/ears are kit straps and hat brims; looked rigid-correct in the sweep) |
| aurelia | 24999 | yes | yes | 5 chains | 2208 | none found |
| auren | 24999 | yes | yes | none | 2828 | gown back (kit gown) |
| crusk | 15070 | NO | NO | none | 4581 | tail hint on a fused body (L040) |
| ignis | 25000 | yes | yes | listed, 0 chains | 3142 | gown back (kit gown) |
| imogen | 25000 | yes | yes | 5 chains | 2242 | none found |
| lyra | 25000 | yes | yes | none | 2025 | gown back (kit gown) |
| selene | 25000 | yes | yes | none | 2064 | gown back (kit gown) |
| umbra | 25000 | yes | NO | none | 2650 | gown back (kit gown) |
| wystan | 17962 | NO | NO | none | 3722 | tail/wing hints on a fused owl body (L040: hints only) |

**Missing on every Epic:** LOD2, face rig (blink, jaw, smile/frown), sub-1% weight pruning. **Missing on the image-to-3D Epics** (augustin, lune, marrow, astrid, caspian, maelis, talvo, crusk, wystan): normal map; most also lack a mask map (they use the default mask, L023). **Mask map missing** also on 16 kit Epics (listed above), which shade from the neutral default.

Not measured here (need new tooling): topology quad flow and joint loops, UV stretch and texel density, silhouette at 64 px.
