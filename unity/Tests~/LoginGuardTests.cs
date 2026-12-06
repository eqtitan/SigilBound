// The login calendar's clock rules (Core/LoginGuard.cs; QA S3-1 and the owner's stage 13 decision; lessons L195, L200):
// a clock that was set into the future never locks real days, no real day pays twice, and a player can't claim more
// days than real time allows (forward clock changes within one boot claim nothing; a reboot starts over).
using System;
using System.Linq;
using Sigilbound.Core;

static partial class RetentionTests
{
    sealed class FakeDevice
    {
        public DateTime Clock; public string Boot = "b1"; public long Up = 5 * 60_000;
        public void Pass(TimeSpan t) { Clock += t; Up += (long)t.TotalMilliseconds; } // real time passes (the clock follows)
        public void Reboot(TimeSpan after) { Clock += after; Boot = Boot + "r"; Up = 90_000; }
        public Game New(SaveData s = null) { var g = new Game(s, seed: 5) { Now = () => Clock, Uptime = () => (Boot, Up) }; if (s == null) g.StartWith("ysolde"); g.MigrateRetention(); return g; }
    }
    static DateTime Utc(int y, int m, int d, int h = 0, int min = 0) => new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc);
    static Game Reload(Game g, FakeDevice dev) => dev.New(SaveCodec.FromJson(SaveCodec.ToJson(g.S)));

    static void LoginClock(Action<bool, string> check)
    {
        // ---- honest daily play: claims at any hour, including just before and just after midnight ----
        var dev = new FakeDevice { Clock = Utc(2026, 12, 2, 23, 55) };
        var g = dev.New();
        bool first = g.ClaimCalendar() != null && g.ClaimCalendar() == null;
        dev.Pass(TimeSpan.FromMinutes(10)); // 00:05 the next day
        bool afterMidnight = g.LoginAvailable && g.ClaimCalendar() != null && !g.LoginAvailable;
        int claims = 0; bool twice = false;
        int[] hours = { 7, 22, 13, 1, 18, 9, 23, 0, 12, 6 };
        foreach (int h in hours)
        {
            var next = dev.Clock.Date.AddDays(1).AddHours(h).AddMinutes(3);
            g = Reload(g, dev); dev.Pass(next - dev.Clock);  // app closed and reopened, same boot
            if (g.ClaimCalendar() != null) claims++;
            twice |= g.ClaimCalendar() != null;
        }
        check(first && afterMidnight && claims == hours.Length && !twice && g.S.loginDay == 12,
            $"login clock: an honest daily player claims once every day at any hour, 23:55 then 00:05 included ({claims}/{hours.Length}, day {g.S.loginDay})");

        // ---- a reboot: the guard starts over, and an honest player is never blocked by it ----
        dev = new FakeDevice { Clock = Utc(2026, 12, 2, 12) }; g = dev.New(); g.ClaimCalendar();
        dev.Reboot(TimeSpan.FromHours(2)); g = Reload(g, dev);
        bool sameDayAfterReboot = !g.LoginAvailable;
        dev.Reboot(TimeSpan.FromHours(21)); g = Reload(g, dev); // 11:00 the next day, phone restarted overnight
        check(sameDayAfterReboot && g.LoginAvailable && g.ClaimCalendar() != null && g.ClaimCalendar() == null,
            "login clock: after a reboot the same day stays claimed and the next day can be claimed at once");

        // ---- clock set forward many times in one session: one claim, until real time reaches the next day ----
        dev = new FakeDevice { Clock = Utc(2026, 12, 2, 10) }; g = dev.New();
        int got = g.ClaimCalendar() != null ? 1 : 0;
        for (int i = 1; i <= 40; i++) { dev.Clock = dev.Clock.AddDays(1); dev.Up += 60_000; if (g.ClaimCalendar() != null) got++; }
        var reloaded = Reload(g, dev); bool reloadedRefused = reloaded.ClaimCalendar() == null; // closing the app doesn't help
        dev.Up += 14 * 3_600_000L;                                                              // 14 real hours later: past real midnight
        bool nextReal = reloaded.ClaimCalendar() != null && reloaded.ClaimCalendar() == null;
        check(got == 1 && reloadedRefused && nextReal && reloaded.S.loginDay == 2,
            $"login clock: a clock moved forward 40 times in one session claims once ({got}); the next claim comes when real time reaches the next day");

        // ---- clock set back: same session nothing; the dates already claimed never again ----
        dev = new FakeDevice { Clock = Utc(2026, 12, 6, 9) }; g = dev.New(); g.S.loginLast = "2026-12-05"; g.ClaimCalendar(); // claimed Dec 5 and Dec 6
        dev.Clock = dev.Clock.AddDays(-2); dev.Up += 60_000;
        bool backSession = !g.LoginAvailable && g.ClaimCalendar() == null;
        dev.Reboot(TimeSpan.Zero); g = Reload(g, dev); // still Dec 4 on the phone, after a restart
        bool backReboot = g.ClaimCalendar() != null;    // Dec 4 was never claimed: allowed once, it becomes the last claim
        bool toggles = true; // L195: back and forth between the claimed dates, a restart each time: nothing more
        foreach (var day in new[] { 6, 4, 5, 6, 4, 5 }) { dev.Reboot(TimeSpan.Zero); dev.Clock = Utc(2026, 12, day, 9); g = Reload(g, dev); toggles &= !g.LoginAvailable && g.ClaimCalendar() == null; }
        dev.Reboot(TimeSpan.Zero); dev.Clock = Utc(2026, 12, 7, 9); g = Reload(g, dev);
        check(backSession && backReboot && toggles && g.ClaimCalendar() != null && g.S.loginDay == 3,
            "login clock: a clock set back claims nothing in the same session; after a restart an unclaimed earlier day claims once; toggling between claimed dates never pays again; the next new day does");

        // ---- QA S3-1: a save whose last claim is in the future (a clock that was set ahead, then fixed) ----
        var oldJson = SaveCodec.ToJson(new FakeDevice { Clock = Utc(2026, 12, 5, 8) }.New().S).Replace("\"login\":{\"last\":\"\",\"day\":0}", "\"login\":{\"last\":\"2028-04-26\",\"day\":9}");
        check(oldJson.Contains("\"2028-04-26\""), "login clock: (setup) an old-format save with a last claim in 2028");
        dev = new FakeDevice { Clock = Utc(2026, 12, 5, 8) };
        var fut = dev.New(SaveCodec.FromJson(oldJson));
        bool futOk = fut.LoginAvailable && fut.ClaimCalendar() != null && fut.S.loginLast == "2026-12-05" && fut.S.loginDay == 10 && fut.ClaimCalendar() == null;
        dev.Pass(TimeSpan.FromDays(1));
        bool futNext = fut.ClaimCalendar() != null && fut.S.loginDay == 11;
        var futBack = Reload(fut, dev);
        check(futOk && futNext && futBack.S.loginRecent.Contains("2028-04-26") && futBack.S.loginGuard.claimBoot == "b1" && !futBack.LoginAvailable,
            "login clock: a last claim dated in the future no longer locks the calendar: today claims once and is recorded, then every real day after");
        // Without any monotonic clock (old behaviour kept for tools): the same recovery, and the dates rule still holds.
        var plain = new Game(SaveCodec.FromJson(oldJson), 1) { Now = () => Utc(2026, 12, 5, 8) };
        check(plain.ClaimCalendar() != null && plain.ClaimCalendar() == null && plain.S.loginLast == "2026-12-05",
            "login clock: the future-date recovery also works with no uptime clock, once a day");

        // ---- the same boot: the phone booted with a clock a year ahead, claimed, then the network fixed the clock ----
        dev = new FakeDevice { Clock = Utc(2027, 12, 5, 20) }; g = dev.New(); g.ClaimCalendar();            // claimed "2027-12-05" at 20:00
        dev.Clock = Utc(2026, 12, 5, 20, 1); dev.Up += 60_000;                                                // clock fixed a minute later
        bool waitSame = !g.LoginAvailable;                                                                    // that claim's midnight hasn't passed
        dev.Pass(TimeSpan.FromHours(4));                                                                      // real 00:01 Dec 6
        check(waitSame && g.LoginAvailable && g.ClaimCalendar() != null && g.S.loginLast == "2026-12-06" && g.ClaimCalendar() == null,
            "login clock: a clock fixed back within one session claims again once real time passes that claim's midnight");

        // ---- QA r2 S3-1: a clock that was BEHIND at the first open after a reboot, then corrected ----
        dev = new FakeDevice { Clock = Utc(2026, 12, 1, 9) }; g = dev.New();
        for (int d = 0; d < 10; d++) { if (d > 0) dev.Pass(TimeSpan.FromDays(1)); g.ClaimCalendar(); }       // Dec 1-10 claimed
        dev.Reboot(TimeSpan.FromHours(20)); dev.Clock = dev.Clock.AddDays(-5); g = Reload(g, dev);          // real Dec 11 05:00, phone says Dec 6
        bool behindNothing = !g.LoginAvailable;                                                              // Dec 6 was claimed
        dev.Clock = dev.Clock.AddDays(5); dev.Up += 60_000;                                                  // the clock is corrected
        bool corrected = g.ClaimCalendar() != null && g.S.loginLast == "2026-12-11" && g.ClaimCalendar() == null;
        dev.Pass(TimeSpan.FromDays(1));
        bool nextDay = g.ClaimCalendar() != null && g.S.loginLast == "2026-12-12";
        // ...and the way out opens no extra day: the next day after the furthest claim, and only after real midnight.
        dev.Clock = dev.Clock.AddDays(1); dev.Up += 60_000; bool held = g.ClaimCalendar() == null;
        dev.Clock = dev.Clock.AddDays(5); dev.Up += 60_000; held &= g.ClaimCalendar() == null;
        check(behindNothing && corrected && nextDay && held,
            "login clock: a clock behind at the first open after a reboot and then corrected claims today at once and every real day after; the correction opens no extra day in the same session");

        // ---- QA r2 S4-4: a damaged guard in the save never throws and never locks ----
        bool noThrow = true, claimsOk = true;
        foreach (var (aWall, aUp, nextUp) in new[] { (long.MaxValue, 1L, 0L), (-5_000_000_000_000L, 1L, 0L), (9_000_000_000_000_000L, -7L, 0L), (1_764_000_000_000L, 1L, long.MaxValue), (1_764_000_000_000L, long.MaxValue, long.MinValue) })
        {
            dev = new FakeDevice { Clock = Utc(2026, 12, 5, 9) };
            var bad = dev.New(); bad.S.loginLast = "2026-12-04"; bad.S.loginGuard = new LoginGuardSave { boot = dev.Boot, anchorWall = aWall, anchorUp = aUp, claimBoot = dev.Boot, nextUp = nextUp };
            try { var back2 = Reload(bad, dev); string t = back2.LoginToday; claimsOk &= back2.LoginAvailable && t == "2026-12-05" && back2.ClaimCalendar() != null; }
            catch (Exception) { noThrow = false; }
        }
        check(noThrow && claimsOk, "login clock: a damaged anchor or wait in the save (out-of-range times) is treated as missing: no error, today can be claimed");

        // ---- saves: old saves read with no guard; the guard and the recent dates survive a save and load ----
        var json = SaveCodec.ToJson(g.S);
        var round = SaveCodec.FromJson(json);
        check(json.Contains("\"recent\":[") && json.Contains("\"guard\":{") && round.loginGuard.claimBoot == g.S.loginGuard.claimBoot && round.loginGuard.nextUp == g.S.loginGuard.nextUp
              && round.loginRecent.SequenceEqual(g.S.loginRecent) && SaveCodec.ToJson(round) == json,
            "login clock: the recent dates and the guard round-trip in the save");
        var fresh = SaveCodec.ToJson(new Game(new SaveData(), 1).S);
        check(fresh.Contains("\"login\":{\"last\":\"\",\"day\":0}") && SaveCodec.FromJson(fresh).loginGuard.IsEmpty,
            "login clock: a save that never claimed writes the login block exactly as before (old builds read it unchanged)");
    }
}
