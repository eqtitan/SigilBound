#!/usr/bin/env node
// Studio guard (owner decision 2026-12-05, autonomy ladder L4: "rules in code, not prose"). A Claude Code PreToolUse hook
// for the Bash and PowerShell tools (.claude/settings.json). It reads the hook's JSON from stdin and:
//   BLOCKS (exit 2, one line on stderr naming the CLAUDE.md rule and lesson):
//     - git push to main (a main refspec, --all/--mirror, or a bare push from main) or a force push (--force, -f, +refspec)
//     - git add / git commit of unity/Packages/manifest.json or unity/ProjectSettings/ProjectVersion.txt in the
//       laptop-review worktree (the owner's editor checkout)
//     - git add / git commit of keys, tokens or personal data: .env files, art-keys.env, and added lines in the staged
//       diff that look like API keys, tokens, private keys or email addresses
//   WARNS (exit 0, a systemMessage; never blocks): git push when the last full Tests~ run (unity/Tests~/.last-run, written
//     by Program.cs) didn't end "All checks passed." on this commit or its parent.
// It never allows anything: the normal permission rules still apply to every command it lets through.
// Pure checks are exported for tools/hooks/guard.test.mjs; git is only asked when stdin names a real command.
import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

export const RULES = {
  main: 'CLAUDE.md: "Agents push their own branch only; the lead merges to main after owner approval" (L014)',
  force: 'CLAUDE.md: "Agents push their own branch only" - no force push over shared history (L014)',
  unity: 'CLAUDE.md: "Never commit the local com.unity.pipeline line in unity/Packages/manifest.json or editor edits" from the editor worktree (L092)',
  secret: 'CLAUDE.md: "Never put keys, tokens or personal data in the repo or the brain." (L179)',
  tests: 'CLAUDE.md: "Push only when the LAST line of dotnet run -c Release is All checks passed." (L001)',
};

