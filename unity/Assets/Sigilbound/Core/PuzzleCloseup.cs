// Hell's Puzzle's close-up (owner request after CI run 46238013232: at the battle camera the 21 cm box is a few pixels,
// so its unfold barely read). Plain math, testable outside Unity; BattleController.Puzzle.cs drives the camera with it.
// Timeline (1x seconds, on scaled time like the rest of the cinematic, so 2x/3x battle speed shortens it). The whole
// sequence plays Stretch (5.0 / 2.15, about 2.33x) slower than its design grid (owner decisions hells-puzzle-3s and
// hells-puzzle-5s, 2026-12-18: about 2.15 s -> 5.0 s at 1x, spread evenly): grid times stay the design's (HELLS_PUZZLE.md 3), seconds are
// grid x Stretch.
//   pre-roll 0.25 grid (0.58 s, added): the camera pushes in on the holder's hip and the still-dormant box;
//   the unfold's grid 0.00-0.80 (dormant, awakening, first opening, full bloom; 1.86 s) plays in the close-up;
//   hold 0.40 grid (0.93 s, added): the box stays open at bloom's end, the close-up still on it, then one eased 0.35 s
//     move (Move) back to the battle view that lands as the chains launch, aimed at the box the whole way (Between);
//     while the camera is on the box the open plates breathe in and out once and the glow pulses with them, over a low hum (Breath, owner decision
//     hells-puzzle-5s-hold);
//   then the chains launch (the unfold's 0.80) and the chains, the crush and the "-30%" flinch play in the normal view.
// Whole show 5.0 s at 1x (2.5 s at 2x, 1.67 s at 3x); without the close-up 1.50 grid = 3.49 s. Added by the close-up:
// 1.51 s at 1x (0.76 s at 2x, 0.50 s at 3x). The tap guard and the tap's ease-back are not stretched (they answer a tap).
// Skipped: with Reduce motion; in auto-replay and Auto Climb once it has been seen this session (the lair reveal's rule
// for replays); a tap during it eases back at once (0.12 s) and cuts what is left of the pre-roll or the hold.
// Framing: the eye stands on the holder's front-outward side (the side the box hangs on), a little above the box, far
// enough to hold the box and the torso (box about a fifth of the frame height); candidate angles round the holder are
// tried in order and the first whose camera sphere and sight lines clear every hero's body capsules wins; none clear
// means no close-up (never a camera inside a body).
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // A body collider in world space (BodyPhysics capsule, or a stand-in's rough body).
    public struct CamCapsule
    {
        public V3 A, B; public double R;
        public CamCapsule(V3 a, V3 b, double r) { A = a; B = b; R = r; }
    }

    public struct CloseupShot
    {
        public bool Found; public V3 Eye, Look; public double Fov, Distance; public int Yaw; public double DistanceScale;
    }

    public static class PuzzleCloseup
    {
        public const double Stretch = 5.0 / 2.15; // seconds per design-grid second (owner decision hells-puzzle-5s)
        public const double PreRoll = 0.25 * Stretch;   // seconds: push in before the unfold starts (added)
        public const double ChainsAt = 0.80;     // the unfold's grid clock: the chains whip out (HELLS_PUZZLE.md 3)
        public const double Back = 0.40 * Stretch;      // seconds: held open at bloom's end, the close-up on it, then the move back (added)
        public const double Move = 0.35;         // seconds at 1x: the hold's last part, one eased move to the battle view (run 50359918007: a 0.93 s ease left the box out of frame for most of the hold)
        public const double UnfoldEnd = 1.50;    // the unfold's grid clock: spent (the cinematic's last beat)
        public const double SkipEase = 0.12;     // a tap: the quick ease back
        public const double TapGuard = 0.15;     // real seconds before a tap counts (the tap that chose the skill)
        public const double Fov = 34;            // degrees, vertical
        public const double EyeRadius = 0.22;    // the camera's sphere (metres, a 1.8 m hero)
        public const double BoxSize = 0.21;      // HELLS_PUZZLE.md 8.1 (a 1.8 m hero)
        public static readonly int[] Yaws = { 0, 15, -15, 30, -30, 45, -45, 60, -60 };   // degrees round the holder from the preferred side
        public static readonly double[] Distances = { 1.0, 0.8 };

        // Seconds of a design-grid time (HELLS_PUZZLE.md 3) at 1x.
        public static double Sec(double grid) => grid * Stretch;
        // Seconds the close-up adds to the cinematic at this battle speed.
        public static double Added(double speed) => (PreRoll + Back) / Math.Max(1, speed);
        // The whole show (pre-roll, the unfold to spent, the hold) at this battle speed; without the close-up, the unfold only.
        public static double Total(double speed, bool closeup = true) => ((closeup ? PreRoll + Back : 0) + Sec(UnfoldEnd)) / Math.Max(1, speed);

        // Why the close-up is skipped, or null when it plays.
        public static string SkipReason(bool reduceMotion, bool replaying, bool seenThisSession) =>
            reduceMotion ? "reduceMotion" : replaying && seenThisSession ? "replay" : null;
        public static bool Plays(bool reduceMotion, bool replaying, bool seenThisSession) => SkipReason(reduceMotion, replaying, seenThisSession) == null;

        static double Ease(double u) { u = Math.Max(0, Math.Min(1, u)); return u * u * (3 - 2 * u); }
        public static double PushIn(double u) => Ease(u);           // u: 0..1 of the pre-roll
        public static double EaseBack(double u) => 1 - Ease(u);     // u: 0..1 of the hold (or of SkipEase after a tap)

        // The show's clock c (1x seconds, 0 = the close-up starts): the camera's weight, and the unfold's own (grid) time.
        public static double ChainLaunch => PreRoll + Sec(ChainsAt) + Back;
        public static double Weight(double c) => c < PreRoll ? PushIn(c / PreRoll) : c < PreRoll + Sec(ChainsAt) ? 1 : HoldWeight(c - PreRoll - Sec(ChainsAt));
        // The camera's weight h seconds into the hold: on the box until the last Move seconds, then eased back to 0 at its end.
        public static double HoldWeight(double h) => h < Back - Move ? 1 : EaseBack((h - (Back - Move)) / Move);

        // The camera between the close-up (s = 0) and the battle view (s = 1, its eye, forward and fov): the eye travels the
        // straight line, the aim stays near the box (s squared) and turns to the battle view's own line of sight only at
        // the end, where it is the point of that line at the box's depth, so the box (and the holder) stay in frame and
        // s = 1 is exactly the battle view (owner review of run 50359918007: no pan over empty scenery).
        // arc: metres the eye rises over the straight line mid-move (sin(pi s)), so it passes over the other units' heads.
        public static (V3 eye, V3 look, double fov) Between(CloseupShot shot, V3 battleEye, V3 battleFwd, double battleFov, V3 box, double s, double arc = 0)
        {
            s = Math.Max(0, Math.Min(1, s));
            double fl = battleFwd.Length; var fwd = fl > 1e-6 ? battleFwd * (1 / fl) : new V3(0, 0, 1);
            var bLook = battleEye + fwd * Math.Max(1, (box - battleEye).Dot(fwd));
            var eye = shot.Eye + (battleEye - shot.Eye) * s + new V3(0, 1, 0) * (arc * Math.Sin(Math.PI * s));
            return (eye, shot.Look + (bLook - shot.Look) * (s * s), shot.Fov + (battleFov - shot.Fov) * s);
        }

        // The move's path past the other units (review of proof 50379591421: the move swept past a teammate's face). Sampled
        // every PathStep seconds of the move, no other unit's body may come within NearClear metres of the eye inside the
        // view (nor touch the camera's sphere anywhere); the lowest clear arc wins, and with none the move is a cut.
        public const double NearClear = 1.6;       // near clip (about 0.1 m) plus 1.5 m
        public const double PathStep = 0.02;       // seconds
        public static readonly double[] Arcs = { 0, 0.4, 0.8, 1.2, 1.6, 2.2, 3.0 };   // metres (a 1.8 m hero)
        public struct MovePlan { public double Arc; public bool Cut; public double Nearest; }
        public static MovePlan PlanMove(CloseupShot shot, V3 battleEye, V3 battleFwd, double battleFov, V3 box, double height, IList<CamCapsule> others, double aspect = 16.0 / 9)
        {
            double sc = Math.Max(0.5, height / 1.8);
            foreach (var a in Arcs)
            {
                double near = PathNearest(shot, battleEye, battleFwd, battleFov, box, a * sc, others, aspect, sc);
                if (near >= NearClear * sc) return new MovePlan { Arc = a * sc, Nearest = near };
            }
            return new MovePlan { Cut = true, Nearest = PathNearest(shot, battleEye, battleFwd, battleFov, box, 0, others, aspect, sc) };
        }
        // The nearest any other body comes to the eye in view along the move (metres; a body touching the camera's sphere
        // anywhere counts as 0), sampled every PathStep seconds of the eased move.
        public static double PathNearest(CloseupShot shot, V3 battleEye, V3 battleFwd, double battleFov, V3 box, double arc, IList<CamCapsule> others, double aspect = 16.0 / 9, double sc = 1)
        {
            double nearest = double.MaxValue;
            if (others == null) return nearest;
            int steps = (int)Math.Ceiling(Move / PathStep);
            for (int i = 0; i <= steps; i++)
            {
                double s = 1 - HoldWeight(Back - Move + Math.Min(Move, i * PathStep));
                var m = Between(shot, battleEye, battleFwd, battleFov, box, s, arc);
                foreach (var c in others) nearest = Math.Min(nearest, InViewDistance(m.eye, m.look, m.fov, aspect, c, sc));
            }
            return nearest;
        }
        // How near a body is to the eye within the view (its surface distance), MaxValue when it is out of view; 0 when it
        // touches the camera's sphere (in view or not).
        public static double InViewDistance(V3 eye, V3 look, double fov, double aspect, CamCapsule c, double sc = 1)
        {
            if (PointSeg(eye, c.A, c.B) < c.R + EyeRadius * sc) return 0;
            var f = look - eye; double fl = f.Length; if (fl < 1e-6) return double.MaxValue; f = f * (1 / fl);
            var r = new V3(0, 1, 0).Cross(f); double rl = r.Length; r = rl > 1e-6 ? r * (1 / rl) : new V3(1, 0, 0); var up = f.Cross(r);
            double ty = Math.Tan(fov * 0.5 * Math.PI / 180), tx = ty * aspect, best = double.MaxValue;
            for (int k = 0; k <= 8; k++)
            {
                var p = c.A + (c.B - c.A) * (k / 8.0); var d = p - eye; double z = d.Dot(f);
                if (z + c.R <= 0) continue;
                double zz = Math.Max(z, 1e-3);
                if (Math.Abs(d.Dot(r)) - c.R > tx * zz || Math.Abs(d.Dot(up)) - c.R > ty * zz) continue;   // outside the view
                best = Math.Min(best, Math.Max(0, d.Length - c.R));
            }
            return best;
        }
        public static double UnfoldTime(double c) => c < PreRoll ? 0 : c < PreRoll + Sec(ChainsAt) ? (c - PreRoll) / Stretch : c < ChainLaunch ? ChainsAt : (c - PreRoll - Back) / Stretch;
        // Show clock (1x seconds) of an unfold grid time (a beat).
        public static double ShowTime(double unfold) => unfold < ChainsAt ? PreRoll + Sec(unfold) : Sec(unfold) + PreRoll + Back;

        // The hold's breath (owner decision hells-puzzle-5s-hold, 2026-12-18: the bloom hold was a dead pause). While the
        // close-up is still on the box (the hold's first Back - Move seconds) the open plates draw in and out BreathCycles
        // times by BreathSlide of their open pose (slide and tilt together, an eased cosine), and hp_glow dims to
        // 1 - BreathGlow in step; HellsPuzzle layers it on the held clip pose at runtime. It starts and ends on the held pose
        // at rest (no pop), deepest mid-window, and is over before the camera moves (review of proof 50370669626: 6% and
        // x0.75 did not read, and the second of two breaths fell in the move).
        public const double BreathCycles = 1;
        public const double BreathSlide = 0.25;    // fraction of the open pose: 25% of the 3.75 cm slide and of the 55 degree tilt
        public const double BreathGlow = 0.85;     // the glow x 0.15 when drawn in: under the bloom's knee (proof 50379591421: x0.5 moved the box's lit pixels only 0.696 -> 0.691)
        public static double BreathStart => PreRoll + Sec(ChainsAt);   // show clock: the hold starts
        public static double BreathEnd => BreathStart + Back - Move;   // show clock: the camera starts its move
        public static double BreathWindow => (Back - Move) / Back;      // the breath's share of the hold
        // u: 0..1 of the hold -> 0 (the open pose) .. 1 (drawn in); 0 outside the breath's window.
        public static double Breath(double u) => u <= 0 || u >= BreathWindow ? 0 : 0.5 * (1 - Math.Cos(2 * Math.PI * BreathCycles * u / BreathWindow));
        public static double BreathIn(double u) => BreathSlide * Breath(u);           // how far the plates are drawn back toward shut
        public static double BreathGlowGain(double u) => 1 - BreathGlow * Breath(u);  // hp_glow multiplier
        // The motion tour's frozen hold shots (ShotsMode.PuzzleTour), fractions of the hold: open, drawn in (deepest), open
        // again as the camera starts to move, and mid-move.
        public static readonly double[] HoldShotsAt = { 0.0, BreathWindow / 2, BreathWindow, 1 - Move / 2 / Back };
        public static readonly string[] HoldShots = { "4a-hold-out1", "4b-hold-in1", "4c-hold-out2", "4d-hold-move" };

        // The sound cue (Tools~/audio/make_puzzle.py) runs on the show clock at 1x with the close-up: cue time = show time.
        // Its push-in section (an ember crackle and swell, 0..CueUnfold) and hold section (a hum breathing with the plates,
        // CueHoldAt..CueHoldEnd) only fit the pictures there; otherwise BattleController starts it at CueUnfold and seeks
        // over the hold section, so it plays as the cue without them.
        public static double CueUnfold => PreRoll;
        public static double CueHoldAt => BreathStart;
        public static double CueHoldEnd => ChainLaunch;
        // Where the cue goes when it reaches the hold section and the hold is not playing (a frame late: keep the overshoot).
        public static double CueSkipHold(double cueTime) => cueTime < CueHoldAt || cueTime >= CueHoldEnd ? cueTime : CueHoldEnd + Math.Min(cueTime - CueHoldAt, 0.1);

        // feet: the holder's feet; height: its height (m); facing: toward its target; box: the box's centre.
        public static CloseupShot Frame(V3 feet, double height, V3 facing, V3 box, IList<CamCapsule> bodies)
        {
            var up = new V3(0, 1, 0);
            double s = Math.Max(0.5, height / 1.8);
            var fwd = Flat(facing, new V3(0, 0, 1));
            var outward = Flat(box - feet, fwd.Cross(up) * -1);   // the box's side (fwd x up points left in Unity's left-handed frame)
            var chest = feet + up * (0.72 * height);
            var look = box + (chest - box) * 0.4;
            double half = Fov * 0.5 * Math.PI / 180;
            double dist = 0.62 * height * 0.5 / Math.Tan(half) * 1.05;   // hip to shoulders in frame
            var pref = Flat(fwd * 0.8 + outward * 0.6, fwd);
            foreach (var k in Distances)
                foreach (var yaw in Yaws)
                {
                    double a = yaw * Math.PI / 180;
                    var dir = new V3(pref.X * Math.Cos(a) + pref.Z * Math.Sin(a), 0, -pref.X * Math.Sin(a) + pref.Z * Math.Cos(a));
                    var eye = look + dir * (dist * k) + up * (0.12 * height);
                    if (eye.Y < 0.4) eye.Y = 0.4;
                    if (Clear(eye, box, look, bodies, s))
                        return new CloseupShot { Found = true, Eye = eye, Look = look, Fov = Fov, Distance = (look - eye).Length, Yaw = yaw, DistanceScale = k };
                }
            return new CloseupShot { Found = false, Look = look, Fov = Fov };
        }

        // The camera's sphere is outside every capsule and its sight lines to the box and to the aim point pass no body
        // (the last 0.3 m before each, where the box touches the hip, is not tested).
        public static bool Clear(V3 eye, V3 box, V3 look, IList<CamCapsule> bodies, double s = 1)
        {
            if (bodies == null) return true;
            foreach (var c in bodies)
            {
                if (PointSeg(eye, c.A, c.B) < c.R + EyeRadius * s) return false;
                if (SegSeg(eye, Trim(eye, box, 0.3 * s), c.A, c.B) < c.R + 0.03 * s) return false;
                if (SegSeg(eye, Trim(eye, look, 0.3 * s), c.A, c.B) < c.R + 0.03 * s) return false;
            }
            return true;
        }

        // How much of the frame's height the box fills from this shot.
        public static double BoxFraction(CloseupShot shot, double height) =>
            BoxSize * Math.Max(0.5, height / 1.8) / (2 * shot.Distance * Math.Tan(shot.Fov * 0.5 * Math.PI / 180));

        static V3 Flat(V3 v, V3 fallback) { v.Y = 0; double l = v.Length; return l > 1e-4 ? v * (1 / l) : fallback; }
        static V3 Trim(V3 from, V3 to, double cut) { var d = to - from; double l = d.Length; return l <= cut ? from : from + d * ((l - cut) / l); }

        public static double PointSeg(V3 p, V3 a, V3 b)
        {
            var ab = b - a; double l2 = ab.Dot(ab);
            double t = l2 > 1e-12 ? Math.Max(0, Math.Min(1, (p - a).Dot(ab) / l2)) : 0;
            return (p - (a + ab * t)).Length;
        }

        // Closest distance between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).
        public static double SegSeg(V3 p1, V3 q1, V3 p2, V3 q2)
        {
            var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2;
            double a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r), s, t;
            const double eps = 1e-12;
            if (a <= eps && e <= eps) return r.Length;
            if (a <= eps) { s = 0; t = Math.Max(0, Math.Min(1, f / e)); }
            else
            {
                double c = d1.Dot(r);
                if (e <= eps) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                else
                {
                    double b = d1.Dot(d2), den = a * e - b * b;
                    s = den > eps ? Math.Max(0, Math.Min(1, (b * f - c * e) / den)) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Math.Max(0, Math.Min(1, -c / a)); }
                    else if (t > 1) { t = 1; s = Math.Max(0, Math.Min(1, (b - c) / a)); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).Length;
        }
    }
}
