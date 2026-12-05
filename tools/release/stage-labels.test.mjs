// The owner's auto-merge rule made mechanical (node --test tools/release)
import test from "node:test";
import assert from "node:assert/strict";
import { classify, parseScoreBlock, scoredGate, GATE_FILES } from "./stage-labels.mjs";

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

// Owner decision 2026-12-05 (card for PR #170): a scored gate change is not art, when the score block proves it.
const GATE = "unity/Assets/Sigilbound/Core/Rig/TearCheck.cs";
const BLOCK = "why\n\n```\ngate-eval before: catches 4/7, false alarms 6/16\ngate-eval after: catches 4/7, false alarms 2/16\ngate-eval verdict: better (3 runs)\n```\n";
const NOW = { catches: 4, fails: 7, falseAlarms: 2, passes: 16 };

test("a gate file with a verified, better score block is auto-ok; without it the file is art as before", () => {
  assert.ok(GATE_FILES.has(GATE));
  const files = [GATE, "tools/unity-smoke-check.sh", "unity/Tools~/models/tear_check.mjs", "unity/Tests~/TearCheckTests.cs"];
  assert.deepEqual(classify(files).labels, ["stage:art"]);                                  // no exemption asked for
  const g = scoredGate(files, BLOCK, NOW);
  assert.deepEqual(g.exempt, [GATE]);
  assert.deepEqual(classify(files, [], g).labels, ["stage:auto-ok"]);
  assert.match(classify(files, [], g).scored, /false alarms 6 -> 2 of 16 \(verified\)/);
  assert.deepEqual(parseScoreBlock(BLOCK).after, NOW);
});

test("no block, a block that is not better, an unverified or wrong 'after': the gate file stays art", () => {
  const files = [GATE];
  const art = (body, measured) => { const g = scoredGate(files, body, measured); assert.deepEqual(classify(files, [], g).labels, ["stage:art"], g.why); return g.why; };
  assert.match(art("just words", NOW), /no gate-eval score block/);
  assert.match(art(BLOCK.replace("after: catches 4/7, false alarms 2/16", "after: catches 4/7, false alarms 6/16"), { ...NOW, falseAlarms: 6 }), /does not show an improvement/);
  assert.match(art(BLOCK.replace("after: catches 4/7, false alarms 2/16", "after: catches 3/7, false alarms 2/16"), { ...NOW, catches: 3 }), /does not show an improvement/);  // fewer catches is never better
  assert.match(art(BLOCK.replace("after: catches 4/7, false alarms 2/16", "after: catches 5/7, false alarms 7/16"), { ...NOW, catches: 5, falseAlarms: 7 }), /does not show an improvement/); // mixed
  assert.match(art(BLOCK.replace("verdict: better", "verdict: same"), NOW), /does not show an improvement/);
  assert.match(art(BLOCK, null), /unverified/);
  assert.match(art(BLOCK, { ...NOW, falseAlarms: 3 }), /is not what gate-eval measures here/);          // the description claims more than the code does
});

test("the exemption covers the gate file only: other art in the same PR still needs the owner", () => {
  const files = [GATE, "unity/Assets/Sigilbound/Core/Rig/RigExtras.cs", "unity/Tools~/models/heroes_hd/SB_Hero_quill_HD.glb"];
  const g = scoredGate(files, BLOCK, NOW);
  const r = classify(files, [], g);
  assert.deepEqual(r.labels, ["stage:art"]);
  assert.deepEqual(r.hits.art, [files[1], files[2]]);
  assert.deepEqual(scoredGate(["unity/Assets/Sigilbound/Core/Rig/RigExtras.cs"], BLOCK, NOW).exempt, []);   // not a gate file: the block changes nothing
  assert.deepEqual(classify([GATE, "unity/Assets/Sigilbound/Core/GameData.cs"], [], scoredGate([GATE], BLOCK, NOW)).labels, ["stage:balance"]);
});

