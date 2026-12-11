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

CAPE (route b, lead 2026-12-05): regenerated from her portrait (../cape2/: prompt, concept, cut-out, TRELLIS) and mapped
straight onto its painted image by accessory_attach.py --planar; the tail root cap is two-sided. Whole hero Fable review
PASS (faults left: muddy patches beside the face and the hair-lock tips, noticeable on a close look; the cape stands stiff
from battle-left in the offline strip; the real build to confirm). Built end to end by blenderforge/build_ashmira.sh,
which re-applies this detail pass from the *_paint.png files here.
An earlier in-place cape repaint (uv_regrow.mjs; prompt_capeback/collar/capefront.txt) failed three reviews and was dropped.
Spend for Ashmira: 12 Gemini images and 1 TRELLIS, about 0.49 US dollars.
