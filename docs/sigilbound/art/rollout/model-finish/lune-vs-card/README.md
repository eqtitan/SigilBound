# Lune against her card, 2026-12-11: do not merge this branch, rebuild her

`lune_vs_card.jpg`: card, model front and back, waist (offline render, brighter than the game). The third column is her legs.

- She has no eyes: two slanted dark slits where the card has round black eyes. The game adds none (FaceRig only moves face shapes).
- Her skirt is an open tube standing off her waist, with a flat gold ring for a hem. The card has a fitted robe with a belt over it.
- The card's long feather cape is a short mantle here; her glove is an open bare-looking hand; white specks on hands and feet.

## For the rebuild: how she can hold the staff

Measured on the current model, hand_r, staff 1.0 m above the grip.

- A staff can only be gripped ACROSS the palm, along the knuckle line (index to little finger). Hers ran 81 degrees off it, nearly
  along the hand, so `fist_wrap.mjs` (claude/hero-solids-1c4b62) closed the fingers beside the staff, not round it. Check this
  angle first: the tool works when the shaft already lies across the palm.
- In Idle_Loop and Spell_Simple_Idle_Loop the arm hangs, so a staff across the palm points forward (76 and 88 degrees off upright).
  Idle_Talking_Loop has the forearm level and the grip 9 degrees off upright: the card's pose, staff upright. Use it as her Idle.
- For the hanging-arm clips, model the wrist cocked about 25 degrees (top of the staff back toward the arm). Staff 55 degrees from
  the straight knuckle line and 30 out from the palm leans 20-33 degrees in the idles, walks, casts and light hits, owl 7 cm or more
  off her head. It is a trade: that angle suits the hanging arm, not Idle_Talking_Loop, so choose one idle and build for it.
- No ultimate tested keeps it upright (70-132 degrees off, Ult_Overhead 96); Spell_Simple_Shoot (24) is the only calm choice.
