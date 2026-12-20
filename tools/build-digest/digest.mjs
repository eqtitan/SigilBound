#!/usr/bin/env node
// Build digest: one page per CI run and the day's tester checklist. See tools/build-digest/README.md.
//
//   node tools/build-digest/digest.mjs unity-smoke [--compare] [--since-tag auto] [--json out.json]   # CI step
//   node tools/build-digest/digest.mjs --run 47474305681 [--compare-run 47414958576] [--since-tag build-848]
//   node tools/build-digest/digest.mjs --checklist [--build 870]
// Baselines: --baseline FILE (a build-digest.json), --compare (the last main build's build-digest.json from the
// unity-preview release, needs gh), --compare-run ID (another run's job logs). --since-tag TAG|auto diffs What's New
// against that build-NNN tag's Changelog.txt (auto = the newest build-* tag), never by date.
// Other options: --changelog FILE, --apk-bytes N (env APK_BYTES), --apk-estimate MB (env APK_ESTIMATE_MB), --task T
// (env TASK), --repo owner/name, --out FILE, --title TEXT, --date YYYY-MM-DD.
// Never fails a build: it exits 0 unless its own arguments are wrong.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { analyse, render, parseChangelog, newestEntries, testerChecklist, toJson, changelogSince, entryKey, applyBaselines } from './digest-core.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, '..', '..');
const CHANGELOG_REL = 'unity/Assets/Resources/Changelog.txt';

function args(argv) {
  const o = { _: [] };
  const flags = new Set(['checklist', 'compare']);
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--') && flags.has(a.slice(2))) o[a.slice(2)] = true;
    else if (a.startsWith('--')) { o[a.slice(2)] = argv[i + 1]; i++; }
    else o._.push(a);
  }
  return o;
}

const run = (cmd, a, opts = {}) => execFileSync(cmd, a, { encoding: 'utf8', maxBuffer: 256 * 1024 * 1024, stdio: ['ignore', 'pipe', 'pipe'], ...opts });
const gh = (...a) => run('gh', a);
const git = (...a) => run('git', a, { cwd: repoRoot });

function allChangelog(file) {
  try { return parseChangelog(fs.readFileSync(file ?? path.join(repoRoot, CHANGELOG_REL), 'utf8')); } catch { return []; }
}

// Every shots.log / player.log under the folder (named by sub-folder, "main" for the top), plus the image list.
function folderSources(dir) {
  const out = []; const images = [];
  const walk = (d) => {
    for (const ent of fs.readdirSync(d, { withFileTypes: true })) {
      const p = path.join(d, ent.name);
      if (ent.isDirectory()) { walk(p); continue; }
      const rel = path.relative(dir, p).split(path.sep).join('/');
      if (/\.(png|jpe?g)$/i.test(ent.name)) { images.push(rel); continue; }
      if (ent.name !== 'shots.log' && ent.name !== 'player.log' && ent.name !== 'stacks.txt') continue;
      const name = path.relative(dir, d).split(path.sep).join('/') || 'main';
      const kind = ent.name === 'shots.log' ? 'shots' : ent.name === 'player.log' ? 'player' : 'other';
      out.push({ name, kind, lines: fs.readFileSync(p, 'utf8').split('\n') });
    }
  };
  walk(dir);
  out.sort((a, b) => (a.name === 'main' ? -1 : b.name === 'main' ? 1 : a.name.localeCompare(b.name)));
  out.push({ name: 'images', kind: 'shotlist', lines: images });
  return out;
}

function runSources(repo, id) {
  if (!/^\d+$/.test(String(id))) throw new Error('a run id is a number');
  const info = JSON.parse(gh('api', `repos/${repo}/actions/runs/${id}`));
  const jobs = JSON.parse(gh('api', `repos/${repo}/actions/runs/${id}/jobs?per_page=100`)).jobs ?? [];
  const sources = [];
  for (const j of jobs) {
    if (j.conclusion === 'skipped' || !/android|linux|windows|release|checks/i.test(j.name)) continue;
    let text = '';
    try { text = gh('api', `repos/${repo}/actions/jobs/${j.id}/logs`); } catch { continue; }
    sources.push({ name: `job ${j.name}`, kind: 'joblog', lines: text.split('\n') });
  }
  const task = info.event === 'workflow_dispatch' ? (/(build-apk|checks-only|build-store-aab|get-license-file)/.exec(info.display_title ?? '')?.[1] ?? 'workflow_dispatch') : info.event === 'push' ? 'build-apk (push)' : info.event;
  return { sources, meta: { run: String(id), commit: info.head_sha, branch: info.head_branch, build: info.run_number, task } };
}

// The last main build's digest, kept on the unity-preview release by the CI step (main, smoke passed).
function previewBaseline(repo) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'sb-digest-'));
  try { gh('release', 'download', 'unity-preview', '--repo', repo, '-p', 'build-digest.json', '-D', dir, '--clobber'); return JSON.parse(fs.readFileSync(path.join(dir, 'build-digest.json'), 'utf8')); }
  catch { return null; }
}

