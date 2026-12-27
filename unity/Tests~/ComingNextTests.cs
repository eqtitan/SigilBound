// "Coming Next" on the News page (Assets/Resources/ComingNext.txt): it parses, every line is short player text, it promises no
// dates, and nothing on it is already in the release notes. The wall board before it kept promising finished work.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class ComingNextTests
{
    public static void Run(Action<bool, string> check)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && dir != null && !File.Exists(Path.Combine(dir, "Assets", "Resources", "ComingNext.txt")); i++) dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        check(dir != null, "coming next: Assets/Resources/ComingNext.txt found");
        if (dir == null) return;
        string text = File.ReadAllText(Path.Combine(dir, "Assets", "Resources", "ComingNext.txt"));
        var groups = ComingNext.Parse(text); var items = groups.SelectMany(g => g.Items).ToList();
        check(groups.Count >= 1 && groups.Count <= 4 && items.Count >= 1 && items.Count <= 12, $"coming next: one to four groups and at most twelve lines ({groups.Count}, {items.Count})");
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && (l[0] != '#' || l.StartsWith("## "))).ToList();
        check(lines.Count == groups.Count + items.Count, "coming next: every line is a heading or \"Title: text\" under one");
        var bad = items.Where(i => i.Name.Length > 40 || i.Text.Length < 10 || i.Text.Length > 120).Select(i => i.Name).ToList();
        check(bad.Count == 0, "coming next: titles up to 40 letters, one sentence of 10 to 120" + (bad.Count > 0 ? ": " + bad[0] : ""));
        var dated = lines.Where(l => Regex.IsMatch(l, @"\b20\d\d\b|\b(January|February|March|April|June|July|August|September|October|November|December)\b|#\d")).ToList();
        check(dated.Count == 0, "coming next: no dates and no pull request numbers" + (dated.Count > 0 ? ": " + dated[0] : ""));
        var shipped = Changelog.Parse(File.ReadAllText(Path.Combine(dir, "Assets", "Resources", "Changelog.txt"))).Select(e => e.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var done = items.Where(i => shipped.Contains(i.Name)).Select(i => i.Name).ToList();
        check(done.Count == 0, "coming next: nothing on it is already in the release notes" + (done.Count > 0 ? ": " + done[0] : ""));

        var demo = ComingNext.Parse("# note: not shown\nlost: no heading yet\n## Soon\r\n# hidden: x\nA town: Home: a town.\nno colon\n## Empty\n");
        check(demo.Count == 1 && demo[0].Title == "Soon" && demo[0].Items.Count == 1 && demo[0].Items[0] == ("A town", "Home: a town."), "coming next: comments, stray lines and empty groups are skipped");
        check(Changelog.NiceDate("2026-12-07") == "December 7, 2026" && Changelog.NiceDate("soon") == "soon", "changelog: dates read as December 7, 2026");
    }
}
