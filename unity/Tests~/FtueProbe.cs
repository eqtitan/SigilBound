// New-player probe (`dotnet run -c Release -- ftue [seeds]`; FTUE_AND_PACING.md). The campaign probe plays fixed four-hero
// lineups at the stars, level and gear each stage expects, so it can't see the first session (L115). This one starts a REAL
// new save (Game.StartWith: the starter, Pell and Odo at level 1, one Worn weapon each, 5,000 gold, 5 Worn and 3 Mystic
// shards) and plays it with a simple, sensible policy, day by day: claim the login and daily quests, summon every shard,
// field the four strongest heroes, rank up at the cap when fodder allows, train with gold, upgrade gear, try the Titan once,
// run dungeons once open, push the next stage and replay the last cleared stage after a loss.
// Minutes are game-time estimates (1.5 s per action at 1x, 2x from the fourth battle, 12 s of menus per battle); the game
// has no telemetry, so read them as a shape, not a stopwatch. It reads the game; it changes nothing.
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class FtueProbe
{
    sealed class PRun
    {
        public string Starter; public int Seed;
        public double Min; public int Battles, Losses;
        public Dictionary<int, int> StageAtMin = new Dictionary<int, int>();   // minute mark -> stages cleared
        public List<int> StageAtDay = new List<int>();                          // end of each day -> stages cleared
        public Dictionary<int, int> LossesAt = new Dictionary<int, int>();      // stage idx -> losses there
        public Dictionary<int, int> CapBlocked = new Dictionary<int, int>();    // stage idx -> losses with a capped, un-rankable team hero
        public double FirstLossMin = -1; public int FirstLossStage = -1;
        public double FirstRankUpMin = -1, FirstCapMin = -1;
        public List<string> Log = new List<string>();
        public string Team = "";
        public int RankUps, Summons, TomesGot, Tomes7;
    }

    static readonly int[] Marks = { 5, 10, 15, 20, 30, 45, 60 };

    // Informed = also presses "Rank up all" (every hero, train to cap) once a day with the gold left after the team, which
    // builds the 2- and 3-star fodder the team's next stars need. Naive = ranks up team heroes only.
    // Helper = when stuck (3+ losses on the next stage) taps "Prepare fodder" (Game.PlanFodder, change D) on each capped team
    // hero short of safe fodder, then ranks up.
    static bool Informed, Helper;
    const int Days = 21;
    // `-- ftue tomes [seeds]`: the naive player, spending every Skill Tome on its strongest team hero (last skill first),
    // under four Tome options for the first weeks (the owner card in FTUE_AND_PACING.md section 12). Probe-only grants.
    static int TomeOpt; static bool Tomes_On;
    static readonly string[] TomeNames = { "today (no extra Tomes)", "1 Tome on each Act I boss first clear", "welcome week: +1 Tome for finishing all dailies, days 1-7", "1 Tome on the 2-6, 4-6 and 6-6 first clears" };
    public static void Tomes(int seeds)
    {
        Tomes_On = true;
        for (TomeOpt = 0; TomeOpt < 4; TomeOpt++)
        {
            var all = new List<PRun>();
            foreach (var st in Starters) for (int s = 0; s < seeds; s++) all.Add(Play(st, 1000 + s, false));
            string Med(int d) { var v = all.Select(r => r.StageAtDay[d]).OrderBy(c => c).ToList(); return $"{v[v.Count / 2]} (p10 {v[v.Count / 10]})"; }
            var tomes = all.Select(r => r.TomesGot).OrderBy(c => c).ToList();
            Console.WriteLine($"TOMES {TomeOpt} {TomeNames[TomeOpt]}: Tomes by day 7 median {all.Select(r => r.Tomes7).OrderBy(c => c).ElementAt(all.Count / 2)}, by day 14 {tomes[tomes.Count / 2]}; stage day 3 {Med(2)}, day 7 {Med(6)}, day 14 {Med(13)}");
        }
        TomeOpt = 0; Tomes_On = false;
    }
    public static void Run(int seeds)
    {
        foreach (var mode in new[] { 0, 1, 2 })
        {
            Informed = mode == 1; Helper = mode == 2; Console.WriteLine();
            Console.WriteLine(mode == 1 ? "===== INFORMED player (also presses Rank up all, every hero, train to cap, daily) ====="
                : mode == 2 ? "===== HELPER player (taps Prepare fodder on each capped team hero: change D) =====" : "===== NAIVE player (team rank-ups only) =====");
            RunOne(seeds);
        }
    }
    static void RunOne(int seeds)
    {
        var all = new List<PRun>();
        foreach (var st in Starters)
            for (int s = 0; s < seeds; s++) all.Add(Play(st, 1000 + s, s == 0 && st == Starters[0]));

        Console.WriteLine("FTUE probe: " + all.Count + " runs (" + seeds + " seeds x " + Starters.Length + " starters)");
        Console.WriteLine("-- first session (day 1, 60 min) --");
        foreach (var m in Marks)
        {
            var v = all.Select(r => r.StageAtMin.TryGetValue(m, out var c) ? c : -1).Where(c => c >= 0).OrderBy(c => c).ToList();
            if (v.Count == 0) continue;
            Console.WriteLine($"MIN {m,3}: stages cleared median {v[v.Count / 2]} (p10 {v[v.Count / 10]}, p90 {v[v.Count * 9 / 10]}) = stage {Game.StageLabel(Math.Max(0, v[v.Count / 2] - 1))} won");
        }
        var fl = all.Where(r => r.FirstLossMin >= 0).Select(r => r.FirstLossMin).OrderBy(x => x).ToList();
        var fls = all.Where(r => r.FirstLossStage >= 0).GroupBy(r => r.FirstLossStage).OrderByDescending(g => g.Count()).Take(4).Select(g => $"{Game.StageLabel(g.Key)} x{g.Count()}");
        if (fl.Count > 0) Console.WriteLine($"FIRST LOSS: median minute {fl[fl.Count / 2]:0} ; at stages {string.Join(", ", fls)}");
        var fc = all.Where(r => r.FirstCapMin >= 0).Select(r => r.FirstCapMin).OrderBy(x => x).ToList();
        if (fc.Count > 0) Console.WriteLine($"FIRST TEAM HERO AT LEVEL CAP: median minute {fc[fc.Count / 2]:0}");
        var fr = all.Where(r => r.FirstRankUpMin >= 0).Select(r => r.FirstRankUpMin).OrderBy(x => x).ToList();
        Console.WriteLine($"FIRST RANK-UP: {fr.Count}/{all.Count} runs; median minute {(fr.Count > 0 ? fr[fr.Count / 2].ToString("0") : "-")}");
        Console.WriteLine("-- days (day 1 60 min, then 30 min a day, 21 days) --");
        int days = all[0].StageAtDay.Count;
        for (int d = 0; d < days; d++)
        {
            var v = all.Select(r => r.StageAtDay[d]).OrderBy(c => c).ToList();
            Console.WriteLine($"DAY {d + 1,2}: stages cleared median {v[v.Count / 2]} (p10 {v[v.Count / 10]}, p90 {v[v.Count * 9 / 10]})");
        }
        Console.WriteLine("-- walls: stages where runs lost 3+ times --");
        var walls = new Dictionary<int, (int runs, int losses, int capped)>();
        foreach (var r in all)
            foreach (var kv in r.LossesAt.Where(kv => kv.Value >= 3))
            {
                walls.TryGetValue(kv.Key, out var w);
                walls[kv.Key] = (w.runs + 1, w.losses + kv.Value, w.capped + (r.CapBlocked.TryGetValue(kv.Key, out var c) ? c : 0));
            }
        foreach (var kv in walls.OrderBy(k => k.Key))
            Console.WriteLine($"WALL {Game.StageLabel(kv.Key),-5} {kv.Value.runs,3}/{all.Count} runs stuck, {kv.Value.losses} losses, {kv.Value.capped} with a capped hero that could not rank up");
        foreach (var st in Starters)
        {
            var rs = all.Where(r => r.Starter == st).ToList();
            var d7 = rs.Select(r => r.StageAtDay[Math.Min(6, days - 1)]).OrderBy(c => c).ToList();
            Console.WriteLine($"STARTER {st,-7}: day 7 median {d7[d7.Count / 2]} stages; rank-ups median {rs.Select(r => r.RankUps).OrderBy(x => x).ElementAt(rs.Count / 2)}; final team e.g. {rs[0].Team}");
        }
        Console.WriteLine("-- run 1 log (first 40 lines) --");
        foreach (var l in all[0].Log.Take(40)) Console.WriteLine("  " + l);
        foreach (var l in all[0].Log.Where(x => x.Contains("END DAY") || x.Contains("PLAN "))) Console.WriteLine("  " + l);
    }

    static PRun Play(string starter, int seed, bool log)
    {
        var day0 = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        var g = new Game(seed: seed);
        int dayN = 0;
        g.Now = () => day0.AddDays(dayN);
        var run = new PRun { Starter = starter, Seed = seed };
        g.StartWith(starter);
        void L(string s) { if (log) run.Log.Add($"{run.Min,5:0.0}m  {s}"); }

        for (dayN = 0; dayN < Days; dayN++)
        {
            double budget = dayN == 0 ? 60 : 30, start = run.Min;
            g.EnsureDaily(); g.EnsureModes();
            var lr = g.ClaimLogin(); if (lr != null) L($"login day {g.S.loginDay}: {lr}");
            bool titanDone = false;
            if (Informed && dayN > 0) { int n = g.ApplyRankAll(g.PlanRankAll(0, false, true)); if (n > 0) L($"rank up all: {n} steps"); }
            while (run.Min - start < budget)
            {
                bool allBefore = g.S.daily.cAll;
                Manage(g, run, L);
                if (TomeOpt == 2 && !allBefore && g.S.daily.cAll && dayN < 7) { g.S.tomes++; run.TomesGot++; }
                // Titan once a day (the daily quest) once the team has four heroes.
                if (!titanDone && g.Team.Count >= 3 && run.Battles >= 6)
                {
                    titanDone = true;
                    if (g.StartTitan()) { var b = Battle.ForTitan(g); int t = Count(b); var rw = g.CompleteTitan(b.TitanDamage); Spend(run, t); L($"Titan {b.TitanDamage:N0} dmg: {rw}"); }
                }
                // Dungeons: the highest floor cleared (or the next) in Hall of Echoes, then the Vault.
                if (g.DungeonsOpen)
                {
                    bool ran = false;
                    foreach (var k in new[] { DungeonKey.Trial, DungeonKey.Vault })
                    {
                        if (g.DungeonRunsLeft(k) <= 0) continue;
                        int f = Math.Min(Trials.DungeonFloors - 1, g.DungeonFloorsCleared(k));
                        for (; f >= 0; f--)
                        {
                            var b = Battle.ForDungeon(g, k, f); int t = Count(b); Spend(run, t);
                            if (b.Result == BattleResult.Victory) { var dr = g.CompleteDungeon(k, f); L($"{k} floor {f + 1} won: {dr.Reward}"); break; }
                            if (f < g.DungeonFloorsCleared(k)) { f = 0; break; } // lost a floor already cleared: stop for today
                        }
                        ran = true; break;
                    }
                    if (ran) continue;
                }
                if (g.S.cleared >= TotalStages) break;
                int idx = g.S.cleared;
                var bs = Battle.ForStage(g, idx); int turns = Count(bs); Spend(run, turns);
                if (bs.Result == BattleResult.Victory)
                {
                    var res = g.CompleteStage(idx);
                    if (res.FirstClear && Game.IsBossStage(idx) && idx < ClassicStages && (TomeOpt == 1 || (TomeOpt == 3 && (idx == 11 || idx == 23 || idx == 35)))) { g.S.tomes++; run.TomesGot++; }
                    L($"WIN  {Game.StageLabel(idx)} (team {TeamStr(g)}): {res.Reward}");
                }
                else
                {
                    run.Losses++;
                    run.LossesAt[idx] = (run.LossesAt.TryGetValue(idx, out var n) ? n : 0) + 1;
                    if (run.FirstLossMin < 0) { run.FirstLossMin = run.Min; run.FirstLossStage = idx; }
                    if (g.Team.Any(h => h.level >= MaxLevelFor(h.stars) && !g.CanRankUp(h)))
                        run.CapBlocked[idx] = (run.CapBlocked.TryGetValue(idx, out var c) ? c : 0) + 1;
                    L($"LOSS {Game.StageLabel(idx)} (team {TeamStr(g)})");
                    if (idx > 0) { var rb = Battle.ForStage(g, idx - 1); Spend(run, Count(rb)); if (rb.Result == BattleResult.Victory) g.CompleteStage(idx - 1); }
                }
                foreach (var m in Marks) if (!run.StageAtMin.ContainsKey(m) && run.Min >= m && dayN == 0) run.StageAtMin[m] = g.S.cleared;
            }
            foreach (var m in Marks) if (!run.StageAtMin.ContainsKey(m) && dayN == 0) run.StageAtMin[m] = g.S.cleared;
            run.StageAtDay.Add(g.S.cleared);
            if (dayN == 6) run.Tomes7 = run.TomesGot;
            var byStars = string.Join(" ", g.S.heroes.GroupBy(h => h.stars).OrderBy(x => x.Key).Select(x => $"{x.Key}*:{x.Count()}"));
            var gearStr = string.Join(" ", g.Team.Select(h => new[] { Slot.Weapon, Slot.Helm, Slot.Chest, Slot.Boots }.Count(s => h.GetGear(s) != 0) + "pc/+" + new[] { Slot.Weapon, Slot.Helm, Slot.Chest, Slot.Boots }.Select(s => g.GearByUid(h.GetGear(s))).Where(x => x != null).Select(x => x.level).DefaultIfEmpty(0).Max()));
            L($"END DAY {dayN + 1}: stage {g.S.cleared}, gold {g.S.gold:N0}, essence {g.S.essence}, tomes {g.S.tomes}, heroes {g.S.heroes.Count} ({byStars}), team {TeamStr(g)}, team gear {gearStr}, losses so far {run.Losses}");
        }
        run.Team = TeamStr(g);
        return run;
    }

    static void Manage(Game g, PRun run, Action<string> L)
    {
        // Shards: summon everything.
        foreach (var sh in new[] { Shard.Radiant, Shard.Mystic, Shard.Common })
            while (g.ShardCount(sh) > 0) { var got = g.Summon(sh, 1); run.Summons++; foreach (var h in got) if (Hero(h.id).Rarity >= Rarity.Epic) L($"summon {sh}: {Hero(h.id).Rarity} {h.id}"); }
        // Team: the four strongest by power.
        var best = g.S.heroes.OrderByDescending(h => g.Power(h)).Take(4).Select(h => h.uid).ToList();
        if (!best.SequenceEqual(g.S.team)) g.S.team = best;
        g.AutoEquipTeam();
        // Rank up at the cap when the auto-picked fodder and gold allow.
        foreach (var h in g.Team)
        {
            if (h.level >= MaxLevelFor(h.stars) && run.FirstCapMin < 0) run.FirstCapMin = run.Min;
            if (g.CanRankUp(h))
            {
                var f = g.AutoFill(h);
                if (f.Count >= h.stars && g.RankUp(h, f.Take(h.stars).ToList())) { run.RankUps++; if (run.FirstRankUpMin < 0) run.FirstRankUpMin = run.Min; L($"rank up {h.id} to {h.stars} stars"); }
            }
        }
        // Change D: prepare fodder for a capped team hero who can't rank up, then rank up.
        if (Helper && run.LossesAt.TryGetValue(g.S.cleared, out var stuckHere) && stuckHere >= 3)
            foreach (var h in g.Team.Where(h => h.stars < MaxStars && h.level >= MaxLevelFor(h.stars) && g.FodderReady(h) < h.stars).ToList())
            {
                var plan = g.PlanFodder(h);
                int n = g.ApplyRankAll(plan);
                if (n > 0) L($"prepare fodder for {h.id}: {n} steps");
                { var f = g.AutoFill(h); if (f.Count >= h.stars && g.RankUp(h, f.Take(h.stars).ToList())) { run.RankUps++; L($"rank up {h.id} to {h.stars} stars"); } }
            }
        // Train with gold, weakest first, keeping the next rank-up's gold.
        foreach (var h in g.Team.OrderBy(h => h.level))
            while (h.level < MaxLevelFor(h.stars) && g.S.gold > RankUpGold(h.stars) + 500 && g.Train(h, false)) { }
        // Gear: three upgrades a day for the quest, more when gold is plentiful.
        int ups = 0;
        foreach (var gr in g.Team.SelectMany(h => new[] { Slot.Weapon, Slot.Helm, Slot.Chest, Slot.Boots }.Select(s => g.GearByUid(h.GetGear(s)))).Where(x => x != null).OrderBy(x => x.level))
            if ((g.S.daily.upgrade < 3 || g.S.gold > 30000) && ups < 6 && g.UpgradeGear(gr)) ups++;
        foreach (var q in DailyQuests) g.ClaimQuest(q.Id);
        foreach (var a in Game.Achievements) if (g.AchReady(a)) { var ar = g.ClaimAch(a.Id); if (ar != null) run.TomesGot += ar.Tome; }
        // Tomes (the tomes probe only): every Tome on the strongest team hero, its last skill first.
        if (TomeOpt >= 0 && Tomes_On)
        {
            var top = g.Team.OrderByDescending(g.Power).FirstOrDefault();
            if (top != null) for (int i = Hero(top.id).Skills.Length - 1; i >= 0; i--) while (g.SkillUp(top, i)) { }
        }
    }

    static int Count(Battle b)
    {
        int n = 0;
        for (; !b.Over && n < 3000; n++)
        {
            var u = b.NextActor(); if (u == null) break;
            var (_, skip) = b.BeginTurn(u);
            if (!skip) { var c = b.AiChoose(u); b.Act(u, c.skill, c.target); }
            b.EndTurn(u, out _);
        }
        return n;
    }
    static void Spend(PRun run, int turns)
    {
        run.Battles++;
        double speed = run.Battles <= 3 ? 1 : 2;
        run.Min += (turns * 1.5 / speed + 12) / 60.0;
    }
    static string TeamStr(Game g) => string.Join(" ", g.Team.Select(h => $"{h.id}{h.stars}*L{h.level}"));

    // `-- ftue follower [runs]`: the TUTORIAL FOLLOWER, a new player who does only what the tutorial and tips say: summons
    // every shard (the game puts summons into empty team slots), trains the hero the tutorial rings with the starting gold,
    // Auto-equips found gear (the gear tip), claims quests, and pushes the campaign, replaying the last cleared stage after a
    // loss. No other training, no rank-ups, no team edits. Reports chapters 1-2: losses per stage and the minute stage 2-6
    // is won. `ease` (optional): stage index / factor pairs that override Curve.StageEase, to fit FTUE change B; probe-only.
    public static void Follower(int runs, double[] ease = null, bool advice = false, bool before = false)
    {
        var se = (Dictionary<int, double>)Curve.StageEase;
        var keep = se.ToDictionary(k => k.Key, k => k.Value);
        if (ease != null) for (int i = 0; i + 1 < ease.Length; i += 2) se[(int)ease[i]] = ease[i + 1];
        var loss = new int[12]; var stuck = new int[12]; var mins = new List<double>(); int done = 0;
        for (int r = 0; r < runs; r++)
        {
            var g = new Game(seed: 7000 + r); g.Now = () => new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
            g.StartWith(Starters[r % 3]); g.EnsureDaily(); g.ClaimLogin();
            var run = new PRun();
            foreach (var sh in new[] { Shard.Radiant, Shard.Mystic, Shard.Common }) while (g.ShardCount(sh) > 0) { g.Summon(sh, 1); if (before) foreach (var j in g.LastJoined) g.S.team.Remove(j.uid); }
            var starter = g.Team[0]; while (g.Train(starter, false)) { }
            var lossAt = new int[12];
            while (g.S.cleared < 12 && run.Min < 60)
            {
                foreach (var sh in new[] { Shard.Radiant, Shard.Mystic, Shard.Common }) while (g.ShardCount(sh) > 0) { g.Summon(sh, 1); if (before) foreach (var j in g.LastJoined) g.S.team.Remove(j.uid); }
                if (g.S.gear.Any(x => g.GearOwner(x) == null)) g.AutoEquipTeam();
                foreach (var q in DailyQuests) g.ClaimQuest(q.Id);
                int idx = g.S.cleared; var b = Battle.ForStage(g, idx); Spend(run, Count(b));
                if (b.Result == BattleResult.Victory) g.CompleteStage(idx);
                else { loss[idx]++; lossAt[idx]++; if (advice) DoAdvice(g, idx); if (idx > 0) { var rb = Battle.ForStage(g, idx - 1); Spend(run, Count(rb)); if (rb.Result == BattleResult.Victory) g.CompleteStage(idx - 1); } }
            }
            for (int i = 0; i < 12; i++) if (lossAt[i] >= 3) stuck[i]++;
            if (g.S.cleared >= 12) { done++; mins.Add(run.Min); }
        }
        se.Clear(); foreach (var kv in keep) se[kv.Key] = kv.Value;
        mins.Sort();
        if (advice) { Console.WriteLine("   advice shown: " + string.Join(", ", AdviceSeen.OrderByDescending(k => k.Value).Take(10).Select(k => $"{k.Key} {k.Value}"))); AdviceSeen.Clear(); }
        Console.WriteLine($"FOLLOWER{(before ? " BEFORE (summons stay on the bench, generic defeat text)" : advice ? " + DEFEAT ADVICE" : "")} ease {(ease == null ? "today" : string.Join("/", ease))}: chapters 1-2 done in 60 min {done}/{runs}, median minute {(mins.Count > 0 ? mins[mins.Count / 2].ToString("0") : "-")}");
        Console.WriteLine("   losses per run: " + string.Join("  ", Enumerable.Range(0, 12).Select(i => $"{Game.StageLabel(i)} {loss[i] / (double)runs:0.0}")));
        Console.WriteLine("   stuck (3+ losses): " + string.Join("  ", Enumerable.Range(0, 12).Where(i => stuck[i] > 0).Select(i => $"{Game.StageLabel(i)} {stuck[i]}/{runs}")));
    }

    // What a player who taps the defeat card's advice button gets (Core/StrengthAdvice): trains that hero with the gold there
    // is, ranks up when it says so (auto-picked fodder), Auto-equips, or fills the empty slot with the strongest spare hero.
    public static Dictionary<string, int> AdviceSeen = new Dictionary<string, int>();
    static void DoAdvice(Game g, int stage)
    {
        var a = StrengthAdvice.For(g, stage); var h = g.HeroByUid(a.HeroUid);
        string key = Game.StageLabel(stage) + " " + a.Kind; AdviceSeen[key] = (AdviceSeen.TryGetValue(key, out var c0) ? c0 : 0) + 1;
        if (stage == 5 && AdviceSeen[key] <= 2) Console.WriteLine($"   e.g. at 1-6: {a.Text} | team {TeamStr(g)} gold {g.S.gold}");
        switch (a.Kind)
        {
            case AdviceKind.EmptySlot: g.FillTeam(g.S.heroes.Where(x => !g.S.team.Contains(x.uid))); break;
            case AdviceKind.Swap: { var w = g.Team.OrderBy(g.Power).First(); g.S.team[g.S.team.IndexOf(w.uid)] = a.HeroUid; break; }
            case AdviceKind.Train: if (h != null) while (h.level < Game.StageLevel(stage) + 2 && g.Train(h, false)) { } break;
            case AdviceKind.RankUp: if (h != null) { var f = g.AutoFill(h); if (f.Count >= h.stars) g.RankUp(h, f.Take(h.stars).ToList()); } break;
            case AdviceKind.Gear: g.AutoEquipTeam(); break;
        }
    }

    // `-- ftue bosses [runs]`: every Act I boss stage against RANDOM four-hero teams (one Common, two Rares, one Epic: what a
    // first week's summons give) at exactly the stars, level and gear the campaign probe gives its curated lineup. Shows how
    // much of the probe's "mid" win rate comes from the hand-picked starters + Kaito.
    static readonly List<HeroDef>[] Pools = new[] { Rarity.Common, Rarity.Rare, Rarity.Rare, Rarity.Epic }.Select(Game.SummonPool).ToArray();
    // Win % at stage idx for the curated mid lineup (kind 0), a random C/R/R/E team (1) or starter + Pell + Odo + a Rare (2),
    // at the campaign probe's stars, level and four gear pieces.
    static int BossWin(int idx, int kind, int runs)
    {
        Func<Game, Random, string[]> pick = kind == 0 ? (g, r) => new[] { "ysolde", "corvan", "hask", "kaito" }
            : kind == 1 ? (g, r) => Pools.Select(p => p[r.Next(p.Count)].Id).Distinct().ToArray()
            : (Func<Game, Random, string[]>)((g, r) => new[] { Starters[r.Next(3)], "pell", "odo", Pools[1][r.Next(Pools[1].Count)].Id }.Distinct().ToArray());
        int salt = kind;
            {
                int lvl = Game.StageLevel(idx), wins = 0; var rng = new Random(idx * 7 + salt);
                for (int k = 0; k < runs; k++)
                {
                    var gg = new Game(seed: idx * 100 + k + salt);
                    gg.S.team = pick(gg, rng).Select(id =>
                    {
                        var hh = gg.AddHero(id);
                        hh.stars = Math.Max(hh.stars, Math.Min(5, (int)Math.Ceiling(lvl / 10.0)));
                        hh.level = Math.Min(MaxLevelFor(hh.stars), lvl);
                        foreach (Slot s in Enum.GetValues(typeof(Slot))) { var gr = gg.MakeGear(Math.Min(5, 1 + idx / 12), s); gr.level = Math.Min(10, idx / 6 + 2); gg.Equip(hh, gr); }
                        return hh.uid;
                    }).ToList();
                    if (Battle.ForStage(gg, idx).RunAuto() == BattleResult.Victory) wins++;
                }
                return wins * 100 / runs;
            }
    }

    // `-- ftue fit [runs]`: for each Act I boss, the gentlest extra ease (on top of today's) that lifts a random C/R/R/E team
    // to 55%, in steps of 0.025 down to 0.75; probe-only (mutates Curve.StageEase and restores it).
    public static void Fit(int runs)
    {
        var se = (Dictionary<int, double>)Curve.StageEase;
        var keep = se.ToDictionary(k => k.Key, k => k.Value);
        for (int idx = StagesPerChapter - 1; idx < ClassicStages; idx += StagesPerChapter)
        {
            double baseE = keep.TryGetValue(idx, out var b0) ? b0 : 1;
            int r0 = BossWin(idx, 1, runs), c0 = BossWin(idx, 0, runs);
            double f = 1; int r = r0, c = c0;
            while (r < 55 && f > 0.751) { f -= 0.025; se[idx] = baseE * f; r = BossWin(idx, 1, runs); c = BossWin(idx, 0, runs); }
            se.Clear(); foreach (var kv in keep) se[kv.Key] = kv.Value;
            Console.WriteLine($"FIT {Game.StageLabel(idx),-5}: random {r0}% -> {r}%  curated {c0}% -> {c}%  ease x{f:0.000}");
        }
    }

    public static void Bosses(int runs)
    {
        Console.WriteLine("BOSSES: curated mid lineup vs random C/R/R/E teams at the probe's stars, level and gear");
        for (int idx = StagesPerChapter - 1; idx < ClassicStages; idx += StagesPerChapter)
        {
            int cur = BossWin(idx, 0, runs), rnd = BossWin(idx, 1, runs), fresh = BossWin(idx, 2, runs);
            Console.WriteLine($"BOSS {Game.StageLabel(idx),-5} lv {Game.StageLevel(idx),2}: curated {cur,3}%  random C/R/R/E {rnd,3}%  starter+Pell+Odo+Rare {fresh,3}%");
        }
        // The real first boss: Game.StartWith's three heroes (a summon never joins the team by itself), the starting Worn
        // weapons only, at the levels chapter 1's XP gives (about 7), with and without a fourth hero added by hand.
        // Chapter 1 stage by stage, at the level the XP of the stages before gives (StageLevel), then 1-6 at higher levels.
        foreach (var four in new[] { false, true })
        {
            var cells = new List<string>();
            foreach (var (idx, lv) in new[] { (0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (5, 8), (5, 10) })
            {
                int wins = 0;
                for (int k = 0; k < runs; k++)
                {
                    var gg = new Game(seed: 5000 + k); gg.StartWith(Starters[k % 3]);
                    if (four) { var pool = Game.SummonPool(Rarity.Rare); var x = gg.AddHero(pool[k % pool.Count].Id); gg.S.team.Add(x.uid); }
                    foreach (var h in gg.Team) h.level = Math.Min(MaxLevelFor(h.stars), lv);
                    if (Battle.ForStage(gg, idx).RunAuto() == BattleResult.Victory) wins++;
                }
                cells.Add($"{Game.StageLabel(idx)}@L{lv} {wins * 100 / runs}%");
            }
            Console.WriteLine($"REAL START{(four ? " + a Rare added by hand" : " (3 heroes)")}, weapons only: {string.Join("  ", cells)}");
        }
    }
}
