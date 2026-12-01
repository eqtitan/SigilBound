// The layout standard (docs/sigilbound/art/UI_LAYOUT.md, PLAN step 138) as checks at every display shape in
// Core/DisplayShapes.Matrix: phones at 16:9, 19.5:9, 20:9 (the owner's Galaxy S26+ at 2000x923, and 2400x1080) and 21:9
// both ways round, a 4:3 tablet both ways round, a 16:9 desktop. The owner's S26+ screenshots of build 299 are the cases:
// status icons on the next plate's level and name, Azura's plate carried up among the enemy plates, "Turn Meter -" with no
// number, "649 RESIST" far from any unit, "Kharvok the Ashen Titan" under "2 left", "Morwenna Abyss-(" into "In team #2",
// "Bran…" / "Mor…" in the chapter list, the Daily Quests buttons on the frame, the map labels on each other, the
// see-through Round pill and the green wash on 11-1. Text widths use Accessibility.ApproxWidth (a font-free estimate).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class LayoutStandardTests
{
    static double W(string t, int px, bool serif = false) => Accessibility.ApproxWidth(t, px, serif);

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nLayout standard (UI_LAYOUT.md, step 138) at every display shape:");
        var M = DisplayShapes.Matrix;

        // ---- rule 1: the matrix ----
        bool Has(int w, int h, bool mobile) => M.Any(s => s.PxW == w && s.PxH == h && s.Mobile == mobile);
        var aspects = new[] { 16 / 9.0, 19.5 / 9, 20 / 9.0, 21 / 9.0 };
        bool phones = aspects.All(a => M.Any(s => s.Mobile && s.Landscape && Math.Abs(s.Aspect - a) < 0.03) && M.Any(s => s.Mobile && !s.Landscape && Math.Abs(s.Aspect - a) < 0.03));
        check(phones && Has(2000, 923, true) && Has(2340, 1080, true) && Has(2048, 1536, true) && Has(1536, 2048, true) && Has(1920, 1080, false),
            $"layout rule 1: the display matrix has phones at 16:9, 19.5:9, 20:9 and 21:9 both ways round (incl. 2000x923 and 2340x1080), a 4:3 tablet both ways, a 16:9 desktop ({M.Length} shapes)");

        // ---- rule 2: scale from the short side ----
        bool scale = M.All(s => s.Landscape ? Math.Abs(s.UnitsH - DisplayShapes.RefH(s.Mobile)) < 0.01 : Math.Abs(s.UnitsW - DisplayShapes.ColumnW) < 0.01);
        var land = M.Where(s => s.Mobile && s.Landscape).ToList();
        check(scale && land.All(s => s.Scale > 0) && land.Max(s => s.UnitsW) > land.Min(s => s.UnitsW),
            "layout rule 2: landscape lays out RefH units tall (480 phone and tablet, 600 desktop), portrait a 390-unit column: text is the same size in units on every shape, wider screens only get more room");

        // ---- rule 4: shrink, then ellipsize ----
        Func<string, int, double> sans = (t, px) => W(t, px), serif = (t, px) => W(t, px, true);
        var (px1, s1) = TextFit.Fit("Kharvok the Ashen Titan", 400, 17, TextFit.Floor(17), serif);
        var (px2, s2) = TextFit.Fit("Kharvok the Ashen Titan", 200, 17, TextFit.Floor(17), serif);
        var (px3, s3) = TextFit.Fit("Kharvok the Ashen Titan", 120, 17, TextFit.Floor(17), serif);
        var tagged = TextFit.Cut("<color=#ffcc00>★★★★</color>  Morwenna Abyss-Crowned", 120, 14, sans);
        check(px1 == 17 && s1 == "Kharvok the Ashen Titan" && px2 < 17 && px2 >= TextFit.Floor(17) && s2 == "Kharvok the Ashen Titan" && px3 == TextFit.Floor(17)
              && s3.EndsWith(TextFit.Ellipsis) && serif(s3, px3) <= 120.5 && TextFit.Floor(12) == 11 && TextFit.Floor(20) == 15 && TextFit.Floor(11) == 11
              && tagged.EndsWith(TextFit.Ellipsis + "</color>") == false && tagged.Contains("</color>") && sans(tagged, 14) <= 120.5 && !TextFit.Cut("A B", 1, 12, sans).StartsWith(TextFit.Ellipsis),
            $"layout rule 4: a line shrinks to 3/4 of its size (never under 11), then is cut with \"…\" that fits, tags kept ({px2}pt fits 200; at 120: \"{s3}\")");

        // ---- rule 5: title and tag never share pixels; the eight R15 screens at the font-metric estimate ----
        // Menu screens are a 390-unit column on every shape (Ui.ColumnW), so these hold everywhere.
        float col = DisplayShapes.ColumnW - 2 * 16;
        var cases = new List<(string screen, string title, int tsz, bool tserif, string tag, int gsz, float rowW)>
        {
            ("trials", "Kharvok the Ashen Titan", 17, true, "2 left", 13, col - 46),
            ("trials", "Dungeons", 17, true, "9 runs left", 13, col - 46),
            ("heroes", "★★★★  Morwenna Abyss-Crowned", 14, false, "In team #2", 12, col - 70 - 10),
            ("heroes", "★★★★★★  Stormbearer of the Gale", 14, false, "12,345", 13, col - 70 - 10),
        };
        int tagBad = 0, cutBad = 0; string tagFirst = null;
        foreach (var c in cases)
        {
            var tt = UiLayout.TitleAndTag(new Box(0, 0, c.rowW, 26), (float)W(c.tag, c.gsz) + 2);
            var fit = TextFit.Fit(c.title, tt.Title.W, c.tsz, TextFit.Floor(c.tsz), c.tserif ? serif : sans);
            bool overlap = tt.Title.Overlaps(tt.Tag) || tt.Title.XMax + UiLayout.TagGap > tt.Tag.X + 0.5f;
            if (overlap || W(c.tag, c.gsz) > tt.Tag.W + 0.5) { tagBad++; tagFirst ??= $"{c.screen} '{c.title}' / '{c.tag}'"; }
            if ((c.tserif ? serif : sans)(fit.shown, fit.px) > tt.Title.W + 0.5) cutBad++;
        }
        var kharvok = TextFit.Fit("Kharvok the Ashen Titan", UiLayout.TitleAndTag(new Box(0, 0, col - 46, 26), (float)W("2 left", 13) + 2).Title.W, 17, TextFit.Floor(17), serif);
        check(tagBad == 0 && cutBad == 0 && kharvok.shown == "Kharvok the Ashen Titan",
            $"layout rule 5: titles and their tags (Trials \"2 left\", Heroes \"In team #2\") keep a gap and the title fits its share; \"Kharvok the Ashen Titan\" shows whole at {kharvok.px}pt{(tagFirst != null ? "; bad: " + tagFirst : "")}");

        // The Trials footer wraps to at most two lines at its floor in the column (it was one line cut at both ends).
        double footW = W(Sigilbound.Client_Stub.TrialsFooter, TextFit.Floor(12));
        check(footW / (col - 20) <= 2.0,
            $"layout rule 5: the Trials footer fits two lines ({footW:0} units of text in {col - 20:0}-unit lines)");

        // The chapter popup's stage rows at every landscape shape: three enemy names keep EnemyMinW (or the gear chance
        // makes way), and "Brannoc" over "Lv56" fits its chip.
        int rowBad = 0; string rowFirst = null;
        foreach (var s in M.Where(x => x.Landscape))
        {
            var area = new Box(0, 0, s.UnitsW - 20, s.UnitsH - 160);
            var list = UiLayout.StageList(area, false, s.UnitsW);
            var row = new Box(list.X + 10, 0, list.W - 20, 60);
            foreach (bool shards in new[] { false, true })
            {
                var L = UiLayout.StageRow(row, 3, shards);
                bool names = L.EnemyW - 4 - 28 >= W("Brannoc", 11) || L.EnemyW >= 120;
                bool clear = !L.Enemies.Overlaps(L.Gold) && !L.Gold.Overlaps(L.Button) && (L.Gear.W <= 0 || (!L.Gear.Overlaps(L.Gold) && L.EnemyW >= UiLayout.EnemyMinW - 0.5f));
                if (!names || !clear) { rowBad++; rowFirst ??= $"{s} enemy {L.EnemyW:0} gear {L.Gear.W:0}"; }
            }
        }
        check(rowBad == 0, $"layout rule 5: chapter stage rows keep room for three enemy names beside the drops at every landscape shape{(rowFirst != null ? "; bad: " + rowFirst : "")}");

        // ---- rule 6: obstacle-aware labels: battle plates with their icon rows ----
        // The owner's 10-6 frame rebuilt in layout units at each landscape shape: four enemies on the far row (pinned near
        // the floor), four allies on the near row, every unit with a status row (3-4 icons, one stacked) and each enemy
        // with an intent chip. Footprints must not overlap, and no plate moves further than MaxUp rows / MaxSide steps.
        int plateBad = 0, farBad = 0; string plateFirst = null;
        foreach (var s in M.Where(x => x.Landscape))
        {
            float sw = s.UnitsW, floor = 18 + 192 + 8 - 56, maxY = s.UnitsH - 40;
            float cx = sw / 2, spread = Math.Min(150, sw / 7);
            var boxes = new List<PlateBox>(); var anchors = new List<PlateBox>();
            string[] enemies = { "Hollow Hask", "Hollow Kaito", "Hollow Maelis", "Warlord Thrain" }, allies = { "Ulfgar", "Morwenna", "Azura", "Vex" };
            for (int i = 0; i < 4; i++)
            {
                float w = Math.Max(96, (float)W(enemies[i], 12) + 17), x = cx + (i - 1.5f) * spread * 0.9f - w / 2, y = floor + 56 + (i % 2) * 6;
                boxes.Add(PlateLayout.Footprint(x, y, w, 30, 26 + 6 + 8 * 6.2f, 26, PlateLayout.IconRowWidth(4, 1, 18), 18, false));
            }
            for (int i = 0; i < 4; i++)
            {
                float w = Math.Max(96, (float)W(allies[i], 12) + 17), x = cx + (i - 1.5f) * spread - w / 2, y = floor + 56 + 70 + (i == 2 ? -40 : 0);   // Azura stands a little back
                boxes.Add(PlateLayout.Footprint(x, y, w, 30, 0, 0, PlateLayout.IconRowWidth(3, 0, 18), 18, false));
            }
            anchors.AddRange(boxes);
            PlateLayout.Resolve(boxes, floor, 4, sw - 4, maxY);
            if (PlateLayout.Overlapping(boxes) > 0) { plateBad++; plateFirst ??= $"{s}: " + string.Join(" ", boxes.Select(b => $"[{b.X:0},{b.Y:0} {b.W:0}x{b.H:0}]")); }
            for (int i = 0; i < boxes.Count; i++)
                if (anchors[i].Y - boxes[i].Y > PlateLayout.MaxUp * PlateLayout.Step + 0.5f || boxes[i].Y - anchors[i].Y > PlateLayout.MaxDown * PlateLayout.Step + 0.5f
                    || Math.Abs(boxes[i].X - anchors[i].X) > PlateLayout.MaxSide * PlateLayout.Side + 0.5f) farBad++;
        }
        check(plateBad == 0 && farBad == 0,
            $"layout rule 6: battle plate footprints (intent chip, name, bars and status-icon row) never overlap at any landscape shape, and each stays near its unit{(plateFirst != null ? "; first bad: " + plateFirst : "")}");
        // The footprint counts the icon row: a row wider than the plate widens it, and it hangs under the bars.
        var fp = PlateLayout.Footprint(100, 200, 96, 30, 0, 0, PlateLayout.IconRowWidth(5, 1, 18), 18, false);
        var fpc = PlateLayout.Footprint(100, 200, 96, 30, 60, 24, PlateLayout.IconRowWidth(5, 0, 16), 16, true, 4);
        check(fp.W > 96 && fp.Y == 200 && Math.Abs(fp.H - (30 + 5 + 18)) < 0.01 && fpc.Y == 176 && fpc.X < 100 && Math.Abs(fpc.X + fpc.W / 2 - 148) < 0.01,
            "layout rule 6: a plate's footprint includes its intent chip above and its status-icon row (wider than the plate when it has many icons) below");
        // The owner's case: an ally whose natural spot is taken moves a little sideways or down, not eight rows up into the
        // enemy band (the old rule tried straight up first).
        var azura = new List<PlateBox> { new PlateBox(400, 300, 120, 53), new PlateBox(540, 300, 120, 53), new PlateBox(470, 296, 110, 53) };
        PlateLayout.Resolve(azura, 100, 4, 1000, 460);
        check(PlateLayout.Overlapping(azura) == 0 && azura[2].Y >= 296 - 4 * PlateLayout.Step,
            $"layout rule 6: a blocked plate takes the nearest free spot (Azura's plate went to {azura[2].X:0},{azura[2].Y:0}, not up among the enemy plates)");

        // ---- rule 6: map labels at every landscape shape ----
        int mapBad = 0; string mapFirst = null;
        string[] act1 = GameData.Chapters.Take(GameData.ClassicChapters).ToArray();
        foreach (var s in M.Where(x => x.Landscape))
        {
            float top = 78, nav = 64, track = 58;
            var map = new Box(10, top + 8, s.UnitsW - 20, s.UnitsH - top - nav - track - 24);
            var img = MapLayout.ImageRect(map, MapLayout.Act1Aspect, MapLayout.Act1Painted);
            float medal = MapLayout.MedalSize(img.H);
            var centres = MapLayout.Act1Painted.Select(p => (img.X + p.x * img.W, img.Y + p.y * img.H)).ToList();
            var widths = act1.Select(n => (float)W(n, 11) + 24).ToList();
            var keep = new[] { new Box(map.CenterX - 170, map.Y + 3, 340, 40), new Box(map.XMax - 190, map.Y + 12, 176, 26) };
            var placed = MapLayout.Labels(centres, medal, widths, keep, map);
            var medals = centres.Select(c => MapLayout.MedalBox(c.Item1, c.Item2, medal)).ToList();
            for (int i = 0; i < placed.Length; i++)
            {
                var l = placed[i].Label;
                bool ok = placed[i].Clear && l.Inside(map) && !medals.Any(m => m.Overlaps(l)) && !placed.Where((p, j) => j != i).Any(p => p.Label.Overlaps(l)) && !keep.Any(k => k.Overlaps(l));
                if (!ok) { mapBad++; mapFirst = (mapFirst == null ? "" : mapFirst + "; ") + $"{s} '{act1[i]}' at {l} (medal {medal:0}, map {img.W:0}x{img.H:0})"; }
            }
        }
        check(mapBad == 0, $"layout rule 6: campaign map labels sit clear of every medallion, label, the title and the counter, inside the map, at every landscape shape{(mapFirst != null ? "; first bad: " + mapFirst : "")}");

        // ---- floating numbers stay with their unit ----
        var rng = new Random(138); int drift = 0;
        for (int t = 0; t < 400; t++)
        {
            var live = new List<NumBox>();
            double ax = rng.Next(100, 2200), ay = rng.Next(200, 1000);
            for (int k = 0; k < 6; k++)
            {
                string text = k % 3 == 0 ? "CRIT 1,067" : "649";
                double h = 34 * (k % 3 == 0 ? 1.3 : 1);
                double r = rng.NextDouble() * 2 - 1;
                var b = NumberLayout.Place(ax, ay, NumberLayout.Width(text, h), h, live, 2340, 1080, 130, 37, r);
                double start = Math.Max(NumberLayout.Width(text, h) / 2 + NumberLayout.Margin, Math.Min(2340 - NumberLayout.Width(text, h) / 2 - NumberLayout.Margin, ax + r * NumberLayout.Spread * h));
                if (Math.Abs(b.X - start) > NumberLayout.MaxDrift(NumberLayout.Width(text, h), h) + 1) drift++;
                live.Add(b);
            }
        }
        check(drift == 0, $"floating numbers move at most MaxDrift sideways from their start (\"649 RESIST\" floated to the screen edge on 11-1): {drift} too far");
        check(Battle.TmText(0.3, false) == "Turn Meter -30%" && Battle.TmText(0.15, true) == "Turn Meter +15%",
            "combat text: Turn Meter gains and drains say how much (\"Turn Meter -\" had no number)");

        // ---- rule 8 and the green wash: source checks ----
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "layout standard: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string ui = Src("Ui.cs"), bc = Src("BattleController.cs"), fx = Src("SkillFx.cs"), shots = Src("ShotsMode.cs"), screens = Src("Screens.cs"), map2 = Src("WorldMap.cs");
        check(ui.Contains("public const float HudBacking = 0.9f;") && bc.Contains("new Color(0.06f, 0.05f, 0.08f, Ui.HudBacking)") && !bc.Contains("new Color(0.06f, 0.05f, 0.08f, 0.6f), st > 0"),
            "layout rule 8: the Round pill (and the HUD's other backings) are at least 90% opaque, so a bright sky disc can't show through");
        check(fx.Contains("var c = _flashC * (a * a);") && fx.Contains("FlashGap") && fx.Contains("FlashPeak = 0.1f"),
            "the crit flash fades out, peaks at 0.1 and can't chain (it held full strength and restarted on every crit: the 11-1 green wash)");
        check(ui.Contains("TextFit.Fit(text, r.width + 1, top, floor") && ui.Contains("public static (int px, string shown) FitLine(") && screens.Contains("UiLayout.TitleAndTag(") && Src("TrialsScreens.cs").Contains("UiLayout.TitleAndTag(") && Src("TrialsScreens.cs").Contains(Sigilbound.Client_Stub.TrialsFooter),
            "layout rule 4/5: Ui.Text fits every line with Core TextFit, and the Trials and Heroes rows lay out title and tag with UiLayout.TitleAndTag");
        check(screens.Contains("var inner = Ui.CardContent(r);") && screens.Contains("_questScroll = Scroller.Begin(list, _questScroll, contentH);") && !screens.Contains("QuestsCard(new Rect(0, y, left.width, QuestsHeight))"),
            "layout rule 3: the Daily Quests banner and frame stay put (only the rows scroll) and the buttons sit inside the frame's content rect");
        check(map2.Contains("MapLayout.Labels(centres, s, widths, keepOut") && map2.Contains("float s = MapLayout.MedalSize(img.height);") && bc.Contains("PlateLayout.Footprint(") && bc.Contains("PlateExtras(u, 18)") && bc.Contains("PlateExtras(u, 16)"),
            "layout rule 6: the map and both battle HUDs (landscape, portrait) place labels with their obstacles (Core MapLayout, PlateLayout.Footprint)");
        check(shots.Contains("-sbShotsMatrix=") && shots.Contains("SBFIT matrix-") && shots.Contains("SBFLASH matrix-"),
            "layout rule 1: the smoke tour shoots the fixed screens at every display shape (-sbShotsMatrix) and logs SBFIT, SBPLATES and SBFLASH");
        string wf = File.ReadAllText(Path.Combine(root, "..", ".github", "workflows", "sigilbound-unity.yml"));
        var missing = M.Where(s => !wf.Contains($"{s.Name}:{s.PxW}x{s.PxH}:{(s.Mobile ? "m" : "d")}")).Select(s => s.Name).ToList();
        check(missing.Count == 0 && wf.Contains("-sbShotsMatrix=\"$name\""),
            $"layout rule 1: the CI matrix step runs every DisplayShapes.Matrix shape at its size and scale{(missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "")}");
    }
}

// The Trials footer text, as the client draws it (App.TrialsFooter in Client/TrialsScreens.cs; the client can't be
// referenced here, so the same text, and a check that it still matches).
namespace Sigilbound
{
    static class Client_Stub
    {
        public const string TrialsFooter = "Everything resets daily. Every reward is earned by playing: there is nothing to buy.";
    }
}
