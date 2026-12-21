#if !SB_STORE
// Quick feedback (tester builds only; the Play Store build, SB_STORE, doesn't compile this file: StoreBuildTests).
// Settings > Send feedback already saves a note, a screenshot and a technical report on the phone. This adds the
// shortcut that makes it a one-gesture loop while you play: hold THREE FINGERS on the screen for 0.6 s (phone), or press
// F1 (Windows build and the editor). The screenshot is taken at once, before any window opens, then the normal Send
// feedback window opens on it. The report also gets a "State:" line (screen, battle mode, stage) so the problem can be
// found again. Nothing is sent by the game; Share/Save work exactly as before.
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        const float QuickHoldSeconds = 0.6f;
        float _quickHold; bool _quickFired;

        void UpdateQuickFeedback()
        {
            if (Feedback.StateProvider == null) Feedback.StateProvider = QuickState;
            bool go = Input.GetKeyDown(KeyCode.F1);
            if (Input.touchCount >= 3)
            {
                _quickHold += Time.unscaledDeltaTime;
                if (_quickHold >= QuickHoldSeconds && !_quickFired) { _quickFired = true; go = true; }
            }
            else { _quickHold = 0f; _quickFired = false; }
            if (!go || ModalOpen || Screen == ScreenId.Intro) return;   // a window is open: its own Cancel comes first
            StartFeedback();   // no toast here: the capture is taken this frame and would show it
        }

        string QuickState()
        {
            var s = "screen " + Screen;
            if (Screen == ScreenId.Battle && Battle != null) s += " · battle " + Battle.SpecLabel + (Battle.InProgress ? " (running)" : " (finished)");
            return s + _launchNote;
        }
    }
}
#endif
