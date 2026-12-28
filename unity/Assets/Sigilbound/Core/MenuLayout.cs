// Full-width menu pages in landscape: Heroes and Codex card grids, Summon, the Titan, the hero page and the two-column reward
// lists. They used to be the 390-unit portrait column in the middle of a wide screen. Plain arithmetic like UiLayout, checked at
// every display shape in Tests~/MenuLayoutTests.cs; the client (MenuPages.cs) converts Box to Rect and draws.
using System;

namespace Sigilbound.Core
{
    public static class MenuLayout
    {
        public const float Pad = 16, Gap = 10;

        // ---------- card grids ----------
        // As many cards of at least minW as fit, stretched to share the width. Height follows the 3:4 portrait art.
        public readonly struct Grid
        {
            public readonly int Cols; public readonly float X, CardW, CardH, Gap;
            public Grid(int cols, float x, float w, float h, float gap) { Cols = cols; X = x; CardW = w; CardH = h; Gap = gap; }
            public Box Cell(int i, float top) => new Box(X + i % Cols * (CardW + Gap), top + i / Cols * (CardH + Gap), CardW, CardH);
            public int Rows(int n) => (n + Cols - 1) / Cols;
            public float Height(int n) => Rows(n) * (CardH + Gap);
        }
        public const float HeroCardMinW = 104, PortraitAspect = 4f / 3f;
        public static Grid Cards(float width, float minW = HeroCardMinW, float aspect = PortraitAspect, float gap = 8)
        {
            float w = width - 2 * Pad; int cols = Math.Max(1, (int)((w + gap) / (minW + gap)));
            float cw = (w - (cols - 1) * gap) / cols;
            return new Grid(cols, Pad, cw, (float)Math.Round(cw * aspect), gap);
        }
        // Only rows on screen are drawn: a 150-hero roster costs no more than one page of it.
        public static bool Visible(Box cell, float scroll, float viewH) => cell.YMax >= scroll - 4 && cell.Y <= scroll + viewH + 4;

        // The Heroes toolbar above the grid: Heroes / Codex, three sort chips, Release and Rank Up All on one row, or on two when
        // the screen is narrow (4:3 tablets).
        public struct HeroTools { public Box Tabs, Release, RankUp; public Box[] Sorts; public float Height; }
        public static HeroTools Tools(float width, float tap)
        {
            float w = width - 2 * Pad; var t = new HeroTools { Sorts = new Box[3] };
            float h = Math.Max(48, tap);
            bool two = w < 900;
            float btn = 128, sort = two ? (w - 2 * 6) / 3 : 92, tabs = two ? w - 2 * (btn + 8) : Math.Min(300, w - 2 * (btn + 8) - 3 * (sort + 6) - 16);
            t.Tabs = new Box(Pad, 8, tabs, h);
            t.RankUp = new Box(Pad + w - btn, 8 + (h - tap) / 2, btn, tap);
            t.Release = new Box(t.RankUp.X - 8 - btn, t.RankUp.Y, btn, tap);
            float sx = two ? Pad : t.Tabs.XMax + 16, sy = two ? 8 + h + 6 : t.RankUp.Y;
            for (int i = 0; i < 3; i++) t.Sorts[i] = new Box(sx + i * (sort + 6), sy, sort, tap);
            t.Height = (two ? sy + tap : 8 + h) + 8;
            return t;
        }

        // ---------- Summon ----------
        // The ribbon and its line on top, the three shard cards side by side, the essence exchange as one strip under them.
        public struct SummonRects { public Box Title, Note, Exchange; public Box[] Cards; public float ContentH; }
        public const float SummonCardMinH = 224, ExchangeH = 56;
        public static SummonRects Summon(float width, float height)
        {
            var s = new SummonRects { Cards = new Box[3] };
            float w = Math.Min(width - 2 * Pad, 1080), x = (width - w) / 2, gap = 12;
            s.Title = new Box(width / 2 - 130, 10, 260, 30);
            s.Note = new Box(x, 46, w, 20);
            float top = 72, cw = (w - 2 * gap) / 3, ch = Math.Max(SummonCardMinH, Math.Min(300, height - top - 8 - ExchangeH - 6));
            for (int i = 0; i < 3; i++) s.Cards[i] = new Box(x + i * (cw + gap), top, cw, ch);
            s.Exchange = new Box(x, top + ch + 8, w, ExchangeH);
            s.ContentH = s.Exchange.YMax + 6;
            return s;
        }
        // Inside a shard card: the big shard and its name, the rates, the pity line and the two buttons at the foot.
        public struct ShardRects { public Box Icon, Name, Owned, Rates, Pity, One, Ten; }
        public static ShardRects ShardCard(Box inner)
        {
            var s = new ShardRects(); float p = 12, w = inner.W - 2 * p, x = inner.X + p;
            s.Icon = new Box(x, inner.Y + 12, 52, 52);
            s.Name = new Box(s.Icon.XMax + 14, inner.Y + 14, x + w - s.Icon.XMax - 14, 26);
            s.Owned = new Box(s.Name.X, s.Name.YMax, s.Name.W, 20);
            float bh = 46, bw = (w - 8) / 2;
            s.One = new Box(x, inner.YMax - 6 - bh, bw, bh); s.Ten = new Box(x + bw + 8, s.One.Y, bw, bh);
            s.Rates = new Box(x, s.Icon.YMax + 8, w, 34);
            s.Pity = new Box(x, s.Rates.YMax, w, 18);
            return s;
        }

