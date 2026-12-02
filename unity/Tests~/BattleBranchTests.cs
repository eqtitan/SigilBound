// Battle branches the whole-game review found without a direct check (PLAN step 148, review R43 and the mechanics
// review's "Untested branches" 1-3): the wave change, Retreat per mode, and the Titan's Break immunity and turn
// limit. Each check drives Core/Battle.cs the way BattleController does (Act, then EndTurn).
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class BattleBranchTests
{
    sealed class Fixed : Random { protected override double Sample() => 0.5; public override double NextDouble() => 0.5; }

    static Unit U(bool ally, int hp = 10000) =>
        Battle.MakeUnit(ally, Heroes[0], new Stats { El = Element.Flame, Hp = hp, Atk = 1000, Def = 100, Spd = 100, Crit = 15, Cdmg = 50 });
    static void Kill(Unit u) { u.Hp = 0; u.Alive = false; }

    public static void Run(Action<bool, string> check)
    {
        // ---- wave change (Battle.cs EndTurn -> CheckEnd) ----
        {
            var a = U(true); var b = U(true); var w1 = U(false); var w2a = U(false); var w2b = U(false);
            var bt = new Battle(new List<Unit> { a, b }, new List<List<Unit>> { new List<Unit> { w1 }, new List<Unit> { w2a, w2b } }, new Fixed());
            bt.SkipToRound(Battle.EnrageFrom + 2);
            bool enragedBefore = bt.EnrageStacks == 3;
            a.Tm = Battle.TmFull * 0.95; b.Tm = Battle.TmFull * 0.3;
            a.Effects.Add(new Effect { Type = FxType.AtkUp, Turns = 3, Val = 20 });
            w1.Break = 40; a.Break = 55; a.BreakGuard = 2;
            Kill(w1);
            var r = bt.EndTurn(b, out bool newWave);
            check(r == BattleResult.None && newWave && bt.Wave == 1 && bt.Enemies.Count == 2 && !bt.Over,
                  $"wave change: the last foe of wave 1 down moves to wave 2, the battle goes on (wave {bt.Wave}, over {bt.Over})");
            check(Math.Abs(a.Tm - Battle.TmFull * 0.6) < 1e-6 && Math.Abs(b.Tm - Battle.TmFull * 0.3) < 1e-6,
                  $"wave change: allies' turn meter is capped at 60% and a lower meter is kept (a {a.Tm}, b {b.Tm})");
            check(enragedBefore && bt.EnrageStacks == 0 && bt.Round == 1, $"wave change: the enrage clock restarts (stacks {bt.EnrageStacks}, round {bt.Round})");
            check(a.Has(FxType.AtkUp) && a.Effects.First(e => e.Type == FxType.AtkUp).Turns == 3 && a.Break == 55 && a.BreakGuard == 2,
                  "wave change: allies keep their effects, Break meter and Break immunity into the next wave");
            Kill(w2a); Kill(w2b);
            r = bt.EndTurn(a, out newWave);
            check(r == BattleResult.Victory && !newWave && bt.Over && bt.Result == BattleResult.Victory, "wave change: clearing the last wave is a Victory, not another wave");
        }
        {
            // A wave of nothing but empty lists is dropped at the start, so a cleared wave never leads into an empty one.
            var a = U(true); var w1 = U(false);
            var bt = new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { w1 }, new List<Unit>() }, new Fixed());
            Kill(w1);
            var r = bt.EndTurn(a, out bool nw);
            check(bt.Waves.Count == 1 && r == BattleResult.Victory && !nw, "wave change: an empty data wave is dropped, so the fight ends on the real last wave");
        }

        // ---- Retreat (BattleController's Leave) per mode ----
        {
            var g = new Game(seed: 7); g.StartWith(Starters[0]);
            var camp = Battle.ForStage(g, 0); camp.Retreat();
            check(camp.Over && camp.Result == BattleResult.Defeat, "Retreat: a campaign battle ends as a Defeat (no rewards)");
            var titan = Battle.ForTitan(g);
            check(titan.IsTitan && titan.TurnLimit == TitanTurns, $"Retreat: the Titan fight has the {TitanTurns}-turn limit");
            titan.RunAuto(12); // a few turns in, well before the limit
            long dealt = titan.TitanDamage;
            titan.Retreat();
            check(titan.Over && titan.Result == BattleResult.Timeout, "Retreat: leaving the Titan fight is a Timeout, so the damage dealt still pays out");
            var before = g.S.gold; int triesBefore = g.S.daily.titanTries;
            g.StartTitan();
            var reward = g.CompleteTitan(titan.TitanDamage);
            var tier = TitanTiers.Last(t => titan.TitanDamage >= t.Dmg);
            check(dealt > 0 && reward.Gold == tier.Reward.Gold && g.S.gold >= before + tier.Reward.Gold && g.S.daily.titanTries == triesBefore - 1,
                  $"Retreat: the Titan reward after leaving is the tier of the damage dealt ({titan.TitanDamage:N0} -> {tier.Dmg:N0} tier, one try used)");
        }

        // ---- the Titan: Break immunity and the turn limit ----
        {
            var a = U(true, 1_000_000); var titan = Battle.TitanUnit(40000, Element.Gale); // Flame hits Gale at an advantage: Break would build
            var bt = new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { titan } }, new Fixed(), titan: true, turnLimit: 3);
            for (int i = 0; i < 40; i++) { a.Cds = new int[a.Cds.Length]; bt.Act(a, 0, titan); }
            check(titan.Break == 0 && !titan.Has(FxType.Broken) && titan.BreakGuard == 0, $"Titan: never builds Break or is Broken (40 hits; meter {titan.Break})");
            var boss = U(false); boss.Boss = true; boss.El = Element.Gale; // Break builds only on element-advantage hits (Flame > Gale), as on the Titan above
            var bb = new Battle(new List<Unit> { U(true, 1_000_000) }, new List<List<Unit>> { new List<Unit> { boss } }, new Fixed());
            var hitter = bb.Allies[0];
            for (int i = 0; i < 40 && !boss.Has(FxType.Broken) && boss.Alive; i++) { hitter.Cds = new int[hitter.Cds.Length]; boss.Hp = boss.MaxHp; bb.Act(hitter, 0, boss); }
            check(boss.Has(FxType.Broken) || boss.BreakGuard > 0, "Titan: an ordinary boss still breaks under the same hits (the immunity is the Titan's only)");
            BattleResult r = BattleResult.None;
            for (int i = 0; i < 3; i++) r = bt.EndTurn(titan, out _);
            check(r == BattleResult.Timeout && bt.Over && bt.BossTurns == 3, $"Titan: the fight ends as a Timeout after its turn limit ({bt.BossTurns} Titan turns)");
            var bt2 = new Battle(new List<Unit> { U(true) }, new List<List<Unit>> { new List<Unit> { Battle.TitanUnit(40000, Element.Gale) } }, new Fixed(), titan: true, turnLimit: 3);
            check(bt2.EnrageStacks == 0 && Bump(bt2, 40) == 0, "Titan: no enrage in the Titan fight, however long it runs");
        }
    }

    static int Bump(Battle b, int rounds) { b.SkipToRound(rounds); return b.EnrageStacks; }
}
