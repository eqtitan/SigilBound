# The home town

The landscape Home page is a small town seen from above; every building is a menu. Owner's direction, 2026-12-27: a town that
mirrors the menus, "dark theme base and a krampus version for December". Portrait still shows the old Home cards.
Same day, about the first version: "More like a AAA studio make people in aw of how crazy good it looks and guides them through
objects that were once big bulky buttons/chips."

| Building | Opens | Building | Opens |
|---|---|---|---|
| Gatehouse | Battle | Hero statue | Achievements |
| Portal | Summon | Bell frame | Login Calendar |
| Hall | Heroes | Titan climbing out of the lava | The Titan |
| Mage tower | Trials | Notice board | Quests |
| Red house | News (Friends) | Signpost | How to play |
| Stalls | Lantern Market | | |

## How it is made
The camera never moves, so the town is a picture, traced offline like a film frame. The game draws it behind the live heroes
and draws everything that moves on top: fire, lamps, portal, lava, mist, snow and the arrows to the next step.

- `Core/Town.cs` holds the places, the camera, the trail and the season. The renderer reads the places and camera from it.
- `unity/Tools~/scenery/`: `town_layout.py` (where things stand), `town_areas.py` (the ground of each place), `town_pieces.py` (buildings), `town_dress.py` (Titan, ivy,
  grass, leaves), `town_krampus.py` (December), `town_render.py`, `town_grade.py` (mist, glow, colour), `town_fx.py` (effects).
- `Client/TownView.cs` draws the picture and lights the team; `Client/TownFx.cs` everything that moves, in two draw calls;
  `Client/App.Town.cs` the lettering and taps.

To make it again (pip: bpy numpy scipy pillow; about 15 minutes a season on 4 cores, no cost):
```
python town_render.py /tmp/t.exr 2700 1800 36            # add krampus for December
python town_grade.py /tmp/t.exr /tmp/t.jpg
cp /tmp/t.jpg ../../Assets/Resources/Town/town.bytes; cp /tmp/t_fx.txt ../../Assets/Resources/Town/spots.txt
python town_fx.py ../../Assets/Resources/Town/fx.bytes   # only when the effects change
```
December's files end in `_krampus`. The picture is larger than any screen
shows: `Town.Wide` opens the lens just enough for the town (owner, 2026-12-27: no unused space around it, nothing cut off).
Later that day, on a phone: "spread this tiny little town out some very cramped". So: the places use the whole width of a
phone, there is open street between them, and few things stand in the streets (lamps, one tree, no baskets by the square).

## Rules
- Areas read at a glance (owner, 2026-12-28: "more dimension and contrasting lines between the different areas"): every place
  has a terrace in `town_areas.py` with a pale kerb, a step to the street and paving that sets it apart. Streets stay darker
  than the terraces, snow stays off both, and `town_grade.py` darkens what lies behind an edge. A place that moves in
  `Core/Town.cs` takes its terrace along.
- Dark means dark (owner, 2026-12-27: "Does this look washed out to you?"): measured on a 2340x1080 shot, a tenth or more of
  the pixels stay under 0.10 brightness and the roofs' darkest 1% near 0.05. Mist and wide glow lift the blacks first.
- The town sets every global light the hero shaders read and puts it back; what it misses, the last arena leaves on the team.
- Moving a building or the camera in `Core/Town.cs` means rendering both seasons again, or taps and fires miss their places.
- No boxes: names are lettering, and light shows what to do next. Ice-blue arrows in the
  stones run from the team to `HomeNext.Best`, and its name says "Next" (owner, 2026-12-31, about the gold glow before them:
  "I thought it was a misplaced light feature").
- Gold means a reward, ice blue means where to go. An open chest (`Town.Chest`, `chest_icon.py`) stands wherever something can
  be collected, from the one list in `Core/Waiting.cs`. A new kind of reward goes into that list.
- What gets finished away from Home says so (owner, 2026-12-31: "completed quest how can the user see that?"):
  `App.Waiting.cs` shows a chest and the quest's name, after a fight beside the Stats button, on pages in the bottom bar.
- Lettering keeps a readable size on every screen and moves apart when it would touch. The tours print `SBTOWN`; a sign
  missing, off the edge or on another says BROKEN and fails the display matrix.
- Taps: the next step's gold line, then the lettering, then the buildings, then the goal line at the bottom.
- The bottom bar is hidden on Home, except while the tutorial runs, because the tutorial points at it.
- Krampus shows from 1 to 31 December by the phone's date. The admin menu can show either version until the game closes.
- Snowfall needs Medium or higher and stops with Reduce motion.
- Pictures ship as `.bytes`, so Unity's import settings can't shrink them (L295).
