# Biome floors, batch 3 (stacked on aaa/biome-floors-2): offline previews

**These are offline previews, not game screenshots (L004).** `dotnet run -c Release -- floors DIR detail` draws the shipped floor code
(Core/FloorPaint) top-down over the 14 m patch. The owner's before/after comes from a real build of this branch.

With this batch every campaign arena has a battle floor. Agents' call under the owner's final-say rule (2026-12-05).

| Arena (chapter) | Floor | What it shows |
|---|---|---|
| The Drowned Mill (2, teal shore) | Tide | Wet, packed tidal sand with ripple marks, a few small pools that show the sand through them, weed strands, a few shells. |
| Ashgrave Pass (3, red badlands) | Clay | Dry red clay cracked into polygons, curled sun-bleached edges, pale dust drifts, grit, a bleached bone or two. |
| Saltmarsh Reaches (4, green marsh) | Boardwalk | A plank boardwalk across the lane over black mud and standing water: ragged board ends, rotted boards near its ends, mud up its edges, reed litter. |
| Hollow Deep (8, amethyst badlands) | Shale | Violet shale slabs with faint layers, crystal grit glinting in the seams, chips and crystal flecks. |
| The Sunken Cathedral (9, glow marsh) | Nave | The nave's big flags in two tones under a skin of water, fine cracks, glowing moss in some joints, fallen masonry chips. |

Each gets arena life (Core/ArenaLife) from the existing props kit: no new meshes, textures or APK size. The 360-triangle reed
mesh is used only as a prop (as a plant it used up the triangle budget, leaving 51 clumps).

- `offline-floors.jpg`: the five floors with ground detail on.
