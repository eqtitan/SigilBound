# New hero brief: the Emberseed demoness (working name Ashmira Emberseed)

Owner request (2 Dec 2026): a new hero from two owner references (a painted portrait and a front/side/back
turnaround), built to the AAA standard the first time. Art director brief; nothing has been generated yet.

## Originality (pillar 5)
The owner's references are mood and design input only. The painted portrait looks like a third-party artist's
work, so we don't trace it, re-prompt from it or copy its style signature. Our concept is generated from scratch
by the art pipeline (Gemini, then TRELLIS), using only the plain-word description below. No artist or game names
go in any prompt (ART_DIRECTION 1.1).

## Store-safe design (Google Play, general audience)
- The bodysuit fully covers the chest, hips and groin: a high neck, a closed bust panel and full briefs. No
  nipple or anatomical detail, no implied nudity, no plunging cut.
- The flame-shaped cut-outs go on the stomach (small), the upper arms and the outer thighs only.
- The cape is opaque violet satin, never see-through over bare skin.
- The pose is confident and regal (a ruler of an ember court), not seductive. Body proportions are athletic, in
  line with the rest of the roster; no exaggerated bust.
- She is a hero, not a temptress: a warden of the ember orchard, whose pomegranate seeds burn foes and revive allies.
- Store-legal review: still to do (store-legal role file) before the owner pick.

## Look (one silhouette idea, one main colour, one accent, role prop)
- Silhouette: big gold ridged ram horns curling back, a long violet cape, a spade-tipped tail.
- Main colour: matte crimson skin with a subsurface tint. Accent: iridescent violet/black silk-leather bodysuit
  and long gloves, with an organic flame pattern.
- Hair: wild blue-violet, shoulder length; it must not hide the horns.
- Face: amber eyes, pointed ears, small fangs, a calm, proud expression.
- Prop: a split pomegranate held in the right hand, beside the body (never across the chest), seeds glowing
  ember-orange.
- Materials (from the turnaround's notes): matte crimson skin with SSS tint, anisotropic rough horn, iridescent
  silk-leather, obsidian satin cape, rough bone for the claws and horn tips.

## Proposal (owner decides)
- Name: **Ashmira Emberseed** (unused in the roster and code). Alternatives: Sareth Cinderhorn, Calyx Emberseed.
- Element: **Flame** (red skin, embers, pomegranate fire). Alternative: Shadow (the violet suit).
- Rarity: **Epic** (Epics get capes and ornament, ART_DIRECTION 1.4). Alternative: Legendary, with a glowing
  horn-crown and seed halo.
- Role: **Support**: seeds Burn enemies and Heal allies, and the ultimate revives one fallen ally with a
  seed-burst. Alternative: Attack (an AoE Burn nuke).

## AAA-first-time checklist (MODEL_STANDARD, ANIMATION_STANDARD, L039, L104)
- Separate parts (SKELETON_LIBRARY 7.3): base body without the cape and prop; cape (thickness, closed hem), tail,
  pomegranate and horns as their own meshes.
- Library skeleton; cape and tail on classified spring chains; hair chain; body colliders (physics standard).
- Normal, AO and detail maps; face rig (blink, jaw, smile, frown); LOD2.
- No near-black albedo; the element edge glow reads at 70 px at night and at dusk.
- Every battle clip checked frame by frame, front and back; no torn or floating pieces (the tear detector must pass).
- Credits in `public/game/models/CREDITS.md`.

## Concept prompt (pipeline rules applied)
See `prompt_concept.txt`. It takes 4 variants (about 16 US cents); the owner picks one before any 3D work.
