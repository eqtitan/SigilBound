# Ashmira close-up detail pass (2026-12-05, regen worker B)
Her TRELLIS atlas was soft (2048 maps added nothing). Unlit close-up renders of her own model were repainted with
gemini-2.5-flash-image (render + portrait_ashmira.jpg as references; prompt_*.txt here), then projected back onto her
shipped UVs with unity/Tools~/models/project_paint.mjs. Only detail above ~16 render px comes from the paint; her
palette comes from the shipped albedo. Face views paint only Head and neck_01 faces.

SHIPPED (face pass, Fable review 2 PASS): mesh, rig, UVs and the normal/AO/glow maps are the original ones; the albedo
keeps its 1536x1024 size (an earlier commit wrote it square by mistake).
Views (render HERO OUT VIEW=az,el,cx,cy,cz,half): face=0,0,0,1.63,0.03,0.14 face_l=40,0,0,1.63,0.03,0.14
face_r=-40,0,0,1.63,0.03,0.14 hairback=180,5,0,1.58,0,0.25 torso=0,0,0,1.2,0.05,0.3
Bake: face=@3@Head,neck_01 face_l=@1@Head,neck_01 face_r=@0.7@Head,neck_01 hairback=@1@Head torso=@1@spine_03 --radius 16 --size 2048.
ashmira_albedo_2048.jpg is the 2048 master.

NOT SHIPPED (whole-hero pass: cape and collar UV regrow with uv_regrow.mjs, cape/collar repaint, tail-root recolour,
horn denoise; prompt_capeback/collar/capefront.txt): three Fable FAILs, taken to the lead. Left: a grid of chart lines on
the regrown cape/collar, the collar's shape, a body-wide change the reviewer saw in texels the pass did not mean to touch.
Spend: 11 Gemini images for Ashmira (2 rejected), about 0.43 US dollars.
