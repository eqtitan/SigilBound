// Settings (the web game's Settings dialog): camera angle, frame rate, graphics quality, promo
// code, and save codes — copy this device's code, or paste one from the web game to carry
// progress over.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        string _promoInput = "", _loadInput = "";
        Vector2 _settingsScroll; float _settingsH = 900;

        public void OpenSettings()
        {
            _settingsScroll = Vector2.zero; TelemetryHooks.Feature("settings");
            Modal("Settings", Mathf.Min(Ui.Safe.height - 40, 740), DrawSettings);
        }

        // Send feedback (Feedback.cs): a note, a kind, a screenshot of the screen behind Settings and the technical report,
        // saved on the phone (feedback/<stamp>/), copied, and on Android shared through the system share sheet. Nothing is
        // sent by the game. The Settings button closes Settings first, so the picture shows what the tester was looking at.
        string _feedback = ""; bool _feedbackErrors = true, _feedbackCheck = true, _feedbackShotOn = true, _feedbackLog = true;
        int _feedbackKind; Texture2D _feedbackShot; Vector2 _feedbackScroll; float _feedbackH = 300;
        string _feedbackScreen = "none";

        void StartFeedback()
        {
            _feedbackScreen = Screen.ToString();
            CloseModal();
            TelemetryHooks.Feature("feedback");
#if !SB_STORE
            if (PrivateOnScreen()) { OpenFeedback(null); Toast("No picture: names or messages were on the screen"); return; }
#endif
            StartCoroutine(Feedback.Capture(OpenFeedback));
        }

        void DropFeedbackShot() { if (_feedbackShot != null) Destroy(_feedbackShot); _feedbackShot = null; }

        void OpenFeedback(Texture2D shot)
        {
            DropFeedbackShot(); _feedbackShot = shot; _feedbackShotOn = shot != null; _feedbackScroll = Vector2.zero;
            bool hasCheck = !string.IsNullOrEmpty(LastPhoneCheck);
            Modal("Send feedback", Mathf.Min(Ui.Safe.height - 40, 560), b =>
            {
                float t = Tap, foot = t + 8;
                // Landscape (short and wide, QA 17+18: the attach rows fell below the fold): two columns, the note and
                // the picture on the left, the kind and the attach rows on the right. Portrait: one column, as before.
                bool wide = Ui.Landscape && b.width >= 460;
                float lw = wide ? (b.width - 12) / 2 : b.width;
                Ui.Text(new Rect(b.x, b.y, lw, wide ? 50 : 36), "What happened, or what would you like? It's saved on this phone and copied; Share sends it where you choose.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                // The note stays outside the scrolling part (typing and dragging don't fight).
                Rect noteR, thumbR = default;
                if (wide)
                {
                    float nTop = b.y + 54, avail = b.yMax - foot - nTop, thumbH = _feedbackShot != null ? Mathf.Min(110, avail * 0.4f) : 0;
                    noteR = new Rect(b.x, nTop, lw, Mathf.Max(60, avail - (thumbH > 0 ? thumbH + 8 : 0)));
                    if (thumbH > 0) thumbR = new Rect(b.x, noteR.yMax + 8, lw, thumbH);
                }
                else
                {
                    float thumbW = _feedbackShot != null ? Mathf.Min(120, b.width * 0.3f) : 0;
                    noteR = new Rect(b.x, b.y + 40, b.width - (thumbW > 0 ? thumbW + 8 : 0), 96);
                    if (thumbW > 0) thumbR = new Rect(b.xMax - thumbW, b.y + 40, thumbW, 96);
                }
                noteR.height = Mathf.Min(noteR.height, SoftKeyboard.Room);   // the whole note box shows above the keyboard
                _feedback = Ui.Field(noteR, "feedback", _feedback, 2000, true);
                if (_feedbackShot != null && thumbR.width > 0)
                {
                    Ui.Round(thumbR, Palette.Well, Palette.Trim, 4);
                    GUI.DrawTexture(new Rect(thumbR.x + 2, thumbR.y + 2, thumbR.width - 4, thumbR.height - 4), _feedbackShot, ScaleMode.ScaleToFit);
                    if (!_feedbackShotOn) Ui.Text(thumbR, "not attached", 11, Palette.Dim, FontStyle.Bold, TextAnchor.MiddleCenter);
                }
                var view = wide ? new Rect(b.x + lw + 12, b.y, lw, b.yMax - foot - b.y) : new Rect(b.x, b.y + 144, b.width, b.yMax - foot - (b.y + 144));
                _feedbackScroll = Scroller.Begin(view, _feedbackScroll, _feedbackH);
                var r = new Rect(0, 0, view.width - 1, view.height); float y = 0;
                // Real check boxes (drawn), not glyphs, in 48 dp rows.
                bool CheckRow(bool on, string label)
                {
                    var cb = new Rect(r.x, y, r.width, t);
                    bool hit = Ui.Button(cb, "", Ui.Kind.Ghost);
                    var box = new Rect(cb.x + 4, cb.center.y - 10, 20, 20);
                    Ui.Round(box, on ? Palette.Gold : Palette.Well, Palette.Trim, 4);
                    if (on) Icons.Draw(new Rect(box.x + 3, box.y + 3, 14, 14), Icon.Check, Palette.Hex("#1a1208"));
                    Ui.Text(new Rect(cb.x + 32, cb.y, cb.width - 32, cb.height), label, 12, Palette.Text);
                    y += t + 2;
                    return hit ? !on : on;
                }
                Ui.Text(new Rect(r.x, y, r.width, 20), "What kind?", 12, Palette.TrimHi, FontStyle.Bold); y += 22;
                Chips(ref y, r, FeedbackStore.CategoryLabels, _feedbackKind, i => _feedbackKind = i);
                if (_feedbackShot != null) _feedbackShotOn = CheckRow(_feedbackShotOn, "Attach this screenshot");
                _feedbackErrors = CheckRow(_feedbackErrors, Feedback.ErrorCount > 0 ? $"Attach the last {Feedback.ErrorCount} error lines" : "Attach recent errors (none so far)");
                if (hasCheck) _feedbackCheck = CheckRow(_feedbackCheck, "Attach the last phone check");
                if (TelemetryHooks.LocalLog) _feedbackLog = CheckRow(_feedbackLog, "Attach my play log");
                _feedbackH = y + 4;
                Scroller.End();
                // Footer: Cancel | Save & copy | Share (Android).
                bool share = Feedback.CanShare; int n = share ? 3 : 2; float w = (b.width - 8 * (n - 1)) / n, by = b.yMax - t;
                if (Ui.Button(new Rect(b.x, by, w, t), "Cancel", Ui.Kind.Secondary, 13)) { CloseModal(); DropFeedbackShot(); }
                int act = Ui.Button(new Rect(b.x + w + 8, by, w, t), share ? "Save" : "Save & copy", share ? Ui.Kind.Secondary : Ui.Kind.Primary, 13) ? 1
                        : share && Ui.Button(new Rect(b.x + 2 * (w + 8), by, w, t), "Share", Ui.Kind.Primary, 13) ? 2 : 0;
                if (act > 0)
                {
                    SoftKeyboard.Close();
                    var saved = Feedback.Save(_feedback, FeedbackStore.Categories[_feedbackKind], _feedbackErrors, hasCheck && _feedbackCheck ? LastPhoneCheck : null,
                        _feedbackShotOn ? _feedbackShot : null, _feedbackScreen, null, TelemetryHooks.LocalLog && _feedbackLog);
                    CloseModal(); DropFeedbackShot();
                    if (saved == null) { Toast("Couldn't save the report. Nothing was lost from your game."); return; }
                    _feedback = ""; _feedbackKind = 0;
                    if (act == 2 && Feedback.Share(saved)) Toast("Report saved. Pick where to send it.");
                    else Toast("Report saved and copied. Paste it in a message to the developer.");
                }
            });
#if !SB_STORE
            if (Screen == ScreenId.Battle) Battle.HoldForWindow();
#endif
        }

        static float Tap => Mathf.Max(44, Ui.Tap);

        // Rows grow with the text size (Settings scrolls): the title's line scales and the note wraps.
        static readonly GUIContent _subGc = new GUIContent();
        void SettingRow(ref float y, Rect b, string title, string sub)
        {
            float g = Ui.TextGrow, th = 22 * g;
            Ui.Text(new Rect(b.x, y, b.width, th), title, 15, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            if (string.IsNullOrEmpty(sub)) { y += th + 4; return; }
            _subGc.text = sub;
            float sh = Mathf.Max(18 * g, Ui.Label(12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true).CalcHeight(_subGc, b.width));
            Ui.Text(new Rect(b.x, y + th - 1, b.width, sh), sub, 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += th + sh + 4;
        }

        // A chip's width: its label at the player's text size plus padding (never narrower than a tap target).
        static float ChipW(string label, Rect b)
        {
            _subGc.text = label;
            float w = Ui.Label(13, null, FontStyle.Bold, TextAnchor.MiddleCenter, false, Ui.SerifCanDraw(label)).CalcSize(_subGc).x + 2 * Ui.ButtonInset(Tap, Ui.Kind.Chip) + 4;
            return Mathf.Min(b.width, Mathf.Max(Tap, w));
        }

        void Chips(ref float y, Rect b, string[] labels, int on, System.Action<int> pick)
        {
            float x = b.x;
            for (int i = 0; i < labels.Length; i++)
            {
                // 48 dp tall chips (UX review #1); the chosen one is gilded (gold frame and label).
                float w = ChipW(labels[i], b);
                if (x + w > b.xMax) { x = b.x; y += Tap + 6; }
                if (Ui.Button(new Rect(x, y, w, Tap), labels[i], i == on ? Ui.Kind.ChipOn : Ui.Kind.Chip, 13)) pick(i);
                x += w + 6;
            }
            y += Tap + 10;
        }

        void Slider(ref float y, Rect b, string title, double value, System.Action<double> set)
        {
            int pct = Mathf.RoundToInt((float)value * 100);
            float th = 22 * Ui.TextGrow;
            Ui.Text(new Rect(b.x, y, b.width - 60, th), title, 15, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(b.xMax - 60, y, 60, th), pct > 0 ? pct + "%" : "Off", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleRight);
            // A visible gold track with its filled part and a 28-unit thumb in a 48 dp tall hit area (UX review #15,
            // art review H5: the stock track was invisible and the thumb 12 px).
            var area = new Rect(b.x, y + th + 2, b.width, Tap);
            var track = new Rect(area.x + 14, area.center.y - 4, area.width - 28, 8);
            Ui.Round(track, Palette.Well, Palette.Bronze, 4);
            if (pct > 0) Ui.Round(new Rect(track.x, track.y, track.width * pct / 100f, track.height), Palette.GoldDark, Palette.Trim, 4);
            var thumbSt = Ui.Style("sliderThumb", () => new GUIStyle { normal = { background = Ui.RoundTex(Palette.Gold, Palette.TrimHi, 14) }, active = { background = Ui.RoundTex(Palette.TrimHi, Palette.Gold, 14) }, fixedWidth = 28, fixedHeight = 28 });
            var barSt = Ui.Style("sliderBar", () => new GUIStyle { fixedHeight = 0, stretchHeight = true, padding = new RectOffset(0, 0, 0, 0), overflow = new RectOffset(0, 0, 0, 0) });
            float v = GUI.HorizontalSlider(area, pct, 0, 100, barSt, thumbSt);
            int nv = Mathf.RoundToInt(v / 5) * 5; // 5% steps like the web slider
            if (nv != pct) { set(nv / 100.0); Save(); }
            y += th + 8 + Tap;
        }

        // The menu's arena again under a new sky (Settings > Sky); a battle in progress keeps its sky until it ends.
        void RebuildArena()
        {
            if (Battle != null && Battle.InProgress) return;
            Arena.Build(Mathf.Min(GameData.Chapters.Length - 1, G.S.cleared / GameData.StagesPerChapter), false);
        }

        // A group heading in Settings: gold serif title with a gold rule under it.
        void SettingGroup(ref float y, Rect b, string title)
        {
            float h = 28 * Ui.TextGrow;
            Ui.Heading(new Rect(b.x, y, b.width, h), title, 18);
            Ui.GoldRule(new Rect(b.x, y + h, b.width, 2));
            y += h + 10;
        }

        // Settings > Accessibility (PLAN step 115; UX review #12 and #16, art review L2). All on this device.
        void DrawAccessibility(ref float y, Rect b)
        {
            SettingGroup(ref y, b, "Accessibility");

            SettingRow(ref y, b, "Text size", "Bigger text everywhere. Text that can't grow in place shrinks to fit, never below Default.");
            Chips(ref y, b, Accessibility.TextSizeNames, Access.TextLevel, i => { Access.TextLevel = i; Toast("Text size: " + Accessibility.TextSizeNames[i]); });

            SettingRow(ref y, b, "Reduce motion", Access.ReduceMotion ? "No screen shake, and menus fade instead of sliding; Titan and lair cinematics hold still shots with gentle cuts." : "Cinematic camera moves, zooms and screen shake as designed.");
            Chips(ref y, b, new[] { "Off", "On" }, Access.ReduceMotion ? 1 : 0, i => { Access.ReduceMotion = i == 1; Toast(i == 1 ? "Reduce motion: on" : "Reduce motion: off"); });

            // Screen shake lives here now (UX review #16: it was 7th in the list); Reduce motion turns it off.
            string[] shakes = { "full", "reduced", "off" };
            SettingRow(ref y, b, "Screen shake", Access.ReduceMotion ? "Off while Reduce motion is on." : "How much the camera moves in and shakes in battle.");
            if (Access.ReduceMotion)
            {
                float x = b.x;
                foreach (var l in new[] { "Full", "Reduced", "Off" }) { float w = ChipW(l, b); Ui.Button(new Rect(x, y, w, Tap), l, l == "Off" ? Ui.Kind.ChipOn : Ui.Kind.Chip, 13, false); x += w + 6; }
                y += Tap + 10;
            }
            else Chips(ref y, b, new[] { "Full", "Reduced", "Off" }, System.Array.IndexOf(shakes, Quality.SavedShake) is int si && si >= 0 ? si : 0, i =>
            {
                Quality.SavedShake = shakes[i]; Toast("Screen shake: " + new[] { "full", "reduced", "off" }[i]);
            });

            SettingRow(ref y, b, "Flash effects", Access.Flash == 0 ? "Crit and ultimate flashes, lightning and bright bursts as designed." : Access.Flash == 1 ? "Dimmer, shorter flashes; lightning doesn't flicker." : "No full-screen flashes or sky lightning; bursts kept dim.");
            Chips(ref y, b, Accessibility.FlashNames, Access.Flash, i => { Access.Flash = i; Toast("Flash effects: " + Accessibility.FlashNames[i].ToLowerInvariant()); });

            SettingRow(ref y, b, "Colour-blind palette", "Element and rarity colours picked for each type. Icons and letters stay.");
            Chips(ref y, b, Accessibility.PaletteShort, Access.ColourMode, i => { Access.ColourMode = i; Toast("Palette: " + Accessibility.PaletteNames[i]); });
            PalettePreview(ref y, b);

            SettingRow(ref y, b, "Hold to confirm", $"How long to hold Release and risky Rank Ups: {Access.HoldSeconds:0.#} s.");
            Chips(ref y, b, Accessibility.HoldNames, Access.HoldLevel, i => { Access.HoldLevel = i; Toast($"Hold to confirm: {Access.HoldSeconds:0.#} s"); });

            SettingRow(ref y, b, "Larger tap targets", Access.LargeTaps ? "Buttons are at least 56 dp." : "Buttons are at least 48 dp.");
            Chips(ref y, b, new[] { "Off", "On" }, Access.LargeTaps ? 1 : 0, i => { Access.LargeTaps = i == 1; Toast(i == 1 ? "Larger tap targets: on" : "Larger tap targets: off"); });

            y += 4;
        }

        // Preview chips for the chosen palette: the five element badges (icon + name) and the five rarity tabs.
        static readonly Element[] _els = { Element.Flame, Element.Gale, Element.Tide, Element.Light, Element.Shadow };
        static readonly Rarity[] _rars = GameData.Rarities;   // all five, Mythical included
        void PalettePreview(ref float y, Rect b)
        {
            float g = Ui.TextGrow, cw = (b.width - 4 * 6) / 5, ch = 30 + 16 * g;
            for (int i = 0; i < 5; i++)
            {
                var r = new Rect(b.x + i * (cw + 6), y, cw, ch);
                Ui.Round(r, Palette.Well, Palette.Element(_els[i]), 10);
                Ui.ElementBadge(new Rect(r.center.x - 12, r.y + 4, 24, 24), _els[i]);
                Ui.Text(new Rect(r.x + 2, r.y + 28, r.width - 4, ch - 30), _els[i].ToString(), 11, Palette.Element(_els[i]), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            y += ch + 6;
            int nr = _rars.Length; float rw = (b.width - (nr - 1) * 6) / nr, rh = 22 * g + 8;
            for (int i = 0; i < nr; i++)
            {
                var r = new Rect(b.x + i * (rw + 6), y, rw, rh);
                Ui.Round(r, Color.Lerp(Palette.Rarity(_rars[i]), Color.black, 0.7f), Palette.Rarity(_rars[i]), 8);
                Ui.Text(new Rect(r.x + 6, r.y, r.width - 12, r.height), Ui.RarityLetter(_rars[i]) + "  " + GameData.RarityShort(_rars[i]), 12, Palette.Rarity(_rars[i]), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            y += rh + 12;
        }

        // The rows scroll (drag) inside the modal; the version line and Done stay pinned below.
        // Settings > Privacy: shown only when an upload service is built in (TelemetryConfig.Upload, false today).
        void DrawPrivacy(ref float y, Rect b)
        {
            SettingGroup(ref y, b, "Privacy");
            bool on = TelemetryHooks.T != null && TelemetryHooks.T.UploadAllowed;
            SettingRow(ref y, b, "Share anonymous play data", on ? ConsentText.Body : "Off. " + ConsentText.Never);
            Chips(ref y, b, new[] { "Off", "On" }, on ? 1 : 0, i => { TelemetryHooks.SetConsent(i == 1); Toast(i == 1 ? "Play data on. Thank you!" : "Play data off"); });
            if (on && Ui.Button(new Rect(b.x, y, Mathf.Min(b.width, 220), Tap), "Reset my analytics ID", Ui.Kind.Secondary, 13)) { TelemetryHooks.ResetId(); Toast("New anonymous ID"); }
            if (on) y += Tap + 10;
        }

        void DrawSettings(Rect outer)
        {
            var view = new Rect(outer.x, outer.y, outer.width, outer.height - 78);
            _settingsScroll = Scroller.Begin(view, _settingsScroll, _settingsH);
            var b = new Rect(0, 0, outer.width - 1, view.height);
            float y = 0;
            var st = G.S.settings;
            DrawAccessibility(ref y, b); // first (UX review #16)
            // Every row sits under a section heading (UI/UX review #7): Audio, Battle, Updates, Display and
            // performance, Help, Account and data, Danger zone.
            SettingGroup(ref y, b, "Audio");
            // Volume sliders (0 = off) that apply instantly, as audio.js.
            Slider(ref y, b, "Music", st.musicVol, v => { st.musicVol = v; Sound.I?.ApplyVolumes(); });
            Slider(ref y, b, "Sound effects", st.sfxVol, v => { st.sfxVol = v; Sound.I?.ApplyVolumes(); });
            var cams = BattleLayout.Cameras;
            SettingGroup(ref y, b, "Battle");
            SettingRow(ref y, b, "Battle view", "Also switchable during battle with the View button.");
            Chips(ref y, b, System.Array.ConvertAll(cams, c => c.Name), System.Array.FindIndex(cams, c => c.Key == BattleLayout.Camera(st.cam).Key), i => { st.cam = cams[i].Key; Save(); Toast("View: " + cams[i].Name); });
            SettingRow(ref y, b, "Show names", Access.ShowNames ? "Every unit's name sits on top of its health box." : "Names show in the turn order, the Status panel and when you tap a unit. Bosses always show theirs.");
            Chips(ref y, b, new[] { "Off", "On" }, Access.ShowNames ? 1 : 0, i => { Access.ShowNames = i == 1; Toast(i == 1 ? "Names in battle: on" : "Names in battle: off"); });

            // The real sun and moon over the arena (Client/SkySun, Core/SolarClock). Saved on this device.
            SettingGroup(ref y, b, "Sky");
            SettingRow(ref y, b, "Real sun at my location", SkySun.Enabled
                ? $"The sun and moon follow your real sky (from {SkySun.SourceLabel()}). Night stops in the story stay night."
                : "Each stage keeps its own painted time of day.");
            Chips(ref y, b, new[] { "On", "Off" }, SkySun.Enabled ? 0 : 1, i =>
            {
                SkySun.Enabled = i == 0; RebuildArena();
                Toast(i == 0 ? "Real sun: on" : "Real sun: off");
            });
            if (SkySun.Enabled)
            {
                SettingRow(ref y, b, "Use my location", SkySun.CanAsk ? SkySun.Why + " " + SkySun.Stays : "This device uses its time zone to place the sun.");
                if (SkySun.CanAsk && Ui.Button(new Rect(b.x, y, ChipW("Use my location", b) + 24, Tap), "Use my location", Ui.Kind.Secondary, 13))
                    StartCoroutine(SkySun.RequestLocation(msg => { RebuildArena(); Toast(msg); }));
                if (SkySun.CanAsk) y += Tap + 10;
            }

            SettingGroup(ref y, b, "Updates");
            if (Updater.Included && (Application.platform == RuntimePlatform.Android || Application.isEditor))
            {
                // In-app updates (PLAN step 34): Auto downloads new builds on Wi-Fi and installs them on the home screen.
                SettingRow(ref y, b, "Updates", Updater.AutoUpdate ? "New builds download on Wi-Fi and install on the home screen." : "An Update now button appears when a new build is out.");
                Chips(ref y, b, new[] { "Auto (Wi-Fi)", "When I tap" }, Updater.AutoUpdate ? 0 : 1, i =>
                {
                    Updater.AutoUpdate = i == 0;
                    Toast(i == 0 ? "Updates: automatic on Wi-Fi" : "Updates: when you tap Update now");
                });
            }

            SettingRow(ref y, b, "What's new", "Notes for every update: new features, fixes and changes.");
            if (Ui.Button(new Rect(b.x, y, 170, Tap), "View notes", Ui.Kind.Secondary, 13)) OpenWhatsNew();
            y += Tap + 10;

            SettingGroup(ref y, b, "Display and performance");
            // Frame rate (owner decision 2026-11-27): 60 by default; the screen's 90/120 Hz as a choice.
            int hz = Quality.HighHz; string fpsMode = Quality.SavedFpsMode(st.fpsCap);
            if (fpsMode == "high" && !Quality.HighAvailable) fpsMode = "60";
            SettingRow(ref y, b, "Frame rate", fpsMode == "high" ? $"{hz} fps: smoothest, uses more battery and runs warmer." : fpsMode == "60" ? "60 fps: smooth (recommended)." : "30 fps keeps the phone cooler and saves battery.");
            string[] modes = Quality.HighAvailable ? new[] { "60", "high", "30" } : new[] { "60", "30" };
            string[] labels = Quality.HighAvailable ? new[] { "60 · Smooth", $"{hz} · Smoothest", "30 · Battery" } : new[] { "60 · Smooth", "30 · Battery" };
            Chips(ref y, b, labels, System.Array.IndexOf(modes, fpsMode) is int mi && mi >= 0 ? mi : 0, i =>
            {
                Quality.SaveFpsMode(modes[i]); st.fpsCap = modes[i] == "30" ? 30 : 60; Save(); Quality.I?.Set(st.quality, modes[i]);
                Toast(modes[i] == "high" ? $"{hz} fps: uses more battery" : modes[i] == "60" ? "60 fps" : "30 fps: cooler and longer battery");
            });
            Ui.Text(new Rect(b.x, y - 6, b.width, 18 * Ui.TextGrow), "Replay and Climb always run at 30 fps.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft);
            y += 14 * Ui.TextGrow;

            if (Background.Supported)
            {
                // Desktop only: Windows used to freeze battles whenever the window lost focus.
                SettingRow(ref y, b, "When the window isn't focused", Background.KeepRunning ? "The game keeps running, so battles, Replay and Climb carry on." : "The game pauses until you click back into it.");
                Chips(ref y, b, new[] { "Keep running", "Pause" }, Background.KeepRunning ? 0 : 1, i =>
                {
                    Background.KeepRunning = i == 0; Toast(i == 0 ? "Keeps running in the background" : "Pauses when not focused");
                });
                if (Background.KeepRunning)
                {
                    SettingRow(ref y, b, "Sound in the background", Background.MuteWhenUnfocused ? "Muted while you're in another window." : "Keeps playing while you're in another window.");
                    Chips(ref y, b, new[] { "Mute", "Keep playing" }, Background.MuteWhenUnfocused ? 0 : 1, i =>
                    {
                        Background.MuteWhenUnfocused = i == 0; Toast(i == 0 ? "Background sound: muted" : "Background sound: on");
                    });
                }
            }

            if (Skin.Any)
            {
                SettingRow(ref y, b, "Painted interface", "The painted frames and buttons, or the classic drawn look.");
                Chips(ref y, b, new[] { "Painted", "Classic" }, Skin.On ? 0 : 1, i => { Skin.On = i == 0; Toast(i == 0 ? "Painted interface" : "Classic interface"); });
            }

            var q = Quality.I;
            string[] qKeys = { "auto", "Ultra", "High", "Medium", "Low" };
            string qSub = st.quality == "auto" ? $"Auto picks what your phone runs smoothly{(q != null ? $" (now: {q.TierName})" : "")}"
                : st.quality == "Ultra" ? "Maximum detail at full resolution. Uses more battery." : "Lower it if battles stutter or the phone gets warm.";
            SettingRow(ref y, b, "Graphics quality", qSub);
            Chips(ref y, b, new[] { "Auto", "Ultra", "High", "Medium", "Low" }, System.Array.IndexOf(qKeys, st.quality), i =>
            {
                st.quality = qKeys[i]; Save(); Quality.I?.Set(st.quality, Quality.SavedFpsMode(st.fpsCap));
                Toast("Graphics: " + (i == 0 ? "Auto" : qKeys[i]));
            });

            SettingRow(ref y, b, "Performance overlay", "Shows frame rate and draw calls. For testing; saved on this device.");
            Chips(ref y, b, new[] { "Off", "On" }, PerfOverlay.Enabled ? 1 : 0, i => PerfOverlay.Enabled = i == 1);

            SettingGroup(ref y, b, "Help");
            SettingRow(ref y, b, "Feedback", "Found a bug or have an idea? Send it to the developer.");
            // Two buttons sharing the row (Replay tutorial was cut off on a 358-wide modal); they stack if it's narrow.
            float hb = (b.width - 8) / 2; bool stackHelp = hb < 140;
            if (Ui.Button(new Rect(b.x, y, stackHelp ? b.width : hb, Tap), "Replay tutorial", Ui.Kind.Secondary, 13)) { Tutorial.Step = 1; CloseModal(); Go(ScreenId.Home); Toast("Tutorial restarted"); }
            if (stackHelp) y += Tap + 6;
            if (Ui.Button(new Rect(stackHelp ? b.x : b.x + hb + 8, y, stackHelp ? b.width : hb, Tap), "Send feedback", Ui.Kind.Primary, 13)) StartFeedback();
            y += Tap + 10;
            int savedReports = Feedback.SavedCount;
            if (savedReports > 0) { Ui.Text(new Rect(b.x, y - 6, b.width, 18), $"{savedReports} report{(savedReports == 1 ? "" : "s")} saved on this phone (the newest {FeedbackStore.Keep} are kept).", 11, Palette.Dim); y += 16; }
#if !SB_STORE
            // Tester builds: the play log (TelemetryHooks.cs). On this phone only; attach it to a report to help balance the game.
            SettingRow(ref y, b, "Play log", TelemetryHooks.LocalLog ? "Recording battles, summons and errors on this phone only (no names or messages). Attach it to a report. Off deletes it."
                : "Off. For testers: keeps a log of battles, summons and errors on this phone only, to attach to a report.");
            Chips(ref y, b, new[] { "Off", "On" }, TelemetryHooks.LocalLog ? 1 : 0, i => { TelemetryHooks.LocalLog = i == 1; if (i == 1) TelemetryHooks.SessionStart(false); Toast(i == 1 ? "Play log on (this phone only)" : "Play log off and deleted"); });
            if (DevTools.Unlocked)   // only on a device where the code was entered (App.DebugMenu.cs)
            {
                SettingRow(ref y, b, "Admin menu", "Cheats and shortcuts to any part of the game. Also the ADMIN button, F2, or four fingers held on the screen.");
                if (Ui.Button(new Rect(b.x, y, b.width, Tap), "Open the admin menu", Ui.Kind.Secondary, 13)) { CloseModal(); OpenDebugMenu(); }
                y += Tap + 10;
            }
#endif
            if (TelemetryConfig.Upload) DrawPrivacy(ref y, b);
            if (Screen != ScreenId.Battle)
            {
                // PLAN step 117: a fixed 60-second sequence measured on this phone; the report is copied (PhoneCheckRun.cs).
                SettingRow(ref y, b, "Phone check", "60 seconds, hands off: plays a set route (team screen, a big battle, the Titan) and measures smoothness, memory and battery. Copies a report for the developer.");
                if (Ui.Button(new Rect(b.x, y, Mathf.Min(b.width, 200), Tap), "Run phone check", Ui.Kind.Secondary, 13)) { TelemetryHooks.Feature("phone_check"); StartPhoneCheck(); }
                y += Tap + 10;
            }

            if (Screen != ScreenId.Battle)
            {
                SettingGroup(ref y, b, "Account and data");
                SettingRow(ref y, b, "Promo code", "Got a code? Enter it here for free rewards.");
                _promoInput = Ui.Field(new Rect(b.x, y, b.width - 108, Tap), "promo", _promoInput, 32, false);
                if (Ui.Button(new Rect(b.xMax - 100, y, 100, Tap), "Redeem", Ui.Kind.Primary, 13))
                {
                    SoftKeyboard.Close();
                    switch (Promo.Redeem(G, _promoInput, out var entry))
                    {
                        case PromoResult.Empty: Toast("Enter a code first."); break;
                        case PromoResult.Invalid: Toast("That code isn't valid."); break;
                        case PromoResult.AlreadyUsed: Toast("You've already used this code."); break;
                        default: Save(); _promoInput = ""; Sound.I?.Play("legendary", 1, 1, 0); Toast($"{entry.Label}: {entry.Reward}"); break;
                    }
                }
                y += Tap + 10;

                SettingRow(ref y, b, "Save code", "Paste a code from the web game to load that progress here. It replaces this device's progress.");
                _loadInput = Ui.Field(new Rect(b.x, y, b.width, 64), "savecode", _loadInput, 200000, true, below: 6 + Tap);
                y += 70;
                float bw = (b.width - 12) / 3;
                if (Ui.Button(new Rect(b.x, y, bw, Tap), "Paste", Ui.Kind.Secondary, 13)) { SoftKeyboard.Close(); _loadInput = GUIUtility.systemCopyBuffer ?? ""; }
                if (Ui.Button(new Rect(b.x + bw + 6, y, bw, Tap), "Load code", Ui.Kind.Primary, 13)) { SoftKeyboard.Close(); ConfirmLoad(); }
                if (Ui.Button(new Rect(b.x + (bw + 6) * 2, y, bw, Tap), "Copy mine", Ui.Kind.Secondary, 13))
                { GUIUtility.systemCopyBuffer = ExportSaveCode(); Toast("Save code copied"); }
                y += Tap + 10;

                // Credits: dedications (owner request, 2026-11-29); the full asset credits ship as Models/CREDITS.md.
                SettingGroup(ref y, b, "Credits");
                foreach (var line in GameData.CreditLines)
                { Ui.Text(new Rect(b.x, y, b.width, 36), line, 12, Palette.Text, FontStyle.Italic, TextAnchor.UpperLeft, true); y += 38; }
                // PLAN step 147: every asset credit and the full licence texts (LicencesScreen.cs).
                float lw = Mathf.Min((b.width - 6) / 2, 200);
                if (Ui.Button(new Rect(b.x, y, lw, Tap), "Licences", Ui.Kind.Secondary, 13)) OpenLicences();
                // Play asks for the privacy policy inside the app as well as on the listing (PLAY_SPECS, READINESS item 7).
                if (Ui.Button(new Rect(b.x + lw + 6, y, lw, Tap), "Privacy policy", Ui.Kind.Secondary, 13)) Application.OpenURL(GameData.PrivacyPolicyUrl);
                y += Tap + 10;

                // Danger zone (UX review #17: "Reset save" sat on Home beside "How to play").
                y += 6;
                SettingGroup(ref y, b, "Danger zone");
                SettingRow(ref y, b, "Reset save", "Start over from the beginning on this device.");
                if (Ui.Button(new Rect(b.x, y, Mathf.Min(b.width, 190), Tap), "Reset save…", Ui.Kind.Danger, 13)) AskResetSave();
                y += Tap + 10;
            }
            _settingsH = y + 8;
            Scroller.End();
            if (_settingsH > view.height + 1) // a hint that there's more below
                GUI.DrawTexture(new Rect(view.x, view.yMax - 18, view.width, 18), Ui.GradientTex(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.45f), null, 2));
            Ui.Text(new Rect(outer.x, outer.yMax - 70, outer.width, 18), $"{Application.productName} v{Application.version}{(Updater.MyBuild > 0 ? $" · build {Updater.MyBuild}" : "")}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
#if !SB_STORE
            VersionHold(new Rect(outer.x, outer.yMax - 76, outer.width, 28));
#endif
            if (Ui.Button(new Rect(outer.x, outer.yMax - 46, outer.width, 44), "Done")) CloseModal();
        }

        // Two steps: Settings > Reset save…, then this confirm. The save goes through SaveStore as usual, so the
        // progress being replaced stays in its rolling backup (sigilbound.save.v1.bak) until the next save.
        void AskResetSave()
        {
            Modal("Reset all progress?", 270, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 100), "This starts a new game on this device: heroes, gear and campaign progress are gone.\n\nCopy your save code first if you might want this game back.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (Ui.Button(new Rect(b.x, b.yMax - 96, b.width, 44), "Copy my save code", Ui.Kind.Secondary, 13)) { GUIUtility.systemCopyBuffer = ExportSaveCode(); Toast("Save code copied"); }
                if (Ui.Button(new Rect(b.x, b.yMax - 46, b.width / 2 - 5, 44), "Cancel", Ui.Kind.Secondary)) OpenSettings();
                if (Ui.Button(new Rect(b.x + b.width / 2 + 5, b.yMax - 46, b.width / 2 - 5, 44), "Reset", Ui.Kind.Danger))
                {
                    Store?.AcceptFresh(); G = new Game(new SaveData()); G.EnsureDaily(); Save(); ClearLineup(); CloseModal();
                    _undo = null; _rp = RosterPanel.None;
                    _firstLaunch = true; MarkChangelogSeen(); // a new player again: no What's New
                    Go(ScreenId.Intro);
                }
            });
        }

        void ConfirmLoad()
        {
            var code = _loadInput.Trim();
            if (code.Length == 0) { Toast("Paste a save code first."); return; }
            var preview = SaveCodec.FromCode(code);
            if (preview == null) { Toast("That code didn't work. Check that you copied all of it."); return; }
            Modal("Load this save?", 250, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 110),
                    $"{preview.heroes.Count} heroes · campaign {preview.cleared}/{GameData.TotalStages} · {Ui.Fmt(preview.gold)} gold" +
                    (string.IsNullOrEmpty(preview.playerName) ? "" : $"\nPlayer: {preview.playerName}") +
                    "\n\nThis replaces the progress on this device.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (Ui.Button(new Rect(b.x, b.yMax - 46, b.width / 2 - 5, 44), "Cancel", Ui.Kind.Secondary)) OpenSettings();
                if (Ui.Button(new Rect(b.x + b.width / 2 + 5, b.yMax - 46, b.width / 2 - 5, 44), "Load"))
                {
                    if (ImportSaveCode(code)) { _loadInput = ""; CloseModal(); Toast("Save loaded"); }
                    else Toast("That code didn't work. Check that you copied all of it.");
                }
            });
        }
    }
}
