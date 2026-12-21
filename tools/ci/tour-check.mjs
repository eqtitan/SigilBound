// Did a screenshot tour finish and take everything it should? (L460) A tour that was cut off (time limit, stall, crash) used to
// be a warning, so main build 2295 went out with matrix-battle-boss-staged never checked on the tablet. Now the job fails and
// names what is missing. tools/release/rollback-core.mjs re-runs a main build that failed only this way (never reverts it).
// Usage: node tools/ci/tour-check.mjs matrix|phone|night LABEL OUT       OUT: the tour folder (shots.log, NN-<shot>.png)
//        node tools/ci/tour-check.mjs perf LABEL OUT                     the three phone check reports
//        node tools/ci/tour-check.mjs video HEROES CAPTURES VIDEO_DIR    the MP4s of clip_heroes / capture_scene ('' = none)
// Exits 1 when something is missing. The lists: tools/ci/tour-shots/<tour>.txt.
import { readFileSync, readdirSync, statSync, existsSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const VIDEO_HERO_MAX = 7;   // ShotsMode.Video.cs VideoHeroMax
export const PERF_PASSES = ['warm-up', 'before', 'after'];   // ShotsMode.cs PerfShots
const isDone = (log) => /^DONE \d+/m.test(log);

export function parseList(text) {
  return text.split(/\r?\n/).map((l) => l.trim()).filter((l) => l && !l.startsWith('#'))
    .map((l) => { const [name, flag] = l.split(/\s+/); return { name, budget: flag === 'budget' }; });
}
export const readList = (tour) => parseList(readFileSync(join(dirname(fileURLToPath(import.meta.url)), 'tour-shots', tour + '.txt'), 'utf8'));

// files: [{ name, size }] of the tour folder; log: the text of shots.log ('' when there is none)
export function checkShots(list, files, log) {
  const taken = new Set(files.filter((f) => f.size > 0).map((f) => /^\d+-(.+)\.png$/.exec(f.name)?.[1]).filter(Boolean));
  const budgets = new Set([...log.matchAll(/^SBBUDGET (\S+) /gm)].map((m) => m[1]));
  const missing = list.filter((s) => !taken.has(s.name)).map((s) => s.name);
  const want = list.filter((s) => s.budget), noBudget = want.filter((s) => !budgets.has(s.name)).map((s) => s.name);
  const names = new Set(list.map((s) => s.name));
  return {
    summary: `shots=${list.length - missing.length}/${list.length} budgets=${want.length - noBudget.length}/${want.length} done=${isDone(log)}`,
    why: [missing.length && `${missing.length} missing: ${missing.join(', ')}`, noBudget.length && `no SBBUDGET line for: ${noBudget.join(', ')}`,
      !isDone(log) && 'the tour did not reach DONE'].filter(Boolean),
    unlisted: [...taken].filter((n) => !names.has(n)),
  };
}

// The perf tour takes no shots: each pass writes a phone check report, and its "all:" and "hitches:" lines are what is read.
export function checkPerf(log) {
  const lost = PERF_PASSES.filter((p) => !['all:', 'hitches:'].every((k) => log.split(/\r?\n/).some((l) => l.startsWith(`SBCHECK ${p} | ${k}`))));
  return { summary: `reports=${PERF_PASSES.length - lost.length}/${PERF_PASSES.length} done=${isDone(log)}`,
    why: [lost.length && `no full report for: ${lost.join(', ')}`, !isDone(log) && 'the tour did not reach DONE'].filter(Boolean), unlisted: [] };
}

// The clips a dispatch asked for, named as Core/VideoCaptures.Name and ShotsMode.Video.cs name them. titan is never a clip hero.
export function videoClips(heroes, captures) {
  const ids = [...new Set((heroes || '').split(',').map((x) => x.trim()).filter((x) => x && x !== 'titan'))].slice(0, VIDEO_HERO_MAX);
  const out = ids.flatMap((id) => [`${id}_battle`, `${id}_turntable`]), used = new Set();
  for (const item of (captures || '').split(';').map((x) => x.trim()).filter(Boolean)) {
    const c = item.indexOf(':'), id = c > 0 ? item.slice(0, c) : item;
    const args = Object.fromEntries((c > 0 ? item.slice(c + 1) : '').split(',').filter((x) => x.includes('=')).map((x) => [x.slice(0, x.indexOf('=')).trim(), x.slice(x.indexOf('=') + 1).trim()]));
    const key = ['skill', 'beat', 'stage'].find((k) => args[k]);
    const base = args.name ? `scene_${args.name}` : key ? `scene_${id}_${args[key]}` : `scene_${id}`;
    let name = base;
    for (let n = 2; used.has(name); n++) name = `${name}_${n}`;   // as the game does: x, x_2, x_2_3
    used.add(name); out.push(name);
  }
  return out;
}
// files: the encoded video folder; logs: { heroes, captures } = the shots.log of each player run (undefined = none)
export function checkVideo(heroes, captures, files, logs) {
  const have = new Set(files.filter((f) => f.size > 0).map((f) => f.name)), clips = videoClips(heroes, captures);
  const missing = clips.filter((c) => !have.has(c + '.mp4'));
  const cut = [heroes && 'heroes', captures && 'captures'].filter((r) => r && !isDone(logs[r] || ''));
  return { summary: `clips=${clips.length - missing.length}/${clips.length} done=${cut.length === 0}`,
    why: [missing.length && `${missing.length} missing: ${missing.join(', ')}`, cut.length && `the ${cut.join(' and ')} run did not reach DONE`].filter(Boolean), unlisted: [] };
}

export function report(tour, label, r) {
  const at = label ? `${tour} ${label}` : tour;
  const out = [`SBTOUR ${at} ${r.summary}${r.why.length ? ' INCOMPLETE' : ''}`];
  if (r.why.length) out.push(`::error title=Tour incomplete::Tour incomplete: ${at}: ${r.why.join('; ')}`);
  if (r.unlisted.length) out.push(`::warning title=Tour list::${at}: add to tools/ci/tour-shots/${tour}.txt: ${r.unlisted.join(', ')}`);
  return { ok: r.why.length === 0, out };
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [tour, a, b, c] = process.argv.slice(2);
  const files = (d) => (existsSync(d) ? readdirSync(d).map((name) => ({ name, size: statSync(join(d, name)).size })) : []);
  const text = (p) => (existsSync(p) ? readFileSync(p, 'utf8') : '');
  let r;
  if (['matrix', 'phone', 'night'].includes(tour) && b) r = report(tour, a, checkShots(readList(tour), files(b), text(join(b, 'shots.log'))));
  else if (tour === 'perf' && b) r = report(tour, a, checkPerf(text(join(b, 'shots.log'))));
  else if (tour === 'video' && c && (a || b)) r = report(tour, '', checkVideo(a, b, files(c), { heroes: text(join(c, 'heroes-shots.log')), captures: text(join(c, 'captures-shots.log')) }));
  else { console.error('usage: tour-check.mjs matrix|phone|night|perf LABEL OUT | video HEROES CAPTURES VIDEO_DIR'); process.exit(2); }
  console.log(r.out.join('\n'));
  process.exit(r.ok ? 0 : 1);
}
