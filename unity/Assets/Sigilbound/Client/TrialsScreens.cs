// Trials tab (modes.js): the Titan, daily Dungeons and the Arena.
using System;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        DungeonKey _dungeonKey = DungeonKey.Vault;

        static string ElName(Element e) => e.ToString();

        // A Trials card: open, the painted card with the tries left as plain text in it (counts of tries are text, not
        // badges); locked, the shared Ui.LockedCard (opaque and readable, not faded to 50%), which says why on a tap.
        void TrialCard(ref float y, string title, string sub, bool open, string lockText, string left, Action go, float progress = -1)
        {
            var r = Row(ref y, 78, 10);   // 10, not 14: the footer fits above the nav at the phone scale (step 138)
            if (!open) { if (Ui.LockedCard(r, title, lockText, progress)) Toast(lockText); return; }
            Ui.Card(r, !string.IsNullOrEmpty(left));
            // The count takes the room it needs and the title the rest (shrinking, then "…"): "Kharvok the Ashen Titan"
            // ran under "2 left" on the owner's 20:9 phone (step 138; UI_LAYOUT.md rule 5).
            float lw = string.IsNullOrEmpty(left) ? 0 : Mathf.Ceil(Ui.Label(13, null, FontStyle.Bold).CalcSize(new GUIContent(left)).x) + 2;
            var row = UiLayout.TitleAndTag(Ui.ToBox(new Rect(r.x + 16, r.y + 10, r.width - 16 - 30, 26)), lw);
            Ui.Text(Ui.ToRect(row.Title), title, 17, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(r.x + 16, r.y + 36, r.width - 40, 36), sub, 12, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (!string.IsNullOrEmpty(left)) Ui.Text(Ui.ToRect(row.Tag), left, 13, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
            Icons.Draw(new Rect(r.xMax - 26, r.y + 14, 16, 16), Icon.Next, Palette.Dim);
            if (Ui.Button(r, "", Ui.Kind.Ghost)) go();
        }

        public const string TrialsFooter = "Everything resets daily. Every reward is earned by playing: there is nothing to buy.";
        void DrawTrials(Rect area)
        {
            if (Ui.Landscape) { DrawTrialsWide(area); return; }
            var M = G.EnsureModes(); var A = M.arena; var tier = Trials.TierFor(A.points);
            _scroll = Scroller.Begin(area, _scroll, 470);
            float y = 8;
            Ui.Banner(new Rect(Ui.W / 2 - 130, y + 2, 260, 30), "Trials", 19); y += 44;
            var tel = TitanElement(DateTime.Now); var today = G.TodayElement;
            TrialCard(ref y, Titan.Name, $"Daily boss · {ElName(tel)} today · {G.S.daily.titanTries}/3 tries", true, "", G.S.daily.titanTries > 0 ? $"{G.S.daily.titanTries} left" : "", () => Go(ScreenId.Titan));
            int runs = Enum.GetValues(typeof(DungeonKey)).Cast<DungeonKey>().Sum(k => G.DungeonRunsLeft(k));
            TrialCard(ref y, "Dungeons", $"Gold, hero XP and the gear set you want · today's foes: {ElName(today)}", G.DungeonsOpen, Words.Unlock("1-6"), $"{runs} runs left", () => Go(ScreenId.Dungeon), Mathf.Clamp01(G.S.cleared / 6f));
            TrialCard(ref y, "Arena", $"{tier.Name} · {A.points} points · {G.S.daily.arenaTries}/{Trials.ArenaTries} fights today", G.ArenaOpen, Words.Unlock("2-6"), G.S.daily.arenaTries > 0 ? $"{G.S.daily.arenaTries} left" : "", () => Go(ScreenId.ArenaPvp), Mathf.Clamp01(G.S.cleared / 12f));
            // Below the last card's painted frame band (it grows about 21 units around the card; the line showed through).
            y += 12;
            // Two lines when one doesn't fit (it was cut at both ends on the 20:9 phone: step 138).
            var foot = Row(ref y, 44);
            Ui.Round(foot, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 12);
            Ui.Text(new Rect(foot.x + 10, foot.y + 2, foot.width - 20, foot.height - 4), TrialsFooter, 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            Scroller.End();
        }

        // The dungeon floor list (owner-approved mockup, 2026-12-03): the header, Power, the dungeon switch and a two-line
        // "N runs left today" box stay pinned; only the dungeon's card, the Forge's gear sets and the floors scroll, and the
        // list opens at the highest floor you can play (it opened scrolled down with the header off-screen).
        string _dungeonOpenKey = "";
        void DrawDungeon(Rect area)
        {
            var key = _dungeonKey; var D = Trials.Dungeon(key);
            int best = G.DungeonFloorsCleared(key), runs = G.DungeonRunsLeft(key);
            float tap = Mathf.Max(44, Ui.Tap), y = area.y + 6;
            // Landscape: the dungeon's card on the left, its floors on the right (MenuLayout.Dungeon).
            bool wide = Ui.Landscape; var W = MenuLayout.Dungeon(Ui.ToBox(area), tap);
            if (Ui.ScreenHeader(wide ? Ui.ToRect(W.Header) : new Rect(Pad, y, Ui.W - Pad * 2, tap), "Dungeons", wide ? 0 : 120)) { GoBack(); if (wide) return; }
            Ui.TextOnArt(wide ? Ui.ToRect(W.Power) : new Rect(Ui.W - Pad - 118, y + (tap - 24) / 2, 118, 24), $"Power {Ui.Fmt(G.TeamPower)}", 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            y += tap + 4;
            // The three dungeons: one segmented switch (one "selected" style, 48 dp).
            var names = Trials.Dungeons.Select(d => d.Name).ToArray();
            int sel = Array.FindIndex(Trials.Dungeons, d => d.Key == key);
            float segH = Mathf.Max(48, tap);
            int hit = Ui.Segmented(wide ? Ui.ToRect(W.Tabs) : new Rect(Pad, y, Ui.W - Pad * 2, segH), names, sel, null, 12);
            if (hit >= 0 && hit != sel) { _dungeonKey = Trials.Dungeons[hit].Key; _dungeonOpenKey = ""; }
            y += segH + 6;
            if (wide) { DungeonWide(W, key, best, runs, tap); return; }
            // Runs left as a count you still have, with what a loss costs on its own line.
            var rb = new Rect(Pad, y, Ui.W - Pad * 2, 46);
            Ui.SmallCard(rb, new Color(0.1f, 0.08f, 0.14f, 0.95f), Palette.Bronze);
            Ui.Text(new Rect(rb.x + 34, rb.y + 4, rb.width - 68, 20), RunsLeftText(runs), 14, runs > 0 ? Palette.Gold : Palette.Dim, FontStyle.Bold, TextAnchor.MiddleLeft);
            Ui.Text(new Rect(rb.x + 34, rb.y + 24, rb.width - 68, 18), "A loss doesn't use a run", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft);
            y += rb.height + 6;
            Ui.GoldRule(new Rect(Pad, y - 3, Ui.W - Pad * 2, 1));

            var view = new Rect(area.x, y, area.width, Mathf.Max(60, area.yMax - y));
            bool forge = key == DungeonKey.Forge;
            float cardH = DungeonCardH(D, RowW);
            // The painted card frames reach past their rects (Skin.DrawFrame around): the gap under the dungeon's card (and the
            // Forge card) is two reaches plus a little, so its corner jewels never touch the Floor 1 row (FTUE review, 47574909553).
            float cardGap = Mathf.Max(10, 2 * Skin.FrameReach(new Rect(0, 0, Ui.W - 2 * Pad, cardH), "card").Out + 4);
            float setsH = forge ? ForgeSetsH(tap, RowW) + cardGap : 0;
            float listTop = 8 + cardH + cardGap + setsH;
            float content = listTop + Trials.DungeonFloors * (FloorH + FloorGap) + 8;
            if (DungeonOpens(key, best, out int open))
            {
                // Only as far as needed to show the floor you can play, so the dungeon's own card stays in view whenever it can
                // (FTUE review: on the tablet the card opened scrolled under the pinned "runs left" box; L141).
                _scroll.y = Mathf.Clamp(listTop + (open + 1) * (FloorH + FloorGap) + 8 - view.height, 0, Mathf.Max(0, content - view.height));
            }
            _scroll = Scroller.Begin(view, _scroll, content);
            float ly = 8;
            DungeonCard(ref ly, D, cardGap);
            if (forge) ForgeSets(ref ly, tap, cardGap);
            DungeonFloorRows(ref ly, key, best, runs, open);
            Scroller.End();
            ScrollFade(view, _scroll.y, content);
        }
        const float FloorH = 54, FloorGap = 8;
        // True the first time a dungeon's list is drawn (or after a new floor opened): scroll to the floor you can play.
        bool DungeonOpens(DungeonKey key, int best, out int open)
        {
            open = Mathf.Min(best, Trials.DungeonFloors - 1);
            string openKey = key + "/" + open; if (_dungeonOpenKey == openKey) return false;
            _dungeonOpenKey = openKey; return true;
        }
        static float DungeonBlurbH(DungeonDef D, float w) => Mathf.Max(36, TextH(D.Blurb, 12, w - 32));
        static float DungeonCardH(DungeonDef D, float w) => DungeonBlurbH(D, w) + (w < 300 ? 76 : 60);
        void DungeonCard(ref float ly, DungeonDef D, float gap)
        {
            var el = G.TodayElement;
            var counters = Elements.Where(e => Strong(e) == el).Select(ElName);
            float bh = DungeonBlurbH(D, RowW);
            var r = Row(ref ly, DungeonCardH(D, RowW), gap);
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 16, r.y + 8, r.width - 32, bh), D.Blurb, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(r.x + 16, r.y + 10 + bh, r.width - 32, 20), $"Reward: {D.Reward}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft);
            Ui.Text(new Rect(r.x + 16, r.y + 30 + bh, r.width - 32, r.height - 34 - bh), $"Today's foes lean {ElName(el)}: bring {string.Join(", ", counters)}.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
        }
        static int ForgeCols(float w) => w < 300 ? 2 : 3;
        static float ForgeSetsH(float tap, float w) => 44 + (Enum.GetValues(typeof(GearSet)).Length + ForgeCols(w) - 1) / ForgeCols(w) * (tap + 6);
        void ForgeSets(ref float ly, float tap, float gap)
        {
            var sets = (GearSet[])Enum.GetValues(typeof(GearSet));
            var r = Row(ref ly, ForgeSetsH(tap, RowW), gap);
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 16, r.y + 8, r.width - 32, 20), $"Gear set to forge · {G.ForgeSet}: {SetBonus(G.ForgeSet).desc}", 12, Palette.Hex("#c9bda6"));
            int cols = ForgeCols(r.width); float sw = (r.width - 32 - 8 * (cols - 1)) / cols;
            for (int i = 0; i < sets.Length; i++)
            {
                var b = new Rect(r.x + 16 + (i % cols) * (sw + 8), r.y + 34 + (i / cols) * (tap + 6), sw, tap);
                if (Ui.Button(b, sets[i].ToString(), G.ForgeSet == sets[i] ? Ui.Kind.ChipOn : Ui.Kind.Chip, 12)) { G.ForgeSet = sets[i]; Save(); }
            }
        }
        void DungeonFloorRows(ref float ly, DungeonKey key, int best, int runs, int open)
        {
            bool forge = key == DungeonKey.Forge;
            for (int f = 0; f < Trials.DungeonFloors; f++)
            {
                bool locked = f > best, done = f < best;
                var rw = Trials.DungeonRewards(key, f, !done);
                var fr = Row(ref ly, FloorH, FloorGap);
                if (locked)
                {
                    // The shared locked look (opaque, readable, says why) instead of the whole row at 45%.
                    if (Ui.LockedCard(fr, $"Floor {f + 1} · {Trials.FloorLabel(f)}", $"Clear floor {f} to unlock")) Toast($"Clear floor {f} to unlock");
                    continue;
                }
                // Open rows use the locked rows' own shape (a rounded panel on the row rect), with a gold rim on the floor you play
                // next, so every row lines up and the text sits where the locked rows put theirs. The ornate card frame resized itself
                // with the rect: grown around it the row stood wider than the list (proof 47546782592), inside it ran over the text
                // (47554703617), on a shrunk rect it came out short (47565433773).
                bool lit = f == open && runs > 0;
                Ui.Round(fr, Palette.Panel, lit ? Palette.Gold : Palette.Hex("#8a6a3a"), 12);
                if (lit) Ui.Round(new Rect(fr.x + 2, fr.y + 2, fr.width - 4, fr.height - 4), new Color(0, 0, 0, 0), new Color(Palette.Gold.r, Palette.Gold.g, Palette.Gold.b, 0.45f), 10);
                var rowHit = fr;   // the whole row is the tap target
                int rar = Trials.ForgeRarity(f);
                string what = (forge ? $"{Ui.ColorTag(GearRarityNames[rar], Palette.GearRarity(rar))} {G.ForgeSet} gear · " : "") + rw + (rw.Xp > 0 ? $" · {Ui.Fmt(rw.Xp)} XP" : "");
                Ui.Text(new Rect(fr.x + 14, fr.y + 6, fr.width - 70, 22), $"{(Trials.IsBossFloor(f) ? "Boss · " : "")}Floor {f + 1} · {Ui.ColorTag(Trials.FloorLabel(f), Palette.Dim)}", 14, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                Ui.Text(new Rect(fr.x + 14, fr.y + 28, fr.width - 70, 20), what, 11, Palette.Dim);
                Ui.Text(new Rect(fr.xMax - 90, fr.y, 60, fr.height), runs <= 0 ? "Tomorrow" : done ? "Done" : "Team", 12, done ? Palette.Good : Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
                Icons.Draw(new Rect(fr.xMax - 28, fr.center.y - 8, 16, 16), done ? Icon.Check : Icon.Next, done ? Palette.Good : Palette.Gold);
                // Team setup first, as for the campaign and the Titan (UX review #17: a tap started the run).
                if (Ui.Button(rowHit, "", Ui.Kind.Ghost))
                {
                    if (runs <= 0) Toast("No runs left today for this dungeon.");
                    else OpenDungeonPrep(key, f);
                }
            }
        }

        void DungeonWide(MenuLayout.DungeonRects W, DungeonKey key, int best, int runs, float tap)
        {
            var D = Trials.Dungeon(key); bool forge = key == DungeonKey.Forge; const float m = MenuLayout.PaneInset;
            var left = Ui.ToRect(W.Left); var view = Ui.ToRect(W.Right); float w = left.width - 2 * m;
            PaneFor("dungeon" + key);
            float lc = 4 + 56 + 10 + DungeonCardH(D, w) + 10 + (forge ? ForgeSetsH(tap, w) + 10 : 0);
            _paneScroll = Scroller.Begin(left, _paneScroll, lc);
            Column(m, w);
            float y = 4;
            var rb = Row(ref y, 56);
            Ui.Row(rb, new Color(0.1f, 0.08f, 0.14f, 0.95f));
            Ui.Text(new Rect(rb.x + 16, rb.y + 7, rb.width - 32, 22), RunsLeftText(runs), 15, runs > 0 ? Palette.Gold : Palette.Dim, FontStyle.Bold);
            Ui.Text(new Rect(rb.x + 16, rb.y + 29, rb.width - 32, 18), Loc.T("dungeon.loss", "A loss doesn't use a run"), 12, Palette.Dim);
            DungeonCard(ref y, D, 10);
            if (forge) ForgeSets(ref y, tap, 10);
            Scroller.End();
            if (lc > left.height + 1) ScrollFade(left, _paneScroll.y, lc);

            float content = 4 + Trials.DungeonFloors * (FloorH + FloorGap) + 8;
            if (DungeonOpens(key, best, out int open)) _scroll.y = Mathf.Clamp(4 + (open + 1) * (FloorH + FloorGap) + 8 - view.height, 0, Mathf.Max(0, content - view.height));
            _scroll = Scroller.Begin(view, _scroll, content);
            Column(m, view.width - 2 * m);
            float ly = 4;
            DungeonFloorRows(ref ly, key, best, runs, open);
            Scroller.End();
            Column(0, 0);
            ScrollFade(view, _scroll.y, content);
        }
        public static string RunsLeftText(int runs) => runs == 1 ? "1 run left today" : $"{runs} runs left today";

        void DrawArenaPvp(Rect area)
        {
            var M = G.EnsureModes(); var A = M.arena; var tier = Trials.TierFor(A.points);
            int ti = Array.IndexOf(Trials.Tiers, tier);
            var next = ti + 1 < Trials.Tiers.Length ? Trials.Tiers[ti + 1] : null;
            var rivals = G.CurrentRivals();
            bool pending = !string.IsNullOrEmpty(A.pendingTier);
            float tap = Mathf.Max(44, Ui.Tap);
            // Landscape: your rank on the left, the rivals on the right.
            bool wide = Ui.Landscape; const float m = MenuLayout.PaneInset;
            var P = MenuLayout.TwoPanes(Ui.ToBox(area), tap, 0.42f); var left = Ui.ToRect(P.Left); var right = Ui.ToRect(P.Right);
            if (!wide) _scroll = Scroller.Begin(area, _scroll, 380 + (pending ? 80 : 0) + rivals.Count * (110 + tap));
            float y = 8;
            if (Ui.ScreenHeader(wide ? Ui.ToRect(P.Header) : new Rect(Pad, y, Ui.W - Pad * 2, tap), "Arena")) { GoBack(); if (wide) return; }
            y += tap + 6;
            if (wide) { Column(left.x + m, left.width - 2 * m); y = left.y + 4; }
            Ui.TextOnArt(wide ? new Rect(left.x + m, y, left.width - 2 * m, 20) : new Rect(Pad + 8, y, Ui.W - 48, 20), $"Power {Ui.Fmt(G.TeamPower)}", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            y += 26;
            if (pending)
            {
                var pr = Row(ref y, 70);
                Ui.Card(pr, true);
                Ui.Text(new Rect(pr.x + 16, pr.y + 8, pr.width - 130, 22), "Weekly reward", 15, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                Ui.Text(new Rect(pr.x + 16, pr.y + 30, pr.width - 130, 36), $"You finished last week in {A.pendingTier}: {Trials.TierNamed(A.pendingTier).Week}", 11, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                if (Ui.Button(new Rect(pr.xMax - 100, pr.center.y - tap / 2, 86, tap), "Claim", Ui.Kind.Primary, 14)) { var rw = G.ClaimArenaWeekly(); Save(); if (rw != null) { Sound.I?.Play(UiAudio.RewardL); Toast("Weekly reward: " + rw); } }
            }
            float two = RowW < 340 ? 16 : 0;   // the week line takes two lines in a narrow pane
            var r = Row(ref y, 140 + 2 * two);
            Ui.Card(r);
            Ui.Heading(new Rect(r.x, r.y + 10, r.width, 34), tier.Name, 26, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(r.x, r.y + 46, r.width, 22), $"{Ui.ColorTag(A.points.ToString(), Palette.Gold)} points" + (next != null ? $" · {next.Min - A.points} to {next.Name}" : ""), 14, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(r.x + 10, r.y + 70, r.width - 20, 20 + two), $"This week {A.wins}W–{A.losses}L · Best {A.best} · Fights today {G.S.daily.arenaTries}/{Trials.ArenaTries}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            Ui.Text(new Rect(r.x + 10, r.y + 94 + two, r.width - 20, 40 + two), $"Weekly reward at your rank: {tier.Week}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperCenter, true);
            if (wide)
            {
                var nr = Row(ref y, 44);
                Ui.Round(nr, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 12);
                Ui.Text(new Rect(nr.x + 10, nr.y + 2, nr.width - 20, nr.height - 4), Loc.T("arena.note", "Rivals match your team. Points soften on Mondays."), 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter, true);
                _scroll = Scroller.Begin(right, _scroll, 4 + tap + 10 + rivals.Count * (106 + tap) + 8);
                Column(m, right.width - 2 * m); y = 4;
            }
            var hr = Row(ref y, tap);
            Ui.TextOnArt(new Rect(hr.x + 8, hr.y, 200, tap), "Choose a rival", 17, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft);
            if (Ui.Button(new Rect(hr.xMax - 130, hr.y, 130, tap), "New rivals", Ui.Kind.Secondary, 13)) { G.RefreshRivals(); Save(); }
            foreach (var rv in rivals)
            {
                var cr = Row(ref y, 96 + tap);
                Ui.Card(cr);
                Ui.Text(new Rect(cr.x + 16, cr.y + 8, cr.width - 130, 22), rv.Name, 16, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                Ui.Text(new Rect(cr.x + 16, cr.y + 30, cr.width - 130, 20), $"{rv.Label} · Lv {rv.Level} · Power ~{Ui.Fmt(rv.Power)}", 12, Palette.Dim);
                Ui.Text(new Rect(cr.xMax - 110, cr.y + 8, 96, 40), $"Win {Ui.ColorTag("+" + rv.Gain, Palette.Good)}\nLoss {Ui.ColorTag(Trials.ArenaLoss.ToString(), Palette.Bad)}", 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperRight);
                Ui.Text(new Rect(cr.x + 16, cr.y + 54, cr.width - 32, 26), string.Join("  ·  ", rv.Ids.Select(id => $"{Ui.ColorTag(Hero(id).ShortName, Palette.RarityName(Hero(id).Rarity))}")), 13, Palette.Text);
                // Team setup first, like every other fight (UI/UX review #10: Fight started at once).
                if (Ui.Button(new Rect(cr.x + 16, cr.y + 86, cr.width - 32, tap), G.S.daily.arenaTries > 0 ? "Team \u25B6" : "No fights left today", Ui.Kind.Primary, 15, G.S.daily.arenaTries > 0)) OpenArenaPrep(rv);
            }
            if (!wide) Ui.Text(Row(ref y, 36), "Rivals are matched to your current team. Points soften toward 1000 each Monday.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            Scroller.End();
            Column(0, 0);
        }
    }
}
