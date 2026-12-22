---
paths:
  - "unity/Tools~/models/**"
  - "unity/Tools~/blenderforge/**"
  - "unity/Tools~/artgen/**"
  - "unity/Assets/Sigilbound/Core/Rig/**"
  - "unity/Assets/Sigilbound/Core/Kit/**"
  - "public/game/models/**"
---
# Heroes: models, rigs, cloth, textures
Load the `character-td` skill before changing a hero. Standard: `docs/sigilbound/art/MODEL_STANDARD.md`.

- An offline preview is not the game. Prove the change in a real build and look at the frames (L004, L010).
- Look at every frame of every clip, front and back. A better average with one worse frame is not fixed (L008, L077).
- One hero, one branch, one PR, with its settings as its own table row, so it can ship alone (L475).
- Run `model_audit.mjs` before and after. After an image-to-3D rig, run `rig_audit.mjs` (L065, L091).
- Judge tearing with `tear_check.mjs HERO` against its own line, then look at what it flags. Never raise a line
  without looking (L122). An in-game failure is never judged against a line written offline (L282).
- Spring cloth works only where cloth hangs free. On a fused mesh, free the panel first (L018, L047).
- Every hero has body colliders and classified chains; draw the floor in every sweep (L039, L043, L046).
- A new hanging chain is also checked on Low quality (L474).
- One-sided sheets vanish in the game: preview with back-face culling (L035).
- "Dark" or "sparkly" is often a missing map falling back to the shader default, not a bad texture (L023).
- Credit in both copies of CREDITS.md; `prepare-models` overwrites the Unity one (L007).
