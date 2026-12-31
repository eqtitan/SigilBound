---
name: polish-look
description: How to polish anything the player sees in Sigilbound - a page, a menu, a fight, an effect, a hero's restyle. The owner's bar, the one-minute look in the real game, before and after at the owner's phone shape, and how to hand it over without slowing other threads. Load at the start of any "make it look better", layout or polish task.
---

# Polish a look

## The bar (the owner's words, 2026-12-26 and 27)
- Menus and scenes: "More like a AAA studio make people in aw of how crazy good it looks and guides them through objects
  that were once big bulky buttons/chips." So the scene, light and motion lead the eye; a box or chip is the fallback.
- Hero models: the painted card is the target. Put the model next to the card, not next to its old version.
- "Never guess if you can measure." Say what you could not measure.

## The loop
1. **Look at today's game first**, at the owner's phone (2340x1080, camera hole on the left):
   `node tools/look/look.mjs home prep:03-2 "victory@0.5,1.5,4" --out /tmp/before` (`--help` lists every stop).
   Look with `--clock night` too: the game follows the player's real sun, and the default pictures are all at noon (L387).
2. Name the one thing that falls furthest short, as a player would say it. Fix that, not everything at once.
3. Change, then the same stops again. A compile and three pages take about a minute, so look after every step.
4. Look at the picture at full size (`--full`) and at phone size. Then `--shape tablet`, `16x9` and `flipped`: a fix for one shape
   often breaks another. `cut=` in the output must not grow.
5. Moving things: film them (`"victory~4"`) and look at the frames in between, not only the last one.
6. For the "before" of a page you have already changed: `git worktree add /tmp/main origin/main`, then `--src /tmp/main`.

Shaders, sounds and speed are not in the fast look (its README says what else): prove those in a real build (L004).

## Restyling a hero
Adding parts to the old body was rejected; one continuous resculpt worked. Order: gray silhouettes beside the
references (front, side, back) until the outline alone is right, then forms, then paint, then motion. Then the `character-td`
skill. Keep it to yourself until it clearly holds up next to the target.

## Before you show it
Would you pick it over the reference if you had never seen the game? If not, keep going. Show before and after side by side at
the owner's shape, with one line on what changed. The owner decides on a changed look, on a decision card with your pick first.

## Shared files
Many threads edit the same few files, and combining them is slow. For `ubc_anims.glb` add clips by merging, never by
re-exporting (L336). In `HeroActions`, `Changelog.txt` and `MenuPages.cs` touch only your own lines. Put a new page or
effect in its own file. Check the open pull requests for the file before you start, and name shared files in your hand-over.
