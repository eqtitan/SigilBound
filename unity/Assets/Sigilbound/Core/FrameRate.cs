// Frame-rate rules (owner decision 2026-11-27, PMO D2; Client/Quality.cs applies them). Unity-free so
// Tests~ can check them.
using System;

namespace Sigilbound.Core
{
    public static class FrameRate
    {
        // Saved choice: "60" (default), "high" (the screen's 90/120 Hz) or "30". Anything else, including
        // the old "auto" (match the screen, the default until 2026-11-27), reads as 60.
        public static string Mode(string saved) => saved == "30" || saved == "high" ? saved : "60";

        // The "high" choice: the screen's rate up to 120 (90 on a 90 Hz panel).
        public static int HighHz(int displayHz) => Math.Min(displayHz, 120);

        // Low tier, a warm phone and auto-replay force 30; otherwise the choice. loweredHz: "high" stepped
        // down to 60 because the phone couldn't hold the screen rate (0 = not lowered).
        public static int Target(string mode, int displayHz, int tier, bool thermal, bool replay, int loweredHz = 0) =>
            tier == 0 || thermal || replay || mode == "30" ? 30
            : mode == "high" ? (loweredHz > 0 ? loweredHz : HighHz(displayHz))
            : Math.Min(60, displayHz);
    }

    // Auto graphics tier: Client/Quality.cs averages the frame rate over 4 s windows and asks Window() for the
    // next tier. Two faults from the owner's phone check on build 2128 (SM-X700, Adreno 730, stuck on Low):
    // (1) Low caps at 30 fps, so holding the player's 60 there can never be measured and Low was a one-way
    // ratchet. Now Low tries Medium after a wait (60 s, doubling on each failed try up to 8 minutes; a try
    // fails if Medium drops within its first 30 s). (2) A window that holds a load stall (a frame over 0.25 s:
    // the team screen building figures, an arena painting its scenery) is skipped, so loading never counts as
    // "can't hold the frame rate".
    public sealed class AutoTier
    {
        public const float WindowSec = 4f, StallSec = 0.25f, FirstWait = 60f, MaxWait = 480f, ProbeHold = 30f, NoUpAfterDrop = 60f;
        public float ProbeWait { get; private set; } = FirstWait;
        public float ProbeAt { get; private set; } = -1f;    // when Low next tries Medium (-1: not on Low)
        public bool Probing { get; private set; }            // on Medium after a try from Low, not yet confirmed
        float _probeSince = -1f, _noUpUntil;
        float _acc; int _frames; bool _stalled;

        // Call after every tier change takes effect (also the first one).
        public void Applied(float now, int tier)
        {
            Reset();
            if (tier == 0) { Probing = false; ProbeAt = now + ProbeWait; }
            else { ProbeAt = -1f; if (Probing) _probeSince = now; }
        }

        public void Reset() { _acc = 0; _frames = 0; _stalled = false; }
        public void HoldUp(float until) { if (until > _noUpUntil) _noUpUntil = until; }

        // One frame. Returns the window's average fps once 4 s are in, -1 otherwise; a window with a load stall
        // returns -1 and starts over.
        public float Frame(float dt)
        {
            if (dt > StallSec) _stalled = true;
            _acc += dt; _frames++;
            if (_acc < WindowSec) return -1f;
            float fps = _stalled ? -1f : _frames / _acc;
            Reset();
            return fps;
        }

        // The tier after one window. from: the current (or pending) tier; target: the fps the game aims for now
        // (30 on Low); mode: the saved fps choice. Auto goes up to High (2) only; Ultra is manual.
        public int Window(float now, float fps, int from, int target, string mode, bool thermal)
        {
            if (fps < target * 0.85f && from > 0)
            {
                _noUpUntil = now + NoUpAfterDrop;
                if (Probing && from == 1) { Probing = false; ProbeWait = Math.Min(MaxWait, ProbeWait * 2f); }
                return from - 1;
            }
            if (Probing && _probeSince >= 0 && now - _probeSince >= ProbeHold) { Probing = false; ProbeWait = FirstWait; }
            if (thermal || from >= 2) return from;
            if (from == 0)
            {
                // The battery choice runs at 30 on every tier, so there the window does measure Medium's target.
                if (mode == "30") return fps > 30 * 0.97f && now > _noUpUntil ? 1 : 0;
                if (ProbeAt >= 0 && now >= ProbeAt) { Probing = true; return 1; }
                return 0;
            }
            return fps > target * 0.97f && now > _noUpUntil ? from + 1 : from;
        }
    }
}
