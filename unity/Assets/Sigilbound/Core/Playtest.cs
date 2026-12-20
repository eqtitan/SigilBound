// Playtest loop helpers (design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md). Plain C#: Tests~ checks them and
// `dotnet run --project unity/Tests~ -- playtest DIR` turns a folder of testers' reports and play logs into the
// weekly summary.
//  - FeedbackStore: where an in-game report lives on the phone (feedback/<stamp>/report.txt + shot.jpg), how many are
//    kept, and the fixed header lines the summary reads back.
//  - PlaytestSummary: the weekly summary from report files and telemetry.jsonl lines.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Sigilbound.Core
{
    public static class FeedbackStore
    {
        public const int Keep = 20;                 // newest reports kept on the phone (each up to ~250 KB with its picture)
        public const int ShotMaxWidth = 1280;        // screenshots are scaled down to this width and saved as JPEG
        public const int ShotJpegQuality = 75;
        public static readonly string[] Categories = { "bug", "looks", "balance", "idea", "perf", "other" };
        public static readonly string[] CategoryLabels = { "Bug", "Looks wrong", "Balance", "Idea", "Slow / hot", "Other" };

        public static string FolderName(DateTime local) => local.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        // Folder names to delete so that only the newest `keep` stay (names sort by time).
        public static List<string> Prune(IEnumerable<string> folders, int keep = Keep)
        {
            var mine = folders.Where(IsReportFolder).OrderBy(f => f, StringComparer.Ordinal).ToList();
            return mine.Count <= keep ? new List<string>() : mine.Take(mine.Count - keep).ToList();
        }

        public static bool IsReportFolder(string name)
        {
            if (name == null || name.Length != 15 || name[8] != '-') return false;
            for (int i = 0; i < 15; i++) if (i != 8 && (name[i] < '0' || name[i] > '9')) return false;
            return true;
        }

        // The machine-readable lines at the top of report.txt (after the title). Order is fixed; values never hold
        // personal data: the tester's note is the only free text and it comes last, under "Note:".
        public static string Header(string build, string category, string screen, bool shot, string tester)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Category: " + (Array.IndexOf(Categories, category) >= 0 ? category : "other"));
            sb.AppendLine("Screen: " + Telemetry.Token(screen));
            sb.AppendLine("Build: " + (string.IsNullOrEmpty(build) ? "dev" : build));
            sb.AppendLine("Screenshot: " + (shot ? "shot.jpg" : "none"));
            // A tester nickname the tester typed themselves (optional, so the owner can reply on the tester channel).
            if (!string.IsNullOrWhiteSpace(tester)) sb.AppendLine("Tester: " + CleanNick(tester));
            return sb.ToString();
        }

        // Nicknames are optional and short; anything that looks like an email or a phone number is dropped.
        public static string CleanNick(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            s = s.Trim(); if (s.Length > 24) s = s.Substring(0, 24);
            if (s.Contains("@")) return "";
            int digits = s.Count(char.IsDigit); if (digits >= 6) return "";
            return s;
        }

        public static Dictionary<string, string> ReadHeader(string report)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in (report ?? "").Split('\n'))
            {
                var l = raw.TrimEnd('\r');
                if (l.StartsWith("Note:", StringComparison.Ordinal)) break;
                int c = l.IndexOf(": ", StringComparison.Ordinal);
                if (c > 0 && c < 20) { var k = l.Substring(0, c); if (!d.ContainsKey(k)) d[k] = l.Substring(c + 2).Trim(); }
            }
            return d;
        }
    }

    public sealed class PlaytestSummary
    {
        public sealed class Report { public string Category, Screen, Build, Tester, Note; public bool Shot; }

        public readonly List<Report> Reports = new List<Report>();
        public readonly List<string> Logs = new List<string>();   // telemetry.jsonl lines from every tester who attached one

        public void AddReport(string text)
        {
            var h = FeedbackStore.ReadHeader(text);
            int n = (text ?? "").IndexOf("Note:", StringComparison.Ordinal);
            string note = n >= 0 ? text.Substring(n + 5).Trim() : "";
            int nl = note.IndexOf('\n'); string first = nl >= 0 ? note.Substring(0, nl).Trim() : note;
            if (first.Length > 120) first = first.Substring(0, 117) + "...";
            Reports.Add(new Report
            {
                Category = h.TryGetValue("Category", out var c) ? c : "other", Screen = h.TryGetValue("Screen", out var s) ? s : "none",
                Build = h.TryGetValue("Build", out var b) ? b : "?", Tester = h.TryGetValue("Tester", out var t) ? t : "", Note = first,
                Shot = h.TryGetValue("Screenshot", out var sh) && sh != "none",
            });
        }

        static string Field(string line, string key)
        {
            var k = "\"" + key + "\":"; int i = line.IndexOf(k, StringComparison.Ordinal); if (i < 0) return null;
            i += k.Length;
            if (i < line.Length && line[i] == '"') { int e = line.IndexOf('"', i + 1); return e < 0 ? null : line.Substring(i + 1, e - i - 1); }
            int j = i; while (j < line.Length && (char.IsDigit(line[j]) || line[j] == '-')) j++;
            return line.Substring(i, j - i);
        }
        static int IntField(string line, string key) => int.TryParse(Field(line, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;

        // The weekly summary (format: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md, "Weekly playtest summary").
        public string Markdown(string week)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# Playtest summary {week}");
            sb.AppendLine();
            var builds = Reports.Select(r => r.Build).Concat(Logs.Where(l => Field(l, "e") == TelemetryEvents.SessionStart).Select(l => Field(l, "build"))).Where(b => !string.IsNullOrEmpty(b)).Distinct().OrderBy(b => b).ToList();
            int testers = Reports.Select(r => r.Tester).Where(t => t.Length > 0).Distinct().Count();
            sb.AppendLine("## 1. At a glance");
            sb.AppendLine($"- Builds played: {(builds.Count == 0 ? "none recorded" : string.Join(", ", builds))}");
            sb.AppendLine($"- Reports: {Reports.Count} ({Reports.Count(r => r.Shot)} with a screenshot), from {testers} named tester(s)");
            var starts = Logs.Where(l => Field(l, "e") == TelemetryEvents.SessionStart).ToList();
            var ends = Logs.Where(l => Field(l, "e") == TelemetryEvents.SessionEnd).Select(l => IntField(l, "secs")).ToList();
            sb.AppendLine($"- Sessions in attached play logs: {starts.Count}" + (ends.Count > 0 ? $", median length {Median(ends) / 60.0:0.0} min" : ""));
            sb.AppendLine();

            sb.AppendLine("## 2. Reports by kind");
            if (Reports.Count == 0) sb.AppendLine("- none");
            foreach (var cat in FeedbackStore.Categories)
            {
                var rs = Reports.Where(r => r.Category == cat).ToList(); if (rs.Count == 0) continue;
                sb.AppendLine($"- **{FeedbackStore.CategoryLabels[Array.IndexOf(FeedbackStore.Categories, cat)]}** ({rs.Count})");
                foreach (var r in rs) sb.AppendLine($"  - [{r.Build} · {r.Screen}] {(r.Note.Length > 0 ? r.Note : "(no note)")}");
            }
            sb.AppendLine();

            sb.AppendLine("## 3. Errors (by stack hash)");
            var errs = Logs.Where(l => Field(l, "e") == TelemetryEvents.Error).GroupBy(l => Field(l, "hash")).Select(g => (hash: g.Key, n: g.Count(), kind: Field(g.First(), "kind"), where: Field(g.First(), "where"), screen: Field(g.First(), "screen"))).OrderByDescending(x => x.n).Take(10).ToList();
            if (errs.Count == 0) sb.AppendLine("- none in the attached logs");
            foreach (var e in errs) sb.AppendLine($"- `{e.hash}` {e.kind} in {e.where} on {e.screen}: {e.n}x");
            sb.AppendLine();

            sb.AppendLine("## 4. Stage funnel (campaign)");
            var stage = Logs.Where(l => Field(l, "mode") == "stage").GroupBy(l => IntField(l, "stage")).OrderBy(g => g.Key).ToList();
            if (stage.Count == 0) sb.AppendLine("- no campaign battles in the attached logs");
            else
            {
                sb.AppendLine("| Stage | Starts | Wins | Losses | Quits |");
                sb.AppendLine("|---|---|---|---|---|");
                foreach (var g in stage)
                    sb.AppendLine($"| {g.Key / GameData.StagesPerChapter + 1}-{g.Key % GameData.StagesPerChapter + 1} | {g.Count(l => Field(l, "e") == TelemetryEvents.StageStart)} | {g.Count(l => Field(l, "e") == TelemetryEvents.StageWin)} | {g.Count(l => Field(l, "e") == TelemetryEvents.StageLose)} | {g.Count(l => Field(l, "e") == TelemetryEvents.StageQuit)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 5. Summons");
            var sums = Logs.Where(l => Field(l, "e") == TelemetryEvents.Summon).ToList();
            if (sums.Count == 0) sb.AppendLine("- none");
            else
            {
                int total = sums.Sum(l => IntField(l, "count"));
                sb.AppendLine($"- {total} heroes from {sums.Count} pulls: " + string.Join(", ", new[] { "common", "rare", "epic", "legendary", "mythical" }.Select(r => $"{r} {sums.Sum(l => IntField(l, r))}")));
            }
            sb.AppendLine();

            sb.AppendLine("## 6. Features nobody opened");
            var used = new HashSet<string>(Logs.Where(l => Field(l, "e") == TelemetryEvents.FeatureFirstUse).Select(l => Field(l, "feature")));
            sb.AppendLine(Logs.Count == 0 ? "- no play logs attached" : "- " + string.Join(", ", TelemetryEvents.Features.Where(f => !used.Contains(f))));
            sb.AppendLine();

            sb.AppendLine("## 7. Decisions and actions (owner fills in)");
            sb.AppendLine("- Fix now (next daily build):");
            sb.AppendLine("- Fix this stage:");
            sb.AppendLine("- Park (with reason):");
            sb.AppendLine("- Ask testers next week:");
            return sb.ToString();
        }

        static double Median(List<int> v)
        {
            if (v.Count == 0) return 0;
            var s = v.OrderBy(x => x).ToList(); int m = s.Count / 2;
            return s.Count % 2 == 1 ? s[m] : (s[m - 1] + s[m]) / 2.0;
        }
    }
}
