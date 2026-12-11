# Morwenna: stopped, do not merge (lead, 2026-12-11)

She goes to the rebuild queue: the model does not match her card (short hair, no thorn crown, no bare shoulders or spiked
pauldrons, pale grey orb), and the owner's rule is no ship-then-fix. This branch stays unmerged.

Worth keeping from it:
- `blenderforge/glove_skin_fix.py` and `skin_sliver_paint.py`: paint out body skin left under a kit hero's gloves, boots and gown.
- Her strike pinched the right elbow to a thread; `forearm_twist.mjs` (PR #207) fixed it offline. Give the rebuilt model the same step.
- Not carried over: her old glow map, which hero-solids suspects of glowing specks on the skin (as Juno, lesson L245 on their
  branch); not checked in a build.
- For the rebuild: she never gripped the orb (the hand hangs open with the handle through the palm).
