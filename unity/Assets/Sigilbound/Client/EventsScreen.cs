// The Events hub (live ops stage LO1; LIVE_OPS.md G4). Rules in Core/Events.cs and Core/Hunts.cs, layout in Core/EventsLayout.cs
// (checked at every display shape in Tests~ EventTests). One painted card per running event the game can play: its name and
// hook (the narrative lead's owner-approved text, verbatim), plain dates and progress in words, and its button. Tester builds
// also get a preview row that moves this save's event day (never in the Play Store build).
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        Vector2 _eventsScroll;

        void OpenEvents() { _eventsScroll = Vector2.zero; Go(ScreenId.Events); }

        // The event music cue for the screen on show (Sound plays it when its file exists, else the normal track).
        public string EventCue
        {
            get
            {
                if (Screen == ScreenId.Hunt) return "music_event_hunt";
                if (Screen != ScreenId.Events) return null;
                foreach (var e in G.HubEvents()) if (!string.IsNullOrEmpty(e.Music)) return e.Music;
                return null;
            }
        }

        void DrawEvents(Rect area)
        {
            foreach (var o in G.UpdateHunts()) HuntOutcomeNote(o);
            var list = G.HubEvents();
#if SB_STORE
            const bool preview = false;
#else
            const bool preview = true;
#endif
            var page = Ui.ToBox(new Rect(0, 0, area.width, area.height));
            var L = Ui.Landscape ? EventsLayout.Wide(page, Ui.Tap, Mathf.Max(1, list.Count), preview) : EventsLayout.Screen(page, Ui.Tap, Mathf.Max(1, list.Count), preview);
            _eventsScroll = Scroller.Begin(area, _eventsScroll, L.ContentH);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), "Events")) GoBack();
#if !SB_STORE
            // Tester builds: jump this save's event calendar to see later events (no effect once the launch date is set).
            var pr = Ui.ToRect(L.Preview);
            float bw = Ui.Landscape ? 124 : 104;
            string pl = LiveOps.LaunchDate.HasValue ? "Event day" : "Tester tools", pd = $"Day {G.EventDay}"; float plw = pr.width - 2 * bw - 16;
            Plate(new Rect(pr.x, pr.y, plw, pr.height));
            float pin = HuntLayout.PlateInset;
            // Two short lines (v4 build: "Tester tools · day 0" was cut on one line).
            Ui.Text(new Rect(pr.x + pin, pr.y + 3, plw - 2 * pin, pr.height / 2 - 3), pl, Ui.FitSize(pl, plw - 2 * pin, 12, 10), Palette.Dim, FontStyle.Bold);
            Ui.Text(new Rect(pr.x + pin, pr.y + pr.height / 2, plw - 2 * pin, pr.height / 2 - 3), pd, 12, Palette.Text, FontStyle.Bold);
            bool canMove = !LiveOps.LaunchDate.HasValue;
            int backPx = Ui.FitSize(Loc.T("events.preview.back", "Back 7 days"), bw - 16, 13, 10), aheadPx = Ui.FitSize(Loc.T("events.preview.ahead", "Ahead 7 days"), bw - 16, 13, 10); // labels fit the button (phone portrait, first combined build)
            if (Ui.Button(new Rect(pr.xMax - 2 * bw - 8, pr.y, bw, pr.height), Loc.T("events.preview.back", "Back 7 days"), Ui.Kind.Secondary, backPx, canMove && G.EventDay > 0)) { G.SetEventPreviewDay(Mathf.Max(0, G.EventDay - 7)); Save(); }
            if (Ui.Button(new Rect(pr.xMax - bw, pr.y, bw, pr.height), Loc.T("events.preview.ahead", "Ahead 7 days"), Ui.Kind.Secondary, aheadPx, canMove)) { G.SetEventPreviewDay(G.EventDay + 7); Save(); }
