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
        List<string> tools = new(), grid = new(), summon = new(), titan = new(), hero = new(), lists = new(), trials = new(), more = new(), seals = new();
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

            // The Titan's page: it stands on the left; today, its moves, their words, the rewards and the way in beside it.
            foreach (float tt in new[] { Tap, 63f })
            {
                var P = MenuLayout.TitanPage(area, tt); string tn = $"{s.Name} tap {tt:0}";
                Clear(titan, tn, area, ("header", P.Header), ("titan", P.Hero), ("hint", P.Line), ("panel", P.Panel));
                Clear(titan, tn + " panel", P.Panel, new[] { ("today", P.Today), ("tries", P.Tries), ("info", P.Info), ("words", P.Text), ("rewards", P.Track), ("reward", P.Drop), ("team", P.Go), ("practice", P.Second) }.Concat(P.Moves.Select((b, i) => ("move " + i, b))).ToArray());
                if (P.Hero.H < 130 || P.Text.H < 34 || P.Today.W < 150 || P.Moves[0].W < 96 || P.Second.W < 110 || P.Track.W / 6 < 44) titan.Add($"{tn}: titan {P.Hero.H:0}, words {P.Text.H:0}, today {P.Today.W:0}, move {P.Moves[0].W:0}, practice {P.Second.W:0}");
            }

            // The hero page: the gear page's stage, and everything about the hero in one panel; large tap targets too.
            foreach (float gt in new[] { Tap, 63f })
            {
                var H = MenuLayout.Hero(area, gt); string hn = $"{s.Name} hero tap {gt:0}"; var gp = MenuLayout.Gear(area, gt);
                Clear(hero, hn, area, new[] { ("header", H.Header), ("hero", H.Hero), ("hint", H.Line), ("panel", H.Panel) }.Concat(H.Tools.Select((b, i) => ("tool " + i, b))).Concat(H.Slots.Select((b, i) => ("slot " + i, new Box(b.X, b.Y, b.W, b.H + MenuLayout.GearLabelH)))).ToArray());
                Clear(hero, hn + " panel", H.Panel, ("tag", H.Tag), ("level", H.Level), ("bar", H.Bar), ("train", H.TrainOne), ("train to", H.TrainAll), ("stats", H.Stats), ("skills", H.Text));
                if (H.Level.W < 95 || H.TrainOne.W < 100 || H.Text.H < 100 || H.Tools[0].W < 82) hero.Add($"{hn}: level {H.Level.W:0}, train {H.TrainOne.W:0}, skills {H.Text.H:0}, tool {H.Tools[0].W:0}");
                if (!H.Slots.SequenceEqual(gp.Slots) || !H.Hero.Equals(gp.Hero)) hero.Add($"{hn}: the hero moves between their page and the gear page");
            }

            // The gear page: the hero between their four pieces, the panel with its picture, words, buttons and bag; large tap targets too.
            foreach (float gt in new[] { Tap, 63f })
            {
                var E = MenuLayout.Gear(area, gt); string gn = $"{s.Name} gear tap {gt:0}";
                Clear(hero, gn, area, new[] { ("header", E.Header), ("hero", E.Hero), ("power", E.Line), ("panel", E.Panel), ("auto", E.Best), ("sell all", E.Junk) }.Concat(E.Slots.Select((b, i) => ("slot " + i, new Box(b.X, b.Y, b.W, b.H + MenuLayout.GearLabelH)))).ToArray());
                Clear(hero, gn + " panel", E.Panel, new[] { ("picture", E.Picture), ("name", E.Name), ("words", E.Text), ("bag", E.Bag) }.Concat(E.Buttons.Select((b, i) => ("button " + i, b))).ToArray());
                if (E.Slots[0].W < 48 || E.Hero.W < 110 || E.Hero.H < 130 || E.Bag.H < MenuLayout.GearTileMin || E.Buttons.Any(b => b.W < 58 || b.H < gt)) hero.Add($"{gn}: slot {E.Slots[0].W:0}, hero {E.Hero.W:0}x{E.Hero.H:0}, bag {E.Bag.H:0}, buttons {E.Buttons.Min(b => b.W):0}");
                for (int i = 0; i < 30; i++) { var t = MenuLayout.GearTile(E.Bag.W, i); if (t.W < 44 || t.X < 0 || t.XMax > E.Bag.W + 0.01f || (i > 0 && t.Overlaps(MenuLayout.GearTile(E.Bag.W, i - 1)))) { hero.Add($"{gn}: tile {i} {t}"); break; } }
            }

            // Team setup: four heroes under their foes' faces, the roster beside them with Battle under it.
            foreach (float gt in new[] { Tap, 63f }) foreach (int fw in new[] { 1, 2 })
            {
                var TP = MenuLayout.TeamPage(area, gt, fw, 3 * fw); string pn = $"{s.Name} team setup tap {gt:0}, {fw} waves";
                Clear(hero, pn, area, new[] { ("back", TP.Back), ("title", TP.Title), ("foes", TP.Foes), ("heroes", TP.Heroes), ("plates", TP.Plates), ("panel", TP.Panel) }.Concat(TP.Tools.Select((b, i) => ("tool " + i, b))).ToArray());
                Clear(hero, pn + " panel", TP.Panel, new[] { ("sort", TP.Sort), ("roster", TP.Grid), ("battle", TP.Go) }.Concat(TP.Filters.Where(b => b.W >= 1).Select((b, i) => ("filter " + i, b))).ToArray());
                if (TP.Title.W < 150 || TP.Tools[0].W < 76 || TP.Heroes.W < 270 || TP.Heroes.H < 110 || TP.Grid.H < MenuLayout.RosterTile(TP.Grid.W, 0).H || TP.Sort.W < 70 || TP.Filters.Skip(TP.Filters[0].W < 1 ? 1 : 0).Any(b => b.W < gt || b.H < gt) || TP.Go.H < gt)
                    hero.Add($"{pn}: title {TP.Title.W:0}, tool {TP.Tools[0].W:0}, heroes {TP.Heroes.W:0}x{TP.Heroes.H:0}, roster {TP.Grid.H:0}, sort {TP.Sort.W:0}");
                for (int i = 0; i < 40; i++) { var t = MenuLayout.RosterTile(TP.Grid.W, i); if (t.W < 44 || t.H < 48 || t.X < 0 || t.XMax > TP.Grid.W + 0.01f || (i > 0 && t.Overlaps(MenuLayout.RosterTile(TP.Grid.W, i - 1)))) { hero.Add($"{pn}: face {i} {t}"); break; } }
            }

            var L = MenuLayout.Columns(w);
            if (L.Any(c => c.W < MenuLayout.RewardRowMinW || c.X < 0 || c.XMax > w) || (L.Length == 2 && L[0].XMax > L[1].X)) lists.Add($"{s.Name}: {L.Length} columns of {L[0].W:0}");

            var nf = MenuLayout.NewsFrame(area); var nc = new Box(nf.X + 26, nf.Y + 14, nf.W - 52, nf.H - 28); var (notes, next) = MenuLayout.NewsSplit(nc);   // about what the gold frame leaves
            Clear(more, s.Name + " news frame", area, ("frame", nf)); Clear(more, s.Name + " news", nc, ("what's new", notes), ("coming next", next));
            if (notes.W < MenuLayout.NewsNotesMinW || next.W < MenuLayout.NewsNextMinW || notes.H < 280) more.Add($"{s.Name}: news {notes.W:0} and {next.W:0} wide, {notes.H:0} high");

            var R = MenuLayout.Trials(area);
            Clear(trials, s.Name, area, new[] { ("ribbon", R.Title), ("footer", R.Foot) }.Concat(R.Cards.Select((b, i) => ("card " + i, b))).ToArray());

            // Market, Events, Dungeons, Arena.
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
            foreach (bool claim in new[] { false, true })
            {
            var AR = MenuLayout.ArenaPage(area, Tap, 3, claim);
            Clear(more, s.Name + " arena", area, new[] { ("header", AR.Header), ("line", AR.Line), ("new rivals", AR.Fresh), ("rank", AR.Rank) }.Concat(AR.Rivals.Select((b, i) => ("rival " + i, b))).ToArray());
            Clear(more, s.Name + " arena rank", AR.Rank, ("crest", AR.Crest), ("tier", AR.Name), ("next", AR.Next), ("fights", AR.Tries), ("week", AR.Week), ("goal", AR.Goal), ("reward", AR.Reward));
            if (AR.Rivals[0].W < 112 || AR.Rivals[0].H < 170 || AR.Crest.W < 64 || AR.Header.W < 190) more.Add($"{s.Name}: arena rival {AR.Rivals[0].W:0}x{AR.Rivals[0].H:0}, crest {AR.Crest.W:0}, header {AR.Header.W:0}");
            }
            for (int used = 1; used <= 5; used++)
                foreach (bool second in new[] { false, true })
                {
                    var RU = MenuLayout.RankUp(area, Tap, used, second);
                    Clear(more, $"{s.Name} rank up {used}", area, new[] { ("header", RU.Header), ("stars", RU.Stars), ("hero", RU.Hero), ("panel", RU.Panel) }.Concat(RU.Tools.Select((b, i) => ("tool " + i, b))).ToArray());
                    Clear(more, $"{s.Name} rank up panel {used}", RU.Panel, new[] { ("title", RU.Title), ("stats", RU.Stats), ("label", RU.Label), ("note", RU.Note), ("go", RU.Go) }
                        .Concat(second ? new[] { ("second", RU.Second) } : new (string, Box)[0]).Concat(RU.Faces.Select((b, i) => ("face " + i, new Box(b.X, b.Y, b.W, b.H + MenuLayout.RankWordsH)))).ToArray());
                    if (RU.Faces[0].W < 40 || RU.Hero.H < 110) more.Add($"{s.Name}: rank up face {RU.Faces[0].W:0}, hero {RU.Hero.H:0}");
                }
            // Quests (4 a day, 7 a week, 6 a month), Achievements and Renown: every medallion clear of the next one and big enough to tap.
            foreach (float st in new[] { Tap, 63f })
            {
                string at = $"{s.Name} tap {st:0}";
                foreach (int quests in new[] { 4, 7, 6 })
                {
                    var Q = MenuLayout.Seals(area, st, 3, quests);
                    Clear(seals, $"{at} {quests} quests", area, new[] { ("header", Q.Header), ("note", Q.Note), ("seal", Q.Seal), ("name", Q.Name), ("prize", Q.Prize) }.Concat(Q.Tabs.Select((b, i) => ("tab " + i, b))).Concat(Q.Nodes.Select((b, i) => ("quest " + i, b))).ToArray());
                    for (int i = 0; i < quests; i++) Clear(seals, $"{at} quest {i} of {quests}", Q.Nodes[i], ("medal", Q.Medals[i]), ("words", Q.Words[i]));
                    if (Q.Nodes.Any(b => b.H < 44) || Q.Medals.Any(b => b.W < 36) || Q.Words.Any(b => b.W < 104 || b.H < 40) || Q.Seal.W < 90 || Q.Tabs.Any(b => b.W < 96) || Q.Header.W < 220)
                        seals.Add($"{at} {quests} quests: row {Q.Nodes.Min(b => b.H):0}, medal {Q.Medals[0].W:0}, words {Q.Words.Min(b => b.W):0}x{Q.Words[0].H:0}, seal {Q.Seal.W:0}, tab {Q.Tabs[0].W:0}, header {Q.Header.W:0}");
                }
                var A = MenuLayout.Medals(area, st, Game.Achievements.Length); float label = A.Cell >= MenuLayout.MedalNameMinW ? MenuLayout.MedalNameH : 0;
                Clear(seals, at + " medals", area, new[] { ("header", A.Header), ("note", A.Note), ("plate", A.Plate) }.Concat(A.Medals.Select((b, i) => ("medal " + i, new Box(b.X, b.Y, b.W, b.H + label)))).ToArray());
                Clear(seals, at + " medal plate", A.Plate, ("medal", A.Big), ("words", A.Words), ("reward", A.Prize), ("claim", A.Go));
                if (A.Medals[0].W < 34 || A.Medals[0].H + label < 44 || A.Words.W < 150 || A.Prize.W < 80 || A.Go.W < 96) seals.Add($"{at}: medal {A.Medals[0].W:0}, words {A.Words.W:0}, reward {A.Prize.W:0}, claim {A.Go.W:0}");
                var RR = MenuLayout.RenownRoad(area, st, 8);
                Clear(seals, at + " renown", area, new[] { ("header", RR.Header), ("note", RR.Note), ("crest", RR.Crest), ("level", RR.Level), ("back", RR.Back), ("next", RR.Next), ("ways", RR.Ways) }.Concat(RR.Stops.Select((b, i) => ("stop " + i, new Box(b.X, b.Y, b.W, b.H + MenuLayout.StopWordsH)))).ToArray());
                Clear(seals, at + " renown ways", RR.Ways, RR.Way.Select((b, i) => ("way " + i, b)).ToArray());
                if (RR.Stops[0].W < 44 || RR.Step < 88 || RR.Crest.W < 100 || RR.Way[0].W < 140) seals.Add($"{at}: renown stop {RR.Stops[0].W:0}, step {RR.Step:0}, crest {RR.Crest.W:0}, way {RR.Way[0].W:0}");
                // The Hunt: the poster beside seven steps and twelve stops. The Orchard: ten fruits, each with its number plate at its foot.
                var HU = MenuLayout.HuntPage(area, st);
                Clear(seals, at + " hunt", area, ("header", HU.Header), ("hero", HU.Hero), ("panel", HU.Panel));
                Clear(seals, at + " hunt panel", HU.Panel, ("hook", HU.Hook), ("info", HU.Info), ("upper", HU.Upper), ("lower", HU.Lower), ("go", HU.Go));
                if (HU.Upper.H < MenuLayout.HuntRowMinH || HU.Hero.H < 150 || HU.Upper.W / Hunts.Track.Length < 26) seals.Add($"{at}: hunt row {HU.Upper.W:0}x{HU.Upper.H:0}, hero {HU.Hero.H:0}");
                var RK = MenuLayout.RankAllPage(area, st);
                Clear(seals, at + " rank all", area, ("header", RK.Header), ("rank", RK.Modes[0]), ("train", RK.Modes[1]), ("side", RK.Side), ("stage", RK.Stage), ("plate", RK.Plate));
                Clear(seals, at + " rank all side", RK.Side, RK.Stars.Select((b, i) => ("star " + i, b)).Concat(new[] { ("team", new Box(RK.Side.X, RK.Side.YMax - 2 * st, RK.Side.W, 2 * st)) }).ToArray());
                Clear(seals, at + " rank all gold", RK.Side, RK.Marks.Select((b, i) => ("gold " + i, b)).ToArray());
                Clear(seals, at + " rank all stage", RK.Stage, RK.Cards.Select((b, i) => ("card " + i, b)).ToArray()); Clear(seals, at + " rank all plate", RK.Plate, ("words", RK.Words), ("go", RK.Go));
                if (RK.Cards.Length < 3 || RK.Cards[0].H < 130 || RK.Stars[0].H < 36 || RK.Words.W < 150 || RK.Header.W < 220) seals.Add($"{at}: rank all {RK.Cards.Length} cards {RK.Cards[0].W:0}x{RK.Cards[0].H:0}, star {RK.Stars[0].H:0}, words {RK.Words.W:0}, header {RK.Header.W:0}");
                var OR = MenuLayout.OrchardPage(area, st);
                Clear(seals, at + " orchard", area, new[] { ("header", OR.Header), ("info", OR.Info), ("poster", OR.Poster), ("count", OR.Count), ("back", OR.Prev), ("grove", OR.Grove), ("next", OR.Next), ("plate", OR.Plate) }
                    .Concat(OR.Seeds.Select((b, i) => ("fruit " + i, new Box(b.X, b.Y, b.W, b.H + 7)))).ToArray());
                Clear(seals, at + " orchard plate", OR.Plate, ("words", OR.Words), ("fight", OR.Go));
                if (OR.Seeds[0].W < 36 || OR.Poster.W < 90 || OR.Words.W < 200 || OR.Grove.W < 110 || OR.Grove.H < 34 || OR.Count.W < 140) seals.Add($"{at}: orchard fruit {OR.Seeds[0].W:0}, poster {OR.Poster.W:0}, words {OR.Words.W:0}, grove {OR.Grove.W:0}x{OR.Grove.H:0}, count {OR.Count.W:0}");
            }
            foreach (int sets in new[] { 0, 5 })
            {
                var D = MenuLayout.Dungeon(area, Tap, 3, sets); var stops = Enumerable.Range(0, 10).Select(i => MenuLayout.DungeonStop(D, i, 10, i % 5 == 4)).ToArray();
                Clear(more, $"{s.Name} dungeon {sets}", area, new[] { ("header", D.Header), ("runs", D.Runs), ("line", D.Line), ("road", D.Road), ("plate", D.Plate) }.Concat(sets > 0 ? new[] { ("sets", D.Sets) } : new (string, Box)[0]).Concat(D.Doors.Select((b, i) => ("door " + i, b))).ToArray());
                Clear(more, s.Name + " dungeon stairs", D.Road, stops.Select((b, i) => ("floor " + i, new Box(b.X, b.Y, b.W, b.H + MenuLayout.FloorLabelH))).ToArray());
                Clear(more, s.Name + " dungeon plate", D.Plate, ("label", D.Label), ("foes", D.Enemies), ("drops", D.Drops), ("go", D.Go));
                if (D.Stop < 32 || D.Doors[0].W < 105 || D.Enemies.W < 100 || D.Line.W < 150) more.Add($"{s.Name}: dungeon stop {D.Stop:0}, door {D.Doors[0].W:0}, foes {D.Enemies.W:0}, line {D.Line.W:0}");
            }
        }
        string First(List<string> l) => l.Count > 0 ? "; first: " + l[0] : "";
        int n = shapes.Count;
        check(tools.Count == 0, $"menu layout: the Heroes toolbar fits all {n} shapes with 48-unit tools{First(tools)}");
        check(grid.Count == 0, $"menu layout: hero cards fill the width in even rows at all {n} shapes and only rows on screen are drawn{First(grid)}");
        check(summon.Count == 0, $"menu layout: Summon fits one page, three shard cards and the exchange, at all {n} shapes{First(summon)}");
        check(titan.Count == 0, $"menu layout: the Titan's page fits all {n} shapes{First(titan)}");
        check(hero.Count == 0, $"menu layout: the hero page keeps the hero clear of every pane at all {n} shapes{First(hero)}");
        check(lists.Count == 0, $"menu layout: Quests and Achievements rows stay readable at all {n} shapes{First(lists)}");
        check(trials.Count == 0, $"menu layout: Trials' three cards fit all {n} shapes{First(trials)}");

        check(seals.Count == 0, $"menu layout: the quest seal, the wall of medals, the Renown road, the Hunt, Rank Up All and the Orchard fit all {n} shapes{First(seals)}");
        check(more.Count == 0, $"menu layout: News, Market, Events, Dungeons, Arena and Rank Up fit all {n} shapes{First(more)}");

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
