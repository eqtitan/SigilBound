// In-game update check, like the web app's update.js and the Godot demo's Updater.
// On launch, every 5 minutes while the app is in front, and whenever it comes back to the
// foreground, it reads the "unity-latest" GitHub release. When that release holds a newer build
// for THIS platform (Sigilbound-Unity-<ver>-build<N>.apk on Android, Sigilbound-Windows-<ver>-
// build<N>.zip on Windows), a small banner with a Download button appears at the top of the
// screen, without a restart. It starts itself (no scene setup) and draws its own banner, so it
// works on every screen. Disabled in the editor and in local builds without a build number.
// Windows updates in place (a PowerShell helper). Android (PLAN step 34) downloads the APK and
// installs it through PackageInstaller (Plugins/Android/SigilboundUpdateInstaller.java): one tap
// on Android's confirmation the first time, silent later on Android 12+. With Auto-update on (the
// default; Settings), new builds download on Wi-Fi and install on the home screen, never mid-battle.
// Play Store builds (define SB_STORE) leave this whole file out: UpdaterStore.cs stands in with no
// download or install path at all (Play doesn't allow apps to install their own updates). The
// decisions (newest asset, newer build, valid package) are in Core/UpdateCheck.cs, tested in Tests~.
#if !SB_STORE
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class Updater : MonoBehaviour
    {
        const string ReleaseApi = "https://api.github.com/repos/eqtitan/SigilBound/releases/tags/unity-latest";
        const string Download = "https://github.com/eqtitan/SigilBound/releases/download/unity-latest/";
        const float PollSeconds = 300f, MinGapSeconds = 120f;

        public static int MyBuild { get; private set; }
        public static int LatestBuild { get; private set; }
        public static string LatestVersion { get; private set; } = "";
        public const bool Included = true; // Settings shows the update options
        static string _latestFile; // the exact versioned asset found (e.g. Sigilbound-Unity-0.21.1-build23.apk)
        static long _latestSize;   // its size from the release (0 = unknown): a download of any other size is not installed

        float _lastCheck = -999f;
        bool _busy, _dismissed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            return; // the editor (Play Store builds don't compile this file at all)
#else
            var info = Resources.Load<TextAsset>("BuildInfo"); // written by BuildScript at build time
            if (info == null || !int.TryParse(info.text.Trim(), out var n) || n <= 0) return;
            if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.WindowsPlayer) return;
            MyBuild = n;
            var go = new GameObject("Sigilbound Updater");
            DontDestroyOnLoad(go);
            go.AddComponent<Updater>();
