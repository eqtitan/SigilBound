#if !SB_STORE
// Quick feedback (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// Settings > Send feedback already saves a note, a screenshot and a technical report on the phone. This adds the
// shortcut that makes it a one-gesture loop while you play: hold THREE FINGERS still on the screen for 0.6 s (phone), or
// press F1 (Windows build and the editor). The game itself uses one finger, and the hold only counts when three fingers land
// together and stay still (Core HoldGesture), so taps, drags, resting thumbs and three-finger screenshot swipes don't open it. The screenshot is taken at once, before any window opens, then the normal Send
// feedback window opens on it. The report also gets a "State:" line (screen, battle mode, stage) so the problem can be
// found again, and says so when Developer tools were used in the session. No picture is taken of the Friends screens or
// while a message from Friends is showing (names, codes, chat). A battle waits while the window is open. Nothing is sent by the game; Share/Save work exactly as before.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        readonly HoldGesture _threeFingers = new HoldGesture(3);
        int _fingers; float _fingersMovedDp;
        readonly Dictionary<int, Vector2> _landed = new Dictionary<int, Vector2>();   // where each finger came down

        // Once a frame, before the two holds are asked: how many fingers are down and how far any of them has slid.
        void ReadFingers()
        {
            _fingers = 0; _fingersMovedDp = 0f;
            if (Input.touchCount == 0) { _landed.Clear(); return; }
            float dp = UnityEngine.Screen.dpi > 0 ? UnityEngine.Screen.dpi / 160f : 1f;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { _landed.Remove(t.fingerId); continue; }
                if (t.phase == TouchPhase.Began || !_landed.TryGetValue(t.fingerId, out var from)) { _landed[t.fingerId] = t.position; from = t.position; }
                _fingers++; _fingersMovedDp = Mathf.Max(_fingersMovedDp, (t.position - from).magnitude / dp);
            }
        }

        void UpdateQuickFeedback()
        {
            bool go = Input.GetKeyDown(KeyCode.F1) | _threeFingers.Step(_fingers, _fingersMovedDp, Time.unscaledDeltaTime);
            if (!go || ModalOpen || PhoneCheckRunning || Screen == ScreenId.Intro) return;   // a window is open: its own Cancel comes first
            StartFeedback();   // no toast here: the capture is taken this frame and would show it
        }

        // Other people's names and messages, or the player's friend code, are on the screen: no picture then.
        bool PrivateOnScreen() => FriendsScreen(Screen) || Time.unscaledTime < _privateUntil;
        // Every message from Friends and chat (Online.cs, FriendsScreens.cs) goes through here: it can hold a name or a code, and
        // it stays up after the player has left those screens.
        float _privateUntil;
        public void PrivateToast(string text) { Toast(text); _privateUntil = Time.unscaledTime + 3f; }

        string QuickState()
        {
            var s = "screen " + Screen;
            if (Screen == ScreenId.Battle && Battle != null) s += " · battle " + Battle.SpecLabel + (Battle.InProgress ? " (running)" : " (finished)");
            return s + _launchNote;
        }
    }
}
#endif
