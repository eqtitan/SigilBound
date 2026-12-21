import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { parseList, check, report } from './matrix-check.mjs';

const list = parseList(readFileSync(new URL('./matrix-shots.txt', import.meta.url), 'utf8'));
const tour = (n) => ({
  files: list.slice(0, n).map((s, i) => ({ name: `${String(i + 1).padStart(2, '0')}-${s.name}.png`, size: 9 })),
  log: list.slice(0, n).filter((s) => s.budget).map((s) => `SBBUDGET ${s.name} tier=Medium draws=1`).join('\n') + (n === list.length ? `\nDONE ${n}\n` : '\n'),
});
const run = (t) => report('tablet-4x3-land', check(list, t.files, t.log), list.length);

test('the list: 48 different shots, 7 with a budget, the boss shot last', () => {
  assert.equal(list.length, 48);
  assert.equal(new Set(list.map((s) => s.name)).size, 48);
  assert.equal(list.filter((s) => s.budget).length, 7);
  assert.deepEqual(list.at(-1), { name: 'matrix-battle-boss-staged', budget: true });
});
test('a whole tour passes', () => {
  const r = run(tour(48));
  assert.equal(r.ok, true);
  assert.deepEqual(r.out, ['SBMATRIXSHOTS tablet-4x3-land shots=48/48 budgets=7/7 done=true']);
});
test('build 2295: a tour cut off before the boss shot fails and names it', () => {
  const r = run(tour(47));
  assert.equal(r.ok, false);
  assert.match(r.out[1], /^::error .*tablet-4x3-land: 1 missing: matrix-battle-boss-staged; no SBBUDGET line for: matrix-battle-boss-staged; the tour did not reach DONE$/);
});
test('an empty file, a lost budget line and a lost DONE line each fail', () => {
  const empty = tour(48); empty.files[4].size = 0;
  assert.equal(run(empty).ok, false);
  const noBudget = tour(48); noBudget.log = noBudget.log.replace(/^SBBUDGET matrix-battle-10-6-mid.*\n/m, '');
  assert.match(run(noBudget).out[1], /no SBBUDGET line for: matrix-battle-10-6-mid$/);
  const noDone = tour(48); noDone.log = noDone.log.replace('DONE 48', '');
  assert.equal(run(noDone).ok, false);
  assert.equal(run({ files: [], log: '' }).ok, false);
});
test('a new tour step not in the list warns and does not fail', () => {
  const t = tour(48); t.files.push({ name: '49-matrix-new-screen.png', size: 9 });
  const r = run(t);
  assert.equal(r.ok, true);
  assert.match(r.out[1], /^::warning .*matrix-new-screen$/);
});