        // Dungeons: the three doors sit on the header row between the title and the runs left, or on their own row when the screen is
        // narrow; under them the ten floors as stairs, and a plate about the one picked.
        public struct DungeonRects { public Box Header, Runs, Line, Sets, Road, Plate, Label, Enemies, Drops, Go; public Box[] Doors; public float Stop, BossStop; }
        public const float FloorLabelH = 19;
        public static DungeonRects Dungeon(Box area, float tap, int doors, int sets)
        {
            var d = new DungeonRects { Doors = new Box[doors] }; float side = Math.Min(12, area.W * 0.02f), x = area.X + side, w = area.W - 2 * side, y = area.Y + 8; bool two = area.W < 800;
            d.Header = new Box(x, y, Math.Min(262, w - 128), tap); d.Runs = new Box(x + w - 118, y, 118, tap);
            float dx = two ? x : d.Header.XMax + 8, dw = (two ? w : d.Runs.X - 8 - dx) / doors; if (two) y += tap + 4;
            for (int i = 0; i < doors; i++) d.Doors[i] = new Box(dx + i * dw, y, dw - 6, tap);
            y += tap + 6;
            float sw = sets > 0 ? sets * (tap + 4) : 0; d.Sets = new Box(x + w - sw, y, sw, tap); d.Line = new Box(x, y, w - sw - (sets > 0 ? 10 : 0), tap); y += tap + 4;
            float ph = Math.Min(104, Math.Max(tap + 30, area.H * 0.31f));
            d.Plate = new Box(x, area.YMax - 10 - ph, w, ph); d.Road = new Box(x, y, w, d.Plate.Y - 6 - y);
            var p = new Box(d.Plate.X + 12, d.Plate.Y + 6, d.Plate.W - 24, ph - 12);
            float lw = Math.Min(170, p.W * 0.22f), gw = Math.Min(150, p.W * 0.22f), drop = Math.Min(130, p.W * 0.2f);
            d.Label = new Box(p.X, p.Y, lw, p.H); d.Go = new Box(p.XMax - gw, p.Y + (p.H - tap) / 2, gw, tap);
            d.Drops = new Box(d.Go.X - 10 - drop, p.Y, drop, p.H); d.Enemies = new Box(d.Label.XMax + 8, p.Y, d.Drops.X - 8 - d.Label.XMax - 8, p.H);
            float room = d.Road.H - FloorLabelH;
            d.Stop = Math.Max(30, Math.Min(56, Math.Min(room * 0.7f, d.Road.W / 10 * 0.68f))); d.BossStop = Math.Min(room, d.Stop * 1.25f);
            return d;
        }
        // The floors as a stair: each stop a little lower than the last, down to the boss at the bottom of each flight.
        public static Box DungeonStop(DungeonRects d, int i, int n, bool boss)
        {
            float s = boss ? d.BossStop : d.Stop, step = d.Road.W / n, room = d.Road.H - FloorLabelH - s, down = (i % 5) / 4f;
            return new Box(d.Road.X + step * (i + 0.5f) - s / 2, d.Road.Y + room * down, s, s);
        }

        // Header row shared by Quests, Achievements and Renown: the title left, a line of words right, and tools between them (on their
        // own row when the screen is narrow). Returns where the page's body starts.
        static float SealHeader(Box area, float tap, int tools, float noteW, out Box header, out Box note, out Box[] tabs)
        {
            float side = Math.Min(12, area.W * 0.02f), x = area.X + side, w = area.W - 2 * side, y = area.Y + 8; bool two = tools > 0 && area.W < 800;
            tabs = new Box[tools]; header = new Box(x, y, Math.Min(280, w - noteW - 8), tap); note = new Box(x + w - noteW, y, noteW, tap);
            float dx = two ? x : header.XMax + 8, dw = tools == 0 ? 0 : Math.Min(140, (two ? w : note.X - 8 - dx) / tools); if (two) y += tap + 4;
            for (int i = 0; i < tools; i++) tabs[i] = new Box(dx + i * dw, y, dw - 6, tap);
            return y + tap + 6;
        }

        // Quests: the period's prize in a great seal in the middle, its quests as medallions on a circle round it, their words outside.
        public struct SealRects { public Box Header, Note, Body, Seal, Name, Prize; public Box[] Tabs, Nodes, Medals, Words; }
        public const float SealWordsH = 44, SealTextH = 80;
        public static SealRects Seals(Box area, float tap, int tabs, int quests)
        {
            var q = new SealRects { Nodes = new Box[quests], Medals = new Box[quests], Words = new Box[quests] };
            float y = SealHeader(area, tap, tabs, 170, out q.Header, out q.Note, out q.Tabs), x = q.Header.X, w = q.Note.XMax - x;
            q.Body = new Box(x, y, w, area.YMax - 8 - y);
            float d = Math.Min(Math.Min(210, q.Body.H - SealWordsH - 22), w * 0.2f), mid = q.Body.CenterX, sy = q.Body.Y + (q.Body.H - d - SealWordsH - 6) / 2;
            q.Seal = new Box(mid - d / 2, sy, d, d); float nw = w < 700 ? 80 : 100; q.Name = new Box(mid - nw, q.Seal.YMax + 6, 2 * nw, 22); q.Prize = new Box(mid - nw, q.Name.YMax, 2 * nw, 22);
            int left = (quests + 1) / 2, rows = Math.Max(1, left); float step = Math.Min(q.Body.H / rows, 104), m = Math.Min(Math.Min(72, step - 8), Math.Max(44, w * 0.09f)), cy = q.Body.Y + q.Body.H / 2;
            for (int i = 0; i < quests; i++)
            {
                bool l = i < left; int n = l ? left : quests - left, r = l ? i : i - left;
                float at = cy + (r - (n - 1) / 2f) * step, u = (at - cy) / (q.Body.H * 0.62f), off = Math.Max(nw, d / 2) + 12 + (float)Math.Sqrt(Math.Max(0, 1 - u * u)) * Math.Min(46, w < 700 ? 8 : w * 0.045f) + m / 2;
                float cx = mid + (l ? -off : off);
                q.Medals[i] = new Box(cx - m / 2, at - m / 2, m, m);
                q.Nodes[i] = l ? new Box(x, at - step / 2 + 1, q.Medals[i].XMax - x, step - 2) : new Box(q.Medals[i].X, at - step / 2 + 1, q.Body.XMax - q.Medals[i].X, step - 2);
                float th = Math.Min(SealTextH, step - 4);
                q.Words[i] = l ? new Box(x, at - th / 2, q.Medals[i].X - 12 - x, th) : new Box(q.Medals[i].XMax + 12, at - th / 2, q.Body.XMax - q.Medals[i].XMax - 12, th);
            }
            return q;
        }

