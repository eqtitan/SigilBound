# Pike, route (b) regeneration, round 1 (regen-b, 2026-12-05): NOT shipped yet

Portrait is truth: steel hook on his RIGHT hand, boat-hook in his LEFT (the first concept in `../` had them swapped).
`pike_body_concept.png` kept the coat tails; `pike_body_concept_b.png` is the edit that cuts the jacket at the belt
(`pike_body_edit_prompt.txt`), so the tails can be a moving part. Build: `blenderforge/build_pike.sh THIS_DIR WORK [--install]`.

Fable review of round 1: FAIL. To fix before the next review:
1. Coat tails (`--skirt`) read as a stiff barrel wider than the jacket, with a straight hem and a gap under the jacket hem
   (the red sash shows all round). Wanted: two or three tapered panels with a back vent, starting under the jacket hem.
2. The hook closed into a ring in TRELLIS. Wanted: an open hook (own part on hand_r, or a cut).
3. Face smeared at close-up: needs the close-up pass (as Maelis, Ashmira).
4. No hanging chain from the weapon (the portrait's defining chain); chest-strap buckle a blob; back view very dark.
Passed: tricorn, palette, jacket, cuffs, sash, boots, weapon scale and grip, hands correct, no tearing.
Spend: 3 images + 2 TRELLIS = 0.16.

## Round 2 (2026-12-05): Fable review FAIL again; stopped at hero-solids' cap (no more spend without their word)

Fixed and passed: the hook (`--hook hand_r`: the generated fist-and-ring cut off at the wrist, a steel cup and an open swept hook
built in code), the face (`closeup/face_paint.png` projected, radius 80), the thigh patch, the headscarf.
Still failing:
1. Coat tails (blocker): right width and vent now (`--skirt-vent`, `--skirt-tuck`, `--skirt-side`, `--skirt-round`), but the
   drawn swatch reads as a pleated kilt: flat pinstripes, greyer and cleaner than the painterly jacket, ruler-straight hem.
   Wanted: the tails' cloth sampled from the jacket's own texture, a ragged or curved hem.
2. Sash and shirt show between the jacket hem and the tail tops and down the vent (blocker): the tails need to overlap the
   jacket hem by 3-4 cm from underneath, with a dark underlap behind the vent.
3. Shirt and sash rags of the generated body poke through the side of the panels (blocker): trim them below the belt.
4. Should-fix: magenta at the cup-to-cuff join when the wrist bends (cap the cuff mouth, sink the cup 1-2 cm); chain too
   thin and short (1.5x gauge, 12+ links); hook steel pale against the weapon's dark steel; strap buckle a blob; back dark.
Spend this round: 1 Gemini image (face) = 0.04 (three more calls returned no image and no image tokens).

## Round 3 (2026-12-05): Opus review (Fable at limit) FAIL; stopped at hero-solids' cap. No paid calls.

Fixed and passed: chain (12 heavier links, normals outward: the specks were inward-wound links), hook steel (darker),
sash and shirt at the back (tails start 9 cm up inside the jacket, an underlap panel behind the vent rides the pelvis).
Colour and ragged hem of the tails now match the jacket (cloth sampled from his own lower back, stretched 3x across so the
--skirt cell lands it at true scale; the first sample by mistake came from a wider render and picked up the strap).
Still failing:
1. Blocker: the tails still read as a separate box: each panel's top is a hard horizontal line with square outer corners
   standing proud of and wider than the jacket at the waist; the jacket grain repeated in columns still reads as pleats.
   Needed: taper the panel tops to the jacket's waist width and pull the top rows fully under the jacket hem; round the
   top corners; fold pattern not a column repeat. (Or build the coat skirt from the jacket's own hem: extrude the jacket's
   bottom edge loop down, which keeps one continuous surface.)
2. Minor: a sash rag beside the tail top in side and 3/4-back views; magenta sliver at the hook cup-to-cuff join when the
   wrist bends (Jog battle-left f4, Sword_Attack battle-left f3); strap buckle a blob.
3. Should-fix: the back is still dark under game lighting although the texture is lifted (lift_back.py gain 1.41): the
   lighting, not the albedo, makes the back a dark slab; needs a real build to judge.
