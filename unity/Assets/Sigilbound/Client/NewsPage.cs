// The news page: "What's New" (release notes, Resources/Changelog.txt, newest first) beside "Coming Next"
// (Resources/ComingNext.txt). It fills the Friends tab, named News, while friends and chat can't be reached; a reachable
// service gets its friends pages back (FriendsScreens.cs). The rects are Core/MenuLayout.NewsFrame and NewsSplit.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
#if SB_STORE
        bool NewsShown => false;
        bool FriendsWide => false;
#else
        bool NewsShown => Online != null && !Online.SignedIn && (!Online.Probed || Online.Unavailable != null || (Online.Busy && Online.Data == null));
        // The friends list fills the page once it is there; sign-up and loading keep the column.
        bool FriendsWide => Online != null && Online.SignedIn && Online.Data != null;

        enum NewsKind { Date, Title, Item, Group, Name, Body }
        struct NewsRow { public NewsKind Kind; public float Y, H; public string Text, Tag; }
        // One scrolling list: its rows measured once for a width and text size.
        sealed class NewsList { public readonly List<NewsRow> Rows = new List<NewsRow>(); public float H; public int Next; public string Key; }
        readonly NewsList _notes = new NewsList(), _coming = new NewsList();
        Vector2 _newsScroll, _comingScroll;
        static List<ComingGroup> _comingNext;
        const float NewsTagW = 70;
        const int NewsBatch = 8;   // entries measured at a time: the whole history is over a thousand lines

        void DrawNews(Rect area)
        {
            var frame = Ui.ToRect(MenuLayout.NewsFrame(Ui.ToBox(area)));
            Ui.Card(frame, true);
            var c = Ui.CardContent(frame, true);
            var (notes, next) = MenuLayout.NewsSplit(Ui.ToBox(new Rect(c.x + 6, c.y, c.width - 12, c.height - 4)));
            if (next.X > notes.X) GUI.DrawTexture(new Rect((notes.XMax + next.X) / 2, c.y + 6, 1, c.height - 12), Ui.Solid(new Color(Palette.Trim.r, Palette.Trim.g, Palette.Trim.b, 0.5f)));
            var view = NewsColumn(Ui.ToRect(notes), Loc.T("news.new", "What's New"));
            Fresh(_notes, view.width);
            var all = ChangelogAll();
            // More history is measured when the reader comes near the end of what is there.
            while (_notes.Next < all.Count && _notes.H < _newsScroll.y + view.height * 2) MeasureNotes(all, view.width);
            _newsScroll = NewsRows(_notes, view, _newsScroll);

            view = NewsColumn(Ui.ToRect(next), Loc.T("news.next", "Coming Next"));
            Fresh(_coming, view.width);
            if (_coming.Next == 0) MeasureComing(view.width);
            _comingScroll = NewsRows(_coming, view, _comingScroll);
        }

        // A column's ribbon; returns the room under it.
        static Rect NewsColumn(Rect r, string title)
        {
            Ui.Banner(new Rect(r.center.x - 110, r.y, 220, 28), title, 16);
            return new Rect(r.x, r.y + 38, r.width, r.height - 38);
        }

        static void Fresh(NewsList l, float w)
        {
            string key = $"{w:0.0}|{Access.TextLevel}|{Loc.Lang}";
            if (l.Key == key) return;
            l.Rows.Clear(); l.H = 0; l.Next = 0; l.Key = key;
        }

        static void Add(NewsList l, NewsKind kind, string text, float w, float gap, string tag = null)
        {
            float tw = kind == NewsKind.Item ? w - NewsTagW - 10 : w;
            float h = Mathf.Ceil(NewsStyle(kind).CalcHeight(new GUIContent(Loc.Show(text)), tw)) + 1;
            l.Rows.Add(new NewsRow { Kind = kind, Y = l.H, H = h, Text = text, Tag = tag });
            l.H += h + gap;
        }

        void MeasureNotes(List<ChangelogEntry> all, float w)
        {
            for (int n = 0; n < NewsBatch && _notes.Next < all.Count; n++, _notes.Next++)
            {
                var e = all[_notes.Next];
                if (_notes.Next == 0 || all[_notes.Next - 1].Date != e.Date) Add(_notes, NewsKind.Date, Changelog.NiceDate(e.Date), w, 6);
                Add(_notes, NewsKind.Title, e.Title, w, 4);
                foreach (var (tag, text) in e.Items) Add(_notes, NewsKind.Item, text, w, 7, tag);
                _notes.H += 10;
            }
        }

        void MeasureComing(float w)
        {
            if (_comingNext == null) { var ta = Resources.Load<TextAsset>("ComingNext"); _comingNext = ComingNext.Parse(ta != null ? ta.text : ""); }
            foreach (var g in _comingNext)
            {
                Add(_coming, NewsKind.Group, g.Title, w, 8);
                foreach (var (name, text) in g.Items) { Add(_coming, NewsKind.Name, name, w, 1); Add(_coming, NewsKind.Body, text, w, 11); }
                _coming.H += 6;
            }
            _coming.Next = 1;
        }

        static GUIStyle NewsStyle(NewsKind k)
        {
            var (size, _, fs, serif) = NewsLook(k);
            return Ui.Label(size, null, fs, TextAnchor.UpperLeft, true, serif);
        }
        static (int size, Color c, FontStyle fs, bool serif) NewsLook(NewsKind k) => k switch
        {
            NewsKind.Date or NewsKind.Group => (13, Palette.Hex("#d6c7a6"), FontStyle.Bold, false),
            NewsKind.Title => (17, Palette.TrimHi, FontStyle.Bold, true),
            NewsKind.Name => (15, Palette.TrimHi, FontStyle.Bold, false),
            _ => (14, Palette.Text, FontStyle.Normal, false),
        };

        // Only the rows on screen are drawn.
        static Vector2 NewsRows(NewsList l, Rect view, Vector2 scroll)
        {
            scroll = Scroller.Begin(view, scroll, l.H);
            foreach (var row in l.Rows)
            {
                if (row.Y + row.H < scroll.y || row.Y > scroll.y + view.height) continue;
                var (size, c, fs, serif) = NewsLook(row.Kind);
                float x = 0;
                if (row.Kind == NewsKind.Item)
                {
                    var chip = new Rect(0, row.Y, NewsTagW, 20); var tag = TagColor(row.Tag);
                    Ui.Round(chip, tag * new Color(1, 1, 1, 0.16f), tag, 6);   // plain: the painted chip runs a line through the word
                    Ui.Text(chip, TagLabel(row.Tag), 11, tag, FontStyle.Bold, TextAnchor.MiddleCenter);
                    x = NewsTagW + 10;
                }
                Ui.Text(new Rect(x, row.Y, view.width - x, row.H), row.Text, size, c, fs, TextAnchor.UpperLeft, true, serif);
                if (row.Kind == NewsKind.Date || row.Kind == NewsKind.Group) Ui.GoldRule(new Rect(0, row.Y + row.H + 1, view.width, 1));
            }
            Scroller.End();
            if (l.H > view.height + 1) ScrollFade(view, scroll.y, l.H);
            return scroll;
        }
#endif
    }
}