        // Achievements: every medal on the wall at once, and a plate about the one picked.
        public struct MedalRects { public Box Header, Note, Wall, Plate, Big, Words, Prize, Go; public Box[] Medals; public float Cell; }
        public const float MedalNameH = 18, MedalNameMinW = 92;
        public static MedalRects Medals(Box area, float tap, int n)
        {
            var a = new MedalRects { Medals = new Box[n] };
            float y = SealHeader(area, tap, 0, 170, out a.Header, out a.Note, out _), x = a.Header.X, w = a.Note.XMax - x, ph = Math.Min(w < 700 ? 88 : 112, Math.Max(tap + 34, area.H * 0.31f));
            a.Plate = new Box(x, area.YMax - 10 - ph, w, ph); a.Wall = new Box(x, y, w, a.Plate.Y - 8 - y);
            int rows = 2; while (w / ((n + rows - 1) / rows) < Math.Max(tap, 74)) rows++;
            if (a.Wall.H / rows > 150) rows++;   // a tall page: bigger medals in one more row
            int cols = (n + rows - 1) / rows; a.Cell = w / cols; float rh = a.Wall.H / rows, label = a.Cell >= MedalNameMinW ? MedalNameH : 0, d = Math.Min(92, Math.Min(a.Cell - 12, rh - label - 8));
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, inRow = Math.Min(cols, n - r * cols);
                a.Medals[i] = new Box(a.Wall.CenterX + (i % cols - (inRow - 1) / 2f) * a.Cell - d / 2, a.Wall.Y + r * rh + (rh - d - label) / 2, d, d);
            }
            var p = new Box(a.Plate.X + 12, a.Plate.Y + 8, w - 24, ph - 16); float gw = Math.Min(170, p.W * 0.24f), zw = Math.Min(200, p.W * 0.24f);
            a.Big = new Box(p.X, p.Y, p.H, p.H); a.Go = new Box(p.XMax - gw, p.Y + (p.H - tap) / 2, gw, tap);
            a.Prize = new Box(a.Go.X - 10 - zw, p.Y, zw, p.H); a.Words = new Box(a.Big.XMax + 14, p.Y, a.Prize.X - 10 - a.Big.XMax - 14, p.H);
            return a;
        }

        // Renown: your level as a crest on the left, the road of rewards beside it (every fifth level a stop, a light for each level
        // between), and under it what earns Renown.
        public struct RenownRects { public Box Header, Note, Crest, Level, Road, Back, Next, Ways; public Box[] Stops, Way; public float Step; }
        public const float StopWordsH = 42;
        public static RenownRects RenownRoad(Box area, float tap, int ways)
        {
            var r = new RenownRects { Way = new Box[ways] };
            float y = SealHeader(area, tap, 0, 190, out r.Header, out r.Note, out _), x = r.Header.X, w = r.Note.XMax - x, lw = Math.Min(210, w * 0.23f), top = y, h = area.YMax - 10 - top;
            int cols = w - lw < 560 ? 2 : ways / 2, rows = (ways + cols - 1) / cols; float wh = rows * 36 + 34;
            r.Ways = new Box(x + lw + 14, area.YMax - 10 - wh, w - lw - 14, wh);
            float d = Math.Min(Math.Min(190, lw), h - 34); r.Crest = new Box(x + (lw - d) / 2, top + (h - d - 28) / 2, d, d); r.Level = new Box(x, r.Crest.YMax + 6, lw, 22);
            r.Road = new Box(r.Ways.X, top, r.Ways.W, r.Ways.Y - 8 - top);
            r.Back = new Box(r.Road.X, r.Road.Y + (r.Road.H - tap) / 2, tap, tap); r.Next = new Box(r.Road.XMax - tap, r.Back.Y, tap, tap);
            float rx = r.Back.XMax + 4, rw = r.Next.X - 4 - rx; int n = Math.Max(3, Math.Min(6, (int)(rw / 112))); r.Step = rw / n; r.Stops = new Box[n];
            float s = Math.Min(92, Math.Min(r.Step * 0.66f, r.Road.H - StopWordsH - 12)), room = r.Road.H - s - StopWordsH;
            for (int i = 0; i < n; i++) r.Stops[i] = new Box(rx + (i + 0.5f) * r.Step - s / 2, r.Road.Y + room / 2 + (i % 2 == 0 ? 1 : -1) * Math.Min(16, room / 2), s, s);
            float cw = (r.Ways.W - 20) / cols;
            for (int i = 0; i < ways; i++) r.Way[i] = new Box(r.Ways.X + 10 + i % cols * cw, r.Ways.Y + 28 + i / cols * 36, cw - 8, 34);
            return r;
        }

