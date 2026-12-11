// One pop-up at a time (QA review #8, P2-24): the first-time tutorial, What's New, the update banner,
// first-time tips and the Act II intro used to draw on their own and could pile up on a first launch.
// The client fills a PopupContext a few times a second and shows only what Next returns. Unity-free so
// Tests~ can check the order.
//
// Order, highest first:
//   1. A save-problem notice (shown at start-up; nothing else until it's closed).
//   2. The tutorial's coach panel: while it is up, nothing else opens.
//   3. A gift's thank-you (Hell's Puzzle for testers, Core/Relics.cs), on Home, outside battle.
//   3b. What's New, on Home only, and never on the very first launch (a new player has nothing to compare).
//   3c. The login calendar (Core/CalendarRenown.cs, RETENTION.md section 6.2), on Home, at most once a day and only while
//       today's reward is unclaimed (owner 2026-12-04; otherwise it opens only from the login card), never on the very
//       first launch (the tutorial owns it).
//   4. The Act II intro, on the campaign map.
//   5. First-time tips (one at a time, in Tips.All order).
//   6. The one-time sky question (Android, after a few cleared stages, on Home, never on a first launch): an in-game
//      line saying why ("Lets the sky show the real sun where you are") before the system's location prompt.
//   5b. The play-data consent question (Client/ConsentScreen.cs), same rules as the sky question. Owed only when an
//      upload service is built in (TelemetryConfig.Upload, false today) and this wording version is unanswered.
//   7. The update banner, last, outside battle, when nothing else is showing.
// Between two pop-ups there is a short gap so a tap meant for the closing one never lands on the next.
namespace Sigilbound.Core
{
    public enum Popup { None, LoadProblem, Gift, WhatsNew, Calendar, Act2Intro, Tip, SkyAsk, UpdateBanner, Consent }

    public struct PopupContext
    {
        public bool ModalOpen;        // any modal is open (the queue's own or a screen's)
        public bool TutorialBlocking; // the tutorial's coach panel is on screen
        public bool FirstLaunch;      // this run started with no save (or after "Reset save")
        public bool InBattle, OnHome, OnMap;
        public bool LoadProblem, GiftPending, WhatsNewPending, Act2Pending, TipPending, UpdateAvailable;
        public bool CalendarPending;  // today's login claim waits and the calendar hasn't opened by itself today
        public bool SkyAskPending;    // the coarse-location question is owed (Client/SkySun.AskPending)
        public bool ConsentPending;   // the play-data question is owed (Core/Telemetry.ShouldAsk)
        public double SinceClose;     // seconds since the last modal closed
    }

    public static class PopupQueue
    {
        public const double Gap = 0.8;
        public static readonly Popup[] Order = { Popup.LoadProblem, Popup.Gift, Popup.WhatsNew, Popup.Calendar, Popup.Act2Intro, Popup.Tip, Popup.Consent, Popup.SkyAsk, Popup.UpdateBanner };

        public static Popup Next(PopupContext c)
        {
            if (c.ModalOpen) return Popup.None;
            if (c.LoadProblem) return Popup.LoadProblem;
            if (c.SinceClose < Gap || c.TutorialBlocking) return Popup.None;
            if (c.GiftPending && c.OnHome && !c.InBattle) return Popup.Gift;
            if (c.WhatsNewPending && !c.FirstLaunch && c.OnHome && !c.InBattle) return Popup.WhatsNew;
            if (c.CalendarPending && !c.FirstLaunch && c.OnHome && !c.InBattle) return Popup.Calendar;
            if (c.Act2Pending && c.OnMap && !c.InBattle) return Popup.Act2Intro;
            if (c.TipPending) return Popup.Tip;
            if (c.ConsentPending && c.OnHome && !c.InBattle && !c.FirstLaunch) return Popup.Consent;
            if (c.SkyAskPending && c.OnHome && !c.InBattle && !c.FirstLaunch) return Popup.SkyAsk;
            if (c.UpdateAvailable && !c.InBattle) return Popup.UpdateBanner;
            return Popup.None;
        }

        // What's New is owed on this launch: there are unseen notes and this isn't the first launch (a first
        // launch marks every note seen instead, so the next update shows only what's new since).
        public static bool WhatsNewOwed(bool firstLaunch, int unseen) => !firstLaunch && unseen > 0;

        // The calendar opens by itself only while today's login reward is unclaimed and it has not opened by itself today
        // (lastAutoDay: the UTC day it last did, kept on the device across launches). Claimed: only the login card opens it.
        public static bool CalendarDue(bool loginAvailable, string lastAutoDay, string today) => loginAvailable && lastAutoDay != today;
    }
}
