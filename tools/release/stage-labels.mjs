#!/usr/bin/env node
// Which owner gate does a PR (or a whole stage) need? Owner decision 2026-12-04 (ORG.md §6, DECISIONS.md): a stage with
// no art, balance or store change merges by itself once CI, the candidate build and the art + QA gates pass; anything
// else waits for the owner. This makes "is it art?" mechanical: it reads the changed files, not anyone's judgement.
//
//   node tools/release/stage-labels.mjs --pr 92 [--apply]     one PR (gh); --apply sets its labels
//   node tools/release/stage-labels.mjs --prs 87,88,92        a stage: the union of its PRs
//   node tools/release/stage-labels.mjs --range main..stage/13
//
// Labels: stage:art, stage:balance, stage:store, or stage:auto-ok when none applies. "owner-hold" (set by hand) also
// blocks auto-merge. The PR workflow (.github/workflows/sigilbound-pr-labels.yml) runs this on every PR push.
// When in doubt a data path counts as art: a false "art" costs the owner one look. Code that changes a look is caught by
// the art director's gate on the candidate build, which every stage passes, auto-merged or not.
import { execFileSync } from "node:child_process";
import { pathToFileURL } from "node:url";

const IMG = /\.(png|jpe?g|tga|psd|exr|webp|ktx2|tif|tiff|svg|gif)$/i;
const MODEL = /\.(glb|gltf|fbx|blend|obj|vrm)$/i;
const ANIM = /\.(anim|controller|overrideController|mask)$/i;
const SHADER = /\.(shader|hlsl|cginc|shadergraph|shadersubgraph|compute|mat)$/i;

export const RULES = {
  art: [
    (f) => f.startsWith("docs/") && !f.startsWith("docs/sigilbound/store/") ? false : IMG.test(f) || MODEL.test(f) || ANIM.test(f) || SHADER.test(f), // docs evidence shots are not art
    (f) => f.startsWith("public/game/models/") && !f.endsWith(".md"),
    // Model and rig data in the pipelines (face_lock.json, piece_seat.json, titan.json...). Their code (.mjs, .py) is not
    // art by itself: a look change made by code shows in the candidate build, which the art director gates on every stage.
    (f) => /^unity\/Tools~\/(models|blenderforge)\/.*\.json$/.test(f) && !/package(-lock)?\.json$/.test(f),
    (f) => f.startsWith("unity/Assets/StreamingAssets/Models/") && !f.endsWith(".md"),
    (f) => f.startsWith("unity/Assets/Sigilbound/Art/") || f.startsWith("unity/Assets/Sigilbound/Shaders/") || f.startsWith("unity/Assets/Sigilbound/Client/Shaders/"),
    (f) => /^unity\/Assets\/Sigilbound\/Core\/(Kit|Art|Rig)\//.test(f),
    (f) => /^unity\/Assets\/Sigilbound\/Core\/(Looks|HeroArt[^/]*|FaceExpressions|SpringSolver|SceneGen|SceneMeshes[^/]*|Biomes)\.cs$/.test(f),
    (f) => /^unity\/Assets\/Resources\/(Portraits|Heroes|Scenery|Skin|StatusIcons)\//.test(f),
    (f) => /^public\/game\/(art|three3d)\.js$/.test(f) || f === "public/game/icon.svg",
  ],
  balance: [
    (f) => /^unity\/Assets\/Sigilbound\/Core\/(GameData|Roster|TitanSpec|Relics|Orchard|Promo|Trials)\.cs$/.test(f),
    (f) => f === "public/game/data.js" || f.startsWith("docs/sigilbound/design/ECONOMY"),
  ],
  store: [
    (f) => f.startsWith("docs/sigilbound/store/") || f === "unity/Assets/Sigilbound/Editor/ProjectSetup.cs",
    (f) => f === "unity/Assets/Resources/Licences.txt" || f === "unity/Assets/Sigilbound/Core/LicenceText.cs",
  ],
};