#endif
        }

        static UpdatePlatform Platform => Application.platform == RuntimePlatform.Android ? UpdatePlatform.Android : UpdatePlatform.Windows;

        // Download the exact versioned file the check found: the fixed-name copy can briefly go missing
        // while two builds publish over each other (that gave the owner a 404).
        static string FileUrl => Download + (_latestFile ?? (Application.platform == RuntimePlatform.Android ? "Sigilbound-Unity.apk" : "Sigilbound-Windows.zip"));

        const string RelaunchClass = "com.sigilbound.updater.SigilboundRelaunchReceiver";

        void Start()
        {
            // Back after an update (SigilboundRelaunchReceiver reopened the game, or the player tapped its notice):
            // the "Sigilbound updated: tap to open" notice is done.
            if (Application.platform == RuntimePlatform.Android)
                try { using (var cls = new AndroidJavaClass(RelaunchClass)) cls.CallStatic("clearNotice", CurrentActivity()); } catch (Exception) { }
            StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            yield return new WaitForSecondsRealtime(3f);
            while (true)
            {
                Check(true);
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus) Check(false);
            if (focus && _awaitPermission) PermissionReturned();
        }

        void Check(bool force)
        {
            if (_busy) return;
            if (!force && Time.realtimeSinceStartup - _lastCheck < MinGapSeconds) return;
            _lastCheck = Time.realtimeSinceStartup;
            StartCoroutine(Fetch());
        }

        IEnumerator Fetch()
        {
            _busy = true;
            using (var req = UnityWebRequest.Get(ReleaseApi))
            {
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("User-Agent", "Sigilbound-Unity");
                req.timeout = 15;
                yield return req.SendWebRequest();
                _busy = false;
                if (req.result != UnityWebRequest.Result.Success) yield break; // offline or rate-limited: try later
                var latest = UpdateCheck.Parse(req.downloadHandler.text, Platform);
                if (UpdateCheck.IsNewer(latest, MyBuild))
                {
                    if (latest.Build != LatestBuild) { _dismissed = false; _autoTried = false; _autoBlocked = false; _failText = null; _linkMode = false; } // a newer build than the one dismissed
                    LatestBuild = latest.Build; LatestVersion = latest.Version; _latestFile = latest.File; _latestSize = latest.Size;
                    // Auto-update (Android): fetch it in the background while on Wi-Fi.
                    if (Application.platform == RuntimePlatform.Android && AutoUpdate && !_autoTried && _installing == null && !_installStarted
                        && _apkBuild != LatestBuild && Application.internetReachability == NetworkReachability.ReachableViaLocalAreaNetwork)
                    { _autoTried = true; StartCoroutine(DownloadApk(true)); }
                }
                else LatestBuild = 0;
            }
        }

        // The banner is drawn by App at the very end of its OnGUI (Overlay), so it is always the last thing
        // painted and gets clicks first. Relying on GUI.depth across two MonoBehaviours let the screen paint
        // over it on Windows after a bottom-nav click (owner report 2026-11-28). This OnGUI only runs the
        // banner when there is no App (e.g. a test scene).
        static Updater _i;
        public static void Overlay() { if (_i != null) _i.DrawBanner(); }
        void Awake() => _i = this;
        void OnGUI() { if (!App.Running) DrawBanner(); }

        void DrawBanner()
        {
            if (Event.current.type == EventType.Repaint) Ui.BannerShield = null;   // set again below while it shows
            if (LatestBuild <= 0 || _dismissed) return;
            // One pop-up at a time (QA review #8): the banner waits while a modal, the tutorial, a tip or a
            // battle is on screen (App.UpdateBannerAllowed, from Core/PopupQueue).
            if (_app == null) _app = FindAnyObjectByType<App>();
            if (_app != null && !_app.UpdateBannerAllowed && _installing == null) return;
            // Drawn in Ui units with the shared panel and buttons (UI/UX review #17: it had its own pixel scale,
            // 0.42x the UI at 4K, a 36-pixel close and its own button look), below the top bar inside the safe area,
            // so it no longer covers the currencies and the menu button.
            Ui.Begin(true);
            var sc = Ui.SafeContent(16);
            float tap = Mathf.Max(44, Ui.Tap);
            string sub = _installing != null ? _installing : _failText != null ? _failText : $"v{LatestVersion} · build {LatestBuild} (you have build {MyBuild})";
            bool tall = sub.Length > 60; // long reasons (e.g. the Samsung Auto Blocker hint) wrap onto more lines
            float h = tall ? 108 : Mathf.Max(68, tap + 16), w = Mathf.Min(sc.width, 600);
            var r = new Rect(sc.center.x - w / 2, Ui.Safe.y + 44 + 8, w, h);
            if (Event.current.type == EventType.Repaint) Ui.BannerShield = Ui.ToPixels(r);
            bool wasTop = Ui.OnTop; Ui.OnTop = true;
            Ui.Panel(r, new Color(0.08f, 0.06f, 0.11f, 0.97f), Palette.Gold, 12);
            float btnW = 136, closeW = tap;
            var close = new Rect(r.xMax - closeW - 4, r.y + (h - tap) / 2, closeW, tap);
            var btn = new Rect(close.x - btnW - 8, r.y + (h - tap) / 2, btnW, tap);
            Ui.Text(new Rect(r.x + 14, r.y + 8, btn.x - r.x - 22, 24), "Update available", 17, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(r.x + 14, r.y + 34, btn.x - r.x - 22, h - 40), sub, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, tall);
            if (_installing != null)
            {
                // Download progress bar in place of the button.
                Ui.Bar(new Rect(btn.x, btn.center.y - 6, btn.width, 12), _progress, Palette.Gold);
            }
            else if (Ui.Button(btn, _linkMode ? "Download" : "Update now", Ui.Kind.Primary, 15))
            {
                if (_linkMode) Application.OpenURL(FileUrl); // the in-game install failed: the browser download still works
                else if (Application.platform == RuntimePlatform.WindowsPlayer) StartCoroutine(UpdateWindows());
                else if (Application.platform == RuntimePlatform.Android) StartCoroutine(UpdateAndroid());
                else Application.OpenURL(FileUrl);
            }
            if (Ui.Button(close, "", Ui.Kind.Ghost)) _dismissed = true;
            Icons.Draw(new Rect(close.center.x - 9, close.center.y - 9, 18, 18), Icon.Close, Palette.Text);
            Ui.OnTop = wasTop;
            GUI.matrix = Matrix4x4.identity;
        }

        // ---------- Windows: update in place ----------
        // Downloads the new zip, then hands over to a hidden PowerShell helper that waits for the
        // game to close, unpacks the zip over this install folder (no second copy kept), deletes the
        // download and starts the new build. Progress is saved in PlayerPrefs (the Windows
        // registry), not in the game folder, so it carries over. Any failure falls back to the link.
        string _installing; float _progress;

        IEnumerator UpdateWindows()
        {
            _installing = "Downloading the update…"; _progress = 0;
            string work = Path.Combine(Path.GetTempPath(), "sigilbound-update");
            string zip = Path.Combine(work, "Sigilbound-Windows.zip");
            try { if (Directory.Exists(work)) Directory.Delete(work, true); Directory.CreateDirectory(work); }
            catch (System.Exception) { Fallback(); yield break; }
            using (var req = new UnityWebRequest(FileUrl, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
                req.SetRequestHeader("User-Agent", "Sigilbound-Unity");
                var op = req.SendWebRequest();
                while (!op.isDone) { _progress = req.downloadProgress; yield return null; }
                if (req.result != UnityWebRequest.Result.Success) { Fallback(); yield break; }
            }
            if (!PackageOk(zip)) { Fallback(); yield break; } // an error page or a cut-off download is never unpacked
            _progress = 1; _installing = "Installing… the game will restart.";
            yield return null;
            try
            {
                string dir = Path.GetDirectoryName(Application.dataPath); // the folder holding Sigilbound.exe
                string exe = Path.Combine(dir, "Sigilbound.exe");
                if (!File.Exists(exe)) exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                string Q(string v) => "'" + v.Replace("'", "''") + "'";
                string ps1 = Path.Combine(Path.GetTempPath(), "sigilbound-update.ps1");
                File.WriteAllText(ps1,
                    "$ErrorActionPreference = 'SilentlyContinue'\r\n" +
                    $"Wait-Process -Id {System.Diagnostics.Process.GetCurrentProcess().Id} -Timeout 60\r\n" +
                    $"$x = Join-Path {Q(work)} 'x'\r\n" +
                    $"Expand-Archive -LiteralPath {Q(zip)} -DestinationPath $x -Force\r\n" +
                    "$src = Get-ChildItem -LiteralPath $x -Directory | Select-Object -First 1\r\n" +
                    "if ($src -and (Test-Path (Join-Path $src.FullName 'Sigilbound.exe'))) {\r\n" +
                    $"  robocopy $src.FullName {Q(dir)} /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null\r\n" +
                    "}\r\n" +
                    $"Remove-Item -LiteralPath {Q(work)} -Recurse -Force\r\n" +
                    $"Start-Process -FilePath {Q(exe)}\r\n");
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1}\"")
                { UseShellExecute = false, CreateNoWindow = true };
                System.Diagnostics.Process.Start(psi);
            }
            catch (System.Exception e) { Debug.LogWarning("Sigilbound: in-place update failed: " + e.Message); Fallback(); yield break; }
            Application.Quit();
        }

        // ---------- Android: download, then install through PackageInstaller ----------
        public static bool AutoUpdate
        {
            get => PlayerPrefs.GetInt("sb.autoUpdate", 1) == 1;
            set { PlayerPrefs.SetInt("sb.autoUpdate", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        const string InstallerClass = "com.sigilbound.updater.SigilboundUpdateInstaller";
        string _apkPath; int _apkBuild;
        // Samsung's Auto Blocker (One UI 6+) stops every install that isn't from the Play Store or Galaxy
        // Store, ours included, and tells the app nothing. On Samsung phones the banner says how to turn it off.
        static bool Samsung => SystemInfo.deviceModel.IndexOf("samsung", StringComparison.OrdinalIgnoreCase) >= 0 || SystemInfo.deviceModel.StartsWith("SM-", StringComparison.Ordinal);
        static string Blocked(string text) => Samsung ? text + " · \"Unknown app blocked\"? Turn off Auto Blocker in Settings › Security and privacy" : text;
        string _failText; bool _linkMode; // after a failed install: Android's reason, and the Download link
        bool _useIntent; // after the PackageInstaller route failed or was cancelled: Android's standard installer
        bool _autoTried, _autoBlocked, _awaitPermission, _installStarted, _userStarted;
        float _nextPoll;
        App _app;

        IEnumerator UpdateAndroid() // the banner's Update now
        {
            _userStarted = true; _autoBlocked = false;
            _useIntent = false; _failText = null; _linkMode = false; // each tap tries the PackageInstaller route first
            if (_apkPath == null || _apkBuild != LatestBuild)
            {
                yield return DownloadApk(false);
                if (_apkPath == null || _apkBuild != LatestBuild) yield break;
            }
            StartInstall();
        }

        IEnumerator DownloadApk(bool background)
        {
            _installing = background ? "Downloading the update (Wi-Fi)…" : "Downloading the update…"; _progress = 0;
            // Application.temporaryCachePath (usually the external cache on Android); the exact path is handed to
            // SigilboundApkProvider when the standard installer is used.
            string path = Path.Combine(Application.temporaryCachePath, "sigilbound-update.apk");
            int build = LatestBuild;
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
            using (var req = new UnityWebRequest(FileUrl, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                req.SetRequestHeader("User-Agent", "Sigilbound-Unity");
                var op = req.SendWebRequest();
                while (!op.isDone) { _progress = req.downloadProgress; yield return null; }
                if (req.result != UnityWebRequest.Result.Success) { DownloadFailed(background); yield break; }
            }
            // An APK is a zip ("PK") of the size the release lists; anything else (an error page, a cut-off
            // download) is not installed.
            if (!PackageOk(path)) { DownloadFailed(background); yield break; }
            _apkPath = path; _apkBuild = build; _progress = 1;
            _installing = null;
        }

        static bool PackageOk(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                using (var f = File.OpenRead(path)) return UpdateCheck.LooksLikePackage(fi.Length, f.ReadByte(), f.ReadByte(), _latestSize);
            }
            catch (Exception) { return false; }
        }

        void DownloadFailed(bool background)
        {
            _installing = null;
            if (background) _autoBlocked = true; // keep the banner; no browser pop-up from a background try
            else Fallback();
        }

        static AndroidJavaObject CurrentActivity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        // Android 13+: the "Sigilbound updated: tap to open" notice needs POST_NOTIFICATIONS. Asked once, before the
        // first install (the install closes the game, so not at the same time); the update goes on whatever the answer.
        const string NotifyPermission = "android.permission.POST_NOTIFICATIONS";
        bool AskNotifyFirst()
        {
            try
            {
                if (PlayerPrefs.GetInt("sb.notifyAsked", 0) == 1 || UnityEngine.Android.Permission.HasUserAuthorizedPermission(NotifyPermission)) return false;
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) if (ver.GetStatic<int>("SDK_INT") < 33) return false;
                PlayerPrefs.SetInt("sb.notifyAsked", 1); PlayerPrefs.Save();
                var cb = new UnityEngine.Android.PermissionCallbacks();
                cb.PermissionGranted += _ => StartInstall(); cb.PermissionDenied += _ => StartInstall();
                _installing = "Allow notifications to hear when the update is in";
                UnityEngine.Android.Permission.RequestUserPermission(NotifyPermission, cb);
                return true;
            }
            catch (Exception) { return false; }
        }

        void StartInstall()
        {
            if (_apkPath == null) return;
            if (AskNotifyFirst()) return;
            _installStarted = true;
            (_app != null ? _app : (_app = FindAnyObjectByType<App>()))?.Save(); // progress is safe before Android replaces the app
            try
            {
                using (var cls = new AndroidJavaClass(InstallerClass))
                {
                    var activity = CurrentActivity();
                    if (!cls.CallStatic<bool>("canInstall", activity))
                    {
                        // One time: Android must allow Sigilbound to install apps.
                        _awaitPermission = true;
                        _installing = "Allow \"Install unknown apps\" for Sigilbound, then come back";
                        cls.CallStatic("openPermissionSettings", activity);
                        return;
                    }
                    if (_useIntent)
                    {
                        _installing = Blocked("Tap Install in Android's installer");
                        cls.CallStatic("installViaIntent", activity, _apkPath);
                    }
                    else
                    {
                        _installing = "Installing the update…";
                        cls.CallStatic("install", activity, _apkPath);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("Sigilbound: Android install failed to start: " + e.Message); InstallFailed(true); }
        }

        void PermissionReturned()
        {
            _awaitPermission = false;
            bool allowed = false;
            try { using (var cls = new AndroidJavaClass(InstallerClass)) allowed = cls.CallStatic<bool>("canInstall", CurrentActivity()); }
            catch (Exception) { }
            if (allowed) StartInstall();
            else InstallFailed(false); // not allowed: back to the banner (Update now asks again)
        }

        // linkFallback: the installer itself is unusable, so offer the download link instead.
        void InstallFailed(bool linkFallback)
        {
            _installStarted = false; _installing = null; _autoBlocked = true;
            if (linkFallback && _userStarted) Fallback();
        }

        void Update()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            if (_installStarted && !_awaitPermission && Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 0.5f;
                string st = "";
                try { using (var cls = new AndroidJavaClass(InstallerClass)) st = cls.CallStatic<string>("getStatus") ?? ""; }
                catch (Exception) { }
                if (st == "intent") { _installStarted = false; _installing = null; _failText = Blocked("Finish in Android's installer (Install), then reopen"); }
                else if (st == "user-action") _installing = "Confirm the update in Android's window";
                else if (st == "success") _installing = "Updated: Sigilbound reopens (or tap its notice)";
                else if (st.StartsWith("failed", StringComparison.Ordinal))
                {
                    // "failed:<code>:<message>": code 3 is a cancel (try again later); anything else is a real
                    // failure, shown in the banner, and the button switches to the Download link.
                    Debug.LogWarning("Sigilbound: Android install " + st);
                    var parts = st.Split(new[] { ':' }, 3);
                    string code = parts.Length > 1 ? parts[1] : "?";
                    string why = parts.Length > 2 ? parts[2] : st;
                    if (why.Length > 60) why = why.Substring(0, 60) + "…";
                    InstallFailed(false);
                    if (!_useIntent && code != "-2")
                    {
                        // The PackageInstaller route failed (or was cancelled): open Android's standard
                        // installer for the same file at once (as installing it from a file manager).
                        _useIntent = true;
                        _failText = $"Trying Android's installer ({code}: {why})";
                        _userStarted = true;
                        StartInstall();
                    }
                    else
                    {
                        _failText = Blocked($"Install failed ({code}): {why}");
                        _linkMode = true;
                    }
                }
            }
            // Auto-update: a downloaded update installs on the home screen, never mid-battle.
            if (_apkPath != null && _apkBuild == LatestBuild && !_installStarted && !_autoBlocked && AutoUpdate && Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 1f;
                if (_app == null) _app = FindAnyObjectByType<App>();
                if (_app != null && _app.Screen == ScreenId.Home && !_app.ModalOpen) { _userStarted = false; StartInstall(); }
            }
        }

        void Fallback()
        {
            _installing = null;
            Application.OpenURL(FileUrl);
        }
    }
}
#endif
