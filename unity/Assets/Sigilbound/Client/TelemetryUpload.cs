// Sends queued play telemetry to the first-party endpoint (post-v1; owner GO 2026-12-05). Tester builds only for now:
// the Play Store build (SB_STORE) does not compile this file, so it can't send anything. Turning uploads on for the store
// build means removing this #if in the same PR as the PRIVACY.md and Data safety update (store-launch).
// Nothing happens unless TelemetryUploadPlan.Ready: TelemetryConfig.Upload, a yes to the current consent wording, an
// https endpoint (TelemetryConfig.Endpoint, empty today) and the random install id. The request body is the queued
// event lines and that id; the only headers are content-type and the optional x-sb-key. No device, advertising or
// account id, no location, no free text (Core/Telemetry.cs validates every event before it is queued).
#if !SB_STORE
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class TelemetryUpload
    {
        static bool _busy; static int _failures; static float _nextTry;

        // One batch per call (pause and quit call it); the rest goes next time. Back-off after a failure.
        public static void Flush(string queuePath, string installId)
        {
            if (_busy || Time.realtimeSinceStartup < _nextTry) return;
            List<string> queue;
            try { queue = TelemetryUploadPlan.Cap(File.Exists(queuePath) ? File.ReadAllLines(queuePath) : new string[0]); } catch (Exception) { return; }
            var body = TelemetryUploadPlan.NextBatch(queue, installId, out int count);
            if (count == 0) return;
            if (body == null) { Remove(queuePath, count); return; }   // a line that can never fit: drop it
            _busy = true;
            var req = Post(TelemetryConfig.Endpoint, body);
            req.SendWebRequest().completed += _ =>
            {
                try
                {
                    bool netErr = req.result == UnityWebRequest.Result.ConnectionError;
                    var outcome = TelemetryUploadPlan.Classify(req.responseCode, netErr);
                    if (outcome == UploadOutcome.Retry) { _failures++; _nextTry = Time.realtimeSinceStartup + (float)TelemetryUploadPlan.BackoffSec(_failures); }
                    else { _failures = 0; Remove(queuePath, count); }
                }
                finally { req.Dispose(); _busy = false; }
            };
        }

        // Deletes everything the server holds for this id (consent withdrawn or id reset). Fire and forget.
        public static void Forget(string oldId)
        {
            var body = TelemetryUploadPlan.ForgetPayload(oldId);
            if (body == null || !TelemetryConfig.Upload || string.IsNullOrEmpty(TelemetryConfig.Endpoint)) return;
            var req = Post(TelemetryConfig.Endpoint.TrimEnd('/') + "/forget", body);
            req.SendWebRequest().completed += _ => req.Dispose();
        }

        static UnityWebRequest Post(string url, string body)
        {
            var req = new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" },
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 20,
            };
            req.SetRequestHeader("content-type", "application/json");
            if (!string.IsNullOrEmpty(TelemetryConfig.IngestKey)) req.SetRequestHeader("x-sb-key", TelemetryConfig.IngestKey);
            return req;
        }

        static void Remove(string queuePath, int count)
        {
            try
            {
                var all = new List<string>(File.Exists(queuePath) ? File.ReadAllLines(queuePath) : new string[0]);
                var kept = TelemetryUploadPlan.Cap(all);
                kept.RemoveRange(0, Math.Min(count, kept.Count));
                File.WriteAllLines(queuePath, kept);
            }
            catch (Exception) { }
        }
    }
}
#endif
