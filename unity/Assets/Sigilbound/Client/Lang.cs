// The game's language (Core/Loc.cs; docs/sigilbound/standards/ACCESSIBILITY_AND_L10N.md part 2). English for every
// player until translations ship: there is no language setting yet and the phone's language is not read, so nothing
// a player sees changes. For development, -sbLocale=qps (the pseudo-language: accented, ~35% longer text) or
// -sbLocale=<lang> with Resources/Strings/<lang>.json loads a table; PlayerPrefs "sb.locale" keeps a choice for the
// future Settings row.
using System;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Lang
    {
        const string KLocale = "sb.locale";

        // Read once at start-up on the main thread (App.Awake, beside Access.Warm).
        public static void Warm()
        {
            string lang = Loc.English;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-sbLocale=", StringComparison.Ordinal)) lang = a.Substring(10);
            if (lang == Loc.English) lang = PlayerPrefs.GetString(KLocale, Loc.English);
            Set(lang, false);
        }

        // Switch language: loads Resources/Strings/<lang>.json when the language has one; falls back to English when
        // a real language has no table (so a half-set preference never shows keys or blanks).
        public static void Set(string lang, bool save = true)
        {
            lang = Loc.Normalise(lang);
            string json = null;
            if (lang != Loc.English && lang != Loc.Pseudo)
            {
                var asset = Resources.Load<TextAsset>("Strings/" + lang);
                if (asset == null) lang = Loc.English; else json = asset.text;
            }
            Loc.Use(lang, json);
            if (save) { PlayerPrefs.SetString(KLocale, lang); PlayerPrefs.Save(); }
            Ui.ClearStyles();   // cached fits and styles were measured for the old text
        }
    }
}
