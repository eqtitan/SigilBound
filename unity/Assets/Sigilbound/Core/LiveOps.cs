// Live ops: the post-launch event calendar, baked into the build (docs/sigilbound/design/LIVE_OPS.md).
// Pure C# (no UnityEngine) so Tests~ checks it. Player-facing names and hooks: the narrative lead's text, owner GO 2026-12-05
// (shared notes story-lo1-text.md), verbatim; ids stay as they are (analytics and saves key on them). Days count from launch day (day 0, UTC). Until LaunchDate is set no event
// is ever active, so this file changes nothing for players until the owner's GO and a launch date.
// Owner decisions this follows: D5 (event schedule baked into the APK), D6 (fully free: no paid element), D8 (featured heroes
// stay in the summon pools). The budget caps below come from liveops-econ.mjs; change a reward, re-run it, update both.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sigilbound.Core
{
    public enum EventKind { Hunt, Rift, RateUp, BossRush, TitanSeason, LoginCampaign, RenownRally, ThemeWeek, Chronicle }

    public sealed class LiveEvent
    {
        public string Id, Name, Hook;          // stable id (analytics and saves key on it), lore name, one-line hook
        public EventKind Kind;
        public int StartDay, Days;             // day 0 = launch day; open on StartDay .. StartDay + Days - 1 (UTC dates)
        public string Hero, Understudy;        // Hunt: featured Legendary + Epic understudy; RateUp: featured Legendary
        public Element? Theme;                 // ThemeWeek / Rift: the element of the week
        public string Music;                   // a key from LiveOps.MusicCues; a missing file plays the normal music
        public Reward[] Claims;                // LoginCampaign: one reward per claim day; Rift: one per stage first clear
        public Reward[] Tiers; public long[] TierAt; // BossRush (bosses beaten) / TitanSeason (best damage): best tier pays once
        public Reward Single;                  // ThemeWeek / Chronicle quest reward
        public int RenownWinCapBonus;          // RenownRally: extra daily battle-win Renown cap (RETENTION 4a: 30 wins)
        public bool InBudget = true;           // false only for Hunts, which RETENTION already counts
        public int EndDay => StartDay + Days - 1;
    }

    public static class LiveOps
    {
        // Set by the owner when the launch date is fixed (recommended: a Monday, so event weeks match the weekly-quest reset).
        public static readonly DateTime? LaunchDate = null;
        public const int HorizonDays = 84;      // the 12-week launch calendar
        public const double FeaturedShare = 0.5; // a rate-up's share of Legendary results; rarity odds never change

        // The event kinds the game can run so far (LIVE_OPS.md section 8): LO1 = Hunts and login campaigns. The Events hub
        // shows only these; later stages add Rift and Boss Rush (LO3), rate-ups, theme and Chronicle quests, Renown Rally (LO2),
        // Titan Seasons (LO4).
        public static readonly EventKind[] Playable = { EventKind.Hunt, EventKind.LoginCampaign };

        public static readonly string[] MusicCues =
            { "music_event_hunt", "music_event_rift", "music_event_bossrush", "music_event_titan_season", "music_event_festival", "" };
        // RETENTION's login-calendar milestone heroes (PR #79): never featured, so an event never duplicates a free hero.
        public static readonly string[] CalendarMilestoneHeroes = { "selene", "lucan", "seraphine", "ulfgar", "azura" };

        // Hard ceilings on what in-budget events can pay inside any 28 days, at top tiers (liveops-econ.mjs "Caps").
        public static readonly Reward WindowCap = new Reward { Gold = 150000, Common = 20, Mystic = 20, Radiant = 3, Tome = 7, Essence = 0 };

        static Reward G(int gold) => new Reward { Gold = gold };
        static Reward Rw(int gold = 0, int worn = 0, int mystic = 0, int radiant = 0, int tome = 0) =>
            new Reward { Gold = gold, Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome };
        static readonly long[] BossDepth = { 3, 6, 9, 12 };
        static Reward[] BossTiers() => new[] { G(5000), Rw(10000, mystic: 1), Rw(15000, mystic: 2), Rw(20000, mystic: 3, tome: 1) };
        static long[] TitanAt() => GameData.TitanTiers.Select(t => t.Dmg).ToArray();
        static Reward[] SeasonTiers() => new[] { G(10000), Rw(20000, mystic: 1), Rw(30000, mystic: 2, tome: 1), Rw(40000, mystic: 3, tome: 1), Rw(50000, mystic: 3, tome: 2), Rw(60000, mystic: 3, tome: 2, radiant: 1) };
        static Reward[] RiftStages(bool tome) => new[] { Rw(5000, 1), Rw(5000, 1), Rw(5000, 1), Rw(5000, 1), Rw(5000, 1), Rw(5000, mystic: 2, tome: tome ? 1 : 0) };

        static LiveEvent Hunt(int n, int day, string hero, string under, string hook) => new LiveEvent
        { Id = $"hunt-{n}-{hero}", Kind = EventKind.Hunt, Name = $"The Hunt for {GameData.Hero(hero)?.Name ?? hero}", Hook = hook, StartDay = day, Days = 42, Hero = hero, Understudy = under, Music = "music_event_hunt", InBudget = false };
        static LiveEvent Rift(int n, int day, Element e, bool tome) => new LiveEvent
        { Id = $"rift-{n}", Kind = EventKind.Rift, Name = $"The {e} Breach", Hook = $"A {e} shard-wind blows hard, and the Hollow ride in on it: six stages, first clears only.", StartDay = day, Days = 21, Theme = e, Music = "music_event_rift", Claims = RiftStages(tome) };
        static LiveEvent RateUp(int day, string hero) => new LiveEvent
        { Id = $"rateup-{hero}", Kind = EventKind.RateUp, Name = $"{GameData.Hero(hero)?.Name ?? hero} answers the call", Hook = "Half of every Legendary summoned is this hero; the odds of a Legendary stay the same.", StartDay = day, Days = 14, Hero = hero, Music = "" };
        static LiveEvent Boss(int n, int day) => new LiveEvent
        { Id = $"bossrush-{n}", Kind = EventKind.BossRush, Name = "The Echo Gauntlet", Hook = "The Hall of Echoes sends back every chapter boss, one after another. Your deepest run pays once.", StartDay = day, Days = 3, Music = "music_event_bossrush", Tiers = BossTiers(), TierAt = BossDepth };
        static LiveEvent Season(int n, int day, string name, string hook) => new LiveEvent
        { Id = $"titan-season-{n}", Kind = EventKind.TitanSeason, Name = name, Hook = hook, StartDay = day, Days = 28, Music = "music_event_titan_season", Tiers = SeasonTiers(), TierAt = TitanAt() };
        static LiveEvent Rally(int n, int day) => new LiveEvent
        { Id = $"renown-rally-{n}", Kind = EventKind.RenownRally, Name = "The Ringing · Renown Rally", Hook = "Bellspire's bells ring all weekend, once for every win: battle wins count for twice the Renown.", StartDay = day, Days = 3, Music = "", RenownWinCapBonus = 30 };
        static LiveEvent Week(int w, Element e) => new LiveEvent
        { Id = $"theme-week-{w}", Kind = EventKind.ThemeWeek, Name = $"{e} Week", Hook = $"Win 30 battles with a {e} hero in the team.", StartDay = (w - 1) * 7, Days = 7, Theme = e, Music = "", Single = Rw(mystic: 1) };
        static LiveEvent Chronicle(int n, int day) => new LiveEvent
        { Id = $"chronicle-{n}", Kind = EventKind.Chronicle, Name = "The Hunter's Chronicle", Hook = "Finish the Hunt's story chapter and every Breach stage.", StartDay = day, Days = 28, Music = "", Single = Rw(mystic: 1, tome: 1) };

        public static readonly LiveEvent[] Schedule = BuildSchedule();
        static LiveEvent[] BuildSchedule()
        {
            var e = new List<LiveEvent>
            {
                new LiveEvent { Id = "founders-week", Kind = EventKind.LoginCampaign, Name = "The Lamplighting", Hook = "The roadwardens are relighting the waystone lamps. Seven logins in your first two weeks light the whole road.", StartDay = 0, Days = 14, Music = "music_event_festival",
                    Claims = new[] { G(10000), Rw(worn: 5), Rw(mystic: 1), G(15000), Rw(mystic: 2), Rw(tome: 1), Rw(radiant: 2) } },
                Hunt(1, 0, "zephyrine", "astrid", "The Gale shard's spirit has been seen riding the storms over Stormcrown."),
                Rift(1, 7, Element.Gale, false), Boss(1, 11),
                RateUp(14, "vaelith"), Season(1, 14, "Season of Ash", "Kharvok wakes in ash, and Flame hits it less."), Rally(1, 25), Chronicle(1, 0),
                Hunt(2, 28, "nocturne", "ysra", "Something hunts the hunters after dark."),
                Rift(2, 35, Element.Shadow, true), Boss(2, 39),
                RateUp(42, "solenne"), Season(2, 42, "Season of Stone", "Kharvok's basalt hide sets hard as stone, and Tide hits it less."), Rally(2, 53), Chronicle(2, 28),
                new LiveEvent { Id = "lantern-festival", Kind = EventKind.LoginCampaign, Name = "The Night of Lamps", Hook = "Saltreach lights every lamp it owns, to show the Hollow the city still stands. Five logins while they burn.", StartDay = 42, Days = 14, Music = "music_event_festival",
                    Claims = new[] { G(5000), Rw(mystic: 1), G(5000), Rw(tome: 1), Rw(mystic: 2, radiant: 1) } },
                Hunt(3, 56, "aelira", "liora", "The drowned queen has been seen walking up out of the Sunken Cathedral."),
                Rift(3, 63, Element.Tide, true), Boss(3, 67),
                RateUp(70, "kharra"), Season(3, 70, "Season of the Molten Heart", "Kharvok's open heart roars in the storm-wind, and Gale hits it less."), Rally(3, 81), Chronicle(3, 56),
                new LiveEvent { Id = "seasons-close", Kind = EventKind.LoginCampaign, Name = "The Turning", Hook = "The shard-winds turn. Three logins to see the first season out.", StartDay = 77, Days = 7, Music = "music_event_festival",
                    Claims = new[] { G(10000), Rw(mystic: 2), Rw(radiant: 1) } },
            };
            var themes = new[] { Element.Gale, Element.Tide, Element.Flame, Element.Light, Element.Shadow, Element.Gale, Element.Tide, Element.Flame, Element.Light, Element.Shadow, Element.Gale, Element.Tide };
            for (int w = 1; w <= 12; w++) e.Add(Week(w, themes[w - 1]));
            return e.OrderBy(x => x.StartDay).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        }

        // ---- time ----
        // The day number of a UTC moment. A clock set back never re-opens a closed event: callers pass the latest date the
        // save has seen, and the later of the two counts (RETENTION section 3, "Clock").
        public static int DayOf(DateTime launchUtc, DateTime nowUtc, DateTime lastSeenUtc)
        {
            var now = nowUtc.ToUniversalTime(); var seen = lastSeenUtc.ToUniversalTime();
            var t = now > seen ? now : seen;
            return (int)Math.Floor((t.Date - launchUtc.ToUniversalTime().Date).TotalDays);
        }
        public static IEnumerable<LiveEvent> ActiveOn(int day, IEnumerable<LiveEvent> schedule = null) =>
            (schedule ?? Schedule).Where(x => day >= x.StartDay && day <= x.EndDay);
        // What is on now. Nothing before a launch date is set, and nothing before launch day.
        public static List<LiveEvent> Active(DateTime nowUtc, DateTime lastSeenUtc, DateTime? launch = null)
        {
            var l = launch ?? LaunchDate;
            if (l == null) return new List<LiveEvent>();
            int d = DayOf(l.Value, nowUtc, lastSeenUtc);
            return d < 0 ? new List<LiveEvent>() : ActiveOn(d).ToList();
        }
        public static DateTime StartDate(LiveEvent e, DateTime launchUtc) => launchUtc.ToUniversalTime().Date.AddDays(e.StartDay);
        public static DateTime EndDate(LiveEvent e, DateTime launchUtc) => launchUtc.ToUniversalTime().Date.AddDays(e.EndDay);
        // Plain dates for the screens ("12 Jan"), never only "3d 4h" (RETENTION section 6).
        public static string DateText(DateTime d) => d.ToString("d MMM", CultureInfo.InvariantCulture);

        // ---- rewards ----
        public static Reward Sum(IEnumerable<Reward> rs)
        {
            var t = new Reward();
            foreach (var r in rs) { if (r == null) continue; t.Gold += r.Gold; t.Essence += r.Essence; t.Common += r.Common; t.Mystic += r.Mystic; t.Radiant += r.Radiant; t.Xp += r.Xp; t.Tome += r.Tome; t.Seed += r.Seed; }
            return t;
        }
        // The most one event can pay one player: every claim, or the top tier.
        public static Reward MaxPay(LiveEvent e) =>
            e.Claims != null ? Sum(e.Claims) : e.Tiers != null && e.Tiers.Length > 0 ? e.Tiers[e.Tiers.Length - 1] : e.Single ?? new Reward();
        // The best tier reached (bosses beaten, best damage); -1 = none.
        public static int TierFor(LiveEvent e, long score)
        {
            if (e.TierAt == null) return -1;
            int best = -1;
            for (int i = 0; i < e.TierAt.Length; i++) if (score >= e.TierAt[i]) best = i;
            return best;
        }

        // ---- summons: rate-up and the disclosed odds ----
        // A Legendary result during a rate-up: the featured hero exactly FeaturedShare of the time, otherwise an even pick of the
        // other summonable Legendaries. r1, r2 in [0, 1).
        public static HeroDef PickLegendary(IList<HeroDef> pool, string featured, double r1, double r2)
        {
            var f = featured == null ? null : pool.FirstOrDefault(h => h.Id == featured);
            var rest = f == null ? pool : pool.Where(h => h != f).ToList();
            if (f != null && (r1 < FeaturedShare || rest.Count == 0)) return f;
            return rest[Math.Min(rest.Count - 1, (int)(r2 * rest.Count))];
        }
        // The odds shown on the summon screen and in the store listing, straight from GameData so they can't drift.
        public static List<string> RatesText(GameData.Shard shard, string featured = null)
        {
            var rates = GameData.ShardRates(shard);
            var lines = new List<string>();
            string[] names = { "Common", "Rare", "Epic", "Legendary" };
            for (int i = 0; i < 4; i++)
            {
                if (rates[i] <= 0) continue;
                var line = $"{names[i]}: {Pct(rates[i])}";
                if (i == 3 && featured != null && GameData.Hero(featured) is HeroDef h)
                    line += $" ({h.Name}: {Pct(rates[i] * FeaturedShare)})";
                lines.Add(line);
            }
            int pity = GameData.ShardPity(shard);
            if (pity > 0) lines.Add($"A Legendary is guaranteed within {pity} summons.");
            if (featured != null) lines.Add("Featured heroes stay in the normal summon pool after the event.");
            return lines;
        }
        static string Pct(double p) => p.ToString("0.##", CultureInfo.InvariantCulture) + "%";

        // ---- validation (LiveOpsTests runs this on Schedule) ----
        public static List<string> Validate(IList<LiveEvent> s)
        {
            var err = new List<string>();
            var idRe = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");
            foreach (var g in s.GroupBy(x => x.Id)) if (g.Count() > 1) err.Add($"duplicate id {g.Key}");
            foreach (var e in s)
            {
                string at = e.Id ?? "(no id)";
                if (e.Id == null || !idRe.IsMatch(e.Id)) err.Add($"{at}: id must be lower-case words joined by dashes");
                if (string.IsNullOrWhiteSpace(e.Name) || string.IsNullOrWhiteSpace(e.Hook)) err.Add($"{at}: needs a name and a hook");
                if (e.StartDay < 0 || e.Days < 1) err.Add($"{at}: bad days {e.StartDay}+{e.Days}");
                if (!MusicCues.Contains(e.Music ?? "")) err.Add($"{at}: unknown music cue {e.Music}");
                foreach (var r in AllRewards(e))
                    if (r.Seed != 0) err.Add($"{at}: Mythical Seeds come only from the Ember Orchard");
                if (e.Kind == EventKind.Hunt || e.Kind == EventKind.RateUp)
                {
                    var h = GameData.Hero(e.Hero ?? "");
                    if (h == null || h.Rarity != Rarity.Legendary || !GameData.Summonable(h.Rarity)) err.Add($"{at}: featured hero must be a summonable Legendary");
                    if (CalendarMilestoneHeroes.Contains(e.Hero)) err.Add($"{at}: {e.Hero} is a login-calendar milestone hero");
                }
                if (e.Kind == EventKind.Hunt)
                {
                    var h = GameData.Hero(e.Hero ?? ""); var u = GameData.Hero(e.Understudy ?? "");
                    if (u == null || u.Rarity != Rarity.Epic || (h != null && u.Element != h.Element)) err.Add($"{at}: understudy must be an Epic of the featured hero's element");
                    if (e.Days != 42) err.Add($"{at}: a Hunt runs 42 days (21 Muster + up to 21 Trail)");
                    if (e.InBudget) err.Add($"{at}: Hunts are counted in RETENTION, not the live-ops budget");
                }
                else if (!e.InBudget) err.Add($"{at}: only Hunts may sit outside the budget");
                if (e.Kind == EventKind.LoginCampaign && (e.Claims == null || e.Claims.Length == 0 || e.Claims.Length > e.Days)) err.Add($"{at}: claims must fit in the window");
                if ((e.Kind == EventKind.BossRush || e.Kind == EventKind.TitanSeason) &&
                    (e.Tiers == null || e.TierAt == null || e.Tiers.Length != e.TierAt.Length || !Rising(e.TierAt) || !TiersRise(e.Tiers))) err.Add($"{at}: tiers must match their thresholds and rise");
                if (e.Kind == EventKind.ThemeWeek && (e.Days != 7 || e.StartDay % 7 != 0 || e.Theme == null)) err.Add($"{at}: a theme week is one calendar week with an element");
                if (e.Kind == EventKind.RenownRally && e.RenownWinCapBonus <= 0) err.Add($"{at}: a Renown Rally needs a cap bonus");
            }
            NoOverlap(s, EventKind.RateUp, err); NoOverlap(s, EventKind.TitanSeason, err); NoOverlap(s, EventKind.BossRush, err); NoOverlap(s, EventKind.ThemeWeek, err);
            var hunts = s.Where(x => x.Kind == EventKind.Hunt).OrderBy(x => x.StartDay).ToList();
            for (int i = 1; i < hunts.Count; i++) if (hunts[i].StartDay - hunts[i - 1].StartDay < 28) err.Add($"{hunts[i].Id}: Hunts start at least 28 days apart");
            for (int d = 0; d < HorizonDays; d++) if (!s.Any(x => x.Kind == EventKind.ThemeWeek && d >= x.StartDay && d <= x.EndDay)) { err.Add($"day {d}: no theme week"); break; }
            foreach (var (start, pay) in Windows(s))
                foreach (var (name, v, cap) in Parts(pay, WindowCap))
                    if (v > cap) err.Add($"days {start}-{start + 27}: {name} {v} over the cap {cap}");
            return err;
        }
        // In-budget top pay per 28-day window, each event counted on its last day (when its reward is claimed or paid).
        public static IEnumerable<(int start, Reward pay)> Windows(IList<LiveEvent> s)
        {
            int last = s.Count == 0 ? 0 : s.Max(x => x.EndDay);
            for (int a = 0; a + 27 <= Math.Max(27, last); a++)
                yield return (a, Sum(s.Where(x => x.InBudget && x.EndDay >= a && x.EndDay <= a + 27).Select(MaxPay)));
        }
        static IEnumerable<Reward> AllRewards(LiveEvent e)
        {
            if (e.Claims != null) foreach (var r in e.Claims) yield return r;
            if (e.Tiers != null) foreach (var r in e.Tiers) yield return r;
            if (e.Single != null) yield return e.Single;
        }
        static IEnumerable<(string, int, int)> Parts(Reward r, Reward cap)
        {
            yield return ("gold", r.Gold, cap.Gold); yield return ("Worn", r.Common, cap.Common); yield return ("Mystic", r.Mystic, cap.Mystic);
            yield return ("Radiant", r.Radiant, cap.Radiant); yield return ("Tome", r.Tome, cap.Tome); yield return ("essence", r.Essence, cap.Essence);
        }
        static bool Rising(long[] a) { for (int i = 1; i < a.Length; i++) if (a[i] <= a[i - 1]) return false; return true; }
        static bool TiersRise(Reward[] t)
        {
            for (int i = 1; i < t.Length; i++)
                if (t[i].Gold < t[i - 1].Gold || t[i].Mystic < t[i - 1].Mystic || t[i].Tome < t[i - 1].Tome || t[i].Radiant < t[i - 1].Radiant) return false;
            return true;
        }
        static void NoOverlap(IList<LiveEvent> s, EventKind k, List<string> err)
        {
            var l = s.Where(x => x.Kind == k).OrderBy(x => x.StartDay).ToList();
            for (int i = 1; i < l.Count; i++) if (l[i].StartDay <= l[i - 1].EndDay) err.Add($"{l[i].Id} overlaps {l[i - 1].Id}");
        }
    }
}
