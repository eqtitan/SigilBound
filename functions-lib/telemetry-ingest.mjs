// Sigilbound play-telemetry ingest (design: docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md sections 6-8).
// Plain JS with no Cloudflare types, so `node --test functions-lib/*.test.mjs` drives every rule with a fake D1. The Pages
// Function functions/api/t/[[path]].ts is a thin wrapper around handle().
//
// Privacy rules (the same as the game's Core/Telemetry.cs, checked against it by Tests~/TelemetryTests.cs):
//  - The only id is the random install id the game makes when the player says yes (32 hex characters). No IP address,
//    user agent, country or any other header is read or stored.
//  - A closed event list with closed field lists. Values are small integers or short tokens [a-z0-9_.-]{1,32} with no
//    run of more than 8 digits. Anything else is dropped, event by event.
//  - Raw events are kept 90 days, then only daily totals (no install id) remain.
//  - POST /api/t/forget deletes every row of an install id (the game sends it when the player says no or resets the id).
// Not a security boundary: the optional ingest key ships inside the APK; it only keeps casual junk out.

export const SCHEMA_VERSION = 1;
export const MAX_BODY_BYTES = 64 * 1024;
export const MAX_EVENTS_PER_BATCH = 400;
export const MAX_EVENTS_PER_INSTALL_PER_DAY = 3000;
export const RAW_DAYS = 90;

// Must match Core/Telemetry.cs TelemetryEvents.Fields and IntFields (Tests~ compares the two files).
export const FIELDS = {
  session_start: ['build', 'store', 'tier', 'ram_gb', 'api', 'first', 'day'],
  session_end: ['secs', 'battles'],
  stage_start: ['mode', 'stage', 'power', 'team'],
  stage_win: ['mode', 'stage', 'secs'],
  stage_lose: ['mode', 'stage', 'secs'],
  stage_quit: ['mode', 'stage', 'secs'],
  summon: ['shard', 'count', 'common', 'rare', 'epic', 'legendary', 'mythical', 'banner'],
  feature_first_use: ['feature'],
  error: ['kind', 'hash', 'where', 'screen', 'repeat'],
  perf_tier: ['tier', 'from', 'reason'],
  feedback_saved: ['screen', 'shot'],
  liveops_open: ['id'],
  liveops_start: ['id'],
  liveops_claim: ['id', 'reward'],
  liveops_end: ['id', 'result', 'depth', 'season_tier'],
};
export const INT_FIELDS = new Set(['build', 'ram_gb', 'api', 'secs', 'battles', 'stage', 'power', 'team', 'count', 'common', 'rare', 'epic', 'legendary', 'mythical', 'repeat', 'first', 'shot', 'store', 'day', 'depth', 'season_tier']);
// The daily-totals key per event (what the weekly numbers group by), never the install id.
const TOTAL_KEY = { stage_start: (p) => `${p.mode}:${p.stage}`, stage_win: (p) => `${p.mode}:${p.stage}`, stage_lose: (p) => `${p.mode}:${p.stage}`, stage_quit: (p) => `${p.mode}:${p.stage}`,
  feature_first_use: (p) => p.feature, error: (p) => p.hash, perf_tier: (p) => `${p.from}>${p.tier}:${p.reason}`, summon: (p) => p.banner ?? 'standard',
  liveops_open: (p) => p.id, liveops_start: (p) => p.id, liveops_claim: (p) => `${p.id}:${p.reward}`, liveops_end: (p) => `${p.id}:${p.result}`, session_start: (p) => `build:${p.build}` };

export const INSTALL_RE = /^[0-9a-f]{32}$/;

export function tokenOk(s) {
  if (typeof s !== 'string' || s.length < 1 || s.length > 32) return false;
  let digits = 0;
  for (const c of s) {
    if (!/[a-z0-9_.-]/.test(c)) return false;
    digits = c >= '0' && c <= '9' ? digits + 1 : 0;
    if (digits > 8) return false;
  }
  return true;
}

