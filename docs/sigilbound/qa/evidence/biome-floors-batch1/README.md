# Biome floors, batch 1 (stacked on PR #111): offline previews

**These are offline previews, not game screenshots (L004).** They are rendered by `dotnet run -c Release -- floors DIR`
from the shipped floor code (Core/FloorPaint), top-down over the 14 m sharp patch, with the ground roughly lit. The
owner's before/after sheet needs a real build of this branch.

- `offline-floors.jpg`: the six floors. Black Fens: lit mud and moss, dark puddles with a wet rim, roots. Sigil Forge /
  Last Pyre: the flagstones, now thinning to single stones before the patch edge. Ember Groves: light grey ash with
  ember cracks and charcoal. Saltreach Harbor: cobbles, a granite kerb, a plank deck on the water side. Storm Coast: wet
  pebbles with rock shelves. Stormcrown Heights: crag slabs with lichen and snow in the cracks.
- `offline-harbor-props.jpg`: the new pier post (iron bands, rope turns, weed and barnacles at the foot, 537 tris) and
  crate (boards, frame, brace, iron corners, rope handles, 856 tris), from the Blender lineup (review.py).

Also in this batch: every arena's lit lane floor is at least L* 27 at dusk and night (FloorPaint.MinLitDark through
SceneGen LaneLift, capped x2.4). Paint cost: the slowest floor (Forge) paints its 512 px patch in about 0.2 s on the
desktop test runner; a build's SBPERF lines will give the phone number.
