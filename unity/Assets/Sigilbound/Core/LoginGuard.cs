// The login calendar's clock rules (stage 13 gate fixes, lessons L171, L176).
//
// 1. Dates. One claim per UTC day. A day already claimed (the last claim or one of the LoginRecentKeep before it) can
//    never be claimed again, so a clock moved back and forth between a few dates claims nothing more (L171). A last
//    claim dated AFTER today means the phone's clock was set ahead once and is now right again: today can be claimed
//    (if it was never claimed) and becomes the last claim, so a wrong clock never locks real days (QA S3-1, L176).
// 2. Elapsed time (owner decision, stage 13): a player can't claim more days than real time allows. The client gives
//    the game a monotonic clock (Uptime: a boot id and milliseconds since boot that keep counting while the phone
//    sleeps). Within one boot the login date can't run ahead of an anchor (device time + uptime at the boot's first
//    reading), so moving the clock forward does nothing; a clock set back is used as it is. A clock that was behind at
//    that first reading may still move the anchor forward up to the day after the furthest day ever claimed (a corrected
//    clock never costs days; it opens at most one new day). After a claim, the next
//    one waits until that claim's own midnight has really passed in uptime, so setting the clock back can't claim
//    again either. An honest player claiming at 23:55 can claim again at 00:00: the wait is never a fixed 20 hours.
//    A reboot starts a new anchor (uptime restarts), so the guard trusts the device clock once more; that costs a
//    cheater a reboot per extra day and never blocks an honest player.
// Without an Uptime clock (tests, tools) only the date rules apply. Saves: "login": { "last", "day" } as before, plus
// optional "recent" and "guard" written only once used; a save without them reads as "no guard yet".
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    [Serializable] public sealed class LoginGuardSave
    {
        public string boot = "";   // boot id of the anchor below
        public long anchorUp;      // uptime (ms) at the anchor
        public long anchorWall;    // device UTC time (ms since 1970) at the anchor
        public string claimBoot = ""; public long nextUp; // the boot of the last claim, and the uptime the next claim waits for
        public bool IsEmpty => string.IsNullOrEmpty(boot) && string.IsNullOrEmpty(claimBoot);
    }

    public sealed partial class Game
    {
        public const int LoginRecentKeep = 14;                  // earlier claim dates remembered besides loginLast
        public const long LoginClockSlackMs = 10 * 60 * 1000;   // device time may run this far ahead of the anchor (drift)

        // The monotonic clock (Client/App sets it): a boot id and milliseconds since boot, including deep sleep. Null, or
        // an empty boot id, or uptime <= 0, means "not available": only the date rules apply.
        public static Func<(string boot, long upMs)> DefaultUptime;   // set once by the client (Client/DeviceUptime)
        public Func<(string boot, long upMs)> Uptime = DefaultUptime;

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static long ToMs(DateTime t) => (t.ToUniversalTime() - Epoch).Ticks / TimeSpan.TicksPerMillisecond;
        static DateTime FromMs(long ms) => Epoch.AddTicks(ms * TimeSpan.TicksPerMillisecond);

        LoginGuardSave Guard => S.loginGuard ??= new LoginGuardSave();
        bool UptimeNow(out string boot, out long up)
        {
            boot = ""; up = 0;
            if (Uptime == null) return false;
            var u = Uptime(); boot = u.boot ?? ""; up = u.upMs;
            return boot.Length > 0 && up > 0;
        }

        // The time the login calendar goes by: the device clock, except that within one boot it can't run ahead of the
        // anchor plus the uptime since (forward clock changes are ignored until a reboot).
        public DateTime LoginNow
        {
            get
            {
                var dev = Now().ToUniversalTime();
                if (!UptimeNow(out var boot, out var up)) return dev;
                var g = Guard; long devMs = ToMs(dev);
                // A new boot, or an anchor no real clock could give (a damaged save: QA r2 S4-4), starts a new anchor.
                if (g.boot != boot || up < g.anchorUp || g.anchorUp < 0 || g.anchorWall < MinWallMs || g.anchorWall > MaxWallMs)
                { Anchor(g, boot, up, devMs); return dev; }
                long trusted = g.anchorWall + (up - g.anchorUp);
                if (trusted > MaxWallMs) { Anchor(g, boot, up, devMs); return dev; }
                if (devMs <= trusted + LoginClockSlackMs) return dev; // a clock set back is followed as it is
                // Ahead of the anchor. A clock that was behind at the boot's first reading and is now corrected (QA r2
                // S3-1) may move the anchor forward, but only up to the day after the furthest day ever claimed: that
                // opens at most one new day, and within the boot of the last claim the midnight wait still holds it.
                if (ForwardAllowed(dev)) { Anchor(g, boot, up, devMs); return dev; }
                return FromMs(trusted);
            }
        }
        public string LoginToday => Js.UtcDate(LoginNow);

        const long MinWallMs = 0, MaxWallMs = 4_102_444_800_000L;   // 1970 to 2100: anything else is a damaged anchor
        static void Anchor(LoginGuardSave g, string boot, long up, long devMs) { g.boot = boot; g.anchorUp = up; g.anchorWall = devMs; }
        // The furthest day ever claimed (the last claim or a recent one), or null before the first claim.
        string HighestClaimed
        {
            get
            {
                string h = IsUtcDate(S.loginLast) ? S.loginLast : null;
                if (S.loginRecent != null) foreach (var d in S.loginRecent) if (IsUtcDate(d) && (h == null || string.CompareOrdinal(d, h) > 0)) h = d;
                return h;
            }
        }
        bool ForwardAllowed(DateTime dev)
        {
            string h = HighestClaimed;
            if (h == null) return true;
            if (!DateTime.TryParseExact(h, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var hd)) return true;
            return string.CompareOrdinal(Js.UtcDate(dev), Js.UtcDate(hd.AddDays(1))) <= 0;
        }

        // Within the boot of the last claim, the next claim waits until that claim's midnight has passed in uptime.
        // A wait longer than a day can't come from a real claim (a damaged save): it is ignored.
        bool LoginWaiting => UptimeNow(out var boot, out var up) && Guard.claimBoot == boot && up < Guard.nextUp && Guard.nextUp - up <= 86_400_000L + LoginClockSlackMs;

        // One claim per UTC day; see the rules at the top of this file.
        public bool LoginAvailable
        {
            get
            {
                if (!IsUtcDate(S.loginLast)) return true;
                string today = LoginToday;
                if (today == S.loginLast || (S.loginRecent != null && S.loginRecent.Contains(today))) return false;
                return !LoginWaiting;
            }
        }

        // Records a claim made now: today becomes the last claim (also when the last one was dated in the future), the
        // previous date joins the recent list, and within this boot the next claim waits for today's midnight.
        void RecordLoginClaim()
        {
            var now = LoginNow; string today = Js.UtcDate(now);
            var recent = S.loginRecent ??= new List<string>();
            if (IsUtcDate(S.loginLast) && S.loginLast != today && !recent.Contains(S.loginLast)) recent.Add(S.loginLast);
            while (recent.Count > LoginRecentKeep) recent.RemoveAt(0);
            S.loginLast = today;
            if (UptimeNow(out var boot, out var up))
            {
                long toMidnight = ToMs(now.Date.AddDays(1)) - ToMs(now);
                Guard.claimBoot = boot; Guard.nextUp = up + Math.Max(0, toMidnight);
            }
        }
    }
}
