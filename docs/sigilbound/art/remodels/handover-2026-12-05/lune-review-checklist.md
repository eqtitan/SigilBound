# Lune: faults to check on build 47513592920 (aaa/remodel-r1b 6ddf3fa9) before her sheet

From the old re-rig's independent review (real build 47511125108, must-fix session):
1. Back cloak: black holes and a square dark patch, worst in back Run 1-2 and back Idle_Loop.
2. Loose bits under her left arm in Spell_Simple_Shoot.
3. Dark shards above her chest when she lies down, Death01 3-5.
4. Staff slants or drags in Walk_Loop 0, 1, 5; Run 0, 4, 5; Ult_Channel 3, 4. Check the grip turn in each, not only idle.
5. Must survive: she lies on the ground; her left hand follows her arm, not her hip.
(Out of frame when down in Death01 3 and Defeat_Slump 5 is the camera, not the model.)

From my own review of build 47500916441, fixed in 6ddf3fa9 and to be confirmed:
6. Skirt as two tubes round the legs in wide stances (now a full ring).
7. A foot beside the body in Death01 4-5 (legs under the floor; now ground-clamped).
8. Staff owl over her face in Idle_Talking, over her head in Run and Ult_Channel (grip lower; owl is its own part now).
9. Card match: gold hem trim, belt and pouch visible, a silver owl with ear tufts on the staff tip.
