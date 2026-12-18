// Home's "what next" answers (owner's choices, screenshot review 2026-12-02, Stage A): the main button points to the
// best next thing on one line, Daily Quests collapse when everything is done, the login card counts down to tomorrow's
// reward, the currency chips say what they are and where to get more, and the Trials tab shows a neutral dot (red only
// when there is something to claim). Plain logic, tested in Tests~/StageATextTests.
using System;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public enum NextKind { Orchard, Campaign, Titan, Hard, Dungeons, Arena, Replay }
    public enum GoalKind { None, FillTeam, Unlock, RankUp, Essence }

    public static class HomeNext
    {
        // The main button: the campaign while it lasts; then the Ember Orchard until Ashmira is awakened; then a Titan try,
        // the next Hard stage, a dungeon run or an arena fight (whichever is waiting, in that order); then replaying stages.
        // Short labels: the button is one line.
        public static (NextKind kind, string label, int stage) Best(Game g)
        {
            g.EnsureDaily(); g.EnsureModes();
            if (g.S.cleared < TotalStages)
            {
                int next = Math.Min(g.S.cleared, TotalStages - 1);
                return (NextKind.Campaign, $"Continue · Stage {Game.StageLabel(next)}", next);
            }
            // Owner (2026-12-03): campaign first; once it is done the Ember Orchard leads until Ashmira is awakened: the
            // next Orchard stage, or awakening her once the 100 seeds are in.
            if (OrchardLeads(g))
            {
                if (g.CanBuildMythical) return (NextKind.Orchard, "Awaken Ashmira", -1);
                int k = g.Orchard.cleared;
                if (g.OrchardStageOpen(k)) return (NextKind.Orchard, $"Continue · {Game.OrchardLabel(k)}", k);
            }
            if (g.S.daily.titanTries > 0) return (NextKind.Titan, g.S.daily.titanTries == 1 ? "Titan · 1 try left" : $"Titan · {g.S.daily.titanTries} tries left", -1);
            if (g.S.hardCleared < TotalStages && g.HardOpen(g.S.hardCleared)) return (NextKind.Hard, $"Hard mode · Stage {Game.StageLabel(g.S.hardCleared)}", g.S.hardCleared);
            int runs = 0;
            if (g.DungeonsOpen) foreach (DungeonKey k in Enum.GetValues(typeof(DungeonKey))) runs += g.DungeonRunsLeft(k);
            if (runs > 0) return (NextKind.Dungeons, runs == 1 ? "Dungeons · 1 run left" : $"Dungeons · {runs} runs left", -1);
            if (g.ArenaOpen && g.S.daily.arenaTries > 0) return (NextKind.Arena, g.S.daily.arenaTries == 1 ? "Arena · 1 fight left" : $"Arena · {g.S.daily.arenaTries} fights left", -1);
            return (NextKind.Replay, "Replay a stage", Math.Max(0, TotalStages - 1));
        }

        // The Ember Orchard is the next thing to do: open (14-6 won) and Ashmira not yet awakened. The Home button (after the
        // campaign) and the Climb Summary at the campaign's end point there.
        public static bool OrchardLeads(Game g) => g.OrchardOpen && !g.OwnsMythical && !g.Orchard.built;

        // "What's next" (FTUE_AND_PACING.md change F): one short line under the Home title, in place of the stats line, for the
        // first weeks: fill an empty team slot; the next mode to open and how many stages away; a team hero at its level cap
        // and how much safe fodder it has (the 3-to-4-star wall); essence enough for a Mystic Shard. None: the stats line
        // stays. Tapping it opens the place it names. No star glyph in the text (UI rule 10). At most 46 characters: on landscape
        // the line sits in Home's narrow middle column (63 were cut on five shapes, proof 47585909611).
        public static (GoalKind kind, string text, int heroUid) Goal(Game g)
        {
            var S = g.S;
            if (S.team.Count < Game.TeamSlots && S.heroes.Any(h => !S.team.Contains(h.uid)))
                return (GoalKind.FillTeam, $"Next: fill the empty team slot ({S.team.Count} of {Game.TeamSlots})", 0);
            foreach (var (at, mode) in new[] { (Trials.DungeonUnlock, Trials.DungeonUnlock == Game.HardUnlock ? "Dungeons and Hard open" : "Dungeons open"), (Trials.ArenaUnlock, "The Arena opens") })
                if (S.cleared < at)
                {
                    int left = at - S.cleared;
                    return (GoalKind.Unlock, $"Next: {mode} at {Game.StageLabel(at - 1)} ({left} to go)", 0);
                }
            var capped = g.Team.Where(h => h.stars < MaxStars && h.level >= MaxLevelFor(h.stars)).OrderByDescending(g.Power).FirstOrDefault();
            if (capped != null)
            {
                int safe = Math.Min(capped.stars, g.RankUpFodder(capped, Protect.Fodder).Count);
                return (GoalKind.RankUp, $"Next: rank up {Hero(capped.id).ShortName} ({safe} of {capped.stars} fodder ready)", capped.uid);
            }
            int mystic = S.essence / ExchangeCost(Shard.Mystic);
            if (mystic > 0)
                return (GoalKind.Essence, $"Next: trade essence for {mystic} Mystic {(mystic == 1 ? "Shard" : "Shards")}", 0);
            return (GoalKind.None, null, 0);
        }

        // Daily resets come at UTC midnight (Game.Today).
        public static TimeSpan ResetIn(DateTime now)
        {
            var u = now.ToUniversalTime();
            return u.Date.AddDays(1) - u;
        }
        // Hours and minutes to the real reset, "5h 12m" (owner, build 715 review: rounding up to whole hours read "24h" for
        // most of the first hour after the reset, as if the timer were 24 h from the claim). Minutes are rounded up, so 59m30s
        // left reads "1h", not "60m"; whole hours drop the minutes.
        public static string Countdown(DateTime now)
        {
            var t = ResetIn(now);
            int mins = Math.Max(1, (int)Math.Ceiling(t.TotalMinutes - 1e-9));
            if (mins < 60) return $"{mins}m";
            int h = mins / 60, m = mins % 60;
            return m == 0 ? $"{h}h" : $"{h}h {m}m";
        }

        // Every daily quest claimed: the card collapses to one line.
        public static bool QuestsAllDone(Game g)
        {
            foreach (var q in DailyQuests) if (!g.QuestClaimed(q.Id)) return false;
            return true;
        }
        public static string QuestsDoneLine(DateTime now) => $"All done · resets in {Countdown(now)}";

        // The login card once today's reward is claimed: tomorrow's reward and the time until it. Since stage R2 the login is
        // the calendar (Core/CalendarRenown.cs): tomorrow is the next calendar day, and a milestone day names its hero.
        public static int TomorrowDay(Game g) => g.S.loginDay + (g.LoginAvailable ? 2 : 1);
        public static Reward TomorrowReward(Game g) => Calendar.CellReward(TomorrowDay(g));
        public static string TomorrowText(Game g)
        {
            var ms = Calendar.MilestoneOn(TomorrowDay(g));
            return ms != null && Hero(ms.Hero) != null ? Hero(ms.Hero).Name : TomorrowReward(g).ToString();
        }
        public static string LoginWaitLine(Game g, DateTime now) => $"Tomorrow in {Countdown(now)}: {TomorrowText(g)}";

        // The Trials tab: something to claim (the Arena's weekly reward) is the red badge; tries and runs waiting are only a
        // neutral dot (it used to add them up into a red "6" on every screen).
        public static int TrialsClaimable(Game g)
        {
            var M = g.EnsureModes();
            return M.arena != null && !string.IsNullOrEmpty(M.arena.pendingTier) ? 1 : 0;
        }
        public static bool TrialsWaiting(Game g) => g.TrialsBadge() > 0;

        // What each top-bar chip is and where more comes from (a tap on a chip shows it).
        public static string CurrencyInfo(string key) => key switch
        {
            "gold" => "Gold: from battles, dungeons, quests and the Titan. Levels heroes and upgrades gear.",
            "worn" => "Worn shards: from battles and quests. Summon a hero (mostly Common and Rare).",
            "mystic" => "Mystic shards (blue): from stages, bosses and achievements. Summon with better odds.",
            "radiant" => "Radiant shards (gold): from bosses, Hard mode and achievements. Summon with the best odds.",
            "essence" => "Essence: from releasing heroes and the Hall of Echoes. Trade it for summon shards.",
            "tomes" => "Skill Tomes: from Hard bosses, dungeon floors 5 and 10, achievements and the weekly Arena. Upgrade skills.",
            _ => "",
        };
    }
}
