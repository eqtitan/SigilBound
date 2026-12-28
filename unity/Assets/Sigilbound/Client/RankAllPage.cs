using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // Rank Up All and training food on a wide screen (rects: Core/MenuLayout.RankAllPage). Everyone the tap would raise stands there as a
    // painting with the stars they gain and the faces used up under them; the choices are lit marks at the left, and one plate holds the
    // price and the button. After the tap the same heroes flash with their new stars. It was two columns of forms.
    public sealed partial class App
    {
        sealed class RankCard { public HeroSave Hero; public int From, To, Level; public List<string> Food = new List<string>(); public string Note; }
        int _rankMode;   // 0: rank up, 1: train food
        List<RankCard> _rankRose; float _rankRoseT0 = -9; const float RankRoseSecs = 4.5f, RankRoseStep = 0.14f;

        static List<RankCard> RankCards(RankAllPlan plan) => plan.Steps.GroupBy(s => s.Hero).Select(g => new RankCard { Hero = g.Key, From = g.First().From, To = g.Last().To, Food = g.SelectMany(s => s.Fodder).Select(f => f.id).ToList() }).ToList();

        void DrawRankAllWide(Rect area)
        {
            var L = MenuLayout.RankAllPage(Ui.ToBox(area), Mathf.Max(44, Ui.Tap)); bool food = _rankMode == 1; var p = G.S.roster;
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), FirstFit(L.Header.W - 120, 16, Loc.T("rankall.title", "Rank Up All"), Loc.T("rankup.title", "Rank Up")))) { RosterBack(); return; }
            if (PrepTool(Ui.ToRect(L.Modes[0]), Icon.Star, Loc.T("rankall.mode", "Rank up"), !food) && food) { _rankMode = 0; Sound.I?.Play(UiAudio.Tap); }
            if (PrepTool(Ui.ToRect(L.Modes[1]), Icon.Climb, Loc.T("power.mode", "Train fodder"), food) && !food) { _rankMode = 1; Sound.I?.Play(UiAudio.Tap); }
            var side = Ui.ToRect(L.Side); Ui.Round(new Rect(side.x - 10, side.y - 2, side.width + 16, side.height + 4), new Color(0.045f, 0.035f, 0.06f, 0.8f), new Color(0.75f, 0.58f, 0.34f, 0.4f), 14);
            var head = new Rect(side.x, side.y + 3, side.width, 18);
            if (!food)
            {
                Ui.Text(head, Loc.T("rankall.far", "Raise everyone to"), 13, Palette.Gold, FontStyle.Bold);
                int[] vals = { 0, 2, 3, 4, 5, 6 };
                for (int i = 0; i < 6; i++) if (RankMark(Ui.ToRect(L.Stars[i]), vals[i], p.rankAllTarget == vals[i]) && p.rankAllTarget != vals[i]) { p.rankAllTarget = vals[i]; Save(); Sound.I?.Play(UiAudio.Tap); }
                float t = Mathf.Max(44, Ui.Tap), y = side.yMax - 2 * t;
                if (PrepTool(new Rect(side.x, y, side.width, t), Icon.Friends, Loc.T("rankall.team", "Only my team"), p.rankAllTeamOnly)) { p.rankAllTeamOnly = !p.rankAllTeamOnly; Save(); Sound.I?.Play(UiAudio.Tap); }
                if (PrepTool(new Rect(side.x, y + t, side.width, t), Icon.Coin, Loc.T("rankall.train", "Train them with gold"), _rankTrain)) { _rankTrain = !_rankTrain; Sound.I?.Play(UiAudio.Tap); }
                var plan = RankPlan(); bool rose = _rankRose != null && Motion.Now - _rankRoseT0 < RankRoseSecs;
                string why = plan.Skipped.Count > 0 ? $"{Hero(plan.Skipped[0].h.id).ShortName}: {plan.Skipped[0].why.ToLowerInvariant()}." : Loc.T("rankall.none.why", "Heroes need their highest level and others with as many stars.");
                RankRow(L, rose ? _rankRose : RankCards(plan), rose, Loc.T("rankall.none", "Nobody can rise yet"), why);
                string gold = Ui.Fmt(plan.Gold), l1 = plan.Steps.Count == 0 ? Loc.T("rankall.ready0", "No one is ready") : Loc.P("rankall.sum", plan.Heroes, "{n} hero rises", "{n} heroes rise");
                string l2 = plan.Steps.Count == 0 ? Loc.T("rankall.hint", "Try another star, or train them with gold.") : Loc.F("rankall.cost", "{n} used up \u00b7 {gold} gold", ("n", plan.FodderUsed), ("gold", gold)) + (plan.GoldShort ? Ui.ColorTag(Loc.T("rankall.short", " \u00b7 gold runs out"), Palette.Bad) : "");
                if (rose) { l1 = Loc.P("rankall.rose", _rankRose.Count, "{n} hero rose!", "{n} heroes rose!"); l2 = Loc.T("rankall.rose.hint", "Their highest level went up with their stars."); }
                RankPlate(L, l1, l2);
                if (Ui.Button(Ui.ToRect(L.Go), Loc.T("rankall.go", "Rank Up All"), Ui.Kind.Primary, 16, plan.Steps.Count > 0) && !rose) AskRankAll(plan);
                return;
            }
            Ui.Text(head, Loc.T("power.budget", "Spend up to"), 13, Palette.Gold, FontStyle.Bold);
            int[] shares = { 25, 50, 100 }; string[] names = { Loc.T("power.q", "A quarter of my gold"), Loc.T("power.h", "Half my gold"), Loc.T("power.a", "All my gold") };
            for (int i = 0; i < 3; i++) if (PrepTool(Ui.ToRect(L.Marks[i]), Icon.Coin, names[i], _powerShare == shares[i]) && _powerShare != shares[i]) { _powerShare = shares[i]; Sound.I?.Play(UiAudio.Tap); }
            float hy = L.Marks[2].YMax + 4; string help = Loc.T("power.help2", "Trained spares can be used up to raise others."); if (side.yMax - hy >= TextH(help, 12, side.width)) Ui.Text(new Rect(side.x, hy, side.width, side.yMax - hy), help, 12, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.UpperLeft, true);
            var pw = PowerPlan();
            RankRow(L, pw.Steps.Select(s => new RankCard { Hero = s.Hero, From = s.Hero.stars, To = s.Hero.stars, Level = s.ToLevel, Note = Loc.F("power.levels", "Lv {a} \u2192 {b}", ("a", s.FromLevel), ("b", s.ToLevel)) }).ToList(), false,
                Loc.T("power.none.title", "Nobody to train"), pw.Waiting > 0 ? Loc.T("power.nogold", "Not enough gold in this budget to finish any food hero yet.") : Loc.T("power.none", "No spare food heroes below max level."));
            RankPlate(L, pw.Steps.Count == 0 ? Loc.T("power.zero", "No spares to train") : Loc.P("power.sum2", pw.Heroes, "{n} spare trained to the top", "{n} spares trained to the top"),
                pw.Steps.Count == 0 ? "" : Loc.F("power.cost", "{gold} gold", ("gold", Ui.Fmt(pw.Gold))) + (pw.Waiting > 0 ? Loc.F("power.waiting", "  \u00b7  {n} more need extra gold", ("n", pw.Waiting)) : ""));
            if (Ui.Button(Ui.ToRect(L.Go), Loc.T("power.go", "Train them"), Ui.Kind.Primary, 16, pw.Steps.Count > 0)) AskPowerLevel(pw);
        }

        // The plan walks the whole roster, and the page draws several times a frame.
        PowerLevelPlan _powerPlan; string _powerKey;
        PowerLevelPlan PowerPlan()
        {
            string key = $"{_powerShare}|{G.S.gold}|{G.S.heroes.Count}|{G.S.heroes.Sum(x => x.stars * 100 + x.level)}|{string.Join(",", G.S.team)}|{G.GetHashCode()}";
            if (key != _powerKey) { _powerKey = key; _powerPlan = G.PlanPowerLevel(G.S.gold * _powerShare / 100); }
            return _powerPlan;
        }

        // A star with its number in it; 0 is one star more for everybody.
        static bool RankMark(Rect r, int stars, bool on)
        {
            float d = Mathf.Min(r.height - 4, 42); var c = new Rect(r.center.x - d / 2, r.center.y - d / 2, d, d);
            if (on) Motion.Glow(c.center, d * 2f, Palette.Gold, 0.65f); Icons.Draw(c, Icon.Star, on ? Palette.Gold : new Color(0.42f, 0.35f, 0.24f, 1));
            Ui.Text(new Rect(c.x, c.y + 2, d, d), stars == 0 ? "+1" : stars.ToString(), 14, on ? Palette.Hex("#1a1208") : Palette.Hex("#f3e3c3"), FontStyle.Bold, TextAnchor.MiddleCenter);
            return Ui.Button(r, "", Ui.Kind.Ghost);
        }

        void RankRow(MenuLayout.RankAllRects L, List<RankCard> cards, bool rose, string none, string why)
        {
            var st = Ui.ToRect(L.Stage);
            if (cards.Count == 0)
            {
                var m = new Vector2(st.center.x, st.y + st.height * 0.36f); SealArt.Sigil(m, Mathf.Min(st.height * 0.95f, 240), Palette.Hex("#c9a765"), 0.35f); Icons.Draw(new Rect(m.x - 20, m.y - 20, 40, 40), Icon.StarEmpty, new Color(0.9f, 0.76f, 0.45f, 0.8f));
                Ui.TextOnArt(new Rect(st.x, st.yMax - 62, st.width, 28), none, 20, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter, true); Ui.TextOnArt(new Rect(st.x, st.yMax - 34, st.width, 20), why, Ui.FitSize(why, st.width, 13, 11), Palette.Hex("#d6c7a6")); return;
            }
            int n = Mathf.Min(cards.Count, L.Cards.Length); bool more = cards.Count > n; float used = L.Cards[n - 1].XMax - L.Cards[0].X, shift = (st.width - used) / 2;
            for (int i = 0; i < n; i++)
            {
                var b = Ui.ToRect(L.Cards[i]); b.x += shift; var card = cards[i]; var t = Hero(card.Hero.id); var c = new Rect(b.x, b.y, b.width, b.height - MenuLayout.RankAllFoodH); float k = rose ? Motion.Now - _rankRoseT0 - i * RankRoseStep : -1; bool up = card.To > card.From;
                if (k > 0 && k < 1) Motion.Shine(c.center, c.height * (1.3f + 0.6f * k), Motion.Now, Palette.Gold, 1.3f * (1 - k)); else if (up) Motion.Glow(c.center, c.height * 1.5f, Palette.Gold, 0.22f);
                if (i == n - 1 && more)
                {
                    Ui.Row(c, Palette.Panel2, Palette.Trim); Ui.Text(new Rect(c.x, c.center.y - 24, c.width, 30), "+" + (cards.Count - n + 1), 26, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter, false, true); Ui.Text(new Rect(c.x, c.center.y + 6, c.width, 18), Loc.T("rankall.more", "more heroes"), 12, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleCenter); continue;
                }
                Ui.Row(c, Palette.Panel2, Palette.Rarity(t.Rarity)); var q = Ui.CardInner(c); var pic = new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2); var art = Portraits.Get(t.Id);
                if (art != null) Ui.Picture(pic, art, 0.5f, 0.42f, 0.94f); else Ui.ElementBadge(new Rect(pic.center.x - 18, pic.center.y - 30, 36, 36), t.Element);
                Ui.Shade(new Rect(pic.x, pic.yMax - 74, pic.width, 74), 0.96f);
                Ui.Text(new Rect(pic.x + 3, pic.yMax - 42, pic.width - 6, 20), t.ShortName, Ui.FitSize(t.ShortName, pic.width - 6, 14, 11), Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                RankCardStars(new Rect(pic.x + 3, pic.yMax - 21, pic.width - 6, 16), card.From, card.To, k);
                var foot = new Rect(b.x, c.yMax + 4, b.width, MenuLayout.RankAllFoodH - 6);
                if (card.Note != null) { Ui.TextOnArt(foot, card.Note, 13, Palette.Good, FontStyle.Bold); continue; }
                float d = 26, step = Mathf.Min(d + 3, card.Food.Count > 1 ? (foot.width - d) / (card.Food.Count - 1) : 0), x = foot.center.x - (d + step * (card.Food.Count - 1)) / 2; int show = card.Food.Count;
                if (step < 13) { step = 13; show = Mathf.FloorToInt((foot.width - 30 - d) / step) + 1; x = foot.x; }   // too many to tell apart: the first few and a count
                var was = GUI.color;
                for (int j = 0; j < show; j++) { var f = new Rect(x + j * step, foot.y, d, d); Ui.Dot(new Rect(f.x - 1.5f, f.y - 1.5f, d + 3, d + 3), new Color(0.04f, 0.03f, 0.05f, 1), Palette.Bronze); GUI.color = new Color(1, 1, 1, rose ? 0.35f : 0.9f); if (!Portraits.Round(f, card.Food[j], 0.85f)) Icons.Draw(new Rect(f.x + 7, f.y + 7, 12, 12), Icon.Helm, Palette.Bronze); GUI.color = was; }
                if (show < card.Food.Count) Ui.TextOnArt(new Rect(foot.xMax - 30, foot.y, 30, d), "+" + (card.Food.Count - show), 12, Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }
        // The stars they have, then the ones they gain, brighter and breathing until they land.
        static void RankCardStars(Rect r, int from, int to, float k)
        {
            float s = Mathf.Min(15, r.width / Mathf.Max(to, 1)), x = r.center.x - s * to / 2, breath = Access.ReduceMotion ? 0.8f : 0.65f + 0.35f * Mathf.Sin(Motion.Now * 3);
            for (int i = 0; i < to; i++)
            {
                var b = new Rect(x + i * s, r.center.y - s / 2, s, s); bool gain = i >= from; if (gain) Motion.Glow(b.center, s * (k > 0 && k < 1 ? 4 : 2.2f), Palette.Hex("#8dffb0"), k >= 0 ? 0.6f : 0.5f * breath);
                Icons.Draw(b, Icon.Star, !gain ? Palette.Gold : k >= 0 ? Color.Lerp(Color.white, Palette.Gold, k) : Color.Lerp(Palette.Good, Color.white, 0.25f * breath));
            }
        }
        static void RankPlate(MenuLayout.RankAllRects L, string big, string small)
        {
            Ui.Round(Ui.ToRect(L.Plate), new Color(0.045f, 0.035f, 0.06f, 0.88f), new Color(0.75f, 0.58f, 0.34f, 0.55f), 14); var w = Ui.ToRect(L.Words); float h = small.Length > 0 ? w.height / 2 : w.height;
            Ui.Text(new Rect(w.x, w.y, w.width, h), big, Ui.FitSize(big, w.width, 17, 12), Palette.Gold, FontStyle.Bold, small.Length > 0 ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft);
            if (small.Length > 0) Ui.Text(new Rect(w.x, w.y + h, w.width, h), small, 12, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.UpperLeft, true);
        }
    }
}
