// The full-width menu pages (Core/MenuLayout.cs) at every landscape display shape: nothing overlaps, nothing leaves its page,
// tap targets keep their size and cards stay wide enough to read.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class MenuLayoutTests
{
    const float TopBar = 44, Nav = 64, Tap = 48;

    static void Clear(List<string> bad, string where, Box page, params (string n, Box b)[] parts)
    {
        foreach (var (n, b) in parts)
            if (b.W <= 0 || b.H <= 0 || !b.Inside(page)) bad.Add($"{where}: {n} leaves its page or is empty ({b.X:0},{b.Y:0} {b.W:0}x{b.H:0})");
        for (int i = 0; i < parts.Length; i++)
            for (int k = i + 1; k < parts.Length; k++)
                if (parts[i].b.Overlaps(parts[k].b)) bad.Add($"{where}: {parts[i].n} on {parts[k].n}");
    }

    public static void Run(Action<bool, string> check)
    {
        List<string> tools = new(), grid = new(), summon = new(), titan = new(), hero = new(), lists = new(), trials = new(), more = new();
        var shapes = DisplayShapes.Matrix.Where(s => s.Landscape).ToList();
        foreach (var s in shapes)
        {
            float w = s.UnitsW, h = s.UnitsH - TopBar - Nav; var area = new Box(0, TopBar, w, h); var page = new Box(0, 0, w, h);

            var T = MenuLayout.Tools(w, Tap);
            Clear(tools, s.Name, new Box(0, 0, w, T.Height), new[] { ("tabs", T.Tabs), ("release", T.Release), ("rank up", T.RankUp) }.Concat(T.Sorts.Select((b, i) => ("sort " + i, b))).ToArray());
            if (T.Sorts.Concat(new[] { T.Release, T.RankUp }).Any(b => b.H < Tap || b.W < 88) || T.Tabs.W < 240) tools.Add($"{s.Name}: a tool is too small to tap or read");

            var g = MenuLayout.Cards(w);
            Clear(grid, s.Name, new Box(0, 0, w, g.Height(3 * g.Cols)), Enumerable.Range(0, 3 * g.Cols).Select(i => ("card " + i, g.Cell(i, 0))).ToArray());
            if (g.CardW < MenuLayout.HeroCardMinW || h - T.Height < g.CardH) grid.Add($"{s.Name}: under one row of {g.CardW:0}x{g.CardH:0} cards is visible");
            int seen = Enumerable.Range(0, 200).Count(i => MenuLayout.Visible(g.Cell(i, 0), 500, h - T.Height));
            if (seen == 0 || seen > g.Cols * ((int)((h - T.Height) / g.CardH) + 3)) grid.Add($"{s.Name}: draws {seen} of 200 cards");

            var S = MenuLayout.Summon(w, h);
            Clear(summon, s.Name, new Box(0, 0, w, S.ContentH), new[] { ("ribbon", S.Title), ("note", S.Note), ("exchange", S.Exchange) }.Concat(S.Cards.Select((b, i) => ("card " + i, b))).ToArray());
            if (S.ContentH > h + 0.5f) summon.Add($"{s.Name}: Summon scrolls ({S.ContentH:0} of {h:0})");
            var inner = new Box(S.Cards[0].X + 8, S.Cards[0].Y + 8, S.Cards[0].W - 16, S.Cards[0].H - 16);
            var C = MenuLayout.ShardCard(inner);
            Clear(summon, s.Name + " card", inner, ("icon", C.Icon), ("name", C.Name), ("owned", C.Owned), ("rates", C.Rates), ("pity", C.Pity), ("one", C.One), ("ten", C.Ten));
            if (C.One.H < 44 || C.One.W < 64) summon.Add($"{s.Name}: summon buttons {C.One.W:0}x{C.One.H:0}");

            var P = MenuLayout.Titan(area, Tap);
            Clear(titan, s.Name, area, ("header", P.Header), ("left", P.Left), ("right", P.Right));
            if (P.Left.W < 260 || P.Right.W < 320) titan.Add($"{s.Name}: panes {P.Left.W:0} and {P.Right.W:0}");

            var H = MenuLayout.Hero(area, Tap);
            var panes = new List<(string, Box)> { ("header", H.Header), ("right", H.Right), ("buttons", H.Buttons) };
            if (!H.OneColumn) panes.Add(("left", H.Left));
            if (!H.OneColumn) panes.Add(("line", H.Line));
            Clear(hero, s.Name, area, panes.ToArray());
            if (H.Stage.Overlaps(H.Right) || (!H.OneColumn && H.Stage.Overlaps(H.Left)) || !H.Buttons.Inside(H.Stage) || !H.Line.Inside(H.Stage)) hero.Add($"{s.Name}: the stage runs under a pane");
            if (H.Stage.W < 280 || H.Right.W < 300 || H.Buttons.Y - H.Line.YMax < 180) hero.Add($"{s.Name}: stage {H.Stage.W:0}x{H.Buttons.Y - H.Line.YMax:0}, pane {H.Right.W:0}");

            var L = MenuLayout.Columns(w);
            if (L.Any(c => c.W < MenuLayout.RewardRowMinW || c.X < 0 || c.XMax > w) || (L.Length == 2 && L[0].XMax > L[1].X)) lists.Add($"{s.Name}: {L.Length} columns of {L[0].W:0}");

            var nf = MenuLayout.NewsFrame(area); var nc = new Box(nf.X + 26, nf.Y + 14, nf.W - 52, nf.H - 28); var (notes, next) = MenuLayout.NewsSplit(nc);   // about what the gold frame leaves
            Clear(more, s.Name + " news frame", area, ("frame", nf)); Clear(more, s.Name + " news", nc, ("what's new", notes), ("coming next", next));
            if (notes.W < MenuLayout.NewsNotesMinW || next.W < MenuLayout.NewsNextMinW || notes.H < 280) more.Add($"{s.Name}: news {notes.W:0} and {next.W:0} wide, {notes.H:0} high");

            var R = MenuLayout.Trials(area);
            Clear(trials, s.Name, area, new[] { ("ribbon", R.Title), ("footer", R.Foot) }.Concat(R.Cards.Select((b, i) => ("card " + i, b))).ToArray());

            // Market, Events, Hunt, Dungeons, Arena.
            var M = MarketLayout.Wide(page, Tap);
            Clear(more, s.Name + " market", new Box(0, 0, w, M.ContentH), new[] { ("header", M.Header), ("timer", M.Timer), ("refresh", M.Refresh), ("note", M.Note) }.Concat(M.Cards.Select((b, i) => ("offer " + i, b))).ToArray());
            if (M.Cards.Any(c => c.W < MarketLayout.CardMinW) || M.Header.W < 220) more.Add($"{s.Name}: market card {M.Cards[0].W:0}, header {M.Header.W:0}");
            for (int count = 1; count <= 4; count++)
            {
                var E = EventsLayout.Wide(page, Tap, count);
                Clear(more, $"{s.Name} {count} events", new Box(0, 0, w, E.ContentH), new[] { ("header", E.Header), ("preview", E.Preview) }.Concat(E.Cards.Select((b, i) => ("event " + i, b))).ToArray());
                var (art, text) = EventsLayout.WideCard(new Box(E.Cards[0].X + 8, E.Cards[0].Y + 8, E.Cards[0].W - 16, E.Cards[0].H - 16));
                var (et, eh, ei, eg) = EventsLayout.Card(text, Tap);
                Clear(more, $"{s.Name} event card", E.Cards[0], ("art", art), ("title", et), ("hook", eh), ("info", ei), ("button", eg));
                if (text.W < 150 || eh.H < 45) more.Add($"{s.Name}: event text {text.W:0}x{eh.H:0}");
            }
            var HP = MenuLayout.TwoPanes(area, Tap, 0.46f); var U = HuntLayout.Wide(HP.Left.W, HP.Right.W, Tap);
            Clear(more, s.Name + " hunt left", new Box(0, 0, HP.Left.W, U.LeftH), new[] { ("banner", U.Banner), ("dates", U.Dates), ("action", U.Action), ("muster", U.MusterLabel), ("line", U.MusterLine) }.Concat(U.Muster.Select((b, i) => ("day " + i, b))).ToArray());
            Clear(more, s.Name + " hunt right", new Box(0, 0, HP.Right.W, U.ContentH), new[] { ("trail", U.TrailLabel), ("line", U.TrailLine), ("bar", U.Bar), ("objectives", U.ObjLabel), ("rules", U.Rules) }.Concat(U.Track.Select((b, i) => ("step " + i, b))).Concat(U.Objectives.Select((b, i) => ("goal " + i, b))).ToArray());
            if (U.Muster.Any(c => c.W < HuntLayout.CellMinW)) more.Add($"{s.Name}: Muster cells {U.Muster[0].W:0}");
            var D = MenuLayout.Dungeon(area, Tap);
            Clear(more, s.Name + " dungeon", area, ("header", D.Header), ("power", D.Power), ("tabs", D.Tabs), ("left", D.Left), ("right", D.Right));
            if (D.Tabs.H < 48 || D.Tabs.W < 330 || D.Left.H < 180) more.Add($"{s.Name}: dungeon tabs {D.Tabs.W:0}, list {D.Left.H:0}");
        }
        string First(List<string> l) => l.Count > 0 ? "; first: " + l[0] : "";
        int n = shapes.Count;
        check(tools.Count == 0, $"menu layout: the Heroes toolbar fits all {n} shapes with 48-unit tools{First(tools)}");
        check(grid.Count == 0, $"menu layout: hero cards fill the width in even rows at all {n} shapes and only rows on screen are drawn{First(grid)}");
        check(summon.Count == 0, $"menu layout: Summon fits one page, three shard cards and the exchange, at all {n} shapes{First(summon)}");
        check(titan.Count == 0, $"menu layout: the Titan's two panes fit all {n} shapes{First(titan)}");
        check(hero.Count == 0, $"menu layout: the hero page keeps the hero clear of every pane at all {n} shapes{First(hero)}");
        check(lists.Count == 0, $"menu layout: Quests and Achievements rows stay readable at all {n} shapes{First(lists)}");
        check(trials.Count == 0, $"menu layout: Trials' three cards fit all {n} shapes{First(trials)}");

        check(more.Count == 0, $"menu layout: News, Market, Events, Hunt and Dungeons fit all {n} shapes{First(more)}");

        var crops = new List<string>();
        foreach (var (rw, rh) in new[] { (100f, 300f), (300f, 300f), (900f, 120f), (1200f, 370f) })
            foreach (var (tw, th) in new[] { (2048f, 868f), (384f, 512f) })
                foreach (var c in new[] { 0f, 0.3f, 1f })
                {
                    var b = MenuLayout.Crop(rw, rh, tw, th, c, c, 0.8f);
                    if (!b.Inside(new Box(0, 0, 1, 1)) || Math.Abs(b.W * tw / (b.H * th) - rw / rh) > 0.02f * rw / rh) crops.Add($"{rw}x{rh} of {tw}x{th} at {c}");
                }
        check(crops.Count == 0, $"menu layout: a cropped picture stays inside its texture and is never stretched{First(crops)}");

        // The body face: both weights ship, and hold every character the game's own text draws.
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && !Directory.Exists(Path.Combine(dir, "Assets", "Sigilbound")); i++) dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar)) ?? dir;
        string fonts = Path.Combine(dir, "Assets", "Sigilbound", "Resources", "Fonts");
        foreach (var f in new[] { "SigilBody-Medium.ttf", "SigilBody-Bold.ttf" })
        {
            var path = Path.Combine(fonts, f); var missing = File.Exists(path) ? "★☆✦✓✕▶▲▼◆●→·×–—−…’“”éà0123456789".Where(ch => !Cmap(File.ReadAllBytes(path)).Contains(ch)).ToArray() : new[] { '?' };
            check(missing.Length == 0, $"body font: {f} draws the game's symbols{(missing.Length > 0 ? "; missing " + new string(missing) : "")}");
        }
    }

    // The characters of a TrueType font's format 4 cmap.
    static HashSet<char> Cmap(byte[] d)
    {
        int U16(int o) => d[o] << 8 | d[o + 1]; int U32(int o) => U16(o) << 16 | U16(o + 2);
        var set = new HashSet<char>(); int cmap = 0;
        for (int i = 0; i < U16(4); i++) if (System.Text.Encoding.ASCII.GetString(d, 12 + i * 16, 4) == "cmap") cmap = U32(12 + i * 16 + 8);
        for (int i = 0; i < U16(cmap + 2); i++)
        {
            int t = cmap + U32(cmap + 4 + i * 8 + 4); if (U16(t) != 4) continue;
            int seg = U16(t + 6) / 2;
            for (int k = 0; k < seg; k++)
            {
                int end = U16(t + 14 + k * 2), start = U16(t + 16 + (seg + k) * 2), delta = U16(t + 16 + (2 * seg + k) * 2), roAt = t + 16 + (3 * seg + k) * 2, ro = U16(roAt);
                for (int c = start; c <= end && c < 0xFFFF; c++) if ((ro == 0 ? (c + delta) & 0xFFFF : U16(roAt + ro + (c - start) * 2)) != 0) set.Add((char)c);
            }
        }
        return set;
    }
}
