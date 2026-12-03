// Skill text tells the truth (PLAN step 142, review finding R08, lesson L086): every effect of every hero skill is
// applied in a real Battle on 1000-HP units at round 1, and the text's numbers (heal, shield, Regen/Poison/Burn
// ticks, Turn Meter, chance, turns) and recipients are compared with what the engine did. The text is never
// compared with the skill data alone: the engine multiplies it (Battle.Pace, Battle.ShieldScale).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class SkillTextTests
{
    // Every chance roll lands (NextDouble() > Chance never holds).
    sealed class AllLand : Random { protected override double Sample() => 0; public override double NextDouble() => 0; }

    const int Hp = 1000, FoeHp = 10000000;
    static HeroDef Def(string id, params SkillDef[] sk) => new HeroDef { Id = id, Name = id, Rarity = Rarity.Rare, Element = Element.Flame, Role = Role.Support, Skills = sk };
    static readonly HeroDef Dummy = Def("dummy", new SkillDef { Name = "Basic", Target = Target.Enemy, Mult = 1 });
    static Unit U(bool ally, HeroDef d, int hp) => Battle.MakeUnit(ally, d, new Stats { El = Element.Flame, Hp = hp, Atk = 1, Def = 1, Spd = 100, Crit = 0, Cdmg = 50 });

    // What the engine did with one effect: who got it and the measured amount (a share: 0.24 = 24%), plus its turns.
    sealed class Outcome { public List<Unit> Got = new List<Unit>(); public double Amount = double.NaN; public int Turns; public List<Unit> Allies, Foes; public Unit Caster; public double CasterTm0; }

    static Outcome Apply(SkillDef real, FxDef f, bool titan = false, HeroDef owner = null)
    {
        // The effect alone, on a skill with the real skill's target (no damage, so nothing dies and no roll is spent).
        var sk = new SkillDef { Name = real.Name, Target = real.Target, Mult = 0, Fx = new[] { f } };
        var cdef = Def("caster", sk);
        // A Form effect switches only a two-form hero: the caster carries the owner's second form (Ashmira, ASHMIRA_FORMS.md).
        if (f.Type == FxType.Form && owner != null)
        { cdef.FormSkills = owner.FormSkills; cdef.FormName = owner.FormName; cdef.BaseFormName = owner.BaseFormName; cdef.FormRole = owner.FormRole; cdef.FormAtk = owner.FormAtk; cdef.FormDef = owner.FormDef; cdef.FormTm = owner.FormTm; }
        var c = U(true, cdef, Hp); var a2 = U(true, Dummy, Hp); var a3 = U(true, Dummy, Hp);
        var e1 = U(false, Dummy, FoeHp); var e2 = U(false, Dummy, FoeHp);
        if (titan) { e1.Titan = true; e1.Boss = true; }
        var allies = new List<Unit> { c, a2, a3 }; var foes = new List<Unit> { e1, e2 };
        var all = allies.Concat(foes).ToList();
        foreach (var u in all) { u.Hp = u.Ally ? 1 : u.MaxHp; u.Tm = 500; }
        if (f.Type == FxType.Cleanse || f.Type == FxType.Strip)
            foreach (var u in all) { u.Effects.Add(new Effect { Type = FxType.Slow, Turns = 3 }); u.Effects.Add(new Effect { Type = FxType.AtkUp, Turns = 3 }); }
        var b = new Battle(allies, new List<List<Unit>> { foes }, new AllLand(), titan, titan ? 20 : 0);
        var tm0 = all.ToDictionary(u => u, u => u.Tm);
        Unit chosen = real.Target == Target.Enemy ? e1 : real.Target == Target.Ally ? a2 : c;
        var ev = b.Act(c, 0, chosen);
        var o = new Outcome { Allies = allies, Foes = foes, Caster = c, CasterTm0 = tm0[c] };
        switch (f.Type)
        {
            case FxType.Heal:
                o.Got = ev.Where(e => e.Type == EvType.Heal && e.Source == c).Select(e => e.Unit).Distinct().ToList();
                if (o.Got.Count > 0) o.Amount = ev.First(e => e.Type == EvType.Heal && e.Unit == o.Got[0]).Amount / (double)o.Got[0].MaxHp;
                break;
            case FxType.Tm:
                o.Got = all.Where(u => u.Tm > tm0[u]).ToList();
                if (o.Got.Count > 0) o.Amount = (o.Got[0].Tm - tm0[o.Got[0]]) / Battle.TmFull;
                break;
            case FxType.TmDrain: case FxType.Pull:
                o.Got = all.Where(u => u.Tm < tm0[u]).ToList();
                if (o.Got.Count > 0) o.Amount = (tm0[o.Got[0]] - o.Got[0].Tm) / Battle.TmFull;
                break;
            case FxType.Cleanse: o.Got = all.Where(u => !u.Has(FxType.Slow)).ToList(); break;
            case FxType.Strip: o.Got = all.Where(u => !u.Has(FxType.AtkUp)).ToList(); break;
            default:
                o.Got = ev.Where(e => e.Type == EvType.Status && e.Fx == f.Type).Select(e => e.Unit).Distinct().ToList();
                if (o.Got.Count == 0) break;
                var r = o.Got[0]; var eff = r.Effects.First(e => e.Type == f.Type);
                o.Turns = eff.Turns;
                if (f.Type == FxType.Shield) o.Amount = eff.Val / (double)c.MaxHp; // a share of the caster's max HP
                else if (f.Type == FxType.Regen || f.Type == FxType.Poison || f.Type == FxType.Burn)
                {
                    int before = r.Hp;
                    b.BeginTurn(r); // the tick at the holder's next turn start
                    o.Amount = Math.Abs(r.Hp - before) / (double)r.MaxHp;
                }
                break;
        }
        return o;
    }

    static double Num(string text, string pattern) { var m = Regex.Match(text, pattern); return m.Success ? double.Parse(m.Groups[1].Value) : double.NaN; }
    // The text rounds to whole percent; the engine rounds HP to whole points on 1000 HP (0.1%).
    static bool Near(double printed, double share) => !double.IsNaN(printed) && !double.IsNaN(share) && Math.Abs(printed - share * 100) <= 0.6;

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nSkill text vs engine (PLAN step 142):");
        int fxChecked = 0, amounts = 0, recips = 0; var bad = new List<string>();
        foreach (var h in Heroes)
            foreach (var sk in h.HasForms ? h.Skills.Concat(h.FormSkills) : h.Skills)   // a two-form hero's second set too
            {
                string text = SkillText.Describe(sk);
                var parts = text.Split(new[] { " · " }, StringSplitOptions.None);
                foreach (var f in sk.Fx)
                {
                    fxChecked++;
                    string frag = SkillText.Fx(f), where = $"{h.Id} {sk.Name} {f.Type}";
                    if (!parts.Contains(frag)) { bad.Add($"{where}: \"{frag}\" not in the text"); continue; }
                    var o = Apply(sk, f, false, h);
                    if (o.Got.Count == 0) { bad.Add($"{where}: the engine gave it to nobody"); continue; }

                    // A form switch: only the caster switches, and the text's turns, ATK, DEF and Turn Meter are what Battle applied.
                    if (f.Type == FxType.Form)
                    {
                        var me = o.Caster; recips++; amounts += 3;
                        if (o.Got.Count != 1 || o.Got[0] != me || me.Form != 2 || me.Template.Skills != h.FormSkills) bad.Add($"{where}: the caster did not switch to its second form");
                        if (Num(frag, @"for (\d+) of her turns") != o.Turns) bad.Add($"{where}: turns in \"{frag}\" vs engine {o.Turns}");
                        if (!Near(Num(frag, @"ATK \+(\d+)%"), Battle.FormAtkOf(me) - 1)) bad.Add($"{where}: ATK in \"{frag}\" vs engine x{Battle.FormAtkOf(me)}");
                        if (!Near(Num(frag, @"DEF -(\d+)%"), 1 - Battle.FormDefOf(me))) bad.Add($"{where}: DEF in \"{frag}\" vs engine x{Battle.FormDefOf(me)}");
                        if (!Near(Num(frag, @"Turn Meter \+(\d+)%"), (me.Tm - o.CasterTm0) / Battle.TmFull)) bad.Add($"{where}: Turn Meter in \"{frag}\" vs engine {(me.Tm - o.CasterTm0) / Battle.TmFull:P0}");
                        continue;
                    }
                    // Recipients: the text names them whenever they aren't the skill's own target(s).
                    var implied = sk.Target switch
                    {
                        Target.Enemy => new List<Unit> { o.Foes[0] }, Target.AllEnemies => o.Foes,
                        Target.Ally => new List<Unit> { o.Allies[1] }, Target.AllAllies => o.Allies, _ => new List<Unit> { o.Caster },
                    };
                    bool Same(List<Unit> a, List<Unit> b2) => a.Count == b2.Count && a.All(b2.Contains);
                    string named = Same(o.Got, new List<Unit> { o.Caster }) ? " on self" : Same(o.Got, o.Allies) ? " on all allies" : Same(o.Got, o.Foes) ? " on all enemies" : null;
                    string says = new[] { " on self", " on all allies", " on all enemies" }.FirstOrDefault(frag.EndsWith);
                    bool recOk = Same(o.Got, implied) ? (says == null || says == named) : (named != null && says == named);
                    recips++;
                    if (!recOk) bad.Add($"{where}: engine gave it to {string.Join(",", o.Got.Select(u => u.Template.Id))}, text \"{frag}\"");

                    // Numbers.
                    if (f.Chance >= 0 && Num(frag, @"^(\d+)% ") != Math.Round(f.Chance * 100)) bad.Add($"{where}: chance in \"{frag}\"");
                    double printed = f.Type switch
                    {
                        FxType.Heal => Num(frag, @"heals (\d+)%"),
                        FxType.Shield => Num(frag, @"Shield = (\d+)%"),
                        FxType.Regen or FxType.Poison or FxType.Burn => Num(frag, @"(\d+)% HP/turn"),
                        FxType.Tm => Num(frag, @"by (\d+)%"),
                        FxType.TmDrain => Num(frag, @"drains (\d+)%"),
                        FxType.Pull => Num(frag, @"takes (\d+)%"),
                        _ => double.NaN,
                    };
                    if (!double.IsNaN(o.Amount) || !double.IsNaN(printed))
                    {
                        amounts++;
                        if (!Near(printed, o.Amount)) bad.Add($"{where}: text {printed}%, engine {o.Amount * 100:0.0}% (\"{frag}\")");
                    }
                    if (o.Turns > 0 && f.Type != FxType.Shield && Num(frag, @"\((\d+)t") != o.Turns) bad.Add($"{where}: turns in \"{frag}\" vs engine {o.Turns}");
                }
            }
        check(bad.Count == 0 && fxChecked > 100,
            $"skill text: every hero skill effect's numbers and recipients match the engine ({fxChecked} effects, {amounts} amounts, {recips} recipient checks)"
            + (bad.Count > 0 ? "\n   " + string.Join("\n   ", bad.Take(15)) : ""));

        // The review's own examples, outside the Titan fight (Pace 1.6, ShieldScale 0.8).
        string D(string hero, string skill) => SkillText.Describe(Hero(hero).Skills.First(s => s.Name == skill));
        check(D("brann", "Ember Brawl").Contains("ATK Up (2t) on all allies") && D("selene", "Ebb and Flow").Contains("fills Turn Meter by 20% on all allies")
              && D("talvo", "Blazing Flourish").Contains("fills Turn Meter by 30% on self") && D("zephyrine", "Gale Dance").Contains("SPD Up (2t) on all allies"),
            "skill text: buffs a damage skill gives its own team or its caster say so (Brann, Selene, Talvo, Zephyrine)");

        // Last Light: the passive's number is the heal the engine gives when an ally falls.
        {
            var keeperDef = Heroes.First(x => x.FallHeal > 0);
            var keeper = U(true, keeperDef, Hp); var friend = U(true, Dummy, Hp); var hurt = U(true, Dummy, Hp);
            keeper.Hp = 1; friend.Hp = 1; hurt.Hp = 1;
            var foe = Battle.MakeUnit(false, Dummy, new Stats { El = Element.Flame, Hp = FoeHp, Atk = 1000, Def = 1, Spd = 100, Crit = 0, Cdmg = 50 });
            var b = new Battle(new List<Unit> { keeper, friend, hurt }, new List<List<Unit>> { new List<Unit> { foe } }, new AllLand());
            b.Act(foe, 0, friend);
            double healed = (hurt.Hp - 1) / (double)Hp; string pv = SkillText.Passive(keeperDef);
            check(!friend.Alive && Near(Num(pv, @"allies (\d+)%"), healed), $"skill text: {keeperDef.Id}'s Last Light says what it heals (\"{pv}\", engine {healed * 100:0.0}%)");
        }

        // The Titan fight runs at pace 1: the battle's text and intents use its pace, and match its heals.
        {
            var heal = new SkillDef { Name = "Mend", Target = Target.AllAllies, Fx = new[] { new FxDef { Type = FxType.Heal, Pct = 0.2 } } };
            var o = Apply(heal, heal.Fx[0], titan: true);
            var titanUnit = U(false, Dummy, FoeHp); titanUnit.Titan = true; titanUnit.Boss = true;
            var tb = new Battle(new List<Unit> { U(true, Dummy, Hp) }, new List<List<Unit>> { new List<Unit> { titanUnit } }, new AllLand(), true, 20);
            var nb = new Battle(new List<Unit> { U(true, Dummy, Hp) }, new List<List<Unit>> { new List<Unit> { U(false, Dummy, Hp) } }, new AllLand());
            string tt = SkillText.Describe(heal, tb.PaceNow);
            check(tb.PaceNow == 1 && nb.PaceNow == Battle.Pace && Near(Num(tt, @"heals (\d+)%"), o.Amount) && SkillText.Describe(heal).Contains("heals 32% HP")
                  && tb.PreviewAction(titanUnit).Pace == 1 && nb.PreviewAction(nb.Enemies[0]).Pace == Battle.Pace,
                $"skill text: the Titan fight prints its own pace (\"{tt}\", engine {o.Amount * 100:0.0}%) and its intents carry it");
        }
    }
}