        // The hero page: the same stage as the gear page (the hero between their four pieces), so going from one to the other only
        // changes the panel. In the panel: who they are, their level, six numbers, and every skill with what it does.
        public struct HeroRects { public Box Header, Stage, Hero, Line, Panel, Inner, Tag, Level, Bar, TrainOne, TrainAll, Stats, Text; public Box[] Slots, Tools; }
        public const float SkillUpW = 82;
        public static HeroRects Hero(Box area, float tap)
        {
            var g = Gear(area, tap); var n = g.Inner;
            var h = new HeroRects { Header = g.Header, Stage = g.Stage, Hero = g.Hero, Line = g.Line, Slots = g.Slots, Panel = g.Panel, Inner = n, Tools = new Box[3] };
            float tw = (g.Header.W - 2 * 6) / 3;
            for (int i = 0; i < 3; i++) h.Tools[i] = new Box(g.Header.X + i * (tw + 6), g.Best.Y, tw, tap);
            h.Tag = new Box(n.X, n.Y - 2, n.W, 22);
            // One row: the level with its bar, then the two ways to train.
            float bw = Math.Min(150, n.W * 0.32f), y = h.Tag.YMax + 6;
            h.TrainAll = new Box(n.XMax - bw, y, bw, tap); h.TrainOne = new Box(h.TrainAll.X - 6 - bw, y, bw, tap);
            h.Level = new Box(n.X, y + tap / 2 - 20, h.TrainOne.X - 10 - n.X, 24); h.Bar = new Box(n.X, h.Level.YMax + 6, h.Level.W, 6);
            h.Stats = new Box(n.X, y + tap + 8, n.W, 36);
            h.Text = new Box(n.X, h.Stats.YMax + 11, n.W, g.Panel.YMax - 8 - h.Stats.YMax - 11);
            return h;
        }

        // The arena: your rank as a crest on the left, every rival as a tall painting beside it. Nothing scrolls.
        public struct ArenaRects { public Box Header, Line, Fresh, Rank, Crest, Name, Next, Tries, Week, Goal, Reward; public Box[] Rivals; }
        public const float RivalGap = 10, ArenaTryW = 26;
        static Box Down(Box b, float by) => new Box(b.X, b.Y + by, b.W, b.H);
        public static ArenaRects ArenaPage(Box area, float tap, int rivals, bool claim)
        {
            var a = new ArenaRects { Rivals = new Box[Math.Max(1, rivals)] };
            float side = Math.Min(12, area.W * 0.02f), y = area.Y + 8, rank = Math.Min(230, Math.Max(150, area.W * 0.27f)), last = claim ? tap : 26;
            a.Header = new Box(area.X + side, y, Math.Min(area.W * 0.42f, 300), tap);
            float right = area.XMax - side, fw = 118;
            a.Fresh = new Box(right - fw, y, fw, tap); a.Line = new Box(a.Header.XMax + 10, y, a.Fresh.X - 20 - a.Header.XMax, tap);
            float top = y + tap + 10, h = area.YMax - 8 - top;
            a.Rank = new Box(area.X + side, top, rank, h);
            // Under the crest: tier, points to the next one, the fights left, the week and its reward.
            float words = 26 + 18 + 26 + 18 + 18 + last, d = Math.Max(64, Math.Min(Math.Min(190, rank - 40), h - words - 16));
            a.Crest = new Box(a.Rank.CenterX - d / 2, top + 4, d, d);
            a.Name = new Box(a.Rank.X, a.Crest.YMax + 6, rank, 26); a.Next = new Box(a.Rank.X, a.Name.YMax, rank, 18);
            a.Tries = new Box(a.Rank.X, a.Next.YMax + 1, rank, 25); a.Week = new Box(a.Rank.X, a.Tries.YMax, rank, 18); a.Goal = new Box(a.Rank.X, a.Week.YMax, rank, 18); a.Reward = new Box(a.Rank.X, a.Goal.YMax, rank, last);
            // Room to spare on a tall page goes between the crest's words and the week.
            float spare = Math.Min(24, (a.Rank.YMax - 4 - a.Reward.YMax) / 2);
            if (spare > 0) { a.Tries = Down(a.Tries, spare * 0.5f); a.Week = Down(a.Week, spare); a.Goal = Down(a.Goal, spare * 1.5f); a.Reward = Down(a.Reward, spare * 1.5f); }
            float x = a.Rank.XMax + 14, w = (right - x - RivalGap * (a.Rivals.Length - 1)) / a.Rivals.Length;
            for (int i = 0; i < a.Rivals.Length; i++) a.Rivals[i] = new Box(x + i * (w + RivalGap), top, w, h);
            return a;
        }

