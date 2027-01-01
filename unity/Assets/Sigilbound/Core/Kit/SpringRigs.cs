// Spring-bone settings per hero (character TD pilot 2026-11-28; physics standard, docs/sigilbound/art/PHYSICS.md).
// The chains themselves live in the hero's GLB (nodes sb_<chain>_<bone>, the last node of a chain is its tip; the
// chain number says its kind, Core/Rig/RigChains.cs ChainKinds). Client/SpringBones.cs simulates them with
// Core/SpringSolver.cs against the hero's body colliders (Client/BodyPhysics.cs, Core/Rig/RigPhysics.cs). Lookup order:
// ["id:kind"] (e.g. "dorian:cape"), then ["id"], then the kind's defaults (ChainKinds.Defaults). The preview tool
// reads these numbers from this file, so keep the one-line `["key"] = new SpringRig { ... }` form.
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public sealed class SpringRig
    {
        public float Stiffness = 1.5f;   // pull back to the rest direction (UniVRM stiffnessForce, per second)
        public float Drag = 0.45f;       // velocity kept per step = 1 - Drag
        public float Gravity = 0f;       // downward pull (m/s per step scale, UniVRM gravityPower)
        public float JointRadius = 0.03f;// cloth thickness at each chain joint (m, model space)
        // Low quality (kinematic) runs no steps, so gravity never bends a chain and it keeps its stored shape: a chain modelled out to the side
        // stood there stiff (L474). Above 0 the bones point where stiffness and gravity x this balance, still with no steps.
        public float LowHang = 0f;
        // > 0: a chain bone low over the floor turns about its own length so its ring tangent (the way to the next chain) lies level
        // (SpringSolver.FloorRoll). Kneeling and falling, the body's lean rolled the chains and the cloth between two of them went 8 cm
        // under the ground while the bones sat on it: the ground cut the hem out of Ansel's kneel and death (build 51215106474, L528).
        // 1 = in full, eased in over the last SpringSolver.FloorRollBand above JointRadius.
        public float FloorRoll = 0f;
        // > 0 (FloorRoll gowns): on Low the gown lies along the floor only once its anchor (the waist) is below this height (m), eased in over
        // SpringSolver.LayRamp. Judged by each bone's height, a standing hem whose tips touched the floor lay and stood up again from frame to
        // frame (Ansel's Idle on Low, 24 cm flicks, build 51234891080, L529). 0 = by bone height.
        public float LayBelow = 0f;
        public float MaxAngle = 0f;      // swing limit from the animated rest direction (degrees), 0 = none
        // Collider overrides (0 = the body collider set's own radius / the kind's own collider groups):
        public float ThighR = 0f;        // thigh capsule radius (m)
        public float CalfR = 0f;         // calf capsule radius (m)
        public float FootR = 0f;         // extra capsule foot -> ball (toes under a hem), 0 = none
        public float HipR = 0f;          // extra sphere at the pelvis joint (m), 0 = none
        public float Inflate = 0f;       // added to every body collider's radius for this chain (m): cloth over armour and boots
        public int Mask = 0;             // BodyGroup bits this chain kind collides with, 0 = ChainKinds.Mask(kind)
        public float FloorBand = 0f;     // > 0: a joint whose head is within this of the floor and points into it lies flat on the floor (m)
        // World inertia (docs/sigilbound/art/GEAR_PHYSICS.md 5): the share of the hero's own world motion (run-in, knockback,
        // turns, the hero page spin) that the simulated cloth keeps from its last world place. 0 = cloth follows the hero
        // rigidly (the solver only sees the clip); 1 = full world-space cloth. SpringSolver.Carry applies it.
        public float Inertia = 0f;
        // > 0 (with FloorBand): the floor rule applies only while the chain root is below this height (m, the hero is lying),
        // and then to every joint of the chain; above it the chain meets the plain ground. For parts that curl up off the
        // floor at rest (L251). 0 = FloorBand as before (per joint, by its own height). > 0 WITHOUT FloorBand: while the
        // hero lies the chain eases back to its animated rest and holds it (wings, L253).
        public float LieHeight = 0f;
        // Upright-only gravity (stiff capes, GEAR_PHYSICS.md 2): > 0 = Gravity is scaled by how upright the hero stands, read from
        // the first chain root's height in holder space: none at or below GravityFrom (kneel, lunge, slump, lying), all of it at or
        // above GravityFull (standing, running), smoothstep between, eased over about 0.12 s. Full gravity in a kneel draped capes
        // into the legs, and wide leg colliders to stop that tented them (L254). 0 = gravity always (as before).
        public float GravityFrom = 0f, GravityFull = 0f;
        // > 0 (with GravityFrom/GravityFull): a fifth of Gravity comes back once the chain root is at or below this height (the hero lies), and
        // fades to none over the next GravityLieFade metres, so a lying hero's cape settles onto his back instead of standing off
        // it as a board. Pick it between the highest lying root (add the ground clamp's lift, up to ~20 cm) and the lowest kneel (L353).
        public float GravityLie = 0f;
        // 0-1: the share of the clip's own turning (the yaw of the chain's bone) that the cloth follows at once. For heroes who spin in
        // a strike: at 0 a cape cannot keep up with 30-50 degrees a step and the body cuts through it. Lower = more trail (L353).
        public float SpinCarry = 0f;
        // Full gravity slid the outer strands off both sides of the legs and the sheet between them cut through the thighs; a fifth
        // lays it over the back and legs (Stormbearer and Ulfgar, Defeat_Slump, 2026-12-10).
        public const float GravityLieFade = 0.15f, GravityLieShare = 0.2f;
        // 0-1: how much a joint that touches the floor holds its place there (friction). 0 = a frictionless floor, as before; a heavy
        // end (a flail's ball) never came to rest on it and crept around the hand of a lying hero (Bastian, 2026-12-11).
        public float FloorGrip = 0f;
        // A gown that goes all the way round holds the legs: both > 0 = every joint stays further out from the body than any leg at
        // its height, in its own chain's direction round the hips (leg radii in metres, knees and boots included). Colliders push a
        // joint to the nearest side, so a leg that slipped between two chains in a walk stayed outside the gown for good (Seraphine,
        // Kaelith). For chains in a full ring only (Skirt kind); 0 = off.
        public float HoldThighR = 0f, HoldCalfR = 0f;
        // > 0: a downward pull (as Gravity) that comes on only when the chain's first bone points UP in the clip: nothing at or below
        // level, all of it from LieGravityFull degrees, smoothstep between. A tail points down or back in every standing, running, kneeling and
        // face-up pose and points up only when the hero lies face down, where it stood in the air like a periscope (Defeat_Slump).
        // Root height cannot tell that pose: Vorgrim's tail root is higher there (0.42 m) than in his battle stance (0.36 m).
        public float LieGravity = 0f;
        public const float LieGravityFull = 20f;
        // Cape system (docs/sigilbound/art/CAPE_SYSTEM.md; all 0 = off, the solver bit-exact as before):
        // Hang 0-1: a joint whose rest direction (where the clip's spine points it) is less than SpringSolver.HangDeg (15) below level is
        // turned down toward that by this share (SpringSolver.HangDir). A cape's shape comes from gravity and what it lies on: at 0 the
        // stiffness and the swing limit held the cape at its standing shape relative to the back, so a back that pitched (the roll's dive,
        // lying face down) stood it up as a sail or a fin (cape_measure.mjs: 53-100% of cape joints pointing up with nothing under them in
        // the roll). The swing limit is measured around the turned direction. Standing and running poses are untouched.
        public float Hang = 0f;
        // HangItem 1: a held item on a handle (Holt's coal pot): its rest direction is straight down, not where the clip points the bone, so
        // it hangs upright from the first frame, after a jump and on Low quality (no swing there) as well. The joint's local X is its
        // handle's bar, kept across the forearm (SpringSolver.Orient).
        public float HangItem = 0f;
        // > 0: neighbouring chains of one sheet (same anchor, roots within SheetLink at rest) are held together like cloth: a joint pair may
        // open to SheetStretch x its rest spacing and must keep SheetOrder of it across (no swapping sides); this share of the error is
        // corrected each step. At 0 every chain was free: one strand fell between the legs (fins), two were pushed apart round a leg (walls)
        // and the skin between them stretched into strips and needles.
        public float Sheet = 0f;
        public const float SheetLink = 0.25f, SheetStretch = 1.15f, SheetOrder = 0.3f;
        // > 0: collide the whole bone with the body capsules, not only its tip. Chains have 3-4 bones of 25-30 cm on a cape; a thigh fits
        // between two joints, so the cloth between them went through the leg while every joint tested clear.
        public float Segments = 0f;
        // > 0 (with LayFlat): while a strike or ult clip plays (SpringSolver.Striking), the fan closes down her back as in the death
        // fall in StrikeFold seconds, and opens again after in the same time (0.3 s let the arm reach the half-closed fan in Ult_DashStrike): her sword arm swung through the open right fan in Sword_Attack and
        // Ult_DashStrike, and near the wing root no collider can move the membrane out of the way (real build 50225003266, L367)
        public float StrikeFold = 0f;
        // ...and where the folded spars point (degrees from straight down her back, outward in the fan's plane). A strike fold keeps
        // each wing one flat panel (no zig-zag, that is for lying): pointed straight down, each panel hung out beside her sword arm and
        // was crossed in the clips' first frames; 35 puts the panels behind her (Ysabeau: crossing frames 3 -> 0 offline, L367).
        public float StrikeFoldDeg = 5f;
        // > 0 (degrees): a LayFlat fan stands swept back by this much about the back's vertical, each wing's tips toward the back
        // (SpringSolver.RestOf), eased out while it folds (strike or lying, so both folds keep their own rest). Ysabeau's fans spread
        // square to her sides, and the battle cameras saw the far one edge-on as a rod spiking out of her head (L367 pass 9).
        public float Sweep = 0f;
        // > 0 (degrees): ...and tilted upright by this much about the back's side axis (the fan's back edge turning down): Ysabeau's
        // level fans were edge-on from the front and the gallery (L367 pass 10). Eased out while it folds, as Sweep.
        public float Lift = 0f;
        // 0..1: ...and the open fans stand square behind the way she faces instead of following her chest's twist (Square, the share
        // of the twist taken out) and upright instead of leaning with her (Plumb, the share of the lean), both about the model's own
        // axes (SpringSolver.SquareRot), eased out as the fan folds, as she tips over and as she turns round. In Sword_Idle Ysabeau's
        // chest is turned 44 degrees and leant 26, so from the hero screen both fans showed about 0.3 of their face and from the
        // front battle camera 0.5 (L367 pass 16).
        public float Square = 0f, Plumb = 0f;
        // > 0: the fan is cupped or pleated (its ribs do not lie in one plane), so the plane its folds and its lying use is her
        // back's (SpringSolver.ReadBack) instead of one fitted to the ribs (L367 pass 17)
        public float Cupped = 0f;
        // 0..1 (with StrikeFold): this share of the strike fold closes the fan on its own top rib, like a hand fan, and the rest stows
        // the closed fan down her back; on the way out it runs backwards, so the fan reads as opening, not growing. At 0 every rib
        // folds straight down at once: with wide wings the low ribs passed through her sword forearm (L367 pass 17)
        public float StrikeGather = 0f;
        // > 0 (degrees): while a strike clip plays (SpringSolver.Striking) an open fan swings back about its root, as one piece, by
        // up to this much to stay behind the arms and the blade it is told about (SpringSolver.SetSweepers), keeping YieldMargin
        // metres clear, and swings open again as they leave. It replaces a strike fold: her folded wings were ragged sticks for
        // 1.8 s of every strike and ult (real build 50746133902, L367 pass 18). 0 = off: nothing reads the sweepers.
        public float ArmYield = 0f, YieldMargin = 0.03f;
        // the blade's tip in the weapon hand's own space (glTF axes, metres), for ArmYield; all 0 = no blade
        public float BladeX = 0f, BladeY = 0f, BladeZ = 0f;
        // > 0 (metres, with LayFlat): dying, the fan stays open: it levels as she tips over and comes to rest spread on the ground
        // beside her, every rib joint this high over the floor, instead of folding away under her back. 0 = the lying fold.
        public float LieSpread = 0f;
        // Shown on a menu (SpringSolver.Menu: the hero page, its close-up, the gallery, the Home and Friends line-ups), a fan takes
        // a pose of its own; a battle never sets the flag. MenuPose 1 turns it on. MenuSquare stands in for Square, MenuSweep and
        // MenuLift add to Sweep and Lift, MenuRoll turns each wing up about her back's own direction (degrees, both wings rising).
        // It eases out while a strike plays (a tap on the hero page) so ArmYield works from the battle pose, and back in after.
        // MenuLowRib turns the lowest rib of EACH wing up that many degrees more, so the sail passes over an arm drawn back in the
        // idle stance. Both on purpose: it used to pick one side by the back's -x, and the game mirrors x on load (glTFast), so the
        // lift went to her free wing and only her sword arm held the other sail up (L507).
        public float MenuPose = 0f, MenuSquare = 0f, MenuSweep = 0f, MenuRoll = 0f, MenuLift = 0f, MenuLowRib = 0f;
        // > 0: a strike fold zig-zags the closed ribs as the lying fold does (ZigDeg), in the plane of the back, so a closed wing
        // is a bundle at the shoulder blades instead of a long rod (L367 pass 10)
        public float StrikeZig = 0f;
        // > 0: while the hero lies (the chain root below LieHeight, or Under), a chain that spans a plane with another chain on the
        // same anchor (a wing fan) turns as one piece about its root so that plane lies level, keeping its shape (SpringSolver.LayFlat)
        public float LayFlat = 0f;
        // > 0 (with FloorBand): a hero on his back lies ON his cape. While the chain roots sit on the floor side of their anchor
        // (UnderCos) and the anchor is low (UnderHeight), every joint of the cape takes the floor rule at once, so the whole sheet runs
        // along the floor under the legs. At 0 the floor rule went joint by joint: strands that reached the floor lay flat, strands
        // caught on a lying thigh rode up over it, and the step between them stood up as a fin between the legs (Leofric, Clemence,
        // Kaija, Ottavia; real build 49176798256 death-2-top). Leaves at UnderExit / UnderHeight + UnderBand, so it does not flicker.
        // UnderCos 0.5, not 0.7: Ysabeau's wing roots sit up the back (cos -0.6 lying), and at 0.5 it still fires only on the back
        // (Death01) and 2-4 updates mid-roll for every opted-in hero.
        public float Under = 0f;
        // > 0 (with Under): lying face up, the sheet runs from the collar towards the pelvis (1 = all the way; SpringBones feeds the
        // pelvis). The floor rule aimed each strand by its animated heading; Leofric lands in Death01 with his chest rolled ~15 deg, so
        // the cape's backward hang pointed out past his far side and the sheet lay on the floor beside him as a strip, which from the
        // battle camera reads as a panel standing up (real build 49351232358 death-2, L454). 0 = off.
        public float UnderAlong = 0f;
        // > 0: the outer strands of a sheet curve forward round the sides, by this share of a bone's length per bone at the edge and
        // the hem (falling off with the square of the place across the shoulders and towards the collar), only while he stands (the
        // GravityFrom/GravityFull height). A flat sheet seen from the side is an edge: Leofric's cape read as a thin twisted strip in the
        // thrusts (build 49351232358 attack-0, hit; L454); main's old cape wrapped his sides. Near the collar or in a kneel the wrap
        // pushed the cloth into his arms and legs (cape_legs tent 1.9, Hit_Kneel 71 vertex-frames). 0 = off.
        public float Wrap = 0f;
        // > 0: with Wrap, the middle strands of a sheet stand back off him by this share of a bone's length per bone at the hem (the
        // same fall-off, reversed), so the sheet curves round him without its edges going further into his legs. Wrap 0.3 alone still
        // showed Leofric's cape edge-on in the thrust wind-up (real build 50227159742 attack-0) and Wrap 0.45 put it in his legs in
        // Defeat_Slump; Bow 0.24 with Wrap 0.3 balances (the mean offset across his seven strands is about zero, so the cape leans out
        // no further) and took cape_legs to 0 vertex-frames (L454). 0 = off.
        public float Bow = 0f;
        // Cloth gradient (owner's cape spec, 2026-12-13; CAPE_STANDARD.md 5): > 0 = the stiffness / drag at the LAST joint of each
        // chain, Stiffness / Drag at its first, in a straight line by the joint's place down the chain. A cape is firm under the collar
        // and loose at the hem, so the hem trails a run and swings while the shoulders hold. 0 = one value for every joint (as before).
        public float StiffnessTip = 0f, DragTip = 0f;
        // > 0: the hero's tail (chain sb_30, its bones in order) is a row of capsules for this chain, TailR (m) at the root narrowing to
        // TailTaper of it at the tip. The tail group then runs before this one, so the cloth meets this frame's tail. A tail rooted under
        // a cape swung and rose straight through it (Vorgrim rebuild: run, strike, slump; 2026-12-13). 0 = off.
        public float TailR = 0f;
        // > 0: the most holder travel (m/s) that Carry passes into the cloth (Godot cape package's max_horizontal_pull: "cape sticks
        // straight out like a board during dashes"). A 6-12 m/s battle run-in streamed a cape out flat behind the hero; capped,
        // the cloth trails at an angle and still hangs. Turns are carried in full. 0 = off.
        public float MaxPull = 0f;
        // > 0: hem flutter (owner's Godot cape package, flutter only, no world wind): a vertical sine on each joint, Flutter x
        // (0.2 + 0.05 x the holder's speed in m/s) of gravity, growing with the square of the joint's place down its chain, at
        // FlutterHz with a phase per chain and down the chain, so the hem ripples across and more in a run. 0 = off.
        public float Flutter = 0f;
        public const float FlutterHz = 7.5f;
        public const float TailTaper = 0.4f;
        public const float UnderCos = 0.5f, UnderExit = 0.3f, UnderHeight = 0.35f, UnderBand = 0.1f;
    }

    public static class SpringRigs
    {
        public static readonly Dictionary<string, SpringRig> ById = new Dictionary<string, SpringRig>
        {
            // Ansel v2 (2026-12-18): the censer swings on one Chain bone from its ring under the left fist; a loose pendulum so it hangs
            // under the fist when the arm is forward and lies down in Death01. JointRadius = the pot's half width
            ["ansel:chain"] = new SpringRig { Stiffness = 0.3f, Drag = 0.3f, Gravity = 0.6f, JointRadius = 0.08f, MaxAngle = 110f, LowHang = 1f },
            // Ansel's floor-length robe (owner decision ansel-long-robe, 2026-12-22; blenderforge/robe_long_ansel.py): the gown recipe of
            // GEAR_PHYSICS.md, 8 Skirt chains in a full ring held outside the legs (his boots are 10-14 cm round the calf bone)
            // Softer and heavier than the gown recipe (2.6 / 1): in the BigHit kneel the front stood level over the knees like a tray and
            // showed the cut thigh under it; at 1.6 / 2 it falls to the floor all the way round (gear_sim low_f/low_l, build 4 review, L527).
            // LowHang: on Low (no steps) the stored ring stood out level in the kneel with both shins under it; hanging, it drapes there too.
            // FloorRoll and JointRadius 0.03 (14 chains: one at the front centre, one under each stole column, robe_long_ansel.py): kneeling and lying, the hem between two chains went up to 8 cm
            // under the ground; now none of it goes more than 5 mm under, and the gold band never under, flat or folded in, in any clip on High or Low
            // (hem_floor.mjs, L528). On Low a FloorRoll bone that would go into the floor lies out along its chain's own direction (SpringSolver).
            ["ansel:skirt"] = new SpringRig { Stiffness = 1.6f, Drag = 0.6f, Gravity = 2f, JointRadius = 0.03f, MaxAngle = 50f, HoldThighR = 0.12f, HoldCalfR = 0.11f, Inertia = 0.5f, LowHang = 1f, FloorRoll = 1f, LayBelow = 0.72f },
            // Dorian v2 (2026-12-18): the anchor on a 5-bone chain below the rope grip in his right fist (the defaults held it stiff
            // off the lying hand in Death01)
            ["dorian:chain"] = new SpringRig { Stiffness = 0.8f, Drag = 0.5f, Gravity = 1.0f, JointRadius = 0.025f, MaxAngle = 60f, Inertia = 0.8f, LowHang = 1f },
            // Ambrose v2 (2026-12-18): the hook (sb_65) and the key ring at the front of his belt (sb_64) share the chain kind. The defaults
            // flung the ring out level at the hip and a loose pendulum swung it over his chest (real builds 50426004080, 50434836797):
            // stiff, damped, no world inertia and a 20-degree swing limit, so the ring stays on the belt; the hook follows its keyed aims
            ["ambrose:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.3f, JointRadius = 0.03f, MaxAngle = 35f, FloorBand = 0.05f, ThighR = 0.13f, CalfR = 0.12f, Sheet = 0.5f, Inertia = 0.5f },
            ["ambrose:chain"] = new SpringRig { Stiffness = 3.0f, Drag = 0.6f, Gravity = 0.3f, JointRadius = 0.025f, MaxAngle = 20f },
            // Ysolde v2 (2026-12-18): the whip chain on 12 bones from the right handle's ring, and since 2026-12-21 a second, shorter one on 7 bones (sb_65) from the left (one anchor each: the solver has
            // no two-ended chain); Mask 716 = Torso|Hips|Thighs|Calves|Ground so it slides off her legs and torso. Moves keyed by gear-physics
            ["ysolde:chain"] = new SpringRig { Stiffness = 0.5f, Drag = 0.5f, Gravity = 0.6f, JointRadius = 0.02f, MaxAngle = 75f, FloorBand = 0.05f, LieHeight = 0.2f, GravityFrom = 0.5f, GravityFull = 0.7f, GravityLie = 0.3f, FloorGrip = 0.5f, Mask = 716, Inertia = 0.8f, LowHang = 1f },
            // pilot (2026-11-28): thigh and calf capsules only, at the pilot's radii
            ["jasper"] = new SpringRig { Stiffness = 1.5f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.03f, ThighR = 0.09f, CalfR = 0.07f, Mask = 192, Inertia = 0.5f },
            // Holt's coal pot (hang_piece.mjs, 2026-12-11): hangs from his fist on sb_64_0..2 and stays upright whatever the arm does.
            // Gravity about twice the real pull so it settles between blows; JointRadius is the pot's own half-width (it rests on the
            // floor and slides off his head, trunk and legs, and never swings past 60 degrees, so the coals stay in; Mask = head, neck, torso, hips, forearms, legs, ground).
            ["holt:chain"] = new SpringRig { HangItem = 1f, MaxAngle = 60f, Stiffness = 0.1f, Drag = 0.12f, Gravity = 0.35f, JointRadius = 0.22f, ThighR = 0.23f, CalfR = 0.16f, Inflate = 0.10f, Mask = 751, Inertia = 0.4f },
            // Augustin's separate-parts cape (blenderforge/accessory_attach.py, 5 chains x 4 from spine_03, cape kind sb_20..24):
            // the cape kind's settings (ground + FloorBand, L043; colliders from BodyColliderData) plus a hip sphere that keeps
            // the cloth over his tail and seat. 2026-12-22: gravity once he lies (GravityLie): at 0 it reared up like a tent at the end of
            // Defeat_Slump; it now lies on him. 2026-12-23: and while he stands (GravityFrom 1.1 / GravityFull 1.45, chain root height; Sword_Idle
            // 1.28-1.31, kneels and lunges 0.86-0.99 get none): with no standing gravity his forward-leaning battle idle stood it 31 degrees back
            // (hem ~45), now 13. That needed his tail shortened first (spring_rig.py augustin): with the long tail a hanging cape let it show
            // through in the walk, kneel and ult (tail-through-cape frames 214 against 51). cape_legs: Hit_Kneel 322 -> 0 vertex-frames
            // LowHang (L474): on Low the cape kept its modelled flare and stood out behind him like a blade in the battle idle (real build
            // 51337300844); it now hangs as on High (gear_sim --low, gear-system/augustin; High GIFs byte-identical).
            ["augustin:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 2f, GravityFrom = 1.1f, GravityFull = 1.45f, GravityLie = 0.7f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.15f, Inertia = 0.8f, LowHang = 1f },
            // his tail (fused into the body, shortened to a quarter by blenderforge/tail_shrink.py; the part below 0.85 m on chain 30, spring_rig.py): rigid on the pelvis it stood up
            // over his back as a loop at the end of Defeat_Slump. Stiff so it moves as it did standing; LieGravity (judged on the chain's
            // root-to-tip direction) lays it down once he lies face down
            ["augustin:tail"] = new SpringRig { Stiffness = 8f, Drag = 0.7f, Gravity = 0f, LieGravity = 16f, JointRadius = 0.04f, MaxAngle = 0f, Inertia = 0.3f },
            // Ashmira (parts build): cape on sb_20..24 (accessory_attach.py); no tail (2026-12-05: her portrait shows none, three real-build tail rounds failed)
            // CalfR: her calf came through the hem in Hit_Chest (4.9 cm, run 48713050888); cape_sim.mjs: 0 at 0.14, and the swing limit changes nothing
            // her own moves (RisingCut, Pyre, run 48791632652): the back leg came through, up to 38 cm. At 12 degrees the swing limit held the cape in the leg's way
            // (Inertia: main's world-inertia setting for capes, GEAR_PHYSICS.md 5, kept as on main)
            // 2026-12-24 rebuild: a longer cloak that hangs closer to her slimmer legs, so the leg colliders are her measured girth plus the cloth's clearance
            // Ashmira's long hair (owner, 2027-01-01): six locks sb_40..45 on Head, five joints each (hand/ashmira/hair_long.py), two on her chest and four
            // over her cloak. It meets her head, neck and torso (Mask 7) with a thin joint and colliders 3.7 cm smaller than measured, which count the hair
            // itself at the head and meet the front locks at rest. LowHang: on Low it hangs from a bowed head instead of standing off it like a board
            ["ashmira:hair"] = new SpringRig { Stiffness = 1.8f, Drag = 0.45f, Gravity = 0.8f, LowHang = 0.6f, JointRadius = 0.006f, MaxAngle = 20f, Inflate = -0.037f, Inertia = 0.7f, Mask = 7 },
            ["ashmira:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 25f, Inflate = 0.045f, FloorBand = 0.05f, HipR = 0.12f, CalfR = 0.13f, ThighR = 0.105f, Inertia = 0.8f },
            // Juno (regenerated from her card, 2026-12-05): a built robe skirt on Skirt-kind chains sb_0..7 (accessory_attach --skirt,
            // two-layer ring, 50-degree front opening as on her card) over slim leggings and knee boots; Azura's skirt numbers with
            // the skirt is wider toward the hem (second real build 47591744519: her calf showed through the back standing and a leg
            // came through in the casts), so the legs push it with near-real radii (0.10 / 0.09; 2.0 cm clear at rest)
            ["juno:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 30f, Inflate = 0.03f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f },
            // Morwenna (rebuilt from her card, 2026-12-11): a feather skirt built like Juno's, closed all round
            ["morwenna:skirt"] = new SpringRig { Stiffness = 2.4f, Drag = 0.55f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 30f, Inflate = 0.01f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.09f },
            // Gloam's tabard panels (front and back, cape kind, FloorBand): his knee pads and wrapped boots stand well out of the
            // measured thigh/calf girth, and a heavy stride swings the knee further than a cape's 12-degree limit lets the panel follow
            // Aveline's wings (MODEL_STANDARD rule 3, owner 2026-12-01): three wing pieces on soft-wing chains sb_35..37 from
            // spine_03 (physics_rig.py "wing"). The soft-wing kind collides with the head, torso and arms; a 20-degree swing
            // limit keeps a torso twist (Run, Sword_Attack) from carrying a wing across her face.
            ["aveline:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, Inertia = 0.4f },
            // Ulfgar's cape over full plate (owner 2026-12-04: "why is his cape passing into his back armor?"): the back plate stands
            // ~2.3 cm proud of his measured chest girth: the mesh sits 2 cm off it (blenderforge/cape_clear.py) and the chains keep
            // 0.5 cm more off every body collider than the cape kind (0.065 put sb_22_1 inside the spine collider at rest)
            // Ulfgar (2026-12-21, L454): the fourth spring sheet cape, on the open-helm model (#116), replaces the kit cape above: Leofric's recipe
            // (cape_sheet --nt 31 for his budget, --clear 0.05 for his wider chest; cape_hang --keep 0.5, cape_shape, cape_blend, cape_patch --size 16) and settings; muted storm
            // teal, the owner's choice (decisions/ulfgar-cape-storm-teal; cape_patch --albedo 50,80,78).
            // LowHang on the four sheet capes (Ulfgar, Leofric, Pyrrhus, Stormbearer; L474): on Low they kept their modelled flare and stood out
            // behind the heroes in the battle idle, jog and ults. Stormbearer 0.8: at 1 his cape went 4.8 cm into his leg in the jog (now 2.2).
            ["ulfgar:cape"] = new SpringRig { Stiffness = 2.4f, StiffnessTip = 0.8f, Inflate = 0.09f, MaxPull = 3f, Drag = 0.4f, DragTip = 0.55f, Gravity = 2f, JointRadius = 0.025f, MaxAngle = 24f, FloorBand = 0.05f, GravityFrom = 1.1f, GravityFull = 1.2f, GravityLie = 0.55f, Inertia = 0.5f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f, UnderAlong = 1f, Wrap = 0.3f, Bow = 0f, LowHang = 1f },
            ["gloam:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 35f, Inflate = 0.045f, FloorBand = 0.05f, ThighR = 0.13f, CalfR = 0.15f, Inertia = 0.5f },
            // Ilsabet (route (b) rebuild, regen worker A, 2026-12-11): hip cloth panels and comet flail
            ["ilsabet:skirt"] = new SpringRig { Stiffness = 5.0f, Drag = 0.65f, Gravity = 0.3f, JointRadius = 0.025f, MaxAngle = 14f, Inflate = 0.015f, FloorBand = 0.05f, ThighR = 0.087f, CalfR = 0.11f },   // red hip cloth, a front and a back panel on 3 x 4 chains each (regen-a 2026-12-11): stiff and damped with a 14-degree limit, or it flew up and crumpled in MeteorRing's spin; legs at 0.087 / 0.11 (her thigh measures 0.076; at 0.095 sb_2_1 started 0.7 cm inside it) keep the back panel out of the rear leg when she walks
            ["ilsabet:chain"] = new SpringRig { Stiffness = 0.3f, Drag = 0.3f, Gravity = 0.5f, JointRadius = 0.07f, MaxAngle = 60f, Mask = 719 },   // comet flail: chain and 16 cm ball on 4 bones from the handle tip; Mask 719 = head, neck, torso, hips, thighs, calves, ground (the chain default left out head and torso: the ball went through her face and chest, L394)
            // Bastian's flail (card match 2026-12-18, flail_chain.py --anchor hand_l): links and ball hang from his LEFT fist on Chain sb_64,
            // the settings of L354: almost no pull to the rest pose, real gravity, the ball's radius, floor friction (FloorGrip is opt-in, SpringTests 6i: without it the ball slid ~52 cm from his still, lying hand in
            // Death and Defeat; gear_sim --carry slide_cm 54/52 -> 13/6 at 0.8, frames checked). Mask 712 = hips, thighs, calves, ground.
            ["bastian:chain"] = new SpringRig { Stiffness = 0.05f, Drag = 0.2f, Gravity = 3f, JointRadius = 0.08f, Mask = 712, FloorGrip = 0.8f, Inertia = 0.8f, LowHang = 1f },
            // Ysabeau's 2 m fan wings (one piece, a soft-wing chain per side from spine_03, physics_rig.py "wing" box + split_x):
            // a 20-degree swing limit keeps a torso twist from carrying a wing over her head, FloorBand lays them on the floor when she lies
            // FloorBand 0.25 (was 0.05; owner must-fix 2026-12-02 "her wing props up when she lies down"): lying on her back the
            // wing roots sit ~15 cm up on her shoulder blades, above a 5 cm band, so the floor pushed the wings up into a prop
            // instead of laying them flat. Her wing joints stay 0.7 m or more above the floor in every standing and kneeling clip (lowest: Sword_Attack 0.72 m).
            ["ysabeau:softwings"] = new SpringRig { Stiffness = 9.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f, Inertia = 0.4f, Under = 1f, LayFlat = 1f, Segments = 1f, StrikeFold = 0f, StrikeFoldDeg = 15f, Sweep = 0f, Lift = 0f, StrikeZig = 1f, Square = 0.3f, Plumb = 1f, Cupped = 1f, StrikeGather = 0.5f, ArmYield = 50f, YieldMargin = 0.03f, BladeX = -0.037f, BladeY = 0.222f, BladeZ = 0.797f, LieSpread = 0.03f, MenuPose = 1f, MenuSquare = 1f, MenuSweep = -25f, MenuRoll = 25f, MenuLift = 0f, MenuLowRib = 29f },   // ArmYield instead of the strike fold, LieSpread instead of the lying fold (L367 pass 18);   // Under: one wing stood 22 cm up off the floor on her back (cape system Under, CAPE_SYSTEM.md); LayFlat (on her back only, via Under): the floor rule folded each fan edge-on into a plank (L363); Segments + Stiffness 9: a half-fan swung through her raised sword arm and crossed its neighbour in Sword_Attack 4; the bone as a segment meets the arm (L365); since L367 pass 8 each wing is 4 rib chains (sb_35..38, sb_70..73, blenderforge/ysabeau_fan.py), so StrikeFold closes it like a hand fan The strike fold aims down her back 15 degrees a side (L367 pass 9: 35 in her fan plane stood out as an X of rods); a strike zig-zags the closed ribs into a bundle at her shoulder blades (pass 10). Standing (L367 pass 13): each fan now grows from its own shoulder blade (roots 7 cm up, 10 cm out, 2 cm back; ribs 77 -> 58 cm; rolled 30 degrees up in its own plane, blenderforge/ysabeau_wingroots.py), so Lift 25 stands it upright (the fan's own plane leans 31 degrees) and Sweep 10 keeps it behind her arms: both fans open up and out like her card's from the front, the gallery and behind, with 0 arm/sword-through-wing frames over 15 clips counted from the game's first pose (bind); Lift 20-30 with Sweep 10-15 all give 0, Lift 35 or Sweep 0 give 3 in the jog. Pass 15: Sweep 10 on top of the fan's own 21 degrees left the far fan edge-on from the hero screen and the clip camera (az 55, el 33; real build 50565610424), so the model now turns each fan to face straight back (both in one plane, roots 5 cm off her back, 50 degrees of roll) and Sweep is 0; Lift 20-30 with Sweep 0-5 all give 0 crossing frames. The old roots (one point mid-back) needed Sweep 60 / Lift 40, which put both fans on one side (and 22 crossing frames from the bind pose, not the 0 the idle-first preview counted). Pass 16 (L367): Square 0.7 + Plumb 1 hold the open fans square behind the way she faces and upright instead of following her chest (turned 44 degrees and leant 26 in Sword_Idle): the share of each fan's face seen from the hero screen 0.3 -> 0.8, from the front battle camera 0.5 -> 0.6, from the back one 0.97 -> 0.6 (Idle_Loop 0.75 / 0.55 / 0.7 -> 0.87 / 0.5 / 0.5); Lift 25 -> 16 stands them plumb (25 left them tipped 9 degrees back, which hid them from the back camera). Pass 17 (real build 50573054358: the plumb, squared flat fans stood beside her head like ears and were one pale wedge from the battle side): the wings are rebuilt wide and pleated (blenderforge/ysabeau_wingbuild.py, ribs 60-84 cm swept back 45/25/45/25 degrees), so Lift 0 and Square 0.3 (0.45 crossed her arm in the run), Cupped (their fold plane is her back's), and StrikeFold 0.2 with StrikeGather 0.5 (0.26 crossed her forearm for one frame): the fan closes on its top rib, then stows, instead of vanishing in 0.1 s
            ["ysabeau:hair"] = new SpringRig { Stiffness = 2.5f, Drag = 0.5f, Gravity = 0.1f, JointRadius = 0.02f, MaxAngle = 35f, Inertia = 0.8f },   // her card's long hair, no cap (owner decision ysabeau-hair 2026-12-18): 4 locks sb_40..43 on Head, blenderforge/ysabeau_hair.py, the Hair defaults
            ["edda:hair"] = new SpringRig { Stiffness = 2.5f, Drag = 0.5f, Gravity = 0.1f, JointRadius = 0.012f, MaxAngle = 35f, Inertia = 0.8f },   // her one thick braid (sb_40 on Head, blenderforge/hand/edda): the Hair defaults, joints closer to her backplate
            // Astrid's glider wings (remodel wave R1, 2026-12-04): one generated piece seated on her back, a soft-wing chain per
            // side like Ysabeau's (physics_rig.py "wing" split_x); fused to her back and arms they smeared through her body in
            // stage 14's Sword_Attack. Same 20-degree limit and floor band
            ["astrid:softwings"] = new SpringRig { Stiffness = 3.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.05f },
            // Talvo's long dragon tail (the rig's tail_01..06 as Tail chain sb_30): the tail rests along the floor, so
            // the plain ground pushed its joints up into a bunch; FloorBand lays them flat on the floor as capes (L043), a 30-degree
            // swing limit and a stiffer pull keep a heavy tail from whipping, the thighs and calves push it off the legs
            ["talvo:tail"] = new SpringRig { Stiffness = 3.0f, Drag = 0.45f, Gravity = 0f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = 0.05f, Inertia = 0.5f },
            // Stiff capes (GEAR_PHYSICS.md 2): with gravity 0 a cape keeps the spine's lean and stands out like a board in the idle.
            // Upright-only gravity lets it hang while the hero stands and switches off in kneels, lunges, slumps and lying, where
            // gravity draped capes into the legs; the shipped colliders stay (wide ones tented the cape, L254). Picked per hero by
            // cape_legs.mjs (cloth in the legs and tent no worse than the shipped settings in any clip): these nine pass; the eight
            // long white kit capes (aurelia clemence hilde ilsabet imogen kaija ottavia sprig) got more cloth in the legs, so stay off.
            ["aldric:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["bastian:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            ["tallow:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            // The spring sheet cape (CAPE_STANDARD.md; owner chose it over Unity Cloth 2026-12-14): Leofric first. Hang (drapes off a pitched
            // back), Sheet (strands stay together), Segments (whole bones collide), Under (lies on it face up), GravityLie 0.55 (settles onto
            // his back face down), stiffness 2.4 -> 0.8 and 9 cm Inflate (out of his legs in Hit_Kneel and Defeat_Slump, L319). Flutter off:
            // a phase per strand fanned the hem into ribbons in strikes (owner review 2026-12-14). Other heroes follow the CAPE_STANDARD 7 rollout.
            // Inertia 0.5 (was 0.8): a knock-back carried 80% of the cloth's world place, so his body ran into it and the hem stood up to his
            // waist as a stiff flap in the hit (real build 50227159742; L454).
            // Gravity 2 over a higher upright band (1.1-1.2 m, was 1 over 0.98-1.08; owner fix-first list 2026-12-19): at 1 the thrust's
            // lunge streamed the cape out level behind him as a flag with a pointed tip (attack-1) and the hit flipped the hem up into
            // points; at 2 the hem hangs at its idle height in both (gear_shots attack-1 tips 0.61 -> 0.53 m). The band ends the pull
            // sooner as he crouches, so Hit_Kneel and Defeat_Slump keep the cloth out of his legs (cape_legs n 0, tent 1.68, was 1.73;
            // at 0.98-1.08 Gravity 2 spread the slump to 1.79). The mesh carries the rest (blenderforge cape_shape.py, cape_blend.py).
            // Bow 0 (was 0.24; owner "GO + fix side hang later" 2026-12-20, L454): Bow stood the middle strands back off him while Wrap
            // brought the edges in, so from the side the cape hung as a narrow wedge well off his back (real build 50595130776, hit). The
            // built slope is now 30% of what it was (blenderforge cape_hang.py --keep 0.3: the hem 28 cm nearer his back at rest), which
            // keeps attack-1 out of his legs without Bow (cape_legs n 0, tent 1.57, idleBack 38.8 -> 34.1 cm). Less Inflate would hang it
            // closer still but put the cloth in his legs (0.06: n 66).
            ["leofric:cape"] = new SpringRig { Stiffness = 2.4f, StiffnessTip = 0.8f, Inflate = 0.09f, MaxPull = 3f, Drag = 0.4f, DragTip = 0.55f, Gravity = 2f, JointRadius = 0.025f, MaxAngle = 24f, FloorBand = 0.05f, GravityFrom = 1.1f, GravityFull = 1.2f, GravityLie = 0.55f, Inertia = 0.5f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f, UnderAlong = 1f, Wrap = 0.3f, Bow = 0f, LowHang = 1f },
            // the long back drape under her wings (4 x 3, waist length, in front of the wing roots; owner "longer capelet" 2026-12-20). Gravity
            // always on: she fights in a crouch (root 0.87 m), where upright-only gravity left the drape standing straight out behind
            // her like a shelf (real build 50811856094 turntable). Inflate 0.05 keeps it off her legs in Defeat_Slump (0.03: n 426).
            ["nyssa:cape"] = new SpringRig { Stiffness = 2.4f, StiffnessTip = 1.2f, Drag = 0.5f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 45f, Inflate = 0.05f, FloorBand = 0.05f, Inertia = 0.5f, MaxPull = 3f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f },
            ["nocturne:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 12f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            // Pyrrhus (2026-12-20, L454): the second spring sheet cape. His kit cape (6 strands x 4 wrapped round his ribs) read as a board
            // from behind and a flag in run-2 (motion tour 127ba24e); blenderforge cape_sheet.py --nt 36 + cape_hang --keep 0.4 + cape_shape/blend/patch
            // build him Leofric's sheet on the same kit skeleton, so he takes Leofric's settings as they are (cape_legs n 40 -> 0, tent 1.57).
            // Keep 0.4, not 0.3: his armour's spine collider is wider, and 0.3 put sb_23_1 0.7 cm inside it at rest (PhysicsTests); --nt 36
            // (36 rows, not 40) lets band-decimate reach his budget (31003 -> 23725; at 40 it stopped 115 triangles over and skipped him).
            // Colour: the card's dark charcoal-brown (cape_patch --albedo 66,44,36; owner decisions/pyrrhus-cape-dark), not the kit's red.
            ["pyrrhus:cape"] = new SpringRig { Stiffness = 2.4f, StiffnessTip = 0.8f, Inflate = 0.09f, MaxPull = 3f, Drag = 0.4f, DragTip = 0.55f, Gravity = 2f, JointRadius = 0.025f, MaxAngle = 24f, FloorBand = 0.05f, GravityFrom = 1.1f, GravityFull = 1.2f, GravityLie = 0.55f, Inertia = 0.5f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f, UnderAlong = 1f, Wrap = 0.3f, Bow = 0f, LowHang = 1f },
            // Stormbearer (2026-12-20, L454): the third spring sheet cape, Leofric's recipe (cape_sheet, cape_hang --keep 0.4, cape_shape,
            // cape_blend, cape_patch) and settings; his card shows no cape, so the owner chose a storm grey-blue (decisions/stormbearer-cape-
            // grey-blue; cape_patch --albedo 70,80,90). cape_legs n 47 -> 0, tent 1.53.
            ["stormbearer:cape"] = new SpringRig { Stiffness = 2.4f, StiffnessTip = 0.8f, Inflate = 0.09f, MaxPull = 3f, Drag = 0.4f, DragTip = 0.55f, Gravity = 2f, JointRadius = 0.025f, MaxAngle = 24f, FloorBand = 0.05f, GravityFrom = 1.1f, GravityFull = 1.2f, GravityLie = 0.55f, Inertia = 0.5f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f, UnderAlong = 1f, Wrap = 0.3f, Bow = 0f, LowHang = 0.8f },
            ["wick:cape"] = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 16f, Inflate = 0.045f, FloorBand = 0.05f, GravityFrom = 0.98f, GravityFull = 1.08f, Inertia = 0.8f },
            // Vorgrim's tail curls up off the floor at rest (L251): plain ground while he stands, the floor rule for the whole
            // chain once its root is under 10 cm (he lies; standing, crouching and kneeling keep the root at 17 cm or more)
            // Vorgrim's cape (rebuild 2026-12-13: 6 strands x 5 bones; no slit since L518, his tail hangs under it): CAPE_STANDARD heavy wool, a little
            // stiffer (1.8 -> 0.8, D 0.5 -> 0.6, G 1.2, MaxPull 3), and his tail as capsules (TailR) so the cloth meets it instead of the tail
            // lying across the cape (cape_measure: Hit_Kneel deepest bone in a collider 0.4 -> 0 cm). Ported as parked on c4f5eb55; open faults L511.
            ["vorgrim:cape"] = new SpringRig { Stiffness = 1.8f, StiffnessTip = 0.8f, Drag = 0.5f, DragTip = 0.6f, Gravity = 1.2f, JointRadius = 0.03f, MaxAngle = 24f, Inflate = 0.045f, FloorBand = 0.06f, Inertia = 0.8f, Hang = 1f, Sheet = 1f, Segments = 1f, Under = 1f, TailR = 0.09f, MaxPull = 3f, LowHang = 0.55f },
            ["vorgrim:tail"] = new SpringRig { Stiffness = 4.0f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.06f, MaxAngle = 20f, FloorBand = 0.05f, LieHeight = 0.1f, LieGravity = 3f, Inertia = 0.5f },
            // Nettle's fox tail (accessory_attach Tail chain sb_30) stood straight up while he lay face down in Defeat_Slump (real builds
            // 47583930489, 47599263881): he is ground-clamped, so his tail root lies at about 0.30 m. The whole-chain floor rule then took
            // it through his hips to the floor under him (48711440594). Now a little gravity comes back while he lies (GravityLie; a fifth
            // of Gravity, never on while he stands: GravityFrom is out of reach) and the tail settles on his legs. 10 cm thighs and calves
            // carry it; FloorBand keeps it from flipping between his legs and the floor as he falls on his back (Death01). Vorgrim's
            // stiffer pull and 30-degree limit keep the kneel calm.
            ["nettle:tail"] = new SpringRig { Stiffness = 4.0f, Drag = 0.5f, Gravity = 6f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = 0.05f, ThighR = 0.10f, CalfR = 0.10f, GravityFrom = 5f, GravityFull = 6f, GravityLie = 0.34f, Inertia = 0.6f },
        };

        // Hell's Puzzle's 3-link hang chain (ChainKinds.PuzzleChain, any holder): the chain kind's motion, but each joint
        // as wide as the 21 cm box (circumradius 10.5 cm, owner decision 2026-11-29), so the whole pendant rests outside
        // the thigh instead of only its links (HELLS_PUZZLE.md 4 suggested 0.07 for the 15 cm box: scaled by 1.4).
        public static readonly SpringRig HellsPuzzle = new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 0.2f, JointRadius = 0.10f, MaxAngle = 40f };

        // Settings for one chain kind of one hero.
        public static SpringRig Of(string heroId, ChainKind kind)
        {
            if (heroId != null && ById.TryGetValue(heroId + ":" + ChainKinds.Name(kind), out var k)) return k;
            if (heroId != null && ById.TryGetValue(heroId, out var r)) return r;
            return ChainKinds.Defaults(kind);
        }

        public static SpringRig Of(string heroId) => Of(heroId, ChainKind.Skirt);

        // True when the hero has any entry (tests: every entry belongs to a spring-rigged hero).
        public static bool Has(string heroId)
        {
            foreach (var key in ById.Keys) if (key == heroId || key.StartsWith(heroId + ":")) return true;
            return false;
        }

        public static string HeroOf(string key) { int i = key.IndexOf(':'); return i < 0 ? key : key.Substring(0, i); }
    }
}
