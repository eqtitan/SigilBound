# Bug: draw calls more than double for one shot in battle 11-1 (intermittent, cause not known)

- Where: `display-matrix`, shape phone-16x9-land, shot `matrix-battle-11-1-late`, Medium tier.
- Seen: run 48789716151 (608c8844, PR #107), first try failed the budget gate, the rerun of the same commit passed.

| 11-1 shot | try | objects | triangles | particles / systems | draws (limit 260) | batches | SetPass (limit 200) |
|---|---|---|---|---|---|---|---|
| start | 1 | 65 | 78,960 | 127 / 2 | 143 | 127 | 104 |
| mid | 1 | 95 | 79,776 | 165 / 4 | 150 | 134 | 112 |
| **late** | **1** | 108 | 78,972 | 186 / 5 | **471** | 438 | **331** |
| start | 2 | 70 | 79,736 | 132 / 2 | 149 | 133 | 110 |
| mid | 2 | 75 | 78,966 | 135 / 3 | 195 | 179 | 139 |
| late | 2 | 100 | 78,968 | 132 / 3 | 213 | 197 | 146 |

- Both pictures show the same moment of the same fight. In try 1 a hit has just landed on all three enemies: three full-strength
  damage numbers (one a crit), RESIST labels and a hit effect. In try 2 the same three numbers have almost faded out.
- Not from PR #107: its hero shader has the same three passes and the same keywords as main, and adds no light, render feature or
  material slot. Its extra objects (card, halo, light pool) and its background blur are on the hero page only.
- Not explained: 8 more objects, 54 more particles and 2 more particle systems do not add up to 258 more draws.

Leads to test, none proven:
1. The counter covered two rendered frames. 471 and 331 are close to twice a normal late shot (about 235 and 165). `LogBudget` reads
   `ProfilerRecorder.LastValue` right after the screenshot stalls the player.
2. The frame a big hit lands really is this expensive (IMGUI text with outlines, hit effects). Then players get it too.

Next step: log draws for each of the 30 frames around a three-target hit, with and without the HUD. One high frame beside normal ones
means lead 1; a hump that follows the numbers means lead 2. Until then a rerun that passes is not proof that the spike is harmless.