        // Rank up: the hero on the same stage as their own page, their stars over them; the panel holds what changes, the heroes used
        // up as faces and the one step that is next.
        public struct RankRects { public Box Header, Hero, Stars, Panel, Inner, Title, Stats, Label, Note, Go, Second; public Box[] Faces, Tools; }
        public const float RankWordsH = 34;
        public static RankRects RankUp(Box area, float tap, int used, bool second)
        {
            var g = Gear(area, tap); var n = g.Inner; used = Math.Max(1, used);
            var r = new RankRects { Header = g.Header, Panel = g.Panel, Inner = n, Faces = new Box[used], Tools = new Box[3] };
            float tw = (g.Header.W - 2 * 6) / 3;
            for (int i = 0; i < 3; i++) r.Tools[i] = new Box(g.Header.X + i * (tw + 6), g.Best.Y, tw, tap);
            r.Stars = new Box(g.Header.X, g.Header.YMax + 6, g.Header.W, 34);
            r.Hero = new Box(g.Header.X + 20, r.Stars.YMax + 4, g.Header.W - 40, g.Best.Y - 8 - r.Stars.YMax - 4);
            r.Title = new Box(n.X, n.Y - 2, n.W, 24); r.Stats = new Box(n.X, r.Title.YMax + 10, n.W, 38);
            r.Label = new Box(n.X, r.Stats.YMax + 11, n.W, 20);
            float go = Math.Max(tap, 48);
            r.Go = new Box(n.X, n.YMax - go, second ? (n.W - 8) / 2 : n.W, go); r.Second = new Box(r.Go.XMax + 8, r.Go.Y, second ? r.Go.W : 0, go);
            r.Note = new Box(n.X, r.Go.Y - 38, n.W, 34);
            float top = r.Label.YMax + 6, room = r.Note.Y - 4 - top, step = Math.Min(n.W / used, 140), d = Math.Min(Math.Min(104, step - 12), room - RankWordsH), y = top + Math.Max(0, (room - d - RankWordsH) / 2);
            for (int i = 0; i < used; i++) r.Faces[i] = new Box(n.CenterX + (i - (used - 1) / 2f) * step - d / 2, y, d, d);
            return r;
        }

        // The Titan's page: it stands on the left, alive; the panel holds today's element and tries, its three moves over the picked
        // one's words, the damage rewards as a track, and the way in.
        public struct TitanRects { public Box Header, Hero, Line, Panel, Inner, Today, Tries, Info, Text, Track, Drop, Go, Second; public Box[] Moves; }
        public const float TitanTrackH = 72;
        public static TitanRects TitanPage(Box area, float tap)
        {
            var g = Gear(area, tap); var n = g.Inner; float go = Math.Max(tap, 48);
            var r = new TitanRects { Header = g.Header, Panel = g.Panel, Inner = n, Moves = new Box[3] };
            r.Line = new Box(g.Header.X, g.Stage.YMax - 28, g.Header.W, 20);
            r.Hero = new Box(g.Stage.X + 4, g.Header.YMax + 2, g.Stage.W - 8, r.Line.Y - 4 - g.Header.YMax - 2);
            float tw = 84; r.Info = new Box(n.XMax - tap, n.Y - 4, tap, tap); r.Tries = new Box(r.Info.X - 4 - tw, n.Y - 4, tw, tap);
            r.Today = new Box(n.X, n.Y - 4, r.Tries.X - 8 - n.X, tap);
            for (int i = 0; i < 3; i++) r.Moves[i] = new Box(n.X + i * (n.W + 6) / 3, r.Today.YMax + 2, (n.W - 12) / 3, tap);
            r.Go = new Box(n.X, n.YMax - go, (n.W - 8) * 0.62f, go); r.Second = new Box(r.Go.XMax + 8, r.Go.Y, n.XMax - r.Go.XMax - 8, go);
            r.Drop = new Box(n.X, r.Go.Y - 27, n.W, 21);
            r.Track = new Box(n.X, r.Drop.Y - 3 - TitanTrackH, n.W, TitanTrackH);
            r.Text = new Box(n.X, r.Moves[0].YMax + 3, n.W, r.Track.Y - 5 - r.Moves[0].YMax - 3);
            return r;
        }

        // The Hunt: a painting of the hero being hunted where the gear page has its stage; in the panel two rows of stops (the Muster and the Trail, or once
        // the hero has joined the Trail and what earns its points) and one button.
        public struct HuntRects { public Box Header, Hero, Panel, Inner, Hook, Info, Upper, Lower, Go; }
        public const float HuntRowMinH = 88;
        public static HuntRects HuntPage(Box area, float tap)
        {
            var g = Gear(area, tap); var n = g.Inner; float go = Math.Max(tap, 48), hook = Math.Max(40, tap - 6);
            var r = new HuntRects { Header = g.Header, Panel = g.Panel, Inner = n };
            r.Hero = new Box(g.Header.X, g.Header.YMax + 10, g.Header.W, g.Stage.YMax - 12 - g.Header.YMax - 10);
            r.Info = new Box(n.XMax - tap, n.Y - 4, tap, tap); r.Hook = new Box(n.X, n.Y - 2, r.Info.X - 6 - n.X, hook);
            r.Go = new Box(n.X, n.YMax - go, n.W, go);
            float top = Math.Max(r.Hook.YMax, r.Info.YMax) + 2, h = (r.Go.Y - 4 - top - 4) / 2;
            r.Upper = new Box(n.X, top, n.W, h); r.Lower = new Box(n.X, top + h + 4, n.W, h);
            return r;
        }

