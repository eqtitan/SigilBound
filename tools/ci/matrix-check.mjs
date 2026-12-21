// Did a display-matrix tour take every shot? (L460) A tour that was cut off (time limit, stall, crash) used to be a warning, so
// a build went out with matrix-battle-boss-staged never checked on the tablet. Now the job fails and names the missing shots.
// Usage: node tools/ci/matrix-check.mjs SHAPE OUT   (OUT: the tour folder with shots.log and NN-matrix-<name>.png)
// Exits 1 when a shot of matrix-shots.txt, a budget shot's SBBUDGET line or the DONE line is missing.
import { readFileSync, readdirSync, statSync, existsSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export function parseList(text) {
  return text.split(/\r?\n/).map((l) => l.trim()).filter((l) => l && !l.startsWith('#'))
    .map((l) => { const [name, flag] = l.split(/\s+/); return { name: 'matrix-' + name, budget: flag === 'budget' }; });
}

// files: [{ name, size }] of the tour folder; log: the text of shots.log ('' when there is none)
export function check(list, files, log) {
  const taken = new Set(files.filter((f) => f.size > 0).map((f) => /^\d+-(matrix-.+)\.png$/.exec(f.name)?.[1]).filter(Boolean));
  const lines = log.split(/\r?\n/);
  const budgets = new Set(lines.map((l) => /^SBBUDGET (\S+) /.exec(l)?.[1]).filter(Boolean));
  const want = new Set(list.map((s) => s.name));
  return {
    done: lines.some((l) => /^DONE \d+/.test(l)),
    taken: list.filter((s) => taken.has(s.name)).length,
    missing: list.filter((s) => !taken.has(s.name)).map((s) => s.name),
    budgetWant: list.filter((s) => s.budget).length,
    noBudget: list.filter((s) => s.budget && !budgets.has(s.name)).map((s) => s.name),
    unlisted: [...taken].filter((n) => !want.has(n)),
  };
}

export function report(shape, r, total) {
  const out = [`SBMATRIXSHOTS ${shape} shots=${r.taken}/${total} budgets=${r.budgetWant - r.noBudget.length}/${r.budgetWant} done=${r.done}`];
  const why = [];
  if (r.missing.length) why.push(`${r.missing.length} missing: ${r.missing.join(', ')}`);
  if (r.noBudget.length) why.push(`no SBBUDGET line for: ${r.noBudget.join(', ')}`);
  if (!r.done) why.push('the tour did not reach DONE');
  if (why.length) out.push(`::error title=Display matrix incomplete::${shape}: ${why.join('; ')}`);
  if (r.unlisted.length) out.push(`::warning title=Display matrix list::${shape}: add to tools/ci/matrix-shots.txt: ${r.unlisted.join(', ')}`);
  return { ok: why.length === 0, out };
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [shape, dir] = process.argv.slice(2);
  if (!shape || !dir) { console.error('usage: matrix-check.mjs SHAPE OUT'); process.exit(2); }
  const list = parseList(readFileSync(join(dirname(fileURLToPath(import.meta.url)), 'matrix-shots.txt'), 'utf8'));
  const files = existsSync(dir) ? readdirSync(dir).map((name) => ({ name, size: statSync(join(dir, name)).size })) : [];
  const logPath = join(dir, 'shots.log');
  const { ok, out } = report(shape, check(list, files, existsSync(logPath) ? readFileSync(logPath, 'utf8') : ''), list.length);
  console.log(out.join('\n'));
  process.exit(ok ? 0 : 1);
}
