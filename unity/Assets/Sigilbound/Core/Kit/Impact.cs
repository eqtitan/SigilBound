// Impact timing and hit-stop per weapon family (docs/sigilbound/MECHANICS.md sections 3.2 and 4.1).
// Everything is time-based: `impact` is a normalized clip time, hit-stop is in scaled seconds, so an
// action lands and lasts the same at 30, 60 and 120 fps; only smoothness differs.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public enum WeaponFamily { Blade, Heavy, Polearm, Daggers, Bow, Caster, Support, Shield, Unarmed }

    public static class Impact
    {
        static readonly HashSet<string> Brawlers = new HashSet<string> { "kettle", "thrain", "gloam" }; // gloam: obsidian claws, no held weapon; odo: his club makes him Heavy (2026-12-05)

        public static WeaponFamily FamilyOf(string heroId)
        {
            if (Brawlers.Contains(heroId)) return WeaponFamily.Unarmed;
            switch (Looks.Of(heroId).Prop)
            {
                case "sword": case "katana": case "rapier": return WeaponFamily.Blade;
                case "hammer": case "club": case "mace": case "axe": case "flail": case "anchor": case "gauntlets": return WeaponFamily.Heavy;
                case "spear": case "trident": case "glaive": case "scythe": case "lance": case "whip": return WeaponFamily.Polearm;
                case "daggers": case "sickle": case "hook": return WeaponFamily.Daggers;
                case "bow": case "crossbow": case "chakram": case "net": return WeaponFamily.Bow;
                case "staff": case "orb": case "mirror": case "book": case "fan": return WeaponFamily.Caster;
                case "bell": case "lantern": case "candle": case "lute": case "harp": return WeaponFamily.Support;
                case "shield": return WeaponFamily.Shield;
                default: return WeaponFamily.Blade;
            }
        }

        // Normalized time of contact in the attack clip (ranged families: the release).
        public static double ImpactTime(WeaponFamily f) => f switch
        {
            WeaponFamily.Blade => 0.38, WeaponFamily.Heavy => 0.52, WeaponFamily.Polearm => 0.45, WeaponFamily.Daggers => 0.30,
            WeaponFamily.Bow => 0.55, WeaponFamily.Caster => 0.45, WeaponFamily.Support => 0.60, WeaponFamily.Shield => 0.40,
            _ => 0.33,
        };

        // The contact frame of each shared strike clip (ANIMATION_STANDARD.md 1): normalized time at which the weapon hand
        // reaches full extension after its fastest frame, measured on ubc_anims.glb by unity/Tools~/models/clip_contacts.mjs
        // and re-measured by AnimStandardTests. A family rotates several clips (daggers: jab, cross, sword), so one family
        // time put the blow 6-21 frames after the contact (review 2026-12-01-animation-gap.md 1.1). Signature ultimates keep
        // theirs in HeroUlts.Impact.
        public static readonly Dictionary<string, double> ClipImpact = new Dictionary<string, double>
        {
            ["Sword_Attack"] = 0.289, ["Punch_Jab"] = 0.280, ["Punch_Cross"] = 0.300, ["Spear_Thrust"] = 0.426,
            ["Spear_Thrust_Gown"] = 0.426,   // Spear_Thrust with capped legs (blenderforge/gown_clips.py): the same arms and timing
            // heroes' own strikes (HeroActions, blenderforge/make_hero_clips.py)
            ["Sig_Ashmira_SeedBlade"] = 0.300, ["Sig_Ashmira_RisingCut"] = 0.268,
            ["Sig_Ilsabet_CometLash"] = 0.344, ["Sig_Ilsabet_Backswing"] = 0.281,
            ["Sig_Zephyrine_WindEdge"] = 0.375, ["Sig_Zephyrine_TwinCut"] = 0.354, ["Sig_Stormbearer_GaleBash"] = 0.370, ["Sig_Stormbearer_StormThrust"] = 0.333, ["Sig_Kaelith_DuskReach"] = 0.450,
            ["Sig_Ulfgar_WallBash"] = 0.268, ["Sig_Ulfgar_AxeHew"] = 0.306, ["Sig_Azura_StarThrust"] = 0.321, ["Sig_Vaelith_PyreBrand"] = 0.296, ["Sig_Vaelith_Ashwake"] = 0.385, ["Sig_Solenne_SunHammer"] = 0.328, ["Sig_Nocturne_NightEdge"] = 0.286, ["Sig_Nocturne_Reap"] = 0.300,
            ["Sig_Aveline_ShuttleStrike"] = 0.278, ["Sig_Obrecht_PokerSlam"] = 0.271, ["Sig_Obrecht_RakeOut"] = 0.250, ["Sig_Nyssa_DuskSlash"] = 0.288, ["Sig_Nyssa_WingCut"] = 0.393,
            ["Sig_Pyrrhus_SunderBash"] = 0.283, ["Sig_Pyrrhus_AnvilFall"] = 0.274, ["Sig_Leofric_TideThrust"] = 0.300, ["Sig_Leofric_FlukeSlam"] = 0.290, ["Sig_Aldric_TwinStrike"] = 0.259, ["Sig_Aldric_SecondCut"] = 0.339,
            ["Sig_Bastian_Strike"] = 0.250, ["Sig_Bastian_Strike2"] = 0.281, ["Sig_Ansel_Strike"] = 0.324, ["Sig_Ansel_Strike2"] = 0.344, ["Sig_Dorian_Strike"] = 0.292, ["Sig_Dorian_Strike2"] = 0.250,
            ["Sig_Ysolde_Strike"] = 0.309, ["Sig_Ysolde_Strike2"] = 0.264, ["Sig_Ambrose_Strike"] = 0.300, ["Sig_Ambrose_Strike2"] = 0.250,
            ["Sig_Clemence_Strike"] = 0.289, ["Sig_Hobb_Strike"] = 0.289, ["Sig_Gorrum_Strike"] = 0.289, ["Sig_Silas_Strike"] = 0.289, ["Sig_Edda_Strike"] = 0.289,   // Sword_Attack with her shield arm turned clear: the same timing
            ["Sig_Kettle_HookSlash"] = 0.286, ["Sig_Gloam_BarrowRake"] = 0.300, ["Sig_Gloam_RisingClaw"] = 0.290,
            ["Sig_Faelan_Strike"] = 0.426,   // Spear_Thrust with his arms turned: the same timing
            ["Ult_Uppercut"] = 0.383,   // Solenne's strike (2026-12-03); the same contact as its ultimate entry (HeroUlts.Impact)
        };
        // Cast-style strikes on melee heroes (Solenne struck with Spell_Simple_Shoot until 2026-12-03, now Ult_Uppercut whose
        // contact is HeroUlts.Impact's; she chose the cast so her legs stayed inside her gown,
        // owner decision 2026-12-01): the clip has no swing to measure (hands peak under 1 m/s, a held cast pose), so the
        // hit lands on the cast's release, the caster beat of MECHANICS.md 3.2 (release 0.45 of the Shoot = 0.225 s).
        public static readonly Dictionary<string, double> ClipRelease = new Dictionary<string, double>
        {
            ["Spell_Simple_Shoot"] = 0.45,
            ["Spell_Simple_Shoot_Gown"] = 0.45,   // the same cast with capped legs (blenderforge/gown_clips.py)
        };
        // Play speed per clip where the clip's own pace misses the anticipation window: Sword_Attack lands at 0.433 s
        // (window 0.12-0.40 s), Ult_DashStrike at 0.284 s (ultimate band 0.30-0.80 s, owner ruling 2026-12-01).
        public static readonly Dictionary<string, double> ClipSpeed = new Dictionary<string, double>
        {
            ["Sword_Attack"] = 1.1, ["Ult_DashStrike"] = 0.9, ["Sig_Clemence_Strike"] = 1.1, ["Sig_Hobb_Strike"] = 1.1, ["Sig_Gorrum_Strike"] = 1.1, ["Sig_Silas_Strike"] = 1.1, ["Sig_Edda_Strike"] = 1.1, ["Sig_Clemence_Ult"] = 0.9,
        };
        public static double SpeedOf(string clip) => clip != null && ClipSpeed.TryGetValue(clip, out var v) ? v : 1.0;
        // The impact time for the clip that actually plays: its measured contact, a cast-strike's release, a signature
        // ultimate's own, else the family's.
        public static double ImpactFor(string clip, WeaponFamily f) =>
            clip == null ? ImpactTime(f)
            : ClipImpact.TryGetValue(clip, out var v) ? v
            : ClipRelease.TryGetValue(clip, out var r) ? r
            : HeroUlts.Impact.TryGetValue(clip, out var u) ? u : ImpactTime(f);
        // Anticipation windows in seconds from the clip's start to its contact, at its play speed (ANIMATION_STANDARD.md 1;
        // ultimates have their own band, owner ruling 2026-12-01).
        public const double AnticipationMin = 0.12, AnticipationMax = 0.40, UltAnticipationMin = 0.30, UltAnticipationMax = 0.80;

        // Base hit-stop at 1x (seconds), before crit / kill / ultimate.
        public static double HitStopBase(WeaponFamily f) => f switch
        {
            WeaponFamily.Blade => 0.07, WeaponFamily.Heavy => 0.12, WeaponFamily.Polearm => 0.08, WeaponFamily.Daggers => 0.09,
            WeaponFamily.Bow => 0.05, WeaponFamily.Caster => 0.06, WeaponFamily.Support => 0.05, WeaponFamily.Shield => 0.09,
            _ => 0.06,
        };

        // Hit reactions (MECHANICS.md 4.4, 13): a hit is "big" (the heavier stagger) on a crit or above HeavyShare of the
        // target's max HP. The Titan's MaxHp is a placeholder (99,999,999, L053), so its hits are measured against its real top
        // reward tier (Relics.TitanMaxHp, 180k): there a crit, an ultimate or a hit above TitanHeavyShare (2,700) is big, and
        // TitanStagger allows one heavy stagger per Titan turn (most hits qualify, so the cap does the real limiting).
        // Presentation only: no damage number reads these.
        public const double HeavyShare = 0.14, TitanHeavyShare = 0.015;
        public static double ReactShare(long amount, long maxHp, bool titan) => amount / (double)Math.Max(1, titan ? Relics.TitanMaxHp : maxHp);
        public static bool HeavyHit(bool crit, double share) => crit || share > HeavyShare;
        public sealed class TitanStagger
        {
            bool _used;
            public bool Used => _used;
            public void NewTurn() => _used = false;   // the Titan acted: its next heavy stagger is free again
            // true = play the heavy stagger now (and spend this turn's one)
            public bool Take(bool crit, bool ult, double share)
            {
                if (_used || !(crit || ult || share > TitanHeavyShare)) return false;
                _used = true; return true;
            }
        }

        public const double MaxHitStop = 0.25;   // total per action (MECHANICS.md 4.1), enforced by StopBudget
        // The per-action cap in scaled seconds at battle speed `speed` (scaled like every stop: real time 0.25 x speed^-0.55).
        public static double ActionStopCap(double speed) => MaxHitStop * Math.Pow(Math.Max(1, speed), 0.45);

        // The cap on the hit-stop one action adds (MECHANICS.md 4.1: 0.25 s total at 1x). Until 2026-12-04 the cap was only a
        // constant: a 4-hit flurry with a crit kill held 0.26 s, a 5-hit one 0.30 s, and a counter during a multi-hit added
        // its own stop on top. Holds that start on the same frame (an area blow's targets, the attacker with its target)
        // overlap, so they cost the budget once: the longest of them.
        public sealed class StopBudget
        {
            public readonly double Cap;
            public double Left { get; private set; }
            public double Used => Cap - Left;
            double _beatBase = -1, _beatMax;
            public StopBudget(double speed) { Cap = ActionStopCap(speed); Left = Cap; }
            // A hold of `want` scaled seconds; sameBeat: it starts on the frame of the previous grant (it overlaps that beat).
            // Returns what may be held (0 once spent).
            public double Grant(double want, bool sameBeat)
            {
                if (want <= 0) return 0;
                if (!sameBeat || _beatBase < 0) { _beatBase = Left; _beatMax = 0; }
                double g = Math.Min(want, _beatBase);
                _beatMax = Math.Max(_beatMax, g);
                Left = _beatBase - _beatMax;
                return g;
            }
        }
        // One contact holds 0.04-0.14 s at 1x, crits and ultimates at the top (ANIMATION_STANDARD.md 1).
        public const double MinContactStop = 0.04, MaxContactStop = 0.14;

        // Projectile flight (MECHANICS.md 4.4): by speed, clamped, so far targets take longer and near ones
        // don't crawl. Returns seconds for `dist` metres.
        public static double FlightTime(string kind, double dist)
        {
            var (speed, lo, hi) = kind switch
            {
                "arrow" => (22.0, 0.15, 0.35), "bolt" => (16.0, 0.18, 0.40), "orb" => (9.0, 0.25, 0.55), _ => (14.0, 0.18, 0.45),
            };
            return Math.Max(lo, Math.Min(hi, dist / speed));
        }

        // Multi-hit skills: time between hits on one target (the 0.22 / 0.48 / 0.74 spacing of a ~1 s
        // clip), and the short stop on every hit but the last.
        public const double MultiHitGap = 0.26, MultiHitStop = 0.04;
        // Scaled seconds a multi-hit's earlier hits hold (the last takes the family's HitStop, MECHANICS.md 4.1).
        public static double MultiStop(double speed) => MultiHitStop * Math.Pow(Math.Max(1, speed), 0.45);

        // Hit-stop in SCALED seconds (battle speed is Time.timeScale): base x speed^0.45, so the real-time
        // stop is base x speed^-0.55 and impacts still read at 3x. Heals and buffs: 0.
        public static double HitStop(WeaponFamily f, bool crit, bool kill, bool ult, double speed)
        {
            double b = ult ? 0.14 : HitStopBase(f);
            if (crit) b += 0.04;
            if (kill) b += 0.03;
            b = Math.Max(MinContactStop, Math.Min(b, MaxContactStop));
            return b * Math.Pow(Math.Max(1, speed), 0.45);
        }

        // Frame-stepped check (used by tests): the time at which a clip of `length` seconds, advanced in
        // steps of 1/fps, first crosses normalized `impact`. Within one frame of the exact time at any fps.
        public static double CrossingTime(double length, double impact, double fps)
        {
            double dt = 1.0 / fps, t = 0, prev = 0;
            while (true)
            {
                t += dt;
                if (prev < impact * length && t >= impact * length) return t;
                prev = t;
                if (t > length * 4) return t;
            }
        }
    }
}
