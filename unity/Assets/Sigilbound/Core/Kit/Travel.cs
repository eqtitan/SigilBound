// Melee travel, return and turns (motion audit 2026-12-04, docs/sigilbound/reviews/2026-12-04-motion-audit.md; MECHANICS.md 4.4).
// At the stage 12 diagonal camera a fixed 0.26 s run-in moved heroes 15-23 m/s (peaks near 2x with the ease-in-out) on a jog
// cycle whose feet push 8.4 m/s, the run home slid backwards on a forward jog, and turns popped in one frame. Here:
//   - travel time follows the distance (Speed, clamped MinTime-MaxTime) with a steady-speed profile (ease in and out over
//     Ramp of the time each), so the speed is almost constant and the run clip can match it;
//   - the run clip plays at the speed whose feet push at the body's ground speed (GroundSpeed per clip, measured on
//     ubc_anims.glb by forward kinematics of the planted ball joints), clamped so legs never blur;
//   - the return backpedals: the same clip played backwards at the matched speed;
//   - turns ease over TurnIn / TurnHome seconds.
// Everything is time-based (seconds, normalized progress), the same at 30, 60 and 120 fps.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class Travel
    {
        public const double Speed = 12.0, MinTime = 0.26, MaxTime = 0.55;           // run-in, metres per second and its clamp
        public const double BackSpeed = 9.0, BackMinTime = 0.25, BackMaxTime = 0.60;  // backpedal home
        public const double Ramp = 0.2;                                              // share of the time spent speeding up (and slowing down)
        public const double MinClip = 0.8, MaxClip = 2.6;                            // run clip play speed clamp
        public const double TurnIn = 0.12, TurnHome = 0.18;                          // seconds to face the target / face home

        // Ground speed (m/s at play speed 1, model scale 1) of each locomotion clip a hero's "Run" may play.
        public static readonly Dictionary<string, double> GroundSpeed = new Dictionary<string, double>
        {
            ["Jog_Fwd_Loop"] = 6.0, ["Sprint_Loop"] = 8.7, ["Walk_Loop"] = 1.1, ["Walk_Formal_Loop"] = 1.1,
            ["Sig_Clemence_Run"] = 6.0, ["Sig_Clemence_Walk"] = 1.1, ["Sig_Hobb_Run"] = 6.0, ["Sig_Hobb_Walk"] = 1.1, ["Sig_Gorrum_Run"] = 6.0, ["Sig_Gorrum_Walk"] = 1.1, ["Sig_Silas_Run"] = 6.0, ["Sig_Silas_Walk"] = 1.1, ["Sig_Faelan_Run"] = 6.0, ["Sig_Faelan_Walk"] = 1.1, ["Sig_Zephyrine_Run"] = 6.0, ["Sig_Gloam_Run"] = 5.8, ["Sig_Gloam_Walk"] = 1.05,   // the same legs: only her arms are turned
        };

        // The same for one hero's run clip that has no row above (a row there would change the hero the clip was made for).
        public static readonly Dictionary<string, (string clip, double speed)> HeroGround = new Dictionary<string, (string, double)>
        {
            ["vorgrim"] = ("Sig_Ilsabet_Run", 6.0),   // the jog's own legs under another arm
        };
        static bool Ground(string clip, string hero, out double g)
        {
            g = 0;
            if (clip == null) return false;
            if (hero != null && HeroGround.TryGetValue(hero, out var h) && h.clip == clip) { g = h.speed; return true; }
            return GroundSpeed.TryGetValue(clip, out g);
        }

        public static double Time(double dist) => Clamp(dist / Speed, MinTime, MaxTime);
        public static double BackTime(double dist) => Clamp(dist / BackSpeed, BackMinTime, BackMaxTime);

        // Share of the distance covered at normalized time k (0-1): a trapezoid speed profile, accelerate over Ramp, steady,
        // slow over the last Ramp. Its peak speed is Peak x the average.
        public static double Progress(double k)
        {
            k = Clamp(k, 0, 1); double r = Ramp, v = 1 / (1 - r);   // peak speed in distance per unit time
            if (k < r) return 0.5 * v / r * k * k;
            if (k > 1 - r) { double q = 1 - k; return 1 - 0.5 * v / r * q * q; }
            return 0.5 * v * r + v * (k - r);
        }
        public static double Peak => 1 / (1 - Ramp);

        // Play speed for `clip` so its feet push at the steady speed of `dist` metres in `time` seconds, for a model drawn at
        // `scale`. Unknown clips play at 1.4 (the old run speed).
        public static double ClipSpeed(string clip, double dist, double time, double scale, string hero = null)
        {
            if (!Ground(clip, hero, out var g) || time <= 0) return 1.4;
            double ground = g * Math.Max(0.3, scale);
            return Clamp(dist / time * Peak / ground, MinClip, MaxClip);
        }
        // How fast the feet slide at the steady speed with that play speed (m/s; 0 = locked).
        public static double Slide(string clip, double dist, double time, double scale, string hero = null)
        {
            if (!Ground(clip, hero, out var g) || time <= 0) return double.NaN;
            return Math.Abs(dist / time * Peak - ClipSpeed(clip, dist, time, scale, hero) * g * Math.Max(0.3, scale));
        }

        static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
    }
}
