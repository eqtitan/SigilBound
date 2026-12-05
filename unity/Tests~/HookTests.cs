// The studio guard hook (tools/hooks/guard.mjs, owner decision 2026-12-05: L4, rules in code): runs its node tests
// (sample hook inputs, blocked and allowed), and checks .claude/settings.json wires it for Bash and PowerShell and that
// the CLAUDE.md lines it enforces say so.
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

static class HookTests
{
    public static void Run(Action<bool, string> check)
    {
        string repo = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null && repo == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "tools", "hooks", "guard.mjs"))) repo = d.FullName;
        check(repo != null, "hooks: tools/hooks/guard.mjs found");
        if (repo == null) return;

        // The node tests (Node 22 on the runners reads a folder as a module, so the file is named: L162).
        string output = "", err = ""; int code = -1;
        try
        {
            var psi = new ProcessStartInfo("node", "--test tools/hooks/guard.test.mjs") { WorkingDirectory = repo, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi);
            var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(120000)) { try { p.Kill(); } catch (InvalidOperationException) { } }
            output = o.Result; err = e.Result; code = p.HasExited ? p.ExitCode : -1;
        }
        catch (System.ComponentModel.Win32Exception ex) { err = "node not found: " + ex.Message; }
        bool passed = code == 0 && output.Contains("fail 0");
        check(passed, "hooks: node --test tools/hooks/guard.test.mjs passes (push to main, force push, Unity version files from the laptop-review worktree and secrets are blocked; own-branch pushes and ordinary commits are not)"
              + (passed ? "" : $" - exit {code}: {Last(output + err)}"));

        // settings.json: a PreToolUse hook on Bash and PowerShell running the guard; no permission loosened by it.
        var settingsPath = Path.Combine(repo, ".claude", "settings.json");
        bool wired = false, noAllow = false;
        if (File.Exists(settingsPath))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
            var root = doc.RootElement;
            if (root.TryGetProperty("hooks", out var hooks) && hooks.TryGetProperty("PreToolUse", out var pre))
                foreach (var entry in pre.EnumerateArray())
                {
                    string matcher = entry.TryGetProperty("matcher", out var m) ? m.GetString() ?? "" : "";
                    if (!matcher.Contains("Bash") || !matcher.Contains("PowerShell") || !entry.TryGetProperty("hooks", out var hs)) continue;
                    foreach (var h in hs.EnumerateArray())
                        if (h.TryGetProperty("command", out var c) && (c.GetString() ?? "").Contains("tools/hooks/guard.mjs")) wired = true;
                }
            noAllow = !(root.TryGetProperty("permissions", out var perms) && perms.TryGetProperty("allow", out var allow) && allow.GetArrayLength() > 0);
        }
        check(wired, "hooks: .claude/settings.json runs tools/hooks/guard.mjs as a PreToolUse hook on Bash and PowerShell");
        check(noAllow, "hooks: the project settings add no permission allow rules (the guard only blocks)");

        string claude = File.ReadAllText(Path.Combine(repo, "CLAUDE.md"));
        check(claude.Contains("the lead merges to main after owner approval (L014) (enforced by hook") && claude.Contains("personal data in the repo or the brain (enforced by hook")
              && claude.Contains("Give every subagent an output contract: summary shape, length cap, paths not file contents."),
            "hooks: CLAUDE.md marks the rules the guard enforces \"(enforced by hook)\" and has the subagent output-contract rule");
        string gi = File.ReadAllText(Path.Combine(repo, ".gitignore"));
        check(gi.Contains("unity/Tests~/.last-run") && gi.Contains("tools/hooks/warnings.log"), "hooks: the Tests~ stamp file and the warn-mode log are git-ignored");
        // Owner, 2026-12-05: "GO, warn-only for the first day". Enforcing is dropping --warn (and this check with it).
        check(File.Exists(settingsPath) && Regex.IsMatch(File.ReadAllText(settingsPath), @"tools/hooks/guard\.mjs[^,]*--warn"), "hooks: the guard runs warn-only for now (--warn in .claude/settings.json): would-be blocks are warned and logged, nothing is stopped");
    }

    static string Last(string s) { var lines = s.Trim().Split('\n'); return lines.Length == 0 ? "" : string.Join(" | ", lines[Math.Max(0, lines.Length - 3)..]).Trim(); }
}
