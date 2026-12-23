// Hell's Puzzle (Core/Relics.cs, docs/sigilbound/art/HELLS_PUZZLE.md, owner decisions 2026-11-29): the battle rule,
// the save, the giveaway and the client wiring.
// - fires once per battle, on the holder's own hit, bosses and the Titan only;
// - +15% of a boss's max HP, +5% of the Titan's (its health bar's top tier), a separate hit that shields absorb;
// - the holder then pays 30% of its CURRENT HP, never fatal, straight from HP (its shield doesn't pay it);
// - deterministic (no RNG), so auto battle, auto replay and a replayed seed all behave the same;
// - the save keeps it (optional "relics" key), damaged values load cleanly, it is never in the gear bag, never sold,
//   never released with its holder; the grant runs once.
// Exact Titan values pin Game.Now (L038: the Titan's element follows the weekday).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class RelicTests
{
    // A plain single-target damaging basic skill (no pierce, execute, rage, effects or multi-hit), for exact duels.
    static HeroDef PlainHitter() => Heroes.First(h => h.Id != "titan" && h.Skills.Length > 0 && h.Skills[0].Mult > 0 && h.Skills[0].Target == Target.Enemy
        && h.Skills[0].Hits <= 1 && !h.Skills[0].Pierce && h.Skills[0].Execute == 0 && h.Skills[0].Rage == 0 && !h.Skills[0].Spread && h.Skills[0].Fx.Length == 0
        && h.Skills[0].Scale == Scale.Atk && h.FallHeal == 0);

    static (Battle b, Unit holder, Unit foe) Duel(int foeHp, bool boss, int holderHp = 5000, bool puzzle = true)
    {
        var t = PlainHitter();
        var a = Battle.MakeUnit(true, t, new Stats { El = Element.Flame, Hp = holderHp, Atk = 400, Def = 300, Spd = 130, Crit = 0, Cdmg = 50 });
        a.Puzzle = puzzle;
        var e = Battle.MakeUnit(false, t, new Stats { El = Element.Flame, Hp = foeHp, Atk = 100, Def = 300, Spd = 90, Crit = 0, Cdmg = 50 });
        e.Boss = boss;
        return (new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { e } }, new Random(3)), a, e);
    }

    // RunAuto, keeping every event (the client's loop does the same turn by turn).
    static List<BattleEvent> RunAll(Battle b, int maxTurns = 3000)
    {
        var all = new List<BattleEvent>();
        for (int n = 0; !b.Over && n < maxTurns; n++)
        {
            var u = b.NextActor(); if (u == null) break;
            var (ev, skip) = b.BeginTurn(u); all.AddRange(ev);
            if (!skip) { var c = b.AiChoose(u); all.AddRange(b.Act(u, c.skill, c.target)); }
            b.EndTurn(u, out _);
        }
        return all;
    }

    static Game Team(int seed, string holderId, int stars, int level, bool owned = true, bool hold = true)
    {
        var g = new Game(seed: seed) { Now = () => new DateTime(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc) };
        g.S.team = new[] { holderId, "corvan", "hask", "kaito" }.Select(id => { var h = g.AddHero(id); h.stars = stars; h.level = level; return h.uid; }).ToList();
        if (owned) { g.S.puzzleOwned = true; if (hold) g.EquipPuzzle(g.HeroByUid(g.S.team[0])); }
        return g;
    }

    public static void Run(Action<bool, string> check)
    {
        check(Relics.PuzzleBossPct == 0.15 && Relics.PuzzleTitanPct == 0.05 && Relics.PuzzleCost == 0.30 && Relics.TitanMaxHp == 180000,
            "puzzle: +15% of a boss's max HP, +5% of the Titan's (its top reward tier, 180k since READINESS item 18), costs 30% of current HP");

        // ---- the price never kills, and is 30% of current HP rounded down ----
        bool priceOk = true;
        for (int hp = 1; hp <= 20000; hp++) { int p = Relics.PuzzlePrice(hp); if (p < 0 || hp - p < 1 || (hp >= 4 && p != (int)Math.Floor(hp * 0.3))) priceOk = false; }
        check(priceOk && Relics.PuzzlePrice(1) == 0 && Relics.PuzzlePrice(2) == 0 && Relics.PuzzlePrice(10) == 3 && Relics.PuzzlePrice(0) == 0,
            "puzzle: the price is floor(30% of current HP), never the last point (1 HP pays nothing), for every HP 1..20000");

        // ---- exact duel on a boss: one normal hit, then the bonus, then the price ----
        {
            var (b, a, e) = Duel(100000, true);
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            var normal = ev.First(x => x.Type == EvType.Damage && x.Unit == e && x.Puzzle == PuzzleBeat.None);
            var crush = ev.SingleOrDefault(x => x.Puzzle == PuzzleBeat.Crush); var price = ev.SingleOrDefault(x => x.Puzzle == PuzzleBeat.Price);
            var open = ev.SingleOrDefault(x => x.Puzzle == PuzzleBeat.Open);
            check(open != null && open.Unit == a && open.Source == e && open.Type == EvType.Text && crush != null && crush.Unit == e && crush.Source == a && crush.Amount == 15000 && !crush.Crit,
                $"puzzle: on a boss the holder's hit adds exactly 15% of its max HP as its own hit (100,000 HP -> {crush?.Amount}), no crit");
            check(e.Hp == 100000 - normal.Amount - 15000, $"puzzle: the boss loses the normal hit plus the bonus ({100000 - e.Hp:N0} = {normal.Amount:N0} + 15,000)");
            check(price != null && price.Unit == a && price.Source == null && price.Amount == 1500 && a.Hp == 3500 && a.Alive,
                $"puzzle: then the holder pays 30% of its current HP (5,000 -> {a.Hp}), from no source (not counted as damage dealt)");
            check(ev.IndexOf(open) < ev.IndexOf(crush) && ev.IndexOf(crush) < ev.IndexOf(price) && ev.IndexOf(normal) < ev.IndexOf(open),
                "puzzle: event order is hit, Open, Crush, Price (the client stages the cinematic from them)");
            check(a.PuzzleSpent && a.DmgDealt == normal.Amount + 15000, "puzzle: spent after opening; the bonus counts as the holder's damage, the price doesn't");
            b.EndTurn(a, out _);
            // once per battle: the next hit is plain
            b.BeginTurn(a); var ev2 = b.Act(a, 0, e);
            check(!ev2.Any(x => x.Puzzle != PuzzleBeat.None) && a.Hp == 3500, "puzzle: fires once per battle (the second hit on the same boss is plain, no second price)");
        }
        // the price on a holder at low HP never kills (1 HP: nothing; 2 HP: nothing; 3 HP: 0 -> 3*0.3 = 0)
        foreach (int low in new[] { 1, 2, 3, 7 })
        {
            var (b, a, e) = Duel(100000, true, low);
            b.BeginTurn(a); b.Act(a, 0, e);
            check(a.Alive && a.Hp == low - Relics.PuzzlePrice(low) && a.Hp >= 1, $"puzzle: a holder on {low} HP survives the price (left {a.Hp})");
        }

        // ---- bosses and the Titan only ----
        {
            var (b, a, e) = Duel(100000, false);
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            check(!ev.Any(x => x.Puzzle != PuzzleBeat.None) && !a.PuzzleSpent && a.Hp == 5000, "puzzle: never on an ordinary enemy (stays closed, no price)");
        }
        {
            var (b, a, e) = Duel(100000, true, 5000, false);
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            check(!ev.Any(x => x.Puzzle != PuzzleBeat.None), "puzzle: nothing without the puzzle");
        }
        // a hit that kills the boss keeps it closed (no wasted price)
        {
            var (b, a, e) = Duel(5, true);
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            check(!e.Alive && !a.PuzzleSpent && !ev.Any(x => x.Puzzle != PuzzleBeat.None) && a.Hp == 5000, "puzzle: a hit that kills the boss keeps it closed (no price paid)");
        }
        // not on a counter: the holder's counter hit lands on the boss's turn
        {
            var (b, a, e) = Duel(100000, true);
            a.Effects.Add(new Effect { Type = FxType.Counter, Turns = 3 });
            b.BeginTurn(e); var ev = b.Act(e, 0, a);
            check(ev.Any(x => x.Type == EvType.Text && x.Text == "Counter!") && !a.PuzzleSpent && !ev.Any(x => x.Puzzle != PuzzleBeat.None),
                "puzzle: a counter hit (the boss's turn) doesn't open it; only the holder's own turn does");
        }

        // ---- shields ----
        {
            var (b, a, e) = Duel(100000, true);
            e.Effects.Add(new Effect { Type = FxType.Shield, Val = 999999, Turns = 3 });   // absorbs the normal hit and the whole bonus
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            var crush = ev.Single(x => x.Puzzle == PuzzleBeat.Crush); int ci = ev.IndexOf(crush);
            var absorbed = ev[ci - 1].Type == EvType.Absorb && ev[ci - 1].Unit == e ? ev[ci - 1].Amount : 0;
            check(crush.Amount == 0 && absorbed == 15000 && e.Hp == 100000 && a.PuzzleSpent && a.Hp == 3500,
                "puzzle: a big shield absorbs the whole bonus like any hit (no HP lost), and the puzzle is still spent and paid for");
        }
        {
            var (b, a, e) = Duel(100000, true);
            e.Effects.Add(new Effect { Type = FxType.Shield, Val = 0, Turns = 3 });
            var (b2, a2, e2) = Duel(100000, true);
            b2.BeginTurn(a2); var plain = b2.Act(a2, 0, e2).First(x => x.Type == EvType.Damage && x.Unit == e2).Amount;
            e.Effects[0].Val = plain + 4000;   // the normal hit and 4,000 of the bonus
            b.BeginTurn(a); var ev = b.Act(a, 0, e);
            var crush = ev.Single(x => x.Puzzle == PuzzleBeat.Crush); int ci = ev.IndexOf(crush);
            check(ev[ci - 1].Type == EvType.Absorb && ev[ci - 1].Amount == 4000 && crush.Amount == 11000 && e.Hp == 89000,
                $"puzzle: a part shield takes its share of the bonus (4,000 absorbed, {crush.Amount:N0} through)");
        }
        {
            var (b, a, e) = Duel(100000, true);
            a.Effects.Add(new Effect { Type = FxType.Shield, Val = 999, Turns = 3 });
            b.BeginTurn(a); b.Act(a, 0, e);
            check(a.Hp == 3500 && a.Shield != null && a.Shield.Val == 999, "puzzle: the holder's own shield doesn't pay the price (it comes from HP)");
        }

        // ---- the Titan: 5% of 220k twice (first two qualifying hits), counted as reward damage; one price; exact, clock pinned (L038) ----
        {
            var g = Team(31, "ysolde", 4, 40);
            var b = Battle.ForTitan(g);
            var holder = b.Allies.Single(u => u.Puzzle);
            var ev = RunAll(b);
            var crushes = ev.Where(x => x.Puzzle == PuzzleBeat.Crush).ToList();
            long viaEvents = ev.Where(x => x.Type == EvType.Damage && x.Unit != null && x.Unit.Titan).Sum(x => (long)x.Amount);
            check(Relics.PuzzleTitanOpens == 2 && crushes.Count == 2 && crushes.All(c => c.Unit.Titan && c.Amount == 9000) && b.TitanDamage == viaEvents && holder.PuzzleOpened == 2,
                $"puzzle: on the Titan it opens twice, each adding 5% of 180,000 = {crushes.FirstOrDefault()?.Amount:N0} ({crushes.Count} crushes), and both count toward the reward damage (total {b.TitanDamage:N0})");
            check(ev.Count(x => x.Puzzle == PuzzleBeat.Price) == 1 && b.Allies.Count(u => u.Puzzle) == 1 && holder.PuzzleSpent,
                "puzzle: only the holder carries it in battle; one price in the whole Titan fight, though it opens twice");
            var g2 = Team(31, "ysolde", 4, 40);
            var b2 = Battle.ForTitan(g2); var ev2 = RunAll(b2);
            check(b2.TitanDamage == b.TitanDamage && ev2.Count == ev.Count && ev2.Select(x => x.Amount).SequenceEqual(ev.Select(x => x.Amount)),
                $"puzzle: deterministic (the same seed and clock replay the same fight event for event: {b.TitanDamage:N0} twice)");
        }

        // ---- campaign boss stage with auto battle, then auto replay (a new battle opens it again) ----
        {
            int bossStage = 2 * StagesPerChapter - 1;   // 2-6: 1-6 was eased by the FTUE pass, and with its weaker enemies two of the three seeded replays no longer opened it on the boss
            var g = Team(7, "ysolde", 5, 30);
            int opened = 0, battles = 0;
            for (int k = 0; k < 3; k++)
            {
                var b = Battle.ForStage(g, bossStage); var ev = RunAll(b); battles++;
                int n = ev.Count(x => x.Puzzle == PuzzleBeat.Open);
                if (n == 1 && ev.Single(x => x.Puzzle == PuzzleBeat.Crush).Unit.Boss) opened++;
            }
            check(opened == battles, $"puzzle: auto battle on a boss stage opens it once per battle, on the boss, in each of {battles} replays ({opened}/{battles})");
            var only = Team(8, "ysolde", 5, 30);
            var plainStage = Battle.ForStage(only, 0); var evp = RunAll(plainStage);
            check(!evp.Any(x => x.Puzzle != PuzzleBeat.None), "puzzle: a stage without a boss never opens it");
        }
        {
            var g = Team(9, "ysolde", 5, 30, owned: true, hold: false);
            var b = Battle.ForStage(g, StagesPerChapter - 1);
            check(b.Allies.All(u => !u.Puzzle), "puzzle: owned but held by nobody: no hero carries it");
        }

        // ---- the save and the account rules ----
        {
            var g = new Game(seed: 4); g.StartWith("ysolde");
            string before = SaveCodec.ToJson(g.S);
            check(!before.Contains("\"relics\""), "puzzle save: a save without it writes no relics key (old saves stay as they were)");
            check(g.GrantTesterGift() && g.S.puzzleOwned && g.S.puzzleHolder == 0 && !g.GrantTesterGift(), "puzzle: the tester grant runs once (a second call grants nothing)");
            int gearBefore = g.S.gear.Count;
            var h0 = g.S.heroes[0]; var h1 = g.S.heroes[1];
            check(g.EquipPuzzle(h0) && g.HoldsPuzzle(h0) && g.EquipPuzzle(h1) && !g.HoldsPuzzle(h0) && g.HoldsPuzzle(h1) && g.S.gear.Count == gearBefore,
                "puzzle: any hero can hold it, moving it takes it off the last holder, and it never enters the gear bag");
            g.S.team.Remove(h1.uid); g.S.teams.Clear(); h1.weapon = h1.helm = h1.chest = h1.boots = 0; // nothing else protects it
            check(g.IsProtected(h1, Protect.Safe, out var why) && why == "Holding Hell's Puzzle" && !g.IsProtected(h1, Protect.Always), "puzzle: its holder is protected from bulk release and rank-up fodder");
            g.S.puzzleThanked = true;
            var back = SaveCodec.FromJson(SaveCodec.ToJson(g.S));
            check(back.puzzleOwned && back.puzzleHolder == h1.uid && back.puzzleThanked, "puzzle save: owned, holder and thank-you survive a save and load");
            g.Release(h1);
            check(g.S.puzzleOwned && g.S.puzzleHolder == 0 && g.PuzzleHolder == null, "puzzle: releasing its holder drops it back into the slot (the puzzle itself is never released)");
            var fresh = new Game(seed: 5); fresh.StartWith("hask");
            check(!fresh.EquipPuzzle(fresh.S.heroes[0]) && fresh.S.puzzleHolder == 0, "puzzle: can't be equipped on an account that doesn't own it");
        }
        {
            var g = new Game(seed: 4); g.StartWith("ysolde");
            var root = Json.Parse(SaveCodec.ToJson(g.S)) as Dictionary<string, object>;
            var cases = new Dictionary<string, object>
            {
                ["string"] = "yes", ["array"] = new List<object> { 1.0 }, ["number"] = 3.0,
                ["holder missing"] = new Dictionary<string, object> { [Relics.PuzzleId] = new Dictionary<string, object> { ["holder"] = 987654.0 } },
                ["holder junk"] = new Dictionary<string, object> { [Relics.PuzzleId] = new Dictionary<string, object> { ["holder"] = "x", ["thanked"] = "yes" } },
                ["holder huge"] = new Dictionary<string, object> { [Relics.PuzzleId] = new Dictionary<string, object> { ["holder"] = 1e300 } },
                ["entry not an object"] = new Dictionary<string, object> { [Relics.PuzzleId] = 1.0 },
                ["other relic"] = new Dictionary<string, object> { ["zz_future_relic"] = new Dictionary<string, object> { ["x"] = 1.0 } },
            };
            bool ok = true; var bad = new List<string>();
            foreach (var kv in cases)
            {
                root["relics"] = kv.Value;
                SaveData s = null;
                try { s = SaveCodec.FromJson(Json.Write(root)); } catch (Exception ex) { bad.Add(kv.Key + " threw " + ex.GetType().Name); ok = false; continue; }
                bool holderOk = s != null && (s.puzzleHolder == 0 || s.heroes.Any(h => h.uid == s.puzzleHolder));
                if (s == null || !holderOk) { ok = false; bad.Add(kv.Key); continue; }
                var again = SaveCodec.FromJson(SaveCodec.ToJson(s));
                if (again == null || again.puzzleOwned != s.puzzleOwned) { ok = false; bad.Add(kv.Key + " round trip"); }
                var gg = new Game(s, 1); var bb = Battle.ForStage(gg, StagesPerChapter - 1); RunAll(bb);
            }
            check(ok, "puzzle save: damaged relics values load cleanly (no throw, holder always a real hero or nobody, battles run) " + string.Join(", ", bad));
            root["relics"] = cases["other relic"];
            var s2 = SaveCodec.FromJson(Json.Write(root)); s2.puzzleOwned = true;
            var w = Json.Parse(SaveCodec.ToJson(s2)) as Dictionary<string, object>;
            check(!SaveCodec.FromJson(Json.Write(root)).puzzleOwned && Json.Obj(Json.Obj(w, "relics"), "zz_future_relic") != null && Json.Obj(Json.Obj(w, "relics"), Relics.PuzzleId) != null,
                "puzzle save: a newer build's other relic keys are kept and don't count as the puzzle");
        }

        // ---- wiring (sources) ----
        string root2 = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root2 != null && !Directory.Exists(Path.Combine(root2, "Assets", "Sigilbound")); i++) root2 = Path.GetDirectoryName(root2);
        if (root2 == null) { check(true, "puzzle wiring: sources not found here (skipped)"); return; }
        string Src(string rel) { var p = Path.Combine(root2, rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        var app = Src("Assets/Sigilbound/Client/App.cs"); var shots = Src("Assets/Sigilbound/Client/ShotsMode.cs");
        var view = Src("Assets/Sigilbound/Client/HellsPuzzle.cs"); var bc = Src("Assets/Sigilbound/Client/BattleController.Puzzle.cs");
        var prep = Src("Tools~/models/prepare-models.mjs"); var springs = Src("Assets/Sigilbound/Core/Kit/SpringRigs.cs");
        check(app.Contains("GrantTesterGift") && StoreBuildTests.Visible(app, true).IndexOf("GrantTesterGift", StringComparison.Ordinal) < 0 && app.Contains("Popup.Gift"),
            "puzzle wiring: the app grants it in tester builds only and shows the thank-you through the pop-up queue");
        check(view.Contains("\"hp_glow\"") && view.Contains("_GlowColor") && view.Contains("new Material(") && view.Contains("HellsPuzzle_Unfold") && view.Contains("\"hip_r\""),
            "puzzle wiring: its own renderer and material (L052), emissive from hp_glow every frame, the unfold clip, hung at hip_r");
        // The load must outlive the view that asked for it (run 51233359162): it used to run in the holder's own coroutine behind a
        // static "loading" flag, so a view destroyed mid-load left the flag up and no later view ever got the box.
        var models = Src("Assets/Sigilbound/Client/HeroModels.cs");
        int hangAt = view.IndexOf("IEnumerator Hang(", StringComparison.Ordinal), sharedAt = models.IndexOf("IEnumerator Shared(string key", StringComparison.Ordinal);
        string hang = hangAt < 0 ? "" : view.Substring(hangAt, Math.Min(400, view.Length - hangAt)), shared = sharedAt < 0 ? "" : models.Substring(sharedAt, Math.Min(900, models.Length - sharedAt));
        check(hang.Contains("HeroModels.Shared(\"puzzle\", Load)") && System.Text.RegularExpressions.Regex.Matches(view, @"\bLoad\b(?=\s*\(\s*\)\s*;)").Count == 0
              && !System.Text.RegularExpressions.Regex.IsMatch(view, @"while\s*\(\s*s_"),
            "puzzle load: runs as a shared job, never inside the holder's own coroutine (a view destroyed mid-load left every later one without the box)");
        check(shared.Contains("DontDestroyOnLoad") && shared.Contains("_loader.StartCoroutine(RunJob(key, work()))"),
            "puzzle load: shared jobs run on the loader object that lives for the whole game");
        check(springs.Contains("HellsPuzzle = new SpringRig") && springs.Contains("JointRadius = 0.10f") && Src("Assets/Sigilbound/Core/Rig/RigChains.cs").Contains("PuzzleChain = 66"),
            "puzzle wiring: the hang chain (sb_66, chain kind) has its own wide joint radius so the pendant clears the thigh");
        check(bc.Contains("Access.ReduceMotion") && bc.Contains("Quality.I") && bc.Contains("-30%") && bc.Contains(Relics.PuzzleName.Replace("'", "'")),
            "puzzle wiring: the battle cinematic respects Reduce motion and Low quality and shows the big number and the -30% flinch");
        check(shots.Contains("PuzzleTour") && shots.Contains("SBPUZZLE"), "puzzle wiring: the screenshot tour has the Hell's Puzzle step and its SBPUZZLE log lines");
        check(prep.Contains("SB_Acc_hells_puzzle") && prep.Contains("\"accessories\""), "puzzle wiring: prepare-models ships the pendant (packed) with the hero models");
        // sb_66 is the puzzle's runtime hang chain: no hero GLB may carry a chain with that number (it would share its settings).
        var hdDir = Path.Combine(root2, "Tools~", "models", "heroes_hd");
        var with66 = Directory.Exists(hdDir) ? Directory.GetFiles(hdDir, "*_HD.glb").Where(f =>
        {
            var b = File.ReadAllBytes(f); int len = BitConverter.ToInt32(b, 12);
            return System.Text.Encoding.UTF8.GetString(b, 20, len).Contains("\"sb_66_");
        }).Select(Path.GetFileName).ToList() : new List<string>();
        check(Directory.Exists(hdDir) && with66.Count == 0, "puzzle wiring: no hero GLB uses chain 66 (reserved for the puzzle's hang chain) " + string.Join(", ", with66));
        // Owner decision 2026-11-29: the puzzle's 3 hang joints are exempt from the 48-joint per-hero limit (not from the battle budget).
        check(ChainKinds.PuzzleJoints == 3 && !ChainKinds.CountsTowardHeroLimit(ChainKinds.PuzzleChain)
              && Enumerable.Range(0, 70).Where(k => k != ChainKinds.PuzzleChain).All(ChainKinds.CountsTowardHeroLimit),
            "puzzle joints: only chain 66 (the puzzle's 3 joints) is exempt from the per-hero joint limit");
        {
            // a hero at the limit (12 chains x 4 joints = 48) plus the puzzle's chain: within the hero limit, all 51 in the battle count
            var heroChains = Enumerable.Range(20, 10).Concat(Enumerable.Range(40, 2)).Select(k => (k, n: 4)).Append((k: ChainKinds.PuzzleChain, n: ChainKinds.PuzzleJoints)).ToList();
            int heroLimit = heroChains.Where(c => ChainKinds.CountsTowardHeroLimit(c.k)).Sum(c => c.n), battle = heroChains.Sum(c => c.n);
            check(heroLimit == ChainKinds.MaxJointsPerHero && battle == ChainKinds.MaxJointsPerHero + 3,
                $"puzzle joints: a hero at the limit ({heroLimit}/{ChainKinds.MaxJointsPerHero}) can still hold it; the battle budget counts {battle}");
        }
        var sbSrc = Src("Assets/Sigilbound/Client/SpringBones.cs"); var physT = Src("Tests~/PhysicsTests.cs");
        check(sbSrc.Contains("ChainKinds.CountsTowardHeroLimit(kv.Key)") && sbSrc.Contains("_joints += g.Joints.Length") && view.Contains("i <= ChainKinds.PuzzleJoints")
              && (physT.Length == 0 || physT.Contains("ChainKinds.CountsTowardHeroLimit(g.Key)")),
            "puzzle joints: SpringBones and the GLB budget check skip the puzzle for the hero limit, the battle budget still counts it, the pendant makes PuzzleJoints links");

        // Owner decision 2026-11-29: a tester save moved into the store build keeps the puzzle (load, save, battle rule and
        // relic slot all compile with SB_STORE; only the grant is tester-only).
        {
            var codec = StoreBuildTests.Visible(Src("Assets/Sigilbound/Core/SaveCodec.cs"), true);
            var relics = StoreBuildTests.Visible(Src("Assets/Sigilbound/Core/Relics.cs"), true);
            var battleSrc = StoreBuildTests.Visible(Src("Assets/Sigilbound/Core/Battle.cs"), true);
            var screens = StoreBuildTests.Visible(Src("Assets/Sigilbound/Client/Screens.cs"), true);
            check(codec.Contains("s.puzzleOwned = true") && codec.Contains("if (s.puzzleOwned)") && relics.Contains("PuzzleBonus") && relics.Contains("EquipPuzzle")
                  && !relics.Contains("GrantTesterGift") && battleSrc.Contains("Relics.PuzzleBonus(") && battleSrc.Contains("Relics.PuzzlePrice(") && screens.Contains("DrawRelicSlot(h, ref y, tap)"),
                "puzzle store: a tester save keeps the puzzle in the store build (load, save, battle rule, relic slot); only the grant is tester-only");
        }
        check(Src("Assets/Sigilbound/Client/Sound.cs").Contains("[\"hellsPuzzle\"] = \"sfx_hells_puzzle\"") && File.Exists(Path.Combine(root2, "Assets", "Resources", "Audio", "sfx_hells_puzzle.ogg")),
            "puzzle wiring: its sound cue exists");
    }
}
