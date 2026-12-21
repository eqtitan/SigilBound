// node --test tools/build-digest/*.test.mjs   (files, not the folder: the runners' Node 22 reads a folder as a module, L162)
import test from 'node:test';
import assert from 'node:assert/strict';
import { cleanLine, crashHash, normaliseFrame, parseExceptions, analyse, render, isBreak, isWatch, plain, parseChangelog, newestEntries, testerChecklist, gates, toJson, changelogSince, entryKey, applyBaselines, moveAccepted, parseMoveBaseline, tearOver, parseTearBaseline } from './digest-core.mjs';
import { APK_LIMIT, APK_WARN } from './digest-core.mjs';
import { readFileSync } from 'node:fs';

test('the smoke check\'s accepted lines are not counted (stage/17, run 47545352077: 7 SBMOVE BAD lines on a green build)', () => {
  const moveBase = 'nyssa Ult_TwinFlurry 8.3  # her dagger cross-slash\ntitan Titan_Land 9.3  # landing crouch\n# comment\n';
  const nyssa = 'SBMOVE nyssa Ult_TwinFlurry limits=1.80(Left_Hand_In-Out) slide=0.0cm intersect=8.3cm (lowerarm_l/lowerarm_r) colliders=11.0cm BAD limb through body';
  const grown = nyssa.replace('intersect=8.3cm', 'intersect=8.7cm');
  const gloam = 'SBMOVE gloam Pistol_Aim_Up limits=1.76 slide=0.0cm intersect=8.0cm (upperarm_r/head) colliders=5.5cm BAD limb through body';
  const base = parseMoveBaseline(moveBase);
  assert.ok(moveAccepted(nyssa, base), 'within its accepted cm');
  assert.ok(!moveAccepted(grown, base), 'grew past accepted + 0.3 cm (R42)');
  assert.ok(!moveAccepted(gloam, base), 'not listed');
  const tb = parseTearBaseline('bastian area=900 loose=63 still=0 sunk=4\n');
  assert.equal(tearOver('SBTEAR-HERO bastian area=1100 loose=70 still=0 sunk=5 float=0 holes=0', tb), null, 'inside area x1.25+50 and loose+8');
  assert.equal(tearOver('SBTEAR-HERO bastian area=1300 loose=80 still=0 sunk=5', tb), 'OVER area 1300>900 loose 80>63');
  assert.equal(tearOver('SBTEAR-HERO corvan area=60 loose=0', tb), 'OVER area 60>0', 'no line = zeros');
  assert.equal(tearOver('SBTEAR-HERO ulfgar - BAD model did not load', tb), 'BAD model did not load');

  const a = analyse([{ name: 'main', kind: 'shots', lines: [nyssa, grown.replace('nyssa', 'nyssa'), gloam, 'SBTEAR-HERO bastian area=1100 loose=70 still=0 sunk=5', 'SBTEAR-HERO corvan area=60 loose=0', 'DONE 9'] }]);
  applyBaselines(a, moveBase, 'bastian area=900 loose=63 still=0 sunk=4\n');
  assert.equal(a.breaks.get('SBMOVE').length, 2, 'the grown nyssa and gloam stay');
  assert.equal(a.accepted.get('SBMOVE (move_baseline.txt)').length, 1);
  assert.deepEqual(a.breaks.get('SBTEAR-HERO').map((b) => b.line.split(' ')[1]), ['corvan']);
  const page = render(a, { changelog: [] });
  assert.match(page, /\| SBTEAR breaks \| \*\*1\*\* \|/); assert.match(page, /\| Frame breaks \| \*\*2\*\* \| SBMOVE 2 \|/);
  assert.match(page, /Accepted by SBMOVE \(move_baseline\.txt\), not counted \(the smoke check passes them\): 1/);
});

