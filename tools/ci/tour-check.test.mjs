import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { readList, checkShots, checkPerf, checkVideo, videoClips, report, VIDEO_HERO_MAX, PERF_PASSES } from './tour-check.mjs';

const make = (list, n) => ({
  files: list.slice(0, n).map((s, i) => ({ name: `${String(i + 1).padStart(2, '0')}-${s.name}.png`, size: 9 })),
  log: list.slice(0, n).filter((s) => s.budget).map((s) => `SBBUDGET ${s.name} tier=Medium draws=1`).join('\n') + (n === list.length ? `\nDONE ${n}\n` : '\n'),
});
const run = (tour, t, label = 'x') => report(tour, label, checkShots(readList(tour), t.files, t.log));

test('the lists: every shot once, each ending where its tour ends', () => {
  for (const [tour, n, budgets, last] of [['matrix', 51, 7, 'matrix-battle-boss-staged'], ['phone', 39, 3, 'phone-titan-1'], ['night', 60, 24, 'tap-titan-flare']]) {
    const list = readList(tour);
    assert.equal(list.length, n, tour);
    assert.equal(new Set(list.map((s) => s.name)).size, n, tour);
    assert.equal(list.filter((s) => s.budget).length, budgets, tour);
    assert.equal(list.at(-1).name, last);
  }
});
test('a whole tour passes; one cut off before its last shot fails and names it', () => {
  for (const tour of ['matrix', 'phone', 'night']) {
    const list = readList(tour);
    assert.equal(run(tour, make(list, list.length)).ok, true, tour);
    const cut = run(tour, make(list, list.length - 1));
    assert.equal(cut.ok, false, tour);
    assert.ok(cut.out[1].startsWith(`::error title=Tour incomplete::Tour incomplete: ${tour} x: 1 missing: ${list.at(-1).name}`), cut.out[1]);
    assert.match(cut.out[1], /the tour did not reach DONE$/);
  }
});
test('an empty file, a lost budget line, a lost DONE line and no player at all each fail', () => {
  const list = readList('matrix'), whole = () => make(list, list.length);
  const empty = whole(); empty.files[4].size = 0;
  assert.equal(run('matrix', empty).ok, false);
  const noBudget = whole(); noBudget.log = noBudget.log.replace(/^SBBUDGET matrix-battle-10-6-mid.*\n/m, '');
  assert.match(run('matrix', noBudget).out[1], /no SBBUDGET line for: matrix-battle-10-6-mid$/);
  const noDone = whole(); noDone.log = noDone.log.replace('DONE 51', '');
  assert.equal(run('matrix', noDone).ok, false);
  assert.equal(run('matrix', { files: [], log: '' }).ok, false);
});
test('a new tour step not in the list warns and does not fail', () => {
  const list = readList('phone'), t = make(list, list.length); t.files.push({ name: '40-phone-new-screen.png', size: 9 });
  const r = run('phone', t);
  assert.equal(r.ok, true);
  assert.match(r.out[1], /^::warning .*tour-shots\/phone\.txt: phone-new-screen$/);
});
test('perf: the three reports and DONE; a cut-off pass is named', () => {
  const pass = (p) => `SBCHECK ${p} start (spread=True)\nSBCHECK ${p} | all: 10.3 fps avg\nSBCHECK ${p} | hitches: home 0/0 ms\n`;
  assert.equal(report('perf', 'x', checkPerf(PERF_PASSES.map(pass).join('') + 'DONE 0\n')).ok, true);
  const cut = report('perf', 'x', checkPerf(pass('warm-up') + pass('before') + 'SBCHECK after start (spread=True)\n'));
  assert.match(cut.out[1], /perf x: no full report for: after; the tour did not reach DONE$/);
});
test('video: clip names as the game names them (Core/VideoCaptures.Name), the hero cap as in ShotsMode.Video.cs', () => {
  assert.deepEqual(videoClips('ulfgar', ''), ['ulfgar_battle', 'ulfgar_turntable']);
  assert.deepEqual(videoClips('vex,titan,vex', ''), ['vex_battle', 'vex_turntable']);
  assert.deepEqual(videoClips('', 'day;arena:stage=04-6,tier=Low;fx:skill=eruption;titan:beat=crit;day;arena:stage=1-1,name=dusk;day'),
    ['scene_day', 'scene_arena_04-6', 'scene_fx_eruption', 'scene_titan_crit', 'scene_day_2', 'scene_dusk', 'scene_day_2_3']);
  assert.equal(videoClips('a,b,c,d,e,f,g,h,i', '').length, 14);
  const cs = readFileSync(new URL('../../unity/Assets/Sigilbound/Client/ShotsMode.Video.cs', import.meta.url), 'utf8');
  assert.equal(Number(/VideoHeroMax = (\d+)/.exec(cs)[1]), VIDEO_HERO_MAX);
});
test('video: every clip needs its MP4 and every run its DONE', () => {
  const f = (...n) => n.map((name) => ({ name, size: 9 }));
  assert.equal(report('video', '', checkVideo('vex', '', f('vex_battle.mp4', 'vex_turntable.mp4'), { heroes: 'DONE 3\n' })).ok, true);
  const cut = report('video', '', checkVideo('vex', 'day', f('vex_battle.mp4'), { heroes: 'SBVIDEO vex\n', captures: '' }));
  assert.match(cut.out[1], /Tour incomplete: video: 2 missing: vex_turntable, scene_day; the heroes and captures run did not reach DONE$/);
});
