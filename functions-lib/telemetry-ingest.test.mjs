// node --test functions-lib/*.test.mjs   (real SQL through node:sqlite behind a small D1-shaped adapter)
import test from 'node:test';
import assert from 'node:assert/strict';
import { DatabaseSync } from 'node:sqlite';
import { handle, cleanEvent, tokenOk, FIELDS, MAX_EVENTS_PER_INSTALL_PER_DAY, RAW_DAYS } from './telemetry-ingest.mjs';

function fakeD1() {
  const db = new DatabaseSync(':memory:');
  const stmt = (sql, args = []) => ({
    bind: (...a) => stmt(sql, a),
    run: async () => { db.prepare(sql).run(...args); return { success: true }; },
    first: async () => db.prepare(sql).get(...args) ?? null,
    all: async () => ({ results: db.prepare(sql).all(...args) }),
  });
  return { raw: db, prepare: (sql) => stmt(sql), batch: async (list) => { db.exec('BEGIN'); try { for (const s of list) await s.run(); db.exec('COMMIT'); } catch (e) { db.exec('ROLLBACK'); throw e; } } };
}

const NOW = 1_796_000_000;
const ID = 'a'.repeat(32);
const post = (body, path = '/', key = null) => ({ method: 'POST', path, key, text: JSON.stringify(body) });
const ev = (e, extra = {}, t = NOW - 60) => ({ e, t, s: 1, n: Math.floor(Math.random() * 1e6), ...extra });

test('a good batch is stored without any header, IP or id beyond the random install id', async () => {
  const db = fakeD1();
  const out = await handle(post({ v: 1, id: ID, events: [
    ev('session_start', { build: 870, store: 0, tier: 'high', ram_gb: 8, api: 34, first: 1, day: 0 }),
    ev('stage_win', { mode: 'stage', stage: 14, secs: 63 }),
    ev('summon', { shard: 'mystic', count: 10, common: 4, rare: 3, epic: 1, legendary: 1, mythical: 1, banner: 'rateup-1-zephyrine' }),
  ] }), db, {}, NOW);
  assert.equal(out.status, 200); assert.deepEqual(JSON.parse(out.body), { ok: true, stored: 3, dropped: 0 });
  const cols = db.raw.prepare('PRAGMA table_info(events)').all().map((c) => c.name);
  assert.deepEqual(cols, ['install', 't', 's', 'n', 'e', 'day', 'props'], 'no ip, agent or country column');
  const daily = db.raw.prepare('SELECT e, k, n FROM daily ORDER BY e').all().map((r) => ({ ...r }));
  assert.deepEqual(daily, [{ e: 'session_start', k: 'build:870', n: 1 }, { e: 'stage_win', k: 'stage:14', n: 1 }, { e: 'summon', k: 'rateup-1-zephyrine', n: 1 }]);
});

test('bad events are dropped one by one: unknown event or field, free text, emails, digit runs, out of range, clock far off', async () => {
  const db = fakeD1();
  const bad = [
    ev('player_name', { feature: 'x' }), ev('stage_start', { mode: 'stage', stage: 3, name: 'bob' }), ev('feature_first_use', { feature: 'me@example.com' }),
    ev('feature_first_use', { feature: 'hello there' }), ev('feature_first_use', { feature: 'a5551234567' }), ev('stage_start', { mode: 'stage', stage: '12' }),
    ev('stage_start', { mode: 'stage', stage: 99_000_000 }), ev('feature_first_use', { feature: 'campaign' }, NOW + 3 * 86400), { e: 'feature_first_use', t: NOW, s: -1, n: 1, feature: 'campaign' },
  ];
  const out = JSON.parse((await handle(post({ v: 1, id: ID, events: [...bad, ev('feature_first_use', { feature: 'orchard' })] }), db, {}, NOW)).body);
  assert.deepEqual(out, { ok: true, stored: 1, dropped: bad.length });
  assert.equal(tokenOk('Campaign'), false); assert.equal(tokenOk('hunt-1-zephyrine'), true);
});

