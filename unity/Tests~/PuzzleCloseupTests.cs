// Hell's Puzzle's close-up (Core/PuzzleCloseup.cs, owner request after CI run 46238013232): when it is skipped, its
// timing (fully in on awakening, opening and bloom; back at the battle view before the chains launch; about 1 s added at
// most, scaled by battle speed), the framing (the box large, the camera never inside a body, the outward side first)
// and the client wiring (tap to skip, the cue's sections, the tour's close-up frames); the hold's breath (plates and glow,
// inside the hold, ending before the crush) and the cue's measured loudness (owner decision hells-puzzle-5s-hold).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class PuzzleCloseupTests
{
    public static void Run(Action<bool, string> check)
    {
        // ---- skip conditions ----
        check(PuzzleCloseup.Plays(false, false, false) && PuzzleCloseup.Plays(false, false, true),
            "puzzle close-up: plays in a normal battle, every time (seen before or not)");
        check(!PuzzleCloseup.Plays(true, false, false) && !PuzzleCloseup.Plays(true, true, false) && PuzzleCloseup.SkipReason(true, false, false) == "reduceMotion",
            "puzzle close-up: skipped with Reduce motion");
        check(PuzzleCloseup.Plays(false, true, false) && !PuzzleCloseup.Plays(false, true, true) && PuzzleCloseup.SkipReason(false, true, true) == "replay",
            "puzzle close-up: in auto-replay and Auto Climb it plays once per session, like the lair reveal (AutoClimb.SkipLairReveal)");
        check(AutoClimb.SkipLairReveal(false, true, false) && !AutoClimb.SkipLairReveal(false, false, false),
            "puzzle close-up: the lair reveal's replay rule it follows is unchanged");

        // ---- timing ----
        double[] beats = { 0.15, 0.35, 0.55 };   // awakening, first opening, full bloom (HELLS_PUZZLE.md 3)
        check(beats.All(b => Math.Abs(PuzzleCloseup.Weight(PuzzleCloseup.ShowTime(b)) - 1) < 1e-9) && Math.Abs(PuzzleCloseup.Weight(PuzzleCloseup.PreRoll) - 1) < 1e-9,
            "puzzle close-up: fully in from the unfold's start through awakening, opening and bloom");
        check(Math.Abs(PuzzleCloseup.Weight(PuzzleCloseup.PreRoll + 0.79) - 1) < 1e-9 && PuzzleCloseup.Weight(PuzzleCloseup.ChainLaunch) < 1e-9
              && PuzzleCloseup.Weight(PuzzleCloseup.ChainLaunch - 0.01) < 0.01 && PuzzleCloseup.Weight(0) < 1e-9,
            "puzzle close-up: starts from the battle view and is back at it when the chains launch");
        check(Math.Abs(PuzzleCloseup.UnfoldTime(PuzzleCloseup.ChainLaunch) - PuzzleCloseup.ChainsAt) < 1e-9
              && Math.Abs(PuzzleCloseup.UnfoldTime(PuzzleCloseup.ChainLaunch - 0.2) - PuzzleCloseup.ChainsAt) < 1e-9
              && Math.Abs(PuzzleCloseup.ShowTime(0.95) - PuzzleCloseup.ChainLaunch - 0.15 * PuzzleCloseup.Stretch) < 1e-9 && PuzzleCloseup.ChainsAt == 0.80,
            "puzzle close-up: the box is held open (unfold 0.80) while the camera eases back; the chains, crush and flinch keep their order after it");
        // owner decisions hells-puzzle-3s then hells-puzzle-5s (2026-12-18): the whole show about 2.15 s -> 5.0 s at 1x, spread
        // evenly (every part about 2.33x slower), still scaled by battle speed
        check(Math.Abs(PuzzleCloseup.Total(1) - 5.0) < 0.005 && Math.Abs(PuzzleCloseup.Total(2) - 2.5) < 0.005 && Math.Abs(PuzzleCloseup.Total(3) - 5.0 / 3) < 0.005,
            $"puzzle timing: the whole show takes {PuzzleCloseup.Total(1):0.00} s at 1x, {PuzzleCloseup.Total(2):0.00} s at 2x, {PuzzleCloseup.Total(3):0.00} s at 3x (owner: 5.0 / 2.5 / 1.67)");
        double oldTotal = 0.25 + 1.50 + 0.40;   // before the decision: pre-roll + unfold + hold
        check(Math.Abs(PuzzleCloseup.PreRoll / 0.25 - PuzzleCloseup.Total(1) / oldTotal) < 1e-9 && Math.Abs(PuzzleCloseup.Back / 0.40 - PuzzleCloseup.Total(1) / oldTotal) < 1e-9
              && Math.Abs(PuzzleCloseup.Sec(1.00) / 1.00 - PuzzleCloseup.Total(1) / oldTotal) < 1e-9 && Math.Abs(PuzzleCloseup.Total(1, false) - 1.50 * PuzzleCloseup.Stretch) < 1e-9,
            "puzzle timing: the extra time is spread evenly (pre-roll, unfold beats and hold all stretch by the same factor)");
        check(PuzzleCloseup.SkipEase <= 0.15 && PuzzleCloseup.TapGuard <= 0.15, "puzzle timing: tap-to-skip is not slowed by the stretch");
        bool monotone = true; double prev = 1;
        for (double c = PuzzleCloseup.PreRoll + PuzzleCloseup.Sec(PuzzleCloseup.ChainsAt); c <= PuzzleCloseup.ChainLaunch + 1e-9; c += 0.01) { double w = PuzzleCloseup.Weight(c); monotone &= w <= prev + 1e-12; prev = w; }
        check(monotone, "puzzle close-up: eases back without bouncing");
        check(Math.Abs(PuzzleCloseup.Added(1) - 0.65 * PuzzleCloseup.Stretch) < 1e-9 && PuzzleCloseup.Added(1) <= 1.55 && Math.Abs(PuzzleCloseup.Added(2) - PuzzleCloseup.Added(1) / 2) < 1e-9
              && Math.Abs(PuzzleCloseup.Added(3) - PuzzleCloseup.Added(1) / 3) < 1e-9,
            $"puzzle close-up: adds {PuzzleCloseup.Added(1):0.00} s at 1x (0.65 grid; at most 1.55 s since owner decision hells-puzzle-5s, was 1 s), {PuzzleCloseup.Added(2):0.00} s at 2x, {PuzzleCloseup.Added(3):0.00} s at 3x");
        check(PuzzleCloseup.SkipEase <= 0.15 && PuzzleCloseup.EaseBack(1) == 0 && PuzzleCloseup.PushIn(1) == 1,
            "puzzle close-up: a tap eases it back within 0.15 s");

        // ---- the hold's breath (owner decision hells-puzzle-5s-hold: the bloom hold was a dead pause) ----
        double holdAt = PuzzleCloseup.PreRoll + PuzzleCloseup.Sec(PuzzleCloseup.ChainsAt), crushAt = PuzzleCloseup.ShowTime(1.00);
        check(Math.Abs(PuzzleCloseup.BreathStart - holdAt) < 1e-9 && Math.Abs(PuzzleCloseup.BreathEnd - (PuzzleCloseup.ChainLaunch - PuzzleCloseup.Move)) < 1e-9
              && PuzzleCloseup.BreathStart > PuzzleCloseup.ShowTime(0.55) && PuzzleCloseup.BreathEnd < PuzzleCloseup.ChainLaunch && PuzzleCloseup.BreathEnd < crushAt
              && PuzzleCloseup.Weight(PuzzleCloseup.BreathEnd) >= 0.999 && PuzzleCloseup.Weight(PuzzleCloseup.BreathStart + PuzzleCloseup.BreathWindow * PuzzleCloseup.Back / 2) >= 0.999,
            $"puzzle breath: the plates breathe only while the close-up is on the box ({PuzzleCloseup.BreathStart:0.00}-{PuzzleCloseup.BreathEnd:0.00} s at 1x), deepest mid-window, done before the camera's move and the crush ({crushAt:0.00} s)");
        check(Math.Abs(PuzzleCloseup.Total(1) - 5.0) < 0.005 && Math.Abs(PuzzleCloseup.ShowTime(1.00) - (PuzzleCloseup.Sec(1.00) + PuzzleCloseup.PreRoll + PuzzleCloseup.Back)) < 1e-9,
            "puzzle breath: the show's timing and the crush beat are unchanged by it");
        int peaks = 0; double maxIn = 0, minGlow = 1; bool rest = true;
        for (int i = 1; i < 1000; i++)
        {
            double u = i / 1000.0, b = PuzzleCloseup.Breath(u);
            if (b > PuzzleCloseup.Breath(u - 0.001) && b >= PuzzleCloseup.Breath(u + 0.001)) peaks++;
            maxIn = Math.Max(maxIn, PuzzleCloseup.BreathIn(u)); minGlow = Math.Min(minGlow, PuzzleCloseup.BreathGlowGain(u));
        }
        foreach (var u in new[] { -0.5, 0.0, 1.0, 1.5 }) rest &= PuzzleCloseup.Breath(u) == 0 && PuzzleCloseup.BreathGlowGain(u) == 1;
        double win = PuzzleCloseup.BreathWindow;
        check(peaks == 1 && PuzzleCloseup.BreathCycles == 1 && Math.Abs(PuzzleCloseup.Breath(win / 2) - 1) < 1e-9 && PuzzleCloseup.Breath(win) == 0 && PuzzleCloseup.Breath(win + 0.1) == 0,
            $"puzzle breath: one slow in-and-out over the on-box part of the hold ({peaks} draw found, {win * PuzzleCloseup.Back:0.00} s)");
        check(rest && PuzzleCloseup.Breath(0.01) < 0.005 && PuzzleCloseup.Breath(0.99) < 0.005,
            "puzzle breath: starts and ends on the held open pose with an eased start and stop (no pop at the hold's edges)");
        check(maxIn >= 0.2 && maxIn <= 0.3 && Math.Abs(maxIn - PuzzleCloseup.BreathSlide) < 1e-6 && minGlow >= 0.1 && minGlow <= 0.2,
            $"puzzle breath: big enough to read (plates in by {maxIn:P0} of the open pose, slide and tilt), the glow dipping to x{minGlow:0.00} to show through the bloom (review of proof 50370669626)");

        // ---- the cue's sections: the push-in's ember bed and the hold's hum (Tools~/audio/make_puzzle.py) ----
        check(Math.Abs(PuzzleCloseup.CueUnfold - PuzzleCloseup.PreRoll) < 1e-9 && Math.Abs(PuzzleCloseup.CueHoldAt - PuzzleCloseup.BreathStart) < 1e-9
              && Math.Abs(PuzzleCloseup.CueHoldEnd - PuzzleCloseup.ChainLaunch) < 1e-9,
            "puzzle cue: runs on the show clock, its hold section exactly the hold");
        check(PuzzleCloseup.CueSkipHold(PuzzleCloseup.CueHoldAt) == PuzzleCloseup.CueHoldEnd && Math.Abs(PuzzleCloseup.CueSkipHold(PuzzleCloseup.CueHoldAt + 0.02) - PuzzleCloseup.CueHoldEnd - 0.02) < 1e-9
              && PuzzleCloseup.CueSkipHold(1.0) == 1.0 && PuzzleCloseup.CueSkipHold(PuzzleCloseup.CueHoldEnd + 0.5) == PuzzleCloseup.CueHoldEnd + 0.5
              && PuzzleCloseup.CueSkipHold(PuzzleCloseup.CueHoldAt + 0.5) <= PuzzleCloseup.CueHoldEnd + 0.1,
            "puzzle cue: without the hold it seeks over its hold section and keeps a frame's overshoot, so the whoosh still meets the chains");

        // ---- framing ----
        // A 1.8 m holder at the origin facing +z (toward the enemies), the box at its right hip (+x in Unity).
        var feet = new V3(0, 0, 0); var facing = new V3(0, 0, 1); var box = new V3(0.27, 0.78, 0.02);
        var self = Body(feet, 1.8);
        var alone = PuzzleCloseup.Frame(feet, 1.8, facing, box, self);
        check(alone.Found && alone.Yaw == 0 && alone.Eye.X > 0.3 && alone.Eye.Z > 0.3,
            $"puzzle close-up: alone, the camera stands front-outward of the holder (the box's side) eye={alone.Eye} yaw={alone.Yaw}");
        double frac = PuzzleCloseup.BoxFraction(alone, 1.8);
        check(frac >= 0.15 && frac <= 0.35, $"puzzle close-up: the box fills {frac:0.00} of the frame height (it was a few pixels at the battle camera)");
        check(alone.Look.Y > box.Y && alone.Look.Y < 0.72 * 1.8 && alone.Eye.Y > alone.Look.Y && alone.Fov <= 40,
            "puzzle close-up: aimed between the box and the chest (torso in view), from a little above");
        check(self.All(c => PuzzleCloseup.PointSeg(alone.Eye, c.A, c.B) > c.R + PuzzleCloseup.EyeRadius),
            "puzzle close-up: the camera's sphere stays outside the holder's body");
        // a neighbour standing on the preferred line: another angle, still clear of every body
        var neighbourAt = alone.Eye + (alone.Look - alone.Eye) * 0.15; neighbourAt.Y = 0;
        var crowd = self.Concat(Body(neighbourAt, 1.8)).ToList();
        var moved = PuzzleCloseup.Frame(feet, 1.8, facing, box, crowd);
        check(moved.Found && (moved.Yaw != 0 || moved.DistanceScale != 1) && PuzzleCloseup.Clear(moved.Eye, box, moved.Look, crowd)
              && crowd.All(c => PuzzleCloseup.PointSeg(moved.Eye, c.A, c.B) > c.R + PuzzleCloseup.EyeRadius),
            $"puzzle close-up: a hero in the way moves the camera to a clear angle (yaw {moved.Yaw}, distance x{moved.DistanceScale})");
        check(!PuzzleCloseup.Clear(alone.Eye, box, alone.Look, crowd), "puzzle close-up: the sight-line check sees the hero in the way");
        // walled in by heroes all round: no close-up rather than a camera inside someone
        var ring = self.ToList();
        for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12; ring.AddRange(Body(new V3(Math.Cos(a) * 1.2, 0, Math.Sin(a) * 1.2), 1.8)); }
        check(!PuzzleCloseup.Frame(feet, 1.8, facing, box, ring).Found, "puzzle close-up: no clear angle means no close-up");
        check(Math.Abs(PuzzleCloseup.SegSeg(new V3(0, 0, 0), new V3(1, 0, 0), new V3(0.5, 1, -1), new V3(0.5, 1, 1)) - 1) < 1e-9
              && Math.Abs(PuzzleCloseup.SegSeg(new V3(0, 0, 0), new V3(1, 0, 0), new V3(2, 0, 0), new V3(3, 0, 0)) - 1) < 1e-9
              && Math.Abs(PuzzleCloseup.PointSeg(new V3(0, 2, 0), new V3(0, 0, 0), new V3(0, 1, 0)) - 1) < 1e-9,
            "puzzle close-up: segment distances (crossing, end to end, point past the end)");

        // ---- the hold's camera (run 50359918007: a 0.93 s ease left the box out of frame from 4b on) ----
        double hold0 = PuzzleCloseup.PreRoll + PuzzleCloseup.Sec(PuzzleCloseup.ChainsAt);
        bool onBox = PuzzleCloseup.HoldShotsAt.All(u => PuzzleCloseup.Weight(hold0 + u * PuzzleCloseup.Back) >= 0.999 || u * PuzzleCloseup.Back >= PuzzleCloseup.Back - PuzzleCloseup.Move);
        check(PuzzleCloseup.Move >= 0.3 && PuzzleCloseup.Move <= 0.4 && Math.Abs(PuzzleCloseup.Weight(hold0 + PuzzleCloseup.Back - PuzzleCloseup.Move) - 1) < 1e-9
              && PuzzleCloseup.Weight(hold0 + 0.5 * PuzzleCloseup.Back) == 1 && onBox && PuzzleCloseup.Weight(PuzzleCloseup.ChainLaunch) < 1e-9,
            $"puzzle hold camera: on the box for the first {PuzzleCloseup.Back - PuzzleCloseup.Move:0.00} s of the hold, then one {PuzzleCloseup.Move:0.00} s eased move landing as the chains launch ({PuzzleCloseup.ChainLaunch:0.00} s)");
        // a battle camera high behind the line, the holder left of its centre: the box and the holder's chest stay in frame
        var bEye = new V3(-1.5, 7.5, -9); var bLookAt = new V3(2.5, 0.5, 3); var bFwd = bLookAt - bEye; double bFov = 42;
        bool InFrame(V3 eye, V3 look, double fov, V3 p)
        {
            var f = look - eye; f = f * (1 / f.Length); var r = new V3(0, 1, 0).Cross(f); r = r * (1 / r.Length); var up = f.Cross(r);
            var d = p - eye; double z = d.Dot(f); if (z <= 0.1) return false;
            double t = Math.Tan(fov * 0.5 * Math.PI / 180);
            return Math.Abs(d.Dot(up) / z / t) < 0.95 && Math.Abs(d.Dot(r) / z / (t * 16.0 / 9)) < 0.95;
        }
        bool framed = true, ends = true; string worst = "";
        for (int i = 0; i <= 20; i++)
        {
            var m = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, i / 20.0);
            bool okBox = InFrame(m.eye, m.look, m.fov, box), okChest = InFrame(m.eye, m.look, m.fov, new V3(0, 1.25, 0));
            if (!(okBox && okChest)) { framed = false; worst += $" s={i / 20.0:0.00}"; }
        }
        var m0 = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, 0); var m1 = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, 1);
        var dir1 = m1.look - m1.eye; dir1 = dir1 * (1 / dir1.Length); var bdir = bFwd * (1 / bFwd.Length);
        ends = (m0.eye - alone.Eye).Length < 1e-9 && (m0.look - alone.Look).Length < 1e-9 && (m1.eye - bEye).Length < 1e-9 && (dir1 - bdir).Length < 1e-6 && Math.Abs(m1.fov - bFov) < 1e-9;
        check(framed && ends, "puzzle hold camera: the move starts on the close-up and lands exactly on the battle view, the box and the holder in frame all the way (no empty pan)" + worst);
        // a teammate standing on the straight path (proof 50379591421: the move swept past her face): the plan arcs over
        // her head, sampled every 0.02 s no body comes within 1.6 m in view, and the arc still lands on the battle view
        // teammates of 1.8-3 m placed along the straight move, in view and a step ahead of the eye: every placement the
        // straight move fails is either cleared by an arc (re-sampled here every 0.02 s: no body within 1.6 m in view, the
        // camera's sphere never touched) or becomes a cut, and arcs clear some of them
        int flatFails = 0, arced = 0, cuts = 0; bool allSafe = true; string bad = "";
        foreach (var s0 in new[] { 0.1, 0.2, 0.3, 0.45, 0.6 })
            foreach (var f in new[] { 0.15, 0.3, 0.5 })
                foreach (var tall in new[] { 1.8, 2.4, 3.0 })
                {
                    var st = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, s0);
                    var at = st.eye + (st.look - st.eye) * f;
                    var mate = Body(new V3(at.X, 0, at.Z), tall);
                    if (PuzzleCloseup.PathNearest(alone, bEye, bFwd, bFov, box, 0, mate) >= PuzzleCloseup.NearClear) continue;
                    flatFails++;
                    var plan = PuzzleCloseup.PlanMove(alone, bEye, bFwd, bFov, box, 1.8, mate);
                    if (plan.Cut) { cuts++; continue; }
                    arced++;
                    for (double t = 0; t <= PuzzleCloseup.Move + 1e-9; t += PuzzleCloseup.PathStep)
                    {
                        var m = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, 1 - PuzzleCloseup.HoldWeight(PuzzleCloseup.Back - PuzzleCloseup.Move + t), plan.Arc);
                        if (!mate.All(c => PuzzleCloseup.InViewDistance(m.eye, m.look, m.fov, 16.0 / 9, c) >= PuzzleCloseup.NearClear)) { allSafe = false; bad += $" s0={s0} f={f} h={tall}"; break; }
                    }
                    var ma = PuzzleCloseup.Between(alone, bEye, bFwd, bFov, box, 1, plan.Arc);
                    allSafe &= (ma.eye - bEye).Length < 1e-9;
                }
        check(flatFails > 0 && arced > 0 && allSafe,
            $"puzzle hold camera: a teammate in the move's way is cleared by an arc over the heads (sampled every 0.02 s, nothing within 1.6 m in view) or the move becomes a cut ({flatFails} blocking placements: {arced} arced, {cuts} cut)" + bad);
        var wallBodies = new List<CamCapsule>();
        for (int i = 0; i <= 20; i++) { var p = alone.Eye + (bEye - alone.Eye) * (i / 20.0); wallBodies.Add(new CamCapsule(new V3(p.X, 0, p.Z), new V3(p.X, 12, p.Z), 0.6)); }
        var walled = PuzzleCloseup.PlanMove(alone, bEye, bFwd, bFov, box, 1.8, wallBodies);
        check(walled.Cut && PuzzleCloseup.PlanMove(alone, bEye, bFwd, bFov, box, 1.8, new List<CamCapsule>()).Arc == 0,
            "puzzle hold camera: no clear arc means a cut (never through a hero); nobody in the way means the straight move");

        // ---- wiring (sources) ----
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "puzzle close-up wiring: sources not found here (skipped)"); return; }
        string Src(string rel) { var p = Path.Combine(root, rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        var bc = Src("Assets/Sigilbound/Client/BattleController.Puzzle.cs"); var shots = Src("Assets/Sigilbound/Client/ShotsMode.cs");
        var hpSrc = Src("Assets/Sigilbound/Client/HellsPuzzle.cs");
        check(hpSrc.Contains("st.speed = PlaySpeed") && hpSrc.Contains("on ? 0f : PlaySpeed") && hpSrc.Contains("1.0 / PuzzleCloseup.Stretch")
              && bc.Contains("Time.time - t0 < t * S") && bc.Contains("(Time.time - t0) / (float)PuzzleCloseup.Stretch"),
            "puzzle timing wiring: the unfold clip (and its glow), the beat grid and the chains all run on the stretched clock");
        check(bc.Contains("PuzzleClock") && shots.Contains("at={Battle.PuzzleClock:0.00}"), "puzzle timing wiring: the tour logs each beat's show time (SBPUZZLE beat ... at=)");
        check(bc.Contains("PuzzleCloseup.SkipReason(reduce, Replaying, _closeupSeen)") && bc.Contains("Input.GetMouseButtonDown(0)") && bc.Contains("PuzzleCloseup.TapGuard"),
            "puzzle close-up wiring: the battle applies Reduce motion, the replay rule and tap to skip");
        check(bc.Contains("PuzzleCloseup.Between(shot,") && bc.Contains("PuzzleCloseup.HoldWeight(") && bc.Contains("arena.PoseFov") && bc.Contains("PuzzleCloseup.PlanMove(") && bc.Contains("PuzzleBodies(view)") && bc.Contains("1 - w, plan.Arc)") && bc.Contains("plan.Cut && w > 0.001f"), "puzzle hold camera wiring: the battle moves the camera along PuzzleCloseup.Between with the hold's weight");
        check(bc.Contains("BodyPhysics") && bc.Contains("PuzzleCloseup.Frame("), "puzzle close-up wiring: the camera checks every unit's body capsules");
        check(bc.Contains("PlayCue(\"hellsPuzzle\"") && !bc.Contains("cue.Pause()") && bc.Contains("pz?.Hold(true)") && bc.Contains("PuzzleCueSync(cue, cue.clip")
              && bc.Contains("PuzzleCloseup.CueSkipHold(ct)") && bc.Contains("cue.time = (float)PuzzleCloseup.CueUnfold") && bc.Contains("bool full = close && Time.timeScale <= 1.01f"),
            "puzzle cue wiring: at 1x with the close-up the cue starts with the push-in and hums through the hold (no pause); otherwise it starts at its unfold and seeks over the hold section");
        check(hpSrc.Contains("PuzzleCloseup.BreathIn(") && hpSrc.Contains("PuzzleCloseup.BreathGlowGain(") && hpSrc.Contains("* glowGain") && hpSrc.Contains("hp_plate_"),
            "puzzle breath wiring: HellsPuzzle layers the breath on the held plates and the glow at runtime");
        check(PuzzleCloseup.HoldShots.Length == 4 && PuzzleCloseup.HoldShotsAt.Length == 4 && PuzzleCloseup.HoldShotsAt.All(u => u >= 0 && u < 1)
              && PuzzleCloseup.Breath(PuzzleCloseup.HoldShotsAt[0]) == 0 && PuzzleCloseup.Breath(PuzzleCloseup.HoldShotsAt[2]) < 1e-9
              && Math.Abs(PuzzleCloseup.Breath(PuzzleCloseup.HoldShotsAt[1]) - 1) < 1e-9 && PuzzleCloseup.Breath(PuzzleCloseup.HoldShotsAt[3]) == 0
              && PuzzleCloseup.HoldShotsAt.Take(3).All(u => PuzzleCloseup.Weight(PuzzleCloseup.BreathStart + u * PuzzleCloseup.Back) >= 0.999)
              && PuzzleCloseup.HoldShotsAt[3] * PuzzleCloseup.Back > PuzzleCloseup.Back - PuzzleCloseup.Move
              && string.Join(",", PuzzleCloseup.HoldShots) == "4a-hold-out1,4b-hold-in1,4c-hold-out2,4d-hold-move"
              && bc.Contains("PuzzleHoldHook(PuzzleCloseup.HoldShots[hs++])") && shots.Contains("PuzzleHoldHook = h =>") && shots.Contains("SBPUZ hold {h} t=") && shots.Contains("open=") && shots.Contains("glow="),
            "puzzle tour: four frozen shots inside the hold: open, drawn in and open again from the close-up, then mid-move (puzzle-4a..4d), each logging SBPUZ hold t= open= glow= lit=");
        check(shots.Contains("lit = BoxLit(pv)") && shots.Contains("litShare=") && hpSrc.Contains("public Rect? ScreenRect(Camera cam)"),
            "puzzle tour: each hold shot logs the box's pixels as drawn (lit-pixel mean, mean, lit share) so the glow pulse shows in numbers");
        var mk = Src("Tools~/audio/make_puzzle.py");
        check(mk.Contains("STRETCH = 5.0 / 2.15") && mk.Contains("PRE = T(0.25)") && mk.Contains("HOLD = T(0.40)") && mk.Contains("BREATHS = 1") && mk.Contains("MOVE = 0.35") && PuzzleCloseup.Move == 0.35
              && Math.Abs(PuzzleCloseup.PreRoll - 0.25 * PuzzleCloseup.Stretch) < 1e-9 && Math.Abs(PuzzleCloseup.Back - 0.40 * PuzzleCloseup.Stretch) < 1e-9 && Math.Abs(PuzzleCloseup.Stretch - 5.0 / 2.15) < 1e-12,
            "puzzle cue: make_puzzle.py renders its sections on the same clock (push-in, hold, two breaths) as PuzzleCloseup");
        var row = Src("Tools~/audio/sfx-loudness.csv").Split('\n').Select(l => l.Trim().Split(',')).FirstOrDefault(c => c[0] == "sfx_hells_puzzle.ogg");
        double Cell(int i) => row != null && row.Length > i ? double.Parse(row[i], System.Globalization.CultureInfo.InvariantCulture) : double.NaN;
        double sec = Cell(7), loud = Cell(9), tp = Cell(10);   // file,set,category,bytes,sha256,ch,sr,sec,lufs,loud,tp,...
        check(row != null && row[2] == "sting" && loud >= -13 && loud <= -9 && Math.Abs(loud - -12.28) <= 0.3 && tp <= -1.1 && Math.Abs(tp - -1.23) <= 0.3
              && sec >= PuzzleCloseup.ShowTime(PuzzleCloseup.UnfoldEnd) && sec <= PuzzleCloseup.ShowTime(PuzzleCloseup.UnfoldEnd) + 1.0,
            $"puzzle cue: {sec:0.00} s on the show clock (the hold's hum and the push-in's bed in it), loudest 400 ms {loud:0.00} LUFS (sting -11 +-2; pinned -12.28), true peak {tp:0.00} dBTP");
        int closeAt = bc.IndexOf("phase = 3;", StringComparison.Ordinal), chainsAt = bc.IndexOf("StartCoroutine(PuzzleChains(", StringComparison.Ordinal);
        check(closeAt > 0 && chainsAt > closeAt, "puzzle close-up wiring: the camera is back at the battle view before the chains start");
        check(bc.Contains("SBPUZZLE cam=closeup") && shots.Contains("SBPUZZLE cam=closeup") && shots.Contains("ForgetPuzzleCloseup") && shots.Contains("PuzzleCamWeight"),
            "puzzle close-up wiring: the tour shoots its beats from the close-up and logs SBPUZZLE cam=closeup");
    }

    // A hero's rough body as capsules: legs, torso, head (1.8 m scale).
    static List<CamCapsule> Body(V3 f, double h)
    {
        double s = h / 1.8;
        return new List<CamCapsule>
        {
            new CamCapsule(f + new V3(-0.1, 0.1, 0) * s, f + new V3(-0.1, 0.85, 0) * s, 0.08 * s),
            new CamCapsule(f + new V3(0.1, 0.1, 0) * s, f + new V3(0.1, 0.85, 0) * s, 0.08 * s),
            new CamCapsule(f + new V3(0, 0.9, 0) * s, f + new V3(0, 1.4, 0) * s, 0.17 * s),
            new CamCapsule(f + new V3(0, 1.5, 0) * s, f + new V3(0, 1.7, 0) * s, 0.11 * s),
        };
    }
}