test('a proof run (android skipped): no APK is reported as such, not as an error', () => {
  const a = analyse([{ name: 'main', kind: 'shots', lines: ['DONE 5'] }]);
  const page = render(a, { run: '2', task: 'proof', changelog: [] });
  assert.match(page, /- No APK in this run \(the android job was skipped, as in a proof run/);
  assert.match(page, /\| Smoke check FAIL \/ CI errors \| 0 \|/);
  assert.equal(toJson(a, { task: 'proof' }, []).apkBytes, null);
});

const unityA = 'Sigilbound.Client.CharacterView.Attack (UnityEngine.Vector3 dir) (at Assets/Sigilbound/Client/CharacterView.cs:412)\n' +
  'Sigilbound.Client.BattleController+<Turn>d__57.MoveNext () (at Assets/Sigilbound/Client/BattleController.cs:880)\n' +
  'UnityEngine.SetupCoroutine.InvokeMoveNext (System.Collections.IEnumerator enumerator, System.IntPtr returnValueAddress) (at <a1b2c3>:0)';

test('crash hash matches the C# CrashHash (Core/Telemetry.cs) on the same stacks', () => {
  // Golden values printed by Tests~/TelemetryTests.cs (PR #144): d4ea7bbd for unityA and its line-shifted twin, 9a099557 for Idle.
  const a = crashHash('NullReferenceException: Object reference not set (hero Ysolde)', unityA);
  const b = crashHash('NullReferenceException: other text', unityA.replace(':412', ':418').replace('d__57', 'd__61').replace(':880', ':901').replace('<a1b2c3>', '<ffeedd>'));
  const o = crashHash('NullReferenceException: x', unityA.replace('CharacterView.Attack', 'CharacterView.Idle'));
  assert.equal(a.hash, 'd4ea7bbd'); assert.equal(b.hash, 'd4ea7bbd'); assert.equal(o.hash, '9a099557');
  assert.equal(a.type, 'NullReferenceException'); assert.equal(a.top, 'CharacterView.Attack');
  assert.equal(normaliseFrame('   at System.Linq.Enumerable.First[TSource](IEnumerable`1 source) in /home/x/E.cs:line 12'), 'System.Linq.Enumerable.First(IEnumerable`source)');
});

test('job log lines lose their time stamp and colours', () => {
  assert.equal(cleanLine('2026-12-05T03:52:19.6920450Z APK: 182581270 bytes (182 MB), budget 220 MB'), 'APK: 182581270 bytes (182 MB), budget 220 MB');
  assert.equal(cleanLine('\x1b[36;1mecho hi\x1b[0m\r'), 'echo hi');
});

test('exceptions are found in a Unity player.log, with Sigilbound code flagged and messages kept out of the hash', () => {
  const log = ['Loading model', 'NullReferenceException: Object reference not set to an instance of an object', ...unityA.split('\n'), '',
    'ArgumentException: bad arg', '  at UnityEngine.Mesh.SetVertices (System.Collections.Generic.List`1[T] inVertices) [0x00001] in <x>:0', '',
    'SBTEAR-HERO ok', 'KTX2Error: not an exception line without a stack'];
  const ex = parseExceptions(log, 'main');
  assert.equal(ex.length, 2);
  assert.equal(ex[0].hash, 'd4ea7bbd'); assert.equal(ex[0].ours, true);
  assert.equal(ex[1].type, 'ArgumentException'); assert.equal(ex[1].ours, false);
});

test('breaks are what the gate fails on; cut text and plate overlaps are watch items', () => {
  assert.ok(isBreak('SBLAYOUT', 'SBLAYOUT matrix-battle-10-6-start inProgress=True numbersOnBars=1 hud=on BROKEN'));
  assert.ok(isBreak('SBTEAR-HERO', 'SBTEAR-HERO ulfgar - BAD model did not load'));
  assert.ok(!isBreak('SBPOPUP', 'SBPOPUP phone-calendar-milestone room=56 overflow=0'));   // stage/17's line
  assert.ok(isBreak('SBPOPUP', 'SBPOPUP phone-calendar-milestone room=56 overflow=12') && isBreak('SBPOPUP', 'SBPOPUP x room=40 overflow=3 BROKEN'));
  assert.ok(!isBreak('SBFIT', 'SBFIT matrix-home cut=1 0/17 claimed'));
  assert.ok(isWatch('SBFIT', 'SBFIT matrix-home cut=1 0/17 claimed') && !isWatch('SBFIT', 'SBFIT matrix-modes cut=0'));
  assert.ok(isWatch('SBPLATES', 'SBPLATES x plates=7 overlaps=0 numbersOnPlates=1') && !isWatch('SBPLATES', 'SBPLATES x plates=7 overlaps=0 numbersOnPlates=0'));
  assert.equal(plain('<color=#FFB02E>Legendary</color> · <b>Sigil</b>'), 'Legendary · Sigil');
});

test('a smoke folder: tours, stalls, budgets, tears, APK, verdict', () => {
  const sources = [
    { name: 'main', kind: 'shots', lines: ['SBTIER High pinned', 'SBBUDGET battle-mid tier=High unity=Ultra ui=desktop renderers=62 tris=105278 skinned=5 particles=182 systems=2',
      'SBTEAR-HERO corvan area=120 loose=0 still=0 sunk=0', 'SBTEAR-HERO ulfgar area=900 loose=3 still=0 sunk=0 BAD', 'DONE 1474'] },
    { name: 'main', kind: 'player', lines: ['NullReferenceException: x', ...unityA.split('\n')] },
    { name: 'matrix/phone-s26-land', kind: 'shots', lines: ['SBMATRIX shape=phone-s26-land', 'SBSTALL frames stopped 61 s after "battle-10-6"', 'SBFIT matrix-home cut=2 text'] },
  ];
  const a = analyse(sources);
  assert.deepEqual(a.tours.map((t) => [t.name, t.done]), [['main', 1474], ['matrix/phone-s26-land', null]]);
  assert.equal(a.stalls.length, 1); assert.equal(a.budgets[0].tris, 105278);
  assert.equal(a.tears[0].line.startsWith('SBTEAR-HERO ulfgar'), true, 'BAD tear first');
  assert.equal(a.breaks.get('SBTEAR-HERO').length, 1); assert.equal(a.watch.get('SBFIT').length, 1);
  a.apkBytes = 182_581_270; a.apkEstimateMb = 181.2;
  const page = render(a, { run: '1', build: 900, commit: 'abcdef0123456789', branch: 'stage/16', task: 'build-apk', changelog: [] });
  // Page order (Release Captain): header with the exact sha, gate rows, APK, what changed, coverage, then details.
  const order = ['| 1 | stage/16 | `abcdef0123456789` | 900 | build-apk |', '| Gate signal |', '## APK size', '## What changed', '## Smoke tour coverage', '## Exceptions', '## Break lines', '## Tours', '## Clip check', '## Performance'];
  const at = order.map((s) => page.indexOf(s));
  assert.ok(at.every((x) => x >= 0) && at.every((x, i) => i === 0 || x > at[i - 1]), 'sections in order: ' + at.join(','));
  assert.match(page, /\*\*LOOK\*\* · no baseline build/);
  assert.match(page, /\| Exceptions \| \*\*1\*\* \| no baseline \|/);
  assert.match(page, /\| SBLAYOUT breaks \| 0 \|/);
  assert.match(page, /\| SBTEAR breaks \| \*\*1\*\* \|/);
  assert.match(page, /\| SBOVER perf lines \| 0 \|/);
  assert.match(page, /\| Tours not done \/ stalls \| \*\*2\*\* \|/);
  assert.match(page, /Tests~ "apk budget" estimate: 181\.2 MB · difference \+1\.4 MB \*\*\(over 1 MB/);
  assert.match(page, /\*\*APK 182\.6 MB\*\* · no earlier size to compare with · 37\.4 MB left under the 220 MB limit/);
  assert.match(page, /Lines: warning 210\.0 MB \(27\.4 MB away\) · limit 220\.0 MB \(37\.4 MB away\)/);
  assert.match(page, /`d4ea7bbd` \*\*NullReferenceException\*\* in CharacterView\.Attack: 1x in main/);
  assert.match(page, /\*\*matrix\/phone-s26-land: did not reach DONE\*\*/);
  assert.match(page, /## Clip check \(SBTEAR-HERO\)\n- 2 hero\(es\) measured, 1 BAD/);
  assert.match(page, /\| battle-mid \| High \| 62 \| 105278 \| 5 \| 182 \|/);
});

test('compare with a baseline build: new stack hashes, missing shots, changelog by content not date, APK delta', () => {
  const now = analyse([
    { name: 'main', kind: 'shots', lines: ['DONE 3', 'SBCLIPTOUR changelog 2026-12-05 entries=2 heroes=2: ulfgar lucan', 'SBOVER battle-mid frame 48 ms over the 33 ms budget'] },
    { name: 'main', kind: 'player', lines: ['NullReferenceException: x', ...unityA.split('\n'), '', 'InvalidOperationException: y', 'Sigilbound.Core.Game.Summon (Shard s) (at Assets/x.cs:3)'] },
    { name: 'images', kind: 'shotlist', lines: ['home.png', 'battle-mid.png', 'phone-portrait/phone-home.png', 'phone-portrait/phone-feedback.png'] },
  ]);
  now.apkBytes = 183_100_000;
  const old = parseChangelog('## 2026-12-03 | Smaller fixes\nfix: Retreat pauses.\n');
  const cur = parseChangelog('## 2026-12-05 | Better feedback\nnew: A picture.\n\n## 2026-12-05 | Smaller fixes\nfix: Retreat pauses.\n');   // re-dated at merge
  const baseline = { build: 848, sha: '7b8c148f00', hashes: ['d4ea7bbd'], apkBytes: 182_581_270, shots: ['home.png', 'battle-mid.png', 'titan-1.png', 'phone-portrait/phone-home.png'], changelogKeys: old.map(entryKey) };
  const since = changelogSince(cur, baseline.changelogKeys);
  assert.deepEqual(since.map((e) => e.title), ['Better feedback'], 'the re-dated entry is not new');
  const g = gates(now, baseline);
  const newHash = crashHash('InvalidOperationException: y', 'Sigilbound.Core.Game.Summon (Shard s) (at Assets/x.cs:3)').hash;
  assert.equal(g[0].note, `1 new vs build 848: ${newHash}`);
  assert.equal(g.find((r) => r.gate === 'SBOVER perf lines').n, 1);
  const page = render(now, { build: 870, baseline, changelogSince: since, sinceLabel: 'build-848', changelog: cur });
  assert.match(page, /compared with build 848 \(7b8c148f\)/);
  assert.match(page, /## What changed since build-848\n- 1 new entry since build-848:\n {2}- \*\*Better feedback\*\*/);
  assert.match(page, /Heroes the clip tour shot: ulfgar, lucan/);
  assert.match(page, /Shots: 4 produced, 4 expected \(build 848\)\. Missing 1, new 1\.\n- \*\*Missing:\*\* titan-1\.png\n- New: phone-portrait\/phone-feedback\.png/);
  assert.match(page, /\*\*APK 183\.1 MB\*\* · \+0\.52 MB since build 848 · 36\.9 MB left/);
  assert.match(page, new RegExp('`' + newHash + '` \\*\\*NEW\\*\\*'));
  const j = toJson(now, { run: '9', commit: 'f00d', build: 870, branch: 'main', task: 'build-apk' }, cur);
  assert.equal(j.sha, 'f00d'); assert.deepEqual(j.hashes.sort(), ['d4ea7bbd', newHash].sort()); assert.equal(j.shots.length, 4);
  assert.equal(j.changelogKeys.length, 2); assert.equal(j.gates['SBOVER perf lines'], 1); assert.deepEqual(j.clipHeroes, ['ulfgar', 'lucan']);
});

test('APK size: a warning over 210 MB, a failure over 220 MB, the same lines as the android job', () => {
  const page = (bytes, was) => { const a = analyse([{ name: 'main', kind: 'shots', lines: ['DONE 3'] }]); a.apkBytes = bytes; return render(a, { baseline: was ? { build: 900, apkBytes: was, hashes: [] } : null }); };
  assert.match(page(188_340_960, 190_000_000), /\*\*CLEAN\*\*[\s\S]*\*\*APK 188\.3 MB\*\* · -1\.66 MB since build 900 · 31\.7 MB left/);
  assert.match(page(210_000_000), /\*\*APK 210\.0 MB\*\* · no earlier size to compare with · 10\.0 MB left/);
  assert.match(page(212_000_000, 188_340_960), /\*\*CLEAN\*\*[\s\S]*\+23\.66 MB since build 900 · \*\*WARNING: over the 210 MB line\*\*, 8\.0 MB left/);
  assert.match(page(221_500_000), /\*\*LOOK\*\*[\s\S]*\*\*FAIL: 1\.5 MB over the 220 MB limit\*\*/);
  const wf = readFileSync(new URL('../../.github/workflows/sigilbound-unity.yml', import.meta.url), 'utf8');
  assert.ok(wf.includes(`LIMIT=${APK_LIMIT}`) && wf.includes(`WARN=${APK_WARN};`), 'the android job uses the same limit and warning line');
});

test('job logs: FAIL lines, CI errors and warnings, tour times and the APK line count once', () => {
  const log = ['2026-12-05T03:52:19Z APK: 182581270 bytes (182 MB), budget 220 MB', '2026-12-05T03:52:19Z ##[warning]APK is 182 MB, over the 180 MB warning line',
    'FAIL: battle layout rules broken in a real build', '##[error]Smoke tour failed', 'Smoke tour took 1701 s; 114 screenshots.',
    '[36;1mecho "Smoke tour took $(( $(date +%s) - START )) s"[0m', 'ok: DONE 1474', 'ok: phone portrait DONE 18',
    '    SBLAYOUT battle x inProgress=True BROKEN', '    SBLAYOUT battle x inProgress=True BROKEN'];
  const a = analyse([{ name: 'job linux-preview', kind: 'joblog', lines: log }]);
  assert.equal(a.apkBytes, 182581270); assert.equal(a.fails.length, 1); assert.equal(a.errors.length, 1); assert.equal(a.warnings.length, 1);
  assert.deepEqual(a.durations, [{ what: 'Smoke tour', secs: 1701 }]);
  assert.deepEqual(a.tours.map((t) => t.name), ['main or layout', 'phone-portrait']);
  assert.equal(a.breaks.get('SBLAYOUT').length, 1, 'a line the job log repeats counts once');
});

const CHANGELOG = `# comment
## 2026-12-05 | Play log for testers | tester
new: Testers can turn on the Play log.

## 2026-12-05 | Better feedback
new: Send feedback attaches a picture.
fix: Share works on Android.

## 2026-12-04 | Smaller fixes
fix: Retreat pauses the battle.

## 2026-12-01 | Old
new: Something old.
`;

test('What\'s New: same parsing and newest window as the game (Core/Changelog.cs, ClipTour.Newest)', () => {
  const all = parseChangelog(CHANGELOG);
  assert.equal(all.length, 4); assert.equal(all[0].tester, true);
  assert.equal(parseChangelog(CHANGELOG, true).length, 3, 'the store build leaves tester entries out');
  assert.deepEqual(newestEntries(all).map((e) => e.title), ['Play log for testers', 'Better feedback', 'Smaller fixes']);
});

test('the day\'s tester checklist lists every new line and the standard checks', () => {
  const c = testerChecklist(newestEntries(parseChangelog(CHANGELOG)), 870, '2026-12-05');
  assert.match(c, /^## Today's build 870 \(2026-12-05\): 10 minutes/);
  assert.match(c, /- new: Testers can turn on the Play log\. \(tester build only\)/);
  assert.match(c, /- \[ \] Check it is fixed: Retreat pauses the battle\./);
  assert.match(c, /- \[ \] Try it: Send feedback attaches a picture\./);
  assert.match(c, /Settings shows build 870/); assert.match(c, /all good/);
  assert.match(testerChecklist([], null, null), /\[BUILD\].*\n[\s\S]*no new What's New lines/);
});
