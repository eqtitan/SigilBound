// Full-width menu pages (landscape): the painted backdrop behind menus, the hero card grid (Heroes and Codex), and the Titan and
// hero pages in panes. The rects are Core/MenuLayout; portrait keeps the single column in Screens.cs.
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        // Pages that lay out across the whole screen in landscape.
        bool WidePage(ScreenId s) => s == ScreenId.Intro || s == ScreenId.Heroes || s == ScreenId.Equip || s == ScreenId.Orchard || s == ScreenId.Hero || s == ScreenId.Summon || s == ScreenId.Titan || s == ScreenId.Trials || s == ScreenId.Quests || s == ScreenId.Achievements
            || s == ScreenId.Market || s == ScreenId.Events || s == ScreenId.Hunt || s == ScreenId.Renown || s == ScreenId.Dungeon || s == ScreenId.ArenaPvp || (s == ScreenId.Friends && FriendsWide);

        // ---------- column override ----------
        // Row() lays out in the page's column; a pane or one of two list columns sets its own (width 0: back to the page's).
        static float _colX, _colW;
        static void Column(float x, float w) { _colX = x; _colW = w; Ui.SlimCards = w > 0; }

        // ---------- painted backdrop ----------
        // Menus stand on the owner's paintings, dimmed, instead of an empty stretch of battlefield. Pages that show 3D heroes
        // (Home, Friends, the hero and gear pages, team setup) and the campaign maps have their own background.
        string BackdropOf(ScreenId s)
        {
            string name = s switch
            {
                ScreenId.Friends when !FriendsSoonShown => "bg_title",
                ScreenId.Chat or ScreenId.Blocked => "bg_title",
                ScreenId.Modes or ScreenId.Heroes or ScreenId.Achievements or ScreenId.Quests or ScreenId.Calendar or ScreenId.Renown or ScreenId.Market => "bg_title",
                ScreenId.Titan => "bg_titan",
                ScreenId.Summon or ScreenId.Trials or ScreenId.Dungeon or ScreenId.ArenaPvp => "bg_summon",
                ScreenId.Events or ScreenId.Hunt or ScreenId.Orchard => "bg_campaign2",
                _ => null,
            };
            return name != null && Skin.Tex(name) != null ? name : null;
        }
        void MenuBackdrop(Rect area)
        {
            var name = BackdropOf(Screen);
            // On a new page the last page's painting stays under the new one while it fades in (or fades out over the 3D heroes).
            bool moving = PageMoving && _pageFrom != name; float k = moving ? UiMotion.EaseOut((Motion.Now - _pageT0) / UiMotion.PageSecs) : 1;
            if (moving && _pageFrom != null) { GUI.color = new Color(1, 1, 1, name == null ? 1 - k : 1); Backdrop(area, _pageFrom, false); }
            if (name != null) { GUI.color = new Color(1, 1, 1, k); Backdrop(area, name, Screen == ScreenId.Summon); }
            GUI.color = Color.white;
        }
        static void Backdrop(Rect area, string name, bool summon)
        {
            var full = new Rect(Ui.Left, area.y, Ui.FullW, area.height);
            Ui.Backdrop(full, name, summon ? 0.32f : name == "bg_titan" ? 0.3f : name == "bg_campaign2" ? 0.7f : 0.5f);
            Ui.Shade(new Rect(full.x, full.yMax - full.height * 0.5f, full.width, full.height * 0.5f), 0.55f);
        }

        // ---------- hero card ----------
        // One card everywhere heroes are listed: the portrait fills it, rarity rims it, and the name, stars and power sit on a
        // dark foot. An undiscovered hero (Codex) is the same picture as a black silhouette.
        void HeroCard(Rect r, HeroDef t, bool known, int stars, string line, string right, int slot)
        {
            r = Motion.Sink(r);
            Ui.Row(r, Palette.Panel2, known ? Palette.Rarity(t.Rarity) : Palette.Line);
            var c = Ui.CardInner(r);
            var art = Portraits.Get(t.Id);
            var pic = new Rect(c.x + 1, c.y + 1, c.width - 2, c.height - 2);
            if (art != null) Ui.Picture(pic, art, 0.5f, 0.42f, 0.94f, known ? (Color?)null : new Color(0.2f, 0.19f, 0.27f, 1f));
            else Ui.Text(pic, known ? t.ShortName.Substring(0, 1) : "?", 30, known ? Palette.Text : Palette.ButtonHi, FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
            bool two = !string.IsNullOrEmpty(line) || !string.IsNullOrEmpty(right);
            float foot = two ? 40 : 22;
            Ui.Shade(new Rect(pic.x, pic.yMax - foot - 34, pic.width, foot + 34), 0.96f);
            Ui.Text(new Rect(pic.x + 5, pic.yMax - foot, pic.width - 10, 20), known ? t.ShortName : "???", 13, known ? Palette.Text : Palette.Dim, FontStyle.Bold, two ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            if (two)
            {
                float rw = string.IsNullOrEmpty(right) ? 0 : Ui.Label(12, null, FontStyle.Bold).CalcSize(new GUIContent(right)).x + 4;
                Ui.Text(new Rect(pic.x + 5, pic.yMax - 21, pic.width - 14 - rw, 18), line, 12, Palette.Hex("#d6c7a6"));
                Ui.Text(new Rect(pic.xMax - 5 - rw, pic.yMax - 21, rw, 18), right, 12, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            }
            if (stars > 0) Ui.Text(new Rect(pic.x + 5, pic.yMax - foot - 13, pic.width - 6, 16), Ui.Stars(stars), 11, Palette.Gold);
            if (!known) return;
            Ui.ElementBadge(new Rect(pic.x + 3, pic.y + 3, 22, 22), t.Element);
            Ui.RarityTab(new Rect(pic.x, pic.y, pic.width, 20), t.Rarity, 17);
            if (slot >= 0) Ui.TeamChip(new Rect(pic.x + 3, pic.y + 28, Ui.TeamChipW, 18), $"#{slot + 1}");
        }

        // ---------- Heroes ----------
        // The tabs and tools stay put; only the cards scroll.
        float HeroToolbar(Rect area, int discovered)
        {
            var T = MenuLayout.Tools(area.width, Ui.Tap);
            Rect At(Box b) => new Rect(area.x + b.X, area.y + b.Y, b.W, b.H);
            HeroTabs(At(T.Tabs), discovered);
            if (_codex)
            {
                var note = new Rect(At(T.Tabs).xMax + 16, At(T.Tabs).y, area.xMax - MenuLayout.Pad - At(T.Tabs).xMax - 16, T.Tabs.H);
                Ui.TextOnArt(note, note.width < 420 ? Loc.T("codex.note.short", "Summon with shards to discover heroes.") : Loc.T("codex.note", "Summon undiscovered heroes with shards; Mythical heroes are earned."), 12, Palette.Hex("#e0d6c4"));
                return T.Tabs.YMax + 8;
            }
            for (int i = 0; i < RosterPrefs.Sorts.Length; i++)
            {
                var so = RosterPrefs.Sorts[i];
                if (Chip(At(T.Sorts[i]), char.ToUpper(so[0]) + so.Substring(1), _sort == so, 13)) _sort = so;
            }
            if (Ui.Button(At(T.Release), Loc.T("heroes.release", "Release…"), Ui.Kind.Secondary, 13)) OpenRelease();
            if (Ui.Button(At(T.RankUp), Loc.T("heroes.rankall", "Rank Up All"), Ui.Kind.Secondary, 13)) OpenRankAll();
            Ui.Badge(new Vector2(area.x + T.RankUp.XMax - 8, area.y + T.RankUp.Y + 2), RankReadyCount());
            float y = T.Height;
            if (UndoLive) { DrawUndoBar(new Rect(area.x + Pad, area.y + y, area.width - Pad * 2, RosterLayout.UndoBarH)); y += RosterLayout.UndoBarH + 8; }
            return y;
        }

        void DrawHeroesWide(Rect area)
        {
            float top = HeroToolbar(area, G.S.heroes.Select(h => h.id).Distinct().Count());
            var list = SortedHeroes();
            var view = new Rect(area.x, area.y + top, area.width, area.height - top);
            var g = MenuLayout.Cards(view.width);
            float content = g.Height(list.Count) + 14;
            _scroll = Scroller.Begin(view, _scroll, content);
            for (int i = 0; i < list.Count; i++)
            {
                var cell = g.Cell(i, 4);
                if (!MenuLayout.Visible(cell, _scroll.y, view.height)) continue;
                var h = list[i]; var r = Ui.ToRect(cell);
                HeroCard(r, Hero(h.id), true, h.stars, $"Lv {h.level}", Ui.Fmt(G.Power(h)), G.S.team.IndexOf(h.uid));
                if (Ui.Button(r, "", Ui.Kind.Ghost)) { _heroUid = h.uid; Go(ScreenId.Hero); }
            }
            Scroller.End();
            if (content > view.height + 1) ScrollFade(view, _scroll.y, content);
        }

        void DrawCodexWide(Rect area)
        {
            var owned = new System.Collections.Generic.HashSet<string>(G.S.heroes.Select(h => h.id));
            float top = HeroToolbar(area, owned.Count);
            var view = new Rect(area.x, area.y + top, area.width, area.height - top);
            var groups = System.Enum.GetValues(typeof(Rarity)).Cast<Rarity>().Reverse().Select(r => (r, list: Heroes.Where(t => t.Rarity == r).ToList())).Where(x => x.list.Count > 0).ToList();
            var g = MenuLayout.Cards(view.width);
            const float headH = 30;
            float content = groups.Sum(x => headH + g.Height(x.list.Count) + 6) + 14, y = 0;
            _scroll = Scroller.Begin(view, _scroll, content);
            foreach (var (rar, list) in groups)
            {
                Ui.Text(new Rect(Pad + 2, y, 300, headH), $"{rar}  {Ui.ColorTag($"{list.Count(t => owned.Contains(t.Id))}/{list.Count}", Palette.Hex("#d6c7a6"))}", 16, Palette.Rarity(rar), FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                y += headH;
                for (int i = 0; i < list.Count; i++)
                {
                    var cell = g.Cell(i, y);
                    if (!MenuLayout.Visible(cell, _scroll.y, view.height)) continue;
                    var t = list[i]; bool known = owned.Contains(t.Id); var r = Ui.ToRect(cell);
                    HeroCard(r, t, known, 0, null, null, -1);
                    if (Ui.Button(r, "", Ui.Kind.Ghost)) CodexPopup(t, known);
                }
                y += g.Height(list.Count) + 6;
            }
            Scroller.End();
            if (content > view.height + 1) ScrollFade(view, _scroll.y, content);
        }

        // ---------- Summon ----------
        void DrawSummonWide(Rect area)
        {
            var L = MenuLayout.Summon(area.width, area.height);
            _scroll = Scroller.Begin(area, _scroll, L.ContentH);
            Ui.Banner(Ui.ToRect(L.Title), Loc.T("nav.summon", "Summon"), 19);
            Ui.TextOnArt(Ui.ToRect(L.Note), SummonNote, 12, Palette.Hex("#e0d6c4"));
            int i = 0;
            foreach (Shard s in System.Enum.GetValues(typeof(Shard))) ShardCard(Ui.ToRect(L.Cards[i++]), s);
            var e = Ui.ToRect(L.Exchange);
            Ui.Row(e, new Color(0.1f, 0.09f, 0.14f, 0.94f));
            float lw = Mathf.Min(200, e.width * 0.27f);
            Ui.Text(new Rect(e.x + 18, e.y + 10, lw - 8, 22), Loc.T("summon.exchange", "Essence Exchange"), 15, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(e.x + 18, e.y + 32, lw - 8, 18), Loc.F("summon.essence", "You have {n}", ("n", Ui.Fmt(G.S.essence))), 12, Palette.Hex("#d6c7a6"));
            float bx = e.x + 18 + lw, bw = (e.xMax - 14 - bx - 2 * 8) / 3;
            i = 0;
            foreach (Shard s in System.Enum.GetValues(typeof(Shard))) ExchangeButton(new Rect(bx + i++ * (bw + 8), e.y + 8, bw, e.height - 16), s);
            Scroller.End();
            if (L.ContentH > area.height + 1) ScrollFade(area, _scroll.y, L.ContentH);
        }

        void ShardCard(Rect r, Shard s)
        {
            var rates = ShardRates(s); Color c = ShardColor(s); int have = G.ShardCount(s);
            Ui.Row(r, new Color(0.09f, 0.08f, 0.13f, 0.93f), c);
            var L = MenuLayout.ShardCard(Ui.ToBox(Ui.CardInner(r)));
            var ic = Ui.ToRect(L.Icon);
            Ui.Round(new Rect(ic.x - 2, ic.y - 2, ic.width + 4, ic.height + 4), new Color(c.r, c.g, c.b, 0.16f), new Color(c.r, c.g, c.b, 0.5f), 28);
            Icons.Currency(ic, Icons.ShardCur(s), Motion.Moves ? UiMotion.StonePulse(Motion.Now, (int)s) : 0);   // the stones breathe, one after another
            Ui.Text(Ui.ToRect(L.Name), L.Name.W < 130 ? ShardName(s).Replace(" Shard", "") : ShardName(s), 18, c, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(Ui.ToRect(L.Owned), $"Owned {Ui.ColorTag(Ui.Fmt(have), Palette.Text)}", 13, Palette.Hex("#d6c7a6"), FontStyle.Bold);
            Ui.Text(Ui.ToRect(L.Rates), RateText(rates), 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (ShardPity(s) > 0) Ui.Text(Ui.ToRect(L.Pity), Loc.F("summon.pity", "Legendary within {n} summons", ("n", G.PityLeft(s))), 12, Palette.Gold);
            SummonButtons(s, Ui.ToRect(L.One), Ui.ToRect(L.Ten));
        }

        // ---------- Titan ----------
        Vector2 _paneScroll; string _paneKey = "";
        // The second pane's scroll starts at the top on every new page.
        void PaneFor(string key) { if (_paneKey != key) { _paneKey = key; _paneScroll = Vector2.zero; } }

        void DrawTitanWide(Rect area)
        {
            float tap = Mathf.Max(44, Ui.Tap);
            var P = MenuLayout.Titan(Ui.ToBox(area), tap);
            if (Ui.ScreenHeader(Ui.ToRect(P.Header), Titan.Name)) { GoBack(); return; }
            const float m = MenuLayout.PaneInset;
            var left = Ui.ToRect(P.Left); var right = Ui.ToRect(P.Right);
            // Left: today's fight, always in view with its two buttons.
            Column(left.x + m, left.width - 2 * m);
            float y = left.y + 4;
            TitanTodayCard(ref y, tap);
            TitanPracticeButton(ref y, tap);
            bool noteLeft = y + TitanNoteHeight(RowW) + 8 <= left.yMax;
            if (noteLeft) TitanNote(ref y);
            // Right: its moves and the damage rewards (and the ridges, when they don't fit on the left).
            float w = right.width - 2 * m, content = 4 + TitanMovesHeight(w) + 10 + (noteLeft ? 0 : TitanNoteHeight(w) + 10) + TitanTiersHeight(w) + 12;
            _scroll = Scroller.Begin(right, _scroll, content);
            Column(m, w);
            y = 4;
            TitanMovesCard(ref y);
            if (!noteLeft) TitanNote(ref y);
            TitanTiersCard(ref y);
            Scroller.End();
            Column(0, 0);
            if (content > right.height + 1) ScrollFade(right, _scroll.y, content);
        }

        // ---------- hero page ----------
        // The hero owns the middle of the screen; level, stats and gear on the left, skills on the right (narrow screens: one
        // column beside the hero).
        void DrawHeroWide(Rect area, HeroSave h, HeroDef t)
        {
            float tap = Mathf.Max(44, Ui.Tap); const float m = MenuLayout.PaneInset;
            var L = MenuLayout.Hero(Ui.ToBox(area), tap);
            PaneFor("hero" + h.uid);
            var st = G.HeroStats(h);
            var stage = Ui.ToRect(L.Stage); var line = Ui.ToRect(L.Line); var btns = Ui.ToRect(L.Buttons);
            // The camera frames the hero into the stage (App.HeroCamera.cs), clear of the line above and the buttons under it.
            _heroStage = _heroClose ? NdcBox(stage.x + 4, line.yMax + 28, stage.xMax - 4, btns.y - 6) : NdcBox(stage.x + 4, line.yMax + 26, stage.xMax - 4, btns.y - 24);
            _heroBox = null;
            // A hero still loading shows the portrait card in the stage, as on Home, never an empty glow.
            LoadingPlaceholder.DrawStage(Rect.MinMaxRect(stage.x + 4, line.yMax + 26, stage.xMax - 4, btns.y - 24), _lineup);
            // Left pane first in the draw order is the header: it never scrolls.
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), t.Name)) { GoBack(); return; }
            Ui.TextOnArt(line, $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}  {Tag(t)}", 13, Palette.Text);
            Ui.TextOnArt(new Rect(line.x, line.yMax + 2, line.width, 20), $"Power {Ui.ColorTag(Ui.Fmt(st.Power), Palette.Gold)}", 13, Palette.Text, FontStyle.Bold);
            HeroButtons(btns, h);
            if (!_heroClose && !ShotNoHints) Ui.TextOnArt(new Rect(stage.x, btns.y - 21, stage.width, 17), Loc.T("hero.hint", "Drag to spin · tap to attack"), 11, Palette.Hex("#d6c7a6"));

            if (!L.OneColumn)
            {
                var left = Ui.ToRect(L.Left);
                float lc = 4 + HeroGrowthHeight(h, t, tap, left.width - 2 * m) + 14;
                _scroll = Scroller.Begin(left, _scroll, lc);
                Column(m, left.width - 2 * m);
                float ly = 4;
                HeroGrowth(h, t, ref ly, tap, left, _scroll);
                Scroller.End();
                if (lc > left.height + 1) ScrollFade(left, _scroll.y, lc);
            }
            var right = Ui.ToRect(L.Right);
            var scroll = L.OneColumn ? _scroll : _paneScroll;
            float rw = right.width - 2 * m, rc = 8 + (L.OneColumn ? HeroGrowthHeight(h, t, tap, rw) : 0) + (G.PuzzleOwned ? 68 + tap : 0) + SkillsHeight(h, t, rw, tap) + 24;
            scroll = Scroller.Begin(right, scroll, rc);
            if (L.OneColumn) _scroll = scroll; else _paneScroll = scroll;
            Column(m, rw);
            float y = 8;
            if (L.OneColumn) HeroGrowth(h, t, ref y, tap, right, _scroll);
            if (G.PuzzleOwned) { DrawRelicSlot(h, ref y, tap); }
            DrawSkills(h, t, y);
            Scroller.End();
            Column(0, 0);
            if (rc > right.height + 1) ScrollFade(right, scroll.y, rc);
            _heroPaneMax = Mathf.Max(0, rc - right.height);
        }
        float _heroPaneMax;   // how far the skills pane scrolls (the matrix tour shoots its end)

        // Level, stats and gear, one card under the other.
        void HeroGrowth(HeroSave h, HeroDef t, ref float y, float tap, Rect view, Vector2 scroll)
        {
            HeroLevelCard(h, ref y, tap, view, scroll);
            HeroStatsCard(h, ref y);
            HeroGearCard(h, ref y, tap);
            if (!string.IsNullOrEmpty(t.Dedication)) { Ui.Text(Row(ref y, 18), Loc.F("hero.dedicated", "Dedicated to {name}", ("name", t.Dedication)), 12, Palette.Gold, FontStyle.Italic, TextAnchor.MiddleCenter); y += 8; }
        }
        float HeroGrowthHeight(HeroSave h, HeroDef t, float tap, float w) => HeroLevelH(h, tap) + HeroStatsH + HeroGearH(w, tap) + 3 * 10 + (string.IsNullOrEmpty(t.Dedication) ? 0 : 36);

        // ---------- Trials ----------
        void DrawTrialsWide(Rect area)
        {
            var L = MenuLayout.Trials(Ui.ToBox(area));
            Ui.Banner(Ui.ToRect(L.Title), Loc.T("nav.trials", "Trials"), 19);
            var cards = ModeCards();
            int i = 0;
            foreach (var title in new[] { Titan.Name, "Dungeons", "Arena" })
            {
                int k = System.Array.FindIndex(cards, c => c.Title == title);
                if (k >= 0) DrawModeCard(Ui.ToRect(L.Cards[i++]), cards[k]);
            }
            Ui.TextOnArt(Ui.ToRect(L.Foot), TrialsFooter, 12, Palette.Text);
        }
    }
}
