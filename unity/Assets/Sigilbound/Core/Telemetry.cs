// Privacy-safe play telemetry (design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md). Plain C#, no Unity types,
// so Tests~ drives every rule. The client glue is Client/TelemetryHooks.cs.
//
// Rules this file enforces (each has a check in Tests~/TelemetryTests.cs):
//  - Nothing leaves the device. There is no network code here or in the hooks; Upload is a compile-time false. Turning
//    on an upload service is an owner action (an account, a key, a privacy-policy update and a Play data-safety
//    change), see the design note.
//  - A closed list of events, each with a closed list of fields. A field value is a small integer or a short token
//    from [a-z0-9_.-]; free text, emails, long digit runs and anything else are refused, so a hook can never leak a
//    player name, a chat line or an error message by mistake.
//  - Errors are reported as a type name plus a stack hash (frames normalised: no line numbers, addresses, paths or
//    generic arguments). The error message is never kept: it can hold data.
//  - Limits per session: 400 events, and the same error hash at most 3 times.
//  - The id is a random install id made when the player says yes, never a device or advertising id; saying no (or
//    "reset") deletes it and the local log.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sigilbound.Core
{
    public enum ConsentState { Unasked = 0, Granted = 1, Declined = 2 }

    public static class TelemetryConfig
    {
        // Compile-time switch for sending anything off the device. false until the owner picks a service, makes the
        // account and key outside the repo, updates PRIVACY.md and the Play data-safety form (design note, "Owner actions").
        public const bool Upload = false;
        // Where uploads go once the owner has set it up after v1 (design note 8.1): the Pages Function at /api/t on the
        // existing Cloudflare project. Empty = nothing is sent even with Upload on. An address, not a secret.
        public const string Endpoint = "";
        // Optional anti-spam key the server checks (x-sb-key). It ships inside the app, so it is NOT a secret and never a
        // security boundary; the real value is written in at CI build time from a GitHub secret, never committed.
        public const string IngestKey = "";
        // The consent text version. Bump it when the consent wording or the event list changes in a way players
        // should see again: a stored Granted for an older version counts as Unasked.
        public const int PolicyVersion = 1;
        public const int MaxEventsPerSession = 400;
        public const int MaxSameErrorPerSession = 3;
        public const double NewSessionAfterSec = 30 * 60;   // back after 30 minutes in the background = a new session
        public const int LocalLogMaxLines = 3000;
        public const int LocalLogMaxDays = 14;
    }

    // The closed event list. Field names are the only keys an event may carry.
    public static class TelemetryEvents
    {
        public const string SessionStart = "session_start", SessionEnd = "session_end", StageStart = "stage_start",
            StageWin = "stage_win", StageLose = "stage_lose", StageQuit = "stage_quit", Summon = "summon",
            FeatureFirstUse = "feature_first_use", Error = "error", PerfTier = "perf_tier", FeedbackSaved = "feedback_saved",
            // Live-ops events (live-ops-plan.md): `id` is the event's stable id, e.g. "hunt-1-zephyrine".
            LiveOpsOpen = "liveops_open", LiveOpsStart = "liveops_start", LiveOpsClaim = "liveops_claim", LiveOpsEnd = "liveops_end";

        public static readonly Dictionary<string, string[]> Fields = new Dictionary<string, string[]>
        {
            [SessionStart] = new[] { "build", "store", "tier", "ram_gb", "api", "first", "day" },   // day: whole days since this install's first launch (D1/D7/D30 cohorts)
            [SessionEnd] = new[] { "secs", "battles" },
            [StageStart] = new[] { "mode", "stage", "power", "team" },
            [StageWin] = new[] { "mode", "stage", "secs" },
            [StageLose] = new[] { "mode", "stage", "secs" },
            [StageQuit] = new[] { "mode", "stage", "secs" },
            [Summon] = new[] { "shard", "count", "common", "rare", "epic", "legendary", "mythical", "banner" },   // banner: "standard" or a rate-up event id
            [FeatureFirstUse] = new[] { "feature" },
            [Error] = new[] { "kind", "hash", "where", "screen", "repeat" },
            [PerfTier] = new[] { "tier", "from", "reason" },
            [FeedbackSaved] = new[] { "screen", "shot" },
            [LiveOpsOpen] = new[] { "id" },
            [LiveOpsStart] = new[] { "id" },
            [LiveOpsClaim] = new[] { "id", "reward" },                      // reward: a token such as hunt_hero, rift_chest
            [LiveOpsEnd] = new[] { "id", "result", "depth", "season_tier" }, // result: cleared, partial, expired
        };

        // Fields that are always integers (others are tokens).
        public static readonly HashSet<string> IntFields = new HashSet<string>
        {
            "build", "ram_gb", "api", "secs", "battles", "stage", "power", "team", "count", "common", "rare", "epic", "legendary", "mythical", "repeat", "first", "shot", "store", "day", "depth", "season_tier",
        };

        // Features whose first use is worth knowing (screens and systems a tester might never find).
        public static readonly string[] Features =
        {
            "campaign", "heroes", "hero", "equip", "summon", "titan", "trials", "dungeon", "arena", "achievements", "modes", "orchard",
#if !SB_STORE
            "friends", "chat",   // tester builds only (no Friends in the Play Store build, StoreBuildTests)
#endif
            "auto_battle", "auto_replay", "hard_mode", "phone_check", "feedback", "settings",
        };
    }

    public readonly struct TelemetryEvent
    {
        public readonly string Name; public readonly long UnixSec; public readonly int Session; public readonly int Seq;
        public readonly KeyValuePair<string, object>[] Props;
        public TelemetryEvent(string name, long unixSec, int session, int seq, KeyValuePair<string, object>[] props) { Name = name; UnixSec = unixSec; Session = session; Seq = seq; Props = props; }

        // One JSON line, fixed key order, invariant numbers. Values were already checked by Telemetry.Validate.
        public string ToJsonLine()
        {
            var sb = new StringBuilder(96);
            sb.Append("{\"e\":\"").Append(Name).Append("\",\"t\":").Append(UnixSec.ToString(CultureInfo.InvariantCulture))
              .Append(",\"s\":").Append(Session.ToString(CultureInfo.InvariantCulture)).Append(",\"n\":").Append(Seq.ToString(CultureInfo.InvariantCulture));
            foreach (var p in Props)
            {
                sb.Append(",\"").Append(p.Key).Append("\":");
                if (p.Value is string s) sb.Append('"').Append(s).Append('"');
                else sb.Append(Convert.ToInt64(p.Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
            }
            return sb.Append('}').ToString();
        }
    }

    // Where accepted events go. The only sinks in the repo write to this device; an upload sink is an owner action.
    public interface ITelemetrySink { void Write(TelemetryEvent e); }

    public sealed class MemorySink : ITelemetrySink
    {
        public readonly List<TelemetryEvent> Events = new List<TelemetryEvent>();
        public void Write(TelemetryEvent e) => Events.Add(e);
    }

    public sealed class Telemetry
    {
        public ITelemetrySink Sink;
        public Func<double> Clock;            // seconds since start (unscaled), for session length
        public Func<long> UnixNow;            // wall clock for the event time (rounded to the second)
        public bool LocalLog;                 // the tester's "play log on this device" switch (tester builds only)
        public ConsentState Consent = ConsentState.Unasked;
        public int ConsentVersion;

        public int Session { get; private set; }
        public int Dropped { get; private set; }     // refused by validation (a hook bug: the tests keep it at 0)
        public int Accepted { get; private set; }
        int _seq, _sessionEvents, _battles; double _sessionStart, _backgroundAt = double.NaN;
        readonly Dictionary<string, int> _errorSeen = new Dictionary<string, int>();

        public Telemetry(ITelemetrySink sink, Func<double> clock, Func<long> unixNow) { Sink = sink; Clock = clock; UnixNow = unixNow; }

        // Consent counts only for the current wording.
        public bool UploadAllowed => TelemetryConfig.Upload && Consent == ConsentState.Granted && ConsentVersion == TelemetryConfig.PolicyVersion;
        // Is anything recorded at all? The local log (tester switch) or an allowed upload. Otherwise every hook is a no-op.
        public bool Recording => LocalLog || UploadAllowed;

        // Should the consent screen show? Only when there is an upload to consent to, and the player hasn't answered
        // this version of the wording. With Upload false (today) it never shows in a real build.
        public static bool ShouldAsk(ConsentState state, int answeredVersion, bool uploadBuilt = TelemetryConfig.Upload)
            => uploadBuilt && (state == ConsentState.Unasked || answeredVersion != TelemetryConfig.PolicyVersion);

        // ---------- validation ----------
        public static bool TokenOk(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 32) return false;
            int digits = 0;
            foreach (char c in s)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                if (!ok) return false;
                digits = c >= '0' && c <= '9' ? digits + 1 : 0;
                if (digits > 8) return false;   // a long digit run could be a phone number or an id
            }
            return true;
        }

        // null = ok, else the reason (Tests~ prints it).
        public static string Validate(string name, KeyValuePair<string, object>[] props)
        {
            if (!TelemetryEvents.Fields.TryGetValue(name, out var allowed)) return "unknown event " + name;
            var seen = new HashSet<string>();
            foreach (var p in props)
            {
                if (Array.IndexOf(allowed, p.Key) < 0) return $"{name}: field {p.Key} is not allowed";
                if (!seen.Add(p.Key)) return $"{name}: field {p.Key} twice";
                if (TelemetryEvents.IntFields.Contains(p.Key))
                {
                    if (!(p.Value is int || p.Value is long)) return $"{name}.{p.Key}: must be an integer";
                    long v = Convert.ToInt64(p.Value, CultureInfo.InvariantCulture);
                    if (v < -1 || v > 10_000_000) return $"{name}.{p.Key}: {v} out of range";
                }
                else if (!(p.Value is string s) || !TokenOk(s)) return $"{name}.{p.Key}: not a short token";
            }
            return null;
        }

        static KeyValuePair<string, object>[] Pairs(object[] kv)
        {
            var r = new KeyValuePair<string, object>[kv.Length / 2];
            for (int i = 0; i + 1 < kv.Length; i += 2) r[i / 2] = new KeyValuePair<string, object>(kv[i] as string ?? "", kv[i + 1]);
            return r;
        }

        // Track("stage_win", "mode", "stage", "stage", 12, ...). Returns true when the event was written.
        public bool Track(string name, params object[] kv)
        {
            if (!Recording) return false;
            if (kv.Length % 2 != 0) { Dropped++; return false; }
            var props = Pairs(kv);
            if (Validate(name, props) != null) { Dropped++; return false; }
            if (Session == 0) StartSession(false);
            if (_sessionEvents >= TelemetryConfig.MaxEventsPerSession) return false;
            _sessionEvents++; Accepted++;
            if (name == TelemetryEvents.StageStart) _battles++;
            Sink?.Write(new TelemetryEvent(name, UnixNow(), Session, ++_seq, props));
            return true;
        }

        // ---------- sessions ----------
        void StartSession(bool emit)
        {
            Session++; _seq = 0; _sessionEvents = 0; _battles = 0; _errorSeen.Clear();
            _sessionStart = Clock(); _backgroundAt = double.NaN;
        }

        public void BeginSession(int build, bool store, string tier, int ramMb, int api, bool firstLaunch, int daysSinceInstall = 0)
        {
            if (!Recording) return;
            StartSession(true);
            Track(TelemetryEvents.SessionStart, "build", Math.Max(0, build), "store", store ? 1 : 0, "tier", Token(tier), "ram_gb", (int)Math.Round(ramMb / 1024.0), "api", Math.Max(0, api), "first", firstLaunch ? 1 : 0, "day", Math.Max(0, daysSinceInstall));
        }

        // Android pause / focus loss. Ends the session after a long absence (decided on resume).
        public void Background() { if (Session > 0 && double.IsNaN(_backgroundAt)) _backgroundAt = Clock(); }
        // Returns true when a new session started (the caller then calls BeginSession).
        public bool Foreground()
        {
            if (Session == 0 || double.IsNaN(_backgroundAt)) return false;
            double away = Clock() - _backgroundAt;
            if (away >= TelemetryConfig.NewSessionAfterSec) { EndSession(_backgroundAt); return true; }
            _sessionStart += away;   // time in the background is not play time
            _backgroundAt = double.NaN;
            return false;
        }

        public void EndSession(double? at = null)
        {
            if (Session == 0) return;
            double end = at ?? (double.IsNaN(_backgroundAt) ? Clock() : _backgroundAt);
            Track(TelemetryEvents.SessionEnd, "secs", (int)Math.Max(0, Math.Round(end - _sessionStart)), "battles", _battles);
            _backgroundAt = double.NaN;
        }

        // ---------- errors ----------
        // An exception or error log line: type + stack hash, message dropped. Returns true when recorded.
        public bool Error(string logType, string condition, string stack, string screen)
        {
            if (!Recording) return false;
            if (Session == 0) StartSession(false);   // before counting: starting a session clears the per-hash counts
            var h = CrashHash.Of(condition, stack);
            _errorSeen.TryGetValue(h.Hash, out int n); _errorSeen[h.Hash] = ++n;
            if (n > TelemetryConfig.MaxSameErrorPerSession) return false;
            string kind = Token(logType == "Exception" ? h.ExceptionType : logType);
            return Track(TelemetryEvents.Error, "kind", kind, "hash", h.Hash, "where", Token(h.TopFrame), "screen", Token(screen), "repeat", n);
        }

        // Lower-cases and strips anything outside the token alphabet; empty -> "none". For fields built from code names.
        public static string Token(string s)
        {
            if (string.IsNullOrEmpty(s)) return "none";
            var sb = new StringBuilder(Math.Min(32, s.Length));
            foreach (char c0 in s)
            {
                char c = char.ToLowerInvariant(c0);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-') sb.Append(c);
                if (sb.Length == 32) break;
            }
            var t = sb.Length == 0 ? "none" : sb.ToString();
            return TokenOk(t) ? t : "none";
        }

        // ---------- summons ----------
        // Counts by rarity for one pull of n heroes ("rarity" strings from GameData: Common, Rare, Epic, Legendary, Mythical).
        public bool Summon(string shard, IEnumerable<string> rarities, string banner = "standard")
        {
            int c = 0, r = 0, e = 0, l = 0, m = 0, total = 0;
            foreach (var x in rarities)
            {
                total++;
                switch ((x ?? "").ToLowerInvariant()) { case "common": c++; break; case "rare": r++; break; case "epic": e++; break; case "legendary": l++; break; case "mythical": m++; break; }
            }
            return Track(TelemetryEvents.Summon, "shard", Token(shard), "count", total, "common", c, "rare", r, "epic", e, "legendary", l, "mythical", m, "banner", Token(banner));
        }
    }

    // Stack hash for grouping crashes without sending the message. Frames are normalised so the same bug hashes the
    // same on every phone and build: line numbers, IL offsets, addresses, file paths and generic arguments go.
    public readonly struct CrashHash
    {
        public readonly string Hash, ExceptionType, TopFrame;
        CrashHash(string h, string t, string f) { Hash = h; ExceptionType = t; TopFrame = f; }

        public const int Frames = 6;

        public static string NormaliseFrame(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            var s = line.Trim();
            if (s.StartsWith("at ")) s = s.Substring(3);
            int cut = s.IndexOf(" (at ", StringComparison.Ordinal); if (cut >= 0) s = s.Substring(0, cut);   // Unity: "(at Assets/...cs:42)"
            cut = s.IndexOf(" in ", StringComparison.Ordinal); if (cut >= 0) s = s.Substring(0, cut);         // .NET: " in /path/file.cs:line 42"
            cut = s.IndexOf(" [0x", StringComparison.Ordinal); if (cut >= 0) s = s.Substring(0, cut);         // IL offsets
            var sb = new StringBuilder(s.Length); int depth = 0;
            foreach (char c in s)
            {
                if (c == '[' || c == '<') { depth++; continue; }
                if (c == ']' || c == '>') { if (depth > 0) depth--; continue; }
                if (depth > 0) continue;                       // generic args, compiler names like <Begin>d__12
                if (c >= '0' && c <= '9') continue;             // numbers (lambda ordinals, addresses)
                if (c == ' ') continue;
                sb.Append(c);
            }
            var r = sb.ToString();
            return r.Length == 0 ? null : r;
        }

        // condition: Unity's log message ("NullReferenceException: Object reference ..."); stack: Unity's stack text.
        public static CrashHash Of(string condition, string stack)
        {
            string type = "error";
            if (!string.IsNullOrEmpty(condition))
            {
                int colon = condition.IndexOf(':');
                var head = (colon > 0 ? condition.Substring(0, colon) : condition).Trim();
                int dot = head.LastIndexOf('.'); if (dot >= 0) head = head.Substring(dot + 1);
                if (head.Length > 0 && head.Length <= 60 && head.IndexOf(' ') < 0) type = head;
            }
            var frames = new List<string>();
            foreach (var raw in (stack ?? "").Split('\n'))
            {
                var f = NormaliseFrame(raw);
                if (f == null) continue;
                if (f.StartsWith("UnityEngine.Debug", StringComparison.Ordinal) || f.StartsWith("UnityEngine.Logger", StringComparison.Ordinal) || f.StartsWith("UnityEngine.DebugLogHandler", StringComparison.Ordinal)) continue;
                frames.Add(f);
                if (frames.Count == Frames) break;
            }
            uint h = 2166136261;   // FNV-1a 32
            foreach (char c in type + "|" + string.Join("|", frames)) { h ^= c; h *= 16777619; }
            string top = "none";
            if (frames.Count > 0)
            {
                // Class.Method of the first frame, without arguments.
                var f = frames[0]; int p = f.IndexOf('('); if (p >= 0) f = f.Substring(0, p);
                var parts = f.Split('.'); top = parts.Length >= 2 ? parts[parts.Length - 2] + "." + parts[parts.Length - 1] : f;
            }
            return new CrashHash(h.ToString("x8", CultureInfo.InvariantCulture), type, top);
        }
    }

    // Which features this install has used (stored as a short comma list in device prefs, not in the save: a save
    // code moved to another device should not carry analytics state).
    public sealed class FeatureFirstUse
    {
        readonly HashSet<string> _used = new HashSet<string>();
        public FeatureFirstUse(string stored) { foreach (var f in (stored ?? "").Split(',')) if (f.Length > 0) _used.Add(f); }
        public string Stored => string.Join(",", _used);
        public bool Has(string f) => _used.Contains(f);
        // True the first time a known feature is seen (the caller records the event and saves Stored).
        public bool Mark(string feature)
        {
            if (Array.IndexOf(TelemetryEvents.Features, feature) < 0) return false;
            return _used.Add(feature);
        }
    }

    // The on-device play log (telemetry.jsonl): keeps the last LocalLogMaxLines lines, none older than LocalLogMaxDays.
    public static class LocalLogPolicy
    {
        public static List<string> Trim(IList<string> lines, long nowUnix, int maxLines = TelemetryConfig.LocalLogMaxLines, int maxDays = TelemetryConfig.LocalLogMaxDays)
        {
            long oldest = nowUnix - maxDays * 86400L;
            var keep = new List<string>();
            foreach (var l in lines)
            {
                if (string.IsNullOrWhiteSpace(l)) continue;
                long t = TimeOf(l);
                if (t > 0 && t < oldest) continue;
                keep.Add(l);
            }
            if (keep.Count > maxLines) keep.RemoveRange(0, keep.Count - maxLines);
            return keep;
        }

        public static long TimeOf(string line)
        {
            int i = line.IndexOf("\"t\":", StringComparison.Ordinal); if (i < 0) return 0;
            i += 4; long v = 0; bool any = false;
            while (i < line.Length && line[i] >= '0' && line[i] <= '9') { v = v * 10 + (line[i] - '0'); i++; any = true; }
            return any ? v : 0;
        }
    }
}

namespace Sigilbound.Core
{
    // The consent screen's words (Client/ConsentScreen.cs and the mockup in docs/sigilbound/design/mockups/). Version 1,
    // option A of the design note; the owner picks the final wording. Changing the meaning means a PolicyVersion bump.
    public static class ConsentText
    {
        public const string Title = "Help improve Sigilbound?";
        public const string Body = "Share anonymous play data: which stages you start, win or leave, summons by rarity, crashes, and how smoothly the game runs on your phone.";
        public const string Never = "Never your name, contacts, location, messages or advertising ID. Not sold, no ads.";
        public const string Later = "You can change this any time in Settings > Privacy.";
        public const string Yes = "Share", No = "No thanks";
        public static readonly string[] Details =
        {
            "Sessions: when you play and for how long",
            "Battles: stage, mode, team power, win, loss or retreat, time",
            "Summons: how many heroes of each rarity",
            "First use of each screen or feature",
            "Crashes and errors: the code location only, never the message",
            "Graphics level and phone memory size",
        };
    }
}
