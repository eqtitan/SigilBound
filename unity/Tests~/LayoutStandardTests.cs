// The layout standard (docs/sigilbound/art/UI_LAYOUT.md, PLAN step 138) as checks at every display shape in
// Core/DisplayShapes.Matrix: phones at 16:9, 19.5:9, 20:9 (the owner's Galaxy S26+ at 2000x923, and 2400x1080) and 21:9,
// a 4:3 tablet and 16:9 and 21:9 desktops, all in landscape (phones and tablets are locked to landscape: decisions/landscape-only). The owner's S26+ screenshots of build 299 are the cases:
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
        bool desk21 = M.Any(s => !s.Mobile && s.Landscape && Math.Abs(s.Aspect - 21 / 9.0) < 0.05);
        var aspects = new[] { 16 / 9.0, 19.5 / 9, 20 / 9.0, 21 / 9.0 };
        bool phones = aspects.All(a => M.Any(s => s.Mobile && s.Landscape && Math.Abs(s.Aspect - a) < 0.03));
        // Landscape only (owner 2026-12-18, decisions/landscape-only): no portrait shape is checked, and ProjectSetup and
        // App.Awake must keep phones and tablets from turning to portrait.
        string uroot = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && uroot != null && !Directory.Exists(Path.Combine(uroot, "Assets", "Sigilbound", "Client")); i++) uroot = Path.GetDirectoryName(uroot);
        string setup = uroot == null ? "" : File.ReadAllText(Path.Combine(uroot, "Assets", "Sigilbound", "Editor", "ProjectSetup.cs"));
        string app = uroot == null ? "" : File.ReadAllText(Path.Combine(uroot, "Assets", "Sigilbound", "Client", "App.cs"));
        bool locked = uroot == null || setup.Contains("allowedAutorotateToPortrait = false;") && setup.Contains("allowedAutorotateToPortraitUpsideDown = false;")
            && setup.Contains("allowedAutorotateToLandscapeLeft = true;") && setup.Contains("allowedAutorotateToLandscapeRight = true;")
            && app.Contains("autorotateToPortrait = false;") && app.Contains("autorotateToPortraitUpsideDown = false;");
        check(phones && M.All(s => s.Landscape) && locked && Has(2000, 923, true) && Has(2340, 1080, true) && Has(2048, 1536, true) && Has(1920, 1080, false) && desk21,
            $"layout rule 1: the display matrix has phones at 16:9, 19.5:9, 20:9 and 21:9 (incl. 2000x923 and 2340x1080), a 4:3 tablet and a 16:9 and 21:9 desktop, all landscape, and phones and tablets cannot turn to portrait ({M.Length} shapes)");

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

        // An open chapter's road at every landscape shape, both acts: six stops clear of each other, of the words above and of the plate, and
        // the plate's parts clear of each other, with room for three enemies' names.
        int roadBad = 0; string roadFirst = null; void Road(bool ok, string why) { if (ok) return; roadBad++; roadFirst ??= why; }
        foreach (var s in M.Where(x => x.Landscape)) foreach (bool act2 in new[] { false, true }) foreach (float tap in new[] { 44f, 52f, 60f })
        {
            bool own = s.UnitsW < 700; var pts = act2 ? MapLayout.Act2Painted : MapLayout.Act1Painted;
            var lay = MapLayout.Campaign(new Box(0, 56, s.UnitsW, s.UnitsH - 120), own, false, true, act2, pts, tap);
            var a = new Box(lay.Img.X, lay.Img.Y, lay.Img.W, (lay.TrackInColumn ? lay.Img.YMax : lay.Track.YMax) - lay.Img.Y); var L = MapLayout.Road(a, tap);
            string at = $"{s} act {(act2 ? 2 : 1)} tap {tap:0}";
            var stops = Enumerable.Range(0, 6).Select(i => MapLayout.RoadStop(L, i, 6)).Select(b => new Box(b.X, b.Y, b.W, b.H + MapLayout.RoadLabelH)).ToList();
            for (int i = 0; i < 6; i++)
            {
                Road(stops[i].Inside(L.Road), $"{at}: stop {i} {stops[i]} outside {L.Road}"); Road(!stops[i].Overlaps(L.Story) && !stops[i].Overlaps(L.Plate) && stops[i].W >= 39.9f, $"{at}: stop {i} {stops[i]}");
                if (i > 0) Road(stops[i].X - stops[i - 1].XMax >= 6, $"{at}: stops {i - 1} and {i} touch");
            }
            var parts = new[] { L.Label, L.Enemies, L.Drops, L.Go }; for (int i = 0; i < 4; i++) { Road(parts[i].Inside(L.Plate), $"{at}: plate part {i} {parts[i]} outside {L.Plate}"); if (i > 0) Road(parts[i].X >= parts[i - 1].XMax, $"{at}: plate parts {i - 1}/{i}"); }
            Road(L.Enemies.W / 3 >= W("Brannoc", 11), $"{at}: {L.Enemies.W / 3:0} units an enemy"); Road(!L.Title.Overlaps(L.Prev) && !L.Next.Overlaps(L.Close) && L.Prev.X >= a.X, $"{at}: title row"); Road(UiLayout.LabelRoom(L.Go, true) >= 4 * 0.8f * 13, $"{at}: Team button {L.Go.W:0} wide"); Road(L.Go.H >= tap && L.Close.W >= tap, $"{at}: tap size");
            foreach (var (px, py) in pts) { var v = MapLayout.RoadView(px, py, MapLayout.Aspect(act2), a.W / a.H, 2.1f); Road(v.X >= 0.04f && v.Y >= 0.04f && v.XMax <= 0.96f && v.YMax <= 0.96f && Math.Abs(v.W * MapLayout.Aspect(act2) / v.H - a.W / a.H) < 0.01f, $"{at}: view {v}"); }
        }
        check(roadBad == 0, $"layout rule 5: an open chapter's six stops and its plate keep clear of each other at every landscape shape{(roadFirst != null ? $"; {roadBad} bad: " + roadFirst : "")}");

        // ---- rule 6: the owner-approved unit frames (one box per unit, icons inside it) ----
        // The owner's 10-6 frame rebuilt in layout units at every shape: four enemies on the far row (each with a target chip,
        // one a boss with a name row), four allies on the near row (Azura a little further back), frames anchored just
        // above each head. Footprints must not overlap, every frame stays near its unit, and each ally frame stays over its
        // own ally (never more than its own width sideways, never more than two rows up toward the enemies).
        int plateBad = 0, farBad = 0, allyBad = 0; string plateFirst = null;
        foreach (var s in M)
        {
            bool portrait = !s.Landscape, narrow = portrait || UiLayout.Compact(s.UnitsW);
            float sw = s.UnitsW, floor = portrait ? 200 : 18 + 136 + 8, maxY = portrait ? s.UnitsH - 130 : s.UnitsH - 40;
            float cx = sw / 2, spread = portrait ? sw / 4.6f : Math.Min(150, sw / 7);
            float headE = floor + 70, headA = Math.Min(portrait ? floor + 260 : floor + 150, maxY - 6);
            var boxes = new List<PlateBox>(); var anchors = new List<PlateBox>(); var widths = new List<float>();
            for (int i = 0; i < 8; i++)
            {
                bool enemy = i < 4, boss = i == 3;
                int k = i % 4;
                float w = UnitFrame.Width(narrow, boss), h = UnitFrame.Height(boss);
                float x = cx + (k - 1.5f) * spread * (enemy ? 0.9f : 1f) - w / 2;
                float bottom = enemy ? headE + (k % 2) * 6 : headA + (k == 2 ? -40 : 0);
                x = Math.Max(4, Math.Min(sw - 4 - w, x));
                var r = UnitFrame.At(x, bottom - h, w, boss);
                boxes.Add(UnitFrame.Footprint(r, enemy ? 26 + 6 + 8 * 6.2f : 0, false)); widths.Add(w);
            }
            anchors.AddRange(boxes);
            // 8 dp apart (UI_STANDARD.md 3), as the client works it out (Ui.Dp, capped at 10 units): ~10 on a phone, ~4 on a tablet.
            float dpi = s.Name.StartsWith("tablet") ? 320 : s.Mobile ? 450 : 96;   // typical panels; Ui.Dp floors the density at 160
            float gap = Math.Min(10f, 8f * Math.Max(1f, dpi / 160f) / s.Scale);
            PlateLayout.Resolve(boxes, floor, 4, sw - 4, maxY, gap);
            if (PlateLayout.MinGap(boxes) < gap - 0.5f) { plateBad++; plateFirst ??= $"{s}: frames only {PlateLayout.MinGap(boxes):0.0} apart (want {gap:0}): " + string.Join(" ", boxes.Select(b => $"[{b.X:0},{b.Y:0} {b.W:0}x{b.H:0}]")) + " anchors " + string.Join(" ", anchors.Select(b => $"[{b.X:0},{b.Y:0}]")); }
            if (PlateLayout.Overlapping(boxes) > 0) { plateBad++; plateFirst ??= $"{s}: " + string.Join(" ", boxes.Select(b => $"[{b.X:0},{b.Y:0} {b.W:0}x{b.H:0}]")); }
            for (int i = 0; i < boxes.Count; i++)
            {
                if (anchors[i].Y - boxes[i].Y > PlateLayout.MaxUp * PlateLayout.Step + 0.5f || boxes[i].Y - anchors[i].Y > PlateLayout.MaxDown * PlateLayout.Step + 0.5f
                    || Math.Abs(boxes[i].X - anchors[i].X) > PlateLayout.MaxSide * PlateLayout.Side + 0.5f) farBad++;
                if (i >= 4 && (Math.Abs(boxes[i].X - anchors[i].X) > widths[i] + 0.5f || anchors[i].Y - boxes[i].Y > 2 * PlateLayout.Step + 0.5f)) { allyBad++; plateFirst ??= $"{s}: ally {i - 4} moved {boxes[i].X - anchors[i].X:0},{boxes[i].Y - anchors[i].Y:0}"; }
            }
        }
        check(plateBad == 0 && farBad == 0 && allyBad == 0,
            $"layout rule 6: unit frames (icons, level, health, turn meter, chips) never overlap at any shape in the matrix, keep 8 dp between them, each stays near its unit, and each ally frame stays over its own ally{(plateFirst != null ? "; first bad: " + plateFirst : "")}");
        // The frame: five icon slots landscape, four portrait; buffs left, debuffs right, "+N" after; chip on the top-right edge.
        var fr = UnitFrame.At(100, 200, UnitFrame.Width(false, false), false);
        var frp = UnitFrame.At(100, 200, UnitFrame.Width(true, false), false);
        var chip = UnitFrame.Chip(fr, 60, false);
        var foot = UnitFrame.Footprint(fr, 60, true);
        check(fr.Slots == 5 && frp.Slots == 4 && UnitFrame.Fit(2, 1, 5) == (2, 1, 0) && UnitFrame.Fit(4, 3, 5) == (2, 2, 3) && UnitFrame.Fit(0, 7, 5) == (0, 4, 3)
              && fr.Icon(4).XMax <= fr.Frame.XMax - UnitFrame.Pad + 0.01f && fr.IconFromRight(0).XMax <= fr.Frame.XMax - UnitFrame.Pad + 0.01f && fr.Hp.Y > fr.Icons.YMax && fr.Tm.Y > fr.Hp.YMax
              && Math.Abs(chip.XMax - fr.Frame.XMax - 4) < 0.01 && chip.Y < fr.Frame.Y && chip.YMax > fr.Frame.Y && foot.Y <= chip.Y && foot.X <= fr.Frame.X - 4
              && UnitFrame.Height(true) > UnitFrame.Height(false),
            "layout rule 6: a unit frame holds five icon slots (four in portrait) with buffs left, debuffs right and '+N' after, the bars under them, and its chip on the top-right edge inside its footprint");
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
            var keep = new[] { new Box(map.CenterX - 170, map.Y + 3, 340, 37), new Box(map.XMax - 190, map.Y + 12, 176, 26) };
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

        // ---- the whole campaign screen (Core MapLayout.Campaign, what the client draws): card, counter, painting and labels ----
        // The content area starts under the campaign's top bar (max(44, tap + 8) tall) and ends 64 above the bottom (App.DrawGui).
        // The tap is 44 units on the CI player and on any tablet (its dp are small in 480-unit layout), about 53 on a phone and
        // more on a dense small phone, so the top is swept over 52 to 61 (52 and 56 on the tablet). Not yet held: Larger tap
        // targets on a phone (a 62 tap, top 70), where "Saltmarsh Reaches" has no spot under the banner. A fixed 67 sat
        // the painting 15 lower than the real frames, and names the test passed read as another medallion's there (review of
        // run 49143386622). wide: the player's label widths, about 1.2 times the font-free estimate.
        int orBad = 0; string orFirst = null; int scrBad = 0; string scrFirst = null;
        foreach (var s in M.Where(x => x.Landscape))
            foreach (bool orchard in new[] { true, false })
            foreach (bool act2 in new[] { false, true })
                foreach (float wide in new[] { 1f, 1.05f, 1.1f, 1.15f, 1.2f, 1.25f })
                foreach (float top in s.UnitsW < 700 ? new[] { 52f, 56f } : new[] { 52f, 56f, 61f })
                {
                    bool own = s.UnitsW < 700;
                    var area = new Box(0, top, s.UnitsW, s.UnitsH - top - 64);
                    var pts = act2 ? MapLayout.Act2Painted : MapLayout.Act1Painted;
                    var names = act2 ? GameData.Chapters.Skip(GameData.ClassicChapters).ToArray() : act1;
                    var lay = MapLayout.Campaign(area, own, false, orchard, act2, pts, top - 8);
                    var map = lay.Map; var img = lay.Img;
                    float medal = MapLayout.MedalSize(img.H);
                    var centres = pts.Select(p => (img.X + p.x * img.W, img.Y + p.y * img.H)).ToList();
                    var card = orchard ? lay.Card : new Box(-999, -999, 0, 0);
                    var keep = MapLayout.CampaignKeepOut(lay, orchard);
                    // The screen (once per shape and act): the card and counter keep off the painting's frame. Beside it on every
                    // phone and desktop; on the tablet the card is in the switch row and the counter inside the gilt frame. The
                    // painting is whole and at least 90% of the map's height (100% on the tablet, which fills the map's width).
                    if (wide == 1f)
                    {
                        bool cardOk = !orchard || (own ? lay.Card.YMax <= map.Y : lay.CardBeside && lay.Card.XMax <= img.X && lay.Card.Inside(map));
                        bool counterOk = lay.Counter.XMax <= img.X || lay.Counter.X >= img.XMax || (lay.CounterInTrack && lay.Counter.Inside(lay.Track));
                        bool imgOk = img.W * (1 - MapLayout.MaxCrop) <= map.W + 0.5f && img.H * (1 - MapLayout.MaxCrop) <= map.H + 0.5f && img.H >= map.H * (own ? 0.99f : 0.9f);   // at most a 3% sliver cropped
                        var cells = lay.TrackInColumn ? MapLayout.RewardCells(lay.Track, pts.Length) : null;
                        // One frame: the painting and the panel beside it fill the map's rectangle, same top and foot, a gap apart.
                        if (!own) imgOk &= Math.Abs(img.H - map.H) < 0.5f && Math.Abs(img.XMax - map.XMax) < 0.5f && Math.Abs(lay.Column.H - img.H) < 0.5f && Math.Abs(img.X - lay.Column.XMax - MapLayout.ColumnGap) < 0.5f && lay.Column.W >= MapLayout.NarrowCol - 0.5f && lay.Counter.Inside(lay.Column) && Math.Abs(img.W / img.H - MapLayout.Aspect(act2)) < 0.01f;
                        bool rowsOk = cells != null ? lay.Track.Inside(lay.Column) && !lay.Track.Overlaps(card) && !lay.Track.Overlaps(lay.Counter) && cells.All(c => new Box(c.x - 14, c.y - 14, 28, 28).Inside(lay.Track)) && !cells.Where((c, i) => cells.Where((d, j) => j < i).Any(d => Math.Abs(c.x - d.x) < 29.5f && Math.Abs(c.y - d.y) < 29.5f)).Any()
                            : lay.Track.H >= 34 && (!own || lay.Row.H >= 44) && !lay.Counter.Overlaps(lay.Banner) && (!lay.CounterInTrack || lay.Track.W - 104 - MapLayout.TrackCounterW >= 10 * 36);   // room for 10 reward slots
                        if (!(cardOk && counterOk && imgOk && rowsOk)) { scrBad++; scrFirst = (scrFirst == null ? "" : scrFirst + "; ") + $"{s} top={top} orchard={orchard} act2={act2}: card {cardOk} counter {counterOk} painting {imgOk} rows {rowsOk}"; }
                    }
                    float pad = own ? MapLayout.LabelPadShort : MapLayout.LabelPad;
                    var w2 = names.Select(n => { var (a, b) = MapLayout.Split(n); return b == null ? 0f : (float)Math.Max(W(a, 11), W(b, 11)) * wide + pad; }).ToList();
                    var placed = MapLayout.Labels(centres, medal, names.Select(n => (float)W(n, 11) * wide + pad).ToList(), keep, lay.LabelBounds, outward: own, widths2: w2);
                    if (own) MapLayout.Settle(placed, centres, medal, keep, lay.LabelBounds);
                    for (int i = 0; i < placed.Length; i++)
                    {
                        var l = placed[i].Label; var text = new Box(l.X + pad / 2, l.Y, l.W - pad, l.H);   // the words, without the pill's padding
                        double Gap(int k) { var b = MapLayout.MedalBox(centres[k].Item1, centres[k].Item2, medal); double dx = Math.Max(0, Math.Max(b.X - text.XMax, text.X - b.XMax)), dy = Math.Max(0, Math.Max(b.Y - text.YMax, text.Y - b.YMax)); return Math.Sqrt(dx * dx + dy * dy); }
                        bool onCard = l.Overlaps(card) || MapLayout.MedalBox(centres[i].Item1, centres[i].Item2, medal).Overlaps(card);
                        // Every name reads as its own medallion's (owner decision map-true-shape, 2026-12-11): at least 4 nearer its own
                        // medallion than any other, and 8 unless it sits under or over its own, covering its centre ("Hollow Deep" over 8
                        // sat 2 from 5's pips: review of run 48934372537).
                        var mi = MapLayout.MedalBox(centres[i].Item1, centres[i].Item2, medal);
                        double near = Enumerable.Range(0, placed.Length).Where(k => k != i).Min(k => Gap(k));
                        bool covers = text.X <= centres[i].Item1 && text.XMax >= centres[i].Item1 && !(l.Y < mi.YMax && l.YMax > mi.Y);
                        // ...under or over it, its middle is nearer its own medallion's centre than any other's (a name slid along under its
                        // medallion until its middle sat over a neighbour read as the neighbour's: run 48927962900)...
                        double Mid(int k) { double dx = text.CenterX - centres[k].Item1, dy = text.CenterY - centres[k].Item2; return Math.Sqrt(dx * dx + dy * dy); }
                        bool level = l.Y < mi.YMax && l.YMax > mi.Y;
                        // (beside its own medallion its middle may not be nearer another's either: "Stormcrown Heights" left of 7 read as 6's)
                        // Tight beside its own circle (words within 18, its pill all but touching; level with 60% of it) a name reads as its own.
                        // Beside it, no name may be stacked with another (they read as one medallion's two names).
                        bool tight = level && Gap(i) <= 18 && Math.Min(l.YMax, mi.YMax - 10) - Math.Max(l.Y, mi.Y) >= l.H * 0.6;
                        bool stacked = level && placed.Where((p, j) => j != i).Any(p => Math.Max(p.Label.Y - l.YMax, l.Y - p.Label.YMax) < 22 && Math.Min(l.XMax, p.Label.XMax) - Math.Max(l.X, p.Label.X) >= 0.3 * Math.Min(l.W, p.Label.W));
                        bool midOk = !Enumerable.Range(0, placed.Length).Any(k => k != i && Mid(k) < (level ? Mid(i) : Mid(i) * MapLayout.MiddleRatio));   // under or over: the other's 20% farther ("Saltmarsh Reaches" 64 from 4, 71 from 6 read as 6's)
                        bool lost = near < Gap(i) + 4 || (near < Gap(i) + 8 && !covers && !tight) || (!midOk && !tight) || stacked;
                        // ...and never at another medallion's height just to its side: that reads as the other's name whatever the gaps
                        // and middles say ("Saltmarsh Reaches" beside 2 and "The Drowned Mill" beside 1 on the tablet, run 48934372537).
                        lost |= Enumerable.Range(0, placed.Length).Any(k => { if (k == i) return false; var b = MapLayout.MedalBox(centres[k].Item1, centres[k].Item2, medal);
                            double ov = Math.Min(text.YMax, b.YMax) - Math.Max(text.Y, b.Y); return ov >= text.H * 0.4 && Math.Max(b.X - text.XMax, text.X - b.XMax) < (level ? 28 : covers && Gap(i) <= MapLayout.SnugGap ? 28 : MapLayout.BesideFar); });   // its pips count; over or under its own, 58 ("Hollow Deep" 35 right of 5, over 8, read as 5's: run 49143386622)
                        // Pills at least 6 apart: 1 or 5 apart they read as one bar.
                        lost |= placed.Where((p, j) => j != i).Any(p => { double dx = Math.Max(0, Math.Max(p.Label.X - l.XMax, l.X - p.Label.XMax)), dy = Math.Max(0, Math.Max(p.Label.Y - l.YMax, l.Y - p.Label.YMax)); return Math.Sqrt(dx * dx + dy * dy) < 6; });
                        // Inside the painting's gilt frame, clear of every other label, the banner, the counter and every medallion.
                        lost |= !placed[i].Clear || !l.Inside(lay.LabelBounds) || placed.Where((p, j) => j != i).Any(p => p.Label.Overlaps(l)) || keep.Any(k => k.Overlaps(l))
                            || Enumerable.Range(0, placed.Length).Any(k => MapLayout.MedalBox(centres[k].Item1, centres[k].Item2, medal).Overlaps(l));
                        if (onCard || lost) { orBad++; orFirst = (orFirst == null ? "" : orFirst + "; ") + $"{s} top={top} orchard={orchard} act2={act2} x{wide} '{names[i]}' {(onCard ? "on the card" : "not clear, or reads as another medallion's")} at {l}"; }
                    }
                }
        check(orBad == 0, $"layout rule 6: the map drawn at its painted shape, at every landscape shape, both acts, with and without the Orchard and text widths x1 to x1.25: no label or medallion touches the Ember Orchard card, every label is inside the gilt frame, clear, and reads as its own medallion's name (no exceptions){(orFirst != null ? "; bad: " + orFirst : "")}");
        check(scrBad == 0, $"campaign screen: the Orchard card and the stage counter keep off the painting and its gilt frame (a column beside it on phones and desktop; the tablet's switch row and inside its frame), the painting is whole, and the reward track and switch row keep their room{(scrFirst != null ? "; bad: " + scrFirst : "")}");
        var (rc, rs) = MapLayout.SwitchRow(new Box(10, 71, 620, 44), true); var none = MapLayout.SwitchRow(new Box(10, 71, 620, 44), false);
        check(rs.W >= UiLayout.CampaignSwitchesMinW && !rc.Overlaps(rs) && rs.XMax <= 630 && none.switches.W == 620, "campaign: the tablet's switch row holds the Orchard card and both switches side by side");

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
        check(Battle.TmText(0.3, false) == "Turn Meter -30%" && Battle.TmText(0.15, true) == "Turn Meter +15%" && Battle.PullText(0.2) == "Pulled: Turn Meter -20%"
              && Battle.CountText(2, "debuff", "cleansed") == "2 debuffs cleansed" && Battle.CountText(1, "buff", "removed") == "1 buff removed",
            "combat text: every effect word carries its value (Turn Meter gains, drains and Pulls say how much; Cleanse and Strip say how many) (UI_STANDARD.md 4)");
        // Contrast on the busiest backdrop (UI_STANDARD.md 2): HUD text over its backing with pure white behind it (a sky disc,
        // a skill flash): frame text, the Round pill and the gold labels stay at 4.5:1 or better.
        (double r, double g, double b) Over((double r, double g, double b) fill, double a) => (fill.r * a + (1 - a), fill.g * a + (1 - a), fill.b * a + (1 - a));
        double Lum((double r, double g, double b) c) => TextColour.Luminance((float)c.r, (float)c.g, (float)c.b);
        (double, double, double) Hex(string h) => (Convert.ToInt32(h.Substring(1, 2), 16) / 255.0, Convert.ToInt32(h.Substring(3, 2), 16) / 255.0, Convert.ToInt32(h.Substring(5, 2), 16) / 255.0);
        var frameBg = Over((0.05, 0.04, 0.08), 0.8); var hudBg = Over((0.06, 0.05, 0.08), 0.9);
        var texts = new[] { Hex("#f1e9da"), Hex("#f2c45c"), Hex("#d0c4ae"), (1.0, 1.0, 1.0) };   // Palette.Text, Gold, the pill's text, white
        double worst = texts.Min(t => Math.Min(TextColour.Contrast(Lum(t), Lum(frameBg)), TextColour.Contrast(Lum(t), Lum(hudBg))));
        check(worst >= 4.5, $"contrast: battle frame and HUD text stays at 4.5:1 or better even with white behind the backing (worst {worst:0.0}:1)");

        // ---- rule 8 and the green wash: source checks ----
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "layout standard: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string ui = Src("Ui.cs"), bc = Src("BattleController.cs"), fx = Src("SkillFx.cs"), shots = Src("ShotsMode.cs"), screens = Src("Screens.cs"), map2 = Src("WorldMap.cs"), vfx2 = Src("Vfx.cs");
        check(vfx2.Contains("float h = NumPx * Ui.ShortScale * size;") && ui.Contains("public static float ShortScale => Mathf.Min(Screen.width, Screen.height) / RefH;"),
            "layout rule 2: floating numbers are sized from the short side in both orientations (portrait drew them 25% bigger)");
        check(ui.Contains("public const float HudBacking = 0.9f;") && bc.Contains("new Color(0.06f, 0.05f, 0.08f, Ui.HudBacking)") && !bc.Contains("new Color(0.06f, 0.05f, 0.08f, 0.6f), st > 0"),
            "layout rule 8: the Round pill (and the HUD's other backings) are at least 90% opaque, so a bright sky disc can't show through");
        check(fx.Contains("var c = _flashC * (a * a);") && fx.Contains("FlashGap") && fx.Contains("FlashPeak = 0.1f"),
            "the crit flash fades out, peaks at 0.1 and can't chain (it held full strength and restarted on every crit: the 11-1 green wash)");
        check(ui.Contains("TextFit.Fit(text, r.width + 1, top, floor") && ui.Contains("public static (int px, string shown) FitLine(") && screens.Contains("UiLayout.TitleAndTag(") && Src("TrialsScreens.cs").Contains("UiLayout.TitleAndTag(") && Src("TrialsScreens.cs").Contains(Sigilbound.Client_Stub.TrialsFooter),
            "layout rule 4/5: Ui.Text fits every line with Core TextFit, and the Trials and Heroes rows lay out title and tag with UiLayout.TitleAndTag");
        check(screens.Contains("var inner = Ui.CardContent(r);") && screens.Contains("_questScroll = Scroller.Begin(list, _questScroll, contentH);") && !screens.Contains("QuestsCard(new Rect(0, y, left.width, QuestsHeight))"),
            "layout rule 3: the Daily Quests banner and frame stay put (only the rows scroll) and the buttons sit inside the frame's content rect");
        check(map2.Contains("_mapLabels.Get(centres, s, widths, keepOut, bounds, switchRow, widths2, settle: switchRow)") && map2.Contains("float s = MapLayout.MedalSize(img.height);") && Src("BattleController.Bars.cs").Contains("UnitBar.Resolve(_bars, _bodies") && Src("BattleController.Bars.cs").Contains("StatusIcons.Get(type)") && bc.Contains("UnitBars(cam, manual, targets, hudBottom)"),
            "layout rule 6: the map and the battle bars (both orientations) place labels with their obstacles (Core MapLayout, UnitBar.Resolve: every body and bar)");
        check(shots.Contains("-sbShotsMatrix=") && shots.Contains("SBFIT matrix-") && shots.Contains("SBFLASH matrix-"),
            "layout rule 1: the smoke tour shoots the fixed screens at every display shape (-sbShotsMatrix) and logs SBFIT, SBPLATES and SBFLASH");
        string wf = File.ReadAllText(Path.Combine(root, "..", ".github", "workflows", "sigilbound-unity.yml"));
        var missing = M.Where(s => !wf.Contains($"{s.Name}:{s.PxW}x{s.PxH}:{(s.Mobile ? "m" : "d")}")).Select(s => s.Name).ToList();
        check(missing.Count == 0 && wf.Contains("-sbShotsMatrix=\"$name\""),
            $"layout rule 1: the CI matrix step runs every DisplayShapes.Matrix shape at its size and scale{(missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "")}");
        // The staged boss shot: what the bar drew decides, so a state that was set but not shown reads BROKEN, and the matrix
        // step's own pattern fails on that line.
        var all = new BossBarSeen { Frame = 1, Skull = true, Glyph = true, Shield = 20f, Icons = 3, Count = 2, Debuffs = 1 };
        var noSkull = all; noSkull.Skull = false; var noGlyph = all; noGlyph.Glyph = false; var noShield = all; noShield.Shield = 0; var noCount = all; noCount.Count = 1; var noDebuff = all; noDebuff.Debuffs = 0;
        check(all.Verdict(true) == "ok" && all.Verdict(false).StartsWith("BROKEN") && new[] { noSkull, noGlyph, noShield, noCount, noDebuff }.All(b => b.Verdict(true).StartsWith("BROKEN")),
            "boss shot: the staged boss bar is ok only with the skull, element glyph, shield overlay, count badge and debuff chip all drawn in that frame");
        string line = "SBLAYOUT matrix-battle-boss-staged staged inProgress=True boss=x " + noShield.Verdict(true);
        check(System.Text.RegularExpressions.Regex.IsMatch(line, "^SBLAYOUT .* inProgress=True .*BROKEN") && wf.Contains("'^SBLAYOUT .* inProgress=True .*BROKEN'") && shots.Contains("staged inProgress=True BROKEN (no living boss"),
            "boss shot: a missing part, or no boss at all, is a line the matrix step fails on");
        string bars = Src("BattleController.Bars.cs"); int call = shots.IndexOf("yield return BossBarShot(n => Snap(n));"), namesAt = shots.IndexOf("Snap(\"battle-10-6-names\")");
        check(call > namesAt && namesAt > 0 && shots.Contains("held = (float)Battle.Layout.MinHero;") && shots.Contains("SBLAYOUT {name} sized smallest unit") && shots.IndexOf("ShotLog($\"DONE", call) > call && shots.Contains("seen.Verdict(Time.frameCount - seen.Frame <= 3)")
              && bars.Contains("seen = boss && MeasureEveryFrame && Event.current.type == EventType.Repaint") && bars.Contains("if (boss) _bossShield = sw;") && bars.Contains("if (seen) BossSeen.Shield = _bossShield;"),
            "boss shot: every matrix shape ends on it (no earlier shot is renumbered), it reads what the bar drew, and it holds a frame measured at the size rule (the range seen is logged)");
        // L292: Thrain (body 0.88) as the 10-6 boss measured 17.1-17.9% / 1.35 on the wide phones over the whole idle (18% rule).
        // He stands 1.12x taller again as a boss (about 19% at his lowest frame); the measure still divides by the plain BossWidth,
        // and the slots, ring and camera frame keep BossWidth, so no other unit moves.
        check(Math.Abs(BattleLayout.BossScale("thrain") - BattleLayout.BossWidth * 1.12) < 1e-9 && BattleLayout.BossScale("gorrum") == BattleLayout.BossWidth && BattleLayout.BossScale(null) == BattleLayout.BossWidth
              && 0.171 * BattleLayout.BossLift["thrain"] >= 0.19 && bars.Contains("BattleLayout.BossScale(u.Template.Id) : 1f;") && bars.Contains("_bodies[i].H / Ui.H / (u.Boss ? (float)BattleLayout.BossWidth : 1f)"),
            "boss size: Thrain stands 1.12x as a boss so his lowest idle frame on the wide phones clears 19%; other bosses, the slots and the size measure are unchanged");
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
