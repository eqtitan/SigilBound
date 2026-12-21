// "Send feedback" (Settings > Help): there is no feedback server. The tester's note, a kind (bug, looks, balance...),
// a screenshot of the screen behind Settings and a technical report (build, device, OS, graphics, the last errors, the
// last phone check, the play log if it is on) are saved on the phone under
//   <persistentDataPath>/feedback/<yyyyMMdd-HHmmss>/report.txt (+ shot.jpg, + playlog.jsonl)
// The newest 20 reports are kept (Core/Playtest.cs FeedbackStore). The report text is copied to the clipboard, and on
// Android "Share" opens the system share sheet with the text and the screenshot, so the tester picks where it goes
// (the tester chat, email...). Nothing is sent by the game itself, and the picture is shared from the game's own cache
// through Plugins/Android/SigilboundShareProvider.java: it never goes into the phone's Pictures folder or gallery.
// Errors and exceptions are kept in a small ring
// buffer from game start. Design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Feedback
    {
        const int Keep = 20;
        static readonly LinkedList<string> _errors = new LinkedList<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog; DropShareCopy(); }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            var line = $"[{DateTime.Now:HH:mm:ss}] {type}: {msg}";
            if (type == LogType.Exception && !string.IsNullOrEmpty(stack))
            {
                line += "\n    " + stack.Split('\n')[0].Trim();
                line += "\n    hash " + CrashHash.Of(msg, stack).Hash;   // the same hash the play log uses, so reports group
            }
            lock (_errors) { _errors.AddLast(line.Length > 600 ? line.Substring(0, 600) : line); while (_errors.Count > Keep) _errors.RemoveFirst(); }
        }

        public static int ErrorCount { get { lock (_errors) return _errors.Count; } }

#if !SB_STORE
        // Tester builds set this (App.QuickFeedback.cs) so a report says where the game was: screen, battle, stage. Never personal data.
        public static Func<string> StateProvider;
        static string Where() { try { return StateProvider?.Invoke(); } catch (Exception) { return null; } }
