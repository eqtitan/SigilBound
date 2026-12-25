// Ashmira Emberseed's systems (owner decisions 2026-12-02: docs/sigilbound/design/MYTHICAL.md, ASHMIRA_FORMS.md): the Mythical
// rarity (order, 1.7 multiplier, labels, never summoned, never released or fed), her two forms (Ripen switches her for 3 of
// her own turns; skills, cooldowns, ATK/DEF and turn meter; the revive and the switch in one action; Cleanse, Strip, death,
// the intent preview and the Titan fight) and the Ember Orchard (opens after 14-6, 100 stages in order, a Mythical Seed per
// first clear, 100 Seeds build her once, saved under "orchard").
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class AshmiraTests
{
    static Unit U(bool ally, HeroDef d, int hp = 10000, int atk = 1000, int def = 100, int spd = 100) =>
        Battle.MakeUnit(ally, d, new Stats { El = Element.Light, Hp = hp, Atk = atk, Def = def, Spd = spd, Crit = 0, Cdmg = 50 });
    static readonly HeroDef Dummy = new HeroDef { Id = "dummy", Name = "Dummy", Rarity = Rarity.Rare, Element = Element.Light, Role = Role.Attack, Skills = new[] { new SkillDef { Name = "Poke", Target = Target.Enemy, Mult = 0.01 } } };
    static Battle Fight(List<Unit> allies, List<Unit> foes, bool titan = false) => new Battle(allies, new List<List<Unit>> { foes }, new Random(5), titan, titan ? 20 : 0);
    static int Dmg(List<BattleEvent> ev, Unit t) => ev.Where(e => e.Type == EvType.Damage && e.Unit == t && !e.Dot).Sum(e => e.Amount);

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nAshmira (Mythical, two forms, Ember Orchard):");
        var ash = Hero(Game.MythicalId);

        // ---------- the Mythical rarity ----------
        check(ash != null && ash.Rarity == Rarity.Mythical && ash.Element == Element.Flame && ash.Role == Role.Support && ash.HasForms && ash.FormSkills.Length == 3,
            "ashmira: Mythical, Flame, Support, with a second skill set");
        check(Rarity.Mythical > Rarity.Legendary && (int)Rarity.Mythical == 4 && Rarities.Length == 5 && Rarities.Last() == Rarity.Mythical,
            "mythical: sorts after Legendary, so every >= Legendary and >= Epic check includes it");
        check(RarityMult(Rarity.Mythical) == 1.7 && RarityMult(Rarity.Legendary) == 1.5 && NaturalStars(Rarity.Mythical) == 5,
            "mythical: stat multiplier 1.7 (Legendary 1.5) and she starts at 5 stars");
        check(RarityLetter(Rarity.Mythical) == "M" && RarityShort(Rarity.Mythical) == "Myth." && RarityLetter(Rarity.Legendary) == "L",
            "mythical: labels M / Myth.");
        check(Accessibility.RarityHex.All(m => m.Length == Rarities.Length) && Accessibility.RarityHex[0][(int)Rarity.Mythical] == "#ff3b5c"
              && Accessibility.RarityHex.All(m => m.Distinct().Count() == m.Length),
            "mythical: a colour in every colour mode, ember crimson #ff3b5c by default, distinct from the other tiers");
        {
            var g = new Game(null, 11);
            g.S.shardCommon = 3000; g.S.shardMystic = 3000; g.S.shardRadiant = 3000;
            var got = g.Summon(Shard.Common, 1000).Concat(g.Summon(Shard.Mystic, 1000)).Concat(g.Summon(Shard.Radiant, 1000)).ToList();
            bool none = got.Count == 3000 && got.All(h => Hero(h.id).Rarity != Rarity.Mythical);
            bool pools = Rarities.All(r => Game.SummonPool(r).All(h => Summonable(h.Rarity))) && Game.SummonPool(Rarity.Mythical).Count == 0;
            check(none && pools && !Summonable(Rarity.Mythical), "mythical: never summoned (3,000 summons across the three shards; the summon pools leave her out)");
        }
        {
            var g = new Game(null, 3);
            g.StartWith("ysolde");
            var me = g.AddHero(Game.MythicalId);
            int ess = g.Release(me);
            bool kept = g.S.heroes.Contains(me) && ess == 0;
            var all = (Protect)(-1);
            bool prot = g.IsProtected(me, Protect.Always, out var why) && why == "Mythical" && g.IsProtected(me, all & ~Protect.HighRarity & ~Protect.LastCopy);
            var target = g.AddHero("ysolde"); target.stars = 5; target.level = 50;
            bool notFodder = !g.RankUpFodder(target).Contains(me) && !g.RankUpFodder(target, Protect.Always).Contains(me);
            var plan = g.PlanRelease(new ReleaseFilter { rarityMask = -1, starMask = -1, keepBest = 0, protect = (int)Protect.Always });
            check(kept && prot && notFodder && !plan.Release.Contains(me) && me.stars == 5,
                "mythical: never released or used as rank-up fodder, whatever the danger toggles say");
            // QA B1 (build 628): the hero page asks ReleaseBlock and shows its reason instead of a Release that does nothing.
            var spare = g.AddHero("pell"); var teamHero = g.HeroByUid(g.S.team[0]);
            bool reasons = g.ReleaseBlock(me) == "Mythical" && g.ReleaseBlock(teamHero) == "In your team" && g.ReleaseBlock(spare) == null;
            spare.locked = true; bool lockedWhy = g.ReleaseBlock(spare) == "Locked"; spare.locked = false;
            string screens = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "Assets", "Sigilbound", "Client", "Screens.cs"));
            bool ui = screens.Contains("string keep = G.ReleaseBlock(h);") && screens.Contains("keep == null ? \"Release\" : $\"Kept: {keep}\"")
                      && screens.Contains("if (u == null) { CloseModal();");
            check(reasons && lockedWhy && ui, "release: the hero page names why a hero is kept (Mythical, In your team, Locked) and never toasts a release that didn't happen (QA B1)");
        }

        // ---------- the finishing move ----------
        {
            double was = ash.Finisher;
            List<BattleEvent> Strike(Action<Unit> prep, out Unit t, bool titan = false, double chance = 1)
            {
                ash.Finisher = chance; var a = U(true, ash); var foe = U(false, Dummy, 900000); foe.Titan = titan; prep(foe); t = foe;
                var b = Fight(new List<Unit> { a }, new List<Unit> { foe, U(false, Dummy, 900000) }, titan); b.BeginTurn(a); return b.Act(a, 0, foe);
            }
            var ev = Strike(f => { f.Effects.Add(new Effect { Type = FxType.Revive, Turns = 9, Val = 50 }); f.Effects.Add(new Effect { Type = FxType.Shield, Turns = 9, Val = 500000 }); }, out var fell);
            check(!fell.Alive && fell.Hp == 0 && ev.Any(e => e.Finisher && e.Unit == fell) && !ev.Any(e => e.Text == "Revived!"), "finishing move: kills through a shield and a Revive, and nobody comes back");
            var evB = Strike(f => f.Boss = true, out var boss); var evT = Strike(f => { }, out var tit, true);
            check(boss.Alive && tit.Alive && !evB.Any(e => e.Finisher) && !evT.Any(e => e.Finisher) && Dmg(evB, boss) > 0, "finishing move: bosses and the Titan are immune and take the normal hit");
            ash.Finisher = was; int n = 0; ash.Finisher = 0.1;
            for (int i = 0; i < 4000; i++) { var a = U(true, ash); var f = U(false, Dummy, 900000); var b = new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { f } }, new Random(i * 7919 + 3), false, 0); b.BeginTurn(a); if (b.Act(a, 0, f).Any(e => e.Finisher)) n++; }
            ash.Finisher = was; check(was == 0.1 && n > 320 && n < 480 && Heroes.Count(h => h.Finisher > 0) == 1, $"finishing move: 1 attack in 10, hers alone ({n} of 4000)");
        }
        // ---------- two forms ----------
        {
            var a = U(true, ash); var friend = U(true, Dummy); var foe = U(false, Dummy);
            friend.Hp = friend.MaxHp / 2;
            var b = Fight(new List<Unit> { a, friend }, new List<Unit> { foe });
            b.BeginTurn(a); double tm0 = a.Tm;
            var ev = b.Act(a, 2, a);
            var hold = a.Effects.FirstOrDefault(e => e.Type == FxType.Form);
            bool switched = a.Form == 2 && a.Template.Skills == ash.FormSkills && a.Hero == ash && a.Template.Id == ash.Id && hold != null && hold.Turns == 3 && hold.Fresh;
            bool revive = friend.Has(FxType.Revive) && a.Has(FxType.Revive);
            bool healed = ev.Any(e => e.Type == EvType.Heal && e.Unit == friend);
            bool told = ev.Any(e => e.Type == EvType.Text && e.Text == "Ember Queen!") && ev.Any(e => e.Type == EvType.Status && e.Fx == FxType.Form && e.Unit == a);
            bool tm = Math.Abs(a.Tm - tm0 - Battle.TmFull * 0.1) < 1e-6;
            bool cds = a.AwayCds != null && a.AwayCds[2] == ash.Skills[2].Cooldown && a.Cds.All(c => c == 0);
            check(switched && revive && healed && told && tm && cds,
                "forms: Ripen heals, lays Revive and makes her the Ember Queen in one action (form 2 skills, held 3 turns, +10% turn meter, form 1's cooldowns kept, form 2's ready)");
            b.EndTurn(a, out _);
            // The timer counts her own turns only: other units ending their turns don't move it.
            for (int i = 0; i < 5; i++) { b.BeginTurn(foe); b.EndTurn(foe, out _); b.BeginTurn(friend); b.EndTurn(friend, out _); }
            bool ownOnly = a.Form == 2 && a.Effects.First(e => e.Type == FxType.Form).Turns == 3;
            var endEv = new List<BattleEvent>(); int stillQueen = 0;
            for (int t = 0; t < 3; t++)
            {
                b.BeginTurn(a); if (a.Form == 2) stillQueen++;
                endEv.Clear(); b.EndTurn(a, out _, endEv);
            }
            bool back = a.Form == 1 && a.Template == ash && !a.Has(FxType.Form) && endEv.Any(e => e.Text == "Back to Orchard Warden");
            // Back in form 1 the Ripen cooldown went on counting through her three Ember Queen turns.
            bool ripenCd = a.Cds[2] == ash.Skills[2].Cooldown - 3;
            check(ownOnly && stillQueen == 3 && back && ripenCd,
                $"forms: she stays the Ember Queen for exactly 3 of her own turns (others' turns don't count), then is back with the end-of-turn event (Ripen cooldown {a.Cds[2]})");
        }
        {
            // ATK +30% and DEF -15% in form 2: the same hit on the same target, before and after.
            var a = U(true, ash); var foe = U(false, Dummy, 10000000, 1000, 100);
            var b = new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { foe } }, new NoSpread());
            int before = Dmg(b.Act(a, 0, foe), foe);
            b.Act(a, 2, a); // Ripen -> Ember Queen
            var seed = ash.Skills[0]; var blade = ash.FormSkills[0];
            int after = Dmg(b.Act(a, 0, foe), foe);
            double ratio = after / (double)before, want = blade.Mult / seed.Mult * ash.FormAtk;
            // DEF: a foe's hit on her before and after the switch.
            var a2 = U(true, ash); var hitter = U(false, Dummy, 100000, 100000, 100);
            var b2 = new Battle(new List<Unit> { a2 }, new List<List<Unit>> { new List<Unit> { hitter } }, new NoSpread());
            a2.Hp = a2.MaxHp = 100000000; int took1 = Dmg(b2.Act(hitter, 0, a2), a2);
            b2.Act(a2, 2, a2); int took2 = Dmg(b2.Act(hitter, 0, a2), a2);
            double def1 = a2.Def, def2 = a2.Def * ash.FormDef, wantTook = (650 + def1) / (650 + def2);
            check(Math.Abs(ratio - want) < 0.01 && Math.Abs(took2 / (double)took1 - wantTook) < 0.01 && ash.FormAtk == 1.3 && ash.FormDef == 0.85,
                $"forms: Ember Queen hits with ATK +30% (x{ratio:0.000}, want x{want:0.000}) and takes hits with DEF -15% (x{took2 / (double)took1:0.000}, want x{wantTook:0.000})");
        }
        {
            // Cleanse and Strip leave the form alone; a turn lost to Stun is one of her turns; falling ends the form.
            var a = U(true, ash); var foe = U(false, Dummy);
            var b = Fight(new List<Unit> { a }, new List<Unit> { foe });
            b.Act(a, 2, a);
            var cleanser = new HeroDef { Id = "c", Name = "C", Rarity = Rarity.Rare, Role = Role.Support, Skills = new[] { new SkillDef { Name = "Wash", Target = Target.AllAllies, Fx = new[] { new FxDef { Type = FxType.Cleanse } } } } };
            var stripper = new HeroDef { Id = "s", Name = "S", Rarity = Rarity.Rare, Role = Role.Support, Skills = new[] { new SkillDef { Name = "Strip", Target = Target.Enemy, Fx = new[] { new FxDef { Type = FxType.Strip } } } } };
            var cu = U(true, cleanser); var su = U(false, stripper);
            var bc = Fight(new List<Unit> { a, cu }, new List<Unit> { su });
            bc.Act(cu, 0, cu); bc.Act(su, 0, a);
            bool kept = a.Form == 2 && a.Has(FxType.Form);
            int turns0 = a.Effects.First(e => e.Type == FxType.Form).Turns;
            a.Effects.Add(new Effect { Type = FxType.Stun, Turns = 1 });
            var (_, skip) = bc.BeginTurn(a); bc.EndTurn(a, out _);
            bool stunCounts = skip && a.Effects.First(e => e.Type == FxType.Form).Turns == turns0 - 1;
            var killer = U(false, new HeroDef { Id = "k", Name = "K", Rarity = Rarity.Rare, Role = Role.Attack, Skills = new[] { new SkillDef { Name = "Kill", Target = Target.Enemy, Mult = 1000 } } }, 10000, 1000000);
            a.Effects.RemoveAll(e => e.Type == FxType.Revive);
            var bk = Fight(new List<Unit> { a }, new List<Unit> { killer });
            bk.Act(killer, 0, a);
            check(kept && stunCounts && !a.Alive && a.Form == 1 && a.Template == ash,
                "forms: Cleanse and Strip leave the form alone, a turn lost to Stun counts, and a fallen Ember Queen is back in form 1");
        }
        {
            // The intent preview rolls a Poison tick that fells her back (form, skills and cooldowns), and the AI waits to cast
            // Ripen until someone is hurt.
            var a = U(true, ash, 100); var foe = U(false, Dummy);
            var b = Fight(new List<Unit> { a }, new List<Unit> { foe });
            b.Act(a, 2, a);
            a.Effects.RemoveAll(e => e.Type == FxType.Revive);
            a.Hp = 1; a.Effects.Add(new Effect { Type = FxType.Poison, Turns = 2 });
            var cdsRef = a.Cds; var away = a.AwayCds;
            b.PreviewAction(a);
            bool rolled = a.Alive && a.Form == 2 && a.Template == ash.Form2 && ReferenceEquals(a.Cds, cdsRef) && ReferenceEquals(a.AwayCds, away);
            var fresh = U(true, ash); var mate = U(true, Dummy);
            var bf = Fight(new List<Unit> { fresh, mate }, new List<Unit> { U(false, Dummy) });
            int full = bf.AiChoose(fresh).skill;
            mate.Hp = mate.MaxHp / 3; int hurt = bf.AiChoose(fresh).skill;
            check(rolled && full != 2 && hurt == 2, $"forms: the intent preview leaves her form as it was, and the AI keeps Ripen for when someone is hurt (full HP picks A{full + 1}, hurt picks A{hurt + 1})");
        }
        {
            // Heart of the Pyre: +25% damage per Burn stack on the target.
            var a = U(true, ash); var foe = U(false, Dummy, 100000000);
            var b = new Battle(new List<Unit> { a }, new List<List<Unit>> { new List<Unit> { foe } }, new NoSpread());
            b.Act(a, 2, a);
            int plain = Dmg(b.Act(a, 2, foe), foe);
            foe.Effects.Add(new Effect { Type = FxType.Burn, Turns = 2, Stacks = 2 });
            a.Cds[2] = 0; int burnt = Dmg(b.Act(a, 2, foe), foe);
            check(Math.Abs(burnt / (double)plain - 1.5) < 0.01 && Battle.BurnStacks(foe) == 2, $"forms: Heart of the Pyre deals +25% per Burn stack (2 stacks: x{burnt / (double)plain:0.000})");
        }
        {
            // The Titan fight: the switch works there too (no pace on the turn meter), and full auto battles finish.
            var g = new Game(null, 21); g.Now = () => new DateTime(2026, 12, 2, 12, 0, 0);
            var me = g.AddHero(Game.MythicalId); me.level = 50;
            var b2 = g.AddHero("seraphine"); var b3 = g.AddHero("vaelith"); var b4 = g.AddHero("ulfgar");
            g.S.team = new List<int> { me.uid, b2.uid, b3.uid, b4.uid };
            var tb = Battle.ForTitan(g);
            var au = tb.Allies[0]; au.Hp = au.MaxHp / 2;
            tb.Act(au, 2, au);
            bool titanSwitch = au.Form == 2 && au.Has(FxType.Form);
            int switches = 0, fights = 0;
            for (int s = 0; s < 20; s++)
            {
                var gb = new Game(null, 100 + s); gb.Now = g.Now;
                var h = gb.AddHero(Game.MythicalId); h.level = 50; var x = gb.AddHero("vaelith"); var y = gb.AddHero("ulfgar"); var z = gb.AddHero("oriel");
                gb.S.team = new List<int> { h.uid, x.uid, y.uid, z.uid };
                var bt = s % 2 == 0 ? Battle.ForTitan(gb) : Battle.ForStage(gb, 70);
                var r = bt.RunAuto(); fights += r != BattleResult.None ? 1 : 0;
                if (bt.Allies[0].Form == 2 || !bt.Allies[0].Alive || bt.Allies[0].AwayCds != null) switches++;
            }
            check(titanSwitch && fights == 20 && switches > 0, $"forms: the switch works in the Titan fight, and 20 auto battles (Titan and 12-5) all finish ({switches} with a switch)");
        }
        {
            string ripen = SkillText.Describe(ash.Skills[2]);
            check(ripen.Contains("Ember Queen for 3 of her turns") && ripen.Contains("ATK +30%") && ripen.Contains("DEF -15%") && ripen.Contains("Revive")
                  && SkillText.Forms(ash).Contains("Orchard Warden") && SkillText.Describe(ash.FormSkills[2]).Contains("per Burn stack"),
                $"forms: skill text says what the switch does (\"{ripen}\")");
        }

        // ---------- the Ember Orchard ----------
        {
            // QA B7 (build 631): on opening, the Orchard keeps its title and the Seeds card's top in view at every phone shape, shows
            // the current grove when there is room, and doesn't scroll at all when 100 Seeds are ready (Awaken is on the card).
            // The current grove is drawn first, straight under the Seeds card, so it never needs a scroll past the card.
            bool keepsTop = true, showsGrove = true, awaken = true;
            foreach (float tap in new[] { 48f, 56f })
                foreach (float viewH in new[] { 300f, 380f, 480f, 720f, 1000f })
                {
                    float content = OrchardLayout.Content(tap, 10), s = OrchardLayout.OpenScroll(tap, viewH, content, false);
                    keepsTop &= s >= 0 && s <= OrchardLayout.CardTop(tap) - 4;
                    float bottom = OrchardLayout.CardBottom(tap) + OrchardLayout.Gap + OrchardLayout.OpenGroveH(tap);
                    if (bottom - (OrchardLayout.CardTop(tap) - 4) + OrchardLayout.Gap <= viewH && bottom - s > viewH + 1) showsGrove = false;
                    awaken &= OrchardLayout.OpenScroll(tap, viewH, content, true) == 0;
                }
            bool order = OrchardLayout.GroveOrder(8, 10).SequenceEqual(new[] { 8, 0, 1, 2, 3, 4, 5, 6, 7, 9 }) && OrchardLayout.CurrentGrove(87) == 8
                         && OrchardLayout.CurrentGrove(0) == 0 && OrchardLayout.CurrentGrove(100) == 9;
            string os = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "Assets", "Sigilbound", "Client", "OrchardScreen.cs"));
            check(keepsTop && showsGrove && awaken && order && os.Contains("OrchardLayout.OpenScroll(tap, area.height, content, G.CanBuildMythical)") && os.Contains("OrchardLayout.GroveOrder(cur, groves)"),
                "orchard: the current grove sits straight under the Seeds card; opening scrolls only enough to show it, never past the card, and not at all with 100 Seeds ready (QA B7)");
        }
        {
            // QA B3: leaving a battle (retreat, Android Back on the result) goes to its own screen: every battle mode but the
            // campaign's two has a case in BackScreen, and the Orchard's is the Orchard.
            string bc = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "Assets", "Sigilbound", "Client", "BattleController.cs"));
            int at = bc.IndexOf("ScreenId BackScreen => _spec.Mode switch", StringComparison.Ordinal);
            string body = at < 0 ? "" : bc.Substring(at, bc.IndexOf("};", at, StringComparison.Ordinal) - at);
            var modes = System.Text.RegularExpressions.Regex.Match(bc, @"enum BattleMode \{([^}]*)\}").Groups[1].Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            var missing = modes.Where(m => m != "Stage" && m != "Hard" && !body.Contains($"BattleMode.{m} =>")).ToList();
            check(modes.Contains("Orchard") && missing.Count == 0 && body.Contains("BattleMode.Orchard => ScreenId.Orchard"),
                "orchard: retreat and Android Back from an Orchard battle return to the Orchard; every battle mode has its back screen" + (missing.Count > 0 ? " (missing: " + string.Join(", ", missing) + ")" : ""));
        }
        {
            var g = new Game(null, 9);
            g.StartWith("ysolde");
            g.S.cleared = Game.OrchardKeyStage;   // 14-6 not yet won
            bool locked = !g.OrchardOpen && !g.OrchardStageOpen(0) && g.CompleteOrchard(0) == null;
            g.S.cleared = Game.OrchardKeyStage + 1;
            bool open = g.OrchardOpen && g.OrchardStageOpen(0) && !g.OrchardStageOpen(1) && Game.StageLabel(Game.OrchardKeyStage) == "14-6";
            var first = g.CompleteOrchard(0); var again = g.CompleteOrchard(0);
            bool seed = first.Reward.Seed == 1 && first.FirstClear && again.Reward.Seed == 0 && !again.FirstClear && g.Orchard.seeds == 1 && g.Orchard.cleared == 1 && g.OrchardStageOpen(1);
            check(locked && open && seed, "orchard: opens only once 14-6 is won; stages in order; 1 Mythical Seed per first clear, none on a replay");
            // Owner decision 2026-12-03: triple gold and guaranteed gear (5 stars on bosses) on the FIRST clear only; replays pay what
            // replaying the Ember Groves pays (14-6's gold, the campaign's gear chance).
            var groves = Game.StageRewards(Game.OrchardKeyStage, false);
            for (int k = 1; k < 9; k++) g.CompleteOrchard(k);
            var bossFirst = g.CompleteOrchard(9);
            int gearRolls = 0, replayGold = 0; bool replayFair = true;
            for (int i = 0; i < 200; i++) { var rp = g.CompleteOrchard(9); replayFair &= rp.Reward.Gold == groves.Gold && rp.Reward.Seed == 0 && (rp.Gear == null || rp.Gear.rarity <= 5); if (rp.Gear != null) gearRolls++; replayGold = rp.Reward.Gold; }
            bool firstPays = first.Reward.Gold == groves.Gold && first.Gear != null && first.Gear.rarity == 4 && bossFirst.Reward.Gold == groves.Gold * 3 && bossFirst.Gear != null && bossFirst.Gear.rarity == 5;
            check(firstPays && again.Reward.Gold == groves.Gold && replayFair && gearRolls > 150 && gearRolls < 200,
                $"orchard: every first clear gives guaranteed gear (4 stars, 5 on bosses) and a boss's first clear triple gold ({bossFirst.Reward.Gold:N0}, others {first.Reward.Gold:N0}); replays pay 14-6's {groves.Gold:N0} gold and the campaign's gear chance (boss replays: gear {gearRolls}/200)");
            for (int k = 1; k < Game.OrchardStages; k++) g.CompleteOrchard(k);
            bool hundred = g.Orchard.cleared == 100 && g.Orchard.seeds == 100 && !g.OrchardStageOpen(100) && g.CanBuildMythical;
            var built = g.BuildMythical();
            bool once = built != null && built.id == Game.MythicalId && built.stars == 5 && g.Orchard.seeds == 0 && g.Orchard.built && !g.CanBuildMythical && g.BuildMythical() == null;
            g.Orchard.seeds = 100;
            check(hundred && once && !g.CanBuildMythical && g.S.heroes.Count(h => h.id == Game.MythicalId) == 1,
                "orchard: 100 stages give 100 Seeds, which build Ashmira once at 5 stars (never a second copy)");
        }
        {
            var ids = new HashSet<string>(Act2EnemyIds);
            bool fromPool = Enumerable.Range(0, Game.OrchardStages).All(k => Game.OrchardWaves(k).All(w => w.All(e => ids.Contains(e.Template.Id) && e.Template.Rarity != Rarity.Mythical)));
            bool same = Enumerable.Range(0, Game.OrchardStages).All(k => Game.OrchardWaves(k).SelectMany(w => w).Select(e => e.Template.Id + e.El).SequenceEqual(Game.OrchardWaves(k).SelectMany(w => w).Select(e => e.Template.Id + e.El)));
            bool bosses = Enumerable.Range(0, Game.OrchardStages).All(k => Game.OrchardWaves(k).Count == (Game.IsOrchardBoss(k) ? 3 : 2) && Game.OrchardWaves(k).Last().Any(e => e.Boss) == Game.IsOrchardBoss(k));
            bool harder = Enumerable.Range(1, Game.OrchardStages - 1).All(k => Game.OrchardMul(k) > Game.OrchardMul(k - 1));
            check(fromPool && same && bosses && harder && Game.IsOrchardBoss(9) && Game.IsOrchardBoss(99) && !Game.IsOrchardBoss(0),
                "orchard: enemies from the frozen Act II pool (never Mythical), the same every time, a boss every 10th stage, each stage harder");
        }
        {
            var g = new Game(null, 4); g.StartWith("ysolde"); g.S.cleared = Game.OrchardKeyStage + 1;
            string plain = SaveCodec.ToJson(g.S);
            bool noKey = !plain.Contains("\"orchard\"") && SaveCodec.FromJson(plain).orchard.IsDefault;
            for (int k = 0; k < 7; k++) g.CompleteOrchard(k);
            var json = SaveCodec.ToJson(g.S); var back = SaveCodec.FromJson(json);
            bool round = back.orchard.cleared == 7 && back.orchard.seeds == 7 && !back.orchard.built && SaveCodec.ToJson(back) == json;
            back.orchard.built = true; var j2 = SaveCodec.ToJson(back);
            bool built = SaveCodec.FromJson(j2).orchard.built;
            // An unknown key inside "orchard" (a newer build) survives a save.
            var withExtra = j2.Replace("\"orchard\":{", "\"orchard\":{\"future\":5,");
            bool kept = withExtra != j2 && SaveCodec.ToJson(SaveCodec.FromJson(withExtra)).Contains("\"future\":5");
            check(noKey && round && built && kept, "orchard: saved under an optional \"orchard\" key (absent until started; round-trips; unknown keys inside kept)");
        }
    }

    static string Root()
    {
        var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "Assets", "Sigilbound"))) d = d.Parent;
        return d?.FullName ?? "";
    }

    // No crits and no ±5% spread: NextDouble is 0.5 (crit needs < Crit/100 = 0 here; spread 0.95 + 0.05 = 1.0).
    sealed class NoSpread : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }
}
