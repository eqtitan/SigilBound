// Unity's "fake null" (laptop review 2026-11-29): in the editor a missing component comes back from GetComponent as a
// placeholder object that is == null to Unity but not null to C#, so `GetComponent<T>() ?? AddComponent<T>()` keeps
// the placeholder and never adds the component. Players return a real null, so builds worked while editor Play mode
// loaded no legacy-rig hero (HeroModels, CreatureRig, BodyPhysics). Unity code can't run here, so this scans the sources:
// a component lookup must not feed `??` or `?.` (use TryGetComponent, or `if (!x)`).
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class FakeNullTests
{
    static readonly Regex Bad = new Regex(@"\bGetComponent(InChildren|InParent)?\s*<\s*\w+\s*>\s*\([^()]*\)\s*(\?\?|\?\.)", RegexOptions.Compiled);

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nEditor fake null:");
        check(Bad.IsMatch("var a = go.GetComponent<Animation>() ?? go.AddComponent<Animation>();")
              && Bad.IsMatch("go.GetComponentInChildren<Renderer>(true)?.enabled = false;")
              && !Bad.IsMatch("var a = go.TryGetComponent<Animation>(out var x) ? x : go.AddComponent<Animation>();"),
              "fake null: the source rule catches `GetComponent<T>() ??` and `?.`, and allows TryGetComponent");

        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "fake null: client sources not found here (skipped)"); return; }
        var dir = Path.Combine(root, "Assets", "Sigilbound");
        var hits = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => File.ReadLines(f).Select((line, n) => (f, n, line)))
            .Where(x => Bad.IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(dir, x.f)}:{x.n + 1}")
            .ToList();
        check(hits.Count == 0, "fake null: no component lookup feeds ?? or ?. (the editor's fake null defeats them; use TryGetComponent)"
              + (hits.Count > 0 ? " - " + string.Join(", ", hits.Take(6)) : ""));

        // Heartfire Torrent (L102): its two sweeps run detached (StartCoroutine) and outlive the turn loop, so leaving the
        // battle mid-torrent destroys the Titan's view while they still ask for its chest (perf tour, 3 NREs on main).
        // Every detached Breath must be told when its caster is gone, and the chest source must test the view with == null.
        var bc = Path.Combine(dir, "Client", "BattleController.cs");
        if (File.Exists(bc))
        {
            var src = File.ReadAllText(bc);
            var breaths = Regex.Matches(src, @"StartCoroutine\(fx\.Breath\(([^;]*)\);").Select(m => m.Groups[1].Value).ToList();
            check(breaths.Count > 0 && breaths.All(b => Regex.IsMatch(b, @",\s*Alive\)$")),
                $"torrent: every detached fx.Breath gets Alive so it stops when the Titan's view is destroyed ({breaths.Count} found)");
            var chest = Regex.Match(src, @"Vector3 Chest\(\)\s*\{(?<body>[^}]*)\}");
            check(chest.Success && chest.Groups["body"].Value.Contains("if (v == null) return chestAt;") && Regex.IsMatch(src, @"bool Alive\(\) => v != null;"),
                "torrent: Chest() returns its last point when the view is gone (== null, never ??) and Alive() tests the view");
        }
    }
}
