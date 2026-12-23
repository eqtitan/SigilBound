// Stage 13 gate fixes, layout (stage13-qa.md and stage13-art.md): the top bar fits the level and every currency at
// every display shape (owner "Fit all"), the Renown ready count stays on screen, the calendar's cells keep the
// reward icons off the amounts and the milestone names off the portraits, the hero panel never cuts "In 11 days",
// and the Home Quests ribbon leaves room for its arrow.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static partial class RetentionTests
{
    static void GateLayout(Action<bool, string> check)
    {
        double W(string t, int px) => Accessibility.ApproxWidth(t, px, false);

        // ---- stage 13 QA r3 notes (UI art director) ----
        check(Words.LockShort("Clear stage 2-6 to unlock") == "After stage 2-6" && Words.LockShort("Clear floor 1 to unlock") == "After floor 1"
              && Words.LockShort("Reach day 9") == "Reach day 9" && Words.LockShort("") == "",
            "quests: a locked row on a narrow phone shortens its unlock words before it cuts the reward (QA r3 N4)");
        {
            var s = new SaveData(); s.loginDay = 5; string j = SaveCodec.ToJson(s);
            var big = SaveCodec.FromJson(j.Replace("\"day\":5", "\"day\":2147483647")); var neg = SaveCodec.FromJson(j.Replace("\"day\":5", "\"day\":-40"));
            check(j.Contains("\"day\":5") && big.loginDay == Calendar.MaxLoginDay && neg.loginDay == 0 && SaveCodec.FromJson(j).loginDay == 5,
                $"save: a damaged login day is clamped to 0..{Calendar.MaxLoginDay}, so the next claim can't wrap negative (QA r3 N9)");
        }

        // ---- the top bar: Lv chip + 6 currencies at every shape (App.DrawTopBar: chips from x 8, the menu 48 + 6) ----
        check(TopBarFit.Compact(999) == "999" && TopBarFit.Compact(5000) == "5k" && TopBarFit.Compact(1234) == "1.2k" && TopBarFit.Compact(9999) == "9.9k"
              && TopBarFit.Compact(12345) == "12k" && TopBarFit.Compact(999_999) == "999k" && TopBarFit.Compact(1_234_567) == "1.2M" && TopBarFit.Compact(98_765_432) == "98M",
            "top bar: short amounts (5k, 1.2k, 12k, 1.2M) never round up past what the player holds");
        var saves = new (string name, int lv, long[] amounts)[]
        {
            ("new player", 1, new long[] { 5000, 5, 3, 0, 0, 0 }),
            ("tour save", 7, new long[] { 5000, 10, 3, 0, 0, 0 }),
            ("mid game", 45, new long[] { 123_456, 87, 34, 6, 12_345, 9 }),
            ("late game", 150, new long[] { 9_876_543, 999, 999, 99, 999_999, 99 }),
        };
        int bad = 0; string firstBad = null; int maxLevel = 0;
        foreach (var s in DisplayShapes.Matrix)
            foreach (var sv in saves)
            {
                float w = s.UnitsW, avail = s.Landscape ? w - 48 - 6 : Math.Min(w - 8, w) - 48 - 6 - 8;
                var full = new[] { $"Lv {sv.lv}" }.Concat(sv.amounts.Select(a => a >= 1_000_000 ? (a / 1e6).ToString("0.00") + "M" : a >= 100_000 ? (a / 1e3).ToString("0.0") + "K" : a.ToString("N0"))).ToArray();
                var shortT = new[] { $"Lv {sv.lv}" }.Concat(sv.amounts.Select(TopBarFit.Compact)).ToArray();
                var l = TopBarFit.Layout(avail, full, shortT, W);
                maxLevel = Math.Max(maxLevel, l.Level);
                if (!l.Fits || l.Widths.Length != 7) { bad++; firstBad ??= $"{s.Name} {sv.name}: level {l.Level} total {l.Total:0} > {avail:0}"; }
            }
        check(bad == 0 && TopBarFit.TextPx >= 12, $"top bar: the level and all 6 currencies fit at all {DisplayShapes.Matrix.Length} shapes for new, tour, mid and late saves, text kept at 12 (owner \"Fit all\"; condensed up to level {maxLevel}){(firstBad != null ? "; first bad: " + firstBad : "")}");
        var roomy = TopBarFit.Layout(2000, new[] { "Lv 7", "5,000", "10", "3", "0", "0", "0" }, new[] { "Lv 7", "5k", "10", "3", "0", "0", "0" }, W);
        check(roomy.Level == 0 && roomy.Texts[1] == "5,000", "top bar: with room (landscape) the chips keep their full look and full amounts");

        // ---- calendar cells: three bands inside a thin painted frame; rewards and names fit their band ----
        var frame = UiLayout.CardSmallFallback; var panelFrame = new UiLayout.Border9(76, 76, 76, 76);
        int badCells = 0; string firstCell = null;
        foreach (var s in DisplayShapes.Matrix)
        {
            bool land = s.Landscape;
            var area = new Box(0, 0, land ? s.UnitsW : DisplayShapes.ColumnW, s.UnitsH - 44 - 64);
            var L = CalendarLayout.Calendar(area, land, 48);
            foreach (var cell in L.Cells.Take(1))
            {
                var c = CalendarLayout.Cell(cell, frame);
                bool bands = c.Top.H >= 12 && c.Foot.H >= 12 && c.Mid.H >= 14 && c.Inner.X >= cell.X + 2 && c.Inner.XMax <= cell.XMax - 2;
                bool names = Calendar.Milestones.All(ms => W(GameData.Hero(ms.Hero).ShortName, 11) <= c.Foot.W);
                bool rewards = true;
                for (int d = 1; d <= Calendar.PageDays; d++)
                {
                    var rw = Calendar.CellReward(d);
                    var parts = new[] { rw.Gold > 0 ? (rw.Gold % 1000 == 0 ? $"{rw.Gold / 1000}k" : rw.Gold.ToString("N0")) : null, rw.Common > 0 ? $"{rw.Common}" : null, rw.Mystic > 0 ? $"{rw.Mystic}" : null,
                                        rw.Radiant > 0 ? $"{rw.Radiant}" : null, rw.Tome > 0 ? $"{rw.Tome}" : null }.Where(x => x != null).ToArray();
                    float icon = Math.Min(14, c.Mid.H), gap = 4;
                    var tw = parts.Select(p => (float)W(p, 12) + 1).ToArray();
                    var rows = CalendarLayout.RewardRows(c.Mid, parts.Length, tw, ref icon, ref gap, out bool two);
                    for (int i = 0; i < rows.Length; i++)
                    {
                        rewards &= rows[i].X >= c.Mid.X - 0.5f && rows[i].XMax <= c.Mid.XMax + 0.5f && rows[i].YMax <= c.Mid.YMax + 0.5f;
                        for (int j = i + 1; j < rows.Length; j++) rewards &= !rows[i].Overlaps(rows[j]);
                    }
                }
                if (!bands || !names || !rewards) { badCells++; firstCell ??= $"{s.Name}: bands={bands} names={names} rewards={rewards} cell={cell.W:0}x{cell.H:0} mid={c.Mid.W:0}x{c.Mid.H:0}"; }
            }
            // The hero panel: "Day 30 hero · In 11 days" on one line, or each half on its own line, never cut.
            var content = UiLayout.FrameContent(L.Panel, panelFrame);
            bool tall = content.H >= 140; float ph = tall ? 0 : Math.Min(64, content.H - 8), pw = ph * 0.75f;
            float tw2 = tall ? content.W - 8 : content.W - pw - 14 - 4;
            bool head = W("Day 30 hero · In 11 days", 12) * 1.08 <= tw2 || (W("Day 30 hero", 12) * 1.08 <= tw2 && W("In 11 days", 12) * 1.08 <= tw2);
            if (!head) { badCells++; firstCell ??= $"{s.Name}: panel line has {tw2:0} units"; }
        }
        check(badCells == 0, $"calendar: at all {DisplayShapes.Matrix.Length} shapes each cell has a day, middle and foot band inside its painted frame, every page reward fits its band without an icon on an amount, every milestone name fits the foot, and the panel's \"Day 30 hero · In 11 days\" fits on one or two lines{(firstCell != null ? "; first bad: " + firstCell : "")}");

        // ---- quest rows: the reward line fits in its short words (QA r2 S4-3: "Finish all weekly quests" cut at every shape) ----
        // ExtrasScreens.QuestRow at the 390 column: the text column is about 221 units; RewardShort's words ("20k gold, 2 Mystic, 1 Tome").
        string Short(Reward r) => string.Join(", ", new[] { r.Gold > 0 ? (r.Gold >= 1000 && r.Gold % 1000 == 0 ? $"{r.Gold / 1000}k" : r.Gold.ToString("N0")) + " gold" : null, r.Common > 0 ? $"{r.Common} Worn" : null,
            r.Mystic > 0 ? $"{r.Mystic} Mystic" : null, r.Radiant > 0 ? $"{r.Radiant} Radiant" : null, r.Tome > 0 ? $"{r.Tome} Tome" : null, r.Essence > 0 ? $"{r.Essence} essence" : null }.Where(x => x != null));
        var longest = Retention.Weekly.Concat(Retention.Monthly).Select(q => Short(q.Reward)).OrderByDescending(x => W(x, 12)).First();
        check(W(longest, 12) * 1.1 <= 200, $"quests: every weekly and monthly reward fits its row in short words (longest \"{longest}\", {W(longest, 12):0} units)");

        // ---- 9-slice snapping (L178): an edge moves by under 1 screen pixel inside groups and scroll views ----
        // Simulated at scale 2.25 (a phone): screen = (local + group offset - scroll) * scale + matrix offset. Also with the
        // offset applied unscaled (the clipY x (scale - 1) error round 2 found in Unity's own round trip): the snap uses
        // only the forward transform, so it still moves an edge by half a pixel at most and never by the error.
        float worst = 0; bool onPixel = true; var rng = new Random(13);
        foreach (var (gx, gy, sy) in new[] { (0f, 0f, 0f), (12f, 108f, 0f), (37.3f, 251.7f, 0f), (12f, 108f, 433.6f), (6.5f, 40f, 1201.25f) })
            foreach (bool unscaled in new[] { false, true })
                for (int k = 0; k < 400; k++)
                {
                    const float scale = 2.25f; float m0 = 3.4f;
                    float x = (float)(rng.NextDouble() * 400), y = (float)(rng.NextDouble() * 900);
                    float ax = unscaled ? gx + m0 : gx * scale + m0, ay = unscaled ? gy - sy : (gy - sy) * scale;
                    float sx = PixelSnap.Snap(x, ax, scale), syy = PixelSnap.Snap(y, ay, scale);
                    worst = Math.Max(worst, Math.Max(PixelSnap.DriftPx(x, sx, scale), PixelSnap.DriftPx(y, syy, scale)));
                    if (!unscaled) { float px = ax + scale * sx; onPixel &= Math.Abs(px - Math.Round(px)) < 0.01; }
                }
        check(worst <= 0.5001f && worst < PixelSnap.MaxDriftPx && onPixel && PixelSnap.Snap(10, 0, 0) == 10,
            $"skin: 9-slice snapping moves an edge by at most half a pixel inside groups and scroll views at scale 2.25 (worst {worst:0.000} px), even when the offset is mis-scaled, and lands it on a whole pixel (L178)");

        // ---- client rules that only the source shows ----
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "stage 13 gate: client sources not found here (skipped)"); return; }
        string Src(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string cal = Src("CalendarScreens.cs"), home = Src("Screens.cs"), app = Src("App.cs"), skin = Src("Skin.cs"), shots = Src("ShotsMode.cs");
        // Badge: 16 tall, centred at chip.y + 2, so its top is chip.y - 6: 2 units inside the bar (the chip starts 8 down).
        check(cal.Contains("public const float RenownBadgeH = 16f;") && cal.Contains("new Vector2(chip.xMax - 3, chip.y - 7 + 1 + RenownBadgeH / 2)") && cal.Contains("Ui.Badge(RenownBadgeCentre(cr), G.RenownReadyCount, RenownBadgeH)")
              && app.Contains("RenownChip(x, r.y + 8, w, fit)"),
            "top bar: the Renown ready count sits inside the bar (its top 2 units below the screen edge), never cut by the edge");
        check(app.Contains("TopBarFit.Layout(chipsEnd - x, full, shortT, Ui.MeasureText, lvChip)") && !app.Contains("drops the last chips rather than run under the menu"),
            "top bar: the chips are laid out by TopBarFit (condensed to fit) instead of dropping the last ones");
        check(cal.Contains("Skin.DrawFrame(r, \"card_small\", CalendarLayout.CellFrameK, false)") && cal.Contains("CalendarLayout.Cell(Ui.ToBox(r), Ui.CardBorder)") && cal.Contains("Ui.Text(foot, hero.ShortName"),
            "calendar: cells are painted small frames drawn inside the cell (L172), with the milestone name in the foot, never on the portrait");
        check(cal.Contains("Skin.FrameReach(want)") && cal.Contains("Ui.Bar(bar, need > 0 ? have / (float)need : 0, Palette.Gold, Palette.Hex(") && cal.Contains("Ui.Round(mid, new Color(Palette.Well.r, Palette.Well.g, Palette.Well.b, Ui.HudBacking)"),
            "renown: panels keep their painted corners on screen and text inside the gold edge; the bar has an empty track; \"A reward every 5 levels\" has a backing plate");
        check(shots.Contains("_shotFrames = Skin.FramesDrawn;") && shots.IndexOf("_shotFrames = Skin.FramesDrawn;") < shots.LastIndexOf("Skin.ResetFrameCheck();") && shots.Contains("FrameLine(\"matrix-\" + name, !name.StartsWith(\"battle-\"))"),
            "tours: SBFRAME reports the counts read before the reset, and a menu screen with the skin on that measured no frame is BROKEN (QA r3 N6)");
        check(cal.Contains("Skin.FrameReach(r, \"card\").Out") && cal.Contains("UiLayout.LabelRoom(L.Claim, false) - 8") && cal.Contains("if (pin) ScrollFade(view, _calendarScroll.y"),
            "calendar: the hero panel's frame stays on screen, the claimed label is measured in the button's own room, a pinned page shows it scrolls (QA r3 N3 N5 N7)");
        check(shots.Contains("yield return CodexShot(n => Shot(\"phone-\" + n));") && shots.Contains("yield return CodexShot(n => Snap(n));") && shots.Contains("G.S.best[key] = new BestTime") && shots.Contains("foreach (var key in addedBest) G.S.best.Remove(key);"),
            "tours: the phone tour and every matrix shape shoot the Codex, and the Orchard shots carry best times on the open grove (UI batch 1: neither was ever drawn)");
        check(skin.Contains("var e = Snap(n);") && skin.Split("var e = Snap(n);").Length == 3 && !skin.Contains("ScreenToGUIPoint(") && skin.Contains("PixelSnap.Snap("),
            "skin: both 9-slice painters put the pieces' edges on whole pixels with the forward transform only (no ScreenToGUIPoint round trip: L178)");
        check(shots.Contains("FrameLine(\"matrix-\" + name, !name.StartsWith(\"battle-\"))") && Src("../../../../.github/workflows/sigilbound-unity.yml".Replace("/", Path.DirectorySeparatorChar.ToString())).Contains("'^SBFRAME .*BROKEN'"),
            "tours: every matrix shot logs SBFRAME (painted frames drawn more than 1 px from their rects), and the smoke gate fails on BROKEN (L178)");
        string wfAll = Src("../../../../.github/workflows/sigilbound-unity.yml".Replace("/", Path.DirectorySeparatorChar.ToString()));
        check(shots.Contains("if (name.StartsWith(\"matrix-\"))") && shots.Contains("SBSHOTDIFF {name} vs {_prevThumbName}") && wfAll.Contains("'^SBSHOTDIFF .* SAME$'")
              && shots.Contains("_chapterOpen = 9; _scrollToOpen = true;") && shots.Contains("_chapterOpen = 99; _scroll = Vector2.zero;") && shots.Contains("yield return Snap(\"campaign-act2\");") && Src("Screens.cs").Contains("if (isOpen && _scrollToOpen)"),
            "tours: the matrix campaign shots are act I closed, chapter 10 open and scrolled into view, then act II closed (portrait used to repeat the same list), and two matrix shots in a row that look the same fail the gate (SBSHOTDIFF SAME)");
        check(shots.Contains("public const float ShotSameMax = 0.004f;") && shots.Contains("WindowPairs = { \"matrix-consent-details\" };")
              && shots.Contains("float d = inWin ? ThumbDiff(win, _prevWindow) : ThumbDiff(th, _prevThumb);") && shots.Contains("if (!ModalOpen) return null;")
              && Src("App.cs").Contains("ModalPx = BoxPx(box);"),
            "tours: the same-screen line stays 0.4%, every pair keeps the whole-screen comparison except the consent page change, which is compared on the dialog's own box in both pictures (L510)");
        check(cal.Contains("var line = new Rect(b.x, b.y + ph + 12, b.width, foot - 6 - (b.y + ph + 12));") && cal.Contains("joins you\", 300, b =>") && shots.Contains("SBPOPUP {prefix}calendar-milestone room=")
              && Src("../../../../.github/workflows/sigilbound-unity.yml".Replace("/", Path.DirectorySeparatorChar.ToString())).Contains("'^SBPOPUP .*BROKEN'"),
            "calendar: the milestone pop-up's hero line sits in the room above Welcome (two rows on a narrow phone), the tours log SBPOPUP and the phone tour fails on BROKEN (stage 13 art gate r3)");
        check(home.Contains("Mathf.Clamp(cardW - 2 * 66, 90, 220)") && home.Contains("new Rect(hr.xMax - 32, hr.center.y - 8, 16, 16)") && home.Contains("FirstFit(tw, 16, $\"Login Calendar · Day {day}\""),
            "home: the Quests ribbon leaves 66 units for the arrow at each end; the login card picks the longest title and line that fit");
        check(shots.Contains("RetentionStates(\"\")") && shots.Contains("RetentionStates(\"phone-\")") && shots.Contains("\"quests-weekly\"") && shots.Contains("\"quests-monthly\"")
              && shots.Contains("\"calendar-milestone\"") && shots.Contains("\"calendar-claimed\"") && shots.Contains("Snap(\"calendar-claimed\")"),
            "tours: the main and phone tours shoot the Weekly and Monthly tabs, the milestone pop-up and the claimed calendar; the matrix shoots the tabs and the claimed calendar (L175)");
    }
}