// One event object (as the game writes it: {"e":..,"t":..,"s":..,"n":.., fields...}) -> a clean row, or null.
export function cleanEvent(ev, nowSec) {
  if (!ev || typeof ev !== 'object' || Array.isArray(ev)) return null;
  const allowed = FIELDS[ev.e];
  if (!allowed) return null;
  for (const k of ['t', 's', 'n']) if (!Number.isInteger(ev[k]) || ev[k] < 0) return null;
  if (ev.t > nowSec + 86400 || ev.t < nowSec - 30 * 86400) return null;   // clock far off: drop rather than guess
  const props = {};
  for (const [k, v] of Object.entries(ev)) {
    if (k === 'e' || k === 't' || k === 's' || k === 'n') continue;
    if (!allowed.includes(k)) return null;
    if (INT_FIELDS.has(k)) { if (!Number.isInteger(v) || v < -1 || v > 10_000_000) return null; }
    else if (!tokenOk(v)) return null;
    props[k] = v;
  }
  return { e: ev.e, t: ev.t, s: ev.s, n: ev.n, day: Math.floor(ev.t / 86400), props };
}

export const SQL = [
  `CREATE TABLE IF NOT EXISTS events (
     install TEXT NOT NULL, t INTEGER NOT NULL, s INTEGER NOT NULL, n INTEGER NOT NULL, e TEXT NOT NULL,
     day INTEGER NOT NULL, props TEXT NOT NULL, PRIMARY KEY (install, t, s, n, e))`,
  `CREATE INDEX IF NOT EXISTS events_day ON events (day)`,
  `CREATE TABLE IF NOT EXISTS daily (day INTEGER NOT NULL, e TEXT NOT NULL, k TEXT NOT NULL, n INTEGER NOT NULL, PRIMARY KEY (day, e, k))`,
];

const json = (data, status = 200) => ({ status, body: JSON.stringify(data) });

// req: { method, path ('/' or '/forget'), key (the x-sb-key header or null), text (body) }; db: D1-like; env: { SB_TELEMETRY_KEY? }.
// Returns { status, body }. No header other than the optional key is ever looked at.
export async function handle(req, db, env, nowSec) {
  if (!db) return json({ error: 'telemetry storage is not set up' }, 503);
  if (req.method !== 'POST') return json({ error: 'POST only' }, 405);
  if (env?.SB_TELEMETRY_KEY && req.key !== env.SB_TELEMETRY_KEY) return json({ error: 'bad key' }, 403);
  if (typeof req.text !== 'string' || req.text.length > MAX_BODY_BYTES) return json({ error: 'too large' }, 413);
  let body; try { body = JSON.parse(req.text); } catch { return json({ error: 'not JSON' }, 400); }
  if (!body || body.v !== SCHEMA_VERSION || !INSTALL_RE.test(body.id ?? '')) return json({ error: 'bad envelope' }, 400);
  for (const q of SQL) await db.prepare(q).run();

  if (req.path === '/forget') {
    await db.prepare('DELETE FROM events WHERE install = ?').bind(body.id).run();
    return json({ ok: true, forgotten: true });
  }
  if (req.path !== '/' && req.path !== '') return json({ error: 'not found' }, 404);
  if (!Array.isArray(body.events) || body.events.length > MAX_EVENTS_PER_BATCH) return json({ error: 'bad events' }, 400);

  const today = Math.floor(nowSec / 86400);
  const used = (await db.prepare('SELECT COUNT(*) AS c FROM events WHERE install = ? AND day = ?').bind(body.id, today).first())?.c ?? 0;
  if (used >= MAX_EVENTS_PER_INSTALL_PER_DAY) return json({ error: 'daily limit' }, 429);

  const rows = []; let dropped = 0;
  for (const ev of body.events) { const r = cleanEvent(ev, nowSec); if (r) rows.push(r); else dropped++; }
  const room = Math.max(0, MAX_EVENTS_PER_INSTALL_PER_DAY - used);
  const keep = rows.slice(0, room); dropped += rows.length - keep.length;
  const stmts = [];
  for (const r of keep) {
    stmts.push(db.prepare('INSERT OR IGNORE INTO events (install, t, s, n, e, day, props) VALUES (?, ?, ?, ?, ?, ?, ?)').bind(body.id, r.t, r.s, r.n, r.e, r.day, JSON.stringify(r.props)));
    const k = TOTAL_KEY[r.e] ? String(TOTAL_KEY[r.e](r.props)) : '';
    stmts.push(db.prepare('INSERT INTO daily (day, e, k, n) VALUES (?, ?, ?, 1) ON CONFLICT (day, e, k) DO UPDATE SET n = n + 1').bind(r.day, r.e, k));
  }
  // Retention: raw events older than RAW_DAYS go (the daily totals stay). Cheap with the day index; runs on every batch.
  stmts.push(db.prepare('DELETE FROM events WHERE day < ?').bind(today - RAW_DAYS));
  if (stmts.length) await db.batch(stmts);
  return json({ ok: true, stored: keep.length, dropped });
}