        // The Ember Orchard: Ashmira's painting stands at the left with her hundred seeds round its frame; the rest is the great tree
        // (Skin/mode_orchard, its edges fade to the page's dark), whose ten fruits are the stages of the grove named above it. The picked
        // stage stands on a plate before the roots. Seeds are the same points as SEEDS in Tools~/scenery/orchard_tree.py.
        public struct OrchardRects { public Box Header, Info, Poster, Count, Tree, Prev, Grove, Next, Plate, Words, Go; public Box[] Seeds; }
        public const float OrchardAspect = 1408f / 774;
        public static readonly float[][] OrchardSeeds =
        {
            new[] { .11f, .60f }, new[] { .285f, .56f }, new[] { .50f, .53f }, new[] { .715f, .56f }, new[] { .89f, .60f },
            new[] { .19f, .375f }, new[] { .36f, .345f }, new[] { .64f, .345f }, new[] { .81f, .375f }, new[] { .50f, .235f },
        };
        public static OrchardRects OrchardPage(Box area, float tap)
        {
            var r = new OrchardRects(); float plate = Math.Max(84, tap + 24);
            float left = Math.Min(270, Math.Max(170, area.W * 0.27f)), head = Math.Min(330, area.W * 0.40f);
            r.Header = new Box(area.X + Pad, area.Y + 8, head - tap - 4, tap); r.Info = new Box(r.Header.XMax + 4, r.Header.Y, tap, tap);
            var right = new Box(area.X + left, area.Y, area.W - left, area.H);
            float w = Math.Min(right.W * 1.05f, area.H * OrchardAspect), h = w / OrchardAspect;
            // A tall page has room over: the tree sits in the middle of what the grove's name and the plate leave.
            float free = Math.Max(0, area.H - h); r.Tree = new Box(right.CenterX - w / 2, area.Y + free * 0.45f, w, h);
            float py = Math.Min(area.YMax - 8 - plate, r.Tree.Y + h * 0.735f), pw = Math.Min(right.W - 16, 600);
            r.Plate = new Box(right.CenterX - pw / 2, py, pw, plate);
            float go = Math.Min(170, pw * 0.34f), bh = Math.Max(tap, 48); r.Go = new Box(r.Plate.XMax - 14 - go, r.Plate.Y + (plate - bh) / 2, go, bh);
            r.Words = new Box(r.Plate.X + 14, r.Plate.Y + 8, r.Go.X - 10 - r.Plate.X - 14, plate - 16);
                        float cy = r.Header.YMax + 10, countH = tap + 20, ph = area.YMax - 10 - countH - 6 - cy, pic = Math.Min(left - Pad - 14, ph * 0.75f);
            ph = Math.Min(ph, pic / 0.75f); float spare = area.YMax - 10 - countH - 6 - cy - ph, cx = area.X + Pad + (left - Pad) / 2;
            r.Poster = new Box(cx - pic / 2, cy + spare / 2, pic, ph); r.Count = new Box(area.X + Pad, r.Poster.YMax + 6, left - Pad, countH);
            float d = Math.Max(40, Math.Min(62, w * 0.088f)); r.Seeds = new Box[OrchardSeeds.Length];
            for (int i = 0; i < r.Seeds.Length; i++)
            {
                float k = i == r.Seeds.Length - 1 ? d * 1.35f : d;
                r.Seeds[i] = new Box(r.Tree.X + OrchardSeeds[i][0] * w - k / 2, r.Tree.Y + OrchardSeeds[i][1] * h - k / 2, k, k);
            }
            // The grove's name stands over the crown, as far from one arrow as from the other.
            float mid = r.Tree.CenterX, half = Math.Min(250, Math.Min(mid - r.Info.XMax - 4, area.XMax - 6 - mid)); r.Prev = new Box(mid - half, r.Header.Y, tap, tap); r.Next = new Box(mid + half - tap, r.Header.Y, tap, tap);
            r.Grove = new Box(r.Prev.XMax, area.Y + 5, r.Next.X - r.Prev.XMax, Math.Min(tap, r.Seeds[r.Seeds.Length - 1].Y - 7 - area.Y - 5));
            return r;
        }

        // Ranking many up at once: what to do and how far on the left, the heroes who rise as a row of paintings on the right, and a plate
        // under them with the price and the one button.
        public struct RankAllRects { public Box Header, Side, Stage, Plate, Words, Go; public Box[] Modes, Stars, Marks, Cards; }
        public const float RankAllCardMinW = 104;
        public static RankAllRects RankAllPage(Box area, float tap)
        {
            var r = new RankAllRects { Modes = new Box[2], Stars = new Box[6], Marks = new Box[3] }; const float gap = 10;
            float side = Math.Min(270, Math.Max(186, area.W * 0.27f)), mode = Math.Min(170, Math.Max(118, area.W * 0.17f));
            for (int i = 0; i < 2; i++) r.Modes[i] = new Box(area.XMax - Pad - (2 - i) * mode - (1 - i) * 6, area.Y + 8, mode, tap);
            r.Header = new Box(area.X + Pad, area.Y + 8, Math.Min(420, r.Modes[0].X - 8 - area.X - Pad), tap);
            float top = r.Header.YMax + 8, bottom = area.YMax - 10, plate = Math.Max(66, tap + 14);
            r.Side = new Box(area.X + Pad, top, side, bottom - top);
            float sw = side / 3, sh = Math.Min(tap, (r.Side.H - 22 - 2 * tap) / 2);
            for (int i = 0; i < 6; i++) r.Stars[i] = new Box(r.Side.X + i % 3 * sw, r.Side.Y + 22 + i / 3 * sh, sw, sh);
            for (int i = 0; i < 3; i++) r.Marks[i] = new Box(r.Side.X, r.Side.Y + 22 + i * tap, side, tap);   // the gold to spend, one under the other
            float x = r.Side.XMax + 14, w = area.XMax - Pad - x; r.Plate = new Box(x, bottom - plate, w, plate); r.Stage = new Box(x, top, w, r.Plate.Y - 8 - top);
            float go = Math.Min(200, w * 0.42f), bh = Math.Max(48, tap); r.Go = new Box(r.Plate.XMax - 12 - go, r.Plate.Y + (plate - bh) / 2, go, bh); r.Words = new Box(x + 14, r.Plate.Y + 6, r.Go.X - 10 - x - 14, plate - 12);
            float ch = Math.Min(r.Stage.H, 280), cw = Math.Min((w - 2 * gap) / 3, Math.Max(RankAllCardMinW, (ch - RankAllFoodH) * 0.74f)); ch = Math.Min(ch, cw / 0.7f + RankAllFoodH); int n = Math.Max(1, Math.Min(8, (int)((w + gap + 0.1f) / (cw + gap))));
            r.Cards = new Box[n]; for (int i = 0; i < n; i++) r.Cards[i] = new Box(x + i * (cw + gap), r.Stage.CenterY - ch / 2, cw, ch);
            return r;
        }
        public const float RankAllFoodH = 34;   // the faces used up, under each painting

