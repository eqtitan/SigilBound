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

        // Owner decisions 2026-12-03 (QA advisories on builds 628 and 631): a FIRST clear pays the Mythical Seed and guaranteed gear
        // (5 stars on bosses, 4 otherwise), and triple gold on a boss stage only, as the campaign does; a replay pays what replaying
        // the Ember Groves pays (14-6's gold and XP, and the campaign's gear chance: CompleteOrchard).
        public static Reward OrchardRewards(int k, bool first)
        {
            var b = StageRewards(OrchardKeyStage, false);
            // XP rises with the stage (owner, build 638: stages 1, 2 and 10 all paid 16,675): the campaign's own curve carried
            // on past 14-6, +2% of the level-60 base per stage (Curve.Act2RewardPerStage), so Orchard 1 pays what the stage after
            // 14-6 would and Orchard 100 about 2.4x 14-6 (MYTHICAL.md "Orchard XP"). Gold and gear keep the owner's rules.
            var r = new Reward { Gold = b.Gold * (first && IsOrchardBoss(k) ? 3 : 1), Xp = OrchardXp(k) };
            if (first) r.Seed = 1;
            return r;
        }
        public static int OrchardXp(int k) => StageRewards(OrchardKeyStage + 1 + Math.Max(0, Math.Min(OrchardStages - 1, k)), false).Xp;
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

        // The Orchard's story (docs/sigilbound/story/ORCHARD_HOOK.md, hook A: the Orchard keeps the names the Hollow took).
        // Shown on the "A secret path opens" pop-up after 14-6, the Orchard header, each grove (name on the card, line in the
        // open grove) and the awakening. Tests~ LoreTests scans these against the lore bible.
        public const string OrchardRevealText = "Past the Ember Groves, a fire that never consumes has hidden an orchard. Win its 100 stages: each first win frees a Mythical Seed, and 100 Seeds grow back a hero no shard can summon.";
        public const string OrchardIntroText = "The Orchard keeps the names the Hollow took. Each stage's first win frees a Mythical Seed; 100 Seeds awaken Ashmira Emberseed, its lost warden.";
        public const string AwakenText = "Ashmira Emberseed wakes in the Orchard she hid. She gave her name to keep it safe; a hundred kept seeds gave it back.";
        public static readonly string[] GroveNames =
        {
            "The Gate", "The Testing Trees", "The Smoke Edge", "The Small Names", "The Old Crowns",
            "The Scratched Tree", "The Watch Wall", "The Returning", "The Heart", "The Warden",
        };
        public static readonly string[] GroveLore =
        {
            "The fire parts for you and closes behind. Red fruit hangs in the smoke, warm as a held hand.",
            "The Orchard's own fire tries every stranger. Win, and a seed splits open with a whisper, like a name said in sleep.",
            "Hollow scratch at the edge of the trees, drawn by the opening. They cannot see the Orchard; they only smell what it keeps.",
            "Here the seeds are tiny: a child's name, a shepherd's, a dog's. The Orchard keeps them all the same.",
            "Older trees, older names. Some of them were crowned once, before the Hollow emptied them.",
            "One tree has no fruit at all. A single word was carved in its bark, then carved out again.",
            "The dawn watch stands just outside these trees and has never once looked in. Three hundred years is a long time to guard a door you cannot see.",
            "A few seeds glow brighter than the rest. Their names were remembered, and their owners came back for them.",
            "The trees lean inward, toward a gap in the fire shaped like a woman. It has been waiting a long time.",
            "The last seeds are hers. Win them, and the Orchard can say her name again: Ashmira.",
        };
    }

    // Where the Orchard screen's parts sit (Client/OrchardScreen.cs draws them at these heights), and how far it scrolls on
    // opening. tap = the tap height (at least 48).
    public static class OrchardLayout
    {
        public const float Top = 8, Gap = 10, IntroH = 70, Row = 70, OpenRowExtra = 4;
        public static float CardTop(float tap) => Top + tap + Gap + IntroH;
        public static float CardBottom(float tap) => CardTop(tap) + 92 + tap;
        // Each stage tile with its best time on its own line under it (stage 12 art gate: the time sat on the tile's frame).
        public const float TileGap = 20;
        // The open grove's story line (Game.GroveLore) sits between its header and its tiles: three lines of 11 pt (lines are at most
        // 150 characters, LoreTests) in the 390-unit column, with room for a fourth.
        public const float LoreH = 58;
        // The open grove keeps its last best-time line 8 units clear of the painted row frame's band (UI_STYLE_GUIDE 3).
        public const float FramePad = 8;
        public static float OpenGroveH(float tap) => 64 + LoreH + FramePad + 2 * (tap + TileGap);
        public static float Content(float tap, int groves) => CardBottom(tap) + Gap + groves * Row + LoreH + 2 * (tap + TileGap) + FramePad + 80;
        // The grove holding the next stage, and the order the screen draws the groves in: that one first, under the Seeds card.
        public static int CurrentGrove(int cleared) => Math.Max(0, Math.Min(Game.OrchardStages / Game.OrchardBossEvery - 1, cleared / Game.OrchardBossEvery));
        public static int[] GroveOrder(int current, int groves) => new[] { current }.Concat(Enumerable.Range(0, groves).Where(g => g != current)).ToArray();
        // On opening: just enough for the current grove (drawn first, under the Seeds card) to show whole, capped so the card's
        // top stays on screen; 0 when the awakening is ready (its button is on the card) or nothing needs to move.
        public static float OpenScroll(float tap, float viewH, float content, bool awakenReady)
        {
            if (awakenReady) return 0;
            float need = CardBottom(tap) + Gap + OpenGroveH(tap) + Gap - viewH;
            float cap = CardTop(tap) - 4;
            return Math.Max(0, Math.Min(Math.Min(need, cap), content - viewH));
        }
    }

    [Serializable] public sealed class OrchardSave
    {
        public int cleared;   // Orchard stages cleared (played in order)
        public int seeds;     // Mythical Seeds held
        public bool built;    // the Mythical hero has been built (never twice)
        public bool IsDefault => cleared == 0 && seeds == 0 && !built;
    }
}