const PROTECTED = ["unity/Packages/manifest.json", "unity/ProjectSettings/ProjectVersion.txt"];
const SECRET_FILES = [/(^|\/)\.env(\.[^/]*)?$/i, /(^|\/)art-keys\.env$/i, /\.(pem|p12|pfx|keystore|jks)$/i];
export const SECRET_PATTERNS = [
  ["an AWS access key", /\bAKIA[0-9A-Z]{16}\b/],
  ["a GitHub token", /\b(ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{30,}\b|\bgithub_pat_[A-Za-z0-9_]{40,}\b/],
  ["an API key (sk-...)", /\bsk-(ant-|proj-)?[A-Za-z0-9_-]{24,}\b/],
  ["a Google API key", /\bAIza[0-9A-Za-z_-]{35}\b/],
  ["a Slack token", /\bxox[baprs]-[A-Za-z0-9-]{10,}\b/],
  ["a fal.ai / bearer key", /\b(FAL_KEY|GEMINI_API_KEY|ANTHROPIC_API_KEY|OPENAI_API_KEY|HF_TOKEN)\s*[=:]\s*['"]?[A-Za-z0-9:_-]{16,}/],
  ["a private key", /-----BEGIN [A-Z ]*PRIVATE KEY-----/],
  ["a secret assignment", /\b(api[_-]?key|secret|access[_-]?token|auth[_-]?token|password)\b\s*[:=]\s*['"][A-Za-z0-9+/=_-]{16,}['"]/i],
];
const EMAIL = /\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b/g;
// Addresses that are not personal data: tool and bot addresses, documentation placeholders.
const EMAIL_OK = /(^|[.@])(noreply|no-reply)[@.]|users\.noreply\.github\.com$|@example\.(com|org|net)$|@localhost$|@anthropic\.com$|\.(png|jpe?g|webp|gif|fbx|glb|gltf|obj|ktx2|wav|ogg|mp3|json|cs|js|mjs|py)$/i;   // last: asset names like icon@2x.png

// Splits a shell line into simple commands (on ; & | and newlines outside quotes) and each into words. Quoted text stays
// one word and heredoc bodies are dropped, so a commit message that mentions "git push origin main" is not a push.
export function commands(line) {
  const s = String(line).replace(/\r\n/g, "\n"), out = [];
  let words = [], word = "", has = false, q = null;
  const endWord = () => { if (has) words.push(word); word = ""; has = false; };
  const endCmd = () => { endWord(); if (words.length) out.push(words); words = []; };
  for (let i = 0; i < s.length; i++) {
    const c = s[i];
    if (q) { if (c === q) q = null; else if (c === "\\" && q === '"' && i + 1 < s.length) word += s[++i]; else word += c; continue; }
    if (c === '"' || c === "'") { q = c; has = true; continue; }
    if (c === "<" && s[i + 1] === "<") {   // heredoc: skip to the line holding only its delimiter
      const m = /^<<-?\s*(['"]?)([A-Za-z_][A-Za-z0-9_]*)\1/.exec(s.slice(i));
      if (m) {
        const nl = s.indexOf("\n", i); if (nl < 0) { i = s.length; break; }
        const end = new RegExp(`\\n[\\t ]*${m[2]}[\\t ]*(\\n|$)`).exec(s.slice(nl));
        endWord(); i = end ? nl + end.index + end[0].length - 1 : s.length; endCmd(); continue;
      }
    }
    if (c === "\n" || c === ";" || c === "&" || c === "|") { endCmd(); continue; }
    if (c === " " || c === "\t") { endWord(); continue; }
    word += c; has = true;
  }
  endCmd();
  return out;
}
// The git subcommand of a word list ("git -C x push ..." included) and its arguments, or null.
export function gitCall(words) {
  const i = words.findIndex((w) => /(^|[\\/])git(\.exe)?$/i.test(w));
  if (i < 0) return null;
  let j = i + 1;
  while (j < words.length && words[j].startsWith("-")) j += words[j] === "-C" || words[j] === "-c" ? 2 : 1;
  return j < words.length ? { sub: words[j], args: words.slice(j + 1) } : null;
}

// git push: a reason to block, or null. currentBranch() is asked only for a push that names no refspec.
export function checkPush(args, currentBranch) {
  if (args.some((a) => a === "--force" || a === "-f" || /^-[a-zA-Z]*f[a-zA-Z]*$/.test(a) && !a.startsWith("--")))
    return `force push - ${RULES.force}`;
  if (args.includes("--all") || args.includes("--mirror")) return `push of every branch (main included) - ${RULES.main}`;
  const refs = args.filter((a) => !a.startsWith("-"));
  if (refs.slice(1).some((r) => r.startsWith("+"))) return `force push (+refspec) - ${RULES.force}`;
  const targets = refs.slice(1).map((r) => (r.includes(":") ? r.split(":").pop() : r).replace(/^refs\/heads\//, ""));
  if (targets.includes("main")) return `push to main - ${RULES.main}`;
  if (targets.length === 0 && currentBranch && currentBranch() === "main") return `push from main with no branch named - ${RULES.main}`;
  return null;
}

// Paths a git add names (".", "-A" and "-u" mean "everything changed": the staged set is checked at commit time).
export function addedPaths(args) { return args.filter((a) => !a.startsWith("-")).map((p) => p.replace(/\\/g, "/").replace(/^\.\//, "")); }

export function protectedHit(paths) { return paths.find((p) => PROTECTED.some((q) => p === q || p.endsWith("/" + q))) || null; }
export function secretFileHit(paths) { return paths.find((p) => SECRET_FILES.some((re) => re.test(p))) || null; }

// Added lines of a unified diff that look like a key, a token or an email address: the first hit's description, or null.
export function scanDiff(diff) {
  let file = "";
  for (const line of String(diff).split(/\r?\n/)) {
    if (line.startsWith("+++ ")) { file = line.slice(4).replace(/^b\//, ""); continue; }
    if (!line.startsWith("+") || line.startsWith("+++")) continue;
    const text = line.slice(1);
    for (const [what, re] of SECRET_PATTERNS) if (re.test(text)) return `${what} in ${file}`;
    for (const m of text.match(EMAIL) || []) if (!EMAIL_OK.test(m)) return `an email address (${m.replace(/^(.).*(@.*)$/, "$1...$2")}) in ${file}`;
  }
  return null;
}

export function isLaptopReview(cwd) { return /sigilbound-laptop-review/i.test(String(cwd || "").replace(/\\/g, "/")); }

// The last full Tests~ run: "<sha> <pass|fail> <time>" in unity/Tests~/.last-run. Warns unless it passed on HEAD or HEAD^.
export function stampWarning(stampText, head, parent) {
  const [sha, result] = String(stampText || "").trim().split(/\s+/);
  if (!sha) return `no full Tests~ run recorded on this checkout - ${RULES.tests}`;
  if (result !== "pass") return `the last Tests~ run did not end "All checks passed." - ${RULES.tests}`;
  if (sha !== head && sha !== parent) return `the last passing Tests~ run was on ${sha.slice(0, 8)}, not this commit - ${RULES.tests}`;
  return null;
}

// One hook call: { block, warn } (strings or null). git(args) runs git in the command's folder.
export function decide(input, git) {
  const line = input?.tool_input?.command ?? "";
  const cwd = input?.cwd ?? process.cwd();
  let warn = null;
  for (const words of commands(line)) {
    const call = gitCall(words);
    if (!call) continue;
    if (call.sub === "push") {
      const why = checkPush(call.args, () => git(["rev-parse", "--abbrev-ref", "HEAD"]).trim());
      if (why) return { block: why, warn: null };
      try {
        const top = git(["rev-parse", "--show-toplevel"]).trim();
        const stamp = path.join(top, "unity", "Tests~", ".last-run");
        const head = git(["rev-parse", "HEAD"]).trim();
        let parent = ""; try { parent = git(["rev-parse", "HEAD^"]).trim(); } catch { /* first commit */ }
        warn = stampWarning(fs.existsSync(stamp) ? fs.readFileSync(stamp, "utf8") : "", head, parent);
      } catch { /* not a repo here: nothing to warn about */ }
    }
    if (call.sub === "add") {
      const paths = addedPaths(call.args);
      const sf = secretFileHit(paths); if (sf) return { block: `staging ${sf} (keys stay out of the repo) - ${RULES.secret}`, warn: null };
      if (isLaptopReview(cwd)) { const p = protectedHit(paths); if (p) return { block: `staging ${p} from the laptop-review worktree - ${RULES.unity}`, warn: null }; }
    }
    if (call.sub === "commit") {
      const all = call.args.some((a) => a === "-a" || a === "--all" || /^-[a-zA-Z]*a[a-zA-Z]*$/.test(a) && !a.startsWith("--"));
      let names = [], diff = "";
      try {
        names = git(["diff", "--cached", "--name-only"]).split(/\r?\n/).filter(Boolean);
        diff = git(["diff", "--cached", "-U0", "--no-color", "--no-ext-diff"]);
        if (all) { names = names.concat(git(["diff", "--name-only"]).split(/\r?\n/).filter(Boolean)); diff += "\n" + git(["diff", "-U0", "--no-color", "--no-ext-diff"]); }
      } catch { continue; }
      const sf = secretFileHit(names); if (sf) return { block: `committing ${sf} (keys stay out of the repo) - ${RULES.secret}`, warn: null };
      if (isLaptopReview(cwd)) { const p = protectedHit(names); if (p) return { block: `committing ${p} from the laptop-review worktree - ${RULES.unity}`, warn: null }; }
      const hit = scanDiff(diff); if (hit) return { block: `committing ${hit} - ${RULES.secret}`, warn: null };
    }
  }
  return { block: null, warn };
}

// Warn mode (owner, 2026-12-05: "GO, warn-only for the first day"): `--warn` turns every block into a warning and a line
// in the warnings log, and exits 0, so nothing is stopped. Without the flag the guard enforces. The log is
// tools/hooks/warnings.log (git-ignored; SB_GUARD_LOG overrides it, for tests): "<UTC time>\t<cwd>\t<reason>\t<command>".
export const LOG_DEFAULT = path.join(path.dirname(fileURLToPath(import.meta.url)), "warnings.log");
export function logLine(time, cwd, reason, command) {
  const one = (s) => String(s ?? "").replace(/[\t\r\n]+/g, " ").slice(0, 400);
  return `${time}\t${one(cwd)}\t${one(reason)}\t${one(command)}\n`;
}

function main(argv = process.argv.slice(2)) {
  const warnMode = argv.includes("--warn");
  let raw = "";
  try { raw = fs.readFileSync(0, "utf8"); } catch { return 0; }
  let input; try { input = JSON.parse(raw); } catch { return 0; }   // not ours to judge: let the normal rules decide
  const cwd = input?.cwd || process.cwd();
  const git = (args) => execFileSync("git", args, { cwd, encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], maxBuffer: 64 * 1024 * 1024 });
  const { block, warn } = decide(input, git);
  if (block && warnMode) {
    try { fs.appendFileSync(process.env.SB_GUARD_LOG || LOG_DEFAULT, logLine(new Date().toISOString(), cwd, block, input?.tool_input?.command)); } catch { /* the warning still shows */ }
    process.stdout.write(JSON.stringify({ systemMessage: `WOULD BE BLOCKED (warn-only mode, tools/hooks/guard.mjs): ${block}. Logged; once the guard enforces, this command is stopped.` }) + "\n");
    return 0;
  }
  if (block) { process.stderr.write(`BLOCKED by tools/hooks/guard.mjs: ${block}\n`); return 2; }
  if (warn) process.stdout.write(JSON.stringify({ systemMessage: `Warning (tools/hooks/guard.mjs): ${warn}` }) + "\n");
  return 0;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) process.exitCode = main();
