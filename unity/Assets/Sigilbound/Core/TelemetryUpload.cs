// Upload planning for play telemetry (post-v1, owner GO 2026-12-05: first-party Cloudflare, opt-in, wording A, 90 days).
// Plain C#: batching, queue cap, response handling and back-off, so Tests~ checks them. The sender is
// Client/TelemetryUpload.cs (tester builds only for now); the server is functions/api/t (functions-lib/telemetry-ingest.mjs).
// Nothing is sent while TelemetryConfig.Upload is false or TelemetryConfig.Endpoint is empty (both today).
using System;
using System.Collections.Generic;
using System.Text;

namespace Sigilbound.Core
{
    public enum UploadOutcome { Sent, DropBatch, Retry }

    public static class TelemetryUploadPlan
    {
        public const int SchemaVersion = 1;          // functions-lib/telemetry-ingest.mjs SCHEMA_VERSION
        public const int MaxQueue = 2000;            // queued lines kept on the phone; the oldest go first
        public const int MaxBatch = 400;             // events per request (the server's MAX_EVENTS_PER_BATCH)
        public const int MaxBytes = 60 * 1024;       // request body, under the server's 64 KB
        public const double FirstRetrySec = 60, MaxRetrySec = 6 * 3600;

        // The random install id (Guid "N" format: 32 lower-case hex characters). Nothing else identifies the player.
        public static bool IdOk(string id)
        {
            if (id == null || id.Length != 32) return false;
            foreach (char c in id) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        // Is an upload allowed at all? Compile switch, a yes to this wording, an endpoint, a valid id.
        public static bool Ready(bool uploadAllowed, string endpoint, string installId)
            => uploadAllowed && !string.IsNullOrEmpty(endpoint) && endpoint.StartsWith("https://", StringComparison.Ordinal) && IdOk(installId);

        public static List<string> Cap(IList<string> queue)
        {
            var keep = new List<string>();
            foreach (var l in queue) if (!string.IsNullOrWhiteSpace(l) && l.StartsWith("{", StringComparison.Ordinal)) keep.Add(l.Trim());
            if (keep.Count > MaxQueue) keep.RemoveRange(0, keep.Count - MaxQueue);
            return keep;
        }

        // The first batch of the queue: up to MaxBatch lines within MaxBytes. count = how many queue lines it takes
        // (0 = nothing to send). The lines are already JSON objects written by TelemetryEvent.ToJsonLine.
        public static string NextBatch(IList<string> queue, string installId, out int count)
        {
            count = 0;
            if (queue == null || queue.Count == 0 || !IdOk(installId)) return null;
            var head = "{\"v\":" + SchemaVersion + ",\"id\":\"" + installId + "\",\"events\":[";
            var sb = new StringBuilder(head);
            int bytes = Encoding.UTF8.GetByteCount(head) + 2;
            foreach (var line in queue)
            {
                int b = Encoding.UTF8.GetByteCount(line) + 1;
                if (count >= MaxBatch || bytes + b > MaxBytes) break;
                if (count > 0) sb.Append(',');
                sb.Append(line); bytes += b; count++;
            }
            if (count == 0) { count = 1; return null; }   // one line bigger than a batch: drop it (can't happen with valid events)
            return sb.Append("]}").ToString();
        }

        public static string ForgetPayload(string installId) => IdOk(installId) ? "{\"v\":" + SchemaVersion + ",\"id\":\"" + installId + "\"}" : null;

        // 2xx: sent. A request the server will never accept (400, 403, 404, 405, 413): drop the batch, don't loop on it.
        // Busy, limited or offline (429, 5xx, no answer): keep it and try again later.
        public static UploadOutcome Classify(long status, bool networkError)
        {
            if (networkError || status == 0) return UploadOutcome.Retry;
            if (status >= 200 && status < 300) return UploadOutcome.Sent;
            if (status == 429 || status >= 500) return UploadOutcome.Retry;
            return UploadOutcome.DropBatch;
        }

        public static double BackoffSec(int failures)
        {
            if (failures <= 0) return 0;
            double s = FirstRetrySec * Math.Pow(2, Math.Min(20, failures - 1));
            return Math.Min(MaxRetrySec, s);
        }
    }
}
