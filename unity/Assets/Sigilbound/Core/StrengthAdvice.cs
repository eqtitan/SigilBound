// "Get stronger" (FTUE_AND_PACING.md change C): after a campaign defeat the results card names the single biggest thing
// the player can do, in a fixed order, with one button that opens the right screen. Before this a campaign loss showed the
// same generic line every time. Plain logic, tested in Tests~/FtueTests.
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public enum AdviceKind { None, EmptySlot, Swap, Gear, Train, RankUp, Fodder, Replay }

    public readonly struct Advice
    {
        public readonly AdviceKind Kind; public readonly string Text, Button; public readonly int HeroUid;
        public Advice(AdviceKind kind, string text, string button, int heroUid = 0) { Kind = kind; Text = text; Button = button; HeroUid = heroUid; }
    }

    public static class StrengthAdvice
    {
        static readonly Slot[] Slots = { Slot.Weapon, Slot.Helm, Slot.Chest, Slot.Boots };

        // The first rule that holds, cheapest fix first:
        //   1. an empty team slot (and a spare hero to fill it);
        //   2. a bench hero clearly stronger than the weakest in the team (summons only fill empty slots, so a first Epic
        //      can sit on the bench behind a Common);
        //   3. spare gear that fits an empty slot on the team (free);
        //   4. a hero below the stage's level who can still level, with gold for at least one level;
        //   5. a hero at the cap who can rank up now;
        //   6. a hero at the cap without fodder (what the rank-up needs);
        //   7. otherwise: replay cleared stages for XP and gold.
        public static Advice For(Game g, int stage)
        {
            var team = g.Team;
            int lv = Game.StageLevel(stage);
            var benchHeroes = g.S.heroes.Where(h => !g.S.team.Contains(h.uid)).ToList();
            if (team.Count < Game.TeamSlots && benchHeroes.Count > 0)
                return new Advice(AdviceKind.EmptySlot, $"Your team has {team.Count} of {Game.TeamSlots} heroes. Add a hero to fill the empty slot.", Words.AddHero);

            var weakest = team.OrderBy(g.Power).FirstOrDefault();
            var bench = benchHeroes.OrderByDescending(g.Power).FirstOrDefault();
            if (weakest != null && bench != null && g.Power(bench) > g.Power(weakest) * 1.15)
                return new Advice(AdviceKind.Swap, $"{Hero(bench.id).ShortName} is stronger than {Hero(weakest.id).ShortName}. Swap {Hero(bench.id).ShortName} into your team.", Words.EditTeam, bench.uid);

            var bag = g.S.gear.Where(x => g.GearOwner(x) == null).Select(x => x.Slot).ToList();
            int fits = 0;
            foreach (var h in team) foreach (var s in Slots) if (h.GetGear(s) == 0 && bag.Remove(s)) fits++;
            if (fits > 0)
                return new Advice(AdviceKind.Gear, $"You have gear for {fits} empty {(fits == 1 ? "slot" : "slots")} on your team. Equip it.", Words.AutoEquip);

            var low = team.Where(h => h.level < lv && h.level < MaxLevelFor(h.stars)).OrderBy(h => h.level).FirstOrDefault();
            if (low != null && g.S.gold >= TrainCostOne(low))
                return new Advice(AdviceKind.Train, $"{Hero(low.id).ShortName} is level {low.level}; this stage is level {lv}. Gold buys levels: train your team.", Words.Train, low.uid);

            var capped = team.Where(h => h.stars < MaxStars && h.level >= MaxLevelFor(h.stars)).ToList();
            var ready = capped.FirstOrDefault(g.CanRankUp);
            if (ready != null)
                return new Advice(AdviceKind.RankUp, $"{Hero(ready.id).ShortName} is at max level ({ready.level}). Rank up for 10 more levels.", Words.RankUp, ready.uid);

            var stuck = capped.FirstOrDefault(h => h.level < lv + 3);
            if (stuck != null)
                return new Advice(AdviceKind.Fodder, $"{Hero(stuck.id).ShortName} is at max level. A rank-up needs {stuck.stars} other {stuck.stars}-star heroes: rank up spare heroes to {stuck.stars} stars first.", Words.OpenHero, stuck.uid);

            if (low != null)
                return new Advice(AdviceKind.Train, $"{Hero(low.id).ShortName} is level {low.level}; this stage is level {lv}. Replay cleared stages for XP and gold.", Words.OpenHero, low.uid);
            return new Advice(AdviceKind.Replay, "Replay cleared stages for XP and gold, upgrade gear, and try heroes whose element beats the enemy's.", Words.EditTeam);
        }

        static int TrainCostOne(HeroSave h) => (int)System.Math.Ceiling((XpToNext(h.level) - h.xp) / (double)TrainXpPerGold);
    }
}