#endif
            if (list.Count == 0)
            {
                var r = Ui.ToRect(L.Cards[0]);
                Ui.LockedCard(r, "No events right now", "The next one starts soon. Your daily login and quests carry on as usual.");
            }
            for (int i = 0; i < list.Count; i++) EventCard(Ui.ToRect(L.Cards[i]), list[i]);
            Scroller.End();
            if (L.ContentH > area.height + 1) ScrollFade(area, _eventsScroll.y, L.ContentH);
        }

        void EventCard(Rect r, LiveEvent e)
        {
            bool hunt = e.Kind == EventKind.Hunt; Rect inner;
            if (Ui.Landscape)
            {
                // A picture card: the Hunt's hero, or the lighthouse of the coast road for a login event.
                Ui.Row(r, new Color(0.06f, 0.06f, 0.09f, 0.95f), hunt ? Palette.Rarity(Hero(e.Hero).Rarity) : Palette.Bronze);
                var (ab, xb) = EventsLayout.WideCard(Ui.ToBox(Ui.CardInner(r)));
                var pic = Ui.ToRect(ab); var face = hunt ? Portraits.Get(e.Hero) : null;
                if (face != null) Ui.Picture(pic, face, 0.5f, 0.42f, 0.94f); else Ui.Picture(pic, Skin.Tex("bg_campaign2"), 0.21f, 0.3f, 0.5f);
                Ui.Shade(new Rect(pic.x, pic.yMax - 50, pic.width, 50), 0.6f);
                inner = Ui.ToRect(xb);
            }
            else { Ui.Card(r, hunt); inner = Ui.CardContent(r, hunt); }
            var (tb, hb, ib, gb) = EventsLayout.Card(Ui.ToBox(inner), Ui.Tap);
            Ui.Text(Ui.ToRect(tb), e.Name, Ui.FitSize(e.Name, Ui.ToRect(tb).width, 16, 12, true), Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            string hook = e.Kind == EventKind.Hunt ? Hunts.Hook(e.Id, Hero(e.Hero).ShortName) : e.Hook;
            Ui.Text(Ui.ToRect(hb), hook, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            var launch = G.EventLaunch;
            string ends = LiveOps.DateText(LiveOps.EndDate(e, launch));
            string info; string button; bool enabled = true; System.Action go;
            if (e.Kind == EventKind.Hunt)
            {
                info = $"{HuntCardStatus(e)} · ends by {LiveOps.DateText(launch.AddDays(e.StartDay + Hunts.LastTrailDay))}";
                button = "Open the Hunt"; go = () => OpenHunt(e.Id);
            }
            else
            {
                int n = G.CampaignClaims(e), of = e.Claims.Length;
                info = G.CampaignDone(e) ? $"All {of} logins claimed · thank you" : $"Ends {ends} · {n}/{of} logins";
                // Login campaigns pay through the daily login claim; the button opens the calendar.
                button = G.LoginAvailable && !G.CampaignDone(e) ? "Claim today's login" : "Come back tomorrow";
                enabled = G.LoginAvailable && !G.CampaignDone(e); go = OpenCalendar;
            }
            // A narrow landscape card gives the dates two lines and the button a short word.
            bool slim = Ui.Landscape && inner.width < 260; var ir = Ui.ToRect(ib);
            if (slim && !enabled) button = Loc.T("events.tomorrow", "Tomorrow");
            if (slim) Ui.Text(new Rect(ir.x, ir.y - 14, ir.width, ir.height + 14), info, 12, Palette.Text, FontStyle.Bold, TextAnchor.LowerLeft, true);
            else Ui.Text(ir, info, Ui.FitSize(info, ir.width, 12, 10), Palette.Text, FontStyle.Bold); // full contrast on the dark card (reviewer)
            if (Ui.Button(Ui.ToRect(gb), button, Ui.Kind.Primary, 14, enabled)) go();
        }

        // The login-campaign part of a login claim, told once per campaign.
        void EventClaimNotes(CalendarClaim c)
        {
            foreach (var (ev, reward, claim) in c.Events)
            {
                Debug.Log($"SBEVENT claim {ev.Id} {claim}/{ev.Claims.Length}");
                Toast(Loc.F("events.claim", "{event}: login {claim} of {of} · {reward}", ("event", ev.Name), ("claim", claim), ("of", ev.Claims.Length), ("reward", reward)));
            }
        }
    }
}