test('envelope, size, method and key checks', async () => {
  const db = fakeD1();
  assert.equal((await handle(post({ v: 1, id: 'not-an-id', events: [] }), db, {}, NOW)).status, 400);
  assert.equal((await handle(post({ v: 2, id: ID, events: [] }), db, {}, NOW)).status, 400);
  assert.equal((await handle({ method: 'POST', path: '/', text: 'x'.repeat(70_000) }, db, {}, NOW)).status, 413);
  assert.equal((await handle({ method: 'GET', path: '/', text: '' }, db, {}, NOW)).status, 405);
  assert.equal((await handle(post({ v: 1, id: ID, events: Array(401).fill(ev('feature_first_use', { feature: 'orchard' })) }), db, {}, NOW)).status, 400);
  assert.equal((await handle(post({ v: 1, id: ID, events: [] }, '/', 'wrong'), db, { SB_TELEMETRY_KEY: 'k' }, NOW)).status, 403);
  assert.equal((await handle(post({ v: 1, id: ID, events: [] }, '/', 'k'), db, { SB_TELEMETRY_KEY: 'k' }, NOW)).status, 200);
  assert.equal((await handle(post({ v: 1, id: ID, events: [] }), null, {}, NOW)).status, 503, 'no database bound: stores nothing');
});

test('a retried batch is not stored twice', async () => {
  const db = fakeD1();
  const batch = { v: 1, id: ID, events: [{ e: 'stage_quit', t: NOW - 5, s: 2, n: 7, mode: 'stage', stage: 3, secs: 20 }] };
  await handle(post(batch), db, {}, NOW); await handle(post(batch), db, {}, NOW);
  assert.equal(db.raw.prepare('SELECT COUNT(*) AS c FROM events').get().c, 1);
});

test('forget deletes every raw event of that install id and nothing else; daily totals have no id', async () => {
  const db = fakeD1(); const other = 'b'.repeat(32);
  await handle(post({ v: 1, id: ID, events: [ev('feature_first_use', { feature: 'orchard' }), ev('feature_first_use', { feature: 'titan' })] }), db, {}, NOW);
  await handle(post({ v: 1, id: other, events: [ev('feature_first_use', { feature: 'orchard' })] }), db, {}, NOW);
  const out = await handle(post({ v: 1, id: ID }, '/forget'), db, {}, NOW);
  assert.equal(out.status, 200);
  assert.deepEqual(db.raw.prepare('SELECT DISTINCT install FROM events').all().map((r) => r.install), [other]);
  assert.ok(!db.raw.prepare('PRAGMA table_info(daily)').all().some((c) => c.name === 'install'));
});

test('raw events expire after the retention window; a daily limit per install', async () => {
  const db = fakeD1();
  await handle(post({ v: 1, id: ID, events: [ev('feature_first_use', { feature: 'orchard' }, NOW - 10)] }), db, {}, NOW);
  const later = NOW + (RAW_DAYS + 2) * 86400;
  await handle(post({ v: 1, id: ID, events: [ev('feature_first_use', { feature: 'titan' }, later - 10)] }), db, {}, later);
  assert.deepEqual(db.raw.prepare('SELECT props FROM events').all().map((r) => JSON.parse(r.props).feature), ['titan']);
  assert.equal(db.raw.prepare('SELECT SUM(n) AS n FROM daily').get().n, 2, 'totals stay');
  const ins = db.raw.prepare('INSERT INTO events (install, t, s, n, e, day, props) VALUES (?, ?, 9, ?, \'x\', ?, \'{}\')');
  for (let i = 0; i < MAX_EVENTS_PER_INSTALL_PER_DAY; i++) ins.run(ID, NOW - 1, i, Math.floor(NOW / 86400));
  assert.equal((await handle(post({ v: 1, id: ID, events: [ev('feature_first_use', { feature: 'heroes' })] }), db, {}, NOW)).status, 429);
});

test('every event the game knows is known here (the C# side is checked by Tests~/TelemetryTests.cs)', () => {
  assert.ok(Object.keys(FIELDS).includes('liveops_end') && FIELDS.summon.includes('banner') && FIELDS.session_start.includes('day'));
  assert.equal(cleanEvent({ e: 'liveops_end', t: NOW, s: 1, n: 1, id: 'bossrush-2', result: 'partial', depth: 14, season_tier: 0 }, NOW).props.depth, 14);
});
