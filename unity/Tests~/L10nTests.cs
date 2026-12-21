// Localization readiness (docs/sigilbound/standards/ACCESSIBILITY_AND_L10N.md part 2; Core/Loc.cs, Client/Lang.cs):
// English is unchanged character for character; plural rules, number formats and tables work; the pseudo-language
// runs at least 30% wider than English (the German budget) and keeps placeholders and rich-text tags; the client draws
// every Ui text path through Loc.Show and reads no phone language yet; and two ratchets that may only go down: the
// key labels a German-length string would cut, and the player-facing literals still written straight into Ui calls.
// `dotnet run -c Release -- l10n` runs only these; `-- strings` prints the literal inventory (file, line, text) as TSV.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class L10nTests
{
    // Ratchets (lower them when strings move into the table or labels get room; never raise them).
    public const int MaxGermanCuts = 1;          // key labels cut with an ellipsis at Default size and German length
    public const int MaxRawUiLiterals = 360;     // player-facing literals written straight into Ui / Toast calls

    public static void Run(Action<bool, string> check)
    {
        try { Checks(check); }
        finally { Loc.Use(Loc.English); }   // every other test sees English
    }

    static void Checks(Action<bool, string> check)
    {
        // ---------- English unchanged ----------
        Loc.Use(Loc.English);
        const string quests = "Daily Quests";
        check(ReferenceEquals(Loc.T("home.quests.title", quests), quests) && Loc.IsEnglish && !Loc.Rtl,
            "l10n: English returns the call site's own text (same string, no lookup)");
        check(Loc.P("hero.count", 1, "{n} hero", "{n} heroes") == "1 hero" && Loc.P("hero.count", 5, "{n} hero", "{n} heroes") == "5 heroes"
              && Loc.P("hero.count", 1250, "{n} hero", "{n} heroes") == "1,250 heroes",
            "l10n: English plurals pick one / other and format the count");
        check(Loc.Num(125000) == NumText.Full(125000) && Loc.Num(0) == "0" && Loc.F("quest.win", "Win {n} battles", ("n", 5)) == "Win 5 battles",
            "l10n: English numbers match NumText.Full (\"125,000\") and named placeholders fill");
        check(Loc.Show("Summon") == "Summon" && ReferenceEquals(Loc.Show(quests), quests), "l10n: Show leaves English text alone (the client's hot path)");
        check(Loc.Normalise("de-DE") == "de" && Loc.Normalise("PT_br") == "pt" && Loc.Normalise("") == "en" && Loc.Normalise("1x") == "en" && Loc.Normalise("qps") == "qps",
            "l10n: language codes normalise (de-DE -> de; junk -> en)");

        // ---------- plural rules (CLDR cardinal) ----------
        PluralCat P(string l, long n) => Loc.Plural(l, n);
        bool ru = P("ru", 1) == PluralCat.One && P("ru", 2) == PluralCat.Few && P("ru", 5) == PluralCat.Many && P("ru", 11) == PluralCat.Many && P("ru", 21) == PluralCat.One && P("ru", 22) == PluralCat.Few && P("ru", 112) == PluralCat.Many;
        bool pl = P("pl", 1) == PluralCat.One && P("pl", 22) == PluralCat.Few && P("pl", 25) == PluralCat.Many && P("pl", 12) == PluralCat.Many && P("pl", 21) == PluralCat.Many;
        bool ar = P("ar", 0) == PluralCat.Zero && P("ar", 1) == PluralCat.One && P("ar", 2) == PluralCat.Two && P("ar", 3) == PluralCat.Few && P("ar", 11) == PluralCat.Many && P("ar", 100) == PluralCat.Other;
        bool other = P("fr", 0) == PluralCat.One && P("fr", 2) == PluralCat.Other && P("de", 0) == PluralCat.Other && P("de", 1) == PluralCat.One && P("ja", 1) == PluralCat.Other && P("cs", 3) == PluralCat.Few;
        check(ru && pl && ar && other, $"l10n: plural rules for ru {ru}, pl {pl}, ar {ar}, fr/de/ja/cs {other}");

        // ---------- a table ----------
        const string de = "{\"home.quests.title\":\"Tägliche Aufträge\",\"hero.count.one\":\"{n} Held\",\"hero.count.other\":\"{n} Helden\",\"empty\":\"\"}";
        Loc.Use("de", de);
        bool deCulture = HasCulture("de");
        check(Loc.Lang == "de" && Loc.T("home.quests.title", quests) == "Tägliche Aufträge" && Loc.T("missing.key", "Summon") == "Summon" && Loc.T("empty", "Back") == "Back",
            "l10n: a table translates its keys; a missing or empty key falls back to English, never to the key");
        check(Loc.P("hero.count", 1, "{n} hero", "{n} heroes") == "1 Held" && Loc.P("hero.count", 2, "{n} hero", "{n} heroes") == "2 Helden"
              && (!deCulture || Loc.Num(125000) == "125.000"),
            $"l10n: table plurals use the language's categories; German groups digits with a dot ({Loc.Num(125000)}; culture data {(deCulture ? "present" : "absent here")})");
        Loc.Use("ar", "{}");
        check(Loc.Rtl && Loc.T("x", "Back") == "Back", "l10n: Arabic reports right-to-left (layouts mirror later) and falls back to English text");

        // ---------- pseudo-language: the German budget ----------
        Loc.Use(Loc.Pseudo);
        string[] samples = { "Daily Quests", "Summon", "Heroes", "Continue", "Achievements", "Hold to release", "Rank up all", "Win 5 battles", "Challenge the Titan", "Upgrade gear 3 times", "How to play", "Claim" };
        double worst = samples.Min(s => Accessibility.ApproxWidth(Loc.T("k", s), 14, false) / Accessibility.ApproxWidth(s, 14, false));
        check(worst >= Loc.Expansion["de"], $"l10n: pseudo-language text runs at least {Loc.Expansion["de"]:0.00}x English (narrowest sample {worst:0.00}x)");
        string tagged = Loc.PseudoText("<color=#B0A48F>Win {n} battles</color> 3/5", true);
        check(tagged.StartsWith("[") && tagged.EndsWith("]") && tagged.Contains("<color=#B0A48F>") && tagged.Contains("{n}") && tagged.Contains("</color>") && tagged.Contains("3/5"),
            $"l10n: pseudo text keeps rich-text tags, placeholders and digits ({tagged})");
        string raw = Loc.Show("Summon"), keyed = Loc.T("nav.summon", "Summon");
        check(raw.StartsWith("«") && keyed.StartsWith("[") && Loc.Show(keyed) == keyed && Loc.Show(raw) == raw,
            "l10n: in the pseudo-language keyed text shows [..] and text that skipped the table «..» (a screenshot shows what is left)");
        check(Loc.Show("5,000") == "5,000" && Loc.Show("L") == "L" && Loc.Show("Lv") == "Lv" && Loc.Show("<b>12</b>") == "<b>12</b>" && Loc.Show("2 left") != "2 left",
            "l10n: the pseudo-language leaves numbers, rarity letters and 'Lv' alone (they don't change in translation), and changes words");
        Loc.Use(Loc.English);

        // ---------- German-length key labels (Default size): shrink or cut ----------
        var cuts = GermanReport(out var shrunk, out int total);
        check(cuts.Count <= MaxGermanCuts, $"l10n: at German length {cuts.Count}/{total} key labels are cut (ratchet {MaxGermanCuts}), {shrunk.Count} shrink to fit: cut " + (cuts.Count == 0 ? "none" : string.Join(", ", cuts)));

        // ---------- client wiring ----------
        string dir = ClientDir();
        if (dir == null) { check(true, "l10n: client sources not found here (skipped)"); return; }
        string ui = File.ReadAllText(Path.Combine(dir, "Ui.cs")), app = File.ReadAllText(Path.Combine(dir, "App.cs")), lang = File.ReadAllText(Path.Combine(dir, "Lang.cs"));
        string Body(string from) { int a = ui.IndexOf(from, StringComparison.Ordinal); if (a < 0) return ""; int b = ui.IndexOf("\n        }", a, StringComparison.Ordinal); return b < 0 ? ui.Substring(a) : ui.Substring(a, b - a); }
        var helpers = new[] { "public static void Text(", "public static void TextOnArt(", "public static void FitText(", "public static bool Button(" };
        var missing = helpers.Where(h => !Body(h).Contains("text = Loc.Show(text);")).ToList();
        check(missing.Count == 0, "l10n: every Ui text helper draws through Loc.Show (pseudo-language reaches all text): " + (missing.Count == 0 ? "ok" : "missing in " + string.Join(", ", missing)));
        check(app.Contains("Lang.Warm();") && lang.Contains("-sbLocale=") && !lang.Contains("systemLanguage") && lang.Contains("lang = Loc.English; else json = asset.text;"),
            "l10n: the client starts in English (no phone-language detection until translations ship; a language without a table falls back to English)");

        // ---------- the pseudo-language tour in CI (workflow_dispatch input "locale") ----------
        string wfPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(dir)))) ?? "", ".github", "workflows", "sigilbound-unity.yml");
        if (File.Exists(wfPath))
        {
            string wf = File.ReadAllText(wfPath);
            int passes = wf.Split(new[] { "\"${LOC[@]}\"" }, StringSplitOptions.None).Length - 1;
            check(wf.Contains("      locale:") && wf.Contains("inputs.locale") && passes >= 2 && wf.Contains("LOC=(\"-sbLocale=$SB_LOCALE\")"),
                $"l10n: a dispatch with locale=qps runs the phone and matrix tours in the pseudo-language ({passes} tours pass -sbLocale)");
        }
        else check(true, "l10n: workflow not found here (skipped)");

        // ---------- literal inventory ratchet ----------
        var lits = Inventory(dir);
        check(lits.Count <= MaxRawUiLiterals, $"l10n: {lits.Count} player-facing literals still written straight into Ui/Toast calls (ratchet {MaxRawUiLiterals}; `-- strings` lists them)");
    }

    static bool HasCulture(string name)
    {
        try { var c = CultureInfo.GetCultureInfo(name); return c.NumberFormat.NumberGroupSeparator == "."; }
        catch (CultureNotFoundException) { return false; }
    }

    // Key labels (as in AccessibilityTests' Extra-large list: size and rect from the source) drawn at Default size with
    // text 30% wider than English: fits, shrinks (down to TextFit.Floor) or is cut with an ellipsis.
    public static List<string> GermanReport(out List<string> shrunk, out int total)
    {
        string longestAlly = GameData.Heroes.Select(h => h.ShortName).OrderByDescending(s => s.Length).First();
        var labels = new (string where, string text, double w, double h, int size, bool serif)[]
        {
            ("nav label", "Friends", 390 / 6.0, 22, 12, true),
            ("nav label", "Summon", 390 / 6.0, 22, 12, true),
            ("nav label", "Heroes", 390 / 6.0, 22, 12, true),
            ("battle HUD name tag", longestAlly, 126, 16, 11, false),
            ("battle banner", "Wave 3!", 390, 30, 19, true),
            ("results hero name", longestAlly, 120, 22, 15, false),
            ("results level line", "Level up!  Lv 60", 120, 16, 12, false),
            ("stage row label", "Boss 10-6", 150, 22, 13, false),
            ("stage row stop name", "The Ember Throne", 170, 20, 12, false),
            ("hero list name", longestAlly + "  #4", 250, 22, 14, false),
            ("hero list line", "Lv 60 · Legendary · Shadow · Attack", 250, 20, 12, false),
            ("release button", "Hold to release 12", 358 - 114 - 8, 44, 15, true),
            ("rank up button", "Hold: Rank up 4", 358, 48, 16, true),
            ("climb summary line", "12 fights in all", 300, 16, 11, false),
            ("climb summary button", "Keep climbing", 175, 44, 15, true),
            ("home quest line", "0/4 · 3,000 gold, 1 Mystic Shard", 215, 20, 13, false),
            ("home achievements line", "0/17 claimed · rewards for milestones", 230, 20, 13, false),
            ("daily login button", "Claim", 92, 34, 14, true),
            ("home continue button", "Continue · Stage 15-6", 330, 44, 16, true),
        };
        var cuts = new List<string>(); shrunk = new List<string>(); total = labels.Length;
        foreach (var s in labels)
        {
            double pad = s.where.Contains("button") ? 2 * (6 + Math.Min(18, s.h * 0.3)) : 0;
            double Measure(string t, int px) => Accessibility.ApproxWidth(t, px, s.serif) * Loc.Expansion["de"];
            int top = Accessibility.TextSize(s.size, Accessibility.DefaultTextSize), floor = TextFit.Floor(top);
            var (px, shown) = TextFit.Fit(s.text, s.w - pad, top, floor, Measure);
            if (shown != s.text) cuts.Add($"{s.where} \"{s.text}\"");
            else if (px < top) shrunk.Add($"{s.where} {top}->{px}");
        }
        return cuts;
    }

    static string ClientDir()
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        return root == null ? null : Path.Combine(root, "Assets", "Sigilbound", "Client");
    }

    // Literals passed straight to a drawing call: Ui.Text/Heading/Banner/Button/TextOnArt/FitText/PlainText(rect, "...")
    // and Toast("..."), plus interpolated $"..." ones. Strings with no letters ("·", "+", "0/5") are not counted.
    static readonly Regex Call = new Regex(@"(?:Ui\.(?:Text|Heading|Banner|Button|TextOnArt|FitText|PlainText)\s*\([^;""]*?,\s*|Toast\s*\(\s*)\$?@?""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled);
    public static List<(string file, int line, string text)> Inventory(string dir)
    {
        var list = new List<(string, int, string)>();
        foreach (var path in Directory.GetFiles(dir, "*.cs").OrderBy(p => p, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            if (name == "ShotsMode.cs" || name == "PerfOverlay.cs" || name == "TearProbe.cs" || name == "App.DebugMenu.cs") continue;   // dev tools, never shown to players (DebugMenu: tester builds only, SB_STORE leaves it out)
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//")) continue;
                foreach (Match m in Call.Matches(lines[i]))
                {
                    string t = m.Groups[1].Value;
                    if (Regex.IsMatch(Regex.Replace(t, @"\{[^}]*\}|<[^>]*>", ""), "[A-Za-z]{2,}")) list.Add((name, i + 1, t));
                }
            }
        }
        return list;
    }

    public static void PrintInventory()
    {
        var dir = ClientDir();
        if (dir == null) { Console.WriteLine("client sources not found"); return; }
        Console.WriteLine("file\tline\ttext");
        foreach (var (f, l, t) in Inventory(dir)) Console.WriteLine($"{f}\t{l}\t{t.Replace('\t', ' ')}");
    }
}
