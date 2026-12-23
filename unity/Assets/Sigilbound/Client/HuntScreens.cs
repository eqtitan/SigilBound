// The Hunt screen (retention stage R4; RETENTION.md sections 3 and 6.3). Rules in Core/Hunts.cs, layout in Core/HuntLayout.cs
// (checked at every display shape in Tests~ HuntTests). Every state has an icon and a word, never colour alone: a Muster cell
// shows a check and "Done", today's next cell "Next", the rest the day number; a track step "Earned" with a check or a lock and
// "Locked". Dates are plain dates ("Start by 15 Mar"), always beside a countdown in words.
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        Vector2 _huntScroll;
        string _huntId;

        void OpenHunt(string id = null)
        {
            var e = id != null ? Hunts.Find(id) : G.CurrentHunt();
            if (e == null) { Toast(Loc.T("hunt.none", "No Hunt is running right now.")); return; }
            _huntId = e.Id; _huntScroll = Vector2.zero;
            // Opening the screen starts an open Hunt (RETENTION section 3: "by opening the Hunt screen once").
            if (G.PhaseOf(e) == HuntPhase.Open && G.StartHunt(e.Id)) { Save(); Debug.Log($"SBHUNT start {e.Id} day={G.EventDay}"); }
            Go(ScreenId.Hunt);
        }

        // The Modes card for the current Hunt (null when none is visible).
        string HuntCardStatus(LiveEvent e)
        {
            var s = G.HuntState(e.Id);
            switch (G.PhaseOf(e))
            {
                case HuntPhase.Open: return "Open now: tap to start";
                case HuntPhase.Muster: return $"Muster: {s.logins.Count}/{Hunts.LoginsNeeded} login days";
                case HuntPhase.Trail: return $"Trail: {NumText.Full(s.points)}/{NumText.Full(Hunts.TrackTop)} points";
                case HuntPhase.Missed: return "Missed: the hero returns";
                default: return "Finished";
            }
        }

        void DrawHunt(Rect area)
        {
            var e = _huntId != null ? Hunts.Find(_huntId) : G.CurrentHunt();
            if (e == null) { GoBack(); return; }
            foreach (var o in G.UpdateHunts()) HuntOutcomeNote(o);
            var t = Hero(e.Hero); var s = G.HuntState(e.Id); var phase = G.PhaseOf(e);
            bool wide = Ui.Landscape;
            var P = MenuLayout.TwoPanes(Ui.ToBox(area), Mathf.Max(48, Ui.Tap), 0.46f); var left = Ui.ToRect(P.Left); var view = wide ? Ui.ToRect(P.Right) : area;
            var L = wide ? HuntLayout.Wide(P.Left.W, P.Right.W, Ui.Tap) : HuntLayout.Screen(Ui.ToBox(new Rect(0, 0, area.width, area.height)), Ui.Tap);
            if (wide) { L.Header = P.Header; PaneFor("hunt" + e.Id); }
            else _huntScroll = Scroller.Begin(area, _huntScroll, L.ContentH);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), FirstFit(Ui.ToRect(L.Header).width - 70, 16, e.Name, $"Hunt: {t.ShortName}", "The Hunt"))) { GoBack(); if (wide) return; }
            if (wide) _paneScroll = Scroller.Begin(left, _paneScroll, L.LeftH);

            // Banner: the featured hero, rarity, element and role, and the hook.
            var ban = Ui.ToRect(L.Banner);
            if (wide) Ui.Row(ban, new Color(0.06f, 0.06f, 0.09f, 0.95f), Palette.Rarity(t.Rarity)); else Ui.Card(ban, true);
            var ci = Ui.CardInner(ban);
            var banIn = wide ? new Rect(ci.x + 5, ci.y + 4, ci.width - 14, ci.height - 8) : Ui.CardContent(ban, true); // content inside the painted frame (UI_STYLE_GUIDE batch 1)
            var pr = new Rect(banIn.x, banIn.y, banIn.height * 0.75f, banIn.height);
            if (!Portraits.Card(pr, t.Id, Palette.Rarity(t.Rarity))) Ui.ElementBadge(new Rect(pr.center.x - 18, pr.center.y - 18, 36, 36), t.Element);
            float tx = pr.xMax + 10, tw = banIn.xMax - tx;
            Ui.Text(new Rect(tx, banIn.y, tw, 22), t.Name, Ui.FitSize(t.Name, tw, 16, 12, true), Palette.Rarity(t.Rarity), FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            string kind = $"{t.Rarity} · {ElName(t.Element)} · {RoleName(t.Role)}";
            // The element word in its colour like the hero list (UI art director); fitted on the plain text (access-l10n).
            string kindShown = $"{t.Rarity} · {Ui.ColorTag(ElName(t.Element), Palette.Element(t.Element))} · {RoleName(t.Role)}";
            Ui.Text(new Rect(tx, banIn.y + 22, tw, 18), kindShown, Ui.FitSize(kind, tw, 12, 10), Palette.Dim);
            Ui.Text(new Rect(tx, banIn.y + 42, tw, banIn.height - 42), Hunts.Hook(e.Id, t.ShortName), 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);

            // Dates in plain words.
            var launch = G.EventLaunch;
            System.DateTime D(int day) => launch.AddDays(e.StartDay + day);
            string dates = s != null && s.hero
                ? $"Muster done · the Trail ends {LiveOps.DateText(D(Game.TrailEnd(s)))}, 21 days after {t.ShortName} joined"
                : $"Start by {LiveOps.DateText(D(Hunts.StartBy))} · Muster ends {LiveOps.DateText(D(Hunts.MusterDays - 1))} · then a 21-day Trail, ending by {LiveOps.DateText(D(Hunts.LastTrailDay))}"; // reviewer: "ends by" read as a fixed date that later changed
            Plate(Ui.ToRect(L.Dates));
            Ui.Text(Inset(L.Dates), dates, 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft, true);

            // Action row: what to do now, in words.
            var act = Ui.ToRect(L.Action);
            switch (phase)
            {
                case HuntPhase.Open:
                    if (Ui.Button(act, Loc.T("hunt.start", "Start the Hunt"), Ui.Kind.Primary, 15)) { G.StartHunt(e.Id); Save(); }
                    break;
                case HuntPhase.Muster:
                    StatusRow(act, Icon.Clock, G.LoginAvailable ? "Claim today's login to count a Muster day" : act.width < 340 ? Loc.T("hunt.counted.short", "Day counted · back tomorrow") : "Muster day counted today · come back tomorrow");
                    break;
                case HuntPhase.Trail:
                    StatusRow(act, Icon.Check, $"{t.ShortName} joined you · earn Trail points below");
                    break;
                case HuntPhase.Missed:
                    StatusRow(act, Icon.Lock, $"Missed · {t.ShortName} stays in the summon pools");
                    break;
                default:
                    StatusRow(act, Icon.Check, s != null && s.understudy ? $"Finished · {Hero(e.Understudy).ShortName} joined you" : "Finished");
                    break;
            }

            // Muster strip.
            int got = s?.logins.Count ?? 0;
            Plate(Span(L.MusterLabel, L.MusterLine));
            Ui.Text(Inset(L.MusterLabel), Loc.F("hunt.muster.label", "Muster · {got}/{n} login days", ("got", got), ("n", Hunts.LoginsNeeded)), 14, Palette.Gold, FontStyle.Bold);
            Ui.Text(Inset(L.MusterLine), Hunts.MusterLine(t.ShortName), 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            for (int i = 0; i < Hunts.LoginsNeeded; i++)
            {
                bool done = i < got, next = i == got && phase == HuntPhase.Muster, heroCell = i == Hunts.LoginsNeeded - 1;
                // The painted hero-card look (UI_STYLE_GUIDE batch 1): rarity only on the hero cell's rim, the next day selected.
                var c = Ui.CardFrame(Ui.ToRect(L.Muster[i]), false, next ? Palette.TrimHi : heroCell ? Palette.Rarity(t.Rarity) : Palette.Bronze); // no "selected" tick: it read as done (first build)
                var top = new Rect(c.x, c.y, c.width, 18);
                if (done) Icons.Draw(new Rect(top.x + 2, top.center.y - 6, 12, 12), Icon.Check, Palette.Good);
                Ui.Text(new Rect(top.x + (done ? 16 : 0), top.y, top.width - (done ? 16 : 0), top.height), done ? "Done" : next ? "Next" : $"Day {i + 1}", 12, done ? Palette.Good : next ? Palette.TrimHi : Palette.Dim, FontStyle.Bold, done ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                var mid = new Rect(c.x, top.yMax + 2, c.width, c.height - top.height - 2);
                if (heroCell)
                {
                    float th = Mathf.Min(mid.height, mid.width);
                    if (!Portraits.Thumb(new Rect(mid.center.x - th / 2, mid.center.y - th / 2, th, th), t.Id, Palette.Rarity(t.Rarity)))
                        Icons.Draw(new Rect(mid.center.x - 8, mid.center.y - 8, 16, 16), Icon.Crown, Palette.Rarity(t.Rarity));
                }
                else DrawRewardParts(mid, Hunts.MusterRewards[i], 12, Palette.Text);
            }

            if (wide)
            {
                Scroller.End();
                if (L.LeftH > left.height + 1) ScrollFade(left, _paneScroll.y, L.LeftH);
                _huntScroll = Scroller.Begin(view, _huntScroll, L.ContentH);
            }

            // Trail.
            int pts = s?.points ?? 0;
            Plate(Span(L.TrailLabel, L.TrailLine));
            Ui.Text(Inset(L.TrailLabel), phase == HuntPhase.Trail ? $"Trail · {NumText.Full(pts)}/{NumText.Full(Hunts.TrackTop)} points · today {G.HuntPointsToday(e)}/{Game.HuntDailyCap}" : $"Trail · opens when {t.ShortName} joins you", 14, Palette.Gold, FontStyle.Bold);
            Ui.Text(Inset(L.TrailLine), Hunts.TrailLine(t.ShortName), 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (phase == HuntPhase.Trail || pts > 0) Ui.Bar(Ui.ToRect(L.Bar), Mathf.Clamp01(pts / (float)Hunts.TrackTop), Palette.Gold); // no empty bar before the Trail (reviewer)
            for (int i = 0; i < Hunts.Track.Length; i++)
            {
                var step = Hunts.Track[i]; var r = Ui.ToRect(L.Track[i]);
                bool earned = s != null && s.track.Contains(step.Points);
                if (!earned)
                {
                    // The shared locked row (Ui.LockedCard; UI art director): the reward and what unlocks it, in words.
                    string why = phase == HuntPhase.Trail ? $"{TrackText(step, t)} · {NumText.Full(step.Points - pts)} more points" : $"{TrackText(step, t)} · opens with the Trail";
                    if (Ui.LockedCard(r, $"{NumText.Full(step.Points)} points", why, phase == HuntPhase.Trail ? Mathf.Clamp01(pts / (float)step.Points) : -1)) Toast(why);
                    continue;
                }
                var inner = PaintedRow(r, Palette.CardAlt);
                var (pb, rb, sb) = HuntLayout.TrackRow(Ui.ToBox(inner));
                Ui.Text(Ui.ToRect(pb), NumText.Full(step.Points), 13, Palette.Text, FontStyle.Bold);
                Ui.Text(Ui.ToRect(rb), TrackText(step, t), 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                var sr = Ui.ToRect(sb);
                Icons.Draw(new Rect(sr.x, sr.center.y - 7, 14, 14), earned ? Icon.Check : Icon.Lock, earned ? Palette.Good : Palette.Dim);
                Ui.Text(new Rect(sr.x + 18, sr.y, sr.width - 18, sr.height), earned ? "Earned" : "Locked", 12, earned ? Palette.Good : Palette.Dim, FontStyle.Bold);
            }

            // Objectives with today's points against the caps.
            Plate(Ui.ToRect(L.ObjLabel));
            Ui.Text(Inset(L.ObjLabel), Loc.T("hunt.trail.objectives", "Trail points (each has a daily cap)"), 14, Palette.Gold, FontStyle.Bold);
            for (int i = 0; i < Hunts.Objectives.Length; i++)
            {
                var o = Hunts.Objectives[i]; var r = Ui.ToRect(L.Objectives[i]);
                var (tb, cb) = HuntLayout.ObjectiveRow(Ui.ToBox(PaintedRow(r, Palette.Card)));
                Ui.Text(Ui.ToRect(tb), $"{o.Text} · +{o.Points}", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                int today = s != null && s.pointsDay == G.Today ? s.Today(o.Id) : 0;
                // A capped objective says so in words with a check, never by colour alone (reviewer).
                var cr = Ui.ToRect(cb); bool capped = today >= o.DailyCap;
                if (capped) Icons.Draw(new Rect(cr.x, cr.center.y - 7, 14, 14), Icon.Check, Palette.Good);
                Ui.Text(capped ? new Rect(cr.x + 18, cr.y, cr.width - 18, cr.height) : cr, capped ? "Done today" : $"{today}/{o.DailyCap} today" /* v4 reviewer: "Done · 20/20" was cut */, 12, capped ? Palette.Good : Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            }

            // The rules for late players, always on screen (RETENTION 6.3 put them behind an "i"; here they are simply shown).
            var rules = Ui.ToRect(L.Rules);
            if (wide) Ui.Row(rules, new Color(0.055f, 0.055f, 0.08f, 0.93f)); else Ui.Card(rules);
            Ui.Text(new Rect(rules.x + 10, rules.y + 6, rules.width - 20, rules.height - 12),
                $"Log in on {Hunts.LoginsNeeded} of the {Hunts.MusterDays} Muster days to earn {t.ShortName}. Short of {Hunts.LoginsNeeded}? {Hero(e.Understudy).ShortName} joins you instead, and you keep every Muster reward. Hunt Sigils and Hunt Tomes work only on {t.ShortName}; unused ones turn into essence when the Trail ends.",
                12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Scroller.End();
            if (L.ContentH > view.height + 1) ScrollFade(view, _huntScroll.y, L.ContentH);
        }

        static string TrackText(Hunts.TrackStep st, HeroDef t)
        {
            var parts = new System.Collections.Generic.List<string>();
            var r = st.Reward.ToString(); if (!string.IsNullOrEmpty(r)) parts.Add(r);
            if (st.Sigils > 0) parts.Add($"{st.Sigils} Hunt Sigil{(st.Sigils > 1 ? "s" : "")}");
            if (st.Tomes > 0) parts.Add($"{st.Tomes} Hunt Tome{(st.Tomes > 1 ? "s" : "")}");
            return string.Join(", ", parts);
        }

        // Text that would sit straight on the 3D scene sits on a dark plate instead, as on the Renown screen (first real build:
        // heroes stood behind the dates and the section labels). Inset: the text box inside a plate.
        public static void Plate(Rect r) => Ui.Round(new Rect(r.x, r.y - 2, r.width, r.height + 4), new Color(Palette.Panel.r, Palette.Panel.g, Palette.Panel.b, 0.92f), Palette.Line, 10);
        public static Rect Inset(Box b) => new Rect(b.X + HuntLayout.PlateInset, b.Y, b.W - 2 * HuntLayout.PlateInset, b.H);
        static Rect Span(Box a, Box b) => Rect.MinMaxRect(a.X, a.Y, a.XMax, b.YMax);

        // A list row in the painted look (UI_STYLE_GUIDE batch 1, until Ui.Row lands): the small card frame, a tint inside;
        // returns the inner rect content goes in.
        static Rect PaintedRow(Rect r, Color fill)
        {
            var inner = Ui.CardInner(r);
            Ui.Round(inner, fill, null, 4);
            Skin.DrawFrame(r, "card_small", UiLayout.CardFrameK, false);
            return inner;
        }

        void StatusRow(Rect r, Icon icon, string text)
        {
            Ui.Round(r, Palette.Panel2, Palette.Line, 10);
            Icons.Draw(new Rect(r.x + 12, r.center.y - 8, 16, 16), icon, Palette.Gold);
            Ui.Text(new Rect(r.x + 36, r.y, r.width - 46, r.height), text, Ui.FitSize(text, r.width - 46, 13, 11), Palette.Text, FontStyle.Bold);
        }

        // A phase change settled by Core (the understudy, or essence for unused items), told once.
        void HuntOutcomeNote(Game.HuntOutcome o)
        {
            Save();
            if (o.Understudy != null) Toast(Loc.F("hunt.understudy", "The Muster ended · {hero} joins you", ("hero", Hero(o.Understudy.id).ShortName)));
            else if (o.Essence > 0) Toast(Loc.F("hunt.essence", "The Trail ended · unused Hunt items gave {n} essence", ("n", o.Essence)));
        }

        // The Hunt part of a login claim: a Muster day's reward, or the featured hero on day 7.
        void HuntClaimNotes(CalendarClaim c)
        {
            foreach (var (hunt, reward, hero) in c.Hunts)
            {
                Debug.Log($"SBHUNT muster {hunt.Id} logins={G.HuntState(hunt.Id)?.logins.Count} hero={(hero != null ? hero.id : "-")}");
                if (hero == null) { Toast(Loc.F("hunt.muster.toast", "{hunt}: Muster day {day} · {reward}", ("hunt", hunt.Name), ("day", G.HuntState(hunt.Id).logins.Count), ("reward", reward))); continue; }
                var t = Hero(hero.id);
                InfoModal($"{t.ShortName} joins the Hunt", 250, b =>
                {
                    float ph = 110, pw = ph * 0.75f;
                    if (!Portraits.Card(new Rect(b.center.x - pw / 2, b.y + 4, pw, ph), t.Id, Palette.Rarity(t.Rarity))) Ui.ElementBadge(new Rect(b.center.x - 18, b.y + 40, 36, 36), t.Element);
                    Ui.Text(new Rect(b.x, b.y + ph + 12, b.width, 40), Loc.F("hunt.joined.body", "{name} answered the Muster. The Trail is open: earn Hunt Sigils and Hunt Tomes for {short}.", ("name", t.Name), ("short", t.ShortName)), 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                    // Two choices (game design FTUE review): the Trail's best points need the hero in the team, and a new hero never
                    // joins a full team by itself, so "Put in team" comes first.
                    float tap = Mathf.Max(44, Ui.Tap), half = (b.width - 8) / 2;
                    bool inTeam = G.S.team.Contains(hero.uid);
                    if (Ui.Button(new Rect(b.x, b.yMax - tap, half, tap), inTeam ? Loc.T("hunt.joined.inteam", "In your team") : Loc.T("hunt.joined.putinteam", "Put in team"), Ui.Kind.Primary, 14, !inTeam))
                    {
                        var outH = G.PutInTeam(hero, out bool ok);
                        if (ok) { Save(); _lineupKey = ""; Toast(outH != null ? $"{t.ShortName} joins your team in place of {Hero(outH.id).ShortName}" : $"{t.ShortName} joins your team"); }
                    }
                    if (Ui.Button(new Rect(b.x + half + 8, b.yMax - tap, half, tap), Loc.T("hunt.joined.trail", "To the Trail"), Ui.Kind.Secondary, 14)) { CloseModal(); OpenHunt(hunt.Id); }
                });
            }
        }
    }
}
