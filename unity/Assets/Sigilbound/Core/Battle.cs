// Turn-meter battle engine. Produces BattleEvents that the Unity layer animates.
// Mirrors public/game/battle.js.
using System;
using System.Collections.Generic;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public sealed class Effect { public FxType Type; public int Turns; public int Val; public bool Fresh; public int Stacks = 1; }

    public sealed class Unit
    {
        public string Key; public bool Ally; public HeroDef Template; public string Name;
        public Element El; public int MaxHp, Hp, Atk, Def, Crit, Cdmg; public double Spd; // enemy speed can be fractional, as on the web
        public bool Rival;
        public double Tm; public int[] Cds; public List<Effect> Effects = new List<Effect>();
        public bool Alive = true; public long DmgDealt; public int Level; public int Stars;
        public bool Boss, Titan; public int HeroUid;
        public int[] SkillLv = new int[0]; // Skill Tome upgrades per skill (allies)
        public int SkillLevel(int i) => i < SkillLv.Length ? SkillLv[i] : 0;
        public bool Has(FxType t) { for (int i = 0; i < Effects.Count; i++) if (Effects[i].Type == t) return true; return false; } // a loop: the HUD asks this per unit per GUI event (no closure garbage)
        // Weakness break (PLAN step 98): hits from the element that beats this unit fill the meter; full = Broken.
        public double Break; public int BreakGuard;
        // Hell's Puzzle (Core/Relics.cs): this unit holds it, and whether it has opened in this battle (once per battle:
        // a new Unit is made for every battle, so replays and auto battles start closed).
        public bool Puzzle, PuzzleSpent;
        public int PuzzleOpened;   // times it opened in this battle (Relics.PuzzleTitanOpens on the Titan, else 1)
        // Two-form heroes (HeroDef.FormSkills; Ashmira): which form the unit is in (1 or 2) and the other form's cooldowns,
        // kept while that form is away. Template is the active form's battle definition (HeroDef.Form2 in form 2), so the AI,
        // the intent preview, skill text and the skill buttons all read the active form's skills.
        public int Form = 1; public int[] AwayCds;
        public HeroDef Hero => Template?.Base ?? Template;   // the hero itself, whatever form it is in
        public Effect Shield { get { for (int i = 0; i < Effects.Count; i++) if (Effects[i].Type == FxType.Shield) return Effects[i]; return null; } }
    }

    public enum EvType { Skill, Damage, Heal, Absorb, Status, Text, Death }
    // Hell's Puzzle beats (Battle.Hit): Open (a Text on the holder, Source = the target), Crush (the bonus Damage on the
    // target, Source = the holder) and Price (a Damage on the holder, no Source: not counted as damage dealt).
    public enum PuzzleBeat { None, Open, Crush, Price }
    public sealed class BattleEvent
    {
        public EvType Type; public Unit Unit; public Unit Source; public int Amount; public bool Crit; public double Elem = 1;
        public bool Dot; public FxType Fx; public string Text; public SkillDef Skill;
        public PuzzleBeat Puzzle; public bool Finisher;
    }

    public enum BattleResult { None, Victory, Defeat, Timeout }

    // Enemy intent (Battle.PreviewAction): the icon over a foe. Ultimate = its third skill is ready and chosen
    // (Does then says what that skill does); Stunned = the coming turn is lost.
    public enum IntentKind { None, Attack, AoE, Heal, Buff, Debuff, Ultimate, Stunned }
    public sealed class Intent
    {
        public static readonly Intent None = new Intent();
        public Unit Unit; public int Skill = -1; public Unit Target; public IntentKind Kind; public IntentKind Does;
        public bool Debuffs; // it also lays a debuff on foes (a small mark on the attack icon: no roster skill is a pure debuff)
        public double Pace = Battle.Pace; // the battle's pace (1 in the Titan fight), so the details text shows real amounts
        public SkillDef SkillDef => Unit != null && Skill >= 0 ? Unit.Template.Skills[Skill] : null;
    }

    public sealed class Battle
    {
        // ---------- two forms (ASHMIRA_FORMS.md) ----------
        // The switch is a Form effect (FxType.Form) on the hero: it holds form 2 for its Turns of the hero's own turns (laid
        // Fresh, so the turn that casts it doesn't count; a turn lost to Stun does). Entering swaps the skill set and the
        // cooldowns (form 2's own start ready on the first switch), applies FormAtk/FormDef (AtkOf, DefOf) and adds FormTm
        // turn meter. Leaving (the effect runs out at the end of her turn, or she falls) swaps everything back.
        public static string FormText(HeroDef h) => $"{h.FormName}!";
        public static string FormBackText(HeroDef h) => $"Back to {h.BaseFormName}";
        void EnterForm(Unit u, int turns, List<BattleEvent> ev)
        {
            var h = u.Hero;
            if (h == null || !h.HasForms || !u.Alive) return;
            if (u.Form == 2)
            {
                var hold = u.Effects.FirstOrDefault(e => e.Type == FxType.Form);
                if (hold != null) { hold.Turns = Math.Max(hold.Turns, turns); hold.Fresh = u == _current; }
                return;
            }
            var away = u.AwayCds ?? new int[h.FormSkills.Length];
            u.AwayCds = u.Cds; u.Cds = away; u.Template = h.Form2; u.Form = 2;
            u.Effects.Add(new Effect { Type = FxType.Form, Turns = Math.Max(1, turns), Fresh = u == _current });
            if (h.FormTm > 0) u.Tm += TmFull * h.FormTm;
            ev?.Add(new BattleEvent { Type = EvType.Text, Unit = u, Text = FormText(h) });
            ev?.Add(new BattleEvent { Type = EvType.Status, Unit = u, Source = u, Fx = FxType.Form });
            if (h.FormTm > 0) ev?.Add(new BattleEvent { Type = EvType.Text, Unit = u, Text = TmText(h.FormTm, true) });
        }
        void LeaveForm(Unit u, List<BattleEvent> ev)
        {
            if (u.Form != 2) return;
            var h = u.Hero;
            var away = u.AwayCds ?? new int[h.Skills.Length];
            u.AwayCds = u.Cds; u.Cds = away; u.Template = h; u.Form = 1;
            u.Effects.RemoveAll(e => e.Type == FxType.Form);
            if (u.Alive) ev?.Add(new BattleEvent { Type = EvType.Text, Unit = u, Text = FormBackText(h) });
        }

        public const double TmFull = 1000;
        public const double ShieldScale = 0.8; // shields were the most applied effect by far (PLAN step 97)
        static int _n;
        public readonly List<Unit> Allies;
        public readonly List<List<Unit>> Waves;
        public int Wave;
        public List<Unit> Enemies => Waves[Wave];
        public bool IsTitan; public int TurnLimit;
        public bool Over; public BattleResult Result;
        public int BossTurns; public long TitanDamage;
        // Enrage (PLAN step 97): from round EnrageFrom of a wave every hit deals +EnragePerRound damage and
        // healing/shields lose the same share per round, so sustain-heavy fights can't stall. A round is one
        // turn for each unit that started the wave. Not in the Titan fight (it has its own turn limit).
        public const int EnrageFrom = 10; public const double EnragePerRound = 0.10;
        int _waveTurns, _roundLen = 1, _enrageShown;
        public int Round => _waveTurns / Math.Max(1, _roundLen) + 1;
        public int EnrageStacks => IsTitan ? 0 : Math.Max(0, Round - EnrageFrom + 1);
        public double DmgEnrage => 1 + EnragePerRound * EnrageStacks;
        public double HealEnrage => Math.Max(0, 1 - EnragePerRound * EnrageStacks);
        // At or below this share of healing and shields left, the AI stops casting pure heal/shield skills (PLAN step 99).
        public const double SustainFloor = 0.15;
        // The screenshot tour stages an enraged round with this (nothing is saved in that mode).
        public void SkipToRound(int round) { _waveTurns = Math.Max(0, round - 1) * Math.Max(1, _roundLen); }
        void StartWaveClock() { _waveTurns = 0; _enrageShown = 0; _roundLen = Living(Allies).Count + Living(Enemies).Count; }
        readonly Random _rng;

        public Battle(List<Unit> allies, List<List<Unit>> waves, Random rng, bool titan = false, int turnLimit = 0)
        {
            // Empty sides (code review L1): data-driven waves (dungeons, rivals) could hand over an empty wave or
            // none at all. Empty waves are dropped; a battle with no foes at all, or no heroes, ends at once
            // (no heroes: a defeat; no foes: Over with no result, so nothing is rewarded).
            Allies = allies ?? new List<Unit>();
            Waves = (waves ?? new List<List<Unit>>()).Where(w => w != null && w.Count > 0).ToList();
            bool noFoes = Waves.Count == 0;
            if (noFoes) Waves.Add(new List<Unit>());
            _rng = rng; IsTitan = titan; TurnLimit = turnLimit;
            foreach (var u in Units) u.Tm = StartTm(u);
            foreach (var w in Waves.Skip(1)) foreach (var u in w) u.Tm = StartTm(u);
            StartWaveClock();
            if (Living(Allies).Count == 0) Finish(BattleResult.Defeat);
            else if (noFoes) Over = true;
        }

        // Speed-based head start (PLAN step 98): the fastest unit usually acts first, with a little luck.
        double StartTm(Unit u) => u.Spd * StartTmPerSpd + _rng.NextDouble() * StartTmRandom;
        public const double StartTmPerSpd = 3, StartTmRandom = 40;
        // Poison and Burn stack (each stack ticks); Break meter per advantaged hit; Titan immune.
        public const int MaxDotStacks = 3;
        // Global battle pace (PLAN step 98): skill hits, heals, regen and shields are all multiplied by this (HP
        // isn't), except in the Titan fight (its damage-based rewards stay as they were). Measured median fight:
        // about 8-9 rounds, p90 about 16 (combatstats); scaling healing too keeps every role's share of the fight.
        public const double Pace = 1.6;
        double PaceHere => IsTitan ? 1 : Pace; // Poison and Burn ticks scale with it too
        public double PaceNow => PaceHere; // for SkillText.Describe, which prints the amounts this battle applies
        // Per-turn ticks as a share of the holder's max HP, before the pace (SkillText prints them, PLAN step 142).
        public const double PoisonTick = 0.04, BurnTick = 0.05, RegenTick = 0.08;
        public const double BreakPerHit = 34, BreakBossShare = 0.5; public const int BreakGuardTurns = 2;

        // ---------- unit factories ----------
        public static Unit MakeUnit(bool ally, HeroDef t, Stats s) => Make(ally, t, s);
        static Unit Make(bool ally, HeroDef t, Stats s)
        {
            return new Unit
            {
                Key = (ally ? "A" : "B") + (_n++), Ally = ally, Template = t, Name = t.Name, El = s.El,
                MaxHp = s.Hp, Hp = s.Hp, Atk = s.Atk, Def = s.Def, Spd = s.Spd, Crit = s.Crit, Cdmg = s.Cdmg,
                Cds = new int[t.Skills.Length],
            };
        }
        public static Unit FromHero(Game g, HeroSave h)
        {
            var u = Make(true, Hero(h.id), g.HeroStats(h));
            u.HeroUid = h.uid; u.Level = h.level; u.Stars = h.stars; u.SkillLv = h.skillLv.ToArray();
            u.Puzzle = g.HoldsPuzzle(h);
            return u;
        }
        public static Unit FromEnemy(EnemySpec e)
        {
            var s = Game.BaseStats(e.Template, e.Level, e.Stars, e.El, Rarity.Common);
            double mul = e.Mul * (e.Boss ? Curve.BossStat : 1);
            var u = Make(false, e.Template, new Stats
            {
                El = e.El, Hp = Js.RoundInt(s.Hp * mul * (e.Boss ? Curve.BossHp : 1)), Atk = Js.RoundInt(s.Atk * mul),
                Def = Js.RoundInt(s.Def * mul), Crit = (int)s.Crit, Cdmg = (int)s.Cdmg,
            });
            u.Spd = s.Spd + e.Spd + (e.Boss ? 4 : 0);
            u.Level = e.ShownLevel; u.Boss = e.Boss; u.Stars = (int)Math.Floor(e.Stars);
            u.Name = (e.Boss ? "Warlord " : "Hollow ") + e.Template.ShortName;
            return u;
        }
        public static Unit TitanUnit(double teamPower, Element el)
        {
            int lvl = Math.Max(10, Math.Min(60, Js.RoundInt(teamPower / 1200)));
            var s = Game.BaseStats(Titan, lvl, 6, el);
            var u = Make(false, Titan, new Stats { El = el, Hp = 99999999, Atk = Js.RoundInt(s.Atk * 1.1), Def = Js.RoundInt(s.Def * 0.8), Spd = 110, Crit = 15, Cdmg = 50 });
            u.Level = lvl; u.Stars = 6; u.Boss = true; u.Titan = true;
            return u;
        }
        public static Battle ForStage(Game g, int idx) =>
            new Battle(g.Team.Select(h => FromHero(g, h)).ToList(), Game.StageWaves(idx).Select(w => w.Select(FromEnemy).ToList()).ToList(), g.Rng);
        public static Battle ForHard(Game g, int idx) =>
            new Battle(g.Team.Select(h => FromHero(g, h)).ToList(), Game.HardWaves(idx).Select(w => w.Select(FromEnemy).ToList()).ToList(), g.Rng);
        public static Battle ForDungeon(Game g, DungeonKey key, int floor) =>
            new Battle(g.Team.Select(h => FromHero(g, h)).ToList(), Trials.DungeonWaves(key, floor, g.TodayElement).Select(w => w.Select(FromEnemy).ToList()).ToList(), g.Rng);
        public static Battle ForOrchard(Game g, int k) =>
            new Battle(g.Team.Select(h => FromHero(g, h)).ToList(), Game.OrchardWaves(k).Select(w => w.Select(FromEnemy).ToList()).ToList(), g.Rng);
        public static Battle ForArena(Game g, Rival rv) =>
            new Battle(g.Team.Select(h => FromHero(g, h)).ToList(), new List<List<Unit>> { Trials.RivalUnits(rv) }, g.Rng);
        public static Battle ForTitan(Game g)
        {
            var team = g.Team;
            double tp = team.Count == 0 ? 0 : team.Average(h => (double)g.Power(h)) * 4;
            return new Battle(team.Select(h => FromHero(g, h)).ToList(), new List<List<Unit>> { new List<Unit> { TitanUnit(tp, TitanElement(g.Now())) } }, g.Rng, true, TitanTurns);
        }

        // ---------- queries ----------
        public IEnumerable<Unit> Units => Allies.Concat(Enemies);
        public static List<Unit> Living(IEnumerable<Unit> list) => list.Where(u => u.Alive).ToList();
        public List<Unit> Side(Unit u, bool own) => (u.Ally == own) ? Allies : Enemies;
        // Slow and SpdUp size (PLAN step 109, mechanics review #6): at 0.3 they were the biggest single levers
        // in the game (Tests~ "speed" measures it).
        public const double SpeedFx = 0.2;
        public double Speed(Unit u) => u.Spd * (1 + (u.Has(FxType.SpdUp) ? SpeedFx : 0) - (u.Has(FxType.Slow) ? SpeedFx : 0));
        double AtkOf(Unit u) => u.Atk * FormAtkOf(u) * (1 + (u.Has(FxType.AtkUp) ? 0.4 : 0) - (u.Has(FxType.AtkDown) ? 0.4 : 0));
        double DefOf(Unit u) => u.Def * FormDefOf(u) * (1 + (u.Has(FxType.DefUp) ? 0.5 : 0) - (u.Has(FxType.DefDown) ? 0.5 : 0));
        // Form 2's stat changes (ASHMIRA_FORMS.md: ATK +30%, DEF -15% as the Ember Queen); 1 in form 1 and for everyone else.
        public static double FormAtkOf(Unit u) => u.Form == 2 ? u.Hero.FormAtk : 1;
        public static double FormDefOf(Unit u) => u.Form == 2 ? u.Hero.FormDef : 1;
        public List<int> Usable(Unit u) => Enumerable.Range(0, u.Cds.Length).Where(i => u.Cds[i] == 0).ToList();

        public List<Unit> ValidTargets(Unit u, int skillIdx)
        {
            var sk = u.Template.Skills[skillIdx];
            if (sk.Target == Target.Enemy)
            {
                var foes = Living(Side(u, false));
                var taunters = foes.Where(f => f.Has(FxType.Taunt)).ToList();
                return taunters.Count > 0 ? taunters : foes;
            }
            if (sk.Target == Target.Ally) return Living(Side(u, true));
            return new List<Unit>();
        }
        // Units a skill will touch (used to highlight choices in the UI).
        public List<Unit> AffectedBy(Unit u, int skillIdx)
        {
            var sk = u.Template.Skills[skillIdx];
            switch (sk.Target)
            {
                case Target.Enemy: case Target.Ally: return ValidTargets(u, skillIdx);
                case Target.AllEnemies: return Living(Side(u, false));
                case Target.AllAllies: return Living(Side(u, true));
                default: return new List<Unit> { u };
            }
        }

        // Element matchup of a damaging skill on a target, for the target picker (UX review #5): +1 when the
        // attacker's element beats the target's ("Weak"), -1 when the target resists, 0 otherwise or for skills
        // that don't hit foes.
        public static int Matchup(Unit attacker, SkillDef sk, Unit target)
        {
            if (attacker == null || target == null || sk == null || attacker.Ally == target.Ally || sk.Mult <= 0) return 0;
            if (sk.Target != Target.Enemy && sk.Target != Target.AllEnemies) return 0;
            double m = ElementMultiplier(attacker.El, target.El);
            return m > 1 ? 1 : m < 1 ? -1 : 0;
        }

        // ---------- turn flow ----------
        public Unit NextActor()
        {
            for (int guard = 0; guard < 10000; guard++)
            {
                var ready = Living(Units).Where(u => u.Tm >= TmFull).OrderByDescending(u => u.Tm).ThenByDescending(Speed).FirstOrDefault();
                if (ready != null) return ready;
                foreach (var u in Living(Units)) u.Tm += Speed(u) * 0.07 * 10; // exactly as battle.js (0.07 * 10 != 0.7 in floating point)
            }
            return null;
        }

        // The next n actors, by simulating the turn meters with the same rule as NextActor
        // (extras.js predictTurns, shown as the turn-order bar). Doesn't change the battle.
        public List<Unit> PredictTurns(int n = 7)
        {
            var sim = Living(Units).Select(u => (u, tm: u.Tm, spd: Speed(u))).ToList();
            var tms = sim.Select(x => x.tm).ToArray();
            var output = new List<Unit>();
            for (int guard = 0; output.Count < n && guard < 5000; guard++)
            {
                int best = -1;
                for (int i = 0; i < sim.Count; i++)
                    if (tms[i] >= TmFull && (best < 0 || tms[i] > tms[best] || (tms[i] == tms[best] && sim[i].spd > sim[best].spd))) best = i;
                if (best >= 0) { output.Add(sim[best].u); tms[best] = 0; continue; }
                for (int i = 0; i < sim.Count; i++) tms[i] += sim[i].spd * 0.07 * 10; // the same step as NextActor (code review L8)
            }
            return output;
        }

        // Skill Tomes: +8% damage/healing per level up to 3; level 4 cuts the cooldown by 1 (if it's above 1).
        public static int SkillCooldown(SkillDef sk, int lv) => Math.Max(0, sk.Cooldown - (lv >= 4 && sk.Cooldown > 1 ? 1 : 0));
        public static double SkillBoost(int lv) => 1 + 0.08 * Math.Min(lv, 3);
        double _boost = 1;

        // Percent-of-max-HP damage over time ignores a boss's extra HP, so on bosses (and the Titan) a tick is
        // capped at 3x the strongest opponent's attack (PLAN step 97; the Titan always had this cap).
        double DotCap(Unit u, double d)
        {
            if (!u.Boss && !u.Titan) return d;
            var foes = Living(u.Ally ? Enemies : Allies);
            return foes.Count == 0 ? d : Math.Min(d, foes.Max(a => a.Atk) * 3 * PaceHere);
        }

        // The unit whose turn it is, and whether that turn is lost (Stun or Broken): a Break during the unit's own
        // turn (a Counter hit) must still cost it the next one, and BreakGuard only counts turns it really acts.
        Unit _current; bool _currentSkips;

        public (List<BattleEvent> events, bool skip) BeginTurn(Unit u)
        {
            var ev = new List<BattleEvent>();
            u.Tm = 0; _current = u; _currentSkips = false;
            if (EnrageStacks > _enrageShown)
            {
                _enrageShown = EnrageStacks;
                ev.Add(new BattleEvent { Type = EvType.Text, Unit = u, Text = _enrageShown == 1 ? "Enrage! Damage up, healing down" : $"Enrage x{_enrageShown}" });
            }
            bool stunned = TurnStart(u, ev);
            if (stunned) ev.Add(new BattleEvent { Type = EvType.Text, Unit = u, Text = u.Has(FxType.Broken) ? "Broken!" : "Stunned!" });
            _currentSkips = stunned;
            return (ev, stunned || !u.Alive);
        }

        // The state changes at the start of a unit's turn: cooldowns tick, Poison/Burn/Regen apply. No RNG, so
        // PreviewAction can run it on the live state and roll it back. Returns whether the turn is lost (Stun or Broken).
        bool TurnStart(Unit u, List<BattleEvent> ev)
        {
            for (int i = 0; i < u.Cds.Length; i++) u.Cds[i] = Math.Max(0, u.Cds[i] - 1);
            // A two-form hero's other form's cooldowns count down too: Ripen's 6 runs on through her Ember Queen turns.
            if (u.AwayCds != null) for (int i = 0; i < u.AwayCds.Length; i++) u.AwayCds[i] = Math.Max(0, u.AwayCds[i] - 1);
            foreach (var e in u.Effects.ToList())
            {
                if (e.Type == FxType.Poison || e.Type == FxType.Burn)
                {
                    // Poison 4% / Burn 5% of max HP a turn, once per stack (up to MaxDotStacks; capped per stack on bosses).
                    double d = DotCap(u, u.MaxHp * (e.Type == FxType.Poison ? PoisonTick : BurnTick) * PaceHere);
                    for (int k = 0; k < Math.Max(1, e.Stacks) && u.Alive; k++) ApplyDamage(u, Js.RoundInt(d), null, ev, false, 1, true);
                }
                else if (e.Type == FxType.Regen) HealUnit(u, u.MaxHp * RegenTick, ev, u);
            }
            return u.Alive && (u.Has(FxType.Stun) || u.Has(FxType.Broken));
        }

        public BattleResult EndTurn(Unit u, out bool newWave) => EndTurn(u, out newWave, null);
        // ev (optional): what happened at the end of the turn (a two-form hero switching back), for the battle screen.
        public BattleResult EndTurn(Unit u, out bool newWave, List<BattleEvent> ev)
        {
            newWave = false;
            foreach (var e in u.Effects) { if (e.Fresh) e.Fresh = false; else e.Turns--; }
            // Break immunity counts down only on turns the unit acted (not a turn lost to Stun: Stun -> Break -> Stun chains).
            bool skipped = u == _current && _currentSkips;
            if (u.BreakGuard > 0 && !skipped && !u.Has(FxType.Broken)) u.BreakGuard--;
            if (u == _current) _current = null;
            u.Effects.RemoveAll(e => e.Turns <= 0 || (e.Type == FxType.Shield && e.Val <= 0));
            if (u.Form == 2 && !u.Has(FxType.Form)) LeaveForm(u, ev);   // form 2 held for its turns: back to form 1
            if (u.Titan) BossTurns++;
            _waveTurns++;
            var r = CheckEnd(out newWave);
            if (newWave) StartWaveClock();
            return r;
        }

        BattleResult CheckEnd(out bool newWave)
        {
            newWave = false;
            if (Living(Allies).Count == 0) return Finish(BattleResult.Defeat);
            if (IsTitan && BossTurns >= TurnLimit) return Finish(BattleResult.Timeout);
            if (Living(Enemies).Count == 0)
            {
                if (Wave < Waves.Count - 1)
                {
                    Wave++; newWave = true;
                    foreach (var a in Allies) a.Tm = Math.Min(a.Tm, TmFull * 0.6);
                    return BattleResult.None;
                }
                return Finish(BattleResult.Victory);
            }
            return BattleResult.None;
        }
        BattleResult Finish(BattleResult r) { Over = true; Result = r; return r; }
        public void Retreat() { Finish(IsTitan ? BattleResult.Timeout : BattleResult.Defeat); }

#if !SB_STORE
        // Admin menu (Core/DevTools.cs; both ask its lock): win the fight as it stands, and a team back at full health with
        // every skill ready. The fallen stay down.
        public bool WinNow()
        {
            if (Over || !DevTools.Use("won a fight")) return false;
            foreach (var u in Waves.SelectMany(w => w).Where(u => u.Alive))
            {
                if (IsTitan && u.Titan) TitanDamage += u.Hp;
                u.Hp = 0; u.Alive = false;
            }
            Finish(BattleResult.Victory);
            return true;
        }
        public bool RefillTeam(bool heal = true)
        {
            if (Over || !DevTools.Use(heal ? "healed the team" : "skills always ready")) return false;
            foreach (var u in Living(Allies)) { if (heal) u.Hp = u.MaxHp; Array.Clear(u.Cds, 0, u.Cds.Length); if (u.AwayCds != null) Array.Clear(u.AwayCds, 0, u.AwayCds.Length); }
            return true;
        }
#endif

        // AI: strongest ready skill that would actually do something, and a sensible target. Also used for
        // auto battle. (PLAN step 97: it used to fire its longest-cooldown skill blindly: cleanses with
        // nothing to cleanse, shields on shielded teams, re-applied buffs and debuffs.)
        public (int skill, Unit target) AiChoose(Unit u)
        {
            var own = Living(Side(u, true)); var foes = Living(Side(u, false));
            int hurt = own.Count(a => a.Hp / (double)a.MaxHp < 0.65);
            int best = 0; double bestScore = double.MinValue;
            foreach (var i in Usable(u))
            {
                var sk = u.Template.Skills[i];
                double score = sk.Cooldown * 10 + i;
                // (A heal with no one hurt only counts as useless when nothing else in the skill helps: Useful below.)
                if (sk.Fx.Any(f => f.Type == FxType.Taunt && f.To == FxTo.Self) && u.Has(FxType.Taunt)) score -= 100;
                if (sk.Mult == 0 && !Useful(u, sk, own, foes, hurt)) score -= 100; // a pure utility skill with nothing to do
                // A form switch with a heal (Ashmira's Ripen) waits until someone is hurt: cast at full health it wastes the heal
                // and the Revive runs out before anyone needs it.
                if (hurt == 0 && sk.Fx.Any(f => f.Type == FxType.Form) && sk.Fx.Any(f => f.Type == FxType.Heal)) score -= 100;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return (best, PickTarget(u, best));
        }

        // ---------- enemy intent (UX review #5/#9, PLAN P2-15) ----------
        // What `u` will do when its next turn starts, if that turn came now: the turn-start ticks (cooldowns,
        // Poison/Burn/Regen, Stun/Broken) are applied to the live state, AiChoose runs, and everything is rolled
        // back. Neither touches the RNG, so the preview is exactly the AI's choice right after BeginTurn (Tests~
        // IntentTests runs it against the real choice in many seeded battles). Other units acting first can
        // still change it: the HUD asks again after every turn.
        public Intent PreviewAction(Unit u)
        {
            if (u == null || !u.Alive || Over || u.Template?.Skills == null || u.Template.Skills.Length == 0) return Intent.None;
            var units = new List<Unit>(Allies.Count + Enemies.Count); units.AddRange(Allies); units.AddRange(Enemies);
            if (!units.Contains(u)) units.Add(u);
            var saved = new List<(Unit u, int hp, bool alive, double brk, List<Effect> fx, (int turns, int val, int stacks, bool fresh)[] fv)>(units.Count);
            foreach (var x in units)
            {
                var fv = new (int, int, int, bool)[x.Effects.Count];
                for (int i = 0; i < fv.Length; i++) { var e = x.Effects[i]; fv[i] = (e.Turns, e.Val, e.Stacks, e.Fresh); }
                saved.Add((x, x.Hp, x.Alive, x.Break, new List<Effect>(x.Effects), fv));
            }
            // A Poison or Burn tick can fell a two-form hero (back to form 1): its form, skills and cooldown arrays roll back too.
            var forms = new List<(Unit u, HeroDef t, int form, int[] cds, int[] away)>(units.Count);
            foreach (var x in units) forms.Add((x, x.Template, x.Form, x.Cds, x.AwayCds));
            var cds = (int[])u.Cds.Clone(); var awayCds = (int[])u.AwayCds?.Clone(); long titanDmg = TitanDamage;
            try
            {
                bool skips = TurnStart(u, new List<BattleEvent>());
                if (!u.Alive) return Intent.None;
                if (skips) return new Intent { Unit = u, Skill = -1, Kind = IntentKind.Stunned, Does = IntentKind.Stunned };
                var (skill, target) = AiChoose(u);
                var sk = u.Template.Skills[skill];
                var does = Classify(sk);
                bool ult = skill == 2 && u.Template.Skills.Length > 2;
                return new Intent { Unit = u, Skill = skill, Target = sk.Target == Target.Enemy || sk.Target == Target.Ally ? target : null, Kind = ult ? IntentKind.Ultimate : does, Does = does, Debuffs = Debuffs(sk), Pace = PaceHere };
            }
            finally
            {
                foreach (var (x, hp, alive, brk, fx, fv) in saved)
                {
                    x.Hp = hp; x.Alive = alive; x.Break = brk;
                    x.Effects.Clear(); x.Effects.AddRange(fx);
                    for (int i = 0; i < fv.Length; i++) { var e = fx[i]; (e.Turns, e.Val, e.Stacks, e.Fresh) = fv[i]; }
                }
                foreach (var (x, t, form, xc, away) in forms) { x.Template = t; x.Form = form; x.Cds = xc; x.AwayCds = away; }
                Array.Copy(cds, u.Cds, cds.Length); if (awayCds != null) Array.Copy(awayCds, u.AwayCds, awayCds.Length); TitanDamage = titanDmg;
            }
        }

        // What a skill does, for the intent icon: damage to one foe or all of them, healing, or (no damage) a
        // debuff on foes or a buff on its own side.
        public static IntentKind Classify(SkillDef sk)
        {
            if (sk == null) return IntentKind.None;
            if (sk.Mult > 0) return sk.Target == Target.AllEnemies ? IntentKind.AoE : IntentKind.Attack;
            if (sk.Fx.Any(f => f.Type == FxType.Heal || f.Type == FxType.Regen)) return IntentKind.Heal;
            bool atFoes = sk.Target == Target.Enemy || sk.Target == Target.AllEnemies;
            if (sk.Fx.Any(f => f.To == FxTo.Enemies || (f.To == FxTo.Target && atFoes)) || atFoes) return IntentKind.Debuff;
            return IntentKind.Buff;
        }
        // Whether a skill lays a harmful effect on foes (Stun, Slow, DefDown, Strip, Poison, turn-meter drain...).
        public static bool Debuffs(SkillDef sk)
        {
            if (sk == null) return false;
            bool atFoes = sk.Target == Target.Enemy || sk.Target == Target.AllEnemies;
            return sk.Fx.Any(f => (f.To == FxTo.Enemies || (f.To == FxTo.Target && atFoes)) && (!FxDef.IsBuff(f.Type) || f.Type == FxType.Strip) && f.Type != FxType.Heal && f.Type != FxType.Tm && f.Type != FxType.Cleanse);
        }

        // Whether any effect of a utility skill would change something.
        bool Useful(Unit u, SkillDef sk, List<Unit> own, List<Unit> foes, int hurt)
        {
            if (sk.Fx.Length == 0) return true;
            foreach (var f in sk.Fx)
            {
                List<Unit> who = f.To == FxTo.Self ? new List<Unit> { u } : f.To == FxTo.Allies ? own : f.To == FxTo.Enemies ? foes
                    : sk.Target == Target.Enemy || sk.Target == Target.AllEnemies ? foes : sk.Target == Target.Self ? new List<Unit> { u } : own;
                bool any = f.Type switch
                {
                    FxType.Heal or FxType.Regen => hurt > 0 && HealEnrage > SustainFloor, // late enrage leaves almost nothing to heal with
                    FxType.Shield when HealEnrage <= SustainFloor => false,
                    FxType.Cleanse => who.Any(a => a.Effects.Any(e => !FxDef.IsBuff(e.Type))),
                    FxType.Strip => who.Any(a => a.Effects.Any(e => FxDef.IsBuff(e.Type))),
                    FxType.Shield => who.Any(a => a.Shield == null || a.Shield.Val < a.MaxHp * 0.05),
                    FxType.Tm or FxType.TmDrain or FxType.Pull => true,
                    FxType.Poison or FxType.Burn => who.Any(a => (a.Effects.FirstOrDefault(e => e.Type == f.Type)?.Stacks ?? 0) < MaxDotStacks),
                    _ => who.Any(a => !a.Has(f.Type)),
                };
                if (any) return true;
            }
            return false;
        }

        // Single targets: an enemy we can finish this turn, then the element we beat, then the weakest
        // (healer-first focus was tried and dropped: it reshuffled hero balance, PLAN step 97). Allies: whoever lacks the buff (or is lowest for heals).
        Unit PickTarget(Unit u, int skillIdx)
        {
            var sk = u.Template.Skills[skillIdx];
            var targets = ValidTargets(u, skillIdx);
            if (targets.Count == 0) return null;
            if (sk.Target == Target.Enemy)
            {
                double boost = SkillBoost(u.SkillLevel(skillIdx));
                double Est(Unit t) => HitBase(u, t, sk, 1, boost) * Math.Max(1, sk.Hits); // the same maths as Hit, without crits and spread
                bool Killable(Unit t) => sk.Mult > 0 && t.Hp + (t.Shield?.Val ?? 0) <= Est(t) * 0.95;
                var debuffs = sk.Fx.Where(f => f.To == FxTo.Target && !FxDef.IsBuff(f.Type)).Select(f => f.Type).ToList();
                return targets
                    .OrderByDescending(Killable)
                    .ThenByDescending(t => debuffs.Count > 0 && sk.Mult == 0 ? debuffs.Count(d => !t.Has(d)) : 0)
                    .ThenByDescending(t => ElementMultiplier(u.El, t.El))
                    .ThenBy(t => t.Hp / (double)t.MaxHp).First();
            }
            var buffs = sk.Fx.Where(f => f.To == FxTo.Target && FxDef.IsBuff(f.Type) && f.Type != FxType.Heal).Select(f => f.Type).ToList();
            bool heals = sk.Fx.Any(f => f.Type == FxType.Heal || f.Type == FxType.Regen);
            if (!heals && buffs.Count > 0)
                return targets.OrderByDescending(t => buffs.Count(b => !t.Has(b)))
                              .ThenByDescending(t => buffs.Contains(FxType.AtkUp) && t.Template.Role == Role.Attack)
                              .ThenBy(t => t.Hp / (double)t.MaxHp).First();
            return targets.OrderBy(t => t.Hp / (double)t.MaxHp).First();
        }

        public List<BattleEvent> Act(Unit u, int skillIdx, Unit chosen)
        {
            var ev = new List<BattleEvent>();
            var sk = u.Template.Skills[skillIdx];
            int slv = u.SkillLevel(skillIdx);
            u.Cds[skillIdx] = SkillCooldown(sk, slv);
#if !SB_STORE
            if (DevTools.Ready && u.Ally) u.Cds[skillIdx] = 0;   // Admin menu, only once unlocked
#endif
            _boost = SkillBoost(slv);
            ev.Add(new BattleEvent { Type = EvType.Skill, Unit = u, Skill = sk });
            var own = Living(Side(u, true)); var foes = Living(Side(u, false));
            List<Unit> targets;
            switch (sk.Target)
            {
                case Target.Enemy:
                    var valid = ValidTargets(u, skillIdx);
                    targets = new List<Unit> { valid.Contains(chosen) ? chosen : valid.FirstOrDefault() };
                    break;
                case Target.AllEnemies: targets = foes; break;
                case Target.Ally: targets = new List<Unit> { own.Contains(chosen) ? chosen : u }; break;
                case Target.AllAllies: targets = own; break;
                default: targets = new List<Unit> { u }; break;
            }
            targets = targets.Where(t => t != null).ToList();
            // Spread: remember the target's damage-over-time before it can die (death clears effects).
            var dots = sk.Spread ? targets.ToDictionary(t => t, t => t.Effects.Where(e => e.Type == FxType.Poison || e.Type == FxType.Burn).Select(e => new Effect { Type = e.Type, Turns = Math.Max(1, e.Turns), Stacks = e.Stacks }).ToList()) : null;
            // Finishing move (HeroDef.Finisher): on her own turn, any attack kills its first target outright, for good (Revive is burnt away first). Bosses and the
            // Titan are immune (the attack lands as usual); only a holder rolls, so nobody else's fights change.
            if (sk.Mult > 0 && u.Template.Finisher > 0 && u == _current && _rng.NextDouble() < u.Template.Finisher)
            {
                var t = targets.FirstOrDefault(x => x.Alive && x.Ally != u.Ally && !x.Boss && !x.Titan);
                if (t != null)
                {
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Source = u, Text = "Finished!", Finisher = true });
                    t.Effects.RemoveAll(e => e.Type == FxType.Revive);
                    ApplyDamage(t, t.Hp, u, ev, false, 1, true);
                }
            }
            if (sk.Mult > 0)
                foreach (var t in targets)
                    for (int h = 0; h < sk.Hits && t.Alive; h++)
                    {
                        Hit(u, t, sk, ev);
                        if (sk.Pierce && sk.Target == Target.Enemy) { var behind = Behind(t); if (behind != null) Hit(u, behind, sk, ev, 0.5); }
                    }
            if (sk.Execute > 0)
                foreach (var t in targets.Where(t => t.Alive && t.Ally != u.Ally && t.Hp < t.MaxHp * sk.Execute))
                {
                    if (t.Boss || t.Titan) { ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Immune" }); continue; }
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Executed" });
                    ApplyDamage(t, t.Hp, u, ev, false, 1, true);
                }
            if (sk.Spread)
                foreach (var t in targets.Where(t => !t.Alive && dots[t].Count > 0))
                {
                    var next = Behind(t);
                    if (next == null) continue;
                    foreach (var d in dots[t])
                    {
                        var have = next.Effects.FirstOrDefault(e => e.Type == d.Type);
                        if (next.Titan) d.Stacks = 1;
                        if (have != null) { have.Turns = Math.Max(have.Turns, d.Turns); have.Stacks = Math.Min(MaxDotStacks, Math.Max(have.Stacks, d.Stacks)); } else next.Effects.Add(d);
                    }
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = next, Text = "Spread!" });
                }
            // Counter: a unit with Counter strikes back at a single-target attacker with its basic skill
            // at half power (counter hits never trigger counters).
            if (sk.Mult > 0 && sk.Target == Target.Enemy && u.Alive)
                foreach (var t in targets.Where(t => t.Alive && t.Has(FxType.Counter) && t.Ally != u.Ally))
                {
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Counter!" });
                    var basic = t.Template.Skills[0];
                    if (basic.Mult > 0) Hit(t, u, basic, ev, 0.5);
                    if (!u.Alive) break;
                }
            // Wisp's Flare (HeroDef.Flare): a taunting holder's companion flares at a single-target attacker that hit it.
            if (sk.Mult > 0 && sk.Target == Target.Enemy && u.Alive)
                foreach (var t in targets.Where(t => t.Alive && t.Ally != u.Ally && t.Template.Flare > 0 && t.Has(FxType.Taunt)))
                {
                    if (_rng.NextDouble() > t.Template.Flare) continue;
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Flare!" });
                    ApplyFx(t, u, new FxDef { Type = FxType.AtkDown, Turns = 2 }, ev);
                }
            foreach (var f in sk.Fx)
            {
                var recips = f.To == FxTo.Self ? new List<Unit> { u } : f.To == FxTo.Allies ? Living(own) : f.To == FxTo.Enemies ? Living(foes) : targets.Where(t => t.Alive).ToList();
                foreach (var r in recips) ApplyFx(u, r, f, ev);
            }
            _boost = 1;
            return ev;
        }

        // The next living unit after `t` on its own side (the one "behind" it, for Pierce and Spread).
        Unit Behind(Unit t)
        {
            var side = (t.Ally ? Allies : Enemies).Where(x => x.Alive && x != t).ToList();
            if (side.Count == 0) return null;
            var all = t.Ally ? Allies : Enemies;
            int i = all.IndexOf(t);
            for (int k = 1; k <= all.Count; k++) { var c = all[(i + k) % all.Count]; if (c.Alive && c != t) return c; }
            return null;
        }

        // A hit's damage before crits and the ±5% spread (Hit, and the AI's kill estimate in PickTarget).
        double HitBase(Unit u, Unit t, SkillDef sk, double part, double boost)
        {
            double stat = sk.Scale == Scale.Def ? DefOf(u) : sk.Scale == Scale.Hp ? u.MaxHp : AtkOf(u);
            double dmg = stat * sk.Mult * part * boost * ElementMultiplier(u.El, t.El) * (650 / (650 + DefOf(t))) * DmgEnrage * PaceHere;
            if (sk.Rage > 0) dmg *= 1 + sk.Rage * (1 - u.Hp / (double)u.MaxHp); // grows with the attacker's lost HP
            if (sk.BurnBonus > 0) dmg *= 1 + sk.BurnBonus * BurnStacks(t);       // Heart of the Pyre: more per Burn stack on the target
            return dmg;
        }

        void Hit(Unit u, Unit t, SkillDef sk, List<BattleEvent> ev, double part = 1)
        {
            double em = ElementMultiplier(u.El, t.El);
            double dmg = HitBase(u, t, sk, part, _boost);
            bool crit = _rng.NextDouble() * 100 < (em >= 1 ? u.Crit : IsTitan ? 0 : u.Crit * 0.5); // half the crit rate on element disadvantage (not in the Titan fight: its damage rewards stay as they were)
            if (crit) dmg *= 1 + u.Cdmg / 100.0;
            dmg *= 0.95 + _rng.NextDouble() * 0.1;
            ApplyDamage(t, Math.Max(1, Js.RoundInt(dmg)), u, ev, crit, em, false);
            if (part >= 1) PuzzleOpens(u, t, ev);
            if (em > 1 && t.Alive) AddBreak(t, ev);
        }

        // Hell's Puzzle (Core/Relics.cs): the holder's first full hit of its own turn that leaves a boss or the Titan
        // standing (a hit that kills keeps the puzzle closed for the next boss). Not on counters (another unit's turn),
        // Pierce's half hit or damage over time. The bonus is its own hit: a shield absorbs it like any other, it never
        // crits or scales (enrage, element, pace), and on the Titan it counts toward the reward damage. Then the holder
        // pays 30% of its current HP straight from its health (shields don't take it), never the last point. No RNG.
        void PuzzleOpens(Unit u, Unit t, List<BattleEvent> ev)
        {
            if (!u.Puzzle || u.PuzzleSpent || u != _current || !u.Alive || !t.Alive || t.Ally == u.Ally || (!t.Boss && !t.Titan)) return;
            // On the Titan it opens on the holder's first two qualifying hits (owner decision 2026-12-01), the price only on the first.
            u.PuzzleOpened++;
            bool firstOpen = u.PuzzleOpened == 1;
            u.PuzzleSpent = !t.Titan || u.PuzzleOpened >= Relics.PuzzleTitanOpens;
            ev.Add(new BattleEvent { Type = EvType.Text, Unit = u, Source = t, Text = Relics.PuzzleName, Puzzle = PuzzleBeat.Open });
            int n = ev.Count;
            ApplyDamage(t, Relics.PuzzleBonus(t), u, ev, false, 1, false);
            for (int i = n; i < ev.Count; i++) if (ev[i].Type == EvType.Damage && ev[i].Unit == t) { ev[i].Puzzle = PuzzleBeat.Crush; break; }
            if (!firstOpen) return;
            int price = Relics.PuzzlePrice(u.Hp);
            u.Hp -= price;
            ev.Add(new BattleEvent { Type = EvType.Damage, Unit = u, Amount = price, Puzzle = PuzzleBeat.Price });
        }

        public static int BurnStacks(Unit t) { foreach (var e in t.Effects) if (e.Type == FxType.Burn) return Math.Max(1, e.Stacks); return 0; }

        void AddBreak(Unit t, List<BattleEvent> ev)
        {
            if (t.Titan || t.BreakGuard > 0 || t.Has(FxType.Broken)) return;
            t.Break += BreakPerHit * (t.Boss ? BreakBossShare : 1);
            if (t.Break < 100) return;
            t.Break = 0; t.BreakGuard = BreakGuardTurns; // counts down on its own acted turns after the lost one
            // Broken on its own turn (by a Counter hit): Fresh, so this turn's EndTurn doesn't use it up.
            t.Effects.Add(new Effect { Type = FxType.Broken, Turns = 1, Fresh = t == _current });
            ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Break!" });
            ev.Add(new BattleEvent { Type = EvType.Status, Unit = t, Fx = FxType.Broken });
        }

        void ApplyDamage(Unit t, int dmg, Unit src, List<BattleEvent> ev, bool crit, double em, bool dot)
        {
#if !SB_STORE
            // Tester builds only, and only once unlocked (Core/DevTools.cs): both are off otherwise, so no real or simulated battle changes.
            if (DevTools.God && t.Ally) return;
            if (DevTools.OneHit && !t.Ally) dmg = t.Hp + t.MaxHp;
#endif
            int remaining = dmg;
            var shield = t.Shield;
            if (shield != null && !dot)
            {
                int absorbed = Math.Min(shield.Val, remaining);
                shield.Val -= absorbed; remaining -= absorbed;
                if (absorbed > 0) ev.Add(new BattleEvent { Type = EvType.Absorb, Unit = t, Amount = absorbed });
                if (shield.Val <= 0) t.Effects.Remove(shield);
            }
            t.Hp -= remaining;
            if (src != null) src.DmgDealt += dmg;
            if (IsTitan && t.Titan) TitanDamage += dmg;
            ev.Add(new BattleEvent { Type = EvType.Damage, Unit = t, Source = src, Amount = remaining, Crit = crit, Elem = em, Dot = dot });
            if (t.Hp <= 0)
            {
                // Revive: a unit holding it comes back at its share of max HP instead of falling (used up).
                var rv = t.Titan ? null : t.Effects.FirstOrDefault(e => e.Type == FxType.Revive);
                if (rv != null)
                {
                    t.Effects.Remove(rv);
                    t.Hp = Math.Max(1, Js.RoundInt(t.MaxHp * rv.Val / 100.0));
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = t, Text = "Revived!" });
                    ev.Add(new BattleEvent { Type = EvType.Heal, Unit = t, Amount = t.Hp });
                    return;
                }
                t.Hp = 0; t.Alive = false; LeaveForm(t, null); t.Effects.Clear(); t.Break = 0;   // a fallen two-form hero is back in form 1
                ev.Add(new BattleEvent { Type = EvType.Death, Unit = t });
                // Last Light (HeroDef.FallHeal): living allies of the fallen unit with the passive heal their side.
                var side = Allies.Contains(t) ? Allies : Enemies;
                foreach (var healer in side.Where(s => s.Alive && s.Template.FallHeal > 0).ToList())
                {
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = healer, Text = "Last Light" });
                    foreach (var a in side.Where(s => s.Alive)) HealUnit(a, a.MaxHp * healer.Template.FallHeal, ev, healer);
                }
            }
        }

        // src: who healed (the results screen's Healing column); Regen counts for the unit itself.
        void HealUnit(Unit t, double amount, List<BattleEvent> ev, Unit src)
        {
            if (!t.Alive) return;
            amount *= HealEnrage * PaceHere; // healing keeps pace with damage, so sustain kits keep their share
            int amt = Js.RoundInt(Math.Min(amount, t.MaxHp - t.Hp));
            t.Hp += amt;
            if (amt > 0) ev.Add(new BattleEvent { Type = EvType.Heal, Unit = t, Source = src, Amount = amt });
        }

        // The floating Turn Meter text says how much (step 138: build 299 showed a bare "Turn Meter -" on the owner's phone).
        // Every effect word carries its value (UI_STANDARD.md 4): how much turn meter a Pull took, how many effects went.
        public static string PullText(double share) => $"Pulled: Turn Meter -{Math.Round(share * 100):0}%";
        public static string CountText(int n, string what, string verb) => $"{n} {what}{(n == 1 ? "" : "s")} {verb}";
        public static string TmText(double val, bool gain) => $"Turn Meter {(gain ? "+" : "-")}{Math.Round(val * 100):0}%";

        void ApplyFx(Unit u, Unit r, FxDef f, List<BattleEvent> ev)
        {
            if (f.Chance >= 0 && _rng.NextDouble() > f.Chance) return;
            // The Titan ignores every control effect: Stun, TmDrain, Pull (step 141, L082) and Slow (owner decision 2026-12-01:
            // Hell's Puzzle is the only exception that works on it).
            if (r.Titan && (f.Type == FxType.Stun || f.Type == FxType.TmDrain || f.Type == FxType.Pull || f.Type == FxType.Slow)) { ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = "Immune" }); return; }
            switch (f.Type)
            {
                case FxType.Heal: HealUnit(r, r.MaxHp * f.Pct * _boost, ev, u); return;
                case FxType.Tm: r.Tm += TmFull * f.Val; ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = TmText(f.Val, true) }); return;
                case FxType.TmDrain: r.Tm = Math.Max(0, r.Tm - TmFull * f.Val); ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = TmText(f.Val, false) }); return;
                case FxType.Pull:
                {
                    // Pull: take turn meter from the target and give it to the attacker.
                    double taken = Math.Min(r.Tm, TmFull * f.Val);
                    r.Tm -= taken; u.Tm += taken;
                    ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = PullText(taken / TmFull) });
                    return;
                }
                case FxType.Form: EnterForm(r, f.Turns, ev); return;   // a two-form hero switches (only ever on itself: FxTo.Self)
                case FxType.Cleanse:
                    { int n = r.Effects.RemoveAll(e => !FxDef.IsBuff(e.Type) && e.Type != FxType.Form); if (n > 0) ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = CountText(n, "debuff", "cleansed") }); }
                    return;
                case FxType.Strip:
                    { int n = r.Effects.RemoveAll(e => FxDef.IsBuff(e.Type)); if (n > 0) ev.Add(new BattleEvent { Type = EvType.Text, Unit = r, Text = CountText(n, "buff", "removed") }); }
                    return;
            }
            bool self = r == u;
            var existing = r.Effects.FirstOrDefault(e => e.Type == f.Type);
            if (f.Type == FxType.Shield)
            {
                int val = Js.RoundInt(u.MaxHp * f.Pct * ShieldScale * HealEnrage * PaceHere);
                if (val <= 0) return; // late enrage: nothing left to shield with (no empty Shield icon)
                if (existing != null) { existing.Val = Math.Max(existing.Val, val); existing.Turns = 2; }
                else r.Effects.Add(new Effect { Type = FxType.Shield, Val = val, Turns = 2, Fresh = self });
            }
            else if (existing != null) { existing.Turns = Math.Max(existing.Turns, f.Turns); if (self) existing.Fresh = true; if ((f.Type == FxType.Poison || f.Type == FxType.Burn) && !r.Titan) existing.Stacks = Math.Min(MaxDotStacks, existing.Stacks + 1); /* the Titan never stacks: a re-apply only refreshes */ if (f.Type == FxType.Revive) existing.Val = Math.Max(existing.Val, Js.RoundInt(f.Pct * 100)); }
            else r.Effects.Add(new Effect { Type = f.Type, Turns = Math.Max(1, f.Turns), Fresh = self, Val = f.Type == FxType.Revive ? Js.RoundInt(f.Pct * 100) : 0 });
            ev.Add(new BattleEvent { Type = EvType.Status, Unit = r, Source = u, Fx = f.Type });
        }

        // Run to completion with AI on both sides (auto battle, tests, simulations).
        public BattleResult RunAuto(int maxTurns = 3000)
        {
            for (int n = 0; !Over && n < maxTurns; n++)
            {
                var u = NextActor();
                if (u == null) break; // nobody can act (no living units, or no speed): stop instead of crashing
                var (_, skip) = BeginTurn(u);
                if (!skip) { var c = AiChoose(u); Act(u, c.skill, c.target); }
                EndTurn(u, out _);
            }
            return Result;
        }
    }
}
