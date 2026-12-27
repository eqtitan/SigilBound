// Progression rules: heroes, stats, gear, summoning, daily quests, campaign stages.
// Mirrors public/game/state.js. Pure C#; randomness and clock are injectable for tests.
using System;
using System.Collections.Generic;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public sealed class Stats
    {
        public Element El; public int Hp, Atk, Def, Spd, Crit, Cdmg;
        public List<GearSet> Sets = new List<GearSet>();
        public int Power => Js.RoundInt(Hp / 10.0 + Atk * 2 + Def * 1.5 + Spd * 4 + Crit * 3 + Cdmg);
    }

    // Unrounded stats, as state.js baseStats returns them (enemy, Titan and rival stats are
    // rounded only after their multipliers, exactly like the web game).
    public sealed class RawStats
    {
        public Element El; public double Hp, Atk, Def, Spd, Crit = 15, Cdmg = 50;
        public int Power => Js.RoundInt(Hp / 10.0 + Atk * 2 + Def * 1.5 + Spd * 4 + Crit * 3 + Cdmg);
    }

    public sealed class EnemySpec
    {
        public HeroDef Template; public int Level; public double Stars; public double Mul; public int Spd; public int ShownLevel;
        public Element El; public bool Boss;
    }

    public sealed partial class Game
    {
        public SaveData S;
        public readonly Random Rng;
        public Func<DateTime> Now = () => DateTime.Now;

        public Game(SaveData save = null, int? seed = null)
        {
            S = save ?? new SaveData();
            Rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        double R() => Rng.NextDouble();
        int RandInt(int a, int b) => a + Rng.Next(b - a + 1);
        T Pick<T>(IList<T> list) => list[Rng.Next(list.Count)];
        int Uid() => S.nextUid++;
        public HeroSave HeroByUid(int uid) => S.heroes.FirstOrDefault(h => h.uid == uid);
        public GearSave GearByUid(int uid) => uid == 0 ? null : S.gear.FirstOrDefault(g => g.uid == uid);
        public List<HeroSave> Team => S.team.Select(HeroByUid).Where(h => h != null).ToList();
        public string Today => Js.UtcDate(Now());

        // ---------- rewards / daily ----------
        public void Grant(Reward r)
        {
            S.gold += r.Gold; S.essence += r.Essence;
            S.shardCommon += r.Common; S.shardMystic += r.Mystic; S.shardRadiant += r.Radiant;
            S.tomes += r.Tome;
            if (r.Seed != 0) Orchard.seeds += r.Seed;   // Mythical Seeds (the Ember Orchard, Core/Orchard.cs)
        }
        public void EnsureDaily()
        {
            if (S.daily == null || S.daily.date != Today) S.daily = new DailySave { date = Today };
        }
        public int QuestProgress(string id)
        {
            EnsureDaily(); var d = S.daily;
            return id switch
            {
                "win" => d.win, "summon" => d.summon, "upgrade" => d.upgrade, "titan" => d.titan,
                _ => (d.cWin ? 1 : 0) + (d.cSummon ? 1 : 0) + (d.cUpgrade ? 1 : 0) + (d.cTitan ? 1 : 0),
            };
        }
        public bool QuestClaimed(string id)
        {
            var d = S.daily;
            return id switch { "win" => d.cWin, "summon" => d.cSummon, "upgrade" => d.cUpgrade, "titan" => d.cTitan, _ => d.cAll };
        }
        public void BumpQuest(string id, int n = 1)
        {
            EnsureDaily();
            switch (id) { case "win": S.daily.win += n; break; case "summon": S.daily.summon += n; break; case "upgrade": S.daily.upgrade += n; break; case "titan": S.daily.titan += n; break; }
            var pc = CounterForDaily(id); if (pc.HasValue) BumpPeriod(pc.Value, n);
            if (id == "win") for (int i = 0; i < n; i++) RenownWin();
            var ho = id switch { "win" => HuntObjective.Win, "summon" => HuntObjective.Summon, "upgrade" => HuntObjective.Upgrade, "titan" => HuntObjective.Titan, _ => (HuntObjective?)null };
            if (ho.HasValue) HuntPoints(ho.Value, n); // Hunt Trail points (Core/Hunts.cs)
        }
        public Reward ClaimQuest(string id)
        {
            var q = DailyQuests.FirstOrDefault(x => x.Id == id);
            if (q == null || QuestClaimed(id) || QuestProgress(id) < q.Goal) return null;
            switch (id) { case "win": S.daily.cWin = true; break; case "summon": S.daily.cSummon = true; break; case "upgrade": S.daily.cUpgrade = true; break; case "titan": S.daily.cTitan = true; break; default: S.daily.cAll = true; BumpPeriod(PeriodCounter.DailyAll); HuntPoints(HuntObjective.DailyAll); break; }
            Grant(q.Reward);
            AddRenown(id == "all" ? Renown.DailyAll : Renown.DailyQuest);
            return q.Reward;
        }
        // LoginAvailable and the calendar's clock rules live in Core/LoginGuard.cs. A malformed date reads as "never claimed".
        static bool IsUtcDate(string d) => d != null && d.Length == 10 && d[4] == '-' && d[7] == '-' && char.IsDigit(d[0]) && char.IsDigit(d[9]);
        // The login calendar (Core/CalendarRenown.cs, RETENTION.md section 2) replaced the 7-day cycle in stage R2;
        // GameData.LoginRewards stays as the web game's table (ParityTests). A milestone day returns an empty reward.
        public Reward ClaimLogin() => ClaimCalendar()?.Reward;

        // ---------- heroes ----------
        public HeroSave AddHero(string id)
        {
            var h = new HeroSave { uid = Uid(), id = id, stars = NaturalStars(Hero(id).Rarity) };
            S.heroes.Add(h);
            return h;
        }

        public static RawStats BaseStats(HeroDef t, double level, double stars, Element el, Rarity? rarityOverride = null)
        {
            var rar = rarityOverride ?? t.Rarity;
            var role = Mods(t.Role);
            int tier = (int)rar;
            double grow = (1 + (level - 1) * 0.05) * (1 + (stars - 1) * 0.15) * RarityMult(rar);
            return new RawStats
            {
                El = el, Hp = 1000 * role.Hp * grow, Atk = 100 * role.Atk * grow, Def = 90 * role.Def * grow,
                Spd = 95 + tier * 2 + role.Spd + RoleSpdShift(t.Role) + (stars - 1), Crit = 15, Cdmg = 50,
            };
        }

        // Most SPD gear can add (flat, substats, and the share of % bonuses it adds), PLAN step 109. Speed is the
        // strongest stat (Tests~ "speed": +10 SPD on every hero wins like +10% HP, and a speed-stacked Haste set,
        // about +110, beat the same heroes in ordinary +40 gear 99.8% of the time). At +50 a speed build keeps an
        // edge about the size of +10% of another stat (68%), and 8 in 10 random Mythic +10 sets never reach it.
        public static int GearSpdCap = 50;
        public Stats HeroStats(HeroSave h)
        {
            var t = Hero(h.id);
            var role = Mods(t.Role);
            double grow = (1 + (h.level - 1) * 0.05) * (1 + (h.stars - 1) * 0.15) * RarityMult(t.Rarity);
            double hp = 1000 * role.Hp * grow, atk = 100 * role.Atk * grow, def = 90 * role.Def * grow;
            double spd = 95 + (int)t.Rarity * 2 + role.Spd + RoleSpdShift(t.Role) + (h.stars - 1);
            double fAtk = 0, fHp = 0, fDef = 0, fSpd = 0, crit = 15, cdmg = 50, pAtk = 0, pHp = 0, pDef = 0, pSpd = 0;
            var setCount = new Dictionary<GearSet, int>();
            void Add(Stat s, double v)
            {
                switch (s)
                {
                    case Stat.Atk: fAtk += v; break; case Stat.Hp: fHp += v; break; case Stat.Def: fDef += v; break; case Stat.Spd: fSpd += v; break;
                    case Stat.AtkPct: pAtk += v; break; case Stat.HpPct: pHp += v; break; case Stat.DefPct: pDef += v; break; case Stat.SpdPct: pSpd += v; break;
                    case Stat.Crit: crit += v; break; case Stat.Cdmg: cdmg += v; break;
                }
            }
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                var g = GearByUid(h.GetGear(slot));
                if (g == null) continue;
                Add(SlotMainStat(slot), GearMainValue(g));
                foreach (var sub in g.subs) Add((Stat)sub.stat, sub.val);
                setCount[g.Set] = setCount.TryGetValue(g.Set, out var n) ? n + 1 : 1;
            }
            var st = new Stats { El = t.Element };
            foreach (var kv in setCount)
                for (int i = 0; i < kv.Value / 2; i++) { var b = SetBonus(kv.Key); Add(b.stat, b.val); st.Sets.Add(kv.Key); }
            st.Hp = Js.RoundInt((hp + fHp) * (1 + pHp / 100));
            st.Atk = Js.RoundInt((atk + fAtk) * (1 + pAtk / 100));
            st.Def = Js.RoundInt((def + fDef) * (1 + pDef / 100));
            st.Spd = Js.RoundInt((spd + fSpd) * (1 + pSpd / 100));
            if (GearSpdCap > 0) st.Spd = Math.Min(st.Spd, Js.RoundInt(spd) + GearSpdCap);
            st.Crit = (int)Math.Min(100, crit); st.Cdmg = (int)cdmg;
            return st;
        }
        public int Power(HeroSave h) => HeroStats(h).Power;
        // The hero's power with another piece in a slot (0: none), as the gear page shows before the player equips it.
        public int PowerWith(HeroSave h, Slot slot, int uid)
        {
            int was = h.GetGear(slot);
            try { h.SetGear(slot, uid); return Power(h); }
            finally { h.SetGear(slot, was); }
        }

        // Equipped gear as the 3D model shows it (art.js heroGearLook): rarity and set per slot.
        public GearLook GearLookOf(HeroSave h)
        {
            if (h == null) return null;
            GearLook.Item I(Slot s) { var g = GearByUid(h.GetGear(s)); return g == null ? null : new GearLook.Item { R = g.rarity, S = SaveCodec.SetKey(g.Set) }; }
            var look = new GearLook { Weapon = I(Slot.Weapon), Helm = I(Slot.Helm), Chest = I(Slot.Chest), Boots = I(Slot.Boots) };
            return look.Weapon == null && look.Helm == null && look.Chest == null && look.Boots == null ? null : look;
        }

        // Gear look for any battle unit: allies their equipped items, Hollow enemies plain gear by level, rivals by level.
        public GearLook GearLookOf(Unit u) => u.Titan ? null : u.Ally ? GearLookOf(HeroByUid(u.HeroUid)) : u.Rival ? GearLook.ForRival(u.Level) : GearLook.ForEnemy(u.Level, u.Boss);
        public int TeamPower => Team.Sum(Power);

        public int GiveXp(HeroSave h, int amount)
        {
            int cap = MaxLevelFor(h.stars), ups = 0;
            if (h.level >= cap) return 0;
            h.xp += amount;
            while (h.level < cap && h.xp >= XpToNext(h.level)) { h.xp -= XpToNext(h.level); h.level++; ups++; }
            if (h.level >= cap) h.xp = 0;
            return ups;
        }
        public int XpToCap(HeroSave h)
        {
            int need = 0;
            for (int l = h.level; l < MaxLevelFor(h.stars); l++) need += XpToNext(l);
            return Math.Max(0, need - h.xp);
        }
        public bool Train(HeroSave h, bool toCap)
        {
            int xp = toCap ? XpToCap(h) : XpToNext(h.level) - h.xp;
            int cost = (int)Math.Ceiling(xp / (double)TrainXpPerGold);
            if (xp <= 0 || S.gold < cost) return false;
            S.gold -= cost; GiveXp(h, xp);
            return true;
        }

        // Heroes the player may pick by hand as fodder: same stars, not locked, not in the current team (the
        // web game's rule). Auto-picks use the stricter shared rules (Roster.cs: Protect.Fodder).
        public List<HeroSave> RankUpFodder(HeroSave h) => RankUpFodder(h, Protect.Always);
        public bool CanRankUp(HeroSave h) =>
            h.stars < MaxStars && h.level >= MaxLevelFor(h.stars) && RankUpFodder(h).Count >= h.stars && S.gold >= RankUpGold(h.stars);
        // Cheapest safe fodder first: lowest rarity, then spare copies (heroes you own more than one of) before
        // singletons, then lowest level. Rarity comes first so a freshly summoned Epic or Legendary (level 1)
        // is never offered before a levelled Common (research BULK_RELEASE_AUTO_RANKUP 1.3). Never a hero the
        // shared rules protect (locked, team, saved teams, gear, Epic+, last copy); may return fewer than needed.
        public int CopiesOf(string id) => S.heroes.Count(o => o.id == id);
        public List<HeroSave> SuggestFodder(HeroSave h) => AutoFill(h);
        public bool RankUp(HeroSave h, List<HeroSave> fodder)
        {
            if (fodder == null || !CanRankUp(h) || fodder.Count != h.stars || fodder.Distinct().Count() != fodder.Count) return false;
            var ok = RankUpFodder(h);
            if (fodder.Any(f => !ok.Contains(f))) return false;
            foreach (var f in fodder) Release(f, false);
            S.gold -= RankUpGold(h.stars);
            h.stars++;
            BumpPeriod(PeriodCounter.RankUp);
            return true;
        }
        public int Release(HeroSave h, bool giveEssence = true)
        {
            if (h == null || Hero(h.id)?.Rarity == Rarity.Mythical) return 0; // one of a kind, earned over weeks: never released or fed (MYTHICAL.md)
            S.heroes.Remove(h); S.team.Remove(h.uid);
            if (S.puzzleHolder == h.uid) S.puzzleHolder = 0; // Hell's Puzzle goes back to its slot (it is never released)
            int ess = giveEssence ? EssenceValue(Hero(h.id).Rarity) * h.stars : 0;
            S.essence += ess;
            return ess;
        }

        // ---------- gear ----------
        public GearSave MakeGear(int rarity, Slot? slot = null)
        {
            var pool = SubStats.ToList();
            var g = new GearSave { uid = Uid(), slot = (int)(slot ?? (Slot)Rng.Next(4)), rarity = rarity, set = Rng.Next(5) };
            for (int i = 0; i < Math.Min(3, rarity - 1); i++)
            {
                var stat = pool[Rng.Next(pool.Count)]; pool.Remove(stat);
                var (a, b) = SubRoll(stat);
                g.subs.Add(new SubStatSave { stat = (int)stat, val = RandInt(a, b) });
            }
            S.gear.Add(g);
            return g;
        }
        public static int GearMainValue(GearSave g) => Js.RoundInt(SlotBase(g.Slot) * (1 + g.rarity * 0.25) * (1 + g.level * 0.15));
        public static int GearUpgradeCost(GearSave g) => 120 * (g.level + 1) * g.rarity;
        // Superior or better, or upgraded: the game asks first (a plain Worn or Fine piece sells at one tap).
        public static bool AskBeforeSelling(GearSave g) => g.rarity >= 3 || g.level > 0;
        public static int GearSellValue(GearSave g) => 150 * g.rarity * (1 + g.level);
        public static double GearScore(GearSave g) => GearMainValue(g) / (double)SlotBase(g.Slot) * 10 + g.subs.Sum(x => x.val);
        public HeroSave GearOwner(GearSave g) => S.heroes.FirstOrDefault(h => h.GetGear(g.Slot) == g.uid);
        public bool UpgradeGear(GearSave g)
        {
            if (g.level >= GearMaxLevel || S.gold < GearUpgradeCost(g)) return false;
            S.gold -= GearUpgradeCost(g);
            g.level++;
            if (g.level % 3 == 0)
            {
                if (g.subs.Count < 4)
                {
                    var free = SubStats.Where(s => g.subs.All(x => x.stat != (int)s)).ToList();
                    var stat = Pick(free); var (a, b) = SubRoll(stat);
                    g.subs.Add(new SubStatSave { stat = (int)stat, val = RandInt(a, b) });
                }
                else { var sub = Pick(g.subs); var (a, b) = SubRoll((Stat)sub.stat); sub.val += RandInt(a, b); }
            }
            BumpQuest("upgrade");
            return true;
        }
        public void SellGear(GearSave g)
        {
            if (g == null || g.locked) return;
            GearOwner(g)?.SetGear(g.Slot, 0);
            S.gear.Remove(g);
            S.gold += GearSellValue(g);
        }
        public void Equip(HeroSave h, GearSave g)
        {
            GearOwner(g)?.SetGear(g.Slot, 0);
            h.SetGear(g.Slot, g.uid);
        }
        public void AutoEquip(HeroSave h)
        {
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                var best = S.gear.Where(g => g.Slot == slot && (GearOwner(g) == null || GearOwner(g) == h)).OrderByDescending(GearScore).FirstOrDefault();
                if (best != null) Equip(h, best);
            }
        }

        // ---------- summoning ----------
        Rarity RollRarity(Shard shard)
        {
            int pity = ShardPity(shard);
            int counter = shard == Shard.Mystic ? S.pityMystic : S.pityRadiant;
            if (pity > 0 && counter + 1 >= pity) return Rarity.Legendary;
            var rates = ShardRates(shard);
            double r = R() * 100;
            for (int i = 0; i < 4; i++) { r -= rates[i]; if (r < 0) return (Rarity)i; }
            return (Rarity)Array.FindIndex(rates, x => x > 0);
        }
        // The heroes a summon of this rarity can give: never a Mythical hero (earned in the Ember Orchard, MYTHICAL.md).
        public static List<HeroDef> SummonPool(Rarity rarity) => Heroes.Where(x => x.Rarity == rarity && Summonable(x.Rarity)).ToList();
        public int ShardCount(Shard s) => s switch { Shard.Common => S.shardCommon, Shard.Mystic => S.shardMystic, _ => S.shardRadiant };
        void AddShards(Shard s, int n) { switch (s) { case Shard.Common: S.shardCommon += n; break; case Shard.Mystic: S.shardMystic += n; break; default: S.shardRadiant += n; break; } }
        public int PityLeft(Shard s) => ShardPity(s) - (s == Shard.Mystic ? S.pityMystic : S.pityRadiant);
        public List<HeroSave> Summon(Shard shard, int count)
        {
            LastJoined = new List<HeroSave>();
            var results = new List<HeroSave>();
            if (ShardCount(shard) < count) return results;
            AddShards(shard, -count);
            for (int i = 0; i < count; i++)
            {
                var rarity = RollRarity(shard);
                if (shard == Shard.Mystic) S.pityMystic = rarity == Rarity.Legendary ? 0 : S.pityMystic + 1;
                if (shard == Shard.Radiant) S.pityRadiant = rarity == Rarity.Legendary ? 0 : S.pityRadiant + 1;
                results.Add(AddHero(Pick(SummonPool(rarity)).Id));
            }
            S.summons += count;
            BumpQuest("summon", count);
            FillTeam(results);
            return results;
        }
        // First team (FTUE_AND_PACING.md change A): a summon that lands while the team has an empty slot joins it, strongest
        // first. A new save starts with three heroes, and before this the fourth slot stayed empty unless the player found the
        // team editor (a real start then lost 1-3 to 1-6 at 0-3%). A full team is never changed, and a copy of a hero already in
        // the team never joins by itself. LastJoined: who joined.
        public const int TeamSlots = 4;
        public const int FtueTourSeed = 7;   // the screenshot tour's fresh save (ShotsMode.FtueScreens); Tests~ checks its first summon joins
        public List<HeroSave> LastJoined { get; private set; } = new List<HeroSave>();
        public List<HeroSave> FillTeam(IEnumerable<HeroSave> candidates)
        {
            LastJoined = new List<HeroSave>();
            if (S.team.Count >= TeamSlots) return LastJoined;
            // Never a second copy of a hero already in the team (reviewer, proof 47526139615: the guided summon rolled a second
            // Ysolde and the team showed two); the player can still field copies by hand.
            foreach (var h in candidates.Where(h => h != null && !S.team.Contains(h.uid) && S.heroes.Contains(h)).OrderByDescending(Power).ToList())
            {
                if (S.team.Count >= TeamSlots) break;
                if (Team.Any(t => t.id == h.id)) continue;
                S.team.Add(h.uid); LastJoined.Add(h);
            }
            return LastJoined;
        }
        public bool Exchange(Shard shard)
        {
            int cost = ExchangeCost(shard);
            if (S.essence < cost) return false;
            S.essence -= cost; AddShards(shard, 1);
            return true;
        }

        // ---------- campaign ----------
        public static string StageLabel(int idx) => $"{idx / StagesPerChapter + 1}-{idx % StagesPerChapter + 1}";
        public static bool IsBossStage(int idx) => idx % StagesPerChapter == StagesPerChapter - 1;
        public static int StageLevel(int idx) => Math.Min(60, Js.RoundInt(2 + idx * 0.95));
        public static int ChapterOf(int idx) => idx / StagesPerChapter;
        public static Element ChapterElement(int chapter) => Elements[chapter % Elements.Length];

        public static EnemySpec Grade(int idx)
        {
            if (idx >= ClassicStages)
            {
                // Act 2: past the end of the act 1 curve, harder every stage.
                double mul2 = Curve.End * (1 + Curve.Act2Ramp * (idx - ClassicStages + 1));
                return new EnemySpec { Level = 50, Stars = 5, Mul = mul2, Spd = Js.RoundInt(idx * Curve.SpdPerStage), ShownLevel = StageLevel(idx) };
            }
            int level = Math.Min(50, StageLevel(idx));
            double stars = Math.Min(5, 1 + (level - 1) / 10.0);
            double t = idx / (double)(ClassicStages - 1); // act 1's curve (web parity): pinned to its 60 stages
            double chAdj = ChapterOf(idx) < Curve.Chapter.Length ? Curve.Chapter[ChapterOf(idx)] : 1;
            double mul = chAdj * (Curve.Start + (Curve.End - Curve.Start) * Math.Pow(t, Curve.Shape));
            return new EnemySpec { Level = level, Stars = stars, Mul = mul, Spd = Js.RoundInt(idx * Curve.SpdPerStage), ShownLevel = StageLevel(idx) };
        }

        // Unity-only campaign easing on top of Grade (the web curve, which dungeons also use): Light/Shadow
        // chapters, replaced chapter factors and single-stage fixes (Curve.LSEase, ChapterFix, StageEase;
        // PLAN step 99). The web parity tests divide it back out.
        public static double CampaignEase(int idx)
        {
            int ch = ChapterOf(idx); double f = 1;
            var el = ChapterElement(ch);
            if (el == Element.Light || el == Element.Shadow) f *= Curve.LSEase;
            if (idx < ClassicStages && ch < Curve.Chapter.Length && Curve.ChapterFix.TryGetValue(ch, out var c)) f *= c / Curve.Chapter[ch];
            if (Curve.StageEase.TryGetValue(idx, out var e)) f *= e;
            return f;
        }

        public static List<List<EnemySpec>> StageWaves(int idx) => StageWaves(idx, Heroes);
        // Act 1 draws enemies from the web game's 24 heroes (identical stages); act 2 from the frozen
        // Act2EnemyIds list. Both are fixed whatever else joins the roster (the overload lets the tests
        // check that by passing a bigger roster).
        public static HeroDef[] EnemyPool(int idx, IReadOnlyList<HeroDef> roster)
        {
            if (ReferenceEquals(roster, Heroes)) return idx < ClassicStages ? Classic : Act2Pool;
            if (idx < ClassicStages) return roster.Take(Classic.Length).ToArray();
            var byId = roster.ToDictionary(h => h.Id);
            return Act2EnemyIds.Select(id => byId[id]).ToArray();
        }
        public static List<List<EnemySpec>> StageWaves(int idx, IReadOnlyList<HeroDef> roster)
        {
            var rng = new Seeded(idx + 7);
            var g = Grade(idx);
            g.Mul *= CampaignEase(idx);
            var pool = EnemyPool(idx, roster);
            var chapterEl = ChapterElement(ChapterOf(idx));
            var waves = new List<List<EnemySpec>>();
            int waveCount = IsBossStage(idx) ? 3 : 2;
            for (int w = 0; w < waveCount; w++)
            {
                var wave = new List<EnemySpec>();
                int n = idx < 2 ? 2 : 3;
                for (int i = 0; i < n; i++)
                {
                    var t = pool[(int)Math.Floor(rng.Next() * pool.Length)];
                    wave.Add(new EnemySpec { Template = t, Level = g.Level, Stars = g.Stars, Mul = g.Mul, Spd = g.Spd, ShownLevel = g.ShownLevel, El = rng.Next() < 0.5 ? chapterEl : t.Element });
                }
                if (IsBossStage(idx) && w == waveCount - 1)
                {
                    var t = pool[(int)Math.Floor(rng.Next() * pool.Length)];
                    wave[1] = new EnemySpec { Template = t, Level = g.Level, Stars = g.Stars, Mul = g.Mul, Spd = g.Spd, ShownLevel = g.ShownLevel + 2, El = chapterEl, Boss = true };
                }
                waves.Add(wave);
            }
            return waves;
        }

        public static Reward StageRewards(int idx, bool firstClear)
        {
            int level = StageLevel(idx);
            // Past the level cap (Act 2) rewards keep growing with the stage (Unity-only, PLAN step 99).
            double grow = 1 + Curve.Act2RewardPerStage * Math.Max(0, idx - Curve.RewardCapIdx);
            var r = new Reward { Gold = Js.RoundInt((200 + level * 60.0) * grow), Xp = Js.RoundInt((60 + level * level * 3.2) * grow) };
            if (firstClear)
            {
                r.Common = 1;
                if (IsBossStage(idx)) { r.Mystic = 1; r.Gold *= 3; }
                if (IsBossStage(idx) && (idx + 1) % (StagesPerChapter * 3) == 0) r.Radiant = 1;
                // Owner decision tomes-week1 (2026-12-05, option A): 1 Skill Tome on each Act I boss first clear, so skill upgrades
                // open in week 1 (FTUE_AND_PACING.md section 12). First clears only: replays never pay it. 10 Tomes in all.
                if (IsBossStage(idx) && idx < ClassicStages) r.Tome += Curve.ActIBossFirstClearTome;
            }
            return r;
        }
        // Owner decision tomes-backpay: a save that cleared Act I bosses before their first-clear Skill Tome existed gets those
        // Tomes once, on its next launch. The save flag makes it once-only; the count is the Act I bosses already cleared.
        public int BossTomesOwed => S.bossTomesBackpaid || !S.started ? 0
            : Enumerable.Range(0, Math.Min(S.cleared, ClassicStages)).Count(IsBossStage) * Curve.ActIBossFirstClearTome;
        public int BackpayBossTomes()
        {
            if (S.bossTomesBackpaid || !S.started) return 0;
            int n = BossTomesOwed;
            S.bossTomesBackpaid = true; S.tomes += n;
            return n;
        }
        public static string BackpayToast(int n) => $"+{n} {TomeName(n)}: one for each Act I boss you have already beaten";

        public GearSave RollStageGear(int idx)
        {
            double chance = IsBossStage(idx) ? 0.9 : 0.45;
            if (R() > chance) return null;
            int chapter = ChapterOf(idx);
            int top = Math.Min(5, 1 + chapter / 2 + (IsBossStage(idx) ? 1 : 0));
            int rarity = Math.Max(1, top - (R() < 0.55 ? 1 : 0) - (R() < 0.2 ? 1 : 0));
            return MakeGear(rarity);
        }

        public sealed class VictoryResult { public Reward Reward; public bool FirstClear; public List<(HeroSave hero, int levels)> LevelUps = new List<(HeroSave, int)>(); public GearSave Gear; }
        public VictoryResult CompleteStage(int idx)
        {
            MigrateRetention(); // before S.cleared moves (Renown counts cleared stages once)
            bool first = idx == S.cleared;
            var r = StageRewards(idx, first);
            Grant(r);
            var res = new VictoryResult { Reward = r, FirstClear = first };
            foreach (var h in Team) { int n = GiveXp(h, r.Xp); if (n > 0) res.LevelUps.Add((h, n)); }
            res.Gear = RollStageGear(idx);
            if (first) { S.cleared++; AddRenown(IsBossStage(idx) ? Renown.FirstClearBoss : Renown.FirstClear); }
            S.wins++; BumpQuest("win");
            return res;
        }

        // Quit rule (owner decision 2026-11-27, PMO D3): a Titan try is used when the fight starts, so leaving
        // or closing the game mid-fight no longer gives a free retry. Practice never calls this. Save right after.
        bool _titanStarted;
        public bool StartTitan()
        {
            EnsureDaily();
            if (S.daily.titanTries <= 0) return false;
            S.daily.titanTries--;
            _titanStarted = true;
            return true;
        }

        public Reward CompleteTitan(long damage)
        {
            EnsureDaily();
            var tier = TitanTiers[0];
            foreach (var t in TitanTiers) if (damage >= t.Dmg) tier = t;
            if (_titanStarted) _titanStarted = false; // the try was used at the start
            else S.daily.titanTries = Math.Max(0, S.daily.titanTries - 1); // no StartTitan (the web game's order)
            S.daily.titanBest = Math.Max(S.daily.titanBest, damage);
            S.titanBestAllTime = Math.Max(S.titanBestAllTime, damage);
            Grant(tier.Reward); BumpQuest("titan");
            return tier.Reward;
        }

        public void StartWith(string starterId)
        {
            var a = AddHero(starterId); var b = AddHero("pell"); var c = AddHero("odo");
            S.team = new List<int> { a.uid, b.uid, c.uid };
            foreach (var h in new[] { a, b, c }) Equip(h, MakeGear(1, Slot.Weapon));
            S.started = true;
            S.bossTomesBackpaid = true;   // a new save earns the boss Tomes as it plays: nothing to back-pay
        }
    }
}
