// Tests for tools/hooks/guard.mjs: sample hook inputs, blocked and allowed. Run: node --test tools/hooks/guard.test.mjs
// (Tests~ runs it too: HookTests.cs). git is faked, so no repository state is needed.
import test from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { commands, decide, scanDiff, stampWarning, RULES, logLine } from "./guard.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
// A fake git: the answers a test gives for each subcommand (missing = an empty answer).
const fakeGit = (o = {}) => (args) => {
  const k = args.join(" ");
  if (k === "rev-parse --abbrev-ref HEAD") return (o.branch ?? "feat/x") + "\n";
  if (k === "rev-parse --show-toplevel") return (o.top ?? here) + "\n";
  if (k === "rev-parse HEAD") return (o.head ?? "a".repeat(40)) + "\n";
  if (k === "rev-parse HEAD^") return (o.parent ?? "b".repeat(40)) + "\n";
  if (k === "diff --cached --name-only") return (o.staged ?? []).join("\n");
  if (k.startsWith("diff --cached -U0")) return o.diff ?? "";
  if (k === "diff --name-only") return (o.unstaged ?? []).join("\n");
  if (k.startsWith("diff -U0")) return o.udiff ?? "";
  return "";
};
const run = (command, o = {}, cwd = "C:/Users/x/SigilBound/.claude/worktrees/some-lane") => decide({ tool_name: "Bash", tool_input: { command }, cwd }, fakeGit(o));
const blocked = (r) => assert.ok(r.block, "expected a block");
const allowed = (r) => assert.equal(r.block, null, `unexpected block: ${r.block}`);

test("push to main and force pushes are blocked; own-branch pushes are allowed", () => {
  for (const c of ["git push origin main", "git push origin HEAD:main", "git push origin feat/x:refs/heads/main", "git push --all origin", "git push origin +feat/x",
                   "git push --force origin feat/x", "git push -f", "git push -uf origin feat/x", "cd repo && git push origin main", "git -C repo push origin main"])
    blocked(run(c));
  blocked(run("git push", { branch: "main" }));
  for (const c of ["git push origin feat/x", "git push -u origin feat/x", "git push --force-with-lease origin feat/x", "git push", "git pull origin main", "git fetch origin main"])
    allowed(run(c));
  assert.match(run("git push origin main").block, /L014/);
});

test("a commit message that mentions git push origin main is not a push", () => {
  allowed(run(`git commit -m "$(cat <<'EOF'\nfix: never git push origin main; git push --force is blocked\nEOF\n)"`));
  allowed(run(`git commit -m "docs: git push origin main | git push -f"`));
  assert.deepEqual(commands(`git add a.txt && git commit -m "x; y"`), [["git", "add", "a.txt"], ["git", "commit", "-m", "x; y"]]);
});

test("Unity version files are blocked from the laptop-review worktree only", () => {
  const lr = "C:/Users/x/SigilBound/.claude/worktrees/sigilbound-laptop-review-b99d01";
  blocked(run("git add unity/Packages/manifest.json", {}, lr));
  blocked(run("git add ./unity/ProjectSettings/ProjectVersion.txt", {}, lr));
  blocked(run("git commit -m x", { staged: ["unity/Packages/manifest.json"] }, lr));
  blocked(run("git commit -am x", { unstaged: ["unity/ProjectSettings/ProjectVersion.txt"] }, lr));
  allowed(run("git add unity/Packages/manifest.json"));   // another worktree: a real package change can go through review
  allowed(run("git commit -m x", { staged: ["unity/Assets/a.cs"] }, lr));
  assert.match(run("git add unity/Packages/manifest.json", {}, lr).block, /L092/);
});

