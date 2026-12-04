// The battle clock and best times (owner, build 638; Core/BestTimes.cs). The clock is game time from the battle's start:
// it stops at the last blow (Finish), stands still while paused and runs the same at 1x, 2x and 3x, so a best time
// compares fairly. A win in the campaign, Hard mode, the Orchard or a dungeon floor records it per stage.
using System.Text;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        float _tGame0, _battleSecs = -1;
        string _timeKey; bool _timeNew; BestTime _timeBefore;
        float BattleSecs => _battleSecs >= 0 ? _battleSecs : Time.time - _tGame0;

        string TimeKey() => _spec.Mode switch
        {
            BattleMode.Stage => BestTimes.Stage(_spec.Stage),
            BattleMode.Hard => BestTimes.Hard(_spec.Stage),
            BattleMode.Orchard => BestTimes.Orchard(_spec.Stage),
            BattleMode.Dungeon => BestTimes.Dungeon(_spec.Dungeon, _spec.Floor),
            _ => null,   // the Titan scores damage, the Arena points
        };

        void RecordBattleTime()
        {
            _timeKey = TimeKey();
            if (_timeKey == null) return;
            var team = new StringBuilder();
            foreach (var u in _b.Allies) { if (team.Length > 0) team.Append(','); team.Append(u.Template.Id); }
            (_timeNew, _timeBefore) = G.RecordTime(_timeKey, _battleSecs, G.TeamPower, team.ToString());
        }

        // "Time 0:57 · Best 0:52" on the results (the best after this run: a new best shows the same time, with the tag).
        string TimeLine()
        {
            string now = "Time " + BestTimes.Clock(BattleSecs);
            if (_timeKey == null) return now;
            var best = G.BestOf(_timeKey);
            return best != null ? $"{now} · Best {BestTimes.Clock(best.Seconds)}" : now;
        }
        // XP room each hero had before the battle (to its level cap), so a card shows the XP it really gained.
        readonly System.Collections.Generic.Dictionary<int, int> _xpRoom = new System.Collections.Generic.Dictionary<int, int>();
        void SnapshotXp()
        {
            _xpRoom.Clear();
            foreach (var u in _b.Allies) { var h = u.HeroUid != 0 ? G.HeroByUid(u.HeroUid) : null; if (h != null) _xpRoom[h.uid] = G.XpToCap(h); }
        }
        long XpGained(Unit u, long xp) => _xpRoom.TryGetValue(u.HeroUid, out var room) ? System.Math.Min(xp, room) : 0;
        bool NewBest => _timeKey != null && _timeNew && _timeBefore != null;   // not on a first clear (there was no best to beat)
    }
}
