// Retention layer, stage R3 (docs/sigilbound/design/RETENTION.md section 4b, owner-approved 2026-12-01; decision D6: no paid
// element): the Lantern Market, a pedlar's stall and the game's first real gold sink.
// - 6 offers, a new board at 00:00, 08:00 and 16:00 UTC, plus one free refresh a day; more refreshes cost gold
//   (10,000, then 20,000, 40,000 ... reset daily). Each offer can be bought once. Prices are gold or essence only.
// - Each slot rolls one offer by weight with no duplicates on a board, seeded from the board's time and the refreshes taken,
//   so a reload shows the same board.
// - The clock is the login clock (Core/LoginGuard.cs), never earlier than the latest board this save has seen.
// Saved under the optional "retention" key: "market": { board, rolls, bought, freeDay, freeUsed, paidDay, paid } (SaveCodec).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public enum MarketGive { Reward, Gear, RareHero, EpicHero }

    public sealed class MarketOffer
    {
        public string Id, Item; public int Gold, Essence, Weight; public Reward Give = new Reward(); public MarketGive Kind; public int GearRarity;
    }

    [Serializable] public sealed class MarketSave
    {
        public string board = "";                 // the board's start, "yyyy-MM-ddTHH" (UTC; HH = 00, 08 or 16)
        public int rolls;                         // refreshes taken on this board (part of the seed)
        public List<int> bought = new List<int>(); // slots bought on the current roll
        public string freeDay = ""; public bool freeUsed;   // the day's one free refresh
        public string paidDay = ""; public int paid;        // gold refreshes taken today (price doubles each time)
    }

    public static class Market
    {
        public const int Slots = 6, BoardHours = 8, FirstPaidRefresh = 10000, ConfirmOver = 50000;
        static Reward Rw(int worn = 0, int mystic = 0, int radiant = 0, int tome = 0, int essence = 0) =>
            new Reward { Common = worn, Mystic = mystic, Radiant = radiant, Tome = tome, Essence = essence };
        // RETENTION section 4b; retention-econ.mjs MARKET holds the same table.
        public static readonly MarketOffer[] Offers =
        {
            new MarketOffer { Id = "worn2", Item = "2 Worn Shards", Gold = 10000, Weight = 28, Give = Rw(worn: 2) },
            new MarketOffer { Id = "mystic", Item = "1 Mystic Shard", Gold = 75000, Weight = 6, Give = Rw(mystic: 1) },
            new MarketOffer { Id = "tome", Item = "1 Skill Tome", Gold = 80000, Weight = 2, Give = Rw(tome: 1) },
            new MarketOffer { Id = "radiant", Item = "1 Radiant Shard", Essence = 1000, Weight = 1, Give = Rw(radiant: 1) },
            new MarketOffer { Id = "gear4", Item = "Heroic gear (random slot and set)", Gold = 20000, Weight = 25, Kind = MarketGive.Gear, GearRarity = 4 },
            new MarketOffer { Id = "gear5", Item = "Mythic gear (random slot and set)", Gold = 60000, Weight = 8, Kind = MarketGive.Gear, GearRarity = 5 },
            new MarketOffer { Id = "rare", Item = "A random Rare hero", Gold = 15000, Weight = 23, Kind = MarketGive.RareHero },
            new MarketOffer { Id = "epic", Item = "A random Epic hero", Essence = 150, Weight = 3, Kind = MarketGive.EpicHero },
            new MarketOffer { Id = "essence", Item = "40 essence", Gold = 25000, Weight = 5, Give = Rw(essence: 40) },
        };
        public const string StoryLine = "Traders follow the waystone lamps. Wherever one burns, the Lantern Market sets up its stalls.";
        public const string RulesLine = "Everything here is paid with gold or essence you earn by playing. Each offer can be bought once per board.";
        public static MarketOffer Find(string id) => Offers.FirstOrDefault(o => o.Id == id);

        // The board a UTC moment belongs to: its day and its 8-hour block.
        public static string BoardKey(DateTime utc) { var u = utc.ToUniversalTime(); return u.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + (u.Hour / BoardHours * BoardHours).ToString("00", CultureInfo.InvariantCulture); }
        public static DateTime BoardStart(string key) => DateTime.SpecifyKind(DateTime.ParseExact(key, "yyyy-MM-dd'T'HH", CultureInfo.InvariantCulture), DateTimeKind.Utc);
        public static DateTime NextBoard(DateTime utc) => BoardStart(BoardKey(utc)).AddHours(BoardHours);
        public static bool IsBoardKey(string k) { try { return k != null && k.Length == 13 && BoardKey(BoardStart(k)) == k; } catch (FormatException) { return false; } }

        // The six offers of a board and roll: weighted, no duplicates, the same every time for the same key (FNV-1a seed,
        // not string.GetHashCode, which differs between runs on .NET).
        public static MarketOffer[] Roll(string boardKey, int rolls)
        {
            uint h = 2166136261; foreach (char c in boardKey + "#" + rolls) { h ^= c; h *= 16777619; }
            var rng = new Random((int)(h & 0x7fffffff));
            var left = Offers.ToList(); var board = new MarketOffer[Slots];
            for (int i = 0; i < Slots; i++)
            {
                double r = rng.NextDouble() * left.Sum(o => o.Weight);
                int k = 0; while (k < left.Count - 1 && (r -= left[k].Weight) >= 0) k++;
                board[i] = left[k]; left.RemoveAt(k);
            }
            return board;
        }
        public static int PaidRefreshCost(int paidToday) => FirstPaidRefresh << Math.Min(paidToday, 16);
        public static string Price(MarketOffer o) => o.Gold > 0 ? $"{NumText.Full(o.Gold)} gold" : $"{NumText.Full(o.Essence)} essence";
    }

    public sealed partial class Game
    {
        MarketSave MarketState
        {
            get
            {
                var m = (S.retention ??= new RetentionSave()).market ??= new MarketSave();
                var now = Market.BoardKey(LoginNow);
                // A new board when its time comes; a clock set back keeps the latest board seen (never an old one again).
                if (!Market.IsBoardKey(m.board) || string.CompareOrdinal(now, m.board) > 0) { m.board = now; m.rolls = 0; m.bought.Clear(); }
                string today = m.board.Substring(0, 10);
                if (m.freeDay != today) { m.freeDay = today; m.freeUsed = false; }
                if (m.paidDay != today) { m.paidDay = today; m.paid = 0; }
                return m;
            }
        }
        public MarketOffer[] MarketBoard() { var m = MarketState; return Market.Roll(m.board, m.rolls); }
        public bool MarketBought(int slot) => MarketState.bought.Contains(slot);
        public DateTime MarketNextBoard => Market.BoardStart(MarketState.board).AddHours(Market.BoardHours);
        public bool MarketFreeRefresh => !MarketState.freeUsed;
        public int MarketRefreshCost => MarketFreeRefresh ? 0 : Market.PaidRefreshCost(MarketState.paid);

        public bool CanBuy(int slot)
        {
            if (slot < 0 || slot >= Market.Slots || MarketBought(slot)) return false;
            var o = MarketBoard()[slot];
            return S.gold >= o.Gold && S.essence >= o.Essence;
        }
        public sealed class MarketBuy { public MarketOffer Offer; public HeroSave Hero; public GearSave Gear; }
        public MarketBuy BuyOffer(int slot)
        {
            if (!CanBuy(slot)) return null;
            var o = MarketBoard()[slot];
            S.gold -= o.Gold; S.essence -= o.Essence;
            MarketState.bought.Add(slot);
            var res = new MarketBuy { Offer = o };
            switch (o.Kind)
            {
                case MarketGive.Gear: res.Gear = MakeGear(o.GearRarity); break;
                case MarketGive.RareHero: res.Hero = AddHero(Pick(SummonPool(Rarity.Rare)).Id); break;
                case MarketGive.EpicHero: res.Hero = AddHero(Pick(SummonPool(Rarity.Epic)).Id); break;
                default: Grant(o.Give); break;
            }
            return res;
        }
        // The free refresh first, then gold: 10,000, 20,000, 40,000 ... (reset daily). A refresh rolls a new board and
        // clears what was bought on the old one.
        public bool RefreshMarket()
        {
            var m = MarketState;
            if (m.freeUsed)
            {
                int cost = Market.PaidRefreshCost(m.paid);
                if (S.gold < cost) return false;
                S.gold -= cost; m.paid++;
            }
            else m.freeUsed = true;
            m.rolls++; m.bought.Clear();
            return true;
        }
    }
}
