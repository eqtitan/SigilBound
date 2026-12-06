// Retention layer, stage R2 (PLAN step 156, docs/sigilbound/design/RETENTION.md sections 2, 4a and 7): the login
// calendar with milestone heroes (it replaces the 7-day login cycle) and Renown, the account level with a reward every
// 5 levels. Both live under the optional "retention" save key (SaveCodec): "calendar": { "milestones": [...] } and
// "renown": { "xp", "claimed", "winsDay", "winsToday" }. The calendar day itself stays S.loginDay / S.loginLast.
using System;
using System.Collections.Generic;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public sealed class MilestoneDef { public int Day; public string Hero; }

    [Serializable] public sealed class CalendarSave
    {
        public List<string> milestones = new List<string>(); // hero ids granted by a milestone day (each at most once)
    }

    [Serializable] public sealed class RenownSave
    {
        public int xp;
        public List<int> claimed = new List<int>();          // levels whose reward was taken
        public string winsDay = ""; public int winsToday;    // battle wins that paid Renown today (cap WinCapPerDay)
    }

    // One calendar claim: the day claimed (1-based, days logged in, not a streak), its reward, and the milestone hero
    // when that day has one (the hero replaces the cell's reward).
    public sealed class CalendarClaim
    {
        public int Day; public Reward Reward; public HeroSave Hero; public MilestoneDef Milestone;
        // Stage R4: what the same login paid in each running Hunt's Muster (Core/Hunts.cs), shown with the claim.
        public List<(LiveEvent hunt, Reward reward, HeroSave hero)> Hunts = new List<(LiveEvent, Reward, HeroSave)>();
        // Live ops LO1: what the same login paid in each running login campaign (Core/Events.cs).
        public List<(LiveEvent ev, Reward reward, int claim)> Events = new List<(LiveEvent, Reward, int)>();
    }

    public static class Calendar
    {
        public const int PageDays = 30;
        // The largest login day a save may carry (about 270 years of daily claims); a damaged save is clamped to it (QA r3 N9).
        public const int MaxLoginDay = 100_000;
        static Reward Rw(int gold = 0, int worn = 0, int mystic = 0, int radiant = 0, int tome = 0) =>
            new Reward { Gold = gold, Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome };

        // RETENTION.md section 2 (owner-approved 2026-12-01); retention-econ.mjs WEEK_ROW and PAGE hold the same table.
        static readonly Reward[] WeekRow = { Rw(gold: 3000), Rw(worn: 3), Rw(gold: 5000), Rw(mystic: 1), Rw(gold: 6000, worn: 2), Rw(mystic: 2), Rw(radiant: 1) };
        public static readonly Reward[] Page = WeekRow.Concat(WeekRow).Concat(WeekRow).Concat(WeekRow).Concat(new[] { Rw(gold: 10000, tome: 1), Rw(radiant: 1, tome: 1) }).ToArray();

        // Decision D1: Selene (7), Lucan (30), Seraphine (60), Ulfgar (90), Azura (120). They stay in the summon pools.
        public static readonly MilestoneDef[] Milestones =
        {
            new MilestoneDef { Day = 7, Hero = "selene" }, new MilestoneDef { Day = 30, Hero = "lucan" }, new MilestoneDef { Day = 60, Hero = "seraphine" },
            new MilestoneDef { Day = 90, Hero = "ulfgar" }, new MilestoneDef { Day = 120, Hero = "azura" },
        };

        // Day n (1-based) sits on page (n-1)/30 at cell (n-1)%30; every page repeats the same rewards forever.
        public static int PageOf(int day) => Math.Max(0, day - 1) / PageDays;
        public static int FirstDayOfPage(int page) => page * PageDays + 1;
        public static Reward CellReward(int day) => Page[Math.Max(0, day - 1) % PageDays];
        public static MilestoneDef MilestoneOn(int day) => Milestones.FirstOrDefault(m => m.Day == day);
        // The next milestone on or after this day, or null after the last one.
        public static MilestoneDef NextMilestone(int fromDay) => Milestones.FirstOrDefault(m => m.Day >= fromDay);
    }

    public static class Renown
    {
        // RETENTION.md section 4a: Renown to the next level = 150 + 25 x level. Sources are once-a-day or once-ever.
        public const int DailyQuest = 10, DailyAll = 20, Login = 10, WeeklyQuest = 25, WeeklyAll = 50, MonthlyQuest = 60, MonthlyAll = 120,
            FirstClear = 15, FirstClearBoss = 40, HardClear = 20, Achievement = 50, Win = 2, WinCapPerDay = 30, RewardEvery = 5;

        public static int ToNext(int level) => 150 + 25 * level;
        // Total Renown to reach a level from level 1 (level 10: 2,475; level 100: 138,600).
        public static long TotalFor(int level) { long t = 0; for (int l = 1; l < level; l++) t += ToNext(l); return t; }
        public static int LevelOf(long xp)
        {
            int level = 1; long need = ToNext(1);
            while (xp >= need) { xp -= need; level++; need = ToNext(level); }
            return level;
        }

        static Reward Rw(int gold = 0, int worn = 0, int mystic = 0, int radiant = 0, int tome = 0) =>
            new Reward { Gold = gold, Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome };
        // Levels 5-100 (owner-approved table); every 5 levels past 100: 2 Mystic and 1 Tome, forever.
        static readonly Dictionary<int, Reward> Table = new Dictionary<int, Reward>
        {
            [5] = Rw(worn: 5), [10] = Rw(gold: 10000, tome: 1), [15] = Rw(mystic: 2), [20] = Rw(worn: 5, tome: 1), [25] = Rw(radiant: 1),
            [30] = Rw(mystic: 3), [35] = Rw(tome: 2), [40] = Rw(gold: 30000, mystic: 3), [45] = Rw(tome: 2), [50] = Rw(radiant: 2),
            [55] = Rw(mystic: 4), [60] = Rw(gold: 40000, tome: 2), [65] = Rw(mystic: 4), [70] = Rw(tome: 3), [75] = Rw(radiant: 2),
            [80] = Rw(mystic: 5), [85] = Rw(tome: 3), [90] = Rw(gold: 60000, mystic: 5), [95] = Rw(tome: 3), [100] = Rw(radiant: 3, tome: 3),
        };
        public static Reward RewardAt(int level)
        {
            if (level < RewardEvery || level % RewardEvery != 0) return null;
            return Table.TryGetValue(level, out var r) ? r : Rw(mystic: 2, tome: 1);
        }

        // What an existing save already proves (RETENTION.md section 7 migration): claimed achievements, cleared campaign
        // stages (boss first clears pay more), Hard stages and login days. Battle wins and quests aren't counted back.
        public static int FromSave(SaveData s)
        {
            long xp = 0;
            for (int i = 0; i < s.cleared; i++) xp += Game.IsBossStage(i) ? FirstClearBoss : FirstClear;
            xp += (long)s.hardCleared * HardClear + (long)(s.ach?.Count ?? 0) * Achievement + (long)Math.Max(0, s.loginDay) * Login;
            return (int)Math.Min(int.MaxValue, xp);
        }
    }

    public sealed partial class Game
    {
        // Brings a save that has no calendar or Renown block up to date, once: Renown from what the save proves, and the
        // milestone heroes for days already logged in (decision D2: testers past day 7 or 30 get those heroes once).
        // Returns the heroes granted (empty when nothing was owed). Safe to call often.
        public List<HeroSave> MigrateRetention()
        {
            var granted = new List<HeroSave>();
            var r = S.retention ??= new RetentionSave();
            if (r.renown == null) r.renown = new RenownSave { xp = Renown.FromSave(S) };
            if (r.calendar == null)
            {
                r.calendar = new CalendarSave();
                if (S.started)
                    foreach (var m in Calendar.Milestones)
                        if (m.Day <= S.loginDay && Hero(m.Hero) != null) { granted.Add(AddHero(m.Hero)); r.calendar.milestones.Add(m.Hero); }
            }
            return granted;
        }
        RenownSave RenownState { get { MigrateRetention(); return S.retention.renown; } }
        CalendarSave CalendarState { get { MigrateRetention(); return S.retention.calendar; } }

        // ---------- calendar ----------
        // The day the next claim is for (1-based), and the day shown as "today" on the page (today's claim, or the last
        // one once claimed).
        public int CalendarNextDay => S.loginDay + 1;
        public int CalendarShownDay => LoginAvailable ? S.loginDay + 1 : Math.Max(1, S.loginDay);
        public bool MilestoneGranted(MilestoneDef m) => CalendarState.milestones.Contains(m.Hero);
        // The next milestone still to come ("Seraphine in 18 days"), and the days of logging in left until it.
        public MilestoneDef CalendarNextMilestone => Calendar.Milestones.FirstOrDefault(m => m.Day > S.loginDay);
        public int DaysUntil(MilestoneDef m) => m == null ? 0 : Math.Max(0, m.Day - S.loginDay - (LoginAvailable ? 1 : 0));

        public CalendarClaim ClaimCalendar()
        {
            if (!LoginAvailable) return null;
            MigrateRetention(); // before the day moves on (Renown counts login days already claimed)
            int day = S.loginDay + 1;
            var c = new CalendarClaim { Day = day, Milestone = Calendar.MilestoneOn(day) };
            S.loginDay = day; RecordLoginClaim(); // loginLast = today (Core/LoginGuard.cs)
            if (c.Milestone != null && Hero(c.Milestone.Hero) != null)
            {
                c.Reward = new Reward();
                if (!MilestoneGranted(c.Milestone)) { c.Hero = AddHero(c.Milestone.Hero); CalendarState.milestones.Add(c.Milestone.Hero); }
            }
            else { c.Milestone = null; c.Reward = Calendar.CellReward(day); Grant(c.Reward); }
            AddRenown(Renown.Login);
            c.Hunts = HuntLogin();
            c.Events = EventLogin();
            return c;
        }

        // ---------- Renown ----------
        public int RenownXp => RenownState.xp;
        public int RenownLevel => Renown.LevelOf(RenownState.xp);
        // Progress inside the current level: (have, need).
        public (int have, int need) RenownProgress
        {
            get { int lv = RenownLevel; return ((int)(RenownState.xp - Renown.TotalFor(lv)), Renown.ToNext(lv)); }
        }
        public void AddRenown(int n) { if (n > 0) { var r = RenownState; r.xp = (int)Math.Min(int.MaxValue, (long)r.xp + n); } }
        // A battle win: 2 Renown, for at most 30 wins a UTC day (replaying a stage all night earns nothing more).
        void RenownWin()
        {
            var r = RenownState;
            if (r.winsDay != Today) { r.winsDay = Today; r.winsToday = 0; }
            if (r.winsToday >= Renown.WinCapPerDay) return;
            r.winsToday++; AddRenown(Renown.Win);
        }
        public bool RenownClaimed(int level) => RenownState.claimed.Contains(level);
        public bool RenownReady(int level) => Renown.RewardAt(level) != null && level <= RenownLevel && !RenownClaimed(level);
        public int RenownReadyCount
        {
            get { int n = 0, lv = RenownLevel; for (int l = Renown.RewardEvery; l <= lv; l += Renown.RewardEvery) if (!RenownClaimed(l)) n++; return n; }
        }
        // The reward levels the strip shows: every 5 up to 100, then on past the player's level.
        public int RenownStripTop => Math.Max(100, (RenownLevel / Renown.RewardEvery + 4) * Renown.RewardEvery);
        public Reward ClaimRenown(int level)
        {
            if (!RenownReady(level)) return null;
            var rw = Renown.RewardAt(level);
            RenownState.claimed.Add(level); Grant(rw);
            return rw;
        }
    }
}
