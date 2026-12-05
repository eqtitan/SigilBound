// Story consistency (story audit 2026-12-03, docs/sigilbound/story/CONSISTENCY_AUDIT.md). docs/sigilbound/story/LORE_BIBLE.md
// is the single source for places, factions and peoples. These checks:
//   - hard: the bible exists, its Names index parses, and every campaign chapter is listed in it;
//   - hard: the story docs and hero stories name no other game, studio or artist (ART_BIBLE section 11, hero-prompts.json bannedTerms);
//   - hard: no two heroes share a display name (HeroDef.ShortName) and no short name is a title ("Sister", "Saint" ...);
//   - hard: one page per region and faction in docs/sigilbound/story/lore/, and every hero a page lists exists;
//   - hard: the login calendar's milestone heroes (Lucan on day 30) match the bible and the roster (and Calendar.Milestones
//     once retention R2 is merged), the Titan is named as the bible names it, every Mythical hero is in the bible;
//   - hard (WARN until 2026-12-05): a chapter line, the Act II intro, a dungeon blurb, the Titan's move lines or a hero story
//     (docs/sigilbound/concepts/*.json "story") capitalizes a word mid-sentence that is not in the bible's index, not a
//     hero's name word and not an element: probably a place or faction the bible doesn't know. Add it to the bible first.
// The open owner decisions are ranked in docs/sigilbound/story/FIX_LIST.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class LoreTests
{
    // A check since 2026-12-05 (0 unknown names in 184 texts): a new name goes into the bible's Names index first.
    public const bool WarnOnly = false;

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
        foreach (var f in new[] { "concepts.json", "new_heroes.json", "new_heroes_6.json", "creatures.json" })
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

        // skill names belong to one hero (audit N-02): no exact or near duplicates ("Sun Hammer" / "Sunhammer")
        var skillDup = GameData.Heroes.SelectMany(h => h.Skills.Select(s => (h.Id, s.Name)))
            .GroupBy(x => Regex.Replace(x.Name.ToLowerInvariant(), @"[^a-z]", "")).Where(g => g.Select(x => x.Id).Distinct().Count() > 1)
            .Select(g => string.Join("/", g.Select(x => $"{x.Id} {x.Name}"))).ToList();
        check(skillDup.Count == 0, "lore: no two heroes share a skill name (spaces and case ignored)" + (skillDup.Count > 0 ? " - " + string.Join("; ", skillDup) : ""));

        // texts to scan
        var texts = new List<(string src, string text)>();
        for (int c = 0; c < GameData.ChapterStory.Length; c++) texts.Add(($"chapter {c + 1}", GameData.ChapterStory[c]));
        texts.Add(("Act II intro", GameData.Act2Intro));
        foreach (var d in Trials.Dungeons) texts.Add(($"dungeon {d.Name}", d.Blurb));
        for (int i = 0; i < GameData.TitanMoveLore.Length; i++) texts.Add(($"titan move {i + 1}", GameData.TitanMoveLore[i]));
        // the Ember Orchard's story (hook A): the 14-6 pop-up, the header, a line per grove, the awakening
        texts.Add(("orchard reveal", Game.OrchardRevealText)); texts.Add(("orchard intro", Game.OrchardIntroText)); texts.Add(("orchard awaken", Game.AwakenText));
        for (int i = 0; i < Game.GroveLore.Length; i++) texts.Add(($"grove {i + 1} {Game.GroveNames[i]}", Game.GroveLore[i]));
        int groves = Game.OrchardStages / Game.OrchardBossEvery;
        check(Game.GroveNames.Length == groves && Game.GroveLore.Length == groves && Game.GroveNames.Distinct().Count() == groves && Game.GroveNames.All(n => n.Length <= 18) && Game.GroveLore.All(l => l.Length <= 150)
              && Game.GroveLore[groves - 1].Contains(GameData.Hero(Game.MythicalId).ShortName),
            $"lore: every Orchard grove has its own short name and a story line of at most 150 characters (it fits the open grove), and the last grove names {GameData.Hero(Game.MythicalId).ShortName} ({groves} groves)");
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
            var all = string.Join("\n", texts.Select(x => x.text)) + "\n" + string.Join("\n", Directory.GetFiles(storyDir, "*.md", SearchOption.AllDirectories).Select(File.ReadAllText));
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
        foreach (var u in unknown) Console.WriteLine((WarnOnly ? "WARN" : "FAIL") + " lore: not in LORE_BIBLE.md: " + u);
        check(WarnOnly || unknown.Count == 0, $"lore: chapter lines and hero stories name only places and factions in the bible ({texts.Count} texts, {unknown.Count} with unknown names{(WarnOnly ? ", WARN mode" : "")}; a new place or faction goes into LORE_BIBLE.md's Names index first)");

        // every hero has a story, except the ones waiting on the owner (FIX_LIST.md K-02)
        var storyIds = new HashSet<string>(texts.Where(x => x.src.Contains(".json:")).Select(x => x.src.Substring(x.src.IndexOf(':') + 1)));
        var noStory = GameData.Heroes.Where(h => !storyIds.Contains(h.Id)).Select(h => h.Id).ToList();
        check(noStory.All(PendingStory.Contains), "lore: every hero has a story in docs/sigilbound/concepts" + (noStory.Count > 0 ? $" (waiting on the owner: {string.Join(", ", noStory.Where(PendingStory.Contains))})" : "")
            + (noStory.Any(i => !PendingStory.Contains(i)) ? " - missing " + string.Join(", ", noStory.Where(i => !PendingStory.Contains(i))) : ""));

        RunPages(check, bp, index);
        RunTieIns(check, bible, index, texts);
    }

    // Heroes whose story is an open owner decision (FIX_LIST.md K-02: Ashmira's comes with the Orchard hook; K-03: Gloam's story is only in ROSTER.md, not yet in the concept data).
    public static readonly HashSet<string> PendingStory = new HashSet<string> { "ashmira", "gloam" };

    // One page per region and faction (docs/sigilbound/story/lore/), and every hero a page lists exists.
    static void RunPages(Action<bool, string> check, string biblePath, List<(string kind, string name)> index)
    {
        var dir = Path.Combine(Path.GetDirectoryName(biblePath), "lore");
        check(Directory.Exists(dir), "lore pages: docs/sigilbound/story/lore exists");
        if (!Directory.Exists(dir)) return;
        var pages = new List<(string file, string title, string text)>();
        foreach (var sub in new[] { "regions", "factions" })
            foreach (var f in Directory.Exists(Path.Combine(dir, sub)) ? Directory.GetFiles(Path.Combine(dir, sub), "*.md") : new string[0])
            {
                var text = File.ReadAllText(f);
                pages.Add(($"{sub}/{Path.GetFileName(f)}", Regex.Match(text, @"^# (.+?)\s*$", RegexOptions.Multiline).Groups[1].Value, text));
            }
        var regionPages = pages.Where(p => p.file.StartsWith("regions/")).ToList();
        var factionPages = pages.Where(p => p.file.StartsWith("factions/")).ToList();
        var noRegion = index.Where(x => x.kind == "region" && !regionPages.Any(p => string.Equals(p.title, x.name, StringComparison.OrdinalIgnoreCase))).Select(x => x.name).ToList();
        check(noRegion.Count == 0, $"lore pages: every region in the bible has a page ({regionPages.Count} region pages)" + (noRegion.Count > 0 ? " - missing " + string.Join(", ", noRegion) : ""));
        var noFaction = index.Where(x => x.kind == "faction" && !factionPages.Any(p => p.title.IndexOf(x.name, StringComparison.OrdinalIgnoreCase) >= 0)).Select(x => x.name).ToList();
        check(noFaction.Count == 0, $"lore pages: every faction in the bible has a page ({factionPages.Count} faction pages)" + (noFaction.Count > 0 ? " - missing " + string.Join(", ", noFaction) : ""));
        var bad = new List<string>();
        foreach (var p in pages)
            foreach (Match m in Regex.Matches(p.text, @"\(`([a-z0-9_]+)`,"))
                if (GameData.Hero(m.Groups[1].Value) == null) bad.Add($"{p.file}: {m.Groups[1].Value}");
        check(bad.Count == 0, "lore pages: every hero a page lists is in the roster" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        var unrouted = pages.Where(p => !File.ReadAllText(Path.Combine(dir, "README.md")).Contains("(" + p.file + ")")).Select(p => p.file).ToList();
        check(File.Exists(Path.Combine(dir, "README.md")) && unrouted.Count == 0, "lore pages: README.md links every page" + (unrouted.Count > 0 ? " - " + string.Join(", ", unrouted) : ""));
    }

    // New content that leans on existing canon: the login calendar's milestone heroes, the Titan, the Mythical tier.
    static void RunTieIns(Action<bool, string> check, string bible, List<(string kind, string name)> index, List<(string src, string text)> texts)
    {
        // milestone heroes: "- milestone: 30 lucan" in the index, the bible's section 9 table names them as the roster does
        var ms = index.Where(x => x.kind == "milestone").Select(x => x.name.Split(' ')).Where(a => a.Length == 2).Select(a => (day: int.Parse(a[0]), id: a[1])).ToList();
        var msBad = ms.Where(m => GameData.Hero(m.id) == null || !Regex.IsMatch(bible, @"^\| " + m.day + @" \| " + Regex.Escape(GameData.Hero(m.id).Name) + @" \|", RegexOptions.Multiline)).Select(m => $"{m.day} {m.id}").ToList();
        check(ms.Count >= 5 && ms.Any(m => m.day == 30 && m.id == "lucan") && msBad.Count == 0,
            "lore: the login calendar's milestone heroes (Lucan on day 30) are roster heroes named as the bible's section 9 names them" + (msBad.Count > 0 ? " - " + string.Join(", ", msBad) : ""));
        var msNoStory = ms.Where(m => !texts.Any(t => t.src.EndsWith(".json:" + m.id))).Select(m => m.id).ToList();
        check(msNoStory.Count == 0, "lore: every milestone hero has a story" + (msNoStory.Count > 0 ? " - " + string.Join(", ", msNoStory) : ""));
        // once retention stage R2 is merged, Calendar.Milestones must match the bible (read by reflection so this compiles before it)
        var cal = typeof(GameData).Assembly.GetType("Sigilbound.Core.Calendar");
        var field = cal?.GetField("Milestones", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (field?.GetValue(null) is System.Collections.IEnumerable list)
        {
            var game = new List<(int, string)>();
            foreach (var o in list)
            {
                var t = o.GetType();
                object day = t.GetField("Day")?.GetValue(o) ?? t.GetProperty("Day")?.GetValue(o), hero = t.GetField("Hero")?.GetValue(o) ?? t.GetProperty("Hero")?.GetValue(o);
                game.Add((Convert.ToInt32(day), hero as string));
            }
            check(game.SequenceEqual(ms.Select(m => (m.day, m.id))), "lore: Calendar.Milestones matches the bible's milestone heroes (" + string.Join(", ", game.Select(g => g.Item1 + " " + g.Item2)) + ")");
        }
        else Console.WriteLine("INFO lore: Calendar.Milestones not in this build (retention R2 not merged); checked the bible's list against the roster only");

        // the Titan: the bible names it exactly as the game does, and no story calls it Hollow or slain
        check(bible.Contains("**" + GameData.Titan.Name + "**"), $"lore: the bible names the Titan as the game does ({GameData.Titan.Name})");
        var titanBad = texts.Where(t => Regex.IsMatch(t.text, @"Hollow Titan|(slay|slain|slew|kill(s|ed)?) (the|a) Titan", RegexOptions.IgnoreCase)).Select(t => t.src).ToList();
        check(titanBad.Count == 0, "lore: no story text calls the Titan Hollow or slain (it is beaten back each day)" + (titanBad.Count > 0 ? " - " + string.Join(", ", titanBad) : ""));

        // Mythical heroes: named in the bible's section 8, and grown in the Ember Orchard (its page names them)
        var orchard = Find("docs/sigilbound/story/lore/regions/the-ember-orchard.md");
        var orchardText = orchard != null ? File.ReadAllText(orchard) : "";
        var myth = GameData.Heroes.Where(h => h.Rarity == Rarity.Mythical).ToList();
        var mythBad = myth.Where(h => !bible.Contains("**" + h.Name + "**") || !orchardText.Contains("`" + h.Id + "`")).Select(h => h.Id).ToList();
        check(myth.Count > 0 && mythBad.Count == 0, $"lore: every Mythical hero is in the bible and on the Ember Orchard page ({string.Join(", ", myth.Select(h => h.ShortName))})" + (mythBad.Count > 0 ? " - " + string.Join(", ", mythBad) : ""));
    }
}
