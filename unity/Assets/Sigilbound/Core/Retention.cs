// Retention layer, stage R1 (PLAN step 156, docs/sigilbound/design/RETENTION.md section 1): weekly and monthly quests
// on top of the dailies. Weekly quests reset Monday 00:00 UTC (the arena's week, Js.WeekKey), monthly quests on the
// 1st at 00:00 UTC. Progress is kept per counter (win, summon, ...) for each period, so one action counts toward the
// weekly and the monthly quest that share it. Saved under the optional "retention" root key (SaveCodec).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sigilbound.Core
{
    // What a period quest counts. "all" quests count the other quests of their period claimed.
    public enum PeriodCounter { Win, Summon, Upgrade, Titan, Dungeon, Arena, RankUp, DailyAll, WeeklyAll, All }
    public enum Period { Weekly, Monthly }

    public sealed class PeriodQuestDef
    {
        public string Id, Name; public Period Period; public PeriodCounter Counter; public int Goal; public Reward Reward;
        public int UnlockStage; // campaign stages cleared before it counts (dungeons 6, arena 12); 0 = always
    }

    [Serializable] public sealed class CounterSave { public string id; public int n; }

    [Serializable] public sealed class PeriodSave
    {
        public string key = "";                              // week start date (yyyy-MM-dd) or month (yyyy-MM)
        public List<CounterSave> n = new List<CounterSave>();
        public List<string> claimed = new List<string>();
        public int Get(string id) { foreach (var c in n) if (c.id == id) return c.n; return 0; }
        public void Add(string id, int k) { foreach (var c in n) if (c.id == id) { c.n += k; return; } n.Add(new CounterSave { id = id, n = k }); }
        public bool IsEmpty => n.Count == 0 && claimed.Count == 0;
    }

    [Serializable] public sealed class RetentionSave
    {
        public PeriodSave weekly = new PeriodSave(), monthly = new PeriodSave();
        // Stage R2 (Core/CalendarRenown.cs): null until Game.MigrateRetention fills them (a save from before R2 has neither).
        public CalendarSave calendar; public RenownSave renown;
        // Stage R4 (Core/Hunts.cs): Hunt progress, and the event clock (the launch day used before LiveOps.LaunchDate is set).
        public List<HuntSave> hunts = new List<HuntSave>(); public HuntClockSave huntClock;
        // Stage R3 (Core/Market.cs): the Lantern Market board, null until the market is first opened.
        public MarketSave market;
        // Live ops LO1 (Core/Events.cs): login-campaign claims per event id.
        public List<EventSave> events = new List<EventSave>();
        public bool IsDefault => weekly.IsEmpty && monthly.IsEmpty && calendar == null && renown == null && (hunts == null || hunts.Count == 0) && huntClock == null && market == null && (events == null || events.Count == 0);
    }

    public static class Retention
    {
        static Reward Rw(int gold = 0, int worn = 0, int mystic = 0, int radiant = 0, int tome = 0, int essence = 0) =>
            new Reward { Gold = gold, Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome, Essence = essence };
        static PeriodQuestDef Q(string id, Period p, string name, PeriodCounter c, int goal, Reward r, int unlock = 0) =>
            new PeriodQuestDef { Id = id, Period = p, Name = name, Counter = c, Goal = goal, Reward = r, UnlockStage = unlock };

        // RETENTION.md section 1 (owner-approved 2026-12-01); retention-econ.mjs holds the same tables.
        public static readonly PeriodQuestDef[] Weekly =
        {
            Q("w_daily5", Period.Weekly, "Finish all daily quests on 5 days", PeriodCounter.DailyAll, 5, Rw(gold: 10000, mystic: 2)),
            Q("w_win50", Period.Weekly, "Win 50 battles", PeriodCounter.Win, 50, Rw(gold: 15000, worn: 3)),
            Q("w_summon15", Period.Weekly, "Summon 15 heroes", PeriodCounter.Summon, 15, Rw(worn: 3, mystic: 1)),
            Q("w_gear15", Period.Weekly, "Upgrade gear 15 times", PeriodCounter.Upgrade, 15, Rw(gold: 15000)),
            Q("w_titan10", Period.Weekly, "Challenge the Titan 10 times", PeriodCounter.Titan, 10, Rw(mystic: 1)),
            Q("w_dungeon9", Period.Weekly, "Win 9 dungeon runs", PeriodCounter.Dungeon, 9, Rw(tome: 1), Trials.DungeonUnlock),
            Q("w_arena15", Period.Weekly, "Fight 15 arena battles", PeriodCounter.Arena, 15, Rw(gold: 10000, mystic: 1), Trials.ArenaUnlock),
            Q("w_all", Period.Weekly, "Finish all weekly quests", PeriodCounter.All, 7, Rw(gold: 20000, mystic: 2, tome: 1)),
        };
        public static readonly PeriodQuestDef[] Monthly =
        {
            Q("m_daily20", Period.Monthly, "Finish all daily quests on 20 days", PeriodCounter.DailyAll, 20, Rw(mystic: 2, radiant: 1)),
            Q("m_weekly3", Period.Monthly, "Finish all weekly quests 3 times", PeriodCounter.WeeklyAll, 3, Rw(mystic: 2, tome: 2)),
            Q("m_win200", Period.Monthly, "Win 200 battles", PeriodCounter.Win, 200, Rw(gold: 50000, mystic: 2)),
            Q("m_summon60", Period.Monthly, "Summon 60 heroes", PeriodCounter.Summon, 60, Rw(mystic: 3)),
            Q("m_rankup3", Period.Monthly, "Rank up heroes 3 times", PeriodCounter.RankUp, 3, Rw(tome: 2)),
            Q("m_dungeon30", Period.Monthly, "Win 30 dungeon runs", PeriodCounter.Dungeon, 30, Rw(tome: 2, essence: 150), Trials.DungeonUnlock),
            Q("m_all", Period.Monthly, "Finish all monthly quests", PeriodCounter.All, 6, Rw(radiant: 1, tome: 2)),
        };
        public static PeriodQuestDef[] Of(Period p) => p == Period.Weekly ? Weekly : Monthly;
        public static PeriodQuestDef Find(string id) => Weekly.Concat(Monthly).FirstOrDefault(q => q.Id == id);
        public static string Key(PeriodCounter c) => c.ToString().ToLowerInvariant();

        public static string WeekKey(DateTime now) => Js.WeekKey(now);
        public static string MonthKey(DateTime now) => now.ToUniversalTime().ToString("yyyy-MM", CultureInfo.InvariantCulture);
        // Whether the clock's period key starts a new period over the stored one: only when it is later (ordinal compare of
        // yyyy-MM-dd / yyyy-MM, which sort by date), or when the stored key isn't a date of that format.
        public static bool Starts(string now, string stored, string format) =>
            !DateTime.TryParseExact(stored ?? "", format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _) || string.CompareOrdinal(now, stored) > 0;
        // Next reset, UTC: the Monday after this week's, or the 1st of next month.
        public static DateTime NextReset(Period p, DateTime now)
        {
            var u = now.ToUniversalTime();
            if (p == Period.Monthly) return new DateTime(u.Year, u.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
            var start = DateTime.ParseExact(Js.WeekKey(now), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            return DateTime.SpecifyKind(start, DateTimeKind.Utc).AddDays(7);
        }
        // "2d 4h", "5h 12m", "12m": time left until the next reset.
        public static string ResetIn(Period p, DateTime now)
        {
            var left = NextReset(p, now) - now.ToUniversalTime();
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            if (left.TotalDays >= 1) return $"{(int)left.TotalDays}d {left.Hours}h";
            if (left.TotalHours >= 1) return $"{(int)left.TotalHours}h {left.Minutes}m";
            return $"{Math.Max(1, left.Minutes)}m";
        }
    }

    public sealed partial class Game
    {
        // Starts a new week or month when the clock has moved PAST the stored one (progress never carries over). A clock
        // that reads an earlier week or month (set back, or a phone booting with a stale time) keeps the stored period and
        // its progress and claims: it used to compare with != and start afresh in either direction, so one wrong reading
        // wiped a month of wins, and a clock moved back and forward again paid "Win 50 battles" twice (stage 13 QA N2,
        // lesson L171: compare dates by order and keep the last one seen). A stored key that isn't a date (a damaged
        // save) reads as "no period yet". Like the dailies, a clock moved forward still starts the next period.
        public RetentionSave EnsurePeriods()
        {
            var r = S.retention ??= new RetentionSave();
            r.weekly ??= new PeriodSave(); r.monthly ??= new PeriodSave();
            string wk = Retention.WeekKey(Now()), mo = Retention.MonthKey(Now());
            if (Retention.Starts(wk, r.weekly.key, "yyyy-MM-dd")) r.weekly = new PeriodSave { key = wk };
            if (Retention.Starts(mo, r.monthly.key, "yyyy-MM")) r.monthly = new PeriodSave { key = mo };
            return r;
        }
        PeriodSave PeriodOf(Period p) { var r = EnsurePeriods(); return p == Period.Weekly ? r.weekly : r.monthly; }

        // Counts one action toward this week's and this month's quests.
        public void BumpPeriod(PeriodCounter c, int k = 1)
        {
            if (k <= 0 || c == PeriodCounter.All) return;
            var r = EnsurePeriods(); string id = Retention.Key(c);
            r.weekly.Add(id, k); r.monthly.Add(id, k);
        }

        public bool PeriodUnlocked(PeriodQuestDef q) => S.cleared >= q.UnlockStage;
        // An "all" quest's goal is the other quests of its period that are open (a new player isn't held back by the arena).
        public int PeriodGoal(PeriodQuestDef q) =>
            q.Counter == PeriodCounter.All ? Retention.Of(q.Period).Count(o => o.Counter != PeriodCounter.All && PeriodUnlocked(o)) : q.Goal;
        public int PeriodProgress(PeriodQuestDef q)
        {
            var p = PeriodOf(q.Period);
            if (q.Counter == PeriodCounter.All)
                return Retention.Of(q.Period).Count(o => o.Counter != PeriodCounter.All && PeriodUnlocked(o) && p.claimed.Contains(o.Id));
            return p.Get(Retention.Key(q.Counter));
        }
        public bool PeriodClaimed(PeriodQuestDef q) => PeriodOf(q.Period).claimed.Contains(q.Id);
        public bool PeriodReady(PeriodQuestDef q) => PeriodUnlocked(q) && !PeriodClaimed(q) && PeriodProgress(q) >= PeriodGoal(q);
        public int PeriodReadyCount(Period p) => Retention.Of(p).Count(PeriodReady);
        public int PeriodClaimedCount(Period p) => Retention.Of(p).Count(PeriodClaimed);

        public Reward ClaimPeriod(string id)
        {
            var q = Retention.Find(id);
            if (q == null || !PeriodReady(q)) return null;
            PeriodOf(q.Period).claimed.Add(q.Id);
            Grant(q.Reward);
            bool all = q.Counter == PeriodCounter.All;
            AddRenown(q.Period == Period.Weekly ? (all ? Renown.WeeklyAll : Renown.WeeklyQuest) : (all ? Renown.MonthlyAll : Renown.MonthlyQuest));
            if (q.Period == Period.Weekly && q.Counter == PeriodCounter.All) BumpPeriodMonthOnly(PeriodCounter.WeeklyAll);
            return q.Reward;
        }
        // "Finish all weekly quests 3 times" is a monthly counter only (a week can't finish itself three times).
        void BumpPeriodMonthOnly(PeriodCounter c) => EnsurePeriods().monthly.Add(Retention.Key(c), 1);

        // Period counters that ride the daily quest counters (BumpQuest): the same actions, counted per week and month.
        static PeriodCounter? CounterForDaily(string id) => id switch
        {
            "win" => PeriodCounter.Win, "summon" => PeriodCounter.Summon, "upgrade" => PeriodCounter.Upgrade, "titan" => PeriodCounter.Titan, _ => (PeriodCounter?)null,
        };
    }
}
