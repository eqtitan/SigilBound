// Matched before/after GIFs of battle beats (ANIMATION_STANDARD.md 5) from two smoke artifacts' beat tours.
//
//   node beat_gif.mjs <before>/beats <after>/beats <out dir> [contacts=4] [label-before] [label-after]
//
// Each beats dir holds beat-<frame>.jpg (60 steps per game second, ShotsMode.BeatTour) and beats.log (SBBEAT lines).
// For the first N "contact" events of each run, both runs are cut around their own contact frame (0.6 s before,
// 0.5 s after) and put side by side, so the same action is compared even when the fix moved its timing. Written per
// contact: beat-<n>-1x.gif (every 3rd frame at 50 ms = real time) and beat-<n>-0.5x.gif (every 2nd frame at 66.7 ms).
// A red bar marks the contact frame; a yellow bar marks the frames where the hit cues (sound, sparks, number) fire.
// With one beats dir it writes the same GIFs for that run alone.
import fs from 'fs';
import path from 'path';
import sharp from 'sharp';

const [a, b, out = 'beat-gifs', nArg = '4', la = 'before', lb = 'after'] = process.argv.slice(2);
if (!a) { console.error('usage: node beat_gif.mjs <beatsA> [beatsB] [out] [contacts] [labelA] [labelB]'); process.exit(1); }
const runs = [a, b && fs.existsSync(b) ? b : null].filter(Boolean);
const labels = [la, lb];
const W = 640, H = 360, BAR = 26, BEFORE = 36, AFTER = 30;

function events(dir) {
  const lines = fs.readFileSync(path.join(dir, 'beats.log'), 'utf8').split(/\r?\n/);
  const ev = [];
  for (const l of lines) { const m = l.match(/^SBBEAT (\d+) (\w+) ?(.*)$/); if (m) ev.push({ f: +m[1], kind: m[2], rest: m[3] }); }
  return ev;
}
const runEv = runs.map(events);
let contacts = runEv.map(ev => ev.filter(e => e.kind === 'contact' && !/targets=0/.test(e.rest)));   // support casts have no hit
// nArg may instead list contact frames to pair, "beforeFrame:afterFrame,..." (when the two runs' battles differ in order)
if (/:/.test(nArg)) {
  const pairs = nArg.split(',').map(p => p.split(':').map(Number));
  contacts = runs.map((_, r) => pairs.map(p => contacts[r].find(c => c.f === p[r])).filter(Boolean));
}
const n = /:/.test(nArg) ? Math.min(...contacts.map(c => c.length)) : Math.min(+nArg, ...contacts.map(c => c.length));
fs.mkdirSync(out, { recursive: true });

async function frame(dir, f, label, mark) {
  const file = path.join(dir, `beat-${String(Math.max(0, f)).padStart(4, '0')}.jpg`);
  // CROP=x,y,w,h (in the 640x360 frame) zooms on the fight: the battle camera frames the whole arena
  const crop = process.env.CROP ? process.env.CROP.split(',').map(Number) : null;
  const src = fs.existsSync(file) ? (crop ? sharp(file).extract({ left: crop[0], top: crop[1], width: crop[2], height: crop[3] }) : sharp(file)) : null;
  const img = src ? await src.resize(W, H).raw().toBuffer() : Buffer.alloc(W * H * 3);
  const colour = mark === 'contact' ? '#e53935' : mark === 'cue' ? '#fdd835' : mark === 'both' ? '#fb8c00' : '#222';
  const svg = `<svg width="${W}" height="${BAR}" xmlns="http://www.w3.org/2000/svg"><rect width="${W}" height="${BAR}" fill="${colour}"/>`
    + `<text x="8" y="18" font-family="Arial" font-size="15" fill="${mark ? '#000' : '#fff'}">${label}</text></svg>`;
  return sharp({ create: { width: W, height: H + BAR, channels: 3, background: '#000' } })
    .composite([{ input: Buffer.from(svg), top: 0, left: 0 }, { input: img, raw: { width: W, height: H, channels: 3 }, top: BAR, left: 0 }])
    .raw().toBuffer();
}

for (let k = 0; k < n; k++) {
  const pages = [];
  for (let d = -BEFORE; d <= AFTER; d++) {
    const cols = [];
    for (let r = 0; r < runs.length; r++) {
      const c = contacts[r][k], f = c.f + d;
      const cue = runEv[r].some(e => e.kind === 'cue' && e.f === f && e.f >= c.f && e.f <= c.f + AFTER);
      const mark = d === 0 && cue ? 'both' : d === 0 ? 'contact' : cue ? 'cue' : null;
      const who = c.rest.split(' ')[0];
      cols.push(await frame(runs[r], f, `${labels[r]}  ${who}  ${d >= 0 ? '+' : ''}${d} f (${(d / 60).toFixed(3)} s)${mark ? '  ' + mark.toUpperCase() : ''}`, mark));
    }
    // side by side
    const row = Buffer.alloc(W * runs.length * (H + BAR) * 3);
    for (let y = 0; y < H + BAR; y++) for (let r = 0; r < runs.length; r++) cols[r].copy(row, (y * W * runs.length + r * W) * 3, y * W * 3, (y + 1) * W * 3);
    pages.push({ d, row });
  }
  const write = async (name, step, delays) => {
    const pick = pages.filter(p => (p.d + BEFORE) % step === 0);
    const buf = Buffer.concat(pick.map(p => p.row));
    await sharp(buf, { raw: { width: W * runs.length, height: (H + BAR) * pick.length, channels: 3, pageHeight: H + BAR } })
      .gif({ delay: pick.map((_, i) => delays[i % delays.length]), loop: 0 }).toFile(path.join(out, name));
  };
  await write(`beat-${k + 1}-1x.gif`, 3, [50]);
  await write(`beat-${k + 1}-0.5x.gif`, 2, [70, 70, 60]);
  console.log(`beat ${k + 1}: ${contacts.map((c, r) => `${labels[r]} ${c[k].rest}`).join(' | ')}`);
}
// Contact-to-cue delay per run, in frames of the real game (the standard allows one).
for (let r = 0; r < runs.length; r++) {
  const ev = runEv[r], rows = [];
  for (const c of contacts[r]) {
    const who = c.rest.split(' ')[0], next = ev.find(e => e.kind === 'cue' && e.f >= c.f && e.rest.includes('from=' + who + ' '));
    rows.push(next ? next.f - c.f : -1);
  }
  console.log(`${labels[r]}: contact -> first cue (frames at 60/s): ${rows.join(' ')}`);
}
