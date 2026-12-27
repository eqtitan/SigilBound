// The UI/UX consistency review's 14 design rules (reviews/ux_consistency.md), as checks. The client can't run
// here, so most are source checks like UxTests; the layout rule runs the real rect arithmetic (Core/UiLayout.cs)
// at the three reference widths (640 = 4:3 tablet, 1067 = 16:9, 1422 = 21:9) and asserts nothing overlaps or is
// cut. Each check names its rule.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class UxRulesTests
{
    static string Between(string src, string from, string to)
    {
        int a = src.IndexOf(from, StringComparison.Ordinal); if (a < 0) return "";
        int b = src.IndexOf(to, a + from.Length, StringComparison.Ordinal); return b < 0 ? src.Substring(a) : src.Substring(a, b - a);
    }
    // A method's body: from its signature to the next method at the same indent (8 spaces).
    static double Ui_Contrast(int r, int g, int b)
    {
        double L(int c) { double v = c / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        double la = 0.2126 * L(r) + 0.7152 * L(g) + 0.0722 * L(b), lb = 0.2126 * L(0x0b) + 0.7152 * L(0x0d) + 0.0722 * L(0x10);
        return (la + 0.05) / (lb + 0.05);
    }
    static float ExtrasFootH(string src) { var m = Regex.Match(src, @"SkillTomesFootH = (\d+)"); return m.Success ? float.Parse(m.Groups[1].Value) : 0; }
    static string Method(string src, string sig)
    {
        int a = src.IndexOf(sig, StringComparison.Ordinal); if (a < 0) return "";
        int b = src.IndexOf("\n        }", a, StringComparison.Ordinal);
        return b < 0 ? src.Substring(a) : src.Substring(a, b - a);
    }
    // Code without // comments (so a comment quoting an old label doesn't count).
    static string Code(string src) => string.Join("\n", src.Split('\n').Select(l => { int i = l.IndexOf("//", StringComparison.Ordinal); return i >= 0 && !InString(l, i) ? l.Substring(0, i) : l; }));
    static bool InString(string line, int idx) { bool q = false; for (int i = 0; i < idx; i++) { if (line[i] == '\\') { i++; continue; } if (line[i] == '"') q = !q; } return q; }
    // The string literals in code, with C# escapes decoded (▶ counts as the glyph it draws).
    static IEnumerable<string> Literals(string code)
    {
        foreach (Match m in Regex.Matches(code, "\"((?:[^\"\\\\\\n]|\\\\.)*)\""))
        {
            string s = Regex.Replace(m.Groups[1].Value, @"\\u([0-9A-Fa-f]{4})", x => ((char)Convert.ToInt32(x.Groups[1].Value, 16)).ToString());
            yield return s.Replace("\\n", "\n").Replace("\\\"", "\"");
        }
    }

    public static void Run(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "ux rules: client sources not found here (skipped)"); return; }
        string dir = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string Src(string f) => File.ReadAllText(Path.Combine(dir, f));
        var files = Directory.GetFiles(dir, "*.cs").ToDictionary(Path.GetFileName, File.ReadAllText);
        var code = files.ToDictionary(kv => kv.Key, kv => Code(kv.Value));
        string all = string.Join("\n", code.Values);
        string ui = Src("Ui.cs"), app = Src("App.cs"), bc = Src("BattleController.cs"), climb = Src("AutoClimbUi.cs"), screens = Src("Screens.cs"), prep = Src("PrepScreens.cs"),
            trials = Src("TrialsScreens.cs"), extras = Src("ExtrasScreens.cs"), modes = Src("ModesScreen.cs"), map = Src("WorldMap.cs"), set = Src("SettingsScreen.cs"), upd = Src("Updater.cs");

        // ---------- rule 1: tap size ----------
        var button = Method(ui, "public static bool Button(Rect r, string text");
        check(ui.Contains("public static Rect HitRect(Rect r)") && button.Contains("var hitR = HitRect(r);") && button.Contains("GUI.Button(hitR,") && button.Contains("Held(hitR)"),
            "ux rule 1: every Ui.Button taps over at least Ui.Tap on each side (a smaller plate gets a larger hit rect)");
        var small = new List<string>();
        foreach (var kv in code)
            foreach (Match m in Regex.Matches(kv.Value, @"Ui\.Button\(new Rect\([^;]*?, (\d+(?:\.\d+)?)\),"))
                if (double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) < 44) small.Add($"{kv.Key}: {m.Value.Substring(0, Math.Min(70, m.Value.Length))}");
        check(small.Count == 0, $"ux rule 1: no button is drawn under 44 units tall (literal heights; {small.Count} found{(small.Count > 0 ? ": " + small[0] : "")})");
        check(!Regex.IsMatch(all, @"RoundButton\(new Rect\([^)]*, (3\d|4[0-7]), (3\d|4[0-7])\)") && bc.Contains("float bs = Mathf.Max(48, Ui.Tap)"), "ux rule 1: battle corner buttons are 48 dp");

        // ---------- rule 2: one header per sub-screen, Back returns where you came from ----------
        var subScreens = new[] { ("Screens.cs", "void DrawHero(Rect area)"), ("Screens.cs", "void DrawEquip(Rect area)"), ("Screens.cs", "void DrawTitan(Rect area)"), ("Screens.cs", "void DrawPrep(Rect area)"),
            ("TrialsScreens.cs", "void DrawDungeon(Rect area)"), ("TrialsScreens.cs", "void DrawArenaPvp(Rect area)"), ("ExtrasScreens.cs", "void DrawAchievements(Rect area)"),
            ("FriendsScreens.cs", "void DrawBlocked(Rect area)"), ("RankUpPanel.cs", "void DrawRankUpPanel(Rect area)"),
            ("MenuPages.cs", "void DrawHeroWide("), ("MenuPages.cs", "void DrawTitanWide(") };
        var noHeader = subScreens.Where(s => !Method(files[s.Item1], s.Item2).Contains("Ui.ScreenHeader(")).Select(s => s.Item2).ToList();
        check(noHeader.Count == 0, $"ux rule 2: every sub-screen draws Ui.ScreenHeader (Back + title){(noHeader.Count > 0 ? "; missing: " + string.Join(", ", noHeader) : "")}");
        check(prep.Contains("Ui.BackButton(Ui.ToRect(P.Back))") && Method(ui, "public static bool ScreenHeader(").Contains("BackButton(back)"),
            "ux rule 2: landscape team setup and the header share the one Back button");
        var arrowLabels = code.SelectMany(kv => Literals(kv.Value).Where(l => l.Contains('‹')).Select(l => kv.Key + ": " + l)).ToList();
        check(arrowLabels.Count == 0, $"ux rule 2: no \"‹ Back\" style labels left (one Back button){(arrowLabels.Count > 0 ? "; " + arrowLabels[0] : "")}");
        var goBack = Method(app, "public void GoBack()");
        check(app.Contains("_cameFrom[s] = Screen") && goBack.Contains("CameFrom(Screen, ScreenId.Trials)") && Src("Motion.cs").Contains("tab == CameFrom(s, ScreenId.Trials)") && app.Contains("NavTab(Screen)"),
            "ux rule 2: Back from the Titan, dungeons and arena returns to the tab they were opened from, and the nav highlights it");
        foreach (var root2 in new[] { ("Screens.cs", "void DrawSummon(Rect area)"), ("TrialsScreens.cs", "void DrawTrials(Rect area)"), ("MenuPages.cs", "void DrawSummonWide(Rect area)"), ("MenuPages.cs", "void DrawTrialsWide(Rect area)") })
            check(Method(files[root2.Item1], root2.Item2).Contains("Ui.Banner("), $"ux rule 2: tab root {root2.Item2.Split(' ')[1].Split('(')[0]} keeps its ribbon banner");

        // ---------- rule 3: button roles ----------
        var kindEnum = Regex.Match(ui, @"public enum Kind \{([^}]*)\}").Groups[1].Value.Replace(" ", "");
        check(kindEnum == "Primary,Secondary,Danger,Chip,ChipOn,Ghost" && !Regex.IsMatch(all, @"Kind\.(Blue|Red)\b"), "ux rule 3: three button roles (Primary, Secondary, Danger); Kind.Blue and Kind.Red are gone");
        var dangerOk = new[] { "Release", "Reset", "Delete", "Sell", "Retreat", "Stop", "Remove", "Start a new game", "Hold to release" };
        var dangerBad = new List<string>();
        foreach (var kv in code)
            foreach (Match m in Regex.Matches(kv.Value, @"Ui\.Button\(([^;\n]*?)Ui\.Kind\.Danger"))
            {
                var lits = Regex.Matches(m.Groups[1].Value, @"""([^""\n]*)""").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
                if (lits.Count > 0 && !lits.Any(l => dangerOk.Any(w => l.StartsWith(w, StringComparison.Ordinal)))) dangerBad.Add(lits[0]);
            }
        foreach (Match m in Regex.Matches(all, @"\(""([^""]*)"", UiRole\.Danger")) if (!dangerOk.Any(w => m.Groups[1].Value.StartsWith(w, StringComparison.Ordinal))) dangerBad.Add(m.Groups[1].Value);
        check(dangerBad.Count == 0, $"ux rule 3: red (Danger) only on destructive or stop actions{(dangerBad.Count > 0 ? "; " + string.Join(", ", dangerBad) : "")}");
        var roles = new[] { UiRole.Primary, UiRole.Secondary, UiRole.Danger, UiRole.Secondary };
        var order = UiLayout.RowOrder(roles);
        bool rowsOk = order.Last() == 0 && order.SequenceEqual(new[] { 1, 2, 3, 0 });
        foreach (float w in new[] { 300f, 576f, 868f })
        {
            var boxes = UiLayout.ButtonRow(new Box(0, 0, w, 300), roles, 48);
            var prim = boxes[0];
            rowsOk &= boxes.All(b => b.Inside(new Box(0, 0, w, 300)) && b.W >= Math.Min(120, w)) && boxes.All(b => b.YMax <= prim.YMax + 0.1f && (b.Y < prim.Y - 0.1f || b.XMax <= prim.XMax + 0.1f));
            for (int i = 0; i < boxes.Length; i++) for (int j = i + 1; j < boxes.Length; j++) rowsOk &= !boxes[i].Overlaps(boxes[j]);
        }
        // The phone's keyboard never hides the text box: (box top, height, units under it) of the real screens, phone units
        // (480 tall), with the keyboard 45-65% of the screen. The box and its button end above it, below the safe top.
        var typedIn = new (string n, float top, float h, float below)[] { ("Enter code", 211, 60, 68), ("preset name", 209, 60, 70), ("promo code", 330, 60, 0), ("save code", 290, 64, 66), ("friend name", 210, 44, 56), ("chat", 420, 46, 0) };
        var hidden = new List<string>();
        foreach (var t in typedIn)
            foreach (float share in new[] { 0.45f, 0.5f, 0.55f, 0.6f, 0.65f })
                foreach (float safeTop in new[] { 0f, 12f })
                {
                    float kb = 480 * (1 - share), lift = UiLayout.KeyboardLift(t.top, t.h, t.below, safeTop, kb, 480);
                    if (t.top - lift < safeTop || t.top + t.h + t.below - lift > kb || lift > 480 - kb) hidden.Add($"{t.n} at {share:0%}");
                }
        check(hidden.Count == 0, $"keyboard: the text box and its button stay above it{(hidden.Count > 0 ? "; " + string.Join(", ", hidden) : "")}");
        check(UiLayout.KeyboardLift(40, 60, 60, 0, 216, 480) == 0, "keyboard: a box already in view doesn't move");
        check(UiLayout.KeyboardLift(100, 300, 0, 10, 216, 480) == 100 - 10 - UiLayout.KeyboardGap, "keyboard: a box taller than the room keeps its top in view");
        check(UiLayout.KeyboardLift(1500, 60, 0, 0, 216, 480) == 264, "keyboard: a box scrolled out of view never pulls the dialog off the screen");
        check(UiLayout.KeyboardShare(0.55f, 0, true) == 0.55f && UiLayout.KeyboardShare(0.06f, 0.1f, true) == 0 && UiLayout.KeyboardShare(0, 1, true) > 0.5f && UiLayout.KeyboardShare(0, 1, false) > 0.3f,
              "keyboard: a navigation bar isn't a keyboard, and a phone that reports nothing gets the usual size");
        // Every text box reports where it is (Ui.Typed), so none can end up under the keyboard again.
        var bare = code.Where(kv => !kv.Key.EndsWith("Ui.cs", StringComparison.Ordinal)).SelectMany(kv => kv.Value.Split('\n').Where(l => Regex.IsMatch(l, @"GUI(Layout)?\.(TextField|TextArea|PasswordField)\(") && !l.Contains("Ui.Typed(")).Select(l => kv.Key)).Distinct().ToList();
        check(bare.Count == 0, $"keyboard: every text box goes through Ui.Field or Ui.Typed{(bare.Count > 0 ? "; " + string.Join(", ", bare) : "")}");
        check(rowsOk, "ux rule 3: Ui.ButtonRow puts the Primary last (bottom right), sizes buttons together and wraps without overlaps (300, 576, 868 wide)");
        check(Regex.Matches(all, @"Ui\.ButtonRow\(").Count >= 6 && Method(bc, "void DrawResults(Rect r, ResultsSpec spec)").Contains("Ui.ButtonRow(") && climb.Contains("Ui.ButtonRow("),
            "ux rule 3: results, summaries and confirms lay their buttons out with Ui.ButtonRow");
        check(!extras.Contains("can ? Ui.Kind.Danger") && !Regex.IsMatch(screens, @"Summon .{0,40}Ui\.Kind\.(Blue|Danger)"), "ux rule 3: Hard stage chips and Summon x10 are not red or blue");

        // ---------- rule 4: one selected style ----------
        var mark = Method(ui, "static void SelectedMark(Rect r, bool painted)");
        check(button.Contains("if (k == Kind.ChipOn) SelectedMark(plate, painted);") && mark.Contains("Palette.Gold") && mark.Contains("Icon.Check") && mark.Contains("r.yMax - 6"),
            "ux rule 4: ChipOn always draws the selected mark: gold rim and wash, underline and check (not colour alone)");
        check(File.Exists(Path.Combine(root, "Assets", "Resources", "Skin", "button_chipon.png")) && Regex.IsMatch(mark, @"painted \? 0\.1[5-9]"),
            "ux rule 4: the painted chip_on plate exists and gets a stronger gold wash than the drawn one");
        check(!bc.Contains("static bool HudChip(") && Method(extras, "void HeroTabs(").Contains("Ui.Segmented(") && Method(trials, "void DrawDungeon(").Contains("Ui.Segmented(")
              && Method(ui, "public static Rect CardFrame(").Contains("if (selected) SelectedMark(r, painted)") && screens.Contains("Ui.CardFrame(r, inTeam,") && !climb.Contains("Ui.Round(m, Palette.Gold, null, 9)"),
            "ux rule 4: tabs are segmented switches, in-team cards take the one selected mark (Ui.CardFrame) and switches the ChipOn look; the extra check badges and HudChip are gone");

        // ---------- painted frames: no seam inside (FTUE review, proof 47554703617) ----------
        {
            string skin = Src("Skin.cs"), frame = Method(skin, "public static bool DrawFrame(Rect r, string name, float maxK, bool around)");
            check(!frame.Contains("GUI.color") && !frame.Contains("GUI.DrawTexture(") && !frame.Contains("Ui.Solid(new"),   // Ui.Solid(r) (main: taps skip the frame) is not a wash
                "frames: drawn as painted, with no tint on the centre piece (that left a seam at every join) and no wash over the inside (that dimmed the gold)");
        }
        // ---------- numerals and Common names (UI art director; owner GO pending) ----------
        {
            string pal = Src("Palette.cs");
            double L(int c) { double v = c / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
            double lum = 0.2126 * L(0xe3) + 0.7152 * L(0xe6) + 0.0722 * L(0xea), well = 0.2126 * L(0x0b) + 0.7152 * L(0x0d) + 0.0722 * L(0x10);
            string Runs(string t) => string.Join("|", TextRuns.Split(t).Select(r => (r.number ? "#" : "") + r.text));
            check(Runs("Continue · Stage 1-1") == "Continue · Stage |#1-1" && Runs("Train +1 · 31") == "Train |#+1| · |#31" && Runs("Summon ×10") == "Summon |#×10"
                  && Runs("Claim day 19") == "Claim day |#19" && Runs("Train to 20 · 15,295") == "Train to |#20| · |#15,295" && Runs("Quests 0/5") == "Quests |#0/5"
                  && Runs("6k gold") == "#6k| gold" && Runs("Rank-Up") == "Rank-Up" && Runs("Days 1–30") == "Days |#1–30" && !TextRuns.HasDigit("Retry"),
                "type: a label splits into word runs and number runs (\"Continue · Stage \" + \"1-1\")");
            check(TextRuns.InNumber("Days 1–30", 6) && !TextRuns.InNumber("Days 1–30", 2) && !TextRuns.InNumber("Rank – Up", 5) && Method(ui, "public static bool SerifCanDraw(").Contains("!TextRuns.InNumber(s, i)"),
                "type: a dash inside a number (\"Days 1–30\") is drawn in the sans run, so the title keeps its Cinzel words");
            check(Method(ui, "public static bool Button(").Contains("LabelRuns(lr, r.height, text, k, px, false, held)") && Method(ui, "public static void Text(Rect r, string text").Contains("TextRunsLabel(r, shown, px, c, fs, align)") && !Method(ui, "public static bool SerifCanDraw(").Contains("ch >= '0'"),
                "type: button labels keep their words in Cinzel and draw only the numbers in the sans face (Cinzel's 1 reads as I; FTUE review)");
            check(pal.Contains("public static Color RarityName(Rarity r)") && screens.Contains("Ui.ColorTag(t.Name, Palette.RarityName(t.Rarity))") && (lum + 0.05) / (well + 0.05) >= 7,
                "rarity: Common hero names are near-white (7:1 or better), not disabled-grey; the letter tab, stars and rim still say Common");
        }
        // ---------- style guide (docs/sigilbound/standards/UI_STYLE_GUIDE.md): one card family, one title face ----------
        {
            string row = Method(ui, "public static void Row("), panel = Method(ui, "public static void Panel("), locked = Method(ui, "public static bool LockedCard("), header = Method(ui, "public static bool ScreenHeader(");
            string orchard = files["OrchardScreen.cs"];
            check(row.Contains("Skin.DrawFrame(r, \"card_small\", UiLayout.CardFrameK, false)") && row.Contains("Round(CardInner(r)") && row.Contains("AccentRim(border.Value)") && row.Contains("PaintedPanelMin")
                  && !panel.Contains("card_small")
                  && locked.Contains("Skin.DrawFrame(r, \"card_small\", UiLayout.CardFrameK, false)") && locked.Contains("LockedFrameTint"),
                "style guide 3: list rows (Ui.Row) and locked cards draw the shared painted small-card frame with the tint inside it; plain Ui.Panel stays plain for toasts, wells and button bars");
            check(screens.Contains("Ui.Row(r, ChapterCard(") && extras.Contains("Ui.Row(r, ChapterCard(") && extras.Contains("Ui.Row(r, known ?") && orchard.Contains("Ui.Row(r, ChapterCard(") && orchard.Contains("Ui.Row(card,"),
                "style guide 3: campaign and Hard chapters, Orchard groves and card, and codex tiles are painted rows");
            check(header.Contains("TextOnArt(tr, title, sz, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, true)") && Method(ui, "public static void TextOnArt(").Contains("FitLine(r, text, size, fs, align, sf)"),
                "style guide 2: sub-screen titles use the Cinzel display face, as banners, modal titles and buttons do");
        }
        // ---------- FTUE review UI faults (UI art director) ----------
        {
            string rank = Src("RankUpPanel.cs"), pal = Src("Palette.cs");
            check(rank.Contains("float autoH = Mathf.Max(34, TextH(autoNote, 12, RW));") && rank.Contains("float noteH = Mathf.Max(46, TextH(note, 12, RW));"),
                "FTUE review: the Rank Up notes are measured (no cut third line)");
            {
                float ph = UiLayout.ResultsPortraitH(4, 48 * 2 + 10, false), body = ph - 72, need = 10 + 16 + 48 + 10 + 4 * 62 - 6 + 48 * 2 + 10 + 8;
                check(body >= need && ph < 420 + 4 * 54 - 100 && bc.Contains("UiLayout.ResultsPortraitH(allyCount, foot.Height, spec.Note != null)"),
                    $"FTUE review: the portrait results card is sized to its content ({ph:0} units for 4 heroes, was {420 + 4 * 54:0}), no empty band");
            }
            check(trials.Contains("float cardGap = Mathf.Max(10, 2 * Skin.FrameReach(") && trials.Contains("DungeonCard(ref ly, D, cardGap);") && trials.Contains("listTop + (open + 1) * (FloorH + FloorGap) + 8 - view.height") && Method(trials, "void DungeonWide(").Contains("4 + (open + 1) * (FloorH + FloorGap) + 8 - view.height"), "FTUE review: the dungeon list scrolls only as far as the playable floor, keeping its card in view (L141)");
        }

        // ---------- campaign switches: never under the menu button (tablet landscape) ----------
        {
            string wmap = files["WorldMap.cs"];
            check(UiLayout.CampaignSwitchesMinW == 272 && !UiLayout.CampaignSwitchesInBar(271) && UiLayout.CampaignSwitchesInBar(272)
                  && app.Contains("SwitchesInBar = UiLayout.CampaignSwitchesInBar(switchRoom);") && app.Contains("Ui.Landscape && SwitchesInBar) DrawCampaignSwitches(")
                  && wmap.Contains("bool switchRow = Ui.Landscape && !SwitchesInBar;") && Src("../Core/MapLayout.cs").Contains("r.Map = new Box(area.X + 10, area.Y + pad + switchH,"),
                "campaign: the Normal/Hard and Act switches sit in the top bar only when they fit before the menu button; otherwise on their own row above the map");
        }

        // ---------- style guide batch 2: list rows keep their words (A6, O7) ----------
        check(screens.Contains("Ui.TeamChip(new Rect(right.xMax - chipW") && Method(ui, "public static void TeamChip(").Contains("Round(r, Palette.Well, Palette.Gold, 9)") && !screens.Contains("$\"In team #{ti + 1}\"") && screens.Contains("Ui.MeasureText(full, 12) <= name.width")
              && extras.Contains("QuestRow(Next(), a.Name, a.Desc, G.AchProgress(a), a.Goal, a.Reward, G.AchClaimed(a), G.AchReady(a), null, true)") && extras.Contains("Mathf.Max(64, tap + 12) + DetailLineExtra")
              && extras.Contains("FirstFit(r.width - 80, 11, got + \" · rewards for milestones\", got)"),
            "style guide 9: hero rows mark the team with a compact chip and drop the rarity word before cutting; achievement descriptions have their own line; the Home card shortens its line");

        // ---------- rule 5: disabled and locked ----------
        // LoadingPlaceholder's light sweep is a decorative band over a picture (no text), so it may be faint.
        check(!code.Where(kv => kv.Key != "LoadingPlaceholder.cs").Any(kv => Regex.IsMatch(kv.Value, @"GUI\.color = new Color\(1, 1, 1, 0\.[0-7]")), "ux rule 5: nothing fades its text with GUI.color alpha under 0.8");
        check(ui.Contains("public static bool LockedCard(Rect r, string title, string reason, float progress = -1)") && Regex.Matches(trials, @"Ui\.LockedCard\(").Count >= 2,
            "ux rule 5: Trials cards and dungeon floors use the shared opaque Ui.LockedCard");
        var unlock = code.SelectMany(kv => Literals(kv.Value)).Where(l => Regex.IsMatch(l, "unlock", RegexOptions.IgnoreCase) && Regex.IsMatch(l, "^(Unlocks|Clear)")).ToList();
        check(Words.Unlock("1-6") == "Clear stage 1-6 to unlock" && unlock.All(l => Regex.IsMatch(l, "^Clear (stage|floor|Hard) .* to unlock")) && Regex.Matches(all, @"Words\.Unlock\(").Count >= 5,
            $"ux rule 5: one unlock phrasing, \"Clear stage X to unlock\" ({unlock.Count} literal(s) checked)");
        var ach = Method(extras, "bool QuestRow(Rect r,"); // the shared row of the Quests screen (daily, weekly, monthly, achievements)
        check(ach.Contains("ready ? \"Claim\" : shortProg") && trials.Contains("y += 12;") && !trials.Contains("GUI.color = col"),
            "ux rule 5: a disabled Claim names its progress; the Trials footer sits below the cards' frames");

        // ---------- gear page: a piece keeps its place while it is upgraded ----------
        check(Method(Src("Screens.cs"), "void DrawEquip(Rect area)").Contains("OrderBy(g => _gearOrder[g.uid])") && Method(app, "public void Go(ScreenId s)").Contains("_gearOrder = null;"),
            "gear page: the order is fixed while the page is open, so Up twice upgrades one piece");
        // ---------- rule 6: modals ----------
        var draw = Method(app, "void DrawModalAndToasts()");
        check(draw.Contains("Ui.Begin(true, ModalOpen);") && draw.Contains("UiLayout.ModalWidth(safe.width, _modalMaxW)") && draw.Contains("UiLayout.ToastWidth(safe.width)") && !draw.Contains("Ui.W - 16") && !draw.Contains("Ui.W - 60"),
            "ux rule 6: modal and toast widths come from the safe screen, not the screen behind");
        check(UiLayout.ModalWidth(1067, 560) == 560 && UiLayout.ModalWidth(390, 560) == 358 && UiLayout.ModalWidth(800, 900) == 768 && UiLayout.ToastWidth(1067) == 620,
            "ux rule 6: the same dialog is 560 wide on any screen at least 592 units wide (results 900)");
        check(UiLayout.TouchSlop(48) == 8 && UiLayout.TouchSlop(0) > 7 && Src("Ui.cs").Contains("UiLayout.TouchSlop(Ui.Tap) * Ui.Scale"), "taps: a finger may slide 8 dp before a tap becomes a scroll (Android's touch slop)");
        check(UiLayout.ToastKind("Ysolde reached level 5.") == UiLayout.ToastKind("Ysolde reached level 16.") && UiLayout.ToastKind("Ysolde reached level 5.") != UiLayout.ToastKind("Pell reached level 5.")
                && UiLayout.ToastKind("Sold for 1,250 gold") == UiLayout.ToastKind("Sold for 90 gold") && UiLayout.ToastKind("Text size: Large") == UiLayout.ToastKind("Text size: Small")
                && UiLayout.ToastKind("Renown level 3: 2 shards") != UiLayout.ToastKind("Renown level 4: 500 gold") && UiLayout.ToastKind(null) == "",
            "toasts: a repeat of the same message is one kind (it replaces the old one); another hero's or another reward is not");
        check(draw.Contains("if (_modalClosable)") && draw.Contains("Icon.Close") && draw.Contains("!box.Contains(e.mousePosition)") && app.Contains("public void InfoModal(")
              && app.Contains("InfoModal(tip.Title") && screens.Contains("InfoModal(\"How to play\"") && Src("StatusIcons.cs").Contains("app.InfoModal(") && Src("WhatsNew.cs").Contains("InfoModal(title"),
            "ux rule 6: info modals (tips, help, status legend, What's New) have a 48 dp X and close on an outside tap");
        check(app.Contains("public bool ModalFooter(Rect b") && Regex.Matches(all, @"ModalFooter\(b").Count >= 5, "ux rule 6: info modals share one footer");
        check(Regex.Matches(set, "SettingGroup\\(ref y, b, \"").Count >= 7 && Between(set, "SettingGroup(ref y, b, \"Accessibility\")", "y += 4;").Contains("\"Screen shake\""),
            "ux rule 6: Settings has section headings, Screen shake under Accessibility");

        // ---------- rule 7: results ----------
        var finishes = new[] { "void Finish()", "void FinishHard()", "void FinishTitan()", "void FinishDungeon()", "void FinishArena()" };
        var notSpec = finishes.Where(f => !Between(bc, f, "\n        }\n").Contains("ShowResults(")).ToList();
        check(notSpec.Count == 0 && !all.Contains("ResultModal(") && !Regex.IsMatch(all, @"App\.Modal\(""(VICTORY|DEFEAT)"""),
            $"ux rule 7: every battle finish builds a ResultsSpec and shows it (both orientations){(notSpec.Count > 0 ? "; not: " + string.Join(", ", notSpec) : "")}");
        var titles = Regex.Matches(bc, @"ShowResults\(([^,]+),").Cast<Match>().Select(m => m.Groups[1].Value.Trim()).Distinct().ToList();
        check(titles.Count > 0 && titles.All(t => t == "Words.Victory" || t == "Words.Defeat" || t == "Words.Cleared" || t.StartsWith("res.Win ? Words.Victory : Words.Defeat") || t == "string title"),
            $"ux rule 7: results titles are VICTORY, DEFEAT or CLEARED ({string.Join(" | ", titles)})");
        var labels = Regex.Matches(bc, @"\.Add\(([^,\n]+), UiRole\.").Cast<Match>().Select(m => m.Groups[1].Value.Trim()).Distinct().ToList();
        check(labels.All(l => l.StartsWith("Words.") || l == "\"Stop Replay\""), $"ux rule 7: results buttons use the Words vocabulary ({string.Join(" | ", labels)})");
        var dr = Method(bc, "void DrawResults(Rect r, ResultsSpec spec)");
        check(dr.Contains("bool narrow = r.width < 600") && dr.Contains("u == mvp ? \"  \" + Ui.ColorTag(\"MVP\"") && Regex.Matches(bc, @"Words\.EditTeam").Count >= 6,
            "ux rule 7: portrait results have the MVP, the damage stats and Edit Team too");
        check(bc.Contains("App.Modal(\"Replay Summary\"") && bc.Contains("DrawClimbSummary(r, log, null, spec, _arenaSlot, true)") && climb.Contains("App.OpenArenaPrep("),
            "ux rule 7: the Replay summary uses the Climb Summary layout, and its Edit Team opens team setup for the arena too");

        // ---------- rule 8: orientation parity ----------
        // The owner-approved battle layout (2026-12-03): ONE slim HUD for both orientations (DrawSlimHud: Pause, round and
        // timer, Auto and speed); Status, Replay, Auto Climb, the Titan view and Leave on the pause panel.
        var hudSlim = Method(bc, "void DrawSlimHud()"); var pausePanel = Method(bc, "void DrawPausePanel()");
        check(Method(bc, "public void DrawHud()").Contains("DrawSlimHud();") && !bc.Contains("void DrawHudWide()") && hudSlim.Contains("DrawPausePanel()") && pausePanel.Contains("StatusIcons.ShowLegend(App)")
              && pausePanel.Contains("ToggleAutoReplay()") && pausePanel.Contains("ToggleClimb()") && pausePanel.Contains("AskRetreat()") && !hudSlim.Contains("Icon.Loop"),
            "ux rule 8: one battle HUD for both orientations; Status, Replay, Auto Climb and Leave on the pause panel");
        // A modal blocks what is behind it, and a timed battle stands still under one (stage 12 gate: Android Back's Retreat?
        // ran the clock; L158). Opened from live play it pauses and resumes on Stay; opened from the pause panel it stays paused.
        var retreat = Method(bc, "public void AskRetreat()");
        check(retreat.Contains("if (!_paused) { _paused = true; Time.timeScale = 0; _retreatHold = true; }") && Method(bc, "public void DrawHud()").Contains("ResumeAfterRetreat();")
              && Method(bc, "void ResumeAfterRetreat()").Contains("App.ModalOpen") && bc.Contains("_paused = false; _retreatHold = false;"),
            "ux rule 9: the Retreat? dialog pauses the battle (and its clock) while open, from Back too, and resumes on Stay");
        // A button that can never be pressed isn't shown (B6: every 6-star hero had a disabled "Rank Up to 7★").
        var heroPage = Method(screens, "void DrawHero(Rect area)") + Method(screens, "void HeroLevelCard(");
        check(heroPage.Contains("bool maxed = atCap && h.stars >= MaxStars;") && heroPage.Contains("if (!maxed && Ui.Button(") && heroPage.Contains("_heroBox = Ui.Landscape ?"),
            "ux rule 9: a 6-star hero shows no Rank Up button; portrait fits the hero into the stage above the Level panel (B8)");
        // Owner's build 715 review (beta UI fixes).
        string vfx715 = Src("Vfx.cs"), bars715 = Src("BattleController.Bars.cs"), si715 = Src("StatusIcons.cs"), ach715 = Src("ExtrasScreens.cs");
        check(app.Contains("public void RewardToast(string text, Reward rw, Rect from)") && app.Contains("_topBarBottom + 6") && app.Contains("(Icons.Cur.Gold, GoldShown(), \"gold\")")
              && screens.Contains("RewardToast(\"Quest complete: \" + rw, rw, qb)") && Src("CalendarScreens.cs").Contains("else { RewardToast($\"Day {c.Day}: {c.Reward}") && ach715.Contains("RewardToast($\"{a.Name}: {rw}\", rw, _questRowBtn)"),
            "ux rule 11: a reward is a banner under the currency bar (not over the buttons), coins fly to the gold chip and the amount counts up");
        check(ach715.Contains("Ui.StatePlate(_questRowBtn, label, claimed);") && ach715.Contains("if (ready && !locked) return Ui.Button(_questRowBtn, label, Ui.Kind.Primary, 13);"), "ux rule 11: achievements (and every Quests row) use the one painted Done / in-progress plate");
        check(bars715.Contains("StatusIcons.Group(u.Effects)") && !bars715.Contains("NumText.Plus(more)") && bars715.Contains("Ui.Hint(r, StatusIcons.HoldLine(") && si715.Contains("public const int BarMax = 3;"),
            "ux rule 11: bar status icons: one per kind with a count badge, up to 3, no \"+N\" text; holding the bar lists them all");
        check(vfx715.Contains("Core.NumberLayout.WordLift(boxH)") && vfx715.Contains("if (word && CrossesNumbers(box, riseUsed, null)) return;") && vfx715.Contains("if (!Follow(n)) a = 0;"),
            "ux rule 11: status words take their own slot above the numbers and never cross one; numbers follow their unit through a cinematic camera, hidden off screen");
        check(!bars715.Contains("Icons.Draw(new Rect(sr.x + 2, sr.y + 1, iS, iS), Icon.Shield") && !bars715.Contains("var shv = u.Shield;") && bars715.Contains("Ui.Solid(ShieldFill)")
              && bars715.Contains("hp.width * Mathf.Clamp01(sh.Val / (float)u.MaxHp)") && si715.Contains("$\"Shield {NumText.Full(shield)}"),
            "ux rule 11: a shield is a translucent overlay on the HP bar sized by its amount (no value chip); holding the bar says its value");
        check(bars715.Contains("// A boss (the Titan too) shows a bone skull") && bars715.Contains("Icon.Skull, Palette.Hex(\"#f4ecdc\"));") && bars715.Contains("Ui.Hint(badge, $\"Boss · level {u.Level}\");")
              && bars715.Contains("else Ui.Text(new Rect(badge.x - 3, badge.y, badge.width + 6, badge.height), NumText.Of(u.Level)") && Sigilbound.Core.UnitBar.BossSkull > 0.6f && Sigilbound.Core.UnitBar.BossSkull <= 0.95f,
            "ux rule 11: a boss (the Titan too) shows a bone skull on its element badge in place of the level; holding it says the level; other units keep the number (owner note 9, option A)");
        // Stage 15 QA notes (S4-1, S4-2).
        string cam15 = Src("App.TeamCamera.cs");
        check(heroPage.Contains("y - 16 - UiLayout.HeroHintGap") && heroPage.Contains("stage - 22 - UiLayout.HeroHintGap") && Sigilbound.Core.UiLayout.HeroHintGap >= 18,
            "ux rule 12: the hero page's \"Drag to spin\" hint ends well above the Level panel's painted frame (S4-1)");
        check(Method(screens, "void HomeTabs(Rect r)").Contains("<= Ui.MinText) tabs[0].label = \"Login\";") && cam15.Contains("float hw = Ui.Landscape ? 0.55f : PortraitTeamHalfW;"),
            "ux rule 12: a narrow Home tab says \"Login\" instead of overflowing its frame; the portrait Home fit keeps the outer heroes' shields and robes inside the sides (S4-2)");
        check(hudSlim.Contains("CooldownText(cd)") && !bc.Contains("ready in") && hudSlim.Contains("SkillIcon(") && hudSlim.Contains("ShortNames("),
            "ux rule 8: skill buttons show the same icon, short name and \"N turns\" in both orientations");
        var tallPrep = Method(screens, "void DrawPrep(Rect area)");
        check(tallPrep.Contains("EnemyChip(") && tallPrep.Contains("_prepFilter") && tallPrep.Contains("strong") && prep.Contains("OpenArenaPrep(") && trials.Contains("OpenArenaPrep(rv)") && !trials.Contains("Battle.Begin(BattleSpec.ForArena"),
            "ux rule 8: portrait team setup has the waves, matchup and element filter; the arena goes through team setup like every fight");

        // ---------- in-house report (build 190): the shared pieces at the extremes ----------
        // Portrait at Larger tap targets (56 dp): the corner buttons wrap instead of landing on Leave.
        foreach (float bsz in new[] { 48f, 56f })
        {
            float left = 6, right = 390 - 6, bg = 6;
            var leave = new Box(left, 6, bsz, bsz);
            var errs = new List<string>();
            for (int n = 5; n <= 7; n++)
            {
                var hb = UiLayout.HudButtons(right, 6, left + bsz + bg, bsz, bg, n);
                var allB = hb.Append(leave).ToArray();
                for (int i = 0; i < allB.Length; i++) for (int j = i + 1; j < allB.Length; j++) if (allB[i].Overlaps(allB[j])) errs.Add($"{n} buttons: {i}/{j}");
                foreach (var b in hb) if (b.X < left - 0.1f || b.XMax > right + 0.1f) errs.Add($"{n} buttons: {b} off screen");
            }
            check(errs.Count == 0, $"ux rule 1/8: portrait battle corner buttons at {bsz:0} units (390 wide) never overlap Leave or each other (they wrap){(errs.Count > 0 ? "; " + errs[0] : "")}");
        }
        check(Method(bc, "bool RoundButton(").Contains("Ui.Tap - r.width"), "ux rule 1: a battle button drawn smaller than 48 dp still taps at 48 dp");
        // Bottom nav labels fit their cell at any text size (Extra large ran "HEROESSUMMON" together).
        var fit = Method(ui, "public static void FitText(");
        check(Method(app, "void DrawNav(Rect r)").Contains("Ui.FitText(") && fit.Contains("px > MinText") && fit.Contains("sf = false"),
            "ux rule 11: nav labels shrink to their cell (to the 11-point floor, then the narrower face) at every text size");
        // Coloured words reach 4.5:1 on the panel in every palette (colour-blind colours were 3.2:1).
        var panelHex = Regex.Match(Src("Palette.cs"), @"Panel = Hex\(""(#[0-9a-fA-F]{6})""\)").Groups[1].Value;
        (float, float, float) Rgb(string h) { h = h.TrimStart('#'); return (Convert.ToInt32(h.Substring(0, 2), 16) / 255f, Convert.ToInt32(h.Substring(2, 2), 16) / 255f, Convert.ToInt32(h.Substring(4, 2), 16) / 255f); }
        double worst = 99, worstRaw = 99; string worstName = "";
        if (panelHex.Length == 7)
        {
            var (pr, pg, pb) = Rgb(panelHex); double lp = TextColour.Luminance(pr, pg, pb);
            for (int mode = 0; mode < Accessibility.ElementHex.Length; mode++)
                foreach (var hx in Accessibility.ElementHex[mode].Concat(Accessibility.RarityHex[mode]).Concat(Accessibility.GearHex[mode]).Concat(Accessibility.GoodBadHex[mode]))
                {
                    var (r, g, b) = Rgb(hx);
                    worstRaw = Math.Min(worstRaw, TextColour.Contrast(TextColour.Luminance(r, g, b), lp));
                    var (nr, ng, nb) = TextColour.Readable(r, g, b, pr, pg, pb);
                    double c = TextColour.Contrast(TextColour.Luminance(nr, ng, nb), lp);
                    if (c < worst) { worst = c; worstName = $"{hx} (mode {mode})"; }
                }
        }
        check(worst >= 4.5 && Method(ui, "public static void Text(Rect r, string text").Contains("Readable(color.Value)") && Method(ui, "public static void PlainText(").Contains("c = Readable(c);") && ui.Contains("ColorUtility.ToHtmlStringRGB(Ink(Readable(c)))"),
            $"ux rule 9/11: element, rarity, gear and good/bad colours read at 4.5:1 or better as text in every palette (worst {worst:0.0}:1 at {worstName}; raw swatch {worstRaw:0.0}:1)");

        // ---------- rule 9: colour meaning ----------
        check(!Method(app, "void DrawNav(Rect r)").Contains("Palette.Blue") && prep.Contains("ring = your team") && !modes.Contains("Ui.Round(b, Palette.Bad, Palette.Gold, 13)"),
            "ux rule 9: badges are not blue for one tab; the element wheel says what its ring colours mean");
        check(!Regex.IsMatch(Src("RankUpPanel.cs"), @"first \(Train on the hero screen\)"", 11, Palette\.Bad"), "ux rule 9: hints are gold, not the red that means enemy or danger");

        // ---------- rule 10: icons ----------
        var icons = Src("Icons.cs");
        var curUsers = new[] { "App.cs", "BattleController.cs", "AutoClimbUi.cs", "PrepScreens.cs", "WorldMap.cs" }.Where(f => !files[f].Contains("Icons.Currency(")).ToList();
        check(icons.Contains("public static void Currency(Rect r, Cur c)") && curUsers.Count == 0, $"ux rule 10: items draw through Icons.Currency everywhere (top bar, results, summaries, stage list, reward track){(curUsers.Count > 0 ? "; not: " + string.Join(", ", curUsers) : "")}");
        // Shards by shape, not only colour (owner's screenshot plan, 2026-12-02): own vector shapes, and a mark on the painted ones.
        check(icons.Contains("Icon.ShardWorn") && icons.Contains("Icon.ShardMystic") && icons.Contains("Icon.ShardRadiant") && icons.Contains("ShardPip(r, c)")
              && !icons.Contains(": Icon.Shard, CurColor(c)"), "ux rule 10: Worn, Mystic and Radiant shards differ by shape as well as colour");
        var glyphs = new List<string>();
        foreach (var kv in code)
            foreach (Match m in Regex.Matches(kv.Value, @"Ui\.Button\([^;]*?""((?:[^""\\\n]|\\.)*)"""))
            {
                string l = Regex.Replace(m.Groups[1].Value, @"\\u([0-9A-Fa-f]{4})", x => ((char)Convert.ToInt32(x.Groups[1].Value, 16)).ToString());
                if (l.EndsWith(" ▶")) l = l.Substring(0, l.Length - 2); else if (l.EndsWith("★")) l = l.Substring(0, l.Length - 1); // drawn as icons by Ui.Button
                if (l.Any(ch => (ch >= 0x2190 && ch <= 0x27BF) || ch == '‹' || ch == '›')) glyphs.Add(kv.Key + ": " + l);
            }
        check(glyphs.Count == 0 && ui.Contains("static bool TailIcon(ref string text, out Icon icon)"), $"ux rule 10: no symbol glyphs in button labels (a trailing arrow or star is drawn as an icon){(glyphs.Count > 0 ? "; " + glyphs[0] : "")}");
        check(prep.Contains("Ui.ElementBadge(new Rect(slot.x + 4") && screens.Contains("Ui.ElementBadge(Ui.ToRect(c.Badge), t.Element)"), "ux rule 10: team slots and the picker show elements as Ui.ElementBadge");

        // ---------- rule 11: text ----------
        var tiny = new List<string>();
        foreach (var kv in code)
            foreach (Match m in Regex.Matches(kv.Value, @"Ui\.(Text|TextOnArt|PlainText|Button|Heading)\(.*?, (\d), (Palette|Color|new Color|Ui\.|FontStyle)"))
                tiny.Add(kv.Key + ": " + m.Value.Substring(0, Math.Min(60, m.Value.Length)));
        foreach (var kv in code)
            foreach (Match m in Regex.Matches(kv.Value, @"Ui\.(Text|TextOnArt|PlainText|Button)\(.*?, 10, (Palette|Color|new Color|Ui\.|FontStyle)"))
                tiny.Add(kv.Key + ": " + m.Value.Substring(0, Math.Min(60, m.Value.Length)));
        check(tiny.Count == 0, $"ux rule 11: no text drawn under 11 points ({tiny.Count} found{(tiny.Count > 0 ? ": " + tiny[0] : "")})");
        check(ui.Contains("public const int MinText = 11;") && ui.Contains("size = Mathf.Max(MinText, size); return Accessibility.TextSize(size") && Regex.Matches(ui, @"size = Mathf\.Max\(MinText, size\);").Count >= 3,
            "ux rule 11: Ui floors every text size at 11 (Sized, TextPx, ButtonPx)");
        check(Method(screens, "void DrawPrep(Rect area)").Contains("Ui.TextOnArt(") && Method(extras, "void DrawAchievements(Rect area)").Contains("Ui.TextOnArt(") && Method(trials, "void DrawArenaPvp(Rect area)").Contains("Ui.TextOnArt("),
            "ux rule 11: lines over the 3D scene (prep, achievements, arena) sit on a dark pill");

        // ---------- rule 12: layout widths (the real rect arithmetic) ----------
        foreach (float fw in UiLayout.ReferenceWidths)
        {
            bool tablet = fw < 900;
            float h = tablet ? 480 : 600, tap = tablet ? 48 : 44;
            var area = new Box(0, 44, fw, h - 44 - 64);
            var errs = new List<string>();
            void NoOverlap(string what, params Box[] bs) { for (int i = 0; i < bs.Length; i++) for (int j = i + 1; j < bs.Length; j++) if (bs[i].Overlaps(bs[j])) errs.Add($"{what} {i}/{j} {bs[i]} {bs[j]}"); }
            void InArea(string what, Box b, Box a) { if (!b.Inside(a)) errs.Add($"{what} {b} outside {a}"); }
            void Min(string what, float v, float min) { if (v < min) errs.Add($"{what} {v:0} < {min}"); }
            // team setup
            var P = UiLayout.Prep(area, tap, fw);
            NoOverlap("prep header", P.Back, P.Title, P.Best, P.AutoEquip);
            NoOverlap("prep columns", P.Header, P.Team, P.Waves, P.Picker);
            foreach (var b in new[] { P.Back, P.Best, P.AutoEquip, P.Team, P.Picker }) InArea("prep", b, area);
            Min("prep title width", P.Title.W, 150); Min("picker width", P.Picker.W, 300); Min("back height", P.Back.H, tap);
            if (P.Compact != tablet) errs.Add("prep compact flag");
            var T = UiLayout.Team(P.Team, tap);
            NoOverlap("team", new[] { T.Sub, T.Go }.Concat(T.Slots).Concat(T.Presets).ToArray());
            foreach (var b in T.Slots.Concat(T.Presets).Append(T.Go)) InArea("team", b, P.Team);
            Min("slot width", T.Slots[0].W, 66); Min("preset width", T.Presets[0].W, 90); Min("preset height", T.Presets[0].H, tap);
            if (P.Compact) Min("waves room under the team", T.Rest.H, 60);
            // Home
            var H = UiLayout.Home(area, tap, fw);
            NoOverlap("home", H.Title, H.Right); NoOverlap("home", H.Title, H.Left); if (!H.Compact) NoOverlap("home", H.Left, H.Right);
            InArea("home cta", H.Cta, H.Compact ? area : H.Right); if (H.Compact) NoOverlap("home cta", H.Cta, H.Right); Min("home title width", H.Title.W, 200); Min("home column", H.Right.W, 230);
            // the stage list and its rows (1 to 4 enemies, with and without shards)
            var mapArea = new Box(10, area.Y + 8, fw - 20, area.H - 16);
            var list = UiLayout.StageList(mapArea, true, fw);
            InArea("stage list", list, mapArea);
            var row = new Box(0, 0, list.W - 16 - 4, 52);
            for (int n = 1; n <= 4; n++)
                foreach (bool sh in new[] { false, true })
                {
                    var s = UiLayout.StageRow(row, n, sh);
                    var parts = new List<Box> { s.Label, s.Enemies, s.Gold, s.Button }; if (sh) parts.Add(s.Shard); if (s.Gear.W > 0) parts.Add(s.Gear);
                    NoOverlap($"stage row ({n} enemies{(sh ? ", shards" : "")})", parts.ToArray());
                    foreach (var b in parts) InArea("stage row", b, row);
                    Min($"enemy chip ({n})", s.EnemyW, n <= 3 ? 60 : 50);
                }
            // results in landscape: the modal's painted frame (about 21 units past its box) stays clear of the HUD's corner buttons
            {
                float lw = UiLayout.ModalWidth(fw, UiLayout.ResultsMaxW(fw, tap, true)), left = (fw - lw) / 2 - 21;
                check(left >= tap + 8 || lw <= 0, $"results ({fw:0} wide, landscape): the frame keeps clear of Pause and speed (left edge {left:0} vs tap {tap:0}; FTUE review)");
                var f2 = UiLayout.ResultsFooter(new Box(0, 0, lw - 32, 400), 2, 4, tap);
                NoOverlap("results footer (landscape cap, 4 buttons)", f2.Toggles, f2.Buttons);
            }
            // results footer (the modal's width on this screen, Replay + Climb, up to four buttons)
            float mw = UiLayout.ModalWidth(fw, UiLayout.WideModalW) - 32;
            var rr = new Box(0, 0, mw, 400);
            for (int nb = 1; nb <= 4; nb++)
            {
                var f = UiLayout.ResultsFooter(rr, 2, nb, tap);
                NoOverlap($"results footer ({nb} buttons)", f.Toggles, f.Buttons);
                InArea("toggles", f.Toggles, rr); InArea("buttons", f.Buttons, rr);
                Min("switch width (\"Replay: Off\")", UiLayout.ToggleW(f.Toggles, 2), UiLayout.ToggleMinW);
                var bxs = UiLayout.ButtonRow(f.Buttons, Enumerable.Repeat(UiRole.Secondary, nb - 1).Append(UiRole.Primary).ToList(), tap);
                foreach (var b in bxs) { InArea("result button", b, f.Buttons); Min("result button width", b.W, 120); }
                NoOverlap("result buttons", bxs);
            }
            // the modes hub: 5 modes, plus the Hunt card while a Hunt runs (retention stage R4)
            foreach (int n in new[] { 5, 6 })
            {
                var cards = UiLayout.Modes(area, n, fw);
                NoOverlap($"modes ({n})", cards);
                foreach (var c in cards) { InArea("mode card", c, area); Min($"mode card width ({n} cards)", c.W, 150); Min("mode card height", c.H, 150); }
            }
            check(errs.Count == 0, $"ux rule 12: team setup, Home, stage list rows, results footer and modes lay out at {fw:0} units with no overlaps or cut controls{(errs.Count > 0 ? "; " + errs[0] + (errs.Count > 1 ? $" (+{errs.Count - 1})" : "") : "")}");
        }
        // ---------- L028: card content inside the painted frame; one-line button labels; tablet Home and gear rows ----------
        // The small card frame's real 9-slice borders (Resources/Skin/skin.txt), as the client reads them.
        var skinTxt = Path.Combine(root, "Assets", "Resources", "Skin", "skin.txt");
        var cardB = UiLayout.CardSmallFallback;
        if (File.Exists(skinTxt))
            foreach (var line in File.ReadAllLines(skinTxt))
            {
                var p = line.Trim().Split(' ');
                if (p.Length == 5 && p[0] == "card_small") cardB = new UiLayout.Border9(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            }
        check(File.Exists(skinTxt) && cardB.L > 0 && cardB.T > 0, $"L028: skin.txt lists the card_small frame's borders ({cardB.L} {cardB.T} {cardB.R} {cardB.B})");
        // Stage 16 art B1: the Home Daily Quests card holds all its rows inside the big card frame's content (QuestsCard's
        // list runs from 40 below the top to Ui.CardContent's bottom; it scrolls, and cut the fifth row, when they don't fit).
        {
            var bigB = new UiLayout.Border9(76, 76, 76, 76);
            if (File.Exists(skinTxt))
                foreach (var line in File.ReadAllLines(skinTxt))
                {
                    var p = line.Trim().Split(' ');
                    if (p.Length == 5 && p[0] == "card") bigB = new UiLayout.Border9(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
                }
            int rows = Sigilbound.Core.GameData.DailyQuests.Length; var short1 = new List<string>();
            foreach (float cw in new[] { 260f, 300f, 340f, 400f, 480f, 560f })
            {
                var card = new Box(0, 0, cw, UiLayout.QuestsH(rows));
                float listH = UiLayout.FrameContent(card, bigB).YMax - 40;
                if (listH < rows * UiLayout.QuestRowH - 0.5f) short1.Add($"{cw:0} wide: list {listH:0.0} < {rows} x {UiLayout.QuestRowH}");
            }
            check(short1.Count == 0 && UiLayout.FrameBottomInset(bigB) <= UiLayout.QuestCardBottom,
                $"ux rule 2 (B1): the Home Daily Quests card fits all {rows} rows inside its painted frame, so none is cut by the scroll clip (frame leaves {UiLayout.FrameBottomInset(bigB):0.0} below the content; card allows {UiLayout.QuestCardBottom}){(short1.Count > 0 ? "; " + short1[0] : "")}");
        }
        foreach (float fw in UiLayout.ReferenceWidths)
        {
            bool tablet = fw < 900;
            float h = tablet ? 480 : 600, tap = tablet ? 48 : 44;
            var area = new Box(0, 44, fw, h - 44 - 64);
            var errs = new List<string>();
            void Card(string what, Box cell)
            {
                foreach (bool face in new[] { true, false })
                {
                    var c = UiLayout.HeroCard(cell, cardB, face);
                    var inner = UiLayout.FrameInner(cell, cardB, UiLayout.CardFrameK);
                    float band = Math.Min(cardB.T, cardB.L) * UiLayout.FrameScale(cell.W, cell.H, cardB, UiLayout.CardFrameK);
                    if (band < 4) errs.Add($"{what}: frame border {band:0.0} units (too thin to be the painted frame)");
                    foreach (var (n, b) in new[] { ("name", c.Name), ("line", c.Line), ("badge", c.Badge), ("face", c.Face) })
                        if (b.W > 0 && !b.Inside(inner)) errs.Add($"{what} {n} {b} outside the frame's inner rect {inner}");
                    if (c.Name.Overlaps(c.Line) || (face && (c.Face.Overlaps(c.Name) || c.Face.Overlaps(c.Line)))) errs.Add($"{what}: card parts overlap");
                    if (c.Name.H < 17 || c.Line.H < 17) errs.Add($"{what}: text lines {c.Name.H:0}/{c.Line.H:0} tall (< 17)");
                    if (c.Line.W < 90) errs.Add($"{what}: the stars, level and power line is {c.Line.W:0} wide (< 90)");
                    if (c.Name.XMax > cell.XMax - UiLayout.RarityTabW - 2) errs.Add($"{what}: the name runs under the rarity letter");
                }
            }
            var P = UiLayout.Prep(area, tap, fw);
            var g = UiLayout.Picker(P.Picker, tap);
            if (!g.View.Inside(P.Picker)) errs.Add($"picker view {g.View} outside {P.Picker}");
            for (int i = 0; i < 6; i++) { var cell = g.Cell(i); Card($"picker card {i}", new Box(g.View.X + cell.X, g.View.Y + cell.Y, cell.W, cell.H)); if (cell.XMax > g.View.W + 0.25f) errs.Add($"picker card {i} wider than the view"); }
            // the presets: one line inside the same frame
            foreach (var pr in UiLayout.Team(P.Team, tap).Presets) { var pin = UiLayout.FrameInner(pr, cardB, UiLayout.CardFrameK); if (pin.H < 18 || pin.W < 70) errs.Add($"preset content {pin} too small"); }
            check(errs.Count == 0, $"L028: team-setup hero cards keep the face, name and \"★ Lv · power\" line inside the painted frame's inner rect (9-slice borders) at {fw:0} units{(errs.Count > 0 ? "; " + errs[0] + (errs.Count > 1 ? $" (+{errs.Count - 1})" : "") : "")}");
            if (fw == UiLayout.ReferenceWidths[0])
            {
                // portrait team setup (390 wide): two columns of the same cards
                var perr = errs.Count; float cw = (390 - 32 - 8) / 2f;
                Card("portrait card", new Box(16, 0, cw, UiLayout.CardH(48)));
                check(errs.Count == perr, $"L028: portrait team-setup cards keep their text inside the frame{(errs.Count > perr ? "; " + errs[perr] : "")}");
            }
        }
        // Button labels: one word (or a label with a tail icon) never wraps; it shrinks to fit on one line.
        var oneLine = Method(ui, "static int OneLinePx(");
        check(button.Contains("bool oneLine = OneLine(text, tail);") && button.Contains("px = OneLinePx(lr, text, px, ref serif, k)") && Regex.Matches(button, @"ButtonStyle\(k, px, serif, (false, true|true, false), !oneLine\)").Count >= 3
              && ui.Contains("s.wordWrap = wrap;") && oneLine.Contains("fit > MinText") && oneLine.Contains("serif = false"),
            "L028: one-word and arrow button labels never wrap (\"TEA / M\"): no word wrap, shrink to the 11-point floor, then the sans face");
        // The stage row's Team button has room for "TEAM" and its arrow at 13 points on one line (Cinzel capitals are
        // under 0.8 em wide; 4 letters).
        {
            var errs = new List<string>();
            foreach (float fw in UiLayout.ReferenceWidths)
            {
                var list = UiLayout.StageList(new Box(10, 52, fw - 20, 400), true, fw);
                var row = new Box(0, 0, list.W - 16 - 4, 52);
                var s = UiLayout.StageRow(row, 4, true);
                float room = UiLayout.LabelRoom(s.Button, true), need = 4 * 0.8f * 13;
                if (room < need) errs.Add($"{fw:0}: label room {room:0.0} < {need:0.0}");
            }
            check(errs.Count == 0, $"L028: the stage row's \"TEAM ▶\" button fits its label on one line at default size ({UiLayout.StageButtonW:0} wide){(errs.Count > 0 ? "; " + errs[0] : "")}");
        }
        // Compact Home (a 1024x768 window is 800x600 units; a 4:3 tablet 640x480): the team stands clear of the card
        // column, Continue sits under the team, and the column shows login and achievements without scrolling (800: all of it).
        foreach (var (fw, h) in new[] { (640f, 480f), (800f, 600f) })
        {
            float tap = 48, chipsH = 48;
            var area = new Box(0, 44, fw, h - 44 - 64);
            var H = UiLayout.Home(area, tap, fw);
            var errs = new List<string>();
            double shift = HomeLayout.ShiftFor(H.Team.CenterX / fw, fw / h);
            var (l, r) = HomeLayout.TeamSpanX(fw / h, shift);
            if (l * fw < 0 || r * fw > H.Right.X - 4) errs.Add($"team spans {l * fw:0}..{r * fw:0}, column at {H.Right.X:0}");
            var (bt, bb) = HomeLayout.TeamBand();
            if (H.Cta.Y < (bb + HomeLayout.Margin) * h) errs.Add($"Continue at {H.Cta.Y:0} over the team's feet at {(bb + HomeLayout.Margin) * h:0}");
            if (H.Cta.Overlaps(H.Right) || H.Title.Overlaps(H.Right) || !H.Cta.Inside(area)) errs.Add("Continue or the title overlaps the column");
            float colH = Math.Max(UiLayout.HomeColumnH(5, chipsH), UiLayout.HomeColumnH(5, chipsH, UiLayout.LoginHTall));   // the tall login card too (L368)
            if (UiLayout.LoginH + UiLayout.HomeGap + UiLayout.AchievementsH > H.Left.H) errs.Add("achievements cut off");
            if (fw >= 800 && colH > H.Left.H + 0.25f) errs.Add($"column content {colH:0} > {H.Left.H:0}");
            if (H.Right.W < 260) errs.Add($"column {H.Right.W:0} wide");
            check(H.Compact && errs.Count == 0, $"ux rule 12: compact Home at {fw:0}x{h:0}: the team stands clear of the cards, Continue under it, achievements in view{(errs.Count > 0 ? "; " + errs[0] : "")}");
        }
        check(Method(screens, "void DrawHomeWide(Rect area)").Contains("HomeLayout.ShiftFor(") && app.Contains("Arena.MenuShift = Screen == ScreenId.Home") && Src("Arena.cs").Contains("pos += Vector3.right * _menuShift"),
            "ux rule 12: compact Home slides the menu camera by that shift (and only on Home)");
        // Full-width pages count from 0 to Ui.W, so W must be the safe area's width: with the whole screen's, the gear page, quests,
        // achievements and the Orchard ran off the right edge of a phone with a camera hole (owner, 2026-12-26).
        check(app.Contains("Ui.Begin(wide, !ModalOpen, wide && Screen != ScreenId.Battle)") && Src("Ui.cs").Contains("Offset = x0; W = x1 - x0;"),
            "ux rule 6: full-width menu pages lay out inside the camera hole and the rounded corners");
        // Equipment rows: the name has its own line, clear of Lock and Upgrade, inside the frame (column and portrait widths).
        {
            var errs = new List<string>();
            foreach (float tap in new[] { 44f, 48f, 56f })
                foreach (float w in new[] { 358f, 326f })
                {
                    var r = new Box(16, 0, w, UiLayout.GearRowH(tap));
                    var gr = UiLayout.GearRow(r, cardB, tap);
                    var parts = new[] { gr.Name, gr.Main, gr.Subs, gr.Lock, gr.Up, gr.Sell, gr.Equip };
                    for (int i = 0; i < parts.Length; i++) { if (!parts[i].Inside(gr.Inner)) errs.Add($"{w:0}/{tap:0}: part {i} {parts[i]} outside {gr.Inner}"); for (int j = i + 1; j < parts.Length; j++) if (parts[i].Overlaps(parts[j])) errs.Add($"{w:0}/{tap:0}: parts {i}/{j} overlap"); }
                    if (gr.Name.W < 280) errs.Add($"{w:0}: name {gr.Name.W:0} wide");
                    if (gr.Subs.H < 30) errs.Add($"{w:0}/{tap:0}: sub-stats {gr.Subs.H:0} tall");
                }
            // A wide card (a phone held sideways, 63 = large targets on the owner's phone): one row of buttons, three lines of stats.
            foreach (float tap in new[] { 44f, 54f, 63f })
                foreach (float w in new[] { UiLayout.GearFlatMin, 484f })
                    foreach (var (up, sell) in new[] { (true, true), (true, false), (false, true), (false, false) })
                    {
                        var gr = UiLayout.GearRow(new Box(16, 0, w, UiLayout.GearRowH(tap, w)), cardB, tap, up, sell);
                        var parts = new List<Box> { gr.Name, gr.Main, gr.Subs, gr.Lock, gr.Equip }; if (up) parts.Add(gr.Up); if (sell) parts.Add(gr.Sell);
                        for (int i = 0; i < parts.Count; i++) { if (!parts[i].Inside(gr.Inner)) errs.Add($"flat {w:0}/{tap:0}: part {i} {parts[i]} outside {gr.Inner}"); for (int j = i + 1; j < parts.Count; j++) if (parts[i].Overlaps(parts[j])) errs.Add($"flat {w:0}/{tap:0}: parts {i}/{j} overlap"); }
                        if (gr.Subs.W < 95 || gr.Subs.H < 40) errs.Add($"flat {w:0}/{tap:0}: sub-stats {gr.Subs.W:0}x{gr.Subs.H:0}");
                        if (UiLayout.GearRowH(tap, w) >= UiLayout.GearRowH(tap)) errs.Add($"flat {w:0}/{tap:0}: no shorter than two rows");
                    }
            check(errs.Count == 0 && Method(screens, "void DrawEquip(Rect area)").Contains("UiLayout.GearRow("), $"ux rule 12: equipment rows put the item name on its own line, clear of Lock (1024x768 ran it under){(errs.Count > 0 ? "; " + errs[0] : "")}");
        }
        check(!prep.Contains("Ui.Plate(r, Ui.Kind.ChipOn)") && !screens.Contains("Ui.Plate(r, Ui.Kind.ChipOn)") && prep.Contains("UiLayout.Picker(Ui.ToBox(R), tap)") && prep.Contains("Ui.CardFrame(pr, false"),
            "L028: hero and preset cards draw the card frame, not the one-line chip plate, from the same UiLayout arithmetic");

        check(prep.Contains("UiLayout.Prep(Ui.ToBox(area), tap, Ui.FullW)") && screens.Contains("UiLayout.Home(Ui.ToBox(area), Ui.Tap, Ui.FullW)") && prep.Contains("UiLayout.StageRow(Ui.ToBox(row)") && modes.Contains("UiLayout.Modes(Ui.ToBox(area)")
              && Method(bc, "void DrawResults(Rect r, ResultsSpec spec)").Contains("UiLayout.ResultsFooter("),
            "ux rule 12: the client draws those screens from the same UiLayout arithmetic the checks above run");
        check(map.Contains("img = Ui.ToRect(lay.Img);") && Src("../Core/MapLayout.cs").Contains("r.Img = ImageRect(r.Map, Aspect(act2), pts);") && !map.Contains("paint.width / (float)paint.height") && map.Contains("GUI.DrawTextureWithTexCoords(vis, paint, uv)") && !map.Contains("Skin.Tex(\"bg_campaign\"), ScaleMode.StretchToFill") && map.Contains("MapPos(img, pts[k])"),
            "ux rule 12: the painted campaign maps keep their painted aspect (2048x868, not the imported texture's 2:1; cropped or letterboxed) and the medallions follow the drawn image");

        // ---------- L368: the display matrix's cut text (SBFIT, build 1854) fixed by layout ----------
        // Widths from Accessibility.ApproxWidth with 15% added for the real font (it ran narrower than the matrix's cuts).
        {
            double W(string t, int px, bool serif = false) => Accessibility.ApproxWidth(t, px, serif) * 1.15;
            var errs = new List<string>();
            var cardBig = new UiLayout.Border9(76, 76, 76, 76);   // skin.txt "card"
            const string wait = "Tomorrow in 23h 59m: 2 Mystic Shards";
            // Tomorrow can be a milestone day: the line then names the hero in full.
            var waits = new[] { wait }.Concat(Calendar.Milestones.Select(m => "Tomorrow in 23h 59m: " + GameData.Heroes.First(h => h.Id == m.Hero).Name)).ToList();
            // Home's landscape columns: 320 at 16:9 and wider (UiLayout.Home), 260 in the 4:3 tablet's compact column.
            foreach (float cw in new[] { 260f, 320f })
            {
                var c64 = new Box(0, 0, cw, UiLayout.LoginH); var c84 = new Box(0, 0, cw, UiLayout.LoginHTall);
                var i84 = UiLayout.FrameContent(c84, cardBig);
                float tw64 = UiLayout.LoginTextW(c64, UiLayout.FrameContent(c64, cardBig)), tw84 = UiLayout.LoginTextW(c84, i84);
                if (W(wait, TextFit.Floor(13)) <= tw64) errs.Add($"column {cw:0}: the wait line fits one line, so this check no longer covers the tall card");
                float boxH = i84.YMax - 26;   // Screens.LoginCard: from 30 under the card top to 4 under its content
                // Ui.TextPx shrinks a wrapped box from 13 to TextFit.Floor(13) until it fits (a line is about 1.25 em)
                foreach (var wl in waits)
                    if (!Enumerable.Range(TextFit.Floor(13), 13 - TextFit.Floor(13) + 1).Any(px => TextFit.WrapLines(wl, tw84, px, (t, p2) => W(t, p2)) * px * 1.25 <= boxH + 2))
                        errs.Add($"column {cw:0}: \"{wl}\" overflows {tw84:0}x{boxH:0}");
            }
            var extrasSrc = Src("ExtrasScreens.cs");
            var foot = Regex.Match(extrasSrc, @"SkillTomesFoot = ""([^""]+)""").Groups[1].Value;
            foreach (float w in new[] { 300f, 330f })
                if (foot.Length == 0 || TextFit.WrapLines(foot, w, 11, (t, px) => W(t, px)) > 2) errs.Add($"Skill Tomes line over two lines at {w:0}");
            if (18 + ExtrasFootH(extrasSrc) < 2 * 14) errs.Add("Skill Tomes box under two 11-point lines");
            foreach (float room in new[] { 260f, 328f, 420f })
            {
                var (first, each) = UiLayout.RankTargetChips(room);
                if (Math.Abs(first + 5 * each - room) > 0.01 || each < Math.Min(UiLayout.RankChipMinW, room / 6) - 0.01) errs.Add($"rank chips at {room:0}: {first:0} + 5x{each:0}");
                // "Next ★": the star is a tail icon (16 + 4), the label keeps TextFit.PlateEdge from each side of its plate
                if (room >= 328 && W("Next ", 11, true) > first - 20 - 2 * TextFit.PlateEdge) errs.Add($"\"Next\" does not fit a {first:0}-unit chip");
            }
            var narrow = UiLayout.Modes(new Box(0, 44, 1040, 380), 6, 1040).Min(b => b.W);
            if (TextFit.WrapLines(GameData.Titan.Name, narrow - 24, 15, (t, px) => W(t, px, true)) > 2) errs.Add($"the Titan's name over two lines in a {narrow:0}-unit mode card");
            check(errs.Count == 0, $"L368: the login wait line, Skill Tomes line, Next star chip and Titan mode title get the room they need (no SBFIT cut){(errs.Count > 0 ? "; " + errs[0] : "")}");
            var bars = Src("BattleController.Bars.cs"); var consent = Src("ConsentScreen.cs");
            // Battle names stay after the icon row's start (iconsX): starting them at the bar's edge put the element icon over
            // their first letters (run 49471120335); their cut waits on an owner choice (wider pill or a second line).
            check(screens.Contains("Ui.FitsAtFloor(rl, tw, 12) ? rl :") && Method(screens, "void DrawHomeWide(Rect area)").Contains("LoginCardH(") && Method(screens, "void LoginCard(Rect r)").Contains("TextAnchor.UpperLeft, true)")
                  && modes.Contains("Ui.FitsLine(c.Title, band.width - 12, 12, true)") && bars.Contains("Ui.Text(new Rect(iconsX, iy - 2, Mathf.Max(20, rightEnd - iconsX)") && !bars.Contains("float nx =")
                  && consent.Contains("st.CalcHeight(") && consent.Contains("Mathf.Max(30, hs[i] + 6)") && !consent.Contains("b.width, 30), \"• \"") && Src("App.TeamCamera.cs").Contains("public const float FriendsTeamX = -3.0f;"),
                "L368: the quest reward line (count dropped only when the whole line doesn't fit), mode titles, consent details (30-unit rows when they fit) and the Friends board keep their layout fixes; battle names keep main's start");
            // WrapSplit breaks only at spaces: a word wider than the box keeps its own line whole.
            {
                double M(string t, int px) => t.Length * 8.0;
                var ws = TextFit.WrapSplit("Lucan Brightshield", 80, 14, M);
                check(ws.Count == 2 && ws[0] == "Lucan" && ws[1] == "Brightshield" && TextFit.WrapLines("Then Seraphine on day 60", 1000, 12, M) == 1,
                    "L368: TextFit.WrapSplit breaks only at spaces (never \"Brightshiel / d\")");
            }
        }

        // ---------- L368/L373 calendar: the Login Calendar's milestone panel at every display shape ----------
        // Every shape x every milestone hero (as the next one, with the one after it) x the longest "when" texts: the required rows
        // (head, name, rarity line, "Then ...") are all planned (none dropped), each row fits the text column at the floor size
        // (ApproxWidth + 15%, bold 10% wider), a tall panel keeps a portrait of at least PortraitMin and the "not a streak" rule,
        // and on phones in landscape the Ultimate shows. The panel geometry mirrors CalendarScreens.CalendarPanel: Skin.FrameReach("card").Out off each side,
        // then Ui.CardContent (UiLayout.FrameContent with skin "card" 76).
        {
            double FW(string t, int px, bool bold) => Accessibility.ApproxWidth(t, TextFit.Floor(px), false) * 1.15 * (bold ? 1.1 : 1);
            var card = new UiLayout.Border9(76, 76, 76, 76);
            var errs = new List<string>(); var seen = new List<string>();
            foreach (var s in DisplayShapes.Matrix)
            {
                var area = new Box(0, 0, s.Landscape ? s.UnitsW : DisplayShapes.ColumnW, s.UnitsH - 44 - 64);
                var P = CalendarLayout.Calendar(area, s.Landscape, 48).Panel;
                float k = UiLayout.FrameScale(P.W, P.H, card, 0.5f), reach = 76 * k * 0.55f + 1;
                var inner = UiLayout.FrameContent(new Box(P.X + reach, P.Y, Math.Max(0, P.W - 2 * reach), P.H), card);
                bool phoneLand = s.Mobile && s.Landscape && s.Name.StartsWith("phone");
                for (int i = 0; i < Calendar.Milestones.Length; i++)
                    foreach (var when in new[] { "Today", "Tomorrow", "In 23 days", "In 113 days" })
                    {
                        var ms = Calendar.Milestones[i]; var h = GameData.Hero(ms.Hero);
                        var next = i + 1 < Calendar.Milestones.Length ? Calendar.Milestones[i + 1] : null;
                        var c = new CalendarLayout.PanelContent
                        {
                            Day = ms.Day, When = when, Name = h.Name, ShortName = h.ShortName, Rarity = new[] { h.Rarity.ToString(), h.Element.ToString(), GameData.RoleName(h.Role) },
                            Ultimate = h.Skills.LastOrDefault(x => x.Cooldown > 0)?.Name, AfterName = next != null ? GameData.Hero(next.Hero).ShortName : null, AfterDay = next?.Day ?? 0,
                        };
                        var plan = CalendarLayout.Panel(inner.W, inner.H, c, FW);
                        var kinds = plan.Rows.Select(r => r.Kind).ToList();
                        string at = $"{s.Name} {h.Id} \"{when}\" (text {plan.TextW:0}x{inner.H:0})";
                        if (plan.Dropped > 0) errs.Add($"{at}: {plan.Dropped} row(s) dropped");
                        foreach (var need in new[] { CalendarLayout.PanelLine.Head, CalendarLayout.PanelLine.Name, CalendarLayout.PanelLine.Rarity })
                            if (!kinds.Contains(need)) errs.Add($"{at}: no {need} row");
                        if (plan.Tall && next != null && !kinds.Contains(CalendarLayout.PanelLine.Then)) errs.Add($"{at}: no Then row");
                        foreach (var r in plan.Rows) if (FW(r.Text, r.Size, r.Bold) > plan.TextW + 0.5) errs.Add($"{at}: \"{r.Text}\" cut ({FW(r.Text, r.Size, r.Bold):0} > {plan.TextW:0})");
                        if (plan.Tall && plan.Portrait < CalendarLayout.PortraitMin - 0.01f) errs.Add($"{at}: portrait {plan.Portrait:0} under {CalendarLayout.PortraitMin}");
                        if (phoneLand && !kinds.Contains(CalendarLayout.PanelLine.Ultimate)) errs.Add($"{at}: no Ultimate on a phone in landscape");
                        if (plan.Tall && !kinds.Contains(CalendarLayout.PanelLine.Rule)) errs.Add($"{at}: no \"not a streak\" rule on a side panel");
                        if (h.Id == "lucan" && when == "In 23 days") seen.Add($"{s.Name}: {plan.Rows.Count} rows, portrait {plan.Portrait:0}, text {plan.TextW:0}, rule={kinds.Contains(CalendarLayout.PanelLine.Rule)} ult={kinds.Contains(CalendarLayout.PanelLine.Ultimate)}");
                    }
            }
            if (Environment.GetEnvironmentVariable("SB_CALPANEL_DUMP") == "1") foreach (var l in seen) Console.WriteLine("  calpanel " + l);
            check(errs.Count == 0, $"L368/L373 calendar: at all {DisplayShapes.Matrix.Length} shapes the milestone panel plans every required line whole (head, name, rarity, Then), drops none, keeps a {CalendarLayout.PortraitMin}-unit portrait, shows the rule on every side panel and the Ultimate on phones in landscape ({errs.Count} faults){(errs.Count > 0 ? "; first: " + errs[0] : "")}");
            var cal = Src("CalendarScreens.cs"); var shotsSrc = Src("ShotsMode.cs");
            var wf = File.ReadAllText(Path.Combine(root, "..", ".github", "workflows", "sigilbound-unity.yml"));
            check(cal.Contains("CalendarLayout.Panel(inner.width, inner.height, content, (t, px, bold) => Ui.FloorWidth(") && cal.Contains("CalPanelDropped = plan.Dropped")
                  && shotsSrc.Contains("SBCALPANEL matrix-calendar lines={CalPanelLines} dropped={CalPanelDropped}") && wf.Contains("grep -q '^SBCALPANEL .*BROKEN'"),
                "L373 calendar: the panel draws CalendarLayout.Panel's rows measured at the floor size, and the matrix tour logs SBCALPANEL and fails on a dropped line");
        }

        // ---------- rule 13: safe area ----------
        var banner = Method(upd, "void DrawBanner()");
        check(banner.Contains("Ui.Begin(true);") && banner.Contains("Ui.SafeContent(16)") && banner.Contains("Ui.Button(btn,") && banner.Contains("Ui.Tap") && !banner.Contains("Screen.dpi"),
            "ux rule 13: the update banner is drawn in Ui units inside the safe area, with the shared buttons");

        // ---------- rule 14: numbers and words ----------
        var literals = code.SelectMany(kv => Literals(kv.Value).Select(l => (kv.Key, l))).ToList();
        var banned = new List<string>();
        foreach (var w in Words.Banned)
            foreach (var (f, l) in literals)
                if (Regex.IsMatch(l, $@"(?<![A-Za-z_]){Regex.Escape(w)}(?![A-Za-z_])")) banned.Add($"{f}: \"{w}\" in \"{l}\"");
        check(banned.Count == 0, $"ux rule 14: one name per feature (no {string.Join(", ", Words.Banned.Take(4))}… in client strings){(banned.Count > 0 ? "; " + banned[0] : "")}");
        var topBar = Method(app, "void DrawTopBar(Rect r)");
        check(topBar.Contains("full[i + n0] = Ui.Fmt(curs[i].Item2)") && topBar.Contains("TopBarFit.Compact(curs[i].Item2)") && !topBar.Contains(".ToString()") && ui.Contains("n >= 100_000 ?"),
            "ux rule 14: counts go through Ui.Fmt (12,345 up to 99,999); a condensed top bar uses TopBarFit.Compact (owner \"Fit all\")");
        check(new Reward { Common = 2, Mystic = 1, Tome = 1 }.ToString() == "2 Worn Shards, 1 Mystic Shard, 1 Skill Tome", "ux rule 14: Reward text names items through ShardName and TomeName, as the results do");
        check(Src("ModesScreen.cs").Contains("Words.Unlock(") && map.Contains("Act1Title") && Sigilbound.Core.GameData.Act1Title.StartsWith("Act I · "), "ux rule 14: both acts' banners carry a subtitle");
    }
}
