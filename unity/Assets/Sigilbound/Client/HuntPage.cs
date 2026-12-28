using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The Hunt on a wide screen (rects: Core/MenuLayout.HuntPage). The hero being hunted hangs there as a great painting before a sigil in the
    // colour of their element. Beside it the Muster is
    // seven steps that end at the hero, and the Trail twelve stops of rewards; once the hero has joined, what earns Trail points takes
    // the Muster's place and the button leads there. It was two scrolling columns of boxes. The rules stand behind the info mark.
    public sealed partial class App
    {
        LiveEvent HuntShown() => _huntId != null ? Hunts.Find(_huntId) : G.CurrentHunt();
        int _huntStep = -1, _huntTask = -1;   // the Trail stop and the task being read about; -1: the next one

        static PeriodCounter HuntCounter(HuntObjective o) => o switch
        {
            HuntObjective.Win => PeriodCounter.Win, HuntObjective.DailyAll => PeriodCounter.DailyAll, HuntObjective.Summon => PeriodCounter.Summon, HuntObjective.Titan => PeriodCounter.Titan,
            HuntObjective.Dungeon => PeriodCounter.Dungeon, HuntObjective.Arena => PeriodCounter.Arena, _ => PeriodCounter.Upgrade,
        };
        static string HuntWord(HuntObjective o) => o switch
        {
            HuntObjective.Win => Loc.T("hunt.word.win", "Battles"), HuntObjective.DailyAll => Loc.T("hunt.word.daily", "Dailies"), HuntObjective.Summon => Loc.T("hunt.word.summon", "Summons"), HuntObjective.Titan => Loc.T("hunt.word.titan", "Titan"),
            HuntObjective.Dungeon => Loc.T("hunt.word.dungeon", "Dungeons"), HuntObjective.Arena => Loc.T("hunt.word.arena", "Arena"), _ => Loc.T("hunt.word.gear", "Gear"),
        };

        void DrawHuntWide(Rect area, LiveEvent e)
        {
            var L = MenuLayout.HuntPage(Ui.ToBox(area), Mathf.Max(44, Ui.Tap)); var hero = Ui.ToRect(L.Hero); var t = Hero(e.Hero); var s = G.HuntState(e.Id); var phase = G.PhaseOf(e);
            HuntPoster(hero, t);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), FirstFit(L.Header.W - 120, 16, e.Name, t.ShortName))) { GoBack(); return; }

            Ui.SlimCards = true; Ui.Card(Ui.ToRect(L.Panel)); Ui.SlimCards = false;
            var hk = Ui.ToRect(L.Hook); string hook = Hunts.Hook(e.Id, t.ShortName); int size = TextH(hook, 13, hk.width) <= hk.height ? 13 : 12;
            Ui.Text(hk, hook, size, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleLeft, true);
            if (RoadArrow(Ui.ToRect(L.Info), Icon.Info)) HuntRules(e, t, s);

            var go = Ui.ToRect(L.Go); bool trail = phase == HuntPhase.Trail;
            if (trail) { HuntTrail(Ui.ToRect(L.Upper), t, s, e, true); HuntTasks(Ui.ToRect(L.Lower), go, t, s); return; }
            HuntMuster(Ui.ToRect(L.Upper), t, s, e, phase); HuntTrail(Ui.ToRect(L.Lower), t, s, e, false);
            switch (phase)
            {
                case HuntPhase.Open: if (Ui.Button(go, Loc.T("hunt.start", "Start the Hunt"), Ui.Kind.Primary, 17)) { G.StartHunt(e.Id); Save(); Sound.I?.Play(UiAudio.RewardS); } break;
                case HuntPhase.Muster when G.LoginAvailable: if (Ui.Button(go, Loc.T("hunt.login", "Claim today's login"), Ui.Kind.Primary, 17)) Go(ScreenId.Calendar); break;
                case HuntPhase.Muster: Ui.StatePlate(go, Loc.T("hunt.counted.short", "Day counted · back tomorrow"), true); break;
                case HuntPhase.Missed: Ui.StatePlate(go, Loc.F("hunt.missed", "Missed · {hero} stays in the summon pools", ("hero", t.ShortName)), false); break;
                default: Ui.StatePlate(go, s != null && s.understudy ? Loc.F("hunt.understudy.done", "Finished · {hero} joined you", ("hero", Hero(e.Understudy).ShortName)) : Loc.T("hunt.finished", "Finished"), true); break;
            }
        }

        // The painting of the one being hunted, breathing slowly, with who they are at its foot.
        static void HuntPoster(Rect r, HeroDef t)
        {
            float h = Mathf.Min(r.height, r.width * 0.9f / 0.75f), w = h * 0.75f, breath = Access.ReduceMotion ? 0 : Mathf.Sin(Motion.Now * 0.5f); var c = new Rect(r.center.x - w / 2, r.center.y - h / 2, w, h); var el = Palette.Element(t.Element);
            Motion.Glow(c.center, h * 1.7f, el, 0.5f); SealArt.Sigil(c.center, Mathf.Min(r.width * 1.05f, h * 1.3f), Color.Lerp(el, Color.white, 0.35f), 0.5f);
            Ui.Row(c, Palette.Panel2, Palette.Rarity(t.Rarity)); var i = Ui.CardInner(c); var pic = new Rect(i.x + 1, i.y + 1, i.width - 2, i.height - 2); var art = Portraits.Get(t.Id);
            if (art != null) Ui.Picture(pic, art, 0.5f, 0.44f + 0.008f * breath, 0.94f - 0.018f * breath); else Ui.ElementBadge(new Rect(pic.center.x - 24, pic.center.y - 40, 48, 48), t.Element);
            Ui.Shade(new Rect(pic.x, pic.yMax - 92, pic.width, 92), 0.96f);
            Ui.Text(new Rect(pic.x + 6, pic.yMax - 48, pic.width - 12, 26), t.ShortName, 20, Palette.Rarity(t.Rarity), FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
            string kind = $"{t.Rarity} \u00b7 {ElName(t.Element)} \u00b7 {RoleName(t.Role)}";
            Ui.Text(new Rect(pic.x + 4, pic.yMax - 23, pic.width - 8, 18), $"{t.Rarity} \u00b7 {Ui.ColorTag(ElName(t.Element), el)} \u00b7 {RoleName(t.Role)}", Ui.FitSize(kind, pic.width - 8, 12, 11), Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        // A row's title, with a line of words at its right end.
        static void HuntTitle(Rect r, string title, string note)
        {
            float w = (float)Ui.MeasureText(title, 14) + 8; Ui.Text(new Rect(r.x, r.y, w, 18), title, 14, Palette.Gold, FontStyle.Bold);
            Ui.Text(new Rect(r.x + w + 4, r.y, r.width - w - 4, 18), note, 12, Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleRight);
        }
        // Faint points between two stops, lit when the way is behind the player.
        static void HuntPath(Vector2 a, Vector2 b, float d, bool lit)
        {
            float x0 = a.x + d / 2 + 3, x1 = b.x - d / 2 - 3; int n = Mathf.Clamp(Mathf.FloorToInt((x1 - x0) / 7), 1, 4); if (x1 - x0 < 3) return;
            for (int i = 0; i < n; i++) { float x = Mathf.Lerp(x0, x1, (i + 0.5f) / n); if (lit) Motion.Glow(new Vector2(x, a.y), 12, Palette.Gold, 0.5f); Ui.Dot(new Rect(x - 2, a.y - 2, 4, 4), lit ? Palette.Hex("#ffd981") : new Color(0.75f, 0.68f, 0.55f, 0.4f)); }
        }
        static void HuntCheck(Rect d)
        {
            float k = Mathf.Clamp(d.width * 0.36f, 14, 18); var c = new Rect(d.xMax - k * 0.85f, d.yMax - k * 0.9f, k, k);
            Ui.Dot(c, Palette.Hex("#123d22"), Palette.Good); Icons.Draw(new Rect(c.x + k * 0.22f, c.y + k * 0.22f, k * 0.56f, k * 0.56f), Icon.Check, Palette.Good);
        }

        // The Muster: a step for each login day, the hero at the end of it.
        void HuntMuster(Rect r, HeroDef t, HuntSave s, LiveEvent e, HuntPhase phase)
        {
            int n = Hunts.LoginsNeeded, got = s?.logins.Count ?? 0; bool live = phase == HuntPhase.Open || phase == HuntPhase.Muster; var start = G.EventLaunch.AddDays(e.StartDay);
            HuntTitle(r, Loc.F("hunt.muster.days", "Muster {got} of {n} days", ("got", got), ("n", n)), phase == HuntPhase.Open ? Loc.F("hunt.startby", "Start by {date}", ("date", LiveOps.DateText(start.AddDays(Hunts.StartBy))))
                : phase == HuntPhase.Muster ? Loc.F("hunt.until", "Until {date}", ("date", LiveOps.DateText(start.AddDays(Hunts.MusterDays - 1)))) : "");
            float w = r.width / n, d = Mathf.Min(54, Mathf.Min(w - 8, r.height - 18 - 4 - 18)), cy = r.y + 18 + (r.height - 18 - 18) / 2;
            Vector2 At(int i) => new Vector2(r.x + w * (i + 0.5f), cy);
            for (int i = 1; i < n; i++) HuntPath(At(i - 1), At(i), d, i < got);
            for (int i = 0; i < n; i++)
            {
                bool done = i < got, next = i == got && live, last = i == n - 1; var c = new Rect(At(i).x - d / 2, cy - d / 2, d, d);
                if (next) Motion.Shine(c.center, d * 1.8f, Motion.Now, Palette.Gold, 0.6f); else if (last) Motion.Glow(c.center, d * 1.8f, Palette.Rarity(t.Rarity), 0.45f);
                Ui.Dot(c, new Color(0.045f, 0.035f, 0.07f), done ? Palette.Good : next ? Palette.TrimHi : last ? Palette.Rarity(t.Rarity) : Palette.Trim);
                string under;
                if (last) { var f = new Rect(c.x + 3, c.y + 3, d - 6, d - 6); if (!Portraits.Round(f, t.Id, live || done ? 1 : 0.5f)) Icons.Draw(new Rect(c.x + d * 0.3f, c.y + d * 0.3f, d * 0.4f, d * 0.4f), Icon.Crown, Palette.Gold); under = w < 56 ? Loc.T("hunt.hero", "Hero") : t.ShortName; }
                else
                {
                    var p = RewardParts(Hunts.MusterRewards[i])[0]; float k = d * 0.66f; var was = GUI.color; GUI.color = new Color(1, 1, 1, done ? 0.45f : 1);
                    Icons.Currency(new Rect(c.center.x - k / 2, c.center.y - k / 2, k, k), p.cur); GUI.color = was; under = p.amount;
                }
                if (done) HuntCheck(c);
                Ui.Text(new Rect(At(i).x - w / 2, c.yMax + 2, w, 16), under, 12, next || last ? Palette.TrimHi : done ? Palette.Hex("#a99c86") : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
        }

        // The Trail: twelve stops of rewards; the one tapped is told in words under them.
        void HuntTrail(Rect r, HeroDef t, HuntSave s, LiveEvent e, bool open)
        {
            int n = Hunts.Track.Length, pts = s?.points ?? 0, next = 0; bool Have(int i) => s != null && s.track.Contains(Hunts.Track[i].Points); while (next < n - 1 && Have(next)) next++;
            int pick = _huntStep >= 0 ? _huntStep : next;
            HuntTitle(r, open ? Loc.F("hunt.trail.points", "Trail {n} of {top} points", ("n", Ui.Fmt(pts)), ("top", Ui.Fmt(Hunts.TrackTop))) : Loc.T("hunt.trail", "The Trail"),
                open ? Loc.F("hunt.until", "Until {date}", ("date", LiveOps.DateText(G.EventLaunch.AddDays(e.StartDay + Game.TrailEnd(s))))) : Loc.F("hunt.trail.opens", "Opens when {hero} joins", ("hero", t.ShortName)));
            float w = r.width / n, d = Mathf.Min(38, Mathf.Min(w - 4, r.height - 18 - 4 - 14 - 20)), cy = r.y + 19 + (r.height - 18 - 14 - 20) / 2;
            for (int i = 0; i < n; i++)
            {
                var st = Hunts.Track[i]; bool have = Have(i), on = i == pick; var c = new Rect(r.x + w * (i + 0.5f) - d / 2, cy - d / 2, d, d);
                if (on) Motion.Glow(c.center, d * 1.9f, Palette.Gold, 0.55f);
                Ui.Dot(c, new Color(0.045f, 0.035f, 0.07f), have ? Palette.Good : on ? Palette.TrimHi : Palette.Trim);
                if (open && i == next && !have) { int from = i > 0 ? Hunts.Track[i - 1].Points : 0; SealArt.Arc(new Rect(c.x - 1, c.y - 1, d + 2, d + 2), (pts - from) / (float)(st.Points - from), Palette.Gold); }
                var was = GUI.color; GUI.color = new Color(1, 1, 1, have ? 0.5f : open || on ? 1 : 0.7f); HuntPrize(new Rect(c.x + 4, c.y + 4, d - 8, d - 8), st); GUI.color = was;
                if (have) HuntCheck(c);
                Ui.Text(new Rect(c.center.x - w / 2 - 1, c.yMax + 1, w + 2, 14), w < 40 && st.Points >= 1000 ? $"{st.Points / 1000f:0.#}k" : Ui.Fmt(st.Points), 11, on ? Palette.Gold : Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(c.center.x - w / 2, r.y + 18, w, r.height - 18), "", Ui.Kind.Ghost)) { _huntStep = i; Sound.I?.Play(UiAudio.Tap); }
            }
            Ui.Text(new Rect(r.x, r.yMax - 18, r.width, 18), Loc.F("hunt.stop", "{points} points: {reward}", ("points", Ui.Fmt(Hunts.Track[pick].Points)), ("reward", TrackText(Hunts.Track[pick], t))), 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
        }
        static void HuntPrize(Rect r, Hunts.TrackStep st)
        {
            if (st.Sigils > 0) { Icons.Painted(r, "star"); return; }
            var p = RewardParts(st.Reward); if (p.Count == 0) { Icons.Currency(r, Icons.Cur.Tome); return; }
            Icons.Currency(r, st.Reward.Radiant > 0 ? Icons.Cur.RadiantShard : st.Reward.Mystic > 0 ? Icons.Cur.MysticShard : p[0].cur);
        }

        // What earns Trail points: each a medallion with today's share round it, the picked one in words, and the button leads there.
        void HuntTasks(Rect r, Rect go, HeroDef t, HuntSave s)
        {
            var all = Hunts.Objectives; int n = all.Length; bool today = s != null && s.pointsDay == G.Today; int Got(int i) => today ? s.Today(all[i].Id) : 0;
            int pick = _huntTask; if (pick < 0) { pick = 0; for (int i = 0; i < n; i++) if (Got(i) < all[i].DailyCap) { pick = i; break; } }
            HuntTitle(r, Loc.T("hunt.earn", "Earn points"), Loc.F("hunt.today", "Today {n} of {cap}", ("n", Enumerable.Range(0, n).Sum(Got)), ("cap", Game.HuntDailyCap)));
            float w = r.width / n, d = Mathf.Min(50, Mathf.Min(w - 10, r.height - 18 - 4 - 14 - 20)), cy = r.y + 19 + (r.height - 18 - 14 - 20) / 2;
            for (int i = 0; i < n; i++)
            {
                var c = new Rect(r.x + w * (i + 0.5f) - d / 2, cy - d / 2, d, d); bool on = i == pick;
                SealArt.Medal(c, QuestIcon(HuntCounter(all[i].Id)), Got(i) / (float)all[i].DailyCap, false, Got(i) >= all[i].DailyCap, false, on); if (on) SealArt.Arc(new Rect(c.x - 3, c.y - 3, d + 6, d + 6), 1, Palette.TrimHi);
                // Narrow pages name only the picked one: its word may be wider than its share.
                if (w >= 56) Ui.Text(new Rect(c.center.x - w / 2, c.yMax + 1, w, 14), HuntWord(all[i].Id), 11, on ? Palette.Gold : Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(c.center.x - w / 2, r.y + 18, w, r.height - 18), "", Ui.Kind.Ghost)) { _huntTask = i; Sound.I?.Play(UiAudio.Tap); }
            }
            var o = all[pick]; string what = $"{o.Text.Replace("the featured hero", t.ShortName)} +{o.Points}"; bool full = Got(pick) >= o.DailyCap;
            Ui.Text(new Rect(r.x, r.yMax - 18, r.width, 18), what, Ui.FitSize(what, r.width, 13, 11), Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (full) { Ui.StatePlate(go, Loc.T("hunt.full", "Full for today"), true); return; }
            if (Ui.Button(go, HuntWord(o.Id) + $"  {Got(pick)} / {o.DailyCap}  \u25B6", Ui.Kind.Primary, 17)) QuestWay(HuntCounter(o.Id))();
        }

        // Dates and rules in plain words, for late players too.
        void HuntRules(LiveEvent e, HeroDef t, HuntSave s) => InfoModal(e.Name, 330, b =>
        {
            float tap = Mathf.Max(44, Ui.Tap); System.DateTime D(int day) => G.EventLaunch.AddDays(e.StartDay + day);
            string dates = s != null && s.hero ? Loc.F("hunt.dates.trail", "The Trail ends on {date}.", ("date", LiveOps.DateText(D(Game.TrailEnd(s)))))
                : Loc.F("hunt.dates", "Start by {start}. The Muster ends on {muster}, then the Trail runs for {n} days.", ("start", LiveOps.DateText(D(Hunts.StartBy))), ("muster", LiveOps.DateText(D(Hunts.MusterDays - 1))), ("n", Hunts.TrailDays));
            Ui.Text(new Rect(b.x, b.y, b.width, b.height - tap - 8), dates + "\n\n" + HuntRulesText(e, t), 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (ModalFooter(b, Loc.T("common.close", "Close"))) CloseModal();
        });
    }
}