        // The gear page: the hero stands on the left wearing the gear, two pieces on either side of them; the right-hand panel holds
        // the piece being looked at (picture, numbers, its buttons) over the bag, a grid of pictures.
        public struct GearRects { public Box Header, Stage, Hero, Line, Panel, Inner, Picture, Name, Text, Bag, Best, Junk; public Box[] Slots, Buttons; }
        public const float GearLabelH = 17, GearTileMin = 62, GearTileGap = 7;
        public static GearRects Gear(Box area, float tap)
        {
            var g = new GearRects();
            float pw = Math.Min(580, Math.Max(340, area.W * 0.53f));
            g.Panel = new Box(area.XMax - pw - 8, area.Y + 7, pw, area.H - 14);
            g.Stage = new Box(area.X, area.Y, area.W - pw - 8, area.H);
            g.Header = new Box(g.Stage.X + Pad, area.Y + 8, g.Stage.W - Pad - 12, tap);   // 12: the panel's painted frame stands out of its rect
            float bw = Math.Min(184, (g.Header.W - 8) / 2), mid = g.Header.CenterX, by = g.Stage.YMax - 7 - tap;
            g.Best = new Box(mid - 4 - bw, by, bw, tap); g.Junk = new Box(mid + 4, by, bw, tap);
            float top = g.Header.YMax + 8, room = by - 6 - top;
            float s = Math.Max(48, Math.Min(96, Math.Min(g.Header.W * 0.235f, room / 2 - GearLabelH - 6))), step = room / 2;
            g.Slots = new Box[4];
            for (int i = 0; i < 4; i++)
                g.Slots[i] = new Box(i % 2 == 0 ? g.Header.X : g.Header.XMax - s, top + (i / 2) * step + (step - s - GearLabelH) / 2, s, s);
            float hx = g.Slots[0].XMax + 6;
            g.Line = new Box(hx, by - 26, g.Slots[1].X - 6 - hx, 20);
            g.Hero = new Box(hx, top, g.Line.W, g.Line.Y - 4 - top);
            const float m = 12;
            g.Inner = new Box(g.Panel.X + m, g.Panel.Y + m, pw - 2 * m, g.Panel.H - 2 * m);
            var n = g.Inner; float pic = Math.Min(108, n.W * 0.26f);
            g.Picture = new Box(n.X, n.Y, pic, pic);
            g.Name = new Box(g.Picture.XMax + 12, n.Y, n.XMax - g.Picture.XMax - 12, 24);
            g.Text = new Box(g.Name.X, g.Name.YMax + 2, g.Name.W, pic - 26);
            // Equip, Upgrade, Lock, Sell: always in the same places, so nothing slides under a finger.
            float[] share = { 0.31f, 0.29f, 0.2f, 0.2f }; float x = n.X, w = n.W - 3 * 6;
            g.Buttons = new Box[4];
            for (int i = 0; i < 4; i++) { g.Buttons[i] = new Box(x, g.Picture.YMax + 6, w * share[i], tap); x += w * share[i] + 6; }
            float y = g.Buttons[0].YMax + 10;
            g.Bag = new Box(n.X, y, n.W, g.Panel.YMax - 6 - y);
            return g;
        }
        public static int GearTiles(float w) => Math.Max(3, (int)((w + GearTileGap) / (GearTileMin + GearTileGap)));
        public static Box GearTile(float w, int i)
        {
            int n = GearTiles(w); float s = (w - (n - 1) * GearTileGap) / n;
            return new Box(i % n * (s + GearTileGap), i / n * (s + GearTileGap), s, s);
        }

