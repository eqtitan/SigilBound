// The phone's on-screen keyboard. In landscape it covers more than half the screen, and it opened over the box being typed in,
// so nobody could see their text or the button under it (owner, 2026-12-24, "Enter code"). While a text box is being typed in,
// the screen it sits on moves up so the box and the button that uses it stay above the keyboard (UiLayout.KeyboardLift).
// Every text box in the game goes through Ui.Field or Ui.Typed, which report here.
using System;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class SoftKeyboard
    {
        // -sbKeyboard=0.55: a desktop player acts as if a keyboard covered that share of the screen whenever a text box has the
        // focus, and paints it, so pictures of the typing screens can be made without a phone.
        public static readonly float Pretend = PretendArg();
        public static float Lift { get; private set; }    // layout units the screen being typed on is moved up
        public static bool Showing { get; private set; }  // a text box has the keyboard open
        static bool _reported; static float _want, _since, _share, _nextLook;

        // The top of the keyboard in layout units (the bottom of the screen when it is closed).
        public static float Top => Showing ? Ui.H * (1 - Share()) : Ui.H;
        // The tallest a text box can be and still show whole above the keyboard.
        public static float Room => Showing && Share() > 0 ? UiLayout.KeyboardRoom(Ui.Safe.y, Top) : float.MaxValue;

        // Called right after a text box is drawn. below: units under it that must stay in view too (its button).
        public static void Report(Rect r, string name, float below)
        {
            if (Event.current.type != EventType.Repaint || GUI.GetNameOfFocusedControl() != name) return;
            if (Pretend <= 0 && Editor()?.keyboardOnScreen == null) return;
            if (!Showing) { Showing = true; _since = Time.unscaledTime; _share = 0; _nextLook = 0; }
            _reported = true;
            // Where the box is in layout units, before the lift. Inside a scroll view GUIToScreenPoint scales the point first and then
            // adds the view's offset unscaled, so only the offset is taken from it.
            var at = new Vector3(r.x, r.y, 0);
            float top = r.y + GUIUtility.GUIToScreenPoint(at).y - GUI.matrix.MultiplyPoint3x4(at).y;
            _want = Share() > 0 ? UiLayout.KeyboardLift(top, r.height, below, Ui.Safe.y, Top, Ui.H) : 0;
        }

        // Once per frame, after everything is drawn. The screen never moves under a finger that is down: a tap on a button also
        // closes the keyboard, and the button would slip away before the finger comes up.
        public static void EndFrame()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!_reported) { Showing = false; _want = 0; }
            _reported = false;
            if (!Input.GetMouseButton(0)) Lift = _want;
            if (Pretend > 0 && Showing) GUI.DrawTexture(new Rect(0, Screen.height * (1 - Pretend), Screen.width, Screen.height * Pretend), Ui.Solid(new Color(0.12f, 0.12f, 0.14f)));
        }

        // Closes the keyboard and lets go of the text box. Call it when a button uses or replaces the text: while the keyboard is
        // open Unity copies its text over ours every frame, so a cleared or pasted box would change straight back. A dialog that
        // opens or closes calls it too: Unity may give a text box in the next dialog the same number, and with it the open keyboard.
        public static void Close()
        {
            if (!Showing) return;
            var ed = Editor();
            if (ed?.keyboardOnScreen != null) { ed.keyboardOnScreen.active = false; ed.keyboardOnScreen = null; }
            GUIUtility.keyboardControl = 0;
        }

        static TextEditor Editor() => GUIUtility.keyboardControl == 0 ? null : GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;

        // The share of the screen the keyboard covers now.
        static float Share()
        {
            if (Pretend > 0) return Pretend;
            float now = Time.unscaledTime;
            if (now >= _nextLook) { _nextLook = now + 0.1f; _share = Measure(); }
            return UiLayout.KeyboardShare(_share, now - _since, Ui.Landscape);
        }

        static float PretendArg()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-sbKeyboard=", StringComparison.Ordinal) && float.TryParse(a.Substring(12), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return Mathf.Clamp(v, 0, 0.8f);
            return 0;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Unity's own TouchScreenKeyboard.area is empty on Android, so the window is asked: what part of it is still visible, and
        // on Android 11 and newer how tall the keyboard is. 0 when neither says (KeyboardShare then uses a usual size).
        static bool _failed;
        static float Measure()
        {
            if (_failed) return 0;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = act.Call<AndroidJavaObject>("getWindow"))
                using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                using (var seen = new AndroidJavaObject("android.graphics.Rect"))
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    int full = view.Call<int>("getHeight");
                    if (full <= 0) return 0;
                    view.Call("getWindowVisibleDisplayFrame", seen);
                    int covered = full - seen.Get<int>("bottom");
                    if (ver.GetStatic<int>("SDK_INT") >= 30)
                        using (var insets = view.Call<AndroidJavaObject>("getRootWindowInsets"))
                            if (insets != null)
                                using (var type = new AndroidJavaClass("android.view.WindowInsets$Type"))
                                using (var ime = insets.Call<AndroidJavaObject>("getInsets", type.CallStatic<int>("ime")))
                                    covered = Mathf.Max(covered, ime.Get<int>("bottom"));
                    return covered / (float)full;
                }
            }
            catch (Exception e) { _failed = true; Debug.LogWarning("SBKEYBOARD: its height can't be read: " + e.GetType().Name); return 0; }
        }
#else
        static float Measure() => 0;
#endif
    }
}
