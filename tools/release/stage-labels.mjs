#!/usr/bin/env node
// Which owner gate does a PR (or a whole stage) need? Owner decision 2026-12-04 (ORG.md §6, DECISIONS.md): a stage with
// no art, balance or store change merges by itself once CI, the candidate build and the art + QA gates pass; anything
// else waits for the owner. This makes "is it art?" mechanical: it reads the changed files, not anyone's judgement.
//
//   node tools/release/stage-labels.mjs --pr 92 [--apply] [--branch codex/x]   one PR (gh); --apply sets its labels
//                                                     (and owner-hold when --branch is a codex/ branch)
//   node tools/release/stage-labels.mjs --prs 87,88,92        a stage: the union of its PRs
//   node tools/release/stage-labels.mjs --range main..stage/13
//
// Labels: stage:art, stage:balance, stage:store, or stage:auto-ok when none applies. "owner-hold" (set by hand) also
// blocks auto-merge. The PR workflow (.github/workflows/sigilbound-pr-labels.yml) runs this on every PR push.
// When in doubt a data path counts as art: a false "art" costs the owner one look. Code that changes a look is caught by
// the reviewer's look at the candidate build, which every stage passes, auto-merged or not.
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
    // art by itself: a look change made by code shows in the candidate build, which the reviewer looks at on every stage.
    (f) => /^unity\/Tools~\/(models|blenderforge)\/.*\.json$/.test(f) && !/package(-lock)?\.json$/.test(f),
    (f) => f.startsWith("unity/Assets/StreamingAssets/Models/") && !f.endsWith(".md"),
    // Art dropped by Codex or a person for Claude to integrate (docs/sigilbound/studio/CODEX_WORKFLOW.md): manifests count too.
    (f) => f.startsWith("unity/Tools~/artgen/intake/") && !f.endsWith(".md") && !f.endsWith("TEMPLATE.manifest.json"),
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

// Owner rule 2026-12-20 (docs/sigilbound/studio/CODEX_WORKFLOW.md section 8): every PR from a Codex branch waits for the
// owner, whatever it changes, so the PR workflow adds "owner-hold" to it. Only ever added here, never removed (the owner
// takes it off by hand).
export const holdFor = (branch = "") => /^codex\//i.test(branch);

// files: changed paths; changelog: the ADDED lines of unity/Assets/Resources/Changelog.txt (a "balance:" line is balance).
export function classify(files, changelog = []) {
  const hits = { art: [], balance: [], store: [] };
  for (const f of files) for (const [k, rules] of Object.entries(RULES)) if (rules.some((r) => r(f))) hits[k].push(f);
  const bal = changelog.filter((l) => /^\s*balance:/i.test(l));
  if (bal.length) hits.balance.push(...bal.map((l) => `Changelog: ${l.trim()}`));
  const labels = Object.keys(hits).filter((k) => hits[k].length).map((k) => `stage:${k}`);
  return { labels: labels.length ? labels : ["stage:auto-ok"], hits, autoMerge: labels.length === 0 };
}

const CHANGELOG = "unity/Assets/Resources/Changelog.txt";
const sh = (c, a) => execFileSync(c, a, { encoding: "utf8", maxBuffer: 256 << 20 }).trim();
const added = (diff) => { const out = []; let inCl = false;
  for (const l of diff.split("\n")) { if (l.startsWith("diff --git")) inCl = l.includes(CHANGELOG); else if (inCl && l.startsWith("+") && !l.startsWith("+++")) out.push(l.slice(1)); }
  return out; };
// The files list, not `gh pr diff`: GitHub refuses a diff over 300 files (PR 384, 2026-12-27). It serves 100 files a page, 3000 at most.
export function fromPages(page) {
  const files = [], changelog = [];
  for (let p = 1; ; p++) {
    const list = page(p);
    for (const f of list) {
      files.push(f.filename);
      if (f.filename !== CHANGELOG) continue;
      if (typeof f.patch !== "string") throw new Error("GitHub sent no patch for the changelog, so its balance lines can't be read");
      changelog.push(...added(`diff --git ${CHANGELOG}\n${f.patch}`));
    }
    if (list.length < 100) return { files, changelog };
  }
}
const prFiles = (n) => fromPages((p) => JSON.parse(sh("gh", ["api", `repos/{owner}/{repo}/pulls/${n}/files?per_page=100&page=${p}`])));

if (import.meta.url === pathToFileURL(process.argv[1] || "").href) {
  const a = process.argv.slice(2), opt = (n) => { const i = a.indexOf(n); return i >= 0 ? a[i + 1] : undefined; };
  let files = [], changelog = [];
  if (opt("--pr")) ({ files, changelog } = prFiles(opt("--pr")));
  else if (opt("--prs")) for (const n of opt("--prs").split(",")) { const p = prFiles(n.trim()); files.push(...p.files); changelog.push(...p.changelog); }
  else if (opt("--range")) { files = sh("git", ["diff", "--name-only", "--no-renames", opt("--range")]).split("\n").filter(Boolean); changelog = added(sh("git", ["diff", opt("--range"), "--", CHANGELOG])); }
  else { console.error("usage: stage-labels.mjs --pr N [--apply] | --prs a,b,c | --range A..B"); process.exit(2); }
  const r = classify([...new Set(files)], changelog);
  console.log(`labels: ${r.labels.join(", ")}${r.autoMerge ? " (no art, balance or store change: may auto-merge after every gate)" : " (waits for the owner)"}`);
  for (const [k, v] of Object.entries(r.hits)) if (v.length) console.log(`${k}:\n${v.slice(0, 15).map((f) => "  " + f).join("\n")}${v.length > 15 ? `\n  ... ${v.length - 15} more` : ""}`);
  if (a.includes("--apply") && opt("--pr")) {
    const all = ["stage:art", "stage:balance", "stage:store", "stage:auto-ok"];
    const colors = { "stage:art": "D93F0B", "stage:balance": "FBCA04", "stage:store": "5319E7", "stage:auto-ok": "0E8A16" };
    for (const l of all) try { sh("gh", ["label", "create", l, "--color", colors[l], "--description", "Set by tools/release/stage-labels.mjs (owner rule 2026-12-04)"]); } catch { /* exists */ }
    const remove = all.filter((l) => !r.labels.includes(l));
    const add = [...r.labels];
    if (holdFor(opt("--branch"))) {
      try { sh("gh", ["label", "create", "owner-hold", "--color", "B60205", "--description", "Waits for the owner (set by hand, or on every codex/ PR)"]); } catch { /* exists */ }
      add.push("owner-hold");
      console.log(`owner-hold: ${opt("--branch")} is a Codex branch (owner rule 2026-12-20)`);
    }
    sh("gh", ["pr", "edit", opt("--pr"), "--add-label", add.join(","), "--remove-label", remove.join(",")]);
    console.log(`applied to PR #${opt("--pr")}`);
  }
}
