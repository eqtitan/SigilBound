using System.Collections.Generic;
// FTUE changes A and C (docs/sigilbound/design/FTUE_AND_PACING.md): summons fill an empty team slot (Game.FillTeam), the
// tutorial rings Train on the hero page, and a campaign defeat names the biggest fix (Core/StrengthAdvice) with a button.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class FtueTests
{
    public static void Run(Action<bool, string> check)
    {
        // The tutorial's card (UiLayout.Coach, 2026-12-26: it lay over the buttons it named). At every lane and target size it stays
        // in its lane and off its target, wherever there is room for the card and its arrow on either side.
        {
            var bad = new List<string>(); int n = 0;
            foreach (var (W, H) in new[] { (1066f, 480f), (1040f, 480f), (853f, 480f), (800f, 600f), (480f, 1040f), (480f, 853f) })
                foreach (var next in new[] { false, true })
                    foreach (var words in new[] { 160f, 420f, 900f })
                        foreach (var fx in new[] { 0.06f, 0.5f, 0.94f }) foreach (var fy in new[] { 0.1f, 0.3f, 0.55f, 0.8f, 0.97f })
                        {
                            var lane = new Box(8, 58, W - 16, H - 58 - 70);
                            var t = new Box(fx * W - 60, fy * H - 24, 120, 48);
                            float w = UiLayout.CoachW(lane.W, true, words, next), tw = UiLayout.CoachTextW(w, next);
                            float h = UiLayout.CoachH(w, (float)Math.Ceiling(words / tw) * 19, 48, next);
                            var c = UiLayout.Coach(lane, t, w, h); n++;
                            if (c.X < lane.X - 0.1f || c.XMax > lane.XMax + 0.1f || c.Y < lane.Y - 0.1f || c.YMax > lane.YMax + 0.1f) bad.Add($"{W}x{H} at {fx},{fy}: outside its lane");
                            bool room = t.Y - lane.Y >= h + UiLayout.CoachArrow || lane.YMax - t.YMax >= h + UiLayout.CoachArrow;
                            if (room && c.Overlaps(t)) bad.Add($"{W}x{H} at {fx},{fy}: over its target");
                        }
            check(bad.Count == 0, $"tutorial: the card stays in its lane and off the button it points at ({n} cases){(bad.Count > 0 ? " - " + string.Join("; ", bad.Take(4)) : "")}");
            var strip = UiLayout.Coach(new Box(8, 58, 1050, 340), default, 600, 90);
            check(Math.Abs(strip.YMax - 398) < 0.1f && Math.Abs(strip.CenterX - 533) < 0.1f, "tutorial: with nothing to point at, the card is a strip at the foot of its lane");
            var a = UiLayout.HalfCol(1066, 16, 0); var b = UiLayout.HalfCol(1066, 16, 1);
            check(a.XMax + 20 < b.X && b.XMax <= 1066 - 16 && Math.Abs(a.W - b.W) < 0.1f && UiLayout.GearCols(448) == 1 && UiLayout.GearCols(1034) == 3,
                "wide pages: two equal columns whose backings don't touch; gear rows go three across on a wide phone and stay one in portrait");
        }
        Game New(int seed = 1) { var g = new Game(new SaveData(), seed); g.StartWith(Starters[0]); return g; }

        // ---- A: first team ----
        var g1 = New();
        check(g1.S.team.Count == 3, "ftue A: a new save starts with three heroes in the team");
        var got = g1.Summon(Shard.Common, 1);
        check(g1.S.team.Count == 4 && g1.S.team.Contains(got[0].uid) && g1.LastJoined.Count == 1, "ftue A: a summon fills the empty fourth slot and says who joined");
        var g2 = New(); var five = g2.Summon(Shard.Common, 5);
        var best = five.OrderByDescending(g2.Power).First();
        check(g2.S.team.Count == 4 && g2.S.team.Contains(best.uid) && g2.LastJoined.Count == 1, "ftue A: of several summons the strongest takes the slot, and only one joins");
        var before = g2.S.team.ToList(); g2.S.shardCommon = 3; g2.Summon(Shard.Common, 3);
        check(g2.S.team.SequenceEqual(before) && g2.LastJoined.Count == 0, "ftue A: a full team is never changed by a summon");
        var tour = new Game(new SaveData(), Game.FtueTourSeed); tour.StartWith(Starters[0]); tour.Summon(Shard.Common, 1);
        check(tour.LastJoined.Count == 1, $"ftue A: the screenshot tour's seeded summon joins the team, so every shape shows the joined line (seed {Game.FtueTourSeed})");
        var gd = New(); var dup = gd.AddHero(Starters[0]); gd.FillTeam(new[] { dup });
        check(gd.S.team.Count == 3 && !gd.S.team.Contains(dup.uid), "ftue A: a second copy of a hero already in the team never joins by itself");
        var g3 = New(); g3.S.team.Clear(); g3.FillTeam(g3.S.heroes);
        check(g3.S.team.Count == 3, "ftue A: FillTeam never adds more heroes than you own");

        // ---- C: get stronger ----
        var c1 = New(); c1.AddHero("pell");
        check(StrengthAdvice.For(c1, 5).Kind == AdviceKind.EmptySlot, "ftue C: an empty slot with a spare hero comes first");
        var c2 = New(); var odo = c2.Team.First(h => h.id == "odo"); var epic = c2.AddHero("kaito"); c2.S.team.Add(c2.AddHero("pell").uid);
        var a2 = StrengthAdvice.For(c2, 5);
        check(a2.Kind == AdviceKind.Swap && a2.HeroUid == epic.uid, $"ftue C: a much stronger bench hero is named ({a2.Text})");
        var c3 = New(); c3.S.team.Add(c3.AddHero("pell").uid); var spare = c3.MakeGear(1, Slot.Helm);
        check(StrengthAdvice.For(c3, 5).Kind == AdviceKind.Gear, "ftue C: spare gear that fits an empty slot is next (it is free)");
        var c4 = New(); c4.S.team.Add(c4.AddHero("pell").uid); c4.S.gold = 50000;
        var a4 = StrengthAdvice.For(c4, 5);
        check(a4.Kind == AdviceKind.Train && c4.HeroByUid(a4.HeroUid).level < Game.StageLevel(5), $"ftue C: a hero under the stage level with gold to train ({a4.Text})");
        var c5 = New(); c5.S.team.Add(c5.AddHero("pell").uid); c5.S.gold = 50000;
        foreach (var h in c5.Team) h.level = MaxLevelFor(h.stars);
        var pell = c5.Team.First(h => h.id == "pell"); c5.AddHero("pell"); c5.AddHero("pell");   // spare copies: safe fodder
        var a5 = StrengthAdvice.For(c5, 11);
        check(a5.Kind == AdviceKind.RankUp && c5.CanRankUp(c5.HeroByUid(a5.HeroUid)), $"ftue C: a capped hero who can rank up ({a5.Text})");
        var c6 = New(); c6.S.team.Add(c6.AddHero("pell").uid); c6.S.gold = 0;
        foreach (var h in c6.Team) h.level = MaxLevelFor(h.stars);
        var a6 = StrengthAdvice.For(c6, 11);
        check(a6.Kind == AdviceKind.Fodder && a6.Text.Contains("other") && !a6.Text.Contains("★"), $"ftue C: capped without fodder says what the rank-up needs ({a6.Text})");
        var c7 = New(); c7.S.team.Add(c7.AddHero("pell").uid); c7.S.gold = 0;
        foreach (var h in c7.Team) h.level = 9;
        check(StrengthAdvice.For(c7, 2).Kind == AdviceKind.Replay, "ftue C: nothing else to fix: replay for XP and gold");
        foreach (var a in new[] { a2, a4, a5, a6 })
            check(a.Text.Length <= 140 && !string.IsNullOrEmpty(a.Button) && a.Button.Length <= 12 && a.Button == Words.AdviceButton(a.Kind), $"ftue C: advice fits the results strip and its button ({a.Text.Length} chars, '{a.Button}')");

        // ---- F: what's next on Home ----
        {
            var f1 = New();
            var q1 = HomeNext.Goal(f1);
            check(q1.kind == GoalKind.Unlock && q1.text == "Next: Dungeons and Hard open at 1-6 (6 to go)", $"ftue F: a new save's next goal is the next mode to open ({q1.text})");
            f1.AddHero("pell");
            check(HomeNext.Goal(f1).kind == GoalKind.FillTeam, "ftue F: an empty team slot with a spare hero comes first");
            var f2 = New(); f2.S.team.Add(f2.AddHero("pell").uid); f2.S.cleared = Trials.DungeonUnlock;
            var q2 = HomeNext.Goal(f2);
            check(q2.kind == GoalKind.Unlock && q2.text.Contains("The Arena opens") && q2.text.Contains("2-6") && q2.text.Contains("6 to go"), $"ftue F: then the Arena ({q2.text})");
            f2.S.cleared = Trials.ArenaUnlock; foreach (var h in f2.Team) h.level = MaxLevelFor(h.stars);
            var q3 = HomeNext.Goal(f2);
            check(q3.kind == GoalKind.RankUp && q3.heroUid != 0 && q3.text.Contains("fodder ready") && !q3.text.Contains("★"), $"ftue F: a capped team hero's next star and its safe fodder ({q3.text})");
            foreach (var h in f2.Team) h.level = 1; f2.S.essence = 300;
            var q4 = HomeNext.Goal(f2);
            check(q4.kind == GoalKind.Essence && q4.text.Contains("2 Mystic Shards"), $"ftue F: idle essence is pointed at the Exchange ({q4.text})");
            f2.S.essence = 0;
            check(HomeNext.Goal(f2).kind == GoalKind.None, "ftue F: nothing to point at: the stats line stays");
            check(new[] { q1, q2, q3, q4 }.All(x => x.text.Length <= 46), "ftue F: every goal fits Home's middle column on landscape (46 characters at most; the line also shrinks)");
        }

        // ---- F: Hard mode opens with chapter 1 ----
        {
            var h1 = New(); h1.S.cleared = 3;
            check(!h1.HardUnlocked && !h1.HardOpen(0), "ftue F: Hard mode stays shut until chapter 1 is cleared (it opened after 1-1)");
            h1.S.cleared = Game.HardUnlock;
            check(h1.HardUnlocked && h1.HardOpen(0) && !h1.HardOpen(1), "ftue F: with 1-6 won, Hard 1-1 opens (and only in order)");
        }

        // ---- D: prepare fodder ----
        {
            var d = new Game(new SaveData(), 5); d.StartWith(Starters[0]);
            var target = d.AddHero("kaito"); target.level = MaxLevelFor(target.stars); d.S.team[1] = target.uid;   // a 3-star Epic at its cap, in the team
            foreach (var id in new[] { "pell", "odo" }) for (int i = 0; i < 9; i++) d.AddHero(id);                 // spare 1-star duplicates
            foreach (var r in Game.SummonPool(Rarity.Rare).Where(x => !Starters.Contains(x.Id)).Take(6)) d.AddHero(r.Id);                                 // single Rares: last copies, protected
            d.S.gold = 400000;
            int ready0 = d.FodderReady(target);
            var plan = d.PlanFodder(target);
            check(ready0 == 0 && plan.Short == 0 && plan.Steps.Count > 0, $"ftue D: with 1-star duplicates and gold, Prepare plans all {target.stars} fodder ({plan.Steps.Count} steps, {plan.Gold:N0} gold, short {plan.Short})");
            check(plan.Steps.All(st => Hero(st.Hero.id).Rarity < Rarity.Epic && !d.S.team.Contains(st.Hero.uid)) && plan.Steps.SelectMany(st => st.Fodder).All(f => Hero(f.id).Rarity < Rarity.Epic && !d.S.team.Contains(f.uid)),
                "ftue D: never an Epic+, never a team hero, as maker or as fodder");
            check(plan.Steps.Select(st => st.Hero.id).Concat(plan.Steps.SelectMany(st => st.Fodder).Select(f => f.id)).All(id => Game.SummonPool(Rarity.Common).Any(c => c.Id == id)),
                "ftue D: single Rares (last copies) are left alone; the fodder is built from duplicate Commons");
            int done = d.ApplyRankAll(plan);
            check(done == plan.Steps.Count && d.FodderReady(target) >= target.stars && d.CanRankUp(target), $"ftue D: carrying out the plan ({done}/{plan.Steps.Count} steps) leaves the target ready to rank up");
            check(d.S.heroes.Count(h => h.id == "pell") >= 1 && d.S.heroes.Count(h => h.id == "odo") >= 1, "ftue D: a copy of every hero used is kept");
            var poor = new Game(new SaveData(), 5); poor.StartWith(Starters[0]);
            var t2 = poor.AddHero("kaito"); t2.level = MaxLevelFor(t2.stars); poor.S.team[1] = t2.uid;
            foreach (var id in new[] { "pell", "odo" }) for (int i = 0; i < 9; i++) poor.AddHero(id);
            poor.S.gold = 7000;
            var pp = poor.PlanFodder(t2);
            check(pp.Short > 0 && pp.GoldShort && pp.Gold <= 7000 - RankUpGold(t2.stars), $"ftue D: short of gold the plan stops in budget and says so (short {pp.Short})");
            var rg = new Game(new SaveData(), 6); rg.StartWith(Starters[0]);
            var bench = rg.AddHero("kaito"); bench.level = 30; var teamHero = rg.Team.First(h => h.id == Starters[0]); teamHero.level = MaxLevelFor(teamHero.stars);
            foreach (var id in new[] { "pell", "odo" }) for (int i = 0; i < 4; i++) rg.AddHero(id);
            rg.S.gold = 3000;
            var all = rg.PlanRankAll(0, false, true);
            check(all.Steps.Count == 0 || rg.S.team.Contains(all.Steps[0].Hero.uid), "ftue D: Rank up all spends on the team first, not the strongest bench hero");
        }

        // ---- E (display): dungeon floors show the real level and the stars they need ----
        check(Enumerable.Range(0, Trials.DungeonFloors).All(f => Trials.FloorLevel(f) <= 50 && Trials.FloorLevel(f) == Game.Grade(Trials.DungeonIdx(f)).Level), "ftue E: a floor's level is its enemies' real level (never above 50)");
        check(Trials.FloorLevel(9) == 50 && Trials.FloorStars(9) == 5 && Trials.FloorStars(0) == 1 && Trials.FloorLabel(9) == "Lv 50 · 5-star suggested", $"ftue E: floor 10 reads {Trials.FloorLabel(9)} (was Lv 56, boss 58)");
        check(Enumerable.Range(0, Trials.DungeonFloors).All(f => Trials.DungeonWaves(DungeonKey.Trial, f, Element.Flame).SelectMany(w => w).All(e => e.ShownLevel == Trials.FloorLevel(f) && e.Level == Trials.FloorLevel(f))), "ftue E: the enemies' level plates match the floor list and their real level");

        // The client wires it: the campaign defeat uses StrengthAdvice, the hero page reports Train to the tutorial, and the
        // summon card names who joined (source checks; the screens are IMGUI).
        string root = FindUp("unity/Assets/Sigilbound/Client");
        if (root != null)
        {
            string bc = File.ReadAllText(Path.Combine(root, "BattleController.cs")), sc = File.ReadAllText(Path.Combine(root, "Screens.cs")), tu = File.ReadAllText(Path.Combine(root, "Tutorial.cs"));
            check(bc.Contains("StrengthAdvice.For(G, stage)") && bc.Contains("LoseText = adv.Text"), "ftue C: the campaign defeat card shows the advice and its button");
            check(sc.Contains("Tutorial.NoteTrain(") && tu.Contains("\"Level up\""), "ftue A: the tutorial rings Train on the hero page");
            check(sc.Contains("joined your team"), "ftue A: the summon card says who joined the team");
            check(sc.Contains("HomeNext.Goal(G)") && sc.Contains("HomeSubtitleLine(new Rect(0, title.y + 34") && sc.Contains("HomeSubtitleLine(new Rect(mid.x, mid.yMax"), "ftue F: Home shows the next goal in both orientations");
            string rp = File.ReadAllText(Path.Combine(root, "RankUpPanel.cs"));
            check(rp.Contains("G.PlanFodder(h)") && rp.Contains("\"Prepare fodder\"") && rp.Contains("G.ApplyRankAll(plan)") && sc.Contains("G.FodderReady(h)"), "ftue D: the Rank Up panel offers Prepare fodder and the hero page counts safe fodder");
            string ts = File.ReadAllText(Path.Combine(root, "TrialsScreens.cs"));
            check(ts.Contains("Trials.FloorLabel(f)") && !ts.Contains("Game.StageLevel(Trials.DungeonIdx(f))"), "ftue E: the floor list uses the real level and the recommended stars");
        }
    }

    static string FindUp(string rel)
    {
        var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (; d != null; d = d.Parent) { var p = Path.Combine(d.FullName, rel); if (Directory.Exists(p)) return p; }
        return null;
    }
}
