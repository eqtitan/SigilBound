// The Lantern Market (retention stage R3; RETENTION.md sections 4b and 6.5). Rules in Core/Market.cs, layout in
// Core/MarketLayout.cs (checked at every display shape in Tests~ MarketTests). Every state has an icon and a word: a bought
// offer shows a check and "Bought"; one you can't afford keeps its Buy button greyed with "Need gold" / "Need
// essence". Buys over 50,000 gold ask first. Prices are gold or essence only (decision D6: nothing is for sale).
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        Vector2 _marketScroll;

        void OpenMarket() { _marketScroll = Vector2.zero; Go(ScreenId.Market); }

        void DrawMarket(Rect area)
        {
            var page = Ui.ToBox(new Rect(0, 0, area.width, area.height));
            var L = Ui.Landscape ? MarketLayout.Wide(page, Ui.Tap) : MarketLayout.Screen(page, Ui.Tap);
            _marketScroll = Scroller.Begin(area, _marketScroll, L.ContentH);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), "Lantern Market")) GoBack();

            // When the next board comes, as a time and a countdown in words.
            var next = G.MarketNextBoard; var left = next - G.LoginNow;
            string cd = left.TotalHours >= 1 ? $"{(int)left.TotalHours}h {left.Minutes}m" : $"{Mathf.Max(1, left.Minutes)}m";
            Plate(Ui.ToRect(L.Timer)); // text on a dark plate, never straight on the 3D scene (Hunt build review)
            var tr = Inset(L.Timer);
            Icons.Draw(new Rect(tr.x, tr.center.y - 8, 16, 16), Icon.Clock, Palette.Gold);
            // Two lines beside the refresh button: the time, then the countdown in words.
            string t1 = $"New offers at {next:HH}:00 UTC", t2 = $"in {cd}";
            Ui.Text(new Rect(tr.x + 22, tr.y + 2, tr.width - 22, tr.height / 2 - 2), t1, Ui.FitSize(t1, tr.width - 22, 13, 10), Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(tr.x + 22, tr.y + tr.height / 2, tr.width - 22, tr.height / 2 - 2), t2, 12, Palette.Dim);
            int cost = G.MarketRefreshCost;
            string rl = cost == 0 ? "Free refresh" : $"Refresh · {cost / 1000}k gold"; // gold prices are whole thousands (10k, 20k, 40k ...)
            if (Ui.Button(Ui.ToRect(L.Refresh), rl, cost == 0 ? Ui.Kind.Primary : Ui.Kind.Secondary, Ui.FitSize(rl, Ui.ToRect(L.Refresh).width - 16, 13, 10), cost == 0 || G.S.gold >= cost))
            {
                if (G.RefreshMarket()) { Save(); Sound.I?.Play("coin"); Debug.Log($"SBMARKET refresh cost={cost} board={G.S.retention.market.board} roll={G.S.retention.market.rolls}"); }
            }

            var board = G.MarketBoard();
            for (int i = 0; i < Market.Slots; i++) MarketCard(Ui.ToRect(L.Cards[i]), board[i], i);

            // The story line above the rules (narrative lead, owner-approved 2026-12-05, story-lo1-text.md, verbatim).
            Plate(Ui.ToRect(L.Note));
            var note = Inset(L.Note); float sh = L.Note.H < MarketLayout.NoteH ? 20 : 34;   // one line each on the wide page
            Ui.Text(new Rect(note.x, note.y + 2, note.width, sh), Market.StoryLine, 12, Palette.Text, FontStyle.Italic, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(note.x, note.y + 4 + sh, note.width, note.height - 4 - sh), Market.RulesLine, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Scroller.End();
            if (L.ContentH > area.height + 1) ScrollFade(area, _marketScroll.y, L.ContentH);
        }

        void MarketCard(Rect r, MarketOffer o, int slot)
        {
            bool bought = G.MarketBought(slot);
            var inner = Ui.CardFrame(r, false, bought ? Palette.Line : Palette.Bronze);
            var (ib, nb, pb, bb) = MarketLayout.Card(Ui.ToBox(inner), Ui.Tap);
            var icon = Ui.ToRect(ib);
            switch (o.Kind)
            {
                // The owner's painted medallions like the shard icons (reviewer: flat vector glyphs read as placeholders), with
                // the rarity only as a ring around them (UI style guide: rarity on rims, never as a fill).
                case MarketGive.Gear: Medallion(icon, "helm", Icon.Helm, Palette.Rarity(o.GearRarity >= 5 ? Rarity.Legendary : Rarity.Epic)); break;
                case MarketGive.RareHero: Medallion(icon, "star", Icon.Star, Palette.Rarity(Rarity.Rare)); break;
                case MarketGive.EpicHero: Medallion(icon, "star", Icon.Star, Palette.Rarity(Rarity.Epic)); break;
                default:
                    var g = o.Give;
                    Icons.Currency(icon, g.Radiant > 0 ? Icons.Cur.RadiantShard : g.Mystic > 0 ? Icons.Cur.MysticShard : g.Tome > 0 ? Icons.Cur.Tome : g.Essence > 0 ? Icons.Cur.Essence : Icons.Cur.WornShard);
                    break;
            }
            Ui.Text(Ui.ToRect(nb), o.Item, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            var pr = Ui.ToRect(pb);
            Ui.Text(pr, Market.Price(o), 13, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            var br = Ui.ToRect(bb);
            if (bought) { Ui.Round(br, Ui.DisabledPlate, Palette.Line, 8); Icons.Draw(new Rect(br.center.x - 40, br.center.y - 7, 14, 14), Icon.Check, Palette.Good); Ui.Text(new Rect(br.center.x - 22, br.y, 70, br.height), Loc.T("market.bought", "Bought"), 13, Ui.DisabledText, FontStyle.Bold); return; }
            bool can = G.CanBuy(slot);
            string label = can ? "Buy" : o.Gold > 0 ? "Need gold" : "Need essence";
            if (!Ui.Button(br, label, Ui.Kind.Primary, Ui.FitSize(label, br.width - 12, 14, 11), can)) return;
            if (o.Gold > Market.ConfirmOver)
                InfoModal("Buy this?", 200, b =>
                {
                    Ui.Text(new Rect(b.x, b.y, b.width, 70), Loc.F("market.confirm", "{item} for {price}? You have {gold} gold.", ("item", o.Item), ("price", Market.Price(o)), ("gold", NumText.Full(G.S.gold))), 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                    if (ModalFooter(b, $"Buy for {Market.Price(o)}")) { CloseModal(); DoBuy(slot); }
                });
            else DoBuy(slot);
        }

        static void Medallion(Rect r, string painted, Icon fallback, Color rim)
        {
            // Drawn at the size the shard medallions read at (reviewer: these looked about 15% smaller).
            var m = new Rect(r.center.x - r.width * 0.58f, r.center.y - r.height * 0.58f, r.width * 1.16f, r.height * 1.16f);
            Ui.Round(new Rect(m.x - 2, m.y - 2, m.width + 4, m.height + 4), new Color(0, 0, 0, 0), rim, Mathf.RoundToInt(m.width / 2 + 2));
            if (!Icons.Painted(m, painted)) Icons.Draw(m, fallback, rim);
        }

        void DoBuy(int slot)
        {
            var res = G.BuyOffer(slot);
            if (res == null) { Toast(Loc.T("market.gone", "That offer isn't available any more.")); return; }
            Save(); Sound.I?.Play("coin");
            Debug.Log($"SBMARKET buy {res.Offer.Id} slot={slot}");
            if (res.Hero != null) Toast(Loc.F("market.hero", "{hero} joins you", ("hero", Hero(res.Hero.id).Name)));
            else if (res.Gear != null) Toast(Loc.F("market.gear", "New {rarity} gear", ("rarity", GearRarityNames[res.Gear.rarity])));
            else Toast(Loc.F("market.boughtitem", "Bought {item}", ("item", res.Offer.Item)));
        }
    }
}