// What's New at a build-NNN tag ("auto" = the newest build-* tag on the remote).
function tagChangelog(tag) {
  try {
    let t = tag;
    if (t === 'auto') {
      const tags = git('ls-remote', '--tags', 'origin', 'refs/tags/build-*').split('\n').map((l) => l.split('refs/tags/')[1]).filter((x) => x && /^build-\d+$/.test(x));
      if (!tags.length) return null;
      t = tags.sort((a, b) => +b.slice(6) - +a.slice(6))[0];
    }
    if (!/^build-\d+$/.test(t)) throw new Error('tags look like build-848');
    try { git('rev-parse', '--verify', '--quiet', `refs/tags/${t}`); } catch { git('fetch', '--depth=1', 'origin', `refs/tags/${t}:refs/tags/${t}`); }
    return { tag: t, entries: parseChangelog(git('show', `${t}:${CHANGELOG_REL}`)) };
  } catch { return null; }
}

function main() {
  const o = args(process.argv.slice(2));
  const repo = o.repo ?? 'eqtitan/SigilBound';
  const entries = allChangelog(o.changelog);
  if (o.checklist) {
    const tc = o['since-tag'] ? tagChangelog(o['since-tag']) : null;
    const list = tc ? changelogSince(entries, tc.entries.map((e) => entryKey(e))) : newestEntries(entries);
    process.stdout.write(testerChecklist(list, o.build ?? process.env.GITHUB_RUN_NUMBER, o.date ?? new Date().toISOString().slice(0, 10)) + '\n');
    return 0;
  }
  let sources, meta = {};
  if (o.run) ({ sources, meta } = runSources(repo, o.run));
  else if (o._[0]) {
    if (!fs.existsSync(o._[0])) { process.stdout.write(`# Build digest\n\nNo smoke folder at ${o._[0]} (the tour did not run).\n`); return 0; }
    sources = folderSources(o._[0]);
    meta = { run: process.env.GITHUB_RUN_ID, commit: process.env.GITHUB_SHA, branch: process.env.GITHUB_REF_NAME, build: process.env.GITHUB_RUN_NUMBER, task: o.task ?? process.env.TASK };
  } else { process.stderr.write('usage: digest.mjs <smoke-folder> | --run <id> | --checklist (see README.md)\n'); return 2; }
  if (o.task) meta.task = o.task;

  const a = analyse(sources);
  // The smoke check's accepted lines (move_baseline.txt, tear_baseline.txt), so the digest counts what the gate counts.
  const art = (n) => { try { return fs.readFileSync(path.join(repoRoot, 'docs', 'sigilbound', 'art', n), 'utf8'); } catch { return null; } };
  applyBaselines(a, art('move_baseline.txt'), art('tear_baseline.txt'));
  const apk = o['apk-bytes'] ?? process.env.APK_BYTES; if (!a.apkBytes && apk && /^\d+$/.test(apk)) a.apkBytes = +apk;
  const est = o['apk-estimate'] ?? process.env.APK_ESTIMATE_MB; if (a.apkEstimateMb === null && est && /^\d+(\.\d+)?$/.test(est)) a.apkEstimateMb = +est;

  let baseline = null;
  if (o.baseline) { try { baseline = JSON.parse(fs.readFileSync(o.baseline, 'utf8')); } catch { baseline = null; } }
  else if (o['compare-run']) { const b = runSources(repo, o['compare-run']); baseline = toJson(analyse(b.sources), b.meta, null); }
  else if (o.compare) baseline = previewBaseline(repo);
  if (baseline && baseline.sha && meta.commit && baseline.sha === meta.commit) baseline = null;   // never compare a build with itself

  let since = null, sinceLabel = null;
  if (o['since-tag']) { const tc = tagChangelog(o['since-tag']); if (tc) { since = changelogSince(entries, tc.entries.map((e) => entryKey(e))); sinceLabel = tc.tag; } }
  if (!since && baseline?.changelogKeys?.length) { since = changelogSince(entries, baseline.changelogKeys); sinceLabel = `build ${baseline.build}`; }

  const page = render(a, { ...meta, title: o.title, changelog: newestEntries(entries), changelogSince: since, sinceLabel, baseline });
  if (o.out) fs.writeFileSync(o.out, page + '\n');
  if (o.json) fs.writeFileSync(o.json, JSON.stringify(toJson(a, meta, entries), null, 1) + '\n');
  process.stdout.write(page + '\n');
  return 0;
}

try { process.exitCode = main(); }
catch (e) { process.stdout.write(`# Build digest\n\nThe digest could not be made: ${String(e.message ?? e).slice(0, 300)}\n`); process.exitCode = 0; }
