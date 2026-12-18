// The UI sound family (audio plan item 2, 2026-12-05; docs/sigilbound/audio/AUDIO_PLAN.md section 4). Plain data so
// Tests~/UiAudioTests.cs checks it outside Unity: which sound each kind of action plays (files: sfx_ui_*, made by
// Tools~/audio/make_ui.py). Until now every button played one tap and every claim the battle coin.
namespace Sigilbound.Core
{
    public static class UiAudio
    {
        public const string Tap = "ui_tap", Back = "ui_back", ToggleOn = "ui_toggle_on", ToggleOff = "ui_toggle_off", Deny = "ui_deny";
        public const string RewardS = "ui_reward_s", RewardM = "ui_reward_m", RewardL = "ui_reward_l";
        public const string LevelUp = "ui_levelup", RankUp = "ui_rankup", Calendar = "ui_calendar", CalendarBig = "ui_calendar_big";
        // Every key above (Sound.Files maps each to sfx_<key>; ui_tap has variants _2 and _3).
        public static readonly string[] All = { Tap, Back, ToggleOn, ToggleOff, Deny, RewardS, RewardM, RewardL, LevelUp, RankUp, Calendar, CalendarBig };

        // The login calendar's claim (CalendarScreens): a milestone day that brings a hero gets the bigger sound.
        public static string CalendarClaim(bool milestone) => milestone ? CalendarBig : Calendar;
    }
}
