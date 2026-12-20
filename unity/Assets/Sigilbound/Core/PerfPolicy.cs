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

        // High-detail glTF imports (Client/HeroModels.cs LoadHd, LoadPacer). The team screen preloads a stage's enemies, eight
        // imports at once; their main-thread chunks stacked in single frames on top of a texture upload or figure set-up
        // (phone check build 2128, SM-X700 on Low: team step 21 fps avg, 1% low 7, 27 hitches up to 134 ms).
        // One import at a time; a stuck one (its coroutine gone) stops holding the others back after this long.
        public const float GltfGateSeconds = 10f;
        // Main-thread time paced imports may use per frame before their next break point waits a frame (a sixth of a
        // 30 fps frame). glTFast's own budget (half a frame) still applies on top.
        public const double GltfFrameBudgetMs = 5.0;
        // A single uninterruptible slice this long gets its own SBPERF line, in the frame it ran.
        public const double GltfSliceLogMs = 8.0;

        public static bool GltfMayStart(bool spread, bool busy, float now, float busySince)
            => !spread || !busy || now - busySince >= GltfGateSeconds;

        // Whether a paced import waits at a break point: the frame's heavy slot (one upload, LOD build or figure set-up per
        // frame) is taken, or paced glTF work already used this frame's budget. spread false: never (the old behaviour).
        public static bool GltfDefer(bool spread, bool heavySlotTaken, double gltfMsThisFrame)
            => spread && (heavySlotTaken || gltfMsThisFrame >= GltfFrameBudgetMs);

        // Block stand-ins in battle (L427). A unit's block stand-in shows when its model is late. The clock used to start
        // when the view was made, so with one import at a time (L419) the last units of a cold stage waited out the
        // imports queued ahead of them and showed blocks. The clock now runs only while that unit's own import is not
        // waiting its turn; a hard cap still shows the stand-in if the queue never moves.
        public const double StandInSeconds = 5.0, TitanStandInSeconds = 8.0, StandInCapSeconds = 20.0;
        public static bool StandInDue(double ownSeconds, double totalSeconds, bool titan)
            => ownSeconds >= (titan ? TitanStandInSeconds : StandInSeconds) || totalSeconds >= StandInCapSeconds;

        // The battle's opening beat (BattleController.Loop) waits for the units' models: at least IntroMinSeconds of game
        // time as before, and while any model is still loading up to IntroHoldSeconds of real time from the battle's
        // start, so an intro that already ran (lair reveal, Titan) uses up the hold.
        public const double IntroMinSeconds = 0.5, IntroHoldSeconds = 4.0;
        public static bool IntroHoldDone(double gameSecondsSinceIntro, double realSecondsSinceStart, bool modelsPending)
            => gameSecondsSinceIntro >= IntroMinSeconds && (!modelsPending || realSecondsSinceStart >= IntroHoldSeconds);

        // Unity-free model of the import queue for the tests: imports run one at a time in order, each taking its time;
        // returns, per unit, when its import starts and ends (seconds from the battle's start).
        public static (double start, double end)[] QueueTimes(IReadOnlyList<double> importSeconds, double firstStart = 0)
        {
            var r = new (double, double)[importSeconds.Count]; double t = firstStart;
            for (int k = 0; k < importSeconds.Count; k++) { r[k] = (t, t + importSeconds[k]); t += importSeconds[k]; }
            return r;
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
