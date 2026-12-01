// PLAN step 149: the switches and timing lines behind the transition fixes (Core/PerfPolicy.cs).
// SBPERF lines name each heavy main-thread step with its time, so a phone check spike carries the step that caused it
// ([perf] tags, PhoneCheckRun.cs), and the perf tour (ShotsMode -sbShotsPerf) compares the old and new behaviour in one build.
using System;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class PerfLog
    {
        // On: the step 149 behaviour (unload at quiet moments, one figure set-up per frame, the menu arena kept during a
        // battle). Off: the old behaviour, for the perf tour's "before" pass. Never off in normal play.
        public static bool Spread = true;
        // True while a battle is being fought (set by App): the unload never runs then.
        public static Func<bool> BattleRunning = () => false;
        public static float LastScreenChange = -100f, LastLoad = -100f;
        public static void ScreenChanged() => LastScreenChange = Time.unscaledTime;
        public static void Loading() => LastLoad = Time.unscaledTime;

        public static double Ms(long startTicks) => (System.Diagnostics.Stopwatch.GetTimestamp() - startTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        public static long Now => System.Diagnostics.Stopwatch.GetTimestamp();
        // Logs "SBPERF <what>" when the step took at least minMs (small steps stay out of the log).
        public static void Line(string what, double ms, double minMs = 2.0)
        {
            if (ms >= minMs) Debug.Log($"SBPERF {what} {ms:0.0} ms");
        }
    }
}
