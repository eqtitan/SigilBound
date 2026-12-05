// Live ops stage LO1 (docs/sigilbound/design/LIVE_OPS.md sections 4.6 and 7, owner GO 2026-12-05): what the Events hub shows,
// the login campaigns (The Lamplighting, The Night of Lamps, The Turning), and the tester preview day.
// - The event clock is the Hunts' (Core/Hunts.cs EventDay): LiveOps.LaunchDate once set, else the first day the save saw events.
// - A login campaign counts days logged in (not a streak) inside its window: each login-calendar claim while it runs pays its
//   next reward, at most one a UTC day, up to its number of claims.
// - Only the kinds the game can run so far are listed (LiveOps.Playable).
// Saved under the optional "retention" key: "events": [{ id, claims: [dates] }] (SaveCodec).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sigilbound.Core
{
    [Serializable] public sealed class EventSave
    {
        public string id = "";
        public List<string> claims = new List<string>(); // UTC dates of the login campaign's claims, oldest first
    }

    public sealed partial class Game
    {
        List<EventSave> EventList => (S.retention ??= new RetentionSave()).events ??= new List<EventSave>();
        public EventSave EventState(string id) => EventList.FirstOrDefault(e => e.id == id);

        // Events running today that the game can play, newest first; Hunts as VisibleHunts() shows them (a Trail runs past
        // the Hunt's own window, a missed Hunt shows until day 41).
        public List<LiveEvent> HubEvents()
        {
            int d = EventDay;
            var list = VisibleHunts().ToList();
            list.AddRange(LiveOps.ActiveOn(d).Where(e => e.Kind != EventKind.Hunt && LiveOps.Playable.Contains(e.Kind)));
            return list.OrderByDescending(e => e.StartDay).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
        }

        // ---------- login campaigns ----------
        public int CampaignClaims(LiveEvent e) => EventState(e.Id)?.claims.Count ?? 0;
        public bool CampaignDone(LiveEvent e) => CampaignClaims(e) >= (e.Claims?.Length ?? 0);
        // Called by the login-calendar claim (after the Hunts): one claim for every running login campaign.
        public List<(LiveEvent ev, Reward reward, int claim)> EventLogin()
        {
            var paid = new List<(LiveEvent, Reward, int)>();
            string today = HuntToday;
            foreach (var e in LiveOps.ActiveOn(EventDay).Where(x => x.Kind == EventKind.LoginCampaign))
            {
                if (e.Claims == null || CampaignDone(e)) continue;
                var s = EventState(e.Id);
                if (s == null) { s = new EventSave { id = e.Id }; EventList.Add(s); }
                if (s.claims.Contains(today) || (s.claims.Count > 0 && string.CompareOrdinal(today, s.claims[s.claims.Count - 1]) <= 0)) continue; // once a day; a clock set back
                s.claims.Add(today);
                var r = e.Claims[s.claims.Count - 1];
                Grant(r);
                paid.Add((e, r, s.claims.Count));
            }
            return paid;
        }

        // ---------- the tester preview day ----------
        // Tester builds only (Settings, not in SB_STORE): moves this save's event launch so today is event day `day`. Does
        // nothing once LiveOps.LaunchDate is set (the shared calendar). Progress already made stays; a closed Hunt stays closed.
        public bool SetEventPreviewDay(int day)
        {
            if (LiveOps.LaunchDate.HasValue || day < 0 || day > 400) return false;
            var c = HuntClock;
            var today = ParseUtcDate(LoginToday);
            c.launch = today.AddDays(-day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            c.seen = LoginToday; // the guard starts again from today
            return true;
        }
    }
}