        // ---------- team setup ----------
        // The team stands on the left in the 3D scene with the foes' faces over it and a plate at each hero's feet; the roster is
        // a grid of faces on the right, with Battle under it.
        public struct TeamPageRects { public Box Back, Title, Stage, Foes, Heroes, Plates, Panel, Sort, Grid, Go; public Box[] Tools, Filters; }
        public const float FoesH = 62, PlateH = 36, FoeMinW = 54, PrepToolW = 112, RosterMin = 60, RosterGap = 6, RosterLabelH = 29;
        public static TeamPageRects TeamPage(Box area, float tap, int waves = 1, int foes = 4)
        {
            var p = new TeamPageRects { Tools = new Box[3], Filters = new Box[6] };
            const float pad = 12, m = 10;
            float x0 = area.X + pad, w = area.W - 2 * pad, hy = area.Y + 8, tw = w * 0.14f < PrepToolW ? 78 : Math.Min(122, w * 0.14f);
            p.Back = new Box(x0, hy, Math.Max(UiLayout.BackW, tap), tap);
            for (int i = 0; i < 3; i++) p.Tools[i] = new Box(area.XMax - pad - (3 - i) * tw - (2 - i) * 6, hy, tw, tap);
            p.Title = new Box(p.Back.XMax + 14, hy, p.Tools[0].X - 10 - p.Back.XMax - 14, tap);
            float y0 = hy + tap + 8, bh = area.YMax - 8 - y0, sortW = 74;
            bool narrow = w < 6 * tap + sortW + 2 * m + Gap + 440;   // the team keeps its room: sorting moves down beside Battle
            bool tight = narrow && w - 6 * tap - 2 * m - Gap < 270; int all = tight ? 0 : 1;   // large buttons on a small tablet: no "All" (a second tap on an element clears it)
            float pw = narrow ? (5 + all) * tap + 2 * m : Math.Max(6 * tap + sortW + 2 * m, Math.Min(470, w * 0.41f));
            p.Panel = new Box(area.XMax - pad - pw, y0, pw, bh);
            p.Stage = new Box(x0, y0, p.Panel.X - Gap - x0, bh);
            bool stack = waves > 1 && (p.Stage.W - 58 - 38 * waves) / foes < FoeMinW && bh - FoesH * waves - PlateH > 130;   // no room for the names in one line
            p.Foes = new Box(x0, y0, p.Stage.W, FoesH * (stack ? waves : 1));
            p.Plates = new Box(x0, p.Stage.YMax - PlateH, p.Stage.W, PlateH);
            float hy0 = p.Foes.YMax + (narrow ? 24 : 4);   // narrow: the team's power stands over them
            p.Heroes = new Box(x0, hy0, p.Stage.W, p.Plates.Y - 2 - hy0);
            for (int i = 0; i < 6; i++) p.Filters[i] = new Box(p.Panel.X + m + Math.Max(0, i - 1 + all) * tap, y0 + 4, i == 0 ? all * tap : tap, tap);
            p.Sort = new Box(p.Filters[5].XMax, y0 + 4, p.Panel.XMax - m - p.Filters[5].XMax, tap);
            float goH = Math.Max(50, tap);
            p.Go = new Box(p.Panel.X + m, p.Panel.YMax - 8 - goH, pw - 2 * m, goH);
            if (narrow) { p.Sort = new Box(p.Panel.X + m, p.Go.Y, sortW, goH); p.Go = new Box(p.Sort.XMax + 6, p.Go.Y, p.Panel.XMax - m - p.Sort.XMax - 6, goH); }
            float gy = p.Filters[0].YMax + 4;
            p.Grid = new Box(p.Panel.X + m, gy, pw - 2 * m, p.Go.Y - 6 - gy);
            return p;
        }
        public static Box RosterTile(float w, int i)
        {
            int n = Math.Max(3, (int)((w + RosterGap) / (RosterMin + RosterGap))); float s = (w - (n - 1) * RosterGap) / n, h = Math.Min(s, 60) + RosterLabelH;
            return new Box(i % n * (s + RosterGap), i / n * (h + RosterGap), s, h);
        }

        // ---------- reward lists (Quests, Achievements) ----------
        // Two columns when each keeps a readable row, else one.
        public const float RewardRowMinW = 300;
        public static Box[] Columns(float width, float maxW = 1080, float gap = 12)
        {
            float w = Math.Min(width - 2 * Pad, maxW), x = (width - w) / 2;
            if ((w - gap) / 2 < RewardRowMinW) return new[] { new Box(x, 0, w, 0) };
            float cw = (w - gap) / 2;
            return new[] { new Box(x, 0, cw, 0), new Box(x + cw + gap, 0, cw, 0) };
        }

        // ---------- News ----------
        // One gold frame around two columns: release notes (the wider one) and what is coming next, a thin rule between them.
        // Portrait stacks them, notes below. Frame is the page's card; Split fills its content rect (UiLayout.FrameContent).
        public const float NewsEdge = 12, NewsGap = 36, NewsNotesMinW = 290, NewsNextMinW = 210;
        public static Box NewsFrame(Box area)
        {
            float w = Math.Min(area.W - 2 * (Pad + 4), 1120);
            return new Box(area.X + (area.W - w) / 2, area.Y + NewsEdge, w, area.H - 2 * NewsEdge);
        }
        public static (Box Notes, Box Next) NewsSplit(Box c)
        {
            if (c.W < c.H) { float nh = (float)Math.Round((c.H - NewsGap) * 0.42f); return (new Box(c.X, c.Y + nh + NewsGap, c.W, c.H - nh - NewsGap), new Box(c.X, c.Y, c.W, nh)); }
            float left = (float)Math.Round((c.W - NewsGap) * 0.58f);
            return (new Box(c.X, c.Y, left, c.H), new Box(c.X + left + NewsGap, c.Y, c.W - NewsGap - left, c.H));
        }

        // ---------- Trials ----------
        // Three picture cards under the ribbon and the footer line.
        public struct TrialsRects { public Box Title, Foot; public Box[] Cards; }
        public static TrialsRects Trials(Box area)
        {
            var t = new TrialsRects { Cards = new Box[3] };
            float w = Math.Min(area.W - 2 * Pad, 960), x = area.X + (area.W - w) / 2, gap = 14, cw = (w - 2 * gap) / 3;
            t.Title = new Box(area.CenterX - 130, area.Y + 10, 260, 30);
            t.Foot = new Box(x, area.YMax - 32, w, 26);
            float top = area.Y + 50;
            for (int i = 0; i < 3; i++) t.Cards[i] = new Box(x + i * (cw + gap), top, cw, t.Foot.Y - 8 - top);
            return t;
        }

        // ---------- picture cropping ----------
        // The part of a picture (in 0-1 texture coordinates, v up) that fills a rect of the given shape without stretching: `share`
        // of the picture's height (or less, when the rect is too wide for that), centred on (cx, cy from the top), kept inside it.
        public static Box Crop(float rectW, float rectH, float texW, float texH, float cx, float cy, float share = 1)
        {
            if (rectW <= 0 || rectH <= 0 || texW <= 0 || texH <= 0) return new Box(0, 0, 1, 1);
            float h = Math.Min(1, share), w = h * texH * rectW / rectH / texW;
            if (w > 1) { h /= w; w = 1; }
            float x = Math.Max(0, Math.Min(1 - w, cx - w / 2)), top = Math.Max(0, Math.Min(1 - h, cy - h / 2));
            return new Box(x, 1 - top - h, w, h);
        }
    }
}
