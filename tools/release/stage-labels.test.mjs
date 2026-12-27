// The owner's auto-merge rule made mechanical (node --test tools/release)
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import { classify, fromPages, holdFor } from "./stage-labels.mjs";

test("code, tests, tools and docs only: auto-ok", () => {
  const r = classify(["unity/Assets/Sigilbound/Client/ResultsScreen.cs", "unity/Tests~/ResultsTimersTests.cs", "tools/unity-smoke-check.sh",
    "docs/sigilbound/brain/LESSONS.md", "docs/sigilbound/qa/evidence/step147/20-licences.png", ".github/workflows/sigilbound-unity.yml"],
    ["fix: the results screen shows the right timer"]);
  assert.deepEqual(r.labels, ["stage:auto-ok"]);
  assert.equal(r.autoMerge, true);
});

test("models, textures, shaders, animation, icons and look code are art", () => {
  for (const f of ["unity/Tools~/models/heroes_hd/SB_Hero_ember_HD.glb", "unity/Tools~/models/heroes_hd/ember.jpg", "unity/Tools~/blenderforge/face_lock.json",
    "unity/Assets/Sigilbound/Client/Shaders/Hero.shader", "unity/Assets/Resources/StatusIcons/burn.png", "unity/Assets/Sigilbound/Core/Kit/KitBuilder.cs",
    "unity/Assets/Sigilbound/Core/Looks.cs", "unity/Assets/Sigilbound/Core/Rig/RigExtras.cs", "public/game/models/heroes/x.glb", "unity/Assets/Sigilbound/Art/Idle.anim",
    "docs/sigilbound/store/icon_512.png"]) assert.ok(classify([f]).labels.includes("stage:art"), f);
});

test("balance by file or by a Changelog balance: line; store by store docs, app id and licences", () => {
  assert.deepEqual(classify(["unity/Assets/Sigilbound/Core/GameData.cs"]).labels, ["stage:balance"]);
  assert.deepEqual(classify(["unity/Assets/Resources/Changelog.txt"], ["balance: Titan hits 10% softer"]).labels, ["stage:balance"]);
  assert.deepEqual(classify(["docs/sigilbound/store/LISTING.md"]).labels, ["stage:store"]);
  // PR #87 (battle layout): pipeline code and a credits row are neither art nor store.
  assert.deepEqual(classify(["unity/Tools~/models/prepare-models.mjs", "unity/Assets/Resources/CREDITS.md", "unity/Tools~/models/package-lock.json"]).labels, ["stage:auto-ok"]);
  const mixed = classify(["unity/Assets/Sigilbound/Core/Roster.cs", "unity/Tools~/models/heroes_hd/a.glb"]);
  assert.deepEqual(mixed.labels, ["stage:art", "stage:balance"]);
  assert.equal(mixed.autoMerge, false);
});

test("an intake drop (Codex or outside art) is art, its manifest included; the intake README is not", () => {
  assert.ok(classify(["unity/Tools~/artgen/intake/hero_kael/manifest.json"]).labels.includes("stage:art"));
  assert.ok(classify(["unity/Tools~/artgen/intake/hero_kael/hero_kael.glb"]).labels.includes("stage:art"));
  assert.deepEqual(classify(["unity/Tools~/artgen/intake/README.md", "unity/Tools~/artgen/intake/TEMPLATE.manifest.json", "AGENTS.md"]).labels, ["stage:auto-ok"]);
});

test("every codex/ branch is held for the owner; other branches are not", () => {
  assert.ok(holdFor("codex/arena-retry-button"));
  assert.ok(holdFor("Codex/hero-kael-model"));
  for (const b of ["claude/fix-x", "stage/14", "auto-revert/123", "my-codex/x", "", undefined]) assert.equal(holdFor(b), false, String(b));
});

// Without pipefail tee's exit 0 hides a failed labelling: a codex/ PR would miss its owner-hold and the job would be green.
test("the label step runs with pipefail, so a failure is not hidden by tee", () => {
  const yml = fs.readFileSync(new URL("../../.github/workflows/sigilbound-pr-labels.yml", import.meta.url), "utf8");
  const step = yml.split(/^      - name: /m).find((s) => s.includes("stage-labels.mjs --pr"));
  assert.match(step, /\| tee /);
  assert.match(step, /^        shell: bash\b/m);
});

test("a pull request over 300 files is read page by page, with only the changelog's added lines", () => {
  const all = Array.from({ length: 354 }, (_, i) => ({ filename: `docs/f${i}.md` }));
  all[320] = { filename: "unity/Assets/Resources/Changelog.txt", patch: "@@ -1,2 +1,2 @@\n # What's new\n-balance: old\n+balance: Ember hits softer" };
  const asked = [], r = fromPages((p) => { asked.push(p); return all.slice((p - 1) * 100, p * 100); });
  assert.deepEqual(asked, [1, 2, 3, 4]);
  assert.equal(r.files.length, 354);
  assert.deepEqual(r.changelog, ["balance: Ember hits softer"]);
  assert.throws(() => fromPages(() => [{ filename: "unity/Assets/Resources/Changelog.txt" }]), /no patch/);
});
