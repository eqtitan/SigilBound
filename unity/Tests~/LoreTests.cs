// Story consistency (story audit 2026-12-03, docs/sigilbound/story/CONSISTENCY_AUDIT.md). docs/sigilbound/story/LORE_BIBLE.md
// is the single source for places, factions and peoples. These checks:
//   - hard: the bible exists, its Names index parses, and every campaign chapter is listed in it;
//   - hard: the story docs and hero stories name no other game, studio or artist (ART_BIBLE section 11, hero-prompts.json bannedTerms);
//   - hard: no two heroes share a display name (HeroDef.ShortName) and no short name is a title ("Sister", "Saint" ...);
//   - WARN (prints, never fails): a chapter line, the Act II intro, a dungeon blurb, the Titan's move lines or a hero story
//     (docs/sigilbound/concepts/*.json "story") capitalizes a word mid-sentence that is not in the bible's index, not a
//     hero's name word and not an element: probably a place or faction the bible doesn't know. Add it to the bible first.
// Switch the WARN to a check once the owner has answered the audit's open proposals (CONSISTENCY_AUDIT.md section 6).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class LoreTests
{
    public const bool WarnOnly = true;

    static string Find(string rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, rel);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    // The bible's "## Names index": lines "- kind: Name".
    public static List<(string kind, string name)> ParseIndex(string bible)
    {
        var list = new List<(string, string)>();
        int at = bible.IndexOf("\n## Names index", StringComparison.Ordinal);
        if (at < 0) return list;
        foreach (Match m in Regex.Matches(bible.Substring(at), @"^- ([a-z]+): (.+?)\s*$", RegexOptions.Multiline))
            list.Add((m.Groups[1].Value, m.Groups[2].Value));
        return list;
    }

    // Capitalized words that are not the first word of a sentence, split at hyphens, with a trailing 's dropped.
    public static IEnumerable<string> MidSentenceNames(string text)
    {
        foreach (Match m in Regex.Matches(text, @"[A-Z][A-Za-z'’\-]*"))
        {
            if (m.Index > 0 && char.IsLetter(text[m.Index - 1])) continue;
            int i = m.Index - 1;
            while (i >= 0 && (text[i] == ' ' || text[i] == '"' || text[i] == '“' || text[i] == '(' || text[i] == '*')) i--;
            if (i < 0 || ".!?:;…\n".IndexOf(text[i]) >= 0) continue;   // sentence start
            var w = Regex.Replace(m.Value, @"['’]s?$", "");
            foreach (var part in w.Split('-'))
                if (part.Length > 1 && char.IsUpper(part[0])) yield return part;
        }
    }

    public static HashSet<string> KnownWords(IEnumerable<(string kind, string name)> index)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "I", "II", "III", "Act", "Hard", "Normal", "Auto", "XP", "HP", "ATK", "DEF", "SPD" };
        foreach (var (_, name) in index) foreach (var w in name.Split(' ', '-')) known.Add(w);
        foreach (var h in GameData.Heroes.Append(GameData.Titan)) foreach (var w in h.Name.Split(' ', '-', ',')) if (w.Length > 0) known.Add(w);
        foreach (var e in GameData.Elements) known.Add(e.ToString());
        return known;
    }

    // Hero stories in the concept files, by id ("id" then "story" in the same object, in file order).
    static IEnumerable<(string src, string text)> ConceptStories(string dir)
    {
        foreach (var f in new[] { "concepts.json", "new_heroes.json", "new_heroes_6.json" })
        {
            var p = Path.Combine(dir, f); if (!File.Exists(p)) continue;
            string id = "?";
            foreach (Match m in Regex.Matches(File.ReadAllText(p), "\"(id|story)\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                if (m.Groups[1].Value == "id") id = m.Groups[2].Value;
                else yield return ($"{f}:{id}", Regex.Unescape(m.Groups[2].Value));
            }
        }
    }

    public static void Run(Action<bool, string> check)
    {
        var bp = Find("docs/sigilbound/story/LORE_BIBLE.md");
        check(bp != null, "lore: docs/sigilbound/story/LORE_BIBLE.md exists");
        if (bp == null) return;
        var bible = File.ReadAllText(bp);
        var index = ParseIndex(bible);
        check(index.Count >= 50, $"lore: the bible's Names index parses ({index.Count} names)");
        var regions = new HashSet<string>(index.Where(x => x.kind == "region").Select(x => x.name), StringComparer.OrdinalIgnoreCase);
        var missing = GameData.Chapters.Where(c => !regions.Contains(c)).ToList();
        check(missing.Count == 0, "lore: every campaign chapter is a region in the bible" + (missing.Count > 0 ? " - missing " + string.Join(", ", missing) : ""));

        // the parser itself
        var t = MidSentenceNames("The Hollow came. They met Bram at Foo Keep's gate, near Ember-Grove. “Run,” said Wren.").ToList();
        check(t.SequenceEqual(new[] { "Hollow", "Bram", "Foo", "Keep", "Ember", "Grove", "Wren" }), "lore: mid-sentence names skip sentence starts, split hyphens and drop 's (got " + string.Join(",", t) + ")");

        // display names: unique, never a title (HeroDef.ShortName, audit C-01)
        var shorts = GameData.Heroes.GroupBy(h => h.ShortName).Where(g => g.Count() > 1).Select(g => g.Key + ": " + string.Join("/", g.Select(h => h.Id))).ToList();
        check(shorts.Count == 0, "lore: no two heroes share a short name" + (shorts.Count > 0 ? " - " + string.Join("; ", shorts) : ""));
        var titled = GameData.Heroes.Where(h => HeroDef.Titles.Contains(h.ShortName)).Select(h => h.Id).ToList();
        check(titled.Count == 0 && GameData.Hero("wren").ShortName == "Wren" && GameData.Hero("wick").ShortName == "Wick" && GameData.Hero("vaelith").ShortName == "Vaelith",
            "lore: short names skip titles (Sister Wren is Wren, Saint Wick is Wick)" + (titled.Count > 0 ? " - " + string.Join(", ", titled) : ""));

        // texts to scan
        var texts = new List<(string src, string text)>();
        for (int c = 0; c < GameData.ChapterStory.Length; c++) texts.Add(($"chapter {c + 1}", GameData.ChapterStory[c]));
        texts.Add(("Act II intro", GameData.Act2Intro));
        foreach (var d in Trials.Dungeons) texts.Add(($"dungeon {d.Name}", d.Blurb));
        for (int i = 0; i < GameData.TitanMoveLore.Length; i++) texts.Add(($"titan move {i + 1}", GameData.TitanMoveLore[i]));
        var cdir = Path.GetDirectoryName(Find("docs/sigilbound/concepts/concepts.json") ?? "");
        int stories = 0;
        if (!string.IsNullOrEmpty(cdir)) foreach (var s in ConceptStories(cdir)) { texts.Add(s); stories++; }
        check(stories >= 150, $"lore: hero stories found in docs/sigilbound/concepts ({stories})");

        // no other game, studio or artist in any of it, nor in the story docs
        var pp = Find("docs/sigilbound/art/heroes/hero-prompts.json");
        if (pp != null)
        {
            var banned = Regex.Match(File.ReadAllText(pp), "\"bannedTerms\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline).Groups[1].Value;
            var terms = Regex.Matches(banned, "\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant()).ToList();
            var storyDir = Path.GetDirectoryName(bp);
            var all = string.Join("\n", texts.Select(x => x.text)) + "\n" + string.Join("\n", Directory.GetFiles(storyDir, "*.md").Select(File.ReadAllText));
            var low = all.ToLowerInvariant();
            var hits = terms.Where(b => Regex.IsMatch(low, @"\b" + Regex.Escape(b) + @"\b")).ToList();
            check(terms.Count >= 10 && hits.Count == 0, $"lore: story text names no other game, studio or artist ({terms.Count} banned terms){(hits.Count > 0 ? " - " + string.Join(", ", hits) : "")}");
        }

        var known = KnownWords(index);
        check(!known.Contains("Foo") && known.Contains("Saltreach") && known.Contains("Wren") && known.Contains("Flame"), "lore: the known names come from the bible, the heroes and the elements (a made-up place is unknown)");
        var unknown = new List<string>();
        foreach (var (src, text) in texts)
        {
            var bad = MidSentenceNames(text).Where(w => !known.Contains(w)).Distinct().ToList();
            if (bad.Count > 0) unknown.Add($"{src}: {string.Join(", ", bad)}");
        }
        foreach (var u in unknown) Console.WriteLine("WARN lore: not in LORE_BIBLE.md: " + u);
        check(WarnOnly || unknown.Count == 0, $"lore: chapter lines and hero stories name only places and factions in the bible ({texts.Count} texts, {unknown.Count} with unknown names{(WarnOnly ? ", WARN mode" : "")})");
    }
}