test("keys, tokens and personal data are blocked from commits", () => {
  blocked(run("git add .env"));
  blocked(run("git add tools/art-keys.env"));
  blocked(run("git commit -m x", { staged: ["config/.env.local"] }));
  const d = (line) => `+++ b/tools/x.mjs\n@@ -0,0 +1 @@\n+${line}\n`;
  // The samples are built from pieces so this file itself passes the scan it tests.
  const aws = "AKIA" + "ABCDEFGHIJKLMNOP";
  for (const line of [`const k = '${aws}';`, "token: ghp_" + "a".repeat(36), "FAL" + "_KEY=" + "abcd1234".repeat(3), "key = 'sk-ant-" + "x".repeat(30) + "'",
                      "-----BEGIN RSA " + "PRIVATE KEY-----", "pass" + "word = \"" + "hunter2".repeat(3) + "\"", "contact: jane.doe" + "@" + "gmail.com"])
    blocked(run("git commit -m x", { staged: ["tools/x.mjs"], diff: d(line) }));
  for (const line of ["Co-Authored-By: Claude <noreply@anthropic.com>", "see https://example.com", "mail test@example.com", "const token = readEnv('FAL_KEY');", "user@localhost"])
    allowed(run("git commit -m x", { staged: ["tools/x.mjs"], diff: d(line) }));
  assert.equal(scanDiff(`+++ b/a\n-old secret = '${aws}'\n`), null);   // removed lines don't count
  assert.match(run("git add .env").block, new RegExp(RULES.secret.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")));
});

test("a push without a passing Tests~ run on this commit warns, never blocks", () => {
  assert.match(stampWarning("", "a", "b"), /no full Tests~ run/);
  assert.match(stampWarning("a fail 2026", "a", "b"), /did not end/);
  assert.match(stampWarning("c pass 2026", "a", "b"), /not this commit/);
  assert.equal(stampWarning("a pass 2026", "a", "b"), null);
  assert.equal(stampWarning("b pass 2026", "a", "b"), null);   // tests ran, then the change was committed
  const r = run("git push origin feat/x", { top: path.join(here, "no-such-repo") });
  allowed(r); assert.match(r.warn, /L001/);
});

test("the script: exit 2 with one line on stderr for a block, exit 0 otherwise", () => {
  const script = path.join(here, "guard.mjs");
  const call = (command) => spawnSync(process.execPath, [script], { input: JSON.stringify({ tool_name: "Bash", tool_input: { command }, cwd: here }), encoding: "utf8" });
  const b = call("git push origin main");
  assert.equal(b.status, 2); assert.match(b.stderr, /^BLOCKED by tools\/hooks\/guard\.mjs: push to main - CLAUDE\.md: .*\(L014\)\n$/);
  assert.equal(call("ls -la").status, 0);
  assert.equal(spawnSync(process.execPath, [script], { input: "not json", encoding: "utf8" }).status, 0);
});

test("warn mode (--warn): a would-be block warns, is logged, and exits 0; enforce mode (no flag) still blocks", () => {
  const script = path.join(here, "guard.mjs");
  const log = path.join(os.tmpdir(), `sb-guard-test-${process.pid}.log`);
  fs.rmSync(log, { force: true });
  const call = (command, args) => spawnSync(process.execPath, [script, ...args], { input: JSON.stringify({ tool_name: "Bash", tool_input: { command }, cwd: here }), encoding: "utf8", env: { ...process.env, SB_GUARD_LOG: log } });
  const w = call("git push origin main", ["--warn"]);
  assert.equal(w.status, 0); assert.equal(w.stderr, "");
  assert.match(JSON.parse(w.stdout).systemMessage, /^WOULD BE BLOCKED \(warn-only mode.*push to main.*\(L014\)/);
  const lines = fs.readFileSync(log, "utf8").trim().split("\n");
  assert.equal(lines.length, 1); assert.deepEqual(lines[0].split("\t").slice(2), [run("git push origin main").block, "git push origin main"]);
  assert.equal(call("git push origin feat/x", ["--warn"]).status, 0);   // allowed commands log nothing
  assert.equal(fs.readFileSync(log, "utf8").trim().split("\n").length, 1);
  const e = call("git push origin main", []);
  assert.equal(e.status, 2); assert.match(e.stderr, /^BLOCKED by tools\/hooks\/guard\.mjs: push to main/);
  assert.equal(fs.readFileSync(log, "utf8").trim().split("\n").length, 1);   // enforce mode blocks; it doesn't log
  assert.equal(logLine("t", "c\td", "r\nx", "cmd"), "t\tc d\tr x\tcmd\n");   // tabs and newlines can't break a log line
  fs.rmSync(log, { force: true });
});