// Scored gate changes (owner decision 2026-12-05, card for PR #170: "treat scored check changes as non-art"). The hero
// gates' code sits under Core/Rig, which counts as art by its folder, but a gate threshold changes no hero's look. A PR
// that changes one of GATE_FILES is not art for that file when its description carries a gate-eval score block that
//   - says "better" by the gate-eval rule (more catches with no more false alarms, or fewer false alarms with no fewer
//     catches), and
//   - has an "after" line equal to what tools/release/gate-eval.mjs measures on the PR's own copy ("gates today").
// The block, as tools/release/gate-eval/README.md shows it:
//   gate-eval before: catches 4/7, false alarms 6/16
//   gate-eval after: catches 4/7, false alarms 2/16
//   gate-eval verdict: better (3 runs)
// Anything else the PR changes is labelled as usual, so a model or shader in the same PR still makes it art.
export const GATE_FILES = new Set(["unity/Assets/Sigilbound/Core/Rig/TearCheck.cs"]);
export function parseScoreBlock(body) {
  const line = (k) => new RegExp("^\\s*gate-eval " + k + ":\\s*catches (\\d+)/(\\d+), false alarms (\\d+)/(\\d+)\\s*$", "m").exec(body ?? "");
  const b = line("before"), a = line("after"), v = /^\s*gate-eval verdict:\s*([a-z]+)\b/m.exec(body ?? "");
  if (!b || !a || !v) return null;
  const n = (m) => ({ catches: +m[1], fails: +m[2], falseAlarms: +m[3], passes: +m[4] });
  return { before: n(b), after: n(a), verdict: v[1] };
}
// measured: { catches, fails, falseAlarms, passes } of "gates today" on this checkout, or null when it could not be run.
export function scoredGate(files, body, measured) {
  const gate = files.filter((f) => GATE_FILES.has(f));
  if (gate.length === 0) return { exempt: [], why: "" };
  const blk = parseScoreBlock(body);
  if (!blk) return { exempt: [], why: "gate file changed with no gate-eval score block in the description" };
  const dc = blk.after.catches - blk.before.catches, df = blk.after.falseAlarms - blk.before.falseAlarms;
  const better = (dc > 0 && df <= 0) || (df < 0 && dc >= 0);
  if (!better || blk.verdict !== "better") return { exempt: [], why: `the score block does not show an improvement (catches ${dc >= 0 ? "+" : ""}${dc}, false alarms ${df >= 0 ? "+" : ""}${df}, verdict ${blk.verdict})` };
  if (!measured) return { exempt: [], why: "gate-eval could not be run on this checkout, so the score block is unverified" };
  const same = ["catches", "fails", "falseAlarms", "passes"].every((k) => blk.after[k] === measured[k]);
  if (!same) return { exempt: [], why: `the score block's "after" (catches ${blk.after.catches}/${blk.after.fails}, false alarms ${blk.after.falseAlarms}/${blk.after.passes}) is not what gate-eval measures here (catches ${measured.catches}/${measured.fails}, false alarms ${measured.falseAlarms}/${measured.passes})` };
  return { exempt: gate, why: `scored gate change: catches ${blk.before.catches} -> ${blk.after.catches} of ${blk.after.fails}, false alarms ${blk.before.falseAlarms} -> ${blk.after.falseAlarms} of ${blk.after.passes} (verified)` };
}

// files: changed paths; changelog: the ADDED lines of unity/Assets/Resources/Changelog.txt (a "balance:" line is balance).
// scored: the result of scoredGate for this PR (its exempt files are not art); omitted = no exemption.
export function classify(files, changelog = [], scored = null) {
  const hits = { art: [], balance: [], store: [] }, exempt = new Set(scored?.exempt ?? []);
  for (const f of files) for (const [k, rules] of Object.entries(RULES)) if (rules.some((r) => r(f)) && !(k === "art" && exempt.has(f))) hits[k].push(f);
  const bal = changelog.filter((l) => /^\s*balance:/i.test(l));
  if (bal.length) hits.balance.push(...bal.map((l) => `Changelog: ${l.trim()}`));
  const labels = Object.keys(hits).filter((k) => hits[k].length).map((k) => `stage:${k}`);
  return { labels: labels.length ? labels : ["stage:auto-ok"], hits, autoMerge: labels.length === 0, scored: scored?.why || "" };
}

