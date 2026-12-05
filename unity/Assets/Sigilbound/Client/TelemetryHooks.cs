// Unity glue for Core/Telemetry.cs (design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md).
// Today nothing is sent anywhere: TelemetryConfig.Upload is false and there is no network code in this file. The only
// thing that records is the tester's "Play log" switch (tester builds, Settings > Help), which appends events to
// <persistentDataPath>/telemetry.jsonl on the phone; the tester can attach it to a feedback report. With the switch off
// (the default, and always in Play Store builds) every hook returns at once.
// Device preferences (PlayerPrefs), not the save: a save code moved to another device carries no analytics state.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class TelemetryHooks
    {
        const string PrefConsent = "sb.tel.consent", PrefConsentVer = "sb.tel.consentV", PrefLocal = "sb.tel.local",
            PrefFeatures = "sb.tel.features", PrefInstallId = "sb.tel.id", PrefFirstDay = "sb.tel.day0";
        public const string LogFile = "telemetry.jsonl";
        public const string QueueFile = "telemetry-queue.jsonl";   // events waiting to upload (only with a yes and an upload service)

        public static Telemetry T { get; private set; }
        public static Func<string> CurrentScreen = () => "none";
        static FeatureFirstUse _features;
        static readonly List<string> _pending = new List<string>();      // for the play log (tester switch)
        static readonly List<string> _pendingUp = new List<string>();    // for the upload queue (consent + Upload)
        static bool _inHook;
        static float _nextPerfPoll; static int _lastTier = -1; static bool _lastThermal;

        sealed class FileSink : ITelemetrySink
        {
            public void Write(TelemetryEvent e)
            {
                var line = e.ToJsonLine();
                if (T != null && T.LocalLog) lock (_pending) _pending.Add(line);
                if (T != null && T.UploadAllowed) lock (_pendingUp) _pendingUp.Add(line);
                if (_pending.Count + _pendingUp.Count >= 20) Flush();
            }
        }

        public static string LogPath => Path.Combine(Application.persistentDataPath, LogFile);
        public static string QueuePath => Path.Combine(Application.persistentDataPath, QueueFile);
        // The random install id, made only on a yes (never a device or advertising id); null otherwise.
        public static string InstallId => PlayerPrefs.HasKey(PrefInstallId) ? PlayerPrefs.GetString(PrefInstallId) : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            T = new Telemetry(new FileSink(), () => Time.realtimeSinceStartup, () => DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                Consent = (ConsentState)PlayerPrefs.GetInt(PrefConsent, 0),
                ConsentVersion = PlayerPrefs.GetInt(PrefConsentVer, 0),
#if SB_STORE
                LocalLog = false,   // Play Store builds: no play log switch (v1)
#else
                LocalLog = PlayerPrefs.GetInt(PrefLocal, 0) == 1,
#endif
            };
            _features = new FeatureFirstUse(PlayerPrefs.GetString(PrefFeatures, ""));
            if (!PlayerPrefs.HasKey(PrefFirstDay)) { PlayerPrefs.SetInt(PrefFirstDay, (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400)); PlayerPrefs.Save(); }   // install day as a day number (UTC days since 1970), for D1/D7/D30 cohorts
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
            if (T.LocalLog) TrimFile();
        }

        // ---------- switches (Settings) ----------
        public static bool LocalLog
        {
            get => T != null && T.LocalLog;
            set
            {
                if (T == null) return;
#if SB_STORE
                value = false;
#endif
                T.LocalLog = value; PlayerPrefs.SetInt(PrefLocal, value ? 1 : 0); PlayerPrefs.Save();
                if (!value) DeleteLocal();   // off = the log is deleted (nothing kept that the tester didn't ask for)
            }
        }

        public static bool ShouldAskConsent => T != null && Telemetry.ShouldAsk(T.Consent, T.ConsentVersion);

        // The consent screen's answer (ConsentScreen.cs). No = the install id and the local data go.
        public static void SetConsent(bool yes)
        {
            if (T == null) return;
            T.Consent = yes ? ConsentState.Granted : ConsentState.Declined; T.ConsentVersion = TelemetryConfig.PolicyVersion;
            PlayerPrefs.SetInt(PrefConsent, (int)T.Consent); PlayerPrefs.SetInt(PrefConsentVer, T.ConsentVersion);
            if (yes) { if (!PlayerPrefs.HasKey(PrefInstallId)) PlayerPrefs.SetString(PrefInstallId, Guid.NewGuid().ToString("N")); }
            else { ForgetAndDrop(InstallId); PlayerPrefs.DeleteKey(PrefInstallId); }
            PlayerPrefs.Save();
        }

        // A no (or a reset): what was sent under the old id is deleted on the server, and nothing still queued is sent.
        static void ForgetAndDrop(string oldId)
        {
            lock (_pendingUp) _pendingUp.Clear();
            try { if (File.Exists(QueuePath)) File.Delete(QueuePath); } catch (Exception) { }
#if !SB_STORE
            if (!string.IsNullOrEmpty(oldId)) TelemetryUpload.Forget(oldId);
#endif
        }

        // "Reset my analytics id": a new random id, so past events can no longer be linked to this install.
        public static void ResetId()
        {
            if (!PlayerPrefs.HasKey(PrefInstallId)) return;
            ForgetAndDrop(InstallId);
            PlayerPrefs.SetString(PrefInstallId, Guid.NewGuid().ToString("N")); PlayerPrefs.Save();
        }

        // ---------- local file ----------
        public static void Flush()
        {
            string[] lines = null, up = null;
            lock (_pending) { if (_pending.Count > 0) { lines = _pending.ToArray(); _pending.Clear(); } }
            lock (_pendingUp) { if (_pendingUp.Count > 0) { up = _pendingUp.ToArray(); _pendingUp.Clear(); } }
            try { if (lines != null) File.AppendAllLines(LogPath, lines); } catch (Exception) { /* never log from here: OnLog would loop */ }
            try
            {
                if (up == null) return;
                var all = new List<string>(File.Exists(QueuePath) ? File.ReadAllLines(QueuePath) : new string[0]); all.AddRange(up);
                File.WriteAllLines(QueuePath, TelemetryUploadPlan.Cap(all));   // the newest MaxQueue lines
            }
            catch (Exception) { }
        }

        static void TrimFile()
        {
            try
            {
                if (!File.Exists(LogPath)) return;
                var kept = LocalLogPolicy.Trim(File.ReadAllLines(LogPath), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                File.WriteAllLines(LogPath, kept);
            }
            catch (Exception) { }
        }

        public static void DeleteLocal()
        {
            lock (_pending) _pending.Clear();
            try { if (File.Exists(LogPath)) File.Delete(LogPath); } catch (Exception) { }
        }

        // The play log for a feedback report (null when there is none).
        public static string LocalLogText()
        {
            Flush();
            try { return File.Exists(LogPath) ? File.ReadAllText(LogPath) : null; } catch (Exception) { return null; }
        }

        // ---------- hooks (each returns at once when nothing records) ----------
        static void OnLog(string msg, string stack, LogType type)
        {
            if (_inHook || T == null || !T.Recording) return;
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            _inHook = true;
            try { T.Error(type.ToString(), msg, stack, Screen()); } finally { _inHook = false; }
        }

        static string Screen() { try { return CurrentScreen?.Invoke() ?? "none"; } catch (Exception) { return "none"; } }

        public static void SessionStart(bool firstLaunch)
        {
            if (T == null || !T.Recording) return;
            int api = 0;
            var os = SystemInfo.operatingSystem ?? ""; int k = os.IndexOf("API-", StringComparison.Ordinal);
            if (k >= 0) { int j = k + 4; while (j < os.Length && char.IsDigit(os[j])) j++; int.TryParse(os.Substring(k + 4, j - k - 4), out api); }
#if SB_STORE
            const bool store = true;
#else
            const bool store = false;
#endif
            int day = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400) - PlayerPrefs.GetInt(PrefFirstDay, 0);
            T.BeginSession(Updater.MyBuild, store, Quality.I != null ? Quality.I.TierName : "none", SystemInfo.systemMemorySize, api, firstLaunch, day);
            _lastTier = Quality.I != null ? Quality.I.Tier : -1;
        }

        public static void Pause(bool paused)
        {
            if (T == null || !T.Recording) return;
            if (paused) { T.Background(); Flush(); Upload(); }
            else if (T.Foreground()) SessionStart(false);
        }

        public static void Quit() { if (T == null || !T.Recording) return; T.EndSession(); Flush(); Upload(); }

        // Sends the queue when everything allows it (a yes to this wording, Upload built in, an endpoint); otherwise nothing.
        static void Upload()
        {
#if !SB_STORE
            if (T != null && TelemetryUploadPlan.Ready(T.UploadAllowed, TelemetryConfig.Endpoint, InstallId)) TelemetryUpload.Flush(QueuePath, InstallId);
#endif
        }

        public static void Feature(string feature)
        {
            if (T == null || !T.Recording || _features == null || !_features.Mark(feature)) return;
            PlayerPrefs.SetString(PrefFeatures, _features.Stored);
            T.Track(TelemetryEvents.FeatureFirstUse, "feature", feature);
        }

        public static void StageStart(BattleMode mode, int stage, int power, int team)
        {
            if (T == null || !T.Recording) return;
            T.Track(TelemetryEvents.StageStart, "mode", Telemetry.Token(mode.ToString()), "stage", Math.Max(-1, stage), "power", Math.Max(0, power), "team", team);
        }

        // result: "win", "lose" or "quit".
        public static void StageEnd(string result, BattleMode mode, int stage, float secs)
        {
            if (T == null || !T.Recording) return;
            string m = Telemetry.Token(mode.ToString()); int s = Math.Max(-1, stage), t = Mathf.Max(0, Mathf.RoundToInt(secs));
            if (result == "win") T.Track(TelemetryEvents.StageWin, "mode", m, "stage", s, "secs", t);
            else if (result == "quit") T.Track(TelemetryEvents.StageQuit, "mode", m, "stage", s, "secs", t);
            else T.Track(TelemetryEvents.StageLose, "mode", m, "stage", s, "secs", t);
        }

        // banner: "standard", or the rate-up event's id while one runs (LiveOps passes it).
        public static void Summon(string shard, IEnumerable<Rarity> rarities, string banner = "standard")
        {
            if (T == null || !T.Recording) return;
            var names = new List<string>(); foreach (var r in rarities) names.Add(r.ToString());
            T.Summon(shard, names, banner);
        }

        // ---------- live-ops (for the LiveOps lane to call; ids like "hunt-1-zephyrine") ----------
        public static void LiveOpsOpen(string id) { if (T != null && T.Recording) T.Track(TelemetryEvents.LiveOpsOpen, "id", Telemetry.Token(id)); }
        public static void LiveOpsStart(string id) { if (T != null && T.Recording) T.Track(TelemetryEvents.LiveOpsStart, "id", Telemetry.Token(id)); }
        public static void LiveOpsClaim(string id, string reward) { if (T != null && T.Recording) T.Track(TelemetryEvents.LiveOpsClaim, "id", Telemetry.Token(id), "reward", Telemetry.Token(reward)); }
        // result: "cleared", "partial" or "expired"; depth: best Boss Rush depth (0 if none); seasonTier: Titan season tier (0 if none).
        public static void LiveOpsEnd(string id, string result, int depth, int seasonTier) { if (T != null && T.Recording) T.Track(TelemetryEvents.LiveOpsEnd, "id", Telemetry.Token(id), "result", Telemetry.Token(result), "depth", Math.Max(0, depth), "season_tier", Math.Max(0, seasonTier)); }

        public static void FeedbackSaved(bool shot)
        {
            if (T == null || !T.Recording) return;
            T.Track(TelemetryEvents.FeedbackSaved, "screen", Telemetry.Token(Screen()), "shot", shot ? 1 : 0);
        }

        // Called from App.Update; looks once a second for a graphics tier change (auto or a warm phone).
        public static void Tick()
        {
            if (T == null || !T.Recording || Quality.I == null || Time.unscaledTime < _nextPerfPoll) return;
            _nextPerfPoll = Time.unscaledTime + 1f;
            int tier = Quality.I.Tier; bool hot = Quality.I.ThermalLimited;
            if (_lastTier >= 0 && (tier != _lastTier || hot != _lastThermal))
                T.Track(TelemetryEvents.PerfTier, "tier", Telemetry.Token(Quality.I.TierName), "from", Telemetry.Token(Quality.Tiers[Mathf.Clamp(_lastTier, 0, Quality.Tiers.Length - 1)]), "reason", hot ? "thermal" : Quality.I.Choice == "auto" ? "auto" : "manual");
            _lastTier = tier; _lastThermal = hot;
        }

        // ScreenId -> feature name (null for screens that are not a feature of their own).
        public static string FeatureOf(ScreenId s) => s switch
        {
            ScreenId.Campaign => "campaign", ScreenId.Heroes => "heroes", ScreenId.Hero => "hero", ScreenId.Equip => "equip", ScreenId.Summon => "summon",
            ScreenId.Titan => "titan", ScreenId.Trials => "trials", ScreenId.Dungeon => "dungeon", ScreenId.ArenaPvp => "arena", ScreenId.Achievements => "achievements",
            ScreenId.Modes => "modes", ScreenId.Orchard => "orchard",
#if !SB_STORE
            ScreenId.Friends => "friends", ScreenId.Chat => "chat",
#endif
            _ => null,
        };
    }
}
