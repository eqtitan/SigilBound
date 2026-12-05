// Retention layer, stage R4 (docs/sigilbound/design/RETENTION.md section 3, owner-approved 2026-12-01; LIVE_OPS.md
// section 4.1, owner GO 2026-12-05): the Hunt, a time-limited chase for one featured Legendary.
// - Which Hunts exist and when: LiveOps.Schedule (kind Hunt), days counted from the event launch day (EventLaunch below).
// - Phase 1, the Muster (Hunt days 0-20): each login-calendar claim while started counts one login day; 7 earn the hero.
//   A player starts by opening the Hunt screen or by claiming a login, and must start by Hunt day 14.
// - Phase 2, the Trail: a points track open 21 days from the day the hero is claimed, closing on Hunt day 41 at the latest.
// - Late players: started but under 7 logins when the Muster ends -> the understudy Epic (decision D4). No Trail.
// - Hunt Sigils / Hunt Tomes work only on the featured hero; unused ones turn into essence when the Hunt closes.
// Saved under the optional "retention" key: "hunts": [...] and "huntClock": { "launch", "seen" } (SaveCodec).
using System;
using System.Collections.Generic;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public enum HuntObjective { Win, DailyAll, Summon, Titan, Dungeon, Arena, Upgrade }
    public enum HuntPhase { NotOpen, Open, Muster, Trail, Waiting, Missed, Closed }

    [Serializable] public sealed class HuntSave
    {
        public string id = "";
        public string started = "";                           // UTC date the player started ("" = not yet)
        public List<string> logins = new List<string>();      // Muster login days (UTC dates), at most 7
        public bool hero, understudy;                         // featured hero granted / understudy granted
        public int heroDay = -1;                              // Hunt day the hero was claimed (the Trail opens that day)
        public int points; public string pointsDay = "";      // Trail points, and the UTC date "today" belongs to
        public List<CounterSave> today = new List<CounterSave>(); // points earned today per objective (daily caps)
        public List<int> track = new List<int>();             // track steps (points) already paid
        public int sigils, tomes;                             // unused Hunt Sigils and Hunt Tomes
        public bool closed;                                   // paid out and finished; never re-opened
        public int Today(HuntObjective o) { string k = o.ToString(); foreach (var c in today) if (c.id == k) return c.n; return 0; }
        public void AddToday(HuntObjective o, int n) { string k = o.ToString(); foreach (var c in today) if (c.id == k) { c.n += n; return; } today.Add(new CounterSave { id = k, n = n }); }
    }

    [Serializable] public sealed class HuntClockSave
    {
        public string launch = "";  // the event launch day used when LiveOps.LaunchDate is not set (the first day this save saw Hunts)
        public string seen = "";    // the latest UTC date seen: a clock set back never re-opens a closed phase
    }

    public sealed class HuntObjectiveDef { public HuntObjective Id; public string Text; public int Points, DailyCap; public bool NeedsHero; }

    public static class Hunts
    {
        public const int StartBy = 14, MusterDays = 21, LoginsNeeded = 7, TrailDays = 21, LastTrailDay = 41;
        public const int SigilEssence = 100, TomeEssence = 30;

        static Reward Rw(int gold = 0, int worn = 0, int mystic = 0, int radiant = 0, int tome = 0) =>
            new Reward { Gold = gold, Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome };
        // Login days 1-6 (day 7 = the featured hero). retention-econ.mjs HUNT_PHASE1 holds the same table.
        public static readonly Reward[] MusterRewards = { Rw(gold: 10000), Rw(worn: 3), Rw(mystic: 1), Rw(gold: 20000), Rw(mystic: 2), Rw(tome: 1) };

        public static readonly HuntObjectiveDef[] Objectives =
        {
            new HuntObjectiveDef { Id = HuntObjective.Win, Text = "Win a battle with the featured hero in the team", Points = 2, DailyCap = 40, NeedsHero = true },
            new HuntObjectiveDef { Id = HuntObjective.DailyAll, Text = "Finish all daily quests", Points = 20, DailyCap = 20 },
            new HuntObjectiveDef { Id = HuntObjective.Summon, Text = "Summon a hero", Points = 2, DailyCap = 20 },
            new HuntObjectiveDef { Id = HuntObjective.Titan, Text = "A Titan try with the featured hero", Points = 10, DailyCap = 30, NeedsHero = true },
            new HuntObjectiveDef { Id = HuntObjective.Dungeon, Text = "Win a dungeon run with the featured hero", Points = 5, DailyCap = 45, NeedsHero = true },
            new HuntObjectiveDef { Id = HuntObjective.Arena, Text = "Win an arena fight with the featured hero", Points = 5, DailyCap = 25, NeedsHero = true },
            new HuntObjectiveDef { Id = HuntObjective.Upgrade, Text = "Upgrade gear", Points = 1, DailyCap = 10 },
        };
        public static HuntObjectiveDef Objective(HuntObjective o) => Objectives.First(x => x.Id == o);

        public sealed class TrackStep { public int Points; public Reward Reward; public int Sigils, Tomes; }
        static TrackStep T(int pts, Reward r = null, int sigils = 0, int tomes = 0) => new TrackStep { Points = pts, Reward = r ?? new Reward(), Sigils = sigils, Tomes = tomes };
        // RETENTION section 3 (decision D3: 6 stars at the top, 9 Sigils); retention-econ.mjs HUNT_TRACK holds the same table.
        public static readonly TrackStep[] Track =
        {
            T(100, Rw(gold: 20000)), T(250, tomes: 2), T(450, sigils: 2), T(700, Rw(gold: 40000, worn: 5)),
            T(950, sigils: 2), T(1200, tomes: 3), T(1500, Rw(mystic: 3)), T(1800, tomes: 3),
            T(2100, sigils: 2), T(2400, Rw(gold: 60000), tomes: 2), T(2700, sigils: 3), T(3000, Rw(radiant: 1), tomes: 2),
        };
        public static int TrackTop => Track[Track.Length - 1].Points;

        // Player-facing text by the narrative lead, owner-approved 2026-12-05 (shared notes story-lo1-text.md), used verbatim.
        // LO1 moves the hooks into LiveOps.Schedule; until then they live here, keyed by Hunt id.
        public static string Hook(string huntId, string heroShortName) => huntId switch
        {
            "hunt-1-zephyrine" => "The Gale shard's spirit has been seen riding the storms over Stormcrown.",
            "hunt-2-nocturne" => "Something hunts the hunters after dark.",
            "hunt-3-aelira" => "The drowned queen has been seen walking up out of the Sunken Cathedral.",
            _ => $"A shard-trail runs fresh through the wilds. Follow it to {heroShortName} before the Hollow do.",
        };
        public static string MusterLine(string hero) => $"The call goes out along every road. Answer it on enough days, and {hero} rides with you.";
        public static string TrailLine(string hero) => $"Follow where {hero} has been. Every step pays Hunt Sigils and Hunt Tomes for {hero} alone.";

        public static IEnumerable<LiveEvent> Schedule => LiveOps.Schedule.Where(e => e.Kind == EventKind.Hunt);
        public static LiveEvent Find(string id) => Schedule.FirstOrDefault(e => e.Id == id);
    }

    public sealed partial class Game
    {
        // ---------- clock ----------
        List<HuntSave> HuntList => (S.retention ??= new RetentionSave()).hunts ??= new List<HuntSave>();
        HuntClockSave HuntClock => (S.retention ??= new RetentionSave()).huntClock ??= new HuntClockSave();

        // The event launch day: LiveOps.LaunchDate once the owner sets it; until then (tester builds) the first day this
        // save saw the Hunts, so every tester starts at Hunt 1 (store-launch's fallback, LIVE_OPS.md G2).
        public DateTime EventLaunch
        {
            get
            {
                if (LiveOps.LaunchDate.HasValue) return LiveOps.LaunchDate.Value.ToUniversalTime().Date;
                var c = HuntClock;
                if (!IsUtcDate(c.launch)) c.launch = LoginToday;
                return ParseUtcDate(c.launch);
            }
        }
        static DateTime ParseUtcDate(string d) => DateTime.SpecifyKind(DateTime.ParseExact(d, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);
        // Today's event day: the login clock (Core/LoginGuard.cs), never earlier than the latest day this save has seen.
        public int EventDay
        {
            get
            {
                var c = HuntClock; string today = LoginToday;
                if (!IsUtcDate(c.seen) || string.CompareOrdinal(today, c.seen) > 0) c.seen = today;
                return LiveOps.DayOf(EventLaunch, ParseUtcDate(c.seen), DateTime.MinValue);
            }
        }
        string HuntToday => IsUtcDate(HuntClock.seen) && string.CompareOrdinal(HuntClock.seen, LoginToday) > 0 ? HuntClock.seen : LoginToday;

        // ---------- state ----------
        public HuntSave HuntState(string id) => HuntList.FirstOrDefault(h => h.id == id);
        HuntSave HuntStateOrNew(string id) { var s = HuntState(id); if (s == null) { s = new HuntSave { id = id }; HuntList.Add(s); } return s; }
        public int HuntDay(LiveEvent e) => EventDay - e.StartDay;

        public HuntPhase PhaseOf(LiveEvent e)
        {
            int d = HuntDay(e); var s = HuntState(e.Id);
            if (s != null && s.closed) return HuntPhase.Closed;
            if (d < 0) return HuntPhase.NotOpen;
            bool started = s != null && s.started.Length > 0;
            if (!started) return d <= Hunts.StartBy ? HuntPhase.Open : HuntPhase.Missed;
            if (s.hero) return d <= TrailEnd(s) ? HuntPhase.Trail : HuntPhase.Closed;
            return d < Hunts.MusterDays ? HuntPhase.Muster : HuntPhase.Closed;
        }
        // The last Hunt day of the Trail: 21 days from the hero's claim, never past day 41.
        public static int TrailEnd(HuntSave s) => Math.Min(s.heroDay + Hunts.TrailDays - 1, Hunts.LastTrailDay);
        // Hunts the player can see now: open, running, missed (until day 41) or closed within the last week.
        public List<LiveEvent> VisibleHunts()
        {
            UpdateHunts();
            return Hunts.Schedule.Where(e => { int d = HuntDay(e); return d >= 0 && d <= Hunts.LastTrailDay + 7; }).ToList();
        }
        // The Hunt to show first: one waiting for a start, then the newest running one.
        public LiveEvent CurrentHunt() =>
            VisibleHunts().OrderBy(e => PhaseOf(e) == HuntPhase.Open ? 0 : PhaseOf(e) == HuntPhase.Muster || PhaseOf(e) == HuntPhase.Trail ? 1 : 2).ThenByDescending(e => e.StartDay).FirstOrDefault();

        // ---------- phase 1: the Muster ----------
        public bool StartHunt(string id)
        {
            var e = Hunts.Find(id); if (e == null || PhaseOf(e) != HuntPhase.Open) return false;
            HuntStateOrNew(id).started = HuntToday;
            return true;
        }
        // Called by the login-calendar claim: starts any open Hunt and counts today's login for every Muster.
        // Returns what each Hunt paid (its login day reward, or the featured hero on day 7).
        public List<(LiveEvent hunt, Reward reward, HeroSave hero)> HuntLogin()
        {
            var paid = new List<(LiveEvent, Reward, HeroSave)>();
            UpdateHunts();
            foreach (var e in Hunts.Schedule)
            {
                if (PhaseOf(e) == HuntPhase.Open) StartHunt(e.Id);
                if (PhaseOf(e) != HuntPhase.Muster) continue;
                var s = HuntState(e.Id); string today = HuntToday;
                if (s.logins.Contains(today) || s.logins.Count >= Hunts.LoginsNeeded) continue;
                if (s.logins.Count > 0 && string.CompareOrdinal(today, s.logins[s.logins.Count - 1]) <= 0) continue; // a clock set back
                s.logins.Add(today);
                int n = s.logins.Count;
                if (n < Hunts.LoginsNeeded) { var r = Hunts.MusterRewards[n - 1]; Grant(r); paid.Add((e, r, null)); }
                else { s.hero = true; s.heroDay = HuntDay(e); var h = AddHero(e.Hero); paid.Add((e, new Reward(), h)); }
            }
            return paid;
        }

        // The Trail's best objectives need the featured hero in the team, and a new hero never joins a full team by itself
        // (game design FTUE review, PR #143): its arrival card offers this. A free slot first, else it takes the place of the
        // team's weakest hero (lowest power). Returns the hero it replaced, or null when it filled a free slot.
        public const int TeamMax = 4;
        public HeroSave PutInTeam(HeroSave h, out bool ok)
        {
            ok = false;
            if (h == null || !S.heroes.Contains(h)) return null;
            if (S.team.Contains(h.uid)) { ok = true; return null; }
            if (S.team.Count < TeamMax) { S.team.Add(h.uid); ok = true; return null; }
            var weakest = Team.OrderBy(Power).ThenBy(x => x.uid).FirstOrDefault();
            if (weakest == null) return null;
            S.team[S.team.IndexOf(weakest.uid)] = h.uid; ok = true;
            return weakest;
        }

        // ---------- phase 2: the Trail ----------
        bool FeaturedInTeam(LiveEvent e) => Team.Any(h => h.id == e.Hero);
        // Adds Trail points for every Hunt whose Trail is open, under each objective's daily cap; pays track steps reached.
        public void HuntPoints(HuntObjective o, int times = 1)
        {
            if (times <= 0 || S.retention?.hunts == null || S.retention.hunts.Count == 0) return;
            var def = Hunts.Objective(o);
            foreach (var e in Hunts.Schedule)
            {
                if (PhaseOf(e) != HuntPhase.Trail) continue;
                if (def.NeedsHero && !FeaturedInTeam(e)) continue;
                var s = HuntState(e.Id); string today = HuntToday;
                if (s.pointsDay != today) { s.pointsDay = today; s.today.Clear(); }
                int add = Math.Min(def.Points * times, def.DailyCap - s.Today(o));
                if (add <= 0) continue;
                s.AddToday(o, add); s.points += add;
                PayTrack(s);
            }
        }
        void PayTrack(HuntSave s)
        {
            foreach (var t in Hunts.Track)
            {
                if (t.Points > s.points || s.track.Contains(t.Points)) continue;
                s.track.Add(t.Points); Grant(t.Reward); s.sigils += t.Sigils; s.tomes += t.Tomes;
            }
        }
        public int HuntPointsToday(LiveEvent e) { var s = HuntState(e.Id); return s == null || s.pointsDay != HuntToday ? 0 : s.today.Sum(c => c.n); }
        public static int HuntDailyCap => Hunts.Objectives.Sum(o => o.DailyCap);

        // ---------- Hunt Sigils and Hunt Tomes (featured hero only) ----------
        IEnumerable<HuntSave> HuntsFor(HeroSave h) =>
            h == null ? Enumerable.Empty<HuntSave>() : HuntList.Where(s => !s.closed && Hunts.Find(s.id)?.Hero == h.id);
        public int HuntSigilsFor(HeroSave h) => HuntsFor(h).Sum(s => s.sigils);
        public int HuntTomesFor(HeroSave h) => HuntsFor(h).Sum(s => s.tomes);
        // A rank-up paying with Hunt Sigils for some or all of the fodder heroes (each Sigil = one hero of the right stars).
        public bool CanRankUpWithSigils(HeroSave h) =>
            h != null && HuntSigilsFor(h) > 0 && h.stars < MaxStars && h.level >= MaxLevelFor(h.stars)
            && RankUpFodder(h).Count + HuntSigilsFor(h) >= h.stars && S.gold >= RankUpGold(h.stars);
        public bool RankUpWithSigils(HeroSave h, List<HeroSave> fodder, int sigils)
        {
            fodder ??= new List<HeroSave>();
            if (!CanRankUpWithSigils(h) || sigils < 1 || sigils > HuntSigilsFor(h) || fodder.Count + sigils != h.stars || fodder.Distinct().Count() != fodder.Count) return false;
            var ok = RankUpFodder(h);
            if (fodder.Any(f => !ok.Contains(f) || f == h)) return false;
            foreach (var f in fodder) Release(f, false);
            int left = sigils;
            foreach (var s in HuntsFor(h)) { int use = Math.Min(left, s.sigils); s.sigils -= use; left -= use; }
            S.gold -= RankUpGold(h.stars);
            h.stars++;
            BumpPeriod(PeriodCounter.RankUp);
            return true;
        }
        // One skill level for one Hunt Tome, whatever the level.
        public bool CanSkillUpWithHuntTome(HeroSave h, int i) => h != null && HuntTomesFor(h) > 0 && i >= 0 && i < Hero(h.id).Skills.Length && h.SkillLv(i) < SkillMaxLv;
        public bool SkillUpWithHuntTome(HeroSave h, int i)
        {
            if (!CanSkillUpWithHuntTome(h, i)) return false;
            HuntsFor(h).First(s => s.tomes > 0).tomes--;
            while (h.skillLv.Count <= i) h.skillLv.Add(0);
            h.skillLv[i] = h.SkillLv(i) + 1;
            return true;
        }

        // ---------- closing ----------
        public sealed class HuntOutcome { public LiveEvent Hunt; public HeroSave Understudy; public int Essence; }
        // Settles phase changes: the understudy when a Muster ends short, essence for unused items when a Trail ends.
        // Safe to call often; each payout happens once.
        public List<HuntOutcome> UpdateHunts()
        {
            var done = new List<HuntOutcome>();
            if (S.retention?.hunts == null) return done;
            foreach (var s in S.retention.hunts)
            {
                var e = Hunts.Find(s.id);
                if (e == null || s.closed) continue;
                int d = HuntDay(e);
                if (!s.hero && s.started.Length > 0 && d >= Hunts.MusterDays && !s.understudy)
                {
                    s.understudy = true; s.closed = true;
                    done.Add(new HuntOutcome { Hunt = e, Understudy = Hero(e.Understudy) != null ? AddHero(e.Understudy) : null });
                }
                else if (s.hero && d > TrailEnd(s))
                {
                    int ess = s.sigils * Hunts.SigilEssence + s.tomes * Hunts.TomeEssence;
                    S.essence += ess; s.sigils = 0; s.tomes = 0; s.closed = true;
                    done.Add(new HuntOutcome { Hunt = e, Essence = ess });
                }
            }
            return done;
        }
    }
}
