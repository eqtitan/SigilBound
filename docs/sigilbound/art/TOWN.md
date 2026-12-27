# The home town

The landscape Home page is a small town seen from above; every building is a menu. Owner's direction, 2026-12-27: a town that
mirrors the menus, "dark theme base and a krampus version for December". Portrait still shows the old Home cards.

| Building | Opens | Building | Opens |
|---|---|---|---|
| Gatehouse | Battle | Hero statue | Achievements |
| Portal | Summon | Bell frame | Login Calendar |
| Hall | Heroes | Lava pit with a hand | The Titan |
| Mage tower | Trials | Notice board | Quests |
| Red house | News (Friends) | Signpost | How to play |
| Stalls | Lantern Market | | |

## How it is made
- `Core/Town.cs` holds the places, the camera angle and the season. The bake reads the same table.
- `unity/Tools~/scenery/town_pieces.py` (buildings), `town_krampus.py` (December dress), `make_town.py` (layout, light, bake).
  Run `python3 make_town.py` and `python3 make_town.py ../../Assets/Resources/Town krampus`; about 30 s each (pip: bpy, numpy, pillow).
- Moonlight, shade and lamplight are traced once and baked into a ramp texture, so Low looks almost the same as High. The game
  draws four meshes: houses, clutter (not on Low), lights, ground.
- Faces the fixed camera can't see are left out. If the camera changes, update `eyes()` in make_town.py and bake again.
- `Client/TownView.cs` draws it and puts the battle arena's light back afterwards. `Client/App.Town.cs` places signs and taps.

## Rules
- Move a building only in `Core/Town.cs`, then bake both versions.
- Signs keep a readable size on every screen and move apart when they would touch. The tours print `SBTOWN`; a sign missing,
  off the edge or on another says BROKEN and fails the display matrix.
- Signs take taps first, then buildings, then the goal line.
- Krampus shows from 1 to 31 December by the phone's date. The admin menu can show either version until the game closes.
- Snowfall needs Medium or higher and stops with Reduce motion.
