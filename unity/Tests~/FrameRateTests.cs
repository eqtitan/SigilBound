// Frame rate (owner decision 2026-11-27): 60 by default, the screen's 90/120 Hz as a choice, 30 for
// auto-replay, Low and a warm phone.
using System;
using Sigilbound.Core;

static class FrameRateTests
{
    public static void Run(Action<bool, string> check)
    {
        check(FrameRate.Mode(null) == "60" && FrameRate.Mode("") == "60" && FrameRate.Mode("auto") == "60", "fps: the default (and the old Auto) is 60");
        check(FrameRate.Mode("high") == "high" && FrameRate.Mode("30") == "30" && FrameRate.Mode("60") == "60", "fps: saved choices are kept");
        check(FrameRate.Target("60", 120, 2, false, false) == 60 && FrameRate.Target("60", 50, 2, false, false) == 50, "fps: 60 on a 120 Hz phone (the screen's rate if lower)");
        check(FrameRate.Target("high", 120, 2, false, false) == 120 && FrameRate.Target("high", 90, 2, false, false) == 90 && FrameRate.Target("high", 144, 3, false, false) == 120, "fps: the high choice is the screen's 90 or 120");
        check(FrameRate.Target("high", 120, 2, false, false, 60) == 60, "fps: high steps down to 60 when the phone can't hold it");
        check(FrameRate.Target("high", 120, 3, false, true) == 30 && FrameRate.Target("60", 120, 2, false, true) == 30, "fps: auto-replay runs at 30 whatever the choice");
        check(FrameRate.Target("high", 120, 0, false, false) == 30 && FrameRate.Target("60", 120, 2, true, false) == 30 && FrameRate.Target("30", 120, 2, false, false) == 30, "fps: Low, a warm phone and the battery choice run at 30");
        AutoTierChecks(check);
    }

    // Auto tier (phone check on build 2128: SM-X700 stuck on Low after one slow stretch, the team screen's
    // 167 ms figure builds counted as slow frames).
    static void AutoTierChecks(Action<bool, string> check)
    {
        // Feeds 4 s of frames at fps (one optional stall frame), returns the window's fps.
        static float Win(AutoTier a, float fps, float stall = 0)
        {
            float r = -1, t = 0;
            if (stall > 0) { r = a.Frame(stall); t += stall; }
            while (t < AutoTier.WindowSec) { float dt = 1f / fps; r = a.Frame(dt); t += dt; }
            return r;
        }

        var a = new AutoTier();
        a.Applied(0, 2);
        float w = Win(a, 60);
        check(w > 55 && w < 65, "auto tier: a smooth 4 s window reports its fps");
        check(Win(a, 60, 0.4f) < 0, "auto tier: a window holding a load stall (0.4 s frame) is skipped");
        check(a.Window(5, 40, 2, 60, "60", false) == 1, "auto tier: High drops to Medium when 60 isn't held");

        // On Low (30 fps cap) holding 30 says nothing about 60, so the old rule never left Low.
        a = new AutoTier();
        a.Applied(0, 0);
        check(a.Window(30, 30, 0, 30, "60", false) == 0, "auto tier: Low waits before trying Medium");
        check(a.ProbeAt == AutoTier.FirstWait, "auto tier: first try of Medium comes 60 s after landing on Low");
        check(a.Window(61, 30, 0, 30, "60", false) == 1 && a.Probing, "auto tier: after the wait Low tries Medium");
        a.Applied(61, 1);
        check(a.Window(70, 40, 1, 60, "60", false) == 0 && a.ProbeWait == 120f, "auto tier: a try that fails in its first 30 s doubles the wait");
        a.Applied(70, 0);
        check(a.ProbeAt == 190f && a.Window(150, 30, 0, 30, "60", false) == 0 && a.Window(191, 30, 0, 30, "60", false) == 1, "auto tier: the next try waits 120 s");
        a = new AutoTier(); a.Applied(0, 0);
        float now = 0;
        for (int i = 0; i < 6; i++) { now = a.ProbeAt + 1; a.Window(now, 30, 0, 30, "60", false); a.Applied(now, 1); now += 5; a.Window(now, 40, 1, 60, "60", false); a.Applied(now, 0); }
        check(a.ProbeWait == AutoTier.MaxWait, "auto tier: the wait doubles up to 8 minutes, no further");
        now = a.ProbeAt + 1; a.Window(now, 30, 0, 30, "60", false); a.Applied(now, 1);
        check(a.Window(now + 31, 58, 1, 60, "60", false) == 1 && !a.Probing && a.ProbeWait == AutoTier.FirstWait, "auto tier: Medium held for 30 s keeps it and resets the wait");
        check(a.Window(now + 100, 59.5f, 1, 60, "60", false) == 2, "auto tier: an easy Medium still climbs to High");

        a = new AutoTier(); a.Applied(0, 0);
        check(a.Window(100, 30, 0, 30, "60", true) == 0, "auto tier: a warm phone stays on Low");
        check(a.Window(5, 29.5f, 0, 30, "30", false) == 1, "auto tier: with the 30 fps choice, Low steps up on a held 30");
        a = new AutoTier(); a.Applied(0, 1);
        check(a.Window(5, 40, 1, 60, "60", false) == 0 && a.ProbeWait == AutoTier.FirstWait, "auto tier: a normal drop to Low is not a failed try");
    }
}