const CHANGELOG = "unity/Assets/Resources/Changelog.txt";
const sh = (c, a) => execFileSync(c, a, { encoding: "utf8", maxBuffer: 256 << 20 }).trim();
const added = (diff) => { const out = []; let inCl = false;
  for (const l of diff.split("\n")) { if (l.startsWith("diff --git")) inCl = l.includes(CHANGELOG); else if (inCl && l.startsWith("+") && !l.startsWith("+++")) out.push(l.slice(1)); }
  return out; };
const prFiles = (n) => ({ files: sh("gh", ["pr", "diff", String(n), "--name-only"]).split("\n").filter(Boolean), changelog: added(sh("gh", ["pr", "diff", String(n)])) });
const prBody = (n) => { try { return JSON.parse(sh("gh", ["pr", "view", String(n), "--json", "body"])).body ?? ""; } catch { return ""; } };
// "gates today" on this checkout (no image checks needed for the gates in use), or null when the eval is not here.
async function measureGates() {
  try {
    const core = await import("./gate-eval-core.mjs"), ev = await import("./gate-eval.mjs"), cases = ev.loadCases();
    const s = core.score(cases, core.runSet(core.SETS["gates today"], cases, () => null));
    return { catches: s.catches.length, fails: s.fails, falseAlarms: s.falseAlarms.length, passes: s.passes };
  } catch { return null; }
}

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) {
  const a = process.argv.slice(2), opt = (n) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : undefined; };
  let files = [], changelog = [], scored = null;
  if (opt("--pr")) { ({ files, changelog } = prFiles(opt("--pr"))); if (files.some((f) => GATE_FILES.has(f))) scored = scoredGate(files, prBody(opt("--pr")), await measureGates()); }
  // a stage: each PR's gate files are judged with that PR's own description (the measure is this checkout's, the stage's)
  else if (opt("--prs")) { const m = await measureGates(), ex = []; let why = [];
    for (const n of opt("--prs").split(",")) { const p = prFiles(n.trim()); files.push(...p.files); changelog.push(...p.changelog);
      if (p.files.some((f) => GATE_FILES.has(f))) { const g = scoredGate(p.files, prBody(n.trim()), m); ex.push(...g.exempt); why.push(`#${n.trim()}: ${g.why}`); if (g.exempt.length === 0) ex.length = 0, why.push("(so the gate files count as art for the stage)"); } }
    if (why.length) scored = { exempt: why.some((w) => w.startsWith("(so")) ? [] : [...new Set(ex)], why: why.join("; ") }; }
  else if (opt("--range")) { files = sh("git", ["diff", "--name-only", "--no-renames", opt("--range")]).split("\n").filter(Boolean); changelog = added(sh("git", ["diff", opt("--range"), "--", CHANGELOG])); }
  else { console.error("usage: stage-labels.mjs --pr N [--apply] | --prs a,b,c | --range A..B"); process.exit(2); }
  const r = classify([...new Set(files)], changelog, scored);
  console.log(`labels: ${r.labels.join(", ")}${r.autoMerge ? " (no art, balance or store change: may auto-merge after every gate)" : " (waits for the owner)"}`);
  if (r.scored) console.log(`gate files: ${r.scored}`);
  for (const [k, v] of Object.entries(r.hits)) if (v.length) console.log(`${k}:\n${v.slice(0, 15).map((f) => "  " + f).join("\n")}${v.length > 15 ? `\n  ... ${v.length - 15} more` : ""}`);
  if (a.includes("--apply") && opt("--pr")) {
    const all = ["stage:art", "stage:balance", "stage:store", "stage:auto-ok"];
    const colors = { "stage:art": "D93F0B", "stage:balance": "FBCA04", "stage:store": "5319E7", "stage:auto-ok": "0E8A16" };
    for (const l of all) try { sh("gh", ["label", "create", l, "--color", colors[l], "--description", "Set by tools/release/stage-labels.mjs (owner rule 2026-12-04)"]); } catch { /* exists */ }
    const remove = all.filter((l) => !r.labels.includes(l));
    sh("gh", ["pr", "edit", opt("--pr"), "--add-label", r.labels.join(","), "--remove-label", remove.join(",")]);
    console.log(`applied to PR #${opt("--pr")}`);
  }
}
