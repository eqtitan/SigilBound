// The store-frames tour (-sbShots=<dir> -sbShotsStore): the Google Play screenshots and trailer stills
// (docs/sigilbound/store/LISTING.md, LAUNCH_PLAN C4). Run it on a real GPU in the store-look Windows player
// (BuildScript.WindowsStoreLook: compiled with SB_STORE, so the nav has five tabs and no Friends), at 1920x1080 for
// phones (with -sbMobileScale, the phone UI scale) and 2560x1600 for tablets: tools/store-shots.ps1 does both.
// A seeded late-game save (nothing is saved in this mode): a maxed team, Act II open, the Ember Orchard, shards and a
// slower best time on stage 1-1 so the victory screen says "New best!". Hint text ("Tap to skip", "Drag to spin") is
// hidden. Each frame is shot several times a moment apart so the art review can pick the best one; the team is
// -sbStoreTeam=a,b,c,d (approved heroes only) and the hero page shows -sbStoreHero=<id> (default: the team's rarest).
using System;
using System.Collections;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public static bool ShotNoHints;   // the store tour: no "Tap to skip" / "Drag to spin" hints in the frames
        static bool StoreArg() => Environment.GetCommandLineArgs().Any(a => a == "-sbShotsStore");
        public static readonly string[] StoreTeamDefault = { "aldric", "aurelia", "nyssa", "solenne" };
        static string ArgValue(string prefix)
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a.StartsWith(prefix, StringComparison.Ordinal)) return a.Substring(prefix.Length);
            return null;
        }
        // The team the store frames show: -sbStoreTeam, else the default; unknown ids are dropped (and logged).
        public static string[] StoreTeam(string arg, Func<string, bool> known)
        {
            var ids = string.IsNullOrWhiteSpace(arg) ? StoreTeamDefault : arg.Split(',').Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).ToArray();
            var ok = ids.Where(known).Distinct().Take(4).ToArray();
            return ok.Length > 0 ? ok : StoreTeamDefault.Where(known).ToArray();
        }

        const int HardNightStage = 10 * GameData.StagesPerChapter + 5;   // Hard 11-6, the old lighthouse lair

        IEnumerator StoreTour()
        {
            PinTier(TierArg("Ultra"), "store tour");
            var team = StoreSetup();

            Go(ScreenId.Intro);
            yield return new WaitForSecondsRealtime(8f);   // models, arena and fonts settle
            Go(ScreenId.Home); yield return new WaitForSecondsRealtime(4f);
            yield return Shots("store-home", 1);

            // 1. The Titan towering over the team (practice: no rewards, nothing saved).
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(BattleSpec.TitanPractice());
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shots("store-titan-arrival", 1);
            yield return new WaitForSecondsRealtime(4f);
            yield return Shots("store-titan", 4, 2.4f);
            Battle.End(ScreenId.Home);

            // 2. A big elemental fight: the Crown chapter's boss stage, auto on, frames every couple of seconds.
            yield return StoreBattle(BattleSpec.ForStage(6 * GameData.StagesPerChapter + 5), "store-battle", 3.2f, 5, 1.8f);

            // 3. A lair reveal at golden hour: the Leaning Bell Tower (the reveal plays once per lair per session).
            BattleController.ForgetLairReveals();
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.auto = false;
            Battle.Begin(BattleSpec.ForStage(4 * GameData.StagesPerChapter + GameData.StagesPerChapter - 1));
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shots("store-lair", 3, 0.5f);
            Battle.End(ScreenId.Home);
            G.S.settings.auto = true;

            // 4. The summon altar with the odds (the store nav: five tabs).
            CloseModal(); Go(ScreenId.Summon); yield return new WaitForSecondsRealtime(1.5f);
            yield return Shots("store-summon", 1);

            // 5. The hero page: -sbStoreHero, else the team's rarest hero.
            var heroId = ArgValue("-sbStoreHero=");
            var pick = (heroId != null ? G.S.heroes.FirstOrDefault(h => h.id == heroId) : null)
                       ?? G.S.heroes.Where(h => team.Contains(h.id)).OrderByDescending(h => (int)(GameData.Hero(h.id)?.Rarity ?? Rarity.Common)).FirstOrDefault();
            if (heroId != null && pick != null && pick.id != heroId) ShotLog($"SBSTORE hero {heroId} not in the save, using {pick.id}");
            if (heroId != null && G.S.heroes.All(h => h.id != heroId) && GameData.Heroes.Any(h => h.Id == heroId)) { pick = G.AddHero(heroId); pick.stars = 6; pick.level = GameData.MaxLevelFor(6); }
            if (pick != null) { _heroUid = pick.uid; Go(ScreenId.Hero); yield return new WaitForSecondsRealtime(4f); yield return Shots("store-hero", 2, 1.5f); }

            // 6. The painted world map, Act II with most chapters cleared.
            _act = 2; Go(ScreenId.Campaign); yield return new WaitForSecondsRealtime(1.5f);
            yield return Shots("store-map", 1);
            _act = 0;

            // 7. Hard mode by night (the sky fixed at 22:00 in New York, as the night tour).
            SkySun.FixedUtc = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc); SkySun.FixedLat = 40.7; SkySun.FixedLon = -74.0; SkySun.FixedName = "store-night";
            yield return StoreBattle(BattleSpec.ForHard(HardNightStage), "store-night", 4.2f, 4, 1.8f);
            SkySun.FixedUtc = null; SkySun.FixedLat = SkySun.FixedLon = null; SkySun.FixedName = null;

            // 8. A win on 1-1 at 3x with the maxed team: the victory screen with XP, MVP and "New best!".
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.auto = true; G.S.settings.speed = 3;
            Battle.Begin(BattleSpec.ForStage(0));
            float until = Time.realtimeSinceStartup + 120f;
            while (Battle.InProgress && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            yield return Shots("store-victory", 1);
            CloseModal(); G.S.settings.speed = 1;

            ShotNoHints = false;
            ShotLog($"DONE {_shotCount}");
            _watchStop = true;
            Application.Quit(0);
        }

        // The seeded late-game save both store tours use (nothing is saved in this mode). Returns the team's hero ids.
        string[] StoreSetup()
        {
            ShotNoHints = true;
            string[] team;
            G = new Game(new SaveData());
            G.EnsureDaily();
            _tipAt = float.MaxValue;
            CloseModal();
            G.StartWith(GameData.Starters[0]);
            // A late-game save: Act II nearly done, Hard mode open, the Orchard part-climbed, shards to summon with.
            G.S.cleared = GameData.TotalStages - 3; G.S.hardCleared = HardNightStage + 1;   // HardOpen needs idx <= hardCleared
            G.S.wins = 1240; G.S.summons = 312; G.S.loginLast = G.Today; G.S.loginDay = 12;   // no "Claim Day 1" on Home
            G.S.gold = 486_250; G.S.shardCommon = 34; G.S.shardMystic = 12; G.S.shardRadiant = 3; G.S.tomes = 18;
            G.S.pityMystic = 41; G.S.pityRadiant = 6;
            G.S.orchard = new OrchardSave { cleared = 62, seeds = 62 };
            PlayerPrefs.SetInt("sb.act2Intro", 1);
            if (!G.S.modes.tips.Contains(OrchardTip)) G.S.modes.tips.Add(OrchardTip);
            team = StoreTeam(ArgValue("-sbStoreTeam="), id => GameData.Heroes.Any(h => h.Id == id));
            ShotLog($"SBSTORE team {string.Join(",", team)}");
            G.S.team.Clear();
            foreach (var id in team) { var h = G.AddHero(id); h.stars = 6; h.level = GameData.MaxLevelFor(6); G.S.team.Add(h.uid); }
            // A deeper roster behind them for the Heroes list (the same approved ids, plus the starters).
            foreach (var id in GameData.Starters.Where(s => !team.Contains(s))) { var h = G.AddHero(id); h.stars = 4; h.level = GameData.MaxLevelFor(4); }
            G.S.best ??= new System.Collections.Generic.Dictionary<string, BestTime>();
            G.S.best[BestTimes.Stage(0)] = new BestTime { t = 999, day = "2026-12-01", power = 1, team = "" };
            _lineupKey = "";
            return team;
        }

        IEnumerator StoreBattle(BattleSpec spec, string name, float firstWait, int frames, float gap)
        {
            CloseModal(); Go(ScreenId.Home); yield return new WaitForSecondsRealtime(0.5f);
            G.S.settings.auto = true; G.S.settings.speed = 1;
            Battle.Begin(spec);
            yield return new WaitForSecondsRealtime(firstWait);
            if (!Battle.InProgress) ShotLog($"SBSTORE {name}: no battle started");
            yield return Shots(name, frames, gap);
            if (Battle.InProgress) Battle.End(ScreenId.Home);
        }

        // n frames of one moment, gap seconds apart (Shot itself waits 0.8 s), named name-1..n (or just name).
        IEnumerator Shots(string name, int n, float gap = 0f)
        {
            for (int i = 1; i <= n; i++)
            {
                yield return Shot(n == 1 ? name : $"{name}-{i}");
                if (i < n && gap > 0) yield return new WaitForSecondsRealtime(gap);
            }
        }
    }
}
