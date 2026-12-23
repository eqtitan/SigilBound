// The action camera (ANIMATION_STANDARD.md 4: "ultimate push-in, kill punch"). The battle camera has to fit both teams and
// every bar, so units stand at about a fifth of the screen's height and most of the frame is floor. While a unit acts the
// camera now moves in on the action and eases back to the battle view (Core BattleLine) before the next choice:
//   Strike    the attacker and its target, a little closer (a basic attack or skill);
//   Area      an ultimate or area skill: everyone it reaches, closer still, from its release to its contact;
//   CloseUp   the first ultimate of the fight, at 1x: a low shot of the caster's face during the wind-up it already has (no
//             time is added, L055), then a cut to Area. Only wind-ups long enough for CloseMinReal get it: Epic and rarer
//             heroes (their signature clips), but not a single-target Ult_DashStrike; nobody at 2x (ActionCamTests);
//   Final     the blow that wins the fight, with a short slow motion.
// Presentation only: nothing here changes a turn, a number or a clip's timing. Titan fights keep their own cameras.
// Plain math, testable outside Unity (Tests~/ActionCamTests); Client/BattleController.ActionCam.cs drives it.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class ActionCam
    {
        // How close each shot may come, as a share of the battle view's distance (1 = the battle view).
        public const double StrikeNear = 0.72, AreaNear = 0.54, FinalNear = 0.46;
        public const double WorthIt = 0.92;            // a shot farther than this is not taken
        public const double StrikeIn = 0.35, AreaIn = 0.4, FinalIn = 0.22, HomeOut = 0.55;   // seconds of battle time
        public const double Drift = 0.02;              // a held shot keeps creeping in, this share of its distance a second
        public const double SwingDeg = 5, LowDeg = 5;  // area shots turn and drop this much from the battle view, so depth shows
        // The box (NDC) the framed units are kept in; more room above for their bars and the numbers.
        public const double BoxX = 0.8, BoxLo = -0.8, BoxHi = 0.62;

        // The close-up: a lens and pitch of its own, CloseSide degrees off the caster's own facing.
        public const double CloseFov = 28, ClosePitch = 7, CloseSide = 32, CloseLo = -0.7, CloseHi = 0.5;
        public const double CloseFrom = 0.42;          // framed from this share of the height (thighs) up
        public const double CloseMinReal = 0.5;        // real seconds it must be on screen, or it is left out (a flash cut)
        public const double CutBeforeRelease = 0.16, CutBeforeBlow = 0.42;   // battle seconds before a spell's release / a melee blow

        // The final blow's slow motion: battle speed x SlowMo for SlowReal real seconds.
        public const double SlowMo = 0.3, SlowReal = 0.6;
        public const double FallReal = 1.0;            // real seconds the results panel then waits, so the fall and the team's cheer are seen

        // How much of the move is made: all of it at 1x, less at 2x and 3x (the same move in half the time is a jolt), scaled by
        // Settings > Screen shake (motion: 1, 0.4 or 0), none with Reduce motion.
        public static double Strength(double speed, double motion, bool reduceMotion) =>
            reduceMotion ? 0 : Math.Max(0, Math.Min(1, motion)) * (speed >= 3 ? 0.4 : speed >= 2 ? 0.7 : 1);

        // Battle seconds from the start of an action to the cut away from its close-up. contact: from the clip's start (after
        // DoAct's 0.2 s breath) to its blow or release (CharacterView.UltContactIn).
        public static double UntilCut(double contact, bool melee) => 0.2 + contact - (melee ? CutBeforeBlow : CutBeforeRelease);
        // Whether an ultimate opens on the caster's close-up. untilCut: battle seconds from now to the cut away.
        public static bool WantsCloseUp(double strength, double speed, double untilCut, bool replaying, bool seen) =>
            strength >= 0.7 && !replaying && !seen && untilCut / Math.Max(1, speed) >= CloseMinReal;

        public static double Distance(CamView v) { var d = v.Eye - v.Target; return Math.Sqrt(d.Dot(d)); }
        static V3 Forward(CamView v) => (v.Target - v.Eye).Normalized;
        public static double YawOf(CamView v) { var f = Forward(v); return Math.Atan2(-f.X, f.Z) * 180 / Math.PI; }
        public static double PitchOf(CamView v) => Math.Asin(Math.Max(-1, Math.Min(1, -Forward(v).Y))) * 180 / Math.PI;

        // A shot of `pts` along the battle view's own direction (turned by swing, lowered by low), never nearer than near x the
        // battle view's distance and never farther than the battle view itself.
        public static CamView Frame(CamView home, IList<V3> pts, double aspect, double near, double swing = 0, double low = 0)
        {
            if (pts == null || pts.Count == 0) return home;
            var v = BattleLine.Fit(pts, YawOf(home) + swing, PitchOf(home) - low, home.Fov, Math.Max(0.2, aspect), -BoxX, BoxX, BoxLo, BoxHi);
            double full = Distance(home), d = Math.Min(full, Math.Max(full * near, Distance(v)));
            return new CamView { Eye = v.Target - Forward(v) * d, Target = v.Target, Fov = v.Fov };
        }

        // The caster from the front, low. Of the sides tried, first one where no other unit stands in front of the caster, then the
        // one that looks closest to the way the battle camera looks (the painted backdrop is open behind the battle camera,
        // L061). facing: the caster's yaw as BattleLine.FaceYaw gives it. others: the feet of everyone else standing.
        static readonly double[] CloseSides = { -CloseSide, CloseSide, -12, 12, -52, 52 };
        public static CamView CloseUp(CamView home, V3 feet, double height, double halfW, double facing, double aspect, IList<V3> others = null)
        {
            CamView best = home; double cost = double.MaxValue, homeYaw = YawOf(home); aspect = Math.Max(0.2, aspect);
            foreach (double side in CloseSides)
            {
                double yaw = Wrap(-(facing + 180 + side)), c = Math.Abs(Wrap(yaw - homeYaw)) / 180 + Math.Abs(Math.Abs(side) - CloseSide) / 60;
                var pts = new List<V3>();
                var right = new V3(Math.Cos(yaw * Math.PI / 180), 0, Math.Sin(yaw * Math.PI / 180));
                foreach (double s in new[] { -1.0, 1.0 }) foreach (double y in new[] { height * CloseFrom, height }) pts.Add(feet + right * (halfW * s) + new V3(0, y, 0));
                var v = BattleLine.Fit(pts, yaw, ClosePitch, CloseFov, aspect, -0.8, 0.8, CloseLo, CloseHi);
                if (others != null) foreach (var o in others) c += 10 * Hidden(v, feet, halfW, o);
                if (c < cost) { cost = c; best = v; }
            }
            return best;
        }
        // The share (0-1) of the body at `feet` that a unit at `other` covers from this eye: 0 when it stands behind or beside.
        public const double BodyHalf = 0.55;   // metres either side, with an arm or a prop held out
        public static double Hidden(CamView v, V3 feet, double halfW, V3 other)
        {
            var f = Forward(v); f.Y = 0; f = f.Normalized; var r = new V3(0, 1, 0).Cross(f);
            var a = feet - v.Eye; var b = other - v.Eye; double za = a.Dot(f), zb = b.Dot(f);
            if (zb >= za - 0.2 || zb < 0.15) return 0;
            double al = (a.Dot(r) - halfW) / za, ar = (a.Dot(r) + halfW) / za, bl = (b.Dot(r) - BodyHalf) / zb, br = (b.Dot(r) + BodyHalf) / zb;
            return Math.Max(0, Math.Min(ar, br) - Math.Max(al, bl)) / Math.Max(1e-6, ar - al);
        }
        public static double Wrap(double deg) { deg %= 360; return deg > 180 ? deg - 360 : deg < -180 ? deg + 360 : deg; }

        public static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        // Eye, aim and lens blended together, so the aim stays on the action all the way (L414).
        public static CamView Mix(CamView a, CamView b, double k) =>
            new CamView { Eye = a.Eye + (b.Eye - a.Eye) * k, Target = a.Target + (b.Target - a.Target) * k, Fov = a.Fov + (b.Fov - a.Fov) * k };

        // The punch on a heavy contact: a quick jab toward the target and back, amp x the distance. 0 outside [0, PunchTime].
        public const double PunchTime = 0.3, PunchRise = 0.05;
        public const double PunchHeavy = 0.02, PunchCrit = 0.035, PunchUlt = 0.05, PunchFinal = 0.07;
        public static double Punch(double age)
        {
            if (age < 0 || age >= PunchTime) return 0;
            if (age < PunchRise) return age / PunchRise;
            double u = (age - PunchRise) / (PunchTime - PunchRise);
            return (1 - u) * (1 - u);
        }
    }

    // Where the camera is between the battle view and a shot. Times are battle (scaled) seconds.
    public sealed class ActionCamRig
    {
        CamView _from, _to; double _t, _dur, _punchAge = double.MaxValue, _punchAmp; bool _fromHome = true;
        public bool Home { get; private set; } = true;     // easing back to, or standing at, the battle view
        public bool Away { get; private set; }             // not standing at the battle view
        public void Reset() { Home = _fromHome = true; Away = false; _t = _dur = 0; _punchAge = double.MaxValue; }

        // Move to a shot over `dur` (0 = a cut), from wherever the camera is now. strength: how far of the way to go.
        public void To(CamView home, CamView shot, double dur, double strength)
        {
            if (strength <= 0) return;
            _from = Pose(home); _fromHome = !Away; _to = ActionCam.Mix(home, shot, Math.Min(1, strength));
            _t = 0; _dur = dur; Home = false; Away = true;
        }
        // The caster leaps or runs during its close-up: the shot follows, softly.
        public void Follow(V3 by) { if (Home) return; _to.Eye = _to.Eye + by; _to.Target = _to.Target + by; }
        public void GoHome(CamView home, double dur)
        {
            if (Home) return;
            _from = Pose(home); _fromHome = false; _t = 0; _dur = dur; Home = true;
            if (dur <= 0) Away = false;
        }
        public void Hit(double amp) { if (amp <= 0 || (_punchAge < ActionCam.PunchRise && amp <= _punchAmp)) return; _punchAmp = amp; _punchAge = 0; }

        public void Step(double dt)
        {
            _t += dt; if (_punchAge < ActionCam.PunchTime) _punchAge += dt;
            if (Home && _t >= _dur) Away = false;
        }
        // The shot without the punch.
        CamView Pose(CamView home)
        {
            if (!Away) return home;
            double k = _dur <= 0 ? 1 : ActionCam.Ease(_t / _dur);
            var to = _to;
            if (Home) to = home;
            else to.Eye = to.Eye + (to.Target - to.Eye) * Math.Min(0.06, ActionCam.Drift * _t);
            return ActionCam.Mix(_fromHome ? home : _from, to, k);
        }
        public CamView View(CamView home)
        {
            var v = Pose(home); double p = ActionCam.Punch(_punchAge) * _punchAmp;
            if (p > 0) v.Eye = v.Eye + (v.Target - v.Eye) * p;
            return v;
        }
        public bool Moving => Away || _punchAge < ActionCam.PunchTime;
    }
}
