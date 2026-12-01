// PLAN step 149: when heavy main-thread work that cannot be split may run, and how the phone check and the perf tour
// tell a hitch from a slow frame. Unity-free so Tests~ can check it (PerfPolicyTests).
// The owner's first phone check (Galaxy S26+, build 299) had five spikes of 67-133 ms, all at transitions: battle start,
// the Titan's arrival and going back to Home. At those moments one frame did all of: Resources.UnloadUnusedAssets (a full
// GC plus a mark of every loaded object, 11-44 ms on the CI runner, 32 times in one smoke tour), the arena's rebuild with its
// runtime static batch, and the set-up of every figure whose model had just arrived (instantiate, avatar, colliders, springs).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public static class PerfPolicy
    {
        // The unload waits for a quiet moment: no battle running, no model loading and no screen change for this long.
        public const float QuietSeconds = 1.5f;
        // ...and runs at most this often (it used to run on every screen change, throttled to 3 s).
        public const float UnloadEverySeconds = 15f;

        // Whether a pending unload (asked at askedAt, -1 when none) may run now. spread false = the old behaviour: at once,
        // throttled to 3 s (the perf tour's "before" pass and a fallback switch).
        public static bool UnloadNow(bool spread, float now, float askedAt, float lastUnload, float lastScreenChange, float lastLoad, bool battleRunning)
        {
            if (askedAt < 0) return false;
            if (!spread) return now - lastUnload > 3f;
            if (battleRunning) return false;
            if (now - lastUnload < UnloadEverySeconds) return false;
            return now - askedAt >= QuietSeconds && now - lastScreenChange >= QuietSeconds && now - lastLoad >= QuietSeconds;
        }

        // A hitch, whatever the device's normal frame: a frame more than HitchFactor times its step's median. On a phone at
        // 30 fps that is about the 50 ms spike line; on the CI runner (software GL, 100+ ms frames) it still finds the frames
        // where the CPU did something big, which the fixed 50 ms line cannot.
        public const float HitchFactor = 2f;

        public static float Median(IReadOnlyList<float> ms)
        {
            if (ms == null || ms.Count == 0) return 0;
            var s = ms.OrderBy(x => x).ToArray();
            return s.Length % 2 == 1 ? s[s.Length / 2] : (s[s.Length / 2 - 1] + s[s.Length / 2]) / 2f;
        }

        // Frames over HitchFactor x median, and the time they took beyond that line (ms): the part a player sees as a stall.
        public static (int count, float excessMs) Hitches(IReadOnlyList<float> ms)
        {
            float med = Median(ms), line = med * HitchFactor;
            if (med <= 0) return (0, 0);
            int n = 0; float excess = 0;
            foreach (var m in ms) if (m > line) { n++; excess += m - line; }
            return (n, excess);
        }
    }
}
