// Animation choices per hero (three3d.mjs styleOf / TITAN_STYLE) and the retargeted CC0 UAL
// clips (models/anims_ual.json), plus the three.js -> Unity conversion glTFast uses.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public sealed class AnimStyle
    {
        public string Idle; public string[] Strike; public string Cast, Support, Ult; public string[] Hit, BigHit, Death, Fidget; public string Win; public bool Titan;
        // The hero's own idle flourish (HeroActions; played now and then on the hero page); null = none.
        public string Flourish;
        // Phase G (high-detail heroes): guard, defeat pose, victory hold, per-hero idle speed (desync).
        public string Block, Defeat; public float WinSpeed = 1f, DefeatSpeed = 1f, IdleSpeed = 1f, HitScale = 1f; public bool WinHold;
        // Ready (MECHANICS.md 3.1): the combat stance taken when the unit's turn starts; null = idle at 1.1x.
        public string Ready;

        static readonly HashSet<string> Brawlers = new HashSet<string> { "kettle", "thrain", "gloam" }; // gloam: obsidian claws, no held weapon; odo left 2026-12-05 and gorrum 2026-12-24: their cards show the club and the hammer in the hand (lead), so they fight with it (Heavy)
        static readonly HashSet<string> SmallFocus = new HashSet<string> { "candle", "mirror", "bell", "orb", "lantern" };

        // High-detail heroes (phase F): the free CC0 UAL clips retargeted onto the 65-joint rig
        // (models/ubc_anims.glb). Clip choice per weapon family, as docs/sigilbound/MECHANICS.md section 3.
        // The free UAL clips retargeted onto the high-detail rig (models/ubc_anims.glb, MECHANICS.md 3.0).
        public static readonly string[] HdClips = "Crouch_Fwd_Loop Crouch_Idle_Loop Dance_Loop Death01 Driving_Loop Fixing_Kneeling Hit_Chest Hit_Head Idle_Loop Idle_Talking_Loop Idle_Torch_Loop Interact Jog_Fwd_Loop Jump_Land Jump_Loop Jump_Start PickUp_Table Pistol_Aim_Down Pistol_Aim_Neutral Pistol_Aim_Up Pistol_Idle_Loop Pistol_Reload Pistol_Shoot Punch_Cross Punch_Enter Punch_Jab Push_Loop Roll Roll_RM Sitting_Enter Sitting_Exit Sitting_Idle_Loop Sitting_Talking_Loop Spell_Simple_Enter Spell_Simple_Exit Spell_Simple_Idle_Loop Spell_Simple_Shoot Sprint_Loop Swim_Fwd_Loop Swim_Idle_Loop Sword_Attack Sword_Attack_RM Sword_Idle Walk_Formal_Loop Walk_Loop Defeat_Slump Spear_Thrust Hit_Kneel Ult_LeapSlam Ult_Whirlwind Ult_Overhead Ult_DashStrike Ult_Uppercut Ult_GroundPound Ult_Channel Ult_Volley Ult_Twirl Ult_Blessing Ult_TwinFlurry Walk_Gown_Loop Ult_Channel_Gown Spear_Thrust_Gown Death01_Gown Spell_Simple_Shoot_Gown Hit_Chest_Gown Hit_Head_Gown Interact_Gown Defeat_Slump_Gown".Split(' ')
            // the heroes' own clips (HeroActions: Sig_<hero>_<move>, blenderforge/make_hero_clips.py)
            .Concat(HeroActions.AllClips())
            // Hobb's, Gorrum's and Silas's copies of the shared cast, support, win and talk (HdOverrides)
            .Concat("Sig_Hobb_Cast Sig_Hobb_Support Sig_Hobb_Win Sig_Hobb_Flourish Sig_Gorrum_Cast Sig_Gorrum_Support Sig_Gorrum_Win Sig_Gorrum_Flourish Sig_Silas_Cast Sig_Silas_Support Sig_Silas_Win Sig_Silas_Flourish".Split(' ')).ToArray();

        public static readonly Dictionary<string, string> HdAliases = new Dictionary<string, string>
        {
            ["Run"] = "Jog_Fwd_Loop", ["Run_Back"] = "Jog_Fwd_Loop", ["HitRecieve"] = "Hit_Chest", ["HitRecieve_2"] = "Hit_Head",
            ["Death"] = "Death01", ["Wave"] = "Interact", ["Idle"] = "Idle_Loop",
        };
        // Per-hero clip overrides (character TD pilot 2026-11-28): where a hero's gown, robe or prop can't follow a shared
        // clip on every frame, that hero plays a gentler one. Run replaces the move clip (alias "Run"/"Run_Back").
        public sealed class ClipOverride { public string Idle, Run, Walk, Support, Win, Cast, Defeat, Block; public string[] Hit, BigHit, Strike, Fidget, Death; }
        public static readonly Dictionary<string, ClipOverride> HdOverrides = new Dictionary<string, ClipOverride>
        {
            // full gown (first found on Kaelith, whose own action set now glides): the jog's knees and the kneel's trailing leg cut
            // through the skirt; a formal walk and a head hit stay inside it
            // Seraphine (own action set for the rest): her legs pushed through the skirt in the jog, and the kneel sank the gown (real build 51990677607)
            ["seraphine"] = new ClipOverride { Run = "Walk_Gown_Loop", Walk = "Walk_Gown_Loop", Hit = new[] { "Hit_Chest_Gown" }, BigHit = new[] { "Hit_Head_Gown" }, Death = new[] { "Death01_Gown" }, Defeat = "Defeat_Slump_Gown" },
            // the same for the other full-gown kit heroes checked frame by frame (roster batch 1)
            // Solenne's hammer strike (Sword_Attack) lunges both legs out through the gown front and back; Punch_Cross/Jab,
            // Ult_Overhead and Ult_GroundPound still push a knee or boot through it. Her cast clip keeps them inside on every
            // frame (owner decision 2026-12-01: swap the strike, no model change).
            // That cast swung nothing (owner must-fix 2026-12-02: "her strike shows no action"): Ult_Uppercut is a planted
            // hammer swing (feet stay under the gown on every frame; low wind-up, then up and over; contact 0.383 s, inside
            // the strike window) - 2026-12-03.
            ["solenne"] = new ClipOverride { Run = "Walk_Gown_Loop", Walk = "Walk_Gown_Loop", Hit = new[] { "Hit_Chest_Gown" }, BigHit = new[] { "Hit_Head_Gown" }, Death = new[] { "Death01_Gown" }, Defeat = "Defeat_Slump_Gown" },
            // Hobb's fist stood open round his club in the shared cast, support, win and talk, and his shield tipped flat over his arm:
            // the same moves with the fists closed and the shield kept upright (blenderforge/hand/arm_clear.py)
            ["hobb"] = new ClipOverride { Cast = "Sig_Hobb_Cast", Support = "Sig_Hobb_Support", Win = "Sig_Hobb_Win", Fidget = new[] { "Sig_Hobb_Flourish" } },
            ["gorrum"] = new ClipOverride { Cast = "Sig_Gorrum_Cast", Support = "Sig_Gorrum_Support", Win = "Sig_Gorrum_Win", Fidget = new[] { "Sig_Gorrum_Flourish" } },   // his hammer, for the same reason
            ["silas"] = new ClipOverride { Cast = "Sig_Silas_Cast", Support = "Sig_Silas_Support", Win = "Sig_Silas_Win", Fidget = new[] { "Sig_Silas_Flourish" } },   // his key and shield, for the same reason
            ["aelira"] = new ClipOverride { Run = "Walk_Gown_Loop", Walk = "Walk_Gown_Loop", Hit = new[] { "Hit_Chest_Gown" }, BigHit = new[] { "Hit_Head_Gown" }, Death = new[] { "Death01_Gown" }, Defeat = "Defeat_Slump_Gown" },
            ["ember"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            // the other floor-length kit gowns, measured with models/tuck_under.mjs (2026-12-26): the jog put a whole leg out through the skirt
            ["auren"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["corvan"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["ignis"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["liora"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["lyra"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["oriel"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["orla"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["selene"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["umbra"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["velka"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["wren"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["azura"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            // build 48857772484: her leg and boot stood outside her closed gown in the cast, both hits, the win, the death and the
            // slump; each is a gown copy with the legs capped (blenderforge/gown_clips.py)
            // Morwenna walks in her gown walk too: the shared Walk_Loop swung her left thigh out through the gown, a dark hole at
            // her hip in the battle view (real build 50342553263, 190/194-clip-morwenna-front-Walk_Loop); Walk_Gown_Loop keeps
            // both legs inside on every frame.
            ["morwenna"] = new ClipOverride { Run = "Walk_Gown_Loop", Walk = "Walk_Gown_Loop", Hit = new[] { "Hit_Chest_Gown" }, BigHit = new[] { "Hit_Head_Gown" }, Win = "Interact_Gown",
                Strike = new[] { "Spell_Simple_Shoot_Gown" }, Cast = "Spell_Simple_Shoot_Gown", Death = new[] { "Death01_Gown" }, Defeat = "Defeat_Slump_Gown" },
            // and the talking idle (his win and a fidget) stood the poker upright across his face (real build 48842626843): he wins
            // with the shared Interact (free hand out, poker held low) and fidgets with the plain idle
            ["obrecht"] = new ClipOverride { Run = "Walk_Loop", Win = "Interact", Fidget = new[] { "Idle_Loop" } },
            ["kasimir"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["sable"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["vaelith"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            ["rhea"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            // juno (regenerated, built long skirt): her first real build (run 47580014465) had both legs cut through the skirt back in the jog
            // the formal walk still kicked her rear boot out through the robe's closed back (real build 48842626843): the gown walk;
            // her victory was the sword swing's squat, both legs out of the robe and its pink lining showing: the shared cast
            // build 48857772484: the thrust's lunge and the death's kick put her legs through the coat panels; gown copies cap the legs
            // build 48876022579: her heel poked through the closed back panel in both hits and her calf left it in the cast, so those
            // use Morwenna's gown copies too
            ["juno"] = new ClipOverride { Run = "Walk_Gown_Loop", Hit = new[] { "Hit_Chest_Gown" }, BigHit = new[] { "Hit_Head_Gown" }, Win = "Spell_Simple_Enter",
                Strike = new[] { "Spear_Thrust_Gown" }, Cast = "Spell_Simple_Shoot_Gown", Death = new[] { "Death01_Gown" } },
            // open fan wings: face down at the end of Defeat_Slump one half-fan stood up off her back like a sail (the halves form a V,
            // so laying the fan level leaves one half raised); on her back in Death01 the fan lies flat (L363, L364, L365)
            // Idle_Talking_Loop raised her cutlass upright across her face for the whole clip (real build 50434001018, as Merrit's);
            // she fidgets with Idle_Loop only
            ["ysabeau"] = new ClipOverride { Defeat = "Death01", Fidget = new[] { "Idle_Loop" } },
            // face down at the end of Defeat_Slump his axe handle stood up through his cape (real build 50868219589, L476); on his back
            // in Death01 the axe lies clear at the end of his arm
            ["ulfgar"] = new ClipOverride { Defeat = "Death01" },
            // Odo carries his club in his right fist; the jog swings that fist across his chest and buries the club in it (real build
            // 47591744519, Run frames 2 and 5). The walk keeps the fist at his side, the club swinging beside his thigh.
            // The support cast held the club 9 cm inside his belly and the talking idle 8 cm inside his hood (real build 48809648125).
            ["odo"] = new ClipOverride { Death = new[] { "Defeat_Slump", "Death01" }, Run = "Walk_Loop", Support = "Spell_Simple_Shoot", Fidget = new[] { "Idle_Loop" } },
            ["lumen"] = new ClipOverride { Run = "Walk_Formal_Loop", BigHit = new[] { "Hit_Head" } },
            // tower shield: Punch_Cross sweeps the sword through the shield
            ["hask"] = new ClipOverride { Strike = new[] { "Sword_Attack" } },
            // big scythe: the crouching idle laid its blade on the ground by her feet (in-house report build 190)
            ["nell"] = new ClipOverride { Idle = "Idle_Loop" },
            // big rigid gear on the back (Mabon's hourglass, Merrit's kite shield; PR #234): Death01 lays them on their backs, so
            // the item went under the floor (real build 49202801254) or, with the back_gear ground clamp alone, propped the whole
            // body up to 50 cm on it. They fall forward onto the stomach instead (Defeat_Slump), the item staying on top.
            ["mabon"] = new ClipOverride { Death = new[] { "Defeat_Slump", "Death01" } },
            // Merrit also: Idle_Talking_Loop raises his sword hand to the chest and the blade stands in front of his face for the
            // whole clip (real build 49213728663); he fidgets with Idle_Loop only.
            ["merrit"] = new ClipOverride { Death = new[] { "Defeat_Slump", "Death01" }, Fidget = new[] { "Idle_Loop" } },
            // On the back Wenna's shell tears open, Nettle's pack and tail break up, Tansy's legs and Odo's whole body stay in the air and
            // Holt and Crusk go halfway through the floor (filmed 2026-12-24); face down all six lie well.
            // remade from his card: upright between turns so his face shows under the hood, and he slashes and stabs (the punches' guard put both blades through his head)
            ["nettle"] = new ClipOverride { Idle = "Idle_Loop", Strike = new[] { "Sword_Attack", "Spear_Thrust" }, BigHit = new[] { "Hit_Head" }, Death = new[] { "Defeat_Slump", "Death01" } },
            // remade from his card, a coat to the calf: the jog's heel kick comes up through its back, the walk stays inside. Two long hooks: the
            // guard, talk and cast folded a blade into his coat or face. Idle, ready and strike are his own clips (HeroActions)
            ["kettle"] = new ClipOverride { Run = "Walk_Loop", Cast = "Sig_Kettle_HookSlash", BigHit = new[] { "Hit_Head" }, Fidget = new[] { "Sig_Kettle_Idle" } },
            // remade from her card: Sword_Attack swings the club up through the top of the shell, Punch_Enter (the guard) folds it into her back,
            // the jog brings its head to her beak, the kneel sinks her short legs and the talk rests it through the shell rim
            ["wenna"] = new ClipOverride { Run = "Walk_Loop", Strike = new[] { "Spear_Thrust" }, Block = "Spell_Simple_Enter", BigHit = new[] { "Hit_Head" }, Fidget = new[] { "Idle_Loop", "Interact" }, Death = new[] { "Defeat_Slump", "Death01" } },
            ["tansy"] = new ClipOverride { Death = new[] { "Defeat_Slump", "Death01" } },
            // remade from his card: in the jog his ladle went into his head and the pot hit his legs, the talking clip put the ladle through the helmet
            ["holt"] = new ClipOverride { Run = "Walk_Loop", Block = "Spell_Simple_Idle_Loop", Fidget = new[] { "Idle_Loop" }, BigHit = new[] { "Hit_Head" }, Win = "Spell_Simple_Enter", Death = new[] { "Defeat_Slump", "Death01" } },
            ["crusk"] = new ClipOverride { Death = new[] { "Defeat_Slump", "Death01" } },
            // Vorgrim (rebuild 2026-12-13, L314): Idle_Talking_Loop raises his sword hand to the chest, which stands the 1.15 m
            // greatsword straight up behind his head; he fidgets with Idle_Loop only.
            // Body regenerated 2026-12-21: Defeat_Slump lays him face down on his sword arm and the greatsword goes 70 cm under the
            // floor (solver replay, frame 50); he falls onto his back instead (Death01: the blade lies on the floor beside him).
            // the jog pumps his sword arm up across his face: the greatsword went through his head in 16 of 19 frames (offline replay,
            // seen in build 51198775687): his run and his fall are in HeroActions
            ["vorgrim"] = new ClipOverride { Fidget = new[] { "Idle_Loop" }, Defeat = "Crouch_Idle_Loop" },   // hunched over his sword: the slump buries the blade, and Death01 made a lost battle look like his death
        };
        public static IDictionary<string, string> HdAliasesFor(string heroId)
        {
            var set = HeroActions.For(heroId);
            HdOverrides.TryGetValue(heroId ?? "", out var o);
            string run = set?.Run ?? o?.Run, walk = set?.Walk ?? o?.Walk, stun = set?.Stun;
            if (run == null && walk == null && stun == null) return HdAliases;
            var d = new Dictionary<string, string>(HdAliases);
            if (run != null) { d["Run"] = run; d["Run_Back"] = run; }
            if (walk != null) d["Walk_Loop"] = walk;   // a hero's own walk (HeroActions) answers for the shared one
            if (stun != null) d["Crouch_Idle_Loop"] = stun;   // and a hero's own stun for the shared dazed crouch
            return d;
        }
        // Heroes whose card holds the weapon in the LEFT fist and shows the right hand as a bare fist (Bastian: the flail hangs from
        // his left fist on a chain, the right is a stone fist; card match 2026-12-18): HandGrip closes both hands, the empty right
        // one tighter (FistCurl). The clips stay the shared ones (the strike swings the right fist).
        static readonly HashSet<string> LeftWeapon = new HashSet<string> { "bastian" };
        public static bool HdLeftWeapon(string heroId) => LeftWeapon.Contains(heroId);
        public static readonly float[] FistCurl = { 85f, 100f, 75f };
        // Heroes whose own clips close both hands themselves (blenderforge/hand/arm_clear.py): HandGrip starts from the rest pose and
        // left Clemence's thumb sticking out from the sword.
        static readonly HashSet<string> OwnFists = new HashSet<string> { "clemence", "hobb", "gorrum", "silas", "faelan", "edda" };
        public static bool HdGrips(string heroId)
        {
            if (OwnFists.Contains(heroId)) return false;
            string p = Looks.Of(heroId).Prop;
            return !SmallFocus.Contains(p) && (!Brawlers.Contains(heroId) || heroId == "kettle");   // Kettle holds two hooks: his hands close on them
        }
        // Per weapon family (MECHANICS.md 3.2, free clips only) and per role (section 5).
        public static AnimStyle Hd(string heroId) => Hd(heroId, 1);
        // form: a two-form hero's active form (Unit.Form); form 2 plays its second action set (HeroActions Form2).
        public static AnimStyle Hd(string heroId, int form)
        {
            var fam = Impact.FamilyOf(heroId);
            var role = GameData.Heroes.FirstOrDefault(h => h.Id == heroId)?.Role ?? Role.Attack;
            var st = new AnimStyle
            {
                Cast = "Spell_Simple_Shoot", Support = "Spell_Simple_Enter", Ult = "Spell_Simple_Shoot",
                // Heavy hits drop the hero to one knee, then they rise (owner review of test T8).
                Hit = new[] { "Hit_Chest" }, BigHit = new[] { "Hit_Kneel", "Hit_Head" }, Death = new[] { "Death01" },
                Fidget = new[] { "Idle_Loop", "Idle_Talking_Loop" },
            };
            switch (fam)
            {
                case WeaponFamily.Daggers: st.Ready = "Crouch_Idle_Loop"; st.Idle = "Crouch_Idle_Loop"; st.Strike = new[] { "Punch_Jab", "Punch_Cross", "Sword_Attack" }; break;
                case WeaponFamily.Bow: st.Ready = "Pistol_Aim_Neutral"; st.Idle = "Pistol_Idle_Loop"; st.Strike = new[] { "Pistol_Shoot" }; st.Cast = "Pistol_Shoot"; break;
                case WeaponFamily.Caster: st.Idle = "Spell_Simple_Idle_Loop"; st.Strike = new[] { "Spell_Simple_Shoot" }; break;
                case WeaponFamily.Support: st.Ready = "Spell_Simple_Idle_Loop"; st.Idle = "Idle_Loop"; st.Strike = new[] { "Spell_Simple_Shoot" }; break;
                case WeaponFamily.Shield: st.Idle = "Sword_Idle"; st.Strike = new[] { "Punch_Cross", "Sword_Attack" }; st.Block = "Punch_Enter"; break;
                case WeaponFamily.Unarmed: st.Ready = "Punch_Enter"; st.Idle = "Idle_Loop"; st.Strike = new[] { "Punch_Jab", "Punch_Cross" }; break;
                case WeaponFamily.Polearm: st.Idle = "Sword_Idle"; st.Strike = new[] { "Spear_Thrust" }; break; // owner review of test T3: a real thrust
                default: st.Idle = "Sword_Idle"; st.Strike = new[] { "Sword_Attack" }; break; // blade, heavy
            }
            // A gown or robe (kit_cloth) stretches sideways in a wide fighting stance: those heroes idle upright.
            if (HeroSignatures.Gowned.Contains(heroId) && (st.Idle == "Sword_Idle" || st.Idle == "Crouch_Idle_Loop"))
            { st.Idle = "Idle_Loop"; if (st.Ready == "Crouch_Idle_Loop") st.Ready = null; }
            switch (role)
            {
                case Role.Attack: st.Win = "Sword_Attack"; st.WinSpeed = 0.5f; st.WinHold = true; st.Defeat = "Crouch_Idle_Loop"; st.DefeatSpeed = 0.6f; break;
                case Role.Defense: st.Win = "Interact"; st.Block ??= "Punch_Enter"; st.Defeat = "Idle_Loop"; st.DefeatSpeed = 0.5f; break;
                case Role.Hp: st.Win = "Idle_Talking_Loop"; st.WinSpeed = 0.8f; st.Defeat = "Sitting_Enter"; st.HitScale = 0.8f; break;
                default: st.Win = "Spell_Simple_Enter"; st.WinHold = true; st.Defeat = "Crouch_Idle_Loop"; st.DefeatSpeed = 0.6f; break;
            }
            // Defeat (owner request; PvP/Arena losses only): fall to the knees and slump forward onto the stomach, then hold
            // (Defeat_Slump, hand-authored by blenderforge/make_clips.py).
            st.Defeat = "Defeat_Slump"; st.DefeatSpeed = 1f;
            if (fam == WeaponFamily.Caster || fam == WeaponFamily.Support) st.Win = role == Role.Support ? "Spell_Simple_Enter" : st.Win;
            // Desync: breathing speed varies +/-8% by hero id, so a lineup never breathes in sync.
            int hsh = 17; foreach (char ch in heroId) hsh = hsh * 31 + ch;
            st.IdleSpeed = 0.92f + (System.Math.Abs(hsh) % 1000) / 1000f * 0.16f;
            if (HdOverrides.TryGetValue(heroId, out var ov))
            {
                if (ov.Idle != null) { if (st.Ready == st.Idle) st.Ready = ov.Idle; st.Idle = ov.Idle; }
                if (ov.BigHit != null) st.BigHit = ov.BigHit;
                if (ov.Strike != null) st.Strike = ov.Strike;
                if (ov.Death != null) st.Death = ov.Death;
                if (ov.Hit != null) st.Hit = ov.Hit;
                if (ov.Cast != null) { if (st.Ult == st.Cast) st.Ult = ov.Cast; st.Cast = ov.Cast; }
                if (ov.Defeat != null) { st.Defeat = ov.Defeat; st.DefeatSpeed = 1f; }   // a death clip as the defeat plays at its own speed (Ysabeau, L365)
                if (ov.Win != null) st.Win = ov.Win;
                if (ov.Block != null) st.Block = ov.Block;
                if (ov.Support != null) { if (st.Win == st.Support) st.Win = ov.Support; st.Support = ov.Support; }
                if (ov.Fidget != null) { if (System.Array.IndexOf(st.Fidget, st.Win) >= 0 && System.Array.IndexOf(ov.Fidget, st.Win) < 0) st.Win = ov.Fidget[0]; st.Fidget = ov.Fidget; }
            }
            // Rarity action sets (HeroActions): the hero's own clips, authored for its body, over the shared ones.
            HeroActions.Apply(st, heroId, form);
            return st;
        }

        public static AnimStyle For(string heroId)
        {
            string p = Looks.Of(heroId).Prop;
            return new AnimStyle
            {
                Idle = SmallFocus.Contains(p) ? "Idle_Neutral" : p == "bow" ? "Idle_Gun" : "Idle_Sword",
                Strike = Brawlers.Contains(heroId) ? new[] { "Punch_Right", "Punch_Left", "Kick_Right" } : p == "daggers" ? new[] { "Sword_Slash", "Punch_Left", "Kick_Left" }
                    : p == "spear" || p == "trident" ? new[] { "Sword_Slash", "Kick_Right" } : new[] { "Sword_Slash", "Sword_Slash", "Kick_Right" },
                Cast = p == "bow" ? "Gun_Shoot" : "Spell_Simple_Shoot", Support = "Spell_Simple_Enter",
                Hit = new[] { "Hit_Chest", "HitRecieve" }, BigHit = new[] { "Hit_Head", "HitRecieve_2" }, Death = new[] { "Death01", "Death" },
                Fidget = new[] { "Idle", "Idle_Neutral", "Interact" }, Win = "Wave",
            };
        }
        // Imported hero prefabs (docs/sigilbound/art): the canonical battle states of Core.HeroClips.
        // The import tool maps every state to a clip or its fallback, so these names always exist
        // when the clip (or its fallback) does. "Roll" is the dodge, kept for HeroModel.Roll().
        public static AnimStyle Revamp() => new AnimStyle
        {
            Idle = "Idle", Strike = new[] { "Attack_1", "Attack_2", "Attack_3" }, Cast = "Cast", Ult = "Cast_Ult", Support = "Cast_Support",
            Hit = new[] { "Hit" }, BigHit = new[] { "Hit_Big", "Hit" }, Death = new[] { "Death" }, Fidget = new[] { "Idle_Fidget" }, Win = "Victory",
        };
        // The high-detail Titan (owner-approved 2026-11-26): the shared UAL clips, played heavy.
        // Spider-folk (Core/Kit/Creatures.cs): her own clips, made by blenderforge/creature.py on the creature rig.
        // Battle names the humanoid code asks for (Run, the stunned loop, the LeapSlam ultimate) map to hers.
        public static readonly AnimStyle Spider = new AnimStyle
        {
            Idle = "Idle_Loop", Strike = new[] { "Attack", "Attack2" }, Cast = "Cast", Support = "Cast", Ult = "Ult_Pounce",
            Hit = new[] { "Hit" }, BigHit = new[] { "Hit" }, Death = new[] { "Death" }, Fidget = new[] { "Idle_Loop" },
            Win = "Win", Defeat = "Stun_Loop", HitScale = 1f,
        };
        public static readonly Dictionary<string, string> SpiderAliases = new Dictionary<string, string>
        {
            ["Run"] = "Walk_Loop", ["Run_Back"] = "Walk_Loop", ["Crouch_Idle_Loop"] = "Stun_Loop", ["Ult_LeapSlam"] = "Ult_Pounce",
            ["Idle"] = "Idle_Loop", ["HitReact"] = "Hit", ["Jump"] = "Ult_Pounce",
        };

        public static readonly AnimStyle TitanHd = new AnimStyle
        {
            Idle = "Idle_Loop", Strike = new[] { "Punch_Cross", "Sword_Attack", "Punch_Jab" }, Cast = "Punch_Cross", Support = "Interact",
            Hit = new[] { "Hit_Chest" }, BigHit = new[] { "Hit_Head" }, Death = new[] { "Death01" }, Fidget = new[] { "Idle_Talking_Loop" }, Win = "Interact", Titan = true,
        };
        public static readonly Dictionary<string, string> TitanHdAliases = new Dictionary<string, string>
        {
            ["Jump"] = "Jump_Start", ["HitReact"] = "Hit_Chest", ["Yes"] = "Interact", ["No"] = "Idle_Talking_Loop", ["Wave"] = "Interact", ["Idle"] = "Idle_Loop",
        };

        public static readonly AnimStyle TitanStyle = new AnimStyle
        {
            Idle = "Idle", Strike = new[] { "Punch", "Weapon", "Punch" }, Cast = "Punch", Support = "Yes", Hit = new[] { "HitReact" }, BigHit = new[] { "HitReact" },
            Death = new[] { "Death" }, Fidget = new[] { "No" }, Win = "Yes", Titan = true,
        };
    }

    public sealed class UalClip
    {
        public string Name; public double Fps; public int Frames;
        public readonly Dictionary<string, float[]> Rotations = new Dictionary<string, float[]>(); // bone -> xyzw per frame (three.js)
        public readonly Dictionary<string, float[]> Positions = new Dictionary<string, float[]>(); // bone -> xyz per frame (three.js)
        public double Length => (Frames - 1) / Fps;
    }

    public static class UalClips
    {
        // anims_ual.json: { "monarch": { clip: { fps, frames, tracks: { Bone: [xyzw...], BonePos: [xyz...] } } }, "hooded_adventurer": {...} }
        public static Dictionary<string, List<UalClip>> Parse(string json)
        {
            var root = (Dictionary<string, object>)Json.Parse(json);
            var outp = new Dictionary<string, List<UalClip>>();
            foreach (var src in root)
            {
                var list = new List<UalClip>();
                foreach (var kv in (Dictionary<string, object>)src.Value)
                {
                    var c = new UalClip { Name = kv.Key, Fps = Json.Num(kv.Value, "fps", 24), Frames = Json.Int(kv.Value, "frames") };
                    foreach (var t in Json.Obj(kv.Value, "tracks"))
                    {
                        var vals = ((List<object>)t.Value).Select(x => (float)(double)x).ToArray();
                        if (t.Key.EndsWith("Pos", StringComparison.Ordinal)) c.Positions[t.Key.Substring(0, t.Key.Length - 3)] = vals;
                        else c.Rotations[t.Key] = vals;
                    }
                    list.Add(c);
                }
                outp[src.Key] = list;
            }
            return outp;
        }

        // Which UAL source rig each base model uses (three3d.mjs preload): adventurer shares the monarch's skeleton.
        public static string SourceFor(string baseModel) => baseModel == "hooded" || baseModel == "hooded_f" || baseModel == "witch" || baseModel == "adventurer_f" ? "hooded_adventurer" : baseModel == "titan" ? null : "monarch";
    }

    // glTF/three.js (right-handed) -> Unity (left-handed), as glTFast imports: mirror the X axis.
    public static class ThreeToUnity
    {
        public static V3 Vec(V3 v) => new V3(-v.X, v.Y, v.Z);
        public static Quat Rot(Quat q) => new Quat(q.X, -q.Y, -q.Z, q.W);
    }
}
