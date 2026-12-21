// Build digest core (tools/build-digest/README.md): pure functions, no I/O, so digest.test.mjs can drive every rule.
// Input is plain text: the smoke artifact's shots.log / player.log files (CI step) or a run's job logs (local --run).
// Output is one Markdown page for the Release Captain and the gate reviewers, plus the day's tester checklist block.

// ---------- line clean-up ----------
// Job logs prefix every line with an ISO time ("2026-12-05T03:52:19.6920450Z "); the smoke check prefixes "ok: " / "info: ".
export function cleanLine(raw) {
  let s = String(raw ?? '').replace(/\r$/, '');
  s = s.replace(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z ?/, '');
  s = s.replace(/\x1b\[[0-9;]*m/g, '');            // ANSI colours in job logs
  return s;
}
const stripTag = (s) => s.replace(/^(ok|info): /, '').replace(/^\s+/, '');

// ---------- crash hash (same algorithm as Core/Telemetry.cs CrashHash, so digests, play logs and feedback reports group) ----------
export const HASH_FRAMES = 6;
export function normaliseFrame(line) {
  if (!line || !line.trim()) return null;
  let s = line.trim();
  if (s.startsWith('at ')) s = s.slice(3);
  for (const cut of [' (at ', ' in ', ' [0x']) { const i = s.indexOf(cut); if (i >= 0) s = s.slice(0, i); }
  let out = '', depth = 0;
  for (const c of s) {
    if (c === '[' || c === '<') { depth++; continue; }
    if (c === ']' || c === '>') { if (depth > 0) depth--; continue; }
    if (depth > 0) continue;
    if (c >= '0' && c <= '9') continue;
    if (c === ' ') continue;
    out += c;
  }
  return out.length ? out : null;
}

export function crashHash(condition, stack) {
  let type = 'error';
  if (condition) {
    const colon = condition.indexOf(':');
    let head = (colon > 0 ? condition.slice(0, colon) : condition).trim();
    const dot = head.lastIndexOf('.'); if (dot >= 0) head = head.slice(dot + 1);
    if (head.length > 0 && head.length <= 60 && !head.includes(' ')) type = head;
  }
  const frames = [];
  for (const raw of String(stack ?? '').split('\n')) {
    const f = normaliseFrame(raw);
    if (!f) continue;
    if (f.startsWith('UnityEngine.Debug') || f.startsWith('UnityEngine.Logger') || f.startsWith('UnityEngine.DebugLogHandler')) continue;
    frames.push(f);
    if (frames.length === HASH_FRAMES) break;
  }
  let h = 2166136261 >>> 0;   // FNV-1a 32 over UTF-16 code units, as C# does
  const text = type + '|' + frames.join('|');
  for (let i = 0; i < text.length; i++) { h ^= text.charCodeAt(i); h = Math.imul(h, 16777619) >>> 0; }
  let top = 'none';
  if (frames.length) {
    let f = frames[0]; const p = f.indexOf('('); if (p >= 0) f = f.slice(0, p);
    const parts = f.split('.'); top = parts.length >= 2 ? parts[parts.length - 2] + '.' + parts[parts.length - 1] : f;
  }
  return { hash: h.toString(16).padStart(8, '0'), type, top };
}

// ---------- exceptions in a player.log ----------
const EXC_HEAD = /^([A-Za-z_][\w.]*(Exception|Error)): ?(.*)$/;
// A stack frame once trimmed: .NET "at X.Y (...)", or Unity's "Ns.Class.Method (args) (at file:line)" / "UnityEngine.Debug:Log (object)".
const FRAME_LIKE = /^(at |[\w.`+<>]+[:.][\w<>`]+ ?\()/;
export function parseExceptions(lines, source) {
  const out = [];
  for (let i = 0; i < lines.length; i++) {
    const l = cleanLine(lines[i]).trimStart();   // job logs indent the smoke check's copy of each block
    const m = EXC_HEAD.exec(l);
    if (!m || /^(UnityEngine\.)?Debug/.test(m[1])) continue;
    const stack = [];
    for (let j = i + 1; j < lines.length && stack.length < 14; j++) {
      const f = cleanLine(lines[j]).trim();
      if (!f || !FRAME_LIKE.test(f) || EXC_HEAD.test(f)) break;
      stack.push(f);
    }
    if (stack.length === 0) continue;   // a bare "XyzError: ..." text line, not a thrown exception
    const h = crashHash(l, stack.join('\n'));
    out.push({ ...h, message: m[3].slice(0, 160), ours: stack.some((s) => s.includes('Sigilbound')), source, firstFrame: stack[0].slice(0, 160) });
  }
  return out;
}

export function groupExceptions(list) {
  const by = new Map();
  for (const e of list) {
    const g = by.get(e.hash) ?? { ...e, count: 0, sources: new Set() };
    g.count++; g.sources.add(e.source); by.set(e.hash, g);
  }
  return [...by.values()].sort((a, b) => (b.ours - a.ours) || (b.count - a.count));
}

// ---------- breaks, tours, perf ----------
// Tags whose BAD / BROKEN / FAIL lines are build breaks (frame-level visual checks and the layout gate).
export const BREAK_TAGS = ['SBLAYOUT', 'SBTEAR', 'SBTEAR-HERO', 'SBMOVE', 'SBBOUNDS', 'SBCAPE', 'SBBEAT', 'SBPLATES', 'SBFIT', 'SBFRAME', 'SBNIGHTFRAME', 'SBPOSE', 'SBRESULTS', 'SBFORM', 'SBBUDGET', 'SBSAVE', 'SBPUZZLE', 'SBPOPUP'];   // SBPOPUP: a pop-up's text above its button (BROKEN or overflow>0)
const TAG_RE = /^(SB[A-Z]+(?:-[A-Z]+)?)\b/;

// A break: the line itself says BAD / BROKEN / FAIL (what the smoke gate fails on).
export function isBreak(tag, line) {
  if (/\b(BAD|BROKEN|FAIL(ED)?)\b/.test(line)) return true;
  if (tag === 'SBLAYOUT') return /\bnumbersOnBars=[1-9]/.test(line);
  if (tag === 'SBPOPUP') return /\boverflow=[1-9]/.test(line);
  return false;
}
// Watch items: not gate failures, but what a reviewer should look at (text cut off, plates overlapping).
export function isWatch(tag, line) {
  if (tag === 'SBFIT') { const m = /\bcut=(\d+)/.exec(line); return !!m && +m[1] > 0; }
  if (tag === 'SBPLATES') return /\b(overlaps|numbersOnPlates)=[1-9]/.test(line);
  return false;
}
// Unity rich text (<color=#..>, <b>) out of a line, for reading.
export const plain = (s) => String(s).replace(/<\/?(color|b|i|size)(=[^>]*)?>/g, '');

export function analyse(sources) {
  // sources: [{ name, kind: 'shots'|'player'|'joblog'|'other', lines: [...] }]
  const breaks = new Map(); const watch = new Map(); const tours = []; const stalls = []; const budgets = []; const checks = []; const perfSlow = [];
  const tears = []; const fails = []; const errors = []; const warnings = []; const durations = []; let apkBytes = null; let exceptions = [];
  const seenLine = new Set();
  const shots = []; const shotCounts = []; const over = []; let clipHeroes = null; let apkEstimateMb = null;
  for (const src of sources) {
    if (src.kind === 'shotlist') { shots.push(...src.lines); continue; }   // image paths under the smoke folder
    const lines = src.lines.map(cleanLine);
    if (src.kind === 'player' || src.kind === 'joblog') exceptions = exceptions.concat(parseExceptions(src.lines, src.name));
    for (const l0 of lines) {
      const l = stripTag(l0);
      const est = /apk budget: estimated APK (\d+(?:\.\d+)?) MB/.exec(l); if (est && apkEstimateMb === null) apkEstimateMb = +est[1];
      const ct = /^(.+?) took \d+ s; (\d+) screenshots/.exec(l); if (ct && src.kind === 'joblog') shotCounts.push({ what: ct[1], n: +ct[2] });
      const ch = /^SBCLIPTOUR\b.*?heroes=(\d+):\s*(.*)$/.exec(l); if (ch) clipHeroes = ch[2].replace(/\s*\(first \d+\)\s*$/, '').split(/\s+/).filter(Boolean);
      if (/^SBOVER\b/.test(l)) over.push({ src: src.name, line: plain(l) });
    }
    if (src.kind === 'shots') {
      const done = lines.find((l) => /^DONE \d+/.test(l));
      tours.push({ name: src.name, done: done ? +done.split(' ')[1] : null, last: done ? null : (lines.filter((l) => l.trim()).slice(-1)[0] ?? '(empty)') });
    }
    for (const raw of lines) {
      const l = stripTag(raw);
      if (src.kind === 'joblog') {
        if (/^FAIL: /.test(l)) fails.push(l.slice(6));
        const e = /^##\[error\](.*)$/.exec(raw); if (e) errors.push(e[1]);
        const w = /^##\[warning\](.*)$/.exec(raw); if (w) warnings.push(w[1]);
        const d = /^(.+?) took (\d+) s\b/.exec(l); if (d && !l.includes('$(')) durations.push({ what: d[1], secs: +d[2] });
        const a = /^APK: (\d+) bytes/.exec(l); if (a) apkBytes = +a[1];
        const tourDone = /^(?:phone (\w+) )?DONE (\d+)$/.exec(l);
        if (tourDone) tours.push({ name: tourDone[1] ? 'phone-' + tourDone[1] : 'main or layout', done: +tourDone[2], last: null });
      }
      const t = TAG_RE.exec(l); if (!t) continue;
      const tag = t[1];
      // Job logs repeat some lines (the step prints the file, then the check prints it again): count each text once per source kind.
      const key = src.kind + '|' + l; if (src.kind === 'joblog') { if (seenLine.has(key)) continue; seenLine.add(key); }
      if (tag === 'SBSTALL') stalls.push({ src: src.name, line: l });
      if (tag === 'SBTEAR-HERO') tears.push({ src: src.name, line: l, area: +((/area=(\d+)/.exec(l) ?? [])[1] ?? 0), bad: /\bBAD\b/.test(l) });
      if (tag === 'SBBUDGET') {
        const m = /^SBBUDGET (\S+) tier=(\S+).*?renderers=(\d+) tris=(\d+) skinned=(\d+)(?: particles=(\d+))?/.exec(l);
        if (m) budgets.push({ src: src.name, shot: m[1], tier: m[2], renderers: +m[3], tris: +m[4], skinned: +m[5], particles: m[6] ? +m[6] : null });
      }
      if (tag === 'SBCHECK' && /\b(fps|hitches|frame time|memory|PSS)\b/i.test(l)) checks.push({ src: src.name, line: l });
      if (tag === 'SBPERF') { const ms = Math.max(0, ...[...l.matchAll(/(\d+(?:\.\d+)?) ms/g)].map((x) => +x[1])); if (ms > 0) perfSlow.push({ src: src.name, line: l, ms }); }
      if (BREAK_TAGS.includes(tag) && isBreak(tag, l)) { const g = breaks.get(tag) ?? []; g.push({ src: src.name, line: plain(l) }); breaks.set(tag, g); }
      else if (isWatch(tag, l)) { const g = watch.get(tag) ?? []; g.push({ src: src.name, line: plain(l) }); watch.set(tag, g); }
    }
  }
  perfSlow.sort((a, b) => b.ms - a.ms);
  tears.sort((a, b) => (b.bad - a.bad) || (b.area - a.area));
  return { breaks, watch, tours, stalls, budgets, checks, perfSlow, tears, fails, errors, warnings, durations, apkBytes, apkEstimateMb,
    shots: [...new Set(shots)].sort(), shotCounts, over: dedupe(over), clipHeroes, exceptions: groupExceptions(exceptions) };
}
const dedupe = (xs) => { const s = new Set(); return xs.filter((x) => (s.has(x.line) ? false : (s.add(x.line), true))); };

// ---------- the smoke check's accepted lines (tools/unity-smoke-check.sh), so the digest counts what the gate counts ----------
// move_baseline.txt: "<hero> <clip> <accepted cm>"; a BAD move passes when its failing measure (intersect= for a limb
// through the body, slide= for foot sliding) is within 0.3 cm of the accepted cm.
export function parseMoveBaseline(text) {
  const m = new Map();
  for (const raw of String(text ?? '').split(/\r?\n/)) { const f = raw.replace(/#.*/, '').trim().split(/\s+/); if (f.length >= 3 && !isNaN(+f[2])) m.set(f[0] + ' ' + f[1], +f[2]); }
  return m;
}
export function moveAccepted(line, base) {
  const p = /^SBMOVE (\S+) (\S+) (.*)$/.exec(line); if (!p) return false;
  const acc = base.get(p[1] + ' ' + p[2]); if (acc === undefined) return false;
  let got = 0;
  if (/limb through body/.test(p[3])) { const v = /\bintersect=(\d+(?:\.\d+)?)/.exec(p[3]); if (v) got = Math.max(got, +v[1]); }
  if (/foot sliding/.test(p[3])) { const v = /\bslide=(\d+(?:\.\d+)?)/.exec(p[3]); if (v) got = Math.max(got, +v[1]); }
  return got <= acc + 0.3 + 1e-9;
}
// tear_baseline.txt: "<hero> area=.. loose=.. ..."; TearCheck.Over's margins: area x1.25 + 50, loose/still/float + 8,
// sunk + 10, holes x1.1 + 20 (no line = zeros). A hero whose model didn't load logs "- BAD".
export function parseTearBaseline(text) {
  const m = new Map();
  for (const raw of String(text ?? '').split(/\r?\n/)) {
    const f = raw.replace(/#.*/, '').trim().split(/\s+/); if (f.length < 2) continue;
    const o = {}; for (const kv of f.slice(1)) { const [k, v] = kv.split('='); if (v !== undefined) o[k] = +v; } m.set(f[0], o);
  }
  return m;
}
export function tearOver(line, base) {
  const p = /^SBTEAR-HERO (\S+) (.*)$/.exec(line); if (!p) return null;
  if (/^- /.test(p[2])) return p[2].replace(/^- /, '');
  const M = {}; for (const kv of p[2].split(/\s+/)) { const [k, v] = kv.split('='); if (v !== undefined) M[k] = +v; }
  const B = base.get(p[1]) ?? {}; const b = (k) => B[k] ?? 0; const g = (k) => M[k] ?? 0; let why = '';
  if (g('area') > b('area') * 1.25 + 50) why += ` area ${g('area')}>${b('area')}`;
  for (const k of ['loose', 'still', 'float']) if (g(k) > b(k) + 8) why += ` ${k} ${g(k)}>${b(k)}`;
  if (g('sunk') > b('sunk') + 10) why += ` sunk ${g('sunk')}>${b('sunk')}`;
  if (g('holes') > b('holes') * 1.1 + 20) why += ` holes ${g('holes')}>${b('holes')}`;
  return why ? 'OVER' + why : null;
}
// Moves accepted lines out of the counted breaks into a.accepted; SBTEAR-HERO breaks become exactly the heroes over
// their line. Without baseline texts (null) nothing changes.
export function applyBaselines(a, moveText, tearText) {
  a.accepted = a.accepted ?? new Map();
  if (moveText != null && a.breaks.has('SBMOVE')) {
    const base = parseMoveBaseline(moveText); const keep = []; const acc = [];
    for (const b of a.breaks.get('SBMOVE')) (moveAccepted(b.line, base) ? acc : keep).push(b);
    if (keep.length) a.breaks.set('SBMOVE', keep); else a.breaks.delete('SBMOVE');
    if (acc.length) a.accepted.set('SBMOVE (move_baseline.txt)', acc);
  }
  if (tearText != null && a.tears.length) {
    const base = parseTearBaseline(tearText); const over = [];
    for (const t of a.tears) { t.over = tearOver(t.line, base); t.bad = !!t.over; if (t.over) over.push({ src: t.src, line: `${t.line} ${t.over.startsWith('OVER') ? t.over : 'BAD ' + t.over}` }); }
    if (over.length) a.breaks.set('SBTEAR-HERO', over); else a.breaks.delete('SBTEAR-HERO');
    a.tears.sort((x, y) => (y.bad - x.bad) || (y.area - x.area));
  }
  return a;
}

// ---------- gate rows (one per gate signal, Release Captain's page order) ----------
export const FRAME_TAGS = ['SBMOVE', 'SBBOUNDS', 'SBCAPE', 'SBBEAT', 'SBFRAME', 'SBNIGHTFRAME', 'SBPOSE'];
export function gates(a, baseline) {
  const count = (tags) => tags.reduce((n, t) => n + (a.breaks.get(t)?.length ?? 0), 0);
  const known = new Set(baseline?.hashes ?? []);
  const newHashes = baseline ? a.exceptions.filter((e) => !known.has(e.hash)).map((e) => e.hash) : null;
  const other = [...a.breaks.keys()].filter((t) => t !== 'SBLAYOUT' && t !== 'SBTEAR' && t !== 'SBTEAR-HERO' && !FRAME_TAGS.includes(t));
  return [
    { gate: 'Exceptions', n: a.exceptions.length, note: newHashes === null ? 'no baseline' : newHashes.length ? `${newHashes.length} new vs build ${baseline.build}: ${newHashes.join(' ')}` : `0 new vs build ${baseline.build}` },
    { gate: 'SBLAYOUT breaks', n: count(['SBLAYOUT']) },
    { gate: 'SBTEAR breaks', n: count(['SBTEAR', 'SBTEAR-HERO']) },
    { gate: 'Frame breaks', n: count(FRAME_TAGS), note: FRAME_TAGS.filter((t) => a.breaks.get(t)?.length).map((t) => `${t} ${a.breaks.get(t).length}`).join(', ') },
    { gate: 'SBOVER perf lines', n: a.over.length },
    { gate: 'Other breaks', n: count(other), note: other.map((t) => `${t} ${a.breaks.get(t).length}`).join(', ') },
    { gate: 'Tours not done / stalls', n: a.tours.filter((t) => t.done === null).length + a.stalls.length },
    { gate: 'Smoke check FAIL / CI errors', n: a.fails.length + a.errors.length },
  ];
}

// ---------- what goes to the next build's comparison (build-digest.json) ----------
export const entryKey = (e) => e.title + ' || ' + e.items.map((i) => i.tag + ': ' + i.text).join(' | ');   // no date: entries are re-dated at merge
export function toJson(a, meta, allEntries) {
  return {
    version: 1, run: meta.run ?? null, sha: meta.commit ?? null, build: meta.build ?? null, branch: meta.branch ?? null, task: meta.task ?? null,
    hashes: a.exceptions.map((e) => e.hash), apkBytes: a.apkBytes, apkEstimateMb: a.apkEstimateMb, shots: a.shots,
    changelogKeys: (allEntries ?? []).map(entryKey), clipHeroes: a.clipHeroes, gates: Object.fromEntries(gates(a, null).map((g) => [g.gate, g.n])),
  };
}
// Changelog entries in this build that the baseline build didn't have (by content, never by date).
export function changelogSince(allEntries, baselineKeys) {
  if (!baselineKeys) return null;
  const old = new Set(baselineKeys);
  return allEntries.filter((e) => !old.has(entryKey(e)));
}

// ---------- changelog (Assets/Resources/Changelog.txt; same parsing and newest window as Core/Changelog.cs + ClipTour.Newest) ----------
export const TAGS = ['new', 'fix', 'change', 'balance'];
export function parseChangelog(text, store = false) {
  const entries = []; let cur = null;
  for (const raw of String(text ?? '').split(/\r?\n/)) {
    const l = raw.trim();
    if (!l || (l.startsWith('#') && !l.startsWith('##'))) continue;
    if (l.startsWith('## ')) {
      const parts = l.slice(3).split('|').map((p) => p.trim());
      const tester = parts.length > 2 && parts[parts.length - 1] === 'tester';
      cur = { date: parts[0], title: parts[1] ?? '', tester, items: [] };
      if (!(store && tester)) entries.push(cur);
      continue;
    }
    const m = /^(new|fix|change|balance):\s*(.*)$/.exec(l);
    if (m && cur) cur.items.push({ tag: m[1], text: m[2] });
  }
  return entries;
}
export function newestEntries(entries, windowDays = 1) {
  if (!entries.length) return [];
  const t0 = Date.parse(entries[0].date);
  return entries.filter((e) => e.date === entries[0].date || (!isNaN(t0) && !isNaN(Date.parse(e.date)) && (t0 - Date.parse(e.date)) / 86400000 <= windowDays));
}

// ---------- the day's tester checklist (docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md 10.2) ----------
export function testerChecklist(entries, build, date) {
  const b = build || '[BUILD]'; const d = date || '[DATE]';
  const out = [`## Today's build ${b} (${d}): 10 minutes`, '', 'What changed:'];
  const items = entries.flatMap((e) => e.items.map((i) => ({ ...i, tester: e.tester })));
  if (!items.length) out.push('- (no new What\'s New lines in this build)');
  for (const i of items) out.push(`- ${i.tag}: ${i.text}${i.tester ? ' (tester build only)' : ''}`);
  out.push('', `- [ ] Update, open the game, check Settings shows build ${b}.`);
  for (const i of items) {
    const verb = i.tag === 'fix' ? 'Check it is fixed' : i.tag === 'balance' ? 'Does it feel fair' : 'Try it';
    out.push(`- [ ] ${verb}: ${i.text.replace(/\s+$/, '')}`);
  }
  out.push('- [ ] Play 3 campaign battles at your current stage. Did one feel unfair? Settings > Send feedback, kind = Balance.',
    '- [ ] Phone warm or a battle stuttering? Run Settings > Phone check once and attach it.',
    '- [ ] Anything wrong? Settings > Send feedback (kind Bug or Looks wrong; the screenshot is attached for you).',
    '- [ ] Nothing wrong? Send one "all good" report (kind = Other), so we know the build was played.');
  return out.join('\n');
}

// ---------- the page (order agreed with the Release Captain, 2026-12-05) ----------
// 1 header (run, branch, exact head sha built, build, task) · 2 one row per gate signal · 3 APK · 4 what changed since
// the baseline build · 5 smoke coverage · then the details (exceptions, breaks, tours, clip check, perf, CI notes).
// The owner's ceiling for the tester APK (2026-12-05) and the warning line: the same numbers as the android job's "APK size
// budget" step, which is the gate that stops a build (digest.test.mjs keeps them equal).
export const APK_LIMIT = 220_000_000, APK_WARN = 210_000_000;
export const apkState = (bytes) => (!bytes ? null : bytes > APK_LIMIT ? 'FAIL' : bytes > APK_WARN ? 'WARN' : 'ok');
const mb = (b) => (b / 1_000_000).toFixed(1) + ' MB';
const code = (s) => '`' + String(s).replace(/`/g, "'") + '`';

export function render(a, meta = {}) {
  const L = []; const base = meta.baseline ?? null;
  const g = gates(a, base);
  const bad = g.some((r) => r.gate !== 'Exceptions' ? r.n > 0 : a.exceptions.some((e) => e.ours)) || apkState(a.apkBytes) === 'FAIL';
  // 1. header
  L.push(`# Build digest${meta.build ? ': build ' + meta.build : meta.title ? ': ' + meta.title : ''}`, '');
  L.push('| Run | Branch | Head sha built | Build | Task |', '|---|---|---|---|---|');
  L.push(`| ${meta.run ?? '?'} | ${meta.branch ?? '?'} | ${meta.commit ? code(meta.commit) : '?'} | ${meta.build ?? '?'} | ${meta.task ?? '?'} |`, '');
  L.push(`**${bad ? 'LOOK' : 'CLEAN'}**${base ? ` · compared with build ${base.build} (${base.sha ? String(base.sha).slice(0, 8) : '?'})` : ' · no baseline build to compare with'}`, '');
  if (a.apkBytes) {
    const st = apkState(a.apkBytes), d = base?.apkBytes ? (a.apkBytes - base.apkBytes) / 1e6 : null, left = (APK_LIMIT - a.apkBytes) / 1e6;
    const room = st === 'FAIL' ? `**FAIL: ${(-left).toFixed(1)} MB over the ${APK_LIMIT / 1e6} MB limit**`
      : `${st === 'WARN' ? `**WARNING: over the ${APK_WARN / 1e6} MB line**, ` : ''}${left.toFixed(1)} MB left under the ${APK_LIMIT / 1e6} MB limit`;
    L.push(`**APK ${mb(a.apkBytes)}** · ${d === null ? 'no earlier size to compare with' : `${d >= 0 ? '+' : ''}${d.toFixed(2)} MB since build ${base.build}`} · ${room}`, '');
  }
  // 2. gate rows
  L.push('| Gate signal | Count | Note |', '|---|---|---|');
  for (const r of g) L.push(`| ${r.gate} | ${r.n === 0 ? '0' : '**' + r.n + '**'} | ${r.note ?? ''} |`);
  L.push('');
  // 3. APK
  L.push('## APK size');
  if (a.apkBytes) {
    const actMb = a.apkBytes / 1e6;
    L.push(`- Actual (android job "APK:" line): **${actMb.toFixed(1)} MB** (${a.apkBytes} bytes)`);
    if (a.apkEstimateMb !== null && a.apkEstimateMb !== undefined) {
      const d = actMb - a.apkEstimateMb;
      L.push(`- Tests~ "apk budget" estimate: ${a.apkEstimateMb.toFixed(1)} MB · difference ${d >= 0 ? '+' : ''}${d.toFixed(1)} MB${Math.abs(d) > 1 ? ' **(over 1 MB: the estimate is off, check ApkBaseline)**' : ''}`);
    } else L.push('- Tests~ "apk budget" estimate: not in these logs');
    L.push(`- Lines: warning ${mb(APK_WARN)} (${(APK_WARN / 1e6 - actMb).toFixed(1)} MB away) · limit ${mb(APK_LIMIT)} (${(APK_LIMIT / 1e6 - actMb).toFixed(1)} MB away)`);
  } else L.push(`- No APK in this run (the android job was skipped, as in a proof run, or its size didn't reach this job)${a.apkEstimateMb ? ` · Tests~ estimate ${a.apkEstimateMb.toFixed(1)} MB` : ''}`);
  L.push('');
  // 4. what changed
  L.push(`## What changed${meta.sinceLabel ? ` since ${meta.sinceLabel}` : base ? ` since build ${base.build}` : ''}`);
  const since = meta.changelogSince;
  if (since === null || since === undefined) {
    L.push('- No baseline changelog: the newest window instead.');
    for (const e of (meta.changelog ?? []).slice(0, 6)) { L.push(`- **${e.title}${e.tester ? ' (tester)' : ''}**`); for (const i of e.items.slice(0, 8)) L.push(`  - ${i.tag}: ${i.text}`); }
  } else if (!since.length) L.push(`- No new What's New lines since ${meta.sinceLabel ?? 'the baseline'}.`);
  else { L.push(`- ${since.length} new entr${since.length === 1 ? 'y' : 'ies'} since ${meta.sinceLabel ?? 'the baseline'}:`); for (const e of since) { L.push(`  - **${e.title}${e.tester ? ' (tester)' : ''}**`); for (const i of e.items) L.push(`    - ${i.tag}: ${i.text}`); } }
  L.push(`- Heroes the clip tour shot: ${a.clipHeroes ? (a.clipHeroes.length ? a.clipHeroes.join(', ') : 'none (no hero named in the newest entries)') : 'no SBCLIPTOUR line in these logs'}`, '');
  // 5. coverage
  L.push('## Smoke tour coverage');
  if (a.shots.length) {
    if (base?.shots?.length) {
      const now = new Set(a.shots), was = new Set(base.shots);
      const missing = base.shots.filter((s) => !now.has(s)), extra = a.shots.filter((s) => !was.has(s));
      L.push(`- Shots: ${a.shots.length} produced, ${base.shots.length} expected (build ${base.build}). Missing ${missing.length}, new ${extra.length}.`);
      if (missing.length) L.push(`- **Missing:** ${missing.slice(0, 40).join(', ')}${missing.length > 40 ? ` ...and ${missing.length - 40} more` : ''}`);
      if (extra.length) L.push(`- New: ${extra.slice(0, 40).join(', ')}${extra.length > 40 ? ` ...and ${extra.length - 40} more` : ''}`);
    } else L.push(`- Shots: ${a.shots.length} produced (no baseline list to compare with).`);
  } else if (a.shotCounts.length) L.push(`- Screenshot counts from the job log: ${a.shotCounts.map((c) => `${c.what} ${c.n}`).join(' · ')} (the file list is only in the smoke artifact).`);
  else L.push('- no shot list in these logs');
  L.push('');

  // ---------- details ----------
  L.push('## Exceptions (by stack hash)');
  const known = new Set(base?.hashes ?? []);
  if (!a.exceptions.length) L.push('- none');
  for (const e of a.exceptions.slice(0, 12)) L.push(`- ${code(e.hash)}${base && !known.has(e.hash) ? ' **NEW**' : ''} **${e.type}** in ${e.top}${e.ours ? '' : ' (engine or package code)'}: ${e.count}x in ${[...e.sources].join(', ')}. First frame: ${code(e.firstFrame)}`);
  if (a.exceptions.length > 12) L.push(`- ...and ${a.exceptions.length - 12} more kinds`);
  L.push('');

  const nBreak = [...a.breaks.values()].reduce((n, x) => n + x.length, 0);
  L.push('## Break lines');
  if (!nBreak && !a.fails.length) L.push('- none');
  for (const [tag, xs] of [...a.breaks.entries()].sort((x, y) => y[1].length - x[1].length)) {
    L.push(`- **${tag}** (${xs.length})`);
    for (const b of xs.slice(0, 6)) L.push(`  - [${b.src}] ${code(b.line.slice(0, 220))}`);
    if (xs.length > 6) L.push(`  - ...and ${xs.length - 6} more`);
  }
  for (const o of a.over.slice(0, 6)) L.push(`- SBOVER [${o.src}] ${code(o.line.slice(0, 200))}`);
  for (const [what, xs] of (a.accepted ?? new Map()).entries()) {
    L.push(`- Accepted by ${what}, not counted (the smoke check passes them): ${xs.length}`);
    for (const b of xs.slice(0, 4)) L.push(`  - [${b.src}] ${code(b.line.slice(0, 160))}`);
  }
  if (a.fails.length) { L.push('- **Smoke check FAIL lines**'); for (const f of a.fails.slice(0, 8)) L.push(`  - ${f.slice(0, 220)}`); }
  const nWatch = [...a.watch.values()].reduce((n, x) => n + x.length, 0);
  if (nWatch) {
    L.push(`- Watch (not gate failures): ${[...a.watch.entries()].map(([t, x]) => `${t} ${x.length}`).join(', ')}`);
    for (const [, xs] of a.watch.entries()) for (const b of xs.slice(0, 4)) L.push(`  - [${b.src}] ${code(b.line.slice(0, 160))}`);
  }
  L.push('');

  L.push('## Tours');
  if (!a.tours.length) L.push('- no tour logs found');
  for (const t of a.tours) L.push(t.done !== null ? `- ${t.name}: DONE ${t.done}` : `- **${t.name}: did not reach DONE**. Last line: ${code((t.last ?? '').slice(0, 200))}`);
  for (const s of a.stalls.slice(0, 5)) L.push(`- stall [${s.src}] ${code(s.line.slice(0, 200))}`);
  if (a.durations.length) L.push(`- Times: ${a.durations.filter((d) => /tour|Matrix|layout/i.test(d.what)).slice(0, 20).map((d) => `${d.what} ${d.secs} s`).join(' · ')}`);
  L.push('');

  if (a.tears.length) {
    L.push('## Clip check (SBTEAR-HERO)');
    L.push(`- ${a.tears.length} hero(es) measured, ${a.tears.filter((t) => t.bad).length} BAD. Worst areas:`);
    for (const t of a.tears.slice(0, 8)) L.push(`  - ${code(t.line.slice(0, 200))}`);
    L.push('');
  }

  L.push('## Performance (software GL: compare builds with each other, never with phones)');
  if (a.budgets.length) {
    L.push('', '| Shot | Tier | Renderers | Tris | Skinned | Particles |', '|---|---|---|---|---|---|');
    const seen = new Set();
    for (const b of a.budgets) { const k = b.shot + b.tier; if (seen.has(k)) continue; seen.add(k); L.push(`| ${b.shot} | ${b.tier} | ${b.renderers} | ${b.tris} | ${b.skinned} | ${b.particles ?? ''} |`); if (seen.size >= 16) break; }
    L.push('');
  }
  for (const c of a.checks.slice(0, 8)) L.push(`- ${code(c.line.slice(0, 200))}`);
  if (a.perfSlow.length) { L.push('- Slowest SBPERF steps:'); for (const p of a.perfSlow.slice(0, 5)) L.push(`  - ${p.ms} ms: ${code(p.line.slice(0, 180))}`); }
  L.push('');
  if (a.warnings.length) { L.push('## CI warnings'); for (const w of [...new Set(a.warnings)].slice(0, 10)) L.push(`- ${w.slice(0, 220)}`); L.push(''); }
  if (a.errors.length) { L.push('## CI errors'); for (const e of [...new Set(a.errors)].slice(0, 10)) L.push(`- ${e.slice(0, 220)}`); L.push(''); }
  return L.join('\n');
}
