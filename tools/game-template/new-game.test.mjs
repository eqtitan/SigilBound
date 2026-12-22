// node --test tools/game-template/*.test.mjs : a new game comes out complete, clean of Sigilbound, and passes its own checks.
import test from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { create } from "./new-game.mjs";

test("a new game is complete and passes its own checks", () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), "new-game-"));
  try {
    const files = create(dir, { name: "Test Quest", engine: "Godot 4" });
    for (const f of ["CLAUDE.md", "ORG.md", "AGENTS.md", "START.md", ".claude/settings.json", ".claude/agents/reviewer.md", ".github/workflows/checks.yml", "tools/guard.mjs"])
      assert.ok(files.includes(f), `${f} is missing`);
    for (const f of files) {
      const text = fs.readFileSync(path.join(dir, f), "utf8");
      assert.ok(!/\{\{\w+\}\}/.test(text), `${f} has an unfilled placeholder`);
      // Only the history lines and the shared search tool may name Sigilbound.
      if (!["docs/LESSONS.md", "docs/DECISIONS.md", "tools/lessons-find.mjs", "tools/lessons-core.mjs"].includes(f)) assert.ok(!/sigilbound/i.test(text), `${f} mentions Sigilbound`);
    }
    const env = { ...process.env }; delete env.NODE_TEST_CONTEXT; // else the inner run reports to this one instead of printing
    const run = spawnSync(process.execPath, ["--test", "tools/project.test.mjs"], { cwd: dir, encoding: "utf8", env });
    assert.equal(run.status, 0, run.stdout + run.stderr);
    const find = spawnSync(process.execPath, ["tools/lessons-find.mjs", "preview", "broken"], { cwd: dir, encoding: "utf8" });
    assert.match(find.stdout, /^L001/);
    // The hook as Claude Code calls it: blocks with exit 2, lets the rest through.
    const hook = (command) => spawnSync(process.execPath, ["tools/guard.mjs"], { cwd: dir, encoding: "utf8", input: JSON.stringify({ tool_input: { command }, cwd: dir }) }).status;
    assert.equal(hook("git push origin main"), 2);
    assert.equal(hook("git push origin feat/x"), 0);
    assert.throws(() => create(dir, { name: "Again" }), /not empty/);
  } finally { fs.rmSync(dir, { recursive: true, force: true }); }
});
