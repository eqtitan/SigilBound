// The monotonic clock for the login calendar's elapsed-time guard (Core/LoginGuard.cs, lesson L200).
// Android: SystemClock.elapsedRealtime (keeps counting in deep sleep) and Settings.Global "boot_count" as the boot id,
// so the guard survives closing the app but not a reboot. If the boot count can't be read, and on every other platform,
// the boot id is per process (the guard holds while the game stays open) and uptime is Environment.TickCount from the
// process start (Windows counts sleep in it). The Android value is read at most once a second (JNI is not free and
// LoginAvailable is read every GUI frame).
using System;
using System.Diagnostics;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
#endif

namespace Sigilbound.Client
{
    public static class DeviceUptime
    {
        static readonly string ProcessId = "p" + Guid.NewGuid().ToString("N").Substring(0, 12);
        static string _boot;
#if UNITY_ANDROID && !UNITY_EDITOR
        static readonly Stopwatch Since = Stopwatch.StartNew();
        static long _up = -1, _upAt;
#else
        static readonly int StartTick = Environment.TickCount;
#endif

        public static (string boot, long upMs) Read()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_boot == null)
            {
                _boot = ProcessId;
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var act = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var cr = act.Call<AndroidJavaObject>("getContentResolver"))
                    using (var global = new AndroidJavaClass("android.provider.Settings$Global"))
                    {
                        int n = global.CallStatic<int>("getInt", cr, "boot_count", -1);
                        if (n >= 0) _boot = "b" + n;
                    }
                }
                catch (Exception) { _boot = ProcessId; }
            }
            long ms = Since.ElapsedMilliseconds;
            if (_up < 0 || ms - _upAt >= 1000)
            {
                try { using (var sc = new AndroidJavaClass("android.os.SystemClock")) _up = sc.CallStatic<long>("elapsedRealtime"); _upAt = ms; }
                catch (Exception) { return ("", 0); }
                return (_boot, _up);
            }
            return (_boot, _up + (ms - _upAt));
#else
            _boot ??= ProcessId;
            return (_boot, 1 + (long)unchecked((uint)(Environment.TickCount - StartTick)));
#endif
        }
    }
}
