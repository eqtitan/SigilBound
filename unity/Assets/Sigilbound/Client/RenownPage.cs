using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    // Renown on a wide screen (rects: Core/MenuLayout.RenownRoad): the player's level is a crest, and the rewards lie along a road of
    // light beside it, one light a level. What earns Renown stands under the road as pictures. It was three boxes and a table.
    public sealed partial class App
    {
        int _renownFrom = -1;   // the first stop on screen; -1: the one before the next reward
        (int level, float t0) _renownLit = (-1, -9);

        static readonly (string icon, string key, string what)[] RenownWays =
        {
            ("sword", "renown.win", "Battle won"), ("clock", "renown.daily", "Daily quest"), ("loop", "renown.weekly", "Weekly quest"), ("star", "renown.monthly", "Monthly quest"),
            ("map", "renown.clear", "Stage cleared"), ("skull", "renown.hard", "Hard stage"), ("trophy", "renown.ach", "Achievement"), ("home", "renown.login", "Daily login"),
        };
        // The small print of one of them, shown when it is tapped.
        static string RenownMore(int i) => i switch
        {
            0 => Loc.F("renown.more.win", "The first {n} wins of a day count.", ("n", Renown.WinCapPerDay)), 1 => Loc.F("renown.more.daily", "{n} more for finishing every daily quest.", ("n", Renown.DailyAll)),
            2 => Loc.F("renown.more.weekly", "{n} more for finishing every weekly quest.", ("n", Renown.WeeklyAll)), 3 => Loc.F("renown.more.monthly", "{n} more for finishing every monthly quest.", ("n", Renown.MonthlyAll)),
            4 => Loc.F("renown.more.clear", "The first time only. A boss stage gives {n}.", ("n", Renown.FirstClearBoss)), 5 => Loc.T("renown.more.hard", "The first time you clear it on Hard."),
            6 => Loc.T("renown.more.ach", "When you claim it."), _ => Loc.T("renown.more.login", "Once a day."),
        };
        static int RenownPays(int i) => i switch { 0 => Renown.Win, 1 => Renown.DailyQuest, 2 => Renown.WeeklyQuest, 3 => Renown.MonthlyQuest, 4 => Renown.FirstClear, 5 => Renown.HardClear, 6 => Renown.Achievement, _ => Renown.Login };

        void DrawRenownWide(Rect area)
        {
            var L = MenuLayout.RenownRoad(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), RenownWays.Length);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("renown.title", "Renown"))) { GoBack(); return; }
            int lv = G.RenownLevel, every = Renown.RewardEvery, count = G.RenownStripTop / every, ready = G.RenownReadyCount; var (have, need) = G.RenownProgress;
            Ui.TextOnArt(Ui.ToRect(L.Note), ready > 0 ? Loc.P("renown.ready", ready, "{n} reward ready", "{n} rewards ready") : Loc.F("renown.every", "A reward every {n} levels", ("n", every)), 13, ready > 0 ? Palette.TrimHi : Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleRight);

            // ---- the crest ----
            var c = Ui.ToRect(L.Crest); float way = need > 0 ? have / (float)need : 0;
            SealArt.Sigil(c.center, c.width * 1.75f, Palette.Gold, 0.4f); Motion.Glow(c.center, c.width * 1.6f, Palette.Gold, 0.45f);
            Ui.Dot(new Rect(c.x + 3, c.y + 3, c.width - 6, c.height - 6), new Color(0.04f, 0.03f, 0.07f, 0.94f), Palette.Bronze);
            SealArt.Arc(c, 1, new Color(0.62f, 0.52f, 0.36f, 0.35f)); SealArt.Arc(c, way, Palette.Gold);
            Ui.Text(new Rect(c.x, c.y + c.height * 0.17f, c.width, 18), Loc.T("renown.level", "Level"), 13, Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(c.x + c.width * 0.1f, c.y + c.height * 0.28f, c.width * 0.8f, c.height * 0.46f), lv.ToString(), Mathf.RoundToInt(c.height * 0.4f), Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
            Ui.TextOnArt(Ui.ToRect(L.Level), Loc.F("renown.next", "{n} to level {level}", ("n", Ui.Fmt(need - have)), ("level", lv + 1)), 13, Palette.Text, FontStyle.Bold);

            // ---- the road ----
            int n = L.Stops.Length, next = count - 1; for (int i = 0; i < count; i++) if (!G.RenownClaimed((i + 1) * every)) { next = i; break; }
            int last = Mathf.Max(0, count - n); if (_renownFrom < 0) _renownFrom = Mathf.Clamp(next - 1, 0, last); _renownFrom = Mathf.Min(_renownFrom, last);
            for (int i = 0; i < n; i++) RenownLights(L, i, (_renownFrom + i) * every, lv, every);
            for (int i = 0; i < n; i++) RenownStop(Ui.ToRect(L.Stops[i]), L.Step, (_renownFrom + i + 1) * every, lv);
            if (RenownPager(Ui.ToRect(L.Back), Icon.Back, _renownFrom > 0)) _renownFrom = Mathf.Max(0, _renownFrom - (n - 1));
            if (RenownPager(Ui.ToRect(L.Next), Icon.Next, _renownFrom < last)) _renownFrom = Mathf.Min(last, _renownFrom + n - 1);

            // ---- what earns it ----
            var ways = Ui.ToRect(L.Ways); Ui.Round(ways, new Color(0.045f, 0.035f, 0.07f, 0.8f), null, 12);
            Ui.Text(new Rect(ways.x + 14, ways.y + 5, ways.width - 28, 20), Loc.T("renown.ways", "What earns Renown"), 13, Palette.Gold, FontStyle.Bold);
            for (int i = 0; i < L.Way.Length; i++)
            {
                var r = Ui.ToRect(L.Way[i]); var (icon, key, what) = RenownWays[i]; Icons.Painted(new Rect(r.x, r.y + 2, 30, 30), icon);
                string pays = "+" + RenownPays(i); float pw = (float)Ui.MeasureText(pays, 13) + 4;
                Ui.Text(new Rect(r.x + 36, r.y + 7, pw, 20), pays, 13, Palette.TrimHi, FontStyle.Bold); Ui.Text(new Rect(r.x + 38 + pw, r.y + 7, r.width - 38 - pw, 20), Loc.T(key, what), 12, Palette.Text);
                if (Ui.Button(r, "", Ui.Kind.Ghost)) { Sound.I?.Play(UiAudio.Tap); Toast(RenownMore(i)); }
            }
        }

        bool RenownPager(Rect r, Icon icon, bool can)
        {
            if (!can) return false;
            var d = new Rect(r.center.x - 17, r.center.y - 17, 34, 34); Ui.Dot(d, GearDark, Palette.Trim); Icons.Draw(new Rect(d.x + 9, d.y + 9, 16, 16), icon, Palette.Hex("#ffe7b0"));
            if (!Ui.Button(r, "", Ui.Kind.Ghost)) return false;
            Sound.I?.Play(UiAudio.Tap); return true;
        }

        // The lights between two stops, one for each level on the way.
        static void RenownLights(MenuLayout.RenownRects L, int i, int fromLevel, int lv, int every)
        {
            if (Event.current.type != EventType.Repaint) return;
            var b = L.Stops[i]; Vector2 q = new Vector2(b.CenterX, b.Y + b.H / 2), p = i > 0 ? new Vector2(L.Stops[i - 1].CenterX, L.Stops[i - 1].Y + b.H / 2) : q - new Vector2(L.Step, 0);
            var d = (q - p).normalized; Vector2 a = p + d * (b.W / 2 + 4), e = q - d * (b.W / 2 + 4);
            for (int k = 1; k < every; k++)
            {
                var at = Vector2.Lerp(a, e, k / (float)every); if (at.x < L.Back.XMax - 4) continue; bool on = fromLevel + k <= lv;
                if (on) Motion.Glow(at, 20, Palette.Gold, 0.5f);
                float s = on ? 7 : 5; Ui.Dot(new Rect(at.x - s / 2, at.y - s / 2, s, s), on ? Palette.Hex("#ffd981") : new Color(0.75f, 0.68f, 0.55f, 0.5f));
            }
        }

        void RenownStop(Rect r, float step, int level, int lv)
        {
            var rw = Renown.RewardAt(level); bool claimed = G.RenownClaimed(level), ready = G.RenownReady(level); float since = Motion.Now - _renownLit.t0, pulse = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Motion.Now * 3);
            if (level == _renownLit.level && since < MedalLitSecs) { float k = 1 - since / MedalLitSecs; Motion.Shine(r.center, r.width * (1.6f + 1.6f * (1 - k)), Motion.Now, Palette.TrimHi, k); }
            if (ready) Motion.Shine(r.center, r.width * 1.9f, Motion.Now, Palette.Gold, 0.65f + 0.35f * pulse);
            Ui.Dot(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(0.04f, 0.03f, 0.07f, 0.92f)); SealArt.Arc(r, 1, claimed ? Palette.Good : ready ? Palette.TrimHi : new Color(0.72f, 0.58f, 0.36f, 0.8f));
            var parts = RewardParts(rw); var was = GUI.color; GUI.color = new Color(1, 1, 1, claimed ? 0.4f : 1);
            float art = r.width * (parts.Count > 1 ? 0.36f : 0.46f);
            for (int i = 0; i < Mathf.Min(2, parts.Count); i++)
                Icons.Currency(parts.Count > 1 ? new Rect(r.center.x - art / 2 + (i == 0 ? -1 : 1) * r.width * 0.17f, r.center.y - art / 2 + (i == 0 ? -1 : 1) * r.width * 0.1f, art, art) : new Rect(r.center.x - art / 2, r.center.y - art / 2, art, art), parts[i].cur);
            GUI.color = was;
            if (claimed) { var b = new Rect(r.xMax - 22, r.yMax - 23, 22, 22); Ui.Dot(b, Palette.Hex("#123d22"), Palette.Good); Icons.Draw(new Rect(b.x + 5, b.y + 5, 12, 12), Icon.Check, Palette.Good); }
            Ui.TextOnArt(new Rect(r.center.x - step / 2 + 2, r.yMax + 4, step - 4, 18), ready ? Loc.T("quests.tap", "Tap to claim") : Loc.F("renown.stop", "Level {n}", ("n", level)), 13, ready ? Palette.TrimHi : level <= lv ? Palette.Gold : Palette.Text, FontStyle.Bold);
            RewardLine(new Rect(r.center.x - step / 2 + 2, r.yMax + 23, step - 4, 18), rw, TextAnchor.MiddleCenter, claimed ? Palette.Dim : Palette.Text);
            float hw = Mathf.Min(step - 2, Mathf.Max(r.width, 60));
            if (!Ui.Button(new Rect(r.center.x - hw / 2, r.y, hw, r.height + MenuLayout.StopWordsH), "", Ui.Kind.Ghost) || !ready) return;
            var got = G.ClaimRenown(level); if (got == null) return;
            Save(); Sound.I?.Play(UiAudio.RewardM); RewardToast(Loc.F("renown.claimed", "Renown level {n}: {reward}", ("n", level), ("reward", got)), got, r); _renownLit = (level, Access.ReduceMotion ? -9 : Motion.Now);
        }
    }
}
