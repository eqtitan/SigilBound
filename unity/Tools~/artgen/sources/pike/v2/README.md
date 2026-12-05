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

## Round 3 (2026-12-05, in progress, no paid calls): NOT reviewed, NOT installed

Done in tools and build_pike.sh: tail cloth sampled from the jacket's own lower back (grain kept, soft folds, worn trim);
`lift_back.py` lifts the back TRELLIS invented to the front's brightness (gain 1.41); tails start 9 cm up inside the jacket
(`--skirt-top 1.19 --skirt-tuck-to 1.10`), an underlap panel behind the vent (`--skirt-underlap`), a worn hem (`--skirt-rag`),
front gap 110 degrees so the shirt rags sit in the opening; hook cup reaches 4.5 cm back over the cuff, darker worn steel;
chain 12 links at 1.5x gauge.
Open before a review: the first round 3 build shows see-through 0.24% at rest (3/4 front-left; it was 0.05% in round 2), so
something new is open or thin (suspects: the underlap panel's edges, the heavier chain links, the longer cup). Check
solid_check in Idle, Jog and Death01, look at the renders, then send to a reviewer. Cap: if round 3 fails, stop.
