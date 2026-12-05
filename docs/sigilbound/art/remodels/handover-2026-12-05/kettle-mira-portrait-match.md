# Kettle and Mira against their portrait cards (2026-12-05, art-pipeline session)

## Mira: already matches
Her wave 1 model has brown hair in a ponytail, offline and in the real build (run 47471029849). The teal hair is main's old model. No change made.

## Kettle: not matching yet; current wave 1 model kept
Card: tall crooked hat, long stringy black hair framing a gaunt scowling face. Wave 1 model: shorter top hat with a wide low brim that hides the face; the hair barely shows.

Tried (spend: 3 images 12 c, 5 TRELLIS meshes 10 c):
1. Edits of the old A-pose body with longer hair: TRELLIS gave turned bodies and smeared faces. Rejected.
2. A strict front T-pose image with the face lit, long hair and a tall hat (sources/kettle/kettle_body_v3.png, good image).
   - TRELLIS try 1: a snout-like face. Rejected.
   - TRELLIS try A: legs fused into a skirt. Rejected.
   - TRELLIS try B (now kettle_body_v3.glb, P0 PASS see=0 open=0 tris=9600): body rigs cleanly (tear area 496, holes 0), hair and hat right, but the face has black splotches after the rig step and a green junk band on the back of the neck. Not shipped.

Next steps for whoever continues:
- Find where the black face splotches come from: prep render is clean, so look at i3d_rig.py's dark-pixel recolour (around the "dark" / element colour block before the albedo save) on a P0 texture.
- Paint out the green band (i3d_repaint_pale.py style, or regenerate with another seed).
- A sharper face likely needs a head-and-shoulders image generated separately, or a face-detail pass; TRELLIS loses faces on full-body T-pose images of dark, hatted characters.
- The rig entry and the I3D_TURN=180 line are in kettle-v3-rig.patch beside this note (apply on aaa/remodel-r1b). Body bbox faces +Y, so it needs the turn.
