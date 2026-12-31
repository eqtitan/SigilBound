// The parts of look.mjs that can be tested without a player (look-core.test.mjs).
// quick: the size it is drawn at by default. Layout is in units, so a smaller picture has the same layout.
export const SHAPES = {
  // the owner's phone: 2340x1080, camera hole on the left (their screenshot of 2026-12-26 starts at about 143 px)
  owner: { w: 2340, h: 1080, quick: 2 / 3, phone: true, insetL: 143, dpi: 450 },
  flipped: { w: 2340, h: 1080, quick: 2 / 3, phone: true, insetR: 143, dpi: 450 },
  '16x9': { w: 1920, h: 1080, quick: 2 / 3, phone: true, dpi: 400 },
  '21x9': { w: 2520, h: 1080, quick: 2 / 3, phone: true, insetL: 110, dpi: 400 },
  tablet: { w: 2048, h: 1536, quick: 1 / 2, phone: true, dpi: 264 },
  desktop: { w: 1920, h: 1080, quick: 2 / 3, phone: false },
};
// The hour the sky is lit for (the player's game follows their real sun): New York on 29 November, sunset about 16:30.
export const CLOCKS = { noon: '12:00', golden: '15:45', dusk: '16:40', night: '21:50' };
export function clockOf(v) {
  const t = CLOCKS[v] ?? v;
  if (!/^([01]?\d|2[0-3]):[0-5]\d$/.test(t)) throw new Error(`--clock ${v}: use ${Object.keys(CLOCKS).join(', ')} or HH:MM`);
  return t;
}
export function parseArgs(argv) {
  const o = { stops: [], out: 'look-out', player: 'preview', shape: 'owner', tier: 'High', save: 'mid', jobs: 1, timeout: 600 };
  const flags = new Set(['full', 'models', 'help']), values = new Set(['out', 'src', 'player', 'playerCommit', 'shape', 'tier', 'endTier', 'save', 'team', 'settle', 'jobs', 'timeout', 'clock', 'chapter']);
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (!a.startsWith('--')) { o.stops.push(...a.split(';').filter(Boolean)); continue; }
    const [name, inline] = a.slice(2).split('=');
    if (flags.has(name)) o[name] = true;
    else if (values.has(name)) { const v = inline ?? argv[++i]; if (v === undefined) throw new Error(`--${name} needs a value`); o[name] = v; }
    else throw new Error(`unknown option --${name}`);
  }
  if (o.clock) o.clock = clockOf(o.clock);
  o.jobs = Math.max(1, Number(o.jobs) || 1);
  return o;
}
export const HOOK = 'if (MatrixArg() != null) {';
export function hookSource(s) {
  if (s.split(HOOK).length !== 2) throw new Error(`ShotsMode.cs: expected "${HOOK}" exactly once (App.RunShots); update HOOK in tools/look/look-core.mjs`);
  return s.replace(HOOK, `if (LookOpt("Stops") != null) { yield return LookTour(); yield break; }\n            ${HOOK}`);
}
export const resourceRewrite = s => s.replace(/(?<![\w.])(?:UnityEngine\.)?Resources\.Load<(Texture2D|TextAsset)>\(/g, 'LookRes.Load<$1>(');
export const commitOf = notes => /commit ([0-9a-f]{7,40})/.exec(notes ?? '')?.[1] ?? null;
export function split(stops, jobs) {
  const n = Math.min(jobs, stops.length), r = Array.from({ length: n }, () => []);
  stops.forEach((s, i) => r[i % n].push(s));
  return r;
}
