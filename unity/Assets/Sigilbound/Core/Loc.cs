// Localization plumbing (docs/sigilbound/standards/ACCESSIBILITY_AND_L10N.md, part 2). Unity-free so Tests~ checks it.
// Nothing here changes what an English player sees: with the language "en" every call returns the English text it was
// given, character for character, and numbers keep the invariant "125,000" style NumText.Full already uses.
//
//  - String table: Loc.T("home.quests.title", "Daily Quests") - the key names the string, the English stays at the call
//    site (readable code, and the fallback when a translation is missing). A language's table is a flat JSON object
//    { "key": "text", "key.one": "...", "key.other": "..." } loaded by the client from Resources/Strings/<lang>.json.
//  - Placeholders are named, never positional: "{n} heroes", "{name} joined" - translators may move them.
//  - Plurals: Loc.P(key, n, one, other) picks the CLDR cardinal category for the language (one, few, many, other...);
//    a table gives key.one / key.few / key.many / key.other as the language needs. English uses one/other.
//  - Numbers and dates: Loc.Num / Loc.Date format for the language's culture (en stays invariant).
//  - Right-to-left: Loc.Rtl says when a layout should mirror (Arabic, Hebrew, Persian, Urdu); not used yet.
//  - Pseudo-language "qps" (development only, -sbLocale=qps): every drawn string is accented and padded about 35%
//    (German runs about +30% over English), so the smoke tour's SBFIT lines show which labels would be cut. Keyed
//    strings are wrapped [like this], text that never went through T «like this», so a screenshot shows what is left
//    to extract.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sigilbound.Core
{
    public enum PluralCat { Zero, One, Two, Few, Many, Other }

    public static class Loc
    {
        public const string English = "en", Pseudo = "qps";
        // Languages a layout must mirror for.
        public static readonly string[] RtlLanguages = { "ar", "he", "fa", "ur" };
        // Planning factors: how much longer a typical UI string runs than English (IBM/W3C guidance for short strings,
        // rounded up). The layout budget is German's 1.3 (UI_STANDARD.md 2: room for 30% longer text).
        public static readonly Dictionary<string, double> Expansion = new Dictionary<string, double>
        {
            ["de"] = 1.30, ["fr"] = 1.20, ["es"] = 1.20, ["it"] = 1.20, ["pt"] = 1.25, ["ru"] = 1.25, ["pl"] = 1.30,
            ["tr"] = 1.25, ["nl"] = 1.25, ["ja"] = 0.60, ["ko"] = 0.70, ["zh"] = 0.55, ["ar"] = 1.25, [Pseudo] = 1.35,
        };

        static string _lang = English;
        static Dictionary<string, string> _table;
        static CultureInfo _culture = CultureInfo.InvariantCulture;

        public static string Lang => _lang;
        public static bool IsEnglish => _lang == English;
        public static bool IsPseudo => _lang == Pseudo;
        public static bool Rtl => Array.IndexOf(RtlLanguages, _lang) >= 0;

        // Switch language. table: the language's flat JSON object (null for English and the pseudo-language).
        // An unknown or empty language falls back to English. Returns the language in use.
        public static string Use(string lang, string tableJson = null)
        {
            lang = Normalise(lang);
            _lang = lang;
            _table = null;
            _pseudoCache.Clear();
            if (!string.IsNullOrEmpty(tableJson) && lang != English && lang != Pseudo)
            {
                var parsed = Json.Parse(tableJson) as Dictionary<string, object>;
                if (parsed != null)
                {
                    _table = new Dictionary<string, string>(parsed.Count, StringComparer.Ordinal);
                    foreach (var kv in parsed) if (kv.Value is string s) _table[kv.Key] = s;
                }
            }
            _culture = CultureFor(lang);
            return _lang;
        }

        // "de-DE" -> "de", "EN" -> "en", "" -> "en". Keeps the pseudo-language.
        public static string Normalise(string lang)
        {
            if (string.IsNullOrWhiteSpace(lang)) return English;
            lang = lang.Trim().ToLowerInvariant().Replace('_', '-');
            int dash = lang.IndexOf('-');
            if (dash > 0) lang = lang.Substring(0, dash);
            foreach (char c in lang) if (c < 'a' || c > 'z') return English;
            return lang.Length >= 2 && lang.Length <= 3 ? lang : English;
        }

        static CultureInfo CultureFor(string lang)
        {
            if (lang == English || lang == Pseudo) return CultureInfo.InvariantCulture;
            try { return CultureInfo.GetCultureInfo(lang); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }

        // ---------- strings ----------
        // The text for key in the current language; english when the language is English or the key is missing.
        public static string T(string key, string english)
        {
            if (_lang == English) return english;
            if (_lang == Pseudo) return Wordy(english) ? PseudoOf(english, true) : english;
            return _table != null && key != null && _table.TryGetValue(key, out var s) && !string.IsNullOrEmpty(s) ? s : english;
        }

        // T, then fills named placeholders: Loc.F("quest.win", "Win {n} battles", ("n", 5)).
        public static string F(string key, string english, params (string name, object value)[] args) => Fill(T(key, english), args);

        // Plural: one / other English forms (each may hold {n}); a table may give key.zero/one/two/few/many/other.
        public static string P(string key, long n, string one, string other)
        {
            var cat = Plural(_lang, n);
            string english = n == 1 ? one : other, text;
            if (_lang == English) text = english;
            else if (_lang == Pseudo) text = PseudoOf(english, true);
            else text = Lookup(key + "." + Name(cat)) ?? Lookup(key + ".other") ?? english;
            return Fill(text, ("n", Num(n)));
        }

        static string Lookup(string key) => _table != null && _table.TryGetValue(key, out var s) && !string.IsNullOrEmpty(s) ? s : null;
        public static string Name(PluralCat c) => c.ToString().ToLowerInvariant();

        // Replaces {name} with each value (numbers through Num). Unknown placeholders stay as written.
        public static string Fill(string text, params (string name, object value)[] args)
        {
            if (string.IsNullOrEmpty(text) || args == null || args.Length == 0 || text.IndexOf('{') < 0) return text;
            var sb = new StringBuilder(text);
            foreach (var (name, value) in args)
            {
                string v = value switch { int i => Num(i), long l => Num(l), null => "", _ => Convert.ToString(value, _culture) };
                sb.Replace("{" + name + "}", v);
            }
            return sb.ToString();
        }

        // ---------- numbers and dates ----------
        // Whole numbers with the language's group separator: en "125,000" (as NumText.Full), de "125.000", fr "125 000".
        public static string Num(long n) => n.ToString("N0", _culture);
        public static string Date(DateTime d) => _lang == English || _lang == Pseudo ? d.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : d.ToString("d", _culture);

        // ---------- plural rules (CLDR cardinal, integers) ----------
        public static PluralCat Plural(string lang, long n)
        {
            long a = Math.Abs(n), m10 = a % 10, m100 = a % 100;
            switch (Normalise(lang))
            {
                case "ja": case "ko": case "zh": case "th": case "vi": case "id": case "ms":
                    return PluralCat.Other;
                case "fr": case "hi":
                    return a == 0 || a == 1 ? PluralCat.One : a != 0 && a % 1000000 == 0 ? PluralCat.Many : PluralCat.Other;
                case "pt":
                    return a == 0 || a == 1 ? PluralCat.One : a != 0 && a % 1000000 == 0 ? PluralCat.Many : PluralCat.Other;
                case "es": case "it":
                    return a == 1 ? PluralCat.One : a != 0 && a % 1000000 == 0 ? PluralCat.Many : PluralCat.Other;
                case "ru": case "uk": case "be":
                    if (m10 == 1 && m100 != 11) return PluralCat.One;
                    if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return PluralCat.Few;
                    return PluralCat.Many;
                case "pl":
                    if (a == 1) return PluralCat.One;
                    if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return PluralCat.Few;
                    return PluralCat.Many;
                case "cs": case "sk":
                    return a == 1 ? PluralCat.One : a >= 2 && a <= 4 ? PluralCat.Few : PluralCat.Other;
                case "ar":
                    if (a == 0) return PluralCat.Zero;
                    if (a == 1) return PluralCat.One;
                    if (a == 2) return PluralCat.Two;
                    if (m100 >= 3 && m100 <= 10) return PluralCat.Few;
                    if (m100 >= 11 && m100 <= 99) return PluralCat.Many;
                    return PluralCat.Other;
                default:   // en, de, nl, sv, da, nb, tr, el, hu, fi, et ...: one / other
                    return a == 1 ? PluralCat.One : PluralCat.Other;
            }
        }

        // ---------- pseudo-language ----------
        // What the client draws: the text unchanged, except in the pseudo-language, where text that never went
        // through T is pseudo'd too (marked «...»). Cheap when not pseudo: one comparison, the same string back.
        public static string Show(string text)
        {
            if (_lang != Pseudo || string.IsNullOrEmpty(text) || !Wordy(text)) return text;
            if (text[0] == '[' || text[0] == '«') return text;   // already pseudo'd by T, or by an earlier Show
            return PseudoOf(text, false);
        }

        // Text a translation would change: at least three letters outside tags and placeholders. Numbers ("5,000", "9"),
        // rarity letters ("L") and "Lv" stay as they are, so the pseudo-language does not report them as cut (the first
        // pseudo tour, run 47503687463, counted every top-bar number and badge as an overflow).
        public static bool Wordy(string text)
        {
            int letters = 0; bool skip = false;
            foreach (char c in text)
            {
                if (c == '<' || c == '{') skip = true;
                else if (c == '>' || c == '}') skip = false;
                else if (!skip && char.IsLetter(c) && ++letters >= 3) return true;
            }
            return false;
        }

        static readonly Dictionary<string, string> _pseudoCache = new Dictionary<string, string>(StringComparer.Ordinal);
        static string PseudoOf(string text, bool keyed)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var cacheKey = keyed ? "\u0001" + text : text;
            if (_pseudoCache.TryGetValue(cacheKey, out var hit)) return hit;
            var s = PseudoText(text, keyed);
            if (_pseudoCache.Count > 4000) _pseudoCache.Clear();
            return _pseudoCache[cacheKey] = s;
        }

        // Accents every letter with a Latin-1 look-alike (Cinzel, the display face, covers Latin-1, so headings keep
        // their face) and repeats about every third letter, which runs ~35% wider. {placeholders}, <rich tags>,
        // digits and symbols are kept. keyed: [..] around keyed text, «..» around text that skipped T.
        public static string PseudoText(string text, bool keyed)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length * 2);
            sb.Append(keyed ? '[' : '«');
            int letters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '<' || c == '{')
                {
                    char close = c == '<' ? '>' : '}';
                    int end = text.IndexOf(close, i);
                    if (end > i) { sb.Append(text, i, end - i + 1); i = end; continue; }
                }
                if (c < 128 && char.IsLetter(c))
                {
                    char a = Accent(c);
                    sb.Append(a);
                    if (++letters % 3 == 0) sb.Append(a);
                }
                else sb.Append(c);
            }
            sb.Append(keyed ? ']' : '»');
            return sb.ToString();
        }

        const string Plain = "AaCcEeIiNnOoUuYy";
        const string Accented = "ÅåÇçÉéÎîÑñÖöÜüÝý";
        static char Accent(char c) { int i = Plain.IndexOf(c); return i < 0 ? c : Accented[i]; }
    }
}
