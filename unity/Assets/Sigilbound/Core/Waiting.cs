// Everything a player can collect right now, and the place in town that holds it (docs/sigilbound/art/TOWN.md). One list for
// the chests in town and for the notice when something is finished, so no reward waits without a sign.
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public readonly struct WaitingReward
    {
        // Place: an id of Core/Town.cs. Name: what was finished; null when nothing the player did finished it (a new day).
        public readonly string Id, Place, Name;
        public WaitingReward(string id, string place, string name) { Id = id; Place = place; Name = name; }
        public bool Quest => Place == "quests";
    }

    public static class Waiting
    {
        public static List<WaitingReward> For(Game g)
        {
            var l = new List<WaitingReward>();
            if (g == null) return l;
            foreach (var q in GameData.DailyQuests) if (!g.QuestClaimed(q.Id) && g.QuestProgress(q.Id) >= q.Goal) l.Add(new WaitingReward("day:" + q.Id, "quests", q.Name));
            foreach (var p in new[] { Period.Weekly, Period.Monthly }) foreach (var q in Retention.Of(p)) if (g.PeriodReady(q)) l.Add(new WaitingReward(p + ":" + q.Id, "quests", q.Name));
            foreach (var a in Game.Achievements) if (g.AchReady(a)) l.Add(new WaitingReward("ach:" + a.Id, "achievements", a.Name));
            if (g.LoginAvailable) l.Add(new WaitingReward("login", "calendar", null));
            if (HomeNext.TrialsClaimable(g) > 0) l.Add(new WaitingReward("arena", "trials", null));
            return l;
        }
    }
}
