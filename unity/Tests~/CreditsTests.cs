// Credits coverage (PLAN step 147, review R24, L007): every file the game ships has a credit. Three credits files
// (public/game/models/CREDITS.md, Resources/Audio/CREDITS.md, Resources/CREDITS.md) end in a "Coverage" table:
// Files (a path under unity/Assets/, `*` within one folder name, or "(code) ..." for code), Section (a heading of
// that file) and Credit (the line the in-game Licences page shows, Resources/Licences.txt). This test fails on a
// shipped file with no row, a row that matches nothing, a missing section, a credit missing from the page, a licence
// named in a credit without its full text on the page, an out-of-date StreamingAssets copy of the model credits, and
// a hero or Titan clip the model credits do not name. On CI the prepared models must be there.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class CreditsTests
{
    static bool OnCi => Environment.GetEnvironmentVariable("CI") == "true";
    public const int UalClips = 46; // Quaternius Universal Animation Library, free tier: the first 46 of AnimStyle.HdClips

    public sealed class Row { public string File, Pattern, Section, Credit; public bool Code => Pattern.StartsWith("(code)"); }

    // The "Coverage" table of one credits file, and every heading in it (backticks dropped).
    public static (List<Row> rows, HashSet<string> headings) Parse(string file, string text)
    {
        var rows = new List<Row>(); var heads = new HashSet<string>();
        bool inCov = false;
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("#"))
            {
                var h = line.TrimStart('#').Trim().Replace("`", "");
                heads.Add(h);
                inCov = h.StartsWith("Coverage");
                continue;
            }
            if (!inCov || !line.StartsWith("|") || line.StartsWith("|---") || line.StartsWith("| Files")) continue;
            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length != 3) { rows.Add(new Row { File = file, Pattern = "?bad row: " + line, Section = "", Credit = "" }); continue; }
            rows.Add(new Row { File = file, Pattern = cells[0].Trim('`'), Section = cells[1].Replace("`", ""), Credit = cells[2] });
        }
        return (rows, heads);
    }

    public static Regex Glob(string pattern) =>
        new Regex("^" + Regex.Escape(pattern).Replace("\\*", "[^/]*") + "$", RegexOptions.CultureInvariant);

    // What each licence named in a credit needs on the Licences page: its heading and a line of its full text.
    static readonly (string named, string heading, string fullText)[] LicenceTexts =
    {
        ("CC0", "== CC0 1.0 Universal ==", "creativecommons.org/publicdomain/zero/1.0"),
        ("MIT", "== MIT License ==", "THE SOFTWARE IS PROVIDED \"AS IS\""),
        ("Apache", "== Apache License 2.0 ==", "END OF TERMS AND CONDITIONS"),
        ("Open Font License", "== SIL Open Font License 1.1 ==", "PERMISSION & CONDITIONS"),
    };

    public static void Run(Action<bool, string> check)
    {
        string unity = FindUnity();
        if (unity == null) { check(false, "credits: unity folder not found from the test binary"); return; }
        string assets = Path.Combine(unity, "Assets");
        string repo = Path.GetDirectoryName(unity);
        var sources = new[]
        {
            Path.Combine(repo, "public", "game", "models", "CREDITS.md"),
            Path.Combine(assets, "Resources", "Audio", "CREDITS.md"),
            Path.Combine(assets, "Resources", "CREDITS.md"),
        };
        var rows = new List<Row>();
        string modelCredits = "";
        foreach (var src in sources)
        {
            if (!File.Exists(src)) { check(false, $"credits: {src} is missing"); continue; }
            var text = File.ReadAllText(src);
            if (src == sources[0]) modelCredits = text;
            var (r, heads) = Parse(Path.GetFileName(Path.GetDirectoryName(src)) + "/CREDITS.md", text);
            var bad = r.Where(x => x.Pattern.StartsWith("?") || !heads.Contains(x.Section)).ToList();
            check(r.Count > 0 && bad.Count == 0, $"credits: {r.Count} coverage rows in {src.Substring(repo.Length + 1)}, each naming a heading of that file" +
                  (bad.Count > 0 ? $" (bad: {string.Join("; ", bad.Take(3).Select(b => b.Pattern + " -> " + b.Section))})" : ""));
            rows.AddRange(r);
        }

        // Shipped files: everything Unity puts in the build from StreamingAssets and the two Resources folders.
        bool prepared = Directory.Exists(Path.Combine(assets, "StreamingAssets", "Models", "heroes_hd"));
        if (!prepared) check(!OnCi, "credits: StreamingAssets/Models not prepared here (StreamingAssets coverage skipped; CI must prepare it)");
        var roots = new List<string> { Path.Combine(assets, "Resources"), Path.Combine(assets, "Sigilbound", "Resources") };
        if (prepared) roots.Add(Path.Combine(assets, "StreamingAssets"));
        var shipped = roots.Where(Directory.Exists)
            .SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories))
            .Select(f => f.Substring(assets.Length + 1).Replace('\\', '/'))
            .Where(f => !f.EndsWith(".meta") && Path.GetFileName(f) != "CREDITS.md" && !Path.GetFileName(f).StartsWith("."))
            .OrderBy(f => f, StringComparer.Ordinal).ToList();
        var globs = rows.Where(r => !r.Code && !r.Pattern.StartsWith("?")).Select(r => (row: r, rx: Glob(r.Pattern))).ToList();
        var orphans = shipped.Where(f => !globs.Any(g => g.rx.IsMatch(f))).ToList();
        check(shipped.Count > 300 && orphans.Count == 0, $"credits: every shipped file has a credit row ({shipped.Count} files" +
              (orphans.Count > 0 ? $"; no row for {orphans.Count}: {string.Join(", ", orphans.Take(6))}" : "") + ")");
        var stale = globs.Where(g => (prepared || !g.row.Pattern.StartsWith("StreamingAssets/")) && !shipped.Any(f => g.rx.IsMatch(f)))
            .Select(g => g.row.Pattern).Distinct().ToList();
        check(stale.Count == 0, "credits: every file row matches a shipped file" + (stale.Count > 0 ? $" (matches nothing: {string.Join(", ", stale.Take(6))})" : ""));

        // The in-game Licences page names every credit and carries the full text of every licence a credit names.
        var licPath = Path.Combine(assets, "Resources", "Licences.txt");
        var lic = File.Exists(licPath) ? File.ReadAllText(licPath).Replace("\r\n", "\n") : "";
        var missing = rows.Select(r => r.Credit).Where(c => c.Length > 0).Distinct().Where(c => !lic.Contains(c)).ToList();
        check(lic.Length > 0 && missing.Count == 0, "credits: the Licences page shows every credit line" + (missing.Count > 0 ? $" (missing: {string.Join("; ", missing.Take(4))})" : ""));
        foreach (var (named, heading, full) in LicenceTexts)
        {
            bool used = rows.Any(r => r.Credit.Contains(named));
            if (!used) continue;
            int at = lic.IndexOf(heading, StringComparison.Ordinal);
            check(at >= 0 && lic.IndexOf(full, at, StringComparison.Ordinal) > at, $"credits: the Licences page has the full {named} licence text ({heading})");
        }
        // The page as the game draws it (Core/LicenceText, Client/LicencesScreen): headings, joined licence paragraphs,
        // and no '<' (Ui.Text draws rich text, so a tag-like run would vanish or restyle the rest).
        var paras = LicenceText.Parse(lic);
        var pageHeads = paras.Where(p => p.Heading).Select(p => p.Text).ToList();
        var apache = paras.SkipWhile(p => p.Text != "Apache License 2.0").Skip(1).TakeWhile(p => !p.Heading).ToList();
        check(!lic.Contains("<") && pageHeads.Contains("Art and models") && pageHeads.Contains("Code") && apache.Count > 10 && apache.All(p => !p.Text.Contains("\n")),
              $"credits: the Licences page parses into {pageHeads.Count} sections, licence text joined into paragraphs, no rich-text '<'");
        check(LicenceTexts.Aggregate(0, (n, l) => n + (rows.Any(r => r.Credit.Contains(l.named)) ? 1 : 0)) == 4, "credits: CC0, MIT, Apache 2.0 and OFL credits are all listed (the shipped licences of R24)");

        // L007: prepare-models copies the model credits into StreamingAssets; the shipped copy matches the source.
        var copy = Path.Combine(assets, "StreamingAssets", "Models", "CREDITS.md");
        if (prepared)
            check(File.Exists(copy) && File.ReadAllText(copy).Replace("\r\n", "\n") == modelCredits.Replace("\r\n", "\n"),
                  "credits: StreamingAssets/Models/CREDITS.md is the current copy of public/game/models/CREDITS.md (run prepare-models)");

        // Clips: the 46 library clips plus the project's own, each named; the Titan's clips each named.
        var own = AnimStyle.HdClips.Skip(UalClips).ToList();
        var unnamed = own.Where(c => !Regex.IsMatch(modelCredits, $@"\b{Regex.Escape(c)}\b")).ToList();
        check(modelCredits.Contains($"holds {AnimStyle.HdClips.Length} clips. {UalClips} of them") && unnamed.Count == 0,
              $"credits: the model credits count {AnimStyle.HdClips.Length} hero clips and name all {own.Count} project-made ones" + (unnamed.Count > 0 ? $" (unnamed: {string.Join(", ", unnamed)})" : ""));
        var titanClips = Path.Combine(assets, "StreamingAssets", "Models", "heroes_hd", "titan_clips.json");
        if (File.Exists(titanClips))
        {
            var names = Regex.Matches(File.ReadAllText(titanClips), "\"(Titan_[A-Za-z]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
            var tUnnamed = names.Where(c => !Regex.IsMatch(modelCredits, $@"\b{c}\b")).ToList();
            check(names.Count >= 10 && tUnnamed.Count == 0, $"credits: the model credits name all {names.Count} Titan clips" + (tUnnamed.Count > 0 ? $" (unnamed: {string.Join(", ", tUnnamed)})" : ""));
        }

        // The parser and matcher themselves.
        check(Glob("Resources/Audio/sfx_hit_*.ogg").IsMatch("Resources/Audio/sfx_hit_blade_2.ogg") && !Glob("Resources/Skin/*.png").IsMatch("Resources/Skin/icons/bolt.png"),
              "credits: a coverage pattern's * stays inside one folder name");
    }

    static string FindUnity()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            if (Directory.Exists(Path.Combine(dir, "Tests~")) && Directory.Exists(Path.Combine(dir, "Assets"))) return dir;
        return null;
    }
}
