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
    }
}
