# Ashmira close-up detail pass (2026-12-05, regen worker B)
Her TRELLIS atlas was soft (2048 maps added nothing). Unlit close-up renders of her own model were repainted with
gemini-2.5-flash-image (render + portrait_ashmira.jpg as references; prompt_*.txt here), then projected back onto her
shipped UVs with unity/Tools~/models/project_paint.mjs. Only detail above ~16 render px comes from the paint; her
palette comes from the shipped albedo. Face views paint only Head and neck_01 faces.

Views (render HERO OUT VIEW=az,el,cx,cy,cz,half): face=0,0,0,1.63,0.03,0.14 face_l=40,0,0,1.63,0.03,0.14
face_r=-40,0,0,1.63,0.03,0.14 hairback=180,5,0,1.58,0,0.25 torso=0,0,0,1.2,0.05,0.3
Bake: face=@3@Head,neck_01 face_l=@1@Head,neck_01 face_r=@0.7@Head,neck_01 hairback torso=@1@spine_03 (first review FAILED a whole-torso paint: armpit smear, ragged hip straps, a navel through the suit), --radius 16.
ashmira_albedo_2048.jpg is the 2048 master for the HD2048 download; heroes_hd ships the 1536 copy.
Spend: 8 Gemini images (2 rejected: face_r recomposed, then mirrored), about 0.31 US dollars.
