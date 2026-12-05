# Lune: independent review of her final build 47513592920 (aaa/remodel-r1b 6ddf3fa9) - FAIL

Game numbers pass: SBTEAR-HERO lune area=480, loose 0, float 0, holes 0, sunk 12.
Reviewer's sheets: scratchpad lune_rv2 (may be gone); frames: smoke artifact of run 47513592920, clip-lune-*.

## Fixed and confirmed in the real build
- Back mantle: no holes, no dark patch. Nothing loose under the left arm. No dark shards on her chest when lying.
- Skirt is one ring in every wide stance (no tubes round the legs). No detached foot in Death01. She lies on the ground.
- Gold hem trim reads gold. The silver owl with ear tufts sits on the staff tip.

## Still failing (blocking unless marked)
1. Staff in front of her face: Idle_Talking_Loop 0-5 (shaft across the face, owl on top of her head); Run 0-5 front (shaft over
   face or beak, owl over her head in frame 5); Ult_Channel 1 (owl against head and shoulder, minor).
2. Staff through the ground or body: Run 0, 4, 5 (shaft reaches the ground); Walk_Loop 0 (minor); Defeat_Slump 4-5 (shaft
   stands up through her torso). In Idle_Loop, the spell clips and Hit_Head it is held level like a spear, owl on its side (minor).
3. Skirt when lying: Death01 3-5 it is a stiff open cone with a pale lilac lining edge and bare legs (frame 2: a pale block with
   a white chip at the hem); Defeat_Slump 4-5 the hem stands up as a stiff ring.
4. Pale lilac lining flap at the hem: Walk_Loop 0 (blocking); Ult_Channel 0, 3-4 and Run 5 (minor).
5. Card match: belt and pouch not visible in any frame or on the hero page; the staff reads black, not wood; her head reads
   blue-purple, not tan.

## Where to look
- 1 and 2: the staff is attached "up -> forward out of the fist" (accessory_attach hand socket). Her card holds it upright beside
  her. Try the must-fix session's prop-rotation recipe (i3d_proprot.py, hand_idle_rot.mjs on PR #82's branch, 7f86c18a), or a
  per-clip check with a shorter shaft. Grip is 0.36 of a 1.40 m shaft; the owl is a second hand item at grip -1.95.
- 3 and 4: SpringRigs "lune:skirt" (Stiffness 2.4, Drag 0.55, Gravity 0.1, MaxAngle 30, FloorBand 0.05). The cone suggests
  MaxAngle is too tight for lying poses and gravity too low. The lining is the same swatch on an inner layer 6 mm inside
  (add_skirt, inset 0.006): give the lining the cloth colour without the pale band, or darken it.
- 5: the belt and pouch are on the body (sources/lune/lune_body_cut.png) at about z 1.03-1.13, under the mantle's lower
  feathers; the skirt top is at 0.99. Shorten the mantle's front or raise it. Staff colour: sources/lune/lune_shaft.png is a
  dark wood; lift it. Head: compare the body texture with the card in battle light.
