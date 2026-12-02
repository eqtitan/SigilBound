// Real-build save fixtures (PLAN step 148, review R32, PERF_QA_STANDARD 4 [gate]): saves written by shipped Unity builds
// (Tests~/fixtures/save-realbuild-*.json) must load in this build with nothing lost. Each fixture is the exact JSON a
// real player build wrote (the CI smoke tour writes save-realbuild.json with the build's own SaveCodec after a full tour;
// a tester's save code decodes to the same JSON). When the save format changes, keep the old fixtures, add the new
// build's save, and make every check here pass for all of them: that is the migration test.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class SaveFixtureTests
{
    sealed class MemStorage : ISaveStorage
    {
        public readonly Dictionary<string, string> D = new Dictionary<string, string>();
        public string Get(string key) => D.TryGetValue(key, out var v) ? v : "";
        public void Set(string key, string value) => D[key] = value;
        public void Flush() { }
    }

    public static void Run(Action<bool, string> check)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "fixtures");
        var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "save-realbuild-*.json").OrderBy(f => f, StringComparer.Ordinal).ToList() : new List<string>();
        check(files.Count > 0, $"save fixtures: {files.Count} real-build save(s) in Tests~/fixtures (PERF_QA_STANDARD 4 gate)");
        foreach (var f in files) One(Path.GetFileName(f), File.ReadAllText(f), check);
    }

    public static void One(string name, string json, Action<bool, string> check)
    {
        var root = Json.Parse(json) as Dictionary<string, object>;
        var s = SaveCodec.FromJson(json);
        check(root != null && s != null, $"save fixture {name}: loads");
        if (s == null || root == null) return;
        check(!string.IsNullOrEmpty(s.gameVersion) && s.started && s.heroes.Count > 0 && s.team.Count > 0,
              $"save fixture {name}: written by a real build (v{s.gameVersion}), a started game with {s.heroes.Count} heroes and a team of {s.team.Count}");

        // Nothing is dropped: every hero, gear piece and top-level key the build wrote comes back out.
        var heroesIn = Json.Arr(root, "heroes")?.Count ?? 0; var gearIn = Json.Arr(root, "gear")?.Count ?? 0;
        check(s.heroes.Count + s.keptHeroes.Count == heroesIn && s.gear.Count + s.keptGear.Count == gearIn,
              $"save fixture {name}: all {heroesIn} heroes and {gearIn} gear pieces load (unknown heroes kept, not dropped)");
        var outJson = SaveCodec.ToJson(s);
        var outRoot = Json.Parse(outJson) as Dictionary<string, object>;
        var lostKeys = root.Keys.Where(k => !outRoot.ContainsKey(k)).ToList();
        check(lostKeys.Count == 0, $"save fixture {name}: every top-level key survives a save" + (lostKeys.Count > 0 ? $" (lost: {string.Join(", ", lostKeys)})" : ""));

        // The save written back reads the same, and saving again changes nothing (no drift on every app start).
        var s2 = SaveCodec.FromJson(outJson);
        bool same = s2 != null && s2.gold == s.gold && s2.essence == s.essence && s2.cleared == s.cleared && s2.hardCleared == s.hardCleared
            && s2.heroes.Count == s.heroes.Count && s2.gear.Count == s.gear.Count && s2.team.SequenceEqual(s.team) && s2.nextUid == s.nextUid
            && s2.heroes.Zip(s.heroes, (a, b) => a.uid == b.uid && a.id == b.id && a.level == b.level && a.stars == b.stars && a.xp == b.xp).All(x => x)
            && s2.puzzleOwned == s.puzzleOwned && s2.titanBestAllTime == s.titanBestAllTime && s2.settings.speed == s.settings.speed;
        check(same && SaveCodec.ToJson(s2) == outJson, $"save fixture {name}: a save and reload keeps progress and is stable (second save byte-identical)");

        // Through the app's load path (SaveStore over PlayerPrefs-like storage) and into a playable Game.
        var st = new MemStorage(); st.Set(SaveStore.MainKey, json);
        var store = new SaveStore(st);
        var loaded = store.Load(new DateTime(2026, 12, 1, 9, 0, 0));
        bool playable = false;
        try
        {
            var g = new Game(loaded); g.EnsureDaily();
            playable = g.Team.Count == s.team.Count && g.Team.All(h => Hero(h.id) != null) && g.Team.All(h => g.Power(h) > 0);
        }
        catch (Exception e) { check(false, $"save fixture {name}: Game threw {e.GetType().Name}: {e.Message}"); }
        check(store.State == SaveLoadState.Loaded && store.CanWrite && playable, $"save fixture {name}: SaveStore loads it (state {store.State}) and the team is playable");

        // A save code made from it (Settings > Copy mine) imports back to the same progress.
        var code = SaveCodec.ToCode(s);
        var fromCode = SaveCodec.FromCode(code);
        check(fromCode != null && fromCode.heroes.Count == s.heroes.Count && fromCode.gold == s.gold, $"save fixture {name}: its save code round-trips");
    }
}
