// Hero action sets by rarity (owner rule 2026-12-05: "common can share most action sequences, as the rarity goes up the
// more unique and dynamic the actions should be"; standard: docs/sigilbound/standards/ACTION_SETS.md in PR #168, not merged yet).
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
        // Death replaces the shared death clips (AnimStyle.Death), for a held prop the shared fall swings over the face (Ilsabet's flail).
        public string Death;
        // Ult replaces the shared fallback ultimate cast (AnimStyle.Ult, Spell_Simple_Shoot), which hangs a held flail arm straight down.
        public string Ult;
        // Block replaces the shared guard (Punch_Enter: fists at the chin, so a held spear or blade runs through the neck).
        public string Block;
        // Stun replaces the shared dazed crouch (Crouch_Idle_Loop: HeroModel.Stunned and the leap's crouch), for a long coat the crouch
        // pushes out over the heels (Ambrose); played under that name through HdAliasesFor.
        public string Stun;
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
            foreach (var c in new[] { Idle, Ready, Cast, Support, Win, Flourish, Transform, Run, Walk, Defeat, Death, Ult, Block, Stun }) if (c != null) yield return c;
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
            // Legendary. Ilsabet Cometheart (rebuilt from her portrait, regen-a 2026-12-11; owner-approved in build 48860433320):
            // her comet flail's own strikes, cast, ultimate (HeroUlts.Table), victory and idle flourish.
            ["ilsabet"] = new ActionSet { Idle = "Sig_Ilsabet_Idle", Ready = "Sig_Ilsabet_Idle", Strike = new[] { "Sig_Ilsabet_CometLash", "Sig_Ilsabet_Backswing" }, Cast = "Sig_Ilsabet_MeteorRing", Win = "Sig_Ilsabet_Win", Flourish = "Sig_Ilsabet_Flourish",
                // her flail held in its guard through the shared walk, run, hits, defeat and death (make_hero_clips ils_layer; the shared arm swing put the ball between her knees)
                Walk = "Sig_Ilsabet_Walk", Run = "Sig_Ilsabet_Run", Hit = new[] { "Sig_Ilsabet_Hit" }, BigHit = new[] { "Sig_Ilsabet_BigHit", "Sig_Ilsabet_HitHead" }, Defeat = "Sig_Ilsabet_Defeat", Death = "Sig_Ilsabet_Death",
                Support = "Sig_Ilsabet_Support", Ult = "Sig_Ilsabet_Shoot" },
            // Legendary. The four below play the moves first built for PR #168, re-made on their present models (make_hero_clips.py).
            // Zephyrine, two blades: a lunging cut and a crossing pair, a spinning gale, ThousandWinds as her ultimate; her own run
            // trails both blades behind her (the shared jog pumps a blade past her face).
            ["zephyrine"] = new ActionSet { Idle = "Sig_Zephyrine_Idle", Ready = "Sig_Zephyrine_Idle", Strike = new[] { "Sig_Zephyrine_WindEdge", "Sig_Zephyrine_TwinCut" }, Cast = "Sig_Zephyrine_GaleDance", Win = "Sig_Zephyrine_Win", Flourish = "Sig_Zephyrine_Flourish",
                Run = "Sig_Zephyrine_Run" },
            // Seraphine, the bell: every move rings it; her feet stay inside the gown.
            ["seraphine"] = new ActionSet { Idle = "Sig_Seraphine_Idle", Ready = "Sig_Seraphine_Idle", Cast = "Sig_Seraphine_BellToll", Support = "Sig_Seraphine_SeventhBell", Win = "Sig_Seraphine_Win", Flourish = "Sig_Seraphine_Flourish" },
            // Stormbearer, spear and round shield: a shield bash, then the spear; his guard keeps the spear clear of his neck.
            ["stormbearer"] = new ActionSet { Idle = "Sig_Stormbearer_Idle", Ready = "Sig_Stormbearer_Idle", Strike = new[] { "Sig_Stormbearer_GaleBash", "Sig_Stormbearer_StormThrust" }, Block = "Sig_Stormbearer_Block", Support = "Sig_Stormbearer_Aegis", Win = "Sig_Stormbearer_Win", Flourish = "Sig_Stormbearer_Flourish" },
            // Kaelith, a long staff rigid in her hand: she glides, flinches and yields with it upright (the shared clips lay it level or
            // bury it), always inside her gown.
            ["kaelith"] = new ActionSet { Idle = "Sig_Kaelith_Idle", Ready = "Sig_Kaelith_Idle", Strike = new[] { "Sig_Kaelith_DuskReach" }, Cast = "Sig_Kaelith_ShadowOrb", Support = "Sig_Kaelith_Regalia", Win = "Sig_Kaelith_Win", Flourish = "Sig_Kaelith_Flourish",
                Run = "Sig_Kaelith_Glide", Walk = "Sig_Kaelith_Glide", Hit = new[] { "Sig_Kaelith_Hit" }, BigHit = new[] { "Sig_Kaelith_BigHit" }, Defeat = "Sig_Kaelith_Defeat" },
            // The second four Legendaries (free calendar heroes and first rate-ups).
            // Ulfgar, long axe and round shield: a shield bash, then the axe; he beats axe on shield to hold the line, and leaps into Avalanche.
            ["ulfgar"] = new ActionSet { Idle = "Sig_Ulfgar_Idle", Ready = "Sig_Ulfgar_Idle", Strike = new[] { "Sig_Ulfgar_WallBash", "Sig_Ulfgar_AxeHew" }, Support = "Sig_Ulfgar_HoldLine", Win = "Sig_Ulfgar_Win", Flourish = "Sig_Ulfgar_Flourish" },
            // Azura, a star-headed spear: long thrusts and one full turn, in short steps under a calf-length skirt.
            ["azura"] = new ActionSet { Idle = "Sig_Azura_Idle", Ready = "Sig_Azura_Idle", Strike = new[] { "Sig_Azura_StarThrust" }, Cast = "Sig_Azura_TidalCrash", Win = "Sig_Azura_Win", Flourish = "Sig_Azura_Flourish" },
            // Vaelith, a burning sword and wings: a falling cut and the cut back out, and fire called down twice.
            ["vaelith"] = new ActionSet { Idle = "Sig_Vaelith_Idle", Ready = "Sig_Vaelith_Idle", Strike = new[] { "Sig_Vaelith_PyreBrand", "Sig_Vaelith_Ashwake" }, Cast = "Sig_Vaelith_CinderRain", Win = "Sig_Vaelith_Win", Flourish = "Sig_Vaelith_Flourish" },
            // Solenne, a long sun hammer: the swing is all back and arms; her feet stay under the gown.
            ["solenne"] = new ActionSet { Idle = "Sig_Solenne_Idle", Ready = "Sig_Solenne_Idle", Strike = new[] { "Sig_Solenne_SunHammer" }, Support = "Sig_Solenne_DawnVigil", Win = "Sig_Solenne_Win", Flourish = "Sig_Solenne_Flourish" },
            // The third group. Nocturne, a great hooked blade trailed behind him: two cuts and a low full turn.
            ["nocturne"] = new ActionSet { Idle = "Sig_Nocturne_Idle", Ready = "Sig_Nocturne_Idle", Strike = new[] { "Sig_Nocturne_NightEdge", "Sig_Nocturne_Reap" }, Cast = "Sig_Nocturne_EclipseStrike", Win = "Sig_Nocturne_Win", Flourish = "Sig_Nocturne_Flourish" },
            // Aelira, a great conch: every move is a swell, her feet under the gown.
            ["aelira"] = new ActionSet { Idle = "Sig_Aelira_Idle", Ready = "Sig_Aelira_Idle", Cast = "Sig_Aelira_TidalGrace", Support = "Sig_Aelira_QueensTide", Win = "Sig_Aelira_Win", Flourish = "Sig_Aelira_Flourish" },
            // Morwenna, a dark orb in her left hand: still until she reaches out.
            ["morwenna"] = new ActionSet { Idle = "Sig_Morwenna_Idle", Ready = "Sig_Morwenna_Idle", Cast = "Sig_Morwenna_AbyssalTouch", Win = "Sig_Morwenna_Win", Flourish = "Sig_Morwenna_Flourish" },
            // The fourth group. Three shield bearers who stand apart: Pyrrhus strikes as on an anvil, Leofric gives and comes back like the tide, Aldric's every move has an echo.
            ["pyrrhus"] = new ActionSet { Idle = "Sig_Pyrrhus_Idle", Ready = "Sig_Pyrrhus_Idle", Strike = new[] { "Sig_Pyrrhus_SunderBash", "Sig_Pyrrhus_AnvilFall" }, Support = "Sig_Pyrrhus_FlameBulwark", Win = "Sig_Pyrrhus_Win", Flourish = "Sig_Pyrrhus_Flourish" },
            ["leofric"] = new ActionSet { Idle = "Sig_Leofric_Idle", Ready = "Sig_Leofric_Idle", Strike = new[] { "Sig_Leofric_TideThrust", "Sig_Leofric_FlukeSlam" }, Support = "Sig_Leofric_SeaWall", Win = "Sig_Leofric_Win", Flourish = "Sig_Leofric_Flourish" },
            ["aldric"] = new ActionSet { Idle = "Sig_Aldric_Idle", Ready = "Sig_Aldric_Idle", Strike = new[] { "Sig_Aldric_TwinStrike", "Sig_Aldric_SecondCut" }, Support = "Sig_Aldric_SecondShadow", Win = "Sig_Aldric_Win", Flourish = "Sig_Aldric_Flourish" },
            // Ondessa, a wisp-lit staff: her hands move as if through water.
            ["ondessa"] = new ActionSet { Idle = "Sig_Ondessa_Idle", Ready = "Sig_Ondessa_Idle", Cast = "Sig_Ondessa_MireGrasp", Support = "Sig_Ondessa_WispRing", Win = "Sig_Ondessa_Win", Flourish = "Sig_Ondessa_Flourish" },
            // The fifth group. Obrecht, a hearth of stone: slow to start, very hard to stop. Nyssa, two daggers and moth wings: low, quick, gone. Wick, the lamplighter: easy on his feet, the lamp kept upright.
            ["obrecht"] = new ActionSet { Idle = "Sig_Obrecht_Idle", Ready = "Sig_Obrecht_Idle", Strike = new[] { "Sig_Obrecht_PokerSlam", "Sig_Obrecht_RakeOut" }, Support = "Sig_Obrecht_Hearthguard", Win = "Sig_Obrecht_Win", Flourish = "Sig_Obrecht_Flourish" },
            ["nyssa"] = new ActionSet { Idle = "Sig_Nyssa_Idle", Ready = "Sig_Nyssa_Idle", Strike = new[] { "Sig_Nyssa_DuskSlash", "Sig_Nyssa_WingCut" }, Cast = "Sig_Nyssa_EyesInTheDark", Win = "Sig_Nyssa_Win", Flourish = "Sig_Nyssa_Flourish" },
            ["wick"] = new ActionSet { Idle = "Sig_Wick_Idle", Ready = "Sig_Wick_Idle", Cast = "Sig_Wick_LampSpark", Support = "Sig_Wick_HearthRite", Win = "Sig_Wick_Win", Flourish = "Sig_Wick_Flourish" },
            // Aveline, a weaver: the hoop in her left hand is the loom and the shuttle, the empty right hand is the thread.
            ["aveline"] = new ActionSet { Idle = "Sig_Aveline_Idle", Ready = "Sig_Aveline_Idle", Strike = new[] { "Sig_Aveline_ShuttleStrike" }, Support = "Sig_Aveline_WovenGale", Win = "Sig_Aveline_Win", Flourish = "Sig_Aveline_Flourish" },
            // Legendary. Clemence Brightlens (built by hand from her card, 2026-12-23): the shared sword and shield moves with her arms turned so the
            // blade and the ring of her lens shield stay clear of her head, chest and legs, hands closed (blenderforge/hand/arm_clear.py)
            ["clemence"] = new ActionSet { Idle = "Sig_Clemence_Ready", Ready = "Sig_Clemence_Ready", Strike = new[] { "Sig_Clemence_Strike" }, Cast = "Sig_Clemence_Cast", Win = "Sig_Clemence_Win", Flourish = "Sig_Clemence_Flourish",
                Walk = "Sig_Clemence_Walk", Run = "Sig_Clemence_Run", Hit = new[] { "Sig_Clemence_Hit" }, BigHit = new[] { "Sig_Clemence_BigHit", "Sig_Clemence_HitHead" }, Defeat = "Sig_Clemence_Defeat", Death = "Sig_Clemence_Death",
                Support = "Sig_Clemence_Support", Ult = "Sig_Clemence_Cast", Block = "Sig_Clemence_Block" },
            // Legendary. Edda Ashoath, the Ash-Oath Warden (sculpted from the owner's pictures, 2026-12-25): the shared moves with her right arm turned so
            // the flanged mace stays clear of her, both hands closed, her chin up (blenderforge/hand/arm_clear.py); her ultimate is Ult_GroundPound the same way
            ["edda"] = new ActionSet { Idle = "Sig_Edda_Ready", Ready = "Sig_Edda_Ready", Strike = new[] { "Sig_Edda_Strike" }, Cast = "Sig_Edda_Cast", Win = "Sig_Edda_Win", Flourish = "Sig_Edda_Flourish",
                Walk = "Sig_Edda_Walk", Run = "Sig_Edda_Run", Hit = new[] { "Sig_Edda_Hit" }, BigHit = new[] { "Sig_Edda_BigHit", "Sig_Edda_HitHead" }, Defeat = "Sig_Edda_Defeat", Death = "Sig_Edda_Death",
                Support = "Sig_Edda_Support", Ult = "Sig_Edda_Cast", Block = "Sig_Edda_Block", Stun = "Sig_Edda_Stun" },
            // Legendary. Gloam Barrowgate, the barrow watchman (resculpted 2026-12-26): a heavy animal on two obsidian claws. Every clip is keyed on his own
            // skeleton (blenderforge/gloam_moves.py, clip set "gloam"); Barrow Claw rakes down or rips up, Lock the Doors swings both arms shut like doors
            ["gloam"] = new ActionSet { Idle = "Sig_Gloam_Idle", Ready = "Sig_Gloam_Idle", Strike = new[] { "Sig_Gloam_BarrowRake", "Sig_Gloam_RisingClaw" }, Cast = "Sig_Gloam_Roar", Support = "Sig_Gloam_LockTheDoors", Win = "Sig_Gloam_Win", Flourish = "Sig_Gloam_Flourish",
                Walk = "Sig_Gloam_Walk", Run = "Sig_Gloam_Run", Hit = new[] { "Sig_Gloam_Hit" }, BigHit = new[] { "Sig_Gloam_BigHit", "Sig_Gloam_HitHead" }, Defeat = "Sig_Gloam_Defeat", Death = "Sig_Gloam_Death",
                Ult = "Sig_Gloam_Roar", Block = "Sig_Gloam_Block", Stun = "Sig_Gloam_Stun" },
            // Epic. Faelan Galeheart (built by hand from his card, 2026-12-24): the spear moves with his arms turned so the long haft and the hooked blade
            // stay clear of him, both hands closed, his chin up (blenderforge/hand/arm_clear.py); his ultimate is Ult_Blessing the same way (HeroUlts)
            ["faelan"] = new ActionSet { Idle = "Sig_Faelan_Ready", Ready = "Sig_Faelan_Ready", Strike = new[] { "Sig_Faelan_Strike" }, Cast = "Sig_Faelan_Cast", Win = "Sig_Faelan_Win", Flourish = "Sig_Faelan_Flourish",
                Walk = "Sig_Faelan_Walk", Run = "Sig_Faelan_Run", Hit = new[] { "Sig_Faelan_Hit" }, BigHit = new[] { "Sig_Faelan_BigHit", "Sig_Faelan_HitHead" }, Defeat = "Sig_Faelan_Death", Death = "Sig_Faelan_Death",   // face down (Defeat_Slump) he hung over the ground and the haft went through him
                Support = "Sig_Faelan_Support", Ult = "Sig_Faelan_Cast", Block = "Sig_Faelan_Block", Stun = "Sig_Faelan_Stun" },
            // Kettle: the shared hunched idle hid his face under his hat, and the guard and slash put a hook behind his head
            ["kettle"] = new ActionSet { ModelFix = true, Idle = "Sig_Kettle_Idle", Ready = "Sig_Kettle_Idle", Strike = new[] { "Sig_Kettle_HookSlash" } },
            // Hobb: only so his club and shield stay clear of him, his chin is up under the low helm and his shield hand is closed (arm_clear.py)
            ["hobb"] = new ActionSet { ModelFix = true, Idle = "Sig_Hobb_Ready", Ready = "Sig_Hobb_Ready", Strike = new[] { "Sig_Hobb_Strike" }, Walk = "Sig_Hobb_Walk", Run = "Sig_Hobb_Run", Hit = new[] { "Sig_Hobb_Hit" },
                BigHit = new[] { "Sig_Hobb_BigHit", "Sig_Hobb_HitHead" }, Defeat = "Sig_Hobb_Defeat", Death = "Sig_Hobb_Death", Block = "Sig_Hobb_Block", Stun = "Sig_Hobb_Stun" },
            // Gorrum: the same reason, for his great hammer
            ["gorrum"] = new ActionSet { ModelFix = true, Idle = "Sig_Gorrum_Ready", Ready = "Sig_Gorrum_Ready", Strike = new[] { "Sig_Gorrum_Strike" }, Walk = "Sig_Gorrum_Walk", Run = "Sig_Gorrum_Run", Hit = new[] { "Sig_Gorrum_Hit" },
                BigHit = new[] { "Sig_Gorrum_BigHit", "Sig_Gorrum_HitHead" }, Defeat = "Sig_Gorrum_Defeat", Death = "Sig_Gorrum_Death", Block = "Sig_Gorrum_Block", Stun = "Sig_Gorrum_Stun" },
            // Silas: the same reason, for his great key and moon shield. Beaten, he falls on his back as in his death: face down (Defeat_Slump) his shield arm lay behind him and the shield hung 38 cm over his back
            ["silas"] = new ActionSet { ModelFix = true, Idle = "Sig_Silas_Ready", Ready = "Sig_Silas_Ready", Strike = new[] { "Sig_Silas_Strike" }, Walk = "Sig_Silas_Walk", Run = "Sig_Silas_Run", Hit = new[] { "Sig_Silas_Hit" },
                BigHit = new[] { "Sig_Silas_BigHit", "Sig_Silas_HitHead" }, Defeat = "Sig_Silas_Death", Death = "Sig_Silas_Death", Block = "Sig_Silas_Block", Stun = "Sig_Silas_Stun" },
            // Rare. Dorian Lowe (rebuilt from his card): the anchor on its rope hangs beside his right foot, is dragged on the walk, hauled round for strikes and planted for Tidebreak (chain_set.py)
            ["dorian"] = new ActionSet { Idle = "Sig_Dorian_Idle", Ready = "Sig_Dorian_Idle", Strike = new[] { "Sig_Dorian_Strike", "Sig_Dorian_Strike2" }, Cast = "Sig_Dorian_Cast", Win = "Sig_Dorian_Win", Flourish = "Sig_Dorian_Flourish",
                Walk = "Sig_Dorian_Walk", Run = "Sig_Dorian_Run", Hit = new[] { "Sig_Dorian_Hit" }, BigHit = new[] { "Sig_Dorian_BigHit", "Sig_Dorian_HitHead" }, Defeat = "Sig_Dorian_Defeat", Death = "Sig_Dorian_Death",
                Support = "Sig_Dorian_Support", Ult = "Sig_Dorian_Ult" },
            // Rare. Ysolde Emberlash (rebuilt from her card): the chain whip's loop hangs from her right handle and trails on the walk; overhead and flat cracks, a whirl for Wildfire (chain_set.py)
            ["ysolde"] = new ActionSet { Idle = "Sig_Ysolde_Idle", Ready = "Sig_Ysolde_Idle", Strike = new[] { "Sig_Ysolde_Strike", "Sig_Ysolde_Strike2" }, Cast = "Sig_Ysolde_Cast", Win = "Sig_Ysolde_Win", Flourish = "Sig_Ysolde_Flourish",
                Walk = "Sig_Ysolde_Walk", Run = "Sig_Ysolde_Run", Hit = new[] { "Sig_Ysolde_Hit" }, BigHit = new[] { "Sig_Ysolde_BigHit", "Sig_Ysolde_HitHead" }, Defeat = "Sig_Ysolde_Defeat", Death = "Sig_Ysolde_Death",
                Support = "Sig_Ysolde_Support", Ult = "Sig_Ysolde_Ult" },
            // Epic. Ambrose Keywarden (rebuilt from his card): the hook hangs out from his greatcoat, hooking cuts, the hook held up for Night Watch; the belt keys stay on their own springs (chain_set.py)
            // Rare. Brother Ansel (rebuilt from his card, regen-a 2026-12-18): his censer on its chain carried out from the hip and swung as a pendulum through his own set (blenderforge/chain_set.py; the shared clips lifted the arm and pulled his sleeve into a tube)
            ["ansel"] = new ActionSet { Idle = "Sig_Ansel_Idle", Ready = "Sig_Ansel_Idle", Strike = new[] { "Sig_Ansel_Strike", "Sig_Ansel_Strike2" }, Cast = "Sig_Ansel_Cast", Win = "Sig_Ansel_Win", Flourish = "Sig_Ansel_Flourish",
                Walk = "Sig_Ansel_Walk", Run = "Sig_Ansel_Run", Hit = new[] { "Sig_Ansel_Hit" }, BigHit = new[] { "Sig_Ansel_BigHit", "Sig_Ansel_HitHead" }, Defeat = "Sig_Ansel_Defeat", Death = "Sig_Ansel_Death",
                Support = "Sig_Ansel_Support", Ult = "Sig_Ansel_Ult" },
            // Rare. Dorian Lowe (rebuilt from his card): the anchor on its rope hangs beside his right foot, is dragged on the walk, hauled round for strikes and planted for Tidebreak (chain_set.py)
            ["bastian"] = new ActionSet { Idle = "Sig_Bastian_Idle", Ready = "Sig_Bastian_Idle", Strike = new[] { "Sig_Bastian_Strike", "Sig_Bastian_Strike2" }, Cast = "Sig_Bastian_Cast", Win = "Sig_Bastian_Win", Flourish = "Sig_Bastian_Flourish",
                Walk = "Sig_Bastian_Walk", Run = "Sig_Bastian_Run", Hit = new[] { "Sig_Bastian_Hit" }, BigHit = new[] { "Sig_Bastian_BigHit", "Sig_Bastian_HitHead" }, Defeat = "Sig_Bastian_Defeat", Death = "Sig_Bastian_Death",
                Support = "Sig_Bastian_Support", Ult = "Sig_Bastian_Shoot" },
            ["ambrose"] = new ActionSet { Idle = "Sig_Ambrose_Idle", Ready = "Sig_Ambrose_Idle", Strike = new[] { "Sig_Ambrose_Strike", "Sig_Ambrose_Strike2" }, Cast = "Sig_Ambrose_Cast", Win = "Sig_Ambrose_Win", Flourish = "Sig_Ambrose_Flourish",
                Walk = "Sig_Ambrose_Walk", Run = "Sig_Ambrose_Run", Hit = new[] { "Sig_Ambrose_Hit" }, BigHit = new[] { "Sig_Ambrose_BigHit", "Sig_Ambrose_HitHead" }, Defeat = "Sig_Ambrose_Defeat", Death = "Sig_Ambrose_Death",
                Support = "Sig_Ambrose_Support", Ult = "Sig_Ambrose_Shoot", Stun = "Sig_Ambrose_Stun" },
            // Legendary, a model fix: his greatsword is as long as his arm and leg. The shared jog swung it through his head and Death01 put
            // the point into his chest. He shares Ilsabet's run (the jog with the weapon arm held out to the side; not the walk, its feet
            // cover 1.1 m/s and the run-in moves him at 12: he would skate); his fall is Death01 with that arm until he is down, then
            // Death01's own, which lays the blade on the floor beside him (blenderforge/arm_clips.py).
            ["vorgrim"] = new ActionSet { ModelFix = true, Run = "Sig_Ilsabet_Run", Death = "Sig_Vorgrim_Death" },
        };

        // Clips in the clip file whose hero row is not on yet (built for a model still in review): listed so the clip file,
        // AnimStyle.HdClips and the credits agree. None at present.
        public static readonly string[] Pending = { };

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
                if (a.Death != null) st.Death = new[] { a.Death };
                if (a.Ult != null) st.Ult = a.Ult;
            }
            Lay(s);
            if (form == 2) Lay(s.Form2);
        }
    }
}
