// The Ember Orchard (owner decision 2026-12-02, docs/sigilbound/design/MYTHICAL.md "Owner decision: the Ember Orchard"):
// a secret part of the map that opens when the player wins 14-6 (the last stage of The Ember Groves). It holds 100 stages
// played in order; each stage's first clear gives 1 Mythical Seed, and 100 Seeds build the Mythical hero, Ashmira
// Emberseed, at 5 stars (her 6th star is the ordinary rank-up). Mythical heroes are never summoned (GameData.Summonable).
// Pure C#, saved under the optional "orchard" key (SaveCodec), like "relics".
using System;
using System.Collections.Generic;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public sealed partial class Game
    {
        public const int OrchardStages = 100, SeedsToBuild = 100;
        public const string MythicalId = "ashmira";
        // The stage whose win opens the Orchard: 14-6, the boss of The Ember Groves (chapter index 13).
        public const int OrchardKeyStage = 13 * StagesPerChapter + StagesPerChapter - 1;
        // Every tenth Orchard stage is a boss stage (three waves, a Warlord in the last).
        public const int OrchardBossEvery = 10;
        // Difficulty: the enemies of 14-1 (as eased there) times Start, rising by Ramp per stage, so stage 100 is 39% harder
        // than its first (Tests~ "orchard" probes it: a strong team finishes all 100; numbers in MYTHICAL.md).
        public const double OrchardStart = 0.82, OrchardRamp = 0.0032;
        const int OrchardBaseStage = 13 * StagesPerChapter;   // 14-1

        public bool OrchardOpen => S.cleared > OrchardKeyStage;
        public OrchardSave Orchard => S.orchard ??= new OrchardSave();
        public bool OrchardStageOpen(int k) => OrchardOpen && k >= 0 && k < OrchardStages && k <= Orchard.cleared;
        public static bool IsOrchardBoss(int k) => k % OrchardBossEvery == OrchardBossEvery - 1;
        public static string OrchardLabel(int k) => $"Orchard {k + 1}";
        // The level shown on Orchard enemies: past the campaign's cap, one more every ten stages.
        public static int OrchardLevel(int k) => 60 + k / OrchardBossEvery;
        public static double OrchardMul(int k)
        {
            var g = Grade(OrchardBaseStage);
            return g.Mul * CampaignEase(OrchardBaseStage) * (OrchardStart + OrchardRamp * k);
        }

        // Enemies come from the frozen Act II pool (never the Mythical hero, never a reshuffle when heroes are added: L006);
        // half of them fight as Flame, the Orchard's element. Seeded by the stage, so a stage is the same every time.
        public static List<List<EnemySpec>> OrchardWaves(int k)
        {
            var rng = new Seeded(5000 + k);
            var g = Grade(OrchardBaseStage);
            double mul = OrchardMul(k);
            int spd = Js.RoundInt(OrchardBaseStage * Curve.SpdPerStage + k * 0.1);
            var pool = Act2Pool;
            bool boss = IsOrchardBoss(k);
            int waveCount = boss ? 3 : 2;
            var waves = new List<List<EnemySpec>>();
            for (int w = 0; w < waveCount; w++)
            {
                var wave = new List<EnemySpec>();
                for (int i = 0; i < 3; i++)
                {
                    var t = pool[(int)Math.Floor(rng.Next() * pool.Length)];
                    wave.Add(new EnemySpec { Template = t, Level = g.Level, Stars = g.Stars, Mul = mul, Spd = spd, ShownLevel = OrchardLevel(k), El = rng.Next() < 0.5 ? Element.Flame : t.Element });
                }
                if (boss && w == waveCount - 1)
                {
                    var t = pool[(int)Math.Floor(rng.Next() * pool.Length)];
                    wave[1] = new EnemySpec { Template = t, Level = g.Level, Stars = g.Stars, Mul = mul, Spd = spd, ShownLevel = OrchardLevel(k) + 2, El = Element.Flame, Boss = true };
                }
                waves.Add(wave);
            }
            return waves;
        }

        // Owner decision 2026-12-03 (QA advisory on build 628: the Orchard was the best gold and 5-star gear farm): a FIRST clear pays
        // triple gold, the Mythical Seed and guaranteed gear (5 stars on bosses, 4 otherwise); a replay pays what replaying the
        // Ember Groves pays (14-6's gold and XP, and the campaign's gear chance: CompleteOrchard).
        public static Reward OrchardRewards(int k, bool first)
        {
            var b = StageRewards(OrchardKeyStage, false);
            var r = new Reward { Gold = b.Gold * (first ? 3 : 1), Xp = b.Xp };
            if (first) r.Seed = 1;
            return r;
        }
        public static int OrchardFirstGear(int k) => IsOrchardBoss(k) ? 5 : 4;

        public VictoryResult CompleteOrchard(int k)
        {
            if (!OrchardStageOpen(k)) return null;
            bool first = k == Orchard.cleared;
            if (first) Orchard.cleared = k + 1;
            var r = OrchardRewards(k, first);
            Grant(r);
            var res = new VictoryResult { Reward = r, FirstClear = first };
            foreach (var h in Team) { int n = GiveXp(h, r.Xp); if (n > 0) res.LevelUps.Add((h, n)); }
            // First clear: guaranteed gear. Replay: the campaign's roll (90% on a boss stage, 45% otherwise, mixed rarity), as 14-6 / 14-5.
            res.Gear = first ? MakeGear(OrchardFirstGear(k)) : RollStageGear(IsOrchardBoss(k) ? OrchardKeyStage : OrchardKeyStage - 1);
            S.wins++; BumpQuest("win");
            return res;
        }

        // 100 Seeds build her once: the Seeds are used and she joins at her natural 5 stars. Never a second copy.
        public bool OwnsMythical => S.heroes.Any(h => h.id == MythicalId);
        public bool CanBuildMythical => !Orchard.built && !OwnsMythical && Orchard.seeds >= SeedsToBuild;
        public HeroSave BuildMythical()
        {
            if (!CanBuildMythical) return null;
            Orchard.seeds -= SeedsToBuild; Orchard.built = true;
            return AddHero(MythicalId);
        }
        public static string SeedName(int n = 1) => n == 1 ? "Mythical Seed" : "Mythical Seeds";
    }

    [Serializable] public sealed class OrchardSave
    {
        public int cleared;   // Orchard stages cleared (played in order)
        public int seeds;     // Mythical Seeds held
        public bool built;    // the Mythical hero has been built (never twice)
        public bool IsDefault => cleared == 0 && seeds == 0 && !built;
    }
}
