// Hero action sets by rarity (owner rule 2026-12-05: "common can share most action sequences, as the rarity goes up the
// more unique and dynamic the actions should be"; standard: docs/sigilbound/standards/ACTION_SETS.md).
// Common heroes keep their weapon family's shared set (AnimStyle.Hd). A hero listed here plays its own clips instead,
// hand-authored by unity/Tools~/blenderforge/make_hero_clips.py into models/ubc_anims.glb (named Sig_<hero>_<move>):
//   Mythical  - every move its own, plus form showpieces (a transformation clip and a second set for form 2);
//   Legendary - its own attack, skill, ultimate (HeroUlts.Table), victory and idle flourish, timed to the effects;
//   Epic      - its own attack and ultimate;
//   Rare      - a signature touch (a flourish or a stance layer).
// Melee strikes need a measured contact (Impact.ClipImpact), melee ultimates an impact time (HeroUlts.Impact); both are
// re-measured from the clip file by Tests~/AnimStandardTests.
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public sealed class ActionSet
    {
        // Any field left null keeps the shared clip. Cast = the hero's enemy-targeted non-melee skill (a caster's attack,
        // an area skill); Support = an ally-targeted skill. Flourish = the idle flourish (hero page and victory lineups).
        public string Idle, Ready, Cast, Support, Win, Flourish;
        public string[] Strike;
        // A hero's own copies of the shared move and reaction clips, where a prop needs a held arm through them (built for
        // a falcon on the fist; blenderforge falconer_layer): Run and Walk replace the move clips (aliases "Run"/"Run_Back", "Walk_Loop"); Hit and BigHit the reactions.
        public string Run, Walk; public string[] Hit, BigHit;
        // Defeat replaces the held PvP-loss pose (AnimStyle.Defeat), for a held prop the shared slump buries in the floor.
        public string Defeat;
        // Block replaces the shared guard (Punch_Enter: fists at the chin, so a held spear or blade runs through the neck).
        public string Block;
        public float WinSpeed = 1f; public bool WinHold = true;
        // A two-form hero's second set (form 2). Its null fields fall back to form 1's set, then to the shared clips.
        public ActionSet Form2;
        // Played once when the hero changes form (CharacterView.FollowForm).
        public string Transform;
        // A model fix, not a tier upgrade: a hero whose model cannot wear the shared clips (any rarity, Commons included)
        // gets only the clips it needs, like the gown overrides in AnimStyle.HdOverrides.
        public bool ModelFix;
        public IEnumerable<string> Clips()
        {
            foreach (var c in new[] { Idle, Ready, Cast, Support, Win, Flourish, Transform, Run, Walk, Defeat, Block }) if (c != null) yield return c;
            foreach (var arr in new[] { Strike, Hit, BigHit }) if (arr != null) foreach (var c in arr) yield return c;
            if (Form2 != null) foreach (var c in Form2.Clips()) yield return c;
        }
    }

    public static class HeroActions
    {
        public static readonly Dictionary<string, ActionSet> Table = new Dictionary<string, ActionSet>
        {
            // Mythical. Form 1, Orchard Warden: the pomegranate. Form 2, Ember Queen: the seed-blade, a low predator stance.
            ["ashmira"] = new ActionSet
            {
                Idle = "Sig_Ashmira_WardenIdle", Ready = "Sig_Ashmira_WardenIdle", Cast = "Sig_Ashmira_SeedToss", Support = "Sig_Ashmira_Grace", Win = "Sig_Ashmira_Win", Flourish = "Sig_Ashmira_Flourish",
                Transform = "Sig_Ashmira_Ignite",
                Form2 = new ActionSet { Idle = "Sig_Ashmira_QueenIdle", Ready = "Sig_Ashmira_QueenIdle", Strike = new[] { "Sig_Ashmira_SeedBlade", "Sig_Ashmira_RisingCut" }, Cast = "Sig_Ashmira_Blaze" },
            },
            // Legendary batch 1.
            ["zephyrine"] = new ActionSet { Idle = "Sig_Zephyrine_Idle", Ready = "Sig_Zephyrine_Idle", Strike = new[] { "Sig_Zephyrine_WindEdge", "Sig_Zephyrine_TwinCut" }, Cast = "Sig_Zephyrine_GaleDance", Win = "Sig_Zephyrine_Win", Flourish = "Sig_Zephyrine_Flourish",
                Run = "Sig_Zephyrine_Run" },   // the shared jog pumps a blade past her face (her rebuild, side cameras)
            ["seraphine"] = new ActionSet { Idle = "Sig_Seraphine_Idle", Ready = "Sig_Seraphine_Idle", Cast = "Sig_Seraphine_BellToll", Support = "Sig_Seraphine_SeventhBell", Win = "Sig_Seraphine_Win", Flourish = "Sig_Seraphine_Flourish" },
            ["stormbearer"] = new ActionSet { Idle = "Sig_Stormbearer_Idle", Ready = "Sig_Stormbearer_Idle", Strike = new[] { "Sig_Stormbearer_GaleBash", "Sig_Stormbearer_StormThrust" }, Block = "Sig_Stormbearer_Block", Support = "Sig_Stormbearer_Aegis", Win = "Sig_Stormbearer_Win", Flourish = "Sig_Stormbearer_Flourish" },
            ["ilsabet"] = new ActionSet { Idle = "Sig_Ilsabet_Idle", Ready = "Sig_Ilsabet_Idle", Strike = new[] { "Sig_Ilsabet_CometLash", "Sig_Ilsabet_Backswing" }, Cast = "Sig_Ilsabet_MeteorRing", Win = "Sig_Ilsabet_Win", Flourish = "Sig_Ilsabet_Flourish" },
            // her rebuilt staff (regen-a) is rigid on the hand: the shared walk, hits and defeat lay it level or bury it, so she
            // moves, flinches and falls with her own clips (staff upright throughout, gown-safe)
            ["kaelith"] = new ActionSet { Idle = "Sig_Kaelith_Idle", Ready = "Sig_Kaelith_Idle", Strike = new[] { "Sig_Kaelith_DuskReach" }, Cast = "Sig_Kaelith_ShadowOrb", Support = "Sig_Kaelith_Regalia", Win = "Sig_Kaelith_Win", Flourish = "Sig_Kaelith_Flourish",
                Run = "Sig_Kaelith_Glide", Walk = "Sig_Kaelith_Glide", Hit = new[] { "Sig_Kaelith_Hit" }, BigHit = new[] { "Sig_Kaelith_BigHit" }, Defeat = "Sig_Kaelith_Defeat" },
            // Model fixes (any rarity). Kettle (Common): on remodel-b's model the shared hunched idle hid his face under his
            // tall hat and the reverse-grip guard and slash put a hook behind his head and the shafts in his sleeves.
            ["kettle"] = new ActionSet { ModelFix = true, Idle = "Sig_Kettle_Idle", Ready = "Sig_Kettle_Idle", Strike = new[] { "Sig_Kettle_HookSlash" } },
            // Rare signature touches. Wynn: an archer with a falcon on his left shoulder (rebuilt model, regen-a): an easy
            // archer's idle with a look to his bird (idle and ready), his own draw-and-loose shot, his own victory.
            // NOT YET ON: these clips (Sig_Wynn_Idle/Loose/Win, already in the clip file) are built for his rebuilt model (bow in the
            // right hand, falcon on the left shoulder; regen-a). The model on main holds no bow in the right hand, so the row goes in
            // with his rebuilt model:
            // ["wynn"] = new ActionSet { Idle = "Sig_Wynn_Idle", Ready = "Sig_Wynn_Idle", Strike = new[] { "Sig_Wynn_Loose" }, Cast = "Sig_Wynn_Loose", Win = "Sig_Wynn_Win" },
        };

        // Clips in the clip file whose hero row is not on yet (built for a model still in review): listed so the clip file,
        // AnimStyle.HdClips and the credits agree. Wynn's go on with his rebuilt model (see the commented row above).
        public static readonly string[] Pending = { "Sig_Wynn_Idle", "Sig_Wynn_Loose", "Sig_Wynn_Win" };

        public static ActionSet For(string heroId) => heroId != null && Table.TryGetValue(heroId, out var s) ? s : null;

        // Every hand-authored hero clip: the action sets plus the signature ultimates named Sig_* (HeroUlts.Table, FormUlt).
        public static IEnumerable<string> AllClips() =>
            Table.Values.SelectMany(s => s.Clips()).Concat(Pending)
                .Concat(HeroUlts.Table.Values.Where(c => c.StartsWith("Sig_")))
                .Concat(GameData.Heroes.Where(h => h.FormUlt != null && h.FormUlt.StartsWith("Sig_")).Select(h => h.FormUlt))
                .Distinct();

        // Which form's props a clip is seen with (the clip tour and review renders): 2 for a two-form hero's form 2 clips, its
        // form 2 ultimate and its transformation, else 1.
        public static int FormOf(string heroId, string clip)
        {
            var s = For(heroId); if (s == null || clip == null) return 1;
            if (s.Form2 != null && s.Form2.Clips().Contains(clip)) return 2;
            if (clip == s.Transform) return 2;
            var h = GameData.Heroes.FirstOrDefault(x => x.Id == heroId);
            return h != null && h.FormUlt == clip ? 2 : 1;
        }

        // Lays a hero's own set over the shared style (form 2 falls back to form 1's fields).
        public static void Apply(AnimStyle st, string heroId, int form)
        {
            var s = For(heroId); if (s == null) return;
            void Lay(ActionSet a)
            {
                if (a == null) return;
                if (a.Idle != null) { if (st.Ready == st.Idle || st.Ready == null) st.Ready = a.Ready ?? a.Idle; st.Idle = a.Idle; st.Fidget = new[] { a.Idle }; }   // the shared talking idle waves a held weapon over the face
                if (a.Ready != null) st.Ready = a.Ready;
                if (a.Strike != null) st.Strike = a.Strike;
                if (a.Cast != null) st.Cast = a.Cast;
                if (a.Support != null) st.Support = a.Support;
                if (a.Win != null) { st.Win = a.Win; st.WinSpeed = a.WinSpeed; st.WinHold = a.WinHold; }
                if (a.Flourish != null) st.Flourish = a.Flourish;
                if (a.Hit != null) st.Hit = a.Hit;
                if (a.BigHit != null) st.BigHit = a.BigHit;
                if (a.Block != null) st.Block = a.Block;
                if (a.Defeat != null) { st.Defeat = a.Defeat; st.DefeatSpeed = 1f; }
            }
            Lay(s);
            if (form == 2) Lay(s.Form2);
        }
    }
}
