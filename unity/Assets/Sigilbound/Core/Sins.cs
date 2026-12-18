// The Deadly Sins series (docs/sigilbound/art/DEADLY_SINS.md): seven champions, one per sin, Envy first (owner 2026-12-13:
// Legendary). A Sin is defined here, OUTSIDE GameData.Heroes, until its model ships: it is not in the summon pool, the
// Codex, saves, enemy pools or LiveOps banners (GameData.Hero("envy") is null), so the game cannot show a hero with no
// model. When the model passes the owner's GO, the row moves into GameData.Heroes (append, never reorder), gets its Looks,
// ROSTER.md line and HeroUlts/HeroActions rows, and Unreleased drops it. Tests~/SinsTests keep the kit inside the
// Legendary balance band (RosterTests.WinRate against the classic Legendaries of its role) in the meantime.
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public static class Sins
    {
        // Envy, the Covetous Crown: a masked knight-queen who takes what others have. Element Sin (owner 2026-12-13: the
        // series' own element; her emerald is her sin colour, the element's is raspberry). Attack role, scythe in the right hand, hand mirror in the left.
        // Her theme in numbers: she strips buffs and keeps the strength for herself; her ultimate reaps the whole line twice.
        public static readonly HeroDef Envy = new HeroDef
        {
            Id = "envy", Name = "Envy, the Covetous Crown", Rarity = Rarity.Legendary, Element = Element.Sin, Role = Role.Attack,
            Skills = new[]
            {
                // Basic: a short reaping cut; a chance to tear one buff away.
                new SkillDef { Name = "Grasping Reap", Target = Target.Enemy, Mult = 1.2, Cooldown = 0,
                    Fx = new[] { new FxDef { Type = FxType.Strip, Chance = 0.3 } } },
                // Skill: the hand mirror shows the target what it lost; Envy takes the strength (ATK Up on herself).
                new SkillDef { Name = "Mirror of Want", Target = Target.Enemy, Mult = 2.0, Cooldown = 3,
                    Fx = new[] { new FxDef { Type = FxType.Strip }, new FxDef { Type = FxType.AtkUp, Turns = 2, To = FxTo.Self } } },
                // Ultimate: the 45-frame Covetous Reaping (CovetousReaping below): the sweep and the slam are its two hits.
                new SkillDef { Name = "Covetous Reaping", Target = Target.AllEnemies, Mult = 0.55, Cooldown = 4, Hits = 2,
                    Fx = new[] { new FxDef { Type = FxType.DefDown, Turns = 2, Chance = 0.5 }, new FxDef { Type = FxType.TmDrain, Val = 0.15 } } },
            },
        };

        public static readonly HeroDef[] Unreleased = { Envy };
        // Release order (owner 2026-12-17, Q8): all seven Legendary, one per release.
        public static readonly string[] Series = { "envy", "wrath", "pride", "greed", "lust", "gluttony", "sloth" };
        public static HeroDef Of(string id) => Unreleased.FirstOrDefault(h => h.Id == id);

        // ---- Action set (the owner's 45-frame sheet in our format) ----
        // One beat of a move: frames are 1-based at the move's Fps, inclusive. Contact = the frame damage lands (0 = none).
        public sealed class Beat { public string Name; public int First, Last, Contact; public string Body, Cape, Fx; }

        public sealed class Move
        {
            public string Clip; public int Fps, Frames; public bool Travels; public Beat[] Beats;
            public double Seconds => Frames / (double)Fps;
            // Seconds between this move's hits. The battle spaces every multi-hit by Impact.MultiHitGap (0.26 s) today, so a move
            // whose gap differs needs the per-clip gap of model plan M7 before it ships (SinsTests reports it).
            public double HitGap => Contacts.Count() < 2 ? 0 : TimeOf(Contacts.ElementAt(1)) - TimeOf(Contacts.First());
            // Time of a frame's start, in seconds and normalized (the clip's impact event, HeroUlts.Impact style).
            public double TimeOf(int frame) => (frame - 1) / (double)Fps;
            public double NormOf(int frame) => TimeOf(frame) / Seconds;
            public IEnumerable<int> Contacts => Beats.Where(b => b.Contact > 0).Select(b => b.Contact);
        }

        // Covetous Reaping, from envy_character_bible.md section 3 and envy_attack_stages_covetous_reaping.png.
        // The sheet's frame ranges are kept (45 frames at 30 fps = 1.50 s); its seconds (0.15/0.35/0.55 = 1.05 s) do not
        // match its own frames and are not used (owner question Q4). Contacts: the sweep at frame 20 (0.633 s) and the slam
        // at frame 33 (1.067 s), 0.43 s apart; the battle's multi-hit gap is Impact.MultiHitGap (0.26 s), so the second hit
        // needs a per-clip gap or a retime (model plan, step M7).
        public static readonly Move CovetousReaping = new Move
        {
            Clip = "Sig_Envy_Reaping", Fps = 30, Frames = 45, Travels = true,
            Beats = new[]
            {
                new Beat { Name = "Covetous Dash", First = 1, Last = 12,
                    Body = "low forward lunge, scythe high in both hands with the blade raised behind her head, hand mirror on the belt hook",
                    Cape = "pulled straight back by the run (spring drag, no extra script)",
                    Fx = "spectral hands claw out of the ground in her wake; green dust" },
                new Beat { Name = "Sweeping Cleave", First = 13, Last = 28, Contact = 20,
                    Body = "wide horizontal arc, right to left, weight onto the front foot, hips turn 70 degrees",
                    Cape = "swings out wide with the turn, hem settles by frame 28",
                    Fx = "emerald arc trail, shattering mirror shards, spectral arms extend the reach" },
                new Beat { Name = "Shatter Impact", First = 29, Last = 45, Contact = 33,
                    Body = "scythe rises over the right shoulder and slams blade-first into the ground; recovery to ready from frame 38",
                    Cape = "drops and settles over the legs (never through them)",
                    Fx = "ground cracks, emerald crystal spikes, rising spectral hands (soul harvest)" },
            },
        };

        // Her own clips (Legendary tier of the action-set standard: own attack, skill, ultimate, victory and idle flourish).
        // Names follow HeroActions (Sig_<Hero>_<Move>); the row goes into HeroActions.Table when that lands on main and her
        // model ships. Planned contact times (normalized) are targets for make_hero_clips.py; AnimStandardTests re-measures.
        public static readonly Dictionary<string, string> EnvyClips = new Dictionary<string, string>
        {
            ["Idle"] = "Sig_Envy_Idle",          // scythe grounded in the right hand, mirror held low, head tilted toward it
            ["Strike"] = "Sig_Envy_Reap",        // Grasping Reap: a one-handed pulling reap (0.80 s, contact 0.40 = 0.32 s)
            ["Cast"] = "Sig_Envy_MirrorOfWant",  // Mirror of Want: mirror raised at the target, a green pull back to her (release 0.45)
            ["Ult"] = "Sig_Envy_Reaping",        // Covetous Reaping (CovetousReaping above)
            ["Win"] = "Sig_Envy_Win",            // takes off the crown, looks at it in the mirror, puts it back on
            ["Flourish"] = "Sig_Envy_Flourish",  // turns the hand mirror; the halo shards tick round
        };
        public const double EnvyStrikeImpact = 0.40, EnvyStrikeSeconds = 0.80;
    }
}
