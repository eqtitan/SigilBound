#!/usr/bin/env node
// Makes the code that unlocks Developer tools in tester builds (owner decision tester-tools-262: only the owner has it).
//   node tools/dev-code/make-code.mjs            first code (refuses when there already is one)
//   node tools/dev-code/make-code.mjs --replace  a new code: every device has to be unlocked again from the next build on
// The code (six random words) goes ONLY into <home>/.sigilbound/dev-tools-code.txt. It is never printed, and nothing in the
// repo holds it: Core/DevToolsCode.cs gets a random salt and SHA-256(PBKDF2-HMAC-SHA256(code, salt)), which can check a code
// but not give it back. Six words out of a few thousand are over 65 bits, so guessing from the public hash is hopeless; the
// script refuses a word pool that would make it weaker. Never paste the code file into a chat, PR, log or the brain.
import { createHash, pbkdf2Sync, randomBytes, randomInt } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { homedir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const ROOT = join(dirname(fileURLToPath(import.meta.url)), "..", "..");
const WORDS = 6, ITERATIONS = 200000, MIN_BITS = 65;
const file = join(homedir(), ".sigilbound", "dev-tools-code.txt");
if (existsSync(file) && !process.argv.includes("--replace")) {
  console.error("There already is a code file; --replace makes a new code. Nothing changed.");
  process.exit(1);
}

// The words come from the project's own docs: plain lower-case words used at least four times.
const count = new Map();
for (const f of execFileSync("git", ["ls-files", "docs"], { cwd: ROOT, encoding: "utf8", maxBuffer: 1 << 26 }).split("\n").filter((f) => f.endsWith(".md"))) {
  const text = readFileSync(join(ROOT, f), "utf8").replace(/```[\s\S]*?```|`[^`]*`|https?\S+/g, "");
  for (const [w] of text.matchAll(/(?<![\w/.\-])[a-z]{4,8}(?![\w/\-(])/g)) count.set(w, (count.get(w) ?? 0) + 1);
}
const pool = [...count].filter(([, n]) => n >= 4).map(([w]) => w);
const bits = WORDS * Math.log2(pool.length);
if (!(bits >= MIN_BITS)) { console.error(`Only ${pool.length} words to pick from (${bits.toFixed(0)} bits, ${MIN_BITS} needed). Nothing changed.`); process.exit(1); }

const code = Array.from({ length: WORDS }, () => pool[randomInt(pool.length)]).join(" ");   // already in DevLock.Normal form
const salt = randomBytes(16);
const check = createHash("sha256").update(pbkdf2Sync(code, salt, ITERATIONS, 32, "sha256")).digest();
const src = `#if !SB_STORE
// Written by tools/dev-code/make-code.mjs: don't edit by hand. A salt and a slow, one-way hash of the code that unlocks
// Developer tools (Core/DevTools.cs). The code itself is only on the owner's computer.
namespace Sigilbound.Core
{
    public static class DevToolsCode
    {
        public const int Iterations = ${ITERATIONS};
        public const string Salt = "${salt.toString("base64")}";
        public const string Check = "${check.toString("base64")}";
    }
}
#endif
`;
mkdirSync(dirname(file), { recursive: true });
writeFileSync(file, code + "\n", { mode: 0o600 });
writeFileSync(join(ROOT, "unity/Assets/Sigilbound/Core/DevToolsCode.cs"), src);
console.log(`Code file written (${WORDS} words, ${bits.toFixed(0)} bits). Core/DevToolsCode.cs has its salt and hash.`);
