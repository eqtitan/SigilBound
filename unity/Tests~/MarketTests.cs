// Retention stage R3 (docs/sigilbound/design/RETENTION.md section 4b): the Lantern Market. The table against the design, boards
// at 00:00 / 08:00 / 16:00 UTC that are the same after a reload, no duplicates, weights, buy once, the free then doubling gold
// refresh (reset daily), a clock set back, no paid path (decision D6), and the "market" save block.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class MarketTests
{
    public static void Run(Action<bool, string> check)
    {
        // ---- the table (RETENTION 4b) ----
        var o = Market.Offers;
        check(o.Length == 9 && o.Sum(x => x.Weight) == 101 && Market.Find("mystic").Gold == 75000 && Market.Find("tome").Gold == 80000 && Market.Find("radiant").Essence == 1000
              && Market.Find("epic").Essence == 150 && Market.Find("worn2").Give.Common == 2 && Market.Find("gear5").GearRarity == 5 && Market.Find("essence").Give.Essence == 40,
            "market: nine offers with RETENTION 4b's prices and weights (total weight 101)");
        check(o.All(x => (x.Gold > 0) != (x.Essence > 0)), "market: every price is gold or essence, never anything else (decision D6: no paid element)");
        var econ = File.Exists(Econ()) ? File.ReadAllText(Econ()) : "";
        check(o.All(x => econ.Contains($"id: '{x.Id}'") && econ.Contains($"w: {x.Weight},")), "market: retention-econ.mjs holds the same offers and weights");

        // ---- boards ----
        var t0 = new DateTime(2027, 3, 1, 7, 59, 0, DateTimeKind.Utc);
        check(Market.BoardKey(t0) == "2027-03-01T00" && Market.BoardKey(t0.AddMinutes(1)) == "2027-03-01T08" && Market.BoardKey(t0.AddHours(8.1)) == "2027-03-01T16"
              && Market.NextBoard(t0) == new DateTime(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc), "market: boards turn at 00:00, 08:00 and 16:00 UTC");
        check(Market.IsBoardKey("2027-03-01T08") && !Market.IsBoardKey("2027-03-01T07") && !Market.IsBoardKey("x") && !Market.IsBoardKey(null), "market: only real board keys are accepted");
        var b1 = Market.Roll("2027-03-01T08", 0);
        check(b1.Select(x => x.Id).SequenceEqual(Market.Roll("2027-03-01T08", 0).Select(x => x.Id)) && b1.Length == Market.Slots && b1.Distinct().Count() == Market.Slots,
            "market: a board is six different offers, the same every time for the same board and roll");
        check(!b1.Select(x => x.Id).SequenceEqual(Market.Roll("2027-03-01T08", 1).Select(x => x.Id)) || !b1.Select(x => x.Id).SequenceEqual(Market.Roll("2027-03-01T16", 0).Select(x => x.Id)),
            "market: a refresh or a new board rolls a different board");
        var seen = new Dictionary<string, int>(); int n = 3000;
        for (int i = 0; i < n; i++) foreach (var x in Market.Roll("2027-01-01T00", i)) seen[x.Id] = seen.TryGetValue(x.Id, out var c) ? c + 1 : 1;
        check(seen["worn2"] > seen["mystic"] && seen["mystic"] > seen["radiant"] && seen["rare"] > seen["epic"] && seen.Count == 9,
            $"market: common offers show up more than rare ones (Worn {seen["worn2"]}, Mystic {seen["mystic"]}, Radiant {seen["radiant"]} in {n} boards)");

        // ---- buying and refreshing ----
        var clock = new DateTime(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        var g = new Game(seed: 9) { Now = () => clock, Uptime = null };
        g.StartWith("ysolde");
        g.S.gold = 1_000_000; g.S.essence = 5000;
        var board = g.MarketBoard();
        int heroes0 = g.S.heroes.Count, gear0 = g.S.gear.Count, gold0 = g.S.gold;
        var bought = g.BuyOffer(0);
        check(bought != null && g.MarketBought(0) && !g.CanBuy(0) && g.BuyOffer(0) == null && g.S.gold == gold0 - board[0].Gold,
            $"market: an offer is bought once and its price is paid ({board[0].Id})");
        for (int i = 1; i < Market.Slots; i++) g.BuyOffer(i);
        int gearN = board.Count(x => x.Kind == MarketGive.Gear), heroN = board.Count(x => x.Kind == MarketGive.RareHero || x.Kind == MarketGive.EpicHero);
        check(g.S.gear.Count == gear0 + gearN && g.S.heroes.Count == heroes0 + heroN, "market: gear offers give gear and hero offers give a hero");
        var rich = new Game(seed: 10) { Now = () => clock, Uptime = null }; rich.StartWith("ysolde"); rich.S.gold = 0; rich.S.essence = 0;
        check(Enumerable.Range(0, Market.Slots).All(i => !rich.CanBuy(i) && rich.BuyOffer(i) == null), "market: nothing can be bought without the gold or essence");
        var ids0 = g.MarketBoard().Select(x => x.Id).ToList(); int goldR = g.S.gold;
        check(g.MarketFreeRefresh && g.MarketRefreshCost == 0 && g.RefreshMarket() && g.S.gold == goldR && !g.MarketBought(0), "market: the day's first refresh is free and clears what was bought");
        check(g.MarketRefreshCost == 10000 && g.RefreshMarket() && g.S.gold == goldR - 10000 && g.MarketRefreshCost == 20000 && g.RefreshMarket() && g.MarketRefreshCost == 40000,
            "market: then 10,000, 20,000, 40,000 gold");
        clock = clock.AddHours(8);
        check(g.MarketRefreshCost == 40000, "market: the gold price holds for the rest of the UTC day, across boards");
        clock = new DateTime(2027, 3, 2, 0, 30, 0, DateTimeKind.Utc);
        check(g.MarketFreeRefresh && g.MarketRefreshCost == 0, "market: the free refresh and the gold price reset the next UTC day");
        var poor = new Game(seed: 11) { Now = () => clock, Uptime = null }; poor.StartWith("ysolde"); poor.S.gold = 5000;
        poor.RefreshMarket();
        check(!poor.RefreshMarket() && poor.S.gold == 5000, "market: a gold refresh needs the gold");
        // A clock set back keeps the latest board.
        string latest = g.S.retention.market.board;
        clock = new DateTime(2027, 2, 20, 12, 0, 0, DateTimeKind.Utc);
        check(g.MarketBoard() != null && g.S.retention.market.board == latest, "market: a clock set back never brings an old board back");

        // ---- save ----
        clock = new DateTime(2027, 3, 2, 9, 0, 0, DateTimeKind.Utc);
        g.BuyOffer(2);
        var json = SaveCodec.ToJson(g.S); var back = SaveCodec.FromJson(json);
        var m0 = g.S.retention.market; var m1 = back.retention.market;
        check(m1 != null && m1.board == m0.board && m1.rolls == m0.rolls && m1.bought.SequenceEqual(m0.bought) && m1.freeUsed == m0.freeUsed && m1.paid == m0.paid,
            "market: the market block survives a save and load, so a reload shows the same board");
        check(SaveCodec.ToJson(SaveCodec.FromJson(json.Replace("\"paid\":", "\"zz\":1,\"paid\":"))).Contains("\"zz\":1"), "market: a field a newer build adds survives a save");
        var bad = SaveCodec.FromJson(json.Replace(m0.board, "garbage").Replace("\"bought\":[2]", "\"bought\":[99,-1,2]")).retention.market;
        check(bad.board == "" && bad.bought.SequenceEqual(new[] { 2 }), "market: malformed values read as safe ones");
        var fresh = new Game(seed: 12) { Now = () => clock, Uptime = null }; fresh.StartWith("ysolde");
        check(!SaveCodec.ToJson(fresh.S).Contains("\"market\""), "market: a save that never opened the market has no market block");

        // ---- the screen's layout at every display shape (the 390-unit menu column, top bar 44, nav 64) ----
        int badL = 0; string firstBad = null;
        double W(string txt, int px) => Accessibility.ApproxWidth(txt, px, false);
        string longName = Market.Offers.OrderByDescending(x => x.Item.Length).First().Item;
        foreach (var sh in DisplayShapes.Matrix)
        {
            var L = MarketLayout.Screen(new Box(0, 0, DisplayShapes.ColumnW, sh.UnitsH - 44 - 64), 48);
            var blocks = new List<Box> { L.Header, L.Timer, L.Refresh, L.Note }; blocks.AddRange(L.Cards);
            bool overlap = false;
            for (int i = 0; i < blocks.Count; i++) for (int j = i + 1; j < blocks.Count; j++) overlap |= blocks[i].Overlaps(blocks[j]);
            bool inside = blocks.All(x => x.X >= 0 && x.XMax <= DisplayShapes.ColumnW + 0.25f);
            var inner = UiLayout.FrameInner(L.Cards[0], new UiLayout.Border9(64, 64, 64, 64), UiLayout.CardFrameK);
            var (ib, nb, pb, bb) = MarketLayout.Card(inner, 48);
            bool sizes = L.Cards.All(c => c.W >= MarketLayout.CardMinW) && bb.H >= 48 && L.Refresh.H >= 48 && nb.H >= 32 && ib.Inside(inner) && bb.Inside(inner);
            bool text = W(longName, 13) <= nb.W * 2 && W("1,000 essence", 13) <= pb.W && W("Not enough essence", 11) <= bb.W - 12 && W("Refresh · 40,000 gold", 11) <= L.Refresh.W - 12
                        && W("New offers at 16:00 UTC", 12) * 1.1 <= L.Timer.W - 22 - 2 * HuntLayout.PlateInset && W("in 7h 59m", 12) <= L.Timer.W - 22 - 2 * HuntLayout.PlateInset && L.Timer.H >= 2 * 16
                        && W(Market.StoryLine, 12) <= (L.Note.W - 2 * HuntLayout.PlateInset) * 2 && W(Market.RulesLine, 12) <= (L.Note.W - 2 * HuntLayout.PlateInset) * 2 && L.Note.H >= 38 + 2 * 15;
            if (overlap || !inside || !sizes || !text) { badL++; firstBad ??= $"{sh.Name}: overlap={overlap} inside={inside} sizes={sizes} text={text}"; }
        }
        check(badL == 0, $"market layout: at all {DisplayShapes.Matrix.Length} shapes the six cards, refresh row and note don't overlap, Buy is 48 units and text fits inside the card frames{(firstBad != null ? "; first bad: " + firstBad : "")}");
    }

    static string Econ()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "docs", "sigilbound", "design", "retention-econ.mjs");
            if (File.Exists(p)) return p;
        }
        return "";
    }
}