#endif
        public static string BuildLabel => Updater.MyBuild > 0 ? Updater.MyBuild.ToString() : "dev";

        public static string Report(string note, bool withErrors, string phoneCheck = null, string category = "other", string screen = "none", bool shot = false, string tester = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Sigilbound feedback");
            sb.Append(FeedbackStore.Header(BuildLabel, category, screen, shot, tester));
            sb.AppendLine($"When: {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine($"Version: {Application.version}");
            sb.AppendLine($"Device: {SystemInfo.deviceModel} · {SystemInfo.operatingSystem}");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} · RAM {SystemInfo.systemMemorySize} MB · screen {UnityEngine.Screen.width}x{UnityEngine.Screen.height}");
            if (Quality.I != null) sb.AppendLine($"Graphics: {Quality.I.TierName} · fps {Quality.I.FpsMode} · display {Quality.DisplayHz} Hz");
#if !SB_STORE
            sb.AppendLine("State: " + DevTools.State(Where()));   // a session with cheats says so first (Core/DevTools.cs)
#endif
            if (withErrors)
            {
                sb.AppendLine();
                lock (_errors)
                {
                    sb.AppendLine(_errors.Count == 0 ? "Recent errors: none" : $"Recent errors ({_errors.Count}):");
                    foreach (var e in _errors) sb.AppendLine(e);
                }
            }
            if (!string.IsNullOrEmpty(phoneCheck))
            {
                sb.AppendLine();
                sb.Append(phoneCheck.TrimEnd()).AppendLine(); // Settings > Run phone check (Core/PhoneCheck.cs)
            }
            sb.AppendLine();
            sb.AppendLine("Note:");   // free text last: the summary tool reads the header lines above it (FeedbackStore.ReadHeader)
            sb.AppendLine(string.IsNullOrWhiteSpace(note) ? "(no message)" : note.Trim());
            return sb.ToString();
        }

        // Older entry point (text only): copies the report and saves it to feedback.txt; returns where (or null).
        public static string Send(string note, bool withErrors, string phoneCheck = null)
        {
            var text = Report(note, withErrors, phoneCheck);
            GUIUtility.systemCopyBuffer = text;
            try { var p = Path.Combine(Application.persistentDataPath, "feedback.txt"); File.WriteAllText(p, text); return p; }
            catch (Exception) { return null; }
        }

        // ---------- screenshot ----------
        // Grabs the screen at the end of this frame (call it with the Settings modal already closed, so the picture is the
        // screen the tester was looking at), scaled down to FeedbackStore.ShotMaxWidth. done(null) when it fails.
        public static IEnumerator Capture(Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            Texture2D full = null, small = null;
            try
            {
                full = ScreenCapture.CaptureScreenshotAsTexture();
                if (full == null) { done(null); yield break; }
                int w = full.width, h = full.height;
                if (w > FeedbackStore.ShotMaxWidth) { h = Mathf.RoundToInt(h * (FeedbackStore.ShotMaxWidth / (float)w)); w = FeedbackStore.ShotMaxWidth; }
                var rt = RenderTexture.GetTemporary(w, h, 0);
                Graphics.Blit(full, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                small = new Texture2D(w, h, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply(false);
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            }
            catch (Exception) { if (small != null) UnityEngine.Object.Destroy(small); small = null; }
            finally { if (full != null) UnityEngine.Object.Destroy(full); }
            done(small);
        }

        // ---------- saved reports ----------
        public static string Root => Path.Combine(Application.persistentDataPath, "feedback");

        public sealed class Saved { public string Folder, Text, ShotPath; }

        // Writes report.txt (+ shot.jpg, + playlog.jsonl), keeps the newest 20 reports, copies the text. null on failure.
        public static Saved Save(string note, string category, bool withErrors, string phoneCheck, Texture2D shot, string screen, string tester, bool withPlayLog)
        {
            try
            {
                Directory.CreateDirectory(Root);
                var name = FeedbackStore.FolderName(DateTime.Now);
                var dir = Path.Combine(Root, name);
                for (int i = 1; Directory.Exists(dir) && i < 60; i++) dir = Path.Combine(Root, FeedbackStore.FolderName(DateTime.Now.AddSeconds(i)));
                Directory.CreateDirectory(dir);
                string shotPath = null;
                if (shot != null) { shotPath = Path.Combine(dir, "shot.jpg"); File.WriteAllBytes(shotPath, shot.EncodeToJPG(FeedbackStore.ShotJpegQuality)); }
                var text = Report(note, withErrors, phoneCheck, category, screen, shotPath != null, tester);
                File.WriteAllText(Path.Combine(dir, "report.txt"), text);
                if (withPlayLog) { var log = TelemetryHooks.LocalLogText(); if (!string.IsNullOrEmpty(log)) File.WriteAllText(Path.Combine(dir, "playlog.jsonl"), log); }
                foreach (var old in FeedbackStore.Prune(ListFolders())) { try { Directory.Delete(Path.Combine(Root, old), true); } catch (Exception) { } }
                GUIUtility.systemCopyBuffer = text;
                TelemetryHooks.FeedbackSaved(shotPath != null);
                return new Saved { Folder = dir, Text = text, ShotPath = shotPath };
            }
            catch (Exception) { return null; }
        }

        public static List<string> ListFolders()
        {
            var r = new List<string>();
            try { if (Directory.Exists(Root)) foreach (var d in Directory.GetDirectories(Root)) r.Add(Path.GetFileName(d)); } catch (Exception) { }
            return r;
        }

        public static int SavedCount { get { int n = 0; foreach (var f in ListFolders()) if (FeedbackStore.IsReportFolder(f)) n++; return n; } }

        // ---------- share ----------
        public static bool CanShare => Application.platform == RuntimePlatform.Android;

        // Android share sheet with the report text and, when there is one, the screenshot. The picture is copied into the
        // game's own cache (feedback-share.jpg) and handed over as content://<package>.sbshare/feedback-share.jpg by
        // SigilboundShareProvider (not exported; the intent grants the chosen app read access to that one URI). Nothing is
        // written to the phone's shared storage, and no permission is needed on any Android version. The tester chooses
        // the app; nothing is sent until they do. If the copy fails, the text goes alone.
        public const string ShareFile = "feedback-share.jpg";   // SigilboundShareProvider.FILE
        public static string ShareCopyPath => Path.Combine(Application.temporaryCachePath, ShareFile);
        static void DropShareCopy() { try { if (File.Exists(ShareCopyPath)) File.Delete(ShareCopyPath); } catch (Exception) { } }

        public static bool Share(Saved s)
        {
            if (s == null || !CanShare) return false;
#if UNITY_ANDROID
            try
            {
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                {
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", "Sigilbound feedback (build " + BuildLabel + ")");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", s.Text);
                    AndroidJavaObject uri = s.ShotPath != null ? ShareUri(act, s.ShotPath) : null;
                    if (uri != null)
                    {
                        intent.Call<AndroidJavaObject>("setType", "image/jpeg");
                        intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", uri);
                        intent.Call<AndroidJavaObject>("addFlags", 1); // FLAG_GRANT_READ_URI_PERMISSION
                    }
                    else intent.Call<AndroidJavaObject>("setType", "text/plain");
                    using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Share feedback"))
                        act.Call("startActivity", chooser);
                    uri?.Dispose();
                }
                return true;
            }
            catch (Exception) { return false; }
#else
            return false;
#endif
        }

#if UNITY_ANDROID
        static AndroidJavaObject ShareUri(AndroidJavaObject act, string path)
        {
            try
            {
                File.Copy(path, ShareCopyPath, true);   // the app's own cache: private, never in the gallery
                string pkg = act.Call<string>("getPackageName");
                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                    return uriClass.CallStatic<AndroidJavaObject>("parse", "content://" + pkg + ".sbshare/" + ShareFile);
            }
            catch (Exception) { return null; }
        }
#endif
    }
}
