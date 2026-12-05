// Best battle times (owner, build 638: "the clock keeps running on the victory screen"; best times now, a leaderboard
// later). The fair rule for times that players compare (stage 12 gate, B15):
//   - the battle's own play counts in GAME time: it stops at the last blow, stands still while paused and is the same at
//     1x, 2x and 3x speed (cinematics run at speed 1 and count at their own length);
//   - the player's thinking on a manual turn counts ONCE, in real seconds, whatever the speed (it ran at 2x/3x game time
//     and counted double or triple); a pause during it counts nothing;
//   - Time and Best are both shown from the stored tenths, rounded down to the second (B13).
// One record per stage key (campaign, Hard, Orchard, dungeon floors).
//
// Save: save version 2 (SaveData.v) adds the optional "best" key, written only once a time is recorded (a save without
// best times keeps version 1, as the web game wrote it):
//   "best": { "stage:12": { "t": 571, "day": "2026-12-03", "power": 16187, "team": "ulfgar,morwenna,vex,azura" }, ... }
// t: tenths of a second (an int, exact). day: the UTC date it was set. power and team: the team that set it.
// Leaderboard later (design only): a board ranks one key by t (ties: the earlier day), shows each entry's power and team,
// and can bracket by power; the client would send {key, t, day, power, team} for a new best (nothing is sent today).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sigilbound.Core
{
    [Serializable]
    public sealed class BestTime
    {
        public int t;            // tenths of a second of game time
        public string day = "";  // UTC date set (yyyy-MM-dd)
        public long power;       // team power when set
        public string team = ""; // hero ids, comma-separated, in team order
        public double Seconds => t / 10.0;
    }

    public static class BestTimes
    {
        public const int SaveVersion = 2;   // SaveData.v once the "best" key is written
        public static string Stage(int idx) => "stage:" + idx;
        public static string Hard(int idx) => "hard:" + idx;
        public static string Orchard(int k) => "orchard:" + k;
        public static string Dungeon(DungeonKey key, int floor) => "dungeon:" + key.ToString().ToLowerInvariant() + ":" + floor;

        public static int Tenths(double seconds) => (int)Math.Max(0, Math.Round(seconds * 10));
        // "0:57" (whole seconds, rounded down, as the battle clock shows them).
        public static string Clock(double seconds)
        {
            int s = (int)Math.Floor(Math.Max(0, seconds) + 1e-9);
            return $"{s / 60}:{s % 60:00}";
        }
    }

    public sealed partial class Game
    {
        public BestTime BestOf(string key) => S.best != null && S.best.TryGetValue(key, out var b) ? b : null;

        // Records a winning run's time. Returns whether it is a new best and the best before it (null: first time).
        public (bool newBest, BestTime before) RecordTime(string key, double seconds, long power, string team)
        {
            S.best ??= new Dictionary<string, BestTime>();
            var before = BestOf(key);
            int t = BestTimes.Tenths(seconds);
            if (before != null && before.t <= t) return (false, before);
            S.best[key] = new BestTime { t = t, day = Today, power = power, team = team ?? "" };
            S.v = Math.Max(S.v, BestTimes.SaveVersion);
            return (true, before);
        }

        // Save codec helpers.
        internal static Dictionary<string, BestTime> BestFrom(Dictionary<string, object> o)
        {
            var d = new Dictionary<string, BestTime>();
            if (o == null) return d;
            foreach (var kv in o)
            {
                if (!(kv.Value is Dictionary<string, object> e)) continue;
                int t = Json.Int(e, "t", -1);
                if (t < 0 || string.IsNullOrEmpty(kv.Key)) continue;
                d[kv.Key] = new BestTime { t = t, day = Json.Str(e, "day"), power = Json.Long(e, "power"), team = Json.Str(e, "team") };
            }
            return d;
        }
        internal static Dictionary<string, object> BestTo(Dictionary<string, BestTime> d)
        {
            var o = new Dictionary<string, object>();
            foreach (var kv in d)
            {
                var e = new Dictionary<string, object> { ["t"] = kv.Value.t, ["day"] = kv.Value.day ?? "" };
                if (kv.Value.power > 0) e["power"] = kv.Value.power;
                if (!string.IsNullOrEmpty(kv.Value.team)) e["team"] = kv.Value.team;
                o[kv.Key] = e;
            }
            return o;
        }
    }
}
