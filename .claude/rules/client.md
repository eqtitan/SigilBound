---
paths:
  - "unity/Assets/Sigilbound/Client/**"
---
# Client: screens, battle, effects, sound
Standards: `UI_STANDARD.md`, `ANIMATION_STANDARD.md`, `AUDIO_STANDARD.md`, `PERF_BUDGETS.md` in
`docs/sigilbound/standards/`.

- Screens: use the shared components in `Ui.cs`; lay text out inside the frame's content box, not its edge (L017, L028, L172).
- See a change in the real game in a minute: `node tools/look/look.mjs PAGE...`, and again with `--clock night` (players see their own hour, L387); how to polish: the `polish-look` skill.
- Check a layout on every shape of the display matrix and at phone scale, never only 16:9 on a desktop (L083, L109).
- Every text box goes through `Ui.Field` or `Ui.Typed`; picture typing screens with `-sbKeyboard=0.55` (L542).
- A layout number the owner approved becomes a Core rule with a test, shared by the placement and its check (L142).
- A gate must pass in the worst conditions the real build has shown, not only today (L396).
- Effects, sound and hit-stop start on the contact frame, from measured impact times (L118, L119).
- Judge sound as a mix, not file by file; measure loudness; the owner's ear is final (L164, L273).
- Motion runs on seconds and normalized clip time, never frame counts.
- After every `yield`, re-check anything the model loader can replace (L032).
- A main-thread step over a few ms logs an SBPERF line (L095).
- A layer that must match a surface's light is a submesh of it, not a second renderer (L432).
